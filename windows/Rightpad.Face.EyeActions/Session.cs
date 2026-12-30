using System.Diagnostics;
using Rightpad.Face.Manager;

namespace Rightpad.Face.EyeActions;

// No inference, rendering, external callbacks or device I/O under this lock.
// A local one-shot timer can only ask for a fresh deadline check.
internal sealed partial class Session : IDisposable, IFaceHolders
{
    internal const long Heartbeat=500_000, Progress=2_500_000;
    private static long runs;
    private readonly object sync=new();
    private readonly Func<long> clock;
    private readonly DeadlineWake? timer;
    private readonly Actions actions=new();
    private VersionTag version=new(Interlocked.Increment(ref runs),1);
    private Phase phase=Phase.Paused;
    private Cause reason;
    private Plan plan=Plan.Empty;
    private long now,barrier,beat,progress,fresh,armed;
    private long target,candidate,nextRequest,lastSource=-1,lastArrival,lastCapture;
    private int stable;
    private bool requireConfirmation;
    private Request? request;

    internal static long Micros()=>(long)((Int128)Stopwatch.GetTimestamp()*1_000_000/Stopwatch.Frequency);
    internal Session() {
        clock=Micros;
        timer=new DeadlineWake(_=>Tick());
    }
    internal Session(Func<long> artificial)=>clock=artificial;
    internal bool Precise=>timer?.Precise==true;
    private long Due=>phase!=Phase.Running ? 0 :
        Actions.Earlier(Math.Min(beat,progress),Actions.Earlier(fresh,actions.Next));

    // Inspection never advances time. Tests can see a release made by the timer alone.
    internal View Read()
    {
        lock(sync) return new(version,phase,plan,reason,target,request,requireConfirmation,
            actions.CoverUntil,actions.Light,actions.LeftOwner,actions.RightOwner,
            actions.Count,actions.Recent(actions.Count),Due);
    }
    internal Change? History(long sequence) { lock(sync) return actions.Recent(sequence); }
    public int FaceHolders(FaceBinding key)
    {
        lock(sync) return (actions.LeftOwner?.Key==key?1:0)+(actions.RightOwner?.Key==key?1:0);
    }

    private void Fence(Cause cause,bool loseTarget=false)
    {
        actions.Clear(version,now,cause);
        reason=cause;
        version=version with {Revision=version.Revision+1};
        barrier=now;
        candidate=0;
        request=null;
        stable=0;
        if(loseTarget) {
            requireConfirmation|=target!=0;
            target=0;
            fresh=0;
        }
    }

    private void Fail(Cause cause)
    {
        if(phase is Phase.Closed or Phase.Faulted) return;
        Fence(cause,true);
        phase=Phase.Faulted;
    }

    private void Settle()
    {
        long read=clock();
        if(read<now || read<=0 || read>long.MaxValue-121_000_000) { Fail(Cause.Clock); return; }
        now=read;
        if(phase!=Phase.Running) return;
        if(now>=progress) { Fail(Cause.NoProgress); return; }
        if(now>=beat) { Fail(Cause.Heartbeat); return; }
        if(fresh>0 && now>=fresh) { Fence(Cause.Expired,true); return; }
        Cause cause=actions.Settle(version,now);
        if(cause!=Cause.None) Fence(cause);
    }

    // Compiled away in the simulator. Trial observers only count results after
    // the existing state machine has decided, on the same clock under sync.
    partial void ObserveTransition();
    partial void ObserveVisible(Ticket key,Evidence evidence,bool admitted,long priorChanges);

    private void Schedule()
    {
        ObserveTransition();
        if(timer==null || phase==Phase.Closed) return;
        long due=Due;
        if(due==0 || due==armed) return;
        try {
            timer.Arm(TimeSpan.FromTicks(10*Math.Max(1,due-clock())));
            armed=due;
        }
        catch { Fail(Cause.Timer); }
    }

    // Queued wakes can neither release a new owner early nor resurrect old work.
    internal void Tick()
    {
        lock(sync) {
            if(phase==Phase.Closed) return;
            armed=0;
            Settle();
            Schedule();
        }
    }

    internal bool Apply(VersionTag expected,Plan next)
    {
        lock(sync) {
            Settle();
            bool valid=version==expected && phase is Phase.Running or Phase.Paused && next?.Valid==true;
            if(valid && plan!=next) {
                Fence(Cause.Rebound,true);
                plan=next!;
            }
            Schedule();
            return valid;
        }
    }

    internal bool Resume(VersionTag expected)
    {
        lock(sync) {
            Settle();
            if(phase!=Phase.Paused || version!=expected) return false;
            Fence(Cause.Ready,true);
            phase=Phase.Running;
            beat=now+Heartbeat;
            progress=now+Progress;
            Schedule();
            return phase==Phase.Running;
        }
    }

    internal void Pulse(VersionTag expected)
    {
        lock(sync) {
            Settle();
            if(phase==Phase.Running && version==expected) beat=now+Heartbeat;
            Schedule();
        }
    }

    // A stop command belongs to the owner, never to a possibly stale recognition job.
    internal void Interrupt(Cause cause)
    {
        lock(sync) {
            if(phase is Phase.Faulted or Phase.Closed) return;
            if(cause is Cause.Worker or Cause.Device or Cause.Channel or Cause.Control) {
                now=Math.Max(now,clock());
                Fail(cause);
                return;
            }
            Settle();
            if(phase==Phase.Faulted) return;
            switch(cause) {
                case Cause.Paused:
                case Cause.FocusLost:
                    Fence(cause,true);
                    phase=Phase.Paused;
                    break;
                case Cause.ReleasedAll:
                    Fence(cause);
                    break;
                case Cause.TargetLost:
                    Fence(cause,true);
                    break;
                default: Fail(Cause.Channel); break;
            }
            Schedule();
        }
    }

    internal bool Confirm(Request selected)
    {
        lock(sync) {
            Settle();
            bool ok=phase==Phase.Running && request==selected && candidate!=0 && stable>=3;
            if(ok) LockTarget();
            Schedule();
            return ok;
        }
    }

    private void LockTarget()
    {
        target=candidate;
        requireConfirmation=false;
        Fence(Cause.Ready);
    }

    private void Track(long id)
    {
        if(candidate!=id) {
            candidate=id;
            stable=0;
            request=null;
        }
        stable=Math.Min(3,stable+1);
        if(stable<3) return;
        if(!requireConfirmation) LockTarget();
        else request??=new(version,++nextRequest);
    }

    internal void Submit(Frame frame)
    {
        lock(sync) {
            Settle();
            try {
                if(phase!=Phase.Running || frame.Version!=version) return;
                var key=frame.Key;
                // A result captured before an explicit clear cannot provide new neutral evidence.
                if(key.ArrivalUs>0 && key.ArrivalUs<=barrier) return;
                if(key.Run!=1 || key.Capture<=lastCapture || key.Source<=lastSource ||
                    key.ArrivalUs<=lastArrival || !key.Current(now)) {
                    Fence(Cause.InvalidFrame,true);
                    return;
                }
                lastCapture=key.Capture;
                lastSource=key.Source;
                lastArrival=key.ArrivalUs;
                progress=now+Progress;
                fresh=key.ArrivalUs+Ticket.Deadline;
                if(frame.Target<=0 || frame.Sight is not (Sight.Visible or Sight.Covered) ||
                    target!=0 && frame.Target!=target) {
                    Fence(frame.Sight==Sight.Unreliable?Cause.Missing:Cause.TargetLost,true);
                    return;
                }
#if TCN_ACTIONS
                // Temporal input has no reliable same-target occlusion signal.
                if(frame.Sight!=Sight.Visible) { Fence(Cause.Missing,true); return; }
                if(frame.Prediction is not { } p || !Enum.IsDefined(p)) { Fail(Cause.Prediction); return; }
                if(target==0) Track(frame.Target);
                else actions.Receive(plan,version,key,p,now);
#else
                if(frame.Sight==Sight.Covered) {
                    if(target==0) { Fence(Cause.Missing,true); return; }
                    actions.Cover(plan,key.ArrivalUs);
                    var due=actions.Settle(version,now);
                    if(due!=Cause.None) Fence(due);
                    return;
                }
                Evidence evidence=Decisions.Decide(frame.Scores);
                bool admitted=target!=0;
                long priorChanges=actions.Count;
                if(admitted) actions.Receive(plan,version,key,evidence,now);
                else Track(frame.Target);
                ObserveVisible(key,evidence,admitted,priorChanges);
#endif
            }
            catch(InvalidDataException) { Fail(Cause.Prediction); }
            catch { Fail(Cause.Worker); throw; }
            finally { Schedule(); }
        }
    }

    public void Dispose()
    {
        lock(sync) {
            if(phase==Phase.Closed) return;
            now=Math.Max(now,clock());
            Fence(phase==Phase.Faulted?reason:Cause.Closed,true);
            phase=Phase.Closed;
            ObserveTransition();
            timer?.Dispose();
        }
    }
}
