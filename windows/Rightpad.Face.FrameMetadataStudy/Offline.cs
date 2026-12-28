using System.Diagnostics;
using System.Globalization;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointWatch;
using Rightpad.Face.NightStudy;
using Rightpad.Face.NightWatch;
using Receiver=Fixture.Rightpad.Face.Camera.Program;

namespace Rightpad.Face.FrameMetadataStudy;

internal static class Offline
{
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException(reason);
    }

    private static BinaryReader Input(string name)
    {
        var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,@"..\..\..\..\FrameFixture",name+".bin"));
        var file=new FileInfo(path);
        Need(file.Length is >0 and <2_000_000 && (file.Attributes & FileAttributes.ReparsePoint)==0,"fixture");
        return new(file.OpenRead());
    }

    private static StageResult Replay(BinaryReader stream,string test,int fps,bool single)
    {
        long hz=Stopwatch.Frequency,now=0;
        long start=20*hz;
        int seconds=single?15:4;
        using var segment=single?null:new NightSegment(fps,()=>now);
        using var feed=segment?.Feed??new WatchFeed(()=>now);
        var link=feed.Ingress;
        int length=seconds*fps;
        for(int i=-fps-1;i<length;i++)
        {
            Need(stream.ReadInt32()==2,"header");
            long n=stream.ReadInt64(),at=stream.ReadInt64(),source=stream.ReadInt64();
            Need(n==i+fps+2 && stream.ReadInt32()==3840*2160*4,"sequence");
            int slot=(int)((n-1)%3);
            now=at+hz/1000;
            Receiver.ReadJointAsync(stream.BaseStream,link,slot,n,at,source,fps,1,1,default).GetAwaiter().GetResult();
            Need(link.LastPacket is {Length:80} p && p.All(b=>b==0) &&
                (link.LastPoll==null || link.LastPoll.All(b=>b==0)),"borrowed buffers");
            if(i==-fps-1)
            {
                now=start;
                Need(feed.Confirm(out long origin) && origin==start,"confirmation");
            }
            if(i==length-1) Need(link.NoFace(slot,n,at),"last reply");
        }
        long stop=start+hz*(seconds+1);
        now=stop+hz/10;
        if(segment!=null)
        {
            var stage=segment.Finish(stop);
            Verify(test,stage.Rate,stage.Exposure.TimeMs,stage.Exposure.Iso,stage.Limit.Paired,
                stage.LastControl,stage.Polls,seconds);
            Need(stage.Limit.Mode=="自动" && !stage.Eyes.Comparable,"automatic mode separated from eye results");
            return stage;
        }
        var report=feed.Finish(stop);
        var m=report.Frame;
        Verify(test,report.Rate,m.Time,m.Iso,m.BothReported,m.Last,m.Polls,seconds);
        return default;
    }

    private static void Verify(string test,RateReport rate,RangeStats time,RangeStats iso,int paired,
        ControlExposure controls,int polls,int seconds)
    {
        int fps=rate.RequestedFps,total=fps*seconds;
        int valid=total-(test=="stale"?2:0);
        var (nt,ni,np)=test switch
        {
            "dense" or "near"=>(total,total,total),
            "late"=>(total-4*fps,total-4*fps,total-4*fps),
            "one" or "last"=>(1,1,1),
            "split"=>(total/2,total/2,0),
            "time"=>(total,0,0),
            "iso"=>(0,total,0),
            "absent" or "rejected" or "warm" or "stale"=>(0,0,0),
            _=>throw new InvalidDataException(test)
        };
        Need(rate.Frames==total && rate.FreshFrames==valid && time.Count==nt && iso.Count==ni &&
            time.Median==(nt==0?null:test=="near"?15.75:9.75) &&
            iso.Median==(ni==0?null:test=="near"?6400d:875d) && paired==np,test+" counts");
        Need(polls==seconds && controls==new ControlExposure(true,-7,true,7.8125,true,550,0),"control poll");
        Console.WriteLine($"CASE {test} {seconds}s {fps}Hz fresh={valid} time={nt} iso={ni} paired={np} polls={polls}");
    }

    // Verify the exact assistant text fields even when joint coverage is below
    // threshold. Only generated summaries are passed to the PS validation functions.
    private static string CheckSummary(string test,Results result)
    {
        string line=AssistantSummary.Encode(result);
        var segments=line[AssistantSummary.Prefix.Length..].Split(" | ");
        for(int i=0;i<3;i++)
        {
            var s=result[i];
            var ms=s.Exposure.TimeMs.Count==0?"na":test=="near"?"15.75":"9.75";
            var iso=s.Exposure.Iso.Count==0?"na":test=="near"?"6400":"875";
            bool high=test=="near" && s.Fps==60;
            string level=high?"nearHighIso":test is "dense" or "near"?"notMajority":"insufficient";
            Need(segments[i].Contains($" mode=auto exposure={level} ms={ms} ISO={iso} paired={s.Limit.Paired}/{s.Rate.FreshFrames} nearHighIso={(high?240:0)} "),
                "encoding "+test);
        }
        Console.WriteLine("FIXTURE "+line);
        return line;
    }

    private static int Main(string[] args)
    {
        if(args is not ["--fixture"]) return 64;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var legacy=Input("joint");
        using var night=Input("night");
        string? absent=null;
        foreach(string test in new[]{"dense","absent","late","warm","split","one","stale","time","iso","last","rejected","near"})
        {
            var oldPos=legacy.BaseStream.Position;
            var newPos=night.BaseStream.Position;
            Replay(legacy,test,60,true);
            var fast=Replay(night,test,60,false);
            int size=checked((int)(night.BaseStream.Position-newPos));
            long next=legacy.BaseStream.Position;
            legacy.BaseStream.Position=oldPos;
            night.BaseStream.Position=newPos;
            Need(legacy.ReadBytes(size).SequenceEqual(night.ReadBytes(size)),test+" changed 60 Hz prefix");
            legacy.BaseStream.Position=next;
            string summary=CheckSummary(test,new(fast,Replay(night,test,50,false),Replay(night,test,30,false)));
            if(test=="absent") absent=summary;
            if(test is "late" or "warm" or "rejected") Need(summary==absent,"expected indistinguishable summary");
        }
        Need(legacy.BaseStream.ReadByte()==-1 && night.BaseStream.ReadByte()==-1,"trailing bytes");
        Console.WriteLine("PASS 48 synthetic intervals, 12 byte-identical 60 Hz prefixes, four indistinguishable summaries");
        return 0;
    }
}
