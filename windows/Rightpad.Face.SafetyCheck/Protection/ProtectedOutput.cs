using System.Diagnostics;
using System.Collections.Concurrent;
using System.Threading.Channels;
using Rightpad.Face.Manager;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// Candidate device owner. The phone sessions and the one in-memory desk
// survive the control process. No real output adapter can be selected here.
internal sealed class ProtectedOutput : IAsyncDisposable
{
    private readonly LocalRole receiver, guard;
    private readonly SimulatedDesk desk;
    private readonly Guid epoch = Guid.NewGuid();
    private readonly CancellationTokenSource life = new(TimeSpan.FromSeconds(10));
    private readonly Channel<Decision> grants = Channel.CreateBounded<Decision>(1);
    private readonly TaskCompletionSource<Trip> revoked = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly int generation;
    private readonly BlockingCollection<(Packet Packet,TaskCompletionSource<bool> Done)> writes = new(1);
    private Task writer = Task.CompletedTask;
    private Task listen = Task.CompletedTask;
    private Task cancel = Task.CompletedTask;
    private Task<bool>[] drains = [];
    private readonly object deadlineGate = new();
    private DeadlineWake? backup;
    private long permitUntil, deadline = long.MaxValue;
    private int fault, busy;
    private bool reserved;
    private GuardedFace? face;
    private FirstTap? first;
    private Routes? approved;
    internal GuardedFace Face => face ?? throw new InvalidOperationException("Not armed");
    internal Trip Fault => (Trip)Volatile.Read(ref fault);
    internal long RevokedAt { get; private set; }
    internal Packet? Last { get; private set; }
    internal Task<Trip> Revoked => revoked.Task;
    internal bool TapCommitted { get; private set; }
    internal bool Confirmed(FirstTap trial) => first==trial && TapCommitted && Result==ReleaseResult.Released;
    internal ReleaseResult Result
    {
        get
        {
            if (first?.Window?.Issued==true && (desk.Mode.KeyboardUnconfirmed ||
                !TapCommitted && (Fault!=Trip.None || Face.Reason!=FaceStopReason.None))) return ReleaseResult.Unconfirmed;
            if (Fault == Trip.None) return Face.Result;
            if (!revoked.Task.IsCompleted || drains.Any(t=>!t.IsCompletedSuccessfully || !t.Result))
                return ReleaseResult.Unconfirmed;
            return Face.Result is ReleaseResult.Running or ReleaseResult.Stopping ?
                ReleaseResult.Unconfirmed : Face.Result;
        }
    }

    internal ProtectedOutput(SimulatedDesk desk, LocalRole receiver, LocalRole guard)
    {
        this.desk = desk;
        this.receiver = receiver;
        this.guard = guard;
        if (desk.Mode.TrialOnly) life.CancelAfter(TimeSpan.FromSeconds(26));
        generation = desk.Mode.KeyboardGeneration;
    }

    internal async Task<bool> Start(Routes routes, FirstTap? trial = null, bool wrongCreation = false,
        bool freezeGuard = false)
    {
        var ct = life.Token;
        await Task.WhenAll(receiver.Accept(ct),guard.Accept(ct));
        using var owner = Process.GetProcessById((int)receiver.Child.Pid);
        var identity = new WatchStart(epoch,owner.Id,owner.StartTime.ToUniversalTime().Ticks +
            (wrongCreation ? 1 : 0),freezeGuard,trial?.Desktop,desk.Mode.TrialOnly);
        await LocalLink.Write(guard.Pipe,identity,ct);
        var ready = await LocalLink.Read<Decision>(guard.Pipe,ct);
        if (ready.Epoch != epoch || ready is not {Number:0,Stage:Stage.Ready,Trip:Trip.None} ||
            ready.Expires <= Report.Micros() || receiver.Child.Exited || guard.Child.Exited)
        {
            Revoke(Trip.SetupRefused);
            return false;
        }
        reserved = desk.ReserveDesk(epoch);
        if (!reserved) { Revoke(Trip.SetupRefused); return false; }
        if (desk.Mode.TrialOnly)
        {
            first=trial;
            // This candidate never exposes the unrestricted memory routes on
            // ReceiverRuntime. Prepare without a key or any press permission.
            using var preparation = CancellationTokenSource.CreateLinkedTokenSource(ct);
            preparation.CancelAfter(TimeSpan.FromSeconds(1));
            try
            {
                if (trial?.Window == null || trial.Approved != routes || trial.Check(Report.Micros()) != FaceStopReason.None ||
                    !await desk.Mode.PrepareTrialKeyboard(trial.Key,trial.Phone,preparation.Token).WaitAsync(preparation.Token) ||
                    trial.Check(Report.Micros()) != FaceStopReason.None || guard.Child.Exited || receiver.Child.Exited ||
                    Report.Micros() >= ready.Expires)
                {
                    Revoke(Trip.SetupRefused);
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or OperationCanceledException)
            {
                Revoke(Trip.SetupRefused);
                return false;
            }
        }
        await LocalLink.Write(receiver.Pipe,new StartReceiver(epoch,routes),ct);
        if (await LocalLink.Read<Guid>(receiver.Pipe,ct) != epoch) throw new InvalidDataException();
        if (!desk.Mode.TrialOnly)
        {
            var ip = System.Net.IPAddress.Loopback;
            desk.Mode.UpdatePresence(new(42,Stopwatch.GetTimestamp(),true,ip.ToString()));
            desk.Mode.Process(new(42,desk.Mode.Generation,0,0,ModeContactPhase.Idle),ip,
                GuardedFace.PhoneTicks(Report.Micros()));
        }
        approved = routes;
        try { face = new(desk,epoch,routes,trial,commitPermit:Permit); }
        catch (InvalidOperationException) when (desk.Mode.TrialOnly)
        {
            Revoke(Trip.SetupRefused);
            return false;
        }
        desk.WithdrawPad = () => Fault != Trip.None || Face.Reason != FaceStopReason.None;
        writer = Task.Factory.StartNew(WriteLoop,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        backup = new DeadlineWake(_ => CheckDeadline());
        SetDeadline(ready.Expires);
        listen = Listen();
        return await Submit(Work.Arm);
    }

    private void SetDeadline(long next)
    {
        lock (deadlineGate)
        {
            if (Fault != Trip.None) return;
            if (Report.Micros() >= deadline) { Revoke(Trip.LocalExpiry); return; }
            Volatile.Write(ref deadline,next);
            CheckDeadline();
        }
    }

    private void CheckDeadline()
    {
        lock (deadlineGate)
        {
            if (Fault != Trip.None || backup == null) return;
            long left = deadline - Report.Micros();
            if (left <= 0) Revoke(Trip.LocalExpiry);
            else backup.Arm(TimeSpan.FromTicks(10*left));
        }
    }

    // Final checks under the actual memory device lock. No IPC or waits.
    private bool Permit(long now) => Fault == Trip.None && now < Volatile.Read(ref permitUntil) &&
        !receiver.Child.Exited && !guard.Child.Exited;

    // Keep potentially blocking calls off the pool used for the pipe,
    // deadlines and phone click timer. One worker per arm, never per frame.
    private void WriteLoop()
    {
        foreach (var (packet,done) in writes.GetConsumingEnumerable())
        {
            try { done.TrySetResult(Fault == Trip.None && Face.Receive(packet)); }
            catch { Revoke(Trip.InvalidProgress); done.TrySetResult(false); }
        }
    }

    private async Task Listen()
    {
        try
        {
            while (Fault == Trip.None)
            {
                var notice = await LocalLink.Read<Decision>(guard.Pipe,life.Token);
                if (notice.Epoch != epoch || !Enum.IsDefined(notice.Trip)) Revoke(Trip.InvalidProgress);
                else if (notice.Trip != Trip.None) Revoke(notice.Trip);
                else if (!grants.Writer.TryWrite(notice)) Revoke(Trip.InvalidProgress);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or InvalidDataException
            or System.Text.Json.JsonException or ObjectDisposedException) { }
        finally { Revoke(Trip.GuardLost); }
    }

    // Never wait for the receiver, the endpoint lock, or a stuck device.
    // Parallel cleanup is source-scoped. The normal endpoint still has to
    // settle and release before this session can be reported as released.
    private void Revoke(Trip reason,bool commit=false)
    {
        if (Interlocked.CompareExchange(ref fault,(int)reason,0) != 0) return;
        RevokedAt = Report.Micros();
        if (first?.Window?.Issued==true)
        {
            // Disposal is also a Finished stop but never an acknowledgment.
            TapCommitted=commit && reason==Trip.Finished && generation==desk.Mode.KeyboardGeneration &&
                !desk.Mode.KeyboardUnconfirmed;
            desk.Mode.SettleTrial(TapCommitted);
        }
        grants.Writer.TryComplete();
        face?.Stop(reason == Trip.TargetLost ? FaceStopReason.FocusLost : FaceStopReason.ConnectionLost);
        if (face != null && approved is {} routes && face.Result != ReleaseResult.Released)
        {
            var keys = new[] {routes.Left,routes.Right}.OfType<Route>().Select(r=>KeyMap.Get(r.Key));
            // At most two one-shot removals. A blocked device must not tie
            // up the independent removal or a timer on a different device.
            drains = keys.GroupBy(k=>k.Kind).Select(group=>Task.Factory.StartNew(()=>Remove(group),
                CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
        }
        cancel = life.CancelAsync();
        revoked.TrySetResult(reason);
    }

    private bool Remove(IGrouping<ModeBindingKind,ModeKey> keys)
    {
        try
        {
            if (keys.Key == ModeBindingKind.Gamepad) return desk.Pad(GamepadSource.Facial,default);
            foreach (var key in keys)
            {
                bool ok = key.Kind == ModeBindingKind.Keyboard ?
                    desk.Mode.SetFaceKeyboard(key,false,generation,()=>false) :
                    desk.Buttons.SetFace(key.Mouse,false,()=>false);
                if (!ok) return false;
            }
            return true;
        }
        catch { return false; }
    }

    private async Task<bool> Grant(Packet p, Stage stage,bool confirmed=false)
    {
        var r = p.State;
        bool press=desk.Mode.TrialOnly && (r.Left!=default || r.Right!=default);
        var query = new Progress(epoch,p.Sequence,stage,r.Arrival,r.Until,press,confirmed);
        await LocalLink.Write(guard.Pipe,query,life.Token);
        var grant = await grants.Reader.ReadAsync(life.Token);
        long now = Report.Micros();
        if (grant.Epoch != epoch || grant.Number != p.Sequence || grant.Stage != stage ||
            grant.Expires <= now || grant.Expires > Math.Min(r.Until,r.Arrival+WatchPolicy.ProgressUs) ||
            now >= Volatile.Read(ref deadline))
        {
            Revoke(Trip.InvalidProgress);
            return false;
        }
        // A missing guard message cannot extend the original evidence life.
        SetDeadline(Math.Min(r.Until,grant.Expires+15_000));
        Volatile.Write(ref permitUntil,grant.Expires);
        return Fault == Trip.None;
    }

    // One input at a time. Reserve before issuing, acknowledge only after
    // return. A hung caller cannot inhibit Listen, Revoke or the local clock.
    internal async Task<bool> Submit(Work work)
    {
        if (Fault != Trip.None || Face.Reason != FaceStopReason.None) return false;
        if (Interlocked.Exchange(ref busy,1) != 0) { Revoke(Trip.InvalidProgress); return false; }
        try
        {
            await LocalLink.Write(receiver.Pipe,new Request(epoch,work),life.Token);
            var p = await LocalLink.Read<Packet>(receiver.Pipe,life.Token);
            if (p.Connection != epoch || p.State == null || p.State.Barrier != (work == Work.Arm))
                throw new InvalidDataException("Wrong epoch or barrier");
            Last = p;
            if (!p.State.Barrier && !await Grant(p,Stage.Reserve)) return false;
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Fault != Trip.None || !writes.TryAdd((p,done)) || !await done.Task)
            {
                Revoke(Trip.InvalidProgress);
                return false;
            }
            if (p.State.Barrier) return true;
            if (desk.Mode.TrialOnly && (p.State.Left != default || p.State.Right != default))
            {
                // One reservation covers BOTH edges. The independent guard
                // must never acknowledge a tap while UP is still pending.
                if (await Task.WhenAny(Face.Completed, Revoked) != Face.Completed ||
                    await Face.Completed != ReleaseResult.Released || Face.Reason != FaceStopReason.SingleTapComplete ||
                    Fault != Trip.None)
                {
                    Revoke(Trip.InvalidProgress);
                    return false;
                }
                if (first==null || !await first.VerifyWindow(Volatile.Read(ref permitUntil),life.Token) ||
                    !await Grant(p,Stage.Commit,true) || first.TargetStatus()!=FaceStopReason.None ||
                    !first.Window!.Released())
                {
                    Revoke(Trip.MissingReceipt);
                    return false;
                }
                Revoke(Trip.Finished,commit:true);
                return TapCommitted;
            }
            return Fault == Trip.None && await Grant(p,Stage.Commit);
        }
        catch (Exception e) when (e is IOException or ChannelClosedException or InvalidDataException
            or System.Text.Json.JsonException or OperationCanceledException)
        {
            Revoke(Trip.InvalidProgress);
            return false;
        }
        finally { Volatile.Write(ref busy,0); }
    }

    internal async Task FreezeReceiver()
    {
        await LocalLink.Write(receiver.Pipe,new Request(epoch,Work.Freeze),life.Token);
        if (await LocalLink.Read<Guid>(receiver.Pipe,life.Token) != epoch) throw new InvalidDataException();
    }

    public async ValueTask DisposeAsync()
    {
        Revoke(Trip.Finished);
        lock (deadlineGate) { backup?.Dispose(); backup = null; }
        await revoked.Task;
        await cancel;
        await listen;
        writes.CompleteAdding();
        await writer;
        writes.Dispose();
        await Task.WhenAll(drains);
        face?.Dispose();
        if (reserved) desk.FinishProtection(epoch,face == null || Result == ReleaseResult.Released);
        life.Dispose();
    }
}
