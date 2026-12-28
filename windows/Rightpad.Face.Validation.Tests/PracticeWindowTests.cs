using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static TrialSettings PracticeDefaults => TrialSettings.Empty with
    {
        LeftEye=Rule("A"), RightEye=Rule("B"), Brows=Rule("Y"), JawLeft=Rule("X"), JawRight=Rule("LB")
    };

    private static void PracticeReady(ValidationWindow w, ManualClock clock, bool joint = true)
    {
        if (joint) Press(w.Joint);
        Press(w.Play);
        Check(!w.Once.IsEnabled && !w.Simulate.IsEnabled, "unconfirmed gesture");
        Press(w.Confirm);
        Check(!w.Once.IsEnabled, "old natural reused");
        clock.Tick(w,(int)w.PlaybackInterval.TotalMilliseconds);
        Check(w.Once.IsEnabled && w.Simulate.IsEnabled,"no practice after natural");
    }

    private static void Demo(ValidationWindow w, DemoKind kind)
    {
        Press(w.MoreExamples.IsVisible ? w.MoreExamples : w.CompactMore);
        Click(w,"Demo"+(int)kind);
    }

    private static PracticeStatus FinishDemo(ValidationWindow w, ManualClock clock, int step = 50)
    {
        var sim = w.Session!;
        Check(sim.Snapshot.Practice.Playing != null, "not started");
        for (int i=0; i<38 && sim.Snapshot.Practice.Playing != null; i++) clock.Tick(w,step);
        Check(sim.Snapshot.Practice.Playing == null && sim.Snapshot.Active, "not finished");
        return sim.Snapshot.Practice;
    }

    private static void PracticeRows(string evidence)
    {
        var clock = new ManualClock();
        var w = clock.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,clock);
            var sim = w.Session!;
            SignalRow[] rows = [w.LeftEye,w.RightEye,w.Brows,w.JawLeft,w.JawRight];
            int[] levels = [66,82,59,85,79];
            for (int i=0; i<5; i++)
            {
                Press(rows[i].Choose);
                var prior = sim.Snapshot.Practice.Last;
                clock.Advance(1);
                Press(w.StrengthTab);
                int n=92-levels[i];
                for (int j=0; j<n/10; j++) { clock.Advance(1); Click(w,"LessLarge"); }
                for (int j=0; j<n%10; j++) { clock.Advance(1); Click(w,"Less"); }
                Click(w,"Back");
                // Start a clean independent attempt at the new strength.
                clock.Advance(1);
                Press(w.Relax);
                prior = sim.Snapshot.Practice.Last;
                Press(w.Once);
                clock.Tick(w,50);
                Check(sim.Snapshot.Practice.Last == prior && !w.Once.IsEnabled, "premature overwrite");
                var now = FinishDemo(w,clock);
                Check(now[(FaceAction)i] is { } row && row.Peak == levels[i] && row.Fired == (levels[i]>=70) &&
                    rows[i].Peak.Text == levels[i]+"%" && rows[i].Strength.Text == "0%", "row " + i);
            }
            var result = sim.Snapshot.Practice;
            var signals = new FaceSignals(8,6,12,3,4);
            clock.Advance(5);
            var frame = new ExampleFrame(sim.Snapshot.Version,sim.Snapshot.Observation!.Value.Frame.Number+1,sim.Elapsed);
            sim.Observe(new(frame,sim.Elapsed,1,1,1,true,signals));
            Press(w.JawLeft.Choose);
            foreach (var (width,height) in new[] { (800,530),(1120,680),(1600,900) })
            {
                UseDisplay(w,width,height);
                VerifyLayout(w);
                for (int i=0; i<5; i++)
                    Check(rows[i].Peak.Text == levels[i]+"%" && rows[i].Strength.Text == signals[(FaceAction)i]+"%" &&
                        rows[i].Choose.ActualHeight >= (width==800 ? 36 : 40), $"row {i} size {rows[i].Choose.RenderSize}");
                Check(sim.Snapshot.Practice == result && w.Outcome.Text.Contains("下巴右移"),"focus reassigned summary");
                Render(w,evidence,"practice-five-"+width);
            }
        }
        finally { CloseTrial(w); }
    }

    private static void PracticePair(string evidence)
    {
        foreach (bool mirror in new[] {false,true})
        {
            var clock = new ManualClock();
            var w = clock.Open(PracticeDefaults with { Mirror=mirror, Preview=!mirror });
            try
            {
                PracticeReady(w,clock);
                Press(w.RightEye.Choose);
                Press(w.StrengthTab);
                clock.Advance(1); Click(w,"LessLarge"); Click(w,"Back");
                clock.Tick(w,50); clock.Tick(w,50);
                clock.Advance(1); Press(w.Relax);
                var sim = w.Session!;
                var right = sim.Snapshot.Practice.Right;
                Check(right is { Fired:true, Peak:82 }, "missing right attempt");
                Demo(w,DemoKind.LeftWithRight);
                var result = FinishDemo(w,clock);
                Check(result.Right == right && result.Left is { Peak:85, Fired:true } &&
                    result.Last is { Companion:56, Round.Action:LeftEye }, "companion replaced independent result");
                Press(w.Why);
                Check(HasText(w.DetailArea,"右眼伴随 56") && HasText(w.DetailArea,"Xbox A"), "missing companion detail");
                Check(HasText(w.DetailArea,"双眼观察 60") && !HasText(w.DetailArea,"左眼闭合 · 左眼闭合"),
                    "eye observation time or duplicate heading");
                Render(w,evidence,"practice-companion-"+mirror);
                Click(w,"Back");
                Demo(w,DemoKind.Blink);
                Check(FinishDemo(w,clock).Last == result.Last && !sim.Snapshot.Held, "blink changed summary");
                Press(w.PerformanceTab); Press(w.ActionsTab);
                Check(sim.Snapshot.Practice.Last == result.Last, "navigation changed summary");
                Demo(w,DemoKind.RightWithLeft);
                result = FinishDemo(w,clock);
                Check(result.Right is { Peak:85, Fired:true } && result.Last is { Companion:56, Round.Action:RightEye },
                    "mirrored identity");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void PracticeDirectory(string evidence)
    {
        var clock = new ManualClock();
        var w = clock.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,clock,false);
            Press(w.MoreExamples);
            Check(!Find(w,"Demo8").IsEnabled && !Find(w,"Demo9").IsEnabled && HasText(w.DetailArea,"联合调试"),
                "competition offered in single mode");
            Click(w,"Back");
            Press(w.Joint);
            clock.Tick(w,50);
            Press(w.Confirm); clock.Tick(w,50);
            var sim = w.Session!;
            foreach (var (width,height) in new[] { (1600,900),(800,530),(1120,680),(1480,870) })
            {
                UseDisplay(w,width,height); w.UpdateLayout();
                var before=sim.Snapshot;
                Press(w.MoreExamples.IsVisible ? w.MoreExamples : w.CompactMore);
                foreach (var row in new[] {w.LeftEye,w.RightEye,w.Brows,w.JawLeft,w.JawRight})
                {
                    Press(row.Choose);
                    w.UpdateLayout();
                    Check(HasText(w.DetailArea,"模拟"+row.Label.Text),"outdated title");
                    CheckHit(w,w.Once,row.Choose,w.Pause,w.Release,w.ExitButton);
                    for (int i=0; i<10; i++)
                    {
                        var b = Find(w,"Demo"+i);
                        CheckHit(w,b);
                        Check(b.ActualHeight >= (width==800 ? 36 : 48) && AutomationProperties.GetName(b).Length>=4,
                            "target "+i+" "+b.RenderSize);
                    }
                }
                Press(w.LeftEye.Choose);
                VerifyLayout(w);
                if (width>=1400) CheckHit(w,w.ActionsTab,w.PerformanceTab);
                Check(sim.Snapshot==before && w.Trial==PracticeDefaults && Grid.GetColumn(w.Detail)==2,
                    "directory changed state or overlapped rows");
                Console.WriteLine($"  Practice {width}x{height}, content {w.Surface.RenderSize}, row {w.LeftEye.Choose.RenderSize}, directory {Find(w,"Demo0").RenderSize}");
                Render(w,evidence,"practice-examples-"+width);
                Click(w,"Back");
            }
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeKeys(string evidence)
    {
        var clock = new ManualClock();
        var w = clock.Open(PracticeDefaults with { RightEye=Rule("B",Toggle) });
        try
        {
            PracticeReady(w,clock);
            Press(w.RightEye.Choose);
            Press(w.Once);
            var prior = FinishDemo(w,clock);
            Check(w.RunState.Text == "面部已放松" && w.Keys.Text.Contains("已锁定"),"lock not separate");
            Press(w.LeftEye.Choose);
            clock.Advance(1);
            Press(w.Simulate);
            for (int i=0; i<12; i++) clock.Tick(w,50);
            Check(!w.Once.IsEnabled && !w.Simulate.IsEnabled && w.Relax.IsEnabled &&
                w.Keys.Text.Contains("A 已按下") && w.Keys.Text.Contains("B 已锁定") &&
                w.LeftEye.State.Text=="按住中" && w.RightEye.State.Text=="已锁定" &&
                w.Session!.Snapshot.Practice.Last==prior.Last,"hold replaced prior or lost B");
            foreach (int width in new[] {1600,800})
            {
                UseDisplay(w,width,width==800 ? 530 : 900);
                VerifyLayout(w);
                CheckHit(w,w.KeyList,w.Relax,w.Pause,w.Release);
                Check(w.Keys.Text.Contains("A 已按下") && w.Keys.Text.Contains("B 已锁定") &&
                    AutomationProperties.GetName(w.KeyList).Contains("Xbox B") &&
                    BoundsOf(w,w.RunState).Right < BoundsOf(w,w.KeyList).Left,"hidden or crowded keys "+width);
                Render(w,evidence,"practice-held-"+width);
            }
            clock.Advance(1); Press(w.Relax);
            Check(w.Session!.Snapshot is { Held:true, LeftEye.Contributing:false, RightEye.Contributing:true } &&
                !w.Keys.Text.Contains("A 已按下") && w.Keys.Text.Contains("B 已锁定") &&
                w.RunState.Text == "面部已放松" && w.Outcome.Text.Contains("左眼"), "released existing lock");
            Render(w,evidence,"practice-relaxed");
            Press(w.Release);
            Check(!w.Session.Snapshot.Held && w.Session.Snapshot.Practice.Last?.Round.Action==LeftEye,"safety rewrote summary");
        }
        finally { CloseTrial(w); }
    }
}
