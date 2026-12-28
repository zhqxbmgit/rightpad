namespace Rightpad.Face.EyeStudy;

// Input boundary: three signed projections in pixels, before natural.py collapses
// any bad triplet to (-1, -1). No image, coordinates or model dependency.
internal readonly record struct Gaps(double Width, double A, double B, double C)
{
    public double this[int index] => index switch
    {
        0 => A, 1 => B, 2 => C, _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public Quality Inspect()
    {
        if (!double.IsFinite(Width) || Width < 4) return new(false, 0, 0, 0);
        int negative = 0, over = 0, missing = 0;
        for (int i = 0; i < 3; ++i)
        {
            double g = this[i];
            if (!double.IsFinite(g)) missing |= 1 << i;
            else if (g < 0) negative |= 1 << i;
            else if (g > Width) over |= 1 << i;
        }
        return new(true, negative, over, missing);
    }

    public double Ratio(int mask)
    {
        double sum = 0;
        int count = 0;
        for (int i = 0; i < 3; ++i)
            if ((mask & (1 << i)) != 0) { sum += this[i] / Width; count++; }
        return 100 * sum / count;
    }
}

internal readonly record struct Quality(bool Axis, int Negative, int Over, int Missing)
{
    public int Mask => Axis ? 7 & ~(Negative | Over | Missing) : 0;
}

internal enum Status { Insufficient, Full, Partial, NoReference, Disagreement }
internal readonly record struct Measurement(Status Status, Quality Quality, double Closure,
    double Low = double.NaN, double High = double.NaN)
{
    public bool Valid => Status is Status.Full or Status.Partial;
}

internal readonly record struct Frame(long Ms, Gaps Left, Gaps Right);
internal readonly record struct Pair(Measurement L, Measurement R)
{
    public bool Valid => L.Valid && R.Valid;
    public double Peak => Math.Max(L.Closure, R.Closure);
    public double MinDifference => L.Low - R.High;
    public double MaxDifference => L.High - R.Low;
    public bool Relaxed => Valid && L.High < 30 && R.High < 30 && Peak < 30;
}

internal sealed class Aperture
{
    // The central gap can be much wider than the others. Use the *same*
    // subset at rest and at evaluation, never a two-point/full comparison.
    private readonly double[] reference = new double[8];

    private Aperture() { }

    // Same nearest-rank quartile for both offline and live input. Retain
    // bounded histograms only, never an ordered series of landmark distances.
    internal sealed class Preparation
    {
        private readonly int[,,] bins = new int[2,8,1001];
        public int Count { get; private set; }
        public void Add(Gaps l, Gaps r)
        {
            if (l.Inspect().Mask != 7 || r.Inspect().Mask != 7) return;
            Count++;
            for (int mask = 1; mask <= 7; mask++)
            {
                bins[0,mask,(int)Math.Round(l.Ratio(mask)*10)]++;
                bins[1,mask,(int)Math.Round(r.Ratio(mask)*10)]++;
            }
        }
        public Aperture Build(int eye)
        {
            var result = new Aperture();
            if (Count < 45) return result;
            for (int mask = 1; mask <= 7; mask++)
            {
                int rank = (int)Math.Ceiling(Count * .75);
                for (int i = 0; i <= 1000; i++)
                    if ((rank -= bins[eye,mask,i]) <= 0)
                    {
                        result.reference[mask] = i / 10d;
                        break;
                    }
            }
            return result;
        }
    }

    public static (Aperture Left, Aperture Right) Prepare(IEnumerable<Frame> relaxed)
    {
        var prep = new Preparation();
        foreach (var f in Ordered(relaxed)) prep.Add(f.Left, f.Right);
        return (prep.Build(0), prep.Build(1));
    }

    public static IEnumerable<Frame> Ordered(IEnumerable<Frame> frames)
    {
        long prior = -1;
        foreach (var frame in frames)
        {
            if (frame.Ms <= prior) throw new InvalidDataException("Invalid capture order");
            prior = frame.Ms;
            yield return frame;
        }
    }

    public Measurement Read(Gaps gaps, bool allowPartial)
    {
        var quality = gaps.Inspect();
        int mask = quality.Mask;
        Measurement Reject(Status reason) => new(reason, quality, double.NaN);
        if (mask != 7 && (!allowPartial || mask is not (3 or 5 or 6)))
            return Reject(Status.Insufficient);
        if (reference[mask] <= 0) return Reject(Status.NoReference);

        // Check before clamping. A pair with one abnormally wide gap must
        // not look like two relaxed points just because both clamp to zero.
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int bit = 1; bit <= 4; bit *= 2)
        {
            if ((mask & bit) == 0) continue;
            if (reference[bit] <= 0) return Reject(Status.NoReference);
            double local = 100 - 100 * gaps.Ratio(bit) / reference[bit];
            low = Math.Min(low, local);
            high = Math.Max(high, local);
        }
        if (high - low > 12) return Reject(Status.Disagreement);
        double closure = Math.Clamp(100 - 100 * gaps.Ratio(mask) / reference[mask], 0, 100);
        return new(mask == 7 ? Status.Full : Status.Partial, quality, closure,
            Math.Clamp(low, 0, 100), Math.Clamp(high, 0, 100));
    }
}
