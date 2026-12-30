using System.Diagnostics;
using Rightpad.Face.Manager;
using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

// Only the already-owned test job can be stopped or restarted. Reuse the
// daily watcher's pure restart decision, never its executable, event or flags.
internal sealed class OutputRecovery(ExternalDevices devices,Device jam=Device.None,bool phoneOnly=false,
    Dictionary<string,byte[]>? android = null, PhoneCheckpoint? resume = null, BlankIdentity? desktop = null)
    : IAsyncDisposable
{
    private readonly LocalRole writer = new("output");
    private readonly CancellationTokenSource life = new(12_000);
    private readonly object termination = new();
    private TaskCompletionSource<bool>? pending;
    private int issued,completed,planned;
    private long started;
    private bool attached;
    private volatile bool checkingControl;
    private bool moved,down,clicked;
    internal bool ControlVerified { get; private set; }
    internal bool NeedsRollback => android!=null && phoneOnly && Loss is not (OutputLoss.None or OutputLoss.Planned);
    private PhoneCheckpoint? checkpoint;
    private readonly TaskCompletionSource applied = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Applied => applied.Task;
    internal Guid Id => writer.Id;
    internal uint Pid => writer.Child.Pid;
    internal bool Exited => writer.Child.Exited;
    internal OutputLoss Loss { get; private set; }
    internal long WithdrawnAt { get; private set; }
    internal long ReadyAt { get; private set; }
    internal bool StalledAlive { get; private set; }
    internal Task<OutputRecovery?> Finished { get; private set; } = Task.FromResult<OutputRecovery?>(null);

    internal static bool MayRestart(bool intentional,bool replacement,long age,bool ending) =>
        !intentional && age>=0 && DailyReceiverRecovery.CanRestart(replacement,age,ending);

    internal async Task Start()
    {
        if (attached) throw new InvalidOperationException();
        await writer.Accept(life.Token);
        if (Exited || !writer.Child.Contains(writer.Child.Handle)) throw new InvalidDataException();
        devices.Start(Id,phoneOnly);
        attached=true;
        started=Stopwatch.GetTimestamp();
        await LocalLink.Write(writer.Pipe,new OutputStart(Id,phoneOnly,jam!=Device.Mouse,jam,android!=null,resume,desktop),life.Token);
        if (android != null)
            foreach (string key in Program.RuntimeFrames) await LocalLink.Write(writer.Pipe,android[key],life.Token);
        var ready = await LocalLink.Read<Change>(writer.Pipe,life.Token);
        if (ready.Line!=Line.Ready || ready.Value!=(phoneOnly ? 1 : 0) ||
            !devices.Accept(ready)) throw new InvalidDataException("Incorrect writer identity");
        checkpoint = ready.Checkpoint;
        if (android != null && checkpoint == null) throw new InvalidDataException("Missing phone watermarks");
        ReadyAt=Report.Micros();
        Finished=Supervise();
    }

    internal async Task<bool> Send(Op op,long? sample=null)
    {
        if (!attached || Loss!=OutputLoss.None || Exited) return false;
        var reply = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (Interlocked.CompareExchange(ref pending,reply,null)!=null) throw new InvalidOperationException();
        try
        {
            if (android!=null && op is Op.Jam or Op.JamSilent && !devices.ReserveTrial(Id)) return false;
            if (android!=null && phoneOnly && op is Op.Touch or Op.LostClick)
            {
                if (ControlVerified) return false;
                checkingControl=true;
            }
            if (op==Op.Stop) Volatile.Write(ref planned,1);
            long at=sample??Report.Micros();
            var command = new Command(Id,Interlocked.Increment(ref issued),op,at,devices.AvailableAt(at));
            await LocalLink.Write(writer.Pipe,command,life.Token);
            return await reply.Task.WaitAsync(life.Token);
        }
        finally { Interlocked.CompareExchange(ref pending,null,reply); }
    }

    internal void CrashFixture()
    {
        lock (termination) writer.TerminateFixture();
    }

    // No progress from the main output loop, including when the pipe is
    // silent or a frame is incomplete, expires independently of the caller.
    private async Task<OutputLoss> Observe()
    {
        long deadline=ReadyAt+300_000, faceUntil=long.MaxValue;
        while (true)
        {
            long due=Math.Min(deadline,faceUntil);
            long left=due-Report.Micros();
            if (left<=0) return OutputLoss.Stalled;
            using var read=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            using var alarm=new DeadlineWake(_=>
            {
                try { read.Cancel(); } catch (ObjectDisposedException) { }
            });
            alarm.Arm(TimeSpan.FromTicks(left*10));
            var change=await LocalLink.Read<Change>(writer.Pipe,read.Token);
            if (Report.Micros()>=due) return OutputLoss.Stalled;
            if (change.Line==Line.Ready || !devices.Accept(change)) return OutputLoss.Invalid;
            if (checkingControl)
            {
                // Only the replacement's sequenced, fresh reports qualify.
                // A ready packet or a successful command reply alone cannot pass.
                if (change.Line==Line.Move && (change.Value!=0 || change.Extra!=0)) moved=true;
                if (change.Line==Line.Left)
                {
                    if (!moved || clicked || down==(change.Value!=0)) return OutputLoss.Invalid;
                    down=change.Value!=0;
                    clicked=!down;
                }
            }
            bool faceHeld=devices.Q || devices.Right || devices.Pad.Buttons.HasFlag(Buttons.A);
            if (!phoneOnly && faceHeld)
            {
                if (change.FacialPress) faceUntil=Math.Min(faceUntil,change.Until);
                if (jam==Device.Keyboard && devices.Q || jam==Device.Mouse && devices.Right ||
                    jam==Device.Pad && devices.Pad.Buttons.HasFlag(Buttons.A)) devices.SetUnavailable(jam);
                if (change.FacialPress) applied.TrySetResult();
            }
            else faceUntil=long.MaxValue;
            if (change.Line==Line.Done)
            {
                var reply=Volatile.Read(ref pending);
                int n=Volatile.Read(ref issued);
                if (reply==null || completed+1!=n || (change.Value!=n && change.Value!=-n))
                    return OutputLoss.Invalid;
                if (checkingControl)
                {
                    if (!moved || !clicked || down || change.Value!=n) return OutputLoss.Invalid;
                    ControlVerified=true;
                    checkingControl=false;
                }
                completed=n;
                reply.TrySetResult(change.Value==n);
                if (Volatile.Read(ref planned)!=0) return OutputLoss.Planned;
            }
            else if (change.Line==Line.Progress && change.Value!=completed) return OutputLoss.Invalid;

            // Neither a heartbeat nor unrelated phone traffic can extend the
            // hard upper bound of this fixture's one facial press.
            deadline=change.At+(faceHeld && !phoneOnly ? WatchPolicy.ProgressUs : 300_000);
        }
    }

    private async Task<OutputRecovery?> Supervise()
    {
        try { Loss=await Observe(); }
        catch (OperationCanceledException) { Loss=OutputLoss.Stalled; }
        catch (IOException) { Loss=OutputLoss.Exit; }
        catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException)
            { Loss=OutputLoss.Invalid; }
        finally
        {
            if (Volatile.Read(ref planned)!=0) Loss=OutputLoss.Planned;
            StalledAlive=Loss==OutputLoss.Stalled && !Exited;
            // Close the write gate BEFORE waiting for the old host to exit.
            devices.Withdraw(Id);
            WithdrawnAt=Report.Micros();
            Volatile.Read(ref pending)?.TrySetResult(false);
            lock (termination) writer.TerminateFixture();
        }

        long age=(long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (!Exited || NeedsRollback || !MayRestart(Volatile.Read(ref planned)!=0,phoneOnly,age,life.IsCancellationRequested))
            return null;
        var restore = checkpoint == null ? null : checkpoint with
            { KeyboardUnconfirmed = devices.Pending.HasFlag(Device.Keyboard) };
        var replacement = new OutputRecovery(devices,phoneOnly:true,android:android,resume:restore,desktop:desktop);
        try
        {
            await replacement.Start();
            return replacement;
        }
        catch { await replacement.DisposeAsync(); throw; }
    }

    public async ValueTask DisposeAsync()
    {
        Volatile.Write(ref planned,1);
        life.Cancel();
        try
        {
            if (await Finished is {} replacement) await replacement.DisposeAsync();
        }
        finally
        {
            if (attached) devices.Withdraw(Id);
            writer.Dispose();
            life.Dispose();
        }
    }
}
