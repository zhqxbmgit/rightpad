using System.Diagnostics;
using Rightpad.Face.Demonstration;
using Rightpad.Face.EyeActions;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.GameCheck.Controller;
using Source=Rightpad.Face.Camera.Program;

namespace Rightpad.Face.GameCheck;

// A single worker owns all pixels. The UI only sees the current action state.
// The deadline watchdog never needs the dispatcher to request camera shutdown.
internal sealed class Vision : IDisposable
{
    internal const long Duration=300_000_000;
    private const long Warmup=25_000_000;
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    private static int claim;
    internal static bool Granted=>Volatile.Read(ref claim)==1;
    private readonly CancellationTokenSource end=new();
    private readonly Session session;
    private readonly Protection guard;
    private readonly byte[]? drawing;
    private readonly SameFrame guide=new();
    private readonly Task worker;
    private readonly long opened;
    private long beat,progress,firstValid,sourceTime=-1,track=1;
    private volatile string step="starting";
    private string? failure;
    internal long First=>Interlocked.Read(ref firstValid);
    internal long Remaining=>First==0 ? Duration : Math.Max(0,First+Duration-Time.Now);
    internal bool Finished=>worker.IsCompleted;
    internal bool Stopping=>end.IsCancellationRequested;
    internal string Step=>step;
    internal string? Failure=>Volatile.Read(ref failure);

    internal Vision(Session session,byte[]? drawing)
    {
        Require((drawing==null)==PairWindow.Claimed,"Source grant");
        if(drawing==null) Require(Interlocked.CompareExchange(ref claim,1,0)==0,"Single use");
        this.session=session;
        this.drawing=drawing;
        guard=new(drawing!=null);
        opened=beat=Time.Now;
        worker=Task.Run(Operate);
    }

    internal void Beat()
    {
        long now=Time.Now;
        if(now-Interlocked.Read(ref beat)>=Session.Heartbeat) Fail("watch",Cause.Heartbeat);
        else Interlocked.Exchange(ref beat,now);
    }

    private void Fail(string stage,Cause cause)
    {
        Interlocked.CompareExchange(ref failure,stage,null);
        session.Interrupt(cause);
        end.Cancel();
    }

    internal void Stop()
    {
        if(session.Read().Phase==Phase.Running) session.Interrupt(Cause.Paused);
        end.Cancel();
    }

    private void Watch()
    {
        try {
            while(!Stopping) {
                long now=Time.Now;
                long last=Interlocked.Read(ref progress);
                if(now-Interlocked.Read(ref beat)>=Session.Heartbeat ||
                    last>0 && now-last>=Session.Progress) {Fail("watch",Cause.Worker);return;}
                if(First==0 && now-opened>=Warmup) {Fail(step,Cause.Device);return;}
                if(Remaining==0) {Stop();return;}
                if(session.Read().Phase==Phase.Faulted) {Fail("watch",Cause.Worker);return;}
                Thread.Sleep(15);
            }
        }
        catch {Fail("watch",Cause.Worker);}
    }

    private async Task Generate(FrameBridge bridge,CancellationToken token)
    {
        while(!token.IsCancellationRequested) {
            long stamp=Stopwatch.GetTimestamp();
            long n=bridge.Slots.Published+1;
            var packet=Readings.Pack(new(60,n,Time.Us(stamp)),
                new FrameInfo(new(3840,2160,60,1,"NV12"),n,default));
            bridge.Slots.PublishFixture(drawing!,stamp,
                slot=>bridge.Slots.Metadata(slot,n,stamp,n,packet,null));
            await Task.Delay(16);
        }
    }

    private void Progress(Ticket key)
    {
        if(key.Source<=sourceTime) return;
        sourceTime=key.Source;
        long now=Time.Now;
        long prior=Interlocked.Exchange(ref progress,now);
        Require(prior==0 || now-prior<Session.Progress,"Source stalled");
    }

    private void Control()
    {
        if(drawing!=null) return;
        if(!Desktop.Available()) {Fail("desktop",Cause.Control);return;}
        try {guard.Poll();}
        catch {Fail("control",Cause.Control);}
    }

    private async Task Operate()
    {
        bool fixture=drawing!=null;
        var token=end.Token;
        var watch=new Thread(Watch){IsBackground=true};
        watch.Start();
        try {
            Control();
            if(Stopping) return;
            step="model";
            using var personal=fixture?null:CurrentB.Read();
            using var synthetic=fixture?CpuModel.Open(AppContext.BaseDirectory):null;
            if(Stopping) return;
            step="locator";
            await Locator.Run(Runtime,PairWindow.Scratch,fixture,token,async locator=>{
                using var bridge=new FrameBridge(guide);
                if(Stopping) return;
                step="camera";
                using var source=CancellationTokenSource.CreateLinkedTokenSource(token);
                Task pump=fixture ? Generate(bridge,source.Token) :
                    Source.Capture("TailUhd60",Source.TailCaptureLimit,
                        new Camera.Frames(2160,raw:true,transport:bridge.Slots),source.Token,
                        compare:true,requireClean:true);
                long check=0;
                VersionTag version=default;
                void Receive(Ticket key,Location site,ReadOnlySpan<float> pixels)
                {
                    if(Stopping) return;
                    Progress(key);
                    step="eyes";
                    bool valid=key==site.Key && key.Current(Time.Now) && Contract.ValidImage(pixels);
                    Scores scores=default;
                    if(valid) {
                        scores=fixture ? synthetic!.Predict(pixels) : personal!.Predict(pixels);
                        valid=key.Current(Time.Now);
                    }
                    if(Stopping) return;
                    if(valid) {
                        Interlocked.CompareExchange(ref firstValid,Time.Now,0);
                        session.Submit(new(version,key,track,Sight.Visible,scores));
                    } else {
                        // The locator cannot certify a same-person occlusion. Never guess.
                        guide.Clear();
                        track++;
                        session.Submit(new(version,key,0,Sight.Unreliable,default));
                    }
                }
                try {
                    while(!Stopping && !pump.IsCompleted) {
                        long now=Time.Now;
                        if(now>=check) {
                            check=now+250_000;
                            Control();
                            if(Stopping) break;
                        }
                        var v=session.Read();
                        if(v.Phase==Phase.Faulted) {Fail("watch",Cause.Worker);break;}
                        if(First!=0 && v.Phase==Phase.Paused) {
                            // Keep the single capture lease while paused. Consume and release
                            // without locating or classifying. Resume starts a new continuity check.
                            guide.Clear();
                            if(bridge.Slots.Take(out var raw,out long at)) {
                                try {Progress(bridge.Held(raw.Span,at,out _));}
                                finally {bridge.Slots.Release(at);}
                            } else await Task.Delay(3);
                            continue;
                        }
                        version=v.Version; // bind before sending pixels, never retag an old reply
                        if(!await bridge.Take(locator,Receive,token)) await Task.Delay(2);
                    }
                    if(!Stopping) Fail("camera",Cause.Device);
                }
                catch {
                    Fail(step,Cause.Worker);
                    throw;
                }
                finally {
                    source.Cancel();
                    await pump;
                    Require(bridge.Empty,"Uncleared image buffers");
                }
            });
            Require(personal?.Cleared??synthetic!.Cleared,"Uncleared inference buffers");
        }
        catch(OperationCanceledException) when(Stopping && step is "model" or "locator") { }
        catch {Fail(Stopping?"releasing":step,Cause.Worker);}
        finally {
            end.Cancel();
            watch.Join();
            guide.Clear();
            Demonstration.LocalWorker.Forget();
            if(!fixture) Interlocked.Exchange(ref claim,2);
        }
    }

    public void Dispose()
    {
        Stop();
        worker.GetAwaiter().GetResult();
        end.Dispose();
    }
}
