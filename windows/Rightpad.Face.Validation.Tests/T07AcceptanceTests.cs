using System.Reflection;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void AcceptanceObstruction()
    {
        foreach (int grace in new[] { 0, 300, 2000 })
        foreach (bool recover in new[] { false, true })
        {
            if (recover && grace == 0) continue;
            var s = OpenActions(Five with { Safety = new(grace) });
            Feed(s, 10, Raised(90));
            Obscure(s, 20);
            int end = 20 + grace;
            for (int t = 70; t < end; t += 50)
            {
                Obscure(s, t);
                Check(s.Heartbeat(s.Version,s.Now), "heartbeat");
            }
            if (grace > 0)
            {
                s.AdvanceTo(Ms(end - 1));
                Check(s.IsHeld && s.LossUntil == Ms(end), "grace shifted " + grace);
            }
            if (recover)
            {
                Feed(s,end - 1,Raised(90));
                s.AdvanceTo(Ms(end));
                Check(s.IsHeld && s.LossUntil == null && s.LastTriggered == null, "old deadline");
                continue;
            }
            s.AdvanceTo(Ms(end));
            Check(!s.IsHeld && s.Active && s.Facts.LastStop == StopReason.LossTimeout, "expiry " + grace);
            Feed(s,end + 1,Raised(90));
            Check(!s.IsHeld, "replayed during obstruction");
            Feed(s,end + 2,Neutral);
            Feed(s,end + 3,Raised(90));
            Check(s.IsHeld, "fresh action unavailable");
        }
    }

    private static void AcceptanceMouse()
    {
        foreach (int seconds in new[] { 1, 120 })
        {
            var s = MouseSession(seconds:seconds);
            var phones = new SimulatedInputs();
            phones.Set(ExamplePhone.Xiaomi,Mouse("Left"),true);
            StreamUntil(s,510,Neutral);
            Feed(s,510,RightJaw);
            int end = 10 + seconds * 1000;
            StreamUntil(s,end,RightJaw);
            s.AdvanceTo(Ms(end - 1));
            Check(s.IsHeld && s.LeftUntil == Ms(end) && s.RightUntil == Ms(end + 500), "independent deadlines");
            s.AdvanceTo(Ms(end));
            Check(s.Active && !s.IsHeld && s.LeftUntil == null && s.RightUntil == null &&
                s.Facts.LastStop == StopReason.MouseTimeout && phones.Read(s,Mouse("Left")).Xiaomi,
                "global face release " + seconds);
            Feed(s,end + 1,RightJaw);
            Check(!s.IsHeld, "resumed sustained gesture");
        }
    }

    private static void AcceptanceInterruptions()
    {
        foreach (var (mode,delay) in new[] { (Hold,0), (Toggle,0), (Tap,0), (Hold,100) })
        foreach (string command in new[] { "pause", "release", "calibration" })
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows = Rule("Y",mode,delay) });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.Brows.Choose);
                var ticket = CheckStart(w);
                c.Advance(1);
                Press(w.Simulate);
                var before = sim.Snapshot;
                Check(delay == 0 ? before.Brows.Contributing : before.Brows.CandidateSince != null, "setup " + mode);
                if (command == "calibration")
                {
                    Press(w.CalibrationTab);
                    Press(CalibrationButton(w,0));
                    Check(sim.Snapshot.Mode == SimulationMode.Calibrating && !sim.Snapshot.Held &&
                        !w.CheckOnce.IsEnabled, "calibration check");
                    Click(w,"CancelCalibration");
                }
                else Press(command == "pause" ? w.Pause : w.Release);
                var after = sim.Snapshot;
                Check(after.Mode == (command == "release" ? SimulationMode.Running : SimulationMode.Paused) &&
                    !after.Held && after.Brows.CandidateSince == null && after.Brows.TapUntil == null &&
                    after.Practice is { Check:null, Playing:null, Last:null } && !sim.EndCheck(ticket,false),
                    $"stale check {mode} {delay} {command}");
                for (int i = 0; i < 3; i++) c.Tick(w,50);
                Check(!sim.Snapshot.Held && sim.Snapshot.Practice.Last == null, "late completion");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void AcceptancePulse()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { RightEye = Rule("B",Toggle), Brows = Rule("Y",Tap) });
        try
        {
            PracticeReady(w,c);
            var sim = w.Session!;
            Press(w.RightEye.Choose);
            Press(w.Once);
            var prior = FinishDemo(w,c).Last;
            var locked = sim.Snapshot.Facts.RightEye;
            Check(locked is { Active:true } && w.OutcomeTitle.Foreground == w.FindResource("Muted"), "free title");
            Press(w.Brows.Choose);
            CheckStart(w);
            c.Advance(1);
            Press(w.Simulate);
            var pulse = sim.Snapshot.Facts.Brows!;
            c.Advance(1);
            Press(w.CancelCheck);
            Check(sim.Snapshot.Practice.Last == prior && w.OutcomeTitle.Text.Contains("上一轮"), "cancelled verdict");
            Press(w.JawLeft.Choose);
            var next = CheckStart(w);
            c.Advance(1);
            Press(w.Simulate);
            Check(sim.Snapshot.JawLeft.Contributing && sim.Snapshot.Brows.Contributing, "overlap setup");
            Press(w.LeftEye.Choose);
            c.Tick(w,23);
            var due = sim.Snapshot;
            Check(due.Facts.Brows is { Expired:true } tap && tap.RemovedAt == pulse.PressedAt + Ms(25) &&
                due.Practice.Check?.Request == next && due.Practice.Last == prior && due.Facts.RightEye == locked &&
                due.JawLeft.Contributing && w.RunState.Text != "已单击", "old pulse changed current check");
            c.Advance(1);
            Press(w.EndCheck);
            Check(sim.Snapshot.Practice.Last?.Check?.Number == next.Number && sim.Snapshot.Facts.RightEye == locked &&
                w.OutcomeTitle.Foreground == w.FindResource("CheckBlue") && w.Outcome.Foreground == w.FindResource("Mint"),
                "new check title or key ownership");
            for (int i = 0; i < 30; i++)
            {
                c.Tick(w,50);
                Check(w.RunState.Text != "已单击" && sim.Snapshot.Practice.Last?.Check?.Number == next.Number,
                    "feedback transferred");
            }
        }
        finally { CloseTrial(w); }
    }

    private static void AcceptanceFirstFrame()
    {
        foreach (int due in new[] { 67, 100, 101 })
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { RecognitionLimit=15 });
            try
            {
                Press(w.Play);
                Press(w.Confirm);
                c.Tick(w,68);
                var sim = w.Session!;
                var prior = sim.Snapshot.Observation!.Value.Frame;
                Demo(w,DemoKind.Light);

                // At 30 Hz both 134 ms and 135 ms belong to capture 4. A premature
                // submission would consume 4 before the 15 Hz cap admits it.
                var filter = new LatestFrame();
                Check(w.Trial.Capture.Fps == 30 && prior.CapturedAt == Ms(68) &&
                    filter.Take(2,Ms(68),15) && !filter.Take(4,Ms(134),15) && !filter.Take(4,Ms(135),15),
                    "same-slot control");
                c.Tick(w,66);
                Check(sim.Snapshot.Observation?.Frame == prior, "cap bypassed on wake");
                c.Tick(w,due-66);
                var first = sim.Snapshot;
                Check(first.Observation?.Frame.CapturedAt == prior.CapturedAt + Ms(due) &&
                    first.Observation?.Frame.Number == prior.Number + 1, "first slot consumed " + due);
                if (due > 100)
                {
                    Check(first.Facts.LastStop == StopReason.Gap && !first.Held &&
                        first.Practice is { Playing:null, Last:null }, "real gap ignored");
                    continue;
                }
                var priorResult = FinishDemo(w,c,67).Last!;
                Check(priorResult is { Peak:66, CompleteExample:true, Round.Result:RoundResult.NotTriggered },
                    "incorrect first result");
                Press(w.Why);
                Click(w,"ApplyAdvice");
                c.Tick(w,67);
                var replay = FinishDemo(w,c,67).Last!;
                Check(replay is { Peak:66, Comparison:not null, Round.Result:RoundResult.Completed } &&
                    !sim.Snapshot.Held && w.Trial.RecognitionLimit == 15, "different replay");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void AcceptanceScope()
    {
        var clock = new ManualClock();
        var empty = clock.Open(TrialSettings.Empty);
        try
        {
            for (int i = 0; i < 5; i++)
                Check(empty.Trial.Plan[(FaceAction)i] is { Enabled:false, Binding:null, Trigger:70,
                    Release:55, DelayMs:0, TapMs:25 }, "startup rule " + i);
        }
        finally { CloseTrial(empty); }

        var basis = new CalibrationBasis(1,1,new());
        var calibration = new CalibrationSet(LeftEye:new(basis,92));
        var w = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults, Calibration=calibration }),clock:clock);
        try
        {
            Press(w.Easier);
            var draft = w.Trial.LeftEye;
            PracticeReady(w,clock);
            var sim = w.Session!;
            Press(w.Once);
            var prior = FinishDemo(w,clock).Last;
            foreach (bool cancel in new[] { false, true })
            {
                var ticket = CheckStart(w);
                for (int i = 0; i < 10; i++) clock.Tick(w,50);
                Press(w.RightEye.Choose);
                Press(w.Why);
                Click(w,"Back");
                Press(w.HidePreview);
                Press(w.PerformanceTab);
                Press(w.ActionsTab);
                Check(sim.Snapshot.Practice.Check?.Request == ticket && sim.Snapshot.Practice.Last == prior &&
                    !sim.Snapshot.Held && ticket.Action == FaceAction.LeftEye, "browsing changed check");
                Press(cancel ? w.CancelCheck : w.EndCheck);
                Check(sim.Snapshot.Practice is { Check:null } && sim.Snapshot.Practice.Last == prior &&
                    w.PracticeHelp.Text.Contains(cancel ? "取消" : "无法判断"), "neutral verdict");
                Press(w.LeftEye.Choose);
            }
            var joint = CheckStart(w);
            Press(w.CheckSettings);
            Press(w.Single);
            Check(!sim.Snapshot.Confirmed && !sim.EndCheck(joint,false), "scope retained old check");
            clock.Tick(w,50);
            Press(w.Confirm);
            clock.Tick(w,50);
            var single = CheckStart(w);
            Press(w.RightEye.Choose);
            Check(sim.Snapshot is { Confirmed:false, Held:false, Practice.Check:null, Plan.Only:FaceAction.RightEye } &&
                !sim.EndCheck(single,false) && w.Trial.LeftEye == draft && w.Workspace.Dirty &&
                w.Workspace.Confirmed == calibration, "single selection lost draft or retained check");
        }
        finally { CloseTrial(w); }
    }

    private static void AcceptanceTriple(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            CheckStart(w);
            // The directory has only two-action examples. Keep their producer
            // isolated and evaluate the three-action input as its own round.
            Demo(w,DemoKind.Together);
            var pair = FinishDemo(w,c).Last!;
            var sim = w.Session!;
            var s = sim.Snapshot;
            var id = sim.BeginObservation(s.Version,s.TargetRevision,s.Facts.RoundNumber,FaceAction.LeftEye);
            Check(id.HasValue && pair.Round.Result == RoundResult.Conflict, "observation setup");
            long frame = s.Observation!.Value.Frame.Number;
            void Supply(FaceSignals signals)
            {
                c.Advance(60);
                var at = sim.Elapsed;
                sim.Heartbeat(s.Version,at);
                sim.Observe(new(new(s.Version,++frame,at),at,1,1,1,true,signals));
            }
            var eye = Neutral with { LeftEye=85 };
            Supply(eye);
            Supply(eye with { Brows=92, JawLeft=81 });
            var live = sim.Snapshot;
            var triple = live.Facts.Last!;
            Check(triple.Id == id && triple.Result == RoundResult.Conflict && !live.Held &&
                live.Facts.Conflicts == s.Facts.Conflicts + 1 && triple.Decision!.Includes(FaceAction.LeftEye) &&
                triple.Decision.Includes(FaceAction.Brows) && triple.Decision.Includes(FaceAction.JawLeft) &&
                live.Practice.Last == pair, "three-way decision or unrelated result overwritten");

            // Render the evaluated round as a report fixture, without mutating
            // the simulation or adding an extra example to the application.
            var display = typeof(ValidationWindow).GetMethod("UpdateOutcome",BindingFlags.NonPublic | BindingFlags.Instance)!;
            var report = live with { Practice = live.Practice with { Last = pair with { Round = triple } } };
            Press(w.ActionsTab);
            Press(w.Why);
            foreach (var (width,height) in new[] { (1480,870), (1600,900), (800,530) })
            {
                UseDisplay(w,width,height);
                w.UpdateLayout();
                display.Invoke(w,[report,pair.Conditions]);
                VerifyLayout(w);
                CheckHit(w,w.Release,w.ExitButton);
                foreach (var name in new[] { "左眼闭合 · Xbox A", "双眉抬起 · Xbox Y", "下巴左移 · Xbox X" })
                    Check(HasText(w.DetailArea,name + " 未按下"), "missing " + name);
                Render(w,evidence,"triple-" + width);
            }
        }
        finally { CloseTrial(w); }
    }
}
