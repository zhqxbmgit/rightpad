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

    internal static double BrakeFor(TrialGroup group) => group switch
    {
        TrialGroup.C => 1,
        TrialGroup.A => 1.25,
        TrialGroup.B => 1.75,
        TrialGroup.D => 2.4,
        _ => throw new ArgumentOutOfRangeException(nameof(group))
    };

    internal static string TrialDescription(TrialGroup group) =>
        FormattableString.Invariant($"Brake {BrakeFor(group):0.00}x Tau20 earned");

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
                requestedCz1=ReferenceC;
                cinematic.SelectBrake(group);
                Clear(now(),aborted:false);
            }
            return IsC && cinematic.Parameters==ReferenceC && cinematic.Brake==BrakeFor(group) &&
                ReconstructionDelayMs==12 && PeriodMs==4;
        }
    }
}

internal sealed partial class ZhqTrackpadDynamics
{
    // Trial-only coefficient, selected once at idle. Never read speed or
    // timing to select a preset. The reference takes the unchanged Step path.
    internal double Brake { get; private set; } = 1;
    internal void SelectBrake(TrialGroup group) => Brake=ResampledMotion.BrakeFor(group);

    private int stillSteps, taper;
    private void ResetBrakeTail() { stillSteps=taper=0; }

    // Once the reconstructed endpoint has held for 8 full 4 ms intervals,
    // finish braking in a bounded taper. It cannot start unless the first
    // step fits the existing velocity toward that endpoint. No synthetic UP.
    // SetTarget cancels the taper immediately on a genuine new movement.
    private bool BrakeToRest()
    {
        const int steps=20;
        if(stillSteps<8) { stillSteps++; return false; }
        if(taper==0)
        {
            double dx=Target.X-Position.X,dy=Target.Y-Position.Y;
            double gap2=dx*dx+dy*dy;
            double toward=Velocity.X*dx+Velocity.Y*dy;
            if(gap2==0 || gap2>toward*StepDt*(steps+1)*.5) return false;
            taper=steps;
        }
        if(FinishEarned(Target.X,Target.Y,ref taper)) taper=0;
        return true;
    }

    internal bool FinishRelease(double x,double y,ref int remaining)
    {
        // UP at the same point inherits the pending countdown once.
        if(taper>0 && Target==(x,y)) remaining=taper;
        ResetBrakeTail();
        return FinishEarned(x,y,ref remaining);
    }

    // Called after C-Z1 has computed its bounded step, before integration.
    // Add resistance only parallel to the old velocity. Never multiply
    // forward/turn acceleration, and never use extra braking to launch a reverse.
    private void ApplyBrake(ref double vx,ref double vy,double dx,double dy)
    {
        double ux=Velocity.X,uy=Velocity.Y;
        double old2=ux*ux+uy*uy;
        double along=vx*ux+vy*uy;
        if(along>0 && along<old2)
        {
            double remove=Math.Min(along,(old2-along)*(Brake-1))/old2;
            vx-=remove*ux;
            vy-=remove*uy;
        }

        // Reserve stopping distance to the CURRENT reconstructed target,
        // even if a very fast pursuit has not yet requested deceleration.
        // Fixed energy bound shared by all three arms. Only remove velocity.
        double v2=vx*vx+vy*vy;
        double limit2=2*Parameters.MaxAcceleration*Math.Sqrt(dx*dx+dy*dy);
        if(v2>limit2 && vx*dx+vy*dy>0)
        {
            double ratio=Math.Sqrt(limit2/v2);
            vx*=ratio;
            vy*=ratio;
        }
    }

    // Keep the last step on the near side of each endpoint. Preserve the
    // other axis. A legitimate change of direction can move the target again.
    private static void StopAt(double from,double target,ref double to,ref double velocity)
    {
        if(from==target || (from<target ? to>=target : to<=target))
        {
            to=target;
            velocity=0;
        }
    }
}
