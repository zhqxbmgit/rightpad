extern alias capture;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.NightStudy;
using Rightpad.Face.JointWatch;
using N=capture::Rightpad.Face.Natural;
using Camera=capture::Rightpad.Face.Camera.Program;

namespace Rightpad.Face.NightWatch;

internal enum ModelCase { PreviewStop, PendingStop, SourceFault, SwitchStop, Full }

// Generated colour bars only. No import path, native producer or camera fallback.
// Use the same shared slots, metadata reader, model and observer as the live host.
internal sealed class BarsSource(ModelCase test,int fps) : N.IJointFixture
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
        if(!slots.Joint || slots.Deferred || slots.Trace?.NightFps!=fps || File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe")))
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
                if(now-first>hz*35) throw new TimeoutException("pattern duration");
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
                var frame=Readings.Pack(new FrameKey(fps,number,us),
                    new FrameInfo(new(3840,2160,(uint)fps,1,"NV12"),source,
                        measuring?new(1000d/fps,(uint)(fps*100),2,1):default));
                var control=poll?Readings.Pack(new PollResult(fps,us,us,new(true,-7,true,8,true,600,0))):[];
                using var stream=new MemoryStream([..frame,(byte)(poll?1:0),..control],false);
                data[0]=(byte)number;
                // MemoryStream completes every read synchronously in the slot lock.
                slots.PublishFixture(data,now,i=>Camera.ReadJointAsync(stream,slots,i,number,now,source,fps,1,1,default)
                    .GetAwaiter().GetResult());
                if(stream.Position!=stream.Length) throw new InvalidDataException("pattern packet");
                Produced=number;
                long done=Stopwatch.GetTimestamp();
                // Skip missed periods. Never submit a burst with equal VIDEO milliseconds.
                long step=((done-first)*fps/hz)+1;
                next=Math.Max(now+hz/500,first+step*hz/fps);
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
    internal void Check(StageResult result)
    {
        if(!Released || Checked || test is not (ModelCase.Full or ModelCase.SwitchStop) ||
            result.Fps!=fps || result.Rate.FreshFrames!=result.Rate.Frames ||
            result.Eyes.Count!=0 || result.Eyes.Comparable || result.Methods!=default ||
            result.Limit.Paired!=result.Rate.Frames || result.Limit.NearPeriod!=result.Rate.Frames ||
            result.Exposure.Iso.Median!=fps*100 || result.Exposure.TimeMs.Median!=1000d/fps ||
            result.Polls<=0 || result.LastControl.Iso!=600 || result.LastControl.ExposureMs!=8)
            throw new InvalidDataException("generated report");
        Checked=true;
        Console.WriteLine($"GENERATED {fps} fresh={result.Rate.FreshFrames} empty={Empty} exposure=ok controls=separate");
    }
    internal void Verify()
    {
        if(!Released || Empty!=written ||
            Checked!=(test is ModelCase.SwitchStop or ModelCase.Full) ||
            test!=ModelCase.SourceFault && Produced==0 ||
            (test switch
            {
                ModelCase.SourceFault=>Produced!=0 || Empty!=0,
                ModelCase.PreviewStop=>Empty!=0,
                ModelCase.PendingStop=>Empty!=1,
                _=>Empty<2
            }))
            throw new InvalidDataException("generated worker exit");
    }
}

internal sealed class NightPattern(ModelCase test)
{
    private readonly List<BarsSource> workers=[];
    internal bool StopAtSwitch=>test==ModelCase.SwitchStop;
    internal BarsSource Open(int fps)
    {
        if(workers.Count!=0 && (test!=ModelCase.Full || !workers[^1].Released || !workers[^1].Checked) ||
            fps!=(workers.Count switch {0=>60,1=>50,2=>30,_=>0}))
            throw new InvalidDataException("unexpected next model");
        var source=new BarsSource(test,fps);
        workers.Add(source);
        return source;
    }
    private static void Reject(Action act)
    {
        try { act(); }
        catch(InvalidOperationException) { return; }
        throw new InvalidDataException("invalid session call");
    }

    internal static int Run(string runtime,string work)
    {
        foreach(var trial in Enum.GetValues<ModelCase>())
        {
            var test=new NightPattern(trial);
            using var session=new NightSession(runtime,work,test);
            var pixels=new byte[640*360*4];
            var timeout=Stopwatch.StartNew();
            var task=session.Start();
            try
            {
                Reject(()=>session.Finish());
                Reject(()=>session.Start());
                while(!task.IsCompleted)
                {
                    if(timeout.Elapsed.TotalSeconds>95) throw new TimeoutException("generated session");
                    if(session.Status.Phase==NightPhase.Preview && session.Preview(pixels,out long at))
                    {
                        Array.Clear(pixels);
                        if(at<=0) throw new InvalidDataException("preview time");
                        if(trial==ModelCase.PreviewStop) { session.Cancel();break; }
                        if(session.Confirm(out _))
                        {
                            if(session.Confirm(out _)) throw new InvalidDataException("repeated confirmation");
                            if(trial==ModelCase.PendingStop)
                            {
                                if(!test.workers[0].Pending.Wait(5000)) throw new TimeoutException("request pending");
                                session.Cancel();
                            }
                            break;
                        }
                    }
                    Thread.Sleep(10);
                }
                try
                {
                    task.WaitAsync(TimeSpan.FromSeconds(90)).GetAwaiter().GetResult();
                    if(trial==ModelCase.SourceFault) throw new InvalidDataException("missing fault");
                }
                catch(InvalidDataException error) when(trial==ModelCase.SourceFault &&
                    error.Message=="generated source interrupted before first frame")
                {
                    Console.WriteLine("PASS source failure preserved and model closed normally");
                }
                if(trial==ModelCase.Full)
                {
                    if(session.Status.Phase!=NightPhase.Complete) throw new InvalidDataException("premature end");
                    var result=session.Finish();
                    if(result.Fast.Fps!=60 || result.Middle.Fps!=50 || result.Slow.Fps!=30)
                        throw new InvalidDataException("incomplete rates");
                    ReportView.Verify(result);
                    Console.WriteLine("PASS full 60 50 30 released without measurements");
                }
                else if(trial!=ModelCase.SourceFault && session.Status.Phase!=NightPhase.Cancelled)
                    throw new InvalidDataException("unexpected stop status");
                Reject(()=>session.Finish());
                if(test.workers.Count!=(trial==ModelCase.Full?3:1)) throw new InvalidDataException("extra session");
                foreach(var source in test.workers) source.Verify();
                Console.WriteLine($"PASS night generated {trial}");
            }
            finally
            {
                Array.Clear(pixels);
                if(!task.IsCompleted)
                {
                    session.Cancel();
                    task.GetAwaiter().GetResult();
                }
            }
        }
        Console.WriteLine("PASS night watch pattern only");
        return 0;
    }
}
