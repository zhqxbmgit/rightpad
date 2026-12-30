using System.Diagnostics;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.Portable;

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
    private readonly SameFrame guide = new();
    private readonly Task worker;
    private readonly long opened = Time.Now;
    private long first, pulse;
    private volatile SingleRecovery? active;
    private int queries, missing, rejected;
    internal bool Confirm(ConfirmationNotice notice) =>
        !closing && active is {} lane && notice.Release(lane);

    // A failed query, an invalidated action cycle, and an interruption of a
    // locked target have different denominators. Never count a pause as loss.
    internal string Report(RecoveryInfo r,int notices) => string.Join(' ',
        string.Join(',',queries,missing,rejected,r.Episodes,r.Failures,r.Automatic,
            r.Manual,r.Confirmed,r.Requests,notices,r.MaxRecoveryUs/1000),
        string.Join(',',r.ByEpisode),string.Join(',',r.ByReason),string.Join(',',r.ManualCauses));
    private volatile string step = "model";
    private volatile string? fault;
    private volatile bool closing;
    internal bool Done => worker.IsCompleted;
    internal bool Closing => closing;
    internal string? Problem => fault;
    internal long First => Interlocked.Read(ref first);
    internal long Ended { get; private set; }
    internal const long Limit = 300_000_000;
#if DESK_CHECK
    internal volatile Intent Pose;
    internal volatile bool Lose, Reject;
    private readonly byte[] drawing = Panel.Drawing;
    private const bool Pattern = true;
#else
    private const bool Pattern = false;
#endif

    internal Recognition(Session session, Func<bool> desktop)
    {
        this.session = session;
        this.desktop = desktop;
        pulse = opened;
        worker = Task.Run(Produce);
    }

    internal void Pulse() => Interlocked.Exchange(ref pulse, Time.Now);

    internal void Close(string? reason = null)
    {
        lock (gate)
        {
            if (closing) return;
            closing = true;
            Ended = Time.Now;
            fault = reason;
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

    private async Task Produce()
    {
        var token = stop.Token;
        using var watch = new System.Threading.Timer(Guard,null,0,100);
        try
        {
            token.ThrowIfCancellationRequested();
            if (!desktop()) { Close("desktop"); return; }
            using var cpu = new OnsetModel(Program.Store());
            token.ThrowIfCancellationRequested();
#if DESK_CHECK
            Tcn.Phase Predict(ReadOnlySpan<float> pixels,long at)
            {
                if (Panel.PathCheck is {} path)
                {
                    path.Observe(at,pixels);
                    return cpu.Predict(pixels,at);
                }
                // Only in the isolated generated-model check, after real
                // CPU location and crop have been admitted by SingleRecovery.
                var side=Pose;
                Span<float> test=stackalloc float[EyeCrop.Pair];
                for (int j=0;j<test.Length;j++) test[j]=((at+j)%19-9)*.125f;
                test[0]=side==Left?1:-1;
                test[EyeCrop.Size]=side==Right?1:-1;
                return cpu.Predict(test,at);
            }
            PhaseReader predict=Predict;
#else
            PhaseReader predict=cpu.Predict;
#endif
            using var lane=new SingleRecovery(session,predict,cpu.Reset,()=>Time.Now);
            active=lane;
            token.ThrowIfCancellationRequested();
            step = "locator";
            await Locator.Run(Runtime,Program.Scratch,Pattern,token,async locator =>
            {
                using var bridge = new FrameBridge(guide);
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
                    await Consume(bridge,locator,lane,pump,token);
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
            active=null;
            guide.Clear();
            Demonstration.LocalWorker.Forget();
            if (!closing) Close("worker");
        }
    }

    private async Task Consume(FrameBridge bridge, Locator locator, SingleRecovery lane, Task pump, CancellationToken token)
    {
        var reduced = new byte[FrameBridge.Reduced];
        var rotation = new PixelKernel();
        var pair = new float[EyeCrop.Pair];
        long last = Time.Now, firstGood = 0, previousGood = 0;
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
                bool preparing = First == 0;
                var work = lane.Begin();
                if (!preparing)
                {
                    if (!work.Running || key.ArrivalUs <= work.Barrier) continue;
                }
                step = "eyes";
                processed = true;
                Mesh mesh = new(new(key,-22,false,false,false,default,default),null);
                bool asked = false;
                if (fresh && key.Current(last))
                {
                    PixelKernel.Reduce(raw.Span,reduced);
                    var upright = rotation.Rotate(reduced);
                    if (key.Current(Time.Now) && !token.IsCancellationRequested)
                    {
                        mesh = await locator.Ask(key,at,upright);
                        asked = true;
                        if (bridge.Slots.HeldSlot(key.Capture,at,raw.Span) != key.Slot)
                            throw new InvalidDataException("Slot");
                    }
                }
                if (token.IsCancellationRequested) break;
                if (preparing)
                {
                    bool good = asked && key.Current(Time.Now) &&
                        guide.Crop(new HeldFrame(key,raw.Span,false),mesh,pair,out _);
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
                if (asked)
                {
#if DESK_CHECK
                    if (Lose || Reject) mesh = new(new(key,-22,false,Reject,false,default,default),null);
#endif
                    queries++;
                    if (!mesh.Eyes.SingleFace) missing++;
                    else if (!mesh.Eyes.BothReliable) rejected++;
                }
                lane.Complete(work,new HeldFrame(key,raw.Span,false),fresh,mesh);
#if DESK_CHECK
                if (!lane.Empty) throw new InvalidDataException("Crop retained");
#endif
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
