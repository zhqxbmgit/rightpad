using System.Diagnostics;
#if !ARCHIVE_CHECK
using Rightpad.Face.GameCheck;
#endif
using Rightpad.Face.Binocular;
#if !ARCHIVE_CHECK
using Rightpad.Face.Camera;
#endif
using Rightpad.Face.Demonstration;
#if !ARCHIVE_CHECK
using CaptureProgram = Rightpad.Face.Camera.Program;
#endif

using Rightpad.Face.Tcn;

#if RETAIN_LESSON
using LocalSession = Rightpad.Face.PersonalFit.CaptureScope;
#else
using Rightpad.Face.TcnLibrary;
#endif
namespace Rightpad.Face.PersonalFit;

// The r4 acquisition and alignment contract. One instance for one stream.
internal sealed class LiveSource(bool lighting)
{
    private readonly record struct Anchor(double X, double Y, double Size)
    {
        internal static Anchor Of(Location location)
        {
            Pixel a = location.Right.A, b = location.Left.B;
            return new((a.X+b.X)/2,(a.Y+b.Y)/2,double.Hypot(a.X-b.X,a.Y-b.Y));
        }

        internal bool Near(Anchor other) => Size > 0 && Size >= .75*other.Size && other.Size >= .75*Size &&
            double.Hypot(X-other.X,Y-other.Y) <= .45*Math.Min(Size,other.Size);
    }

    private readonly EyeAlignment alignment=new();
    private Anchor? recent,origin;
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    private readonly object gate=new();
    private readonly float[] preview=new float[EyeCrop.Pair];
    private long high,source=-1,arrival,since,serial;
    private int stable,started;
    private Ticket accepted;
    private bool confirmed,ended;
    private LocalSession.Deliver? deliver;
#if TCN_FIXTURE
    internal bool Attached { get { lock(gate) return deliver!=null; } }
#endif
    private CancellationToken token;
#if RETAIN_LESSON
    internal CaptureScope? Retention {private get;set;}
#endif
    private static long Clock()=>LocalSession.NowUs();
    internal bool Empty
    {
        get { lock(gate) return ended && deliver==null && recent==null && origin==null &&
            accepted==default && alignment.Empty && preview.AsSpan().IndexOfAnyExcept(0f)<0; }
    }
    private void Lose()
    {
        if(stable>0)serial++;
        stable=0;
        accepted=default;
        recent=origin=null;
        Array.Clear(preview);
        alignment.Reset();
    }
    private bool Steady()=>!ended && !token.IsCancellationRequested && stable>=3 &&
        accepted.ArrivalUs-since>=250_000 && accepted.Current(Clock());
    internal bool Preview(Span<float> pixels,out long version)
    {
        lock(gate)
        {
            if(accepted!=default && !accepted.Current(Clock())) Lose();
            version=serial;
            bool ok=Steady();
            if(ok)preview.CopyTo(pixels);else pixels.Clear();
            return ok;
        }
    }
    internal bool Confirm(long version)
    {
        lock(gate)
        {
            if(confirmed || ended || !lighting && (version!=serial || !Steady()))return false;
            origin=recent;
            confirmed=true;
            Array.Clear(preview);
            alignment.Reset();
            return true;
        }
    }
    internal void Attach(LocalSession.Deliver target)
    {
        lock(gate)
        {
            if(ended || deliver!=null || !lighting && !confirmed)throw new InvalidOperationException();
            deliver=target;
        }
    }
    internal bool Crop(scoped HeldFrame frame,Mesh mesh,Span<float> pixels,out Location site)
    {
        lock(gate)
        {
            site=mesh.Eyes;
            if(ended || token.IsCancellationRequested){pixels.Clear();return false;}
#if RETAIN_LESSON
            bool success=alignment.Crop(frame,mesh,Clock(),pixels,out site,out _);
            if(success && confirmed && deliver!=null && !lighting)
                Retention?.Observe(frame,site,pixels);
            return success;
#else
            return alignment.Crop(frame,mesh,Clock(),pixels,out site,out _);
#endif
        }
    }
    internal void Receive(Ticket key,Location site,ReadOnlySpan<float> pair)
    {
        LocalSession.Deliver? target;
        bool valid;
        lock(gate)
        {
            long now=Clock();
            if(ended || token.IsCancellationRequested)return;
            valid=key.Run==1 && key.Capture>high && key.Source>source && key.ArrivalUs>arrival &&
                key.Current(now) && site.Key==key && site.Angle==EyeCrop.Angle && !site.MirroredPreview &&
                site.SingleFace && site.BothReliable && Contract.ValidImage(pair);
            high=Math.Max(key.Capture,high);
            source=Math.Max(key.Source,source);
            if(key.ArrivalUs<=now)arrival=Math.Max(key.ArrivalUs,arrival);
            var anchor=Anchor.Of(site);
            valid &= anchor.Size>0 && (!recent.HasValue || anchor.Near(recent.Value)) &&
                (!origin.HasValue || anchor.Near(origin.Value));
            if(!valid)
            {
                if(!confirmed)Lose();
                else alignment.Reset();
            }
            else
            {
                if(!confirmed)
                {
                    if(accepted!=default && !accepted.Current(now)){serial++;stable=0;}
                    if(stable++==0){since=key.ArrivalUs;origin=anchor;}
                    if(!lighting)pair.CopyTo(preview);
                }
                accepted=key;
                recent=anchor;
            }
            target=deliver;
        }
        target?.Invoke(key.Capture,key.ArrivalUs,key.Source,key.Slot,pair,valid);
    }

    internal Task Lights(LocalSession.Deliver target,CancellationToken stop)
    {
        if(!lighting)throw new InvalidOperationException();
        Attach(target);
        return Run(stop);
    }

    internal async Task Run(CancellationToken stop)
    {
        if(Interlocked.Exchange(ref started,1)!=0)throw new InvalidOperationException("Stream already used");
        token=stop;
        try
        {
            stop.ThrowIfCancellationRequested();
#if TCN_FIXTURE
            await Checks.Capture(this,lighting,stop);
#else
            await Device(stop);
#endif
            if(!stop.IsCancellationRequested)throw new IOException("Early exit");
        }
        finally
        {
            lock(gate){ended=true;deliver=null;Lose();high=arrival=0;source=-1;}
        }
    }

#if !ARCHIVE_CHECK
    internal delegate Task Publish(FrameBridge bridge,CancellationToken stop);

#if !TCN_FIXTURE
    private Task Device(CancellationToken stop)
    {
        if (!Host.Claimed || !Live.Authorized(lighting))
            throw new InvalidOperationException("No capture grant");
        return Stream((bridge,cancel) =>
        {
            cancel.ThrowIfCancellationRequested();
            var frames = new Frames(2160,raw:true,transport:bridge.Slots);
            return CaptureProgram.Capture("TailUhd60",CaptureProgram.TailCaptureLimit,frames,cancel,
                compare:true,requireClean:true);
        },stop,generated:false);
    }

#endif
    internal Task Stream(Publish publish, CancellationToken stop, bool generated = true)
    {
        if (generated == Host.Claimed) throw new InvalidOperationException("Source mismatch");
        string work = Path.Combine(Host.Scratch,generated ? "drawings" : lighting ? "lighting" : "teaching");
        Directory.CreateDirectory(work);
        if (new DirectoryInfo(work).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Working directory");
        return Locator.Run(Runtime,work,generated,stop,async locator =>
        {
            using var bridge = new FrameBridge(this);
            using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            Task pump = publish(bridge,end.Token);
            try
            {
                long last = 0;
                while (!stop.IsCancellationRequested && !pump.IsCompleted)
                {
                    if (await bridge.Take(locator,Receive,stop)) last = Stopwatch.GetTimestamp();
                    else
                    {
                        if (last != 0 && Stopwatch.GetElapsedTime(last).TotalSeconds >= 2.5)
                            throw new TimeoutException("Stalled source");
                        await Task.Delay(2);
                    }
                }
                if (!stop.IsCancellationRequested) throw new EndOfStreamException("Early source exit");
            }
            finally
            {
                end.Cancel();
                await pump;
                if(!bridge.Empty) throw new InvalidDataException("Frame cleanup");
            }
        });
    }
#endif
}
