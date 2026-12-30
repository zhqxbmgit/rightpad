using System.Diagnostics;
using System.IO.Pipes;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Output;

internal enum Work { Arm, Rest, Hold, Release, Freeze, End }
internal enum Stage { Ready, Reserve, Commit, Ping, End }
internal enum Trip { None, ReceiverExit, ReceiverStalled, WriteTimeout, InvalidProgress,
    GuardLost, LocalExpiry, Finished, SetupRefused, TargetLost, MissingReceipt }

internal sealed record WatchStart(Guid Epoch, int Receiver, long Created, bool FreezeGuard = false,
    BlankIdentity? Target = null,bool Trial = false);
internal sealed record Progress(Guid Epoch, long Number, Stage Stage, long Arrival, long Until,
    bool Press = false,bool WindowConfirmed = false);
internal sealed record Decision(Guid Epoch, long Number, Stage Stage, long Expires, Trip Trip);
internal sealed record Request(Guid Epoch, Work Work);
internal sealed record StartReceiver(Guid Epoch, Routes Routes);

// The independent observer only sees identities, source times, and commit
// progress. It cannot supply a key, a phone report, or a new start command.
internal sealed class WatchPolicy(Guid epoch, long now,bool trial=false)
{
    internal const long WriteUs = 60_000;
    internal const long ProgressUs = 80_000;
    private long previous = now, lastArrival, lastSequence = 1;
    private Progress? outstanding;
    private long expires = now + 3_000_000;
    private Trip trip;
    private bool completed;
    internal long Expires => expires;

    internal Trip Inspect(long at, bool exited)
    {
        if (trip != Trip.None) return trip;
        if (exited) return trip = Trip.ReceiverExit;
        if (at < previous) return trip = Trip.InvalidProgress;
        previous = at;
        if (at >= expires) trip = outstanding == null ? Trip.ReceiverStalled : Trip.WriteTimeout;
        return trip;
    }

    internal Decision Step(Progress p, long at)
    {
        if (Inspect(at,false) == Trip.None)
        {
            if (p.Epoch != epoch || completed || p.Press && !trial ||
                p.WindowConfirmed && (!p.Press || p.Stage!=Stage.Commit)) trip = Trip.InvalidProgress;
            else switch (p.Stage)
            {
                case Stage.Reserve when outstanding == null && p.Number == lastSequence+1 &&
                    p.Arrival > lastArrival && p.Arrival <= at && p.Until > at &&
                    p.Until - p.Arrival <= Ticket.Deadline && at-p.Arrival < ProgressUs:
                    outstanding = p;
                    lastSequence = p.Number;
                    lastArrival = p.Arrival;
                    expires = Math.Min(p.Until, Math.Min(p.Arrival+ProgressUs, at+WriteUs));
                    break;
                case Stage.Commit when outstanding != null &&
                    p == (outstanding with {Stage=Stage.Commit,WindowConfirmed=outstanding.Press}):
                    completed=p.Press;
                    outstanding = null;
                    expires = Math.Min(p.Until, p.Arrival+ProgressUs);
                    break;
                case Stage.Ping when p.Number == lastSequence:
                    break; // A liveness ping is never evidence of a completed write.
                case Stage.End when outstanding == null && p.Number == lastSequence:
                    trip = Trip.Finished;
                    break;
                default:
                    trip = Trip.InvalidProgress;
                    break;
            }
        }
        return new(epoch,p.Number,p.Stage,expires,trip);
    }
}

// Creation-time job ownership confines all fault injection to this one
// process. No enumeration by executable name or interaction with daily jobs.
internal sealed class LocalRole : IDisposable
{
    internal readonly Guid Id = Guid.NewGuid();
    internal readonly NamedPipeServerStream Pipe;
    internal readonly OwnedChild Child;
    internal LocalRole(string role)
    {
        Pipe = LocalWorker.Server(LocalLink.Name(Id));
        try
        {
            Child = new OwnedChild(Environment.ProcessPath!,Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                "--protection-role",role,Id.ToString("N"),Environment.ProcessId.ToString());
        }
        catch { Pipe.Dispose(); throw; }
    }

    internal Task Accept(CancellationToken stop) => LocalLink.Accept(Pipe,Child,Id,stop);
    internal void TerminateFixture()
    {
        if (Child.Exited) return;
        if (!Child.Contains(Child.Handle)) throw new InvalidOperationException("Unowned child");
        Child.CloseJob();
        if (!SpinWait.SpinUntil(()=>Child.Exited,2000)) throw new TimeoutException("Child still active");
    }
    public void Dispose()
    {
        Pipe.Dispose();
        try { TerminateFixture(); } finally { Child.Dispose(); }
    }
}
