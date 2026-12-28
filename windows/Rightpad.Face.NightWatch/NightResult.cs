using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using Rightpad.Face.JointWatch;

namespace Rightpad.Face.NightStudy;

// No F, action detection, output or frame history in the observation build.
internal readonly record struct MethodRow(int Left,int Right,int Both,int Four,double LongestMs);
internal readonly record struct MethodStats(int Count,MethodRow Original,MethodRow C);
internal readonly record struct StageResult(RateReport Rate,ExposureStats Exposure,LimitStats Limit,
    ControlExposure LastControl,int Polls,RangeStats Light,PairStats Eyes,MethodStats Methods)
{
    internal int Fps=>Rate.RequestedFps;
}
internal readonly record struct Results(StageResult Fast,StageResult Middle,StageResult Slow)
{
    internal StageResult this[int index]=>index switch
    {
        0=>Fast,1=>Middle,2=>Slow,_=>throw new ArgumentOutOfRangeException(nameof(index))
    };
}

internal sealed class NightSegment : IDisposable
{
    private readonly Limits limits=new();
    private readonly ControlExposure[] controls=new ControlExposure[4];
    private int polls,at6400;
    internal WatchFeed Feed {get;}
    internal int Fps {get;}

    internal NightSegment(int fps,Func<long> clock)
    {
        if(fps is not (60 or 50 or 30)) throw new ArgumentOutOfRangeException(nameof(fps));
        Fps=fps;
        Feed=new(clock,fps,Sample,c=>controls[polls++]=c);
    }

    private void Sample(FrameExposure m,double ms)
    {
        limits.Add(m,ms);
        if(m.Iso==6400) at6400++;
    }

    internal StageResult Finish(long stopped)
    {
        var report=Feed.Finish(stopped);
        var rate=report.Rate;
        var exposure=report.Frame;
        var limit=limits.Read(rate,controls.AsSpan(0,polls));
        var eyes=report.Eyes;
        var signal=eyes.Signals;
        if(rate.RequestedFps!=Fps || rate.FreshFrames<2 || rate.FreshFrames!=report.Light.Count ||
            limit.Paired!=exposure.BothReported || limit.OverPeriod!=exposure.OverPeriod ||
            polls!=exposure.Polls || (polls!=0 && controls[polls-1]!=exposure.Last) ||
            signal.Pair.Count!=(eyes.Quality.Comparable?eyes.Quality.Count:0))
            throw new InvalidDataException("night interval counts");
        static MethodRow Row(SignalPath l,SignalPath r,SignalPath pair)=>
            new(l.Count,r.Count,pair.Count,pair.Four,pair.LongestMs);
        var methods=new MethodStats(signal.Pair.Count,Row(signal.Left.Band,signal.Right.Band,signal.Pair.Band),
            Row(signal.Left.C,signal.Right.C,signal.Pair.C));
        var metadata=new ExposureStats(exposure.Time,exposure.Iso,exposure.Analog,exposure.Digital,
            exposure.OverPeriod,at6400);
        return new(rate,metadata,limit,exposure.Last,polls,report.Light,eyes.Quality,methods);
    }

    public void Dispose()
    {
        Feed.Dispose();
        limits.Clear();
        Array.Clear(controls);
        polls=at6400=0;
    }
}
