namespace Rightpad.Receiver;

// Enum order is also the left-to-right order of the floating controls.
internal enum TrialGroup { C, A, B, D }

internal sealed partial class ResampledMotion
{
    internal static readonly Cz1Parameters ReferenceC = new(160000,15000,20,1,120000,.5,2);
    private TrialGroup? trial;
    private long? earnedEnd;
    private int remaining=16;
    private bool EarnedTrial => trial.HasValue;

    private void ForgetEnd() { earnedEnd=null; remaining=16; }

    internal static int TauFor(TrialGroup group) => group switch
    {
        TrialGroup.C => 20,
        TrialGroup.A => 16,
        TrialGroup.B => 12,
        TrialGroup.D => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(group))
    };

    internal static string TrialDescription(TrialGroup group) =>
        FormattableString.Invariant($"Brake 1.25x Tau{TauFor(group)} earned");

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
                cinematic.SelectLightTau(group);
                Clear(now(),aborted:false);
            }
            return IsC && cinematic.Parameters==ReferenceC && cinematic.Brake==1.25 && cinematic.ActiveTau==TauFor(group) &&
                ReconstructionDelayMs==12 && PeriodMs==4;
        }
    }
}

internal sealed partial class ZhqTrackpadDynamics
{
    // No trial selected in ordinary regression. Only the isolated entry
    // selects this fixed light brake. Saved C-Z1 validation stays unchanged.
    private int? trialTau;
    internal double ActiveTau => trialTau ?? Parameters.TauMs;
    internal double Brake => trialTau.HasValue ? 1.25 : 1;
    internal void SelectLightTau(TrialGroup group) => trialTau=ResampledMotion.TauFor(group);
}
