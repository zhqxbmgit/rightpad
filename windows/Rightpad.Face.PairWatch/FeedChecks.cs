extern alias capture;
using System.Diagnostics;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using N=capture::Rightpad.Face.Natural;
using Camera=capture::Rightpad.Face.Camera.Program;
using Stage=capture::Rightpad.Face.Camera.JointStage;
using TraceLog=capture::Rightpad.Face.Camera.JointTrace;

using Rightpad.Face.JointWatch;
using Rightpad.Face.ExposurePair;

namespace Rightpad.Face.PairWatch;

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


    private static void Framework(byte[] raw,byte[] wire)
    {
        Need(wire.Length==513,"wire length");
        using var source=new MemoryStream(wire,false);
        using var reader=new BinaryReader(source);
        for(int i=0;i<3;i++)
        {
            int fps=new[]{60,50,30}[i];
            var (name,command)=Camera.NightSource(fps);
            Need(name=="NightUhd"+fps && command==19+i,"source");
            var format=new StreamMode(3840,2160,i==1?50u:(uint)(fps*1000),i==1?1u:1001u,"NV12");
            int num=(int)format.Numerator,den=(int)format.Denominator;
            Need(Camera.NightRate(fps,num,den) && !Camera.NightRate(fps,num+1,den),"rate");
            Need(reader.ReadInt32()==2 && reader.ReadInt64()==2,"header");
            long at=reader.ReadInt64(),stamp=reader.ReadInt64();
            Need(at==Stopwatch.Frequency*(101+i) && stamp==90_000_000+i &&
                reader.ReadInt32()==raw.Length,"generated frame");
            var key=new FrameKey(fps,2,WatchFeed.Us(at));
            var meta=new FrameExposure(16.25+i,(uint)(1200+i),2.5,1.25);
            byte[]? seen=null,exposure=null;
            int calls=0;
            void Receive(int slot,long n,long ticks,long src,byte[] packet,byte[]? poll,ReadOnlySpan<byte> image)
            {
                if(n==1) return;
                Need(++calls==1 && ticks==at && src==stamp && n==2 &&
                    Readings.Unpack(key,packet)==new FrameInfo(format,src,meta) && poll!=null &&
                    Readings.UnpackPoll(poll)==new PollResult(fps,key.ArrivalUs+8,key.ArrivalUs+10,
                        new ControlExposure(true,-6,null,15.625,true,900,0)),"framework values");
                seen=packet;exposure=poll;
            }
            using var slots=new N.UhdSlots(telemetry:Receive,trace:new TraceLog(_=>{},fps));
            slots.PublishFixture(raw,at-1,j=>slots.Metadata(j,1,at-1,stamp-1,[],null));
            long offset=source.Position;
            slots.PublishFixture(raw,at,j=>Camera.ReadJointAsync(source,slots,j,2,at,stamp,num,den,1,default)
                .GetAwaiter().GetResult());
            Need(slots.Published==2 && seen!=null && exposure!=null && seen.All(x=>x==0) && exposure.All(x=>x==0),
                "borrowed buffers");
            void Wrong(int index)
            {
                byte[] changed=wire.AsSpan((int)offset,139).ToArray();
                changed[index]^=1;
                using var bad=new MemoryStream(changed,false);
                Reject(()=>Camera.ReadJointAsync(bad,slots,0,2,at,stamp,num,den,1,default).GetAwaiter().GetResult());
            }
            Wrong(4);Wrong(8);Wrong(16);Wrong(24);Wrong(40);Wrong(80);Wrong(85);
            Need(calls==1 && slots.Trace!.First==Stage.Packet,"bad frame passed");
        }
        Need(source.Position==wire.Length,"trailing bytes");
        Reject(()=>Camera.NightSource(25));
        Console.WriteLine("PASS three Framework packets to .NET 10, exact formats, cross-stage rejection and buffer clearing");
    }

    private static Result RunLeg(byte[] raw,bool auto)
    {
        const int fps=60;
        long hz=Stopwatch.Frequency;
        long start=0,clock=0;
        using var part=new Segment(auto,()=>clock);
        var feed=part.Feed;
        var entry=feed.Ingress;
        using var slots=new N.UhdSlots(telemetry:entry.Telemetry,trace:entry.Trace);
        var mode=new StreamMode(3840,2160,(uint)fps,1,"NV12");
        void Write(int i)
        {
            long time=i<0?start-T(20_000):start+hz+i*hz/fps;
            var key=new FrameKey(fps,i+2,WatchFeed.Us(time));
            int variant=i<0?0:auto?1:0;
            var sites=Pattern.Draw(raw,key,key.ArrivalUs+1,i,variant);
            long tick=(i+2)*TimeSpan.TicksPerSecond/fps;
            FrameExposure m=default;
            var packet=Readings.Pack(key,new FrameInfo(mode,tick,m));
            bool query=i>=0 && i%fps==0;
            var poll=query?Readings.Pack(new PollResult(fps,key.ArrivalUs,key.ArrivalUs+500,
                auto?new ControlExposure(true,-7,true,8,true,750,0):new(false,-6,false,16.6667,false,6400,0))):[];
            using var stream=new MemoryStream([..packet,(byte)(query?1:0),..poll],false);
            clock=time+T(1500);
            raw[0]=(byte)i;
            slots.PublishFixture(raw,time,j=>Camera.ReadJointAsync(stream,slots,j,key.Number,time,tick,
                fps,1,1,default).GetAwaiter().GetResult());
        }

        // DisplaySlot validates the preview against the actual monotonic clock.
        // Do not bypass that protection or present a future ticket to ingress.
        start=Stopwatch.GetTimestamp()+T(20_000);
        Write(-1);
        Need(slots.Take(out var pixels,out long at),"preview lease");
        byte[] smaller=new byte[1920*1080*4],preview=new byte[640*360*4];
        N.TailResolution.Reduce(pixels,smaller);
        Need(!entry.Preview.Measuring(at,-22,smaller,preview) &&
            feed.Preview(preview,out long displayed) && displayed==at,"preview");
        slots.Release(at);
        Array.Clear(preview);Array.Clear(smaller);
        start=clock=Stopwatch.GetTimestamp();
        Need(feed.Confirm(out long moment) && moment==start && !feed.Confirm(out _),"confirm once");
        int stride=2;
        int requests=0;
        for(int i=0;i<fps*4;i+=stride)
        {
            Write(i);
            Need(slots.Take(out pixels,out at),"held");
            if(stride==2) Write(i+1);
            clock=at+T(stride==1?18_000:24_000);
            long wait=clock-Stopwatch.GetTimestamp();
            if(wait>0) Thread.Sleep(1+(int)(wait*1000/hz));
            Need(slots.HeldNumber(at,pixels.Span)==i+2 && slots.Published==i+1+stride,"same raster");
            if(i==0)
            {
                var held=pixels;
                long a=at;
                Reject(()=>Reply(entry,slots,1,a,held.Span,true,true,true));
                Reject(()=>slots.HeldSlot(3,a,held.Span));
            }
            Reply(entry,slots,++requests,at,pixels.Span,true,true);
            slots.Release(at);
            if(i%30==0) Thread.Sleep(2);
        }
        slots.Dispose();
        clock=start+T(5_110_000);
        var s=part.Finish(start+T(5_010_000));
        Reject(()=>part.Finish(clock));
        Need(s.Data.Rate.Frames==240 && s.Quality.Comparable && s.Quality.Count==requests-3 &&
            s.Data.Frame.BothReported==0 && s.Data.Frame.Polls==4 && s.Image!=null &&
            s.Paths.Pair.C.Count==117 && s.Paths.Left.Band.Count==(auto?0:117) &&
            s.Paths.Right.Band.Count==117 && s.Paths.Pair.Band.Count==(auto?0:117),"generated counters");
        Console.WriteLine("PASS UHD60 held slot, accepted eye images, original and C, missing metadata");
        return s;
    }
    internal static Comparison Run(byte[] raw,byte[] wire)
    {
        N.UhdSlots.Check();
        Framework(raw,wire);
        var pair=new Comparison(RunLeg(raw,true),RunLeg(raw,false));
        pair.Verify();
        Need(!pair.Auto.Image!.Left.SequenceEqual(pair.Manual.Image!.Left) &&
            pair.Auto.Image.Right.SequenceEqual(pair.Manual.Image.Right),"same side");
        Reject(()=>Settings.ManualMode.Verify(new(false,null,true,null,null,null,null)));
        Reject(()=>Settings.ManualMode.Verify(new(false,null,null,10,false,6400,0)));
        Reject(()=>Settings.ManualMode.Verify(new(null,null,null,null,null,null,null)));
        return pair;
    }
}
