#if JOINT_WATCH && !WINRT_BRIDGE
using System;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.ExposureStudy;

namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }

// Compile separately without TinyVideo.cs, WinRT metadata or camera assemblies.
internal static class JointWireCheck
{
    private static void Check(bool ok)
    {
        if(!ok) throw new InvalidDataException("joint fixture");
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch(InvalidDataException) { return; }
        throw new InvalidDataException("joint invalid case accepted");
    }

    private static void Deadline(JointWire wire,int limit)
    {
        Check(wire.WaitMs(0)==100 && wire.WaitMs(limit-1)==1);
        Reject(()=>wire.WaitMs(-1));
        try { wire.WaitMs(limit); }
        catch(TimeoutException) { return; }
        throw new InvalidDataException("joint wait exceeded deadline");
    }

    private static void Preview(StreamMode mode)
    {
        var wire=new JointWire(mode);
        Deadline(wire,6000);
        var converted=mode with { Subtype="BGRA8" };
        wire.CheckFormat(mode,converted);
        wire.CheckFormat(mode,converted with { Numerator=60,Denominator=1 });
        wire.CheckFormat(mode,converted with { Numerator=5994,Denominator=100 });
        wire.CheckFormat(mode,converted with { Numerator=0,Denominator=0 });
        wire.CheckFormat(mode,converted with { Numerator=0,Denominator=1 });
        Reject(()=>wire.CheckFormat(mode with { Numerator=60,Denominator=1 },converted));
        Reject(()=>wire.CheckFormat(mode with { Subtype="MJPG" },converted));
        Reject(()=>wire.CheckFormat(mode,converted with { Numerator=50,Denominator=1 }));
        Reject(()=>wire.CheckFormat(mode,converted with { Numerator=30000 }));
        Reject(()=>wire.CheckFormat(mode,converted with { Numerator=5995,Denominator=100 }));
        Reject(()=>wire.CheckFormat(mode,converted with { Denominator=0 }));
        Reject(()=>wire.CheckFormat(mode,converted with { Width=1920 }));
        Reject(()=>wire.CheckFormat(mode,converted with { Height=1080 }));
        Reject(()=>wire.CheckFormat(mode,converted with { Subtype="" }));
        Check(JointWire.Unavailable(new NotSupportedException()) &&
            !JointWire.Unavailable(new ObjectDisposedException("frame")) &&
            !JointWire.Unavailable(new UnauthorizedAccessException()) &&
            !JointWire.Unavailable(new InvalidDataException()));

        for(int cmd=-1;cmd<=255;cmd++)
        {
            if(cmd>=16 && cmd<=18) Check(wire.RequestSlot(cmd)==cmd-16);
            else Reject(()=>wire.RequestSlot(cmd));
        }
        Check(!wire.Measuring);
        using var bytes=new MemoryStream();
        using var output=new BinaryWriter(bytes);
        var frame=new FrameInfo(mode,123,default);
        wire.Write(output,1,1000,123,frame,null);
        Deadline(wire,2500);
        Check(wire.RequestSlot(18)==2 && !wire.Measuring);
        for(int cmd=32;cmd<=34;cmd++) Check(wire.RequestSlot(cmd)==cmd-32 && wire.Measuring);
        Reject(()=>wire.RequestSlot(16));
        Reject(()=>wire.RequestSlot(35));
        Reject(()=>wire.Write(output,1,1001,123,frame,null));
        Reject(()=>wire.Write(output,3,1001,123,frame,null));
        Reject(()=>wire.Write(output,2,1000,123,frame,null));
        Reject(()=>wire.Write(output,2,1001,122,frame with { SourceTicks=122 },null));
        Check(bytes.Length==4+28+80+1);
    }

    static int Main(string[] args)
    {
        if(args.Length!=0 || !BitConverter.IsLittleEndian) return 64;
        foreach(string mode in new[]{"TailUhd60","Tail60","PatternUhdRate60","PatternBenchRate60","TinyVideo","ZoomTrial",""})
            for(int cmd=-1;cmd<=255;cmd++)
                Check(JointWire.Accepts(mode,cmd)==(mode=="TailUhd60" && cmd==15));
        var mode60=new StreamMode(3840,2160,60000,1001,"NV12");
        Preview(mode60);
        var wire=new JointWire(mode60);
        _=new JointWire(mode60 with { Numerator=60,Denominator=1 });
        _=new JointWire(mode60 with { Numerator=5994,Denominator=100 });
        Check(!JointWire.MatchesRate(5995,100) && JointWire.MatchesRate(60000,1001));
        Reject(()=>new JointWire(mode60 with { Width=1920 }));
        Reject(()=>new JointWire(mode60 with { Denominator=0 }));
        Reject(()=>new JointWire(mode60 with { Numerator=60001 }));
        Reject(()=>new JointWire(mode60 with { Subtype="unknown" }));
        Reject(()=>JointWire.ClockUs(-1));

        long hz=Stopwatch.Frequency;
        long origin=checked(1_000_000L*hz+hz/3);
        Check(JointWire.ClockUs(origin)==1_000_000_000_000L+(hz/3)*1_000_000L/hz);
        using var pipe=new MemoryStream();
        using var writer=new BinaryWriter(pipe);
        var exposure=new ExposureReader();
        var controls=new ControlExposure(true,-6,null,15.625,true,1200,0);
        var metadata=new FrameExposure(16.25,1250,2.5,1.25);
        var frame=new FrameInfo(mode60,12345,metadata);
        var at=JointWire.ClockUs(origin);
        var poll=new PollResult(60,at+8,at+10,controls);
        Reject(()=>wire.Write(writer,1,origin,12344,frame,null));
        Reject(()=>wire.Write(writer,1,origin,12345,frame with { Mode=mode60 with { Subtype="MJPG" } },null));
        Reject(()=>wire.Write(writer,1,origin,12345,frame,poll with { Stage=50 }));
        Reject(()=>wire.Write(writer,1,origin,12345,frame,poll with { StartedUs=at-1 }));
        Reject(()=>wire.Write(writer,1,origin,12345,frame,poll with { CompletedUs=at }));
        Check(pipe.Length==0);

        // Repeated and missing source time remain observable by the receiver.
        // Poll at most once per second, including a poll with no supported fields.
        for(int i=0;i<3;i++)
        {
            long taken=origin+(i==1 ? hz/2 : i==2 ? hz : 0);
            long start=JointWire.ClockUs(taken)+8;
            PollResult? sample=exposure.TryReadControls(i==2 ? default(ControlExposure) : controls,start,out var read)
                ? new PollResult(60,start,start+2,read) : (PollResult?)null;
            wire.Write(writer,i+1,taken,i==2 ? -1 : 12345,i==2 ? new FrameInfo(mode60,null,default) : frame,sample);
        }
        writer.Flush();
        Check(pipe.Length==3*(4+28+80+1)+2*58);
        pipe.Position=0;
        using var input=new BinaryReader(pipe);
        for(int i=0;i<3;i++)
        {
            long taken=origin+(i==1 ? hz/2 : i==2 ? hz : 0);
            Check(input.ReadInt32()==2 && input.ReadInt64()==i+1 && input.ReadInt64()==taken &&
                input.ReadInt64()==(i==2?-1:12345) && input.ReadInt32()==3840*2160*4);
            var key=new FrameKey(60,i+1,JointWire.ClockUs(taken));
            var packet=input.ReadBytes(80);
            Check(BitConverter.ToInt32(packet,32)==3840 && BitConverter.ToInt32(packet,36)==2160 &&
                BitConverter.ToInt32(packet,40)==60000 && BitConverter.ToInt32(packet,44)==1001 && packet[48]==0);
            Check(Readings.Unpack(key,packet)==(i==2 ? new FrameInfo(mode60,null,default) : frame));
            Check(input.ReadByte()==(i==1?0:1));
            if(i!=1)
                Check(Readings.UnpackPoll(input.ReadBytes(58))==(i==0 ? poll :
                    new PollResult(60,at+1_000_008,at+1_000_010,default)));
        }
        Check(pipe.Position==pipe.Length);
        // Pass the exact generated bytes to the other runtime. This assembly
        // has neither a camera input nor any path for providing external data.
        Console.WriteLine(Convert.ToBase64String(pipe.ToArray()));
        Console.WriteLine("PASS joint wire generated only");
        return 0;
    }
}
#endif
