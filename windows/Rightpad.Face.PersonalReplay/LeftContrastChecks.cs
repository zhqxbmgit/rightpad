using static Rightpad.Face.Natural.Clock;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

internal static class LeftContrastChecks
{
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("Left contrast "+reason);
    }

    private readonly record struct ReadingPair(EyeData Eye,Supplement Gaps);
    private readonly record struct Basis(double A,double B,double C,double Score,double Band)
    {
        internal ReadingPair At(double depth,double? score=null,double? band=null,double scale=1)
        {
            double s=Score+(100-Score)*(score??depth);
            double g=scale*(1-depth);
            return new(Fixtures.Eye(s,Band*(1-(band??depth)),mask:0),
                new(null,100*scale,A*g,B*g,C*g));
        }
    }

    private static EyeCurves Make(Func<int,(ReadingPair L,ReadingPair R)> eyes,
        bool relabel=false,int end=4000,int late=0)
    {
        long begin=T(7000);
        List<TrialFrame> frames=[];
        for(int ms=20;ms<=end;ms+=20)
        {
            var (l,r)=eyes(ms);
            long at=begin+T(ms);
            long age=T(ms!=late?8:ms==2980?20:100);
            var sample=new Sample(ms/20,at,at+T(4),at+age,l.Eye,r.Eye);
            Samples.ValidateFrame(sample,frames.LastOrDefault()?.Frame);
            l.Gaps.Validate();
            r.Gaps.Validate();
            frames.Add(new(sample,l.Gaps,r.Gaps,BreakReason.None));
        }
        var window=new Pair(begin+T(relabel?3500:3300),begin+T(6000),
            relabel?Side.Right:Side.None,PairState.Missing,0,null,null);
        return new(1,window,frames.ToArray(),Replay.Run(frames.Select(x=>x.Frame)),
            relabel?Review.Followed:Review.Uncertain,begin);
    }

    internal static void Run()
    {
        static int Id(int ms)=>ms/20-1;
        var l=new Basis(12,16,8,20,20);
        var r=new Basis(6,8,4,36,16);
        var rest=(l.At(0),r.At(0));
        var strong=l.At(.75);
        var follow=r.At(.5);
        (ReadingPair,ReadingPair) Wink(int ms)=>ms<3400?rest:(strong,follow);
        double? Last(ReadingPair a,ReadingPair b)=>LeftContrast.Extract(Make(ms=>ms<3400?rest:(a,b)))[^1];

        // Same fractional closure in both eyes, different starting widths.
        // The absolute aperture change has a left bias on this input.
        var both=Make(ms=>ms<3400?rest:(l.At(.5),follow));
        Need(CandidateScan.Aperture(both,Id(3400))>1 && LeftContrast.Extract(both)[Id(3400)]==0,
            "equal fractions, unequal opening");
        var trace=LeftContrast.Extract(Make(Wink));
        Need(trace.Length==200 && trace[..Id(3000)].All(x=>x==null) && trace[Id(3000)]==0 &&
            trace[Id(3400)]==25 && trace[^1]==25,"on first fresh sample and through sustained follow");
        var mirror=LeftContrast.Extract(Make(ms=>{var (a,b)=Wink(ms);return (b,a);}));
        Need(trace.Select(x=>-x).SequenceEqual(mirror),"swap eyes including references");
        Need(Last(l.At(.75,scale:2),r.At(.5,scale:1.5))==25,"independent image scales");
        Need(Last(l.At(0),r.At(-.25))==0,"widening companion");
        Need(Last(l.At(.75,score:.5),follow)==12.5 && Last(l.At(.75,score:.25,band:.25),follow)==0,
            "bounded supporting check and disagreement");
        Need(Last(strong with {Gaps=strong.Gaps with {B=16}},follow)==0,"opposing central gap");
        Need(Last(l.At(1.5,.75,.75),r.At(1,.5,.5))==0,"negative projections cannot exceed full closure");
        Need(Last(strong with {Gaps=strong.Gaps with {A=null}},follow)==null &&
            Last(strong with {Gaps=strong.Gaps with {C=101}},follow)==null &&
            Last(strong,follow with {Eye=follow.Eye with {BandPct=null}})==null,"invalid or missing observations");

        // The same measurements can precede a delayed bilateral closure.
        // Later catch-up cannot withdraw a value that has already arrived.
        var twin=LeftContrast.Extract(Make(ms=>ms<3560?Wink(ms):(strong,r.At(.75))));
        Need(trace[..Id(3560)].SequenceEqual(twin[..Id(3560)]) && twin[Id(3560)]==0,
            "late catch-up counterexample");
        Need(trace.SequenceEqual(LeftContrast.Extract(Make(Wink,relabel:true))) &&
            trace[..(Id(3500)+1)].SequenceEqual(LeftContrast.Extract(Make(Wink,end:3500))),
            "no cue, answer or future dependence");
        var invalid=rest.Item1 with {Gaps=rest.Item1.Gaps with {B=0}};
        (ReadingPair,ReadingPair) Sparse(int ms)=>ms<2600?(invalid,rest.Item2):Wink(ms);
        Need(LeftContrast.Extract(Make(Sparse))[^1]==25 &&
            LeftContrast.Extract(Make(Sparse,late:2980)).All(x=>x==null),"reference delivery cutoff");
        Need(LeftContrast.Extract(Make(Wink,end:3400,late:3400))[^1]==null,"100 ms stale boundary");
        Console.WriteLine("PASS relative contrast, asymmetric opening, follow, signed gaps, counterexample and causal clock");
    }
}
