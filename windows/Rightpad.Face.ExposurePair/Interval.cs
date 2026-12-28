using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using Study=Rightpad.Face.JointStudy.JointStudy;

namespace Rightpad.Face.ExposurePair;

// Fixed, unenhanced samples for local inspection, never part of the summary.
// Both eyes use the same 168x84 native-pixel aperture and the same instant.
internal sealed class Detail : IDisposable
{
    internal const int Width=168,Height=84;
    internal readonly byte[] Left=new byte[Width*Height*4],Right=new byte[Width*Height*4];

    internal static Detail? Extract(ReadOnlySpan<byte> raw,Sites sites)
    {
        if(raw.Length!=Study.Bytes || sites.Left is not {} l || sites.Right is not {} r ||
           !double.IsFinite(sites.Dx+sites.Dy) || Math.Abs(sites.Dx*sites.Dx+sites.Dy*sites.Dy-1)>.00001 ||
           sites.Dx<=0 || l.X<=r.X) return null;
        var pair=new Detail();
        if(Copy(raw,l,sites.Dx,sites.Dy,pair.Left) && Copy(raw,r,sites.Dx,sites.Dy,pair.Right)) return pair;
        pair.Dispose();
        return null;
    }

    private static bool Copy(ReadOnlySpan<byte> raw,EyeSite s,double dx,double dy,byte[] pixels)
    {
        if(!(s.Width is >=80 and <=384) || !double.IsFinite(s.X+s.Y)) return false;
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            double u=x-(Width-1)*.5,v=y-(Height-1)*.5;
            int px=(int)Math.Round(s.X+u*dx-v*dy,MidpointRounding.AwayFromZero);
            int py=(int)Math.Round(s.Y+u*dy+v*dx,MidpointRounding.AwayFromZero);
            if((uint)px>=3840 || (uint)py>=2160) return false;
            int at=(y*Width+x)*4;
            raw.Slice((py*3840+px)*4,3).CopyTo(pixels.AsSpan(at));
            pixels[at+3]=255;
        }
        return true;
    }

    public void Dispose() { Array.Clear(Left);Array.Clear(Right); }
}

internal sealed record Result(Settings Profile,Report Data,Detail? Image) : IDisposable
{
    internal PairStats Quality=>Data.Eyes.Quality;
    internal SignalStats Paths=>Data.Eyes.Signals;
    public void Dispose()=>Image?.Dispose();
}

// The two legs have independent clocks, controls, counters, warmup and anchors.
// The producer supplies matching positions on an unmirrored UHD pixel lease.
internal sealed class Interval : IDisposable
{
    private readonly Study study;
    private readonly Func<long> now;
    private readonly Settings target;
    private readonly long start;
    private long last=-1,lastPoll=-1,lastReturn=-1,lastNumber;
    private int polls;
    private bool closed,attempted;
    private Detail? detail;

    internal Interval(StreamMode mode,Settings profile,long origin,Func<long> clock)
    {
        if(!profile.Complete || !RateStudy.Matches(60,mode.Width,mode.Height,mode.Numerator,mode.Denominator))
            throw new InvalidDataException("Not a confirmed UHD60 profile");
        start=origin;now=clock;
        target=profile;
        study=new(mode,start,clock,true,60);
    }

    internal void Poll(PollResult p)
    {
        try
        {
            if(closed || p.Stage!=60 || p.StartedUs<start || p.StartedUs<last ||
                p.CompletedUs-p.StartedUs is <0 or >=250000 ||
                p.CompletedUs>=start+Study.Warmup+Study.NightDuration ||
                lastPoll>=0 && p.StartedUs-lastPoll<1000000)
                throw new InvalidDataException("Stale or crossing poll");
            target.Verify(p.Controls);
            if(p.StartedUs>=start+Study.Warmup)
            {
                long bucket=start+Study.Warmup+polls*1000000L;
                if(p.StartedUs<bucket || p.CompletedUs>=bucket+1000000)
                    throw new InvalidDataException("Unconfirmed second");
                polls++;
            }
            var bytes=Readings.Pack(p);
            try { study.Poll(bytes); }
            finally { Array.Clear(bytes); }
            lastPoll=p.StartedUs;
            lastReturn=p.CompletedUs;
        }
        catch { Dispose();throw; }
    }

    internal void Feed(FrameKey key,FrameInfo info,ReadOnlySpan<byte> raw,Request? request)
    {
        try
        {
            if(closed || key.Number!=lastNumber+1 || key.ArrivalUs<lastReturn ||
                key.ArrivalUs-(last<0?start:last)>250000)
                throw new InvalidDataException("Interrupted stream");
            last=key.ArrivalUs;lastNumber=key.Number;
            var bytes=Readings.Pack(key,info);
            ExposureSlot? slot;
            try { slot=study.Capture(key,bytes,raw,request.HasValue); }
            finally { Array.Clear(bytes); }
            if(slot is not {} frame || request is not {} sample) return;
            study.Observe(frame,sample,raw);
            // A predetermined midpoint, never choose a crop by either method's success.
            long offset=last-start-Study.Warmup-Study.NightDuration/2;
            if(!attempted && offset is >=0 and <100000 && frame.Fresh &&
                sample.Found && sample.Sites.ReceivedUs-last<100000 && now()-last<100000)
            {
                attempted=true;
                detail=Detail.Extract(raw,sample.Sites);
            }
        }
        catch { Dispose();throw; }
    }

    internal Result End(long stop,long released,bool clean)
    {
        try
        {
            if(closed || polls!=4) throw new InvalidDataException("Missing control confirmation");
            var data=study.Complete(stop,released,clean);
            if(data.Frame.Polls!=4 || data.Rate.FreshFrames<2 || data.Rate.FreshFrames!=data.Light.Count)
                throw new InvalidDataException("Incomplete interval");
            var result=new Result(target,data,data.Eyes.Quality.Comparable?detail:null);
            if(result.Image!=null) detail=null;
            return result;
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        closed=true;
        study.Dispose();
        detail?.Dispose();detail=null;
    }
}
