using Rightpad.Face.Natural;

namespace Rightpad.Face.LightStudy;

internal enum Pathway { Band, Motion, A, B, C }
internal readonly record struct Reading(double? Value, int Mask, string Reason, double? Raw,
    int Support = 0, double? Background = null, double? Roughness = null);

internal static class Comparison
{
    public static TailMotion.Site Original(EyeSite? site) =>
        site is {} s ? new(s.X, s.Y, s.Width) : default;

    public static Reading Read(Pathway path, ReadOnlySpan<byte> pixels, EyeSite? location, Axis axis)
    {
        if (location is not {} s) return new(null, 0, "Missing", null);
        if (path == Pathway.Band)
        {
            var value = TailPixels.Measure(pixels, s.X, s.Y, axis.X, axis.Y, s.Width);
            return new(value, 0, value.HasValue ? "None" : "NoBand", value);
        }
        if (path == Pathway.Motion)
        {
            var p = TailMotion.Measure(pixels, Original(s), axis.X, axis.Y, s.ModelLeft, partial: true);
            if (p is not {} profile || (profile.Mask & 2) == 0)
                return new(null, p?.Mask ?? 0, "NoCenter", null);
            // Only for comparison to a continuous central band thickness.
            // Preserve the original center-to-center span as a separate field.
            double span = profile.Center.Bottom - profile.Center.Top;
            return new(span + 100 / s.Width, profile.Mask, "None", span);
        }
        var m = LightMeter.Measure(pixels, s, axis, path switch
        {
            Pathway.A => Method.LocalDepth, Pathway.B => Method.GradientPair, _ => Method.CenterAgreement
        });
        return new(m.Height, m.Mask, Reason(m.Status), m.Height, m.Supported, m.Background, m.Roughness);
    }

    private static string Reason(Failure reason) => reason switch
    {
        Failure.None => "None", Failure.Weak => "Weak", Failure.Clipped => "Clipped",
        Failure.Structure => "Structure", Failure.Inconsistent => "Inconsistent",
        Failure.Bounds => "Bounds", Failure.Missing => "Missing", _ => "InvalidGeometry"
    };
}

// One stream of scalar observations. Invalid frames cannot yield a change
// or serve as the reference for the next one. Units are microseconds.
public sealed class ConsecutiveChange
{
    private long sequence, capture, received;
    private double? previous;
    public double? Step(long number, long atUs, long nowUs, double? height)
    {
        if (number <= 0 || atUs <= 0 || nowUs < atUs ||
            number <= sequence || atUs <= capture || nowUs < received)
        {
            previous = null;
            return null;
        }
        bool adjacent = number == sequence + 1 && atUs - capture <= 50_000;
        (sequence, capture, received) = (number, atUs, nowUs);
        double? current = nowUs - atUs < 100_000 && height is > 0 and <= 40 ? height : null;
        double? delta = adjacent ? previous - current : null;
        previous = current;
        return delta;
    }

    public void Reset() { sequence = capture = received = 0; previous = null; }
}
