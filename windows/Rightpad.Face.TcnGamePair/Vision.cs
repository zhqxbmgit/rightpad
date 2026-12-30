using System.Diagnostics;
using System.IO.Pipes;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.Manager;
using Rightpad.Face.Portable;
using Rightpad.Face.EyeActions;
using Rightpad.Face.Camera;
using static Rightpad.Face.GameCheck.Controller;
#if !TCN_GAME_FIXTURE
using Source=Rightpad.Face.Camera.Program;
#endif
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
#if !TCN_ENDURANCE
    internal sealed record Work(long Count,double P95,double P99,double GapMs,long Gap100,
        int LeftLights,int RightLights,int LeftTaps,int RightTaps,bool Released);
#endif

    // Shared acquisition and recognition. Game and desktop observation use
    // independent controllers, deadlines and accounting.
    internal sealed partial class Vision : IAsyncDisposable
    {
        private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
        private readonly CancellationTokenSource end=new();
        private readonly Thread watch;
        private readonly Task worker;
        private readonly SameFrame guide=new();
        private readonly byte[]? drawing;
        private static int claimed;
        private OnsetStream? input;
        private long pulse,firstValid;
#if !TCN_ENDURANCE
        private readonly Times age=new();
        private readonly Safety front;
        internal readonly Round Owner;
        private long previous,worst,gaps;
#endif
        private readonly long deadline;
        private volatile string step="opening";
        internal string Step=>step;
        internal bool Ready=>Interlocked.Read(ref firstValid)>0;
#if !TCN_ENDURANCE
        private Work? completed;
#if TCN_GAME_FIXTURE
        // Force the same final in-flight observation with the clock either
        // side of the boundary. No wall-clock race, device or personal store.
        internal static void CheckBoundary()
        {
            var target=new Target(20,30,40,1);
            var front=new Safety(target,View:GameView.Playing);
            var plan=Plan.DefaultTaps.Set(Left,Plan.DefaultTaps.LeftEye with { Mode=Hold });
            foreach (string test in new[]{"before","exact","late","during","guard","loss","expired"})
            {
                long now=1_000_000;
                int reads=0;
                bool crossing=false;
                // In "during", Watch is still in the window, FinishFrame is not.
                long Clock()=>crossing && ++reads==2 ? ++now : now;
                bool loss=test is "loss" or "expired";
                var owner=new Round(target,1,Mode.On,0,loss?2_000_000:1_600_000,Clock);
                owner.Observe(front);
                using var cpu=LocalStore.Generated(Path.Combine(PairWindow.Scratch,"copies","onset")).OpenTcnStream();
                using var path=new OnsetStream(owner,plan,cpu,()=>now);
                owner.Ready();
                var pixels=new float[EyeCrop.Pair];
                for (int n=1;n<=63;n++)
                {
                    now+=25_000;
                    path.Guard(front);
                    for(int j=0;j<pixels.Length;j++) pixels[j]=((n+j)%19-9)*.125f;
                    pixels[0]=n>48?1:-1;
                    pixels[EyeCrop.Size]=-1;
                    path.Observe(new(1,n,now,n,n%3),pixels,true);
                }
                Require(path.State is { LeftOwner.Mode:Hold,NeedConfirmation:false },"Expected holder");
                int prior=path.Totals.Frames;
                long at=now+15_000;
                now+=test switch { "before" or "during"=>24_999, "late"=>25_001,
                    "expired"=>Ticket.Deadline, _=>25_000 };
                if (test is "guard" or "expired") path.Guard(front);
                crossing=test=="during";
                var last=path.Observe(new(1,64,at,64,1),pixels,!loss);
                Array.Clear(pixels);
                Require(last.Accepted==(test=="before"),"Accepted outside window "+test);
                if(loss)
                {
                    Require(path.ConfirmationRequired && !path.State.Any,"Active loss "+test);
                    path.Stop();
                }
                else if(test=="before") { now++; path.Guard(front); }
                Require(path.State is {Any:false,NeedConfirmation:true,Light:None} &&
                    path.ConfirmationRequired==loss && (path.AtCutoff!=null)==(test=="during") &&
                    (path.AtCutoff??path.Totals).Frames==prior+(test=="before"?1:0),"Boundary "+test);
                path.Dispose();
                owner.Released(path.Clean);
                Require(owner.Usable==!loss && path.Clean && path.Totals.Complete &&
                    path.Totals.L is { Holds:1,Released:1 },"Final release "+test);
                Console.WriteLine($"PASS boundary {test} rawConfirm=true loss={loss} accepted={last.Accepted} released=1");
            }
        }

        internal static async Task CheckInterruption(byte[] drawing)
        {
            var target=new Target(20,30,40,1);
            await using var trial=new Vision(target,drawing);
            while(!trial.Ready)
            {
                await Task.Delay(40);
                trial.Beat();
            }
            trial.Owner.Ready();
            while (trial.Owner.Phase==LoadStudy.Phase.Warming)
            {
                await Task.Delay(40);
                trial.Beat();
            }
            Require(trial.Owner.Phase==LoadStudy.Phase.Measuring,"Early stop");
            trial.Owner.Observe(new Safety(null));
            trial.Stop();
            await trial.worker;
            Require(trial.Owner.Reason==End.Target && trial.completed==null &&
                trial.input is { Clean:true } && !trial.input.State.Any,"Focus cleanup");
            Console.WriteLine("PASS early foreground interruption, clean, no comparison");
        }
#endif

        internal Vision(Target target,byte[]? drawing)
        {
            Require((drawing==null)==PairWindow.Claimed &&
                Interlocked.CompareExchange(ref claimed,1,0)==0,"Single use");
            this.drawing=drawing;
            front=new(target,View:GameView.Playing);
            Owner=new(target,1,Mode.On,Study.WarmUs,Study.MeasureUs,()=>Time.Now);
            Owner.Observe(front);
            pulse=Time.Now;
            deadline=pulse+95_000_000;
            watch=new Thread(Watch) { IsBackground=true };
            watch.Start();
            worker=Task.Run(Operate);
        }
#endif

        private void Watch()
        {
            while(!end.IsCancellationRequested)
            {
                long now=Time.Now;
                if(now>=deadline || now-Interlocked.Read(ref pulse)>=Round.Heartbeat)
                {
                    Stop();
                    return;
                }
                Thread.Sleep(15);
            }
        }

#if !TCN_ENDURANCE
        internal void Beat()
        {
            Require(!worker.IsCompleted && !end.IsCancellationRequested &&
                Time.Now-Interlocked.Read(ref pulse)<Round.Heartbeat,"Vision interrupted");
            Interlocked.Exchange(ref pulse,Time.Now);
            var path=Volatile.Read(ref input);
            if (path==null) Owner.Observe(front);
            else path.Guard(front);
            Require(!Owner.Ending || Owner.Reason==End.Complete,"No fresh work");
        }

        internal Counters SampleChildren()
        {
            var a=Resources.Read(Engine.Peer.Handle);
#if TCN_GAME_FIXTURE
            return a;
#else
            var b=Resources.Read(Camera.LocalWorker.Peer.Handle);
            return new(a.CpuTicks+b.CpuTicks,a.Private+b.Private,a.Working+b.Working,a.Handles+b.Handles);
#endif
        }
#endif

#if TCN_GAME_FIXTURE
#if !TCN_ENDURANCE
        private readonly AutoResetEvent publication=new(false);
#endif

        // Match the 12.1 bench. Copying a UHD raster must not be added to
        // every 60 Hz period. Skip late ticks, never replay a backlog.
        private void Generate(FrameBridge bridge,CancellationToken token)
        {
            using var pace=new Pace();
            long epoch=Time.Now,next=0,previousMs=-1;
            while(!token.IsCancellationRequested)
            {
                pace.Until(epoch+(next*1_000_000+59)/60);
                if(token.IsCancellationRequested) return;
                long stamp=Stopwatch.GetTimestamp();
                long now=Time.Us(stamp);
                long source=(now-epoch)*60/1_000_000;
                if(source<next || now/1000<=previousMs) { next++; continue; }
                next=source+1;
                previousMs=now/1000;
                long n=bridge.Slots.Published+1;
                var packet=Readings.Pack(new(60,n,now),
                    new FrameInfo(new(3840,2160,60,1,"NV12"),source,default));
                // The static drawing otherwise forces a 33 MB byte-for-byte
                // repeat scan under the fixture lock on every publication.
                // Alternate one blue bit in the black outer corner. It rounds
                // to the same zero in the 2x2 reduction, far outside both eyes.
                drawing![0]=(byte)(n&1);
                bridge.Slots.PublishFixture(drawing,stamp,
                    slot=>bridge.Slots.Metadata(slot,n,stamp,source,packet,null));
#if !TCN_ENDURANCE
                publication.Set();
#endif
            }
        }

#endif
        private CpuReplay.TcnStream Open()
        {
#if TCN_GAME_FIXTURE
            Require(!PairWindow.Claimed && drawing!=null,"Fixture only");
            var store=LocalStore.Generated(Path.Combine(PairWindow.Scratch,"copies","onset"));
#else
            Require(PairWindow.Claimed && drawing==null && Desktop.Available(),"No grant");
            var store=LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
#endif
            var cpu=store.OpenTcnStream();
            try { OnsetStream.Validate(cpu); return cpu; }
            catch { cpu.Dispose(); throw; }
        }

        private async Task Operate()
        {
            var token=end.Token;
            try
            {
                token.ThrowIfCancellationRequested();
                step="model";
                using var cpu=Open();
                token.ThrowIfCancellationRequested();
                step="locator";
                await Locator.Run(Runtime,PairWindow.Scratch,drawing!=null,token,async locator=>
                {
                    using var bridge=new FrameBridge(guide);
                    token.ThrowIfCancellationRequested();
                    step="camera";
                    using var source=CancellationTokenSource.CreateLinkedTokenSource(token);
#if TCN_GAME_FIXTURE
                    Task pump=Task.Factory.StartNew(()=>Generate(bridge,source.Token),CancellationToken.None,
                        TaskCreationOptions.LongRunning,TaskScheduler.Default);
#else
                    Task pump=Source.Capture("TailUhd60",Source.TailCaptureLimit,
                        new Camera.Frames(2160,raw:true,transport:bridge.Slots),source.Token,
                        compare:true,requireClean:true);
#endif
                    try
                    {
                        await Consume(bridge,locator,cpu,pump,token);
                        Require(token.IsCancellationRequested,"Early camera exit");
                        step="captureEnd";
                    }
                    finally
                    {
                        source.Cancel();
                        input?.Dispose();
#if TCN_GAME_FIXTURE
                        Console.WriteLine("FIXTURE "+input?.Status);
#if TCN_ENDURANCE
                        Timing.Print();
#endif
#endif
                        await pump;
                        Require(bridge.Empty,"Buffers");
                    }
                    step="locatorEnd";
                });
#if !TCN_ENDURANCE
                if (Owner.Reason==End.Complete)
                {
                    step="balance";
                    var path=input ?? throw new InvalidDataException("No stream");
                    var window=Owner.Window!.Value;
                    var warm=path.Warm ?? throw new InvalidDataException("No measurement");
                    var all=path.Totals;
                    var measured=path.AtCutoff??all;
                    Require(path.Clean && all.Complete &&
                        all.L.Missed+all.R.Missed+all.L.Extra+all.R.Extra==0,"Incomplete action ledger");
                    if (path.ConfirmationRequired) { step="lost"; throw new InvalidDataException("Lost before stop"); }
                    step="coverage";
                    Gap(window.Until-previous);
                    var stats=age.Summary();
                    Require(stats is {N:>=60,P95Ms:not null,P99Ms:not null} && worst<Round.NoFrame,"Coverage");
                    step="counts";
                    Require(measured.Frames-warm.Frames==stats!.N,"Incomplete frame ledger");
                    completed=new(stats!.N,stats.P95Ms!.Value,stats.P99Ms!.Value,worst/1000d,gaps,
                        measured.L.Lights-warm.L.Lights,measured.R.Lights-warm.R.Lights,
                        measured.L.Taps-warm.L.Taps,measured.R.Taps-warm.R.Taps,path.Clean);
                }
#endif
                step="stopped";
            }
            finally
            {
                guide.Clear();
#if TCN_GAME_FIXTURE && !TCN_ENDURANCE
                publication.Dispose();
#endif
                Engine.Forget();
                Camera.LocalWorker.Forget();
            }
        }

#if !TCN_ENDURANCE
        private void Gap(long us)
        {
            Require(us>=0,"Clock");
            worst=Math.Max(worst,us);
            if(us>=Ticket.Deadline) gaps++;
        }
#endif

        private async Task Consume(FrameBridge bridge,Locator locator,CpuReplay.TcnStream cpu,
            Task pump,CancellationToken token)
        {
            var reduced=new byte[FrameBridge.Reduced];
#if TCN_ENDURANCE
            var rotation=new PixelKernel();
#else
            var rotation=new VideoRotation(1920,1080);
#endif
            var pair=new float[EyeCrop.Pair];
            long last=Time.Now,initialAfter=0;
#if TCN_GAME_FIXTURE
            long lastAcceptedArrival=0,maxSpan=0;
#endif
            while(!token.IsCancellationRequested && !pump.IsCompleted)
            {
                if (Owner.Ending)
                {
#if TCN_ENDURANCE
                    Require(Owner.Releasing,"Ended early "+Owner.Reason);
#else
                    Require(Owner.Reason==End.Complete,"Ended early "+Owner.Reason);
#endif
                    // Keep the child handles through the controller's last resource sample.
                    await Task.Delay(5);
                    continue;
                }
                if(!bridge.Slots.Take(out var raw,out long at))
                {
                    if(Time.Now-last>(step=="camera"?14_000_000:Round.NoFrame))
                        throw new TimeoutException("Frame stalled");
#if TCN_ENDURANCE
                    await bridge.Slots.WaitNext().ConfigureAwait(false);
#elif TCN_GAME_FIXTURE
                    publication.WaitOne(30);
#else
                    await Task.Delay(2);
#endif
                    continue;
                }
                try
                {
                    last=Time.Now;
                    var key=bridge.Held(raw.Span,at,out bool fresh);
                    if (token.IsCancellationRequested) break;
                    if(input==null)
                    {
                        var path=new OnsetStream(Owner,Plan.DefaultTaps,cpu);
                        Volatile.Write(ref input,path);
                        step="eyes";
                    }
#if TCN_ENDURANCE
                    long published=bridge.Slots.HeldPublished;
                    if(!input.AfterBarrier(key) || key.ArrivalUs<=initialAfter)
                    {
                        long skip=Time.Now;
                        Timing.Record(new(key.ArrivalUs,published,last,skip,skip,skip,skip,skip,
                            skip,skip,skip,0,GC.GetTotalPauseDuration().Ticks/10),false,input.State);
                        continue;
                    }
                    long started=Time.Now,small=started,rotated=started,begin=started,finish=started,reply=started;
#else
                    if(!input.AfterBarrier(key) || key.ArrivalUs<=initialAfter) continue;
#endif
                    bool good=false;
                    if(fresh && key.Current(last))
                    {
#if TCN_ENDURANCE
                        PixelKernel.Reduce(raw.Span,reduced);
                        small=Time.Now;
                        var upright=rotation.Rotate(reduced);
                        rotated=begin=finish=reply=Time.Now;
#else
                        FrameBridge.Reduce(raw.Span,reduced);
                        var upright=rotation.Apply(reduced,EyeCrop.Angle);
#endif
                        if(key.Current(Time.Now) && !token.IsCancellationRequested)
                        {
                            var mesh=await locator.Ask(key,at,upright);
#if TCN_ENDURANCE
                            reply=Time.Now;
                            (begin,finish)=locator.Work;
#endif
                            Require(bridge.Slots.HeldSlot(key.Capture,at,raw.Span)==key.Slot,"Slot");
                            good=key.Current(Time.Now) && !token.IsCancellationRequested &&
                                guide.Crop(new HeldFrame(key,raw.Span,false),mesh,pair,out _);
                        }
                    }
                    if(token.IsCancellationRequested) break;
#if TCN_ENDURANCE
                    long cropped=Time.Now;
#endif
#if TCN_ENDURANCE && TCN_GAME_FIXTURE
                    if(ExerciseCutoff && lastAcceptedArrival>0 &&
                        Owner.Window is Slice span && lastAcceptedArrival>=span.From+2_000_000)
                    {
                        ExerciseCutoff=false;
                        using var timer=new Pace();
                        timer.Until(lastAcceptedArrival+Ticket.Deadline+1000);
                    }
                    if(ExerciseFirstLoss && input.State.Target!=0)
                    {
                        ExerciseFirstLoss=false;
                        good=false;
                    }
#endif
                    var result=input.Observe(key,pair,good);
#if TCN_ENDURANCE
                    if(!Owner.Ending)
                        Timing.Record(new(key.ArrivalUs,published,last,started,small,rotated,begin,finish,
                            reply,cropped,result.At,result.PredictUs??0,GC.GetTotalPauseDuration().Ticks/10),
                            result.Accepted,input.State);
#endif
#if TCN_GAME_FIXTURE
                    if (!Ready && key.Capture<42)
                        Console.WriteLine($"START {key.Capture} age={result.At-key.ArrivalUs} good={good} target={input.State.Target} action={input.State.Reason}");
                    if(lastAcceptedArrival!=0 && result.At-lastAcceptedArrival>maxSpan)
                    {
                        maxSpan=result.At-lastAcceptedArrival;
                        if(maxSpan>=85_000)
                            Console.WriteLine($"LEASE {key.Capture} elapsedUs={maxSpan} gapUs={key.ArrivalUs-lastAcceptedArrival} waitUs={last-key.ArrivalUs} processUs={result.At-last} accepted={result.Accepted}");
                    }
                    lastAcceptedArrival=result.Accepted ? key.ArrivalUs : 0;
#endif
#if !TCN_ENDURANCE
                    if(input.ConfirmationRequired)
                    {
                        step="lost";
                        throw new InvalidDataException("Target confirmation required");
                    }
#endif
#if TCN_ENDURANCE
                    initialAfter=input.Acquiring || input.WaitingForFreshFrame ? result.At : 0;
#else
                    initialAfter=!Ready && input.Acquiring ? result.At : 0;
#endif
                    if(!good || !key.Current(result.At)) guide.Lost();
                    if(!result.Accepted) continue;
                    Interlocked.CompareExchange(ref firstValid,result.At,0);
#if !TCN_ENDURANCE
                    if(Owner.Window is not Slice win || key.ArrivalUs<win.From || result.At>=win.Until) continue;
                    if(previous==0) previous=win.From;
                    Gap(result.At-previous);
                    previous=result.At;
                    age.Add(result.At-key.ArrivalUs);
#endif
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

        internal void Stop()
        {
            var path=Volatile.Read(ref input);
            if(Owner.Ending) path?.Guard();
            else if(path!=null) path.Stop();
            else Owner.Stop();
            end.Cancel();
        }

#if !TCN_ENDURANCE
        internal async Task<Work> Complete()
        {
            Stop();
            await worker;
            return completed ?? throw new InvalidDataException("Missing release");
        }
#endif
        public async ValueTask DisposeAsync()
        {
            Stop();
            try { await worker; }
            finally { watch.Join(); end.Dispose(); }
        }
    }
}
