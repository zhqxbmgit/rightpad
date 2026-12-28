using System.Diagnostics;
using System.IO.Pipes;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.Manager;
using Rightpad.Face.PersonalFit;
using static Rightpad.Face.GameCheck.Controller;
using Source=Rightpad.Face.Camera.Program;
using Engine=Rightpad.Face.Demonstration.LocalWorker;

namespace Rightpad.Face.Camera
{
    // Account for the exact process that completed the existing capture handshake.
    internal static class LocalWorker
    {
        private static OwnedChild? peer;
        internal static NamedPipeServerStream Server(string name)=>Manager.LocalWorker.Server(name);
        internal static bool Matches(NamedPipeServerStream pipe,OwnedChild child)=>
            Manager.LocalWorker.Matches(pipe,child) && Interlocked.CompareExchange(ref peer,child,null)==null;
        internal static OwnedChild Peer=>Volatile.Read(ref peer) ?? throw new InvalidOperationException("Camera peer");
        internal static void Forget()=>Interlocked.Exchange(ref peer,null);
    }
}

namespace Rightpad.Face.GameCheck
{
    internal sealed record Work(long Count,double P95,double GapMs);
    internal sealed class Vision : IAsyncDisposable
    {
        private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
        private readonly CancellationTokenSource end=new();
        private readonly Thread watch;
        private readonly Task worker;
        private readonly Times age=new();
        private readonly SameFrame guide=new();
        private static int claim;
        internal static bool Granted=>Volatile.Read(ref claim)==1;
        private readonly byte[]? drawing;
        private volatile Round? current;
        private long pulse,previous,worst,firstValid;
        private readonly long deadline;
        private volatile string step="opening";
        internal string Step=>step;
        internal bool Ready=>Interlocked.Read(ref firstValid)>0;

        internal Vision(byte[]? drawing)
        {
            Require((drawing==null)==PairWindow.Claimed,"Source grant");
            this.drawing=drawing;
            if(drawing==null) Require(Interlocked.CompareExchange(ref claim,1,0)==0,"Single use");
            pulse=Time.Now;
            deadline=pulse+95_000_000;
            watch=new Thread(Watch) { IsBackground=true };
            watch.Start();
            worker=Task.Run(Operate);
        }

        // A stalled UI must not leave the camera and locator running.
        // A stopped token cannot be revived by a later heartbeat.
        private void Watch()
        {
            while(!end.IsCancellationRequested) {
                long now=Time.Now;
                if(now>=deadline || now-Interlocked.Read(ref pulse)>=Round.Heartbeat) { Stop(); break; }
                Thread.Sleep(15);
            }
        }
        internal void Beat()
        {
            Require(!worker.IsCompleted && !end.IsCancellationRequested &&
                Time.Now-Interlocked.Read(ref pulse)<Round.Heartbeat,"Vision interrupted");
            Interlocked.Exchange(ref pulse,Time.Now);
        }
        internal void Bind(Round owner)
        {
            Require(current==null && Ready && owner.Window!.Value.Mode==Mode.On,"Wrong round");
            previous=owner.Window!.Value.From;
            current=owner;
        }
        internal Counters SampleChildren()
        {
            var a=Resources.Read(Engine.Peer.Handle);
            if (drawing!=null) return a;
            var b=Resources.Read(Camera.LocalWorker.Peer.Handle);
            return new(a.CpuTicks+b.CpuTicks,a.Private+b.Private,a.Working+b.Working,a.Handles+b.Handles);
        }

        private async Task Generate(FrameBridge bridge,CancellationToken token)
        {
            long next=0;
            while(!token.IsCancellationRequested)
            {
                long stamp=Stopwatch.GetTimestamp();
                long n=bridge.Slots.Published+1;
                long source=next++;
                var packet=Readings.Pack(new(60,n,Time.Us(stamp)),
                    new FrameInfo(new(3840,2160,60,1,"NV12"),source,default));
                bridge.Slots.PublishFixture(drawing!,stamp,
                    slot=>bridge.Slots.Metadata(slot,n,stamp,source,packet,null));
                await Task.Delay(14);
            }
        }

        private async Task Operate()
        {
            bool fixture=drawing!=null;
            var token=end.Token;
            try {
                token.ThrowIfCancellationRequested();
                step="model";
                using var personal=fixture ? null : CurrentB.Read();
                using var synthetic=fixture ? CpuModel.Open(AppContext.BaseDirectory) : null;
                token.ThrowIfCancellationRequested();
                step="locator";
                await Locator.Run(Runtime,PairWindow.Scratch,fixture,token,async locator=>{
                    using var bridge=new FrameBridge(guide);
                    token.ThrowIfCancellationRequested();
                    step="camera";
                    using var source=CancellationTokenSource.CreateLinkedTokenSource(token);
                    Task pump=fixture ? Generate(bridge,source.Token) :
                        Source.Capture("TailUhd60",Source.TailCaptureLimit,
                            new Camera.Frames(2160,raw:true,transport:bridge.Slots),source.Token,
                            compare:true,requireClean:true);
                    long last=Time.Now;
                    void Receive(Ticket key,Location site,ReadOnlySpan<float> pixels)
                    {
                        if(token.IsCancellationRequested) return;
                        step="eyes";
                        last=Time.Now;
                        var owner=current;
                        bool valid=site.Key==key && key.Current(last) && Contract.ValidImage(pixels);
                        Evidence result=Evidence.Missing;
                        if(valid)
                        {
                            result=Decisions.Decide(fixture ? synthetic!.Predict(pixels) : personal!.Predict(pixels));
                            if(!key.Current(Time.Now)) valid=false;
                        }
                        if(!valid) guide.Lost();
                        if(token.IsCancellationRequested) return;
                        if(valid) Interlocked.CompareExchange(ref firstValid,Time.Now,0);
                        if(owner==null) return;
                        var completed=owner.FinishFrame(key,valid ? result : Evidence.Missing);
                        if(!completed.Count || !valid || !key.Current(completed.Now)) return;
                        age.Add(completed.Now-key.ArrivalUs);
                        worst=Math.Max(worst,completed.Now-previous);
                        previous=completed.Now;
                    }
                    try {
                        while(!token.IsCancellationRequested && !pump.IsCompleted) {
                            if (await bridge.Take(locator,Receive,token)) continue;
                            if(Time.Now-last>(step=="camera"?14_000_000:Round.NoFrame))
                                throw new TimeoutException("Frame stalled");
                            await Task.Delay(2);
                        }
                        Require(token.IsCancellationRequested,"Early camera exit");
                    }
                    finally {
                        source.Cancel();
                        await pump;
                        Require(bridge.Empty,"Buffers");
                    }
                });
                Require(personal?.Cleared ?? synthetic!.Cleared,"Buffers");
                step="stopped";
            }
            finally {
                guide.Clear();
                Engine.Forget();
                Camera.LocalWorker.Forget();
                if(!fixture) Interlocked.Exchange(ref claim,2);
            }
        }

        internal void Stop()=>end.Cancel();
        internal async Task<Work> Complete()
        {
            Stop();
            await worker;
            var slice=current!.Window!.Value;
            worst=Math.Max(worst,slice.Until-previous);
            var stats=age.Summary();
            Require(stats is { N:>=60, P95Ms:not null } && worst<Round.NoFrame,"Insufficient work");
            return new(stats!.N,stats.P95Ms!.Value,worst/1000d);
        }
        public async ValueTask DisposeAsync()
        {
            Stop();
            try { await worker; }
            finally { watch.Join(); end.Dispose(); }
        }
    }
}
