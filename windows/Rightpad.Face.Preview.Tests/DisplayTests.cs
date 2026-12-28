using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Core;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Preview.Tests;

internal static partial class Program
{
    // Real WPF rendering on a detached STA visual. No visible window or desktop capture.
    private static byte[] Paint(PreviewSurface view, int width=640, int height=360)
    {
        view.Refresh();
        view.Measure(new Size(width,height));
        view.Arrange(new Rect(0,0,width,height));
        view.UpdateLayout();
        var image = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        image.Render(view);
        var bytes = new byte[width*height*4];
        image.CopyPixels(bytes,width*4,0);
        return bytes;
    }

    private static byte[] WaitPaint(PreviewSurface view)
    {
        byte[] last = [];
        Until(() =>
        {
            last = Paint(view);
            return view.Painted != null;
        });
        return last;
    }

    private static void DisplayTests()
    {
        Test("off at startup, independent observation, first fresh picture", () =>
        {
            var r = new WorkerManager().StartPreview(folder,VectorCase.Hold,PreviewCase.Normal,Plan,
                Profile,Limits,Ms(600),new(Enabled:false));
            try
            {
                Until(() => r.Simulation?.Held == true);
                var n = r.State.Captures;
                Check(r.Preview is { Requests:0, Received:0 } && r.SetPreview(1,new()), "unsolicited output");
                Check(Read(r).Frame.Number > n && r.Simulation?.Changes == 1, "pre-enable capture");
            }
            finally { Finish(r); }
        });

        Test("sustained offscreen WPF pulls, paced and current", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Check(view.Configure(new(Fps:15)), "configure");
            WaitPaint(view);
            var surface = new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
            using var stop = new CancellationTokenSource();
            var limit = new System.Windows.Threading.DispatcherTimer { Interval = Ms(4000) };
            var loop = new System.Windows.Threading.DispatcherFrame();
            var before = r.Preview!.Value;
            long start = Stopwatch.GetTimestamp(), last = view.Painted!.Frame.Number, count = 0;
            bool backwards = false;
            var pump = view.Follow(stop.Token,() =>
            {
                view.UpdateLayout();
                surface.Render(view);
                if (view.Painted is { } stamp)
                {
                    if (stamp.Frame.Number < last) backwards = true;
                    if (stamp.Frame.Number > last) count++;
                    last = stamp.Frame.Number;
                }
                if (Stopwatch.GetElapsedTime(start) >= Ms(2200)) loop.Continue = false;
            });
            limit.Tick += (_,_) => loop.Continue = false;
            limit.Start();
            try { System.Windows.Threading.Dispatcher.PushFrame(loop); }
            finally { limit.Stop(); stop.Cancel(); }
            pump.WaitAsync(Ms(500)).GetAwaiter().GetResult();
            double seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
            var after = r.Preview!.Value;
            Console.WriteLine($"  WPF seconds={seconds:F3} received={after.Received-before.Received} painted={count} fps={count/seconds:F2}");
            Check(!backwards && count >= 20 && after.Received-before.Received-count <= 4 && count <= 15*seconds+1 && count == after.Presented-before.Presented &&
                r.Simulation is { Held:true, Changes:1 }, "render sequence or pace");
        }));

        Test("WPF original pixels, mirror, ROI and letterbox", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Until(() => r.Simulation?.Held == true);
            foreach (bool mirror in new[] { false,true })
            {
                Check(view.Configure(new(Mirror:mirror)), "configure");
                var b = WaitPaint(view);
                var rect = view.ImageBounds;
                Check(rect == new Rect(80,0,480,360) && view.Original(new Point(79,80)) == null,
                    "letterbox selectable");
                Check(view.Original(new Point(200,90)) == new Point(mirror ? .75 : .25,.25), "mirror twice");
                int blue = 0, amber = 0;
                for (int x = 170; x < 270; x++)
                {
                    int p = (640*110+x)*4;
                    if (b[p] > b[p+2]) blue++;
                    if (b[p] < b[p+2]) amber++;
                }
                Check((mirror ? amber : blue) >= 65 && b[(640*110+40)*4] == 0, "wrong pixel orientation");
                int edge = (640*110+(mirror ? 152 : 128))*4;
                Check(b[edge+2] > 240 && b[edge] < 10 && b[edge+1] >= 155, "region edge not transformed");
                Check(r.Simulation is { Held:true, Changes:1 }, "display edited actions");
            }
            Paint(view,360,540);
            Check(view.ImageBounds == new Rect(0,135,360,270) && view.Original(new(100,134)) == null,
                "portrait fitting");
            Check(view.Configure(new(Enabled:false)), "disable");
            var blank = Paint(view);
            Check(view.Painted == null && blank[4*(640*110+175)+2] == 0, "retained content");
            Check(view.Configure(new()) && WaitPaint(view).Length > 0, "resume");
        }));

        foreach (int rate in new[] {30,5})
        Test(rate == 30 ? "matching marker, no raw confirmation or stale click after hiding" :
            "continuous 5 FPS with low-latency result and deliberate slow click", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Until(() => r.Simulation?.Candidate != null);
            var s = r.Simulation!.Value;
            Check(!r.Confirm(s.Version,s.Candidate!), "confirmation bypassed displayed frame");
            Until(() => { Paint(view); return view.Painted?.CanConfirm == true; });
            var old = view.Painted!;
            Check(old.Anchor?.X == .75 && view.BeginConfirmation(), "anchor or click");
            Check(view.Configure(new(Visible:false)) && !r.ConfirmPreview(old), "stale pointer");
            Check(view.Configure(new(Mirror:true,Fps:rate)), "reopen");
            WaitPaint(view);
            Check(!view.EndConfirmation() && !r.ConfirmPreview(old) && view.BeginConfirmation(),"old view");
            // A deliberate slow click is allowed when newer paintings still show this candidate.
            long start = Stopwatch.GetTimestamp();
            if (rate == 30)
                for (int i=0; i<4; i++) { Thread.Sleep(110); Paint(view); }
            else
                for (int i=0; i<3; i++)
                {
                    // Paint on arrival, as the live subscription does. At 5 FPS
                    // an extra polling delay can consume the entire freshness budget.
                    Until(() => r.Preview is { Pending:true });
                    Check(view.Painted != null, "display expired before replacement");
                    Paint(view);
                }
            var elapsed = Stopwatch.GetElapsedTime(start);
            Console.WriteLine($"  continuous click fps={rate} duration={elapsed.TotalMilliseconds:F1}ms");
            Check(elapsed >= Ms(430), "short click");
            Check(view.EndConfirmation() && !view.EndConfirmation(), "slow click");
            long n = r.State.Results;
            Until(() => r.State.Results >= n+5);
            Check(r.Simulation is { Held:false, Changes:2, Confirmed:true }, "replayed a held gesture");
        },scenario:rate == 5 ? VectorCase.QuickJump : VectorCase.Jump));

        Test("5 FPS original 110ms polling distinguishes expiry from a slow click", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Until(() => { Paint(view); return view.Painted?.CanConfirm == true; });
            Check(view.Configure(new(Visible:false)) && view.Configure(new(Mirror:true,Fps:5)), "reopen");
            WaitPaint(view);
            Check(view.BeginConfirmation(), "press");
            var candidate = r.Simulation!.Value.Candidate;
            bool expired = false;
            for (int i=0; i<4; i++)
            {
                Thread.Sleep(110);
                // Observe validity BEFORE replacing the old painting. A check
                // of only the final painting misses interruptions in between.
                expired |= view.Painted == null;
                Paint(view);
                expired |= view.Painted == null;
            }
            Check(candidate != null && candidate == r.Simulation?.Candidate, "interrupted track");
            bool confirmed = view.EndConfirmation();
            Console.WriteLine($"  original 5 FPS poll expired={expired} confirmed={confirmed}");
            Check(confirmed == !expired, "click did not follow actual display validity");
            if (expired)
            {
                WaitPaint(view);
                Check(view.BeginConfirmation() && view.EndConfirmation(), "fresh click");
            }
        },scenario:VectorCase.Jump));

        Test("minimize, blank presentation and reacquisition while paused", () =>
        {
            Check(!PreviewSurface.CanDisplay(true,true,WindowState.Minimized) &&
                !PreviewSurface.CanDisplay(false,true,WindowState.Normal) &&
                !PreviewSurface.CanDisplay(true,false,WindowState.Normal) &&
                PreviewSurface.CanDisplay(true,true,WindowState.Maximized), "visibility");
            var r = new WorkerManager().StartPreview(folder,VectorCase.Hold,PreviewCase.Normal,Plan,
                Profile,Limits,Ms(600),new(Enabled:false),requireReconfirmation:true);
            try
            {
                using var view = new PreviewSurface(r);
                Until(() => r.Simulation?.Candidate != null);
                var s = r.Simulation!.Value;
                Check(s.Paused && s.NeedsConfirmation && !r.Confirm(s.Version,s.Candidate!) &&
                    !r.SetPaused(s.Version,false) && view.Configure(new()), "confirmation bypass");
                WaitPaint(view);
                Check(view.BeginConfirmation(), "first press");
                r.ClearPresentation();
                WaitPaint(view);
                Check(!view.EndConfirmation() && view.BeginConfirmation(), "blank crossed");
                Check(view.Configure(new(Visible:false)) && view.Configure(new()), "hide and reopen");
                WaitPaint(view);
                Check(!view.EndConfirmation() && view.BeginConfirmation() && view.EndConfirmation() &&
                    r.Simulation is { Paused:true, Confirmed:true, Held:false, Changes:0 }, "lost pause");
            }
            finally { Finish(r); }
        });

        Test("candidate changes while button down, cannot transfer", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Until(() => r.Simulation?.Candidate != null);
            WaitPaint(view);
            Check(view.Painted?.Anchor?.X == .75 && view.BeginConfirmation(), "first candidate");
            var original = r.Simulation!.Value.Candidate;
            Until(() => { Paint(view); return view.Painted is { CanConfirm:true, Anchor.X:.5 }; });
            Check(r.Simulation?.Candidate != original && !view.EndConfirmation() &&
                r.Simulation is { Held:false, Confirmed:false }, "transferred");
            Check(view.BeginConfirmation() && view.EndConfirmation(), "new click");
        },scenario:VectorCase.Return));

        Test("stale painted frame expires during a UI stall", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Until(() => r.Simulation?.Candidate != null);
            WaitPaint(view);
            Check(view.BeginConfirmation(), "start");
            Thread.Sleep(450);
            Check(!view.EndConfirmation() && view.Painted == null && r.Simulation?.Confirmed == false,
                "expired display still confirmed");
            WaitPaint(view);
            Check(view.BeginConfirmation() && view.EndConfirmation(), "new display failed");
        },scenario:VectorCase.Jump));

        foreach (int rate in new[] {5,30})
        Test($"repaint after display expiry cannot revive pointer-down at {rate} fps", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            Check(view.Configure(new(Fps:rate)), "rate");
            Until(() => { Paint(view); return view.Painted?.CanConfirm == true; });
            var first = view.Painted!;
            Check(view.BeginConfirmation(), "press");
            Thread.Sleep(450);
            Until(() => r.Preview is { Pending:true });
            WaitPaint(view);
            Check(view.Painted!.Frame.Number > first.Frame.Number &&
                view.Painted.Candidate == first.Candidate, "candidate was interrupted");
            Check(!view.EndConfirmation() && r.Simulation?.Confirmed == false, "revived click");
            Check(view.BeginConfirmation() && view.EndConfirmation(), "new click failed");
        },scenario:VectorCase.Jump));

        Test("old view rejected after decision changes and worker restart", () =>
        {
            var owner = new WorkerManager();
            var r = Start(owner:owner);
            PreviewStamp old;
            try
            {
                Until(() => r.Simulation?.Held == true);
                old = Read(r);
                Check(r.ReleaseAll(r.Simulation!.Value.Version) && !r.Showing(old) &&
                    !r.Present(old), "decision boundary");
                var fresh = Read(r);
                Check(fresh.Frame.Version != old.Frame.Version, "old generation");
                old = fresh;
            }
            finally { Finish(r); }
            r = Start(owner:owner);
            try
            {
                Read(r);
                Check(!r.Showing(old) && !r.Present(old) && !r.PressPreview(old), "other run");
            }
            finally { Finish(r); }
        });

        Test("frozen dispatcher cannot extend tap or block management", () => Using(r =>
        {
            using var view = new PreviewSurface(r);
            WaitPaint(view);
            // Block the STA while the worker generates the press and the timer releases it.
            long n = r.State.Results;
            Thread.Sleep(750);
            Check(r.Simulation is { Held:false, Changes:2 } && r.State.Results > n+8 &&
                r.Preview?.Replaced > 4 && view.Painted == null, "UI stopped stream");
            var up = r.ReadChange(2)!.Value;
            double late = (up.ProcessedAt-up.At).TotalMilliseconds;
            Console.WriteLine($"  UI blocked 750ms, tap late={late:F3}ms, results={r.State.Results-n}, replaced={r.Preview?.Replaced}");
            Check(up.At-r.ReadChange(1)!.Value.At == Ms(25) && late is >= 0 and < 100, "late tap");
            WaitPaint(view);
        },plan:Plan with { Brows=Plan.Brows with { Mode=TriggerMode.Tap } }));

        Test("stalled preview does not delay stop or slow child cleanup", () =>
        {
            var r = Start(PreviewCase.Stalled,VectorCase.SlowClose);
            try
            {
                Until(() => r.Simulation?.Held == true);
                var watch = Stopwatch.StartNew();
                r.Stop();
                double ms = watch.Elapsed.TotalMilliseconds;
                Console.WriteLine($"  local stop={ms:F3}ms");
                Check(ms < 100 && r.ReadChange(2)?.Reason == StopReason.Closed &&
                    !r.Completion.IsCompleted, "stop blocked");
            }
            finally { Check(Finish(r).Forced, "slow child survived"); }
        });

        Test("fresh preview cannot hide inference failure", () =>
        {
            var r = Start(scenario:VectorCase.Stall);
            try
            {
                Until(() => r.Simulation?.Held == true);
                Thread.Sleep(400);
                var before = Read(r);
                var count = r.State.Results;
                Thread.Sleep(220);
                var next = Read(r);
                Check(r.State.Results == count && next.Frame.Number > before.Frame.Number &&
                    next.Anchor == null, "preview forged progress or stale marker");
                Until(() => !r.State.Active);
                Check(r.State.Fault == ExampleFault.InferenceTimeout && !r.Showing(next) &&
                    r.ReadChange(2)?.Reason == StopReason.Fault, "not revoked");
            }
            finally { Finish(r); }
        });
    }
}
