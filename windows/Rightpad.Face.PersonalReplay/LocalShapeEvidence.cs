using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Signed local narrowing in percentage points of each eye's width.
// These are contrast boundaries. Neither their location nor their movement
// establishes anatomical lid position, gaze direction or intent.
internal static class LocalShapeEvidence
{
    private readonly record struct Widths(double Center,double Flank);
    private readonly record struct ShapePair(double Down,double Up,Widths Left,Widths Right)
    {
        internal double ChangeFrom(ShapePair rest)
        {
            // Subtract the simultaneous movement of the other eye on EACH
            // boundary. Common vertical translation and equal narrowing cancel.
            // Twice the smaller inward motion is the amount of symmetric
            // narrowing supported by both boundaries, in full width units.
            double down=Down-rest.Down,up=Up-rest.Up;
            double edges=Agree(2*down,2*up);
            // A widening companion alone must never imply narrowing here.
            static double Difference(double l,double r)=>Math.Max(0,l)-Math.Max(0,r);
            double center=Difference(rest.Left.Center-Left.Center,rest.Right.Center-Right.Center);
            double side=Difference(rest.Left.Flank-Left.Flank,rest.Right.Flank-Right.Flank);
            return Agree(edges,Agree(center,side));
        }
    }

    // Common signed part. Opposite signs have no common support.
    private static double Agree(double a,double b)=>Math.Clamp(a,Math.Min(0,b),Math.Max(0,b));

    private static ShapePair? Read(EyeCurves b,int i,Signal flank)
    {
        var t=b.Ticks[i];
        if(t.Delivered<t.At || t.Delivered-t.At>=T(100)) return null;
        double? Raw(Signal s,int e)=>b.Line(s,e).Raw[i];
        if(Raw(Signal.Upper,0) is not {} lt || Raw(Signal.Lower,0) is not {} lb ||
           Raw(Signal.Upper,1) is not {} rt || Raw(Signal.Lower,1) is not {} rb ||
           Raw(flank,0) is not {} l || Raw(flank,1) is not {} r) return null;
        if(!(lt>=-27 && lt<lb && lb<=27 && rt>=-27 && rt<rb && rb<=27 &&
             l is >0 and <=54 && r is >0 and <=54)) return null;
        return new(lt-rt,rb-lb,new(lb-lt,l),new(rb-rt,r));
    }

    // All medians for a pair use exactly the same jointly observed frames.
    // Paired differences cancel common motion before taking either edge median.
    private static ShapePair Reference(List<ShapePair> rows)
    {
        double Median(Func<ShapePair,double> field)
        {
            var x=rows.Select(field).Order().ToArray();
            return (x[(x.Length-1)/2]+x[x.Length/2])/2;
        }
        return new(Median(x=>x.Down),Median(x=>x.Up),
            new(Median(x=>x.Left.Center),Median(x=>x.Left.Flank)),
            new(Median(x=>x.Right.Center),Median(x=>x.Right.Flank)));
    }

    private sealed class Region(Signal flank)
    {
        private readonly List<ShapePair> rows=[];
        private ShapePair? rest;
        private double? older,previous;

        internal double? Step(EyeCurves b,int i,long gate,bool broken)
        {
            var t=b.Ticks[i];
            if(t.At<gate)
            {
                if(t.Delivered<gate && Read(b,i,flank) is {} pair) rows.Add(pair);
                return null;
            }
            if(rows.Count<20) return null;
            rest??=Reference(rows);
            if(broken) older=previous=null;
            double? current=Read(b,i,flank)?.ChangeFrom(rest.Value);
            double? value=null;
            if(older is {} a && previous is {} p && current is {} c)
            {
                // Causal median of three. Limit by the current measurement so
                // a return to neutral removes the previous direction at once.
                double median=Math.Clamp(c,Math.Min(a,p),Math.Max(a,p));
                value=Agree(c,median);
            }
            older=previous;
            previous=current;
            return value;
        }
    }

    internal static double?[] Extract(EyeCurves b)=>Extract(b,out _);
    internal static double?[] Extract(EyeCurves b,out int[] masks)
    {
        // Each trace needs the center and one fixed corresponding flank on
        // both eyes throughout the three captures. Never splice partial traces.
        var result=new double?[b.Ticks.Length];
        masks=new int[result.Length];
        long gate=b.Begin+T(3000);
        var inner=new Region(Signal.Inner);
        var outer=new Region(Signal.Outer);
        for(int i=0;i<result.Length;i++)
        {
            var t=b.Ticks[i];
            bool broken=i>0 && (t.Seq!=b.Ticks[i-1].Seq+1 || t.At-b.Ticks[i-1].At>T(65) ||
                                t.Delivered<b.Ticks[i-1].Delivered);
            var x=inner.Step(b,i,gate,broken);
            var y=outer.Step(b,i,gate,broken);
            masks[i]=(x.HasValue?1:0)|(y.HasValue?4:0);
            result[i]=x is {} a && y is {} c?Agree(a,c):x??y;
        }
        return result;
    }
}
