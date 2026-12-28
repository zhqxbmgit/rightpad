using System.Globalization;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.Natural;

namespace Rightpad.Face.BandStudy;

internal static class Program
{
    private readonly record struct Step(int At, int Now, Result Original, Result Matched, bool FixedOriginal);
    private static void Require(bool value, string reason)
    {
        if (!value) throw new InvalidDataException(reason);
    }
    private static void BoundaryChecks()
    {
        static Band Strip(int n, int h) => new(10,120,
            Enumerable.Range(0,25).Select(i => i < n ? h : 0).ToArray());
        var reference = new Reference();
        for (int i=0;i<30;i++) reference.Add(Strip(25,12));
        reference.Freeze();
        Require(reference.Relative(Strip(12,6),10) == null, "12 strips");
        Require(reference.Relative(Strip(13,6),10) == 5, "13 strips");
        Require(reference.Relative(Strip(25,6) with { Height = null },10) == null,"missing original");
        var sparse = new Reference();
        for (int i=0;i<29;i++) sparse.Add(Strip(25,12));
        sparse.Freeze();
        Require(sparse.Relative(Strip(25,6),10) == null,"sparse opening");
    }
    private static List<Step> Run(Test test, byte[] raw, bool holdout)
    {
        var baseline = new Lane(false);
        var candidate = new Lane(true);
        var steps = new List<Step>();
        (Band, Band) Measure(Input frame)
        {
            double x = frame.Left.X-frame.Right.X, y = frame.Left.Y-frame.Right.Y;
            double d = Math.Sqrt(x*x+y*y);
            return (Band.Read(raw,frame.Left,x/d,y/d), Band.Read(raw,frame.Right,x/d,y/d));
        }
        // Exact static calibration isolates changes occurring after the opening.
        var start = test.Paint(0,0);
        var (a,b) = Measure(start);
        for (int ms=-3000; ms<=0; ms+=30)
        {
            var one = baseline.Feed(ms,12,raw,start,a,b);
            var two = candidate.Feed(ms,12,raw,start,a,b);
            Require(one == two && one.Lit == Side.None,"opening mismatch");
        }
        for (int i=1,ms=0;ms<test.Duration;i++)
        {
            ms += holdout ? ((i%3) switch { 0 => 26, 1 => 19, _ => 23 }) : 20;
            int lag = holdout ? 11 + 2*(i%3) : 12;
            var input = test.Paint(i,ms);
            (a,b) = Measure(input);
            var one = baseline.Feed(ms,lag,raw,input,a,b);
            var two = candidate.Feed(ms,lag,raw,input,a,b);
            Require(one.Ready == two.Ready && (!two.Usable || one.Usable), "availability");
            Require(baseline.Read(ms+100) == Side.None && candidate.Read(ms+100) == Side.None, "stale feedback");
            steps.Add(new(ms,ms+lag,one,two,candidate.FixedOriginal));
        }
        return steps;
    }

    private static void Evaluate(Test test, List<Step> data, string method, StreamWriter events)
    {
        Result Get(Step step) => method == "Original" || method == "Fixed" && step.FixedOriginal
            ? step.Original : step.Matched;
        Side last = Side.None;
        var reports = new List<(Side Side,int Start,int Stop)>();
        int begin = 0;
        foreach (var step in data)
        {
            Side lit = Get(step).Lit;
            if (lit == last) continue;
            if (last != Side.None) reports.Add((last,begin,step.Now));
            last = lit;
            begin = step.Now;
        }
        Require(last == Side.None, "fixture cut off an event " + test.Id);
        var first = reports.FirstOrDefault();
        bool positive = test.Expected != Side.None;
        bool hit = positive && first.Side == test.Expected && first.Start >= test.On && first.Start < test.Open;
        bool clean = hit && reports.Count == 1 && first.Stop >= test.Open && first.Stop <= test.Open+50;
        bool Wrong((Side Side,int Start,int Stop) x) => !positive || x.Side != test.Expected;
        var focus = data.Where(s => test.Open == 0 || s.At >= test.On && s.At < test.Open).ToArray();
        int usable = focus.Count(s => Get(s).Usable);
        if (test.Fault != 0)
        {
            var gap = data.First(s => s.At >= test.Fault);
            Require(!Get(gap).Usable && data.Where(s => s.At >= test.Fault && s.At < test.Fault+90)
                .All(s => Get(s).Lit == Side.None), "bridged gap");
        }
        events.WriteLine(string.Join(",",test.Id,test.Group,test.Expected,method,
            test.On,test.Open,focus.Length,usable,reports.Count,first.Side,first.Start,first.Stop,
            hit?1:0,clean?1:0,reports.Any(Wrong)?1:0,reports.Any(t=>t.Start<test.On)?1:0,
            reports.Any(t=>test.Open>0 && t.Start>=test.Open)?1:0,
            hit && first.Stop<test.Open?1:0,hit && first.Stop>test.Open+50?1:0,
            hit?(first.Start-test.On).ToString():"", hit?(first.Stop-test.Open).ToString():""));
    }

    private static void Study(bool holdout)
    {
        string phase = holdout ? "check" : "dev";
        using var events = new StreamWriter(new FileStream(phase+"-events.csv",FileMode.CreateNew));
        using var frames = new StreamWriter(new FileStream(phase+"-frames.csv",FileMode.CreateNew));
        events.WriteLine("id,group,expected,method,on,open,focus,usable,reports,first,start,stop,hit,clean,wrong,early,late,shortHold,longHold,delay,release");
        frames.WriteLine("id,ms,now,ready,originalUsable,originalL,originalR,originalLit,columnsUsable,columnsL,columnsR,columnsLit,fixedOriginal");
        var patterns = new Patterns(holdout);
        var seen = new Dictionary<string,List<Step>>();
        int aliases = 0, prefixes = 0, frameCount = 0;
        foreach (var test in patterns.Generate())
        {
            var data = Run(test,patterns.Raw,holdout);
            if (test.Link.Length != 0)
            {
                var prior = seen[test.Link];
                if (test.Group == "Alias")
                {
                    Require(prior.SequenceEqual(data),"alias mismatch");
                    aliases++;
                }
                else
                {
                    int n = data.TakeWhile(s=>s.At<=test.On+(holdout?225:205)).Count();
                    Require(n>0 && prior.Take(n).SequenceEqual(data.Take(n)) && !prior.SequenceEqual(data),"prefix mismatch");
                    prefixes++;
                }
            }
            seen.Add(test.Id,data);
            Require(data.Where(s=>s.Original.Ready).Select(s=>s.FixedOriginal).Distinct().Count() <= 1,"route changed");
            if (test.Group == "Limited") Require(data.All(s=>s.FixedOriginal),"sparse route");
            if (test.Group == "NarrowDuring") Require(data.All(s=>!s.FixedOriginal) &&
                data.Any(s=>s.Original.Usable && !s.Matched.Usable),"mid-action switch");
            foreach (string lane in new[]{"Original","Columns","Fixed"}) Evaluate(test,data,lane,events);
            foreach (var s in data)
            {
                var x = s.Original;
                var y = s.Matched;
                frames.WriteLine($"{test.Id},{s.At},{s.Now},{x.Ready},{x.Usable},{x.L},{x.R},{x.Lit},{y.Usable},{y.L},{y.R},{y.Lit},{s.FixedOriginal}");
            }
            frameCount += data.Count;
        }
        Require(aliases==4 && prefixes==4 && seen.Count>100,"missing tests");
        Console.WriteLine($"PASS {phase} tests={seen.Count} frames={frameCount} probePairs={frameCount+seen.Count} aliases={aliases} prefixes={prefixes}");
    }

    public static int Main(string[] args)
    {
        if (args is not ["--develop" or "--full"] || Path.GetFileName(Environment.CurrentDirectory) != "synthetic") return 2;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        BoundaryChecks();
        Study(false);
        if (args[0] == "--full") Study(true);
        return 0;
    }
}
