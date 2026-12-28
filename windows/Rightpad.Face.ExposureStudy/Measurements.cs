namespace Rightpad.Face.ExposureStudy;

// Bounded to a single measurement interval. No timing or pixel sequences escape.
internal readonly record struct RangeStats(int Count,double? P05,double? Median,double? P95)
{
    internal double? Swing => Count>=2 ? P95-P05 : null;
}

internal sealed class Samples
{
    private readonly List<double> values=[];
    internal void Add(double? x)
    {
        if (x is not double value) return;
        if (!double.IsFinite(value) || values.Count>=1024)
            throw new InvalidDataException("bad measurement or study size");
        values.Add(value);
    }
    internal RangeStats Read()
    {
        if (values.Count==0) return default;
        values.Sort();
        double P(int p)=>values[(values.Count*p-1)/100];
        return new(values.Count,P(5),P(50),P(95));
    }
    internal void Clear()
    {
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(values).Clear();
        values.Clear();
    }
}

internal readonly record struct EyeStats(RangeStats Light,double Contrast,double Edge,double Residual,
    double Black,double White);
internal readonly record struct PairStats(int Count, double Coverage, double GapMs, EyeStats? Left,
    EyeStats? Right, double? Difference, int Direction)
{
    internal bool Comparable=>Left.HasValue && Right.HasValue;
}
internal sealed class EyeSummary
{
    private readonly Samples light=new(),contrast=new(),edge=new(),residual=new(),black=new(),white=new();
    internal void Add(EyeQuality q)
    {
        light.Add(q.Light);contrast.Add(q.Contrast);edge.Add(q.Edge);
        residual.Add(q.Residual);black.Add(q.Black);white.Add(q.White);
    }
    internal EyeStats Read()=>new(light.Read(),contrast.Read().Median!.Value,edge.Read().Median!.Value,
        residual.Read().Median!.Value,black.Read().Median!.Value,white.Read().Median!.Value);
    internal void Clear()
    {
        light.Clear();contrast.Clear();edge.Clear();residual.Clear();black.Clear();white.Clear();
    }
}

internal readonly record struct Sites(FrameKey Key,long ReceivedUs,EyeSite? Left,EyeSite? Right,double Dx,double Dy)
{
    // Inverse of the unmirrored 2x downsample + rotation used by TailPixels.Site.
    // Coordinates here are external verified 1080p positions, never inferred from brightness.
    internal static Sites Upright(FrameKey key,long at,EyeSite l, EyeSite r,int angle)
    {
        bool Valid(EyeSite p)=>p.X is >=0 and <1920 && p.Y is >=0 and <1080 && p.Width is >=40 and <=192;
        if (!Valid(l) || !Valid(r) || l.X<=r.X || Math.Abs(l.Y-r.Y)>(l.X-r.X)*.5)
            return new(key,at,null,null,1,0);
        double radians=angle*Math.PI/180;
        var (s,c)=Math.SinCos(radians);
        EyeSite Map(EyeSite p)
        {
            double x=2*(p.X-959.5), y=2*(p.Y-539.5);
            return new(1919.5+c*x+s*y,1079.5-s*x+c*y,p.Width*2);
        }
        var (dy,dx)=Math.SinCos(Math.Atan2(l.Y-r.Y,l.X-r.X)-radians);
        return new(key,at,Map(l),Map(r),dx,dy);
    }
}

internal sealed class PairMeter
{
    private readonly EyeSummary left=new(),right=new();
    private readonly Samples gap=new();
    private readonly long begin,end;
    private long previous,covered,longest,lastReceipt;
    internal PairMeter(long begin,long end)
    {
        this.begin=previous=begin;
        this.end=end;
    }
    private int count,darkerLeft,darkerRight;
    private bool connected;
    internal void Break()=>connected=false;
    internal void Add(FrameKey key,Sites sites,ReadOnlySpan<byte> pixels)
    {
        if (sites.Key!=key || sites.ReceivedUs<key.ArrivalUs || sites.ReceivedUs<=lastReceipt)
            throw new InvalidDataException("wrong eye receipt");
        lastReceipt=sites.ReceivedUs;
        if (lastReceipt>=end || lastReceipt-key.ArrivalUs>=100_000) { Break();return; }
        var pair=EyeMeasure.Read(pixels,sites.Left,sites.Right,sites.Dx,sites.Dy);
        if (pair.Left is not {} l || pair.Right is not {} r) { Break();return; }
        long delta=key.ArrivalUs-previous;
        longest=Math.Max(longest,delta);
        if (connected && delta<=100_000) covered+=delta;
        previous=key.ArrivalUs;
        connected=true;
        count++;
        left.Add(l);right.Add(r);
        double d=l.Light-r.Light;
        gap.Add(Math.Abs(d));
        if (d<=-.5) darkerLeft++;
        if (d>=.5) darkerRight++;
    }
    internal PairStats Read()
    {
        bool ok=count>=20 && covered*10>=(end-begin)*7;
        int side=darkerLeft*2>count ? -1 : darkerRight*2>count ? 1 : 0;
        return new(count,100d*covered/(end-begin),Math.Max(longest,end-previous)/1000d,
            ok?left.Read():null,ok?right.Read():null,ok?gap.Read().Median:null,ok?side:0);
    }
    internal void Clear()
    {
        left.Clear();right.Clear();gap.Clear();
        previous=lastReceipt=covered=longest=count=darkerLeft=darkerRight=0;
        connected=false;
    }
}

// A sparse fixed field, separate from eyes. Brightness excursions are not a flicker diagnosis.
internal sealed class FieldMeter
{
    private readonly Samples levels=new(),steps=new();
    private double? previous;
    internal void Break()=>previous=null;
    internal void Add(ReadOnlySpan<byte> raw,bool contiguous)
    {
        long sum=0;
        for (int y=30;y<2160;y+=60)
        for (int x=30;x<3840;x+=60)
        {
            int i=4*(y*3840+x);
            sum+=114*raw[i]+587*raw[i+1]+299*raw[i+2];
        }
        double level=sum/(1000d*64*36);
        levels.Add(level);
        if (contiguous && previous.HasValue) steps.Add(Math.Abs(level-previous.Value));
        previous=level;
    }
    internal (RangeStats Levels,RangeStats Steps) Read()=>(levels.Read(),steps.Read());
    internal void Clear() { levels.Clear();steps.Clear();Break(); }
}
