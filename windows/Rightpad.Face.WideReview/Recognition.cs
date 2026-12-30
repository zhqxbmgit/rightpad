using System.Diagnostics;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.EyeActions;

// One source, one CPU stream, one session per explicit Start. The UI remains the
// only source of pulses. Stopping fences actions before waiting for either child.
internal sealed class Recognition : IDisposable
{
    private const string Runtime = @"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    private readonly Session session;
    private readonly Func<bool> desktop;
    private readonly CancellationTokenSource stop = new();
    private readonly object gate = new();
    private readonly TrackedCrop guide;
    internal BlinkGuard Blink=>guide.Guard!;
    internal bool PreparationEnded {get;private set;}
    private long firstInput;
    internal long Started=>First!=0?First:firstInput;
    internal readonly ProbeTrace Probe = new();
    private Tcn.Prediction? latest;
    private readonly Task worker;
    private readonly long opened = Time.Now;
    private long first, pulse;
    private (Request Request,long At)? clicked;
    private volatile string step = "model";
    private volatile string? fault;
    private volatile bool closing;
    internal bool Done => worker.IsCompleted;
    internal bool Closing => closing;
    internal string? Problem => fault;
    internal long First => Interlocked.Read(ref first);
    internal long Ended { get; private set; }
    internal int Confirmations { get; private set; }
    internal const long Limit = 300_000_000;
#if DESK_CHECK
    internal volatile bool Lose;
    private readonly byte[] drawing = Panel.Drawing;
    internal volatile bool Ambiguous;
    internal int OffsetNext;
    private const bool Pattern = true;
#else
    private const bool Pattern = false;
#endif

    internal Recognition(Session session, Neural model, Func<bool> desktop)
    {
        this.session = session;
        guide=new TrackedCrop{Guard=new BlinkGuard(session)};
        this.desktop = desktop;
        pulse = opened;
        worker = Task.Run(() => Produce(model));
    }

    internal void Pulse() => Interlocked.Exchange(ref pulse, Time.Now);

    internal void Confirm(Request shown)
    {
        lock (gate)
        {
            if (!closing && clicked == null && session.Read().Confirmation == shown)
                clicked = (shown,Time.Now);
        }
    }

    // Do not confirm using the image last displayed by WPF. Match the click to
    // the next fresh frame of the same continuously observed candidate.
    private bool AcceptClick(Tracking cpu, Ticket key, bool good)
    {
        lock (gate)
        {
            if (clicked is not { } click) return false;
            long now = Time.Now;
            if (closing || !good || !key.Current(now) || now - click.At >= Ticket.Deadline ||
                session.Read().Confirmation != click.Request) clicked = null;
            else if (key.ArrivalUs <= click.At) return true;
            else
            {
                clicked = null;
                if (cpu.Confirm(click.Request,click.At,key)) Confirmations++;
            }
            return false;
        }
    }

    internal void Close(string? reason = null)
    {
        lock (gate)
        {
            if (closing) return;
            closing = true;
            Ended = Time.Now;
            fault = reason;
            clicked = null;
            session.Dispose();
        }
        stop.Cancel();
    }

    private void Guard(object? _)
    {
        try
        {
            if (closing) return;
            long now = Time.Now, start = First;
            var v = session.Read();
            if (v.Phase == Phase.Faulted) Close(v.Reason.ToString());
            else if (!desktop()) Close("desktop");
            else if (now - Interlocked.Read(ref pulse) > 2_500_000) Close("Heartbeat");
            else if (start == 0 && now - opened > 30_000_000) Close(step);
            else if (start > 0 && now - start >= Limit) Close();
        }
        catch { Close("worker"); }
    }

    private async Task Produce(Neural model)
    {
        var token = stop.Token;
        using var watch = new System.Threading.Timer(Guard,null,0,100);
        try
        {
            token.ThrowIfCancellationRequested();
            if (!desktop()) { Close("desktop"); return; }
            Tcn.Phase Decide(ReadOnlySpan<float> input,long at)
            {
                var decision=model.Predict(input,at);
                latest=decision;
                return decision.Phase;
            }
            using var cpu = new Tracking(session,Decide,model.Reset,()=>Time.Now);
            token.ThrowIfCancellationRequested();
            step = "locator";
            await Locator.Run(Runtime,Program.Scratch,Pattern,token,async locator =>
            {
                using var bridge = new FrameBridge();
                token.ThrowIfCancellationRequested();
                step = "camera";
                using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
#if DESK_CHECK
                Task pump = Task.Factory.StartNew(() => Generate(bridge,source.Token),CancellationToken.None,
                    TaskCreationOptions.LongRunning,TaskScheduler.Default);
#else
                Task pump = Camera.Program.Capture("TailUhd60",Camera.Program.TailCaptureLimit,
                    new Camera.Frames(2160,raw:true,transport:bridge.Slots),source.Token,
                    compare:true,requireClean:true);
#endif
                try
                {
                    await Consume(bridge,locator,cpu,pump,token);
                    if (!closing) Close("camera");
                }
                catch { Close(step); throw; }
                finally
                {
                    source.Cancel();
                    step = "release";
                    await pump;
                    if (!bridge.Empty) throw new InvalidDataException("Buffers");
                }
            });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested && step != "release") { }
        catch (Exception e)
        {
#if DESK_CHECK
            Console.WriteLine($"CHECK fault {step} {e}");
#else
            _ = e;
#endif
            if (step == "release") fault = step;
            Close(step);
        }
        finally
        {
            latest=null;
            guide.Clear();
            Probe.Clear();
            Demonstration.LocalWorker.Forget();
            if (!closing) Close("worker");
        }
    }

    private async Task Consume(FrameBridge bridge, Locator locator, Tracking cpu, Task pump, CancellationToken token)
    {
        var reduced = new byte[FrameBridge.Reduced];
        var rotation = new PixelKernel();
        var pair = new float[EyeCrop.Pair];
        long last = Time.Now, initialAfter = 0, firstGood = 0, previousGood = 0;
        int stable = 0;
        while (!token.IsCancellationRequested && !pump.IsCompleted)
        {
            if (!bridge.Slots.Take(out var raw,out long at))
            {
                if (Time.Now-last > (First == 0 ? 14_000_000 : Session.Progress)) throw new TimeoutException();
                await bridge.Slots.WaitNext().ConfigureAwait(false);
                continue;
            }
            bool processed = false;
            try
            {
                last = Time.Now;
                var key = bridge.Held(raw.Span,at,out bool fresh);
                if (token.IsCancellationRequested) break;
                var work=cpu.Begin();
                if (First != 0)
                {
                    var (v,barrier) = session.ForCapture();
                    if (v.Phase == Phase.Paused) { guide.Lost(); continue; }
                    if (v.Phase != Phase.Running) { Close(v.Reason.ToString()); break; }
                    if (!work.Running || work.Version!=v.Version || key.ArrivalUs <= Math.Max(barrier,initialAfter)) continue;
                }
                step = "eyes";
                processed = true;
                var fault=fresh?Loss.Stale:Loss.SourceGap;
                byte[]? view=null;
                Mesh mesh=default;
                Position spot=default;
                if(fresh && key.Current(last))
                {
                    PixelKernel.Reduce(raw.Span,reduced);
                    var upright=rotation.Rotate(reduced);
                    if(key.Current(Time.Now) && !token.IsCancellationRequested)
                    {
                        mesh=await locator.Ask(key,at,upright);
                        if(bridge.Slots.HeldSlot(key.Capture,at,raw.Span)!=key.Slot)
                            throw new InvalidDataException("Slot");
                        view=upright;
#if DESK_CHECK
                        if(Interlocked.Exchange(ref OffsetNext,0)==1)
                        {
                            var e=mesh.Eyes;
                            double delta=(e.Left.B.X-e.Right.A.X)*.22;
                            Corners Offset(Corners c)=>new(new(c.A.X,c.A.Y+delta),new(c.B.X,c.B.Y+delta));
                            mesh=mesh with {Eyes=e with {Left=Offset(e.Left),Right=Offset(e.Right)}};
                        }
#endif
                        fault=guide.Read(new HeldFrame(key,raw.Span,false),fresh,mesh,pair,out spot);
                    }
                }
                if(token.IsCancellationRequested) break;
#if DESK_CHECK
                if(fault==Loss.None && Panel.PathCheck is { } check)
                    check.VerifyCrop(new HeldFrame(key,raw.Span,false),mesh,pair);
                if(Lose) fault=Loss.Crop;
                if(Ambiguous) fault=Loss.Ambiguous;
#endif
                bool good=fault==Loss.None;
                Probe.Arrival(fresh,view!=null,mesh.Eyes,good,mesh.Support!=null,fault);
                if(firstInput==0)firstInput=key.ArrivalUs;
                if(First==0 && key.ArrivalUs-firstInput>=8_000_000)
                {
                    PreparationEnded=true;
                    Close();
                    break;
                }
                if (First == 0)
                {
                    // The same preparation sequence as the endurance run. Device and
                    // locator startup do not spend the action session's progress lease.
                    if (!good || !key.Current(Time.Now)) { stable = 0; guide.Lost(); continue; }
                    if (stable == 0 || key.ArrivalUs - previousGood >= Ticket.Deadline)
                    {
                        stable = 0;
                        firstGood = key.ArrivalUs;
                    }
                    previousGood = key.ArrivalUs;
                    if (++stable < 3 || previousGood - firstGood < 250_000) continue;
                    lock (gate)
                    {
                        if (closing) break;
                        if (!session.Resume(session.Read().Version)) throw new InvalidOperationException();
                        Interlocked.Exchange(ref first,Time.Now);
                    }
                    continue;
                }
                var prior=session.Summary();
                latest=null;
                cpu.End(work,key,spot,fault,pair);
                bool pending=AcceptClick(cpu,key,good);
                long now=Time.Now;
                var current=session.Read();
                if(!good || !key.Current(now)) guide.Lost();
                initialAfter=pending || current is {Target:0,NeedConfirmation:false}?now:0;
                var after=session.Summary();
                Probe.Sample(session,key.ArrivalUs,prior,after,latest?.Phase,work.Version,current.Target==0);
                if(after.Frames>prior.Frames)
                {
                    if(!good || latest is not { } value || view==null) throw new InvalidDataException("Trace alignment");
                    var scores=value.Baseline;
                    Probe.Accept(key,guide.Site,mesh.Eyes,locator.Lids,view,pair,
                        ((int)value.Phase,scores.None,scores.Left,scores.Right,scores.Relax),prior,after);
#if DESK_CHECK
                    Panel.PathCheck?.Observe(work.Version,key,pair);
#endif
                }
                latest=null;
            }
            finally
            {
                if (processed) { Array.Clear(pair); rotation.Clear(); Array.Clear(reduced); }
                bridge.Slots.Release(at);
            }
        }
    }

#if DESK_CHECK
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
            var frame = Panel.PathCheck?.Current ?? drawing;
            frame[0]=(byte)(n&1);
            bridge.Slots.PublishFixture(frame,stamp,
                slot=>bridge.Slots.Metadata(slot,n,stamp,source,packet,null));

        }
    }
#endif
    public void Dispose()
    {
        Close();
        worker.GetAwaiter().GetResult();
        stop.Dispose();
    }
}
