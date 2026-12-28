using System.Diagnostics;
using Rightpad.Face.Natural;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.BandStudy;

internal readonly record struct Band(double? Height, double Width, int[] Strips)
{
    public static Band Read(byte[] raw, TailMotion.Site site, double dx, double dy)
    {
        var strips = new int[25];
        double? height = TailPixels.Measure(raw, site.X, site.Y, dx, dy, site.Width);
        double? probe = ColumnProbe.Measure(strips, raw, site.X, site.Y, dx, dy, site.Width);
        if (height != probe) throw new InvalidDataException("probe changed original height");
        return new(height, site.Width, strips);
    }
}

// Each index is the same relative position across the eye, not a tracked tissue landmark.
internal sealed class Reference
{
    private readonly List<double>[] open = Enumerable.Range(0,25).Select(_ => new List<double>()).ToArray();
    private readonly double[] baseline = new double[25];
    internal bool Enough => baseline.Count(h => h > 0) >= 13;
    internal void Add(Band band)
    {
        for (int i = 0; i < 25; i++)
            if (band.Strips[i] > 0) open[i].Add(band.Strips[i] / band.Width);
    }
    internal void Freeze()
    {
        for (int i = 0; i < 25; i++)
        {
            var values = open[i];
            if (values.Count >= 30)
            {
                values.Sort();
                baseline[i] = values[(int)Math.Ceiling(values.Count * .75) - 1];
            }
            values.Clear();
        }
    }
    internal double? Relative(Band band, double wide)
    {
        if (!band.Height.HasValue) return null;
        Span<double> ratios = stackalloc double[25];
        int count = 0;
        for (int i = 0; i < 25; i++)
            if (baseline[i] > 0 && band.Strips[i] > 0)
                ratios[count++] = (band.Strips[i] / band.Width) / baseline[i];
        if (count < 13) return null;
        ratios[..count].Sort();
        double ratio = (ratios[(count-1)/2] + ratios[count/2]) * .5;
        return wide * ratio;
    }
}

internal readonly record struct Input(TailMotion.Site Left, TailMotion.Site Right, double L, double R);
internal readonly record struct Result(Side Lit, bool Ready, bool Usable, double? L, double? R);
internal sealed class Lane(bool relative)
{
    private readonly TailLamps lamps = new(sustained:true, hybrid:true);
    private readonly TailMotion motion = new(allowPartial:true);
    private readonly Reference left = new(), right = new();
    internal bool FixedOriginal { get; private set; }
    private static long Ticks(int ms) => ms * Stopwatch.Frequency / 1000;
    internal Result Feed(int ms, int lag, byte[] data, Input input, Band a, Band b)
    {
        int at = 4000 + ms;
        var info = lamps.Inspect();
        double? l = a.Height, r = b.Height;
        if (relative && info.Ready)
        {
            l = left.Relative(a, info.WideL);
            r = right.Relative(b, info.WideR);
        }
        bool pair = l is > 0 and <= 40 && r is > 0 and <= 40 &&
                    input.L is >= 0 and <= 100 && input.R is >= 0 and <= 100 && lag is >= 0 and < 100;
        if (relative && !info.Ready && pair && Math.Max(input.L, input.R) < 65)
        {
            left.Add(a);
            right.Add(b);
        }
        var flow = motion.Observe(data, pair ? input.Left : default, pair ? input.Right : default,
            at * 1000L, (at + lag) * 1000L);
        lamps.Add(Ticks(at), input.L, input.R, l, r, Ticks(at + lag), flow);
        var state = lamps.Read(Ticks(at + lag));
        if (relative && !info.Ready && state.Ready)
        {
            left.Freeze();
            right.Freeze();
            FixedOriginal = !left.Enough || !right.Enough;
        }
        if (state.Fresh != pair || (!pair && state.Lit != Side.None))
            throw new InvalidDataException("unavailable pair did not break feedback");
        return new(state.Lit, state.Ready, state.Ready && pair, l, r);
    }
    internal Side Read(int ms) => lamps.Read(Ticks(4000 + ms)).Lit;
}
