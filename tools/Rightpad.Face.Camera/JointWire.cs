#if JOINT_WATCH
using System;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.ExposureStudy;

// Dedicated immediate UHD mapping. A frame is identified by the same sequence,
// acquisition clock and source timestamp in both the pipe header and the suffix.
internal sealed class JointWire
{
    private readonly StreamMode mode;
    private readonly int fps;
    private long lastNumber,lastTaken,lastSource=-1;
    internal bool Measuring { get; private set; }
#if NIGHT_WATCH
    // Each process is pinned to one negotiated stage. Neither the legacy
    // joint handshake nor a command for another stage can open this worker.
    internal static int NightFps(string mode) => mode switch
    {
        "NightUhd60"=>60, "NightUhd50"=>50, "NightUhd30"=>30, _=>0
    };
    internal static bool Accepts(string mode,int command) => NightFps(mode) switch
    {
        60=>command==19, 50=>command==20, 30=>command==21, _=>false
    };
#else
    internal static bool Accepts(string mode,int command) => mode=="TailUhd60" && command==15;
#endif

    // Only an already delivered preview can be followed by a confirmed request.
    // The pipe remains strictly single-request, single-response.
    internal int RequestSlot(int command)
    {
        if(command>=16 && command<=18 && !Measuring) return command-16;
        if(command<32 || command>34 || lastNumber==0) throw new InvalidDataException();
        Measuring=true;
        return command-32;
    }

    internal int WaitMs(long elapsed)
    {
        if(elapsed<0) throw new InvalidDataException();
        long remaining=(lastNumber==0 ? 6000L : 2500L)-elapsed;
        if(remaining<=0) throw new TimeoutException();
        return (int)Math.Min(100L,remaining);
    }

    internal static long ClockUs(long ticks)
    {
        if(ticks<0) throw new InvalidDataException();
        long hz=Stopwatch.Frequency;
        return checked(ticks/hz*1_000_000L + ticks%hz*1_000_000L/hz);
    }

    internal static bool MatchesRate(uint numerator,uint denominator,int fps=60)
    {
#if NIGHT_WATCH
        if(fps is not (60 or 50 or 30)) return false;
#else
        if(fps!=60) return false;
#endif
        ulong n=numerator,d=denominator;
        ulong nominal=(ulong)fps*d;
        return d>0 && n<=int.MaxValue && d<=int.MaxValue &&
            (n==nominal || fps!=50 && (n*1001==nominal*1000 || n*1000==nominal*999));
    }

    internal JointWire(StreamMode source,int fps=60)
    {
        if(source.Width!=3840 || source.Height!=2160 || !MatchesRate(source.Numerator,source.Denominator,fps) ||
            source.Subtype is not ("NV12" or "YUY2" or "MJPG" or "MJPEG" or "RGB32" or "BGRA8"))
            throw new InvalidDataException();
        mode=source;
        this.fps=fps;
    }

    // The source stays pinned to READY. The converted bitmap has its own
    // optional rate descriptor. Never substitute this value for the source.
    internal void CheckFormat(StreamMode source,StreamMode delivered)
    {
        bool absent=delivered.Numerator==0 && delivered.Denominator<=1;
        if(source!=mode || delivered.Width!=mode.Width || delivered.Height!=mode.Height ||
            string.IsNullOrWhiteSpace(delivered.Subtype) ||
            !absent && !MatchesRate(delivered.Numerator,delivered.Denominator,fps))
            throw new InvalidDataException("joint format");
    }

    // Only optional WinRT fields use this filter. A disconnected/closed
    // device, access error or unexpected exception must still fail the frame.
    internal static bool Unavailable(Exception error) =>
        error is NotSupportedException or NotImplementedException ||
        error.HResult==unchecked((int)0x80070032) || // ERROR_NOT_SUPPORTED
        error.HResult==unchecked((int)0x80070490) || // ERROR_NOT_FOUND
        error.HResult==unchecked((int)0xc00d36e6);   // MF_E_ATTRIBUTENOTFOUND

    internal void Write(BinaryWriter writer,long number,long taken,long source,FrameInfo frame,PollResult? poll)
    {
        var key=new FrameKey(fps,number,ClockUs(taken));
#if NIGHT_WATCH
        if(!Measuring && (poll.HasValue || frame.Metadata!=default))
            throw new InvalidDataException();
#endif
        if(number!=lastNumber+1 || taken<=lastTaken || source< -1 || source>=0 && source<lastSource ||
            source!=(frame.SourceTicks??-1) || frame.Mode!=mode ||
            poll is PollResult p && (p.Stage!=fps || p.StartedUs<key.ArrivalUs || p.CompletedUs<p.StartedUs))
            throw new InvalidDataException();
        byte[] packet=Readings.Pack(key,frame);
        byte[] controls=null;
        try
        {
            if(poll.HasValue) controls=Readings.Pack(poll.Value);
            if(packet.Length!=80 || controls!=null && controls.Length!=58) throw new InvalidDataException();
            writer.Write(2);writer.Write(number);writer.Write(taken);writer.Write(source);
            writer.Write(3840*2160*4);
            writer.Write(packet);
            writer.Write((byte)(controls==null?0:1));
            if(controls!=null) writer.Write(controls);
            lastNumber=number;
            lastTaken=taken;
            if(source>=0) lastSource=source;
        }
        finally
        {
            Array.Clear(packet,0,packet.Length);
            if(controls!=null) Array.Clear(controls,0,controls.Length);
        }
    }
}
#endif
