using System.Diagnostics;
using System.IO;
using Rightpad.Face.Core;
using Rightpad.Face.Manager;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Preview.Tests;

internal static partial class Program
{
    private static readonly SignalProfile Profile = new(new(1,1,1,640,480,50,new(.1,.1,.85,.85)));
    private static TimeSpan Ms(int n) => TimeSpan.FromMilliseconds(n);
    private static readonly ExampleLimits Limits = new(Ms(1500),Ms(2500),Ms(550),Ms(750),Ms(950));
    private static FacePlan Plan => FacePlan.Demo with { Brows = new(true,new(BindingKind.Xbox,"A")) };
    private static string folder = "", evidence = "";
    private static int total, passed;

    private static void Check(bool condition, string why)
    {
        if (!condition) throw new InvalidOperationException(why);
    }

    private static void Test(string name, Action run)
    {
        total++;
        try { run(); passed++; Console.WriteLine($"PASS {name}"); }
        catch (Exception error) { Console.WriteLine($"FAIL {name} {error}"); }
    }

    private static void Until(Func<bool> condition, int limit = 4000)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > limit) throw new TimeoutException("Condition not reached");
            Thread.Sleep(4);
        }
    }

    private static WorkerRun Start(PreviewCase mode = PreviewCase.Normal, VectorCase scenario = VectorCase.Hold,
        FacePlan? plan = null, WorkerManager? owner = null) =>
        (owner ?? new WorkerManager()).StartPreview(folder,scenario,mode,plan ?? Plan,Profile,Limits,Ms(600));

    private static WorkerExit Finish(WorkerRun run)
    {
        run.Stop();
        Check(!run.State.Active && run.Simulation?.Held == false && run.Preview?.Pending == false,
            "stop did not revoke");
        return run.Completion.WaitAsync(Ms(5000)).GetAwaiter().GetResult();
    }

    private static void Using(Action<WorkerRun> body, PreviewCase mode = PreviewCase.Normal,
        VectorCase scenario = VectorCase.Hold, FacePlan? plan = null)
    {
        var r = Start(mode,scenario,plan);
        WorkerExit end;
        try { body(r); }
        finally { end = Finish(r); }
        Check(end is { Code:0, Forced:false, Acknowledged:true, Fault:ExampleFault.None }, $"exit {end}");
        using var reclaimed = LocalWorker.Server(r.PictureName);
    }

    private static PreviewStamp Read(WorkerRun run)
    {
        var pixels = new byte[PreviewStamp.Bytes];
        PreviewStamp? got = null;
        Until(() => (got = run.CopyPreview(pixels)) != null || !run.State.Active ||
            run.Preview?.Fault != PreviewFault.None);
        Check(got != null, $"no pixels {run.Preview} {run.State}");
        Check(BitConverter.ToInt64(pixels) == got!.Frame.Number && run.Present(got), "torn frame");
        return got;
    }

    private static void Transport()
    {
        Test("same capture watermark, split response, newest only", () => Using(r =>
        {
            var first = Read(r);
            Until(() => r.Preview?.Replaced >= 5);
            var next = Read(r);
            Check(next.Frame.Number > first.Frame.Number+4 && r.Preview is { Presented:2 }
                && !r.Present(first) && !r.Showing(first), "queued obsolete pictures");
            Check(r.Preview?.Options == new PreviewOptions() && !r.SetPreview(1,new(Fps:120)), "rate domain");
        },PreviewCase.Split));
        if (passed == 0) return;
        Test("hidden, disabled, restore without releasing or clearing", () => Using(r =>
        {
            Until(() => r.Simulation?.Held == true);
            var before = r.Simulation!.Value;
            var frame = Read(r);
            foreach (var off in new[] { new PreviewOptions(Visible:false), new PreviewOptions(Enabled:false) })
            {
                var rev = r.Preview!.Value.Revision;
                Check(r.SetPreview(rev,off) && !r.SetPreview(rev,new()) && !r.Showing(frame), "obsolete view");
                long n = r.Preview!.Value.Requests, old = r.State.Results;
                Thread.Sleep(350);
                Check(r.Preview is { Pending:false } state && state.Requests == n && r.State.Results >= old+3 &&
                    r.Simulation is { Held:true, Changes:1 } sim && sim.Version == before.Version, "paused source");
                Check(r.SetPreview(rev+1,new()), "open");
                var fresh = Read(r);
                Check(fresh.View > frame.View && fresh.Frame.Number > frame.Frame.Number,"retained old image");
                frame = fresh;
            }
        }));
        Test("late pixels during hide and reopen cannot leak into new view", () => Using(r =>
        {
            Until(() => r.Preview?.Requests == 1);
            Check(r.SetPreview(1,new(Visible:false)) && r.SetPreview(2,new(Mirror:true)), "toggle");
            var fresh = Read(r);
            Check(fresh.View == 3 && fresh.Mirror && r.Preview?.Discarded >= 1, "old picture reused");
        },PreviewCase.Delayed));
        Test("slow picture traffic does not slow down inference", () => Using(r =>
        {
            Until(() => r.Preview?.Received >= 6);
            Console.WriteLine($"  slow preview {r.Preview} {r.State}");
            Check(r.State.Results > r.Preview!.Value.Received && r.Simulation?.Held == true, "backpressure");
        },PreviewCase.Slow));
        foreach (int rate in new[] {5,10,15,30,60})
            Test($"cap {rate} fps", () => Using(r =>
            {
                Check(r.SetPreview(1,new(Fps:rate)), "rate");
                Read(r);
                var start = r.Preview!.Value;
                long captures = r.State.Captures, results = r.State.Results, first = Stopwatch.GetTimestamp();
                Thread.Sleep(1100);
                var end = r.Preview!.Value;
                double seconds = Stopwatch.GetElapsedTime(first).TotalSeconds;
                long n = end.Requests-start.Requests;
                Console.WriteLine($"  cap={rate}, seconds={seconds:F3}, requests={n}, received={end.Received-start.Received}, captures={r.State.Captures-captures}, results={r.State.Results-results}");
                Check(n <= Math.Ceiling(seconds*rate)+1 && n >= Math.Min(3,rate) &&
                    r.State.Results >= results+8 && r.State.Heartbeats > 5, "pacing");
            }));
        foreach (var mode in Enum.GetValues<PreviewCase>().Where(x => x >= PreviewCase.Broken))
            Test($"local preview failure {mode}", () => Using(r =>
            {
                Until(() => r.Preview?.Fault != PreviewFault.None);
                var expected = mode switch
                {
                    PreviewCase.Broken => PreviewFault.Disconnected,
                    PreviewCase.Stalled or PreviewCase.Partial or PreviewCase.NoConnect => PreviewFault.Timeout,
                    _ => PreviewFault.Protocol
                };
                Check(r.Preview is { Pending:false, Received:0 } s && s.Fault == expected, $"wrong fault {r.Preview}");
                var count = r.State.Results;
                Until(() => r.State.Results >= count+6 && r.Simulation?.Held == true);
                Check(r.ReleaseAll(r.Simulation!.Value.Version) && r.Simulation?.Held == false, "blocked release");
            },mode));
    }

    [STAThread]
    private static int Main(string[] args)
    {
        folder = args[0];
        evidence = args[1];
        if (args.Length == 3 && args[2] == "--preview-child") return Nested();
        if (args.Length == 3 && args[2] == "--observation") return ObservationTests();
        Transport();
        if (passed > 0)
        {
            DisplayTests();
            Test("manager death with live preview", Orphan);
        }
        Console.WriteLine($"{passed}/{total} passed");
        return passed == total ? 0 : 1;
    }
}
