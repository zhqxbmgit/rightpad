using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// P3r. A symmetric measurement for the left-side comparison. Values are
// percentage points of relative contraction, positive toward subject left.
internal static class LeftContrast
{
    // The blink score has 100-score points left to travel. Aperture and
    // contrast-band widths have their opening value left to travel to zero.
    private readonly record struct Eye(double A,double B,double C,double ScoreRoom,double Band)
    {
        internal bool Open=>A>0 && B>0 && C>0 && ScoreRoom>40 && Band>=8;

        internal (double Center,double Sides,double Check) Change(Eye rest)
        {
            // Bound each projection separately. Crossing zero cannot give
            // more than full contraction. Extra opening cannot help a peer.
            static double Fraction(double now,double start)=>Math.Clamp(1-now/start,0,1);
            double sides=(Fraction(A,rest.A)+Fraction(C,rest.C))/2;
            double check=(Fraction(ScoreRoom,rest.ScoreRoom)+Fraction(Band,rest.Band))/2;
            return (Fraction(B,rest.B),sides,check);
        }
    }

    private static Eye? Read(EyeCurves b,int i,int e)
    {
        double? Raw(Signal s)=>b.Line(s,e).Raw[i];
        if(Raw(Signal.GapA) is not {} a || Raw(Signal.GapB) is not {} center ||
           Raw(Signal.GapC) is not {} c || Raw(Signal.Score) is not {} score ||
           Raw(Signal.Band) is not {} band) return null;
        if(!(a is >=-100 and <=100 && center is >=-100 and <=100 && c is >=-100 and <=100 &&
             score is >=0 and <=100 && band is >0 and <=40)) return null;
        return new(a,center,c,100-score,band);
    }

    private static Eye Reference(List<Eye> frames)
    {
        double Median(Func<Eye,double> field)
        {
            var x=frames.Select(field).Order().ToArray();
            return (x[(x.Length-1)/2]+x[x.Length/2])/2;
        }
        return new(Median(x=>x.A),Median(x=>x.B),Median(x=>x.C),
            Median(x=>x.ScoreRoom),Median(x=>x.Band));
    }

    internal static double?[] Extract(EyeCurves b)
    {
        long gate=b.Begin+T(3000);
        var result=new double?[b.Ticks.Length];
        List<Eye> left=[],right=[];
        Eye? baseL=null,baseR=null;
        for(int i=0;i<result.Length;i++)
        {
            var t=b.Ticks[i];
            if(t.Delivered<t.At || t.Delivered-t.At>=T(100)) continue;
            if(t.At<gate && t.Delivered>=gate) continue;
            if(Read(b,i,0) is not {} l || Read(b,i,1) is not {} r) continue;
            if(t.At<gate)
            {
                // Identical frame set for both eyes and all five fields.
                if(l.Open && r.Open) { left.Add(l); right.Add(r); }
                continue;
            }
            if(left.Count<20) return result;
            baseL??=Reference(left);
            baseR??=Reference(right);
            var x=l.Change(baseL.Value);
            var y=r.Change(baseR.Value);

            // Keep only the common signed part. A and C are combined within
            // the eye because the model's index order need not be mirrored.
            static double Common(double a,double b)=>Math.Clamp(a,Math.Min(0,b),Math.Max(0,b));
            double geometry=Common(x.Center-y.Center,x.Sides-y.Sides);
            result[i]=100*Common(geometry,x.Check-y.Check);
        }
        // No history after the reference. The enclosing scan owns continuity,
        // hold, reopening and the delivery deadline for every compared method.
        return result;
    }
}
