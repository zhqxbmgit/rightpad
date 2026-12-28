using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.JointStudy;

internal readonly record struct Exposure(RangeStats Time,RangeStats Iso,RangeStats Analog,
    RangeStats Digital,int OverPeriod,int BothReported,int Polls,ControlExposure Last);
internal readonly record struct Report(StreamMode Mode,RateReport Rate,Exposure Frame,
    RangeStats Light,RangeStats Steps,EyeReport Eyes,int CaptureBreaks);
internal readonly record struct ExposureSlot(FrameKey Key,bool Fresh,FrameExposure Exposure,int Breaks);

// One confirmed UHD interval. All times except source ticks use the same
// monotonic microsecond clock. The caller authenticates the held pixel lease.
// No device code, settings, model, commands, callbacks retaining pixels or IPC.
internal sealed class JointStudy : IDisposable
{
    internal const int Bytes=3840*2160*4;
    internal const long Warmup=1_000_000,Duration=15_000_000;
    private readonly StreamMode mode;
    private readonly int fps;
    private readonly long origin,begin,end;
    private readonly RateStudy rate;
    private readonly Eyes eyes;
    private readonly FieldMeter field=new();
    private readonly Samples time=new(),iso=new(),analog=new(),digital=new();
    private int count,over,both,polls,breaks;
    private ControlExposure controls;
    private long lastPoll=-1,lastReturn=-1,lastCapture,lastAt=-1,lastSource=-1;
    private bool closed;
    private readonly bool asynchronous;
    private int observedBreaks;
    private long observedNumber;

    internal JointStudy(StreamMode mode,long origin,Func<long> now,bool asynchronous=false,int nightFps=0)
    {
        if(origin<0 || mode.Subtype is not ("NV12" or "YUY2" or "MJPG" or "MJPEG" or "RGB32" or "BGRA8"))
            throw new InvalidDataException("mode or origin");
        this.mode=mode;
        this.origin=origin;
        begin=checked(origin+Warmup);
        if(nightFps!=0 && (!asynchronous || nightFps is not (60 or 50 or 30)))
            throw new InvalidDataException("night segment");
        fps=nightFps==0?60:nightFps;
        end=checked(begin+(nightFps==0?Duration:NightDuration));
        rate=new(fps,mode.Width,mode.Height,mode.Numerator,mode.Denominator,1_000_000);
        this.asynchronous=asynchronous;
        eyes=new(begin,end,now,asynchronous);
    }

    internal const long NightDuration=4_000_000;

    internal void Poll(byte[] packed)
    {
        try
        {
            var p=Readings.UnpackPoll(packed);
            if(closed || p.Stage!=fps || p.StartedUs<origin || p.CompletedUs<p.StartedUs ||
                p.StartedUs<lastReturn || lastPoll>=0 && p.StartedUs-lastPoll<1_000_000)
                throw new InvalidDataException("control clock");
            lastPoll=p.StartedUs;
            lastReturn=p.CompletedUs;
            if(lastPoll<begin || lastReturn>=end) return;
            polls++;
            controls=p.Controls;
        }
        catch { Dispose();throw; }
    }

    internal void Accept(FrameKey held,byte[] packed,ReadOnlySpan<byte> raw,Request? request)
    {
        if(asynchronous) throw new InvalidOperationException("delayed consumer");
        var slot=Capture(held,packed,raw,request.HasValue);
        if(request is {} r && slot is {} s) Observe(s,r,raw);
    }

    // A newer exposure can arrive during localization. The discontinuity
    // counter is sampled here and consumed in held-raster order, never early.
    internal ExposureSlot? Capture(FrameKey held,byte[] packed,ReadOnlySpan<byte> raw,bool hasRequest=false)
    {
        try
        {
            var info=Readings.Unpack(held,packed);
            long at=held.ArrivalUs;
            if(closed || held.Stage!=fps || info.Mode!=mode || raw.Length!=Bytes ||
                held.Number<=lastCapture || at<=lastAt || at<origin || at>=end ||
                info.SourceTicks<lastSource || at<begin && hasRequest)
                throw new InvalidDataException("frame, instant or mode");
            bool adjacent=held.Number==lastCapture+1 && lastAt>=begin &&
                (at-lastAt)*mode.Numerator<=1_500_000L*mode.Denominator &&
                info.SourceTicks is long stamp && lastSource>=0 &&
                (UInt128)(stamp-lastSource)*mode.Numerator<=15_000_000UL*mode.Denominator;
            lastCapture=held.Number;
            lastAt=at;
            if(info.SourceTicks is long t) lastSource=t;
            if(at<begin)
            {
                if(info.SourceTicks is long warm) rate.Seed(warm);
                return null;
            }
            if(count==0 && at-begin>250_000 || count>=1024)
                throw new InvalidDataException("late start or frame limit");
            count++;
            bool fresh=rate.Add(info.SourceTicks,at);
            if(!fresh || !adjacent)
            {
                if(count>1) breaks++;
                field.Break();
            }
            var m=info.Metadata;
            if(fresh)
            {
                time.Add(m.ExposureMs);iso.Add(m.Iso);
                analog.Add(m.AnalogGain);digital.Add(m.DigitalGain);
                if(m.ExposureMs.HasValue && m.Iso.HasValue) both++;
                if(m.ExposureMs>1000d*mode.Denominator/mode.Numerator+.1) over++;
                field.Add(raw,adjacent);
            }
            return new(held,fresh,m,breaks);
        }
        catch { Dispose();throw; }
    }

    internal void Observe(ExposureSlot slot,Request request,ReadOnlySpan<byte> raw)
    {
        try
        {
            if(closed || slot.Key.Number<=observedNumber || slot.Key.Number>lastCapture ||
                slot.Breaks<observedBreaks || slot.Breaks>breaks || raw.Length!=Bytes ||
                slot.Key.ArrivalUs<begin || slot.Key.ArrivalUs>=end || slot.Key.Stage!=fps)
                throw new InvalidDataException("invalid exposure slot");
            if(slot.Breaks!=observedBreaks) eyes.Break();
            observedBreaks=slot.Breaks;
            observedNumber=slot.Key.Number;
            eyes.Observe(slot.Key,request,slot.Fresh,slot.Exposure,raw);
        }
        catch { Dispose();throw; }
    }

    // Caller abandons via Dispose on loss of focus, cancellation, or failure.
    // No path exposes a partial report, and no report can be read twice.
    internal Report Complete(long stoppedUs,long releasedUs,bool clean)
    {
        try
        {
            if(closed || !clean || stoppedUs<end || stoppedUs-end>=500_000 ||
                releasedUs<stoppedUs || releasedUs<lastReturn || releasedUs<eyes.LastWork ||
                count==0 || end-lastAt>250_000)
                throw new InvalidDataException("incomplete interval or release");
            var (light,steps)=field.Read();
            var exposure=new Exposure(time.Read(),iso.Read(),analog.Read(),digital.Read(),over,both,polls,controls);
            return new(mode,rate.Finish(),exposure,light,steps,eyes.Read(),breaks);
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        if(closed) return;
        closed=true;
        rate.Clear();eyes.Clear();field.Clear();
        time.Clear();iso.Clear();analog.Clear();digital.Clear();
        count=over=both=polls=breaks=0;
        observedBreaks=0;observedNumber=0;
        lastPoll=lastReturn=lastCapture=lastAt=lastSource=0;
        controls=default;
    }
}
