global using Guide = Rightpad.Face.PersonalFit.FitRun;
global using System.IO;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.GameCheck;

namespace Rightpad.Face.PersonalFit;

// Only AutoFit r3's lamp branch. The original preview, time limits, guard,
// transition fence and poll cadence are independent of the statistics.
internal enum Stage { Welcome, LampPreview, Lighting, Finishing, Done, Stopped, Fault }
internal readonly record struct View(Stage Stage, long Began, long Now, long Token,
    long Remaining, bool Stable, Light Light, bool Notice)
{
    internal bool Preview => Stage == Stage.LampPreview;
    internal bool Ended => Stage is Stage.Stopped or Stage.Fault or Stage.Done;
    internal bool Ready => Now-Began >= 500_000;
    internal int Seconds => (int)Math.Ceiling(Remaining / 1e6);
}

internal delegate Task Capture(FitRun run, bool lighting, CancellationToken token);
internal delegate Scores FixturePredict(ReadOnlySpan<float> pair);

internal sealed partial class FitRun : IDisposable
{
    internal const long PreviewLimit = 60_000_000, LampLimit = 60_000_000, HeartbeatLimit = 500_000;
    private readonly object gate = new();
    private readonly EyeAlignment alignment = new();
    private readonly float[] preview = new float[EyeCrop.Pair];
    private readonly Signals signals = new();
    private readonly Func<long> clock;
    private readonly Capture capture;
    private readonly FixturePredict? fixture;
    private readonly Timer? watchdog;
    private CancellationTokenSource? cancel;
    private Task work = Task.CompletedTask;
    private Stage page;
    private long began, heartbeat, token, seen, confirmed, stableSince;
    private int stable;
    private Ticket last, accepted;
    private Anchor? origin, recent;
    private bool disposed, predicting;
    private PersonalModel? product;
    private bool cleared=true;
    private bool Preview => page == Stage.LampPreview;
    private bool Live => Preview || page == Stage.Lighting;
    private bool Ended => page is Stage.Stopped or Stage.Fault or Stage.Done;
    private bool Stable => stable >= 3 && accepted == last && accepted.ArrivalUs-stableSince >= 250_000;
    internal bool Settled { get { lock (gate) return work.IsCompleted; } }
    internal readonly LampStats Stats=new();
    internal readonly SameView Comparison=new();
    internal bool Reportable=>Stats.Valid && Comparison.Valid && Clear;
    internal bool Clear
    {
        get
        {
            lock (gate) return Settled && !predicting && product == null && cleared && signals.State.Side == Intent.None &&
                preview.AsSpan().IndexOfAnyExcept(0f) < 0 && origin == null && recent == null &&
                accepted == default && last == default && alignment.Empty && Comparison.Empty;
        }
    }

    internal FitRun(Capture? offline=null, FixturePredict? predict=null, Func<long>? testClock=null)
    {
        if (PairWindow.Claimed ? offline!=null || predict!=null || testClock!=null :
            offline==null || predict==null || !PairWindow.Checking)
            throw new InvalidOperationException("Invalid lamp source");
        capture=offline ?? Device;
        fixture=predict;
        clock = testClock ?? (() => Time.Now);
        if (testClock == null) watchdog = new Timer(_ => Protect(), null, Timeout.Infinite, Timeout.Infinite);
    }

    private long Remaining(long now) => page switch
    {
        Stage.LampPreview => began + PreviewLimit - now,
        Stage.Lighting => began + LampLimit - now,
        Stage.Finishing => began + 20_000_000 - now,
        _ => long.MaxValue
    };

    private View SnapshotAt(long now) => new(page, began, now, token,
        Math.Clamp(Remaining(now), 0, 240_000_000), Preview && Stable, Comparison.Visible(signals.State), signals.Notice);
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

    private void ReleaseModel()
    {
        if (product == null) return;
        cleared &= product.Cleared;
        product.Dispose();
        product = null;
    }

    private void StopAt(long now, bool failed = false)
    {
        Move(failed || page == Stage.Fault ? Stage.Fault : Stage.Stopped, now);
        ClearTarget();
        signals.Stop();
        Comparison.Clear();
        cancel?.Cancel();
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
        else if (page == Stage.Lighting) signals.Poll(now);
        return now;
    }

    private void Protect()
    {
        lock (gate) { if (!disposed) Check(); }
    }

    private void InvalidatePreview()
    {
        Comparison.Reference.Clear();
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
            display.Clear();
            if (Preview && Stable && !display.IsEmpty) preview.CopyTo(display);
            if (page == Stage.Lighting)
            {
                Stats.Presented(signals.State.Side);
                Comparison.Present(signals.State);
            }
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
                lock(gate)
                {
                    ReleaseModel();
                    long now=Check();
                    if(Ended) return;
                    if(!stop.IsCancellationRequested || page!=Stage.Finishing) throw new EndOfStreamException();
                    Move(Stage.Done,now);
                }
            }
            catch (Exception ex)
            {
                lock(gate)
                {
                    if (ex is OperationCanceledException && page==Stage.Stopped) return;
                    if (PairWindow.Checking) Console.WriteLine(ex);
                    StopAt(clock(),true);
                }
            }
        });
    }

    // Only the explicit preview button opens the single-use read gate.
    // Do not put receiver I/O on the UI thread or in the frame loop.
    private async Task Device(FitRun run, bool lighting, CancellationToken stop)
    {
        if (!lighting || !PairWindow.Claimed || run!=this) throw new InvalidOperationException();
        var guard=new Protection(false);
        if(!Desktop.Available()) throw new InvalidOperationException();
        guard.Poll(true);
        stop.ThrowIfCancellationRequested();
        using var watch=CancellationTokenSource.CreateLinkedTokenSource(stop);
        var monitor=MonitorControl(guard,watch.Token);
        try
        {
            var loaded=Vision.Open();
            lock (gate)
            {
                if(stop.IsCancellationRequested || Ended) { loaded.Dispose(); return; }
                product=loaded;
            }
            await Source.Device(run,true,stop);
        }
        finally
        {
            watch.Cancel();
            await monitor;
            Vision.End();
        }
    }

    private async Task MonitorControl(Protection guard,CancellationToken token)
    {
        try
        {
            while (true)
            {
                await Task.Delay(250,token);
                if (!Desktop.Available()) throw new InvalidOperationException();
                guard.Poll(true);
            }
        }
        catch(OperationCanceledException) when (token.IsCancellationRequested) {}
        catch { lock(gate) { if (!Ended) StopAt(clock(),true); } }
    }

    internal bool Begin()
    {
        lock (gate)
        {
            if (page != Stage.Welcome || disposed) return false;
            seen = heartbeat = clock();
            Move(Stage.LampPreview,seen);
            watchdog?.Change(20,20);
            if(PairWindow.Claimed) Console.WriteLine("STAGE starting");
            BeginWorker(true);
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
            origin = recent;
            stable = 0;
            Comparison.Confirm();
            alignment.Reset();
            Array.Clear(preview);
            Move(Stage.Lighting,now);
            if(PairWindow.Claimed) Console.WriteLine("STAGE running");
            return true;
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
        Stats.Seal(now-began,signals.Starts);
        Comparison.Seal(now-began,Stats);
        ClearTarget();
        Move(Stage.Finishing,now);
        cancel!.Cancel();
        if(PairWindow.Claimed) Console.WriteLine("STAGE releasing");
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
