using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

internal enum Page { Welcome, Preview, Settle, Cue, Relax, Releasing, Pick, Review, Done, Stopped, Fault }
internal enum Reason { First, Rest, Lost }
internal readonly record struct View(Page Page, int Index, Intent Intention, long Began, long Now,
    long Candidate, Reason Reason, int Omit, int Included, int Reviewed, long Remaining, string Interruption,
    int Offers, int Offset, int Chosen)
{
    internal bool Running => Page is Page.Settle or Page.Cue or Page.Relax;
    internal bool Capturing => Page == Page.Preview || Running;
    internal bool Terminal => Page is Page.Stopped or Page.Fault or Page.Done;
    internal bool CanStart => Page == Page.Preview && Candidate != 0;
    internal bool Ready => Now - Began >= 500_000;
    internal bool Paired(Intent intent) => (Included & (1 << (int)intent)) != 0;
}

// Mutations are serialized across the camera, UI and independent watchdog.
// Only a UI tick advances a cue. A stalled UI can never advance the script.
internal sealed class Guide(Func<long> clock) : IDisposable
{
    private readonly object gate = new();
    internal const long SettleUs = 950_000, CueUs = 2_300_000, RelaxUs = 1_250_000;
    internal const long PreviewUs = 60_000_000, SessionUs = 120_000_000, HeartbeatUs = 500_000;
    private static readonly Intent[] plan =
        [Intent.None, Intent.Right, Intent.Left, Intent.None, Intent.Left, Intent.Right];
    internal static int Total => plan.Length;
    internal static Intent At(int i) => plan[i];
    private readonly Trial?[] clips = new Trial[Total];
    private readonly Issue[] summaries = new Issue[Total];
    internal int FixtureMatched { get; private set; }
    private readonly float[] preview = new float[EyeCrop.Pair];
    private Page page;
    private Reason reason;
    private string interruption = "";
    private long origin, began, heartbeat, previousNow, previewStart, stableFrom, candidate, epoch, confirmed;
    private Ticket last, accepted;
    private readonly EyeAlignment alignment = new();
    private int index, stable, omit, included, reviewed;
    private int offset;
    private Anchor? recent, basis;
    private bool disposed;
    private bool Running => page is Page.Settle or Page.Cue or Page.Relax;
    internal Action<string>? FixtureProblem { private get; set; }
    internal Action<Intent,long>? FixtureSource { private get; set; }
    internal Func<Mesh,Mesh>? FixtureGeometry { private get; set; }
    internal int FixtureAssisted { get; private set; }
    internal int FixtureRecovered { get; private set; }
    private bool Active => page == Page.Preview || Running;
    private bool Terminal => page is Page.Stopped or Page.Fault or Page.Done;
    private Trial Current => clips[index] ?? throw new InvalidOperationException("Missing trial");

    private readonly record struct Anchor(double X, double Y, double Size)
    {
        internal static Anchor Of(Location site)
        {
            var a = site.Right.A;
            var b = site.Left.B;
            return new((a.X + b.X) / 2, (a.Y + b.Y) / 2, Math.Sqrt(Distance(a.X-b.X, a.Y-b.Y)));
        }
        private static double Distance(double x, double y) => x*x + y*y;
        internal bool Near(Anchor other)
        {
            double limit = .45 * Math.Min(Size, other.Size);
            return Size > 0 && Size >= .75 * other.Size && other.Size >= .75 * Size &&
                   Distance(X - other.X, Y - other.Y) <= limit * limit;
        }
    }

    internal int Buffered { get { lock (gate) return clips.Sum(c => c?.Count ?? 0); } }
    internal bool Clear { get { lock (gate) return Buffered == 0 && recent == null && basis == null &&
        last == default && accepted == default && alignment.Empty && preview.AsSpan().IndexOfAnyExcept(0f) < 0; } }
    private View State(long now) => new(page, index, index < Total ? At(index) : Intent.None,
        began, now, candidate, reason, omit, included, reviewed, Math.Max(0, SessionUs - (now - origin)),
        page == Page.Preview && reason == Reason.Lost ? interruption : "",
        page == Page.Pick ? Current.Offers : 0, offset, page == Page.Pick ? Current.Chosen : -1);

    internal View Snapshot { get { lock (gate) return State(clock()); } }

    internal bool Begin()
    {
        lock (gate)
        {
            if (disposed || page != Page.Welcome) return false;
            origin = heartbeat = previousNow = clock();
            Preview(origin, Reason.First);
            return true;
        }
    }

    private void Go(Page next, long now) { page = next; began = now; }
    private void ForgetTarget()
    {
        Array.Clear(preview);
        alignment.Reset();
        accepted = default;
        stable = 0;
        confirmed = candidate = stableFrom = 0;
        recent = basis = null;
    }

    private void Preview(long now, Reason why)
    {
        ForgetTarget();
        previewStart = now;
        reason = why;
        Go(Page.Preview, now);
    }

    private void Lost(long now, string cause)
    {
        if (Running)
        {
            if (!Entry.Claimed) FixtureProblem?.Invoke($"PATTERN_DROP {cause} page={page} previousAgeUs={now-accepted.ArrivalUs} retained={Current.Count}");
            interruption = cause switch
            {
                "location" => "位置变化较大",
                "face" => "人脸定位中断",
                "corners" or "crop" => "双眼定位不稳",
                "expiry" or "late" => "画面更新超时",
                _ => "画面中断"
            };
            Current.Interrupt();
            Advance(now, true);
        }
        else if (page == Page.Preview) ForgetTarget();
    }

    private long Check()
    {
        long now = clock();
        if (page == Page.Welcome || Terminal) return now;
        if (now < previousNow || now - heartbeat >= HeartbeatUs || now - origin >= SessionUs ||
            (page == Page.Preview && now - previewStart >= PreviewUs))
        {
            StopCore(now, false);
            return now;
        }
        previousNow = now;
        if (Active && recent != null && !accepted.Current(now))
            Lost(now, last != accepted ? "crop" : "expiry");
        return now;
    }

    // The crop, pause and stop paths share one lock. A preview reference is
    // never used as evidence after confirmation or across an interruption.
    internal bool Crop(scoped HeldFrame frame, Mesh mesh, Span<float> pixels, out Location site)
    {
        lock (gate)
        {
            long now = Check();
            site = mesh.Eyes;
            if (!Active || disposed || frame.Key.ArrivalUs <= previewStart)
            {
                pixels.Clear();
                return false;
            }
            // In-flight preview frames can validate continuity only. Do not
            // seed the new alignment or collect them into a demonstration.
            if (frame.Key.ArrivalUs <= confirmed)
                return EyeCrop.TryPair(frame, site, now, pixels);
            var original = mesh;
            if (!Entry.Claimed && FixtureGeometry != null) mesh = FixtureGeometry(mesh);
            bool valid = alignment.Crop(frame, mesh, now, pixels, out site, out bool assisted);
            if (!Entry.Claimed && assisted)
            {
                FixtureAssisted++;
                if (original != mesh) FixtureRecovered++;
            }
            return valid;
        }
    }

    internal bool Guard()
    {
        lock (gate)
        {
            Check();
            return !Active;
        }
    }

    internal void Receive(Ticket key, Location site, ReadOnlySpan<float> image)
    {
        lock (gate)
        {
            long now = Check();
            if (!Active || disposed) return;
            bool inOrder = key.Run == 1 && key.Capture > last.Capture && key.ArrivalUs > last.ArrivalUs &&
                           (last == default || key.Source > last.Source);
            if (key.Capture > last.Capture && key.ArrivalUs > last.ArrivalUs)
                last = key with { Source = Math.Max(last == default ? -1 : last.Source, key.Source) };
            if (!inOrder || !key.Current(now) || key != site.Key || site.Angle != EyeCrop.Angle ||
                site.MirroredPreview || !site.SingleFace || !site.BothReliable)
            {
                Lost(now, !inOrder ? "order" : !key.Current(now) ? "late" : key != site.Key ? "mismatch" :
                    !site.SingleFace ? "face" : !site.BothReliable ? "corners" : "invalid");
                return;
            }
            var anchor = Anchor.Of(site);
            if (recent.HasValue && !anchor.Near(recent.Value) || basis.HasValue && !anchor.Near(basis.Value))
            {
                Lost(now, "location");
                return;
            }
            if (key.ArrivalUs <= previewStart) return;
            if (!Contract.ValidImage(image))
            {
                if (image.IsEmpty && recent != null && anchor.Size > 0 && accepted.Current(now))
                {
                    // Same face, current corners, but no usable pixels. Do not
                    // add a sample, refresh the deadline, or honour an old press.
                    Array.Clear(preview);
                    candidate = 0;
                    alignment.Reset();
                    if (Running && key.ArrivalUs > confirmed) Current.Missing();
                    return;
                }
                Lost(now, "invalid");
                return;
            }
            accepted = key;
            if (page == Page.Preview)
            {
                if (stable == 0)
                {
                    stableFrom = key.ArrivalUs;
                    basis = anchor;
                }
                recent = anchor;
                image.CopyTo(preview);
                if (++stable >= 3 && candidate == 0 && key.ArrivalUs - stableFrom >= 250_000)
                    candidate = ++epoch;
                return;
            }
            recent = anchor;
            if (key.ArrivalUs > confirmed) Current.Add(key, now, image);
            if (Current.Exclusion != null) Lost(now, "trial");
        }
    }

    internal bool ConfirmPreview(long seen)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Page.Preview || seen == 0 || seen != candidate || accepted != last ||
                !accepted.Current(now) || !recent.HasValue)
                return false;
            confirmed = now;
            interruption = "";
            alignment.Reset();
            basis = recent;
            candidate = 0;
            Array.Clear(preview);
            NextTrial(now);
            return true;
        }
    }

    private void NextTrial(long now)
    {
        clips[index] = new Trial(At(index), now);
        Go(Page.Settle, now);
    }

    internal View Pulse(Span<float> pixels = default)
    {
        lock (gate)
        {
            long now = Check();
            heartbeat = now;
            long elapsed = now - began;
            switch (page)
            {
                case Page.Settle when elapsed >= SettleUs:
                    Current.Cue(now);
                    Go(Page.Cue, now);
                    break;
                case Page.Cue when elapsed >= CueUs:
                    Current.Relax(now);
                    Go(Page.Relax, now);
                    break;
                case Page.Relax when elapsed >= RelaxUs:
                    Current.End(now);
                    Advance(now, false);
                    break;
            }
            if (!pixels.IsEmpty)
            {
                pixels.Clear();
                if (page == Page.Preview && candidate != 0) preview.CopyTo(pixels);
            }
            return State(now);
        }
    }

    internal void Pause(int shown)
    {
        lock (gate)
        {
            long now = Check();
            if (!Running || shown != index) return;
            Current.Dispose();
            clips[index] = null;
            Preview(now, Reason.Rest);
        }
    }

    internal void Skip(int shown)
    {
        lock (gate)
        {
            long now = Check();
            if (!Running || shown != index) return;
            Current.Skip();
            Advance(now, false);
        }
    }

    private void Advance(long now, bool lost)
    {
        if (Current.Exclusion.HasValue) omit |= 1 << index;
        if (++index == Total)
        {
            ForgetTarget();
            last = default;
            Go(Page.Releasing, now);
        }
        else if (lost) Preview(now, Reason.Lost);
        else NextTrial(now);
    }

    // Called only after the capture job, locator and all slot leases have ended.
    internal void Released(bool clean)
    {
        lock (gate)
        {
            long now = Check();
            if (!clean) StopCore(now, true);
            else if (page == Page.Releasing)
            {
                try
                {
                    for (int i = 0; i < Total; i++)
                    {
                        var row = clips[i]!;
                        row.Prepare();
                        if (row.Exclusion.HasValue) omit |= 1 << i;
                    }
                    NextChoice(now);
                }
                catch { StopCore(now, true); throw; }
            }
            else if (Active) StopCore(now, true);
        }
    }

    private void ShowChoices(int clip, int start, long now)
    {
        index = clip;
        offset = start;
        candidate = ++epoch;
        Go(Page.Pick, now);
    }

    private void NextChoice(long now)
    {
        for (int i = 0; i < Total; i++)
            if (clips[i] is { Offers: > 0, Chosen: < 0 }) { ShowChoices(i, 0, now); return; }
        index = Total;
        offset = 0;
        candidate = ++epoch;
        Go(Page.Review, now);
    }

    internal bool CopyOption(long seen, int slot, Span<float> pixels)
    {
        lock (gate)
        {
            pixels.Clear();
            return page == Page.Pick && seen == candidate && (uint)slot < CandidatePicker.PageSize &&
                Current.Copy(offset + slot, pixels);
        }
    }

    internal bool Decide(long seen, int? slot)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Page.Pick || candidate != seen || now-began < 500_000) return false;
            if (slot is int choice)
            {
                if ((uint)choice >= CandidatePicker.PageSize || !Current.Choose(offset + choice)) return false;
            }
            else
            {
                Current.Skip();
                omit |= 1 << index;
            }
            NextChoice(now);
            return true;
        }
    }

    internal void Flip(long seen)
    {
        lock (gate)
        {
            long now = Check();
            if (page == Page.Pick && candidate == seen && now-began >= 500_000 &&
                Current.Offers > CandidatePicker.PageSize)
                ShowChoices(index, offset == 0 ? CandidatePicker.PageSize : 0, now);
        }
    }

    internal string ReviewText(int i)
    {
        lock (gate)
        {
            if (page != Page.Review) return "";
            var row = clips[i]!;
            if (row.Exclusion == Disposition.Unclear) return "无候选图  ·  已排除";
            if (row.Exclusion == Disposition.Interrupted) return "画面中断  ·  已排除";
            if (row.Exclusion.HasValue) return "已排除";
            return row.Intention == Intent.None ? "待确认  ·  点击排除" : $"第 {row.Chosen+1} 组  ·  点击重选";
        }
    }

    internal void Edit(long seen, int shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Page.Review || candidate != seen || now-began < 500_000 ||
                (uint)shown >= Total || clips[shown]!.Exclusion.HasValue) return;
            if (At(shown) != Intent.None)
            {
                int selected = clips[shown]!.Chosen;
                ShowChoices(shown, selected >= CandidatePicker.PageSize ? CandidatePicker.PageSize : 0, now);
            }
            else
            {
                clips[shown]!.Skip();
                omit |= 1 << shown;
                candidate = ++epoch;
            }
        }
    }

    // The local result keeps a reason per attempt, never scores or images.
    private static string Describe(Issue issue) => issue switch
    {
        Issue.Interrupted => "画面中断",
        Issue.Still => "未找到明显变化",
        Issue.Isolated => "变化画面不连续",
        Issue.Together => "双眼变化很相似",
        Issue.Multiple => "有多次变化",
        Issue.Opposite => "方向与提示不符",
        Issue.Timing => "变化在提示边缘",
        Issue.Return => "未看清回睁",
        Issue.Omitted => "已排除",
        _ => ""
    };

    internal string Detail(Intent intent)
    {
        lock (gate)
        {
            if (page != Page.Done || reviewed == 0 || (included & (1 << (int)intent)) != 0) return "";
            var lines = new List<string>(2);
            for (int i=0; i<Total; i++)
                if (At(i) == intent && summaries[i] != Issue.None)
                    lines.Add($"第 {i+1} 段　{Describe(summaries[i])}");
            return string.Join("\n",lines);
        }
    }

    // Mirror only the three visible statuses and visible reasons. When
    // either attempt paired, the other attempt's status stays private.
    internal string? VisibleResult()
    {
        lock (gate)
        {
            if (page != Page.Done || reviewed == 0 || !Clear) return null;
            string Field(Intent side)
            {
                int bit = 1 << (int)side;
                if ((included & bit) != 0) return "Paired";
                var reasons = new List<Issue>(2);
                for (int i=0; i<Total; i++)
                    if (At(i) == side) reasons.Add(summaries[i]);
                if (reasons.Count != 2 || reasons.Any(r => Describe(r).Length == 0))
                    throw new InvalidDataException("Invalid result");
                return ((reviewed & bit) != 0 ? "Check:" : "Excluded:") + string.Join(",",reasons);
            }
            return $"RESULT LEFT={Field(Intent.Left)} RIGHT={Field(Intent.Right)} NATURAL={Field(Intent.None)}";
        }
    }

    internal bool Confirm(bool agree)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Page.Review || now-began < 500_000) return false;
            try
            {
                for (int i=0; i<Total; i++)
                {
                    var row = clips[i]!;
                    if (agree && row.Intention != Intent.None && !row.Exclusion.HasValue && row.Chosen < 0)
                        throw new InvalidDataException("Missing explicit choice");
                    var decision = row.Confirm(agree).Result;
                    int role = (int)row.Intention;
                    if (agree && !row.Exclusion.HasValue) reviewed |= 1 << role;
                    if (agree) summaries[i] = row.Problem;
                    if (decision == Disposition.Included)
                    {
                        if (!agree || row.Label is not { } label || label.Confirmed != row.Intention ||
                            label.Source != row.SelectedTicket || !Contract.ValidImage(row.Selected))
                            throw new InvalidDataException("Selection");
                        included |= 1 << role;
                        if (!Entry.Claimed)
                        {
                            FixtureSource?.Invoke(label.Confirmed,label.Source.Source);
                            FixtureMatched++;
                        }
                    }
                    else if (!Entry.Claimed) FixtureProblem?.Invoke($"DRAWN_SKIP trial={i} issue={row.Problem}");
                }
                Go(Page.Done, now);
                return true;
            }
            catch
            {
                StopCore(now, true);
                throw;
            }
            finally { ClearClips(); }
        }
    }

    private void ClearClips()
    {
        foreach (var row in clips) row?.Dispose();
        Array.Clear(clips);
        ForgetTarget();
        last = default;
        interruption = "";
        omit = 0;
        offset = 0;
    }

    private void StopCore(long now, bool failed)
    {
        ClearClips();
        included = reviewed = 0;
        FixtureMatched = 0;
        Array.Clear(summaries);
        Go(failed || page == Page.Fault ? Page.Fault : Page.Stopped, now);
    }

    internal void Stop()
    {
        lock (gate) StopCore(clock(), false);
    }

    public void Dispose()
    {
        lock (gate)
        {
            StopCore(clock(), false);
            disposed = true;
        }
    }
}
