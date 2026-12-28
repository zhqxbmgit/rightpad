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
    internal sealed class Vision : IAsyncDisposable
    {
        private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
        private readonly CancellationTokenSource end=new();
        private readonly Thread watch;
        private readonly Task worker;
        private readonly Signals signals=new();
        private readonly SameFrame guide=new();
        private static int claim;
        internal static bool Granted=>Volatile.Read(ref claim)==1;
        private readonly byte[]? drawing;
        private volatile Coverage? current;
        private long pulse,progress,firstValid;
        private long sourceTime=-1;
        private int fault;
        internal bool Expired=>Volatile.Read(ref fault)!=0;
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
            deadline=pulse+Session.Length+35_000_000;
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
                if(!Healthy(now)) { Interlocked.Exchange(ref fault,1); Stop(); break; }
                Thread.Sleep(15);
            }
        }
        private bool Healthy(long now)
        {
            long at=Interlocked.Read(ref progress);
            return now<deadline && now-Interlocked.Read(ref pulse)<Round.Heartbeat &&
                (at==0 || now-at<Round.NoFrame);
        }
        internal void Beat()
        {
            long now=Time.Now;
            Require(!worker.IsCompleted && !end.IsCancellationRequested && Healthy(now),"Vision interrupted");
            Interlocked.Exchange(ref pulse,now);
        }
        internal void Bind(Coverage owner)
        {
            Require(current==null && Ready,"Unprepared");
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
                        // A newer camera timestamp counts as progress even if no eyes are visible.
                        if(key.Source>sourceTime) {
                            sourceTime=key.Source;
                            long prior=Interlocked.Exchange(ref progress,last);
                            Require(prior==0 || last-prior<Round.NoFrame,"Stalled source");
                        }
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
                        long now=Time.Now;
                        valid &= key.Current(now);
                        signals.Receive(key,now,valid ? result : Evidence.Missing);
                        if(valid) Interlocked.CompareExchange(ref firstValid,now,0);
                        owner?.Add(key,now,valid);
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
                signals.Stop();
                guide.Clear();
                Engine.Forget();
                Camera.LocalWorker.Forget();
                if(!fixture) Interlocked.Exchange(ref claim,2);
            }
        }

        internal void Stop()=>end.Cancel();
        internal async Task Complete()
        {
            Stop();
            await worker;
            Require(!Expired && Step=="stopped","Incomplete release");
        }
        public async ValueTask DisposeAsync()
        {
            Stop();
            try { await worker; }
            finally { watch.Join(); end.Dispose(); }
        }
    }
}
