using System;
using Rightpad.Face.LightStudy;

namespace Rightpad.Face.LightStudyNext;

// Diagnostic central thickness only. No state, temporal interpolation, model or input path.
public readonly record struct Contour(Failure Status, int Columns = 0, Boundary? Edges = null)
{
    public double? Height => Status == Failure.None ? Edges?.Height : null;
}

public enum Guard { None, Absolute, Relative }

public static class ContourMeter
{
    private const int Width = 3840, Height = 2160, Count = 9, Required = 7;

    public static Contour Measure(ReadOnlySpan<byte> bgra, EyeSite? location, Axis axis, Guard guard)
    {
        if (location is not {} eye) return new(Failure.Missing);
        double w = eye.Width;
        if (guard is not (Guard.None or Guard.Absolute or Guard.Relative) ||
            bgra.Length != Width * Height * 4 || !(w is >= 80 and <= 384) ||
            !(eye.X is >= 0 and < Width && eye.Y is >= 0 and < Height) ||
            !(Math.Abs(axis.X * axis.X + axis.Y * axis.Y - 1) < .001))
            return new(Failure.InvalidGeometry);

        int r = (int)Math.Round(.26 * w), n = 2 * r + 1, m = Math.Max(4, r / 6);
        Span<double> matrix = stackalloc double[n * Count];
        Span<double> profile = stackalloc double[n], work = stackalloc double[n];
        int valid = 0;
        bool suspect = false;
        for (int col = -4; col <= 4; col++)
        {
            double x = col * w / 40;
            var strip = matrix.Slice(valid * n, n);
            var status = Normalize(bgra, eye.X + axis.X * x, eye.Y + axis.Y * x, axis, r, m, strip, work, out bool uneven);
            if (status == Failure.Bounds) return new(status);
            if (status != Failure.None) continue;
            valid++;
            if (guard == Guard.None) continue;
            // E vetoes severe background imbalance or a sustained bright patch
            // of the opposite polarity in any usable central strip.
            suspect |= uneven;
            if (guard != Guard.Absolute) continue;
            int bright = 0;
            for (int j = m; j < n-m; j++)
            {
                bright = strip[j] < -1 ? bright+1 : 0;
                if (bright >= 3) suspect = true;
            }
        }
        if (valid < Required) return new(Failure.Clipped);
        if (suspect) return new(Failure.Inconsistent);

        // A common proposal from simultaneous spatial samples. Never join
        // separated dark intervals across a bright row or use the previous frame.
        for (int j = 0; j < n; j++)
        {
            for (int c = 0; c < valid; c++) work[c] = matrix[c*n + j];
            profile[j] = Median(work[..valid]);
        }
        var proposal = Plateau(profile, m, work, out double depth);
        if (depth < 1) return new(Failure.Weak);
        if (proposal is not {} p || p.Height < Math.Max(3, .035*w) || p.Height > .36*w ||
            Math.Abs((p.Top + p.Bottom) / 2 - r) > .12*w) return new(Failure.Structure);
        if (guard == Guard.Relative && !Resolved(profile, matrix, valid, m, p, w))
            return new(Failure.Inconsistent);

        // Confirm both edges on the SAME raw columns. Search locally around
        // the proposed crossings, so a stronger detached line cannot win.
        int votes = 0;
        int scale = Math.Clamp((int)Math.Round(.03*w), 3, 10);
        for (int c = 0; c < valid; c++)
        {
            var strip = matrix.Slice(c*n, n);
            if (Plateau(strip, m, work, out _) is not {} b ||
                Math.Abs(b.Top - p.Top) > .01*w || Math.Abs(b.Bottom - p.Bottom) > .01*w) continue;
            int start = (int)Math.Ceiling(b.Top), end = (int)Math.Ceiling(b.Bottom);
            int k = Math.Min(end - start, scale);
            if (k < 3 || start < k || end + k > n) continue;
            double up = 0, down = 0;
            for (int i = 0; i < k; i++)
            {
                up += strip[start + i] - strip[start - 1 - i];
                down += strip[end - 1 - i] - strip[end + i];
            }
            if (Math.Min(up,down) < .72*k) continue;
            int inside = 0;
            for (int i = start; i < end; i++) if (strip[i] > .52) inside++;
            if (inside * 4 >= 3 * (end - start)) votes++;
        }
        if (votes < Required) return new(Failure.Inconsistent, votes);
        return new(Failure.None, votes, new Boundary(100*(p.Top-r)/w, 100*(p.Bottom-r)/w));
    }

    // F verifies the pooled half-depth crossings against the smoothed peak
    // within the proposed band. A shallow percentile caused by an unresolved
    // narrow core must not move either boundary by more than 1 pp.
    private static bool Resolved(ReadOnlySpan<double> s, ReadOnlySpan<double> matrix,
        int valid, int m, Boundary b, double w)
    {
        int n = s.Length;
        Span<double> smooth = stackalloc double[n];
        for (int i = m-1; i <= n-m; i++) smooth[i] = (s[i-1]+2*s[i]+s[i+1])/4;
        int peak = (int)Math.Ceiling(b.Top);
        for (int i = peak+1; i < b.Bottom; i++)
            if (smooth[i] > smooth[peak]) peak = i;
        double half = smooth[peak]/2;
        int lo = peak, hi = peak;
        while (lo >= m && smooth[lo] >= half) lo--;
        while (hi < n-m && smooth[hi] >= half) hi++;
        if (smooth[lo] >= half || smooth[hi] >= half) return false;
        double top = lo+(half-smooth[lo])/(smooth[lo+1]-smooth[lo]);
        double bottom = hi-(half-smooth[hi])/(smooth[hi-1]-smooth[hi]);
        if (Math.Abs(top-b.Top) > .01*w || Math.Abs(bottom-b.Bottom) > .01*w) return false;
        // Use the larger of the local noise floor and half the pooled peak
        // to identify competing bright regions, not small texture variations.
        double limit = -Math.Max(1,half);
        for (int col = 0; col < valid; col++)
        {
            int bright = 0;
            for (int j = m; j < n-m; j++)
            {
                bright = matrix[col*n+j] < limit ? bright+1 : 0;
                if (bright >= 3) return false;
            }
        }
        return true;
    }

    private static Failure Normalize(ReadOnlySpan<byte> raw, double cx, double cy, Axis axis, int r,
        int m, Span<double> s, Span<double> work, out bool uneven)
    {
        uneven = false;
        int n = s.Length, clipped = 0;
        for (int i = 0; i < n; i++)
        {
            int x = (int)Math.Round(cx - axis.Y*(i-r)), y = (int)Math.Round(cy + axis.X*(i-r));
            if (x < 1 || x >= Width-1 || y < 0 || y >= Height) return Failure.Bounds;
            int center = 4 * (y*Width + x), sum = 0;
            for (int j = center-4; j <= center+4; j += 4)
                sum += 29*raw[j] + 150*raw[j+1] + 77*raw[j+2];
            s[i] = sum / 768d;
            if (s[i] is <= 2 or >= 253) clipped++;
        }
        s[..m].CopyTo(work);
        double top = Median(work[..m]);
        s[^m..].CopyTo(work);
        double bottom = Median(work[..m]);
        if (Math.Min(top,bottom) < 9 || Math.Max(top,bottom) > 246 || clipped*4 > n)
            return Failure.Clipped;
        uneven = Math.Max(top,bottom) > 1.5 * Math.Min(top,bottom);
        for (int i = 1; i < n; i++) work[i-1] = s[i] - s[i-1];
        double drift = Median(work[..(n-1)]);
        for (int i = 0; i < n-1; i++) work[i] = Math.Abs(work[i] - drift);
        double floor = Math.Max(6, 5 * (1.04836 * Median(work[..(n-1)])));
        double slope = (bottom-top)/(n-m);
        for (int i = 0; i < n; i++) s[i] = (top + slope*(i-(m-1)*.5) - s[i])/floor;
        return Failure.None;
    }

    private static double Median(Span<double> span)
    {
        span.Sort();
        return .5 * (span[span.Length/2] + span[(span.Length-1)/2]);
    }

    private static Boundary? Plateau(ReadOnlySpan<double> s, int m, Span<double> work, out double depth)
    {
        int end = s.Length-m;
        Span<double> smooth = stackalloc double[s.Length];
        for (int i = m-1; i <= end; i++) smooth[i] = (s[i-1]+2*s[i]+s[i+1])/4;
        smooth[m..end].CopyTo(work);
        work[..(end-m)].Sort();
        depth = work[(int)(.92*(end-m-1))];
        if (depth < 1) return null;
        double half = depth/2, start = -1, second = 0;
        Boundary? best = null;
        for (int i = m; i <= end; i++)
        {
            if (smooth[i-1] < half && smooth[i] >= half)
                start = i - (smooth[i]-half)/(smooth[i]-smooth[i-1]);
            if (start < 0 || smooth[i] >= half) continue;
            double stop = i - (half-smooth[i])/(smooth[i-1]-smooth[i]);
            if (best == null || stop-start > best.Value.Height)
            {
                second = best?.Height ?? 0;
                best = new(start, stop);
            }
            else second = Math.Max(second, stop-start);
            start = -1;
        }
        return best is {} b && second < .5*b.Height ? b : null;
    }
}
