using System;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Rightpad.Face.Validation")]

namespace Rightpad.Face.Core;

// All records below belong to one in-memory run. No lists of frames or callbacks.
public enum StopReason
{
    None, ReleasedAll, Paused, Resumed, Calibration, TargetLost, Reconfigured, LossTimeout,
    MouseTimeout, Fault, Closed, Missing, Gap, Classification, Cancelled, Incomparable
}

public enum Activation { Press, Lock, Unlock, Tap }
public enum RoundResult { Observing, Completed, NotTriggered, WrongAction, Conflict, Ended }

public sealed record Contribution(FaceAction Action, FaceBinding Key, Activation Change,
    ExampleFrame Frame, TimeSpan PressedAt, TimeSpan? Deadline, TimeSpan? RemovedAt = null,
    StopReason RemovedBy = StopReason.None)
{
    public bool Active => Change != Activation.Unlock && RemovedAt == null;
    public bool Expired => Deadline != null && RemovedAt == Deadline && RemovedBy == StopReason.None;
}

public sealed record Decision(ExampleFrame Frame, FaceSignals Signals, TimeSpan At, FacePlan Plan,
    int Qualified, Contribution? Trigger)
{
    public bool Includes(FaceAction action) => (Qualified & (1 << (int)action)) != 0;
}

public readonly record struct RoundId(ExampleVersion Version, long TargetRevision, long Number);
public sealed record ObservationRound(RoundId Id, FaceAction Action, FacePlan Plan, TimeSpan Started,
    RoundResult Result = RoundResult.Observing, double? Peak = null, TimeSpan? Since = null,
    TimeSpan? LastAtLine = null, DecisionReason? Reason = null, Decision? Decision = null,
    TimeSpan? RelaxedAt = null, Contribution? Contribution = null, TimeSpan? FinishedAt = null)
{
    public TimeSpan? SpanAtLine => LastAtLine - Since;
}

public sealed record DecisionFacts(ExampleFrame? Evaluated, Decision? LastDecision, long Conflicts,
    long RoundNumber, ObservationRound? Current, ObservationRound? Last, StopReason LastStop,
    Contribution? LeftEye, Contribution? RightEye, Contribution? Brows, Contribution? JawLeft,
    Contribution? JawRight)
{
    public Contribution? this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}

public sealed partial class ExampleSession
{
    private readonly Contribution?[] contributions = new Contribution?[5];
    private ExampleFrame? evaluated;
    private Decision? lastDecision;
    private long conflictsInRun, roundNumber;
    private ObservationRound? currentRound, lastRound;
    private RoundId? practiceRound;
    private StopReason lastStop;
    internal long RestRevision { get; private set; }

    public DecisionFacts Facts => new(evaluated, lastDecision, conflictsInRun, roundNumber,
        currentRound, lastRound, lastStop, contributions[0], contributions[1],
        contributions[2], contributions[3], contributions[4]);

    internal bool FreshEvaluation => LastInference is { } last && last.Frame == evaluated &&
        last.Frame == LastCapture && last.Frame.Version == Version && Now - last.Frame.CapturedAt < limits.Age;

    // A relaxed toggle may still own a key.
    private bool AtRest()
    {
        if (!Active || !Confirmed || Mode != SimulationMode.Running || LossUntil != null ||
            !FreshEvaluation) return false;
        for (int i = 0; i < 5; i++)
        {
            var action = (FaceAction)i;
            if (Status(action).Reason is not (DecisionReason.Disabled or DecisionReason.OutsideScope
                or DecisionReason.Natural or DecisionReason.Released)) return false;
        }
        return true;
    }

    public RoundId? BeginObservation(ExampleVersion version, long target, long previous, FaceAction action)
    {
        if (version != Version || target != TargetRevision || previous != roundNumber ||
            currentRound != null || !AtRest() || action is < FaceAction.LeftEye or > FaceAction.JawRight ||
            !Plan[action].Enabled || (Plan.Only != null && Plan.Only != action) ||
            Status(action).TapUntil.HasValue) return null;
        var id = new RoundId(Version, target, ++roundNumber);
        lastStop = StopReason.None;
        currentRound = new(id, action, Plan, Now);
        return id;
    }

    public bool EndObservation(RoundId id, bool cancel)
    {
        if (currentRound?.Id != id) return false;
        if (cancel) Interrupt(StopReason.Cancelled);
        else Finish(RoundResult.Ended);
        return true;
    }

    internal bool ReadyForPractice => AtRest() && currentRound == null &&
        LastInference is { WholeCount: 1, RegionCount: 1, Continuous: true };

    // A manual command may supply its first new frame in the same clock tick.
    // Only the serialized artificial producer can use this admission rule.
    private bool cleanStart;
    internal RoundId? BeginPractice(FaceAction action)
    {
        cleanStart = SafeRest;
        return practiceRound = BeginObservation(Version, TargetRevision, roundNumber, action);
    }

    internal void FinishPractice(RoundId id, double peak)
    {
        if (practiceRound != id || currentRound?.Id != id || currentRound.Contribution != null) return;
        if (!AtRest() || peak <= 0) { Interrupt(StopReason.Incomparable); return; }
        currentRound = currentRound with { Peak = peak, RelaxedAt = evaluated!.Value.CapturedAt,
            Reason = currentRound.Reason ?? DecisionReason.BelowTrigger };
        Finish(RoundResult.NotTriggered);
    }

    private void Finish(RoundResult result, TimeSpan? due = null)
    {
        lastRound = currentRound! with { Result = result, FinishedAt = due ?? Now };
        currentRound = null;
    }

    private void Interrupt(StopReason reason)
    {
        lastStop = reason;
        currentRound = null;
    }

    private void RecordClear(StopReason reason)
    {
        RestRevision++;
        controlledRound = null;
        evaluated = null;
        Interrupt(reason);
        for (int i = 0; i < contributions.Length; i++)
            if (contributions[i] is { Active: true } item)
                contributions[i] = item with { RemovedAt = Now, RemovedBy = reason };
        if (!Active)
        {
            lastDecision = null;
            lastRound = null;
            roundNumber = 0;
            conflictsInRun = 0;
            Array.Clear(contributions);
        }
    }

    private void RecordTapExpiry(TimeSpan due)
    {
        for (int i = 0; i < contributions.Length; i++)
        {
            if (contributions[i] is not { Active: true } pulse || pulse.Deadline != due) continue;
            var expired = contributions[i] = pulse with { RemovedAt = due };
            if (currentRound is { } round && round.Contribution == pulse)
            {
                currentRound = round with { Contribution = expired };
                if (round.RelaxedAt.HasValue) Finish(RoundResult.Completed, due);
            }
        }
    }

    // Called before the next frame can erase the winner, tie mask or release reason.
    private void RecordDecision(ExampleObservation observation, bool suppressed)
    {
        var frame = observation.Frame;
        var signals = observation.Signals;
        evaluated = suppressed ? null : frame;
        if (evaluator.SampleGap || !SafeRest) RestRevision++;
        for (int i = 0; i < contributions.Length; i++)
        {
            if (contributions[i] is not { Active: true, Change: Activation.Press } hold) continue;
            var status = Status(hold.Action);
            if (!status.Contributing)
                contributions[i] = hold with { RemovedAt = Now, RemovedBy = suppressed ? StopReason.Missing :
                    status.Reason == DecisionReason.Released ? StopReason.None : StopReason.Classification };
        }
        Contribution? triggered = null;
        if (LastTriggered is { } action)
        {
            var lane = Status(action);
            var kind = Plan[action].Mode switch
            {
                TriggerMode.Toggle => lane.Contributing ? Activation.Lock : Activation.Unlock,
                TriggerMode.Tap => Activation.Tap,
                _ => Activation.Press
            };
            triggered = contributions[(int)action] = new(action, Plan[action].Binding!.Value, kind,
                frame, Now, lane.TapUntil);
        }
        if (evaluator.Qualified != 0)
        {
            lastDecision = new(frame, signals, Now, Plan, evaluator.Qualified, triggered);
            if (triggered == null) conflictsInRun++;
        }

        if (currentRound is not { } round) return;
        var target = round.Action;
        if (frame.CapturedAt < round.Started || (frame.CapturedAt == round.Started && round.Id != practiceRound))
        {
            if (!AtRest()) Interrupt(StopReason.Incomparable);
            return;
        }
        if (suppressed || !signals.Available(target) || evaluator.SampleGap)
        {
            Interrupt(evaluator.SampleGap ? StopReason.Gap : StopReason.Missing);
            return;
        }
        // A relaxed tap can outlive its expression. Only that exact pulse may complete it.
        if (round.RelaxedAt.HasValue) return;
        var state = Status(target);
        var reason = state.Reason;
        if (reason is DecisionReason.BothEyes or DecisionReason.Ambiguous or DecisionReason.NeedNatural)
        {
            if (evaluator.Qualified == 0) { Interrupt(StopReason.Classification); return; }
        }
        if (reason is not (DecisionReason.Natural or DecisionReason.Released))
        {
            double level = signals[target]!.Value;
            round = round with { Peak = Math.Max(round.Peak ?? 0, level), Reason = reason };
            if (state.CandidateSince is { } since)
                round = round with { Since = since, LastAtLine = reason == DecisionReason.FinalCheck ?
                    round.LastAtLine : frame.CapturedAt };
        }
        currentRound = round;
        if (evaluator.Qualified != 0)
        {
            currentRound = round with { Decision = lastDecision, Contribution = triggered };
            if (triggered == null) Finish(RoundResult.Conflict);
            else if (triggered.Action != target) Finish(RoundResult.WrongAction);
            else currentRound = currentRound with { Since = evaluator.WinningSince,
                LastAtLine = frame.CapturedAt };
            return;
        }
        if (reason != DecisionReason.Released || round.Contribution == null) return;
        var actual = contributions[(int)target]!;
        currentRound = round with { RelaxedAt = frame.CapturedAt, Contribution = actual };
        if (actual.Change is Activation.Lock or Activation.Unlock || actual.Expired ||
            (actual.Change == Activation.Press && !actual.Active && actual.RemovedBy == StopReason.None))
            Finish(RoundResult.Completed);
    }
}
