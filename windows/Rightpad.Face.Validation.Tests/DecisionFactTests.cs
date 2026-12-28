using System;
using System.Threading;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static RoundId Watch(ExampleSession s, FaceAction action = Brows) =>
        s.BeginObservation(s.Version, s.TargetRevision, s.Facts.RoundNumber, action)
            ?? throw new InvalidOperationException("not ready for observation");

    private static void FactAdmission()
    {
        var s = new ExampleSession(Limits, Five);
        s.Heartbeat(s.Version, s.Now);
        Feed(s, 1, Raised(95));
        var candidate = s.LastInference!.Value.Frame;
        Check(s.Facts.Evaluated == null && s.ConfirmExample(candidate), "unconfirmed evidence");
        Check(s.BeginObservation(s.Version,s.TargetRevision,0,Brows) == null, "no new natural");
        Feed(s, 2, Neutral);
        s.Pause(s.Version);
        Feed(s, 3, Raised(98));
        Check(s.LastInference?.CompletedAt == Ms(3) && s.Facts.Evaluated == null, "pause");
        s.Resume(s.Version);
        Feed(s, 4, Neutral);
        var id = Watch(s);
        var frame = s.LastCapture;
        Check(Feed(s,4,Raised(94)) == HoldChange.Ignored && s.Facts.Evaluated == frame, "duplicate");
        Feed(s,5,Raised(69.8));
        Check(s.Facts.Current?.Peak == 69.8 && s.Facts.Current.Reason == DecisionReason.BelowTrigger,
            "rounding changed eligibility");
        Feed(s,6,Raised(95),506);
        Check(s.Facts.Current?.Peak == 69.8 && s.Facts.Evaluated?.CapturedAt == Ms(5), "expired peak");
        Feed(s,507,Raised(95));
        Check(s.Facts.LastStop == StopReason.Gap && !s.EndObservation(id,false) && !s.IsHeld, "gap");
        Feed(s,508,Neutral);
        Watch(s);
        Feed(s,509,LostBrow);
        Check(s.Facts.LastStop == StopReason.Missing && s.Facts.Last == null, "missing = zero");
    }

    private static void FactHolds()
    {
        var s = OpenActions(Five);
        var id = Watch(s);
        Feed(s,10,Raised(70));
        var original = s.Facts;
        Feed(s,11,Raised(95));
        Feed(s,12,Raised(56));
        Check(s.Facts.Brows == original.Brows && s.Facts.Last == null, "hold repeated");
        Feed(s,13,Raised(55));
        var done = s.Facts.Last!;
        Check(done.Id == id && done.Result == RoundResult.Completed && done.Peak == 95 &&
            done.Decision?.Signals.Brows == 70 && done.RelaxedAt == Ms(13) &&
            done.Contribution is { Change:Activation.Press, Active:false, RemovedBy:StopReason.None } item &&
            item.PressedAt == Ms(10) && item.RemovedAt == Ms(13) && original.Brows!.Active, "hold facts");
        Feed(s,14,Raised(70));
        Check(s.IsHeld && s.Facts.Last == done && s.Facts.Brows!.Frame != original.Brows!.Frame, "reuse");

        var toggle = OpenActions(Five with { Brows = Rule("A",Toggle) });
        foreach (bool locked in new[] { true,false })
        {
            var turn = Watch(toggle);
            int t = locked ? 10 : 20;
            Feed(toggle,t,Raised(80));
            Feed(toggle,t+1,Raised(85));
            Check(toggle.Facts.Current?.Id == turn && toggle.IsHeld == locked, "flip during hold");
            Feed(toggle,t+2,Neutral);
            Check(toggle.Facts.Last?.Id == turn && toggle.Facts.Last.Result == RoundResult.Completed &&
                toggle.Facts.Last.Contribution?.Change == (locked ? Activation.Lock : Activation.Unlock) &&
                toggle.IsHeld == locked, "wrong flip or wait for unlock");
        }
    }

    private static void FactTaps()
    {
        foreach (int relax in new[] { 11,35,40 })
        {
            var s = OpenActions(Five with { Brows = Rule("A",Tap), JawLeft = Rule("A",Toggle) });
            Feed(s,2,LeftJaw);
            Feed(s,3,Neutral);
            var key = Pad("A");
            var id = Watch(s);
            Check(Feed(s,10,Raised(90)) == HoldChange.None && s.FaceHolders(key) == 2, "aggregate");
            if (relax < 35)
            {
                Feed(s,relax,Neutral);
                Feed(s,15,Raised(80));
                Check(s.Facts.Last == null && s.Facts.Brows?.Deadline == Ms(35), "tap extended");
            }
            s.AdvanceTo(Ms(35));
            if (relax >= 35)
            {
                Check(s.Facts.Last == null && s.Facts.Current?.Contribution?.Expired == true, "early");
                Feed(s,relax,Neutral);
            }
            Check(s.Facts.Last is { Result:RoundResult.Completed, Contribution.Expired:true } end &&
                end.Id == id && end.RelaxedAt == Ms(relax) && end.Contribution.RemovedAt == Ms(35) &&
                s.FaceHolders(key) == 1 && s.Facts.JawLeft?.Active == true, "tap lost or released lock");
        }

        var newer = OpenActions(Five with { Brows = Rule("A",Tap) });
        var old = Watch(newer);
        Feed(newer,10,Raised(80));
        Feed(newer,11,Neutral);
        Check(newer.EndObservation(old,true), "cancel pulse watch");
        var next = Watch(newer,JawLeft);
        Feed(newer,12,LeftJaw);
        Feed(newer,13,Neutral);
        newer.AdvanceTo(Ms(40));
        Check(newer.Facts.Last?.Id == next && newer.Facts.Brows!.Expired, "late pulse overwrote result");
    }

    private static void FactTermination()
    {
        var s = OpenActions(Five);
        var id = Watch(s);
        Feed(s,2,Raised(80));
        Check(s.EndObservation(id,false) && !s.EndObservation(id,true) && s.IsHeld, "end cleared key");
        Feed(s,3,Neutral);
        Check(s.Facts.Last is { Result:RoundResult.Ended, Contribution.Active:true } &&
            s.BeginObservation(s.Version,s.TargetRevision,0,Brows) == null, "late click");
        var next = Watch(s);
        Feed(s,4,Raised(80));
        Check(!s.EndObservation(id,true) && s.EndObservation(next,true) && s.IsHeld, "cancel");
        Feed(s,5,Neutral);
        Check(s.Facts.Last?.Id == id && s.Facts.LastStop == StopReason.Cancelled, "late success");
        var auto = Watch(s);
        Feed(s,6,Raised(80));
        Feed(s,7,Neutral);
        Check(!s.EndObservation(auto,false) && s.Facts.Last?.Id == auto, "duplicate end");

        foreach (var why in new[] { StopReason.Paused, StopReason.Calibration, StopReason.Reconfigured,
            StopReason.ReleasedAll, StopReason.TargetLost, StopReason.Fault })
        {
            var test = OpenActions(Five);
            var current = Watch(test);
            Feed(test,10,Raised(80));
            switch (why)
            {
                case StopReason.Paused: test.Pause(test.Version); break;
                case StopReason.Calibration: test.BeginCalibration(test.Version); break;
                case StopReason.Reconfigured: test.Reconfigure(test.Version,false,Five with { Only = LeftEye }); break;
                case StopReason.ReleasedAll: test.ReleaseAll(test.Version); break;
                case StopReason.Fault: test.Fail(test.Version,ExampleFault.ChannelLost); break;
                default:
                    test.AdvanceTo(Ms(11));
                    test.Observe(Sample(test,11) with { Track=12 });
                    break;
            }
            Check(!test.EndObservation(current,false) && !test.IsHeld && test.Facts.Last == null &&
                test.Facts.LastStop == why && (why == StopReason.Fault || test.Facts.Brows?.RemovedBy == why),
                "false success on " + why);
        }
    }

    private static void FactCompetition()
    {
        var eyes = OpenActions(Five with { LeftEye = Rule("A"), RightEye = Rule("A") });
        Watch(eyes,LeftEye);
        var right = Neutral with { LeftEye=52,RightEye=82 };
        Feed(eyes,10,right);
        Check(eyes.Facts.Last == null, "companion counted");
        Feed(eyes,70,right);
        Feed(eyes,71,Neutral);
        Check(eyes.Facts.Last is { Result:RoundResult.WrongAction, Action:LeftEye,
            Decision.Signals.LeftEye:52, Decision.Signals.RightEye:82, Contribution.Action:RightEye },
            "same-key identity lost");
        foreach (bool locked in new[] { false,true })
        {
            var s = OpenActions(Five with { JawRight=Rule("B",Toggle), Brows=Rule("Y") });
            if (locked) { Feed(s,2,RightJaw); Feed(s,3,Neutral); }
            Watch(s);
            var tie = LeftJaw with { Brows=80 };
            Feed(s,10,tie);
            Feed(s,20,tie);
            Feed(s,30,LeftJaw);
            var decision = s.Facts.Last!.Decision!;
            Check(s.Facts.Last.Result == RoundResult.Conflict && s.Facts.Conflicts == 1 &&
                decision.Includes(Brows) && decision.Includes(JawLeft) && !decision.Includes(JawRight) &&
                decision.Trigger == null && decision.Plan.Brows.Binding == Pad("Y") &&
                s.IsHeld == locked && s.Status(JawRight).Contributing == locked && !s.Status(JawLeft).Contributing,
                "conflict handover");
            Feed(s,31,Neutral);
            Feed(s,32,LeftJaw);
            Check(s.LastTriggered == JawLeft, "new attempt");
            s.Reconfigure(s.Version,false,Five);
            Check(s.Conflicts == 0 && s.Facts.Conflicts == 1, "session count lost");
            s.End(s.Version);
            Check(s.Facts.Last == null && s.Facts.Conflicts == 0, "history survived");
        }
    }

    private static void FactSafety()
    {
        var s = OpenActions(Five);
        Watch(s);
        Feed(s,10,Raised(75));
        Obscure(s,20);
        s.AdvanceTo(Ms(319));
        Check(s.IsHeld && s.Facts.Current == null && s.Facts.Evaluated == null, "grace");
        s.AdvanceTo(Ms(320));
        Check(s.Facts.Brows?.RemovedBy == StopReason.LossTimeout && s.Facts.Last == null, "loss");
        var plan = Five with { JawLeft=new(true,Mouse("Left"),Toggle), Safety=new(300,1),
            Brows=Rule("A",Tap) };
        foreach (bool health in new[] { false,true })
        {
            var sample = new ExampleSession(health ? Limits with { Heartbeat=Ms(1010) } : Limits,plan);
            sample.Heartbeat(sample.Version,Ms(0));
            Confirm(sample,0);
            Feed(sample,10,LeftJaw);
            Feed(sample,11,Neutral);
            for (int i=100; i<=900; i+=100) Feed(sample,i,Neutral);
            Watch(sample);
            Feed(sample,985,Raised(80));
            Feed(sample,986,Neutral);
            sample.AdvanceTo(Ms(1010));
            Check(sample.Facts.Last == null && !sample.IsHeld && sample.Active != health &&
                sample.Facts.LastStop == (health ? StopReason.Fault : StopReason.MouseTimeout) &&
                (health || sample.Facts.Brows is { RemovedBy:StopReason.MouseTimeout, Expired:false }),
                "protection became success");
        }
    }

    private static void UnattendedTap()
    {
        using var sim = new ScheduledSimulation(Limits, Five with { Brows=Rule("A",Tap) });
        StartTimed(sim);
        var before = sim.Snapshot;
        var id = sim.BeginObservation(before.Version,before.TargetRevision,0,Brows);
        sim.Observe(TimedInput(sim,3,Raised(90)));
        sim.Observe(TimedInput(sim,4,Neutral));
        Thread.Sleep(150);
        var result = sim.Snapshot.Facts.Last;
        Check(id.HasValue && result?.Id == id && result!.Result == RoundResult.Completed &&
            result.Contribution!.Expired && result.Contribution.Deadline - result.Contribution.PressedAt == Ms(25) &&
            result.FinishedAt >= result.Contribution.Deadline && result.FinishedAt >= result.RelaxedAt,
            "missing independent expiry");
    }
}
