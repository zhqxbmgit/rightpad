using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.DynamicsStudy;

internal enum Method { Level, Wait, Own, Motion }

internal readonly record struct Eye(double Score,double Band)
{
    // Express both changes on a scale where the original 15-point rise corresponds
    // to an 18% reduction in thickness. This is not an anatomical closure fraction.
    internal double Value => .5*(Band+.012*Score);
    internal bool Narrow => Score>=15 && Band>=.18;
    internal bool Relaxed => Score<12 && Band<.14;
}

internal readonly record struct Pair(int At, int Now, bool Valid, Eye L, Eye R)
{
    internal Eye Get(Side side) => side==Side.Left?L:R;
}

internal sealed class Opening
{
    private readonly List<double> sl=[],sr=[],hl=[],hr=[];
    private double l,r,a,b;
    internal void Sample(Input x, Result y)
    {
        if (y.L is not >0 || y.R is not >0 || Math.Max(x.L,x.R)>=65) return;
        sl.Add(x.L);sr.Add(x.R);hl.Add(y.L.Value);hr.Add(y.R.Value);
    }
    internal void Freeze()
    {
        static double Q(List<double> z,double q)
        {
            z.Sort();
            return z.Count<30 ? double.NaN : z[(int)Math.Ceiling(q*z.Count)-1];
        }
        l=Q(sl,.25); r=Q(sr,.25); a=Q(hl,.75); b=Q(hr,.75);
        sl.Clear();sr.Clear();hl.Clear();hr.Clear();
    }
    internal Pair Read(int at,int now,Input x,Result y) =>
        !y.Usable || !(a>=5 && b>=5) ? new(at,now,false,default,default) :
            new(at,now,true,new(x.L-l,1-y.L!.Value/a),new(x.R-r,1-y.R!.Value/b));
}

// One directed episode from relaxation to relaxation. All branches use the same
// support and release rules. No original lamp, trial labels or future data.
internal sealed class Dynamics(Method method)
{
    private readonly Queue<Pair> history=new();
    private int lastAt=int.MinValue, lastNow=int.MinValue, supported=-1, quiet;
    private bool armed;
    private Side target;
    internal Side Lit { get; private set; }
    private double peak, otherPeak, fastest;
    private void Clear()
    {
        history.Clear();
        armed=false;
        quiet=0;
        supported=-1;
        target=Lit=Side.None;
        peak=otherPeak=fastest=0;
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
        if (p.At<=lastAt || p.Now<=lastNow) throw new InvalidDataException("sample order");
        if (lastAt!=int.MinValue && (p.At-lastAt>65 || p.Now-lastAt>=100)) Clear();
        lastAt=p.At;lastNow=p.Now;
        if (!p.Valid || p.Now<p.At || p.Now-p.At>=100) { Clear(); return Lit; }
        while(history.Count>0 && p.At-history.Peek().At>75) history.Dequeue();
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
            target=p.L.Value>p.R.Value?Side.Left:Side.Right;
        }
        Side other=target==Side.Left?Side.Right:Side.Left;
        Eye x=p.Get(target), y=p.Get(other);
        double ownSpeed=Rate(target,p.At), followSpeed=Rate(other,p.At);
        if(double.IsFinite(ownSpeed)) fastest=Math.Max(fastest,ownSpeed);
        peak=Math.Max(peak,x.Value);
        otherPeak=Math.Max(otherPeak,y.Value);

        // Do not re-arm in an asymmetric reopening or reassign a held side.
        if (x.Relaxed || peak-x.Value>=.115 || y.Value-x.Value>.10)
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
        if(p.At-supported<(method==Method.Wait?90:50)) return Lit;
        if(method is Method.Own or Method.Motion)
        {
            // Deceleration into a plateau. Require a real previous contraction,
            // never an opening delta in the companion alone.
            double slow=Math.Max(.0009,fastest*.25);
            if(!double.IsFinite(ownSpeed) || fastest<=0 ||
                ownSpeed>slow || ownSpeed<-.0009 || peak-x.Value>.05) return Lit;
            if(method==Method.Motion && (followSpeed>slow ||
                followSpeed-ownSpeed>.0009 || otherPeak-y.Value>.09)) return Lit;
        }
        Lit=target;
        return Lit;
    }
}
