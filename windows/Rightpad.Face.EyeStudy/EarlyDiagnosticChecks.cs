using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.PersonalFixtures;
using static Rightpad.Face.EyeStudy.DiagnosticChange;

namespace Rightpad.Face.EyeStudy;

// Labels exist only in the synthetic reporter. Neither the scorer nor the
// diagnostic receives a direction, trial boundary or future sample.
internal static class EarlyDiagnosticChecks
{
    private static readonly PersonalReference Prepared=new();
    private sealed class Group
    {
        internal readonly DiagnosticTotals Counts=new();
        internal int Directed,Shared,OriginalMatch,UpdatedMatch,Gained,Lost,AddedDirected,AddedMatch,
            ZeroPath,ZeroAdded,ZeroNonzero,AddedOpposite,SameAdded,ZeroRevised,ZeroReported,ZeroAddedReported;

        internal void Add(DiagnosticChange x,int path,bool reported)
        {
            Counts.Add(x);
            if (x.Added && x.SameEndpoint) SameAdded++;
            if (x.Added && Sign(x.AtScore!.Value.Order)*Sign(x.Final!.Value.Order)<0) AddedOpposite++;
            if (path==0)
            {
                ZeroPath++;
                if (reported) ZeroReported++;
                if (x.Flipped) ZeroRevised++;
                if (x.Added)
                {
                    ZeroAdded++;
                    if (reported) ZeroAddedReported++;
                    if (Sign(x.AtScore!.Value.Order)!=0) ZeroNonzero++;
                }
                return;
            }
            Directed++;
            if (x.AtScore is not { } latest) return;
            bool match=Sign(latest.Order)==path;
            if (x.Live is not { } live)
            {
                AddedDirected++;
                if (match) AddedMatch++;
                return;
            }
            Shared++;
            bool original=Sign(live.Order)==path;
            if (original) OriginalMatch++;
            if (match) UpdatedMatch++;
            if (!original && match) Gained++;
            if (original && !match) Lost++;
        }
    }

    private static DiagnosticChange CheckStream(PersonalFrame[] frames,ref int total,ref int votes,out bool reported)
    {
        var baseline=new PersonalComparison(Prepared);
        var trial=new PersonalComparison(Prepared);
        var original=new UnpromptedStudy(Prepared);
        var diag=new EarlyDiagnostics(Prepared);
        UnpromptedChange? old=null;
        DiagnosticChange? result=null;
        var captured=new OrderPrefixHolder();
        foreach (var f in frames)
        {
            var expected=baseline.Step(f);
            var tick=trial.Step(f);
            old=original.Step(f) ?? old;
            result=diag.Observe(f,tick) ?? result;
            // Verify candidate, state and timestamps after the diagnostic returns.
            Require(expected.Seq==tick.Seq && expected.Us==tick.Us && expected.ArrivalUs==tick.ArrivalUs &&
                expected.Recovered==tick.Recovered && expected.OnsetUs==tick.OnsetUs &&
                expected.Features==tick.Features && expected.Readings.SequenceEqual(tick.Readings),"candidate or timing changed");
            total++;
            votes+=tick.Readings.Count(x=>x.Vote!=Side.None);
            captured.Check(f,expected);
        }
        baseline.Stop(); trial.Stop();
        old=original.Stop() ?? old;
        result=diag.Complete() ?? result;
        Require(original.Changes==1 && diag.Totals.Changes==1 && result!=null && old!=null &&
            diag.Released && diag.Complete()==null,"single close");
        var x=result!.Value;
        reported=old!.Votes[(int)StudyMethod.LinearLocal]>0 || old.Votes[(int)StudyMethod.TemplateLocal]>0;
        Require(x.Paired== (original.PairedOrders==1) && (x.Live!=null)==(original.Early.Count==1),"3V paired count");
        Require(x.Live?.Order==old!.Prefix.Order && x.Final?.Order==old.Order &&
            x.Final?.Capture==old.Scored && x.Final?.Arrival==old.Received,"original measurement");
        if (x.Live is { } early)
            Require(early.Capture==old.Prefix.Capture && early.Arrival==old.Prefix.Delivery &&
                early.Arrival-old.Start<=80_000,"live deadline");
        Require(x.AtScore==captured.Expected,"independent capture horizon");
        if (x.AtScore is { } at)
            Require(x.Final!=null && at.Capture-old.Start<=80_000 && at.Arrival<=x.Final.Value.Arrival &&
                at.Capture<=x.Final.Value.Capture && (!x.Added || at.Arrival-old.Start>80_000),"future evidence");
        Require(!x.Paired || x.AtScore!=null,"lost original pair");
        return x;
    }

    // Independent oracle for scored changes. A score implies no gap, loss or
    // rest in its prefix. Feed 3V the capture clock only, keeping true receipt
    // times alongside it. Freeze this check at the exact original score.
    private sealed class OrderPrefixHolder
    {
        private OrderPrefix? prefix;
        private long lastArrival;
        internal Evidence? Expected;
        internal void Check(PersonalFrame f,StudyTick tick)
        {
            if (tick.OnsetUs is not long start || Expected!=null) return;
            prefix??=new(start);
            if (f.Us-start<=80_000)
            {
                var frame=new Frame(0,f.Left,f.Right);
                var p=Prepared.Geometry.Read(frame,true);
                if (p.L.Status==Status.Full && p.R.Status==Status.Full)
                {
                    prefix.Add(f with { AgeUs=0 },Prepared.Contrasts(frame));
                    lastArrival=f.ArrivalUs;
                }
            }
            if (tick.Features!=null && prefix.Order is double order)
                Expected=new(order,prefix.Capture!.Value,lastArrival);
        }
    }

    internal static IEnumerable<(string Group,int Path,PersonalFrame[] Frames)> DirectedControls()
    {
        // No intended side. Opposed drift is the known 3V counterexample.
        // Count changes with either original local vote only once.
        foreach (int jitter in new[]{0,3000})
        {
            var c=new Condition(54,new Sampling(16667,jitter),Disturbance.Opposed,.4);
            for (int phase=0;phase<ReliabilityInputs.Phases;phase++)
            for (int seed=0;seed<ReliabilityInputs.Seeds(c);seed++)
            {
                var frames=ReliabilityInputs.Generate(c,phase,seed,0);
                yield return ($"Opposed-{jitter}",0,frames.Select(f=>f with { AgeUs=25_000 }).ToArray());
            }
        }
        foreach (int duration in new[]{60,80,120})
        foreach (int jitter in new[]{0,3000})
        foreach (double bound in new[]{0,.1,.2,.4})
        {
            var c=new Condition(54,new Sampling(16667,jitter),Disturbance.Landmarks,bound,
                DurationMs:duration,Repeat:true);
            for (int phase=0;phase<ReliabilityInputs.Phases;phase++)
            for (int seed=0;seed<16;seed++)
            foreach (int path in new[]{1,-1})
            {
                var frames=ReliabilityInputs.Generate(c,phase,seed,path);
                yield return ($"Directed-{duration}-{jitter}-{bound:F1}",path,
                    frames.Select(f=>f with { AgeUs=25_000 }).ToArray());
            }
        }
    }

    private static PersonalFrame[] Stream(params StudyPoint[] points) =>
        new StudySession(0,"unused",[new("unused",Side.None,points)]).Stream();

    private static void Boundaries()
    {
        var local=Local(1);
        PersonalFrame[] samples=Stream([Open,Open,..local,Open,Open]);
        DiagnosticChange Test(PersonalFrame[] input,PersonalReference? reference=null)
        {
            var prepared=reference??Prepared;
            var score=new PersonalComparison(prepared);
            var diag=new EarlyDiagnostics(prepared);
            DiagnosticChange? result=null;
            foreach (var f in input) result=diag.Observe(f,score.Step(f)) ?? result;
            return diag.Complete() ?? result ?? throw new InvalidDataException("missing change");
        }
        var on=Test(samples.Select(f=>f with { AgeUs=20_000 }).ToArray());
        var late=Test(samples.Select(f=>f with { AgeUs=20_001 }).ToArray());
        Require(on.Paired && late.Added && late.SameEndpoint && late.Prefix==PrefixReason.Late &&
            late.AtScore?.Order==on.AtScore?.Order && late.Final?.Order==on.Final?.Order,"80/80.001 ms");
        var sparse=Test(samples.Where((_,i)=>i!=3 && i!=5).Select((f,i)=>
            f with { Seq=i+1,Us=f.Us+(i>=4 ? 1 : 0) }).ToArray());
        Require(sparse.Prefix==PrefixReason.Span && sparse.Final!=null && sparse.AtScore==null,"sparse 80.001");
        var changed=Test(samples.Select((f,i)=>i==7 ? f with { Left=default } : f).ToArray());
        Require(changed==Test(samples),"post-score loss cannot revise result");
        var missing=Test(samples,new PersonalReference(cycles:2));
        Require(missing.Score==ScoreReason.NoReference && missing.AtScore==null,"missing center");
        var gap=Test(samples.Select((f,i)=>i==4 ? f with { CaptureGap=true } : f).ToArray());
        Require(gap.Prefix==PrefixReason.Interrupted && gap.Score==ScoreReason.Interrupted,"tick gap");
        var stale=Test(samples.Select((f,i)=>i>=4 ? f with { AgeUs=100_001 } : f).ToArray());
        Require(stale.Score==ScoreReason.Interrupted && stale.Prefix==PrefixReason.Interrupted,"stale");
        var shortRun=Test(samples[..4]);
        Require(shortRun.Prefix==PrefixReason.End && shortRun.Score==ScoreReason.End,"cut tail");
        var many=Stream([Open,Open,..Enumerable.Range(0,100).SelectMany(_=>local.Concat(new[]{Open,Open})),..local[..2]]);
        var observer=new EarlyDiagnostics(Prepared);
        var method=new PersonalComparison(Prepared);
        foreach (var f in many) observer.Observe(f,method.Step(f));
        Require(observer.Totals.Paired==100 && !observer.Released,"continuous changes");
        var retained=observer.Totals;
        observer.Cancel();
        Require(observer.Released && observer.Complete()==null && retained.Changes==0 &&
            retained.Reasons.Cast<int>().All(n=>n==0),"cancel discards");
        try { observer.Observe(samples[0],new PersonalComparison(Prepared).Step(samples[0])); throw new Exception("resumed"); }
        catch (InvalidOperationException) { }
        var invalid=new EarlyDiagnostics(Prepared);
        var compare=new PersonalComparison(Prepared);
        foreach (var f in samples) invalid.Observe(f,compare.Step(f));
        try { invalid.Observe(samples[0],new PersonalComparison(Prepared).Step(samples[0])); throw new Exception("reordered"); }
        catch (InvalidDataException) { Require(invalid.Released && invalid.Totals.Changes==0,"discard on fault"); }
        Console.WriteLine("PASS deadline, sparse, frozen score, no reference, gap, stale, tail, 100 changes, cancel, late, reorder");
    }

    private static void Report(Dictionary<string,Group> groups)
    {
        Console.WriteLine("REASON,Group,Early,Score,Count");
        Console.WriteLine("ORDER,Group,Changes,Early,Scored,Paired,Added,Coincident,AddedCoincident,Revised,AddedOpposite,"+
            "Directed,Shared,OriginalMatch,UpdatedMatch,Gained,Lost,AddedDirected,AddedMatch,ZeroPath,ZeroAdded,ZeroNonzero,ZeroRevised,ZeroReported,ZeroAddedReported");
        int reasons=0;
        foreach (var (name,g) in groups)
        {
            var t=g.Counts;
            Require(t.Changes==t.Reasons.Cast<int>().Sum() && t.Paired+t.Added<=t.Scored &&
                g.Shared+g.AddedDirected<=g.Directed && g.Directed+g.ZeroPath==t.Changes &&
                g.UpdatedMatch-g.OriginalMatch==g.Gained-g.Lost,"summary partition");
            foreach (var early in Enum.GetValues<PrefixReason>())
            foreach (var score in Enum.GetValues<ScoreReason>())
            {
                int n=t.Reasons[(int)early,(int)score];
                if (n==0) continue;
                Console.WriteLine($"REASON,{name},{early},{score},{n}");
                reasons++;
            }
            Console.WriteLine($"ORDER,{name},{t.Changes},{t.Early},{t.Scored},{t.Paired},{t.Added},{t.Coincident},{g.SameAdded},"+
                $"{t.Revised},{g.AddedOpposite},{g.Directed},{g.Shared},{g.OriginalMatch},{g.UpdatedMatch},{g.Gained},{g.Lost},"+
                $"{g.AddedDirected},{g.AddedMatch},{g.ZeroPath},{g.ZeroAdded},{g.ZeroNonzero},{g.ZeroRevised},{g.ZeroReported},{g.ZeroAddedReported}");
        }
        Console.WriteLine($"REASONS {reasons}");
        Console.WriteLine($"ORDERS {groups.Count}");
    }

    internal static int Run()
    {
        Boundaries();
        var groups=new Dictionary<string,Group>();
        int frames=0,votes=0;
        foreach (var (name,path,input) in EarlyCoverage.DiagnosticInputs().Concat(DirectedControls()))
        {
            var x=CheckStream(input,ref frames,ref votes,out bool reported);
            if (!groups.TryGetValue(name,out var g)) groups.Add(name,g=new());
            g.Add(x,path,reported);
        }
        Require(groups.Values.Sum(g=>g.Counts.Changes)==12480+6144+80 && votes>0,"matrix size and positive controls");
        Require(groups["Opposed-0"].ZeroReported==16 && groups["Opposed-3000"].ZeroReported==64,
            "structured error must remain visible");
        Require(groups.Where(p=>p.Key.StartsWith("XY")).All(p=>p.Value.ZeroReported==0),"coordinate controls");
        Report(groups);
        Console.WriteLine($"PASS unchanged eight methods frames={frames} candidates={votes}");
        Console.WriteLine("PASS early diagnostics");
        return 0;
    }
}
