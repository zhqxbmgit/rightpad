extern alias capture;
using System.Diagnostics;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using Rightpad.Face.ExposurePair;
using Study=Rightpad.Face.JointStudy.JointStudy;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.JointWatch;

internal readonly record struct ReplyTimes(long Received,long WithSource,long Timely)
{
    internal static bool Recent(long at,long now)=>at>0 && at<=now && now-at<Stopwatch.Frequency;
}

// The transport owns three native slots. Only the associated numbers, never a
// pixel reference, survive a callback. Source delivery can overtake inference.
internal sealed class WatchFeed : IDisposable
{
    private readonly object gate=new();
    private readonly Func<long> clock;
    private readonly ExposureSlot?[] ring=new ExposureSlot?[3];
    private readonly N.PersonalIngress ingress;
    private readonly int nightFps,fps;
    private readonly Action<FrameExposure,double>? onFresh;
    private readonly Action<ControlExposure>? onControl;
    private StreamMode? mode;
    private Study? study;
    private Eyes? eyes;
    private int breaks;
    private Detail? picture;
    internal Detail? TakePicture() { var d=picture;picture=null;return d; }
    private long lastAt,lastSource=-1,lastReceipt,lastWithSource,lastTimely,requestBase=-1,originUs,endUs,lastCapture;
    private bool closed;
    internal N.PersonalIngress Ingress=>ingress;
    internal ReplyTimes Replies=>new(Interlocked.Read(ref lastReceipt),
        Interlocked.Read(ref lastWithSource),Interlocked.Read(ref lastTimely));

    internal static long Us(long ticks)
    {
        if(ticks<0) throw new InvalidDataException("negative clock");
        long hz=Stopwatch.Frequency;
        return checked(ticks/hz*1_000_000L + ticks%hz*1_000_000L/hz);
    }

    internal WatchFeed(Func<long> clock,int nightFps=0,Action<FrameExposure,double>? onFresh=null,
        Action<ControlExposure>? onControl=null)
    {
        if(nightFps is not (0 or 60 or 50 or 30) || (nightFps==0)!=(onFresh==null) ||
            (nightFps==0)!=(onControl==null)) throw new InvalidDataException("night feed configuration");
        this.nightFps=nightFps;
        fps=nightFps==0?60:nightFps;
        this.onFresh=onFresh;
        this.onControl=onControl;
        this.clock=clock;
        ingress=new(_=>throw new InvalidOperationException("no sample path"),markGaps:true,
            diagnoseSites:true,observer:Receive,telemetry:Source,nightFps:nightFps);
    }
    internal bool Preview(byte[] buffer,out long at)
    {
        at=0;
        if(buffer.Length!=640*360*4 || !ingress.Preview.Take(buffer)) return false;
        at=ingress.Preview.Displayed;
        return true;
    }
    internal bool Confirm(out long origin)
    {
        lock(gate)
        {
            origin=clock();
            if(closed || study!=null || mode is not {} m || !ingress.Preview.Confirm(origin)) return false;
            originUs=Us(origin);
            endUs=checked(originUs+Study.Warmup+(nightFps==0?Study.Duration:Study.NightDuration));
            study=new(m,originUs,()=>Us(clock()),asynchronous:true,nightFps:nightFps);
            eyes=new Eyes(originUs+Study.Warmup,endUs,()=>Us(clock()),true);
            ingress.Trace!.Mark(capture::Rightpad.Face.Camera.JointStage.Confirmed);
            return true;
        }
    }

    // Called only between verification of the native write ticket and publish.
    // A poll is an independent control reading; it must never fill a frame field.
    private void Source(int slot,long number,long at,long source,byte[] packed,byte[]? poll,ReadOnlySpan<byte> raw)
    {
        var key=new FrameKey(fps,number,Us(at));
        var info=Readings.Unpack(key,packed);
        var m=info.Mode;
        lock(gate)
        {
            long now=Us(clock());
            if(closed || slot is <0 or >2 || raw.Length!=Study.Bytes || number!=lastCapture+1 ||
                at<=lastAt || key.ArrivalUs>now || source< -1 || source!=(info.SourceTicks??-1) ||
                source>=0 && source<lastSource || mode.HasValue && m!=mode ||
                !RateStudy.Matches(fps,m.Width,m.Height,m.Numerator,m.Denominator))
                throw new InvalidDataException("source clock or format");
            mode=m;
            if(source>=0) lastSource=source;
            lastAt=at;lastCapture=number;
            ring[slot]=null;
            PollResult? reading=null;
            if(poll!=null)
            {
                var p=Readings.UnpackPoll(poll);
                if(p.Stage!=fps || p.StartedUs<key.ArrivalUs || p.CompletedUs<p.StartedUs || p.CompletedUs>now)
                    throw new InvalidDataException("control timing");
                reading=p;
            }
            if(study==null || key.ArrivalUs<originUs || key.ArrivalUs>=endUs) return;
            if(poll!=null) study.Poll(poll);
            ring[slot]=study.Capture(key,packed,raw);
            if(reading is {} valid && valid.StartedUs>=originUs+Study.Warmup && valid.CompletedUs<endUs)
                onControl?.Invoke(valid.Controls);
            if(ring[slot] is { Fresh:true } sample)
                onFresh?.Invoke(sample.Exposure,1000d*m.Denominator/m.Numerator);
        }
    }

    private bool Receive(N.PersonalReading p,N.UhdSlots slots,ReadOnlySpan<byte> raw)
    {
        int slot=slots.HeldSlot(p.Capture,p.At,raw);
        long received=clock();
        var key=new FrameKey(fps,p.Capture,Us(p.At));
        lock(gate)
        {
            if(closed || study==null || p.At<=ingress.Preview.Confirmed || p.At>received ||
                ingress.Preview.Angle!=-22 || p.Number<=0)
                throw new InvalidDataException("request clock");
            if(key.ArrivalUs<originUs+Study.Warmup || key.ArrivalUs>=endUs) return true;
            if(ring[slot] is not {} frame || frame.Key!=key)
                throw new InvalidDataException("different native slot");
            ring[slot]=null;
            if(requestBase<0) requestBase=p.Number-1;
            Sites sites=new(key,Us(received),null,null,1,0);
            if(!p.Missing && !p.NoSites)
            {
                var l=p.L.Site;var r=p.R.Site;
                double x=l.X-r.X,y=l.Y-r.Y,d=Math.Sqrt(x*x+y*y);
                if(!l.Valid || !r.Valid || d<=0) throw new InvalidDataException("pair geometry");
                sites=new(key,Us(received),new(l.X,l.Y,l.Width),new(r.X,r.Y,r.Width),x/d,y/d);
            }
            // Feed each valid lease once to the common Eyes accumulator. A middle
            // frame can be displayed only if this very request advanced its count.
            if(frame.Breaks!=breaks) { eyes!.Break();breaks=frame.Breaks; }
            long offset=key.ArrivalUs-originUs-Study.Warmup-Study.NightDuration/2;
            bool middle=picture==null && offset is >=0 and <250000;
            int before=middle?eyes!.Read().Quality.Count:0;
            eyes!.Observe(frame.Key,new Request(p.Number-requestBase,sites,!p.Missing),frame.Fresh,frame.Exposure,raw);
            if(middle && eyes.Read().Quality.Count==before+1)
                picture=Detail.Extract(raw,sites);
            long complete=clock();
            if(complete<received) throw new InvalidDataException("clock regression");
            if(Us(received)<endUs)
            {
                Interlocked.Exchange(ref lastReceipt,received);
                if(frame.Fresh)
                {
                    Interlocked.Exchange(ref lastWithSource,received);
                    if(Us(complete)<endUs && Us(complete)-key.ArrivalUs<100_000)
                        Interlocked.Exchange(ref lastTimely,complete);
                }
            }
            return true;
        }
    }

    internal Report Finish(long stopped)
    {
        lock(gate)
        {
            try
            {
                long released=clock();
                if(closed || study==null || !ReplyTimes.Recent(lastTimely,stopped))
                    throw new InvalidDataException("last response");
                if(eyes==null || eyes.LastWork>Us(released)) throw new InvalidDataException("eye release");
                var measurement=eyes.Read();
                return study.Complete(Us(stopped),Us(released),true) with { Eyes=measurement };
            }
            finally { CloseFeed(); }
        }
    }
    public void Dispose() { CloseFeed();picture?.Dispose();picture=null; }
    private void CloseFeed()
    {
        lock(gate)
        {
            if(closed) return;
            closed=true;study?.Dispose();study=null;eyes?.Clear();eyes=null;mode=null;
            Array.Clear(ring);ingress.Preview.Clear();
            Interlocked.Exchange(ref lastReceipt,0);
            Interlocked.Exchange(ref lastWithSource,0);
            Interlocked.Exchange(ref lastTimely,0);
        }
    }
}
