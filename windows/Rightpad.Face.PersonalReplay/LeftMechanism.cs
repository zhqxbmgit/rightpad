using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// P3s constructed study only. The sign describes which signal rose first
// within an eye. There is no mapping to an action or intended side.
internal sealed class LeftMechanism
{
    internal readonly record struct Eye(double? Squint,double? Band)
    {
        internal bool Valid=>Squint is >=0 and <=100 && Band is >0 and <=40;
    }

    internal readonly record struct Frame(long Seq,long At,long Delivered,Eye Left,Eye Right);
    internal enum Status { Warming,Interrupted,NoProgress,Reversal,Measured }
    internal readonly record struct Order(Status State,double? Index=null);
    internal readonly record struct Result(Order Left,Order Right)
    {
        // Missing progress in the companion is not simultaneous progress.
        internal double? Contrast=>(Left.Index-Right.Index)/2;
    }

    private readonly List<Frame> recent=[];

    internal Result Step(Frame current)
    {
        static Result Both(Status s)=>new(new(s),new(s));
        if(current.Delivered<current.At || current.Delivered-current.At>=T(100) ||
           !current.Left.Valid || !current.Right.Valid)
        {
            recent.Clear();
            return Both(Status.Interrupted);
        }
        if(recent.Count>0)
        {
            var p=recent[^1];
            if(current.Seq!=p.Seq+1 || current.At<=p.At || current.At-p.At>T(65) ||
               current.Delivered<p.Delivered)
            {
                recent.Clear();
                return Both(Status.Interrupted);
            }
        }
        recent.Add(current);
        while(current.At-recent[0].At>T(180)) recent.RemoveAt(0);
        // Three overlapping pairs allow two increments and hence an order.
        if(recent.Count<4) return Both(Status.Warming);
        return new(Measure(true),Measure(false));
    }

    private Order Measure(bool left)
    {
        Eye At(int i)=>left?recent[i].Left:recent[i].Right;
        // A rise needs both samples. Narrowing is the negative of band width.
        // A sustained fall is visible on its very first returning measurement.
        (double S,double N) Pair(int i)
        {
            var a=At(i-1);
            var b=At(i);
            return (Math.Min(a.Squint!.Value,b.Squint!.Value),
                   -Math.Max(a.Band!.Value,b.Band!.Value));
        }

        var start=Pair(1);
        var prior=start;
        double area=0;
        for(int i=2;i<recent.Count;i++)
        {
            var now=Pair(i);
            double ds=now.S-prior.S,dn=now.N-prior.N;
            if(ds<0 || dn<0) return new(Status.Reversal);
            // Prior squint paired with new narrowing contributes positively.
            // Prior narrowing paired with new squint contributes negatively.
            // Simultaneous increments are ties and contribute nothing.
            area+=(prior.S-start.S)*dn-(prior.N-start.N)*ds;
            prior=now;
        }
        double scale=(prior.S-start.S)*(prior.N-start.N);
        if(scale<=0) return new(Status.NoProgress);
        return new(Status.Measured,Math.Clamp(area/scale,-1,1));
    }
}
