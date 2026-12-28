using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Rightpad.Face.Binocular;

internal sealed partial class DemoWindow
{
    // The real DispatcherTimer, independent loss guard and CPU model run
    // against wall duration. The Window is never shown or activated.
    internal static void VerifyTimed(string candidate, string evidence)
    {
        static long Microseconds() => Stopwatch.GetElapsedTime(0).Ticks / 10;
        static void Press(Button control) => control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var view = new DemoWindow(candidate, Microseconds, pumped: true);
        var loop = new DispatcherFrame();
        bool right = false, left = false, loss = false;
        double averageMs = 0, maxMs = 0;
        int ticks = 0;
        long previous = 0;

        double Play(Page running, Page expected)
        {
            long start = Microseconds();
            loop = new DispatcherFrame();
            var observer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            observer.Tick += (_, _) =>
            {
                if (view.page != running || Microseconds() - start > 15_000_000 ||
                    view.IsActive || view.IsVisible) loop.Continue = false;
            };
            observer.Start();
            Dispatcher.PushFrame(loop);
            observer.Stop();
            if (view.page != expected || view.IsVisible || view.IsActive)
                throw new InvalidOperationException($"Timed playback ended {view.page} {view.Headline.Text}");
            return (Microseconds() - start) / 1000d;
        }

        try
        {
            view.timer.Tick += (_, _) =>
            {
                if (view.page != Page.Lights) return;
                long now = Microseconds();
                if (previous != 0)
                {
                    double ms = (now - previous) / 1000d;
                    maxMs = Math.Max(ms, maxMs);
                    averageMs += ms;
                    ticks++;
                }
                previous = now;
                right |= view.RightTile.Lit;
                left |= view.LeftTile.Lit;
                loss |= view.Note.Text != StopNote && view.LeftTile.Clear && view.RightTile.Clear;
            };
            Press(view.MainButton);
            var lit = view.lights!;
            double lightsMs = Play(Page.Lights, Page.Finished);
            if (!left || !right || !loss || !lit.Released || !lit.Completed || ticks < 1)
                throw new InvalidOperationException("Timed light playback");
            Press(view.MainButton);
            Press(view.SecondButton);
            var clips = view.segment!;
            if (clips.Count != 0) throw new InvalidOperationException("Timed preview sampling");
            Press(view.MainButton);
            double marksMs = Play(Page.Marking, Page.Review);
            int retained = clips.Count;
            Press(view.MainButton);
            if (view.page != Page.Marked || !view.Hint.Text.Contains("纳入 3 段") || !clips.Released)
                throw new InvalidOperationException($"Timed marks: {view.Hint.Text}");

            // No dispatcher Tick at all: only the independent timer may end this run.
            using var silent = new LightDemo(candidate, Microseconds, false);
            _ = silent.Tick();
            var start = Microseconds();
            if (!SpinWait.SpinUntil(() => silent.Cancelled, 2000) || silent.Completed ||
                silent.State != default || silent.Tick() != null)
                throw new InvalidOperationException("Stall guard");
            double revokedMs = (Microseconds() - start) / 1000d;
            silent.Dispose();
            if (!silent.Released) throw new InvalidOperationException("Silent release");
            Files.WriteJson(Path.Combine(evidence, "timed.json"), new
            {
                Environment.ProcessId, Offscreen = true, TimerIntervals = ticks, MeanTickMs = averageMs / ticks,
                MaxTickMs = maxMs, LightsMs = lightsMs, MarksMs = marksMs, Left = left, Right = right,
                Loss = loss, BeforeConfirmation = retained, AfterConfirmation = clips.Count, GuardMs = revokedMs,
                Released = lit.Released && clips.Released && silent.Released
            });
            Console.WriteLine($"PASS timed offscreen playback {lightsMs:F1} ms, 3 segments {marksMs:F1} ms, guard {revokedMs:F1} ms");
        }
        finally { view.Close(); app.Shutdown(); }
    }
}
