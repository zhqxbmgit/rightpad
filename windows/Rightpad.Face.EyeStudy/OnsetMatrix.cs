using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.RightMatrix;

namespace Rightpad.Face.EyeStudy;

internal static class OnsetMatrix
{
    private static readonly DirectionStudy Geometry = EarlyChecks.Fit().Baseline;
    private static readonly int[] Waits = [50, 80, 100, 120, 160];
    private static readonly int[] Splits = [95, 110, 125, 140, 155, 170, 185, 200, 230];
    private static readonly CheckSource[] Sources = [CheckSource.Geometry, CheckSource.MediaPipe, CheckSource.RelativeJoint];
    private static readonly NaturalCenter Reference = OrdinaryCenter();

    private static NaturalCenter OrdinaryCenter()
    {
        // Five separate 3J-style reference traces. Seeds do not occur in the test set.
        // 3J squint scores are constant, so only relative blink can corroborate here.
        var shape = new Shape("reference", 83, 93, 0, Fault: Fault.None);
        var reference = Enumerable.Range(101, 5).Select(seed =>
        {
            var early = Generate(shape, 17, 0, seed).Where(s => s.Frame.Ms is >= 85 and <= 145).ToArray();
            return (early.Average(s =>
            {
                Pair p = Geometry.Read(s.Frame, true);
                return p.L.Closure - p.R.Closure;
            }), early.Average(s => s.Squint), early.Average(s => s.Blink));
        });
        return NaturalCenter.Freeze(reference) ?? throw new InvalidDataException("3J calibration");
    }

    private readonly record struct RunResult(Side Lead, long AtLead, Side Seen, long AtVote, long First35, long First60);
    private static Side Flip(Side side) => side switch { Side.Right => Side.Left, Side.Left => Side.Right, _ => Side.None };

    private static RunResult Measure(Signals[] stream, CheckSource source, int wait, bool mirror = false,
        NaturalCenter? center = null)
    {
        // Two open samples before the old 3J trace. The previous study required only one.
        if (OnsetStudy.RelativeChecks.Contains(source)) center ??= Reference;
        var trial = new OnsetStudy(source, wait, mirror ? center?.Mirror() : center);
        Pair open = Geometry.Read(Fixtures.At(0, 0, 0), true);
        trial.Step(new(1, 70_000, 0, open, new(15, 15), Squint: new(36, 23)));
        trial.Step(new(2, 90_000, 0, open, new(15, 15), Squint: new(36, 23)));
        long seq = 2, atLead = -1, atVote = -1, first35 = -1, first60 = -1;
        Side lead = Side.None, seen = Side.None;
        foreach (var s in stream)
        {
            long ms = s.Frame.Ms;
            Pair p = Geometry.Read(s.Frame, true);
            if (p.Valid && first35 < 0 && p.Peak >= 35) first35 = ms;
            if (p.Valid && first60 < 0 && p.Peak >= 60) first60 = ms;
            EyeScores blink = new(s.BlinkL, s.BlinkR);
            if (mirror) { p = new(p.R, p.L); blink = new(blink.R, blink.L); }
            var squint = mirror ? new EyeScores(s.SquintR, s.SquintL) : new EyeScores(s.SquintL, s.SquintR);
            var d = trial.Step(new(++seq, (100 + ms) * 1000, 0, p, blink, Squint: squint));
            if (d.Lead != Side.None)
            {
                Require(atLead < 0 && p.Valid && first35 >= 0, "one lead");
                lead = d.Lead;
                atLead = ms;
            }
            if (d.Candidate == Side.None) continue;
            Require(p.Valid && atVote < 0 && lead == d.Candidate && ms - first35 >= wait, "one vote after onset");
            seen = d.Candidate;
            atVote = ms;
        }
        return new(lead, atLead, seen, atVote, first35, first60);
    }

    private static string Times(List<long> ms)
    {
        if (ms.Count == 0) return "-";
        ms.Sort();
        return $"{ms[(ms.Count - 1) / 2]}/{ms[(int)Math.Ceiling(.95 * ms.Count) - 1]}";
    }

    private static void Ordinary(CheckSource source, int wait)
    {
        int leads = 0, hit = 0, wrong = 0, missed = 0, left = 0, quiet = 0, extra = 0;
        List<long> from35 = [], from60 = [], lead35 = [];
        foreach (var (shape, label) in ComparisonCases)
        {
            int votes = 0, indications = 0;
            foreach (var (step, offset, seed) in Samples())
            {
                var input = Generate(shape, step, offset, seed);
                var o = Measure(input, source, wait);
                var reversed = Measure(input, source, wait, true);
                Require(reversed == (o with { Lead = Flip(o.Lead), Seen = Flip(o.Seen) }), "mirror direction and time");
                if (o.Lead != Side.None) indications++;
                if (o.Seen != Side.None) votes++;
                if (label == Side.None) { if (o.Seen == Side.None) quiet++; else extra++; continue; }
                if (o.Seen != Side.None && o.Seen != label) wrong++;
                if (label == Side.Left) { if (o.Seen == label) left++; continue; }
                if (o.Lead == Side.Right) { leads++; lead35.Add(o.AtLead - o.First35); }
                if (o.Seen == Side.None) { missed++; continue; }
                if (o.Seen != Side.Right) continue;
                hit++;
                from35.Add(o.AtVote - o.First35);
                if (o.First60 >= 0) from60.Add(o.AtVote - o.First60);
            }
            if (wait is 50 or 80 or 100)
                Console.WriteLine($"P_CASE source={source} wait={wait} {shape.Name} label={label} n=180 lead={indications} votes={votes}");
        }
        Require(wrong == 0 && hit + missed == 1080 && left == 180 && quiet + extra == 1080, "ordinary denominator");
        if (source == CheckSource.RelativeJoint)
            Require(leads == 1080 && hit >= 360 && extra == 0, "3J paired skew regression");
        Console.WriteLine($"P_TOTAL source={source} wait={wait} leadR={leads}/1080 hitR={hit}/1080 missedR={missed} hitL={left}/180 wrong={wrong} false={extra}/1080 lead35ms={Times(lead35)} vote35ms={Times(from35)} vote60ms={Times(from60)} n60={from60.Count}");
    }

    private static void Delayed(CheckSource source, int wait, Fault fault)
    {
        // Two equally observable beginnings. Vary only the companion eye after the split.
        int shared = 0, total = 0, positives = 0;
        int[] votes = new int[Splits.Length];
        foreach (var (step, offset, seed) in Samples())
        {
            Shape shape = Typical with { Fault = fault };
            var trace = Generate(shape, step, offset, seed);
            var a = Measure(trace, source, wait);
            if (a.Seen == Side.Right) positives++;
            for (int i = 0; i < Splits.Length; i++)
            {
                int split = Splits[i];
                var other = Generate(shape with { CatchUp = split }, step, offset, seed);
                Require(trace.TakeWhile(x => x.Frame.Ms <= split).SequenceEqual(other.TakeWhile(x => x.Frame.Ms <= split)),
                    "generated prefix differs");
                var b = Measure(other, source, wait);
                if (a.AtLead >= 0 && a.AtLead <= split || b.AtLead >= 0 && b.AtLead <= split)
                    Require(a.Lead == b.Lead && a.AtLead == b.AtLead, "lead reads future");
                if (a.AtVote >= 0 && a.AtVote <= split || b.AtVote >= 0 && b.AtVote <= split)
                {
                    Require(a.Seen == b.Seen && a.AtVote == b.AtVote, "vote reads future");
                    shared++;
                }
                if (b.Seen != Side.None) { total++; votes[i]++; }
            }
        }
        Require(total >= shared && total == votes.Sum(), "delayed counts");
        if (fault == Fault.None && wait == 80) Require(shared > 0, "keep ambiguous inputs visible");
        Console.WriteLine($"P_DELAY source={source} wait={wait} fault={fault} pairedHits={positives}/180 false={total}/1620 beforeOrAtSplit={shared} after={total - shared} bySplit={string.Join('/', votes)}");
    }

    private static void Follow(CheckSource source, int wait)
    {
        foreach (var fault in new[] { Fault.None, Fault.Negative })
        {
            int[] ramps = [0, 45, 90, 180, 360];
            int[] hits = new int[ramps.Length];
            for (int i = 0; i < ramps.Length; i++)
            foreach (var (step, offset, seed) in Samples())
            {
                var stream = Generate(Typical with { Fault = fault, FollowMs = ramps[i] }, step, offset, seed);
                var o = Measure(stream, source, wait);
                if (o.Seen == Side.Right) hits[i]++;
                if (fault == Fault.Negative) Require(o.AtVote < Typical.Loss, "late missing vote");
            }
            Console.WriteLine($"P_FOLLOW source={source} wait={wait} fault={fault} n=180 ramp0/45/90/180/360={string.Join('/', hits)}");
        }
    }

    private static void Relative()
    {
        // Known calibration-only 3F fixture: every six samples contain two high
        // closing observations at offsets 2 and 3. No test labels are involved.
        var reference = EarlyChecks.Calibration().Chunk(6).Select(cycle =>
        {
            var high = cycle[2..4];
            double Gap(Signals s)
            {
                Pair p = Geometry.Read(s.Frame, true);
                return p.L.Closure - p.R.Closure;
            }
            return (high.Average(Gap), high.Average(s => s.Squint), high.Average(s => s.Blink));
        });
        var center = NaturalCenter.Freeze(reference) ?? throw new InvalidDataException("3F calibration");
        Console.WriteLine($"P_3F_CENTER gap={center.Gap:F2} squint={center.Squint:F2} blink={center.Blink:F2}");
        foreach (int wait in Waits)
        foreach (var source in new[] { CheckSource.Geometry, CheckSource.MediaPipe, CheckSource.RelativeGeometry,
                                      CheckSource.RelativeSquint, CheckSource.RelativeJoint })
        {
            int left = 0, right = 0, wrong = 0, extra = 0, n = 0;
            var c = OnsetStudy.RelativeChecks.Contains(source) ? center : null;
            foreach (var (stream, label) in EarlyMatrix.ComparisonTraces())
            {
                n++;
                var result = Measure(stream, source, wait, center: c);
                var mirror = Measure(stream, source, wait, true, c);
                Require(mirror == (result with { Lead = Flip(result.Lead), Seen = Flip(result.Seen) }), "3F mirror");
                if (result.Seen == Side.None) continue;
                if (label == Side.None) extra++;
                else if (label != result.Seen) wrong++;
                else if (label == Side.Left) left++;
                else right++;
            }
            Require(n == 720 && wrong == 0, "3F coverage");
            if (source == CheckSource.RelativeJoint && wait == 80)
                Require(left == 60 && right > 0 && extra == 0, "3F both sides and negative cases");
            Console.WriteLine($"P_3F source={source} wait={wait} left={left}/180 right={right}/180 wrong={wrong} false={extra}/360");
        }
    }

    // Timed separately from deterministic regression output. Measures Step only.
    internal static void MeasureCost()
    {
        var trace = Generate(Typical with { Fault = Fault.None }, 17, 0, 0);
        var frames = trace.Select(s => new OnsetFrame(0, 0, 0, Geometry.Read(s.Frame, true),
            new(s.BlinkL, s.BlinkR), Squint: new(s.SquintL, s.SquintR))).ToArray();
        var trial = new OnsetStudy(CheckSource.RelativeJoint, 80, Reference);
        long seq = 0;
        int Batch()
        {
            int votes = 0;
            for (int i = 0; i < 100; i++)
            foreach (var f in frames)
            {
                seq++;
                if (trial.Step(f with { Seq = seq, Us = seq * 17_000 }).Candidate != Side.None) votes++;
            }
            return votes;
        }
        for (int i = 0; i < 20; i++) Batch();
        var elapsed = new double[100];
        long before = GC.GetAllocatedBytesForCurrentThread();
        int total = 0;
        for (int i = 0; i < elapsed.Length; i++)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            total += Batch();
            elapsed[i] = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds / (frames.Length * 100);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(total == 10_000, "one candidate per timed cycle");
        Array.Sort(elapsed);
        Console.WriteLine($"P_COST syntheticStep frames={frames.Length * total} votes={total} batches=100 batchMeanUs50/95={elapsed[49]:F4}/{elapsed[94]:F4} threadBytes={allocated}");
    }

    internal static void Run()
    {
        Console.WriteLine($"P_SPLITS ms={string.Join('/', Splits)} samplesPerShape={Samples().Count()}");
        Console.WriteLine($"P_3J_CENTER gap={Reference.Gap:F2} squint={Reference.Squint:F2} blink={Reference.Blink:F2}");
        foreach (int wait in Waits)
        {
            foreach (var source in Sources)
            {
                Ordinary(source, wait);
                Delayed(source, wait, Fault.None);
                Delayed(source, wait, Fault.Negative);
            }
            Follow(CheckSource.MediaPipe, wait);
            Follow(CheckSource.RelativeJoint, wait);
        }
        Relative();
        Console.WriteLine("PASS P_MATRIX label separation, original 3J and 3F traces, symmetry, prefix causality, follower and loss");
    }
}
