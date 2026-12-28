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
    private static Rect BoundsOf(ValidationWindow w, FrameworkElement e) =>
        e.TransformToAncestor(w.Surface).TransformBounds(new Rect(e.RenderSize));

    private static void PracticeLayout()
    {
        var w = OpenShell(PracticeDefaults);
        try
        {
            Rect Box(FrameworkElement element) => BoundsOf(w,element);
            foreach (var (width,height) in new[] {(1480,870),(800,530),(1120,680),(1300,800),(1600,900)})
            {
                UseDisplay(w,width,height);
                VerifyLayout(w);
                CheckHit(w,w.Single,w.Joint,w.BindingButton,w.HoldButton,w.ToggleButton,w.TapButton,
                    w.Advanced,w.Protection);
                var hint = Box(w.PracticeHint);
                var title = Box(w.PracticeTitle);
                var help = Box(w.PracticeHelp);
                Check(hint.Contains(title) && hint.Contains(help) && hint.Bottom < Box(w.SaveButton).Top &&
                    Box(w.Advanced).Bottom < hint.Top, $"practice bounds {width} {hint} {title} {help}");
                Check(w.ThresholdBar.IsVisible == (height != 530) && w.Thresholds.IsVisible == w.Sensitivity.IsVisible,
                    $"threshold visibility {width}");
                if (w.ThresholdBar.IsVisible)
                {
                    CheckHit(w,w.Easier,w.Harder);
                    Check(Box(w.ThresholdBar).Contains(Box(w.Thresholds)), $"threshold bounds {width}");
                }
                if (height < 800)
                {
                    Check(title.Right < help.Left, $"compact instruction {width}");
                    continue;
                }
                Check(title.Left == help.Left && title.Bottom <= help.Top, $"stacked instruction {width}");
                if (width < 1480) continue;
                foreach (var button in new[] {w.Single,w.Joint,w.BindingButton,w.HoldButton,w.ToggleButton,
                    w.TapButton,w.Easier,w.Harder,w.ResetSensitivity,w.Advanced,w.Protection})
                    Check(button.ActualHeight is >= 54 and <= 56 && button.FontSize == 23,
                        $"target {width} {button.Name} {button.RenderSize}");
                foreach (var (left,right) in new[] {(w.Single,w.Joint),(w.HoldButton,w.ToggleButton),
                    (w.ToggleButton,w.TapButton),(w.Easier,w.Harder),(w.Harder,w.ResetSensitivity),(w.Advanced,w.Protection)})
                    Check(Math.Abs(Box(right).Left - Box(left).Right - 8) <= 1, $"column gap {width} {left.Name}");
                FrameworkElement[] stack = [w.BindingButton,w.HoldButton,w.Easier,w.ThresholdBar,w.Advanced,
                    w.PracticeHint,w.SaveButton];
                for (int i=1; i<stack.Length; i++)
                {
                    double gap = Box(stack[i]).Top - Box(stack[i-1]).Bottom;
                    Check(Math.Abs(gap - (i <= 2 ? 6 : 8)) <= 1, $"row gap {width} {stack[i].Name} {gap}");
                }
            }
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeTargets(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            foreach (var (width,height) in new[] {(800,530),(1120,680),(1480,870),(1600,900)})
            {
                UseDisplay(w,width,height);
                CheckHit(w,w.Simulate,w.Once,w.Pause,w.Release);
                var box = BoundsOf(w,w.Simulate);
                var once = BoundsOf(w,w.Once);
                c.Advance(1);
                Press(w.Simulate);
                CheckHit(w,w.Relax,w.Release);
                Check(!w.Simulate.IsVisible && w.Relax.Tag as string == "primary" &&
                    box == BoundsOf(w,w.Relax) && once == BoundsOf(w,w.Once), "hold moved");
                c.Tick(w,50); c.Tick(w,50);
                Check(w.Session!.Snapshot.Held, "hold lost");
                c.Advance(1); Press(w.Relax);
                CheckHit(w,w.Simulate,w.Once);
                Check(!w.Relax.IsVisible && !w.Session.Snapshot.Held,"rest did not restore target");
                Press(w.MoreExamples.IsVisible ? w.MoreExamples : w.CompactMore);
                Check(!w.BindingButton.IsEnabled && !w.ToggleButton.IsEnabled,"focus behind directory");
                Click(w,"Back");
                CheckHit(w,w.BindingButton);
                if (width >= 1400)
                    Check(w.BindingButton.ActualHeight > w.Advanced.ActualHeight &&
                        w.Advanced.ActualHeight >= 48 && w.Advanced.FontSize == 23,"secondary size");
                Press(w.BindingButton);
                var key = Find(w,"Key",Pad("A"));
                CheckHit(w,key,Find(w,"Key",Pad("B")));
                Check(key.ActualHeight >= 48 && key.ActualHeight <= 116,"key size "+key.RenderSize);
                if (width == 1600) Render(w,evidence,"opt-picker");
                Click(w,"Back");
            }
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeBindings(string evidence)
    {
        var w = OpenShell(PracticeDefaults with
        {
            RightEye = new(false,new(BindingKind.Keyboard,"A")),
            Brows = new(true,new(BindingKind.Mouse,"Left")),
            JawLeft = new(true,new(BindingKind.Keyboard,"NumpadEnter")),
            JawRight = new(true,new(BindingKind.Keyboard,"Print Screen"))
        });
        try
        {
            Check(FaceBinding.All.Select(k => KeyDirectory.RowLabel(k)).Distinct().Count()==145,"ambiguous short keys");
            foreach (var (width,height) in new[] {(800,530),(1110,590),(1135,650),(1275,776),(1280,780),(1300,800),(1366,830),(1480,870),(1600,900)})
            {
                UseDisplay(w,width,height);
                VerifyLayout(w);
                var rows = new[] {w.LeftEye,w.RightEye,w.Brows,w.JawLeft,w.JawRight};
                for (int i=0; i<rows.Length; i++)
                {
                    var row = rows[i];
                    var key = KeyDirectory.Full(w.Trial.Plan[(FaceAction)i].Binding);
                    Check(AutomationProperties.GetName(row.Choose).Contains(key),"missing name "+key);
                    var label = BoundsOf(w,row.Label);
                    var binding = BoundsOf(w,row.BoundKey);
                    var box = BoundsOf(w,row.Choose);
                    Check(label.Top >= box.Top && binding.Bottom <= box.Bottom && label.Bottom <= binding.Top+1 &&
                        row.Track.ActualWidth >= 12,$"{width} {box} {label} {binding} track {row.Track.ActualWidth}");
                    Press(row.Choose);
                    Check(w.BindingValue.Text.Contains(key),"missing full binding");
                }
                Check(w.LeftEye.BoundKey.Text == "Xbox A" && w.RightEye.BoundKey.Text == "键盘 A" &&
                    w.RightEye.State.Text.Contains("关闭") && w.Brows.BoundKey.Text == "鼠标 左键","disabled/device");
                if (width is 800 or 1280 or 1480) Render(w,evidence,"opt-bindings-"+width);
            }
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeCleanDisplay()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { RightEye=Rule("B",Toggle) });
        try
        {
            PracticeReady(w,c);
            Press(w.RightEye.Choose); Press(w.Once);
            var locked = FinishDemo(w,c);
            Press(w.LeftEye.Choose);
            Demo(w,DemoKind.Normal);
            Check(!w.Why.IsEnabled && w.RightEye.Peak.Text=="" && w.RightEye.State.Text=="已锁定","stale row");
            var first = FinishDemo(w,c);
            Check(first.Right==locked.Right && w.LeftEye.Verdict.Text=="已触发","independent history");
            Demo(w,DemoKind.Normal);
            Check(!w.Why.IsEnabled && w.LeftEye.Peak.Text=="","same example reused");
            FinishDemo(w,c);
            Demo(w,DemoKind.Hold);
            Check(!w.Why.IsEnabled && w.LeftEye.Peak.Text=="","directory hold inherited history");
            c.Tick(w,50); c.Tick(w,50); c.Tick(w,50);
            c.Advance(1); Press(w.Relax);
            Check(w.Why.IsEnabled && w.RightEye.Peak.Text=="","wrong hold attribution");
            Press(w.Once);
            Check(w.RightEye.Peak.Text=="92%" && w.LeftEye.Peak.Text=="92%" && w.Why.IsEnabled &&
                w.RightEye.State.Text=="已锁定","free history not restored");
            FinishDemo(w,c);
            Press(w.Play);
            Check(!w.Why.IsEnabled && w.RightEye.Peak.Text=="","history leaked to restart");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeBlinkFeedback(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            Press(w.Once);
            var before = FinishDemo(w,c);
            Demo(w,DemoKind.Blink);
            var sim = w.Session!;
            Check(sim.Snapshot.Practice.Playing!.Duration(sim.Snapshot.Plan)==155,"changed blink source");
            var done = FinishDemo(w,c);
            Check(done.Last==before.Last && !w.Why.IsEnabled && done.BlinkUntil==sim.Snapshot.Now+Ms(800) &&
                !sim.Snapshot.Held && sim.Snapshot.Observation?.Signals==Neutral,"blink counted or held");
            for (int i=0; i<15; i++) c.Tick(w,50);
            Check(w.RunState.Text=="眨眼已过滤" && w.LeftEye.Verdict.Text=="—","blink feedback");
            Render(w,evidence,"opt-blink");
            c.Tick(w,50);
            Check(w.RunState.Text=="面部已放松" && w.Once.IsEnabled,"blink blocked next attempt");
            Demo(w,DemoKind.Blink); FinishDemo(w,c);
            Press(w.Once);
            Check(w.RunState.Text!="眨眼已过滤" && w.Why.IsEnabled,"stale blink");
            FinishDemo(w,c);
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeTapFeedback()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Tap) });
        try
        {
            PracticeReady(w,c);
            Press(w.Brows.Choose); Press(w.Once);
            var sim = w.Session!;
            c.Tick(w,50);
            Check(sim.Snapshot.Held,"tap missing");
            var done = FinishDemo(w,c);
            var tap = done.Last!.Round.Contribution!;
            Check(tap.Expired && tap.RemovedAt==tap.PressedAt+Ms(25) && !sim.Snapshot.Held,"tap duration changed");
            while (sim.Snapshot.Now < tap.RemovedAt + Ms(1450)) c.Tick(w,50);
            Check(w.RunState.Text=="已单击" && !sim.Snapshot.Held,"visual lifetime");
            c.Tick(w,50);
            Check(w.RunState.Text!="已单击","stale click");
            Press(w.Once); FinishDemo(w,c);
            Demo(w,DemoKind.Light);
            Check(w.RunState.Text!="已单击","tap covered next demo");
            FinishDemo(w,c);
            Check(w.Brows.Verdict.Text=="未触发" && w.RunState.Text!="已单击","tap covered failure");
            Press(w.Once); FinishDemo(w,c);
            Press(w.FaultTab); Click(w,"Covered");
            Press(w.FaultTab); Click(w,"Recover"); c.Tick(w,50);
            Check(w.RunState.Text!="已单击","interrupted feedback revived");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticePacing()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            foreach (var kind in new[] {DemoKind.LeftWithRight,DemoKind.RightWithLeft})
            {
                Demo(w,kind);
                for (int i=0; i<20; i++) c.Tick(w,50);
                Check(w.Session!.Snapshot.Held && w.Session.Snapshot.Practice.Playing?.Kind==kind,"short companion");
                c.Tick(w,50);
                Check(!w.Session.Snapshot.Held && w.Session.Snapshot.Practice.Playing==null,"long companion");
            }
            Demo(w,DemoKind.Twice);
            var sim = w.Session!;
            for (int i=0; i<10; i++) c.Tick(w,50);
            var first = sim.Snapshot.Practice.Last!.Round;
            for (int i=0; i<11; i++) c.Tick(w,50);
            Check(sim.Snapshot.Facts.Current==null && !sim.Snapshot.Held,"early repeat");
            c.Tick(w,50);
            Check(sim.Snapshot.Facts.Current?.Started==first.FinishedAt+Ms(600),"wrong neutral interval");
            FinishDemo(w,c);
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeWinnerState(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { RightEye=Rule("B",Toggle) });
        try
        {
            PracticeReady(w,c);
            Press(w.RightEye.Choose); Press(w.Once); FinishDemo(w,c);
            Press(w.LeftEye.Choose);
            Demo(w,DemoKind.First);
            c.Tick(w,50);
            Check(w.OutcomeDetail.Text.Contains("Xbox Y 已按下") && w.Session!.Snapshot.Brows.Contributing,"winner missing");
            Press(w.Why);
            Check(HasText(w.DetailArea,"Xbox A") && HasText(w.DetailArea,"Xbox Y 已按下"),"wrong initial peers");
            FinishDemo(w,c);
            Check(w.Outcome.Text.Contains("左眼闭合") && w.Outcome.Text.Contains("双眉抬起") &&
                HasText(w.DetailArea,"Xbox Y 已释放") && !w.OutcomeDetail.Text.Contains("已按下") &&
                HasText(w.DetailArea,"B 已锁定") && w.Session!.Snapshot.RightEye.Contributing,"stale winning press");
            foreach (var width in new[] {1600,800})
            {
                UseDisplay(w,width,width==800 ? 530 : 900);
                VerifyLayout(w);
                Check(BoundsOf(w,w.Outcome).Right <= BoundsOf(w,w.Why).Left,"summary under reason");
                Render(w,evidence,"opt-wrong-"+width);
            }
            Click(w,"Back");
            Demo(w,DemoKind.Together);
            var tie = FinishDemo(w,c);
            Check(tie.VisibleLast?.Round.Result==RoundResult.Conflict && w.LeftEye.Verdict.Text=="—" &&
                w.Brows.Verdict.Text=="—" && w.RightEye.State.Text=="已锁定","tie wrote rows");
            Press(w.Why);
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"Xbox A 未新增") && HasText(w.DetailArea,"Xbox Y 未新增") &&
                HasText(w.DetailArea,"B 已锁定"),"tie keys");
            Render(w,evidence,"opt-tie-800");
            Press(w.Release);
            Check(!HasText(w.DetailArea,"已锁定") && HasText(w.DetailArea,"当前无模拟键"),"tie still locked");
            Check(HasText(w.DetailArea,"冲突 1 次") && HasText(w.DetailArea,"92%"),"lost tie data");
            Click(w,"Back"); Press(w.Brows.Choose); Press(w.BindingButton); Click(w,"Unbind");
            Press(w.Why);
            Check(HasText(w.DetailArea,"原参数") && HasText(w.DetailArea,"原 Xbox Y") &&
                HasText(w.DetailArea,"现 未绑定"),"peer rebind lost");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeOldData(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            Demo(w,DemoKind.Light); FinishDemo(w,c);
            Press(w.Why);
            Check(HasText(w.DetailArea,"差 4 个百分点") && HasText(w.DetailArea,"不必用力"),"gap");
            Click(w,"Back"); Press(w.Easier);
            Check(w.LeftEye.Verdict.Text=="原参数" && w.LeftEye.Verdict.Foreground==w.FindResource("Muted"),"old badge");
            Press(w.BindingButton); Click(w,"Unbind");
            Press(w.JawLeft.Choose);
            Press(w.Why);
            Check(HasText(w.DetailArea,"原 Xbox A") && HasText(w.DetailArea,"现 未绑定") &&
                HasText(w.DetailArea,"65%") && HasText(w.DetailArea,"70%") &&
                !HasText(w.DetailArea,"更容易触发"),"stale suggestion or changed identity");
            Render(w,evidence,"opt-old");
            UseDisplay(w,800,530); VerifyLayout(w);
            var before = w.Session!.Snapshot;
            Check(HasText(w.DetailArea,"原 Xbox A") && HasText(w.DetailArea,"65%") &&
                HasText(w.DetailArea,"70%") && HasText(w.DetailArea,"现 未绑定"),"compact old data");
            Render(w,evidence,"opt-old-800");
            Check(w.Session.Snapshot==before && HasText(w.DetailArea,"原参数"),"report changed result");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeNearMiss()
    {
        // (66 - 6) / (92 - 6) = 69.767...%, below 70 even though it rounds to 70.
        var c = new ManualClock();
        var basis = new CalibrationBasis(1,1,new());
        var levels = new CalibrationSet(new(LeftEye:new(basis,6)),LeftEye:new(basis,92));
        var w = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults, Calibration=levels }),clock:c);
        try
        {
            UseDisplay(w,800,530); w.UpdateLayout();
            PracticeReady(w,c);
            Demo(w,DemoKind.Light);
            var done=FinishDemo(w,c);
            Check(done.Left is {Fired:false,Peak:>69.7 and <70} && w.LeftEye.Peak.Text=="<70%","rounded to trigger");
            Press(w.Why);
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"69.77%") && HasText(w.DetailArea,"差 0.23 个百分点"),"rounded away gap");
        }
        finally { CloseTrial(w); }
    }

    private static void PracticeShortReason(string evidence)
    {
        foreach (int delay in new[] {0,200})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Tap,delay) });
            try
            {
                UseDisplay(w,800,530); w.UpdateLayout();
                PracticeReady(w,c); Press(w.Brows.Choose);
                Demo(w,DemoKind.Short); FinishDemo(w,c);
                Press(w.Why); VerifyLayout(w);
                Check(delay==0 ? HasText(w.DetailArea,"若非本意") && HasText(w.DetailArea,"从达线到触发 0") :
                    HasText(w.DetailArea,"连续达线 150") && HasText(w.DetailArea,"延时 200") &&
                    !HasText(w.DetailArea,"百分点"),"duration conflated with delay");
                Render(w,evidence,"opt-short-"+delay);
            }
            finally { CloseTrial(w); }
        }
    }
}
