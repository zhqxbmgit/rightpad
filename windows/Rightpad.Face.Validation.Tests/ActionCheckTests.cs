using System;
using System.Windows;
using System.Windows.Automation;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static CheckRequest CheckStart(ValidationWindow w)
    {
        CheckHit(w,w.CheckOnce);
        var start = BoundsOf(w,w.CheckOnce);
        Press(w.CheckOnce);
        CheckHit(w,w.EndCheck,w.CancelCheck);
        Check(!start.IntersectsWith(BoundsOf(w,w.EndCheck)) && !start.IntersectsWith(BoundsOf(w,w.CancelCheck)),
            "start overlaps end or cancel");
        return w.Session!.Snapshot.Practice.Check?.Request ?? throw new InvalidOperationException("check not armed");
    }

    private static void CheckCompact(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with
        {
            LeftEye = new(true,new(BindingKind.Keyboard,"Print Screen")),
            RightEye = new(true,new(BindingKind.Keyboard,"NumpadEnter"))
        });
        try
        {
            PracticeReady(w,c);
            var sim = w.Session!;
            foreach (var (width,height) in new[] {(1480,870),(1120,680),(800,530)})
            {
                UseDisplay(w,width,height);
                VerifyLayout(w);
                Check(BoundsOf(w,w.PracticeHelp).Right < BoundsOf(w,w.CheckOnce).Left &&
                    w.CheckOnce.ActualHeight >= 36, $"check target {width}: {w.CheckOnce.RenderSize}");
            }
            c.Advance(1); Press(w.Simulate);
            c.Tick(w,50); c.Tick(w,50);
            var ticket = CheckStart(w);
            VerifyLayout(w);
            Check(w.CheckHint.Text.Contains("Print Screen"),"long old key");
            Render(w,evidence,"check-old-800");
            c.Advance(1); Press(w.Relax);
            Press(w.CheckSettings); Press(w.CheckOnce);
            Check(sim.Snapshot.Practice.Check?.Request==ticket,"view restarted check");
            Demo(w,DemoKind.Light);
            Check(FinishDemo(w,c).Last is { Check.Number:1,Peak:66 },"complete near miss kept waiting");
            var next = CheckStart(w);
            Check(!sim.EndCheck(ticket,true) && !sim.StartCheck(ticket) &&
                sim.Snapshot.Practice.Check?.Request==next,"stale command");
            Press(w.RightEye.Choose); Press(w.Once);
            c.Tick(w,50); c.Tick(w,50); c.Tick(w,50);
            Check(sim.Snapshot.Practice.Last?.Round is { Action:LeftEye,Contribution.Action:RightEye },
                "selected action replaced target");
            Press(w.Why); VerifyLayout(w);
            Render(w,evidence,"check-long-800");
            Click(w,"Back"); FinishDemo(w,c);
            Press(w.LeftEye.Choose); CheckStart(w);
            Demo(w,DemoKind.LeftWithRight);
            Check(FinishDemo(w,c).Last?.Round.Result==RoundResult.Completed,"companion misclassified");
        }
        finally { CloseTrial(w); }
    }

    private static void CheckReadiness(string evidence)
    {
        foreach (bool joint in new[] {false,true})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { RightEye = ActionRule.Off, JawLeft = Rule("X") with { Enabled=false } });
            try
            {
                Check(!w.CheckOnce.IsEnabled && AutomationProperties.GetHelpText(w.CheckOnce).Contains("播放"),"before play");
                Press(w.RightEye.Choose);
                Check(!w.CheckOnce.IsEnabled && w.PracticeHelp.Text.Contains("绑定"),"unbound");
                Press(w.JawLeft.Choose);
                Check(!w.CheckOnce.IsEnabled && w.PracticeHelp.Text.Contains("开关"),"disabled");
                Press(w.LeftEye.Choose);
                if (joint) Press(w.Joint);
                Press(w.Play);
                Check(!w.CheckOnce.IsEnabled && w.PracticeHelp.Text.Contains("确认"),"no confirmation");
                Press(w.Confirm);
                Check(!w.CheckOnce.IsEnabled,"no new evidence");
                c.Tick(w,50);
                Press(w.Pause);
                Check(!w.CheckOnce.IsEnabled && w.PracticeHelp.Text.Contains("恢复"),"paused");
                Press(w.Pause); c.Tick(w,50);
                var sim = w.Session!;
                if (joint) Render(w,evidence,"check-ready");
                var ticket = CheckStart(w);
                Check(!sim.StartCheck(ticket) && ticket.Action==LeftEye && (ticket.Conditions.Plan.Only==null)==joint &&
                    w.CheckStatus.Text.Contains("等待模拟动作") && w.CheckHint.Text.Contains("无需本人做表情"),"check invitation");
                for (int i=0;i<130;i++) c.Tick(w,50);
                Check(sim.Snapshot.Practice.Check?.Request == ticket && sim.Snapshot.Practice.Last==null,"waiting failed");
                if (joint)
                {
                    foreach (var (width,height) in new[] {(800,530),(1120,680),(1600,900),(1480,870)})
                    {
                        UseDisplay(w,width,height);
                        VerifyLayout(w); CheckHit(w,w.Once,w.Simulate,w.EndCheck,w.CancelCheck,w.CheckSettings);
                        Check(BoundsOf(w,w.CheckHome).Contains(BoundsOf(w,w.CheckHint)),"check hint clipped");
                        Render(w,evidence,"check-wait-"+width);
                    }
                }
                Press(w.Once);
                var result = FinishDemo(w,c).Last!;
                Check(result.Check?.Number==ticket.Number && result.Round.Result==RoundResult.Completed &&
                    !sim.EndCheck(ticket,true) && !sim.StartCheck(ticket) && w.Once.IsEnabled &&
                    w.OutcomeTitle.Text.Contains("检查完成") && w.CheckOnce.IsEnabled &&
                    sim.Snapshot.Plan.Only==ticket.Conditions.Plan.Only,"late or repeated finish");
                if (joint) Render(w,evidence,"check-success");
                Press(w.Once); Check(FinishDemo(w,c).Last?.Check==null,"free practice not restored");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckManual(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            var sim = w.Session!;
            Press(w.Once);
            var previous = FinishDemo(w,c).Last;
            var empty = CheckStart(w);
            Press(w.EndCheck);
            Check(sim.Snapshot.Practice.Last==previous && w.PracticeHelp.Text.Contains("无法判断") &&
                !sim.EndCheck(empty,false),"empty check reported missed action");
            var ticket = CheckStart(w);
            void Adjust(int tens, int units)
            {
                Press(w.StrengthTab);
                for (int i=0;i<tens;i++) { c.Advance(1); Click(w,"LessLarge"); }
                for (int i=0;i<units;i++) { c.Advance(1); Click(w,"Less"); }
                Click(w,"Back");
                c.Advance(1); Press(w.Relax);
            }
            // Set the manual level outside this attempt. Discard that setup observation.
            Adjust(2,6);
            Press(w.CancelCheck);
            Check(sim.Snapshot.Practice.Last==previous && !sim.EndCheck(ticket,false),"cancel replaced history");
            var current = CheckStart(w);
            c.Advance(1); Press(w.Simulate); c.Advance(1); Press(w.Relax);
            Check(sim.Snapshot.Practice.Check?.Best?.Peak==66,"first peak");
            Adjust(0,8);
            Check(w.CheckHint.Text.Contains("66%") && sim.Snapshot.Practice.Check?.Best?.Peak==66,
                "best manual peak");
            // Each adjustment is an actual sample. Start a clean second 58% attempt.
            c.Advance(1); Press(w.Simulate); c.Advance(1); Press(w.Relax);
            Check(w.CheckHint.Text.Contains("58%") && sim.Snapshot.Practice.Last==previous,"latest manual peak");
            Press(w.EndCheck);
            Check(sim.Snapshot.Practice.Last is { Peak:66,Check.Recent:58,Round.Result:RoundResult.NotTriggered } &&
                w.OutcomeDetail.Text.Contains("4 个百分点") && !sim.EndCheck(current,true),"manual aggregate");
            Press(w.Why); VerifyLayout(w);
            Check(HasText(w.DetailArea,"最近一次 58%"),"missing recent");
            Render(w,evidence,"check-manual");
        }
        finally { CloseTrial(w); }
    }

    private static void CheckOldAndCancel()
    {
        foreach (var mode in new[] {Hold,Toggle})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows = Rule("Y",mode,100) });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.Brows.Choose);
                c.Advance(1); Press(w.Simulate);
                Check(sim.Snapshot.Brows.CandidateSince != null,"prior delay");
                var request = CheckStart(w);
                Check(w.CheckStatus.Text.Contains("双眉抬起") && w.CheckStatus.Text.Contains("放松"),"old action omitted");
                c.Tick(w,50); c.Tick(w,50);
                Check(sim.Snapshot.Held && w.CheckHint.Text.Contains("Xbox Y"),"old key not shown");
                c.Advance(1); Press(w.Relax);
                Check(sim.Snapshot.Practice.Check is { WaitingForRest:false,Segment:null } &&
                    w.CheckStatus.Text.Contains("等待模拟动作"),"prior key counted");
                var prior = sim.Snapshot.Practice.Last;
                c.Advance(1); Press(w.Simulate); c.Tick(w,50); c.Tick(w,50);
                c.Advance(1); Press(w.CancelCheck);
                Check(!sim.Snapshot.Held && !sim.EndCheck(request,false) && sim.Snapshot.Observation?.Signals==Neutral &&
                    sim.Snapshot.Practice.Playing==null && w.Simulate.IsVisible,"cancel did not relax or reversed unlock");
                c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last==prior,"cancelled success returned");
                CheckStart(w);
                c.Advance(1); Press(w.Simulate); c.Tick(w,50); c.Tick(w,50);
                c.Advance(1); Press(w.EndCheck);
                var result = sim.Snapshot.Practice.Last;
                Check(sim.Snapshot.Held==(mode==Toggle) && result is { Check.Number:2, Round.Result:RoundResult.Completed } &&
                    result.Round.RelaxedAt!=null && sim.Snapshot.Observation?.Signals==Neutral &&
                    w.OutcomeDetail.Text.Contains("Xbox Y") && w.Outcome.Text.Contains(mode==Toggle ? "已锁定" : "已触发"),
                    "finish must follow normal release");
                c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last==result && sim.Snapshot.Held==(mode==Toggle),"revised after rest");
                CheckStart(w); Press(w.Once);
                Check(FinishDemo(w,c).Last?.Round.Contribution?.Change==(mode==Toggle ? Activation.Unlock : Activation.Press)
                    && !sim.Snapshot.Held,"old toggle blocked next round");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckPulseAndRepeat()
    {
        foreach (int duration in new[] {1,25,50})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Tap) });
            try
            {
                PracticeReady(w,c);
                Press(w.Brows.Choose);
                var sim = w.Session!;
                var ticket = CheckStart(w);
                c.Advance(1); Press(w.Simulate);
                c.Advance(duration); Press(w.Relax);
                if (duration < 25)
                {
                    Check(sim.Snapshot.Held && sim.Snapshot.Practice.Last==null &&
                        w.CheckStatus.Text.Contains("单击结束"),"pulse ended early");
                    c.Tick(w,50);
                }
                Check(sim.Snapshot.Practice.Last is { Check.Number:1, Round.Contribution.Expired:true } &&
                    !sim.EndCheck(ticket,true) && !sim.Snapshot.Held,"pulse completion");
                CheckStart(w);
                Demo(w,DemoKind.Twice);
                for (int i=0;i<10;i++) c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last?.Check?.Number==2 && sim.Snapshot.Practice.Check==null,"first of pair");
                Check(FinishDemo(w,c).Last?.Check==null,"second recycled ticket");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckWrong(string evidence)
    {
        foreach (var (target,actual) in new[] {(LeftEye,RightEye),(RightEye,LeftEye),(JawRight,JawLeft)})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults);
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                SignalRow[] rows = [w.LeftEye,w.RightEye,w.Brows,w.JawLeft,w.JawRight];
                Press(rows[(int)target].Choose);
                var request = CheckStart(w);
                Demo(w,DemoKind.First);
                for (int i=0;i<3;i++) c.Tick(w,50);
                var result = sim.Snapshot.Practice.Last!;
                Check(result.Check?.Number==request.Number && result.Round.Action==target &&
                    result.Round.Result==RoundResult.WrongAction && result.Round.Contribution?.Action==actual &&
                    result.Round.Decision?.Signals[actual]==(target==JawRight ? 81 : 82) &&
                    result.Round.Decision.Signals[target]==(target==JawRight ? 6 : 52) &&
                    sim.Snapshot.Practice[target]==null && sim.Snapshot.Held && w.Outcome.Text=="动作误认",
                    "incorrect opposite winner "+target);
                Press(w.Why);
                foreach (var (width,height) in new[] {(800,530),(1480,870),(1600,900)})
                {
                    UseDisplay(w,width,height);
                    VerifyLayout(w);
                    CheckHit(w,Find(w,"CheckAgain"),Find(w,"Adjust"+target),Find(w,"Adjust"+actual));
                    Check(HasText(w.DetailArea,target==JawRight ? "81%" : "82%") &&
                        BoundsOf(w,Find(w,"Adjust"+(target < actual ? target : actual))).Left <
                        BoundsOf(w,Find(w,"Adjust"+(target < actual ? actual : target))).Left,"flipped directions");
                    if (target==LeftEye) Render(w,evidence,"check-wrong-"+width);
                }
                var plan=sim.Snapshot.Plan;
                foreach (var action in new[] {actual,target})
                {
                    Click(w,"Adjust"+action);
                    Check(sim.Snapshot.Held && sim.Snapshot.Plan==plan && !w.Detail.IsVisible,"opening settings changed output");
                    Press(w.Why);
                }
                // The first admitted frame is t=0. Capture both sides of the change at 240 ms.
                c.Tick(w,50); c.Tick(w,50);
                Check(sim.Snapshot.Observation?.Signals[actual]==(target==JawRight ? 81 : 82) &&
                    sim.Snapshot.Practice.Last==result,"wrong winner before later peak");
                c.Tick(w,50);
                Check(sim.Snapshot.Observation?.Signals[actual]==94 && sim.Snapshot.Practice.Last==result,
                    "later strength replaced decision");
                Click(w,"CheckAgain");
                Check(sim.Snapshot.Practice.Check?.WaitingForRest==true,"retry consumed old motion");
                FinishDemo(w,c);
                Check(sim.Snapshot.Practice.Last==result && sim.Snapshot.Practice.Check?.WaitingForRest==false,
                    "winner release replaced wrong outcome");
                Press(w.Once);
                Check(FinishDemo(w,c).Last is { Check.Number:2,Round.Result:RoundResult.Completed },"retry not attached");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckTie(string evidence)
    {
        foreach (bool locked in new[] {true,false})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { RightEye=Rule("B",Toggle),
                Brows=Rule(locked ? "Y" : "RT"), JawLeft=Rule(locked ? "X" : "LT") });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                if (locked)
                {
                    Press(w.RightEye.Choose); Press(w.Once); FinishDemo(w,c);
                }
                Press(w.Brows.Choose); CheckStart(w);
                Demo(w,DemoKind.Together);
                c.Tick(w,50);
                var result = sim.Snapshot.Practice.Last;
                Check(result is { Check.Number:1,Round.Result:RoundResult.Conflict } &&
                    sim.Snapshot.Practice.Brow==null && sim.Snapshot.Practice.JawL==null &&
                    sim.Snapshot.Held==locked && w.Outcome.Text=="动作冲突","premature arbitration");
                Press(w.Why);
                foreach (var (width,height) in new[] {(800,530),(1480,870),(1600,900)})
                {
                    UseDisplay(w,width,height);
                    VerifyLayout(w);
                    Check(HasText(w.DetailArea,locked ? "Xbox B 仍然锁定" : "无模拟键") &&
                        HasText(w.DetailArea,locked ? "Xbox Y" : "Xbox RT") &&
                        HasText(w.DetailArea,locked ? "Xbox X" : "Xbox LT"),"incorrect tie list");
                    if (locked) Render(w,evidence,"check-tie-"+width);
                }
                Click(w,"Back");
                Press(w.HidePreview);
                Check(FinishDemo(w,c).Last==result && sim.Snapshot.Facts.Conflicts==1,"counted multiple ties");
                Press(w.Once); c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last==result && sim.Snapshot.Plan.Only==null,"lost previous scope");
                Check(FinishDemo(w,c).Last?.Round.Result==RoundResult.Completed && sim.Snapshot.Held==locked,
                    "free follow-up failed");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckInterruptions()
    {
        foreach (string reason in new[] {"pause","release","change","cover","scope","stop","calibrate","rate"})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults);
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.Once);
                var previous = FinishDemo(w,c).Last;
                var ticket = CheckStart(w);
                Press(w.RightEye.Choose);
                Check(sim.Snapshot.Practice.Check?.Request==ticket && w.CheckHeading.Text.Contains("左眼"),
                    "joint focus replaced target");
                Press(w.Once); c.Tick(w,50);
                switch(reason)
                {
                    case "pause": Press(w.Pause); break;
                    case "release": Press(w.Release); break;
                    case "change": Press(w.CheckSettings); Press(w.Easier); break;
                    case "scope": Press(w.CheckSettings); Press(w.Single); break;
                    case "cover": c.Advance(1); Press(w.FaultTab); Click(w,"Covered"); break;
                    case "stop": Press(w.Play); break;
                    case "calibrate": sim.BeginCalibration(sim.Snapshot.Version); break;
                    case "rate": w.Workspace.Edit(w.Trial with { RecognitionLimit=35 }); break;
                }
                Check(sim.Snapshot.Practice.Check==null && sim.Snapshot.Practice.Playing==null &&
                    (reason=="stop" ? sim.Snapshot.Practice.Last==null :
                    !sim.EndCheck(ticket,false) && sim.Snapshot.Practice.Last==previous),"interruption "+reason);
            }
            finally { CloseTrial(w); }
        }
    }
}
