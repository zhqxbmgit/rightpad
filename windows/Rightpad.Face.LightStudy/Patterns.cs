namespace Rightpad.Face.LightStudy;

// This fixture paints a continuous surface into native pixels. It has no
// access to the sampled columns, output values, thresholds or region masks.
internal enum Effect
{
    Plain, Slope, Shade, Step, Ramp, Flicker, Black, Clipping, Glint, Noisy,
    Quantized, Soft, Smear, Lash, Faint, Flat, Grain, Stripe, Impostor,
    HalfCover, Cover, Jitter, Offset, SizeError, Border, Outside, Loss, Relocate,
    Glance, Iris, MovingShade, Texture, Rolling, Thin, RampNoise, ClippedShade, NativeFixture, FixedNoiseStep
}
internal enum ActionShape { Still, Blink, Left, Right, Follow, FollowRight, Slow, Fast, Pause }
internal readonly record struct Scene(string Group, string Name, Effect Effect = Effect.Plain,
    ActionShape Move = ActionShape.Still, double Left = 1, double Right = 1,
    int Width = 180, int Tilt = 22, double Noise = 1.3)
{
    public const int Frames = 32;
    public static IEnumerable<Scene> Suite(bool holdout)
    {
        int w = holdout ? 211 : 180;
        int angle = holdout ? 16 : 22;
        double[] levels = holdout ? [ .63, .28, .171, .127 ] : [ .72, .36, .195, .142 ];
        foreach (var shape in new[] { ActionShape.Still, ActionShape.Blink, ActionShape.Follow, ActionShape.FollowRight })
        {
            yield return new("bright", shape.ToString(), Move: shape, Width: w, Tilt: angle);
            foreach (double dim in levels)
            {
                string key = $"{shape}-{dim}";
                yield return new("asymmetric", key + "-L", Move: shape, Left: dim, Width: w, Tilt: angle);
                yield return new("asymmetric", key + "-R", Move: shape, Right: dim, Width: w, Tilt: angle);
            }
            yield return new("bothDim", shape.ToString(), Move: shape, Left: levels[^1], Right: levels[^1], Width: w, Tilt: angle);
        }
        foreach (var move in new[] { ActionShape.Left, ActionShape.Right, ActionShape.Slow, ActionShape.Fast, ActionShape.Pause })
        {
            yield return new("motion", move.ToString(), Move: move, Width: w, Tilt: angle);
            yield return new("motion", move + "-AE", Effect.Ramp, move, Width: w, Tilt: angle);
        }
        foreach (var e in new[] { Effect.Step, Effect.Ramp, Effect.Flicker, Effect.Slope, Effect.Shade, Effect.MovingShade, Effect.FixedNoiseStep })
            yield return new("lightOnly", e.ToString(), e, Width: w, Tilt: angle, Noise: 0);
        foreach (int size in holdout ? new[] { 91, 149, 267, 365 } : new[] { 80, 124, 248, 384 })
            yield return new("scale", $"w{size}", Move: ActionShape.Blink, Width: size, Tilt: 9 + size % 23);
        foreach (var e in new[] { Effect.Offset, Effect.SizeError, Effect.Jitter, Effect.Border, Effect.Outside, Effect.Rolling })
            yield return new("geometry", e.ToString(), e, Width: w, Tilt: angle);
        foreach (var e in new[] { Effect.Loss, Effect.Relocate })
            yield return new("interrupt", e.ToString(), e, ActionShape.Pause, Width: w, Tilt: angle);
        foreach (var e in new[] { Effect.Black, Effect.Clipping, Effect.Glint, Effect.Quantized, Effect.Soft, Effect.Smear, Effect.ClippedShade,
            Effect.Lash, Effect.HalfCover, Effect.Iris, Effect.Glance, Effect.Texture, Effect.Thin })
            yield return new("stress", e.ToString(), e, e is Effect.Glance or Effect.Glint or Effect.Thin ?
                ActionShape.Still : ActionShape.Follow, .42, 1, w, angle);
        foreach (var e in new[] { Effect.Faint, Effect.Noisy, Effect.RampNoise })
            foreach (int sigma in holdout ? new[] { 3, 8, 15 } : new[] { 2, 6, 12 })
                yield return new("lowSNR", $"{e}-{sigma}", e, Left: .18, Right: .18, Width: w, Tilt: angle, Noise: sigma);
        foreach (var e in new[] { Effect.Flat, Effect.Grain, Effect.Stripe, Effect.Cover, Effect.Impostor })
            yield return new("absent", e.ToString(), e, Width: w, Tilt: angle, Noise: e == Effect.Grain ? 19 : 2);
        foreach (var e in new[] { Effect.Iris, Effect.Glance, Effect.Glint, Effect.Lash, Effect.Smear })
            yield return new("dimStress", e.ToString(), e, e == Effect.Glance ? ActionShape.Still : ActionShape.Follow,
                levels[^1], levels[^1], w, angle);
        if (holdout)
            foreach (double gain in new[] { 1, .26, .15 })
                yield return new("external", $"native-{gain}", Effect.NativeFixture, ActionShape.Follow, gain, gain, 228, 24);
    }
}

internal readonly record struct Truth(EyeSite? Site, double Width, double? Target, double Gain);
internal readonly record struct Picture(Truth Left, Truth Right, Axis Axis, long Sequence, long AtUs, long NowUs);

internal sealed class Patterns(bool holdout)
{
    internal readonly byte[] Pixels = new byte[3840 * 2160 * 4];

    internal Picture Draw(Scene scene, int frame)
    {
        double roll = scene.Tilt + (scene.Effect == Effect.Rolling ? 6 * Math.Sin(frame * .3) : 0);
        int offsetY = (int)Math.Round(315 * Math.Tan(roll * Math.PI / 180));
        double angle = Math.Atan2(offsetY, 315);
        var (dy, dx) = Math.SinCos(angle);
        int shift = scene.Effect == Effect.Rolling ? frame : 0;
        int cx = scene.Effect switch { Effect.Outside => 3840 - 315 - 15,
            Effect.Border => 3840 - 315 - (int)(scene.Width * .43), _ => 1920 + shift };
        if (scene.Effect == Effect.Relocate && frame >= 15) cx += 128;
        var left = DrawEye(scene, frame, true, cx + 315, 1080 + offsetY, dx, dy);
        var right = DrawEye(scene, frame, false, cx - 315, 1080 - offsetY, dx, dy);
        // The estimated axis uses the supplied centers, including any location error.
        if (left.Site is {} l && right.Site is {} r)
            (dy, dx) = Math.SinCos(Math.Atan2(l.Y - r.Y, l.X - r.X));

        long seq = frame + 1, at = 1_000_000 + frame * (holdout ? 20_000L : 25_000L);
        if (scene.Effect == Effect.Loss && frame >= 19) { seq += 2; at += 80_000; }
        long age = scene.Effect == Effect.Loss && frame == 25 ? 100_000 : 14_000;
        long now = at + age;
        if (scene.Effect == Effect.Loss && frame > 25)
            now = Math.Max(now, at + 100_000 - (frame - 25) * (holdout ? 19_000 : 24_000));
        return new(left, right, new(dx, dy), seq, at, now);
    }

    private static double Contraction(ActionShape motion, int t, bool left)
    {
        double wave = motion switch
        {
            ActionShape.Still => 0,
            ActionShape.Slow => Math.Max(0, 1 - Math.Abs(t - 16) / 12d),
            ActionShape.Fast => Math.Max(0, 1 - Math.Abs(t - 11) / 2d),
            ActionShape.Blink => Math.Max(0, 1 - Math.Abs(t - 13) / 4d),
            ActionShape.Pause => Math.Clamp(Math.Min(t - 6, 27 - t) / 6d, 0, .65),
            _ => Math.Clamp(Math.Min(t - 6, 25 - t) / 6d, 0, 1)
        };
        return wave * (motion switch
        {
            ActionShape.Left when !left => 0,
            ActionShape.Right when left => 0,
            ActionShape.Follow when !left => .24,
            ActionShape.FollowRight when left => .24,
            ActionShape.Blink => 1,
            _ => .78
        });
    }

    private Truth DrawEye(Scene c, int t, bool left, int x, int y, double dx, double dy)
    {
        var e = c.Effect;
        double w = c.Width;
        double height = (holdout ? .191 : .204) - .166 * Contraction(c.Move, t, left);
        if (e == Effect.Thin) height = .028;
        double gain = (left ? c.Left : c.Right) * (e switch
        {
            Effect.Black => .036,
            Effect.Clipping => 2.35,
            Effect.Step or Effect.FixedNoiseStep => t is >= 8 and < 21 ? .155 : 1,
            Effect.Ramp => .095 + .064 * Math.Abs(t - 16),
            Effect.Flicker => .54 + .41 * Math.Sin(1.9 * t),
            _ => 1
        });
        bool empty = c.Group == "absent";
        if (e == Effect.NativeFixture)
        {
            LegacyPattern.Paint(Pixels, x, y, w, Math.Atan2(dy, dx) * 180 / Math.PI, height,
                (int)Math.Round(140 * gain), .02, glint: !left);
            // Nominal central extent includes the upper line's half-thickness.
            return new(new EyeSite(x, y, w, left), w, 100 * (height + .014), gain);
        }
        double skew = left ? 1 : -1;
        double ox = e switch { Effect.Offset => .06 * w * skew, Effect.Jitter => 3 * Math.Cos(t * 1.7) * skew, _ => 0 };
        double oy = e switch { Effect.Offset => -.082 * w, Effect.Jitter => 4 * Math.Sin(t * 2.1) * skew, _ => 0 };
        double estimate = w * (e == Effect.SizeError ? 1 + .11 * skew * Math.Sin(t * .17) : 1);
        EyeSite? site = new(x + ox, y + oy, estimate, left);
        if ((e == Effect.Loss && (t == 6 && left || t is 11 or 12)) ||
            (e == Effect.Relocate && t is >= 8 and < 15)) site = null;

        double blur = e == Effect.Soft ? 3.8 : holdout ? 1.65 : 1.1;
        double smear = e == Effect.Smear ? .029 : 0;
        double contrast = e == Effect.Faint ? 13 : holdout ? 68 : 79;
        double irisX = .135 * Math.Sin(.34 * t);
        double shadow = -.15 + .3 * t / 31;
        double noise = c.Noise * (e == Effect.RampNoise ? t / 31d : 1);
        // Match the same noise field across all paired lighting conditions.
        int phase = e == Effect.FixedNoiseStep ? 0 : t;
        uint seed = unchecked((holdout ? 0x7f289d41u : 0x534ed29bu) + (uint)phase * 271021u);
        if (!left && c.Group is not ("bright" or "asymmetric" or "bothDim")) seed ^= 0xe8123145u;
        int size = (int)Math.Ceiling(w * .55 + 5);
        for (int j = -size; j <= size; j++)
        for (int i = -size; i <= size; i++)
        {
            double u = (i * dx + j * dy) / w, v = (j * dx - i * dy) / w;
            double arch = holdout ? 1 - 1.65 * u * u - 4.5 * u * u * u * u : 1 - 2.65 * u * u;
            double h = height * Math.Max(0, arch);
            double upper = .025 - .62 * h + .018 * u, lower = upper + h;
            double baseGray = 139 + 11 * u + 7 * v + 3 * u * v;
            if (e == Effect.Slope) baseGray += 126 * v + 65 * u;
            double shading = 1;
            if (e == Effect.Shade && left) shading = .15 + .85 * Math.Clamp(.45 + u * 3, 0, 1);
            if (e == Effect.MovingShade && left) shading = .24 + .76 * Math.Clamp(.5 + (v - shadow) * 32, 0, 1);
            if (e == Effect.ClippedShade && left) baseGray *= .24 + .76 * Math.Clamp(.5 + (v - shadow) * 32, 0, 1);
            double opacity = Opacity(v, upper, lower, w / blur);
            if (smear > 0)
                opacity = (opacity + Opacity(v - smear, upper, lower, w / blur) +
                    Opacity(v + smear, upper, lower, w / blur)) / 3;
            double luminance = baseGray;
            if (!empty)
            {
                double texture = 5 * u + (e is Effect.Texture or Effect.Iris ? 12 * Math.Sin(62 * u + 37 * v) : 0);
                double local = contrast + texture;
                if (e is Effect.Iris or Effect.Glance)
                {
                    double distance = (u - irisX) * (u - irisX) + v * v;
                    local = distance < .018 ? 72 : -46;
                    if (distance < .004) local = 112;
                    if (Math.Abs(v - upper) < .014) local = 110;
                }
                luminance -= opacity * local;
                if (e == Effect.Lash && Math.Abs(v - upper + .041 + .019 * Math.Sin(17 * u)) < .011)
                    luminance -= 103;
                if (e == Effect.HalfCover && u < -.07) luminance = 18;
                if (e == Effect.Glint && Math.Abs(u - irisX) < .065 && Math.Abs(v - .043) < .026)
                    luminance = 605;
            }
            else if (e == Effect.Stripe && Math.Abs(v - .03 * u) < .011) luminance = 41;
            else if (e == Effect.Cover && Math.Abs(v) < .20) luminance = 4;
            else if (e == Effect.Impostor && Math.Abs(v - .015) < .071) luminance = 61;
            if (e is Effect.Grain or Effect.Flat) luminance = 17;

            double jitter = (e == Effect.FixedNoiseStep ? 2.5 : noise) * Noise(ref seed);
            double value = luminance * gain * shading + jitter;
            int q = e == Effect.Quantized ? 8 : 1;
            if ((uint)(x + i) >= 3840 || (uint)(y + j) >= 2160) continue;
            int p = ((y + j) * 3840 + x + i) * 4;
            Pixels[p] = Channel(value - 9 * gain, q);
            Pixels[p + 1] = Channel(value, q);
            Pixels[p + 2] = Channel(value + 6 * gain, q);
            Pixels[p + 3] = 255;
        }
        return new(site, w, empty ? null : 100 * height, gain);
    }

    private static byte Channel(double v, int q) => (byte)Math.Clamp(Math.Round(v / q) * q, 0, 255);
    private static double Opacity(double v, double lo, double hi, double scale)
    {
        double a = Math.Clamp(.5 + .5 * Math.Min(v - lo, hi - v) * scale, 0, 1);
        return a * a * (3 - 2 * a);
    }
    private static double Noise(ref uint seed)
    {
        // Four centered uniforms, variance ~1. Includes clamping at both ends in Channel.
        seed = unchecked(seed * 1664525u + 1013904223u);
        int a = (int)(seed >> 16);
        seed = unchecked(seed * 1664525u + 1013904223u);
        int b = (int)(seed >> 16);
        return ((a & 255) + (a >> 8) + (b & 255) + (b >> 8) - 510) * .0067658;
    }
}
