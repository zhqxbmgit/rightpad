namespace Rightpad.Receiver;

// Enum order is also the left-to-right order of the floating controls.
internal enum TrialGroup { C, A, B, D }

internal sealed partial class ResampledMotion
{
    internal static readonly Cz1Parameters ReferenceC = new(160000,15000,20,1,120000,.5,2);
    private TrialGroup? trial;
    private long? earnedEnd;
    private int remaining=16;
    private bool EarnedTrial => trial is TrialGroup.A or TrialGroup.B or TrialGroup.D;

    private void ForgetEnd() { earnedEnd=null; remaining=16; }

    internal static Cz1Parameters ParametersFor(TrialGroup group) => group switch
    {
        TrialGroup.C or TrialGroup.A => ReferenceC,
        TrialGroup.B => ReferenceC with { MaxAcceleration=240000 },
        TrialGroup.D => ReferenceC with { MaxAcceleration=320000 },
        _ => throw new ArgumentOutOfRangeException(nameof(group))
    };

    internal static string TrialDescription(TrialGroup group) => group switch
    {
        TrialGroup.A => "Trial A 8ms 160000 earned",
        TrialGroup.B => "Trial B 12ms 240000 earned",
        TrialGroup.D => "Trial D 12ms 320000 earned",
        _ => throw new ArgumentOutOfRangeException(nameof(group))
    };

    internal (TrialGroup? Group,bool Idle) TrialState
    {
        get { lock(gate) return (trial,session is null && nextDeadline==0 && earnedEnd is null); }
    }

    internal bool TrySelectTrial(TrialGroup group)
    {
        lock(gate)
        {
            if(disposed || !Enum.IsDefined(group) || !directReconstruction || !TrialState.Idle ||
               !profileEnabled || !waitsForPlayout || !keepsCausalHistory || canonicalQuantizer is null ||
               period*1000!=frequency || requestedCz1Cadence!=Cz1Cadence.Hz250) return false;
            if(trial!=group)
            {
                trial=group;
                requestedProfile=MotionProfile.Cinematic;
                requestedCz1=ParametersFor(group);
                Clear(now(),aborted:false);
            }
            return IsC && cinematic.Parameters==ParametersFor(group) &&
                ReconstructionDelayMs==(group==TrialGroup.A?8:12) && PeriodMs==4;
        }
    }

    // UP freezes the earned endpoint. A zero-motion re-touch keeps this clock
    // and never adds the gap between the old UP and the new DOWN to the ledger.
    // A genuine new delta resumes the same continuous C state and output ledger.
    private void FinishEarned(long at)
    {
        bool done=cinematic.FinishEarned(targetX,targetY,ref remaining);
        var d=cinematic.IntegerDelta();
        if(d.X!=0 || d.Y!=0)
        {
            output(d.X,d.Y);
            cinematic.Commit(d.X,d.Y);
            outputEvents++;lastOutput=now();totalX+=d.X;totalY+=d.Y;
        }
        (playedX,playedY)=cinematic.Position;
        trace?.Write(MotionEventKind.Logical,at,run:run,session:session!.Value,
            x:d.X,y:d.Y,a:playedX-cinematic.LastSent.X,b:playedY-cinematic.LastSent.Y,count:generation);
        if(done && settling && releaseMarker is long end && at>=end)
        {
            cinematic.SaveNaturalCarry();
            Clear(at,aborted:false,preserveC:true);
        }
    }
}

internal sealed partial class ZhqTrackpadDynamics
{
    // Straight line to the already-earned endpoint, with decreasing weights
    // 16,15,...,1. Clip large residuals to the existing two-axis speed bound
    // before spending the taper. One step per actual wake, no stale bursts.
    internal bool FinishEarned(double x,double y,ref int remaining)
    {
        SetTarget(x,y);
        double dx=x-Position.X,dy=y-Position.Y;
        double distance=Math.Sqrt(dx*dx+dy*dy);
        double limit=Parameters.MaxVelocity*StepDt;
        double share=2d/(remaining+1);
        if(distance*share>limit)share=limit/distance;
        else if(remaining==1 || distance<.5)
        {
            Position=Target;
            Velocity=default;
            return true;
        }
        else remaining--;
        double px=Position.X+dx*share,py=Position.Y+dy*share;
        Velocity=((px-Position.X)/StepDt,(py-Position.Y)/StepDt);
        Position=(px,py);
        return false;
    }
}
