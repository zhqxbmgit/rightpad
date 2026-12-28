using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// Summaries only. A second adjustment must not create a chain of past results.
internal sealed record Comparison(ActionRule Before, Contribution? Key, double? Peak, TimeSpan? Span, bool Undo = false)
{
    internal static Comparison From(PracticeResult result) =>
        new(result.Round.Plan[result.Round.Action], result.Round.Contribution, result.Peak, result.Round.SpanAtLine);
}

internal sealed record PracticeTrial(PracticeResult Original, TimeSpan LastNatural, bool Undo = false, bool Manual = false)
{
    internal bool Replay => !Manual && Original.CompleteExample;

    // A competition has its own verdict even if it ended the replay early.
    // Never reinterpret an actual winner or a tie as a binary miss.
    internal PracticeResult? Report(PracticeResult result, PracticeConditions expected)
    {
        if (!Replay || result.Round.Result is RoundResult.Conflict or RoundResult.WrongAction) return result;
        if (result.Round.Result is not (RoundResult.Completed or RoundResult.NotTriggered) ||
            !result.CompleteExample || result.Conditions != expected || Original.Peak != result.Peak ||
            Original.Companion != result.Companion || Original.Round.Action != result.Round.Action ||
            Original.Source with { Version=result.Source.Version, AfterFrame=result.Source.AfterFrame } != result.Source)
            return null;
        return result with { Comparison = Comparison.From(Original) with { Undo = Undo } };
    }
}

internal sealed record TrialStep(FaceAction Action, ActionRule Before, ActionRule After, long Saved,
    ExampleVersion Version, long Target, bool Recheck = false)
{
    internal bool Delay => After.DelayMs != Before.DelayMs;

    internal bool Matches(ActionRule current) =>
        current.Enabled && current.Binding == After.Binding && current.Mode == After.Mode &&
        (Delay ? current.DelayMs == After.DelayMs :
            current.Trigger == After.Trigger && current.Release == After.Release);

    internal ActionRule Restore(ActionRule current) => Delay
        ? current with { DelayMs = Before.DelayMs }
        : current with { Trigger = Before.Trigger, Release = Before.Release };
}

internal sealed record UndoOffer(TrialStep Step, PracticeResult Result, long CheckNumber, bool Replay);

internal sealed partial class ValidationWorkspace
{
    internal TrialStep? LatestStep { get; private set; }

    internal bool RecentlyEasier(FaceAction action) => LatestStep is { } step &&
        Simulation?.Snapshot is { } live && step.Version == live.Version && step.Target == live.TargetRevision &&
        step.Saved == baseline.Revision && step.Action == action && step.Matches(Draft.Plan[action]) &&
        step.After.Trigger < step.Before.Trigger;

    internal bool ApplyAdvice(PracticeResult result) =>
        CanProbe && Simulation != null && Simulation.ApplyAdvice(this,result);

    internal bool CommitAdvice(ExampleSession session, ObservationRound anchor, long rest, ActionRule rule)
    {
        var action = anchor.Action;
        var before = Draft.Plan[action];
        if (!TryPublishTrial(session,anchor,rest,Draft.WithRule(action,rule))) return false;
        LatestStep = new(action,before,rule,baseline.Revision,session.Version,session.TargetRevision);
        return true;
    }

    internal UndoOffer? UndoFor(SimulationSnapshot live)
    {
        if (!CanProbe || LatestStep is not { } step || step.Saved != baseline.Revision ||
            !step.Matches(Draft.Plan[step.Action]) || live.Version != step.Version ||
            live.TargetRevision != step.Target || live.Plan != Draft.Plan with { Only = scope } ||
            !live.PracticeReady || !live.SafeRest || live.Observation is not { Track:1 } ||
            live.Practice.Playing != null || live.Probe.Phase is ProbePhase.WaitingForNatural or ProbePhase.Playing ||
            live.Practice.VisibleLast is not { } result || result.Round.Action != step.Action) return null;

        var check = live.Practice.Check;
        if (check != null && (check is not { Trial: { Undo:false, Replay:false }, WaitingForRest:false,
                Best:null, Segment:null, Finishing:false } || !ReferenceEquals(check.Trial.Original,result)))
            return null;
        // A separate rule edit can never reuse the preceding recording.
        // After explicit confirmation a new complete example can stand on its own.
        bool fresh = result.Round.Id.Version == step.Version && result.Round.Id.TargetRevision == step.Target;
        if (check == null && !fresh && !step.Recheck) return null;
        bool replay = fresh && check == null && result.CompleteExample;
        if (replay && (!live.TrialReady ||
            result.Conditions != new PracticeConditions(live.Plan,Draft.Capture,Draft.Area,
                UsableCalibration,Draft.RecognitionLimit))) return null;
        return new(step,result,live.Practice.CheckNumber,replay);
    }

    internal bool UndoAdvice(UndoOffer offer) => CanProbe && Simulation != null && Simulation.UndoAdvice(this,offer);

    internal bool CommitUndo(ExampleSession session, TrialStep step)
    {
        if (!ReferenceEquals(step,LatestStep) || step.Saved != baseline.Revision ||
            !step.Matches(Draft.Plan[step.Action])) return false;
        var next = Draft.WithRule(step.Action,step.Restore(Draft.Plan[step.Action]));
        if (next.InvalidField != null ||
            !session.TryRevert(step.Version,step.Target,step.Action,next.Plan with { Only = scope })) return false;
        LatestStep = null;
        Draft = next;
        draftRevision++;
        return true;
    }
}

internal sealed partial class ScheduledSimulation
{
    private int nextSlot;
    private bool reproducible;
    private ObservationRound? anchor;
    private PracticeResult? offered;
    private long settledRest;
    private long baselineEpoch, savedAtStart, savedAtEnd;
    internal void BaselineChanged()
    {
        // A save receipt invalidates suggestions only. It is not a simulation tick.
        lock (gate) baselineEpoch++;
    }
    private bool awaitingNatural;

    // For multiple manual attempts the best evidence can precede the final
    // segment. Only the most recently settled segment is a valid rest boundary.
    private void RememberBoundary(ObservationRound round)
    {
        offered = null;
        anchor = round;
        settledRest = session.RestRevision;
        savedAtEnd = savedAtStart;
    }

    internal bool ApplyAdvice(ValidationWorkspace owner, PracticeResult original) => Apply(s =>
    {
        var round = original.Round;
        var action = round.Action;
        if (!ReferenceEquals(owner.Simulation,this) || !owner.CanProbe ||
            !ReferenceEquals(practice.VisibleLast,original) || !ReferenceEquals(offered,original) || practice.Check != null ||
            practice.Playing != null || probeState.Phase is ProbePhase.WaitingForNatural or ProbePhase.Playing ||
            s.LastInference is not { Track:1 } natural || anchor == null ||
            anchor.Action != action || anchor.Id.Version != round.Id.Version ||
            anchor.Id.TargetRevision != round.Id.TargetRevision ||
            (anchor.Id != round.Id && (original.Check == null || original.CompleteExample)) ||
            savedAtEnd != baselineEpoch ||
            original.Conditions != new PracticeConditions(s.Plan,owner.Draft.Capture,owner.Draft.Area,
                owner.UsableCalibration,owner.Draft.RecognitionLimit) ||
            Advice.For(original,owner.RecentlyEasier(action)).Next is not { } next ||
            !owner.CommitAdvice(s,anchor,settledRest,next)) return false;

        ArmTrial(owner,new(original,natural.Frame.CapturedAt));
        return true;
    });

    internal bool UndoAdvice(ValidationWorkspace owner, UndoOffer offer) => Apply(s =>
    {
        // Re-read after settling deadlines, under the same lock as publication.
        if (!ReferenceEquals(owner.Simulation,this) || !ReferenceEquals(owner.LatestStep,offer.Step) ||
            !ReferenceEquals(practice.VisibleLast,offer.Result) || owner.UndoFor(Snapshot) != offer ||
            s.LastInference is not { } natural || !owner.CommitUndo(s,offer.Step)) return false;
        ArmTrial(owner,new(offer.Result,natural.Frame.CapturedAt,Undo:true,Manual:!offer.Replay));
        return true;
    });

    private void ArmTrial(ValidationWorkspace owner, PracticeTrial trial)
    {
        var request = new CheckRequest(session.Version,session.TargetRevision,practice.CheckNumber+1,
            trial.Original.Round.Action,new(session.Plan,owner.Draft.Capture,owner.Draft.Area,
                owner.UsableCalibration,owner.Draft.RecognitionLimit));
        awaitingNatural = true;
        offered = null;
        practice = practice with { CheckNumber = request.Number, Notice = null, Example = null,
            Check = new(request,true,Trial:trial) };
    }

    // Called after health and safety deadlines have been settled. Do not send
    // a synthetic confirmation, relax the gap test or reuse the last frame.
    private void SettleTrial()
    {
        if (practice.Check is not { Trial: { } trial } check || !awaitingNatural) return;
        var request = check.Request;
        if (!session.Active || !session.Confirmed || session.Version != request.Version ||
            session.TargetRevision != request.Target || session.Mode != SimulationMode.Running ||
            session.Now - trial.LastNatural > session.Plan.MaxSampleGap)
        {
            InterruptCheck("条件变化，请重新检查");
            return;
        }
        if (session.LastInference == null) return;
        if (!session.SafeRest || session.LastInference.Value.Track != 1)
        {
            InterruptCheck("信号变化，请重新检查");
            return;
        }
        awaitingNatural = false;
        practice = practice with { Check = check with { WaitingForRest = false } };
        if (!trial.Replay) return;
        var source = trial.Original.Source with { Version = session.Version,
            AfterFrame = session.LastCapture!.Value.Number };
        repeat = false;
        practice = practice with { Playing = source, BlinkUntil = null };
        StartSegment(source);
    }
}
