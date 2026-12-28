using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.JointWatch;

// Single live candidate derived from DynamicsStudy.Motion. Only completed
// samples are used. No timer or render callback can start a new episode.
internal readonly record struct Eye(double Score,double? Band,double? Lid=null)
{
    // Keep the existing scale of 15 score points per 18% narrowing.
    // The middle of three requires support from two measurements. The
    // eyelid landmarks and blink score share a model, not independent votes.
    private static double Middle(double a,double b,double c)=>
        Math.Clamp(c,Math.Min(a,b),Math.Max(a,b));
    internal double Value=>Band is not double h ? .012*Score :
        Lid is double d ? Middle(.012*Score,h,d) : .5*(h+.012*Score);
    internal bool Narrow=>Lid!=null ? Value>=.18 : Score>=15 && (Band is null or >=.18);
    internal bool Relaxed=>Lid!=null ? Value<.14 : Score<12 && (Band is null or <.14);
    internal bool OpeningFrom(Eye crest)
    {
        int signs=(crest.Score-Score>=5?1:0)+(crest.Band-Band>=.055?1:0)+(crest.Lid-Lid>=.055?1:0);
        return signs>=(Band==null?1:2);
    }
}

internal readonly record struct Pair(int At, int Now, bool Valid, Eye L, Eye R)
{
    internal Eye Get(Side side) => side==Side.Left?L:R;
}

internal sealed class LampMotion
{
    private readonly Queue<Pair> history=new();
    private int lastAt=int.MinValue, lastNow=int.MinValue, supported=-1, quiet;
    private bool armed;
    private Side target;
    internal Side Lit { get; private set; }
    private double peak, otherPeak, fastest;
    private Eye crest;
    private void Clear()
    {
        history.Clear();
        armed=false;
        quiet=0;
        supported=-1;
        target=Lit=Side.None;
        peak=otherPeak=fastest=0;
        crest=default;
    }
    // Least-squares slope over native sample times, per millisecond.
    private double Rate(Side side,int at)
    {
        if(history.Count<2 || at-history.Peek().At<25) return double.NaN;
        double t=0,y=0,tt=0,ty=0;
        foreach(var p in history)
        {
            double dt=p.At-at, z=p.Get(side).Value;
            t+=dt;y+=z;tt+=dt*dt;ty+=dt*z;
        }
        return (history.Count*ty-t*y)/(history.Count*tt-t*t);
    }
    internal Side Feed(Pair p)
    {
        if (p.At<=lastAt || p.Now<=lastNow) { Clear(); return Lit; }
        if (lastAt!=int.MinValue && (p.At-lastAt>65 || p.Now-lastAt>=100)) Clear();
        lastAt=p.At;lastNow=p.Now;
        if (!p.Valid || p.Now<p.At || p.Now-p.At>=100) { Clear(); return Lit; }
        while(history.Count>0 && p.At-history.Peek().At>55) history.Dequeue();
        history.Enqueue(p);
        if (p.L.Relaxed && p.R.Relaxed)
        {
            if(target!=Side.None) { Clear(); history.Enqueue(p); }
            if(++quiet>=2) armed=true;
            return Lit;
        }
        quiet=0;
        if(!armed) return Lit;
        if(target==Side.None)
        {
            if(!p.L.Narrow && !p.R.Narrow) return Lit;
            target=p.L.Narrow && (!p.R.Narrow || p.L.Value>p.R.Value)?Side.Left:Side.Right;
        }
        Side other=target==Side.Left?Side.Right:Side.Left;
        Eye x=p.Get(target), y=p.Get(other);
        double ownSpeed=Rate(target,p.At), followSpeed=Rate(other,p.At);
        if(double.IsFinite(ownSpeed)) fastest=Math.Max(fastest,ownSpeed);
        if(x.Value>peak) { peak=x.Value; crest=x; }
        otherPeak=Math.Max(otherPeak,y.Value);

        // An early squint can cross first. A new side must establish a
        // lead over the other's entire peak while still closing. A lead
        // created by reopening alone is insufficient. Never swap after light.
        if(Lit==Side.None && y.Narrow && followSpeed>0 && y.Value-peak>=.06 &&
            peak-x.Value<=.05 && otherPeak-y.Value<=.05)
        {
            target=other;
            (x,y)=(y,x);
            (ownSpeed,followSpeed)=(followSpeed,ownSpeed);
            (peak,otherPeak)=(otherPeak,peak);
            crest=x;
            fastest=ownSpeed;
            supported=-1;
        }
        // Compare both signals to the same frame. A small dip or noise in
        // just one channel should not terminate a sustained light.
        bool opening=Lit!=Side.None && peak-x.Value>=.08 && x.OpeningFrom(crest);
        if (opening || x.Relaxed || peak-x.Value>=.115 || y.Value-x.Value>.10)
        {
            Clear();
            return Lit;
        }
        if(Lit!=Side.None) return Lit;
        double lead=Math.Min(x.Value-y.Value,peak-otherPeak);
        if(!x.Narrow || lead<.06)
        {
            supported=-1;
            return Lit;
        }
        if(supported<0) supported=p.At;
        if(p.At-supported<32) return Lit;
        double slow=Math.Max(.0009,fastest*.35);
        if(!double.IsFinite(ownSpeed) || fastest<=0 ||
            ownSpeed>slow || ownSpeed<-.0009 || peak-x.Value>.05 ||
            followSpeed>slow || followSpeed-ownSpeed>.0009 || otherPeak-y.Value>.09)
            return Lit;
        return Lit=target;
    }

    internal void Reset()
    {
        Clear();
        lastAt=lastNow=int.MinValue;
    }
}
