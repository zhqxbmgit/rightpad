namespace Rightpad.Receiver.Tests.MStudy;

internal readonly record struct Point2(double X, double Y)
{
    public static Point2 operator +(Point2 a, Point2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2 operator -(Point2 a, Point2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Point2 operator *(Point2 a, double k) => new(a.X * k, a.Y * k);
    public double Dot(Point2 b) => X * b.X + Y * b.Y;
}

internal enum Shape { Delay, Triangle, Directional, Linear, Quadratic, CubicSpline }

// History is the already played M8 position on a 1 ms grid, never raw packet indices.
// Every kernel has a separate control delayed by the same number of grid intervals.
internal sealed class Kernel
{
    public string Id { get; }
    public Shape Shape { get; }
    public int SpanMs { get; }
    public int LagMs => SpanMs / 2;
    public int? TangentSpanMs => Shape == Shape.Directional ? 12 : null;
    public double[] Weights { get; }
    public double[]? TangentWeights { get; }

    public static readonly Kernel[] Candidates =
    [
        new("M1", Shape.Triangle, 12), new("M2", Shape.Triangle, 24), new("M3", Shape.Triangle, 36),
        new("M4-24", Shape.Directional, 24), new("M4-32", Shape.Directional, 32),
        new("M5-L24", Shape.Linear, 24), new("M5-L32", Shape.Linear, 32),
        new("M5-Q24", Shape.Quadratic, 24), new("M5-Q32", Shape.Quadratic, 32),
        new("M6-32", Shape.CubicSpline, 32), new("M6-40", Shape.CubicSpline, 40)
    ];

    public static Kernel Delay(int ms) => new($"D{ms}", Shape.Delay, 2 * ms);

    private Kernel(string id, Shape shape, int span)
    {
        Id = id;
        Shape = shape;
        SpanMs = span;
        int r = LagMs;
        var offsets = Enumerable.Range(-r, span + 1).ToArray();
        // Intercept of the unweighted local least squares fit on a symmetric grid.
        // Odd moments vanish. The line fit reduces to a mean.
        double s2 = offsets.Sum(x => (double)x * x);
        double s4 = offsets.Sum(x => (double)x * x * x * x);
        Weights = Normalize(offsets.Select(x => shape switch
        {
            Shape.Delay => x == 0 ? 1d : 0d,
            Shape.Linear => 1d,
            Shape.Quadratic => s4 - s2 * x * x,
            Shape.CubicSpline => Cubic(2.0 * Math.Abs(x) / r),
            _ => r - Math.Abs(x)
        }).ToArray());
        if (shape == Shape.Directional)
            TangentWeights = Normalize(offsets.Select(x => (double)Math.Max(0, 6 - Math.Abs(x))).ToArray());
    }

    private static double[] Normalize(double[] weights)
    {
        double sum = weights.Sum();
        return weights.Select(w => w / sum).ToArray();
    }

    // Centered cubic cardinal B-spline basis, support [-2, 2].
    private static double Cubic(double x) => x < 1 ? 4 - 6*x*x + 3*x*x*x : Math.Pow(2 - x, 3);

    // Move from the wide mean towards the requested along-chord correction.
    // Stop at the furthest crossing with the observed polyline on this ray.
    // Both endpoints of this move are convex combinations of observed positions.
    private static Point2 LimitAlongPath(ReadOnlySpan<Point2> path, Point2 mean, Point2 correction)
    {
        double requested = correction.Dot(correction);
        if (requested == 0) return mean;
        double limit = 0, previousSide = 0, previousAlong = 0;
        foreach (var sample in path)
        {
            var d = sample - mean;
            double along = correction.Dot(d);
            double side = correction.X*d.Y - correction.Y*d.X;
            // Treat collinear values the same after roundoff from rotating a line.
            if (Math.Abs(side) <= 1e-12 * Math.Sqrt(requested * d.Dot(d)))
                limit = Math.Max(limit, along);
            else if (previousSide * side < 0)
            {
                double f = previousSide / (previousSide - side);
                limit = Math.Max(limit, previousAlong + f * (along - previousAlong));
            }
            if (limit >= requested) return mean + correction;
            previousSide = side;
            previousAlong = along;
        }
        return mean + correction * (limit / requested);
    }

    public Point2 Evaluate(ReadOnlySpan<Point2> history)
    {
        if (history.Length != SpanMs + 1) throw new ArgumentException("Unexpected history length");
        Point2 center = history[LagMs];
        if (Shape == Shape.Delay) return center;
        Point2 wide = default, narrow = default;
        double minX = center.X, maxX = center.X, minY = center.Y, maxY = center.Y;
        for (int i = 0; i < history.Length; i++)
        {
            var p = history[i];
            // Subtract the center so constant input always yields the exact endpoint.
            var delta = p - center;
            wide += delta * Weights[i];
            if (TangentWeights != null) narrow += delta * TangentWeights[i];
            minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
            minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
        }
        var result = center + wide;
        if (Shape == Shape.Directional)
        {
            var chord = history[^1] - history[0];
            var norm2 = chord.Dot(chord);
            // No direction persists. A closed chord has no preferred axis.
            return norm2 == 0 ? center + narrow
                : LimitAlongPath(history, result, chord * ((narrow - wide).Dot(chord) / norm2));
        }
        // Negative quadratic fit coefficients can exceed the observed envelope.
        return Shape == Shape.Quadratic
            ? new(Math.Clamp(result.X, minX, maxX), Math.Clamp(result.Y, minY, maxY)) : result;
    }
}
