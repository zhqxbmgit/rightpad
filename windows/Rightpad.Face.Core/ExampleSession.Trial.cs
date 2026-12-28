using System;

namespace Rightpad.Face.Core;

public sealed partial class ExampleSession
{
    private RoundId? controlledRound;

    internal RoundId? BeginSample(FaceAction action)
    {
        if (!SafeRest || currentRound != null) return null;
        return controlledRound = BeginObservation(Version, TargetRevision, roundNumber, action);
    }

    // Deliberately narrower than normal observation: the controlled example starts
    // without any holders. An existing toggle cannot be copied, reset or inverted.
    internal bool SafeRest
    {
        get
        {
            if (!AtRest() || IsHeld || LastInference is not
                { WholeCount: 1, RegionCount: 1, Continuous: true } last ||
                Now - last.Frame.CapturedAt > Plan.MaxSampleGap) return false;
            for (int i = 0; i < 5; i++)
            {
                var action = (FaceAction)i;
                if (last.Signals[action] is not double value || value > Plan[action].Release)
                    return false;
            }
            return true;
        }
    }

    internal bool FinishSample(RoundId id)
    {
        if (controlledRound != id || currentRound?.Id != id || !SafeRest || currentRound.Contribution != null ||
            currentRound.Peak == null) return false;
        currentRound = currentRound with { RelaxedAt = evaluated!.Value.CapturedAt };
        Finish(RoundResult.NotTriggered);
        return true;
    }

    // A practice segment must have started with no holders either. In particular
    // the unlock half of a toggle cannot be reproduced from a neutral position.
    internal bool CanTrial(ObservationRound prior, long restRevision) =>
        (controlledRound == prior.Id || (practiceRound == prior.Id && cleanStart)) &&
        ReferenceEquals(lastRound, prior) && currentRound == null && SafeRest &&
        restRevision == RestRevision && prior.Id == new RoundId(Version, TargetRevision, roundNumber) &&
        prior.Result is RoundResult.Completed or RoundResult.NotTriggered && prior.Plan == Plan;

    // Only the controlled producer in Validation may request this transition.
    // Keep target continuity and stream watermarks, never carry decision evidence across it.
    internal bool TryTrial(ObservationRound prior, long restRevision, FacePlan next)
    {
        if (!CanTrial(prior,restRevision) || !next.Valid) return false;

        var action = prior.Action;
        var rule = next[action];
        return IsStep(Plan[action],rule) && PublishTrial(action,next);
    }

    private static bool IsStep(ActionRule old, ActionRule rule) =>
        rule != old && (rule == old.AdjustSensitivity(true) || rule == old.AdjustSensitivity(false) ||
            rule == old.Adjust(RuleParameter.DelayMs,false,true));

    // The inverse of a clamped step can be smaller than a normal step.
    // A manual recheck may still be waiting for its very first gesture.
    internal bool TryRevert(ExampleVersion version, long target, FaceAction action, FacePlan next)
    {
        if (Version != version || TargetRevision != target || !next.Valid ||
            action is < FaceAction.LeftEye or > FaceAction.JawRight || !Plan[action].Enabled ||
            Plan.Only is { } only && only != action || !ReadyForPractice || !SafeRest ||
            !IsStep(next[action],Plan[action])) return false;
        return PublishTrial(action,next);
    }

    private bool PublishTrial(FaceAction action, FacePlan next)
    {
        var rule = next[action];
        var allowed = action switch
        {
            FaceAction.LeftEye => Plan with { LeftEye = rule },
            FaceAction.RightEye => Plan with { RightEye = rule },
            FaceAction.Brows => Plan with { Brows = rule },
            FaceAction.JawLeft => Plan with { JawLeft = rule },
            _ => Plan with { JawRight = rule }
        };
        if (next != allowed || LastInference!.Value.Signals[action] > rule.Release) return false;

        var fresh = new FaceEvaluator(next);
        Version = Version with { Decision = checked(Version.Decision + 1) };
        versionBoundary = Now;
        controlledRound = null;
        practiceRound = null;
        LastCapture = null;
        LastInference = null;
        evaluated = null;
        Plan = next;
        evaluator = fresh;
        return true;
    }
}
