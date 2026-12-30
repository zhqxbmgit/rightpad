using System.Diagnostics;
using Rightpad.Face.Manager;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal enum ReleaseResult { Running, Stopping, Released, Quarantined, Unconfirmed }

// One receiver-local start owns exactly one endpoint and one irreversible stop
// signal. Only an explicit local start can allocate another. There is no
// start/resume command on the face pipe or Mode contact path.
internal sealed class GuardedFace : IDisposable
{
    private readonly SimulatedDesk desk;
    private readonly FaceStopSignal stop = new();
    private readonly FaceEndpoint endpoint;
    private readonly Routes approved;
    private readonly FirstTap? trial;
    private readonly Func<long,bool>? commitPermit;
    private readonly Func<long> clock;
    private readonly long began;
    private readonly Guid id;
    private readonly Thread? monitor;
    private readonly DeadlineWake? tapDeadline;
    private readonly object reader = new();
    private readonly CancellationTokenSource io = new();
    private readonly TaskCompletionSource<ReleaseResult> completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task<ReleaseResult> Completed => completed.Task;
    private int releasing, result, disposed;
    internal FaceStopReason Reason => stop.Reason;
    internal ReleaseResult Result => tapDeadline != null && Reason != FaceStopReason.None &&
        !desk.Mode.TrialIdle.IsCompleted ? ReleaseResult.Unconfirmed : (ReleaseResult)Volatile.Read(ref result);
    internal static long PhoneTicks(long us) => (long)((Int128)us * Stopwatch.Frequency / 1_000_000);

    internal GuardedFace(SimulatedDesk desk, Guid verifiedConnection, Routes approved,
        FirstTap? trial = null, Func<long>? artificial = null, Func<long,bool>? commitPermit = null)
    {
        if (verifiedConnection == Guid.Empty || !approved.Valid ||
            approved.Left == null && approved.Right == null || trial != null && trial.Approved != approved)
            throw new InvalidOperationException("No approved actions");
        this.desk = desk;
        this.approved = approved;
        this.trial = trial;
        this.commitPermit = commitPermit;
        id = verifiedConnection;
        clock = artificial ?? Report.Micros;
        began = clock();
        try
        {
            if (desk.Mode.TrialOnly)
            {
                if (trial?.Window == null || artificial != null || commitPermit == null ||
                    !desk.Mode.BindTrial(trial.Key, trial.Phone, BeginTap,trial.Window.BeforeWrite))
                    throw new InvalidOperationException("A guarded, prepared single tap is required");
                tapDeadline = new DeadlineWake(_ => TapDeadline());
            }
            if (began <= 0 || trial != null && trial.Check(began) != FaceStopReason.None ||
                !desk.Mode.WatchFace(stop, PhoneTicks(began)))
                throw new InvalidOperationException("Wait for a ready target and a released, synchronized Mode contact");
            endpoint = new(desk, id, artificial) { Permit = AtCommit };
            if (artificial == null)
            {
                monitor = new Thread(Watch) { IsBackground = true, Name = "Face release" };
                monitor.Start();
            }
        }
        catch
        {
            tapDeadline?.Dispose();
            endpoint?.Dispose();
            desk.Mode.ForgetFace(stop);
            stop.Dispose();
            throw;
        }
    }

    // Runs once after final packet, permission and target validation, before
    // control enters the device. A late return must never extend this clock.
    private void BeginTap()
    {
        trial!.Submitted(clock());
        TapDeadline();
    }

    private void TapDeadline()
    {
        long left = trial!.Due - clock();
        if (left <= 0) stop.Stop(FaceStopReason.SingleTapComplete);
        else if (Reason == FaceStopReason.None)
        {
            try { tapDeadline!.Arm(TimeSpan.FromTicks(left * 10)); }
            catch (ObjectDisposedException) { stop.Stop(FaceStopReason.OutputFault); }
        }
    }

    private bool AtCommit(long now) => Allowed(now) && (commitPermit == null || commitPermit(clock()));

    // This path can run inside an output lock. The dedicated HWND can be
    // sampled without entering Mode, dispatching to WPF or writing to a pipe.
    private bool Allowed(long now)
    {
        if (!stop.Ready(PhoneTicks(now))) return false;
        if (now < began) stop.Stop(FaceStopReason.TimeLimit);
        if (trial != null)
        {
            if (now - began >= trial.LimitUs) stop.Stop(FaceStopReason.TimeLimit);
            else if (trial.Check(now) is var cause && cause != FaceStopReason.None) stop.Stop(cause);
        }
        return Reason == FaceStopReason.None;
    }

    internal void Stop(FaceStopReason cause)
    {
        stop.Stop(cause);
        if (monitor == null) Check();
    }

    // Immediate veto does not need the reader, dispatcher or the face worker.
    // Even if cancellation of transport blocks, release is attempted first.
    private void Release()
    {
        if (Interlocked.Exchange(ref releasing, 1) != 0) return;
        Volatile.Write(ref result, (int)ReleaseResult.Stopping);
        endpoint.RetireInput();
        var status = ReleaseResult.Unconfirmed;
        try
        {
            if (endpoint.FinishReleases())
                status = endpoint.State == LinkState.OutputUnknown ? ReleaseResult.Quarantined : ReleaseResult.Released;
        }
        catch { /* A failed release must never be reported as clean. */ }
        finally
        {
            desk.Mode.ForgetFace(stop);
            Volatile.Write(ref result, (int)status);
            completed.TrySetResult(status);
            io.Cancel();
        }
    }

    private void Watch()
    {
        try
        {
            while (Reason == FaceStopReason.None)
            {
                Check();
                if (Reason == FaceStopReason.None) stop.Wait(10);
            }
        }
        catch { stop.Stop(FaceStopReason.OutputFault); }
        finally { Release(); }
    }

    // Local recovery can retry removal after a device recovers. No packet
    // can invoke this, authorize new actions, or clear device quarantine.
    internal bool RetryPending()
    {
        if (Result != ReleaseResult.Unconfirmed || !endpoint.FinishReleases()) return false;
        Volatile.Write(ref result, (int)ReleaseResult.Quarantined);
        return true;
    }

    internal void Check()
    {
        if (Result != ReleaseResult.Running) return;
        if (Allowed(clock()))
        {
            endpoint.Tick();
            if (endpoint.State == LinkState.OutputUnknown) stop.Stop(FaceStopReason.OutputFault);
            else if (trial != null && endpoint.State == LinkState.Expired) stop.Stop(FaceStopReason.TimeLimit);
        }
        if (Reason != FaceStopReason.None) Release();
    }

    internal bool Receive(Packet packet)
    {
        lock (reader)
        {
            if (packet.Connection != id || Reason != FaceStopReason.None) return false;
            if (!Allowed(clock())) { if (monitor == null) Check(); return false; }
            var r = packet.State;
            if (r == null || r.Preview != null || r.Routes != approved ||
                r.At < began || !r.Barrier && r.Arrival <= began ||
                trial != null && !trial.Accept(r, began))
            {
                Stop(FaceStopReason.InvalidAction);
                return false;
            }
            var before = endpoint.Submitted;
            if (!endpoint.Receive(packet))
            {
                Stop(endpoint.State == LinkState.OutputUnknown ? FaceStopReason.OutputFault : FaceStopReason.InvalidAction);
                return false;
            }
            if (endpoint.Submitted != before) trial?.Submitted(endpoint.Submitted);
            return Reason == FaceStopReason.None;
        }
    }

    // Call only after peer and routes have been verified. An untrusted stream
    // cannot supply a target, a trial policy, a start, or a replacement peer.
    internal async Task Serve(Stream connection, CancellationToken closed)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(io.Token, closed);
        using var registration = closed.Register(() => Stop(FaceStopReason.ConnectionLost));
        try
        {
            while (Reason == FaceStopReason.None)
            {
                var packet = await LocalLink.Read<Packet>(connection, cancel.Token).ConfigureAwait(false);
                if (!Receive(packet)) break;
                await LocalLink.Write(connection,
                    new LocalLink.Receipt(id, packet.Sequence, LinkState.Ready), cancel.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidDataException
            or System.Text.Json.JsonException or ObjectDisposedException) { }
        finally { Stop(FaceStopReason.ConnectionLost); }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Stop(FaceStopReason.Operator);
        monitor?.Join();
        tapDeadline?.Dispose();
        io.Dispose();
        stop.Dispose();
    }
}
