namespace Rightpad.Face.EyeStudy;

// Offline shadow decisions. All four use the same original score opportunity,
// never a cue, a recovery label, a future sample or a second chance.
internal enum EarlyPolicy { Live, Fill, Veto, Supported }
internal enum Evaluation { NoScore, NoPrefix, Conflict, Weak, Unsupported, Candidate }
internal readonly record struct ShadowVote(Evaluation State,Side Side=Side.None);
internal sealed record StrategyTick(long Start,long Capture,long Arrival,long? LiveArrival,long? SupplementArrival,
    ShadowVote[] Votes);

internal sealed class EarlyStrategies(PersonalReference reference)
{
    // Compute the overall features over exactly the same samples as the
    // chosen local prefix. Do not borrow later blink/squint values for Live.
    private sealed class Means
    {
        private PersonalWindow.Integral gap,blink,squint;
        private readonly long start;
        private long last;
        internal Means(long origin) => start=last=origin;
        private bool sealedPrefix;
        private (long At,double Gap,double Blink,double Squint)? live,latest;

        internal void Add(PersonalFrame f,Pair pair)
        {
            if (sealedPrefix) return;
            if (f.Us-start>80_000 || pair.L.Status!=Status.Full || pair.R.Status!=Status.Full ||
                pair.Relaxed || !f.Blink.Valid || !f.Squint.Valid || f.CaptureGap || f.AgeUs>100_000)
            {
                sealedPrefix=true;
                return;
            }
            double t=(f.Us-start)/1000d,dt=(f.Us-last)/1000d;
            last=f.Us;
            gap.Add(t,dt,pair.L.Closure-pair.R.Closure);
            blink.Add(t,dt,f.Blink.Gap);
            squint.Add(t,dt,f.Squint.Gap);
            if (t<50) return;
            latest=(f.Us,gap.Mean(t),blink.Mean(t),squint.Mean(t));
            if (f.ArrivalUs-start<=80_000) live=latest;
        }

        internal PersonalFeatures Features(Evidence e,bool onTime,NaturalCenter center)
        {
            var m=(onTime ? live : latest) ?? throw new InvalidDataException("missing prefix means");
            if (m.At!=e.Capture) throw new InvalidDataException("mismatched prefix");
            // Same one-sided discount and scaling as PersonalWindow.Add.
            static double Relative(double x,double bias) =>
                Math.Clamp((x-Math.Clamp(bias,Math.Min(x,0),Math.Max(x,0)))/36,-1,1);
            // Linear weights on the two local terms are equal. Using the mean
            // twice preserves their sum. This is not valid for template distance.
            return new(Relative(m.Gap,center.Gap),Relative(m.Blink,center.Blink),
                Relative(m.Squint,center.Squint),e.Order,e.Order);
        }
    }

    private readonly EarlyDiagnostics diagnostics=new(reference);
    private Means? means;
    private bool decided,ended;
    internal bool Released=>means==null && diagnostics.Released;

    private ShadowVote Decide(EarlyPolicy policy,DiagnosticChange d,Pair now,PersonalFeatures whole)
    {
        var selected=d.Live ?? (policy==EarlyPolicy.Live ? null : d.AtScore);
        if (selected is not { } evidence) return new(Evaluation.NoPrefix);
        if (policy is EarlyPolicy.Veto or EarlyPolicy.Supported && d.Flipped)
            return new(Evaluation.Conflict);
        var features=means!.Features(evidence,d.Live!=null,reference.Center!);
        if (policy==EarlyPolicy.Supported)
            features=whole with { Inner=evidence.Order, Outer=evidence.Order };
        var side=features.Linear(true);
        if (side==Side.None) return new(Evaluation.Weak);
        if (side==Side.Left && now.MaxDifference<=-6 || side==Side.Right && now.MinDifference>=6)
            return new(Evaluation.Conflict);
        if (policy==EarlyPolicy.Supported)
        {
            int sign=side==Side.Left ? 1 : -1;
            bool lead=side==Side.Left ? now.MinDifference>=6 : now.MaxDifference<=-6;
            if (!lead || sign*whole.Gap<=0 || (sign*whole.Blink<=0 && sign*whole.Squint<=0))
                return new(Evaluation.Unsupported);
        }
        return new(Evaluation.Candidate,side);
    }

    internal StrategyTick? Observe(PersonalFrame f,StudyTick tick)
    {
        if (ended) throw new InvalidOperationException("comparison ended");
        try
        {
            diagnostics.Observe(f,tick);
            if (tick.Recovered) { means=null; decided=false; }
            if (tick.OnsetUs is not long start || decided) return null;
            means??=new Means(start);
            var pair=reference.Geometry.Read(new Frame(0,f.Left,f.Right),true);
            means.Add(f,pair);
            if (tick.Features is not { } features) return null;
            var d=diagnostics.ScoredNow ?? throw new InvalidDataException("missing frozen decision");
            if (d.Score!=ScoreReason.Scored || d.Final?.Capture!=tick.Us ||
                d.Live?.Arrival-start>80_000 || d.AtScore?.Capture-start>80_000 ||
                d.AtScore?.Arrival>tick.ArrivalUs || d.Live?.Arrival>tick.ArrivalUs)
                throw new InvalidDataException("invalid evidence clock");
            var votes=Enum.GetValues<EarlyPolicy>().Select(p=>Decide(p,d,pair,features)).ToArray();
            means=null;
            decided=true;
            return new(start,tick.Us,tick.ArrivalUs,d.Live?.Arrival,d.AtScore?.Arrival,votes);
        }
        catch { Stop(); throw; }
    }

    internal void Stop()
    {
        ended=true;
        means=null;
        diagnostics.Cancel();
    }
}
