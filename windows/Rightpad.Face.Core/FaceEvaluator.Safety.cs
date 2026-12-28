using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Rightpad.Face.Stream")]

namespace Rightpad.Face.Core;

// Called only after admission, on the owner's serialized monotonic timeline.
// Health and target lifetime belong to the caller. No scheduler or device calls here.
internal sealed partial class FaceEvaluator
{
    private static readonly FaceBinding Left = new(BindingKind.Mouse, "Left");
    private static readonly FaceBinding Right = new(BindingKind.Mouse, "Right");
    private FaceSignals lastSignals;
    private bool lastCovered;

    internal TimeSpan? LossUntil { get; private set; }
    internal TimeSpan? LeftUntil { get; private set; }
    internal TimeSpan? RightUntil { get; private set; }

    private TimeSpan? MouseDeadline(FaceBinding key, TimeSpan? current, TimeSpan now) =>
        CountHolders(key) == 0 ? null : current ?? now + TimeSpan.FromSeconds(plan.Safety.MouseSeconds);

    private void Refresh(TimeSpan now)
    {
        LeftUntil = MouseDeadline(Left, LeftUntil, now);
        RightUntil = MouseDeadline(Right, RightUntil, now);
        if (!IsHeld || (!lastCovered && !LostRequiredSignal(lastSignals))) LossUntil = null;
    }

    // The owner records and resets any timeout before accepting further work.
    internal HoldChange Evaluate(FaceSignals signals, bool covered, TimeSpan captured, TimeSpan now,
        out bool suppressed, out bool expired)
    {
        lastSignals = signals;
        lastCovered = covered;
        bool missing = covered || LostRequiredSignal(signals);
        suppressed = missing || LossUntil.HasValue;
        if (missing && IsHeld)
            LossUntil ??= captured + TimeSpan.FromMilliseconds(plan.Safety.LossMs);
        else LossUntil = null;
        expired = LossUntil <= now;
        if (expired) return HoldChange.None;
        var change = Observe(signals, captured, now, suppressed);
        Refresh(now);
        return change;
    }

    internal static TimeSpan? Earlier(TimeSpan? a, TimeSpan? b) => a == null || b < a ? b : a;
    private TimeSpan? Protection => Earlier(LossUntil, Earlier(LeftUntil, RightUntil));
    internal TimeSpan? NextDeadline => Earlier(Protection, NextTap);

    internal StopReason Settle(TimeSpan now, Action<TimeSpan> recordTap)
    {
        while (NextTap is { } tap && tap <= now && (Protection is not { } safety || tap < safety))
        {
            AdvanceTo(tap);
            recordTap(tap);
            Refresh(tap);
        }
        if (Protection is { } due && due <= now)
            return due == LeftUntil || due == RightUntil ? StopReason.MouseTimeout : StopReason.LossTimeout;
        return StopReason.None;
    }
}
