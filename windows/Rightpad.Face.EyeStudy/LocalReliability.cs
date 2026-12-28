using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.ReliabilityInputs;
using static Rightpad.Face.EyeStudy.StudyMethod;

namespace Rightpad.Face.EyeStudy;

internal static class LocalReliability
{
    // The diagnostic order statistic is read AFTER the frozen 3T run. Its
    // sign, paired coverage and noise overlap are separate from either vote.
    private readonly record struct Result(int Path, bool Common, double? Order, long? DelayUs,
        Side TemplateVote, Side LinearVote)
    {
        internal Side Expected => Path > 0 ? Side.Left : Path < 0 ? Side.Right : Side.None;
    }

    private const string TrialHeader = "Phase,Seed,Path,Common,Gate,OnsetOffsetUs,CheckedSeq,CheckedOffsetUs," +
        "DeliveryOffsetUs,LastUsableOffsetUs,ElapsedUs,RecoveredOffsetUs,Inner,Outer,Order," +
        "Template,Linear,TemplateLocal,LinearLocal,Standard70,Geometry50,Geometry80,Joint80,FirstConflictOffsetUs";
    private const string GroupHeader = "Active,Null,CommonActive,CommonNull,ScoredActive,ScoredNull," +
        "CorrectSign,WrongSign,Flat,SignedP05,NullAbsP95,Separation,MatchedTriples,OrderedTriples,FullTriples," +
        "ElapsedP50Us,ElapsedP95Us,Over80,TemplateLeft,TemplateRight,TemplateWrong,TemplateFalse," +
        "LinearLeft,LinearRight,LinearWrong,LinearFalse";

    private static Result Evaluate(Condition c, int phase, int seed, int path, PersonalReference reference)
    {
        var frames = Generate(c, phase, seed, path);
        var ticks = PersonalReport.Run(frames, reference);
        var decision = ticks.SingleOrDefault(t => t.Features != null);
        var onset = ticks.FirstOrDefault(t => t.OnsetUs != null)?.OnsetUs;
        var stop = decision ?? ticks.FirstOrDefault(t => t[LinearLocal].Terminal);
        var last = ticks.LastOrDefault(t => t.Us >= stop?.OnsetUs && t.Us <= stop?.Us && t[LinearLocal].Available);
        var recovered = ticks.FirstOrDefault(t => t.Us > onset && t.Recovered);
        long? elapsed = decision?.Us - decision?.OnsetUs;
        var f = decision?.Features;
        double? order = (f?.Inner + f?.Outer)/2;
        if (decision != null)
        {
            Require(elapsed is >= 80_000 and < 130_000 && last == decision && Math.Abs(order!.Value) <= 1,
                "invalid score window");
        }
        Side Vote(StudyMethod method)
        {
            var hit = ticks.SingleOrDefault(t => t[method].Vote != Side.None);
            if (hit == null) return Side.None;
            Require(hit.OnsetUs <= hit.Us && hit.ArrivalUs == hit.Us + 6000, "candidate time");
            if (method is Template or Linear or TemplateLocal or LinearLocal)
                Require(hit == decision, "no example may vote outside the observed window");
            return hit[method].Vote;
        }

        var template = Vote(TemplateLocal);
        var linear = Vote(LinearLocal);
        long? firstConflict = null;
        for (int i = 0; i < ticks.Length; i++)
        {
            if (ticks[i].Common) continue;
            var pair = reference.Geometry.Read(frames[i].SignalsAt(0).Frame, false);
            Require(pair.L.Status == Status.Disagreement || pair.R.Status == Status.Disagreement,
                "unexpected coverage loss outside point consistency guard");
            firstConflict ??= frames[i].Us;
        }
        bool common = firstConflict == null;
        string gate = decision != null ? "Scored" : stop?[LinearLocal].State ?? "NoWindow";
        Console.WriteLine($"TRIAL,{c.Key},{phase},{seed},{path},{common},{gate},{onset-OriginUs}," +
            $"{stop?.Seq},{stop?.Us-OriginUs},{stop?.ArrivalUs-OriginUs},{last?.Us-OriginUs},{elapsed}," +
            $"{recovered?.Us-OriginUs},{f?.Inner:F9},{f?.Outer:F9},{order:F9}," +
            $"{Vote(Template)},{Vote(Linear)},{template},{linear},{Vote(Standard70)},{Vote(Geometry50)},{Vote(Geometry80)},{Vote(Joint80)}," +
            $"{firstConflict-OriginUs}");
        return new(path, common, order, elapsed, template, linear);
    }

    private static double? Quantile(IEnumerable<double> values, double fraction)
    {
        var sorted = values.Order().ToArray();
        return sorted.Length == 0 ? null : sorted[(int)Math.Ceiling(fraction * sorted.Length)-1];
    }

    private static int Group(Condition c, PersonalReference reference)
    {
        List<Result> active = [], idle = [];
        int matched = 0, ordered = 0, full = 0;
        for (int phase = 0; phase < Phases; phase++)
        for (int seed = 0; seed < Seeds(c); seed++)
        {
            // Equal nuisance draws and timestamps across both directions and
            // the no-order control. No sampling parameters go into Step.
            var left = Evaluate(c, phase, seed, 1, reference);
            var right = Evaluate(c, phase, seed, -1, reference);
            var none = Evaluate(c, phase, seed, 0, reference);
            active.Add(left);
            active.Add(right);
            idle.Add(none);
            if (left.Common && right.Common && none.Common) full++;
            if (left.Order is double l && right.Order is double r && none.Order is double n)
            {
                matched++;
                if (l > n + 1e-8 && n > r + 1e-8) ordered++;
            }
        }

        var signed = active.Where(x => x.Order.HasValue).Select(x => x.Path*x.Order!.Value).ToArray();
        var noise = idle.Where(x => x.Order.HasValue).Select(x => Math.Abs(x.Order!.Value)).ToArray();
        var times = active.Where(x => x.DelayUs != null).Select(x => (double)x.DelayUs!.Value).ToArray();
        int correct = signed.Count(x => x > 1e-8), wrong = signed.Count(x => x < -1e-8);
        var low = Quantile(signed, .05);
        var high = Quantile(noise, .95);
        if (c.Noise is Disturbance.Clean or Disturbance.Width)
            Require(noise.All(x => x < 1e-8), "width alone cannot create a shape");
        if (c.Noise == Disturbance.Clean)
            Require(matched == idle.Count && active.All(x => x.Common) && idle.All(x => x.Common),
                $"clean traces must be available {c.Key}");
        if (c is { Noise: Disturbance.Clean, DurationMs: 80, Amplitude: 4, Sampling.JitterUs: 0 })
        {
            long step = c.Sampling.StepUs;
            Require(times.All(t => t == (80_000 + step - 1)/step * step), "native cadence cutoff");
            Require(step == 33_333 ? wrong > 0 : correct == active.Count, "phase-sensitive control");
        }
        if (c is { Width: 54, Noise: Disturbance.Opposed, BoundPx: .4, Sampling: { StepUs: 16_667, JitterUs: 0 } })
            Require(idle.All(x => x.TemplateVote != Side.None && x.LinearVote != Side.None),
                "structured distortion must remain a visible false positive");
        string Outcomes(Func<Result,Side> vote)
        {
            int left = active.Count(x => x.Path == 1 && vote(x) == Side.Left);
            int right = active.Count(x => x.Path == -1 && vote(x) == Side.Right);
            int errors = active.Count(x => vote(x) != Side.None && vote(x) != x.Expected);
            int extra = idle.Count(x => vote(x) != Side.None);
            return $"{left},{right},{errors},{extra}";
        }

        Console.WriteLine($"GROUP,{c.Key},{active.Count},{idle.Count},{active.Count(x=>x.Common)},{idle.Count(x=>x.Common)}," +
            $"{signed.Length},{noise.Length},{correct},{wrong},{signed.Length-correct-wrong}," +
            $"{low:F6},{high:F6},{low-high:F6},{matched},{ordered},{full}," +
            $"{Quantile(times,.5)},{Quantile(times,.95)},{times.Count(t=>t>80_000)}," +
            $"{Outcomes(x=>x.TemplateVote)},{Outcomes(x=>x.LinearVote)}");
        return active.Count + idle.Count;
    }

    internal static int Run()
    {
        var reference = new PersonalReference();
        Console.WriteLine("T10-3U synthetic projections only, frozen 3T scores, no fitting or observation");
        ReliabilityChecks.Run(reference);
        Console.WriteLine($"TRIAL,{Condition.Header},{TrialHeader}");
        Console.WriteLine($"GROUP,{Condition.Header},{GroupHeader}");
        int groups = 0, trials = 0;
        foreach (var c in Conditions())
        {
            trials += Group(c, reference);
            groups++;
        }
        Require(groups == 472 && trials == 92_160, "condition matrix");
        Console.WriteLine($"TRIALS {trials}");
        Console.WriteLine($"GROUPS {groups}");
        Console.WriteLine("PASS reliability");
        return 0;
    }
}
