using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

// No identity claim. Compare the two outer eye corners to the LAST locked
// pair, never to a drifting series of unconfirmed positions.
internal readonly record struct Position(Pixel A, Pixel B)
{
    internal double Span => double.Hypot(A.X-B.X,A.Y-B.Y);
    private static bool Inside(Pixel p) => p.X is >=0 and <1920 && p.Y is >=0 and <1080;
    internal bool Valid => Inside(A) && Inside(B) && A.X<B.X && Span>=40;
    internal bool Continuous(Position prior)
    {
        double unit=Math.Min(Span,prior.Span);
        static double Distance(Pixel p,Pixel q)=>double.Hypot(p.X-q.X,p.Y-q.Y);
        return Valid && prior.Valid && unit>=.85*Math.Max(Span,prior.Span) &&
            Math.Max(Distance(A,prior.A),Distance(B,prior.B))<=.20*unit;
    }
}

internal enum Loss { None, NoFace, Crop, SourceGap, Expired, Stale, Invalid, Ambiguous, Jump, Changed }
internal enum Recheck { Ambiguous, Continuity, Timeout, Invalid, Explicit }
internal enum RecoveryState { Off, Active, Finding, Stabilizing, Relax, Manual }
internal readonly record struct RecoveryInfo(RecoveryState State,int Episodes,int Failures,int Automatic,
    int Manual,int Confirmed,int Requests,int[] ByReason,int[] ByEpisode,long MaxRecoveryUs,
    long MaxHandoffUs,long LastIntervalUs,long LastAgeUs,int[] ManualCauses)
{
    internal string Status => State switch {
        RecoveryState.Stabilizing => "正在重新定位双眼",
        RecoveryState.Relax => "双眼自然放松后自动恢复",
        RecoveryState.Manual => "请确认当前目标",
        _ => ""
    };
}

// Optional only in the isolated session. No timer or prediction under this
// lock other than the existing action deadlines. The two hooks are inserted
// before every clear and before the existing manual request, respectively.
internal sealed partial class Session
{
    private sealed class Continuity
    {
        internal const long Limit=500_000;
        internal const long RelaxSpan=60_000;
        internal readonly int[] ByReason=new int[Enum.GetValues<Loss>().Length];
        internal readonly int[] ByEpisode=new int[Enum.GetValues<Loss>().Length];
        internal readonly int[] ManualCauses=new int[Enum.GetValues<Recheck>().Length];
        internal bool InSubmit,Pending,Blocked,Reacquired;
        internal int Rests,Automatic,Manual,Confirmed,Requests;
        internal long Since,LastGood,LockedId,MaxRecovery,MaxHandoff,LastInterval,LastAge;
        internal Frame Incoming;
        internal Position Spot,Locked,CandidateSpot;
        internal long CandidateAt;
        internal void Handoff(Ticket key,long now)
        {
            if(!Pending || LastAge>=0 || key.ArrivalUs<=LastGood || now<key.ArrivalUs) return;
            LastInterval=key.ArrivalUs-LastGood;
            LastAge=now-key.ArrivalUs;
            MaxHandoff=Math.Max(MaxHandoff,LastInterval+LastAge);
        }
        internal Loss Fault;
        internal void ClearEvidence() { Rests=0; Since=0; Reacquired=false; }
        internal void Block(Recheck reason)
        {
            if(!Blocked && Pending)
            {
                Manual++;
                ManualCauses[(int)reason]++;
            }
            Blocked=true;
            ClearEvidence();
        }
        internal void Finish()
        {
            if(Pending && Blocked) Confirmed++;
            Pending=Blocked=false;
            ClearEvidence();
        }
    }

    private Continuity? recovery;
    internal void EnableContinuity()
    {
        lock(sync)
        {
            if(recovery!=null || phase!=Phase.Paused || lastCapture!=0) throw new InvalidOperationException();
            recovery=new();
        }
    }

    internal RecoveryInfo ContinuityReport()
    {
        lock(sync)
        {
            var r=recovery??throw new InvalidOperationException();
            var state=phase!=Phase.Running ? RecoveryState.Off :
                target!=0 ? RecoveryState.Active : request!=null ? RecoveryState.Manual :
                !r.Pending || r.Blocked ? RecoveryState.Finding :
                r.Reacquired ? RecoveryState.Relax : RecoveryState.Stabilizing;
            return new(state,r.ByEpisode.Sum(),r.ByReason.Sum(),r.Automatic,r.Manual,r.Confirmed,r.Requests,
                [..r.ByReason],[..r.ByEpisode],r.MaxRecovery,r.MaxHandoff,r.LastInterval,r.LastAge,[..r.ManualCauses]);
        }
    }

    // Capture before starting any slow operation. Never retag its result with
    // a version read on completion. This also fences work racing a timer.
    internal (View View,long Barrier,bool Predict) BeforeTracking()
    {
        lock(sync)
        {
            var r=recovery??throw new InvalidOperationException();
            return (Read(),barrier,phase==Phase.Running && (target!=0 || r.Pending && !r.Blocked));
        }
    }

    internal void Present(Frame frame,Position spot,Loss fault)
    {
        lock(sync)
        {
            var r=recovery??throw new InvalidOperationException();
            Settle();
            if(frame.Version.Run==version.Run && phase==Phase.Running) r.Handoff(frame.Key,now);
            if(phase!=Phase.Running || frame.Version!=version || frame.Key.ArrivalUs<=barrier)
            {
                // A lost deadline can invalidate the ticket while the locator
                // discovers ambiguity. It can still veto, never grant, re-entry.
                if(phase==Phase.Running && r.Pending && frame.Version.Run==version.Run &&
                    frame.Key.ArrivalUs>r.LastGood && (Danger(fault) ||
                    fault==Loss.None && (!spot.Continuous(r.Locked) || frame.Target!=r.LockedId)))
                    r.Block(Danger(fault)?Classify(fault):Recheck.Continuity);
                Schedule();
                return;
            }
            if(fault==Loss.None && !spot.Valid) fault=Loss.Invalid;
            if(fault==Loss.None && target!=0 && frame.Target!=target) fault=Loss.Changed;
            if(fault==Loss.None && frame.Sight!=Sight.Visible) fault=Loss.Ambiguous;
            if(fault==Loss.None && frame.Target<=0) fault=Loss.Invalid;
            r.InSubmit=true;
            r.Fault=fault;
            r.Incoming=frame;
            r.Spot=spot;
            var old=request;
            try
            {
                Submit(fault!=Loss.None ? frame with { Sight=Sight.Unreliable, Prediction=null } : frame);
                r.Handoff(frame.Key,now);
                if(request!=null && request!=old) r.Requests++;
                if(phase==Phase.Running && target!=0 && lastCapture==frame.Key.Capture &&
                    fault==Loss.None && frame.Target==target)
                {
                    r.LastGood=frame.Key.ArrivalUs;
                    r.Locked=spot;
                    r.LockedId=target;
                }
            }
            finally { r.InSubmit=false; r.Incoming=default; r.Spot=default; r.Fault=Loss.None; }
        }
    }

    private static bool Danger(Loss why) => why is Loss.Invalid or Loss.Ambiguous or Loss.Jump or Loss.Changed;

    private static Recheck Classify(Loss why) => why switch {
        Loss.Ambiguous=>Recheck.Ambiguous,
        Loss.Jump or Loss.Changed=>Recheck.Continuity,
        _=>Recheck.Invalid
    };

    private void ObserveBoundary(Cause cause,bool lost)
    {
        if(recovery is not { } r) return;
        if(!lost && cause==Cause.Ready && target!=0)
        {
            r.Locked=r.CandidateSpot;
            r.LockedId=target;
            r.LastGood=r.CandidateAt;
            r.CandidateAt=0;
            r.Finish();
            return;
        }
        r.CandidateAt=0;
        if(!lost || cause is not (Cause.Missing or Cause.InvalidFrame or Cause.TargetLost or Cause.Expired))
        {
            if(cause is Cause.Closed or Cause.Device or Cause.Worker or Cause.Channel or Cause.Control or
                Cause.Heartbeat or Cause.NoProgress or Cause.Clock or Cause.Prediction or Cause.Timer)
            {
                // A stopped episode is neither a manual request nor a recovery.
                r.Pending=false;
                r.ClearEvidence();
                r.Locked=r.CandidateSpot=default;
            }
            else if(r.Pending || lost && target!=0) r.Block(Recheck.Explicit);
            return;
        }
        var k=r.Incoming.Key;
        var why=cause switch {
            Cause.Expired=>Loss.Expired,
            Cause.TargetLost=>Loss.Changed,
            // FrameBridge marks an exposure repeated under a NEW delivery.
            // Still reject the delivery and release immediately. Only later
            // distinct checked exposures may provide evidence for recovery.
            Cause.InvalidFrame when r.InSubmit && r.Fault==Loss.SourceGap &&
                k.Run==1 && k.Current(now) && k.Capture>lastCapture && k.ArrivalUs>lastArrival &&
                k.Source==lastSource=>Loss.SourceGap,
            Cause.InvalidFrame when r.InSubmit && k.Run==1 && k.Slot is >=0 and <3 &&
                k.Capture>lastCapture && k.Source>lastSource && k.ArrivalUs>lastArrival &&
                now-k.ArrivalUs>=Ticket.Deadline=>Loss.Stale,
            Cause.InvalidFrame=>Loss.Invalid,
            _=>r.Fault==Loss.None?Loss.Invalid:r.Fault
        };
        r.ByReason[(int)why]++;
        if(target!=0)
        {
            r.ByEpisode[(int)why]++;
            r.Pending=true;
            r.Blocked=false;
            r.LastInterval=r.LastAge=-1;
        }
        r.ClearEvidence();
        if(!r.InSubmit && why!=Loss.Expired || Danger(why) || Danger(r.Fault))
        {
            r.Block(Classify(Danger(r.Fault)?r.Fault:why));
            requireConfirmation=true;
        }
        if(r.Pending && (r.LastGood==0 || now-r.LastGood>=Continuity.Limit)) r.Block(Recheck.Timeout);
    }

    private bool RecoverBeforeManual(long id)
    {
        if(recovery is not { } r) return false;
        if(!r.InSubmit) { r.Block(Recheck.Invalid); requireConfirmation=true; return false; }
        if(stable>1 && r.CandidateAt>0 && !r.Spot.Continuous(r.CandidateSpot))
        {
            r.Block(Recheck.Continuity);
            requireConfirmation=true;
            stable=1;
            request=null;
        }
        r.CandidateSpot=r.Spot;
        r.CandidateAt=r.Incoming.Key.ArrivalUs;
        if(!requireConfirmation || !r.Pending || r.Blocked) return false;
        if(r.Fault!=Loss.None || r.LockedId!=id || !r.Spot.Continuous(r.Locked))
        {
            r.Block(Recheck.Continuity);
            return false;
        }
        var k=r.Incoming.Key;
        if(!r.Reacquired)
        {
            if(now-r.LastGood>=Continuity.Limit) { r.Block(Recheck.Timeout); return false; }
            r.Reacquired=stable>=3;
        }
        if(r.Incoming.Prediction!=Step.Rest)
        {
            r.Rests=0;
            r.Since=0;
            return true;
        }
        if(r.Rests++==0) r.Since=k.ArrivalUs;
        if(!r.Reacquired || r.Rests<3 || k.ArrivalUs-r.Since<Continuity.RelaxSpan) return true;
        r.Automatic++;
        r.MaxRecovery=Math.Max(r.MaxRecovery,now-r.LastGood);
        // Same lock operation as initial acquisition, no fake click. The
        // accepting neutral frame is consumed here, never passed to Actions.
        LockTarget();
        return true;
    }
}
