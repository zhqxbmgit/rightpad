using System;
using System.Linq;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static ActionRule Rule(string key, TriggerMode mode = Hold, int delay = 0) =>
        new(true, new(BindingKind.Xbox, key), mode, DelayMs: delay);
    private static FacePlan Five => new(Rule("LT"), Rule("RT"), Rule("A"), Rule("X"), Rule("Y"));
    private static FaceSignals Neutral => FaceSignals.Natural;
    private static FaceSignals Raised(double value) => Neutral with { Brows = value };

    private static ExampleSession OpenActions(FacePlan plan)
    {
        var s = new ExampleSession(Limits, plan);
        Check(s.Heartbeat(s.Version, s.Now), "startup");
        Confirm(s, 0);
        return s;
    }

    private static void Confirm(ExampleSession s, int time)
    {
        s.AdvanceTo(Ms(time));
        var start = Sample(s, time);
        s.Observe(start);
        Check(s.ConfirmExample(start.Frame), "confirmation");
        Feed(s, time + 1, Neutral);
    }

    private static HoldChange Feed(ExampleSession s, int capture, FaceSignals signals, int? received = null)
    {
        s.AdvanceTo(Ms(received ?? capture));
        return s.Observe(Sample(s, capture) with { Signals = signals });
    }

    private static void ActionMatrix()
    {
        foreach (var mode in Enum.GetValues<TriggerMode>())
        {
            var plan = new FacePlan(Rule("LT", mode), Rule("RT", mode), Rule("A", mode),
                Rule("X", mode), Rule("Y", mode));
            foreach (var (action, data) in new[] {
                (LeftEye, Neutral with { LeftEye = 95, RightEye = 30 }),
                (RightEye, Neutral with { RightEye = 95, LeftEye = 55 }),
                (Brows, Raised(80)), (JawLeft, Neutral with { JawLeft = 90 }),
                (JawRight, Neutral with { JawRight = 90 }) })
            {
                var s = OpenActions(plan);
                int t = action is LeftEye or RightEye ? 70 : 10;
                Feed(s, 10, data);
                if (t == 70)
                {
                    Check(!s.IsHeld, "eye triggered before observation");
                    Feed(s, t, data);
                }
                Check(s.LastTriggered == action && s.Status(action).Contributing, $"missing {action}/{mode}");
                Feed(s, t + 50, data);
                Check(s.IsHeld == (mode != Tap) && s.LastTriggered == null, "sustained repeated");
                Feed(s, t + 51, Neutral);
                Check(s.IsHeld == (mode == Toggle), "release changed wrong output");
                Feed(s, t + 52, data);
                if (t == 70) Feed(s, t + 112, data);
                Check(s.LastTriggered == action && s.IsHeld == (mode != Toggle), "second gesture");
                Console.WriteLine($"  {action} -> {plan[action].Binding?.Key} {mode}: two distinct gestures");
            }
        }
    }

    private static void Thresholds()
    {
        var s = OpenActions(Five with { Brows = Rule("A", delay: 200) });
        Feed(s, 10, Raised(69));
        Check(s.Status(Brows).CandidateSince == null, "started below trigger");
        Feed(s, 50, Raised(70));
        Feed(s, 150, Raised(68));
        Feed(s, 249, Raised(80));
        Check(!s.IsHeld, "early");
        Feed(s, 250, Raised(41));
        Check(!s.IsHeld && s.Status(Brows).Reason == DecisionReason.FinalCheck, "weak final sample");
        Check(Feed(s, 270, Raised(70)) == HoldChange.Pressed, "lost elapsed time");
        Feed(s, 280, Raised(41));
        Check(s.IsHeld && Feed(s, 281, Raised(40)) == HoldChange.Released, "release boundary");
        Feed(s, 282, Raised(70));
        Feed(s, 382, Raised(40));
        Feed(s, 482, Raised(80));
        Check(!s.IsHeld && s.Status(Brows).CandidateSince == Ms(482), "release did not cancel");
        Feed(s, 582, Raised(60));
        Check(Feed(s, 682, Raised(80)) == HoldChange.Pressed, "delayed final sample");
        var quick = OpenActions(Five);
        Check(Feed(quick, 2, Raised(70)) == HoldChange.Pressed &&
              Feed(quick, 3, Raised(40)) == HoldChange.Released &&
              Feed(quick, 4, Raised(70)) == HoldChange.Pressed, "added waiting period");
    }

    private static void Blinks()
    {
        foreach (var plan in new[] { Five, FacePlan.Demo, Five with { Only = RightEye } })
        foreach (var leftFirst in new[] { true, false })
        {
            var s = OpenActions(plan);
            var first = Neutral with { LeftEye = 95, RightEye = 25 };
            var second = Neutral with { LeftEye = 25, RightEye = 95 };
            if (!leftFirst) (first, second) = (second, first);
            Feed(s, 10, first);
            Feed(s, 50, Neutral with { LeftEye = 95, RightEye = 90 });
            Check(!s.IsHeld, "blink pressed");
            Feed(s, 90, second);
            Feed(s, 170, second);
            Check(!s.IsHeld && s.Conflicts == 0, "reopening leaked");
            Feed(s, 180, Neutral);
            Feed(s, 190, second);
            Feed(s, 250, second);
            var lastEye = leftFirst ? RightEye : LeftEye;
            bool enabled = plan[lastEye].Enabled && (plan.Only == null || plan.Only == lastEye);
            Check(s.IsHeld == enabled, "scope after blink");
        }
    }

    private static void EyeTiming()
    {
        var left = Neutral with { LeftEye = 90, RightEye = 55 };
        var s = OpenActions(Five with { LeftEye = Rule("A", delay: 100),
            RightProfile = new(ObserveMs: 35, MaxCompanion: 40) });
        Feed(s, 10, left);
        Feed(s, 70, left);
        Check(!s.IsHeld && s.Status(LeftEye).Reason == DecisionReason.WaitingDelay, "incorrect overlap");
        Feed(s, 110, left);
        Check(s.IsHeld, "serial observation and trigger delays");
        Feed(s, 120, left with { LeftEye = 66, RightEye = 60 });
        Check(s.IsHeld, "normal companion fluctuation interrupted hold");
        Check(Feed(s, 130, left with { RightEye = 90 }) == HoldChange.Released, "bilateral close");
        Feed(s, 140, left);
        Feed(s, 240, left);
        Check(!s.IsHeld, "bilateral handover");
        Feed(s, 250, Neutral);
        var right = Neutral with { LeftEye = 55, RightEye = 90 };
        Feed(s, 260, right);
        Check(s.Status(RightEye).Reason == DecisionReason.Ambiguous, "wrong personal limit");
        Feed(s, 270, Neutral);
        Feed(s, 280, right with { LeftEye = 30 });
        Feed(s, 314, right with { LeftEye = 30 });
        Check(!s.IsHeld, "early right eye");
        Feed(s, 315, right with { LeftEye = 30 });
        Check(s.LastTriggered == RightEye, "right eye not independent");
    }

    private static void EyeReversal()
    {
        foreach (var action in new[] { LeftEye, RightEye })
        {
            FaceSignals Eyes(int main, int other) => action == LeftEye ?
                Neutral with { LeftEye = main, RightEye = other } : Neutral with { RightEye = main, LeftEye = other };
            var s = OpenActions(Five with { Only = action });
            Feed(s, 10, Eyes(95, 25));
            Feed(s, 40, Eyes(55, 95));
            Feed(s, 70, Eyes(95, 25));
            Check(!s.IsHeld && s.Status(action).CandidateSince == null, "opposite closure credited as continuous");
            Feed(s, 100, Neutral);
            Feed(s, 120, Eyes(95, 25));
            Feed(s, 150, Eyes(65, 55));
            Feed(s, 180, Eyes(95, 55));
            Check(s.IsHeld, "ordinary dip lost valid time");
        }
    }

    private static void EvidenceBreaks()
    {
        // Preserve the T03 immediate withdrawal case with explicit zero grace.
        var s = OpenActions(Five with { Brows = Rule("LB", delay: 100), Safety = new(LossMs: 0) });
        Feed(s, 10, Raised(85));
        Feed(s, 111, Raised(85));
        Check(!s.IsHeld && s.Status(Brows).CandidateSince == null, "gap bridged");
        Feed(s, 112, Neutral);
        Feed(s, 120, Raised(85));
        Feed(s, 150, Neutral with { Brows = null });
        Feed(s, 220, Raised(85));
        Check(!s.IsHeld, "missing used as natural");
        Feed(s, 230, Neutral);
        Feed(s, 240, Raised(85));
        var before = s.LastInference;
        foreach (var bad in new[] { Raised(double.NaN), Neutral with { JawLeft = 101 },
                 Neutral with { JawRight = -1 }, Neutral with { RightEye = double.NegativeInfinity } })
            Check(Feed(s, 340, bad) == HoldChange.Ignored && s.LastInference == before, "bad signal committed");
        Check(Feed(s, 340, Raised(85)) == HoldChange.Pressed, "valid frame rejected");
        Feed(s, 350, Neutral with { Brows = null });
        Check(!s.IsHeld && s.Status(Brows).Reason == DecisionReason.NeedNatural, "unknown counted as release");
    }

    private static void CaptureTime()
    {
        var s = OpenActions(Five with { Brows = Rule("A", delay: 100) });
        Feed(s, 10, Raised(80));
        Feed(s, 50, Raised(80), 200);
        Check(!s.IsHeld && s.Status(Brows).Reason == DecisionReason.WaitingDelay, "receipt delay counted");
        Check(Feed(s, 110, Raised(80), 610) == HoldChange.Expired && !s.IsHeld, "expired final frame");
        Feed(s, 611, Raised(80));
        Check(!s.IsHeld && s.Status(Brows).CandidateSince == null, "gap after stale evidence");
        Feed(s, 620, Neutral);
        Feed(s, 630, Raised(80));
        Feed(s, 730, Raised(80), 760);
        Check(s.IsHeld, "fresh complete interval");
    }

    private static void EyeLock()
    {
        var s = OpenActions(Five with { LeftEye = Rule("X", Toggle) });
        var left = Neutral with { LeftEye = 90 };
        var right = Neutral with { RightEye = 90 };
        Feed(s, 10, left);
        Feed(s, 70, left);
        Feed(s, 80, left with { RightEye = 90 });
        Feed(s, 90, right);
        Feed(s, 160, right);
        Check(s.Status(LeftEye).Contributing && !s.Status(RightEye).Contributing, "lock lost or transferred");
        Feed(s, 170, Neutral);
        Feed(s, 180, left);
        Feed(s, 240, left);
        Check(!s.IsHeld && s.LastTriggered == LeftEye, "next intentional toggle");
    }

    private static void LocalEvidence()
    {
        var s = OpenActions(Five);
        var unknown = Neutral with { JawRight = null, JawLeft = 97, RightEye = null, LeftEye = 90 };
        Feed(s, 10, unknown);
        Feed(s, 70, unknown);
        Check(!s.IsHeld, "missing companion gave permission");
        Feed(s, 80, unknown with { Brows = 75 });
        Check(s.LastTriggered == Brows, "occluded jaw blocked brow");
        Feed(s, 90, Neutral);
        Feed(s, 100, Neutral with { JawLeft = 85, JawRight = 85 });
        Check(!s.IsHeld, "ambiguous jaw");
        Feed(s, 110, Neutral);
        Feed(s, 120, Neutral with { JawRight = 90, JawLeft = 10 });
        Check(s.LastTriggered == JawRight, "direction reversed");
        var scoped = OpenActions(Five with { Only = JawLeft });
        Feed(scoped, 10, Raised(100));
        Check(!scoped.IsHeld && scoped.Status(Brows).Reason == DecisionReason.OutsideScope, "scope");
        Feed(scoped, 20, Neutral with { JawLeft = 90 });
        Check(scoped.LastTriggered == JawLeft, "selected action missing");
    }

    private static void Competition()
    {
        var s = OpenActions(Five with { Brows = Rule("LB", Toggle), JawLeft = Rule("Y", Toggle, 50) });
        var jaw = Neutral with { JawLeft = 90 };
        Feed(s, 10, jaw);
        Feed(s, 20, jaw with { Brows = 70 });
        Check(s.LastTriggered == Brows && s.Status(JawLeft).CandidateSince == null, "earlier start stole turn");
        Feed(s, 70, jaw);
        Feed(s, 130, jaw);
        Check(!s.Status(JawLeft).Contributing && s.Status(Brows).Contributing, "handover");
        Feed(s, 140, Neutral);
        Feed(s, 150, jaw);
        Feed(s, 200, jaw);
        Check(s.Status(Brows).Contributing && s.Status(JawLeft).Contributing, "lost older toggle");
        Feed(s, 210, Neutral);
        Feed(s, 211, Raised(80));
        Check(!s.Status(Brows).Contributing && s.Status(JawLeft).Contributing, "unrelated lock cleared");
        Feed(s, 215, Raised(90) with { LeftEye = 95 });
        Feed(s, 220, Neutral with { LeftEye = 95 });
        Feed(s, 290, Neutral with { LeftEye = 95 });
        Check(!s.Status(LeftEye).Contributing, "early eye took over");
    }

    private static void Tied()
    {
        var s = OpenActions(Five with { JawRight = Rule("X", Toggle), Brows = Rule("X") });
        Feed(s, 10, Neutral with { JawRight = 80 });
        Feed(s, 20, Neutral);
        var collision = Raised(100) with { JawLeft = 70 };
        Feed(s, 30, collision);
        Check(s.Conflicts == 1 && s.LastTriggered == null &&
              s.Status(Brows).Reason == DecisionReason.Conflict &&
              s.Status(JawLeft).Reason == DecisionReason.Conflict, "biased tie");
        Feed(s, 40, collision);
        Feed(s, 50, Raised(100));
        Check(s.Conflicts == 1 && !s.Status(Brows).Contributing && s.Status(JawRight).Contributing,
              "tie repeated or cleared lock");
        Feed(s, 60, Neutral);
        Feed(s, 61, Raised(100));
        Check(s.LastTriggered == Brows && s.Status(JawRight).Contributing, "recovery after tie");
    }

    private static void TapLifetime()
    {
        var s = OpenActions(Five with { Brows = Rule("A", Tap) });
        Feed(s, 10, Raised(80), 110);
        Check(s.Status(Brows).TapUntil == Ms(135), "tap backdated to frame time");
        Feed(s, 110, Neutral);
        Feed(s, 120, Raised(90));
        Check(s.Status(Brows).Reason == DecisionReason.TapAlreadyActive && s.Status(Brows).TapUntil == Ms(135),
              "overlap extended tap");
        s.AdvanceTo(Ms(135) - TimeSpan.FromTicks(1));
        Check(s.IsHeld && s.AdvanceTo(Ms(135)) == HoldChange.Released, "no-frame expiry");
        Feed(s, 140, Raised(95));
        Check(!s.IsHeld && s.LastTriggered == null, "replayed while held");
        Feed(s, 141, Neutral);
        Feed(s, 142, Raised(80));
        Feed(s, 143, Neutral);
        Feed(s, 167, Raised(80));
        Check(s.IsHeld && s.Status(Brows).TapUntil == Ms(192), "same time expiry must run first");
    }

    private static void BindingLimits()
    {
        Check(FaceBinding.All.Distinct().Count() == FaceBinding.All.Count, "duplicate key");
        foreach (var binding in FaceBinding.All)
            Check((Rule("A") with { Binding = binding }).Valid, "unusable key");
        foreach (string key in new[] { "A", "B", "X", "Y", "LT", "RT", "L3", "R3", "DpadDown" })
            Check(Rule(key).Valid, "missing digital button");
        foreach (string key in new[] { "Left", "Right", "Middle", "X1", "X2" })
            Check(new FaceBinding(BindingKind.Mouse, key).Valid, "missing mouse button");
        foreach (var binding in new FaceBinding[] { default, new((BindingKind)999, "A"),
            new(BindingKind.Xbox, "LSUp"), new(BindingKind.Xbox, "LT:128"), new(BindingKind.Xbox, "Driving"),
            new(BindingKind.Keyboard, "Ctrl+A"), new(BindingKind.Keyboard, "Macro"),
            new(BindingKind.Mouse, "WheelUp"), new(BindingKind.Mouse, "LB") })
            Check(!binding.Valid, "invalid key admitted");
        var valid = Rule("A");
        foreach (var invalid in new[] { valid with { Binding = null }, valid with { Trigger = 101 },
            valid with { Trigger = 40 }, valid with { Release = -1 }, valid with { Mode = (TriggerMode)5 },
            valid with { TapMs = 0 }, valid with { TapMs = 201 }, valid with { DelayMs = -1 },
            valid with { DelayMs = 1001 }, valid with { Enabled = false, Binding = new(BindingKind.Xbox, "Bad") } })
            Check(!(Five with { LeftEye = invalid }).Valid, "invalid rule accepted");
        Check((valid with { Trigger = 1, Release = 0, TapMs = 1 }).Valid &&
              (valid with { Trigger = 100, Release = 99, TapMs = 200, DelayMs = 1000 }).Valid, "valid boundary");
    }

    private static void SymbolicKeys()
    {
        foreach (var key in FaceBinding.All)
        {
            var s = OpenActions(Five with { Brows = new(true, key) });
            Feed(s, 2, Raised(90));
            var pressed = s.Status(Brows);
            bool trigger = key.Kind == BindingKind.Xbox && key.Key is "LT" or "RT";
            Check(pressed.ActiveBinding == key && pressed.TriggerPressure == (trigger ? 255 : 0), "wrong symbol");
            Feed(s, 3, Neutral);
            Check(!s.Status(Brows).Contributing && s.Status(Brows).TriggerPressure == 0, "stuck symbol");
        }
        Console.WriteLine($"  {FaceBinding.All.Count} simulated single-key press/release pairs");
    }

    private static void AdjustmentSteps()
    {
        var rule = Rule("X", Tap);
        Check(rule.Adjust(RuleParameter.Trigger, true, true).Trigger == 75 &&
              rule.Adjust(RuleParameter.Release, false).Release == 39 &&
              rule.Adjust(RuleParameter.DelayMs, true, true).DelayMs == 10 &&
              rule.Adjust(RuleParameter.TapMs, false).TapMs == 24, "step sizes");
        var edge = rule with { Trigger = 41, DelayMs = 999, TapMs = 2 };
        Check(edge.Adjust(RuleParameter.Trigger, false, true) == edge &&
              edge.Adjust(RuleParameter.Release, true, true) == edge &&
              edge.Adjust(RuleParameter.DelayMs, true, true).DelayMs == 1000 &&
              edge.Adjust(RuleParameter.TapMs, false, true).TapMs == 1, "clamping");
    }

    private static void Sensitivity()
    {
        var rule = Rule("A", Tap, 123) with { TapMs = 31 };
        Check(rule.AdjustSensitivity(true) == (rule with { Trigger = 65, Release = 35 }), "simple step");
        Check(rule.AdjustSensitivity(true).AdjustSensitivity(false) == rule, "round trip");
        var manual = rule with { Release = 2 };
        var floor = manual.AdjustSensitivity(true);
        Check(floor == (manual with { Trigger = 68, Release = 0 }) && floor.AdjustSensitivity(true) == floor,
              "lost edited gap at floor");
        var ceiling = (rule with { Trigger = 98 }).AdjustSensitivity(false);
        Check(ceiling.Trigger == 100 && ceiling.Release == 42 && ceiling.AdjustSensitivity(false) == ceiling,
              "ceiling not clamped together");
    }

    private static void ActionReset()
    {
        var s = OpenActions(Five with { Brows = Rule("A", Toggle), JawRight = Rule("Y", Tap) });
        var old = s.Version;
        Feed(s, 10, Raised(90));
        Feed(s, 11, Neutral);
        Feed(s, 12, Neutral with { JawRight = 75 });
        Feed(s, 13, Neutral);
        Feed(s, 14, Neutral with { LeftEye = 90 });
        Check(s.Status(LeftEye).CandidateSince != null && s.Status(JawRight).TapUntil != null, "setup");
        Check(s.Reconfigure(old, false, Five with { Only = (FaceAction)99 }) == HoldChange.Ignored &&
              s.IsHeld && s.Version == old, "bad update committed");
        Check(s.Reconfigure(old, false, Five with { Only = Brows }) == HoldChange.Released &&
              !s.IsHeld && !s.Confirmed && s.Status(LeftEye).CandidateSince == null &&
              s.Status(JawRight).TapUntil == null, "old output survived");
        Confirm(s, 15);
        Feed(s, 20, Raised(85));
        s.AdvanceTo(Ms(37));
        Check(s.IsHeld && s.Fail(old, ExampleFault.DeviceDisconnected) == HoldChange.Ignored, "stale callback");
        var missing = Sample(s, 38) with { WholeCount = 0, RegionCount = 0, Track = 0,
            Continuous = false, Signals = default };
        s.AdvanceTo(Ms(38));
        Check(s.Observe(missing) == HoldChange.Released && !s.Confirmed, "target loss");
        Confirm(s, 39);
        Feed(s, 45, Raised(90));
        Check(s.Fail(s.Version, ExampleFault.WorkerExited) == HoldChange.Released &&
              !s.IsHeld && !s.Active, "worker fault");
    }
}
