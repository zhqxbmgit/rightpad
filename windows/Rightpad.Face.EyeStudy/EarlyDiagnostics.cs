namespace Rightpad.Face.EyeStudy;

// Read-only side calculation for an already emitted StudyTick. The observer
// project does not link this file. No timer, frame queue, label or output sink.
internal enum PrefixReason
{
    OnTime, Late, Span, Interrupted, Missing, Partial, Conflict, NoScores, Relaxed, End
}

internal enum ScoreReason
{
    Scored, NoReference, Unarmed, Interrupted, Missing, Partial, Conflict, NoScores,
    Bilateral, Reopening, Reversal, CatchUp, Weak, Expired, Relaxed, End
}

internal readonly record struct Evidence(double Order, long Capture, long Arrival);
internal readonly record struct DiagnosticChange(PrefixReason Prefix, ScoreReason Score,
    Evidence? Live, Evidence? AtScore, Evidence? Final)
{
    internal static int Sign(double value) => Math.Abs(value)<=1e-8 ? 0 : Math.Sign(value);
    internal bool Paired => Live!=null && Final!=null;
    internal bool Added => Live==null && AtScore!=null;
    internal bool SameEndpoint => AtScore is { } a && Final is { } b && a.Capture==b.Capture;
    internal bool Flipped => Live is { } a && AtScore is { } b && Sign(a.Order)*Sign(b.Order)<0;
}

// One mutually exclusive cell per change. A sign is not a vote.
internal sealed class DiagnosticTotals
{
    internal readonly int[,] Reasons=new int[Enum.GetValues<PrefixReason>().Length,Enum.GetValues<ScoreReason>().Length];
    internal int Changes, Early, Scored, Paired, Added, Coincident, Revised;

    internal void Clear()
    {
        Array.Clear(Reasons);
        Changes=Early=Scored=Paired=Added=Coincident=Revised=0;
    }

    internal void Add(DiagnosticChange x)
    {
        Reasons[(int)x.Prefix,(int)x.Score]++;
        Changes++;
        if (x.Live!=null) Early++;
        if (x.Final!=null) Scored++;
        if (x.Paired) Paired++;
        if (x.Added) Added++;
        if (x.SameEndpoint) Coincident++;
        if (x.Flipped) Revised++;
    }
}

internal sealed class EarlyDiagnostics(PersonalReference reference)
{
    private sealed class Change(long start)
    {
        internal readonly long Start=start;
        private PersonalWindow.Integral inner,outer;
        private long last=start;
        private int count;
        private PrefixReason? barrier;
        private ScoreReason? reason;
        private Evidence? live, latest, atScore, final;

        private static PrefixReason? Problem(PersonalFrame f,Pair p,bool cut)
        {
            if (cut) return PrefixReason.Interrupted;
            if (p.L.Status==Status.Disagreement || p.R.Status==Status.Disagreement) return PrefixReason.Conflict;
            if (!p.Valid) return PrefixReason.Missing;
            if (p.L.Status!=Status.Full || p.R.Status!=Status.Full) return PrefixReason.Partial;
            if (!f.Blink.Valid || !f.Squint.Valid) return PrefixReason.NoScores;
            return p.Relaxed ? PrefixReason.Relaxed : null;
        }

        private void Measure(PersonalFrame f,PersonalReference prepared,PrefixReason? problem)
        {
            if (barrier!=null) return;
            long span=f.Us-Start;
            if (span>80_000) { barrier=PrefixReason.Span; return; }
            if (problem!=null) { barrier=problem; return; }
            double t=span/1000d,dt=(f.Us-last)/1000d;
            last=f.Us;
            var (a,b)=prepared.Contrasts(new Frame(0,f.Left,f.Right));
            inner.Add(t,dt,a);
            outer.Add(t,dt,b);
            if (++count<3 || span<50_000) return;
            static double Bound(double x)=>Math.Clamp(-x*80/12,-1,1);
            latest=new Evidence((Bound(inner.Slope(t))+Bound(outer.Slope(t)))/2,f.Us,f.ArrivalUs);
            if (f.ArrivalUs-Start<=80_000) live=latest;
        }

        internal void Add(PersonalFrame f,StudyTick tick,PersonalReference prepared)
        {
            var reading=tick[StudyMethod.LinearLocal];
            var pair=prepared.Geometry.Read(new Frame(0,f.Left,f.Right),true);
            var problem=Problem(f,pair,reading.State=="Interrupted");
            Measure(f,prepared,problem);
            // Early observation can continue after a refusal (e.g. bilateral).
            // The actual score decision is frozen on its own original frame.
            if (reason!=null) return;
            if (tick.Features is { } features)
            {
                reason=ScoreReason.Scored;
                final=new Evidence((features.Inner+features.Outer)/2,tick.Us,tick.ArrivalUs);
                atScore=latest;
                return;
            }
            reason=reading.State switch
            {
                "Pending" => null,
                "Waiting" => ScoreReason.Relaxed,
                "Locked" => ScoreReason.Unarmed,
                "Missing" => problem switch
                {
                    PrefixReason.Partial=>ScoreReason.Partial,
                    PrefixReason.Conflict=>ScoreReason.Conflict,
                    PrefixReason.NoScores=>ScoreReason.NoScores,
                    _=>ScoreReason.Missing
                },
                "NoReference"=>ScoreReason.NoReference,
                "Interrupted"=>ScoreReason.Interrupted,
                "Bilateral"=>ScoreReason.Bilateral,
                "Reopening"=>ScoreReason.Reopening,
                "Reversal"=>ScoreReason.Reversal,
                "CatchUp"=>ScoreReason.CatchUp,
                "Weak"=>ScoreReason.Weak,
                "Expired"=>ScoreReason.Expired,
                _=>throw new InvalidDataException("Unexpected local gate")
            };
        }

        internal DiagnosticChange Result() => new(
            live!=null ? PrefixReason.OnTime : latest!=null ? PrefixReason.Late : barrier ?? PrefixReason.End,
            reason ?? ScoreReason.End,live,atScore,final);
    }

    private Change? current;
    private bool ended;
    private long lastSeq,lastUs=-1,lastArrival=-1;
    internal DiagnosticTotals Totals { get; }=new();
    // Valid only on the scoring tick. Never require recovery to read it.
    internal DiagnosticChange? ScoredNow { get; private set; }
    internal bool Released => current==null;

    internal DiagnosticChange? Observe(PersonalFrame f,StudyTick tick)
    {
        ScoredNow=null;
        if (ended) throw new InvalidOperationException("Diagnostics closed");
        try
        {
            if (f.Seq!=tick.Seq || f.Us!=tick.Us || f.ArrivalUs!=tick.ArrivalUs ||
                f.Seq<=lastSeq || f.Us<=lastUs || f.ArrivalUs<lastArrival || f.AgeUs<0)
                throw new InvalidDataException("Mismatched diagnostic receipt");
            lastSeq=f.Seq;
            lastUs=f.Us;
            lastArrival=f.ArrivalUs;
            if (tick.Recovered) return FinishChange();
            if (tick.OnsetUs is not long start) return null;
            if ((current==null && start!=f.Us) || (current!=null && start!=current.Start))
                throw new InvalidDataException("Discontinuous diagnostic stream");
            current??=new Change(start);
            current.Add(f,tick,reference);
            if (tick.Features!=null) ScoredNow=current.Result();
            return null;
        }
        catch { Cancel(); throw; }
    }

    private DiagnosticChange? FinishChange()
    {
        if (current==null) return null;
        var result=current.Result();
        current=null;
        Totals.Add(result);
        return result;
    }

    // Closing a valid measurement interval may account for an unfinished
    // tail. User cancellation or a stream failure must instead discard it.
    internal DiagnosticChange? Complete()
    {
        ScoredNow=null;
        if (ended) return null;
        ended=true;
        return FinishChange();
    }

    internal void Cancel()
    {
        ScoredNow=null;
        ended=true;
        current=null;
        Totals.Clear();
    }
}
