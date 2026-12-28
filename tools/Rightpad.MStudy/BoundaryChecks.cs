namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseSix
{
    // Integral of the response to a unit ramp. Subtract a delayed ramp to
    // represent a stop. Computed independently of the receiver segment history.
    private static double Ramp(double t, int tau, int window)
    {
        if (t <= 0) return 0;
        double r = Math.Min(window,t)/tau, w = window/(double)tau;
        return (t*(1-(1+r)*Math.Exp(-r)) - tau*(2-(2+2*r+r*r)*Math.Exp(-r)))
            / (1-(1+w)*Math.Exp(-w));
    }

    // Independent scalar step response in millisecond units (no velocity caps).
    // Successive differences give the impulse used by the discrete branch.
    private static double[] DiscreteWeights(Candidate spec)
    {
        double[] result = new double[spec.WindowMs+1];
        double p=0, v=0, tau=spec.TauMs;
        for (int i=0; i<result.Length; i++)
        {
            v += (1-p)/(tau*tau) - 2*v/tau;
            p += v;
            result[i]=v;
        }
        return result.Select(d=>d/p).ToArray();
    }

    private static object CheckRamp(Candidate spec)
    {
        const int duration = 160;
        List<Input> path=[Down()];
        for (int t=4;t<duration;t+=4) path.Add(Move(t,t*.25f,-t*.125f));
        path.Add(Up(duration,duration*.25f,-duration*.125f));
        var weights = spec.Discrete ? DiscreteWeights(spec) : null;
        double Expected(double t) => weights == null
            ? Ramp(t,spec.TauMs,spec.WindowMs)-Ramp(t-duration,spec.TauMs,spec.WindowMs)
            : weights.Select((w,i)=>w*Math.Clamp(t-i,0,duration)).Sum();
        double worst = 0;
        List<(long At,Point2 P)> samples=[];
        var trace = spec.Play(path,15,observe:(at,_,p) =>
        {
            var expected = new Point2(3.75,-1.875) * Expected(at/1000d-8);
            worst = Math.Max(worst,Math.Max(Math.Abs(p.X-expected.X),Math.Abs(p.Y-expected.Y)));
            samples.Add((at,p));
        });
        long bound = (duration+8+spec.WindowMs)*1000L;
        Check(worst<1e-8 && samples.Count==bound/1000+1, spec.Id+" ramp error "+worst);
        Check(trace.CompletedUs.Single()==bound && trace.Events.All(e=>e.X>=0 && e.Y<=0),
            spec.Id+" ramp monotone and bounded");
        long x=0,y=0;
        int next=0;
        foreach (var (t,p) in samples)
        {
            if (next<trace.Events.Length && trace.Events[next].AtUs==t)
            {
                x+=trace.Events[next].X;
                y+=trace.Events[next++].Y;
            }
            Check(Math.Abs(p.X-x)<1 && Math.Abs(p.Y-y)<1, spec.Id+" Q0-C at "+t);
        }
        Check(next==trace.Events.Length && x==600 && y==-300, spec.Id+" ramp endpoint");
        return new { worst, bound, input=Digest(path), output=Digest(trace), weights };
    }

    private static object Verify(Candidate spec)
    {
        var ramp = CheckRamp(spec);
        List<object> cases=[];
        Trace Run(string name, Input[] points, double gain=15, HashSet<long>? skipped=null)
        {
            string label=spec.Id+" "+name;
            var trace = spec.Play(points,gain,skipped);
            Check(trace.Events.Zip(trace.Events.Skip(1)).All(pair=>pair.First.AtUs<pair.Second.AtUs) &&
                trace.Events.All(e=>(e.X!=0 || e.Y!=0) && skipped?.Contains(e.AtUs)!=true),
                label+" chronology");
            Check(Digest(trace)==Digest(spec.Play(points,gain,skipped)),label+" nondeterministic");
            cases.Add(new { name,gain,input=Digest(points),skipped=skipped?.Order(),output=Digest(trace),
                trace.CompletedUs,trace.Missed,trace.Late,trace.Duplicates, count=trace.Events.Length,
                lastOutputUs=trace.Events.LastOrDefault().AtUs,
                x=trace.Events.Sum(e=>e.X), y=trace.Events.Sum(e=>e.Y) });
            return trace;
        }
        static (int,int) Total(Trace t) => (t.Events.Sum(e=>e.X),t.Events.Sum(e=>e.Y));
        void End(Trace t, int x, int y, int chains=1) =>
            Check(Total(t)==(x,y) && t.CompletedUs.Length==chains,
                $"{spec.Id} case {cases.Count}: total {Total(t)}, chains {t.CompletedUs.Length}");
        End(Run("still",[Down(),Up(500,0)]),0,0);
        var hold = Run("hold-resume",[Down(),Move(8,2),Move(500,3),Up(508,3)]);
        End(hold,45,0);
        Check(!hold.Events.Any(e=>e.AtUs>(16+spec.WindowMs)*1000 && e.AtUs<500000),
            spec.Id+" motion during static hold");
        End(Run("gain",[Down(),Move(4,1),Up(8,2) with { Gain=10 }]),25,0);
        var micro = Run("orthogonal",[Down(),Move(8,4),Move(150,4,.25f),Up(260,4,1)]);
        End(micro,60,15);
        Check(micro.Events.Any(e=>e.AtUs<260000 && e.Y>0) &&
            micro.Events.All(e=>e.AtUs<150000 || e.X==0),spec.Id+" deliberate trim");
        var turn = Run("fold",[Down(),Move(8,40,-12),Move(110,40,-12),Up(118,10,20)]);
        End(turn,150,300);
        Check(turn.Events.Where(e=>e.AtUs<110000).Sum(e=>e.X)==600 &&
            turn.Events.Any(e=>e.X<0 && e.Y>0),spec.Id+" return leg");
        var roundTrip = Run("no-pause",[Down(),Move(8,3,-2),Up(16,0)]);
        End(roundTrip,0,0);
        Check(roundTrip.Events.Any(e=>e.X>0) && roundTrip.Events.Any(e=>e.X<0),spec.Id+" reversal");

        foreach (int at in new[]{5,12,13,24,40})
            End(Run("join-"+at,[Down(),Up(4,.125f),Down(at,100,100),Up(at+4,100.875f,101)],18),18,18);
        End(Run("separate",[Down(),Up(4,.125f),Down(120,100,100),Up(124,100.875f,101)],18),17,18,2);
        End(Run("triple",[Down(),Up(4,.25f),Down(6,200,40),Up(8,200.5f,40),
            Down(22,-30,-15),Up(26,-29.75f,-14)]),15,15);
        // The earlier UP is mapped to 24 ms. Both DOWNs must join there, without
        // converting the change of raw origin into extra travel.
        Input[] Joined(int at) => [Down(),Move(4,4,2) with {StampUs=8000},
            Up(5,10,6) with {StampUs=16000},Down(at,100,100),Up(22,101,99)];
        var first = Run("mapped-early",Joined(6));
        var second = Run("mapped-later",Joined(16));
        End(first,165,75);
        End(second,165,75);
        var missedJoin = Run("missed-join",Joined(6),15,[23000,24000,25000]);
        End(missedJoin,165,75);
        Check(missedJoin.Missed==3,spec.Id+" missed join");
        var fractional = Run("fractional-net",[Down(),Move(8,-1,2),Up(16,-.375f,.625f)]);
        Check(Math.Abs(Total(fractional).Item1 + 5.625)<1 && Math.Abs(Total(fractional).Item2 - 9.375)<1,
            spec.Id+" fractional two-axis endpoint");
        var lastTick = (16+spec.WindowMs)*1000L;
        var delayedEnd = Run("missed-end",[Down(),Up(8,4,-2)],15,[lastTick,lastTick+1000]);
        End(delayedEnd,60,-30);
        Check(delayedEnd.CompletedUs.Single()==lastTick+2000,spec.Id+" final wake");
        // No terminal release speed should be generated by a high-speed stop.
        List<Input> stress = [Down()];
        for (int t=8; t<=320; t+=8) stress.Add(Move(t, t*1600*.0008f,-t*1600*.0006f));
        stress.Add(Up(640,stress[^1].X,stress[^1].Y));
        var abrupt = Run("brake-held",stress.ToArray());
        var lift = Run("brake-lift",[..stress.Take(stress.Count-2),Up(320,stress[^1].X,stress[^1].Y)]);
        Check(abrupt.Events.SequenceEqual(lift.Events) && lift.Events.All(e=>e.X>=0 && e.Y<=0)
            && Math.Abs(Total(lift).Item1-15d*stress[^1].X)<1 && Math.Abs(Total(lift).Item2-15d*stress[^1].Y)<1
            && lift.CompletedUs.Single()==(328+spec.WindowMs)*1000L,
            spec.Id+" stress brake or unearned glide");
        var duplicate = Run("same-stamp",[Down(),Move(8,2),Move(8,3),Up(12,3)]);
        End(duplicate,45,0);
        Check(duplicate.Duplicates==1,spec.Id+" duplicate stamp");
        End(Run("backward",[Down(),Move(3,1),Move(5,2) with {StampUs=1000},
            Up(8,3) with {StampUs=500000}]),45,0);
        var early = Run("prefix",[Down(),Move(4,3),Up(90,3)]);
        var late = Run("late",[Down(),Move(4,3),Move(32,21) with {ArrivalUs=70000},Up(90,21)]);
        End(late,315,0);
        Check(late.Late>0 && early.Events.Where(e=>e.AtUs<70000)
            .SequenceEqual(late.Events.Where(e=>e.AtUs<70000)),spec.Id+" retroactive input");
        var skipped = Run("missed",[Down(),Move(4,2),Up(8,3)],15,[10000,11000,12000]);
        End(skipped,45,0);
        Check(skipped.Missed==3,spec.Id+" missing tick accounting");
        var irregular = Run("sub-ms",[Down(),new(8426,8426,Contact.Move,1.75f,0),
            new(32100,16700,Contact.Move,2.5f,-1),new(32100,24980,Contact.Move,3,-1),
            new(38040,38040,Contact.Up,3,1)]);
        End(irregular,45,15);
        Check(irregular.Late>0,spec.Id+" missed sub-ms admission");

        End(Run("cancel",[Down(),Move(4,10),Down(6) with {Kind=Contact.Cancel}]),0,0,0);
        End(Run("new-run",[Down(),Move(4,10),Down(7,40) with {Run=2},Up(10,41) with {Run=2}]),15,0);
        End(Run("replacement",[Down(),Move(4,10),Down(7,40),Up(10,41)]),15,0);
        var abort = Run("cancel-tail",[Down(),Up(8,10),Down(24) with {Kind=Contact.Cancel},
            Down(30,200),Up(38,200,1)]);
        Check(abort.Events.Any(e=>e.AtUs<24000) && abort.Events.Where(e=>e.AtUs>=24000).All(e=>e.X==0)
            && abort.Events.Sum(e=>e.Y)==15 && abort.CompletedUs.Length==1,spec.Id+" stale tail");
        var switched = Run("run-during-tail",[Down(),Up(8,10),Down(24,100) with {Run=2},
            Up(32,100,1) with {Run=2}]);
        Check(switched.Events.SequenceEqual(abort.Events.Where(e=>e.AtUs<24000)
            .Concat(abort.Events.Where(e=>e.AtUs>=30000).Select(e=>e with {AtUs=e.AtUs-6000}))),
            spec.Id+" run boundary");
        int attempts=0;
        try
        {
            spec.Play([Down(),Up(8,3)],15,beforeCommit:(_,_)=>
            {
                if (++attempts==3) throw new IOException("injected");
            });
            throw new InvalidDataException("Missing submit failure");
        }
        catch (IOException ex) when (attempts==3 && ex.Message=="injected") { }
        End(Run("after-fault",[Down(),Up(8,0,1)]),0,15);
        Console.WriteLine($"PASS {spec.Id}: ramp, {cases.Count} repeatable boundary traces, submit fault");
        return new { spec,ramp,cases,attempts };
    }
}
