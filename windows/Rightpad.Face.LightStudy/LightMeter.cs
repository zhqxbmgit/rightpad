namespace Rightpad.Face.LightStudy;

// Pixel centers and width are in the native, unmirrored, tightly packed UHD raster.
// Axis is the unit vector from model-right to model-left, in that same space.
public readonly record struct EyeSite(double X, double Y, double Width, bool ModelLeft);
public readonly record struct Axis(double X, double Y);
public enum Method { LocalDepth, GradientPair, CenterAgreement }
public enum Failure { Missing, InvalidGeometry, Bounds, Clipped, Weak, Structure, Inconsistent, None }
public readonly record struct Boundary(double Top, double Bottom)
{
    public double Height => Bottom - Top;
}

// All positions are signed percentages of this eye's width, positive down.
// A null region has no usable pair of edges. No pixel is retained.
public readonly record struct Measurement(Failure Status, Boundary? Inner = null,
    Boundary? Center = null, Boundary? Outer = null, int Supported = 0,
    double Background = 0, double Roughness = 0)
{
    public int Mask => (Inner.HasValue ? 1 : 0) | (Center.HasValue ? 2 : 0) | (Outer.HasValue ? 4 : 0);
    public double? Height => Status == Failure.None ? Center?.Height : null;
}

public static class LightMeter
{
    private const int Width = 3840, Height = 2160;
    private readonly record struct Strip(Boundary? Pair, double Level, double Noise, Failure Why);

    public static Measurement Measure(ReadOnlySpan<byte> bgra, EyeSite? location, Axis axis, Method method)
    {
        if (location is not {} eye) return new(Failure.Missing);
        if (bgra.Length != Width * Height * 4 || !(eye.Width is >= 80 and <= 384) ||
            !(eye.X is >= 0 and < Width && eye.Y is >= 0 and < Height) ||
            !(Math.Abs(axis.X * axis.X + axis.Y * axis.Y - 1) < .001) ||
            method is not (Method.LocalDepth or Method.GradientPair or Method.CenterAgreement))
            return new(Failure.InvalidGeometry);

        int radius = (int)Math.Round(eye.Width * .26);
        Span<Strip> strips = stackalloc Strip[25];
        Span<double> level = stackalloc double[25], noise = stackalloc double[25];
        int clipped = 0, weak = 0;
        for (int i = 0; i < strips.Length; i++)
        {
            double x = (i - 12) * eye.Width / 40;
            var s = Scan(bgra, eye.X + axis.X * x, eye.Y + axis.Y * x, axis, radius, eye.Width, method);
            if (s.Why == Failure.Bounds) return new(Failure.Bounds);
            strips[i] = s;
            level[i] = s.Level;
            noise[i] = s.Noise;
            if (s.Why == Failure.Clipped) clipped++;
            if (s.Why == Failure.Weak) weak++;
        }

        var first = Region(strips[..8], out int a);
        var center = Region(strips[8..17], out int b);
        var last = Region(strips[17..], out int c);
        if (!eye.ModelLeft) (first, last) = (last, first);
        Failure status = Failure.None;
        // C replaces flank availability with stronger support at the center.
        // Bright flanks need not contain a dark trough at all.
        if (center is not {} mid || (method == Method.CenterAgreement ? b < 7 : first == null && last == null))
            status = clipped >= 13 ? Failure.Clipped : weak >= 13 ? Failure.Weak : Failure.Structure;
        else if (method != Method.CenterAgreement && !Agrees(mid, first) && !Agrees(mid, last))
            status = Failure.Inconsistent;
        return new(status, first, center, last, a + b + c, Median(level), Median(noise));
    }

    private static bool Agrees(Boundary center, Boundary? flank) => flank is {} f &&
        Math.Abs(center.Top - f.Top) <= 8 && Math.Abs(center.Bottom - f.Bottom) <= 8;

    private static Boundary? Region(ReadOnlySpan<Strip> strips, out int supported)
    {
        Span<double> top = stackalloc double[9], bottom = stackalloc double[9];
        int n = 0;
        foreach (var s in strips)
            if (s.Pair is {} pair) { top[n] = pair.Top; bottom[n++] = pair.Bottom; }
        supported = 0;
        if (n < 5) return null;
        double t = Median(top[..n]), b = Median(bottom[..n]);
        foreach (var s in strips)
        {
            if (s.Pair is not {} p || Math.Abs(t - p.Top) > 3 || Math.Abs(b - p.Bottom) > 3) continue;
            top[supported] = p.Top;
            bottom[supported++] = p.Bottom;
        }
        if (supported < 5) return null;
        var value = new Boundary(Median(top[..supported]), Median(bottom[..supported]));
        return value.Height > 0 ? value : null;
    }

    private static double Median(Span<double> values)
    {
        values.Sort();
        return .5 * (values[values.Length / 2] + values[(values.Length - 1) / 2]);
    }

    private static Strip Scan(ReadOnlySpan<byte> raw, double cx, double cy, Axis axis, int r, double w, Method method)
    {
        int n = 2 * r + 1, m = Math.Max(4, r / 6);
        Span<double> gray = stackalloc double[201], residual = stackalloc double[201];
        Span<double> work = stackalloc double[201];
        int clipped = 0;
        for (int j = 0; j < n; j++)
        {
            int x = (int)Math.Round(cx - axis.Y * (j - r)), y = (int)Math.Round(cy + axis.X * (j - r));
            if (x < 1 || x >= Width - 1 || y < 0 || y >= Height) return new(null, 0, 0, Failure.Bounds);
            int p = 4 * (y * Width + x), sum = 0;
            for (int k = p - 4; k <= p + 4; k += 4)
                sum += 29 * raw[k] + 150 * raw[k + 1] + 77 * raw[k + 2];
            gray[j] = sum / 768d;
            if (gray[j] <= 2 || gray[j] >= 253) clipped++;
        }
        gray[..m].CopyTo(work);
        double top = Median(work[..m]);
        gray[(n - m)..n].CopyTo(work);
        double bottom = Median(work[..m]), level = (top + bottom) / 2;
        // MAD of successive samples. Correlation and quantization preclude
        // interpreting this as calibrated sensor noise.
        for (int i = 1; i < n; i++) work[i - 1] = gray[i] - gray[i - 1];
        double drift = Median(work[..(n - 1)]);
        for (int i = 0; i < n - 1; i++) work[i] = Math.Abs(work[i] - drift);
        double roughness = 1.04836 * Median(work[..(n - 1)]);
        if (Math.Min(top, bottom) < 9 || Math.Max(top, bottom) > 246 || clipped * 4 > n)
            return new(null, level, roughness, Failure.Clipped);

        double slope = (bottom - top) / (n - m);
        for (int i = 0; i < n; i++)
            residual[i] = top + slope * (i - (m - 1) * .5) - gray[i];
        double floor = Math.Max(6, 5 * roughness);
        bool weak;
        Boundary? band;
        if (method == Method.LocalDepth) band = Depth(residual[..n], m, work, floor, out weak);
        else
        {
            band = Gradient(residual[..n], m, work, w, floor, out weak);
            if (method == Method.CenterAgreement && band is {} edge)
            {
                // The two tests share the same pixels. Agreement is a veto,
                // never independent probabilistic evidence.
                var depth = Depth(residual[..n], m, work, floor, out weak);
                if (depth is not {} shape || Math.Abs(shape.Top - edge.Top) > .01 * w ||
                    Math.Abs(shape.Bottom - edge.Bottom) > .01 * w) band = null;
            }
        }
        if (band is not {} e) return new(null, level, roughness, weak ? Failure.Weak : Failure.Structure);
        if (e.Height < Math.Max(3, w * .035) || e.Height > .36 * w ||
            Math.Abs((e.Top + e.Bottom) / 2 - r) > .12 * w)
            return new(null, level, roughness, Failure.Structure);
        return new(new(100 * (e.Top - r) / w, 100 * (e.Bottom - r) / w), level, roughness, Failure.None);
    }

    // A: local half-depth intersections. A high percentile limits the effect
    // of isolated dark points. Very low contrast cannot set its own threshold.
    private static Boundary? Depth(Span<double> s, int m, Span<double> work, double floor, out bool weak)
    {
        int end = s.Length - m;
        for (int i = m - 1; i <= end; i++) work[i] = (s[i - 1] + 2 * s[i] + s[i + 1]) / 4;
        work[m..end].CopyTo(s);
        var values = s[..(end - m)];
        values.Sort();
        double depth = values[(int)(.92 * (values.Length - 1))];
        weak = depth < floor;
        if (weak) return null;
        double half = depth * .5, start = -1;
        Boundary? longest = null;
        for (int i = m; i <= end; i++)
        {
            if (work[i - 1] < half && work[i] >= half)
                start = i - (work[i] - half) / (work[i] - work[i - 1]);
            if (start < 0 || work[i] >= half) continue;
            double stop = i - (half - work[i]) / (work[i - 1] - work[i]);
            if (stop - start > (longest?.Height ?? 0)) longest = new(start, stop);
            start = -1;
        }
        return longest;
    }

    // B: maxima of opposite signed, zero-DC box derivatives. Require a
    // supported interior and reject one-sided steps and isolated bright marks.
    private static Boundary? Gradient(ReadOnlySpan<double> s, int m, Span<double> g,
        double width, double floor, out bool weak)
    {
        int scale = Math.Clamp((int)Math.Round(width / 64), 2, 5);
        int lo = Math.Max(m, scale + 1), hi = s.Length - lo;
        int up = lo, down = lo;
        for (int i = lo - 1; i <= hi + 1; i++)
        {
            double d = 0;
            for (int k = 0; k < scale; k++) d += s[i + k] - s[i - 1 - k];
            g[i] = d / scale;
            if (i < lo || i > hi) continue;
            if (g[i] > g[up]) up = i;
            if (g[i] < g[down]) down = i;
        }
        weak = Math.Min(g[up], -g[down]) < floor * .72;
        if (weak || down - up < 3) return null;
        int inside = 0;
        for (int i = up; i < down; i++) if (s[i] > .52 * floor) inside++;
        if (inside * 4 < 3 * (down - up)) return null;
        return new(Peak(g, up), Peak(g, down));
    }

    private static double Peak(ReadOnlySpan<double> g, int i)
    {
        double curve = g[i - 1] - 2 * g[i] + g[i + 1];
        return i - .5 + (Math.Abs(curve) < 1e-6 ? 0 :
            Math.Clamp(.5 * (g[i - 1] - g[i + 1]) / curve, -.5, .5));
    }
}
