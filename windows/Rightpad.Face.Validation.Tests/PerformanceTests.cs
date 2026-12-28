using System;
using System.Linq;
using System.Windows;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void Limit(ValidationWindow w, int? fps)
    {
        Press(w.LimitButton);
        if (fps == null) Click(w,"Follow");
        else Press(Find(w,"Rate",fps));
    }

    private static void PreviewLimit(ValidationWindow w, int fps)
    {
        Press(w.PreviewRate);
        Press(Find(w,"PreviewOption",fps));
    }

    private static void ThreeRates(string evidence)
    {
        var w=OpenShell(ReviewBaseline);
        try
        {
            Press(w.CameraTab);
            Format(w,60);
            Press(w.PerformanceTab);
            Limit(w,90);
            PreviewLimit(w,15);
            Check(w.Workspace.Changes.Length==3 && w.Trial is { Capture.Fps:60,RecognitionLimit:90,PreviewFps:15 }
                && w.ActualCapture.Text=="未测" && w.Value3.Text=="未测" && w.ActualPreview.Text=="未测",
                "requests became measurements");
            Press(w.ViewChanges);
            Render(w,evidence,"three-rates");
            Press(Find(w,"Restore",w.Workspace.Changes.Single(x=>x.Field==TrialField.Recognition)));
            Check(w.Trial is { Capture.Fps:60,RecognitionLimit:60,PreviewFps:15 } && w.Workspace.Changes.Length==2,
                "coupled request");
            Click(w,"Return");
            Press(w.Discard);
            Check(w.Trial==ReviewBaseline && w.Value2.Text=="30 FPS","stale preview");
        }
        finally { CloseTrial(w); }
    }

    private static void PreviewLifetime(string evidence)
    {
        Check(!ValidationWindow.WantsPreview(true,WindowState.Minimized,false,true) &&
            ValidationWindow.WantsPreview(true,WindowState.Normal,false,true) &&
            ValidationWindow.WantsPreview(true,WindowState.Maximized,false,true) &&
            !ValidationWindow.WantsPreview(false,WindowState.Normal,false,true) &&
            !ValidationWindow.WantsPreview(true,WindowState.Normal,false,false),"visibility policy");
        var w=OpenShell(ReviewBaseline);
        try
        {
            var sim=ShellHold(w);
            var version=sim.Snapshot.Version;
            Press(w.CameraTab);
            Press(w.Zoom);
            Check(w.Zoom.IsVisible && w.Release.IsEnabled && w.Pause.IsEnabled, "missing safety controls");
            Render(w,evidence,"zoom");
            Press(w.Zoom);
            Press(w.Mirror);
            Press(w.CameraHide);
            Check(!w.Scene.HasImage && w.Trial.Preview && sim.Snapshot.Held && sim.Snapshot.Version==version,
                "hide or mirror reset hold");
            Press(w.CameraHide);
            Check(w.Scene.HasImage && sim.Snapshot.Held,"show withdrew");
            Press(w.PerformanceTab);
            PreviewLimit(w,0);
            Check(!w.Trial.Preview && w.ActualPreview.Text=="已关闭" && sim.Snapshot.Held &&
                sim.Snapshot.Version==version && w.Trial.RecognitionLimit==60,"preview affected control");
            var draws = w.PreviewUpdates;
            long last=sim.Snapshot.Observation!.Value.Frame.Number;
            WaitFor(()=>sim.Snapshot.Observation?.Frame.Number>last+2);
            Check(draws==w.PreviewUpdates && sim.Snapshot.Confirmed,"hidden preview still drawing or no input");
            Render(w,evidence,"preview-off");
            w.Hide();
            w.Show();
            Check(!w.PreviewVisible && !w.Trial.Preview && w.PreviewUpdates==draws,"explicit closure undone");
            PreviewLimit(w,5);
            WaitFor(()=>w.PreviewUpdates>draws);
            w.Hide();
            draws=w.PreviewUpdates;
            last=sim.Snapshot.Observation!.Value.Frame.Number;
            WaitFor(()=>sim.Snapshot.Observation?.Frame.Number>last+4);
            Check(w.PreviewUpdates==draws && w.Trial.PreviewFps==5 && sim.Snapshot.Active,"hidden window");
            w.Show();
            WaitFor(()=>w.PreviewUpdates>draws);
            Check(w.Trial.PreviewFps==5 && w.PreviewVisible,"lost visible rate");
        }
        finally { CloseTrial(w); }
    }

    private static void PerformanceReadings(string evidence)
    {
        var w=OpenShell();
        try
        {
            Press(w.PerformanceTab);
            VerifyLayout(w);
            Check(w.PageBadge.Text=="尚未实测" && w.Value1.Text=="跟随采集","bad home");
            Render(w,evidence,"performance");
            Press(w.PreviewRate);
            Check(Buttons(w.DetailArea).Count(b=>b.Name=="PreviewOption")==6,"missing rates");
            Render(w,evidence,"preview-options");
            Click(w,"Back");
            Press(w.PerformanceDetails);
            for (int i=0;i<3;i++)
            {
                Click(w,"Group",i);
                VerifyLayout(w);
                Render(w,evidence,"metrics-"+i);
            }
            foreach (string label in new[] {"主动限帧跳过","处理积压跳过","异常丢帧","过期信号","识别停滞","安全释放"})
                Check(HasText(w.DetailArea,label),"missing "+label);
            Click(w,"Back");
            Press(w.PerformanceAdvanced);
            Check(!Find(w,"Gpu").IsEnabled && !Find(w,"Threads").IsEnabled,"fake hardware controls");
            VerifyLayout(w);
            Render(w,evidence,"processor");
            Click(w,"Back");
            UseDisplay(w,800,530);
            w.UpdateLayout();
            VerifyLayout(w);
            Check(w.LimitButton.ActualHeight >= 48 && w.PreviewRate.ActualHeight >= 48, "small rate buttons");
            Render(w,evidence,"small-performance");
            Press(w.PerformanceDetails);
            VerifyLayout(w);
            Render(w,evidence,"small-metrics");
        }
        finally { CloseTrial(w); }
    }

    private static void FrameAdmission()
    {
        var follow = new LatestFrame();
        var manual = new LatestFrame();
        int accepted=0;
        for (int i=0;i<200;i++)
        {
            Check(follow.Take(i,Ms(i*5),null), "follow capped");
            if (manual.Take(i,Ms(i*5),30)) accepted++;
        }
        Check(accepted is > 0 and <= 30 && manual.Limited==200-accepted &&
              !manual.Take(199,Ms(2000),null) && !manual.Take(198,Ms(2100),30),"repeated old frame");
        Check(manual.Take(300,Ms(2200),30) && manual.Skipped==100 &&
            !manual.Take(301,Ms(2201),30) && !manual.Take(301,Ms(2300),30) &&
            !manual.Take(302,Ms(2100),30),"replayed backlog or reversed time");
    }

    private static void FollowWindow(string evidence)
    {
        var store=new MemoryValidationStore();
        var w=OpenReviewWindow(store);
        try
        {
            Press(w.PerformanceTab);
            Press(w.LimitButton);
            Check((string?)Find(w,"Follow").Tag=="selected" &&
                Buttons(w.DetailArea).Count(x=>x.Name=="Rate")==7,"missing default or preset");
            Render(w,evidence,"follow");
            Click(w,"Back");
            Press(w.CameraTab);
            Format(w,60);
            Check(w.Workspace.Changes.Single().Field==TrialField.CaptureRate && w.Trial.RecognitionLimit==null,
                "capture fixed follow");
            Press(w.PerformanceTab);
            Limit(w,60);
            Check(w.Workspace.Changes.Length==2,"same numeric rate lost distinction");
            Press(w.ViewChanges);
            Click(w,"Restore",1);
            Click(w,"Return");
            Check(w.Value1.Text=="跟随采集","follow not restored");
            Limit(w,30);
            Press(w.SaveButton);
            WaitFor(()=>w.Workspace.Pending==null);
            using var reopened=new ValidationWorkspace(store);
            Check(reopened.Draft is { RecognitionLimit:30,Capture.Fps:60,PreviewFps:30 },"manual lost");
            Press(w.CameraTab);
            Format(w,30);
            Check(w.Trial.RecognitionLimit==30,"capture changed manual");
            Press(w.PerformanceTab);
            Limit(w,null);
            Press(w.SaveButton);
            WaitFor(()=>w.Workspace.Pending==null);
            using var again=new ValidationWorkspace(store);
            Check(again.Draft.RecognitionLimit==null,"follow lost");
        }
        finally { CloseTrial(w); }
    }

    private static void CustomLimits(string evidence)
    {
        var store=new MemoryValidationStore();
        var w=OpenReviewWindow(store);
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            Press(w.PerformanceTab);
            Limit(w,20);
            Press(w.LimitButton);
            Click(w,"Custom");
            Click(w,"LessLarge");
            Check(w.Trial.RecognitionLimit==15 && !Find(w,"Less").IsEnabled && !Find(w,"LessLarge").IsEnabled,"min");
            VerifyLayout(w);
            Render(w,evidence,"custom-min");
            Click(w,"More");
            Check(w.Trial.RecognitionLimit==16,"reverse min");
            Click(w,"Less");
            for (int i=0;i<10;i++) Click(w,"MoreLarge");
            Check(w.Trial.RecognitionLimit==115,"115");
            Click(w,"MoreLarge");
            Check(w.Trial.RecognitionLimit==120 && !Find(w,"More").IsEnabled && !Find(w,"MoreLarge").IsEnabled,"max");
            Render(w,evidence,"custom-max");
            Click(w,"Less");
            Check(w.Trial.RecognitionLimit==119,"reverse max");
            Click(w,"Back");
            Click(w,"Back");
            Press(w.Discard);
            foreach (bool save in new[]{false,true})
            {
                Press(w.LimitButton);
                Click(w,"Custom");
                Check(!w.Workspace.Dirty,"opening custom changed follow");
                Click(w,"MoreLarge"); Click(w,"MoreLarge"); Click(w,"Less"); Click(w,"Less");
                Render(w,evidence,"custom-48");
                Click(w,"Back"); Click(w,"Back");
                Check(w.Trial.RecognitionLimit==48 && w.Value1.Text=="48 FPS","not retained");
                if (save) { Press(w.SaveButton); WaitFor(()=>w.Workspace.Pending==null); }
                else { Press(w.Discard); Check(w.Trial==TrialSettings.Empty,"discard custom"); }
            }
            using var again=new ValidationWorkspace(store);
            Check(again.Draft==(TrialSettings.Empty with { RecognitionLimit=48 }),"custom not persisted independently");
        }
        finally { CloseTrial(w); }
    }
}
