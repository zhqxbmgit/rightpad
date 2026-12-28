extern alias capture;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using N=capture::Rightpad.Face.Natural;
using Camera=capture::Rightpad.Face.Camera.Program;

namespace Rightpad.Face.JointWatch;

internal enum ModelCase { PreviewStop, PendingStop, Full, SourceFault }

// Generated colour bars only. No import path, native producer or camera fallback.
// Use the same shared slots, metadata reader, model and observer as the live host.
internal sealed class JointPattern(ModelCase test) : N.IJointFixture
{
    private readonly TaskCompletionSource pending=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Pending=>pending.Task;
    private long lastHeld,written;
    internal long Produced { get; private set; }
    internal long Empty { get; private set; }
    internal bool Released { get; private set; }
    internal bool Checked { get; private set; }

    private static void Bars(byte[] data)
    {
        var pixels=MemoryMarshal.Cast<byte,uint>(data.AsSpan());
        pixels.Fill(0xff394f68u);
        pixels.Slice(3840*400,3840*190).Fill(0xffc28635u);
        pixels.Slice(3840*1500,3840*210).Fill(0xff93ccc4u);
    }

    public async Task Produce(N.UhdSlots slots,CancellationToken stop)
    {
        if(!slots.Joint || slots.Deferred || File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe")))
            throw new InvalidDataException("generated source only");
        byte[] data=new byte[N.UhdSlots.Bytes];
        try
        {
            if(test==ModelCase.SourceFault)
                throw new InvalidDataException("generated source interrupted before first frame");
            Bars(data);
            long hz=Stopwatch.Frequency,first=Stopwatch.GetTimestamp(),next=first,previousPoll=-1;
            while(!stop.IsCancellationRequested)
            {
                long now=Stopwatch.GetTimestamp();
                if(now-first>hz*(WatchFeed.TotalMs/1000+20)) throw new TimeoutException("pattern duration");
                if(now<next)
                {
                    await Task.Delay(Math.Max(1,(int)((next-now)*1000/hz)),stop).ConfigureAwait(false);
                    continue;
                }
                long number=Produced+1;
                long us=WatchFeed.Us(now),source=us*10;
                bool measuring=slots.Trace!.Confirmed;
                bool poll=measuring && (previousPoll<0 || us-previousPoll>=1_000_000);
                if(poll) previousPoll=us;
                var frame=Simulation.Frame(new(60,number,us),source,measuring?new(12.5,800,2,1):default);
                var control=poll?Readings.Pack(new PollResult(60,us,us,new(true,-7,true,8,true,600,0))):[];
                using var stream=new MemoryStream([..frame,(byte)(poll?1:0),..control],false);
                data[0]=(byte)number;
                // MemoryStream completes every read synchronously in the slot lock.
                slots.PublishFixture(data,now,i=>Camera.ReadJointAsync(stream,slots,i,number,now,source,60,1,1,default)
                    .GetAwaiter().GetResult());
                if(stream.Position!=stream.Length) throw new InvalidDataException("pattern packet");
                Produced=number;
                long done=Stopwatch.GetTimestamp();
                // Skip missed periods. Never submit a burst with equal VIDEO milliseconds.
                long step=((done-first)*60/hz)+1;
                next=Math.Max(now+hz/500,first+step*hz/60);
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) {}
        finally { Array.Clear(data);Released=true; }
    }
    public async Task AfterWrite(long number,CancellationToken stop,CancellationToken timeout)
    {
        if(test==ModelCase.PreviewStop || number!=++written || written!=Empty+1)
            throw new InvalidDataException("unexpected request");
        if(test!=ModelCase.PendingStop) return;
        if(number!=1 || stop.IsCancellationRequested || !pending.TrySetResult())
            throw new InvalidDataException("pending write");
        var stopped=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration=stop.Register(()=>stopped.TrySetResult());
        await stopped.Task.WaitAsync(timeout);
    }
    public void EmptyReply(long number,long held)
    {
        if(number!=written || number!=Empty+1 || held<=lastHeld)
            throw new InvalidDataException("empty reply order");
        lastHeld=held;
        Empty++;
    }
    internal void Check(Signal final)
    {
        // Use the same lamp-only path as the user, including the final
        // timely reply check. Synthetic bars must never arm either side.
        if(test!=ModelCase.Full || !Released || Checked || Produced<=1024 ||
            Empty==0 || Empty!=written || final!=Signal.Insufficient)
            throw new InvalidDataException("generated minute");
        Checked=true;
        Console.WriteLine($"GENERATED full frames={Produced} requests={Empty} practice={WatchFeed.PracticeSeconds} pairs=0");
    }
    internal void Verify()
    {
        if(test==ModelCase.SourceFault)
        {
            if(!Released || Produced!=0 || Empty!=0 || written!=0 || Checked)
                throw new InvalidDataException("generated source fault");
            Console.WriteLine("PASS joint generated SourceFault frames=0 written=0 empty=0 released=True checked=False");
            Console.WriteLine("PASS source failure preserved and model closed normally");
            return;
        }
        if(!Released || Produced<1 || Empty!=written || Checked!=(test==ModelCase.Full) ||
            (test switch { ModelCase.PreviewStop=>Empty!=0,ModelCase.PendingStop=>Empty!=1,_=>Empty<2 }))
            throw new InvalidDataException("pattern release");
        Console.WriteLine($"PASS joint generated {test} frames={Produced} written={written} empty={Empty} released=True checked={Checked}");
    }
}

internal sealed partial class WatchWindow
{
    // Exercise production timing and exit order without ever showing a window.
    internal static int PatternOnly(string runtime,string work)
    {
        foreach(var test in Enum.GetValues<ModelCase>())
        {
            Console.WriteLine($"BEGIN joint generated {test}");
            var pattern=new JointPattern(test);
            var session=new WatchSession(runtime,work,pattern);
            var w=new WatchWindow(session,Stopwatch.GetTimestamp);
            var total=Stopwatch.StartNew();
            void Pump(Func<bool> until)
            {
                while(!until() && w.Busy && total.ElapsedMilliseconds<WatchFeed.TotalMs+40000)
                {
                    Thread.Sleep(10);
                    w.Tick();
                }
                if(!until() || w.failed) throw new InvalidDataException($"pattern {test} stopped {w.phase} {w.reason}");
            }
            try
            {
                w.Proceed();
                if(test==ModelCase.SourceFault)
                {
                    while(w.Busy && total.ElapsedMilliseconds<40000) { Thread.Sleep(10);w.Tick(); }
                    if(w.phase!=Phase.Stopped || !w.failed || !w.disposed || w.complete || w.ready ||
                        session.Trace.First!=capture::Rightpad.Face.Camera.JointStage.Source ||
                        w.worker?.Exception?.GetBaseException() is not InvalidDataException
                            {Message:"generated source interrupted before first frame"})
                        throw new InvalidDataException("first failure lost or partial report");
                    pattern.Verify();
                    continue;
                }
                Pump(()=>w.phase==Phase.Preview && w.go.IsEnabled);
                if(w.photo.Source==null || pattern.Pending.IsCompleted || pattern.Empty!=0)
                    throw new InvalidDataException("preview");
                long origin=0;
                if(test==ModelCase.PreviewStop) w.Request(End.Closed);
                else
                {
                    w.Proceed();
                    origin=w.entered;
                    if(w.phase!=Phase.Timing || w.photo.Source!=null || w.preview.Any(x=>x!=0))
                        throw new InvalidDataException("confirm");
                    if(test==ModelCase.PendingStop)
                    {
                        Pump(()=>pattern.Pending.IsCompletedSuccessfully);
                        w.Lost();
                    }
                }
                Pump(()=>!w.Busy);
                var expected=test switch { ModelCase.PreviewStop=>End.Closed,ModelCase.PendingStop=>End.Focus,_=>End.Complete };
                bool full=test==ModelCase.Full;
                if(!w.disposed || w.reason!=expected || w.complete!=full || w.ready ||
                    w.phase!=(full?Phase.Result:Phase.Stopped) || w.worker is not {IsCompletedSuccessfully:true})
                    throw new InvalidDataException("pattern result or release");
                if(full)
                {
                    if(w.stopped>w.entered || !pattern.Checked || w.stopped-origin<T(WatchFeed.TotalMs) || w.stopped-origin>=T(WatchFeed.TotalMs+500))
                        throw new InvalidDataException("pattern release clock");
                    if(w.lights.Visibility!=System.Windows.Visibility.Collapsed || w.headline.Text!="本次未能进入亮灯状态") throw new InvalidDataException("unexpected light on bars");
                    Console.WriteLine($"GENERATED elapsedMs={Stopwatch.GetElapsedTime(origin,w.stopped).TotalMilliseconds:F1}");
                    w.Lost();
                    if(w.ready || w.phase!=Phase.Stopped) throw new InvalidDataException("result clear");
                    Console.WriteLine("PASS generated lamp page cleared on loss of focus");
                }
                pattern.Verify();
            }
            finally
            {
                if(w.Busy) w.Request(End.Closed);
                w.Join();
                if(!w.Busy) w.Close();
            }
        }
        Console.WriteLine("PASS joint watch pattern only");
        return 0;
    }
}
