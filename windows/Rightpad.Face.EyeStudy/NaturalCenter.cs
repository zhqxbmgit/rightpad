namespace Rightpad.Face.EyeStudy;

// Each separate natural change contributes at most one set of signed means.
// No update from an evaluated action. Insufficient calibration is explicit.
internal sealed class NaturalCenter
{
    internal double Gap { get; }
    internal double Squint { get; }
    internal double Blink { get; }

    private NaturalCenter(double gap, double squint, double blink) => (Gap, Squint, Blink) = (gap, squint, blink);

    internal static NaturalCenter? Freeze(IEnumerable<(double Gap, double Squint, double Blink)> changes)
    {
        var data = changes.Take(65).ToArray();
        if (data.Length is < 3 or > 64 || data.Any(d => d.Gap is not (>= -100 and <= 100) ||
                                            d.Blink is not (>= -100 and <= 100) ||
                                            d.Squint is not (>= -100 and <= 100))) return null;
        static double Median(double[] xs)
        {
            Array.Sort(xs);
            return (xs[(xs.Length - 1) / 2] + xs[xs.Length / 2]) / 2;
        }
        return new(Median(data.Select(d => d.Gap).ToArray()), Median(data.Select(d => d.Squint).ToArray()),
            Median(data.Select(d => d.Blink).ToArray()));
    }

    internal NaturalCenter Mirror() => new(-Gap, -Squint, -Blink);

    internal bool HasLead(double geometry, int direction) =>
        direction * geometry >= 6 && direction * (geometry - Gap) >= 12;

    // One supporting signal suffices only if the other does not strongly disagree.
    // The supporting channel still needs the same sign on the latest sample.
    internal bool Corroborates(CheckSource source, int direction, double squint, double blink,
        double? currentSquint = null, double? currentBlink = null)
    {
        double q = direction * (squint - Squint), b = direction * (blink - Blink);
        double? nowQ = direction * (currentSquint - Squint), nowB = direction * (currentBlink - Blink);
        bool qOk = q >= 8 && (nowQ is null or > 0);
        bool bOk = b >= 5 && (nowB is null or > 0);
        return source switch
        {
            CheckSource.RelativeGeometry => true,
            CheckSource.RelativeSquint => qOk,
            CheckSource.RelativeJoint => (bOk || qOk) && b > -5 && q > -8 &&
                (nowB is null or > -5) && (nowQ is null or > -8),
            _ => throw new ArgumentException("Not relative")
        };
    }
}
