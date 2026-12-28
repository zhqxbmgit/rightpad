#nullable enable
using System;
using System.IO;

namespace Rightpad.Face.ExposureStudy;

internal readonly record struct FrameKey(int Stage,long Number,long ArrivalUs);
internal readonly record struct PollResult(int Stage,long StartedUs,long CompletedUs,ControlExposure Controls);

// Value boundary for two different runtimes. Both builds test the same fixed, numeric
// representation in memory. No socket, pipe, path, generic object reader or image payload.
internal static class Readings
{
    private const uint Frame=0x31465345, Poll=0x31505345;
    private static readonly string[] formats={"NV12","YUY2","MJPG","MJPEG","RGB32","BGRA8"};

    private static void Put(BinaryWriter writer,double? value)
    {
        writer.Write(value.HasValue);
        writer.Write(value??0);
    }

    private static double? Number(BinaryReader reader)
    {
        byte valid=reader.ReadByte();
        double value=reader.ReadDouble();
        if (valid>1 || valid==0 && value!=0 || double.IsInfinity(value) || double.IsNaN(value))
            throw new InvalidDataException("invalid field");
        return valid==1?value:null;
    }

    private static void Flag(BinaryWriter writer,bool? value)=>writer.Write((byte)(value==null?0:value.Value?1:2));
    private static bool? Flag(BinaryReader reader)=>reader.ReadByte() switch
        { 0=>null,1=>true,2=>false,_=>throw new InvalidDataException("invalid flag") };
    private static uint? Iso(BinaryReader reader)=>reader.ReadUInt32() switch
        { 0=>null,uint.MaxValue=>throw new InvalidDataException("ISO sentinel"),var x=>x };
    private static double? Time(BinaryReader reader)=>Number(reader) switch
        { <=0 or >1000=>throw new InvalidDataException("exposure time"), var x=>x };

    internal static byte[] Pack(FrameKey key,FrameInfo frame)
    {
        if (frame.SourceTicks is <0 || frame.Metadata.Iso==0) throw new InvalidDataException("invalid source values");
        using var data=new MemoryStream(80);
        using var w=new BinaryWriter(data);
        w.Write(Frame);
        w.Write(key.Stage);w.Write(key.Number);w.Write(key.ArrivalUs);
        w.Write(frame.SourceTicks??-1);
        w.Write(frame.Mode.Width);w.Write(frame.Mode.Height);
        w.Write(frame.Mode.Numerator);w.Write(frame.Mode.Denominator);
        w.Write(checked((byte)Array.IndexOf(formats,frame.Mode.Subtype)));
        Put(w,frame.Metadata.ExposureMs);w.Write(frame.Metadata.Iso??0u);
        Put(w,frame.Metadata.AnalogGain);Put(w,frame.Metadata.DigitalGain);
        return data.ToArray();
    }
    internal static FrameInfo Unpack(FrameKey expected,byte[] bytes)
    {
        using var r=new BinaryReader(new MemoryStream(bytes,false));
        if (bytes.Length!=80 || r.ReadUInt32()!=Frame ||
            new FrameKey(r.ReadInt32(),r.ReadInt64(),r.ReadInt64())!=expected)
            throw new InvalidDataException("frame mismatch");
        long stamp=r.ReadInt64();
        int width=r.ReadInt32(),height=r.ReadInt32();
        uint n=r.ReadUInt32(),d=r.ReadUInt32();
        byte id=r.ReadByte();
        if (stamp< -1 || id>=formats.Length) throw new InvalidDataException("frame metadata");
        var meta=new FrameExposure(Time(r),Iso(r),Number(r),Number(r));
        if (meta.AnalogGain.HasValue!=meta.DigitalGain.HasValue || meta.AnalogGain is <=0 || meta.DigitalGain is <=0)
            throw new InvalidDataException("gain pair");
        return new(new(width,height,n,d,formats[id]),stamp<0?null:stamp,meta);
    }

    internal static byte[] Pack(PollResult poll)
    {
        if (poll.Controls.Iso==0) throw new InvalidDataException("ISO sentinel");
        using var data=new MemoryStream(58);
        using var w=new BinaryWriter(data);
        w.Write(Poll);
        w.Write(poll.Stage);w.Write(poll.StartedUs);w.Write(poll.CompletedUs);
        var c=poll.Controls;
        Flag(w,c.RawAuto);Put(w,c.RawLog2Seconds);Flag(w,c.Auto);Put(w,c.ExposureMs);
        Flag(w,c.IsoAuto);w.Write(c.Iso??0u);Put(w,c.Ev);
        return data.ToArray();
    }

    internal static PollResult UnpackPoll(byte[] bytes)
    {
        using var r=new BinaryReader(new MemoryStream(bytes,false));
        if (bytes.Length!=58 || r.ReadUInt32()!=Poll) throw new InvalidDataException("control mismatch");
        return new(r.ReadInt32(),r.ReadInt64(),r.ReadInt64(),
            new(Flag(r),Number(r),Flag(r),Time(r),Flag(r),Iso(r),Number(r)));
    }
}
