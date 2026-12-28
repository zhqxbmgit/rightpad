using Rightpad.Face.ExposureStudy;
using Bag=System.Collections.Generic.IReadOnlyDictionary<System.Guid,object>;

namespace Rightpad.Face.ExposureCheck;

// One confirmed 4K60 stream, including the first second. Feed only generated
// properties, timestamps and controls. Never retains pixels, maps or a series.
internal sealed class ExposureRun : IDisposable
{
    internal const long Second=1_000_000,End=16*Second;
    private readonly Route route;
    private readonly long origin;
    private readonly FrameProbe probe=new();
    private readonly Func<FrameKey,FrameInfo,byte[]> encode;
    private Segment[] parts=[new(),new(),new()];
    private long lastArrival=-1,lastSource=-1,lastNumber,lastQuery=-1,lastReturn=-1;
    private int accepted;
    private bool closed;

    internal ExposureRun(Route route,long confirmedUs,Func<FrameKey,FrameInfo,byte[]>? testEncoder=null)
    {
        if(!route.Valid || confirmedUs<0 || confirmedUs>long.MaxValue-End-Second)
            throw new InvalidDataException("4K60 route or clock");
        this.route=route;
        origin=confirmedUs;
        encode=testEncoder??Readings.Pack;
    }

    private int Period(long us)=>(us-origin) switch
    {
        <0 or >=End=>-1,
        <Second=>0,
        <5*Second=>1,
        _=>2
    };

    internal void Frame(Route path,FrameKey key,long? sourceTicks,Func<Bag?> properties,PollResult? poll=null)
    {
        if(closed) throw new InvalidOperationException("ended");
        try
        {
            long at=key.ArrivalUs;
            int index=Period(at);
            if(path!=route || index<0 || key.Stage!=60 || key.Number<=0 || accepted>=1024 ||
                accepted!=0 && key.Number!=lastNumber+1 ||
                at<=lastArrival || at<lastReturn || at-(lastArrival<0?origin:lastArrival)>250_000 ||
                sourceTicks<0 || sourceTicks<lastSource) throw new InvalidDataException("stream continuity");
            Segment part=parts[index];
            if(poll is PollResult p) Control(p,at);
            var reading=probe.Read(properties);
            var info=new FrameInfo(route.Source,sourceTicks,reading.Frame);
            byte[] packet=encode(key,info);
            try
            {
                var decoded=Readings.Unpack(key,packet);
                if(decoded!=info) throw new InvalidDataException("frame changed in transit");
                bool fresh=decoded.SourceTicks is long stamp && stamp>lastSource;
                part.Tally(reading,decoded.Metadata,fresh,decoded.SourceTicks.HasValue);
            }
            finally { Array.Clear(packet); }
            if(sourceTicks is long s) lastSource=s;
            lastArrival=at;
            lastNumber=key.Number;
            accepted++;
        }
        catch { Dispose();throw; }
    }

    private void Control(PollResult poll,long arrival)
    {
        byte[] packet=Readings.Pack(poll);
        try
        {
            var p=Readings.UnpackPoll(packet);
            if(p!=poll || p.Stage!=60 || p.StartedUs<arrival || p.CompletedUs<p.StartedUs ||
                lastQuery>=0 && p.StartedUs-lastQuery<Second)
                throw new InvalidDataException("control time or data");
            lastQuery=p.StartedUs;
            lastReturn=p.CompletedUs;
            int index=Period(p.StartedUs);
            if(index<0 || index!=Period(p.CompletedUs))
            {
                parts[Period(arrival)].Crossing++;
                return;
            }
            parts[index].Controls=parts[index].Controls.Add(p.Controls);
        }
        finally { Array.Clear(packet); }
    }

    internal Report Complete(long stoppedUs,long releasedUs,bool clean)
    {
        if(closed) throw new InvalidOperationException("ended");
        try
        {
            long end=origin+End;
            if(!clean || stoppedUs<end || stoppedUs-end>=500_000 || releasedUs<stoppedUs ||
                releasedUs<lastReturn || lastArrival<0 || end-lastArrival>250_000)
                throw new InvalidDataException("incomplete or unconfirmed release");
            foreach(var part in parts) part.Verify();
            return new(route,parts[0],parts[1],parts[2]);
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        closed=true;
        parts=[];
        accepted=0;
        lastArrival=lastSource=lastNumber=lastQuery=lastReturn=0;
    }
}
