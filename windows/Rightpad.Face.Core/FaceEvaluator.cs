using System;

namespace Rightpad.Face.Core;

public enum HoldChange { None, Pressed, Released, Ignored, Expired }
public enum DecisionReason
{
    Disabled, OutsideScope, NeedNatural, Natural, Unavailable, BelowTrigger,
    BothEyes, Ambiguous, ObservingEyes, WaitingDelay, FinalCheck, Suppressed,
    Conflict, TapAlreadyActive, Triggered, Sustained, Released
}

// A contribution belongs to one action. No device dispatch or cross-source merging here.
public readonly record struct ActionStatus(DecisionReason Reason, FaceBinding? ActiveBinding,
    TimeSpan? TapUntil, TimeSpan? CandidateSince)
{
    public bool Contributing => ActiveBinding.HasValue;
    public byte TriggerPressure => ActiveBinding is { Kind: BindingKind.Xbox, Key: "LT" or "RT" }
        ? byte.MaxValue : (byte)0;
}

internal sealed partial class FaceEvaluator
{
    private sealed class Lane(FaceAction action, ActionRule rule)
    {
        public readonly FaceAction Action = action;
        public readonly ActionRule Rule = rule;
        public bool Ready, Contributing;
        public TimeSpan? Since, TapUntil;
        public DecisionReason Reason = DecisionReason.NeedNatural;

        public void Block(DecisionReason reason)
        {
            Ready = false;
            Since = null;
            Reason = reason;
        }

        public void Fire(TimeSpan now)
        {
            Block(DecisionReason.Triggered);
            Contributing = Rule.Mode != TriggerMode.Toggle || !Contributing;
            if (Rule.Mode == TriggerMode.Tap)
                TapUntil = now + TimeSpan.FromMilliseconds(Rule.TapMs);
        }
    }

    private readonly FacePlan plan;
    private readonly Lane[] lanes;
    private Lane? owner;
    private TimeSpan? lastSample;
    private bool waitForBothOpen;
    private int tied;
    public FaceAction? Triggered { get; private set; }
    public int Qualified { get; private set; }
    public TimeSpan? WinningSince { get; private set; }
    public bool SampleGap { get; private set; }
    public int Conflicts { get; private set; }

    public FaceEvaluator(FacePlan plan)
    {
        if (!plan.Valid) throw new ArgumentException("Invalid face plan", nameof(plan));
        this.plan = plan;
        lanes = new Lane[5];
        for (int i = 0; i < lanes.Length; i++)
            lanes[i] = new((FaceAction)i, plan[(FaceAction)i]);
    }

    public ActionStatus Status(FaceAction action)
    {
        var lane = lanes[(int)action];
        return new(lane.Reason, lane.Contributing ? lane.Rule.Binding : null, lane.TapUntil, lane.Since);
    }

    public bool IsHeld
    {
        get
        {
            foreach (var lane in lanes) if (lane.Contributing) return true;
            return false;
        }
    }

    private HoldChange Change(bool wasHeld) =>
        wasHeld == IsHeld ? HoldChange.None : wasHeld ? HoldChange.Released : HoldChange.Pressed;

    public int CountHolders(FaceBinding key)
    {
        int count = 0;
        foreach (var lane in lanes)
            if (lane.Contributing && lane.Rule.Binding == key) count++;
        return count;
    }

    public bool LostRequiredSignal(FaceSignals signals)
    {
        foreach (var lane in lanes)
            if (lane.Contributing && !signals.Available(lane.Action)) return true;
        return false;
    }

    public TimeSpan? NextTap
    {
        get
        {
            TimeSpan? next = null;
            foreach (var lane in lanes)
                if (lane.TapUntil is { } due && (next is null || due < next)) next = due;
            return next;
        }
    }

    public HoldChange Reset(bool clearConflicts = true)
    {
        bool held = IsHeld;
        foreach (var lane in lanes)
        {
            lane.Block(DecisionReason.NeedNatural);
            lane.Contributing = false;
            lane.TapUntil = null;
        }
        LossUntil = LeftUntil = RightUntil = null;
        lastSignals = default;
        lastCovered = false;
        lastSample = null;
        Qualified = 0;
        WinningSince = null;
        SampleGap = false;
        waitForBothOpen = false;
        owner = null;
        Triggered = null;
        tied = 0;
        if (clearConflicts) Conflicts = 0;
        return Change(held);
    }

    // Only artificial time advances here. A tap's duration starts at admission, not capture.
    private HoldChange AdvanceTo(TimeSpan now)
    {
        bool held = IsHeld;
        foreach (var lane in lanes)
        {
            if (lane.TapUntil <= now)
            {
                lane.Contributing = false;
                lane.TapUntil = null;
            }
        }
        return Change(held);
    }

    private HoldChange Observe(FaceSignals signals, TimeSpan captured, TimeSpan now, bool suppress = false)
    {
        bool held = IsHeld;
        Triggered = null;
        bool gap = lastSample is { } last && captured - last > plan.MaxSampleGap;
        SampleGap = gap;
        lastSample = captured;
        // Check for a reversal even while the first eye is between its two thresholds.
        // Otherwise reopening from a staggered blink can inherit an earlier eye timer.
        bool reversed = (lanes[(int)FaceAction.LeftEye].Since.HasValue &&
                         signals.RightEye >= plan.RightProfile.Closed) ||
                        (lanes[(int)FaceAction.RightEye].Since.HasValue &&
                         signals.LeftEye >= plan.LeftProfile.Closed);
        if (reversed || (signals.LeftEye >= plan.LeftProfile.Closed && signals.RightEye >= plan.RightProfile.Closed))
            waitForBothOpen = true;
        else if (signals.LeftEye <= plan.LeftEye.Release && signals.RightEye <= plan.RightEye.Release)
            waitForBothOpen = false;

        // Only previously neutral actions can compete. A release frame cannot hand over ownership.
        bool occupied = suppress || owner != null || tied != 0;
        int qualified = 0;
        Lane? winner = null;
        bool ignored = false;
        foreach (var lane in lanes)
        {
            var action = lane.Action;
            var rule = lane.Rule;
            int bit = 1 << (int)action;
            if (!rule.Enabled || (plan.Only != null && plan.Only != action))
            {
                lane.Block(rule.Enabled ? DecisionReason.OutsideScope : DecisionReason.Disabled);
                continue;
            }
            var value = signals[action];
            bool eye = action is FaceAction.LeftEye or FaceAction.RightEye;
            if (!signals.Available(action))
            {
                // Never infer relaxation from missing data. The session owns the loss deadline.
                if (owner == lane && !lane.Contributing) owner = null;
                lane.Block(DecisionReason.Unavailable);
                continue;
            }
            if ((eye && waitForBothOpen) || value <= rule.Release)
            {
                bool ended = owner == lane;
                if (ended)
                {
                    owner = null;
                    if (rule.Mode == TriggerMode.Hold) lane.Contributing = false;
                }
                if (eye && waitForBothOpen) lane.Block(DecisionReason.BothEyes);
                else
                {
                    tied &= ~bit;
                    lane.Block(ended ? DecisionReason.Released : DecisionReason.Natural);
                    lane.Ready = true;
                }
                continue;
            }
            if (owner == lane)
            {
                lane.Reason = DecisionReason.Sustained;
                continue;
            }
            if (occupied)
            {
                lane.Block(DecisionReason.Suppressed);
                continue;
            }
            if (gap || !lane.Ready)
            {
                lane.Block(DecisionReason.NeedNatural);
                ignored = true;
                continue;
            }
            if (value < rule.Trigger)
            {
                lane.Reason = lane.Since is null ? DecisionReason.BelowTrigger : DecisionReason.FinalCheck;
                continue;
            }
            if (lane.TapUntil != null)
            {
                lane.Block(DecisionReason.TapAlreadyActive);
                continue;
            }
            if (!Classify(lane, signals, out int observationMs))
            {
                lane.Block(DecisionReason.Ambiguous);
                continue;
            }
            lane.Since ??= captured;
            var elapsed = captured - lane.Since.Value;
            if (elapsed < TimeSpan.FromMilliseconds(observationMs))
                lane.Reason = DecisionReason.ObservingEyes;
            else if (elapsed < TimeSpan.FromMilliseconds(rule.DelayMs))
                lane.Reason = DecisionReason.WaitingDelay;
            else
            {
                qualified |= bit;
                winner = lane;
            }
        }

        // Collect the whole frame before committing. Order and binding identity never break ties.
        Qualified = qualified;
        WinningSince = null;
        if (winner != null)
        {
            if ((qualified & (qualified - 1)) != 0)
            {
                tied = qualified;
                Conflicts++;
            }
            else
            {
                owner = winner;
                Triggered = winner.Action;
                WinningSince = winner.Since;
                winner.Fire(now);
            }
            foreach (var lane in lanes)
            {
                if ((tied & (1 << (int)lane.Action)) != 0) lane.Block(DecisionReason.Conflict);
                else if (lane.Since != null || lane.Reason == DecisionReason.BelowTrigger)
                    lane.Block(DecisionReason.Suppressed);
            }
        }
        var change = Change(held);
        return ignored && !occupied && winner == null && change == HoldChange.None
            ? HoldChange.Ignored : change;
    }

    private bool Classify(Lane lane, FaceSignals signals, out int observationMs)
    {
        observationMs = 0;
        if (lane.Action == FaceAction.Brows) return true;
        if (lane.Action == FaceAction.JawLeft) return signals.JawLeft > signals.JawRight;
        if (lane.Action == FaceAction.JawRight) return signals.JawRight > signals.JawLeft;
        bool left = lane.Action == FaceAction.LeftEye;
        var profile = left ? plan.LeftProfile : plan.RightProfile;
        observationMs = profile.ObserveMs;
        var other = left ? signals.RightEye : signals.LeftEye;
        return other <= profile.MaxCompanion && signals[lane.Action] - other >= profile.MinDifference;
    }
}
