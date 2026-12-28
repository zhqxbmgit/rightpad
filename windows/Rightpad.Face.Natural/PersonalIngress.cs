using System.Diagnostics;

namespace Rightpad.Face.Natural;

// The raw span is consumed synchronously under the original UHD lease.
// Everything delivered to the personal window is numeric, except preview.
internal readonly record struct MeasuredEye(TailMotion.Site Site,double? Band,TailMotion.Profile? Regions,
    double Luma,double Contrast,double Sharpness);
internal enum BoxCheck { Unknown, Unavailable, NearEdge, Inside }
internal readonly record struct PersonalReading(long Number,long Capture,long At,long Measured,
    double Left,double Right,MeasuredEye L,MeasuredEye R,JointReading Joint,bool Missing=false,bool NoSites=false,
    BoxCheck Box=BoxCheck.Unknown);

internal delegate bool PixelObserver(PersonalReading reading,UhdSlots slots,ReadOnlySpan<byte> raw);
internal sealed class PersonalIngress(Func<PersonalReading,bool> publish,bool markGaps=false,bool diagnoseSites=false,
    PixelObserver? observer=null, Action<long,Reading,Optics,byte[],byte[]>? imaging=null,
    FrameTelemetry? telemetry=null,int nightFps=0)
{
    internal FrameTelemetry? Telemetry { get; }=telemetry;
    internal Camera.JointTrace? Trace { get; }=telemetry!=null ? new(nightFps:nightFps) :
        nightFps==0 ? null : throw new InvalidDataException("night frame telemetry required");
    internal TailFraming Preview { get; }=new(false,scale:2,pixels:true);
    internal bool Lost { get; private set; }
    private long lastRequest,lastCapture,lastAt;
    private bool Deliver(PersonalReading p,UhdSlots slots,ReadOnlySpan<byte> raw)=>
        observer==null?publish(p):observer(p,slots,raw);

    internal bool Accept(UhdSlots slots,long number,Reading reading,JointReading joint,int angle,
        ReadOnlySpan<byte> raw,byte[] centers,Optics optics,CancellationToken stop,byte[]? upright=null)
    {
        if(Lost || stop.IsCancellationRequested) return false;
        if(Telemetry!=null && (imaging!=null || observer==null || !markGaps || !diagnoseSites || !slots.Joint))
            throw new InvalidDataException("joint observation isolation");
        long at=reading.At,capture=slots.HeldNumber(at,raw);
        if(Preview.Confirmed==0 || at<=Preview.Confirmed || angle!=-22 || angle!=Preview.Angle ||
            number!=lastRequest+1 || capture<=lastCapture || at<=lastAt || at>Stopwatch.GetTimestamp())
            throw new InvalidDataException("personal clock or ticket");
        if(imaging!=null)
        {
            if(observer!=null || markGaps || diagnoseSites || upright==null ||
                upright.Length!=1920*1080*4 || centers.Length!=TailEyeFeed.Bytes ||
                BitConverter.ToInt64(centers)!=number || BitConverter.ToInt64(centers,8)!=at)
                throw new InvalidDataException("imaging isolation");
            int left=BitConverter.ToInt32(centers,16),right=BitConverter.ToInt32(centers,24);
            if(left>=0 && right>=0 && left<=right) throw new InvalidDataException("eye orientation");
            imaging(number,reading,optics,upright,centers);
            (lastRequest,lastCapture,lastAt)=(number,capture,at);
            return true;
        }
        Preview.Resolution!.Inspect(number,reading,angle,raw,centers,optics,validationOnly:Telemetry!=null);
        optics.Record(reading,validationOnly:Telemetry!=null);
        // The guided recorder and aggregate diagnostics consume explicit gaps.
        if(!reading.Found)
        {
            if(!markGaps || !Deliver(new(number,capture,at,Stopwatch.GetTimestamp(),-1,-1,
                default,default,default,Missing:true),slots,raw)) { Lost=true;return false; }
            (lastRequest,lastCapture,lastAt)=(number,capture,at);
            return true;
        }
        int lx=BitConverter.ToInt32(centers,16),ly=BitConverter.ToInt32(centers,20);
        int rx=BitConverter.ToInt32(centers,24),ry=BitConverter.ToInt32(centers,28);
        var box=BoxCheck.Unknown;
        if(diagnoseSites)
        {
            // Only count proximity to the upright image boundary. The model
            // can omit the oval even when both eye patches are measurable.
            box=BitConverter.ToDouble(optics.Buffer,0)<0?BoxCheck.Unavailable:BoxCheck.Inside;
            for(int i=2;i<=5 && box==BoxCheck.Inside;i++)
                if(BitConverter.ToDouble(optics.Buffer,i*8)<=5) box=BoxCheck.NearEdge;
        }
        // Inspect and Record already checked the ticket and the absent-patch
        // sentinel. A face without both eye patches is a distinct outcome.
        if(diagnoseSites && (lx==-1 || rx==-1))
        {
            (lastRequest,lastCapture,lastAt)=(number,capture,at);
            return Deliver(new(number,capture,at,Stopwatch.GetTimestamp(),reading.Values[0],reading.Values[1],
                default,default,default,NoSites:true,Box:box),slots,raw);
        }
        if(lx<0 || rx<0 || lx<=rx || Math.Abs(ly-ry)>(lx-rx)*.5)
            throw new InvalidDataException("eye orientation or location lost");
        var (sin,cos)=Math.SinCos(angle*Math.PI/180);
        var (dy,dx)=Math.SinCos(Math.Atan2(ly-ry,lx-rx)-angle*Math.PI/180);
        long measured=Stopwatch.GetTimestamp();
        bool fresh=Stopwatch.GetElapsedTime(at,measured).TotalMilliseconds<100;
        MeasuredEye Eye(ReadOnlySpan<byte> raster,int side,int x,int y,double jointWidth)
        {
            double Metric(int i)=>BitConverter.ToDouble(optics.Buffer,(7+side*7+i)*8);
            var site=TailPixels.Site(x,y,2*Metric(0),sin,cos);
            if(!site.Valid || jointWidth>0 && Math.Abs(jointWidth-Metric(0))>.01 ||
                Metric(3)<0 || Metric(4)<0 || Metric(5)<0)
                throw new InvalidDataException("invalid native patch");
            var band=fresh && Telemetry==null ? TailPixels.Measure(raster,site.X,site.Y,dx,dy,site.Width) : null;
            var profile=fresh && Telemetry==null ? TailMotion.Measure(raster,site,dx,dy,side==0,partial:true) : null;
            return new(site,band,profile,Metric(3),Metric(4),Metric(5));
        }
        var l=Eye(raw,0,lx,ly,joint.Left.Width);
        var r=Eye(raw,1,rx,ry,joint.Right.Width);
        if(stop.IsCancellationRequested) return false;
        (lastRequest,lastCapture,lastAt)=(number,capture,at);
        return Deliver(new(number,capture,at,measured,reading.Values[0],reading.Values[1],l,r,joint,Box:box),slots,raw);
    }
}
