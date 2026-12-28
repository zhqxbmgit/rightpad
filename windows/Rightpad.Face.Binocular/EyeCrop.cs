namespace Rightpad.Face.Binocular;

// The source clock identifies duplicate exposures even if the delivery number changes.
// Local clock units are monotonic microseconds, never wall-clock time.
internal readonly record struct Ticket(long Run, long Capture, long ArrivalUs, long Source, int Slot)
{
    internal const long Deadline = 100_000;
    internal bool Current(long now) => Run > 0 && Capture > 0 && Source >= 0 && Slot is >= 0 and < 3 &&
        ArrivalUs > 0 && now >= ArrivalUs && now - ArrivalUs < Deadline;
}

internal readonly record struct Pixel(double X, double Y);
internal readonly record struct Corners(Pixel A, Pixel B);
internal readonly record struct Location(Ticket Key, int Angle, bool MirroredPreview,
    bool SingleFace, bool BothReliable, Corners Left, Corners Right);

// Borrowed BGRA, upright preview metadata and the held slot belong together.
// No storage of the original raster beyond the synchronous callback.
internal readonly ref struct HeldFrame(Ticket key, ReadOnlySpan<byte> pixels, bool mirroredPreview)
{
    internal Ticket Key { get; } = key;
    internal ReadOnlySpan<byte> Pixels { get; } = pixels;
    internal bool MirroredPreview { get; } = mirroredPreview;
}

internal static class EyeCrop
{
    internal const int Width = 128, Height = 64, Size = Width * Height, Pair = Size * 2;
    internal const int RawWidth = 3840, RawHeight = 2160, Bytes = RawWidth * RawHeight * 4;
    internal const int Angle = -22;
    internal const string Version = "tail4k-bgra-upright1920-ccw22-v1|anatomical-LR|128x64|1.5w|gray601|zclip3";
    private static readonly (double Sin, double Cos) Rotation = Math.SinCos(Angle * Math.PI / 180);
    private readonly record struct Axis(Pixel Center, double X, double Y, double Width);

    internal static bool TryPair(scoped HeldFrame frame, Location sites, long now, Span<float> pair)
    {
        pair.Clear();
        if (frame.Pixels.Length != Bytes || pair.Length != Pair || frame.Key != sites.Key ||
            !frame.Key.Current(now) || !sites.SingleFace || !sites.BothReliable || sites.Angle != Angle ||
            frame.MirroredPreview != sites.MirroredPreview ||
            !TryAxis(sites.Left, sites.MirroredPreview, out Axis l) ||
            !TryAxis(sites.Right, sites.MirroredPreview, out Axis r)) return false;

        // Model-left lies to the right in the unmirrored preview. Left & right
        // corner order is immaterial. Do not silently swap anatomical identities.
        double dx = l.Center.X - r.Center.X, dy = l.Center.Y - r.Center.Y;
        if (dx < 1.2 * Math.Max(l.Width, r.Width) || dx > 5 * Math.Min(l.Width, r.Width) ||
            Math.Abs(dy) > dx * .55 || l.X * r.X + l.Y * r.Y < .90 ||
            Math.Abs(l.X * dy - l.Y * dx) > dx * .35 ||
            Math.Abs(r.X * dy - r.Y * dx) > dx * .35) return false;
        if (Sample(frame.Pixels, l, pair[..Size]) && Sample(frame.Pixels, r, pair[Size..])) return true;
        pair.Clear();
        return false;
    }

    private static bool TryAxis(Corners endpoints, bool mirror, out Axis axis)
    {
        axis = default;
        Pixel a = endpoints.A, b = endpoints.B;
        if (!Inside(a) || !Inside(b)) return false;
        if (mirror) { a = new(1919 - a.X, a.Y); b = new(1919 - b.X, b.Y); }
        if (a.X > b.X) (a, b) = (b, a);
        double dx = b.X - a.X, dy = b.Y - a.Y, width = Math.Sqrt(dx * dx + dy * dy);
        if (width is < 40 or > 192 || Math.Abs(dy) > dx * .7) return false;
        axis = new(new((a.X + b.X) / 2, (a.Y + b.Y) / 2), dx / width, dy / width, width);
        return true;
        static bool Inside(Pixel p) => p.X is >= 0 and <= 1919 && p.Y is >= 0 and <= 1079;
    }

    // Invert preview rotation and downsampling exactly once, using pixel centres.
    private static bool Sample(ReadOnlySpan<byte> raw, Axis axis, Span<float> output)
    {
        var (s, c) = Rotation;
        double u = 2 * (axis.Center.X - 959.5), v = 2 * (axis.Center.Y - 539.5);
        double cx = 1919.5 + c * u + s * v, cy = 1079.5 - s * u + c * v;
        double step = 3 * axis.Width / Width;
        double ax = step * (c * axis.X + s * axis.Y), ay = step * (c * axis.Y - s * axis.X);
        double sum = 0, squares = 0;
        for (int y = 0, i = 0; y < Height; y++)
        {
            double px = cx - 63.5 * ax - (y - 31.5) * ay;
            double py = cy - 63.5 * ay + (y - 31.5) * ax;
            for (int x = 0; x < Width; x++, px += ax, py += ay)
            {
                if (px < 0 || py < 0 || px >= RawWidth - 1 || py >= RawHeight - 1) return false;
                int ix = (int)px, iy = (int)py;
                int p = (iy * RawWidth + ix) * 4, q = p + RawWidth * 4;
                double fx = px - ix, fy = py - iy;
                double gray = (Gray(raw, p) * (1 - fx) + Gray(raw, p + 4) * fx) * (1 - fy) +
                              (Gray(raw, q) * (1 - fx) + Gray(raw, q + 4) * fx) * fy;
                sum += gray;
                squares += gray * gray;
                output[i++] = (float)gray;
            }
        }
        double mean = sum / Size;
        double variance = squares / Size - mean * mean;
        if (variance < 4) return false; // No usable texture. Never a closure measurement.
        double scale = 1 / Math.Sqrt(variance);
        for (int i = 0; i < output.Length; i++)
            output[i] = (float)Math.Clamp((output[i] - mean) * scale, -3, 3);
        return true;
    }

    private static double Gray(ReadOnlySpan<byte> raw, int p) =>
        .114 * raw[p] + .587 * raw[p + 1] + .299 * raw[p + 2];
}
