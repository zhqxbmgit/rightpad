namespace Rightpad.Face.EyeStudy;

// The synthetic constructor lives only in PersonalFixtures.cs. A connected
// observer must supply the references built and frozen in its own session.
internal sealed partial class PersonalReference
{
    internal DirectionStudy Geometry { get; }
    internal EarlyStudy Standard { get; }
    internal NaturalCenter? Center { get; }
    internal bool StandardReady { get; } = true;
    private readonly (Aperture Left, Aperture Right)[] points;

    internal PersonalReference(DirectionStudy geometry, EarlyStudy standard, bool standardReady,
        NaturalCenter? center, (Aperture Left, Aperture Right)[] sites)
    {
        Geometry = geometry;
        Standard = standard;
        StandardReady = standardReady;
        Center = center;
        points = sites;
    }

    internal (double Inner, double Outer) Contrasts(Frame frame)
    {
        // natural.py supplies inner/middle/outer on the left, outer/middle/inner
        // on the right. Only called for two full, internally consistent triplets.
        double Difference(int i)
        {
            Gaps l = frame.Left, r = frame.Right;
            var left = points[i].Left.Read(new(l.Width, l[i], l[i], l[i]), false);
            var right = points[2-i].Right.Read(new(r.Width, r[2-i], r[2-i], r[2-i]), false);
            return left.Closure - right.Closure;
        }
        double middle = Difference(1);
        return (Difference(0) - middle, middle - Difference(2));
    }
}

// Fixed examples, no fitted weights. Positive scores point left. A restricted
// linear score and nearest-template distance each have an explicit reject region.
internal readonly record struct PersonalFeatures(double Gap, double Blink, double Squint,
    double Inner, double Outer)
{
    private static Side Sign(double x) => x > 0 ? Side.Left : Side.Right;

    internal Side Linear(bool local)
    {
        double score = .30 * Gap + .15 * Blink + .15 * Squint;
        if (local) score += .20 * Inner + .20 * Outer;
        return Math.Abs(score) >= .38 ? Sign(score) : Side.None;
    }

    private double Distance(int sign, bool local)
    {
        static double Square(double x) => x * x;
        double sum = Square(Gap - .65 * sign) + Square(Blink - .55 * sign)
            + Square(Squint - .55 * sign);
        if (local) sum += Square(Inner - .65 * sign) + Square(Outer - .65 * sign);
        return sum / (local ? 5 : 3);
    }

    internal Side Template(bool local)
    {
        double left = Distance(1, local), right = Distance(-1, local), best = Math.Min(left, right);
        if (best > .36 || Distance(0, local) - best < .10 || Math.Abs(left - right) < .10)
            return Side.None;
        return Sign(right - left);
    }
}

internal sealed class PersonalWindow
{
    // Continuous least-squares slope on the observed piecewise-linear path.
    // Integrate y and t*y exactly between successive captures, including uneven
    // steps. A signed slope separates reversed paths with identical time means.
    internal struct Integral
    {
        private double previous, area, moment;
        internal void Add(double t, double dt, double y)
        {
            double slab = dt * (previous + y) / 2;
            area += slab;
            moment += (t - dt) * slab + dt * dt * (previous + 2 * y) / 6;
            previous = y;
        }
        internal readonly double Mean(double t) => area / t;
        internal readonly double Slope(double t) => 12 * (moment / t - area / 2) / (t * t);
    }

    private Integral gap, blink, squint, inner, outer;
    private long lastUs;
    private int count, lead;
    private double highLeft, highRight, largest;
    internal long StartUs { get; }

    internal PersonalWindow(long startUs) => StartUs = lastUs = startUs;

    internal (string Gate, PersonalFeatures? Features) Add(long us, Pair p, Signals s, PersonalReference reference)
    {
        long elapsed = us - StartUs;
        if (elapsed > 200_000) return ("Expired", null);
        if (Math.Min(p.L.Closure, p.R.Closure) >= 75) return ("Bilateral", null);
        highLeft = Math.Max(highLeft, p.L.Closure);
        highRight = Math.Max(highRight, p.R.Closure);
        if (highLeft - p.L.Closure > 8 || highRight - p.R.Closure > 8) return ("Reopening", null);

        double diff = p.L.Closure - p.R.Closure;
        int direction = p.MinDifference >= 6 ? 1 : p.MaxDifference <= -6 ? -1 : 0;
        if (lead != 0 && direction == -lead) return ("Reversal", null);
        if (lead != 0 && (direction == 0 || largest - lead * diff > 8)) return ("CatchUp", null);
        lead = direction;
        largest = Math.Max(largest, lead * diff);

        double t = elapsed / 1000d, dt = (us - lastUs) / 1000d;
        lastUs = us;
        var (a, b) = reference.Contrasts(s.Frame);
        gap.Add(t, dt, diff);
        blink.Add(t, dt, s.Blink);
        squint.Add(t, dt, s.Squint);
        inner.Add(t, dt, a);
        outer.Add(t, dt, b);
        count++;
        if (elapsed < 80_000) return ("Pending", null);
        if (count < 3 || p.Peak < 55) return ("Weak", null);

        var center = reference.Center!;
        static double Bound(double x) => Math.Clamp(x, -1, 1);
        // Discount an ordinary bias in its own direction. A symmetric pair
        // cannot become a positive or negative vote by centering alone.
        static double Relative(double mean, double bias) =>
            Bound((mean - Math.Clamp(bias, Math.Min(mean, 0), Math.Max(mean, 0))) / 36);
        return ("Scored", new PersonalFeatures(
            Relative(gap.Mean(t), center.Gap),
            Relative(blink.Mean(t), center.Blink),
            Relative(squint.Mean(t), center.Squint),
            Bound(-inner.Slope(t) * 80 / 12), Bound(-outer.Slope(t) * 80 / 12)));
    }
}
