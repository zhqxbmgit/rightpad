using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

internal enum Stage
{
    Welcome, Between, Preview, Settle, Cue, Relax, Releasing, Pick, Review, Training,
    ExamReady, Ranking, Trained, LampPreview, Lighting, Finishing, ConfirmSave, Done, Stopped, Fault
}

internal readonly record struct View(Stage Stage, long Began, long Now, long Token, int Index,
    long Remaining, bool Stable, int Offers, int Offset, int Pass, bool Exam, Method? Winner, string Reason,
    Light Light, bool Notice, Screen? Check, bool AllowLights, CrossCheck Control)
{
    internal bool Preview => Stage is Stage.Preview or Stage.LampPreview;
    internal bool Running => Stage is Stage.Settle or Stage.Cue or Stage.Relax;
    internal bool Live => Running || Preview || Stage == Stage.Lighting;
    internal bool Ended => Stage is Stage.Stopped or Stage.Fault or Stage.Done;
    internal bool Ready => Now-Began >= 500_000;
    internal Prompt Question => Exam && (uint)Index<Prompt.Schedule.Length ? Prompt.Schedule[Index] : default;
    internal Intent Target => Exam ? Question.Side : (uint)Index < Lesson.Count ? Lesson.At(Index) : Intent.None;
    internal int Seconds => (int)Math.Ceiling(Remaining / 1e6);
}

internal delegate Task Capture(FitRun run, bool lighting, CancellationToken token);

internal sealed partial class FitRun : IDisposable
{
    internal const long PreviewLimit = 60_000_000, CollectLimit = 300_000_000,
        ReviewLimit = 240_000_000, LampLimit = 60_000_000, HeartbeatLimit = 500_000;
    private readonly object gate = new();
    private readonly EyeAlignment alignment = new();
    private readonly float[] preview = new float[EyeCrop.Pair];
    private readonly Signals signals = new();
    private readonly Func<long> clock;
    private readonly bool allowLights;
    private readonly Capture capture;
    private readonly Demonstrations demos=new();
    private readonly Comparison exam=new();
    private Clip? clip;
    private FitProduct[]? variants;
    private Method? winner;
    internal bool Exam { get; private set; }
    internal bool Paused { get { lock (gate) return page==Stage.Pick; } }
    private int index, pass;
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
    private int offset, stable;
    private string reason = "";
    private Ticket last, accepted;
    private Anchor? origin, recent;
    private bool disposed, predicting, replaying;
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
    internal Action<TrainingSet[]>? InspectDrawing { private get; set; }
    internal Action<Comparison.Report[]>? InspectScores { private get; set; }
    internal Action<long,long,bool>? InspectTime { private get; set; }
    internal Action<Ticket,Light,long>? InspectSignal { private get; set; }
    internal int FixtureStarts => !Host.Claimed ? signals.Starts : throw new InvalidOperationException();
    internal bool Clear
    {
        get
        {
            lock (gate) return Settled && product == null && candidate == null && variants==null && demos.Empty && exam.Empty && clip==null && signals.State.Side == Intent.None &&
                preview.AsSpan().IndexOfAnyExcept(0f) < 0 && origin == null && recent == null &&
                accepted == default && last == default && alignment.Empty;
        }
    }

    internal FitRun(Capture capture, bool allowLights, Func<long>? testClock = null,
        int rounds = 1, Vault? saveTo = null, PersonalModel? loaded = null)
    {
        if (Host.Claimed && testClock != null) throw new InvalidOperationException("Invalid clock");
        if (rounds is < 1 or > TrainingSet.MaxRounds || !allowLights ||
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
        Stage.Pick => Math.Min(start+CollectLimit,began+PreviewLimit)-now,
        Stage.Review => reviewStart + ReviewLimit - now,
        Stage.Between or Stage.ExamReady or Stage.Trained or Stage.ConfirmSave => began + 120_000_000 - now,
        Stage.Done when candidate != null => began + 120_000_000 - now,
        Stage.LampPreview => began + PreviewLimit - now,
        Stage.Lighting => began + LampLimit - now,
        Stage.Ranking => began + 60_000_000 - now,
        Stage.Training => began + 280_000_000 - now,
        Stage.Releasing or Stage.Finishing => began + 20_000_000 - now,
        _ => long.MaxValue
    };

    private View SnapshotAt(long now)
    {
        bool pick = page == Stage.Pick;
        return new(page, began, now, token, index,
            Math.Clamp(Remaining(now), 0, ReviewLimit), Preview && Stable,
            pick ? clip!.Offers : 0, offset, pass, Exam, winner,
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
        Drop();
        if (variants!=null) foreach (var variant in variants) variant.Dispose();
        variants=null;
        demos.Dispose();
        if(!replaying) exam.Dispose();
        winner=null;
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
        else if (Running && (accepted != default ? !accepted.Current(now) : now-confirmed>350_000))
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
                    clip!.Prompt(now);
                    Move(Stage.Cue, now);
                    break;
                case Stage.Cue when now-began >= (Exam ? Prompt.Schedule[index].Length : Lesson.Cue):
                    clip!.Release(now);
                    Move(Stage.Relax, now);
                    break;
                case Stage.Relax when now-began >= (Exam ? 1_250_000 : Lesson.Relax):
                    if (Exam && Prompt.Schedule[index].Kind==TaskKind.Twice && pass==1)
                    {
                        pass=2;
                        clip!.Prompt(now);
                        Move(Stage.Cue,now);
                    }
                    else Advance(now);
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
            try
            {
                try { if (!stop.IsCancellationRequested) await capture(this,lamps,stop); }
                catch (OperationCanceledException ex) when (stop.IsCancellationRequested && ex.CancellationToken == stop) { }
                FitProduct[] batch;
                CancellationToken rank;
                lock(gate)
                {
                    if(lamps) ReleaseModel();
                    long now=Check();
                    if(Ended) return;
                    if(!stop.IsCancellationRequested) throw new EndOfStreamException();
                    if(lamps && page==Stage.Finishing) { Move(Stage.Done,now); return; }
                    if(lamps || page!=Stage.Releasing) throw new InvalidOperationException("Release state");
                    if(!Exam) { reviewStart=now; Move(Stage.Review,now); return; }
                    if(!exam.Complete)
                    {
                        Decline(now,"有必需的检查动作被跳过，本场无法比较");
                        return;
                    }
                    cancel.Dispose();
                    cancel=new();
                    rank=cancel.Token;
                    batch=variants!;
                    variants=null;
                    replaying=true;
                    Move(Stage.Ranking,now);
                }
                FitProduct? keep=null;
                try
                {
                    var rows=exam.Replay(batch,rank);
                    if (!Host.Claimed) InspectScores?.Invoke(rows);
                    var pick=Comparison.Recommend(rows);
                    lock(gate)
                    {
                        long now=Check();
                        if(page!=Stage.Ranking || rank.IsCancellationRequested) return;
                        if(pick==null)
                        {
                            Decline(now,"本场没有合适的方案，已取消试灯和保存");
                            return;
                        }
                        winner=pick.Method;
                        product=keep=batch[(int)pick.Method];
                        check=keep.Check;
                        candidate=keep.Take();
                        Move(Stage.Trained,now);
                    }
                }
                finally
                {
                    foreach (var item in batch) if(item!=keep) item.Dispose();
                    lock(gate) { exam.Dispose(); replaying=false; }
                }
            }
            catch (Exception ex)
            {
                lock (gate)
                {
                    if (ex is OperationCanceledException && page==Stage.Stopped) return;
                    if (!Host.Claimed) Console.WriteLine(ex);
                    StopAt(clock(),true);
                }
            }
        });
    }

    private void Decline(long now,string message)
    {
        shortage=message;
        if(variants!=null) foreach(var item in variants) item.Dispose();
        variants=null;
        if(!replaying) exam.Dispose();
        Move(Stage.Done,now);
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
                Segment(now);
            }
            else Move(Stage.Lighting,now);
            return true;
        }
    }


    private void Drop()
    {
        clip?.Dispose();
        clip=null;
        offset=0;
    }

    private void Segment(long now)
    {
        Drop();
        confirmed=now;
        accepted=default;
        pass=1;
        clip=new();
        Move(Stage.Settle,now);
    }

    private void Next(long now)
    {
        Drop();
        if (++index == (Exam ? Prompt.Schedule.Length : Lesson.Count))
        {
            ClearTarget();
            Move(Stage.Releasing,now);
            cancel!.Cancel();
        }
        else Segment(now);
    }

    private void Advance(long now, bool skip = false, string lost = "")
    {
        if (lost.Length != 0)
        {
            Drop();
            ResetPreview(now,lost+"，请重新确认本段");
            return;
        }
        if(skip) { Next(now); return; }
        Intent side=Exam ? Prompt.Schedule[index].Side : Lesson.At(index);
        bool valid=clip!.Seal(side,Exam);
        if(Exam)
        {
            if(!valid)
            {
                Drop();
                ResetPreview(now,"这段画面有中断，请重新确认");
                return;
            }
            exam.Add(index,clip);
            clip=null;
        }
        else if (valid && side==Intent.None) demos.Include(clip.Select(Round,index,-1));
        else
        {
            alignment.Reset();
            accepted=default;
            Move(Stage.Pick,now);
            return;
        }
        Next(now);
    }

    internal void PauseOrSkip(long shown, bool skip)
    {
        lock (gate)
        {
            long now = Check();
            if (token != shown) return;
            if(page==Stage.Pick && !skip && now-began>=500_000) { Segment(now); return; }
            if (!Running && !(page==Stage.Preview && reason.Length>0 && skip)) return;
            if (skip)
            {
                if(now-began<500_000) return;
                if(page==Stage.Preview)
                {
                    Next(now);
                    if(page!=Stage.Releasing) { Drop(); ResetPreview(now,"已跳过，请确认下一段"); }
                }
                else Advance(now,skip:true);
            }
            else
            {
                Drop();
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

    internal bool CopyOption(long shown, int slot, Span<float> pixels)
    {
        lock (gate)
        {
            pixels.Clear();
            return page == Stage.Pick && shown == token && (uint)slot < CandidatePicker.PageSize &&
                clip!.Copy(offset+slot,pixels);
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
                if ((uint)number >= CandidatePicker.PageSize || offset+number>=clip!.Offers) return false;
                demos.Include(clip.Select(Round,index,offset+number));
            }
            Next(now);
            return true;
        }
    }

    internal void More(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page == Stage.Pick && token == shown && now-began >= 500_000 &&
                clip!.Offers > CandidatePicker.PageSize)
            {
                offset = offset == 0 ? CandidatePicker.PageSize : 0;
                Move(Stage.Pick,now);
            }
        }
    }


    internal (int Left,int Right,int Natural,bool Enough) Counts()
    {
        lock(gate) return (demos.Kept(Intent.Left),demos.Kept(Intent.Right),demos.Kept(Intent.None),demos.Enough);
    }

    internal bool Train(long shown)
    {
        lock(gate)
        {
            long now=Check();
            if(page!=Stage.Review || shown!=token || now-began<500_000 ||
                !work.IsCompletedSuccessfully || !demos.Enough) return false;
            cancel?.Dispose();
            cancel=new();
            var stop=cancel.Token;
            pass=1;
            Move(Stage.Training,now);
            TrainingSet[] sets;
            try { sets=demos.Split(); }
            catch { StopAt(now,true); return false; }
            work=Task.Run(async () =>
            {
                var models=new List<FitProduct>();
                try
                {
                    if(!Host.Claimed) InspectDrawing?.Invoke(sets);
                    foreach(var set in sets)
                    {
                        lock(gate)
                        {
                            Check();
                            if(page!=Stage.Training || stop.IsCancellationRequested) return;
                            pass=models.Count+1;
                        }
                        models.Add(await Trainer.Fit(set,stop,retain:CanSave));
                    }
                    lock(gate)
                    {
                        long when=Check();
                        if(page!=Stage.Training || stop.IsCancellationRequested) return;
                        variants=models.ToArray();
                        models.Clear();
                        Move(Stage.ExamReady,when);
                    }
                }
                catch(Exception ex)
                {
                    lock(gate)
                    {
                        if(!stop.IsCancellationRequested)
                        {
                            if (!Host.Claimed) Console.WriteLine(ex);
                            StopAt(clock(),true);
                        }
                    }
                }
                finally
                {
                    foreach(var set in sets) set.Dispose();
                    foreach(var model in models) model.Dispose();
                }
            });
            return true;
        }
    }

    internal bool StartExam(long shown)
    {
        lock(gate)
        {
            long now=Check();
            if(page!=Stage.ExamReady || token!=shown || now-began<500_000 ||
                !work.IsCompletedSuccessfully || variants?.Length!=3) return false;
            index=0;
            Exam=true;
            start=now;
            ResetPreview(now,"");
            BeginWorker(false);
            return true;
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
