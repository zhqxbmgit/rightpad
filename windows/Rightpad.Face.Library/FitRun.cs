using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

internal enum Stage
{
    Welcome, Between, Preview, Settle, Cue, Relax, Releasing, Pick, Review, Training,
    Trained, LampPreview, Lighting, Finishing, ConfirmSave, Done, Stopped, Fault
}

internal readonly record struct View(Stage Stage, long Began, long Now, long Token, int Index,
    long Remaining, bool Stable, int Offers, int Offset, int Chosen, string Reason,
    Light Light, bool Notice, Screen? Check, bool AllowLights, CrossCheck Control)
{
    internal bool Preview => Stage is Stage.Preview or Stage.LampPreview;
    internal bool Running => Stage is Stage.Settle or Stage.Cue or Stage.Relax;
    internal bool Live => Running || Preview || Stage == Stage.Lighting;
    internal bool Ended => Stage is Stage.Stopped or Stage.Fault or Stage.Done;
    internal bool Ready => Now-Began >= 500_000;
    internal Intent Target => (uint)Index < Lesson.Count ? Lesson.At(Index) : Intent.None;
    internal int Seconds => (int)Math.Ceiling(Remaining / 1e6);
}

internal delegate Task Capture(FitRun run, bool lighting, CancellationToken token);

internal sealed partial class FitRun : IDisposable
{
    internal const long PreviewLimit = 60_000_000, CollectLimit = 180_000_000,
        ReviewLimit = 240_000_000, LampLimit = 60_000_000, HeartbeatLimit = 500_000;
    private readonly object gate = new();
    private readonly EyeAlignment alignment = new();
    private readonly float[] preview = new float[EyeCrop.Pair];
    private readonly Signals signals = new();
    private readonly Func<long> clock;
    private readonly bool allowLights;
    private readonly Capture capture;
    private Lesson lesson = new();
    private TrainingSet? pooled = new();
    private readonly Vault? library;
    private VerifiedGraph? candidate;
    internal int Round { get; private set; } = 1;
    internal int RoundLimit { get; }
    internal bool CanExtend => Round < RoundLimit;
    internal bool CanSave => library != null;
    internal bool Standalone { get; }
    internal bool? Saved { get; private set; }
    internal bool Pending { get { lock (gate) return candidate != null; } }
    private readonly Timer? watchdog;
    private CancellationTokenSource? cancel;
    private Task work = Task.CompletedTask;
    private Stage page;
    private long began, heartbeat, token, seen, start, reviewStart, confirmed, stableSince;
    private int selected, offset, stable;
    private string reason = "";
    private Ticket last, accepted;
    private Anchor? origin, recent;
    private bool disposed, predicting;
    private FitProduct? product;
    private Screen? check;
    private string? shortage;
    internal string? Shortage { get { lock (gate) return shortage; } }
    private bool Preview => page is Stage.Preview or Stage.LampPreview;
    private bool Running => page is Stage.Settle or Stage.Cue or Stage.Relax;
    private bool Live => Running || Preview || page == Stage.Lighting;
    private bool Ended => page is Stage.Stopped or Stage.Fault || page == Stage.Done && candidate == null;
    private bool Stable => stable >= 3 && accepted == last && accepted.ArrivalUs-stableSince >= 250_000;
    internal bool Settled { get { lock (gate) return work.IsCompleted; } }
    internal Action<TrainingSet>? InspectDrawing { private get; set; }
    internal Action<long,long,bool>? InspectTime { private get; set; }
    internal Action<Ticket,Light,long>? InspectSignal { private get; set; }
    internal int FixtureStarts => !Host.Claimed ? signals.Starts : throw new InvalidOperationException();
    internal bool Clear
    {
        get
        {
            lock (gate) return Settled && product == null && candidate == null && (pooled == null || pooled.Empty) && lesson.Empty && signals.State.Side == Intent.None &&
                preview.AsSpan().IndexOfAnyExcept(0f) < 0 && origin == null && recent == null &&
                accepted == default && last == default && alignment.Empty;
        }
    }

    internal FitRun(Capture capture, bool allowLights, Func<long>? testClock = null,
        int rounds = 1, Vault? saveTo = null, PersonalModel? loaded = null)
    {
        if (Host.Claimed && testClock != null) throw new InvalidOperationException("Invalid clock");
        if (rounds is < 1 or > TrainingSet.MaxRounds || saveTo != null && !allowLights ||
            loaded != null && (saveTo != null || !allowLights || rounds != 1) ||
            Host.Claimed && (rounds != Host.Rounds || allowLights != Host.LightsAllowed ||
                (saveTo != null) != Host.AllowSave || (loaded != null) != (Host.Mode == Use.Lamps)))
            throw new InvalidOperationException("Session scope");
        RoundLimit = rounds;
        library = saveTo;
        Standalone = loaded != null;
        if (loaded != null) product = new(loaded,Screen.Weak,CrossCheck.Unavailable);
        this.capture = capture;
        this.allowLights = allowLights;
        clock = testClock ?? (() => Time.Now);
        if (testClock == null) watchdog = new Timer(_ => Protect(), null, Timeout.Infinite, Timeout.Infinite);
    }

    private long Remaining(long now) => page switch
    {
        Stage.Preview => Math.Min(start + CollectLimit, began + PreviewLimit) - now,
        Stage.Settle or Stage.Cue or Stage.Relax => start + CollectLimit - now,
        Stage.Pick or Stage.Review => reviewStart + ReviewLimit - now,
        Stage.Between or Stage.Trained or Stage.ConfirmSave => began + 120_000_000 - now,
        Stage.Done when candidate != null => began + 120_000_000 - now,
        Stage.LampPreview => began + PreviewLimit - now,
        Stage.Lighting => began + LampLimit - now,
        Stage.Training => began + 100_000_000 - now,
        Stage.Releasing or Stage.Finishing => began + 20_000_000 - now,
        _ => long.MaxValue
    };

    private View SnapshotAt(long now)
    {
        bool pick = page == Stage.Pick;
        return new(page, began, now, token, pick ? selected : lesson.Index,
            Math.Clamp(Remaining(now), 0, ReviewLimit), Preview && Stable,
            pick ? lesson.Row(selected).Offers : 0, offset, pick ? lesson.Row(selected).Chosen : -1,
            reason, signals.State, signals.Notice, check, allowLights, product?.Control ?? CrossCheck.Unavailable);
    }
    internal View Snapshot { get { lock (gate) return SnapshotAt(clock()); } }

    private void Move(Stage next, long now)
    {
        token++;
        page = next;
        began = now;
    }

    private void ClearTarget()
    {
        Array.Clear(preview);
        alignment.Reset();
        origin = recent = null;
        accepted = last = default;
        stable = 0;
        confirmed = stableSince = 0;
    }

    private void ResetPreview(long now, string note)
    {
        ClearTarget();
        reason = note;
        Move(Stage.Preview, now);
    }

    private void ReleaseModel()
    {
        product?.Dispose();
        product = null;
    }

    private void StopAt(long now, bool failed = false)
    {
        Move(failed || page == Stage.Fault ? Stage.Fault : Stage.Stopped, now);
        ClearTarget();
        lesson.Dispose();
        pooled?.Dispose();
        pooled = null;
        candidate?.Dispose();
        candidate = null;
        signals.Stop();
        check = null;
        shortage = null;
        reason = "";
        cancel?.Cancel();
        // If a worker is currently using the model, that worker releases
        // it in its finally block. The stop path never waits for an inference.
        if (!predicting) ReleaseModel();
    }
    internal void Stop() { lock (gate) StopAt(clock()); }

    private long Check()
    {
        long now = clock();
        if (page == Stage.Welcome || Ended) return now;
        if (now < seen || now-heartbeat >= HeartbeatLimit)
        {
            StopAt(now);
            return now;
        }
        seen = now;
        if (Remaining(now) <= 0)
        {
            if (page == Stage.Lighting) FinishLights(now);
            else StopAt(now);
            return now;
        }
        if (Preview && accepted != default && !accepted.Current(now)) InvalidatePreview();
        else if (Running && accepted != default && !accepted.Current(now))
            Advance(now, lost:"画面更新超时");
        else if (page == Stage.Lighting) signals.Poll(now);
        return now;
    }

    private void Protect()
    {
        lock (gate) { if (!disposed) Check(); }
    }

    private void InvalidatePreview()
    {
        if (stable > 0) token++;
        Array.Clear(preview);
        alignment.Reset();
        origin = recent = null;
        accepted = default;
        stable = 0;
    }

    internal View Pulse(Span<float> display = default)
    {
        lock (gate)
        {
            long now = Check();
            heartbeat = now;
            switch(page)
            {
                case Stage.Settle when now-began >= Lesson.Settle:
                    lesson.Prompt(now);
                    Move(Stage.Cue, now);
                    break;
                case Stage.Cue when now-began >= Lesson.Cue:
                    lesson.Release(now);
                    Move(Stage.Relax, now);
                    break;
                case Stage.Relax when now-began >= Lesson.Relax:
                    Advance(now);
                    break;
            }
            display.Clear();
            if (Preview && Stable && !display.IsEmpty) preview.CopyTo(display);
            return SnapshotAt(now);
        }
    }

    private void BeginWorker(bool lamps)
    {
        if (!work.IsCompleted) throw new InvalidOperationException("Overlapping work");
        cancel?.Dispose();
        cancel = new();
        var stop = cancel.Token;
        work = Task.Run(async () =>
        {
            Exception? failure = null;
            try { if (!stop.IsCancellationRequested) await capture(this,lamps,stop); }
            catch (OperationCanceledException ex) when (stop.IsCancellationRequested && ex.CancellationToken == stop) { }
            catch (Exception ex) { failure = ex; }
            lock (gate)
            {
                if (lamps) ReleaseModel();
                long now = Check();
                if (failure != null || Live)
                {
                    if (!Host.Claimed && failure != null) Console.WriteLine(failure);
                    StopAt(now,true);
                }
                else if (!Ended)
                {
                    try
                    {
                        // A completed Task alone is not permission to review.
                        // The run must have actively requested the correct shutdown.
                        if (lamps && page == Stage.Finishing) Move(Stage.Done,now);
                        else if (!lamps && page == Stage.Releasing)
                        {
                            lesson.Prepare();
                            reviewStart = now;
                            NextChoice(now);
                        }
                        else StopAt(now,true);
                    }
                    catch (Exception ex)
                    {
                        if (!Host.Claimed) Console.WriteLine(ex);
                        StopAt(now,true);
                    }
                }
            }
        });
    }

    internal bool Begin()
    {
        lock (gate)
        {
            if (page != Stage.Welcome || disposed) return false;
            seen = heartbeat = start = clock();
            if (Standalone) Move(Stage.LampPreview,start);
            else ResetPreview(start,"");
            watchdog?.Change(20,20);
            BeginWorker(Standalone);
            return true;
        }
    }

    internal bool ConfirmPreview(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (!Preview || token != shown || !Stable || !accepted.Current(now) || recent == null) return false;
            confirmed = now;
            reason = "";
            origin = recent;
            stable = 0;
            alignment.Reset();
            Array.Clear(preview);
            if (page == Stage.Preview)
            {
                lesson.Start(now);
                Move(Stage.Settle,now);
            }
            else Move(Stage.Lighting,now);
            return true;
        }
    }

    private void Advance(long now, bool skip = false, string lost = "")
    {
        lesson.Advance(now,skip,lost.Length != 0);
        if (lesson.Index == Lesson.Count)
        {
            ClearTarget();
            Move(Stage.Releasing,now);
            cancel!.Cancel();
        }
        else if (lost.Length != 0) ResetPreview(now,lost);
        else
        {
            lesson.Start(now);
            Move(Stage.Settle,now);
        }
    }

    internal void PauseOrSkip(long shown, bool skip)
    {
        lock (gate)
        {
            long now = Check();
            if (!Running || token != shown) return;
            if (skip)
            {
                if (page != Stage.Settle || now-began >= 500_000) Advance(now,skip:true);
            }
            else
            {
                lesson.Retry();
                ResetPreview(now,"已暂停，本段可以重新开始");
            }
        }
    }

    internal void Finish(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page == Stage.Lighting && shown == token) FinishLights(now);
        }
    }

    private void FinishLights(long now)
    {
        signals.Stop();
        ClearTarget();
        Move(Stage.Finishing,now);
        cancel!.Cancel();
    }

    private void NextChoice(long now)
    {
        offset = 0;
        selected = lesson.Next();
        Move(selected == Lesson.Count ? Stage.Review : Stage.Pick,now);
    }

    internal bool CopyOption(long shown, int slot, Span<float> pixels)
    {
        lock (gate)
        {
            pixels.Clear();
            return page == Stage.Pick && shown == token && (uint)slot < CandidatePicker.PageSize &&
                lesson.Row(selected).Copy(offset+slot,pixels);
        }
    }

    internal bool Choose(long shown, int? slot)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Pick || shown != token || now-began < 500_000) return false;
            if (slot is int number)
            {
                if ((uint)number >= CandidatePicker.PageSize || !lesson.Row(selected).Choose(offset+number)) return false;
            }
            else lesson.Omit(selected);
            NextChoice(now);
            return true;
        }
    }

    internal void More(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page == Stage.Pick && token == shown && now-began >= 500_000 &&
                lesson.Row(selected).Offers > CandidatePicker.PageSize)
            {
                offset = offset == 0 ? CandidatePicker.PageSize : 0;
                Move(Stage.Pick,now);
            }
        }
    }

    internal (bool Active, string Text) Review(int i)
    {
        lock (gate)
        {
            if (page != Stage.Review) return (false, "");
            var row = lesson.Row(i);
            return row.Exclusion switch
            {
                Disposition.Interrupted => (false, "中断 · 已跳过"),
                Disposition.Unclear => (false, "无图 · 已跳过"),
                not null => (false,"已跳过"),
                _ => (true,row.Intention == Intent.None ? "保留 · 点此跳过" : $"第 {row.Chosen+1} 组 · 可重选")
            };
        }
    }

    internal (int Left, int Right, int Natural, bool Enough) Counts()
    {
        lock (gate)
        {
            if (page != Stage.Review || pooled == null) return default;
            int Count(Intent side) => lesson.Kept(side)+pooled.Kept(side);
            int left = Count(Intent.Left), right = Count(Intent.Right), natural = Count(Intent.None);
            return (left,right,natural,lesson.Complete && left >= 4 && right >= 4 && natural >= 2);
        }
    }

    internal void Edit(long shown, int i)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Review || shown != token || now-began < 500_000 ||
                (uint)i >= Lesson.Count || lesson.Row(i).Exclusion != null) return;
            if (Lesson.At(i) == Intent.None)
            {
                lesson.Omit(i);
                token++;
            }
            else
            {
                selected = i;
                offset = lesson.Row(i).Chosen >= CandidatePicker.PageSize ? CandidatePicker.PageSize : 0;
                Move(Stage.Pick, now);
            }
        }
    }

    internal bool Train(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Review || shown != token || now-began < 500_000 ||
                !work.IsCompletedSuccessfully) return false;
            var totals = Counts();
            if (!totals.Enough)
            {
                var missing = new List<string>();
                if (totals.Left < 4) missing.Add("左眼");
                if (totals.Right < 4) missing.Add("右眼");
                if (totals.Natural < 2) missing.Add("自然观看");
                shortage = string.Join("、",missing);
                lesson.Dispose();
                pooled?.Dispose();
                pooled = null;
                Move(Stage.Done,now);
                return false;
            }
            try
            {
                cancel?.Dispose();
                cancel = new();
                var stop = cancel.Token;
                var batch = pooled!;
                lesson.AppendTo(batch);
                if (!batch.Freeze()) throw new InvalidDataException("Insufficient events");
                Move(Stage.Training,now);
                work = Task.Run(async () =>
                {
                    FitProduct? ready = null;
                    try
                    {
                        if (!Host.Claimed) InspectDrawing?.Invoke(batch);
                        ready = await Trainer.Fit(batch,stop,retain:CanSave);
                        lock (gate)
                        {
                            long when = Check();
                            if (page != Stage.Training || stop.IsCancellationRequested) return;
                            check = ready.Check;
                            if (allowLights)
                            {
                                candidate = ready.Take();
                                product = ready;
                                ready = null;
                                Move(Stage.Trained,when);
                            }
                            else Move(Stage.Done,when);
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (gate)
                        {
                            if (!stop.IsCancellationRequested)
                            {
                                if (!Host.Claimed) Console.WriteLine(ex);
                                StopAt(clock(),true);
                            }
                        }
                    }
                    finally { ready?.Dispose(); batch.Dispose(); }
                });
                // Only the worker owns these pixels until Trainer's finally.
                pooled = null;
                return true;
            }
            catch { StopAt(now,true); return false; }
        }
    }

    internal bool StartLampPreview(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Trained || token != shown || now-began < 500_000 ||
                !allowLights || product == null || !work.IsCompletedSuccessfully) return false;
            ClearTarget();
            reason = "";
            Move(Stage.LampPreview,now);
            BeginWorker(true);
            return true;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            StopAt(clock());
        }
        watchdog?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        work.GetAwaiter().GetResult();
        cancel?.Dispose();
        ReleaseModel();
    }
}
