#if !TCN_FIXTURE || !ARCHIVE_CHECK
#error Offline only.
#endif
using System.Diagnostics;
using System.Windows;
using Button = System.Windows.Controls.Button;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.EyeActions;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Portable;
using static Rightpad.Face.PersonalFit.Checks;

namespace Rightpad.Face.PersonalFit
{
    internal static class Live
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args is not ["--verify"] || !Console.IsOutputRedirected ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1") return 64;
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            try
            {
                LocalStore Store(string key) => LocalStore.Generated(Path.Combine(Root, "scratch", "copies", key));
                bool blocked = false;
                try { new Panel(Store("only")).ShutDown(); }
                catch (InvalidDataException) { blocked = true; }
                Expect(blocked && Source == null, "Non-onset version must fail before capture");
                Console.WriteLine("PASS reject non-onset before opening");
                Panel.Verify(Store("onset"));
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }

    internal static class Checks
    {
        internal static readonly string Root = Directory.GetParent(
            Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.Parent!.FullName;
        internal static long Clock = 1_000_000;
        internal static volatile LiveSource? Source;
        internal static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
        internal static async Task Capture(LiveSource input, bool lamps, CancellationToken cancel)
        {
            Expect(Source == null && lamps, "One lighting stream");
            Source = input;
            try { await Task.Delay(Timeout.Infinite, cancel); }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
            finally { Source = null; }
        }
    }
}

namespace Rightpad.Face.EyeActions
{
    internal sealed partial class Panel
    {
        private void Shot(string name, int w = 1480, int h = 830)
        {
            var size = new Size(w,h);
            Fit(size);
            Measure(size);
            Arrange(new Rect(size));
            UpdateLayout();
            Expect(PresentationSource.FromVisual(this) == null, "Detached WPF only");
            foreach (var (key, btn) in buttons)
            {
                var rect = new Rect(btn.TranslatePoint(default,this), btn.RenderSize);
                Expect(rect.Left >= 0 && rect.Right <= w && rect.Top >= 0 && rect.Bottom <= h &&
                    rect.Width >= 72 && rect.Height >= 48, $"Button {key} {rect}");
                if (!btn.IsEnabled) continue;
                var hit = VisualTreeHelper.HitTest(this, new Point(rect.X + rect.Width/2, rect.Y + rect.Height/2));
                Expect(hit != null && (hit.VisualHit == btn || btn.IsAncestorOf(hit.VisualHit)), "Hit " + key);
            }
            var bitmap = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(this);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = new FileStream(Path.Combine(Root,"evidence",name + ".png"),FileMode.CreateNew);
            png.Save(file);
        }

        private void Click(string id)
        {
            var b = buttons[id];
            Expect(b.IsEnabled, "Disabled " + id);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private void WaitFor(Func<bool> ready)
        {
            var sw = Stopwatch.StartNew();
            while (!ready() && sw.ElapsedMilliseconds < 5000) { Thread.Sleep(4); Step(); }
            Expect(ready(), "Timeout " + state);
        }

        private readonly float[] pair = new float[EyeCrop.Pair];
        private int sequence;
        private void Send(char pose)
        {
            Clock += 25_000;
            int i = ++sequence;
            var key = new Ticket(1,i,Clock,i,i%3);
            double x = (i % 6) * .125;
            var loc = new Location(key, EyeCrop.Angle, false, true, pose != '?',
                new(new(1050+x,539.25),new(1120+x,541.5)), new(new(880+x,541),new(950+x,540.25)));
            for (int j = 0; j < pair.Length; j++) pair[j] = ((i+j)%19-9)*.125f;
            pair[0] = pose == 'L' ? 1 : -1;
            pair[EyeCrop.Size] = pose == 'R' ? 1 : -1;
            Source!.Receive(key, loc, pair);
            Array.Clear(pair);
            Step();
        }
        private void Repeat(char pose, int count)
        {
            for (int i = 0; i < count; i++) Send(pose);
        }

        private void Open()
        {
            Expect(state == Stage.Idle && Source == null, "Idle before consent");
            Click("power");
            WaitFor(() => Source?.Attached == true);
            Repeat('N', 24);
            Expect(session.Read() is { Target: 1, Phase: Phase.Running, Any: false }, "Stable target");
        }

        private void Finish()
        {
            Click("stop");
            WaitFor(() => state == Stage.Done);
            Expect(Shared == null && Source == null && run.Clean && !session.Read().Any, "Release before return");
        }

        private void DefaultCases()
        {
            Expect(session.Read().Plan == Plan.DefaultTaps, "Default settings");
            Shot("01-ready");
            Open();
            for (int i=0; i<80; i++)
            {
                Send(i is >= 12 and < 22 ? 'L' : i is >= 42 and < 53 ? 'R' : 'N');
                if (i is 19 or 49)
                {
                    var v = session.Read();
                    Expect(v.Light == (i == 19 ? Left : Right) && !v.Any && v.Last?.Cause == Cause.TapEnd &&
                        v.Changes == (i == 19 ? 2 : 4), "Light outlasts one tap " + i);
                    Shot(i == 19 ? "02-left" : "03-right");
                }
            }
            Finish();
            var counts = session.Summary();
            Expect(Reportable && counts.L is { Lights:1, Taps:1, Instant:1, Released:1 } &&
                counts.R is { Lights:1, Taps:1, Instant:1, Released:1 }, "Per-eye parity");
            Shot("04-summary");
            Shot("05-small", 780, 510);
            Click("share");
            Expect(Shared == counts.Report(elapsed), "Consent only");
            Console.WriteLine("PASS constructed CPU stream, paired taps, closure, explicit return");
        }

        private void Mixed()
        {
            Click("modeHold"); Click("side1"); Click("modeToggle");
            Open();
            Repeat('R',12); Repeat('N',12); Repeat('L',16);
            Expect(session.Read() is {LeftOwner.Mode:Hold,RightOwner.Mode:Toggle}, "Independent holders");
            Shot("06-held");
            Repeat('N',10); Repeat('R',10); Repeat('N',8);
            Expect(!session.Read().Any && session.Summary().R is { Locks:1, Unlocks:1, Instant:2 }, "Unlock is one action");
            Repeat('L',10);
            Send('?');
            Expect(!session.Read().Any && session.Read().NeedConfirmation, "Loss clears");
            Repeat('L',6);
            Shot("07-confirm");
            Click("confirm");
            Repeat('L',10);
            Expect(!session.Read().Any, "No stale closure after confirmation");
            Repeat('N',12); Repeat('L',12);
            Click("key0"); Click("next");
            Expect(session.Read().Any, "Paging while held");
            Click("release");
            Expect(!session.Read().Any && picker, "Release from picker");
            Click("back");
            Repeat('N',8); Repeat('L',12);
            Deactivate();
            Expect(session.Read().Phase == Phase.Paused && !session.Read().Any, "Focus");
            Click("power");
            Repeat('N',8); Click("confirm");
            Repeat('N',10); Repeat('L',10);
            Expect(session.Read().Any, "Hold before close");
            Finish();
            var s = session.Summary();
            // Rest, target loss, release-all, focus loss and stop each end one distinct hold.
            Expect(Reportable && s.L is {Holds:5, Released:5, Instant:5} &&
                s.R.Applied == 2 && s.R.Released == 1 && s.Lost == 1, "Counts after cleanup " + s.Report(elapsed));
            Click("exit");
            Expect(Shared == null, "No automatic return");
            Console.WriteLine("PASS hold, toggle including unlock, loss, rearm, paging, release, focus, stop while down, decline");
        }

        private static void CounterCases()
        {
            using var s = new Session(() => Clock);
            var plan = Plan.DefaultTaps.Set(Left, Plan.DefaultTaps.LeftEye with { DelayMs=100, TapMs=200 })
                .Set(Right, Plan.DefaultTaps.RightEye with { Enabled=false });
            Expect(s.Apply(s.Read().Version, plan) && s.Resume(s.Read().Version), "Settings");
            int n = 0;
            void Input(string seq)
            {
                foreach (char c in seq)
                {
                    Clock += 25_000;
                    var v = s.Read();
                    s.Pulse(v.Version);
                    s.Submit(new(v.Version, new(1,++n,Clock,n,n%3), 1, Sight.Visible,
                        c == 'N' ? Tcn.Phase.Rest : c == 'L' ? Tcn.Phase.Left : Tcn.Phase.Right));
                }
            }
            Input("NNNNNRRRNNLLLNNNNLLLLLNNLLLLLLLLL");
            s.Interrupt(Cause.ReleasedAll);
            var summary = s.Summary();
            Expect(summary.Complete && summary.L is { Lights:3, Delayed:1, Overlap:1, Interrupted:1, Taps:1 } &&
                summary.R is { Lights:1, Disabled:1 }, "Explicit skips and delay " + summary);
            Console.WriteLine("PASS delayed, disabled, overlapping and cancelled actions distinguished");
        }

        internal static void Verify(LocalStore store)
        {
            CounterCases();
            foreach (string scenario in new[] {"never","cancel","default","mixed","watch","timeout","control"})
            {
                var panel = new Panel(store);
                try
                {
                    switch (scenario)
                    {
                        case "never": break;
                        case "cancel":
                            panel.Click("power");
                            panel.WaitFor(() => Source != null);
                            panel.Finish();
                            Expect(!panel.Reportable, "No report during opening");
                            break;
                        case "default": panel.DefaultCases(); break;
                        case "mixed": panel.Mixed(); break;
                        default:
                            panel.Open();
                            panel.Repeat('L',20);
                            if (scenario == "control") panel.session.Interrupt(Cause.Control);
                            else if (scenario == "watch") Clock += Session.Heartbeat;
                            else
                            {
                                // The simulated UI and source keep their normal cadence to the fixed limit.
                                while (Clock < panel.run.First + TrialRun.Duration - 25_000) panel.Send('N');
                                panel.Send('N');
                            }
                            panel.run.Watch();
                            panel.WaitFor(() => panel.state == Stage.Done);
                            Expect(!panel.session.Read().Any && panel.Reportable == (scenario == "timeout") &&
                                panel.Shared == null, "Stop " + scenario);
                            break;
                    }
                }
                finally { panel.ShutDown(); }
                Expect(Source == null && panel.run.Clean, "Cleanup after " + scenario);
            }
            Console.WriteLine("PASS before start, cancel opening, full virtual 5 min, heartbeat and control loss, 7 detached renders");
        }
    }
}
