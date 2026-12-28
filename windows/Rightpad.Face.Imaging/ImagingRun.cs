#if IMAGING_TAIL
extern alias capture;
#endif
using System.Diagnostics;
using System.IO;
#if IMAGING_TAIL
using Optics=capture::Rightpad.Face.Natural.Optics;
using Reading=capture::Rightpad.Face.Natural.Reading;
using TailEyeFeed=capture::Rightpad.Face.Natural.TailEyeFeed;
#else
using Rightpad.Face.Natural;
#endif

namespace Rightpad.Face.Imaging;

// A label supplied by the source after confirmation, never a camera command.
internal enum Exposure
{
    Current, Face, Global, GlobalPlus, FacePlus, Manual,
    PatternDark, PatternShade, PatternEven, PatternBright, PatternLoss
}

internal static class ExposureNames
{
    internal static string Caption(this Exposure label)=>label switch
    {
        Exposure.Current=>"当前设置", Exposure.Face=>"人脸 0 EV", Exposure.Global=>"全局 0 EV",
        Exposure.GlobalPlus=>"全局 +1 EV", Exposure.FacePlus=>"人脸 +1 EV", Exposure.Manual=>"手动曝光",
        Exposure.PatternDark=>"光线不足", Exposure.PatternShade=>"单侧偏暗", Exposure.PatternEven=>"均匀照明",
        Exposure.PatternBright=>"过亮偏软", Exposure.PatternLoss=>"定位中断",
        _=>throw new ArgumentOutOfRangeException(nameof(label))
    };
}

internal readonly record struct Detail(double Light,double Contrast,double Edge,double Residual,
    double Black,double White,double Width);
internal readonly record struct Pair(long At,Detail? Left,Detail? Right);
internal readonly record struct Typical(Detail Value,double Swing);
internal readonly record struct Result(Exposure Label,int Coverage,int LongestMs,int Count,
    Typical? Left,Typical? Right,double? Difference,int Direction)
{
    internal bool Comparable=>Left.HasValue && Right.HasValue;
}

// Bounded, unordered aggregates. Neither timestamps nor locations enter results.
internal sealed class Distribution(int max)
{
    private readonly int[] bins=new int[max*10+1];
    private int count;
    internal void Add(double value)
    {
        int i=checked((int)Math.Round(value*10));
        if((uint)i>=(uint)bins.Length) throw new InvalidDataException("optical range");
        bins[i]++;
        count++;
    }
    internal double P(int percent)
    {
        int n=(count*percent+99)/100;
        if(n>0)
            for(int i=0;i<bins.Length;i++) if((n-=bins[i])<=0) return i/10d;
        throw new InvalidOperationException("missing observation");
    }
    internal void Clear() { Array.Clear(bins); count=0; }
}

internal sealed class EyeTotals
{
    private readonly Distribution light=new(255),contrast=new(255),edge=new(1020),
        residual=new(255),black=new(100),white=new(100),width=new(240);
    internal void Add(Detail d)
    {
        light.Add(d.Light); contrast.Add(d.Contrast); edge.Add(d.Edge);
        residual.Add(d.Residual); black.Add(d.Black); white.Add(d.White); width.Add(d.Width);
    }
    internal Typical Read()=>new(new(light.P(50),contrast.P(50),edge.P(50),residual.P(50),
        black.P(50),white.P(50),width.P(50)),light.P(95)-light.P(5));
    internal void Clear()
    {
        light.Clear(); contrast.Clear(); edge.Clear(); residual.Clear();
        black.Clear(); white.Clear(); width.Clear();
    }
}

internal sealed class ImagingRun : IDisposable
{
    internal static long T(int ms)=>Stopwatch.Frequency*ms/1000;
    internal const int SettleMs=1000, MeasureMs=4000, PeriodMs=SettleMs+MeasureMs;
    private readonly object gate=new();
    private readonly List<Result> results=[];
    private readonly Distribution difference=new(255);
    private readonly EyeTotals left=new(),right=new();
    private TailEyeFeed? feed;
    private Pair pending;
    private long start,first,end,sequence,stamp,lastReceipt,lastPair,covered,longest;
    private bool contiguous,closed;
    private int pairs,darkerLeft,darkerRight;
    private Exposure label;

    internal void Begin(Exposure group,long now)
    {
        lock(gate)
        {
            if(closed || feed!=null || now<=0 || now<end || !Enum.IsDefined(group) ||
                results.Count>0 && (group==Exposure.Current || results[0].Label==Exposure.Current) ||
                results.Count>=5 || results.Count>0 && (results[0].Label>=Exposure.PatternDark)!=(group>=Exposure.PatternDark) ||
                results.Exists(r=>r.Label==group))
                throw new InvalidOperationException("invalid group transition");
            label=group;
            start=now;
            first=checked(start+T(SettleMs));
            end=checked(first+T(group==Exposure.Current?15000:MeasureMs));
            lastPair=first;
            feed=new TailEyeFeed();
        }
    }

    // Optics(true,true) accompanies the verified RFE1 model raster. A zero
    // intensity is a measurement. The -1 sentinel is reserved for missing data.
    private static Detail? Read(int side,Reading r,byte[] ticket,Optics optics,byte[] image)
    {
        int x=BitConverter.ToInt32(ticket,16+8*side), y=BitConverter.ToInt32(ticket,20+8*side);
        double V(int index)=>BitConverter.ToDouble(optics.Buffer,index*8);
        int k=7+7*side;
        double w=V(k),l=V(k+3),c=V(k+4),e=V(k+6),n=V(21+side);
        if(x==-1 && y==-1 && l==-1 && c==-1 && e==-1 && n==-1) return null;
        if(!r.Found || x is <0 or >=1920 || y is <0 or >=1080 || !(w is >=4 and <=2203) ||
            !(l is >=0 and <=255.001) || !(c is >=0 and <=255.001) ||
            !(e is >=0 and <=1020.001) || !(n is >=0 and <=255.001) ||
            !double.IsFinite(r.Values[side]) || r.Values[side]>100)
            throw new InvalidDataException("inconsistent eye data");
        if(r.Values[side]<0 || w>TailEyeFeed.W || x<TailEyeFeed.W/2 || x>1920-TailEyeFeed.W/2 ||
            y<TailEyeFeed.H/2 || y>1080-TailEyeFeed.H/2) return null;
        int rx=(int)Math.Round(w*.625), ry=(int)Math.Round(w*.33);
        if(ry<2 || x-rx<0 || x+rx>=1920 || y-ry<0 || y+ry>=1080) return null;
        // Same inclusive, eye-width-relative patch as natural.py. Read in place.
        int black=0,white=0;
        for(int j=y-ry;j<=y+ry;j++)
        {
            int p=(j*1920+x-rx)*4;
            for(int i=0;i<=rx*2;i++,p+=4)
            {
                int lum=image[p]*114+image[p+1]*587+image[p+2]*299;
                if(lum<=5000) black++;
                if(lum>=250000) white++;
            }
        }
        int count=(2*rx+1)*(2*ry+1);
        return new(l,c,e,n,black*100d/count,white*100d/count,w);
    }

    // Called synchronously while the supplier still owns the upright 1080p
    // raster. The only retained pixels are the replaceable 240x132 pair.
    // The existing Natural assembly has its own internal Reading/Optics types.
    // Accept primitive fields from that boundary without retaining its objects.
    private readonly Optics adapter=new(true,true);
    internal bool Receive(Exposure group,long number,long at,bool found,ReadOnlySpan<double> scores,
        ReadOnlySpan<byte> opticalReceipt,byte[] image,byte[] ticket,long now)
    {
        lock(gate)
        {
            if(closed || feed==null || group!=label) return false;
            if(scores.Length!=5 || opticalReceipt.Length!=adapter.Buffer.Length)
            {
                Dispose();
                throw new InvalidDataException("truncated RFE1");
            }
            var r=new Reading(at,found,scores.ToArray());
            try
            {
                opticalReceipt.CopyTo(adapter.Buffer);
                return Submit(group,number,r,adapter,image,ticket,now);
            }
            finally { Array.Clear(adapter.Buffer); Array.Clear(r.Values); }
        }
    }

    internal bool Submit(Exposure group,long number,Reading r,Optics optics,byte[] image,byte[] ticket,long now)
    {
        lock(gate)
        {
            if(closed || feed==null || group!=label || r.At<start || r.At>=end ||
                now>=end || number<=sequence || r.At<=stamp || now<lastReceipt) return false;
            try
            {
                if(now<r.At || ticket.Length!=TailEyeFeed.Bytes || BitConverter.ToInt64(ticket)!=number ||
                    BitConverter.ToInt64(ticket,8)!=r.At || r.Values.Length<2 ||
                    image.Length!=1920*1080*4 || optics.Buffer.Length!=23*8)
                    throw new InvalidDataException("frame mismatch");
                sequence=number; stamp=r.At; lastReceipt=now;
                if(now-r.At>=T(150))
                {
                    contiguous=false;
                    pending=default;
                    feed.Close();
                    feed=new TailEyeFeed();
                    return false;
                }
                Detail? a=Read(0,r,ticket,optics,image), b=Read(1,r,ticket,optics,image);
                feed.Publish(number,r,optics,image,ticket);
                pending=new(r.At,a,b);
                if(r.At<first) return true;
                if(a==null || b==null) { contiguous=false; return true; }
                long gap=r.At-lastPair;
                if(contiguous && gap<=T(100)) covered+=gap;
                longest=Math.Max(longest,gap);
                lastPair=r.At;
                contiguous=true;
                pairs++;
                left.Add(a.Value);
                right.Add(b.Value);
                difference.Add(Math.Abs(a.Value.Light-b.Value.Light));
                if(a.Value.Light-b.Value.Light>=.5) darkerRight++;
                if(b.Value.Light-a.Value.Light>=.5) darkerLeft++;
                return true;
            }
            catch { Dispose(); throw; }
        }
    }

    internal Pair Take(long now,byte[] a,byte[] b)
    {
        lock(gate)
        {
            Array.Clear(a); Array.Clear(b);
            Pair pair=pending;
            pending=default;
            if(feed==null || pair.At<=0 || feed.Take(now,a,b,out var l,out var r)!=pair.At) return default;
            if(now>=end || now<pair.At || now-pair.At>=T(150))
            {
                Array.Clear(a); Array.Clear(b);
                return default;
            }
            if(!l.Valid || !pair.Left.HasValue) Array.Clear(a);
            if(!r.Valid || !pair.Right.HasValue) Array.Clear(b);
            return pair;
        }
    }

    internal Result FinishGroup(long now)
    {
        lock(gate)
        {
            if(closed || feed==null || now<end) throw new InvalidOperationException("group incomplete");
            long duration=end-first;
            bool usable=covered*10>=duration*7 && pairs>=20;
            int direction=usable && darkerLeft*2>pairs ? -1 : usable && darkerRight*2>pairs ? 1 : 0;
            var row=new Result(label,(int)(100*covered/duration),
                (int)Math.Round(1000d*Math.Max(end-lastPair,longest)/Stopwatch.Frequency),
                pairs,usable?left.Read():null,usable?right.Read():null,usable?difference.P(50):null,direction);
            results.Add(row);
            ClearGroup();
            return row;
        }
    }

    // No comparison is published on cancellation or a failed source shutdown.
    internal Result[] Release(bool clean)
    {
        lock(gate)
        {
            try { return !closed && clean && feed==null && (results.Count>=2 ||
                results is [{Label:Exposure.Current}]) ? results.ToArray() : []; }
            finally { Dispose(); }
        }
    }

    private void ClearGroup()
    {
        feed?.Close(); feed=null; pending=default;
        left.Clear(); right.Clear(); difference.Clear();
        contiguous=false; pairs=darkerLeft=darkerRight=0;
        start=first=stamp=lastReceipt=sequence=lastPair=covered=longest=0;
    }
    public void Dispose()
    {
        lock(gate)
        {
            closed=true;
            ClearGroup();
            results.Clear();
            end=0;
        }
    }
}
