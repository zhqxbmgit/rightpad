using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.ReliabilityInputs;
using static Rightpad.Face.EyeStudy.StudyMethod;

namespace Rightpad.Face.EyeStudy;

internal static class ReliabilityChecks
{
    private static double Difference(Gaps x, Gaps y) =>
        Math.Max(Math.Abs(x.A-y.A), Math.Max(Math.Abs(x.B-y.B), Math.Abs(x.C-y.C)));

    private static void CheckDraws()
    {
        foreach (var c in Conditions())
        {
            var clean = c with { Noise = Disturbance.Clean, BoundPx = 0 };
            var l = Generate(c, 7, 0, 1);
            var r = Generate(c, 7, 0, -1);
            var baseline = Generate(clean, 7, 0, 1);
            var other = Generate(clean, 7, 0, -1);
            Require(l.SequenceEqual(Generate(c, 7, 0, 1)), "reproducible perturbation");
            for (int i = 0; i < l.Length; i++)
            {
                Require(l[i].Us == r[i].Us && baseline[i].Us == l[i].Us &&
                    (i == 0 || Math.Abs(l[i].Us-l[i-1].Us-c.Sampling.StepUs) <= c.Sampling.JitterUs),
                    "sampling times");
                void Check(Gaps a, Gaps b, Gaps x, Gaps y)
                {
                    if (c.Coordinates)
                    {
                        double bound = c.BoundPx;
                        double maxSin = 2*bound/(c.Width-2*bound);
                        double minCos = Math.Sqrt(1-maxSin*maxSin);
                        double limit = c.Width*(.03*maxSin + .30*(1-minCos)) +
                            (c.Noise == Disturbance.Landmarks ? 2*Math.Sqrt(2)*bound : 0);
                        Require(Difference(a,x) <= limit+1e-10 && Math.Abs(a.Width-c.Width) <= 2*Math.Sqrt(2)*bound &&
                            a.Width == b.Width, "coordinate error bound");
                        for (int k = 0; k < 3; k++)
                            Require(Math.Abs((a[k]-b[k])-(x[k]-y[k])) <= Math.Abs(x[k]-y[k])*(1-minCos)+1e-10,
                                "matched coordinate perturbations");
                        return;
                    }
                    Require(Difference(a,x) <= c.BoundPx+1e-10 && Math.Abs(a.Width-x.Width) <= c.BoundPx+1e-10,
                        "pixel error bound");
                    for (int k = 0; k < 3; k++)
                        Require(Math.Abs((a[k]-x[k])-(b[k]-y[k])) < 1e-10, "matched error");
                }
                Check(l[i].Left, r[i].Left, baseline[i].Left, other[i].Left);
                Check(l[i].Right, r[i].Right, baseline[i].Right, other[i].Right);
            }
        }
    }

    private static void Projection()
    {
        foreach (int width in new[] { 36, 54, 72, 108 })
        foreach (double degrees in new[] { -30d, -5, 0, 5, 30 })
        foreach (bool left in new[] { true, false })
        {
            var original = Eye(left, width, 60, 4);
            var moved = Project(original, () => 0, true, degrees*Math.PI/180, 310, 250);
            Require(Math.Abs(moved.Width-width) < 1e-10 && Difference(original,moved) < 1e-10,
                "joint rigid motion preserves signed projection");
        }
        // A fixed, independently calculable 3-4-5 axis, with upper/lower
        // segments offset horizontally by -0.12, 0 and +0.12 pixels.
        Queue<double> cornerOffsets = new([0, 0, 0, 3]);
        var tilted = Project(new Gaps(4,1,1,1), cornerOffsets.Dequeue, false);
        Require(Difference(tilted, new Gaps(5,.872,.8,.728)) < 1e-10 && tilted.Width == 5, "known axis");
        int draws = 0;
        var perturbed = Project(new Gaps(54,8,14,8), () => ++draws switch { 6 => .1, 8 => -.1, _ => 0 }, true);
        Require(draws == 16 && Difference(perturbed, new Gaps(54,7.8,14,8)) < 1e-10,
            "separate upper and lower errors accumulate");
        Console.WriteLine("PASS 40 rigid transformations, signed eye axis and individual lid displacement");
    }

    // Use exactly the 3T five-point path here, without phase or clock drift.
    // Compare two possible underlying movements with an identical measurement.
    private static int Witness(PersonalReference reference, int width, int sign)
    {
        int count = 0;
        foreach (int observed in new[] { 0, 2, 4 })
        {
            var trial = new PersonalComparison(reference);
            double largestTrue = 0, largestNull = 0;
            for (int i = -2; i <= 4; i++)
            {
                double level = i < 0 ? 0 : 40 + 8*i;
                double wave = sign * Wave(20*i, 80);
                Gaps Measure(bool left)
                {
                    Gaps truth = Eye(left, width, level, 4*wave);
                    Gaps quiet = Eye(left, width, level, 0);
                    Gaps seen = Eye(left, width, level, observed*wave);
                    largestTrue = Math.Max(largestTrue, Difference(seen,truth));
                    largestNull = Math.Max(largestNull, Difference(seen,quiet));
                    if (observed == 2)
                        for (int j = 0; j < 3; j++)
                            Require(Math.Abs(seen[j]-(truth[j]+quiet[j])/2) < 1e-10, "shared midpoint");
                    return seen;
                }
                var l = Measure(true);
                var r = Measure(false);
                var scores = new EyeScores(level,level);
                var t = trial.Step(new(i+3, OriginUs+i*20_000, 6000, l, r, scores, scores));
                var f = t.Features;
                Require(t.Common && (i == 4 || f == null), "witness window");
                if (i == 4)
                {
                    double target = sign*observed/4d;
                    Require(f is {} z && Math.Abs(z.Inner-target) < 1e-8 && Math.Abs(z.Outer-target) < 1e-8,
                        "known time slope and scale invariance");
                    var expected = sign > 0 ? Side.Left : Side.Right;
                    Require(t[Template].Vote == Side.None && t[Linear].Vote == Side.None, "aggregate control");
                    if (observed == 4)
                        Require(t[LinearLocal].Vote == expected && t[TemplateLocal].Vote == expected, "false-order witness");
                    if (observed == 0)
                        Require(t[LinearLocal].Vote == Side.None && t[TemplateLocal].Vote == Side.None, "erased order");
                }
                Console.WriteLine($"TRACE,{width},{sign},{observed},{i*20},{l.A:F6},{l.B:F6},{l.C:F6}," +
                    $"{r.A:F6},{r.B:F6},{r.C:F6},{largestTrue:F6},{largestNull:F6}," +
                    $"{f?.Inner:F6},{f?.Outer:F6},{t[TemplateLocal].Vote},{t[LinearLocal].Vote}");
                count++;
            }
            trial.Stop();
            Require(Math.Abs(largestTrue-width*.16*(4-observed)/100) < 1e-10 &&
                Math.Abs(largestNull-width*.16*observed/100) < 1e-10, "witness error envelope");
        }
        return count;
    }

    internal static void Run(PersonalReference reference)
    {
        Projection();
        CheckDraws();
        Console.WriteLine("TRACE,Width,Path,ObservedPp,OffsetMs,LA,LB,LC,RA,RB,RC,MaxErrorIfActivePx," +
            "MaxErrorIfNullPx,Inner,Outer,TemplateLocal,LinearLocal");
        int traces = 0;
        foreach (int width in new[] { 36, 54, 72, 108 })
        foreach (int sign in new[] { -1, 1 })
            traces += Witness(reference, width, sign);
        Console.WriteLine($"TRACES {traces}");
        Console.WriteLine("PASS paired draws, clock and absolute error envelopes, scale, midpoint, erasure and imitation");
    }
}
