using System;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Media;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static UndoOffer CurrentUndo(ValidationWindow w) => w.Workspace.UndoFor(w.Session!.Snapshot)
        ?? throw new InvalidOperationException("no matching undo");

    private static PracticeResult ApplyAndFinish(ValidationWindow w, ManualClock c, string name = "ApplyAdvice")
    {
        Click(w,name);
        c.Tick(w,50);
        return FinishDemo(w,c).Last!;
    }

    private static void TwoSteps(ValidationWindow w, ManualClock c)
    {
        var draft = w.Trial with { Brows=Rule("Y",Hold,200) };
        Check(w.Workspace.Edit(draft),"independent edit");
        PracticeReady(w,c);
        CheckStart(w);
        var sim = w.Session!;
        var s = sim.Snapshot;
        Check(sim.StartPractice(s.Version,s.TargetRevision,LeftEye,DemoKind.Normal,62),"eye source");
        FinishDemo(w,c);
        Press(w.Why);
        var first = ApplyAndFinish(w,c);
        Check(first is { Peak:62, Round.Contribution:null } && w.Trial.LeftEye is { Trigger:65,Release:50 },
            "first step");
        var stale = CurrentUndo(w);
        Click(w,"FurtherAdvice");
        Check(w.Trial.LeftEye.Trigger==65 && HasText(w.DetailArea,"60%"),"second preview");
        var second = ApplyAndFinish(w,c);
        Check(second is { Peak:62, Round.Contribution:not null } &&
            w.Trial.LeftEye is { Trigger:60,Release:45 } && !w.Workspace.UndoAdvice(stale) &&
            w.Trial.Brows==draft.Brows && w.Workspace.Changes.Length==2,"second step");
    }

    private static void UndoEye(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            TwoSteps(w,c);
            var sim = w.Session!;
            var before = sim.Snapshot;
            var undo = CurrentUndo(w);
            var draft = w.Trial;
            foreach (var (width,height) in new[] {(1600,900),(1480,870),(1260,785),(1120,680),(800,530)})
            {
                UseDisplay(w,width,height); VerifyLayout(w);
                var button = Find(w,"UndoAdvice");
                CheckHit(w,button,w.Why,w.Once,w.Pause,w.Release,w.ExitButton);
                var label = AutomationProperties.GetName(button);
                Check(button.Focusable && button.ActualHeight >= (width==800 ? 36 : 52) &&
                    label.Contains("左眼闭合") && label.Contains("60% 到 65%") && label.Contains("45% 到 50%") &&
                    HasText(w.DetailArea,"其他修改保留") && HasText(w.DetailArea,"撤销预告") &&
                    HasText(w.DetailArea,"45%") && HasText(w.DetailArea,"50%"),"incomplete preview");
                Console.WriteLine($"  Undo {width}x{height} DIP, DPI scale {VisualTreeHelper.GetDpi(w).DpiScaleX}, button {button.RenderSize}");
                Render(w,evidence,"undo-"+width);
                Check(!Buttons(w.DetailArea).Any(b=>b.Name=="ResultData") &&
                    HasText(w.DetailArea,"参数变化") && HasText(w.DetailArea,"实际结果") &&
                    HasText(w.DetailArea,"已按下并释放"),"incomplete one-page report");
                var fixedButtons = new[] {w.Why,w.Once,w.Play,w.Pause,w.Release,w.ExitButton};
                var boxes = fixedButtons.Select(b=>BoundsOf(w,b)).ToArray();
                Click(w,"Back"); VerifyLayout(w);
                Press(w.Why); VerifyLayout(w);
                CheckHit(w,Find(w,"UndoAdvice"),w.Once,w.Release);
                Check(boxes.SequenceEqual(fixedButtons.Select(b=>BoundsOf(w,b))) &&
                    w.Trial==draft && sim.Snapshot==before,"review caused changes");
            }
            var done=ApplyAndFinish(w,c,"UndoAdvice");
            VerifyLayout(w);
            Check(!w.Workspace.UndoAdvice(undo) && !w.Workspace.ApplyAdvice(undo.Result) &&
                w.Workspace.LatestStep==null && done is { Comparison.Undo:true,Peak:62,Round.Contribution:null } &&
                done.Round.Id.Number==undo.Result.Round.Id.Number+1 && !sim.Snapshot.Held &&
                w.Trial==draft.WithRule(LeftEye,draft.LeftEye with { Trigger=65,Release=50 }) &&
                w.Workspace.Saved==PracticeDefaults && w.Workspace.Changes.Length==2 &&
                w.OutcomeTitle.Text.Contains("已撤销") && w.OutcomeDetail.Text.Contains("已触发 → 未触发") &&
                w.OutcomeTitle.Foreground == w.FindResource("CheckBlue") && w.Outcome.Foreground == w.FindResource("Miss") &&
                w.LeftEye.Verdict.Text.Contains("未触发") && HasText(w.DetailArea,"差 3 个百分点") &&
                !Buttons(w.DetailArea).Any(b=>b.Name=="UndoAdvice"),"wrong undo");
            Render(w,evidence,"undone-800");
            Check(HasText(w.DetailArea,"撤销前") && HasText(w.DetailArea,"撤销后"),"wrong headings");
            UseDisplay(w,1600,900);VerifyLayout(w);
            Render(w,evidence,"undone-1600");
            for (int i=0;i<15;i++) c.Tick(w,50);
            Check(sim.Snapshot.Practice.Last==done && !sim.Snapshot.Held,"undo loop");
        }
        finally { CloseTrial(w); }
    }

    private static void UndoDelay(string evidence)
    {
        var c = new ManualClock();
        var settings = PracticeDefaults with { Brows=Rule("Y",Tap,200) };
        var calibration = new CalibrationSet(LeftEye:new(new(1,1,settings.Capture),90));
        var w = OpenReviewWindow(new(Initial with { Settings=settings,Calibration=calibration }),clock:c);
        try
        {
            var draft = settings with { LeftEye=Rule("A",Hold,100) };
            w.Workspace.Edit(draft);
            UseDisplay(w,800,530);w.UpdateLayout();
            TrialSource(w,c,92,DemoKind.Short);
            var prior=ApplyAndFinish(w,c);
            Check(prior.Round.Contribution?.Expired==true && HasText(w.DetailArea,"190 毫秒") &&
                HasText(w.DetailArea,"200 毫秒"),"delay preview");
            var hidden = w.Trial with { Preview=false };
            w.Workspace.Edit(hidden);
            c.Tick(w,50);
            var done=ApplyAndFinish(w,c,"UndoAdvice");
            VerifyLayout(w);
            Check(done is { Comparison.Undo:true, Round.Contribution:null } &&
                done.Round.SpanAtLine==Ms(195) && done.Source.AfterFrame>prior.Source.AfterFrame &&
                w.Trial==draft with { Preview=false } && w.Workspace.Confirmed==calibration &&
                !w.Workspace.Changes.Any(x=>x.Field==TrialField.Delay && x.Action==Brows) &&
                HasText(w.DetailArea,"差 5 毫秒"),"delay changed other values");
            Render(w,evidence,"undo-delay-800");
        }
        finally { CloseTrial(w); }
    }

    private static void UndoEditedDelay()
    {
        var c = new ManualClock();
        var settings = PracticeDefaults with { Brows=Rule("Y",Tap,200) };
        var calibration = new CalibrationSet(RightEye:new(new(1,1,settings.Capture),90));
        var w = OpenReviewWindow(new(Initial with { Settings=settings,Calibration=calibration }),clock:c);
        try
        {
            UseDisplay(w,800,530);w.UpdateLayout();
            TrialSource(w,c,92,DemoKind.Short);
            ApplyAndFinish(w,c);
            var stale=CurrentUndo(w);
            var sim=w.Session!;
            Click(w,"Back");
            var edited=w.Trial with { LeftEye=Rule("A",Hold,100),
                Brows=w.Trial.Brows with { TapMs=50,Trigger=75,Release=58 } };
            Check(w.Workspace.Edit(edited) && !sim.Snapshot.Confirmed && !w.Workspace.UndoAdvice(stale),
                "old example reused");
            c.Tick(w,50); Press(w.Confirm); c.Tick(w,50);
            Check(!CurrentUndo(w).Replay,"old evidence became replayable");
            CheckStart(w); Demo(w,DemoKind.Short);
            var fresh=FinishDemo(w,c).Last!;
            Check(fresh.Round.Id.Version!=stale.Result.Round.Id.Version &&
                fresh.Round.SpanAtLine==Ms(195) && fresh.Round.Contribution?.Expired==true &&
                CurrentUndo(w).Replay,"new example unavailable");
            Press(w.Why); VerifyLayout(w);
            CheckHit(w,Find(w,"UndoAdvice"),w.Release);
            var result=ApplyAndFinish(w,c,"UndoAdvice");
            Check(result.Comparison?.Undo==true && result.Round.SpanAtLine==Ms(195) &&
                result.Round.Id.Number==fresh.Round.Id.Number+1 && result.Round.Contribution==null &&
                w.Trial==edited with { Brows=edited.Brows with { DelayMs=200 } } &&
                w.Workspace.Confirmed==calibration && !sim.Snapshot.Held,"intervening edits overwritten");
        }
        finally { CloseTrial(w); }
    }

    private static void UndoManual(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            UseDisplay(w,800,530);w.UpdateLayout();
            PracticeReady(w,c); Press(w.Brows.Choose); CheckStart(w);
            c.Advance(1); Press(w.Simulate); c.Advance(15); Press(w.EndCheck);
            Press(w.Why); Click(w,"ApplyAdvice"); c.Tick(w,50);
            var undo = CurrentUndo(w);
            Press(w.Why); VerifyLayout(w);
            Check(!undo.Replay && Find(w,"UndoAdvice").Content.ToString()!.Contains("重新检查"),"replaying manual");
            Render(w,evidence,"undo-manual-800");
            Click(w,"UndoAdvice");
            for (int i=0;i<40;i++) c.Tick(w,50);
            var p = w.Session!.Snapshot.Practice;
            Check(p is {Playing:null, Check.WaitingForRest:false} && p.Last==undo.Result &&
                p.CheckNumber==undo.CheckNumber+1 && w.CheckHeading.Text.Contains("重新检查") &&
                w.Trial==PracticeDefaults && !w.Workspace.Dirty && !w.Workspace.UndoAdvice(undo),"manual replay");
            Press(w.Once);
            var done=FinishDemo(w,c).Last!;
            Check(done.Comparison==null && done.Check?.Number==p.CheckNumber &&
                done.Round.Id!=undo.Result.Round.Id && done.Round.Contribution!=null,"stale manual result");
        }
        finally { CloseTrial(w); }
    }

    private static void UndoReset()
    {
        foreach (var op in new[] {"reset","item","discard"})
        {
            var c = new ManualClock();
            var calibration = new CalibrationSet(RightEye:new(new(1,1,PracticeDefaults.Capture),90));
            var w = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults,Calibration=calibration }),clock:c);
            try
            {
                TwoSteps(w,c);
                var undo=CurrentUndo(w);
                Click(w,"Back");
                switch (op)
                {
                    case "reset": Press(w.ResetSensitivity); break;
                    case "item":
                        Press(w.ViewChanges);
                        var item = w.Workspace.Changes.Single(x=>x.Field==TrialField.Delay);
                        Press(Find(w,"Restore",item));
                        Click(w,"Return");
                        break;
                    default: Press(w.Discard); break;
                }
                Check(w.Workspace.Saved==PracticeDefaults && w.Workspace.Confirmed==calibration &&
                    w.Trial.LeftEye.Trigger==(op=="item" ? 60 : 70) &&
                    w.Trial.LeftEye.Release==(op=="item" ? 45 : 55) &&
                    w.Trial.Brows.DelayMs==(op=="reset" ? 200 : 0) &&
                    w.Workspace.Changes.Length==(op=="discard" ? 0 : 1) &&
                    !w.Workspace.UndoAdvice(undo),"wrong scope "+op);
            }
            finally { CloseTrial(w); }
        }
    }

    private static void UndoExit()
    {
        foreach (var op in new[] {"discard","exit","retry"})
        {
            var store = new MemoryValidationStore(Initial with { Settings=PracticeDefaults });
            var c = new ManualClock();
            Action? receipt = null;
            var w = OpenReviewWindow(store,callback=>receipt=callback,clock:c);
            try
            {
                TrialSource(w,c,66);
                ApplyAndFinish(w,c);
                var undo=CurrentUndo(w);
                var image=w.Trial;
                Click(w,"Back");
                UseDisplay(w,800,530);VerifyLayout(w);
                Press(w.ExitButton); Click(w,"Return");
                Check(CurrentUndo(w)==undo && w.Trial==image,"return lost undo");
                if (op!="exit") w.NextWriteFault=WriteFault.Failed;
                if (op=="retry") Press(w.SaveButton);
                else { Press(w.ExitButton); Click(w,"Commit"); }
                var first = receipt!;
                first();
                if (op!="exit")
                {
                    VerifyLayout(w);
                    Check(w.Workspace.LatestStep==undo.Step && w.Trial==image &&
                        w.Workspace.Saved==PracticeDefaults && HasText(w.DetailArea,"保存失败"),"failed exit");
                    if (op=="retry")
                    {
                        Click(w,"Return");
                        Check(CurrentUndo(w)==undo,"lost step on return");
                        Press(w.SaveButton);
                        first(); receipt!();
                        Check(!w.Workspace.Dirty && !w.Workspace.UndoAdvice(undo),"stale save");
                        Press(w.ExitButton);
                    }
                    else Click(w,"Abandon");
                }
                Check(!w.IsVisible && w.Workspace.LatestStep==null && w.Session==null,"exit left a session");
                var next = OpenReviewWindow(store,clock:c);
                try
                {
                    Check(next.Trial==(op=="discard" ? PracticeDefaults : image) && !next.Workspace.Dirty &&
                        next.Workspace.LatestStep==null && !next.Why.IsEnabled,"old state reopened");
                    PracticeReady(next,c);
                    Check(next.Session!.Snapshot.Practice is { Last:null, Check:null, CheckNumber:0,Playing:null } &&
                        !next.Workspace.UndoAdvice(undo),"old check or playback restored");
                    using var fresh = new ValidationWorkspace(new());
                    Check(fresh.Draft==TrialSettings.Empty && fresh.LatestStep==null,"process leaked");
                }
                finally { CloseTrial(next); }
            }
            finally { CloseTrial(w); }
        }
    }

    private static void UndoCalibration()
    {
        foreach (string op in new[] {"release","target","deadline","accept"})
        {
            var c=new ManualClock();
            var w=c.Open(PracticeDefaults);
            try
            {
                TrialSource(w,c,66); ApplyAndFinish(w,c);
                var ws=w.Workspace;
                var sim=w.Session!;
                var undo=CurrentUndo(w);
                var draft=w.Trial;
                var patch=Summary(ws.Basis);
                OfferSample(ws,patch);
                Check(ws.ConfirmCalibration()==SaveResult.Started,"calibration staging");
                var receipt=ws.Pending!;
                if (op=="release") Press(w.Release);
                if (op=="deadline") c.Advance(5000);
                if (op=="target")
                {
                    c.Advance(1);
                    var state=sim.Snapshot;
                    var frame=new ExampleFrame(state.Version,state.Observation!.Value.Frame.Number+1,sim.Elapsed);
                    sim.Observe(new(frame,sim.Elapsed,1,1,2,true,Neutral));
                    Check(!sim.Snapshot.Confirmed,"target not lost");
                }
                var status=ws.Complete(receipt);
                Check((op=="accept" ? status==SaveResult.Saved && ws.Confirmed==patch :
                    status==SaveResult.Stale && ws.Confirmed==new CalibrationSet()) &&
                    ws.Complete(receipt)==SaveResult.Stale && ws.Draft==draft && ws.Saved==PracticeDefaults &&
                    ws.LatestStep==null && !ws.UndoAdvice(undo),"bad receipt "+op);
            }
            finally { CloseTrial(w); }
        }
    }

    private static void UndoFrameBoundary()
    {
        foreach (int due in new[] {67,101})
        {
            var c=new ManualClock();
            var w=c.Open(PracticeDefaults with { RecognitionLimit=15 });
            try
            {
                TrialSource(w,c,66,step:67);
                var sim=w.Session!;
                foreach (var name in new[] {"ApplyAdvice","UndoAdvice"})
                {
                    var prior=sim.Snapshot;
                    var last=prior.Observation!.Value.Frame.CapturedAt;
                    long Slot(TimeSpan at) => at.Ticks*w.Trial.Capture.Fps/TimeSpan.TicksPerSecond;
                    var sink = new LatestFrame();
                    Check(last==sim.Elapsed && sink.Take(Slot(last),last,15) &&
                        !sink.Take(Slot(last+Ms(66)),last+Ms(66),15) &&
                        !sink.Take(Slot(last+Ms(67)),last+Ms(67),15),"expected same synthetic slot");
                    c.Advance(66);
                    Click(w,name);
                    Check(sim.Snapshot is { Observation:null, Practice.Playing:null, Practice.Check.WaitingForRest:true },
                        "early frame admitted");
                    c.Tick(w,name=="UndoAdvice" ? due-66 : 1);
                    if (name=="UndoAdvice" && due>100)
                    {
                        Check(sim.Snapshot.Practice is { Playing:null,Check:null } &&
                            sim.Snapshot.Practice.Last==prior.Practice.Last && !sim.Snapshot.Held &&
                            !w.Workspace.Dirty && w.Workspace.LatestStep==null,"gap manufactured a replay");
                        break;
                    }
                    Check(sim.Snapshot.Observation?.Frame.CapturedAt==last+Ms(67) && sim.Snapshot.Practice.Playing!=null,
                        "eligible slot lost");
                    var done=FinishDemo(w,c,67).Last!;
                    Check(done.Comparison?.Undo==(name=="UndoAdvice") && done.Peak==66 &&
                        (done.Round.Contribution!=null)==(name=="ApplyAdvice") && !sim.Snapshot.Held,
                        "wrong replay evidence");
                }
            }
            finally { CloseTrial(w); }
        }
    }

    private static void ReportLimits(string evidence)
    {
        var c=new ManualClock();
        var w=c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            c.Advance(1); Press(w.FaultTab); Click(w,"Covered");
            Press(w.ActionsTab);
            var rows = new[] {w.LeftEye,w.RightEye,w.Brows,w.JawLeft,w.JawRight};
            foreach (var (width,height) in new[] {(1600,900),(800,530)})
            {
                UseDisplay(w,width,height); VerifyLayout(w);
                Check(rows.All(row=>row.Strength.Text=="—" && row.Choose.Focusable &&
                    AutomationProperties.GetHelpText(row.Choose).Contains("当前 —")),"missing value");
                CheckHit(w,w.Pause,w.Release,w.ExitButton);
                if (width==800) Render(w,evidence,"missing-rows-800");
            }
            c.Advance(1); Press(w.FaultTab); Click(w,"Recover");
            Press(w.ActionsTab); c.Tick(w,50);
            Press(w.Brows.Choose); CheckStart(w);
            Demo(w,DemoKind.Together); FinishDemo(w,c);
            var sim=w.Session!;
            var s=sim.Snapshot;
            long frame=s.Observation!.Value.Frame.Number;
            void Supply(FaceSignals signals)
            {
                c.Advance(50);
                var at=sim.Elapsed;
                sim.Heartbeat(s.Version,at);
                sim.Observe(new(new(s.Version,++frame,at),at,1,1,1,true,signals));
            }
            for (int i=0;i<999;i++)
            {
                Supply(Neutral with { Brows=92,JawLeft=92 });
                Supply(Neutral);
            }
            Press(w.ActionsTab); Press(w.Why);
            VerifyLayout(w);
            Check(sim.Snapshot.Facts.Conflicts==1000 && HasText(w.DetailArea,"1000 次") &&
                !sim.Snapshot.Held,"wrong conflict count "+sim.Snapshot.Facts.Conflicts);
            CheckHit(w,Find(w,"CheckAgain"),w.Release,w.ExitButton);
            Render(w,evidence,"many-conflicts-800");
        }
        finally { CloseTrial(w); }
    }

    private static void UndoPageChange()
    {
        var c=new ManualClock();
        var w=c.Open(PracticeDefaults);
        try
        {
            UseDisplay(w,800,530);w.UpdateLayout();
            TrialSource(w,c,62);
            ApplyAndFinish(w,c);
            CheckHit(w,Find(w,"FurtherAdvice"),Find(w,"UndoAdvice"));
            var old=Find(w,"UndoAdvice");
            var undo=CurrentUndo(w);
            Check(HasText(w.DetailArea,"实际结果"),"missing comparison");
            var sim=w.Session!;
            var s=sim.Snapshot;
            Check(sim.StartPractice(s.Version,s.TargetRevision,Brows,DemoKind.Normal,85),"report playback");
            var next=FinishDemo(w,c).Last!;
            VerifyLayout(w);
            old.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,old));
            Check(!w.Workspace.UndoAdvice(undo) && w.Trial.Brows.Trigger==65 &&
                sim.Snapshot.Practice.Last==next && !sim.Snapshot.Held && !old.IsVisible &&
                !Buttons(w.DetailArea).Any(b=>b.Name=="ResultData") && HasText(w.DetailArea,"85%"),"stale report");
            CheckHit(w,Find(w,"UndoAdvice"),w.Pause,w.ExitButton);
        }
        finally { CloseTrial(w); }
    }

    private static void UndoGuards()
    {
        foreach (var op in new[] {"same","other","receipt","release","expiry","stop","cancel","lock","cap"})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows=Rule("Y",op=="lock" ? Toggle : Hold) });
            try
            {
                TrialSource(w,c,66);
                ApplyAndFinish(w,c);
                var ws=w.Workspace;
                var sim=w.Session!;
                if (op=="lock")
                {
                    Check(sim.Snapshot.Held && ws.UndoFor(sim.Snapshot)==null &&
                        !Buttons(w.DetailArea).Any(b=>b.Name=="UndoAdvice"),"unlocked toggle");
                    continue;
                }
                var undo=CurrentUndo(w);
                Check(!ws.UndoAdvice(undo with { Step=undo.Step with { Action=LeftEye } }) &&
                    !ws.UndoAdvice(undo with { Replay=false }),"forged action");
                switch(op)
                {
                    case "same":
                        var old = w.Trial;
                        ws.Edit(old with { Brows=old.Brows with { Release=49 } });
                        ws.Edit(old);
                        Check(ws.LatestStep==null,"field revived"); break;
                    case "other":
                        var next = w.Trial with { Brows=w.Trial.Brows with { DelayMs=150 },RightEye=Rule("B",Tap) };
                        ws.Edit(next);
                        Check(!ws.UndoAdvice(undo) && !sim.Snapshot.Confirmed,"skipped confirmation");
                        Click(w,"Back"); c.Tick(w,50); Press(w.Confirm); c.Tick(w,50);
                        Press(w.Why);
                        Check(!CurrentUndo(w).Replay,"stale replay after edit");
                        Click(w,"UndoAdvice"); c.Tick(w,50);
                        Check(w.Trial==next with { Brows=Rule("Y",Hold,150) } &&
                            sim.Snapshot.Practice is { Check:not null,Playing:null },"other edit lost");
                        break;
                    case "receipt":
                        var image=w.Trial;
                        Check(ws.Save()==SaveResult.Started && !ws.UndoAdvice(undo),"pending");
                        Check(ws.Complete(ws.Pending!,WriteFault.Failed)==SaveResult.Failed &&
                            CurrentUndo(w)==undo && ws.Saved==PracticeDefaults,"failure lost step");
                        Check(ws.Save()==SaveResult.Started,"retry");
                        var pending=ws.Pending!;
                        ws.Edit(image with { Preview=false });
                        Check(ws.Complete(pending)==SaveResult.Saved && ws.Saved==image && ws.Dirty &&
                            !w.Trial.Preview && ws.LatestStep==null,"late receipt"); break;
                    case "release": Press(w.Release); break;
                    case "expiry": c.Advance(2000); break;
                    case "stop": ws.StopExample(); break;
                    case "cap": ws.Edit(w.Trial with { RecognitionLimit=15 }); break;
                    case "cancel":
                        Click(w,"UndoAdvice"); c.Tick(w,50); Press(w.CancelCheck);
                        c.Tick(w,50);
                        Check(!ws.Dirty && sim.Snapshot.Practice.Last==undo.Result &&
                            sim.Snapshot.Practice.Notice!.Contains("撤销"),"cancel reverted again"); break;
                }
                var unchanged=w.Trial;
                Check(!ws.UndoAdvice(undo) && w.Trial==unchanged,"stale undo "+op);
            }
            finally { CloseTrial(w); }
        }
    }
}
