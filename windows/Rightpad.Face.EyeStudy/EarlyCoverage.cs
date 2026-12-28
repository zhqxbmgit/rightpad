using static Rightpad.Face.EyeStudy.Checks;

namespace Rightpad.Face.EyeStudy;

// Offline replay only. All deadlines are measured from the first observed
// onset. Neither the generating clock nor the scenario is passed to Step.
internal static class EarlyCoverage
{
    private static readonly PersonalReference Reference = new();
    private static readonly int[] Deadlines = [70,80,90,100,110];
    private const int Phases = 32;
    private const long Origin = 250_000;
    private enum Fault
    {
        Clean, MissingEarly, MissingLate, MissingOutside, Partial, Conflict, Bilateral,
        Reopening, Weak, Relaxed, Unarmed, Skip, NoSquint, CatchUp, Reversal, Short,
        XY01, XY02, XY04
    }

    private readonly record struct Input(int Hz, int Jitter, int Phase, int Age, int Path, Fault Fault);
    private sealed record Row(Input Input, UnpromptedStudy Study, UnpromptedChange Change,
        long? FirstCapture, long? FirstArrival, double?[] Orders, long?[] Delivered,
        string Barrier, long? BarrierAt)
    {
        internal bool Score => Change.Order.HasValue;
        internal bool Early => Change.Prefix.Order.HasValue;
        internal bool CanPair(int index) => Score && Orders[index].HasValue;
        internal long? Relative(long? value) => value-Change.Start;
    }

    private static PersonalFrame[] Make(Input c)
    {
        // Same movement for each rate. Random timing offsets are independent
        // of signal direction and delivery, fixed by phase for paired comparisons.
        var rng=new Random(4700+c.Phase);
        var samples=new List<PersonalFrame>();
        int first=c.Fault==Fault.Unarmed ? -1 : -4;
        for (int i=first; ;i++)
        {
            long t=(long)Math.Floor((i+c.Phase/(double)Phases)*1_000_000/c.Hz);
            if (i>0 && c.Jitter>0) t+=rng.Next(-c.Jitter,c.Jitter+1);
            double ms=t/1000d;
            bool moving=t>=0 && t<150_000;
            double level=moving ? Math.Min(72,40+.35*ms) : 0;
            if (moving)
                level=c.Fault switch
                {
                    Fault.Bilateral when t>=62_000=>85,
                    Fault.Reopening when t>=62_000=>40,
                    Fault.Weak=>47,
                    Fault.Relaxed when t>=62_000=>0,
                    _=>level
                };
            double shift=moving ? c.Path*4*ReliabilityInputs.Wave(ms,80) : 0;
            double left=level,right=level;
            if (moving && c.Fault is Fault.CatchUp or Fault.Reversal)
            {
                left=68; right=40;
                if (t>=62_000)
                {
                    right=c.Fault==Fault.Reversal ? 84 : 68;
                }
            }
            var l=ReliabilityInputs.Eye(true,54,left,shift);
            var r=ReliabilityInputs.Eye(false,54,right,shift);
            var blink=new EyeScores(left,right);
            var squint=blink;
            if (i==2)
            {
                if (c.Fault==Fault.MissingEarly) l=default;
                if (c.Fault==Fault.Partial) l=l with { A=-.1 };
                if (c.Fault==Fault.Conflict) l=l with { A=0 };
                if (c.Fault==Fault.NoSquint) squint=new(-1,-1);
            }
            if ((c.Fault==Fault.MissingLate && i==4) || (c.Fault==Fault.MissingOutside && i==7)) l=default;
            long seq=samples.Count+1+(c.Fault==Fault.Skip && i>=2 ? 1 : 0);
            samples.Add(new(seq,Origin+t,c.Age,l,r,blink,squint));
            if (t>=250_000 || (c.Fault==Fault.Short && i==3)) break;
        }
        return samples.ToArray();
    }

    private static Row Analyze(Input c, PersonalFrame[] frames)
    {
        var study=new UnpromptedStudy(Reference);
        UnpromptedChange? result=null;
        foreach (var f in frames) result=study.Step(f) ?? result;
        result=study.Stop() ?? result;
        Require(study.Changes==1 && result!=null,"single observable onset "+c);
        var change=result!;
        long start=change.Start;
        // Capture horizon is always capped at 80 ms. An alternative deadline
        // changes only which of those samples have arrived. Never feed this
        // diagnostic back to the scorer, never bridge lost or relaxed samples.
        var prefix=Deadlines.Select(_=>new OrderPrefix(start)).ToArray();
        var delivered=new long?[prefix.Length];
        long? firstCapture=null, firstArrival=null, barrierAt=null;
        string barrier="End";
        int count=0;
        long prev=-1, seq=-1;
        foreach (var f in frames)
        {
            if (f.Us<start) continue;
            long span=f.Us-start, arrival=f.ArrivalUs-start;
            Pair p=Reference.Geometry.Read(f.SignalsAt(0).Frame,true);
            bool cut=f.CaptureGap || f.AgeUs>100_000 || (prev>=0 && (f.Us-prev>50_000 || f.Seq!=seq+1));
            barrier=span>80_000 ? "Horizon" : cut ? "Interrupted" :
                p.L.Status==Status.Disagreement || p.R.Status==Status.Disagreement ? "Conflict" :
                p.L.Status!=Status.Full || p.R.Status!=Status.Full ? "Incomplete" :
                !f.Blink.Valid || !f.Squint.Valid ? "ScoreChannel" : p.Relaxed ? "Relaxed" : "End";
            if (barrier!="End") { barrierAt=span; break; }
            prev=f.Us; seq=f.Seq;
            if (++count>=3 && span>=50_000 && firstCapture==null)
                (firstCapture,firstArrival)=(span,arrival);
            var contrast=Reference.Contrasts(f.SignalsAt(0).Frame);
            for (int j=0;j<prefix.Length;j++)
            {
                if (arrival>Deadlines[j]*1000L) continue;
                // Delivery already tested above. Reuse 3V's exact integral on
                // capture times. Keep the actual delivery separately for audit.
                prefix[j].Add(f with { AgeUs=0 },contrast);
                if (prefix[j].Order!=null) delivered[j]=arrival;
            }
        }
        var orders=prefix.Select(x=>x.Order).ToArray();
        Require(orders[1]==change.Prefix.Order &&
            (orders[1]==null || delivered[1]==change.Prefix.Delivery-start),"80 ms parity");
        for (int i=0;i<orders.Length;i++)
        {
            Require(orders[i].HasValue==(firstArrival<=Deadlines[i]*1000L),"earliest qualified frame");
            Require(delivered[i]==null || delivered[i]<=Deadlines[i]*1000L,"no future sample");
        }
        if (change.Order!=null)
            Require(change.Ready && change.Scored-start>=80_000 && change.Received>=change.Scored &&
                (change.Loss==null || change.Loss>change.Scored) &&
                (change.Relaxed==null || change.Relaxed>change.Scored),"score continuity");
        return new(c,study,change,firstCapture,firstArrival,orders,delivered,barrier,barrierAt);
    }

    private static IEnumerable<Input> Matrix()
    {
        foreach (var (rate,jitter) in new[]{(30,0),(50,0),(60,0),(60,2000),(60,4000),(120,0),(120,2000)})
        foreach (int phase in Enumerable.Range(0,Phases))
        foreach (int age in new[]{0,10_000,20_000,25_000,30_000,30_001,35_000,40_000})
        foreach (int path in new[]{-1,0,1})
            yield return new(rate,jitter,phase,age,path,Fault.Clean);
        foreach (var fault in Enum.GetValues<Fault>().Skip(1).TakeWhile(x=>x<Fault.XY01))
        foreach (int phase in Enumerable.Range(0,Phases))
        foreach (int age in new[]{20_000,35_000})
            yield return new(60,0,phase,age,0,fault);
    }

    // Same zero-order coordinate perturbations as the 3V null controls.
    // Phase here is the compound phase * 64 + seed. Step is 16667 us,
    // distinct from the rational 60 Hz clock in the clean grid.
    private static IEnumerable<(Input Case, PersonalFrame[] Frames)> ErrorInputs()
    {
        foreach (var (fault,bound) in new[]{(Fault.XY01,.1),(Fault.XY02,.2),(Fault.XY04,.4)})
        foreach (int jitter in new[]{0,3000})
        {
            var condition=new Condition(54,new Sampling(16667,jitter),Disturbance.Landmarks,bound,Repeat:true);
            for (int phase=0;phase<ReliabilityInputs.Phases;phase++)
            for (int seed=0;seed<ReliabilityInputs.Seeds(condition);seed++)
            {
                var frames=ReliabilityInputs.Generate(condition,phase,seed,0);
                foreach (int age in new[]{6000,25000})
                {
                    var input=new Input(60,jitter,phase*64+seed,age,0,fault);
                    yield return (input,frames.Select(f=>f with { AgeUs=age }).ToArray());
                }
            }
        }
    }

    internal static IEnumerable<(string Group,int Path,PersonalFrame[] Frames)> DiagnosticInputs()
    {
        foreach (var c in Matrix())
            yield return ($"{c.Fault}-{c.Hz}-{c.Jitter}-{c.Age}",c.Path,Make(c));
        foreach (var (c,frames) in ErrorInputs())
            yield return ($"{c.Fault}-{c.Hz}-{c.Jitter}-{c.Age}",c.Path,frames);
    }

    private static void Verify(List<Row> rows)
    {
        // Changing only constant delivery time cannot change a capture-based
        // score under the freshness ceiling. Direction must not affect timing.
        foreach (var g in rows.GroupBy(r=>r.Input with { Age=0 }))
        {
            var x=g.First();
            Require(g.All(r=>r.Change.Order==x.Change.Order && r.Change.Scored==x.Change.Scored &&
                r.Change.Gate==x.Change.Gate && r.FirstCapture==x.FirstCapture),"fixed trajectory");
        }
        foreach (var r in rows.Where(x=>x.Input.Fault==Fault.Clean))
        {
            Require(r.Score && r.Study.RawUs==r.Study.SpanUs,"clean path");
            if (r.Input.Jitter==0 && r.Input.Hz==60)
                Require(r.FirstCapture==50_000 && r.Early==(r.Input.Age<=30_000),"exact 60 Hz");
            if (r.Input.Age>30_000) Require(!r.Early,"late by construction");
            if (r.Input.Path==0) Require(r.Orders.All(o=>o is null or 0),"no generated order");
        }
        foreach (var r in rows.Where(x=>x.Input.Fault>Fault.Clean && x.Input.Fault<Fault.XY01))
        {
            string gate=r.Input.Fault switch
            {
                Fault.MissingEarly or Fault.MissingLate or Fault.Partial or Fault.NoSquint or Fault.Conflict=>"Missing",
                Fault.MissingOutside=>"Scored", Fault.Skip=>"Interrupted", Fault.Short=>"Pending",
                _=>r.Input.Fault.ToString()
            };
            Require(r.Change.Gate==gate,"specific score gate "+r.Input);
            bool early=r.Input.Fault is not (Fault.MissingEarly or Fault.Partial or Fault.Conflict or Fault.NoSquint or Fault.Skip);
            // Relaxation at physical 62 ms can precede the 50 ms sample
            // relative to a later observed onset. That frame cannot count.
            if (r.Input.Fault==Fault.Relaxed && r.Change.Start-Origin+50_000>=62_000) early=false;
            Require(r.Early==(early && r.Input.Age==20_000),"loss position "+r.Input);
            Require(r.Score==(r.Input.Fault==Fault.MissingOutside),"score guard "+r.Input);
        }
        foreach (var r in rows.Where(x=>x.Input.Fault>=Fault.XY01))
            Require(r.Study.Counts.All(x=>x.Total==0),"zero-order control triggered");
        foreach (var r in rows.Where(x=>x.Score))
        {
            // In these runs no replayed prefix may extend beyond the
            // original score receipt. None changes the actual candidate.
            Require(r.Delivered.All(t=>t==null || t<=r.Relative(r.Change.Received)),"late prefix at score");
        }
        var exact=new Input(60,0,0,25_000,1,Fault.Clean);
        var times=Make(exact);
        var before=Analyze(exact,times.Select(f=>f.Us==Origin+50_000 ? f with { Us=f.Us-1 } : f).ToArray());
        Require(Analyze(exact,times).Early && !before.Early && before.Score && before.FirstCapture==66_666,
            "one microsecond before 50 ms");
        // Identical set of per-frame ages, merely exchange which reply is
        // late. Neither receipt is stale, out of order, or a lost sample.
        var variable=times.Select(f=>(f.Us-Origin) switch
        {
            50_000=>f with { AgeUs=31_000 }, 66_666=>f with { AgeUs=19_000 }, _=>f
        }).ToArray();
        var swapped=variable.Select(f=>f with { AgeUs=50_000-f.AgeUs }).ToArray();
        var slow=Analyze(exact,variable);
        var fast=Analyze(exact,swapped);
        Require(variable.Select(x=>x.AgeUs).Order().SequenceEqual(swapped.Select(x=>x.AgeUs).Order()) &&
            slow.FirstArrival==81_000 && fast.FirstArrival==69_000 && !slow.Early && fast.Early &&
            slow.Score && slow.Change.Order==fast.Change.Order,"same age distribution");
        Console.WriteLine("PASS 49999/50000 us, 80000/80001 us, identical ages with first qualifying replies at 81000/69000 us");
        // With legal but sparse captures there may be only two samples by
        // 80 ms. A later valid score need not imply a usable early measurement.
        var c=new Input(25,0,0,0,0,Fault.Clean);
        var frames=Make(c);
        int onset=Array.FindIndex(frames,x=>x.Us==Origin);
        Require(Analyze(c,frames).Early,"inclusive 80 ms");
        var sparse=frames.Select((f,i)=>i>=onset+2 ? f with { Us=f.Us+1 } : f).ToArray();
        var delayed=Analyze(c,sparse);
        Require(delayed.Score && delayed.FirstCapture==null && !delayed.Early,"80 ms plus one us");
        // An end cannot revise an earlier decision. Removing one later sample
        // may invalidate the full score without altering the on-time prefix.
        var a=rows.First(r=>r.Input==new Input(60,0,0,20_000,0,Fault.Clean));
        var b=rows.First(r=>r.Input==a.Input with { Fault=Fault.MissingLate });
        var d=rows.First(r=>r.Input==a.Input with { Fault=Fault.MissingOutside });
        Require(a.Orders[1]==b.Orders[1] && !b.Score && d.Score && b.Study.RawUs==d.Study.RawUs,"same coverage different positioning");
    }

    private static void Report(List<Row> rows)
    {
        Console.WriteLine("CASE,Hz,JitterUs,Phase,AgeUs,Path,Scenario,SpanUs,RawUs,StartOffsetUs,Ready,FirstCaptureUs,FirstArrivalUs,"+
            "Barrier,BarrierUs,Gate,GateUs,ScoreCaptureUs,ScoreArrivalUs,ScoreOrder,Recovered,"+
            string.Join(',',Deadlines.SelectMany(x=>new[] { $"Order{x}",$"Delivery{x}Us" })));
        foreach (var r in rows)
        {
            var c=r.Input;
            var x=r.Change;
            string values=string.Join(',',Deadlines.Select((_,i)=>$"{r.Orders[i]:F8},{r.Delivered[i]}"));
            Console.WriteLine($"CASE,{c.Hz},{c.Jitter},{c.Phase},{c.Age},{c.Path},{c.Fault},{r.Study.SpanUs},{r.Study.RawUs},"+
                $"{x.Start-Origin},{x.Ready},{r.FirstCapture},{r.FirstArrival},{r.Barrier},{r.BarrierAt},{x.Gate},{r.Relative(x.StopUs)},"+
                $"{r.Relative(x.Scored)},{r.Relative(x.Received)},{x.Order:F8},{x.Recovered},{values}");
        }
        Console.WriteLine($"CASES {rows.Count}");
        Console.WriteLine("BUDGET,Hz,JitterUs,AgeUs,Scenario,LimitMs,Trials,Early,Scored,Paired,EarlyOnly,ScoreOnly,Neither,"+
            "PairCapturedBy80,ScoreDeliveredByLimit,NonzeroPairs,Opposite,LastDeliveryUs,AddedPairs,AddedOpposite,RevisedSign");
        int groups=0;
        foreach (var g in rows.GroupBy(r=>(r.Input.Hz,r.Input.Jitter,r.Input.Age,r.Input.Fault)))
        for (int i=0;i<Deadlines.Length;i++)
        {
            var (rate,jitter,age,fault)=g.Key;
            int n=g.Count(),e=g.Count(r=>r.Orders[i]!=null),s=g.Count(r=>r.Score),p=g.Count(r=>r.CanPair(i));
            var signed=g.Where(r=>r.CanPair(i) && Math.Abs(r.Orders[i]!.Value)>1e-8 &&
                Math.Abs(r.Change.Order!.Value)>1e-8).ToArray();
            int opposite=signed.Count(r=>r.Orders[i]*r.Change.Order<0);
            int added=g.Count(r=>r.CanPair(i) && !r.Early);
            int addedOpposite=signed.Count(r=>!r.Early && r.Orders[i]*r.Change.Order<0);
            int revised=g.Count(r=>r.Orders[i]*r.Orders[1]<0 &&
                Math.Abs(r.Orders[i]!.Value)>1e-8 && Math.Abs(r.Orders[1]!.Value)>1e-8);
            int captured=g.Count(r=>r.Score && r.FirstCapture!=null);
            int onTime=g.Count(r=>r.Relative(r.Change.Received)<=Deadlines[i]*1000L);
            Console.WriteLine($"BUDGET,{rate},{jitter},{age},{fault},{Deadlines[i]},{n},{e},{s},{p},{e-p},{s-p},{n-e-s+p},"+
                $"{captured},{onTime},{signed.Length},{opposite},{g.Max(r=>r.Delivered[i])},{added},{addedOpposite},{revised}");
            groups++;
        }
        Console.WriteLine($"BUDGETS {groups}");
    }

    internal static int Run()
    {
        var rows=Matrix().Select(c=>Analyze(c,Make(c))).Concat(ErrorInputs().Select(x=>Analyze(x.Case,x.Frames))).ToList();
        Verify(rows);
        Console.WriteLine("PASS frozen 3V parity, original timestamps, no post-score evidence, separate capture, delivery and scoring gates");
        Report(rows);
        Console.WriteLine("PASS early coverage");
        return 0;
    }
}
