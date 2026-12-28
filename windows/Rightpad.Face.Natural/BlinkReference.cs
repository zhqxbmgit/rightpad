using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// A separate reference for the parallel observer. A score pulse can span
// negative eyelid projections, never a missing face, clock gap or bad score.
// It has no access to the action trials. Only bounded summaries survive.
internal sealed class BlinkReference
{
    internal readonly DirectionStudy Geometry;
    internal readonly EarlyStudy Early;
    internal BlinkReference(Aperture.Preparation prep)
    {
        Geometry=new(prep);
        Early=new(Geometry);
    }

    private const int MaxStep=50, MaxDuration=500, Limit=64;
    internal enum Result
    {
        Accepted, NoRest, Gap, Age, Face, Blink, Squint, Baseline, Axis,
        InvalidSite, Conflict, ScoreConflict, Asymmetric, Weak, Repeated,
        Long, Unconfirmed, NoGeometry, NoRise, Cut
    }

    internal readonly record struct Summary(long Start,long End,Result Reason,int Bands,
        int Peak,int Strong,int Missing,int Partial,int Rise0,int Rise1,int Return0,int Return1);

    private sealed class Pulse(long start,bool armed)
    {
        internal readonly long Start=start;
        internal Result? Fault=armed ? null : Result.NoRest;
        internal readonly EarlyStudy.Envelope[] Ranges=[new(),new()];
        internal readonly int[] Rise=new int[2], Return=new int[2];
        internal double Peak;
        internal int Strong,Missing,Partial;
        internal bool Returning,Confirming,Deep;
        private bool valley;

        internal void Sample(Signals s,Pair p,double score)
        {
            if(score>=60 && p.Relaxed) Fault??=Result.ScoreConflict;
            if(p.Valid && p.Peak>=60 && Math.Min(p.L.High,p.R.High)<30)
                Fault??=Result.Asymmetric;
            if(score>=60 && Math.Abs(s.Blink)>20) Fault??=Result.Asymmetric;
            if(score>=60 && Math.Min(s.BlinkL,s.BlinkR)>=45)
            {
                if(valley) Fault??=Result.Repeated;
                Strong++;
                Deep=true;
            }
            if(Deep && score<45) valley=true;
            Peak=Math.Max(Peak,score);
            if(Peak-score>5) Returning=true;
            if(!p.Valid) { Missing++; return; }
            if(p.L.Status!=Status.Full || p.R.Status!=Status.Full) { Partial++; return; }
            if(Missing>0 && !Returning) return;
            if(p.Peak<60 || score<35) return;
            for(int i=0;i<2;i++)
            {
                if(!DirectionStudy.InBand(i,p.Peak)) continue;
                (Returning ? Return : Rise)[i]++;
                Ranges[i].Include(p,s);
            }
        }

        internal Result Evaluate()
        {
            if(Fault is {} failure) return failure;
            if(Strong<2) return Result.Weak;
            if(Rise[0]+Rise[1]>0) return Result.Accepted;
            return Return[0]+Return[1]>0 ? Result.NoRise : Result.NoGeometry;
        }
    }

    private readonly List<Summary> records=[];
    private readonly int[] outcomes=new int[Enum.GetValues<Result>().Length];
    private readonly int[] rejectedFrames=new int[Enum.GetValues<Result>().Length];
    private Pulse? active;
    private long last=-1;
    private bool armed,frozen;
    private int overflow,relaxed;
    internal IReadOnlyList<Summary> Records=>records;
    internal int Count(Result reason)=>outcomes[(int)reason];
    internal bool Ready=>frozen && HasSupport;
    internal bool HasSupport=>Enumerable.Range(0,2).All(i=>
        Geometry.Cycles(i)>=DirectionStudy.MinimumCycles && Early.Support(i)>=DirectionStudy.MinimumCycles);

    private void End(long ms,Result? reason=null)
    {
        if(active is not {} pulse) return;
        var result=pulse.Fault ?? reason ?? pulse.Evaluate();
        int bands=0;
        if(result==Result.Accepted)
        {
            for(int i=0;i<2;i++)
            {
                // One full rising observation, or two full observations
                // on return with an independently observed rise in this pulse.
                if(pulse.Rise[i]==0 && pulse.Return[i]<2) continue;
                var range=pulse.Ranges[i];
                Geometry.IncludeCycle(i,range.MinGap,range.MaxGap);
                Early.IncludeCycle(i,range);
                bands|=1<<i;
            }
        }
        outcomes[(int)result]++;
        if(records.Count<Limit)
            records.Add(new(pulse.Start,ms,result,bands,(int)Math.Round(pulse.Peak),pulse.Strong,
                pulse.Missing,pulse.Partial,pulse.Rise[0],pulse.Rise[1],pulse.Return[0],pulse.Return[1]));
        else overflow++;
        active=null;
    }

    private static Result? Invalid(Signals s,Pair p,string? rejected)
    {
        if(rejected=="face") return Result.Face;
        if(rejected=="age") return Result.Age;
        if(rejected!=null || !s.BlinkValid) return Result.Blink;
        if(!s.SquintValid) return Result.Squint;
        if(!p.L.Quality.Axis || !p.R.Quality.Axis) return Result.Axis;
        if((p.L.Quality.Missing|p.R.Quality.Missing|p.L.Quality.Over|p.R.Quality.Over)!=0) return Result.InvalidSite;
        if(p.L.Status==Status.NoReference || p.R.Status==Status.NoReference) return Result.Baseline;
        if(p.L.Status==Status.Disagreement || p.R.Status==Status.Disagreement) return Result.Conflict;
        return null;
    }

    internal void Observe(Signals s,Pair p,string? rejected)
    {
        if(frozen) throw new InvalidOperationException("Reference frozen");
        long ms=s.Frame.Ms;
        if(ms<=last) throw new InvalidDataException("Blink reference order");
        bool gap=last>=0 && ms-last>MaxStep;
        last=ms;
        var invalid=Invalid(s,p,rejected);
        if(gap || invalid!=null)
        {
            if(invalid is {} bad) rejectedFrames[(int)bad]++;
            if(gap) rejectedFrames[(int)Result.Gap]++;
            End(ms,invalid ?? Result.Gap);
            armed=false;
            if(invalid!=null) return;
        }
        double score=Math.Max(s.BlinkL,s.BlinkR);
        bool rest=score<30 && p.Relaxed && p.L.Status==Status.Full && p.R.Status==Status.Full;
        if(rest)
        {
            relaxed++;
            if(active==null) { armed=true; return; }
            if(active.Confirming)
            {
                End(ms);
                armed=true;
                return;
            }
            if(ms-active.Start>MaxDuration) active.Fault??=Result.Long;
            active.Confirming=true;
            return;
        }
        if(active==null)
        {
            if(score<35)
            {
                if(!p.Valid || p.Peak>=60) armed=false;
                return;
            }
            active=new(ms,armed);
            armed=false;
        }
        if(active.Confirming)
        {
            active.Fault??=Result.Unconfirmed;
            active.Confirming=false;
        }
        if(ms-active.Start>MaxDuration) active.Fault??=Result.Long;
        if(score<30 && (!p.Valid || p.Peak>=60)) active.Fault??=Result.ScoreConflict;
        active.Sample(s,p,score);
    }

    internal void Freeze()
    {
        if(frozen) return;
        End(last,active?.Confirming==true ? Result.Unconfirmed : Result.Cut);
        Geometry.Freeze();
        Early.Freeze();
        frozen=true;
    }

    internal void Report()
    {
        Freeze();
        string totals=string.Join(',',Enum.GetValues<Result>().Where(x=>Count(x)>0).Select(x=>$"{x}:{Count(x)}"));
        string invalid=string.Join(',',Enum.GetValues<Result>().Where(x=>rejectedFrames[(int)x]>0).Select(x=>$"{x}:{rejectedFrames[(int)x]}"));
        Console.WriteLine($"BLINK_REFERENCE relaxed={relaxed} cycles={Geometry.Cycles(0)},{Geometry.Cycles(1)} ready={Ready} outcomes={totals} overflow={overflow} invalidFrames={invalid}");
        foreach(var r in records)
            Console.WriteLine($"BLINK_CYCLE startMs={r.Start} endMs={r.End} result={r.Reason} bands={r.Bands} peak={r.Peak} strong={r.Strong} missing={r.Missing} partial={r.Partial} rise={r.Rise0},{r.Rise1} return={r.Return0},{r.Return1}");
    }
}
