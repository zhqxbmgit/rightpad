using System;
using Rightpad.Face.LightStudy;
using Rightpad.Face.LightStudyNext;
using Rightpad.Face.Natural;

namespace Rightpad.Face.MotionStudyNext;

public enum Route { Original, Band, C, F, Wait, Zones }
public enum Stop { None, Clock, Jump, Age, Geometry, Missing, Mask, Build, Both, Opening, Timeout, Shape }
public readonly record struct Clock(long Seq,long Capture,long Source,long Receipt)
{
    public long Until => Math.Min(Receipt+50_000,Capture+100_000);
}
public readonly record struct Eye(double? Band,Boundary? Center,Boundary? Inner,Boundary? Outer,Boundary? F)
{
    public int Mask => (Center.HasValue?2:0)|(Inner.HasValue?1:0)|(Outer.HasValue?4:0);
    public static Eye Read(ReadOnlySpan<byte> raw,EyeSite s,Axis a)
    {
        var c=LightMeter.Measure(raw,s,a,Method.CenterAgreement);
        var f=ContourMeter.Measure(raw,s,a,Guard.Relative);
        double? band=TailPixels.Measure(raw,s.X,s.Y,a.X,a.Y,s.Width);
        return new(band,c.Height.HasValue?c.Center:null,c.Inner,c.Outer,f.Height.HasValue?f.Edges:null);
    }
}
public readonly record struct Pair(Eye L,Eye R,int MaskL,int MaskR,bool Window,int Lead)
{
    public Pair Flip()=>new(R,L,MaskR,MaskL,Window,-Lead);
}
public readonly record struct Output(bool Pair,bool Ready,int Direction,Stop State,long Until)
{
    public int At(long now) => now<Until?Direction:0;
}

// A separate causal calculation. The signed output is a diagnostic, +1 model-left.
// No truth, phase, lighting class or prescribed action enters this type.
public sealed class Decision(Route path)
{
    private readonly Pair[] stable=new Pair[4];
    private int n,next,shared=7,active,side,confirm;
    private long start;
    private bool blocked;
    private double peak;
    private Pair reference;
    public void Reset()
    {
        n=next=active=side=confirm=0;
        peak=start=0;
        shared=7;blocked=false;
        reference=default;
    }

    private double? Value(Eye e) => path switch
    {
        Route.Band=>e.Band, Route.F=>e.F?.Height, _=>e.Center?.Height
    };
    private double Delta(Eye from,Eye to) => (Value(from)-Value(to))!.Value;
    private static bool HasFlank(int mask)=>(mask&2)!=0 && (mask&5)!=0;
    private static bool Edges(Boundary? old,Boundary? now,double net)
    {
        if(old is not {} p||now is not {} q) return false;
        return q.Top-p.Top>=1.4 && p.Bottom-q.Bottom>=.4 && p.Height-q.Height>=net;
    }
    private static bool Supported(Pair origin,Pair p,int sign,int mask)
    {
        if(sign<0){origin=origin.Flip();p=p.Flip();}
        if(!Edges(origin.L.Center,p.L.Center,4))return false;
        for(int bit=1;bit<=4;bit+=3)
        {
            if((mask&bit)==0) continue;
            var a=bit==1?origin.L.Inner:origin.L.Outer;
            var b=bit==1?p.L.Inner:p.L.Outer;
            var c=bit==1?origin.R.Inner:origin.R.Outer;
            var d=bit==1?p.R.Inner:p.R.Outer;
            if(Edges(a,b,2.5) && a?.Height-b?.Height-(c?.Height-d?.Height)>=2) return true;
        }
        return false;
    }

    public Output Step(Pair p,long capture,long until,Stop discontinuity)
    {
        if(discontinuity!=Stop.None){Reset();return new(false,false,0,discontinuity,0);}
        if(path==Route.Original)
            return new((p.MaskL&p.MaskR) is 3 or 5 or 6 or 7,p.Window,p.Lead,p.Window?Stop.None:Stop.Build,until);
        if(!Value(p.L).HasValue||!Value(p.R).HasValue){Reset();return new(false,false,0,Stop.Missing,0);}
        if(path==Route.Zones)
        {
            int common=p.L.Mask&p.R.Mask;
            if(!HasFlank(common)){Reset();return new(false,false,0,Stop.Mask,0);}
            if(!HasFlank(common&shared)){Reset();return new(false,false,0,Stop.Mask,0);}
            shared&=common;
        }
        if(n<4)
        {
            stable[next]=p;next=(next+1)%4;
            if(++n<4)return new(true,false,0,Stop.Build,0);
            var origin=stable[next];
            for(int i=0;i<4;i++)
                if(Math.Abs(Delta(origin.L,stable[i].L))>1.2 || Math.Abs(Delta(origin.R,stable[i].R))>1.2)
                {n=3;return new(true,false,0,Stop.Build,0);}
            reference=origin;
            return new(true,true,0,Stop.None,until);
        }
        double l=Delta(reference.L,p.L), r=Delta(reference.R,p.R);
        double big=Math.Max(l,r),small=Math.Min(l,r);
        int sign=Math.Sign(l-r);
        if(Math.Max(Math.Abs(l),Math.Abs(r))<=1.3)
        {
            bool ended=blocked||side!=0;
            if(ended)Reset();
            return new(true,true,0,ended?Stop.Opening:Stop.None,until);
        }
        if(blocked)return new(true,false,0,Stop.Build,0);
        if(small>=3 || small < -2.5)return Block(Stop.Both);
        if(side==0 && big>=2)
        {
            side=sign;start=capture;
            if(sign==0)return Block(Stop.Both);
        }
        if(side==0)return new(true,true,0,Stop.None,until);
        if(side!=sign || big<peak-1)return Block(Stop.Opening);
        peak=Math.Max(peak,big);
        if(big<4 || big-small<3)
        {
            confirm=0;
            if(active!=0)return Block(Stop.Opening);
            return new(true,true,0,Stop.None,until);
        }
        if(path==Route.Zones && !Supported(reference,p,sign,shared))
        {
            if(active!=0)return Block(Stop.Shape);
            confirm=0;return new(true,true,0,Stop.Shape,until);
        }
        if(++confirm>=2 && (path is not (Route.Wait or Route.Zones) || capture-start>=70_000))
            active=sign;
        return new(true,true,active,Stop.None,until);
    }
    private Output Block(Stop why)
    {
        active=0;blocked=true;
        return new(true,true,0,why,0);
    }
}

// Exactly one real observation at a time. Invalid frames cannot start a new run.
internal sealed class Reader
{
    private Clock previous;
    private EyeSite? anchorL,anchorR;
    private TailMotion motion=new(true);
    internal static bool Moved(EyeSite a,EyeSite b) =>
        Math.Abs(b.Width/a.Width-1)>.08 || Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2)>Math.Pow(.15*a.Width,2);
    internal static bool Good(EyeSite a) => a.X is >=0 and <3840 && a.Y is >=0 and <2160 && a.Width is >=80 and <=384;
    internal (Pair Pair,Stop Break) Read(byte[] raw,Clock c,EyeSite? left,EyeSite? right)
    {
        var last=previous;
        Stop why=Stop.None;
        if(c.Seq<=last.Seq||c.Capture<=last.Capture||c.Source<=last.Source||c.Receipt<last.Receipt)why=Stop.Clock;
        else if(c.Receipt-c.Capture is <0 or >=100_000)why=Stop.Age;
        else if(last.Seq>0 && (c.Seq!=last.Seq+1||c.Capture-last.Capture>50_000||c.Source-last.Source>50_000))why=Stop.Jump;
        else if(last.Seq>0 && c.Receipt>=last.Until)why=Stop.Timeout;
        previous=new(Math.Max(last.Seq,c.Seq),Math.Max(last.Capture,c.Capture),
            Math.Max(last.Source,c.Source),Math.Max(last.Receipt,c.Receipt));
        if(why!=Stop.None)return Cut(why);
        if(left is not {} l||right is not {} r||!Good(l)||!Good(r)||!l.ModelLeft||r.ModelLeft||
            (anchorL is {} al&&Moved(al,l))||(anchorR is {} ar&&Moved(ar,r)))return Cut(Stop.Geometry);
        double dx=l.X-r.X,dy=l.Y-r.Y,d=Math.Sqrt(dx*dx+dy*dy);
        var (sn,cs)=Math.SinCos(-22*Math.PI/180);
        double x=cs*dx-sn*dy,y=sn*dx+cs*dy;
        if(x<=0||Math.Abs(y)>.5*x||d<Math.Max(l.Width,r.Width))return Cut(Stop.Geometry);
        anchorL??=l;anchorR??=r;
        Axis axis=new(dx/d,dy/d);
        var a=Comparison.Original(l);
        var b=Comparison.Original(r);
        var window=motion.Observe(raw,a,b,c.Capture,c.Receipt);
        int ma=TailMotion.Measure(raw,a,axis.X,axis.Y,true,true)?.Mask??0;
        int mb=TailMotion.Measure(raw,b,axis.X,axis.Y,false,true)?.Mask??0;
        int dir=window?.Leading switch
        {
            EyeStudy.Side.Left=>1,EyeStudy.Side.Right=>-1,_=>0
        };
        return (new(Eye.Read(raw,l,axis),Eye.Read(raw,r,axis),ma,mb,window!=null,dir),Stop.None);
    }
    private (Pair,Stop) Cut(Stop why)
    {
        anchorL=anchorR=null;
        motion=new(true);
        return (default,why);
    }
}
