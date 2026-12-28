using System;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;

namespace Rightpad.Face.Validation;

internal enum DemoKind { Normal, Light, Short, Twice, Hold, Blink, LeftWithRight, RightWithLeft, First, Together }

// Immutable source identity. A late callback cannot acquire a later play of the same pattern.
internal sealed record DemoSource(DemoKind Kind, FaceAction Action, FaceAction? Other,
    ExampleVersion Version, long Target, int Strength, long AfterFrame, bool Opposite = false,
    bool ShortBoundary = false)
{
    internal bool Single => Kind is DemoKind.Normal or DemoKind.Light or DemoKind.Short
        or DemoKind.LeftWithRight or DemoKind.RightWithLeft;
    internal bool Timed => Single || Kind == DemoKind.Twice;

    // Fixed synthetic capture slots, independent of rendering or trial values.
    internal TimeSpan Offset(int index, int? limit)
    {
        int interval = limit is int hz && hz < 20 ? (1000 + hz - 1) / hz : 50;
        // The directed short example has a last active slot at 195 ms.
        // This 45 ms interval is used only where the recognition cap allows it.
        return TimeSpan.FromMilliseconds(index * interval - (ShortBoundary && index >= 4 ? 5 : 0));
    }
    internal static FaceAction? Peer(FacePlan plan, FaceAction action, bool simultaneous)
    {
        if (plan.Only != null || !plan[action].Enabled) return null;
        foreach (var other in Order)
        {
            if (other == action || !plan[other].Enabled) continue;
            if (simultaneous && ((action <= RightEye && other <= RightEye) ||
                (action >= JawLeft && other >= JawLeft))) continue;
            return other;
        }
        return null;
    }

    private static readonly FaceAction[] Order = [Brows, JawLeft, JawRight, LeftEye, RightEye];

    private static FaceSignals Set(FaceSignals value, FaceAction action, int level) => action switch
    {
        LeftEye => value with { LeftEye = level }, RightEye => value with { RightEye = level },
        Brows => value with { Brows = level }, JawLeft => value with { JawLeft = level },
        _ => value with { JawRight = level }
    };

    private static int Wait(FacePlan plan, FaceAction action) => Math.Max(plan[action].DelayMs,
        action == LeftEye ? plan.LeftProfile.ObserveMs : action == RightEye ? plan.RightProfile.ObserveMs : 0);

    // Source amplitudes and times only. No results or changes to the active plan.
    internal FaceSignals Raw(FacePlan plan, double elapsed, int manual)
    {
        var rest = FaceSignals.Natural;
        if (Kind == DemoKind.Blink) return new(94, elapsed < 90 ? 94 : 0, 0, 0, 0);
        if (Kind == DemoKind.LeftWithRight) return new(85,56,0,0,0);
        if (Kind == DemoKind.RightWithLeft) return new(56,85,0,0,0);
        if (Other is { } peer)
        {
            if (Kind == DemoKind.First && Opposite)
            {
                bool eyes = Action is LeftEye or RightEye;
                return Set(Set(rest,Action,eyes ? 52 : 6),peer,elapsed < 240 ? (eyes ? 82 : 81) : 94);
            }
            if (Kind == DemoKind.First)
                return elapsed < 240 ? Set(rest,peer,92) : Set(rest,Action,92);
            // Offset the faster signal by the difference in required observation time.
            // Real frame filtering may still produce a single winner.
            int diff = Wait(plan,Action) - Wait(plan,peer);
            if (elapsed >= -diff) rest = Set(rest,Action,92);
            if (elapsed >= diff) rest = Set(rest,peer,92);
            return rest;
        }
        return Set(rest,Action, Kind switch
        {
            DemoKind.Light => 66, DemoKind.Hold => manual, _ => Strength
        });
    }

    internal int Duration(FacePlan plan) => Kind switch
    {
        DemoKind.Blink => 155, DemoKind.Short => 200, DemoKind.First => 620,
        DemoKind.Together => Math.Max(Wait(plan,Action),Wait(plan,Other!.Value)) + 300,
        DemoKind.LeftWithRight or DemoKind.RightWithLeft => 1000,
        _ => 450
    };
}

// Retain the settings used for the observation, never the currently selected editor row.
internal sealed record PracticeConditions(FacePlan Plan, CaptureRequest Capture, CaptureArea? Area,
    CalibrationSet Calibration, int? RecognitionLimit);

internal sealed record PracticeResult(DemoSource Source, ObservationRound Round, double? Peak,
    double? Companion, PracticeConditions Conditions, CheckResult? Check = null,
    bool CompleteExample = false, Comparison? Comparison = null);
internal sealed record RowResult(bool Fired, double Peak, PracticeResult Result)
{
    internal string PeakLabel
    {
        get
        {
            int trigger = Result.Round.Plan[Result.Round.Action].Trigger;
            // Don't round a near miss up to the threshold. The details retain precision.
            return !Fired && Peak < trigger && Math.Round(Peak) >= trigger ? $"<{trigger}%" : $"{Peak:0}%";
        }
    }
}

internal sealed record PracticeStatus(DemoSource? Playing = null, PracticeResult? Last = null,
    RowResult? Left = null, RowResult? Right = null, RowResult? Brow = null,
    RowResult? JawL = null, RowResult? JawR = null, string? Notice = null,
    DemoSource? Example = null, long AfterFrame = 0, TimeSpan? BlinkUntil = null,
    long CheckNumber = 0, ActionCheck? Check = null)
{
    // An explicit directory example gets a clean display. The session's independent
    // results survive, including when a blink produces no new observation round.
    internal PracticeResult? VisibleLast => Example == null || ReferenceEquals(Last?.Source,Example) ? Last : null;
    internal RowResult? VisibleRow(FaceAction action) =>
        Example == null || ReferenceEquals(this[action]?.Result.Source,Example) ? this[action] : null;

    internal RowResult? this[FaceAction action] => action switch
    {
        LeftEye => Left, RightEye => Right, Brows => Brow, JawLeft => JawL, _ => JawR
    };

    internal PracticeStatus WithResult(FaceAction action, RowResult row) => action switch
    {
        LeftEye => this with { Left = row }, RightEye => this with { Right = row },
        Brows => this with { Brow = row }, JawLeft => this with { JawL = row }, _ => this with { JawR = row }
    };
}

internal sealed partial class ScheduledSimulation
{
    private PracticeStatus practice = new();
    private RoundId? watching;
    private TimeSpan? onset, between;
    private bool repeat, returning, returnRequested;
    private readonly double[] peaks = new double[5];
    private PracticeConditions? conditions;
    private bool sawBothEyes;

    internal bool StartPractice(ExampleVersion expected, long target, FaceAction selected,
        DemoKind kind, int strength, bool fromDirectory = false) => Apply(s =>
    {
        if (practice.Check?.WaitingForRest == true || practice.Playing != null || s.Version != expected || s.TargetRevision != target ||
            !s.ReadyForPractice || strength is < 0 or > 100 || selected is < LeftEye or > JawRight ||
            kind is < DemoKind.Normal or > DemoKind.Together ||
            probeState.Phase is ProbePhase.Playing or ProbePhase.WaitingForNatural) return false;
        var action = kind switch
        {
            DemoKind.LeftWithRight => LeftEye, DemoKind.RightWithLeft => RightEye, _ => selected
        };
        FaceAction? other = null;
        if (kind is DemoKind.First or DemoKind.Together)
        {
            other = DemoSource.Peer(s.Plan,selected,kind == DemoKind.Together);
            if (other == null) return false;
        }
        if (s.Status(action).TapUntil != null) return false;
        // In a directed check prefer the opposite side when it can compete.
        FaceAction? opposite = action switch
        {
            LeftEye => RightEye, RightEye => LeftEye, JawLeft => JawRight, JawRight => JawLeft, _ => null
        };
        bool paired = kind == DemoKind.First && practice.Check?.Request.Action == action &&
            opposite is { } peer && s.Plan[peer].Enabled;
        var source = new DemoSource(kind,action,paired ? opposite : other,s.Version,s.TargetRevision,
            strength,s.LastCapture!.Value.Number,paired,kind == DemoKind.Short &&
                practice.Check is { Request.Conditions.RecognitionLimit: null or >= 23 });
        practice = practice with { Playing = source, Notice = null,
            Example = practice.Check != null ? practice.Example : fromDirectory ? source : null,
            BlinkUntil = null };
        repeat = kind == DemoKind.Twice;
        StartSegment(source);
        return true;
    });

    // A held example can cross the release line without a click on Relax.
    // Only a subsequent rise needs a new observation. Do not log the idle
    // samples between the two gestures or reuse the completed check.
    internal bool ContinueHold(DemoSource source, double level) => Apply(s =>
    {
        if (!ReferenceEquals(practice.Playing,source) || source.Kind != DemoKind.Hold ||
            returning || returnRequested) return false;
        if (watching != null || !s.Plan[source.Action].Enabled || level <= s.Plan[source.Action].Release)
            return true;
        if (!s.ReadyForPractice || s.Status(source.Action).TapUntil != null) return false;
        StartSegment(source);
        return watching != null;
    });

    private void StartSegment(DemoSource source)
    {
        onset = between = null;
        returning = returnRequested = false;
        Array.Clear(peaks);
        conditions = null;
        sawBothEyes = false;
        nextSlot = 0;
        savedAtStart = baselineEpoch;
        reproducible = source.Single;
        practice = practice with { AfterFrame = session.LastCapture!.Value.Number };
        var check = practice.Check is { WaitingForRest:false } ready ? ready : null;
        watching = source.Kind == DemoKind.Blink ? null : session.BeginPractice(check?.Request.Action ?? source.Action);
        if (check != null && watching.HasValue)
            practice = practice with { Check = check with { Segment = watching } };
    }

    private void StopPractice(string? notice = null)
    {
        if (watching is { } id) session.EndObservation(id,true);
        watching = null;
        practice = practice with { Playing = null, Notice = notice ?? practice.Notice };
    }

    // Called both on clock wakes and before/after commands, never by Snapshot.
    private void SettlePractice()
    {
        SettleTrial();
        SettleCheck();
        SettleSegment();
        SettleCheck();
    }

    private void SettleSegment()
    {
        if (!session.Active)
        {
            watching = null;
            anchor = null;
            offered = null;
            practice = new();
            return;
        }
        if (practice.Playing is not { } source) return;
        var facts = session.Facts;
        if (source.Version != session.Version || source.Target != session.TargetRevision ||
            !session.Confirmed || session.Mode != SimulationMode.Running || facts.Evaluated == null)
        {
            StopPractice();
            return;
        }
        if (watching is { } id && facts.Current?.Id != id)
        {
            watching = null;
            if (conditions == null || facts.Last is not { } round || round.Id != id ||
                round.Result is not (RoundResult.WrongAction or RoundResult.Conflict or
                    RoundResult.NotTriggered or RoundResult.Completed))
            {
                if (practice.Check?.Segment == id)
                    InterruptCheck(facts.LastStop switch
                    {
                        StopReason.Gap => "采样中断，请重试",
                        StopReason.Classification => "分类保护，放松后再试",
                        StopReason.Missing => "信号不足，请重新检查",
                        _ => "信号不明确，无法判断"
                    });
                StopPractice(practice.Notice != null ? null : facts.LastStop switch
                {
                    StopReason.Gap => "采样中断，请重试",
                    StopReason.Classification => "分类保护",
                    _ => null
                });
                return;
            }
            var actual = round.Contribution?.Action ?? round.Action;
            if (source.Action != round.Action && round.Result == RoundResult.NotTriggered)
            {
                // A companion or an unrelated edited row is not an independent
                // attempt at the check target, even if it has a nonzero peak.
                InterruptCheck("未检测到独立目标动作");
                StopPractice();
                return;
            }
            bool conflict = round.Result == RoundResult.Conflict;
            double? high = conflict ? null : peaks[(int)actual];
            double? companion = !conflict && actual is LeftEye or RightEye
                ? peaks[(int)(actual == LeftEye ? RightEye : LeftEye)] : null;
            var result = new PracticeResult(source,round,high,companion,conditions,
                CompleteExample: reproducible && returning && !returnRequested &&
                    source.Action == round.Action && practice.Check?.Best == null);
            RememberBoundary(round);
            if (practice.Check is { } check && check.Segment == id)
                AcceptSegment(check,result);
            else
            {
                if (high.HasValue)
                    practice = practice.WithResult(actual,new(round.Contribution != null,high.Value,result));
                practice = practice with { Last = result };
                offered = result;
            }
        }
        if (!returning || watching != null || between.HasValue) return;
        if (repeat)
        {
            between = session.Now;
            repeat = false;
        }
        else
        {
            if (source.Kind == DemoKind.Blink && sawBothEyes &&
                (facts.LastDecision == null || facts.LastDecision.Frame.Number <= source.AfterFrame))
                practice = practice with { BlinkUntil = session.Now + TimeSpan.FromMilliseconds(800) };
            if (source.Kind == DemoKind.Blink && practice.Check is { WaitingForRest:false })
                InterruptCheck("眨眼已过滤，无法判断");
            StopPractice();
        }
    }

    // The caller already applied the capture/recognition filter. Every supplied
    // frame goes through the same calibration and evaluator as normal observations.
    internal bool PracticeFrame(DemoSource source, ExampleFrame frame, TrialSettings settings,
        CalibrationSet calibration, bool bystander, int manual, bool relax) => Apply(s =>
    {
        if (!ReferenceEquals(practice.Playing,source) || frame.Version != source.Version ||
            frame.CapturedAt > s.Now || s.LastCapture is not { } previous ||
            frame.Number <= previous.Number || frame.CapturedAt <= previous.CapturedAt) return false;
        onset ??= frame.CapturedAt;
        if (reproducible && !returning && !returnRequested &&
            frame.CapturedAt - onset != source.Offset(nextSlot++, settings.RecognitionLimit))
        {
            reproducible = false;
            if (practice.Check?.Trial is { Replay:true })
            {
                InterruptCheck("采样时序变化，请重新检查");
                StopPractice();
                return false;
            }
        }
        var elapsed = (frame.CapturedAt - onset.Value).TotalMilliseconds;
        bool end = returning || returnRequested || relax || (source.Kind != DemoKind.Hold && elapsed >= source.Duration(s.Plan));
        var raw = end ? FaceSignals.Natural : source.Raw(s.Plan, elapsed, manual);
        var observation = ExampleDevices.Observe(frame,settings.Capture,settings.Area,calibration.Scale(raw),bystander);
        if (practice.Check is { Trial.Replay:true } check && (observation.WholeCount != 1 ||
            observation.RegionCount != 1 || observation.Track != 1 || !observation.Continuous ||
            check.Request.Conditions != new PracticeConditions(s.Plan,settings.Capture,settings.Area,
                calibration,settings.RecognitionLimit)))
        {
            InterruptCheck("示例条件变化，请重新检查");
            StopPractice();
            return false;
        }
        conditions ??= new(s.Plan,settings.Capture,settings.Area,calibration,settings.RecognitionLimit);
        s.Observe(observation,watching);
        if (s.Facts.Evaluated != frame)
        {
            InterruptCheck("信号失效，检查中断");
            StopPractice();
            return false;
        }
        // Arm on the final neutral observation. Its capture can precede the command
        // by a fraction of a millisecond. Only the next frame belongs to attempt two.
        if (between is { } rest)
        {
            if (frame.CapturedAt - rest >= TimeSpan.FromMilliseconds(600))
            {
                if (!s.ReadyForPractice) { StopPractice(); return false; }
                StartSegment(source);
            }
            return true;
        }
        if (!end)
        {
            for (int i = 0; i < peaks.Length; i++)
                peaks[i] = Math.Max(peaks[i],observation.Signals[(FaceAction)i] ?? 0);
            sawBothEyes |= s.Status(LeftEye).Reason == DecisionReason.BothEyes ||
                s.Status(RightEye).Reason == DecisionReason.BothEyes;
        }
        if (end && !returning)
        {
            returning = true;
            if (watching is { } id && s.Facts.Current is { } round)
                s.FinishPractice(id,peaks[(int)round.Action]);
        }
        return true;
    });
}
