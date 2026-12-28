using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.ReliabilityInputs;

namespace Rightpad.Face.EyeStudy;

internal static class LidProfileChecks
{
    private static readonly PersonalReference Reference=new();
    private static readonly StudyMethod[] Methods=Enum.GetValues<StudyMethod>();
    private static int framesChecked, votes, profiles, limits;
    private static bool Near(double a,double b)=>Math.Abs(a-b)<1e-8;
    private static bool Same(LidSlope? x,Evidence? y)=>x?.Capture==y?.Capture && x?.Arrival==y?.Arrival;

    // Every fixture in this comparison is one continuous change.
    private static LidChange RunOne(PersonalFrame[] frames,Action<long,LidChange>? snapshot=null)
    {
        var reader=new PersonalComparison(Reference);
        var original=new PersonalComparison(Reference);
        var diagnostic=new EarlyDiagnostics(Reference);
        var profile=new LidProfile(Reference);
        LidChange? result=null;
        DiagnosticChange? old=null;
        foreach(var f in frames)
        {
            var expected=original.Step(f);
            var tick=reader.Step(f);
            var ended=profile.Observe(f,tick);
            var prior=diagnostic.Observe(f,tick);
            Require((ended==null)==(prior==null) && (ended==null || result==null),"one change");
            if(ended!=null) { result=ended; old=prior; }
            if(profile.Current is {} current) snapshot?.Invoke(f.Us,current);
            Require(expected with { Readings=tick.Readings }==tick &&
                expected.Readings.SequenceEqual(tick.Readings),"original methods");
            framesChecked++;
            votes+=tick.Readings.Count(x=>x.Vote!=Side.None);
        }
        reader.Stop();
        original.Stop();
        var tail=profile.Complete();
        var last=diagnostic.Complete();
        Require(result==null || tail==null,"extra onset");
        var x=result??tail??throw new InvalidDataException("no onset");
        var d=old??last??throw new InvalidDataException("missing diagnostic");
        Require(Same(x.Live,d.Live) && Same(x.AtScore,d.AtScore),"3AA time mismatch");
        foreach(var m in Methods)
            if(x.Stop(m) is { Before.Live: {} v } stop)
                Require(v.Capture<stop.Capture && v.Arrival<=stop.Arrival && v.Arrival-x.Start<=80_000,"future evidence");
        return x;
    }

    // Equal and opposite pixel offsets keep the sum of the three gaps
    // fixed, despite unequal resting widths. C is expressed in points.
    private static Gaps Bend(Gaps g,bool left,double c)
    {
        double edge=left ? .16 : .15, middle=left ? .28 : .30;
        double shift=g.Width*c/100/(2/middle+1/edge);
        return g with { A=g.A+shift,B=g.B-2*shift,C=g.C+shift };
    }

    private static PersonalFrame Shape(PersonalFrame f,double c)
        =>f with { Left=Bend(f.Left,true,c/2),Right=Bend(f.Right,false,-c/2) };

    private static PersonalFrame[] Line(long age,params long[] times)
    {
        var data=new List<PersonalFrame>();
        foreach(long t in new long[]{-60_000,-40_000,-20_000}.Concat(times))
        {
            double level=t<0?0:60;
            var scores=new EyeScores(level,level);
            var f=new PersonalFrame(data.Count+1,OriginUs+t,age,Eye(true,54,level,0),Eye(false,54,level,0),scores,scores);
            data.Add(Shape(f,t<0?0:t/10_000d));
        }
        return data.ToArray();
    }

    private static void Arithmetic()
    {
        var l=Eye(true,54,50,0);
        var r=Eye(false,54,50,0);
        var hand=Reference.Contrasts(new(0,new(54,l.A*1.04,l.B*.92,l.C*1.04),r));
        Require(Near(hand.Inner,-6) && Near(hand.Outer,6),"48 54 48");
        var right=Reference.Contrasts(new(0,l,Eye(false,54,50,3)));
        Require(Near(right.Inner,3) && Near(right.Outer,3),"right site alignment");
        foreach(var sign in new[]{1,-1})
        foreach(var amp in new[]{.5,2d,4d})
        {
            var x=RunOne(Line(0,0,20_000,40_000,60_000,80_000)
                .Select(f=>Shape(f,(sign*amp-1)*Math.Max(f.Us-OriginUs,0)/10_000d)).ToArray());
            Require(x.Live is {} v && Near(v.C,sign*amp*8) && Near(v.E,0),"raw slope independent of clipping");
        }
        var edge=RunOne(Line(30_000,0,25_000,50_000,80_000));
        var uneven=RunOne(Line(30_000,0,1_100,25_000,42_999,50_000,80_000));
        Require(edge.Live is {} at && at.Arrival==OriginUs+80_000 && at.Count==3 &&
            Near(at.C,8) && Near(uneven.Live!.Value.C,8) && edge.AtScore?.Capture==OriginUs+80_000,"time integral");
        Require(RunOne(Line(30_001,0,25_000,50_000,80_000)) is { Live:null, AtScore:not null } &&
            RunOne(Line(0,0,25_000,49_999)).Live==null && RunOne(Line(0,0,50_000)).Live==null,"deadlines");
        var line=Line(6_000,0,20_000,40_000,60_000,80_000);
        var varied=line[4];
        foreach(var bad in new[]{varied with { Left=default },varied with { CaptureGap=true },
            varied with { Squint=new(-1,-1) },varied with { Right=varied.Right with { B=-.1 } },
            varied with { Left=varied.Left with { B=0 } }})
        {
            var copy=line.ToArray();
            copy[4]=bad;
            Require(RunOne(copy) is { Live:null,Captured:null },"no bridging");
        }
        var p=new LidProfile(Reference);
        var method=new PersonalComparison(Reference);
        foreach(var f in line.Take(6)) p.Observe(f,method.Step(f));
        p.Cancel();
        Require(p.Current==null && p.Complete()==null,"cancel");
        try { p.Observe(line[6],method.Step(line[6])); throw new Exception("late frame"); }
        catch(InvalidOperationException) { }
        var invalid=new LidProfile(Reference);
        try { invalid.Observe(line[1],new PersonalComparison(Reference).Step(line[0])); throw new Exception("ticket"); }
        catch(InvalidDataException) { Require(invalid.Closed,"fault close"); }
        Console.WriteLine("PASS hand check, mirror, unclipped slope, interpolation, missing, clock, cancel");
    }

    private static void Timing()
    {
        Console.WriteLine("LIMIT,DelayMs,Tail,Method,Trials,Live,Terminal,Before,OnlyLater,NoTerminal,MinPointsBefore,MaxPointsBefore,MinSpanUs,MaxSpanUs,FirstStateCounts");
        foreach(int ms in new[]{33,40,60,80,100,120})
        {
            var results=new List<(int Tail,LidChange Result)>();
            foreach(int sign in new[]{-1,1})
            foreach(int phase in Enumerable.Range(0,16))
            foreach(int age in new[]{6000,25000,35000})
            {
                List<(LidPrefix,LidSlope?,string?,LidStop?)>? prior=null;
                PersonalFrame[]? start=null;
                foreach(int tail in new[]{0,1,2})
                {
                    var input=EarlyStrategyChecks.Fork(sign,phase,age,ms*1000,tail);
                    long split=OriginUs+ms*1000;
                    for(int i=0;i<input.Length;i++)
                    {
                        double t=(input[i].Us-OriginUs)/1000d;
                        if(t>=0 && t<200) input[i]=Shape(input[i],sign*4*Wave(t,80));
                    }
                    var common=input.TakeWhile(f=>f.Us<split).ToArray();
                    start??=common;
                    Require(start.SequenceEqual(common),"fixture prefix");
                    var steps=new List<(LidPrefix,LidSlope?,string?,LidStop?)>();
                    var x=RunOne(input,(us,c)=>
                    {
                        if(us<split)
                            foreach(var m in Methods) steps.Add((c.Prefix,c.Captured,c.Barrier,c.Stop(m)));
                    });
                    prior??=steps;
                    Require(steps.Count==common.Count(f=>f.Us>=OriginUs)*Methods.Length &&
                        steps.Count>0 && prior.SequenceEqual(steps),"future tail leakage");
                    results.Add((tail,x));
                }
            }
            foreach(var group in results.GroupBy(x=>x.Tail))
            foreach(var method in Methods)
            {
                var changes=group.Select(x=>x.Result).ToArray();
                var stops=changes.Select(c=>c.Stop(method)).OfType<LidStop>().ToArray();
                int before=stops.Count(s=>s.Before.Live!=null);
                int later=changes.Count(c=>c.Live!=null && c.Stop(method) is { Before.Live:null });
                if(ms==33 && group.Key==2 && method==StudyMethod.Geometry80)
                    Require(stops.Length==96 && before==0 && stops.All(s=>s.State=="Bilateral"),"fast bilateral");
                string states=string.Join("|",stops.GroupBy(s=>s.State).Select(g=>$"{g.Key}={g.Count()}"));
                var span=stops.Select(s=>s.Before.Span).DefaultIfEmpty().ToArray();
                Console.WriteLine($"LIMIT,{ms},{group.Key},{method},{changes.Length},{changes.Count(c=>c.Live!=null)},"+
                    $"{stops.Length},{before},{later},{changes.Length-stops.Length},"+
                    $"{stops.Select(s=>s.Before.Count).DefaultIfEmpty().Min()},{stops.Select(s=>s.Before.Count).DefaultIfEmpty().Max()},"+
                    $"{span.Min()},{span.Max()},{states}");
                limits++;
            }
        }
        Console.WriteLine($"LIMITS {limits}");
    }

    private static PersonalFrame[] Samples(Sampling rate,int phase,int seed,string noise,double bound,int duration,int sign)
    {
        var rng=new Random(731+seed*Phases+phase);
        double Draw()=>(rng.NextDouble()*2-1)*bound;
        var sample=Generate(new(54,rate,Disturbance.Clean,0),phase,seed,0);
        for(int i=0;i<sample.Length;i++)
        {
            var f=sample[i];
            double ms=(f.Us-OriginUs)/1000d;
            double wave=Wave(ms,duration);
            double level=ms<0 || ms>=180 ? 0 : 40+Math.Min(25,ms*.25);
            var scores=new EyeScores(level,level);
            var clean=f with { Left=Eye(true,54,level,0),Right=Eye(false,54,level,0),Blink=scores,Squint=scores };
            var shaped=Shape(clean,sign*8*wave);
            Require(Near(shaped.Left.Ratio(7),clean.Left.Ratio(7)) &&
                Near(shaped.Right.Ratio(7),clean.Right.Ratio(7)),"fixed whole eye");
            Gaps Error(Gaps g,int side)=>noise switch
            {
                "Corners"=>Project(g,Draw,false),
                "AllPoints"=>Project(g,Draw,true),
                "Middle"=>g with { B=g.B+side*bound*wave*(seed%2==0?1:-1) },
                _=>g
            };
            sample[i]=shaped with { Left=Error(shaped.Left,1),Right=Error(shaped.Right,-1) };
        }
        return sample;
    }

    private static void Matrix()
    {
        Console.WriteLine("PROFILE,StepUs,JitterUs,DurationMs,Noise,BoundPx,Input,Trials,Live,CaptureOnly,Missing,Negative,Zero,Positive,MinC,MaxC,MaxAbsE");
        foreach(var rate in Rates)
        foreach(int duration in new[]{60,80,120})
        foreach(string noise in new[]{"Clean","Corners","AllPoints","Middle"})
        foreach(double bound in noise=="Clean"?new[]{0d}:new[]{.1,.2,.4})
        foreach(int path in new[]{-1,0,1})
        {
            var trials=new List<LidChange>();
            int repeats=noise=="Clean" && rate.JitterUs==0 ? 1 : 8;
            for(int i=0;i<Phases;i++)
            for(int seed=0;seed<repeats;seed++)
                trials.Add(RunOne(Samples(rate,i,seed,noise,bound,duration,path)));
            var live=trials.Where(x=>x.Live!=null).Select(x=>x.Live!.Value).ToArray();
            var c=live.Select(v=>v.C).ToArray();
            int neg=c.Count(v=>v< -1e-8), pos=c.Count(v=>v>1e-8);
            if(noise=="Clean") Require(live.All(v=>Near(v.E,0)) && (path!=0 || neg+pos==0),"matched null");
            string range=live.Length==0?",,":$"{c.Min():F6},{c.Max():F6},{live.Max(v=>Math.Abs(v.E)):F6}";
            Console.WriteLine($"PROFILE,{rate.StepUs},{rate.JitterUs},{duration},{noise},{bound},{path},"+
                $"{trials.Count},{live.Length},{trials.Count(x=>x.Captured!=null && x.Live==null)},"+
                $"{trials.Count(x=>x.Captured==null)},{neg},{c.Length-neg-pos},{pos},{range}");
            profiles++;
        }
        Console.WriteLine($"PROFILES {profiles}");

        // Translate a wave into independent additive measurement errors.
        // Keep the pixel sums unchanged, including unequal left/right widths.
        var active=Samples(new(20_000),0,0,"Clean",0,80,1);
        var neutral=Samples(new(20_000),0,0,"Clean",0,80,0);
        double peak=0;
        for(int i=0;i<neutral.Length;i++)
        {
            var f=neutral[i];
            double w=Wave((f.Us-OriginUs)/1000d,80);
            Gaps Offset(Gaps g,double shift)
            {
                peak=Math.Max(peak,2*Math.Abs(shift));
                return g with { A=g.A+shift,B=g.B-2*shift,C=g.C+shift };
            }
            // 4 pp per eye, edge nominal apertures 8.64/8.10, middle 15.12/16.2.
            neutral[i]=f with { Left=Offset(f.Left,4*w/(200/15.12+100/8.64)),
                Right=Offset(f.Right,-4*w/(200/16.2+100/8.10)) };
            var b=neutral[i];
            for(int j=0;j<3;j++)
                Require(Near(b.Left[j],active[i].Left[j]) && Near(b.Right[j],active[i].Right[j]),"alias");
        }
        var real=RunOne(active).Live!.Value;
        var mimic=RunOne(neutral).Live!.Value;
        Require(Math.Abs(real.C)>1 && Near(real.C,mimic.C) && Near(real.E,mimic.E),"error mimics C");
        Console.WriteLine($"PASS indistinguishable C={real.C:F6} mimic={mimic.C:F6} E={real.E:F6} maxGapErrorPx={peak:F6}");
    }

    // Labels are consulted only after all measurements are finalized.
    private readonly record struct Segment(long Start,long? End,LidSlope? Value);
    private static string Match(long cue,bool completed,Segment[] events,long nextCue=long.MaxValue)
    {
        if(!completed) return "Unknown";
        if(events.Any(e=>e.Start<cue && (e.End==null || e.End>=cue))) return "Crossing";
        var pool=events.Where(e=>e.Start-cue is >=200_000 and <=2_000_000).ToArray();
        if(pool.Length==0) return "NoOnset";
        if(pool.Length!=1 || pool[0].End==null || pool[0].End>=nextCue) return "Ambiguous";
        return pool[0].Value==null?"NoReading":"Unique";
    }

    private static void Pairing()
    {
        var frames=Line(0,0,25_000,50_000,80_000);
        var v=RunOne(frames).Live;
        var a=new Segment(OriginUs,OriginUs+100_000,v);
        var b=new Segment(2_000_000,2_500_000,v);
        Require(Match(0,true,[a])=="Unique" && Match(0,false,[a])=="Unknown" &&
            Match(0,true,[a,b])=="Ambiguous" && Match(0,true,[a with { End=null }])=="Ambiguous" &&
            Match(0,true,[a],340_000)=="Ambiguous" &&
            Match(250_001,true,[a])=="Crossing" && Match(50_001,true,[a])=="NoOnset" &&
            Match(50_000,true,[a])=="Unique" && Match(0,true,[a with { Value=null }])=="NoReading","pairing");
        static double? Separation(double[] x,double[] y)=>x.Length<2 || y.Length<2 ? null :
            Math.Max(0,Math.Max(x.Min()-y.Max(),y.Min()-x.Max()));
        Require(Separation([1,2],[])==null && Separation([1,2],[3])==null &&
            Separation([1,2],[2,3])==0 && Separation([4,5],[1,2])==2,"control availability");
        Require(RunOne(frames).Live==v,"no prompt dependency");
        Console.WriteLine("PASS retrospective ambiguity, skipped cue, boundary, crossing, missing onset and controls");
    }

    internal static int Run()
    {
        Arithmetic();
        Pairing();
        Timing();
        Matrix();
        int total=0;
        foreach(var (_,_,input) in EarlyCoverage.DiagnosticInputs().Concat(EarlyDiagnosticChecks.DirectedControls()))
        {
            RunOne(input);
            total++;
        }
        Require(total==18704,"prior coverage");
        Console.WriteLine($"PASS priorInputs={total} frames={framesChecked} originalVotes={votes}");
        Console.WriteLine("PASS lid profile");
        return 0;
    }
}
