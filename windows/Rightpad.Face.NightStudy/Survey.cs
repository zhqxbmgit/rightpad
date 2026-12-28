using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightStudy;

// The offline driver supplies a receipt and a simulated completion time. Pixels
// and any positions belong to the same packet, borrowed only until Accept returns.
internal readonly record struct Located(Sites Sites,long CompletedUs);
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

// Comparison owns the stream validation, fixed intervals, eye coverage and
// release decisions. No new format, camera access, model or persistent sink.
internal sealed class Survey : IDisposable
{
    private readonly Comparison comparison=new();
    private readonly List<Segment> stages=[];
    private Segment? current;
    private bool closed;
    private Segment Active=>current??throw new InvalidOperationException("inactive observation");

    internal void Begin(int fps,StreamMode mode,long startUs)
    {
        try
        {
            comparison.Start(fps,mode,startUs);
            current=new Segment(mode,startUs);
            stages.Add(current);
        }
        catch { Dispose();throw; }
    }

    internal void Poll(byte[] payload)
    {
        try
        {
            var poll=Readings.UnpackPoll(payload);
            Active.CheckPoll(poll);
            comparison.Poll(poll);
        }
        catch { Dispose();throw; }
    }

    internal void Accept(FrameKey key,byte[] packet,ReadOnlySpan<byte> raw,Located? delivery)
    {
        try
        {
            var frame=Readings.Unpack(key,packet);
            var sites=Active.Validate(key,delivery);
            comparison.Accept(key,frame,raw,sites);
            Active.Measure(key,frame,raw,sites);
        }
        catch { Dispose();throw; }
    }

    internal void End(long stopUs,long releasedUs,bool clean)
    {
        try
        {
            Active.CheckEnd(releasedUs);
            comparison.End(stopUs,releasedUs,clean);
            current=null;
        }
        catch { Dispose();throw; }
    }

    internal Results Complete()
    {
        StudyRow[] rows=[];
        try
        {
            if(closed || stages.Count!=3 || current!=null || (rows=comparison.Complete()).Length!=3)
                throw new InvalidOperationException("incomplete comparison");
            return new(stages[0].Read(rows[0]),stages[1].Read(rows[1]),stages[2].Read(rows[2]));
        }
        finally
        {
            foreach(var row in rows) Array.Clear(row.Polls);
            Dispose();
        }
    }
    public void Dispose()
    {
        if(closed) return;
        closed=true;
        comparison.Dispose();
        foreach(var stage in stages) stage.Clear();
        stages.Clear();
        current=null;
    }

    private sealed class Segment(StreamMode mode,long start)
    {
        private readonly long begin=checked(start+Interval.Warmup),end=checked(start+Interval.Warmup+Interval.Duration);
        private readonly Methods methods=new();
        private readonly Limits limits=new();
        private long number,arrival,stamp=-1,lastReceipt=-1,lastComplete=-1;
        private long? pollStart,pollEnd;
        private bool previousFresh;
        private int fresh;

        internal void CheckEnd(long releasedUs)
        {
            if(lastComplete>releasedUs || pollEnd>releasedUs)
                throw new InvalidDataException("work after release");
        }

        internal void CheckPoll(PollResult poll)
        {
            if(poll.StartedUs<start || poll.StartedUs>=end || poll.StartedUs<pollEnd ||
                poll.StartedUs-pollStart<1_000_000) throw new InvalidDataException("control timing");
            pollStart=poll.StartedUs;
            pollEnd=poll.CompletedUs;
        }

        internal Sites? Validate(FrameKey key,Located? delivery)
        {
            if(delivery is not {} item) return null;
            var sites=item.Sites;
            if(sites.Key!=key || sites.ReceivedUs<key.ArrivalUs || sites.ReceivedUs<=lastReceipt ||
                item.CompletedUs<sites.ReceivedUs || item.CompletedUs<=lastComplete)
                throw new InvalidDataException("eye ticket or clock");
            lastReceipt=sites.ReceivedUs;
            lastComplete=item.CompletedUs;
            // A late reply breaks continuity. Never reassign it to a newer frame.
            if(lastComplete>=end || lastComplete-key.ArrivalUs>=100_000)
                return sites with { Left=null,Right=null };
            return sites;
        }

        internal void Measure(FrameKey key,FrameInfo frame,ReadOnlySpan<byte> pixels,Sites? sites)
        {
            long at=key.ArrivalUs;
            bool usable=frame.SourceTicks is long t && t>stamp && at>=begin;
            if(!usable || !previousFresh || key.Number!=number+1 ||
                (UInt128)(at-arrival)*mode.Numerator>1_500_000UL*mode.Denominator ||
                (UInt128)(frame.SourceTicks!.Value-stamp)*mode.Numerator>15_000_000UL*mode.Denominator)
                methods.Break();
            number=key.Number;
            arrival=at;
            previousFresh=usable;
            stamp=frame.SourceTicks??stamp;
            if(!usable) return;
            fresh++;
            limits.Add(frame.Metadata,1000d*mode.Denominator/mode.Numerator);
            if(sites is not {} s) return; // No location requested for this frame.
            // Use the identical quality eligibility as the underlying PairMeter.
            // The independent counts must match before any result can be shown.
            var pair=EyeMeasure.Read(pixels,s.Left,s.Right,s.Dx,s.Dy);
            if(pair.Left==null || pair.Right==null) { methods.Break();return; }
            methods.Add(key,s,pixels);
        }

        internal StageResult Read(StudyRow row)
        {
            var method=methods.Read();
            var limit=limits.Read(row.Rate,row.Polls);
            if(mode!=row.Mode || fresh!=row.Rate.FreshFrames || method.Count!=row.Eyes.Count ||
                limit.OverPeriod!=row.Exposure.BeyondPeriod || limit.Paired>Math.Min(row.Exposure.Iso.Count,row.Exposure.TimeMs.Count))
                throw new InvalidDataException("measurement population mismatch");
            return new(row.Rate,row.Exposure,limit,row.Polls.LastOrDefault(),row.Polls.Length,
                row.Light,row.Eyes,row.Eyes.Comparable?method:default);
        }

        internal void Clear()
        {
            methods.Clear();
            limits.Clear();
            number=arrival=stamp=lastReceipt=lastComplete=fresh=0;
            pollStart=pollEnd=null;
            previousFresh=false;
        }
    }
}
