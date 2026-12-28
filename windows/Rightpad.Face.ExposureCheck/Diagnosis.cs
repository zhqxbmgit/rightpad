using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.ExposureCheck;

internal enum Mode { Unknown, On, Off, Changed, Conflict }
internal readonly record struct Flags(int On,int Off)
{
    internal Flags Add(bool? state)=>state switch
    {
        true=>this with { On=On+1 },false=>this with { Off=Off+1 },null=>this
    };
    public static Flags operator +(Flags a,Flags b)=>new(a.On+b.On,a.Off+b.Off);
}

internal readonly record struct Switches(int Polls,int Known,int Disagreements,Flags Basic,Flags Extended)
{
    internal Switches Add(ControlExposure c)
    {
        bool known=c.RawAuto.HasValue || c.Auto.HasValue;
        bool clash=c.RawAuto.HasValue && c.Auto.HasValue && c.RawAuto!=c.Auto;
        return new(Polls+1,Known+(known?1:0),Disagreements+(clash?1:0),Basic.Add(c.RawAuto),Extended.Add(c.Auto));
    }
    public static Switches operator +(Switches a,Switches b)=>new(a.Polls+b.Polls,a.Known+b.Known,
        a.Disagreements+b.Disagreements,a.Basic+b.Basic,a.Extended+b.Extended);
    // ISO automatic, numeric readings and frame metadata never vote.
    internal Mode State
    {
        get
        {
            if(Disagreements>0) return Mode.Conflict;
            if(Basic is {On:>0,Off:>0} || Extended is {On:>0,Off:>0}) return Mode.Changed;
            return (Basic+Extended) switch
            {
                {On:>0,Off:>0}=>Mode.Conflict, {On:>0}=>Mode.On, {Off:>0}=>Mode.Off, _=>Mode.Unknown
            };
        }
    }
}

internal readonly record struct Totals(int Time,int Iso,int Paired)
{
    internal Totals Add(FrameExposure e)=>new(Time+(e.ExposureMs.HasValue?1:0),Iso+(e.Iso.HasValue?1:0),
        Paired+(e.ExposureMs.HasValue && e.Iso.HasValue?1:0));
    public static Totals operator +(Totals a,Totals b)=>new(a.Time+b.Time,a.Iso+b.Iso,a.Paired+b.Paired);
}

internal sealed class Counts<T> where T:struct,Enum
{
    private readonly int[] bins=new int[Enum.GetValues<T>().Length];
    internal void Add(T state)=>bins[Convert.ToInt32(state)]++;
    internal int this[T state]=>bins[Convert.ToInt32(state)];
    internal int Total=>bins.Sum();
}

internal sealed class Segment
{
    internal readonly Counts<CaptureState> Root=new();
    internal readonly Counts<FieldState> Time=new(),Iso=new();
    internal int Received,Repeated,Unstamped,Crossing;
    internal int Fresh=>Received-Repeated-Unstamped;
    internal Totals Before,After,Valid;
    internal Switches Controls;

    internal void Tally(Reading r,FrameExposure decoded,bool fresh,bool hasClock)
    {
        Root.Add(r.Capture);
        Time.Add(r.Time);
        Iso.Add(r.Iso);
        Before=Before.Add(r.Frame);
        After=After.Add(decoded);
        Received++;
        if(fresh) Valid=Valid.Add(decoded);
        else if(hasClock) Repeated++;
        else Unstamped++;
    }

    internal void Verify()
    {
        int blocked=Received-Root[CaptureState.Available];
        if(Received==0 || Root.Total!=Received || Time.Total!=Received || Iso.Total!=Received ||
            Time[FieldState.Blocked]!=blocked || Iso[FieldState.Blocked]!=blocked ||
            Before.Time!=Time[FieldState.UInt32]+Time[FieldState.UInt64] ||
            Before.Iso!=Iso[FieldState.UInt32] || Before!=After || Fresh<0 ||
            Valid.Time>Math.Min(Fresh,After.Time) || Valid.Iso>Math.Min(Fresh,After.Iso) ||
            Valid.Paired>Math.Min(After.Paired,Math.Min(Valid.Time,Valid.Iso)))
            throw new InvalidDataException("incomplete period or count mismatch");
    }
}

internal enum StreamKind { VideoRecord, VideoPreview }
internal readonly record struct Route(StreamKind Kind,StreamMode Source,string Delivered)
{
    internal bool Valid=>Kind is StreamKind.VideoRecord or StreamKind.VideoPreview &&
        RateStudy.Matches(60,Source.Width,Source.Height,Source.Numerator,Source.Denominator) &&
        Source.Subtype is "NV12" or "YUY2" or "MJPG" or "MJPEG" or "RGB32" or "BGRA8" &&
        Delivered=="BGRA8";
}

internal sealed record Report(Route Path,Segment Warm,Segment Early,Segment Late)
{
    internal Segment[] Parts=>[Warm,Early,Late];
    internal Switches Observed=>Early.Controls+Late.Controls;
    internal string Finding
    {
        get
        {
            var both=Early.Valid+Late.Valid;
            if(Early.Valid.Paired>0 && Late.Valid.Paired>0) return "前后两段都读到了同一帧的曝光时间和 ISO。";
            if(Late.Valid.Paired>0) return "前 4 秒没有成对读数，后 11 秒出现了。";
            if(Early.Valid.Paired>0) return "只有前 4 秒读到同一帧的曝光时间和 ISO。";
            if(both.Time>0 && both.Iso>0) return "两项都出现过，但分别来自不同帧。";
            if(both.Time>0) return "有效帧只读到曝光时间，缺少 ISO。";
            if(both.Iso>0) return "有效帧只读到 ISO，缺少曝光时间。";
            if(Early.Fresh+Late.Fresh==0) return "没有可核对时间的有效帧，无法判断逐帧读数。";
            if(Early.After+Late.After!=default) return "有读数的帧都缺少时间戳或时间戳重复。";
            if(Warm.Valid!=default) return "只有预热时读到了逐帧信息。";
            if(Early.Root[CaptureState.Missing]+Late.Root[CaptureState.Missing]==Early.Received+Late.Received)
                return "正式统计期间，收到的帧都缺少曝光属性子表。";
            return "正式统计期间，两项都没有有效读数。请查看诊断明细。";
        }
    }
}
