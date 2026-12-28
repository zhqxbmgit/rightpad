extern alias capture;
using System.Diagnostics;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using N=capture::Rightpad.Face.Natural;
using Camera=capture::Rightpad.Face.Camera.Program;
using Stage=capture::Rightpad.Face.Camera.JointStage;
using TraceLog=capture::Rightpad.Face.Camera.JointTrace;

namespace Rightpad.Face.JointWatch;

internal static class FeedChecks
{
    private static void Need(bool ok,string name)
    {
        if(!ok) throw new InvalidDataException(name);
    }
    private static void Reject(Action step)
    {
        try { step(); }
        catch(Exception e) when(e is InvalidOperationException or InvalidDataException or EndOfStreamException)
        { return; }
        throw new InvalidDataException("accepted invalid joint frame");
    }
    private static long T(long us)=>checked(us*Stopwatch.Frequency/1_000_000);
    internal static void FrameworkPacket(byte[] raw,byte[] wire)
    {
        const int bytes=3*(4+28+80+1)+2*58;
        Need(wire.Length==bytes,"framework wire length");
        long hz=Stopwatch.Frequency;
        long origin=checked(1_000_000L*hz+hz/3);
        int received=0;
        byte[]? frameBytes=null,pollBytes=null;
        void Read(int slot,long n,long at,long source,byte[] packet,byte[]? poll,ReadOnlySpan<byte> pixels)
        {
            long expectedAt=origin+(received==1?hz/2:received==2?hz:0);
            var key=new FrameKey(60,received+1,WatchFeed.Us(expectedAt));
            var mode=new StreamMode(3840,2160,60000,1001,"NV12");
            var expected=received==2?new FrameInfo(mode,null,default):
                new FrameInfo(mode,12345,new(16.25,1250,2.5,1.25));
            Need(slot is >=0 and <3 && pixels.Length==raw.Length && n==key.Number && at==expectedAt &&
                source==(expected.SourceTicks??-1) && Readings.Unpack(key,packet)==expected,"framework values");
            var controls=received==0?new ControlExposure(true,-6,null,15.625,true,1200,0):default;
            Need(received==1?poll==null:poll!=null && Readings.UnpackPoll(poll)==
                new PollResult(60,key.ArrivalUs+8,key.ArrivalUs+10,controls),"framework control values");
            frameBytes=packet;pollBytes=poll;
            received++;
        }
        using var slots=new N.UhdSlots(telemetry:Read);
        using var pipe=new MemoryStream(wire,false);
        using var header=new BinaryReader(pipe);
        for(int i=0;i<3;i++)
        {
            Need(header.ReadInt32()==2,"framework header");
            long n=header.ReadInt64(),at=header.ReadInt64(),source=header.ReadInt64();
            Need(header.ReadInt32()==raw.Length,"framework raster");
            slots.PublishFixture(raw,at,slot=>Camera.ReadJointAsync(pipe,slots,slot,n,at,source,60000,1001,1,default)
                .GetAwaiter().GetResult());
            Need(received==i+1 && frameBytes!=null && frameBytes.All(b=>b==0) &&
                (pollBytes==null || pollBytes.All(b=>b==0)),"temporary packet retained");
        }
        Need(pipe.Position==pipe.Length && slots.Published==3,"framework wire end");
        Console.WriteLine("PASS Framework to .NET 10, three generated headers, exposure, polls, repeated and missing source, cleared buffers");
    }

    private static byte[] Packet(FrameKey key,long stamp,int variant,bool poll)
    {
        FrameExposure m=variant switch
        {
            1=>new(14,1200,2,1),2=>new(10,600,2,1),_=>new(6,300,1,1)
        };
        byte[] frame=Simulation.Frame(key,stamp<0?null:stamp,m);
        if(!poll) return [..frame,0];
        var p=new PollResult(60,key.ArrivalUs,key.ArrivalUs+500,new(true,-7,true,8,true,750,0));
        return [..frame,1,..Readings.Pack(p)];
    }
    private static void Publish(N.UhdSlots slots,byte[] raw,long number,long at,long source,byte[] suffix)
    {
        using var stream=new MemoryStream(suffix,false);
        slots.PublishFixture(raw,at,i=>
            Camera.ReadJointAsync(stream,slots,i,number,at,source,60,1,1,default).GetAwaiter().GetResult());
        Need(stream.Position==stream.Length,"extra bytes");
    }

    // The real admission code sees generated RFE1 and RFJ1 replies. Deliberately
    // publish one newer frame between acquiring the raster and returning its sites.
    private static void Reply(N.PersonalIngress ingress,N.UhdSlots slots,long n,long at,
        ReadOnlySpan<byte> raster,bool found,bool hasSites,bool wrongTicket=false)
    {
        byte[] centers=new byte[N.TailEyeFeed.Bytes],trailer=new byte[N.JointReading.Bytes];
        var optics=new N.Optics(true,true);
        bool valid=found && hasSites;
        foreach(byte[] data in new[]{centers,trailer})
        {
            BitConverter.TryWriteBytes(data.AsSpan(),n);
            BitConverter.TryWriteBytes(data.AsSpan(8),at);
        }
        if(wrongTicket) BitConverter.TryWriteBytes(centers.AsSpan(8),at-1);
        for(int i=0;i<optics.Buffer.Length/8;i++)
            BitConverter.TryWriteBytes(optics.Buffer.AsSpan(8*i),-1d);
        for(int i=0;i<10;i++)
            BitConverter.TryWriteBytes(trailer.AsSpan(16+i*8),i<2?-1d:-4096d);
        for(int i=0;i<2;i++)
        {
            BitConverter.TryWriteBytes(centers.AsSpan(16+8*i),valid?(i==0?1040:880):-1);
            BitConverter.TryWriteBytes(centers.AsSpan(20+8*i),valid?540:-1);
            if(!valid) continue;
            BitConverter.TryWriteBytes(trailer.AsSpan(32+32*i),65d);
            void Put(int j,double value)=>BitConverter.TryWriteBytes(optics.Buffer.AsSpan(j*8),value);
            Put(7+7*i,65);
            Put(10+7*i,60);
            Put(11+7*i,15);
            Put(12+7*i,9);
            Put(21+i,2);
        }
        var joint=N.JointReading.Decode(trailer,n,at,found);
        var reading=new N.Reading(at,found,found?[1,2]:[-1,-1]);
        Need(ingress.Accept(slots,n,reading,joint,-22,raster,centers,optics,default),"observe");
    }

    private static void BadWire(byte[] raw)
    {
        var emitted=new List<string>();
        var trace=new TraceLog(emitted.Add);
        for(int i=0;i<3;i++) Need(Camera.SlotCommand(i,trace.Confirmed)==16+i,"preview command");
        trace.Mark(Stage.Confirmed);trace.Mark(Stage.Confirmed);
        for(int i=0;i<3;i++) Need(Camera.SlotCommand(i,trace.Confirmed)==32+i,"confirmed command");
        Reject(()=>Camera.SlotCommand(-1,false));
        Reject(()=>Camera.SlotCommand(3,true));
        trace.Fail(Stage.Header,new Camera.CaptureError(22,unchecked((int)0x80004005)));
        trace.Fail(Stage.Shutdown,new IOException("unrelated detail"));
        Need(trace.First==Stage.Format && emitted.SequenceEqual(["JOINT stage=Confirmed",
            "JOINT fault=Format hr=0x80004005"]),"first failure changed");
        for(int code=20;code<=28;code++)
        {
            var stage=new TraceLog(_=>{});
            stage.Fail(Stage.Header,new Camera.CaptureError(code,-1));
            Need(stage.First==(Stage)code,"worker failure stage");
        }
        Console.WriteLine("PASS preview and confirmed request codes, nine camera fault stages, first failure retained");
        long at=Stopwatch.GetTimestamp();
        var key=new FrameKey(60,1,WatchFeed.Us(at));
        byte[] valid=Packet(key,100,0,false);
        void Fail(byte[] data,long stamp=100,Stage expected=Stage.Packet)
        {
            using var feed=new WatchFeed(()=>at+T(2_000));
            var log=new TraceLog(_=>{});
            using var slots=new N.UhdSlots(telemetry:feed.Ingress.Telemetry,trace:log);
            Reject(()=>Publish(slots,raw,1,at,stamp,data));
            Need(slots.Published==0 && log.First==expected,"publication or failure stage");
        }
        Fail(valid[..79]);
        Fail([..valid[..80],2]);
        Fail([..valid[..80],1,0]);
        Fail(valid,101,Stage.Source);
        Fail(Packet(key with {Number=2},100,0,false),expected:Stage.Source);
        Fail(Packet(key with {ArrivalUs=key.ArrivalUs+1},100,0,false),expected:Stage.Source);
        var codec=valid.ToArray();codec[48]=1;Fail(codec);
        var badPoll=Packet(key,100,0,true);
        BitConverter.TryWriteBytes(badPoll.AsSpan(89),key.ArrivalUs-1);
        Fail(badPoll,expected:Stage.Source);
        using var f=new WatchFeed(()=>at);
        using var s=new N.UhdSlots(telemetry:f.Ingress.Telemetry);
        Reject(()=>s.PublishFixture(raw,at));
        Need(s.Published==0,"missing packet");
        Console.WriteLine("PASS binding, packet length, poll, clock, format and slot mismatches");
    }

    internal static Report Run(byte[] raw)
    {
        N.UhdSlots.Check();
        BadWire(raw);
        long clock=0;
        var lamps=new TrialLights();
        using var feed=new WatchFeed(()=>clock) { Lights=lamps,CheckGeneratedReport=true };
        using var slots=new N.UhdSlots(telemetry:feed.Ingress.Telemetry);
        var entry=feed.Ingress;
        var initialResolution=entry.Preview.Resolution!.Report();
        byte[] preview=new byte[640*360*4],reduced=new byte[1920*1080*4];
        N.TailResolution.Reduce(raw,reduced);
        long source=100;
        long before=Stopwatch.GetTimestamp();
        clock=before+T(2_000);
        var early=new FrameKey(60,1,WatchFeed.Us(before));
        Pattern.Draw(raw,early,early.ArrivalUs+1,0,0);
        Publish(slots,raw,1,before,source,Packet(early,source,0,false));
        Need(slots.Take(out var pixels,out long at) && at==before,"preview");
        N.TailResolution.Reduce(pixels,reduced);
        Need(!entry.Preview.Measuring(before,-22,reduced,preview) &&
            feed.Preview(preview,out long shown) && shown==before,"preview handoff");
        slots.Release(before);
        Array.Clear(preview);Array.Clear(reduced);
        long origin=clock=Stopwatch.GetTimestamp();
        Need(feed.Confirm(out long start) && start==origin && !feed.Confirm(out _),"confirm once");

        void Write(int i)
        {
            long time=origin+T(1_000_000+i*1_000_000L/60);
            var key=new FrameKey(60,i+2,WatchFeed.Us(time));
            int variant=i%2==1?0:i<300?0:i<600?1:2;
            Pattern.Draw(raw,key,key.ArrivalUs+1,i,variant);
            if(i!=201) source+=166_667;
            clock=time+T(1_500);
            // Vary a non-measured corner for the original repeat check.
            raw[0]=(byte)i;
            Publish(slots,raw,i+2,time,source,Packet(key,source,variant,i%60==0));
        }
        for(int i=0;i<900;i+=2)
        {
            Write(i);
            Need(slots.Take(out pixels,out at),"native lease");
            Write(i+1);
            clock=at+T(22_000);
            // Keep production validation against Stopwatch intact. Generated
            // acquisition time must never be in the future at model ingress.
            long wait=clock-Stopwatch.GetTimestamp();
            if(wait>0) Thread.Sleep(1+(int)(wait*1000/Stopwatch.Frequency));
            Need(slots.HeldNumber(at,pixels.Span)==i+2 && slots.Published==i+3,"overtaken");
            if(i==0)
            {
                long held=at;
                var view=pixels;
                Reject(()=>Reply(entry,slots,1,held,view.Span,true,true,true));
                Reject(()=>slots.HeldSlot(3,held,view.Span));
                Reject(()=>slots.HeldNumber(held,raw));
            }
            Reply(entry,slots,i/2+1,at,pixels.Span,i!=400,i!=440);
            var signal=lamps.Read(WatchFeed.Us(clock));
            // Low skin contrast is not a missing face. The synthetic model
            // continues to report relaxed scores except at the marked gaps.
            if(i is 200 or 298 or 398 or 700) Need(signal==Signal.Ready,$"resting eyes {i} {signal}");
            if(i is 400 or 440) Need(signal==Signal.Missing,$"lost face or site stayed live {i} {signal}");
            slots.Release(at);
            if(i%30==0) Thread.Sleep(3);
        }
        long stop=origin+T(16_020_000);
        clock=stop+T(100_000);
        Need(entry.Preview.Resolution!.Report()==initialResolution,"legacy resolution histogram changed");
        Need(feed.Replies==new ReplyTimes(at+T(22_000),at+T(22_000),at+T(22_000)),"response times");
        slots.Dispose();
        var report=feed.Finish(stop);
        Need(feed.Replies==default && lamps.Read(WatchFeed.Us(at))==Signal.Missing,"feedback retained");
        Reject(()=>feed.Finish(stop));
        var e=report.Eyes;
        Need(report.Rate is {Frames:900,RepeatedSource:1,FreshFrames:899} &&
            report.Frame.Polls==15 && report.Frame.Last.Iso==750 && report.CaptureBreaks==1 &&
            e.Quality.Comparable && e.Loss is {Requests:450,Face:1,Site:1,Recovering:12,Skipped:0} &&
            e.Quality.Count==436 && e.Left.Time.Median==14 && e.Left.Iso.Median==1200 &&
            e.Right.Time.Median==10 && e.Right.Iso.Median==600 &&
            e.Signals.Pair.COnly==292 && e.Signals.Pair.Both==144 && e.Signals.COnlyTwoRegions==0,
            "held exposure, continuity and counts "+report);
        Console.WriteLine("PASS 900 generated deliveries, 450 overtaken replies, 436 eligible, 12 reacquiring, held exposure retained");
        return report;
    }
}
