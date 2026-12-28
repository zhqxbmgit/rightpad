using System;
using System.Windows;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void PracticeParameters()
    {
        foreach (var (trigger,delay,kind,fired) in new[]
            { (70,0,DemoKind.Light,false), (65,0,DemoKind.Light,true),
              (70,0,DemoKind.Short,true), (70,200,DemoKind.Short,false) })
        {
            var clock = new ManualClock();
            var settings = PracticeDefaults with { Brows=Rule("Y",Tap,delay) with { Trigger=trigger } };
            var w = clock.Open(settings);
            try
            {
                PracticeReady(w,clock);
                Press(w.Brows.Choose);
                Demo(w,kind);
                var result = FinishDemo(w,clock);
                var last = result.Last!.Round;
                Check(last.Action == Brows && result.Brow?.Fired == fired && result.Brow.Peak ==
                    (kind==DemoKind.Light ? 66 : 92) && (last.Contribution?.Expired == true) == fired &&
                    w.Trial == settings && !w.Workspace.Dirty && !w.Session!.Snapshot.Held, "canned verdict");
                if (delay == 200) Check(last.SpanAtLine == Ms(150),"credited relax frame");
            }
            finally { CloseTrial(w); }
        }
        var c = new ManualClock();
        var basis = new CalibrationBasis(1,1,new());
        var levels = new CalibrationSet(new(LeftEye:new(basis,10)),LeftEye:new(basis,90));
        var calibrated = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults,Calibration=levels }),clock:c);
        try
        {
            PracticeReady(calibrated,c);
            Demo(calibrated,DemoKind.Light);
            var result = FinishDemo(calibrated,c);
            Check(result.Left is { Fired:true, Peak:70 } && result.Last?.Round.Decision?.Signals.LeftEye == 70,
                "double or missing calibration");
        }
        finally { CloseTrial(calibrated); }
    }

    private static void PracticeCompetition(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { RightEye=Rule("B",Toggle) });
        try
        {
            PracticeReady(w,c);
            Press(w.RightEye.Choose);
            Press(w.Once);
            var locked = FinishDemo(w,c);
            Press(w.Brows.Choose);
            Demo(w,DemoKind.First);
            var first = FinishDemo(w,c);
            Check(first.Last is { Round.Result:RoundResult.WrongAction, Round.Contribution.Action:JawLeft } &&
                first.Brow == null && first.JawL is { Fired:true } && first.Right == locked.Right,
                "faster action attribution");
            Demo(w,DemoKind.Together);
            var tie = FinishDemo(w,c);
            Check(tie.Last is { Round.Result:RoundResult.Conflict } && tie.Brow == null && tie.JawL == first.JawL &&
                w.Session!.Snapshot.Facts.Conflicts == 1 && w.Session.Snapshot.RightEye.Contributing,
                "tie invented two failures or lost lock");
            Press(w.Why);
            Check(HasText(w.DetailArea,"下巴左移") && HasText(w.DetailArea,"双眉抬起"),"tie omitted member");
            Render(w,evidence,"practice-tie");
            Click(w,"Back");
            Press(w.LeftEye.Choose);
            Demo(w,DemoKind.Together);
            var eye = FinishDemo(w,c);
            Check(eye.Last?.Round.Result==RoundResult.Conflict && w.Session!.Snapshot.Facts.Conflicts==2,
                "eye observation ignored");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeTwice()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Toggle) });
        try
        {
            PracticeReady(w,c);
            Press(w.Brows.Choose);
            Demo(w,DemoKind.Twice);
            var sim=w.Session!;
            for (int i=0; i<10; i++) c.Tick(w,50);
            var first=sim.Snapshot.Practice.Last;
            Check(first?.Round.Contribution?.Change==Activation.Lock && sim.Snapshot.Held &&
                !w.Once.IsEnabled && sim.Snapshot.Observation?.Signals==Neutral, "no natural between attempts");
            var second=FinishDemo(w,c);
            Check(second.Last?.Round.Contribution?.Change==Activation.Unlock && !sim.Snapshot.Held &&
                second.Last.Round.Id.Number==first!.Round.Id.Number+1 && second.Last.Round.Started>=first.Round.FinishedAt,
                "repetition merged or extra activation");
            for (int i=0; i<15; i++) c.Tick(w,50);
            Check(sim.Snapshot.Practice==second && !sim.Snapshot.Held, "automatic loop");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeDisruption()
    {
        foreach (string reason in new[] { "release","pause","stop","loss","covered","plan","gap" })
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults);
            try
            {
                PracticeReady(w,c);
                Press(w.Brows.Choose);
                Demo(w,DemoKind.Light);
                var before = FinishDemo(w,c);
                var sim=w.Session!;
                Demo(w,DemoKind.Twice);
                c.Tick(w,50);
                var active=sim.Snapshot;
                var source=active.Practice.Playing!;
                Check(active.Held && !w.Once.IsEnabled && !w.Simulate.IsEnabled && !w.MoreExamples.IsEnabled &&
                    !sim.StartPractice(active.Version,active.TargetRevision,Brows,DemoKind.Normal,90),"nested demo");
                c.Advance(2);
                switch (reason)
                {
                    case "release": Press(w.Release); break;
                    case "pause": Press(w.Pause); break;
                    case "stop": Press(w.Play); break;
                    case "loss": Press(w.FaultTab); Click(w,"Lost"); break;
                    case "covered": Press(w.FaultTab); Click(w,"Covered"); break;
                    case "plan": Press(w.Harder); break;
                    case "gap": c.Tick(w,101); break;
                }
                Check(sim.Snapshot.Practice.Playing == null && sim.Snapshot.Practice.Last ==
                    (reason=="stop" ? null : before.Last), "false success "+reason);
                if (reason=="stop")
                {
                    Press(w.Play);
                    Check(w.Session!=sim && !w.Why.IsEnabled && w.Brows.Peak.Text=="","state survived restart");
                }
                else
                {
                    var old=new ExampleFrame(active.Version,999,sim.Elapsed);
                    Check(!sim.PracticeFrame(source,old,w.Trial,new(),false,92,false),"retired producer admitted");
                    for (int i=0; i<12; i++) c.Tick(w,50);
                    Check(!sim.Snapshot.Held && sim.Snapshot.Practice.Last==before.Last, "queued attempt replayed");
                }
            }
            finally { CloseTrial(w); }
        }
    }

    private static void PracticeLongKeys(string evidence)
    {
        var c = new ManualClock();
        ActionRule Key(string key) => new(true,new(BindingKind.Keyboard,key),Toggle);
        var w = c.Open(PracticeDefaults with { LeftEye=Key("Print Screen"),RightEye=Key("Scroll Lock"),
            Brows=Key("VolumeMute"),JawLeft=Key("NumpadMultiply"),JawRight=Key("NumpadEnter") });
        try
        {
            UseDisplay(w,800,530); w.UpdateLayout();
            PracticeReady(w,c);
            foreach (var row in new[] {w.LeftEye,w.RightEye,w.Brows,w.JawLeft,w.JawRight})
            {
                Press(row.Choose);
                Press(w.Once);
                FinishDemo(w,c);
            }
            CheckHit(w,w.KeyList);
            Press(w.KeyList);
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"Print Screen") && HasText(w.DetailArea,"Scroll Lock") &&
                HasText(w.DetailArea,"小键盘回车") && HasText(w.DetailArea,"静音"),"lost key name");
            Render(w,evidence,"practice-long-keys");
            Press(w.Release);
            Check(!w.Session!.Snapshot.Held && !HasText(w.DetailArea,"Print Screen"),"stale key page");
            Click(w,"Back");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeShared()
    {
        var key=Pad("A");
        var s=OpenActions(Five with { JawLeft=Rule("A",Toggle) });
        var other=new SimulatedInputs();
        other.Set(ExamplePhone.Xiaomi,key,true);
        Feed(s,2,LeftJaw); Feed(s,3,Neutral);
        var id=Watch(s);
        Feed(s,10,Raised(80));
        Check(other.Read(s,key).FaceHolders==2,"missing overlap");
        Feed(s,11,Neutral);
        Check(s.Facts.Last?.Id==id && s.Facts.Last.Result==RoundResult.Completed &&
            other.Read(s,key) is {Down:true, FaceHolders:1, Xiaomi:true}, "shared release erased another source");
        s.ReleaseAll(s.Version);
        Check(other.Read(s,key) is {Down:true,FaceHolders:0,Xiaomi:true},"cleared phone");
    }

    private static void PracticeOwnership(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            UseDisplay(w,800,530); w.UpdateLayout();
            PracticeReady(w,c);
            Demo(w,DemoKind.Light);
            var original=FinishDemo(w,c);
            Press(w.Brows.Choose);
            Press(w.Why);
            var back=Find(w,"Back");
            Check(HasText(w.DetailArea,"左眼闭合") && HasText(w.DetailArea,"Xbox A") &&
                HasText(w.DetailArea,"66%"),"current selection stole summary");
            CheckHit(w,w.LeftEye.Choose,w.Once,w.Pause,w.Release,back);
            Render(w,evidence,"practice-light");
            Press(w.LeftEye.Choose);
            CheckHit(w,w.Advanced);
            Press(w.Advanced);
            CheckHit(w,Find(w,"Easy"));
            Click(w,"Easy");
            Click(w,"Back");
            Check(w.Session!.Snapshot.Practice==original && w.OutcomeDetail.Text.Contains("原参数") &&
                !w.Session.Snapshot.Confirmed && !back.IsVisible,"stale summary or reused confirmation");
            Press(w.Why);
            Check(HasText(w.DetailArea,"原参数") && HasText(w.DetailArea,"70%"),"lost original rule");
            Click(w,"Back");
            c.Tick(w,50); Press(w.Confirm); c.Tick(w,50);
            Demo(w,DemoKind.Light);
            var after=FinishDemo(w,c);
            Check(after.Left is { Fired:true, Peak:66 } && after.Last!.Round.Plan.LeftEye.Trigger==65 &&
                !w.OutcomeDetail.Text.Contains("原参数"), "new attempt used old threshold");
            Press(w.PreviewTab);
            Press(w.HidePreview);
            Check(w.Session.Snapshot.Practice==after,"preview changed result");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeOneEye()
    {
        var c=new ManualClock();
        var w=c.Open(TrialSettings.Empty with { LeftEye=Rule("A") });
        try
        {
            PracticeReady(w,c,false);
            Press(w.Once);
            var prior=FinishDemo(w,c);
            Demo(w,DemoKind.Blink);
            for (int i=0; i<5; i++)
            {
                c.Tick(w,50);
                var state=w.Session!.Snapshot;
                Check(!state.Held && state.Practice.Last==prior.Last,"blink accepted or replaced prior");
            }
            Demo(w,DemoKind.RightWithLeft);
            Check(FinishDemo(w,c).Last==prior.Last,"unbound eye recorded failure");
            Press(w.Joint); c.Tick(w,50); Press(w.Confirm); c.Tick(w,50);
            Press(w.MoreExamples);
            Check(!Find(w,"Demo8").IsEnabled && !Find(w,"Demo9").IsEnabled &&
                HasText(w.DetailArea,"另一项") && !w.Workspace.Dirty,"auto-enabled partner");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeProtection()
    {
        var c=new ManualClock();
        var w=c.Open(Fixture(Hold));
        try
        {
            PracticeReady(w,c,false);
            Demo(w,DemoKind.Light);
            var prior=FinishDemo(w,c);
            c.Advance(1);
            Demo(w,DemoKind.Hold);
            var sim=w.Session!;
            for (int i=0; i<3; i++) c.Tick(w,50);
            Check(sim.Snapshot.Held && sim.Snapshot.Practice.Last==prior.Last,"not held");
            for (int i=0; i<21; i++) c.Tick(w,50);
            Check(!sim.Snapshot.Held && sim.Snapshot.Practice.Playing==null &&
                sim.Snapshot.Practice.Last==prior.Last && sim.Snapshot.Facts.LastStop==StopReason.MouseTimeout,
                "protection counted as release");
            c.Tick(w,50);
            Check(w.Once.IsEnabled && !sim.Snapshot.Held,"old hold restarted");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeRates()
    {
        foreach (int? limit in new int?[] { null,15,16,19,20,90 })
        foreach (int preview in new[] {15,60})
        {
            var c=new ManualClock();
            var w=c.Open(PracticeDefaults with { RecognitionLimit=limit,PreviewFps=preview });
            try
            {
                PracticeReady(w,c);
                Demo(w,DemoKind.Short);
                int step=(int)w.PlaybackInterval.TotalMilliseconds+1;
                var status=FinishDemo(w,c,step);
                Check(status.Left?.Fired==true && status.Last?.Round.Decision?.Frame.Version==
                    w.Session!.Snapshot.Version && w.Trial.RecognitionLimit==limit && w.Trial.PreviewFps==preview,
                    $"filtered short eye {limit}/{preview}");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void PracticeLive()
    {
        var w=OpenShell(PracticeDefaults with { RecognitionLimit=15,PreviewFps=60 });
        try
        {
            Press(w.Play);
            ConfirmFresh(w);
            Press(w.Once);
            var sim=w.Session!;
            WaitFor(() => sim.Snapshot.Practice.Playing==null);
            Check(sim.Snapshot.Practice.Left is { Fired:true } && !sim.Snapshot.Held &&
                sim.Snapshot.Observation?.Signals==Neutral,"live once");
            Press(w.Simulate);
            WaitFor(() => sim.Snapshot.Held);
            Press(w.Relax);
            Check(!sim.Snapshot.Held && sim.Snapshot.Practice.Last?.Round.Id.Number==2,"live recovery");
            Demo(w,DemoKind.Twice);
            WaitFor(() => sim.Snapshot.Practice.Playing==null);
            Check(!sim.Snapshot.Held && sim.Snapshot.Practice.Last is
                { Round.Id.Number:4, Round.Result:RoundResult.Completed },
                $"live second attempt: round={sim.Snapshot.Facts.RoundNumber}, stop={sim.Snapshot.Facts.LastStop}, notice={sim.Snapshot.Practice.Notice}");
        }
        finally { CloseTrial(w); }
    }
}
