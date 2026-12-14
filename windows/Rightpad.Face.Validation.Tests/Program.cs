using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static readonly TimeSpan Age = TimeSpan.FromMilliseconds(500);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is not [var evidence] || !Directory.Exists(evidence)) return 2;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        (string Name, Action Test)[] tests =
        [
            ("One press, sustained hold, one release, expired close ignored", CompleteRun),
            ("Fresh natural state required before the first press", NaturalFirst),
            ("Expired release cannot change a hold, expired close cannot reactivate", Expiry),
            ("Repeated and older messages do not change state", OutOfOrder),
            ("End is idempotent and late inputs cannot reactivate the old attempt", EndAttempt),
            ("Abort at every step, ignore remaining playback, restart cleanly", AbortAtEachStep),
            ("T02: monotonic clock and exact age boundary", ArtificialTime),
            ("T02: malformed observations cannot advance any watermark", BadObservations),
            ("S09: other runs, versions and late commands have no authority", Versions),
            ("S07: independent startup, process, capture and inference deadlines", Progress),
            ("S07: delayed arrivals and invalid messages do not extend deadlines", Delays),
            ("S09: reconfiguration discards evidence without restarting health checks", ChangeWhileStalled),
            ("S07/S15: latched failures, cleanup and manual restart", Failures),
            ("S08: unchanged signals and no-face inference are real progress", Stillness),
            ("S31/W05: whole image and region must agree for initial confirmation", WholeFrame),
            ("S32/W04: changed, cancelled and stale candidates cannot be confirmed", Confirmation),
            ("S06/S33: no transfer to a passerby or ambiguous track", Continuity),
            ("T03: five actions x hold, toggle and tap, immediate release, no repeats", ActionMatrix),
            ("R01: two thresholds, delayed final check and cancellation, no cooldown", Thresholds),
            ("R04/W06: offset blink, reopening and disabled companion eye", Blinks),
            ("T03: per-side companion limits, parallel clocks and bilateral release", EyeTiming),
            ("T03: opposite eye closure invalidates a pending single-eye gesture in the middle band", EyeReversal),
            ("T03: missing evidence, gaps and invalid numbers cannot complete a gesture", EvidenceBreaks),
            ("T03: processing delay cannot count as expression time, stale final frame rejected", CaptureTime),
            ("T03: bilateral close preserves toggle, ends gesture and refuses handover", EyeLock),
            ("T03: independent brow and jaw evidence, user directions, scope", LocalEvidence),
            ("R02/R07/R17: independent locks, first qualified wins, no handover", Competition),
            ("R08/R13: conflict counted once, no strength or binding tie breaker", Tied),
            ("R03: tap clock starts at admission, no extension, replay or queue", TapLifetime),
            ("R10: closed symbolic key catalog and invalid plans", BindingLimits),
            ("R10: every allowed key is addressable in memory, triggers only 0 or 255", SymbolicKeys),
            ("R14/R15: linked sensitivity, edited gap and clamping", Sensitivity),
            ("T03: precise and coarse steps cannot cross parameter boundaries", AdjustmentSteps),
            ("S09/W07: version, scope, target and fault invalidate action state", ActionReset),
            ("T04: shared safety settings, steps and bounds", SafetySettings),
            ("S04: short loss, returning hold or release and no hidden trigger", Recovery),
            ("S05: necessary local loss, global withdrawal, equality and fresh natural", UnifiedLoss),
            ("S05/S06: obscured target, elapsed capture age, replacement and fault", WholeLoss),
            ("S05/S22: extended obstruction fires once and discards pending candidates", PersistentLoss),
            ("S04/R09: locks survive short occlusion, taps still expire", LossAndTap),
            ("S03/S22: release all cancels holds, locks, taps and pending gestures", AllOff),
            ("S03/S23/P10: pause, calibration, close, stale commands and fault latch", ControlModes),
            ("S10: two artificial phones and face, release in either order", PhoneIsolation),
            ("S11/S21: overlapping holders do not restart mouse deadlines", HolderOverlap),
            ("S18/S20: 0/20/30 s and 0/20/25/50 s, both directions", MouseTimelines),
            ("S14/S18/S22: stationary hold expires, no automatic re-press", PersistentMouse),
            ("S19: other buttons and phones never arm mouse protection", ExcludedKeys),
            ("S23: normal release, replacement and stale deadlines", StaleWake),
            ("S24: simultaneous protection and health failure, strictest recovery", DeadlinePriority),
            ("S17: independent elapsed clock while UI and input producers are idle", IndependentTimers),
            ("S17/S23: pending wakeups cannot undo a new lock or resurrect a disposed session", ScheduledReset),
            ("W22/S01: reopen only settings and confirmed summaries, no simulation", ReopenSettings),
            ("W23/P08: natural and one jaw update preserve other calibration and trial settings", PartialCalibration),
            ("W24: ordinary save, discard and exit never accept calibration candidates", SeparateCommits),
            ("W25/P02: live trial, revert and preview-only changes", LiveTrial),
            ("W26: unchanged exit, edits undone and successful save stay clean", CleanExit),
            ("W27: exit save, discard and return", ExitChoices),
            ("W28/S26: occupied, no space, interrupted and failed writes preserve baseline", FailedSaves),
            ("P04/W28: duplicate writes, simultaneous workspaces and revision conflicts", WriterConflict),
            ("W28: edits during write, stale receipts and save-on-exit", EditDuringSave),
            ("W29: pending exit and store writes cannot block tap or fault cleanup", ExitProtection),
            ("W29: mouse limit expires while the exit question is unanswered", ExitMouseProtection),
            ("W30: closing clears live state and invalidates old receipts", CleanReopen),
            ("W31/P09/R10: unknown schema, corrupt settings and invalid bindings", InvalidSettings),
            ("W31: model, algorithm, capture and per-action compatibility", CalibrationCompatibility),
            ("P10: calibration clears keys, explicit resume and fresh natural required", CalibrationPause),
            ("P11: rejected samples, failure, cancellation and late callbacks", CalibrationFailure),
            ("P11/W23: retry a failed calibration without repeating the gesture", CalibrationRetry),
            ("W32: storage graph contains only validation settings and calibration summaries", StorageBoundary),
            ("W01: inspect compiled assembly references and interop", () => CheckDependencies(evidence)),
            ("W02: WPF initial state, playback, stop, exit and reopen", () => WindowLifecycle(evidence))
        ];
        int failed = 0;
        foreach (var (name, test) in tests)
        {
            try { test(); Console.WriteLine($"PASS {name}"); }
            catch (Exception error) { failed++; Console.WriteLine($"FAIL {name}\n{error}"); }
        }
        app.Shutdown();
        Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static void CompleteRun()
    {
        var run = new ExampleRun();
        void Step(ExampleStage stage, bool closed, bool held, int presses, int releases)
        {
            run.Advance();
            Console.WriteLine($"  {run.Stage}: closed={run.EyeClosed} held={run.XboxAHeld} down={run.Presses} up={run.Releases} rejected={run.RejectedExpired}");
            Check(run.Stage == stage && run.EyeClosed == closed && run.XboxAHeld == held &&
                  run.Presses == presses && run.Releases == releases, stage.ToString());
        }
        Step(ExampleStage.Natural, false, false, 0, 0);
        Step(ExampleStage.Closed, true, true, 1, 0);
        Step(ExampleStage.Holding, true, true, 1, 0);
        Step(ExampleStage.Relaxed, false, false, 1, 1);
        Step(ExampleStage.Finished, false, false, 1, 1);
        Check(run.Passed && run.RejectedExpired, "late sample accepted");
    }

    private static HoldChange Send(ExampleSession hold, int captured, bool closed, int? received = null)
    {
        hold.AdvanceTo(Ms((received ?? captured) + 1));
        return hold.Observe(Sample(hold, captured + 1, closed));
    }

    private static void NaturalFirst()
    {
        var hold = Ready();
        Check(Send(hold, 0, false, 501) == HoldChange.Expired, "stale natural state");
        Check(Send(hold, 510, true) == HoldChange.Ignored && !hold.IsHeld, "closed at start");
        Check(Send(hold, 520, false) == HoldChange.None && Send(hold, 530, true) == HoldChange.Pressed, "fresh start");
    }

    private static void Expiry()
    {
        var hold = Ready();
        Send(hold, 0, false);
        Check(Send(hold, 1, true, 500) == HoldChange.Pressed, "within age");
        Check(Send(hold, 510, false, 1010) == HoldChange.Expired && hold.IsHeld, "at expiry");
        Check(Send(hold, 1020, false) == HoldChange.Released, "fresh release");
        Check(Send(hold, 1030, true, 1531) == HoldChange.Expired && !hold.IsHeld, "past expiry");
    }

    private static void OutOfOrder()
    {
        var hold = Ready();
        Send(hold, 0, false);
        Send(hold, 100, true);
        Check(Send(hold, 100, false, 120) == HoldChange.Ignored && hold.IsHeld, "same timestamp");
        Send(hold, 150, false);
        Check(Send(hold, 130, true, 160) == HoldChange.Ignored && !hold.IsHeld, "reordered close");
    }

    private static void EndAttempt()
    {
        var hold = Ready();
        Send(hold, 0, false);
        Send(hold, 20, true);
        Check(hold.End(hold.Version) == HoldChange.Released && !hold.IsHeld, "release on end");
        Check(hold.End(hold.Version) == HoldChange.Ignored && Send(hold, 30, false) == HoldChange.Ignored &&
              Send(hold, 40, true) == HoldChange.Ignored && !hold.IsHeld, "attempt revived");
    }

    private static void AbortAtEachStep()
    {
        for (int count = 1; count <= 4; count++)
        {
            var old = new ExampleRun();
            for (int i = 0; i < count; i++) old.Advance();
            old.Abort();
            old.Abort();
            var next = new ExampleRun();
            next.Advance();
            next.Advance();
            old.Advance();
            Check(!old.XboxAHeld && old.EyeClosed == null && !old.Running && !old.Passed &&
                  old.Releases == old.Presses && next.XboxAHeld && next.Presses == 1, $"abort at {count}");
        }
    }

    private static void CheckDependencies(string evidence)
    {
        foreach (var assembly in new[] { typeof(ExampleSession).Assembly, typeof(MainWindow).Assembly })
        {
            using var file = File.OpenRead(assembly.Location);
            using var pe = new PEReader(file);
            var metadata = pe.GetMetadataReader();
            var references = assembly.GetReferencedAssemblies().Select(a => a.Name).Order().ToArray();
            Console.WriteLine($"  {assembly.GetName().Name} -> {string.Join(", ", references)}");
            // Record equality uses EqualityComparer<T>. The WPF event uses Interlocked.
            string[] allowed = assembly == typeof(ExampleSession).Assembly
                ? ["System.Runtime", "System.Collections"]
                : ["System.Runtime", "System.Threading", "System.Collections", "Rightpad.Face.Core", "WindowsBase",
                   "PresentationCore", "PresentationFramework", "System.Xaml"];
            foreach (string? name in references)
                Check(allowed.Contains(name), $"Unexpected assembly {name}");
            if (assembly == typeof(MainWindow).Assembly)
            {
                foreach (var handle in metadata.TypeReferences)
                {
                    var type = metadata.GetTypeReference(handle);
                    if (type.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;
                    var source = metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope);
                    if (metadata.GetString(source.Name) != "System.Collections") continue;
                    var name = $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}";
                    Check(name == "System.Collections.Generic.EqualityComparer`1", $"Unexpected collection {name}");
                }
            }
            Check(!metadata.MethodDefinitions.Any(h => metadata.GetMethodDefinition(h).Attributes.HasFlag(MethodAttributes.PinvokeImpl)),
                  "Unexpected native import");
            var types = metadata.TypeReferences.Select(h => metadata.GetTypeReference(h))
                .Select(t => $"{metadata.GetString(t.Namespace)}.{metadata.GetString(t.Name)}").Order().ToArray();
            File.WriteAllLines(Path.Combine(evidence, assembly.GetName().Name + ".types.txt"), types);
            foreach (var type in types)
                Check(!type.StartsWith("System.IO.") && !type.StartsWith("System.Net.") &&
                      !type.StartsWith("System.Diagnostics.Process") && !type.StartsWith("System.Runtime.Loader.") &&
                      !type.StartsWith("System.Runtime.InteropServices.NativeLibrary"), $"Unexpected type {type}");
        }
    }

    private static void WindowLifecycle(string evidence)
    {
        // Click only invokes a WPF routed event on our own object. No system input or automation.
        static void Click(Button button)
        {
            Check(button.IsEnabled, "disabled button " + button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        }
        static MainWindow Open()
        {
            var w = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000,
                ShowActivated = false, ShowInTaskbar = false, Opacity = 0
            };
            w.Show();
            Check(w.SourceLabel.Text == "示例数据" && w.SafetyLabel.Text == "仅模拟，不发送按键" &&
                  w.CaptureStatus.Text == "摄像头未使用 · 识别未启动", "missing simulation labels");
            Check(w.Current.Stage == ExampleStage.Ready && w.Current.EyeClosed == null && !w.Current.XboxAHeld &&
                  w.Current.Presses == 0 && w.Current.Releases == 0 && w.LastResult.Text == "暂无" &&
                  w.StartButton.IsEnabled && !w.AbortButton.IsEnabled, "dirty startup");
            return w;
        }
        var window = Open();
        Render(window, evidence, "ready");
        Click(window.StartButton);
        Check(window.Current.Stage == ExampleStage.Natural && !window.StartButton.IsEnabled, "start");
        var first = window.Current;
        window.StartExample();
        Check(ReferenceEquals(first, window.Current), "duplicate start replaced the run");
        WaitFor(() => window.Current.Stage == ExampleStage.Holding);
        Check(window.KeyState.Text == "持续按住" && window.Current.XboxAHeld, "hold display");
        Render(window, evidence, "holding");
        WaitFor(() => window.Current.Stage == ExampleStage.Relaxed);
        string last = window.LastResult.Text;
        Check(last.Contains("已按下并松开"), "missing result on release");
        WaitFor(() => !window.Current.Running);
        Check(window.Current.Passed && window.KeyState.Text == "已松开" && window.LastResult.Text == last &&
              window.LateState.Text == "已忽略" && !window.AbortButton.IsEnabled, "stale display");
        Render(window, evidence, "finished");
        Click(window.StartButton);
        WaitFor(() => window.Current.XboxAHeld);
        Click(window.AbortButton);
        Check(!window.Current.XboxAHeld && window.Current.Stage == ExampleStage.Aborted &&
              window.LastResult.Text == last && window.StartButton.IsEnabled, "abort display");
        Click(window.StartButton);
        WaitFor(() => window.Current.XboxAHeld);
        var interrupted = window.Current;
        Click(window.CloseButton);
        Check(!interrupted.XboxAHeld && window.LastResult.Text == "暂无" && !window.IsVisible, "close while held");
        var reopened = Open();
        var sinceReopen = Stopwatch.StartNew();
        WaitFor(() => sinceReopen.ElapsedMilliseconds >= 2200);
        Check(!reopened.Current.Running && !reopened.Current.XboxAHeld && reopened.LastResult.Text == "暂无", "old tick after reopen");
        Click(reopened.CloseButton);
        Check(Application.Current.Windows.Count == 0, "window remained open");
    }

    private static void WaitFor(Func<bool> ready)
    {
        var elapsed = Stopwatch.StartNew();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        timer.Tick += (_, _) =>
        {
            if (ready() || elapsed.Elapsed >= TimeSpan.FromSeconds(12)) frame.Continue = false;
        };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Check(ready(), "WPF state did not arrive");
    }

    private static void Render(MainWindow window, string evidence, string state)
    {
        var view = (FrameworkElement)window.Content;
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(evidence, $"face-{state}.png"));
        encoder.Save(file);
    }
}
