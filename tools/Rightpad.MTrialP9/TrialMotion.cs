using Rightpad.Receiver.TrialMath;

namespace Rightpad.Receiver;

internal enum TrialGroup { A, B, C }

// Compiled in the isolated P9 receiver only. Switch one clock and one
// output path while holding the same gate used for input and submission.
internal sealed partial class ResampledMotion
{
    private TrialGroup? trial;
    private long trialDue, trialStepUs;
    private FiniteFollower? follower;
    private readonly CanonicalPositionQuantizer zLedger = new();
    private Point2 trialOffset, trialEndpoint;
    private bool IsZ => trial == TrialGroup.B;

    internal static readonly Cz1Parameters ReferenceC = new(160000,15000,20,1,120000,.5,2);
    internal const string MDescription="P9 M-C · M8 · Tau 12 ms · 60 ms · Q0-C · 1000 Hz";
    internal const string ZDescription="P9 Z-16 · M8 · Tau 16 ms · 64 ms · Q0-C · 1000 Hz";

    internal (TrialGroup? Group,bool Idle) TrialState
    {
        get { lock(gate) return (trial,session is null && nextDeadline==0 && trialDue==0); }
    }

    internal bool TrySelectTrial(TrialGroup group)
    {
        lock(gate)
        {
            if(disposed || !Enum.IsDefined(group) || (!directReconstruction && trial is null) ||
               !TrialState.Idle || !profileEnabled || !waitsForPlayout || !keepsCausalHistory ||
               canonicalQuantizer is null || period*1000!=frequency || UsesLongDelay && !IsC ||
               requestedCz1!=ReferenceC || requestedCz1Cadence!=Cz1Cadence.Hz250) return false;
            if(trial==group) return true;
            var next=group==TrialGroup.A ? new CausalFiniteCritical(12,60,frequency) : null;
            ClearTrial();
            if(group==TrialGroup.B) follower ??= new FiniteFollower(16);
            // Direct M8 also keeps the original causal history and overflow checks.
            finiteCritical=next ?? originalKernel;
            directReconstruction=group!=TrialGroup.A;
            trial=group;
            requestedProfile=group==TrialGroup.C ? MotionProfile.Cinematic : MotionProfile.Normal;
            Clear(now(),aborted:false);
            return true;
        }
    }
    private readonly CausalFiniteCritical? originalKernel;

    public (long Generation,long? Deadline) Schedule
    {
        get { lock(gate) return trialDue==0 ? CoreSchedule : (generation,trialDue); }
    }

    private void ClearTrial()
    {
        trialDue=trialStepUs=0;
        trialEndpoint=trialOffset=default;
        follower?.Clear();
        zLedger.Reset();
    }

    private void Enqueue(TouchPacket packet,long receivedAt,double sx,double sy)
    {
        lock(gate)
        {
            if(!IsZ) { EnqueueCore(packet,receivedAt,sx,sy); return; }
            var h=packet.Header;
            bool down=h.EventType==TouchEventType.Down;
            bool accepted=!settling && session==h.SessionId && run==h.SenderRunId;
            try
            {
                if(down)
                {
                    if(run!=h.SenderRunId || (session!=null && !settling)) ClearTrial();
                    if(session==null) trialOffset=trialEndpoint;
                }
                else if(!accepted && !settling && session!=null) ClearTrial();

                EnqueueCore(packet,receivedAt,sx,sy);
                if(down || accepted) trialEndpoint=trialOffset+new Point2(targetX,targetY);
                if(down)
                {
                    if(trialDue==0) trialDue=receivedAt+period;
                    Changed?.Invoke();
                }
            }
            catch { ClearTrial(); throw; }
        }
    }

    public void Tick(long actualWake,long expectedGeneration)
    {
        lock(gate)
        {
            if(!IsZ) { TickCore(actualWake,expectedGeneration); return; }
            if(disposed || generation!=expectedGeneration || trialDue==0 || actualWake<trialDue) return;
            try
            {
                // Count actual 1 ms opportunities. Do not replay stale mouse
                // events after a missed wake. A constant history is exact.
                long skipped=(actualWake-trialDue)/period;
                trialDue+=(skipped+1)*period;
                long previous=trialStepUs;
                trialStepUs+=(skipped+1)*1000;
                for(int i=1;i<=Math.Min(65,skipped);i++) follower!.Step(previous+i*1000,null);
                TickCore(actualWake,expectedGeneration);
                bool released=session==null;
                var target=released ? trialEndpoint : trialOffset+new Point2(playedX,playedY);
                var value=follower!.Step(trialStepUs,target);
                zLedger.Submit(value.Position.X,value.Position.Y,SubmitTrial);
                if(released && value.Settled) ClearTrial();
            }
            catch
            {
                ClearTrial();
                Clear(now(),aborted:true);
                throw;
            }
        }
    }

    private void SubmitTrial(int x,int y)
    {
        output(x,y);
        outputEvents++;lastOutput=now();totalX+=x;totalY+=y;
    }
}
