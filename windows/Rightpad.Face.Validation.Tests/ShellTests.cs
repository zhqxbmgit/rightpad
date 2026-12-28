using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static ValidationWindow OpenShell(TrialSettings? settings = null) =>
        OpenReviewWindow(new MemoryValidationStore(settings == null ? null : Initial with { Settings = settings }));

    private static ValidationWindow OpenReviewWindow(MemoryValidationStore store, Action<Action>? post = null,
        TimeProvider? clock = null)
    {
        var w = new ValidationWindow(store, post, clock)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000,
            ShowActivated = false, ShowInTaskbar = false, Opacity = 0
        };
        w.Show();
        return w;
    }

    // Exercise constrained work areas without changing the Windows desktop.
    private static void UseDisplay(ValidationWindow w, double width, double height)
    {
        w.FitWorkArea(new Size(width,height));
        w.Width = width;
        w.Height = height;
        w.UpdateLayout();
        Check(Math.Abs(w.ActualWidth-width)<1 && Math.Abs(w.ActualHeight-height)<1,
            $"unexpected window {w.ActualWidth}x{w.ActualHeight}, expected {width}x{height}");
    }

    private static void NormalWindow(string evidence)
    {
        var w=OpenShell();
        try
        {
            var area=SystemParameters.WorkArea;
            Check(w.MinWidth==Math.Min(1480,area.Width) && w.MinHeight==Math.Min(870,area.Height),
                "startup bounds");
            w.FitWorkArea(new Size(1920,1040));
            w.Width=800; w.Height=530;
            VerifyLayout(w);
            Check(w.ActualWidth==1480 && w.ActualHeight==870 && w.MoreExamples.IsVisible &&
                w.Sensitivity.IsVisible && !w.CompactMore.IsVisible,"small window reachable");
            CheckHit(w,w.Play,w.ExitButton,w.Advanced);
            Render(w,evidence,"normal-floor");
            UseDisplay(w,1600,900);
            w.Resources[SystemParameters.WorkAreaKey]=new Rect(0,0,1280,720);
            VerifyLayout(w);
            Check(w.ActualWidth<=1280 && w.ActualHeight<=720,"exceeds work area");
            w.Resources[SystemParameters.WorkAreaKey]=new Rect(0,0,1920,1040);
            VerifyLayout(w);
            Check(w.ActualWidth==1480 && w.ActualHeight==870 && w.Session==null && !w.Workspace.Dirty,
                "normal layout did not return");
        }
        finally { CloseTrial(w); }
    }

    private static void Press(Button button)
    {
        Check(button.IsEnabled && button.IsVisible, $"unavailable {button.Name}");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
    }

    private static void VerifyLayout(ValidationWindow w)
    {
        w.Surface.UpdateLayout();
        var area = new Rect(w.Surface.RenderSize);
        foreach (var button in new[] { w.ActionsTab, w.CalibrationTab, w.CameraTab, w.PerformanceTab,
                                       w.Play, w.Pause, w.Release, w.CameraOff, w.ExitButton })
        {
            var rect = button.TransformToAncestor(w.Surface).TransformBounds(new Rect(button.RenderSize));
            Check(area.Contains(rect) && rect.Width >= 84 && rect.Height >= 51 && button.IsVisible,
                $"unreachable {button.Name} {rect} in {area}");
        }
        Check(!w.CameraOff.IsEnabled && w.ExitButton.IsEnabled, "unsafe footer");
        void TextFits(DependencyObject node)
        {
            if (node is UIElement { IsVisible: false }) return;
            if (node is TextBlock t)
            {
                var rect = t.TransformToAncestor(w.Surface).TransformBounds(new Rect(t.RenderSize));
                Check(area.Contains(rect) && t.ActualWidth + 1 >= t.DesiredSize.Width - t.Margin.Left - t.Margin.Right &&
                      t.ActualHeight + 1 >= t.DesiredSize.Height - t.Margin.Top - t.Margin.Bottom,
                      $"clipped {t.Text} {rect} in {area}");
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                TextFits(VisualTreeHelper.GetChild(node, i));
        }
        TextFits(w.Surface);
    }

    private static void ShellLayouts(string evidence)
    {
        var w = OpenShell();
        try
        {
            Check(w.Safety.Text == "仅模拟 · 不发送按键" && w.Target.Text == "暂无目标" &&
                  w.Session == null && !w.Pause.IsEnabled && !w.Release.IsEnabled &&
                w.Single.IsVisible && (string)w.Single.Content == "✓  单项调试" &&
                w.LeftEye.Choose.IsVisible && w.LeftEye.Choose.Tag as string == "selected" &&
                w.LeftEye.Label.Text == "左眼闭合", "dirty startup");
            SignalRow[] rows = [w.LeftEye, w.RightEye, w.Brows, w.JawLeft, w.JawRight];
            foreach (var row in rows)
                Check(row.Strength.Text == "—" && row.State.Text == "未绑定 · 关", "startup signal");
            foreach (var (width, height) in new[] { (1600, 900), (1120, 680), (800, 530) })
            {
                UseDisplay(w,width,height);
                w.UpdateLayout();
                Console.WriteLine($"  {width}x{height} DIP, content {w.Surface.RenderSize}");
                Press(w.ActionsTab);
                VerifyLayout(w);
                if (width != 1120) Render(w, evidence, $"shell-{width}-start");
                Press(w.Play);
                var session = w.Session!;
                Check(session.Snapshot is { Active: true, Held: false, Confirmed: false, Plan.Only: FaceAction.LeftEye } &&
                      w.LeftEye.Strength.Text != "—" && w.Pause.IsEnabled && w.Release.IsEnabled, "observation");
                foreach (var page in new[] { w.CalibrationTab, w.CameraTab, w.PerformanceTab, w.ActionsTab })
                {
                    var before = session.Snapshot;
                    Press(page);
                    VerifyLayout(w);
                    Check(session.Snapshot == before && w.Session == session && page.Tag as string == "selected",
                          "navigation altered simulation");
                    if (page == w.PerformanceTab)
                        Check(w.Value1.Text == "跟随采集" && w.Value2.Text == "30 FPS" && w.Value3.Text == "未测", "defaults");
                    if (width == 1600) Render(w, evidence, $"shell-{page.Name}");
                }
                Press(w.Pause);
                Press(w.Release);
                VerifyLayout(w);
                if (width == 800) Render(w, evidence, "shell-800-paused");
                Press(w.Play);
                Check(!session.Snapshot.Active && w.Session == null && w.LeftEye.Strength.Text == "—", "stop");
            }
        }
        finally { w.Close(); }
    }

    // Inject a saved fixture and observations directly. The normal UI never auto-confirms.
    private static ScheduledSimulation ShellHold(ValidationWindow w)
    {
        Press(w.Play);
        var sim = w.Session!;
        Check(sim.Confirm(sim.Snapshot.Observation!.Value.Frame), "fixture confirmation");
        sim.Observe(ShellInput(sim, 2, Neutral));
        EyeGesture(sim, 3);
        Check(sim.Snapshot is { Held: true, LeftEye.Contributing: true }, "missing hold");
        return sim;
    }

    // TimedInput's standalone tests use track 7. Keep the window's actual candidate
    // identity for the entire gesture or the safety core correctly revokes it.
    private static ExampleObservation ShellInput(ScheduledSimulation sim, int number, FaceSignals signals) =>
        TimedInput(sim, number, signals) with { Track = sim.Snapshot.Observation!.Value.Track };

    private static void EyeGesture(ScheduledSimulation sim, int number)
    {
        var eye = Neutral with { LeftEye = 91 };
        sim.Observe(ShellInput(sim, number, eye));
        Thread.Sleep(65);
        sim.Observe(ShellInput(sim, number + 1, eye));
    }

    private static TrialSettings Fixture(TriggerMode mode) => TrialSettings.Empty with
    {
        LeftEye = new(true, Mouse("Left"), mode), Safety = new(MouseSeconds: 1)
    };

    private static void ShellSafety()
    {
        foreach (var mode in new[] { TriggerMode.Hold, TriggerMode.Toggle })
        {
            var w = OpenShell(Fixture(mode));
            try
            {
                var sim = ShellHold(w);
                var old = ShellInput(sim, 5, Neutral);
                Press(w.CameraTab);
                Check(sim.Snapshot.Held && w.Keys.Text.Contains("按下") &&
                      w.LeftEye.State.Text == (mode == TriggerMode.Toggle ? "已锁定" : "按住中"), "switch lost hold");
                Press(w.Release);
                Check(!sim.Snapshot.Held && sim.Snapshot.Confirmed && w.Keys.Text == "已全部松开" &&
                      sim.Observe(old) == HoldChange.Ignored, "stale gesture");
                EyeGesture(sim, 6);
                Check(!sim.Snapshot.Held, "repeated before relaxation");
                sim.Observe(ShellInput(sim, 8, Neutral));
                EyeGesture(sim, 9);
                Check(sim.Snapshot.Held, "fresh input lost");
                Press(w.Pause);
                Press(w.Release);
                Check(sim.Snapshot is { Mode: SimulationMode.Paused, Held: false } &&
                      w.Pause.Content as string == "恢复模拟", "pause reversed");
                Press(w.Pause);
                EyeGesture(sim, 11);
                Check(!sim.Snapshot.Held && sim.Snapshot.Mode == SimulationMode.Running, "resume replayed expression");
            }
            finally { w.Close(); }
        }
    }

    private static void ShellDeadlines()
    {
        var w = OpenShell(Fixture(TriggerMode.Toggle));
        try
        {
            var sim = ShellHold(w);
            Thread.Sleep(1120); // No dispatcher, no frames and no UI polling.
            Check(sim.Snapshot is { Active: true, Held: false, LeftEye.Contributing: false }, "UI blocked expiry");
            sim.BeginCalibration(sim.Snapshot.Version);
            Press(w.Release);
            Check(sim.Snapshot.Mode == SimulationMode.Calibrating && !w.Pause.IsEnabled, "calibration reversed");
            sim.Fail(sim.Snapshot.Version, ExampleFault.WorkerExited);
            Press(w.Release); // Even a click already enabled before the fault cannot revive it.
            Check(!w.Pause.IsEnabled && !w.Release.IsEnabled && w.RunState.Text == "故障已停止" &&
                  sim.Snapshot.Fault == ExampleFault.WorkerExited, "fault cleared");
            Press(w.Play);
            Check(w.Session!.Snapshot.Version.Run != sim.Snapshot.Version.Run &&
                  w.Session.Snapshot is { Active: true, Held: false, Confirmed: false }, "old session reused");
        }
        finally { w.Close(); }
    }

    private static void ShellExit()
    {
        foreach (bool footer in new[] { false, true })
        {
            var w = OpenShell(Fixture(TriggerMode.Hold));
            var old = ShellHold(w);
            if (footer) Press(w.ExitButton);
            else w.Close();
            Check(old.Snapshot is { Held: false, Active: false, Next: null } && w.Session == null, "held after close");
        }
        var reopened = OpenShell();
        try
        {
            Press(reopened.Play);
            WaitFor(() => reopened.Session!.Snapshot.Observation?.Signals.LeftEye > 70);
            Check(!reopened.Session!.Snapshot.Confirmed && !reopened.Session.Snapshot.Held, "self-confirmation");
            Press(reopened.Play);
            Check(reopened.Session == null && reopened.Target.Text == "暂无目标", "late tick");
        }
        finally { reopened.Close(); }
    }
}
