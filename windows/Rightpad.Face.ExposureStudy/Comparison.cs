namespace Rightpad.Face.ExposureStudy;

internal readonly record struct ExposureStats(RangeStats TimeMs,RangeStats Iso,RangeStats Analog,
    RangeStats Digital,int BeyondPeriod,int At6400);
internal readonly record struct StudyRow(StreamMode Mode,RateReport Rate,ExposureStats Exposure,
    ControlExposure[] Polls,RangeStats Light,RangeStats Steps,PairStats Eyes);

// Each input is a borrowed, decoded frame, with provenance validated at the source.
// All timestamps except SourceTicks use a shared monotonic clock in microseconds.
internal sealed class Interval : IDisposable
{
    internal const long Warmup=1_000_000, Duration=4_000_000;
    internal const int Bytes=3840*2160*4;
    private readonly StreamMode mode;
    private readonly int stage;
    private readonly long begin,end;
    private readonly RateStudy rate;
    private readonly Samples time=new(),iso=new(),analog=new(),digital=new();
    private readonly FieldMeter field=new();
    private readonly PairMeter eyes;
    private readonly List<ControlExposure> controls=[];
    private long? lastPoll,lastReturn;
    private long lastNumber,lastUs=-1,lastSource=-1;
    private int over,at6400,measured;

    internal Interval(int fps,StreamMode mode,long start)
    {
        if (start<0 || mode.Subtype is not ("NV12" or "YUY2" or "MJPG" or "MJPEG" or "RGB32" or "BGRA8"))
            throw new InvalidDataException("unrecognized stream");
        stage=fps;
        this.mode=mode;
        rate=new(fps,mode.Width,mode.Height,mode.Numerator,mode.Denominator,1_000_000);
        begin=checked(start+Warmup);
        end=checked(begin+Duration);
        eyes=new(begin,end);
    }

    internal void Poll(PollResult poll)
    {
        if (poll.Stage!=stage || poll.CompletedUs<poll.StartedUs || poll.StartedUs<lastReturn ||
            (lastPoll.HasValue && poll.StartedUs-lastPoll.Value<1_000_000))
            throw new InvalidDataException("control poll order or stage");
        if (poll.StartedUs<begin || poll.CompletedUs>=end) return;
        lastPoll=poll.StartedUs;
        lastReturn=poll.CompletedUs;
        controls.Add(poll.Controls);
    }

    internal void Accept(FrameKey key,FrameInfo frame,ReadOnlySpan<byte> pixels,Sites? sites)
    {
        long at=key.ArrivalUs;
        if (key.Stage!=stage || frame.Mode!=mode || pixels.Length!=Bytes ||
            key.Number<=lastNumber || at<=lastUs || at<begin-Warmup || at>=end ||
            frame.SourceTicks is <0 || frame.SourceTicks<lastSource)
            throw new InvalidDataException("frame order, mode, buffer or time");
        bool consecutive=key.Number==lastNumber+1 && lastUs>=begin &&
            (at-lastUs)*mode.Numerator<=1_500_000L*mode.Denominator &&
            frame.SourceTicks is long stamp && lastSource>=0 &&
            (UInt128)(stamp-lastSource)*mode.Numerator<=15_000_000UL*mode.Denominator;
        lastNumber=key.Number;
        lastUs=at;
        if (frame.SourceTicks.HasValue) lastSource=frame.SourceTicks.Value;
        if (at<begin)
        {
            if (frame.SourceTicks is long warm) rate.Seed(warm);
            return;
        }
        if (measured==0 && at-begin>250_000)
            throw new InvalidDataException("missing start");
        if (++measured>1024) throw new InvalidDataException("frame limit");
        if (!rate.Add(frame.SourceTicks,at))
        {
            field.Break();eyes.Break();return;
        }
        var meta=frame.Metadata;
        time.Add(meta.ExposureMs);iso.Add(meta.Iso);analog.Add(meta.AnalogGain);digital.Add(meta.DigitalGain);
        // Allow small rounding differences. An overrun is a diagnostic, not proof of a slow sensor.
        if (meta.ExposureMs>1000d*mode.Denominator/mode.Numerator+.1) over++;
        if (meta.Iso==6400) at6400++;
        field.Add(pixels,consecutive);
        if (!consecutive) eyes.Break();
        // No scheduled localization differs from a requested but lost localization.
        if (sites.HasValue) eyes.Add(key,sites.Value,pixels);
    }

    internal StudyRow Finish(long stoppedUs)
    {
        if (stoppedUs<end || stoppedUs-end>=500_000 || measured<2 || end-lastUs>250_000)
            throw new InvalidDataException("incomplete timeline");
        var stamp=rate.Finish();
        var (levels,steps)=field.Read();
        return new(mode,stamp,new(time.Read(),iso.Read(),analog.Read(),digital.Read(),over,at6400),
            controls.ToArray(),levels,steps,eyes.Read());
    }

    public void Dispose()
    {
        time.Clear();iso.Clear();analog.Clear();digital.Clear();field.Clear();eyes.Clear();
        rate.Clear();
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(controls).Clear();
        controls.Clear();
    }
}

// A format change belongs to a future authorized source. This state machine only
// accepts the observed format, never negotiates one or silently substitutes it.
internal sealed class Comparison : IDisposable
{
    private readonly List<StudyRow> rows=[];
    private Interval? active;
    private long prior;
    private bool closed;

    internal void Start(int fps,StreamMode mode,long now)
    {
        try
        {
            if (closed || active!=null || now<prior || fps!=(rows.Count switch {0=>60,1=>50,2=>30,_=>-1}))
                throw new InvalidOperationException("stage order");
            active=new(fps,mode,now);
        }
        catch { Dispose();throw; }
    }

    private Interval Current=>active??throw new InvalidOperationException("no active stage");

    internal void Poll(PollResult poll)
    {
        try { Current.Poll(poll); }
        catch { Dispose();throw; }
    }

    internal void Accept(FrameKey key,FrameInfo frame,ReadOnlySpan<byte> pixels,Sites? sites)
    {
        try { Current.Accept(key,frame,pixels,sites); }
        catch { Dispose();throw; }
    }

    internal void End(long stoppedUs,long releasedUs,bool cleanRelease)
    {
        try
        {
            if (!cleanRelease || releasedUs<stoppedUs) throw new InvalidDataException("release failed");
            rows.Add(Current.Finish(stoppedUs));
            Current.Dispose();active=null;
            prior=releasedUs;
        }
        catch { Dispose();throw; }
    }

    internal StudyRow[] Complete()
    {
        if (closed || active!=null || rows.Count!=3) { Dispose();return []; }
        var result=rows.ToArray();
        rows.Clear();
        Dispose();
        return result;
    }

    public void Dispose()
    {
        active?.Dispose();active=null;
        foreach (var row in rows) Array.Clear(row.Polls);
        rows.Clear();closed=true;
    }
}
