#if !RETAIN_LESSON
using Rightpad.Face.TcnLibrary;
#endif
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

internal enum Step { Ready, Preview, Lights, Releasing, Offer, Confirm, Saving, Done, Failed, Stopped }
internal readonly record struct Report(int Left, int Right, int Frames, int Losses, int Checked, int Matched);

// UI thread owns navigation. The source owns feed calls and must complete only
// after its resources have been released. There is no device implementation here.
#if RETAIN_LESSON
internal sealed partial class Trial : IDisposable
#else
internal sealed class Trial : IDisposable
#endif
{
    internal delegate Task Stream(Session lights, CancellationToken stop);
#if !RETAIN_LESSON
    private readonly Host host = Host.Current;
#endif
    private readonly CancellationTokenSource stopped = new(), finish = new();
    private readonly Func<long> now;
    private readonly Timer? watchdog;
#if !RETAIN_LESSON
    private readonly Network network;
#endif
    private readonly Session lamps;
#if !RETAIN_LESSON
    private readonly Frozen? candidate;
    private readonly Review? review;
#endif
    private Task? source;
#if !RETAIN_LESSON
    private Task<Vault.Version>? write;
    private Vault? vault;
#endif
    private bool disposed, released;
    private long began, heartbeat;
    private View shown;
    private Report? report;
    internal Step Page { get; private set; }
    internal long Serial { get; private set; }
#if !RETAIN_LESSON
    internal Vault.Version? Current { get; private set; }
    internal Vault.Version? Saved { get; private set; }
#endif
    internal string Failure { get; private set; } = "";
#if !RETAIN_LESSON
    internal bool Loaded => host.Purpose == Use.Lamps;
#endif
    internal int Left => report?.Left ?? 0;
    internal int Right => report?.Right ?? 0;
#if !RETAIN_LESSON
    internal bool Clean => released && lamps.Empty && (candidate?.Cleared ?? true) &&
        (source?.IsCompleted ?? true) && (write?.IsCompleted ?? true);
    internal string CheckText => review == null ? "仅加载本机当前版，本次不会训练或修改模型。" :
        review.CheckClips == 0 ? "本次没有完整的独立检查片段，请以实际手感为准。" :
        $"独立检查符合提示 {review.NewClean} / {review.CheckClips} 项。请以实际手感为准。";
    internal string Notice => review?.New[(int)Cue.Watch] == 5 || review?.New[(int)Cue.Blink] == 5 ?
        "观看或眨眼时有亮灯，请留意误触。" : CheckText;

    internal Trial(Network model, Frozen? keep, Review? review, Vault.Version? loaded = null)
    {
        if ((keep != null) != (host.Purpose == Use.Train) || (loaded != null) != Loaded ||
            (review == null) != Loaded || review?.Reason is > 0 || host.Purpose == Use.Manage || !model.Cpu.Empty)
            throw new InvalidOperationException("TCN role");
        network = model;
        candidate = keep;
        this.review = review;
        Current = loaded;
        now = LocalSession.NowUs;
        lamps = new Session(model.Cpu,now);
        began = heartbeat = now();
        if (Host.Claimed) watchdog = new Timer(_ => Watch(),null,Timeout.Infinite,Timeout.Infinite);
    }

    internal static Trial Load()
    {
        var (model,version) = new Vault().Current();
        try { return new Trial(model,null,null,version); }
        catch { model.Dispose(); throw; }
    }
#endif

    private void Watch()
    {
        long previous = Interlocked.Read(ref heartbeat);
        long elapsed = now() - previous;
        if (elapsed is < 0 or >= 500_000 && previous == Interlocked.Read(ref heartbeat)) Cancel();
    }

    private void Move(Step p)
    {
        Page = p;
        Serial++;
        began = now();
    }

    private bool Expired()
    {
        if (Page is Step.Stopped or Step.Failed or Step.Done) return false;
        long t = now();
        long delta = t - Interlocked.Read(ref heartbeat);
        long age = t - began;
#if RETAIN_LESSON
        return stopped.IsCancellationRequested || !Active || delta < 0 ||
#else
        return stopped.IsCancellationRequested || host != Host.Current || delta < 0 ||
#endif
            (Page != Step.Ready && delta >= 500_000) ||
            age < 0 || (Page is Step.Ready or Step.Offer or Step.Confirm && age >= 120_000_000) ||
            (Page is Step.Releasing or Step.Saving && age >= 25_000_000);
    }

    private void Cancel()
    {
        stopped.Cancel();
#if !RETAIN_LESSON
        candidate?.Dispose();
#endif
        try { finish.Cancel(); } catch (AggregateException) { /* Stop even if a source callback failed. */ }
        lamps.Stop();
    }

    private void ReleaseModel()
    {
        if (released) return;
        lamps.Dispose();
        network.Dispose();
        released = true;
    }

    internal void Stop(bool failed = false)
    {
        if (disposed) return;
        if (failed) Failure = Page switch
        {
            Step.Offer => "无法准备另存，请检查版本目录或是否已达到 64 版上限。",
            Step.Saving => "新版未能写入或通过核对。原有版本仍保留。",
            _ => "本次试灯未能正常结束，无法保存。"
        };
        Cancel();
        report = null;
        Move(failed ? Step.Failed : Step.Stopped);
        Reap();
    }

    private void Reap()
    {
#if RETAIN_LESSON
        if (source is { IsCompleted:false }) return;
#else
        if (source is { IsCompleted:false } || write is { IsCompleted:false }) return;
#endif
        if (source?.IsFaulted == true) _ = source.Exception;
#if !RETAIN_LESSON
        if (write?.IsFaulted == true) _ = write.Exception;
        if (write?.IsCompletedSuccessfully == true) Saved = write.Result;
#endif
        ReleaseModel();
#if !RETAIN_LESSON
        candidate?.Dispose();
#endif
    }

    internal View Refresh(Span<float> display)
    {
        display.Clear();
        if (Expired()) Stop();
        Interlocked.Exchange(ref heartbeat,now());
        try
        {
            if (Page is Step.Stopped or Step.Failed) { Reap(); return default; }
#if !RETAIN_LESSON
            if (Page == Step.Saving && write!.IsCompleted)
            {
                Saved = write.GetAwaiter().GetResult();
                candidate!.Dispose();
                Move(Step.Done);
            }
#endif
            if (Page is Step.Preview or Step.Lights)
            {
                if (source!.IsCompleted) throw new IOException("Early source exit");
                var next = lamps.Read(display,true);
                if (next.Token != shown.Token) Serial++;
                shown = next;
                if (shown.Stage == Stage.Stopped) Stop();
                else if (shown.Stage == Stage.Done && shown.Ready && lamps.Empty)
                {
                    Move(Step.Releasing);
                    finish.Cancel();
                }
                else return shown;
            }
            if (Page == Step.Releasing && source!.IsCompleted)
            {
                source.GetAwaiter().GetResult();
                if (stopped.IsCancellationRequested || lamps.Share(lamps.Read()) == null)
                    throw new InvalidDataException("Unsealed trial");
                var same = lamps.Same;
#if RETAIN_LESSON
                report = new(same.Sequence.Left,same.Sequence.Right,same.Frames,same.Losses,0,0);
                ReleaseModel();
                if (!lamps.Empty) throw new InvalidDataException("Live history");
                Move(Step.Done);
#else
                report = new(same.Sequence.Left,same.Sequence.Right,same.Frames,same.Losses,
                    review?.CheckClips ?? 0,review?.NewClean ?? 0);
                ReleaseModel();
                if (!lamps.Empty) throw new InvalidDataException("Live history");
                Move(candidate == null ? Step.Done : Step.Offer);
#endif
            }
        }
        catch { Stop(true); }
        return default;
    }

    internal bool CanClick => now() - began >= 500_000 && !stopped.IsCancellationRequested;
    internal Report? Click(long down, bool alternate, Stream open)
    {
#if RETAIN_LESSON
        if (disposed || Serial != down || !Active) return null;
#else
        if (disposed || Serial != down || host != Host.Current) return null;
#endif
        if (Expired()) { Stop(); return null; }
        if (!CanClick) return null;
        try
        {
            if (alternate)
            {
#if !RETAIN_LESSON
                if (Page == Step.Offer) { candidate!.Dispose(); Move(Step.Done); }
                else if (Page == Step.Confirm) { vault = null; Current = null; Move(Step.Offer); }
#endif
                return null;
            }
            switch (Page)
            {
                case Step.Ready:
                    if (!lamps.Start(lamps.Read())) throw new InvalidOperationException();
                    Interlocked.Exchange(ref heartbeat,now());
                    watchdog?.Change(50,50);
                    Move(Step.Preview);
                    source = Task.Run(() => open(lamps,finish.Token));
                    break;
                case Step.Preview:
                    if (lamps.Confirm(shown)) Move(Step.Lights);
                    break;
                case Step.Lights:
                    if (shown.Ready && shown.Stage == Stage.Lighting) lamps.Finish(shown);
                    break;
#if !RETAIN_LESSON
                case Step.Offer:
                    vault = new Vault();
                    Current = vault.PreviewSave();
                    Move(Step.Confirm);
                    break;
                case Step.Confirm:
                    Move(Step.Saving);
                    write = Task.Run(() => vault!.Save(candidate!,stopped.Token));
                    break;
#endif
                case Step.Done when Clean:
                    var result = report;
                    report = null;
                    return result;
            }
        }
        catch { Stop(true); }
        return null;
    }

#if !RETAIN_LESSON
#if TCN_FIXTURE
    internal Network FixtureModel => network;
    internal Frozen? FixtureCandidate => candidate;
#endif
#endif
    public void Dispose()
    {
        if (disposed) return;
        watchdog?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Stop();
        try { source?.GetAwaiter().GetResult(); } catch { }
#if !RETAIN_LESSON
        try { write?.GetAwaiter().GetResult(); } catch { }
#endif
        Reap();
        stopped.Dispose();
        finish.Dispose();
        disposed = true;
    }
}
