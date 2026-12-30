using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

// The phase is the output of the existing TCN classifier, in anatomical order.
// Stamp the version before producing a result. A malformed prediction must
// enter the same version gate as a valid one, even if an owner is still down.
internal readonly record struct Frame(VersionTag Version, Ticket Key, long Target, Sight Sight, Step? Prediction)
{
    internal static Frame FromLogits(VersionTag version, Ticket key, long target, Sight sight,
        ReadOnlySpan<float> logits)
    {
        Step? phase;
        try { phase = Tcn.Classifier.Read(logits); }
        catch (InvalidDataException) { phase = null; }
        return new(version, key, target, sight, phase);
    }
}

internal sealed partial class Actions
{
    private readonly Tcn.Cycle cycle = new();
    private readonly long[] tapEnd = new long[2];
    private Intent direction;
    private long since;
    private bool pending;
    internal Intent Light { get; private set; }

    // Called on every session fence, including target confirmation and manual release.
    private void ResetGesture()
    {
        cycle.Break();
        Array.Clear(tapEnd);
        Light = direction = None;
        since = 0;
        pending = false;
    }

    internal void Receive(Plan plan, VersionTag version, Ticket key, Step phase, long now)
    {
        var decision = cycle.Receive(key.ArrivalUs, phase);
        Light = decision.Light;
        ReleaseHoldsExcept(Light, version, now,
            phase is Step.Rest or Step.ReleaseLeft or Step.ReleaseRight ? Cause.Relaxed : Cause.Conflict);

        // As in stage 7, the optional output delay runs in parallel with confirmation.
        // Raw direction can only start or reset this clock.
        var side = phase switch { Step.Left => Left, Step.Right => Right, _ => None };
        if (side != direction)
        {
            direction = side;
            since = key.ArrivalUs;
            pending = false;
        }

        // Only a new Start can grant a press, click or toggle. A later frame
        // can finish an explicit delay only while the same light stays on.
        if (Light == None) { pending = false; return; }
        int index = Light == Left ? 0 : 1;
        // A delayed result may arrive after the previous tap has already been
        // released. Compare its first capture, not the current holder, to the deadline.
        if (decision.Start != None) pending = since >= tapEnd[index];
        if (!pending || key.ArrivalUs - since < plan[Light].DelayMs * 1000L) return;
        pending = false;
        Fire(plan, Light, version, now);
        if (held[index] is { Mode: Tap } tap) tapEnd[index] = tap.TapUntil;
    }
}
