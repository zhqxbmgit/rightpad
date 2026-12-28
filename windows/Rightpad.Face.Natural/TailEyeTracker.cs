using System.Diagnostics;
using System.Numerics;
using Site=Rightpad.Face.Natural.TailMotion.Site;

namespace Rightpad.Face.Natural;

// A short independent comparison on one held UHD frame at a time. Never
// supplies scores, action labels, identity or a substitute PersonalReading.
internal sealed partial class TailEyeTracker(UhdSlots slots,Func<long>? clock=null) : IDisposable
{
    internal enum State
    {
        Unseeded, Seeded, Local, Agrees, Disagrees, Timing, Expired, InvalidGuide,
        WeakTexture, Uncertain, Geometry, NoBand
    }
    internal readonly record struct Eyes(Site Left,Site Right)
    {
        internal Vector2 Axis=>Point(Left)-Point(Right);
        internal bool Valid=>Left.Valid && Right.Valid && Axis.X>0 && Math.Abs(Axis.Y)<1.35*Axis.X &&
            Axis.Length()>=1.5*Math.Max(Left.Width,Right.Width) &&
            Axis.Length()<=4*Math.Min(Left.Width,Right.Width);
    }
    internal readonly record struct Guide(long Capture,long At,Eyes Sites);
    internal readonly record struct Result(State Status,Eyes? Estimate=null,int LeftSupport=0,int RightSupport=0);

    private readonly Func<long> now=clock??Stopwatch.GetTimestamp;
    private readonly Patch[] patches=Enumerable.Range(0,16).Select(_=>new Patch()).ToArray();
    private long lastNumber,lastAt,seedAt;
    private int count;
    private Eyes seed;
    private Pose pose;
    private bool disposed;
    private static Vector2 Point(Site site)=>new((float)site.X,(float)site.Y);
    private static long Ms(long ms)=>ms*Stopwatch.Frequency/1000;

    // Only a new, same-frame external pair may seed. On later frames the
    // guide is withheld until the independent estimate has been frozen.
    internal Result Observe(long at,ReadOnlySpan<byte> raw,Guide? guide=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        try
        {
            long number=slots.HeldNumber(at,raw);
            if(number<=lastNumber || at<=lastAt) return Reject(State.Timing);
            long step=at-lastAt;
            (lastNumber,lastAt)=(number,at);
            if(guide is {} g && (g.Capture!=number || g.At!=at || !g.Sites.Valid))
                return Reject(State.InvalidGuide);
            long begin=now();
            if(begin<at || begin-at>=Ms(100) || seedAt!=0 && step>Ms(65)) return Reject(State.Timing);
            if(seedAt!=0 && at-seedAt>=Ms(1500)) return Reject(State.Expired);
            var result=Evaluate(raw,at,guide?.Sites);
            long end=now();
            return end<begin || end-at>=Ms(100) ? Reject(State.Timing) : result;
        }
        catch { Clear();throw; }
    }

    private Result Evaluate(ReadOnlySpan<byte> raw,long at,Eyes? guide)
    {
        if(seedAt==0)
        {
            if(guide is not {} start) return new(State.Unseeded);
            if(!Bands(raw,start)) return Reject(State.NoBand);
            seed=start;
            pose=new(1,0,Vector2.Zero);
            var axis=Vector2.Normalize(start.Axis);
            if(!Select(raw,start.Left,true,axis) || !Select(raw,start.Right,false,axis))
                return Reject(State.WeakTexture);
            seedAt=at;
            return new(State.Seeded);
        }

        Span<Hit> hits=stackalloc Hit[16];
        int n=0;
        for(int i=0;i<count;i++)
        {
            var p=patches[i];
            if(p.Match(raw,pose.Apply(p.Source),out var point))
                hits[n++]=new(p.Source,point,p.Left,p.Side);
        }
        if(n<8) return Reject(State.Uncertain);
        if(!Fit(hits[..n],out var next,out int left,out int right)) return Reject(State.Geometry);
        Eyes local=next.Apply(seed);
        if(!local.Valid || !Plausible(next,local)) return Reject(State.Geometry);
        if(!Bands(raw,local)) return Reject(State.NoBand);
        if(guide is {} check && (!Close(local.Left,check.Left) || !Close(local.Right,check.Right)))
            return Reject(State.Disagrees);
        pose=next;
        return new(guide==null?State.Local:State.Agrees,local,left,right);
    }

    internal static bool Close(Site local,Site other)=>
        Vector2.Distance(Point(local),Point(other))<=.08*local.Width &&
        Math.Abs(local.Width-other.Width)<=.10*local.Width;

    // Surrounds may remain visible when the eye itself is covered.
    // Require independent evidence in both central strips, even for a local
    // comparison. A band alone can be lashes and does not certify visibility.
    private static bool Bands(ReadOnlySpan<byte> raw,Eyes pair)
    {
        var d=Vector2.Normalize(pair.Axis);
        var l=pair.Left;
        var r=pair.Right;
        return TailPixels.Measure(raw,l.X,l.Y,d.X,d.Y,l.Width)!=null &&
            TailPixels.Measure(raw,r.X,r.Y,d.X,d.Y,r.Width)!=null &&
            CentralDetail(raw,l,d) && CentralDetail(raw,r,d);
    }
    // A uniform cover may have two strong borders OUTSIDE the central
    // strips. Look for internal contrast, including a thin closed lash line.
    private static bool CentralDetail(ReadOnlySpan<byte> raw,Site site,Vector2 axis)
    {
        int radius=(int)(site.Width*.12),supported=0;
        for(int col=-4;col<=4;col++)
        {
            double u=col*.06*site.Width;
            int low=255,high=0;
            for(int v=-radius;v<=radius;v++)
            {
                int x=(int)Math.Round(site.X+axis.X*u-axis.Y*v);
                int y=(int)Math.Round(site.Y+axis.Y*u+axis.X*v);
                if(x<1 || x>=3839 || y<0 || y>=2160) return false;
                int p=(y*3840+x)*4;
                int value=(Gray(raw,p-4)+Gray(raw,p)+Gray(raw,p+4))/3;
                low=Math.Min(low,value);
                high=Math.Max(high,value);
            }
            if(high-low>=18) supported++;
        }
        return supported>=4;
    }
    private static int Gray(ReadOnlySpan<byte> raw,int i)=>
        (raw[i]*29+raw[i+1]*150+raw[i+2]*77)>>8;
    private Result Reject(State why) { Clear();return new(why); }
    internal void Clear()
    {
        foreach(var p in patches) p.Clear();
        count=0;
        seedAt=0;
        seed=default;
        pose=default;
    }
    public void Dispose() { Clear();disposed=true; }

    // Fixed reference, no template updates from estimated positions. Patch
    // centers stay away from the moving lids and iris. Normalize the sampling
    // step to native eye width. Select two-dimensional texture within each zone.
    private bool Select(ReadOnlySpan<byte> raw,Site site,bool left,Vector2 axis)
    {
        var down=new Vector2(-axis.Y,axis.X);
        float w=(float)site.Width;
        int first=count,sides=0;
        int stride=Math.Clamp((int)Math.Round(w/125),1,3);
        for(int row=-1;row<=1;row++)
        for(int col=-1;col<=1;col++)
        {
            if(row==0 && col==0) continue;
            float u=col*(row==0?.62f:.41f),v=row*.36f;
            var patch=patches[count];
            double best=0;
            for(int i=-1;i<=1;i++)
            for(int j=-1;j<=1;j++)
            {
                var center=Point(site)+w*((u+j*.05f)*axis+(v+i*.05f)*down);
                patch.Consider(raw,center,stride,ref best);
            }
            if(best<=0) continue;
            patch.Left=left;
            patch.Side=col<0?1:col>0?2:0;
            sides|=patch.Side;
            count++;
        }
        return count-first>=4 && sides==3;
    }

    private sealed class Patch
    {
        private const int R=6,W=2*R+1,N=W*W,Range=18,Step=3,Grid=2*Range/Step+1;
        private readonly byte[] pattern=new byte[N];
        private int stride,sum;
        private double norm;
        internal Vector2 Source;
        internal bool Left;
        internal int Side;

        internal void Clear()
        {
            Array.Clear(pattern);
            Source=default;
            Left=false;
            Side=sum=stride=0;
            norm=0;
        }
        private static bool Inside(int x,int y,int border)=>
            x>=border && x<3840-border && y>=border && y<2160-border;

        internal void Consider(ReadOnlySpan<byte> raw,Vector2 center,int spacing,ref double best)
        {
            int x=(int)Math.Round(center.X),y=(int)Math.Round(center.Y);
            if(!Inside(x,y,R*spacing+Range+2)) return;
            Span<byte> sample=stackalloc byte[N];
            int total=0,square=0,k=0;
            for(int v=-R;v<=R;v++)
            for(int u=-R;u<=R;u++)
            {
                int p=Gray(raw,((y+v*spacing)*3840+x+u*spacing)*4);
                sample[k++]=(byte)p;
                total+=p;
                square+=p*p;
            }
            int variance=N*square-total*total;
            if(variance>=N*N*25)
            {
                double xx=0,xy=0,yy=0;
                for(int v=1;v<W-1;v++)
                for(int u=1;u<W-1;u++)
                {
                    int i=v*W+u;
                    int a=sample[i+1]-sample[i-1],b=sample[i+W]-sample[i-W];
                    xx+=a*a;
                    xy+=a*b;
                    yy+=b*b;
                }
                double strength=(xx+yy-Math.Sqrt((xx-yy)*(xx-yy)+4*xy*xy))/2;
                if(strength>Math.Max(best,9*(W-2)*(W-2)))
                {
                    best=strength;
                    Source=new(x,y);
                    sum=total;
                    norm=Math.Sqrt(variance);
                    stride=spacing;
                    sample.CopyTo(pattern);
                }
            }
            sample.Clear();
        }

        // Zero-mean normalized correlation with a local brightness/contrast
        // floor. The 13x13 dot products and sums fit in signed 32-bit integers.
        private double Score(ReadOnlySpan<byte> tile,int width,int x,int y)
        {
            int total=0,square=0,dot=0,k=0;
            for(int v=0;v<W;v++)
            {
                int start=(y+v*stride)*width+x;
                for(int u=0;u<W;u++)
                {
                    int p=tile[start+u*stride];
                    total+=p;
                    square+=p*p;
                    dot+=pattern[k++]*p;
                }
            }
            int variance=N*square-total*total;
            return variance<N*N*16 ? -1 : (N*dot-sum*total)/(norm*Math.Sqrt(variance));
        }

        internal bool Match(ReadOnlySpan<byte> raw,Vector2 around,out Vector2 point)
        {
            point=default;
            int x=(int)Math.Round(around.X),y=(int)Math.Round(around.Y);
            int border=R*stride+Range+2,width=2*border+1;
            if(!Inside(x,y,border)) return false;
            Span<byte> tile=stackalloc byte[width*width];
            for(int v=0;v<width;v++)
            {
                int p=4*((y-border+v)*3840+x-border);
                for(int u=0;u<width;u++) tile[v*width+u]=(byte)Gray(raw,p+u*4);
            }
            // Search around the last fit, compare only to the original patch.
            Span<double> scores=stackalloc double[Grid*Grid];
            double best=-1;
            int bx=0,by=0,k=0;
            for(int v=-Range;v<=Range;v+=Step)
            for(int u=-Range;u<=Range;u+=Step)
            {
                double score=Score(tile,width,u+Range+2,v+Range+2);
                scores[k++]=score;
                if(score>best) (best,bx,by)=(score,u,v);
            }
            int ax=bx,ay=by;
            for(int v=ay-2;v<=ay+2;v++)
            for(int u=ax-2;u<=ax+2;u++)
            {
                double score=Score(tile,width,u+Range+2,v+Range+2);
                if(score>best) (best,bx,by)=(score,u,v);
            }
            // A second plausible location (e.g. repeating fabric) is unsafe.
            double second=-1;
            int sx=0,sy=0;
            k=0;
            for(int v=-Range;v<=Range;v+=Step)
            for(int u=-Range;u<=Range;u+=Step)
            {
                double score=scores[k++];
                if((u-bx)*(u-bx)+(v-by)*(v-by)>=64 && score>second) (second,sx,sy)=(score,u,v);
            }
            if(second>.55)
                for(int v=sy-1;v<=sy+1;v++)
                for(int u=sx-1;u<=sx+1;u++)
                    second=Math.Max(second,Score(tile,width,u+Range+2,v+Range+2));
            tile.Clear();
            if(best<.80 || best-second<.07 || Math.Max(Math.Abs(bx),Math.Abs(by))>Range) return false;
            point=new(x+bx,y+by);
            return true;
        }
    }

    private readonly record struct Hit(Vector2 From,Vector2 To,bool Left,int Side);
    // One rotation, uniform scale and translation across both eyes.
    private readonly record struct Pose(float A,float B,Vector2 Offset)
    {
        internal float Scale=>MathF.Sqrt(A*A+B*B);
        internal Vector2 Apply(Vector2 p)=>new Vector2(A*p.X-B*p.Y,B*p.X+A*p.Y)+Offset;
        private Site Move(Site site)
        {
            Vector2 p=Apply(Point(site));
            return new(p.X,p.Y,site.Width*Scale);
        }
        internal Eyes Apply(Eyes e)=>new(Move(e.Left),Move(e.Right));
    }

    private bool Plausible(Pose next,Eyes local)
    {
        if(next.Scale is <.88f or >1.12f || next.A<=0 || Math.Abs(next.B)>.14*next.A ||
            Math.Abs(next.Scale-pose.Scale)>.04 || Math.Abs(next.B-pose.B)>.04) return false;
        var prior=pose.Apply(seed);
        static bool Safe(Site first,Site last,Site current)=>
            Vector2.Distance(Point(first),Point(current))<=first.Width*.45 &&
            Vector2.Distance(Point(last),Point(current))<=Math.Min(24,last.Width*.10);
        return Safe(seed.Left,prior.Left,local.Left) && Safe(seed.Right,prior.Right,local.Right);
    }

    private static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
    private static Pose FromCenters(float a,float b,Vector2 from,Vector2 to)
    {
        var p=new Pose(a,b,Vector2.Zero);
        return p with { Offset=to-p.Apply(from) };
    }
    private static int Support(ReadOnlySpan<Hit> hits,Pose p,float tolerance,out int l,out int r)
    {
        int mask=0,leftSides=0,rightSides=0;
        l=r=0;
        for(int i=0;i<hits.Length;i++)
        {
            var h=hits[i];
            if(Vector2.DistanceSquared(p.Apply(h.From),h.To)>tolerance*tolerance) continue;
            mask|=1<<i;
            if(h.Left) { l++;leftSides|=h.Side; }
            else { r++;rightSides|=h.Side; }
        }
        return l>=4 && r>=4 && leftSides==3 && rightSides==3 ? mask : 0;
    }

    // Exhaust all cross-eye hypotheses (at most 64). Refit the largest
    // consensus by least squares, then test support on the actual final fit.
    private bool Fit(ReadOnlySpan<Hit> hits,out Pose result,out int l,out int r)
    {
        result=default;
        l=r=0;
        int best=0,size=0;
        float tolerance=(float)Math.Max(2,.016*Math.Min(seed.Left.Width,seed.Right.Width));
        foreach(var a in hits)
        foreach(var b in hits)
        {
            if(!a.Left || b.Left) continue;
            var d=a.From-b.From;
            var move=a.To-b.To;
            float n=d.LengthSquared();
            if(n<1) continue;
            var p=FromCenters(Vector2.Dot(d,move)/n,Cross(d,move)/n,a.From,a.To);
            int mask=Support(hits,p,tolerance,out int nl,out int nr);
            if(mask!=0 && nl+nr>size) (size,best)=(nl+nr,mask);
        }
        if(best==0) return false;
        Vector2 src=default,dst=default;
        for(int i=0;i<hits.Length;i++) if((best&(1<<i))!=0)
        {
            src+=hits[i].From;
            dst+=hits[i].To;
        }
        src/=size;
        dst/=size;
        float dot=0,cross=0,energy=0;
        for(int i=0;i<hits.Length;i++) if((best&(1<<i))!=0)
        {
            var d=hits[i].From-src;
            var m=hits[i].To-dst;
            dot+=Vector2.Dot(d,m);
            cross+=Cross(d,m);
            energy+=d.LengthSquared();
        }
        if(energy<1) return false;
        result=FromCenters(dot/energy,cross/energy,src,dst);
        return Support(hits,result,tolerance,out l,out r)!=0;
    }
}
