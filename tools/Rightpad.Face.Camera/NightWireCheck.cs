#if JOINT_WATCH && NIGHT_WATCH && !WINRT_BRIDGE
using System;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.ExposureStudy;

namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }

// Compile without the WinRT projection or the capture worker. Three generated
// payloads go to the managed receiver with independent process-local counters.
internal static class NightWireCheck
{
    private static void Check(bool valid)
    {
        if(!valid) throw new InvalidDataException("night wire fixture");
    }

    private static void Reject(Action invalid)
    {
        try { invalid(); }
        catch(InvalidDataException) { return; }
        throw new InvalidDataException("invalid night packet accepted");
    }

    private static void Deadline(JointWire wire,int limit)
    {
        Check(wire.WaitMs(0)==100 && wire.WaitMs(limit-1)==1);
        try { wire.WaitMs(limit); }
        catch(TimeoutException) { return; }
        throw new InvalidDataException("night wait deadline");
    }

    private static void Stage(int index,int fps,StreamMode mode,BinaryWriter output)
    {
        int other=fps==60?30:60;
        string sourceName="NightUhd"+fps;
        Check(JointWire.NightFps(sourceName)==fps);
        for(int cmd=-1;cmd<=255;cmd++)
            Check(JointWire.Accepts(sourceName,cmd)==(cmd==19+index));
        Check(JointWire.MatchesRate((uint)fps,1,fps));
        Check(JointWire.MatchesRate((uint)fps*999,1000,fps)==(fps!=50));
        Check(JointWire.MatchesRate((uint)fps*1000,1001,fps)==(fps!=50));
        Check(!JointWire.MatchesRate((uint)fps*1000-1,1000,fps));
        Check(!JointWire.MatchesRate((uint)fps,0,fps));
        Check(!JointWire.MatchesRate(uint.MaxValue,1,fps));
        Reject(()=>new JointWire(mode,other));
        Reject(()=>new JointWire(mode with {Width=1920},fps));
        Reject(()=>new JointWire(mode with {Height=1080},fps));
        Reject(()=>new JointWire(mode with {Subtype="unknown"},fps));
        var wire=new JointWire(mode,fps);
        var converted=mode with {Subtype="BGRA8"};
        wire.CheckFormat(mode,converted);
        wire.CheckFormat(mode,converted with {Numerator=(uint)fps,Denominator=1});
        wire.CheckFormat(mode,converted with {Numerator=0,Denominator=0});
        wire.CheckFormat(mode,converted with {Numerator=0,Denominator=1});
        Reject(()=>wire.CheckFormat(mode with {Subtype="YUY2"},converted));
        Reject(()=>wire.CheckFormat(mode,converted with {Numerator=(uint)other,Denominator=1}));
        Reject(()=>wire.CheckFormat(mode,converted with {Numerator=0,Denominator=2}));
        Reject(()=>wire.CheckFormat(mode,converted with {Width=1920}));
        Reject(()=>wire.CheckFormat(mode,converted with {Subtype=""}));

        long hz=Stopwatch.Frequency;
        long ticks=hz*(101+index),stamp=90_000_000L+index;
        long at=JointWire.ClockUs(ticks);
        Check(at==(101+index)*1_000_000L);
        var frame=new FrameInfo(mode,stamp,new FrameExposure(16.25+index,(uint)(1200+index),2.5,1.25));
        var poll=new PollResult(fps,at+8,at+10,new ControlExposure(true,-6,null,15.625,true,900,0));
        Deadline(wire,6000);
        using var scratch=new MemoryStream();
        using var writer=new BinaryWriter(scratch);
        var preview=new FrameInfo(mode,stamp-1,default);
        Reject(()=>wire.RequestSlot(32));
        Check(wire.RequestSlot(16+index)==index && !wire.Measuring);
        Reject(()=>wire.Write(writer,1,ticks-hz,stamp-1,preview,poll));
        Reject(()=>wire.Write(writer,1,ticks-hz,stamp,frame,null));
        wire.Write(writer,1,ticks-hz,stamp-1,preview,null);
        Check(scratch.Length==113);
        Deadline(wire,2500);
        Check(wire.RequestSlot(32+index)==index && wire.Measuring);
        Reject(()=>wire.RequestSlot(16));
        Reject(()=>wire.RequestSlot(35));
        Reject(()=>wire.Write(writer,3,ticks,stamp,frame,poll));
        Reject(()=>wire.Write(writer,2,ticks,stamp-1,frame,poll));
        Reject(()=>wire.Write(writer,2,ticks,stamp,frame with {Mode=converted},poll));
        Reject(()=>wire.Write(writer,2,ticks,stamp,frame,poll with {Stage=other}));
        Reject(()=>wire.Write(writer,2,ticks,stamp,frame,poll with {StartedUs=at-1}));
        Reject(()=>wire.Write(writer,2,ticks,stamp,frame,poll with {CompletedUs=at}));
        Check(scratch.Length==113);

        using var bytes=new MemoryStream();
        using var coded=new BinaryWriter(bytes);
        wire.Write(coded,2,ticks,stamp,frame,poll);
        coded.Flush();
        Check(bytes.Length==171);
        bytes.Position=0;
        using var reader=new BinaryReader(bytes);
        Check(reader.ReadInt32()==2 && reader.ReadInt64()==2 && reader.ReadInt64()==ticks &&
            reader.ReadInt64()==stamp && reader.ReadInt32()==3840*2160*4);
        Check(Readings.Unpack(new FrameKey(fps,2,at),reader.ReadBytes(80))==frame);
        Check(reader.ReadByte()==1 && Readings.UnpackPoll(reader.ReadBytes(58))==poll);
        Check(bytes.Position==bytes.Length);
        output.Write(bytes.ToArray());
    }

    static int Main(string[] args)
    {
        if(args.Length!=0 || !BitConverter.IsLittleEndian) return 64;
        foreach(string old in new[]{"TailUhd60","Tail60","NightUhd59","NightUhd060","NightUhd30 ",
            "NightUhd120","nightUhd50","TinyVideo","ZoomTrial","PatternUhdRate60",""})
        {
            Check(JointWire.NightFps(old)==0);
            for(int cmd=-1;cmd<=255;cmd++) Check(!JointWire.Accepts(old,cmd));
        }
        Check(!JointWire.MatchesRate(120,1,120));
        Reject(()=>JointWire.ClockUs(-1));
        using var pipe=new MemoryStream();
        using var output=new BinaryWriter(pipe);
        Stage(0,60,new StreamMode(3840,2160,60000,1001,"NV12"),output);
        Stage(1,50,new StreamMode(3840,2160,50,1,"NV12"),output);
        Stage(2,30,new StreamMode(3840,2160,30000,1001,"NV12"),output);
        output.Flush();
        Check(pipe.Length==513);
        Console.WriteLine(Convert.ToBase64String(pipe.ToArray()));
        Console.WriteLine("PASS night wire generated only");
        return 0;
    }
}
#endif
