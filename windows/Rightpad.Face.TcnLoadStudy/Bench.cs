using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.Binocular;
using Rightpad.Face.Camera;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.EyeActions;

namespace Rightpad.Face.LoadStudy;

#if !TCN_GAME_FIXTURE
internal sealed record BenchResult(Mode Mode, int WarmSeconds, int Seconds, ResourcesReport Resources,
    Flow? Flow, string Source, string? Classifier, bool Released, ActionReport? Actions);
#endif

// A per-thread waitable timer, no spinning or changes to global timer resolution.
internal sealed class Pace : WaitHandle
{
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint security, nint name, uint flags, uint access);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period,
        nint callback, nint arg, bool resume);

    internal Pace()
    {
        SafeWaitHandle = CreateWaitableTimerExW(0,0,2,0x100002);
        if (SafeWaitHandle.IsInvalid) throw new Win32Exception();
    }
    internal void Until(long us)
    {
        long ticks = (Time.Now-us)*10;
        if (ticks >= 0) return;
        if (!SetWaitableTimer(SafeWaitHandle,ref ticks,0,0,0,false) || !WaitOne(500))
            throw new TimeoutException("Fixture timer");
    }
}

#if !TCN_GAME_FIXTURE
internal sealed class Bench(Mode mode, int seconds, byte[][] drawings, List<ProcessPoint>? trend=null)
{
    private const int Warm = Study.WarmSeconds;
    private readonly Round round = new(Fixtures.Target,1,mode,Warm*1_000_000,seconds*1_000_000L,()=>Time.Now);
    private readonly Safety active = Fixtures.Active;
    private Flow? flow;
    private ResourcesReport? resources;
    private OnsetStream? stream;
    private void Guard(Safety? sample)
    {
        if (Volatile.Read(ref stream) is { } worker) worker.Guard(sample);
        else if (sample is Safety observed) round.Observe(observed);
        else round.Watch();
    }

    internal async Task<BenchResult> Run()
    {
        round.Observe(active);
        Require(round.Phase == Phase.Starting,"No handoff");
        using var end = new CancellationTokenSource();
        using var pulse = new Timer(_ => Guard(active),null,50,50);
        var watch = Task.Factory.StartNew(() =>
        {
            while (!round.Ending)
            {
                Thread.Sleep(20);
                Guard(null);
            }
            end.Cancel();
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);

        bool clean = false;
        try
        {
            if (mode == Mode.Off) await Measure(null,null);
            else
            {
                Require(mode == Mode.On && drawings.Length == 4,"No locator-only alternative");
                try
                {
                    await Locator.Run(Host.Runtime,Host.Scratch,true,end.Token,async locator =>
                    {
                        Require(!LocalWorker.Peer.Exited,"Locator not alive");
                        using var path = new OnsetStream(round,Plan.DefaultTaps);
                        Volatile.Write(ref stream,path);
                        await Measure(locator,path);
                    });
                    Require(stream != null,"No stream: "+round.Reason);
                    Console.WriteLine(stream!.Status);
                    Require(stream.Clean,"Residual state");
                }
                finally { LocalWorker.Forget(); }
            }
            clean = true;
        }
        finally
        {
            if (!round.Ending) round.Fault();
            await watch;
            await pulse.DisposeAsync();
            round.Released(clean);
        }

        Require(round.Usable && resources != null,"Run ended: "+round.Reason);
        Require(resources!.Samples >= seconds && Math.Abs(resources.SpanSeconds-seconds)<.2,
            "Resource window");
        ActionReport? actions = null;
        if (mode == Mode.On)
        {
            Require(stream!.Totals.Complete && flow != null && flow.Fresh >= seconds && flow.LocatorIpc?.N >= flow.Fresh &&
                flow.Classifier?.N >= flow.Fresh && flow.MaxGapMs < Round.NoFrame/1000 &&
                flow.EarlyHz > 0 && flow.LateHz > 0, "Incomplete inference");
            actions = ActionReport.From(stream!);
            Require(actions.Matched && actions.MeasuredFrames == flow!.Fresh,"Action ledger");
        }
        else Require(stream == null && flow == null && drawings.Length == 0,"Off ran inference");
        return new(mode,Warm,seconds,resources,flow,mode == Mode.Off ? "none" : "drawn-uhd-60",
            mode == Mode.On ? "constructed-only onset CPU" : null,clean,actions);
    }

    private async Task Measure(Locator? locator, OnsetStream? cpu)
    {
        // The measured path uses the same rotate, IPC, alignment and held-slot checks as FrameBridge.
        using var bridge = locator == null ? null : new FrameBridge();
        using var ready = new AutoResetEvent(false);
        round.Ready();
        Slice slice = round.Window ?? throw new InvalidOperationException("No timing window");
        Require(slice.Mode==mode && slice.Duration==seconds*1_000_000L,"Unexpected session mode or duration");
        var child = locator == null ? null : LocalWorker.Peer.Handle;
        using var usage = new Resources(slice,child);
        using var self = trend == null ? null : Process.GetCurrentProcess();
        Task sampling = Start(() =>
        {
            using var pace = new Pace();
            long next = slice.From;
            while (true)
            {
                pace.Until(Math.Min(next,Time.Now+100_000));
                if (round.Ending && round.Reason != End.Complete) return;
                long now = Time.Now;
                if (now < next) continue;
                if (trend == null) usage.Take();
                else
                {
                    var point = new Sample(now,Resources.Read(self!.SafeHandle),Resources.Read(child!),null);
                    usage.Add(point);
                    if (now-slice.From >= trend.Count*30_000_000L)
                        trend.Add(ProcessPoint.From(slice.From,point));
                }
                if (now >= slice.Until) break;
                next = Math.Min(slice.Until,slice.From+((now-slice.From)/1_000_000+1)*1_000_000);
            }
            round.Watch();
        });
        Task producer = Task.CompletedTask;
        long published = 0;
        try
        {
            if (bridge == null || locator == null || cpu == null) await sampling;
            else
            {
                var metrics = new Metrics(slice);
                producer = Start(()=>published=Feed(bridge,ready,slice));
                await Consume(bridge,ready,locator,cpu,metrics,slice);
                await producer;
                if (round.Reason == End.Complete)
                    flow = metrics.Seal(seconds*60L,published,bridge.Slots.Published);
            }
        }
        catch { round.Fault(); throw; }
        finally
        {
            await Task.WhenAll(producer,sampling);
            Require(bridge == null || bridge.Empty,"Bridge not clear");
        }
        if (round.Reason == End.Complete) resources = usage.Summary();
    }

    private Task Start(Action run) => Task.Factory.StartNew(() =>
    {
        try { run(); }
        catch { round.Fault(); throw; }
    },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);

    internal static void Publish(FrameBridge bridge, byte[] image, long stamp, long source)
    {
        long number = bridge.Slots.Published+1;
        var packet = Readings.Pack(new(60,number,Time.Us(stamp)),
            new FrameInfo(new(3840,2160,60,1,"NV12"),source,default));
        bridge.Slots.PublishFixture(image,stamp,
            slot => bridge.Slots.Metadata(slot,number,stamp,source,packet,null));
    }

    // If a wake-up is late, skip missed ticks instead of rushing to catch up.
    private long Feed(FrameBridge bridge, AutoResetEvent ready, Slice slice)
    {
        using var pace = new Pace();
        long epoch = slice.From-Warm*1_000_000L, next = 0, published = 0, previous = -1;
        while (!round.Ending)
        {
            pace.Until(epoch+(next*1_000_000+59)/60);
            long stamp = Stopwatch.GetTimestamp();
            long now = Time.Us(stamp);
            if (now >= slice.Until || round.Ending) break;
            long tick = (now-epoch)*60/1_000_000;
            if (tick < next || now/1000 <= previous) { next++; continue; }
            next = tick+1;
            previous = now/1000;
            int pose = (tick%480) switch
            {
                >= 72 and < 150 => 2, >= 210 and < 224 => 3,
                >= 282 and < 360 => 1, >= 420 and < 434 => 3, _ => 0
            };
            Publish(bridge,drawings[pose],stamp,tick);
            if (now >= slice.From) published++;
            ready.Set();
        }
        return published;
    }

    private async Task Consume(FrameBridge bridge, AutoResetEvent ready, Locator locator,
        OnsetStream cpu, Metrics stats, Slice slice)
    {
        var reduced = new byte[FrameBridge.Reduced];
        var rotation = new VideoRotation(1920,1080);
        var pair = new float[EyeCrop.Pair];
        var guide = new SameFrame();
        long initialAfter = 0;
        try
        {
            while (!round.Ending)
            {
                if (!bridge.Slots.Take(out var raw,out long at)) { ready.WaitOne(30); continue; }
                try
                {
                    var key = bridge.Held(raw.Span,at,out bool fresh);
                    bool measured = key.ArrivalUs >= slice.From && key.ArrivalUs < slice.Until;
                    // Only while acquiring the initial target during warm-up, take the
                    // first new publication after each result. A slot queued during
                    // location would consume much of the existing 100 ms lease.
                    if (key.ArrivalUs < slice.From && key.ArrivalUs <= initialAfter) continue;
                    if (measured) stats.Taken(key);
                    long start = Time.Now;
                    bool valid = false;
                    if (fresh && key.Current(start) && !round.Ending && cpu.AfterBarrier(key))
                    {
                        FrameBridge.Reduce(raw.Span,reduced);
                        var upright = rotation.Apply(reduced,EyeCrop.Angle);
                        long sent = Time.Now;
                        if (key.Current(sent) && !round.Ending)
                        {
                            Mesh mesh = await locator.Ask(key,at,upright);
                            long located = Time.Now;
                            Require(bridge.Slots.HeldSlot(key.Capture,at,raw.Span) == key.Slot,"Lease lost");
                            valid = key.Current(located) && !round.Ending && guide.Crop(
                                new HeldFrame(key,raw.Span,false),mesh,pair,out _);
                            long cropped = Time.Now;
                            if (measured && cropped < slice.Until)
                            {
                                stats.Wait.Add(start-key.ArrivalUs);
                                stats.Resize.Add(sent-start);
                                stats.Locate.Add(located-sent);
                                stats.Crop.Add(cropped-located);
                            }
                        }
                    }
                    var result = cpu.Observe(key,pair,valid);
                    initialAfter = !measured && cpu.Acquiring ? result.At : 0;
                    if (!valid || !key.Current(result.At)) guide.Lost();
                    if (measured)
                    {
                        if (result.PredictUs is long elapsed && result.At < slice.Until)
                            stats.Predict.Add(elapsed);
                        stats.Done(key,result.At,result.Accepted);
                    }
                }
                finally
                {
                    Array.Clear(pair);
                    rotation.Clear();
                    Array.Clear(reduced);
                    bridge.Slots.Release(at);
                }
            }
        }
        finally
        {
            guide.Clear();
            Require(pair.AsSpan().IndexOfAnyExcept(0f)<0 && reduced.AsSpan().IndexOfAnyExcept((byte)0)<0,
                "Raster remained");
        }
    }
}
#endif
