using static Rightpad.Face.EyeStudy.Checks;

namespace Rightpad.Face.EyeStudy;

// Errors are on projected distances or individual coordinates in pixels.
// None of these envelopes estimates device or landmark accuracy.
internal enum Disturbance { Clean, Independent, Drift, Opposed, Width, Corners, Landmarks }
internal readonly record struct Sampling(int StepUs, int JitterUs = 0);
internal readonly record struct Condition(int Width, Sampling Sampling, Disturbance Noise,
    double BoundPx, int Amplitude = 4, int DurationMs = 80, bool Repeat = false)
{
    internal bool Coordinates => Noise is Disturbance.Corners or Disturbance.Landmarks;
    internal const string Header = "Set,Width,StepUs,JitterUs,Noise,BoundPx,BoundOn,AmplitudePp,DurationMs";
    internal string Key => $"{(Repeat ? "Repeat" : "Grid")},{Width},{Sampling.StepUs},{Sampling.JitterUs},{Noise},{BoundPx}," +
        $"{(Coordinates ? "xy" : Noise == Disturbance.Width ? "width" : "gap")},{Amplitude},{DurationMs}";
}

internal static class ReliabilityInputs
{
    internal const long OriginUs = 250_000;
    internal const int Phases = 8;
    internal static readonly Sampling[] Rates = [new(10_000), new(16_667), new(20_000), new(33_333), new(16_667, 3000)];

    internal static IEnumerable<Condition> Conditions()
    {
        foreach (var rate in Rates)
        {
            foreach (int width in new[] { 36, 54, 72, 108 })
            {
                yield return new(width, rate, Disturbance.Clean, 0);
                foreach (double bound in new[] { .05, .10, .20, .40 })
                foreach (var noise in new[] { Disturbance.Independent, Disturbance.Drift, Disturbance.Opposed,
                             Disturbance.Corners, Disturbance.Landmarks })
                    yield return new(width, rate, noise, bound);
                yield return new(width, rate, Disturbance.Width, .40);
            }
            foreach (var (amplitude, duration) in new[] { (2,80), (5,80), (4,60), (4,120) })
                yield return new(54, rate, Disturbance.Clean, 0, amplitude, duration);
            // Fresh draws per phase at the two 16.667 ms schedules. Keep
            // identical draws across timing variants, path signs and bounds.
            if (rate.StepUs == 16_667)
                foreach (double bound in new[] { .1, .2, .4 })
                foreach (var noise in new[] { Disturbance.Independent, Disturbance.Landmarks })
                    yield return new(54, rate, noise, bound, Repeat: true);
        }
    }

    internal static int Seeds(Condition c) => c.Repeat ? 64 : c.Sampling.JitterUs > 0 ? 8 : c.Noise switch
    {
        Disturbance.Clean => 1, Disturbance.Opposed => 2, _ => 8
    };

    // Sample ONE continuous trajectory at different phases. Jitter never
    // changes the underlying movement and has its own deterministic RNG.
    private static IEnumerable<long> Times(Sampling rate, int phase, int seed)
    {
        int delta = rate.StepUs;
        int offset = delta * phase / Phases;
        var rng = new Random(3100 + seed);
        for (long t = offset - 6 * delta; t < 0; t += delta)
            yield return t;
        for (long t = offset; t <= 270_000;)
        {
            yield return t;
            t += delta + rng.Next(-rate.JitterUs, rate.JitterUs + 1);
        }
    }

    internal static double Wave(double ms, int duration)
    {
        double t = ms / duration;
        return t switch { <= 0 or >= 1 => 0, < .25 => 4*t, < .75 => 2-4*t, _ => 4*t-4 };
    }

    // Original 3T rest proportions and point order. The same signed change
    // in A/C yields opposite anatomical contrasts across the two eyes.
    internal static Gaps Eye(bool left, double width, double closure, double excursion)
    {
        double side = width * (left ? .16 : .15), middle = width * (left ? .28 : .30);
        double open = 1 - closure / 100;
        return new(width, side * (open - excursion/100), middle * open, side * (open + excursion/100));
    }

    // Synthetic endpoints and upper/lower pairs. Use the same signed normal
    // projection as natural.py. The horizontal mismatch is a constructed
    // sensitivity case, not a measurement of anyone's eyelids.
    internal static Gaps Project(Gaps g, Func<double> draw, bool moveLids,
        double angle = 0, double tx = 0, double ty = 0)
    {
        var (sin, cos) = Math.SinCos(angle);
        (double X, double Y) Move(double x, double y, bool jitter) =>
            (tx + x*cos - y*sin + (jitter ? draw() : 0),
             ty + x*sin + y*cos + (jitter ? draw() : 0));
        var a = Move(0, 0, true);
        var b = Move(g.Width, 0, true);
        double dx = b.X-a.X, dy = b.Y-a.Y;
        double width = Math.Sqrt(dx*dx + dy*dy);
        Require(dx > 0 && width >= 4, "synthetic eye axis");
        double Gap(int j)
        {
            double x = (j+1)*.25*g.Width;
            var upper = Move(x, -g[j]/2, moveLids);
            var lower = Move(x + (j-1)*.03*g.Width, g[j]/2, moveLids);
            return ((lower.Y-upper.Y)*dx - (lower.X-upper.X)*dy)/width;
        }
        return new(width, Gap(0), Gap(1), Gap(2));
    }

    internal static PersonalFrame[] Generate(Condition c, int phase, int seed, int path)
    {
        int drawId = c.Repeat ? 1000 + phase*Seeds(c) + seed : seed;
        var rng = new Random(19000 + drawId);
        double Draw() => (2*rng.NextDouble()-1) * c.BoundPx;
        double[] from = Enumerable.Range(0,6).Select(_ => Draw()).ToArray();
        double[] to = Enumerable.Range(0,6).Select(_ => Draw()).ToArray();

        Gaps Distort(Gaps g, int i, double progress)
        {
            double Ramp(int j) => (1-progress)*from[i+j] + progress*to[i+j];
            double shift = c.BoundPx * (2*progress-1) * (seed % 2 == 0 ? 1 : -1);
            return c.Noise switch
            {
                Disturbance.Clean => g,
                Disturbance.Independent => g with { A = g.A+Draw(), B = g.B+Draw(), C = g.C+Draw() },
                Disturbance.Drift => g with { A = g.A+Ramp(0), B = g.B+Ramp(1), C = g.C+Ramp(2) },
                Disturbance.Opposed => g with { A = g.A+shift, C = g.C-shift },
                Disturbance.Width => g with { Width = g.Width+Draw() },
                Disturbance.Corners or Disturbance.Landmarks => Project(g, Draw, c.Noise == Disturbance.Landmarks),
                _ => throw new InvalidOperationException()
            };
        }

        List<PersonalFrame> samples = [];
        foreach (long t in Times(c.Sampling, phase, drawId))
        {
            double ms = t/1000d;
            double level = ms < 0 ? Math.Max(0, 35 + .875*ms) :
                Math.Min(72, 35 + .4*ms) * Math.Clamp((200-ms)/40, 0, 1);
            double excursion = path * c.Amplitude * Wave(ms, c.DurationMs);
            double progress = Math.Clamp(ms/80, 0, 1);
            var l = Distort(Eye(true, c.Width, level, excursion), 0, progress);
            var r = Distort(Eye(false, c.Width, level, excursion), 3, progress);
            // Auxiliary channels are deliberately uninformative, including
            // when projected gaps are perturbed. No directional label enters Step.
            var scores = new EyeScores(level, level);
            samples.Add(new(samples.Count+1, OriginUs+t, 6000, l, r, scores, scores));
        }
        Require(samples[0].Us > 0 && samples[^1].Us >= OriginUs + 230_000, "include preparation and recovery");
        return samples.ToArray();
    }
}
