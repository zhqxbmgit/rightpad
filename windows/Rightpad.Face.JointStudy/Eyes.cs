using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.JointStudy;

// Null request means no localization was scheduled. A missing response must
// instead be reported explicitly. Coordinates are on the unmirrored 4K source.
internal readonly record struct Request(long Number,Sites Sites,bool Found=true);
internal readonly record struct Losses(int Requests,int Source,int Face,int Site,int Age,int Bounds,
    int Movement,int Skipped,int Recovering=0)
{
    internal int Excluded=>Source+Face+Site+Age+Bounds+Movement+Recovering;
}
internal readonly record struct EyeReport(PairStats Quality,Losses Loss,SignalStats Signals,
    MissingStats Left,MissingStats Right);

internal sealed class Eyes
{
    private readonly long begin,end;
    private readonly Func<long> now;
    private readonly bool reacquire;
    private int steady,recovering;
    private long priorValid;
    internal Eyes(long begin,long end,Func<long> now,bool reacquire=false)
    {
        this.begin=previous=begin;
        this.end=end;
        this.now=now;
        this.reacquire=reacquire;
    }
    private readonly EyeSummary left=new(),right=new();
    private readonly Samples difference=new();
    private readonly Missing absentLeft=new(),absentRight=new();
    private readonly Signals signals=new();
    private long previous,longest,coverage,priorRequest,lastReceipt=-1,lastCompletion=-1;
    private int requests,source,face,site,age,bounds,movement,skipped,count,darkerLeft,darkerRight;
    private bool connected;
    private EyeSite? anchorL,anchorR;
    internal long LastWork=>Math.Max(lastCompletion,lastReceipt);

    internal void Break()
    {
        connected=false;
        steady=0;
        priorValid=0;
        signals.Break();
    }

    private static bool Moved(EyeSite? anchor,EyeSite current)=>anchor is {} p &&
        (Math.Abs(current.Width-p.Width)>.25*p.Width ||
         Math.Max(Math.Abs(current.X-p.X),Math.Abs(current.Y-p.Y))>.45*p.Width);

    private static bool Aligned(EyeSite l,EyeSite r,double dx,double dy)
    {
        double x=l.X-r.X,y=l.Y-r.Y,distance=Math.Sqrt(x*x+y*y);
        double angle=Math.Atan2(y,x)-22*Math.PI/180;
        return x>0 && distance>=Math.Max(l.Width,r.Width) && Math.Abs(angle)<=Math.Atan(.5)+1e-8 &&
            Math.Abs(dx-x/distance)<1e-6 && Math.Abs(dy-y/distance)<1e-6;
    }

    internal void Observe(FrameKey key,Request request,bool fresh,FrameExposure metadata,ReadOnlySpan<byte> raw)
    {
        var (number,s,found)=request;
        long at=key.ArrivalUs;
        if(s.Key!=key || number<=priorRequest || s.ReceivedUs<at || s.ReceivedUs<=lastReceipt ||
            s.ReceivedUs<lastCompletion || !found && (s.Left.HasValue || s.Right.HasValue))
            throw new InvalidDataException("mismatched eye ticket or clock");
        if(number!=priorRequest+1) { skipped++;Break(); }
        priorRequest=number;
        lastReceipt=s.ReceivedUs;
        requests++;
        if(!fresh) { source++; Break();return; }
        bool Expired(long stamp)=>stamp>=end || stamp-at>=100_000;
        if(Expired(lastReceipt)) { age++;Break();return; }
        if(!found) { face++;Break();return; }
        if(s.Left is not {} l || s.Right is not {} r) { site++;Break();return; }
        if(!Aligned(l,r,s.Dx,s.Dy)) throw new InvalidDataException("native orientation or axis");
        // As in the checked personal path, never silently re-anchor on a
        // different target. A return near the last accepted sites starts anew.
        if(Moved(anchorL,l) || Moved(anchorR,r)) { movement++;Break();return; }

        long start=now();
        if(start<lastReceipt) throw new InvalidDataException("early measurement");
        if(Expired(start)) { lastCompletion=start;age++;Break();return; }
        var pair=EyeMeasure.Read(raw,l,r,s.Dx,s.Dy);
        if(pair.Left is not {} a || pair.Right is not {} b)
        {
            lastCompletion=now();
            if(lastCompletion<start) throw new InvalidDataException("reversed computation time");
            bounds++;Break();return;
        }
        // Both methods see identical pixels, with no dependence on a successful
        // Band, C, motion profile or model score. No previous value is carried.
        var sample=Signals.Measure(s,raw);
        Limit? whyL=sample.Left.Band.HasValue?null:Missing.Probe(raw,l,s.Dx,s.Dy);
        Limit? whyR=sample.Right.Band.HasValue?null:Missing.Probe(raw,r,s.Dx,s.Dy);
        lastCompletion=now();
        if(lastCompletion<start) throw new InvalidDataException("reversed computation time");
        if(Expired(lastCompletion)) { age++;Break();return; }

        if(reacquire)
        {
            if(priorValid!=0 && at-priorValid>65_000) Break();
            priorValid=at;
            // Reacquire geometry without conditioning the measurement on
            // successful Band or C. Never move a frozen anchor across a gap.
            anchorL??=l;anchorR??=r;
            if(++steady<4) { recovering++;return; }
        }
        long delta=at-previous;
        if(connected && delta<=100_000) coverage+=delta;
        longest=Math.Max(longest,delta);
        previous=at;
        connected=true;
        (anchorL,anchorR)=(l,r);
        count++;
        signals.Add(key,sample);
        left.Add(a);right.Add(b);
        absentLeft.Add(whyL,a,sample.Left,metadata);
        absentRight.Add(whyR,b,sample.Right,metadata);
        double d=a.Light-b.Light;
        difference.Add(Math.Abs(d));
        if(d<=-.5) darkerLeft++;
        if(d>=.5) darkerRight++;
    }

    internal EyeReport Read()
    {
        bool enough=count>=20 && coverage*10>=(end-begin)*7;
        int side=darkerLeft*2>count?-1:darkerRight*2>count?1:0;
        var loss=new Losses(requests,source,face,site,age,bounds,movement,skipped,recovering);
        var quality=new PairStats(count,100d*coverage/(end-begin),Math.Max(longest,end-previous)/1000d,
            enough?left.Read():null,enough?right.Read():null,enough?difference.Read().Median:null,enough?side:0);
        var stats=signals.Read();
        var a=absentLeft.Read();
        var b=absentRight.Read();
        if(count+loss.Excluded!=requests || stats.Pair.Count!=count ||
            a.Total+stats.Left.Band.Count!=count || b.Total+stats.Right.Band.Count!=count ||
            a.AlsoMeasured!=stats.Left.COnly || b.AlsoMeasured!=stats.Right.COnly)
            throw new InvalidDataException("eye denominators");
        return new(quality,loss,enough?stats:default,enough?a:default,enough?b:default);
    }

    internal void Clear()
    {
        left.Clear();right.Clear();difference.Clear();signals.Clear();
        absentLeft.Clear();absentRight.Clear();
        anchorL=anchorR=null;
        steady=recovering=0;priorValid=0;
        priorRequest=lastReceipt=lastCompletion=previous=coverage=longest=0;
        requests=source=face=site=age=bounds=movement=skipped=count=darkerLeft=darkerRight=0;
        connected=false;
    }
}
