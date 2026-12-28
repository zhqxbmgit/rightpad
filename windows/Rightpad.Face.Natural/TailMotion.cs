using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Contrast boundaries, not anatomical lid labels. Only the free lamps can
// use two common regions. The guided comparison retains the original three.
// Coordinates in the unmirrored native raster. Times are monotonic microseconds.
internal sealed class TailMotion(bool allowPartial=false)
{
    internal readonly record struct Site(double X,double Y,double Width)
    {
        internal bool Valid=>X is >=0 and <3840 && Y is >=0 and <2160 && Width is >=80 and <=384;
    }
    internal readonly record struct Edges(double Top,double Bottom)
    {
        internal Travel From(Edges origin)=>new(Top-origin.Top,origin.Bottom-Bottom);
    }
    // Both positive directions point toward closure. Units are percent of eye width.
    internal readonly record struct Travel(double Down,double Up)
    {
        internal double Net=>Down+Up;
        internal Travel Add(Travel value,double weight)=>new(Down+value.Down*weight,Up+value.Up*weight);
    }
    // The same region mask is applied to BOTH eyes over the ENTIRE interval.
    internal readonly record struct Profile(Edges Inner,Edges Center,Edges Outer,int Mask)
    {
        internal Change From(Profile origin,int mask)=>new(
            (mask&1)!=0 ? Inner.From(origin.Inner) : default,
            (mask&2)!=0 ? Center.From(origin.Center) : default,
            (mask&4)!=0 ? Outer.From(origin.Outer) : default,mask);
    }
    internal readonly record struct Change(Travel Inner,Travel Center,Travel Outer,int Mask=7)
    {
        internal double Net=>(Inner.Net+Center.Net+Outer.Net)/(Mask==7 ? 3 : 2);
        internal Change Add(Change value,double weight)=>new(Inner.Add(value.Inner,weight),
            Center.Add(value.Center,weight),Outer.Add(value.Outer,weight),value.Mask);
    }
    internal readonly record struct Motion(Change Travel,Change Mean,double Speed,double? OnsetMs);
    internal readonly record struct Result(double SpanMs,Motion Left,Motion Right,bool StrictAvailable=true)
    {
        internal double MeanLead=>Left.Mean.Net-Right.Mean.Net;
        // A description of the observed movement only. It cannot certify intent.
        internal Side Leading=>MeanLead>=.65 && Left.Travel.Net>=1 && Left.Travel.Net>=Right.Travel.Net-.5 ?
            Side.Left : MeanLead<=-.65 && Right.Travel.Net>=1 && Right.Travel.Net>=Left.Travel.Net-.5 ?
            Side.Right : Side.None;
    }

    private static bool Enough(int mask)=>mask is 3 or 5 or 6 or 7;
#if !PERSONAL_REPLAY
    // Scan from the skin on each side. Crossing the iris is not required:
    // the lower boundary can be either brighter or darker than nearby skin.
    private static bool Strip(ReadOnlySpan<byte> raw,double cx,double cy,double dx,double dy,
        int radius,out int upper,out int lower)
    {
        upper=lower=0;
        Span<int> gray=stackalloc int[203];
        int count=2*radius+1,margin=radius/6;
        int top=0,bottom=0;
        for(int i=0;i<count;i++)
        {
            int x=(int)Math.Round(cx-dy*(i-radius)),y=(int)Math.Round(cy+dx*(i-radius));
            if(x<1 || x>=3839 || y<0 || y>=2160) return false;
            int p=(y*3840+x)*4,sum=0;
            for(int k=p-4;k<=p+4;k+=4) sum+=29*raw[k]+150*raw[k+1]+77*raw[k+2];
            gray[i]=sum/(3*256);
            if(i<margin) top+=gray[i];
            if(i>=count-margin) bottom+=gray[i];
        }
        top/=margin;
        bottom/=margin;
        if(Math.Min(top,bottom)<24) return false;
        int threshold=Math.Max(14,Math.Min(top,bottom)/7);
        int dark=0,light=0;
        upper=lower=-1;
        for(int i=margin;i<count-margin;i++)
        {
            int delta=gray[i]-top-(bottom-top)*i/(count-1);
            dark=delta<=-threshold ? dark+1 : 0;
            light=delta>=threshold ? light+1 : 0;
            if(upper<0 && dark>=3) upper=i-2;
            if(upper>=0 && (dark>=3 || light>=3)) lower=i;
        }
        return upper>margin && lower<count-margin-1 && lower-upper<1.5*radius;
    }

    private static Edges? Region(ReadOnlySpan<byte> raw,Site site,double dx,double dy,int first,int last)
    {
        int radius=(int)Math.Round(.26*site.Width),n=0;
        Span<int> top=stackalloc int[9],bottom=stackalloc int[9];
        for(int i=first;i<=last;i++)
        {
            double x=i*site.Width/40;
            if(!Strip(raw,site.X+dx*x,site.Y+dy*x,dx,dy,radius,out int a,out int b)) continue;
            top[n]=a-radius;
            bottom[n++]=b-radius;
        }
        if(n<5) return null;
        top[..n].Sort();
        bottom[..n].Sort();
        int mid=n/2;
        if(top[mid]>=bottom[mid]) return null;
        return new(100d*top[mid]/site.Width,100d*bottom[mid]/site.Width);
    }

    internal static Profile? Measure(ReadOnlySpan<byte> raw,Site site,double dx,double dy,bool left,bool partial=false)
    {
        if(raw.Length!=UhdSlots.Bytes || !site.Valid || !(Math.Abs(dx*dx+dy*dy-1)<.001)) return null;
        var a=Region(raw,site,dx,dy,-12,-5);
        var center=Region(raw,site,dx,dy,-4,4);
        var b=Region(raw,site,dx,dy,5,12);
        // Model-left is on image-right. Compare nasal to nasal on both eyes.
        if(!left) (a,b)=(b,a);
        int mask=(a.HasValue ? 1 : 0)|(center.HasValue ? 2 : 0)|(b.HasValue ? 4 : 0);
        if(mask!=7 && (!partial || !Enough(mask))) return null;
        return new(a.GetValueOrDefault(),center.GetValueOrDefault(),b.GetValueOrDefault(),mask);
    }
#endif

    private readonly record struct Sample(long At,Profile Left,Profile Right);
    private readonly Queue<Sample> recent=new(10);
    private long previous;
#if PERSONAL_REPLAY
    // Same clock, masks and window as the live path, starting after pixel measurement.
    internal Result? ObserveProfiles(Profile? left,Profile? right,long at,long now)
#else
    internal Result? Observe(ReadOnlySpan<byte> raw,Site left,Site right,long at,long now)
#endif
    {
        if(at<=previous) { recent.Clear(); throw new InvalidDataException("motion frame order"); }
        if(at-previous>50_000) recent.Clear();
        previous=at;
#if PERSONAL_REPLAY
        if(now<at || now-at>=100_000 || left is not {} l || right is not {} r ||
#else
        double x=left.X-right.X,y=left.Y-right.Y;
        double distance=Math.Sqrt(x*x+y*y);
        if(now<at || now-at>=100_000 || !left.Valid || !right.Valid ||
            distance<Math.Max(left.Width,right.Width) ||
            Measure(raw,left,x/distance,y/distance,true,allowPartial) is not {} l ||
            Measure(raw,right,x/distance,y/distance,false,allowPartial) is not {} r ||
#endif
            !Enough(l.Mask&r.Mask))
        {
            recent.Clear();
            return null;
        }
        while(recent.Count>=10 || recent.TryPeek(out var head) && at-head.At>120_000) recent.Dequeue();
        recent.Enqueue(new(at,l,r));
        // Keep the longest uninterrupted suffix with two or more shared
        // regions. Never treat an absent region as zero motion or switch
        // from one region to another partway through a measurement.
        int mask=7;
        if(allowPartial)
        {
            foreach(var frame in recent) mask&=frame.Left.Mask&frame.Right.Mask;
            while(!Enough(mask))
            {
                recent.Dequeue();
                mask=7;
                foreach(var frame in recent) mask&=frame.Left.Mask&frame.Right.Mask;
            }
        }
        var origin=recent.Peek();
        double span=(at-origin.At)/1000d;
        if(recent.Count<3 || span<50) return null;
        // Trapezoidal integration gives a brief leading motion a signed value
        // even if the companion catches up. No future frames or cue labels.
        Change dl=default,dr=default,meanL=default,meanR=default;
        double lastMs=0;
        double? onsetL=null,onsetR=null;
        long strictStart=0;
        int strictCount=0;
        foreach(var sample in recent)
        {
            // Count what the previous all-regions rule could have measured
            // on this same stream without a second pass over the image.
            if((sample.Left.Mask&sample.Right.Mask)!=7) strictCount=0;
            else if(strictCount++==0) strictStart=sample.At;
            double ms=(sample.At-origin.At)/1000d;
            var a=sample.Left.From(origin.Left,mask);
            var b=sample.Right.From(origin.Right,mask);
            if(a.Net>=1) onsetL??=ms;
            if(b.Net>=1) onsetR??=ms;
            double weight=(ms-lastMs)/(2*span);
            meanL=meanL.Add(dl,weight).Add(a,weight);
            meanR=meanR.Add(dr,weight).Add(b,weight);
            dl=a;
            dr=b;
            lastMs=ms;
        }
        return new(span,new(dl,meanL,1000*dl.Net/span,onsetL),new(dr,meanR,1000*dr.Net/span,onsetR),
            strictCount>=3 && at-strictStart>=50_000);
    }
}
