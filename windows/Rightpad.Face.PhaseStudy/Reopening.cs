using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.PhaseStudy;

internal enum Rule { Base, Score, Return, Both, Onset, Guarded }

internal readonly record struct Output(Side Base, Side Score, Side Return, Side Both, Side Onset,
    Side Guarded, bool Usable, bool Falling, bool Widening, bool Catching, bool Strong)
{
    internal Side Get(Rule rule) => rule switch
    {
        Rule.Score => Score, Rule.Return => Return, Rule.Both => Both, Rule.Onset => Onset,
        Rule.Guarded => Guarded, Rule.Base => Base, _ => throw new ArgumentOutOfRangeException(nameof(rule))
    };
}

// One filter for each input stream. It can only veto or shorten a lamp already proposed by V5.
internal sealed class Reopening
{
    private readonly record struct View(int At, double L, double R, Band Left, Band Right);
    private readonly Queue<View> recent = new();
    private Side previous;
    private bool scoreOff, returnOff, bothOff, onsetOff, guardedOff;
    private double restL, restR;
    private bool calibrated;
    private int lastAt = int.MinValue;

    // A new region cannot replace a disappearing one. Count only indices valid at both instants.
    internal static int Direction(Band prior, Band current)
    {
        int count=0, net=0;
        for (int i=0; i<25; i++)
        {
            int a=prior.Strips[i], b=current.Strips[i];
            if (a==0 || b==0) continue;
            count++;
            double delta=b-a*current.Width/prior.Width;
            if (Math.Abs(delta)>=.5) net+=Math.Sign(delta);
        }
        return count>=13 && Math.Abs(net)*3>=count ? Math.Sign(net) : 0;
    }

    internal Output Observe(int at, Input frame, Band left, Band right, Result source)
    {
        if (at<=lastAt) throw new InvalidDataException("non-increasing sample");
        lastAt=at;
        if (!source.Usable)
        {
            recent.Clear();
            previous=Side.None;
            return default;
        }
        if (!calibrated)
        {
            // The entire opening is the same static pair in the BandStudy fixture.
            restL=frame.L; restR=frame.R;
            calibrated=true;
        }
        while (recent.TryPeek(out var head) && at-head.At>50) recent.Dequeue();
        Side side=source.Lit;
        if (side==Side.None || side!=previous) scoreOff=returnOff=bothOff=onsetOff=guardedOff=false;
        bool falling=false, widening=false, catching=false, strong=false;
        if (side!=Side.None)
        {
            bool l=side==Side.Left;
            double target=l?frame.L:frame.R, fellow=l?frame.R:frame.L;
            double gain=target-(l?restL:restR), follow=fellow-(l?restR:restL);
            foreach (var prior in recent)
            {
                double drop=(l?prior.L:prior.R)-target;
                if (drop>=1)
                {
                    falling=true;
                    if (Direction(l?prior.Left:prior.Right,l?left:right)>0)
                    {
                        widening=true;
                        strong |= drop>=8;
                    }
                }
                if (previous==Side.None && follow>=15 && follow>=.75*gain &&
                    fellow-(l?prior.R:prior.L)>=5 &&
                    Direction(l?prior.Right:prior.Left,l?right:left)<0) catching=true;
            }
            scoreOff |= falling;
            returnOff |= widening;
            bothOff |= widening || catching;
            onsetOff |= previous!=side && widening;
            guardedOff |= onsetOff || strong;
        }
        previous=side;
        recent.Enqueue(new(at,frame.L,frame.R,left,right));
        return new(side,scoreOff?Side.None:side,returnOff?Side.None:side,bothOff?Side.None:side,
            onsetOff?Side.None:side,guardedOff?Side.None:side,true,falling,widening,catching,strong);
    }
}
