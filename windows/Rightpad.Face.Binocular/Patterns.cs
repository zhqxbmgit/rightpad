namespace Rightpad.Face.Binocular;

// Artificial shapes only. No camera, image loader, sample directory or landmark engine.
// Draw in sensor space, then project the *endpoints* into a simulated locator's preview.
internal readonly record struct Lids(double Left, double Right)
{
    internal static Lids Open => new(1, 1);
    internal static Lids Blink => new(0, 0);
    internal Lids Approach(double fraction) =>
        new(1 + fraction * (Left - 1), 1 + fraction * (Right - 1));
}

internal readonly record struct Scene(int Seed, double X, double Y, double Width, double Tilt,
    double LeftLight, double RightLight, double Gaze, double Aperture, bool Mirror)
{
    internal static Scene Make(int seed)
    {
        var random = new Random(seed);
        double Pick(double min, double max) => min + random.NextDouble() * (max - min);
        return new(seed, Pick(1370, 2470), Pick(760, 1400), Pick(104, 164), Pick(-14, 14),
            Pick(.48, 1.02), Pick(.48, 1.02), Pick(-.13, .13), Pick(.86, 1.1), (seed & 1) != 0);
    }
}

internal sealed class Patterns : IDisposable
{
    private readonly byte[] raster = new byte[EyeCrop.Bytes];
    private Location? held;
    private bool closed;
    internal bool Cleared => closed && held == null && raster.AsSpan().IndexOfAnyExcept((byte)0) < 0;

    internal Location Draw(Scene scene, Lids lids, Ticket key)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (held != null) throw new InvalidOperationException("Slot still held");
        double angle = (scene.Tilt + 22) * Math.PI / 180;
        var (sin, cos) = Math.SinCos(angle);
        var (s, c) = Math.SinCos(22 * Math.PI / 180);
        double width = scene.Width;

        Pixel Project(double x, double y)
        {
            double dx = x - 1919.5, dy = y - 1079.5;
            double px = (dx * c + dy * s) / 2;
            return new(959.5 + (scene.Mirror ? -px : px), 539.5 + (dy * c - dx * s) / 2);
        }

        Corners Eye(int side, double openness, double light)
        {
            double midX = scene.X + side * width * 1.12 * cos;
            double midY = scene.Y + side * width * 1.12 * sin;
            int radius = (int)Math.Ceiling(width * .86);
            int x0 = (int)midX - radius, x1 = (int)midX + radius + 1;
            int y0 = (int)midY - radius, y1 = (int)midY + radius + 1;
            if (x0 < 0 || x1 >= EyeCrop.RawWidth || y0 < 0 || y1 >= EyeCrop.RawHeight)
                throw new InvalidOperationException("Pattern outside sensor");
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double dx = x - midX, dy = y - midY;
                double u = (dx * cos + dy * sin) / width, v = (dy * cos - dx * sin) / width;
                double arch = Math.Max(0, 1 - 4 * u * u);
                double lower = arch * .087;
                double upper = lower - arch * openness * .235 * scene.Aperture;
                double tone = 167 - 19 * v + 10 * u;
                double irisX = u - scene.Gaze, r2 = irisX * irisX + v * v;
                if (v > upper && v < lower)
                {
                    tone = r2 < .005 ? 27 : r2 < .018 ? 73 : 225;
                    if (Math.Abs(irisX + .043) < .019 && Math.Abs(v + .037) < .018) tone = 243;
                }
                if (arch > 0 && Math.Abs(v - lower) < .01) tone = 110;
                if (arch > 0 && Math.Abs(v - upper) < .018) tone = 37;
                if (Math.Abs(u) < .52 && Math.Abs(v - upper + .068) < .009) tone = 135;
                if (Math.Abs(u) < .54 && Math.Abs(v + .29 - .25 * u * u + .045 * u * side) < .023)
                    tone = 76;
                // Deterministic texture, unrelated to cue or class.
                int noise = unchecked(x * 11939 ^ y * 3917 ^ scene.Seed);
                tone = light * (tone + ((noise ^ (noise >> 4)) & 15) - 7.5);
                int p = (y * EyeCrop.RawWidth + x) * 4;
                raster[p] = (byte)(tone * .89);
                raster[p + 1] = (byte)(tone * .95);
                raster[p + 2] = (byte)Math.Min(255, tone);
                raster[p + 3] = 255;
            }
            return new(Project(midX - width * cos / 2, midY - width * sin / 2),
                       Project(midX + width * cos / 2, midY + width * sin / 2));
        }

        var location = new Location(key, -22, scene.Mirror, true, true,
            Eye(1, lids.Left, scene.LeftLight), Eye(-1, lids.Right, scene.RightLight));
        held = location;
        return location;
    }

    internal bool Consume(Location observation, long now, Span<float> pair)
    {
        pair.Clear();
        if (closed || held is not { } frame) return false;
        held = null;
        return EyeCrop.TryPair(new(frame.Key, raster, frame.MirroredPreview), observation, now, pair);
    }

    internal float[] Pair(Scene scene, Lids lids)
    {
        float[] image = new float[EyeCrop.Pair];
        if (!Consume(Draw(scene, lids, new(1, 1, 1, 0, 0)), 1, image))
            throw new InvalidOperationException("Invalid synthetic crop");
        return image;
    }

    public void Dispose()
    {
        closed = true;
        held = null;
        Array.Clear(raster);
    }
}
