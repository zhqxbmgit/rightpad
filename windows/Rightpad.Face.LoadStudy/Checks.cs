using System.Text.Json;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.Natural;

namespace Rightpad.Face.LoadStudy;

internal static class Fixtures
{
    internal static readonly Target Target = new(71,19,100,1);
    internal static readonly Safety Active = new(Target,View:GameView.Playing);
}

internal static partial class Checks
{
    internal static void Require(bool ok,string detail)
    {
        if (!ok) throw new InvalidDataException(detail);
    }

    internal static void All()
    {
        UhdSlots.Check();
        Provider();
        SafetyChecks();
        Slots();
        GameChecks();
        Endurance();
        AbortChecks();
        ScreenChecks();
        Console.WriteLine("PASS no live sources, no interactive window");
    }

    private static void Provider()
    {
        using var model = Host.Model(Path.Combine(Host.Output,"drawing-kernels"));
        Require(CpuModel.Version == "1.32.0","Unexpected CPU runtime");
        using var patterns = new Patterns();
        var classes = new HashSet<Evidence>();
        for (int i=0; i<8; i++)
        foreach (var pose in new Lids[] { Lids.Open, new(0,.75), new(.75,0), Lids.Blink })
        {
            var pixels = patterns.Pair(Scene.Make(i),pose);
            try { classes.Add(model.Predict(pixels).Decide()); }
            finally { Array.Clear(pixels); }
            Require(model.Cleared,"Residual eye pair");
        }
        Require(classes.IsSupersetOf(new[]{Evidence.Rest,Evidence.Left,Evidence.Right}),"Missing synthetic classes");
        string file = model.FinishProfile();
        Require(Path.GetDirectoryName(file)==Host.Output,"Profile path");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        var kernels = doc.RootElement.EnumerateArray().Where(x=>x.GetProperty("cat").GetString()=="Node" &&
            x.GetProperty("name").GetString()!.EndsWith("_kernel_time",StringComparison.Ordinal)).ToArray();
        Require(kernels.Length > 0 && kernels.All(x=>
            x.GetProperty("args").GetProperty("provider").GetString()=="CPUExecutionProvider"),"Kernel device");
        Console.WriteLine($"PASS ORT {CpuModel.Version}, {kernels.Length} CPU kernels over 32 drawing pairs");
    }

    private static void Slots()
    {
        using var bridge = new FrameBridge();
        var pixels = new byte[EyeCrop.Bytes];
        void Push(long source) => Bench.Publish(bridge,pixels,System.Diagnostics.Stopwatch.GetTimestamp(),source);
        Push(10);
        Require(bridge.Slots.Take(out var raster,out long stamp),"Missing lease");
        Ticket key = bridge.Held(raster.Span,stamp,out bool fresh);
        Require(fresh && key.Source==10,"Bad source");
        pixels[0]=1;
        Push(10);
        pixels[0]=2;
        Push(12);
        Require(raster.Span[0]==0 && bridge.Slots.HeldNumber(stamp,raster.Span)==key.Capture,"Overwritten lease");
        bridge.Slots.Release(stamp);
        Require(bridge.Slots.Take(out raster,out stamp) && raster.Span[0]==2,"Latest only");
        key=bridge.Held(raster.Span,stamp,out fresh);
        Require(!fresh && key.Capture==3,"Skipped duplicate must break freshness");
        bridge.Slots.Release(stamp);
        Array.Clear(pixels);
        Console.WriteLine("PASS latest only, held pixels protected, skipped repeat invalidated");
    }

    private static void SafetyChecks()
    {
        long now=1;
        Round New() => new(Fixtures.Target,1,Mode.On,10,10_000_000,()=>now);
        Round Started()
        {
            var r=New();
            r.Observe(Fixtures.Active);
            r.Ready();
            now+=10;
            r.Watch();
            Require(r.Phase==Phase.Measuring,"Ready");
            return r;
        }
        var ok=Fixtures.Active;
        foreach (var (state,end) in new (Safety,End)[] {
            (ok with { Connected=false },End.Control), (ok with { Responsive=false },End.Control),
            (ok with { Healthy=false },End.Device), (ok with { Minimized=true },End.Hidden),
            (ok with { Reachable=false },End.Hidden), (ok with { Foreground=null },End.Target),
            (new(Fixtures.Target with { Created=101 }),End.Target),
            (new(Fixtures.Target with { Session=2 }),End.Target),
            (new(Fixtures.Target with { Pid=42 }),End.Target),
            (new(Fixtures.Target with { Window=99 }),End.Target) })
        {
            var r=Started();
            r.Observe(state);
            r.Observe(ok);
            Require(r.Ending && !r.Usable && r.Reason==end,"Unsafe continuation");
            r.Released(true);
            Require(!r.Usable,"Failed round included");
        }
        var wrong=New();
        wrong.Observe(new(Fixtures.Target with { Pid=42 }));
        Require(wrong.Reason==End.Target,"Wrong target");
        var waiting=New();
        Require(waiting.EntrySecondsLeft==180,"Initial handoff allowance");
        for (int i=0;i<1800;i++) { now+=100_000; waiting.Observe(new Safety(null)); }
        Require(waiting.Reason==End.EntryTimeout && waiting.Window==null,"Handoff timeout");
        var starting=New();
        for (int i=0;i<=250;i++) { starting.Observe(ok); now+=100_000; }
        Require(starting.Reason==End.Timeout,"Startup timeout");
        var missed=Started();
        now+=Round.Heartbeat;
        missed.Observe(ok);
        Require(missed.Reason==End.Heartbeat,"Late UI revival");
        var source=Started();
        for (int i=0;i<25;i++) { now+=100_000; source.Observe(ok); }
        Require(source.Reason==End.Device,"Source timeout");
        var backward=Started();
        now--;
        backward.Watch();
        Require(backward.Reason==End.Clock,"Clock rollback");
        var live=Started();
        for (int i=1;i<=4;i++)
        {
            now+=17_000;
            live.FinishFrame(new(1,i,now,i,0),i<=2 ? Evidence.Rest : Evidence.Left);
        }
        Require(live.State.Side==Intent.Left,"Internal signal");
        now+=100_000;
        live.Watch();
        Require(live.State.Missing && live.State.Side==Intent.None,"Stale state");
        live.Stop();
        Require(!live.FinishFrame(new(1,5,now,5,0),Evidence.Right).Count && live.State==default,"Late completion");
        live.Released(false);
        Require(live.Reason==End.Cleanup && !live.Usable,"Failed release");
        var stalled = new Round(Fixtures.Target,1,Mode.Off,0,5_000_000,()=>Time.Now);
        stalled.Observe(ok);
        stalled.Ready();
        var watch = Task.Factory.StartNew(() =>
        {
            while (!stalled.Ending) { Thread.Sleep(15); stalled.Watch(); }
        },TaskCreationOptions.LongRunning);
        Require(watch.Wait(2500) && stalled.Reason==End.Heartbeat,"Independent watchdog");
        Console.WriteLine("PASS focus, new process, stop reachability, disconnect, timeouts, expiry, late result and watchdog");
    }
}
