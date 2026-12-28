using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// One user request can observe several manual segments. A segment's RoundId
// remains owned by the evaluator and is never recycled for the next attempt.
internal sealed record CheckRequest(ExampleVersion Version, long Target, long Number,
    FaceAction Action, PracticeConditions Conditions);
internal sealed record ActionCheck(CheckRequest Request, bool WaitingForRest,
    RoundId? Segment = null, PracticeResult? Best = null, double? Recent = null, bool Finishing = false,
    PracticeTrial? Trial = null);
internal sealed record CheckResult(long Number, double? Recent, int HeldMask = 0);

internal sealed partial class ScheduledSimulation
{
    private bool CheckReady(FaceAction action) =>
        practice.Playing == null && session.ReadyForPractice && session.Status(action).TapUntil == null;

    internal bool StartCheck(CheckRequest request) => Apply(s =>
    {
        var action = request.Action;
        if (!s.Active || !s.Confirmed || s.Mode != SimulationMode.Running ||
            request.Version != s.Version || request.Target != s.TargetRevision ||
            request.Number != practice.CheckNumber + 1 || request.Conditions.Plan != s.Plan ||
            action is < FaceAction.LeftEye or > FaceAction.JawRight || !s.Plan[action].Enabled ||
            s.Plan.Only is { } only && only != action || practice.Check != null ||
            probeState.Phase is ProbePhase.Playing or ProbePhase.WaitingForNatural ||
            s.Facts.Current?.Id != watching ||
            s.LastInference is not { WholeCount:1, RegionCount:1, Continuous:true } last ||
            !last.Signals.Available(action) || !s.FreshEvaluation) return false;

        practice = practice with { CheckNumber = request.Number, Notice = null,
            Check = new(request,!CheckReady(action)) };
        return true;
    });

    // End the synthetic source through normal input evaluation. Finishing reserves
    // this check until an admitted rest and any outstanding tap have both settled.
    internal bool EndCheck(CheckRequest request, bool cancel) => Apply(s =>
    {
        if (practice.Check is not { Finishing:false } check || !ReferenceEquals(check.Request,request) ||
            (!cancel && check.Trial is { Replay:true }))
            return false;
        bool finishSegment = !cancel && check.Segment is { } id && watching == id &&
            (peaks[(int)request.Action] > 0 || s.Facts.Current?.Contribution != null);
        if (!finishSegment && watching is { } prior)
        {
            // Do not let a cancelled check or a pre-existing gesture publish a result.
            if (!s.EndObservation(prior,true)) return false;
            watching = null;
        }
        if (practice.Playing != null)
        {
            returnRequested = true;
            repeat = false;
            between = null;
        }
        if (finishSegment)
            practice = practice with { Check = check with { Finishing = true } };
        else if (!cancel && check.Best is { } best)
            PublishCheck(best,check,check.Recent);
        else
            practice = practice with { Check = null, Notice = cancel ?
                check.Trial is { Undo:true } ? "已取消检查，保留撤销结果" :
                check.Trial != null ? "已取消，保留试用值" : "已取消检查" : "无明确动作，无法判断" };
        return true;
    });

    private void PublishCheck(PracticeResult result, ActionCheck check, double? recent)
    {
        int held = 0;
        for (int i = 0; i < 5; i++)
            if (session.Status((FaceAction)i).Contributing) held |= 1 << i;
        var final = result with { Check = new(check.Request.Number,recent,held) };
        if (check.Trial is { } trial)
        {
            if (trial.Report(final,check.Request.Conditions) is not { } report)
            {
                InterruptCheck("示例不可比，请重新检查");
                return;
            }
            final = report;
        }
        offered = final;
        practice = practice with { Check = null, Example = null, Notice = null, Last = final };
        if (result.Peak is { } high)
        {
            var action = result.Round.Contribution?.Action ?? result.Round.Action;
            practice = practice.WithResult(action,new(result.Round.Contribution != null,high,final));
        }
    }

    private void AcceptSegment(ActionCheck check, PracticeResult result)
    {
        if (result.Round.Result == RoundResult.NotTriggered &&
            (result.Source.Kind == DemoKind.Hold || check.Best != null))
        {
            var best = check.Best == null || result.Peak >= check.Best.Peak ? result : check.Best;
            if (check.Finishing || result.Source.Kind != DemoKind.Hold) PublishCheck(best,check,result.Peak);
            else practice = practice with { Check = check with { Best = best, Recent = result.Peak, Segment = null } };
            return;
        }
        PublishCheck(result,check,result.Peak);
    }

    private void InterruptCheck(string reason)
    {
        if (practice.Check == null) return;
        practice = practice with { Check = null, Notice = practice.Check.Trial == null ?
            reason : (practice.Check.Trial.Undo ? "已撤销 · " : "试用保留 · ")+reason };
    }

    private void SettleCheck()
    {
        if (practice.Check is not { } check) return;
        if (check.Trial != null && awaitingNatural) return;
        var request = check.Request;
        if (request.Version != session.Version || request.Target != session.TargetRevision ||
            !session.Confirmed || session.Mode != SimulationMode.Running ||
            session.Facts.Evaluated == null || session.LastInference is not { } last ||
            !last.Signals.Available(request.Action))
        {
            InterruptCheck(session.Facts.LastStop switch
            {
                StopReason.Paused => "暂停，检查中断",
                StopReason.ReleasedAll => "已松开，检查中断",
                StopReason.Reconfigured => "设置变化，检查中断",
                StopReason.Calibration => "校准中，检查中断",
                StopReason.MouseTimeout => "检查已中断",
                _ => "信号失效，检查中断"
            });
        }
        else if (check.WaitingForRest && CheckReady(request.Action))
            practice = practice with { Check = check with { WaitingForRest = false } };
    }
}
