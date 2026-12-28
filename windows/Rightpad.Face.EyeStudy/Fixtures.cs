namespace Rightpad.Face.EyeStudy;

internal static class Fixtures
{
    // Each eye has its own aspect ratio, and a wider middle gap.
    public static Frame At(long ms, double l, double r, double scale = 1)
    {
        double x = scale * (1 - l / 100), y = scale * (1 - r / 100);
        return new(ms, new(50 * scale, 8*x, 14*x, 8*x), new(80 * scale, 12*y, 24*y, 12*y));
    }

    public static Frame[] Rest(int count = 60) =>
        Enumerable.Range(0, count).Select(i => At(i * 16, 0, 0)).ToArray();

    public static Frame[] Reference(bool mirror = false, int cycles = 5)
    {
        List<Frame> frames = [];
        void Add(double l, double r) => frames.Add(mirror
            ? At(frames.Count * 17, r, l) : At(frames.Count * 17, l, r));
        for (int i = 0; i < cycles; ++i)
        {
            Add(0, 0);
            Add(43, 46);
            Add(67-i, 72);
            Add(78-i, 91);
            Add(35, 74); // asymmetric reopening must not train the closing range
            Add(0, 0);
        }
        return frames.ToArray();
    }

    public static Gaps Remove(Gaps g, int point) => point switch
    {
        0 => g with { A = -0.1 },
        1 => g with { B = g.Width + 1 },
        2 => g with { C = double.NaN },
        _ => throw new ArgumentOutOfRangeException(nameof(point))
    };

    public static Frame Mask(Frame f, int pattern, int index)
    {
        if (pattern == 0) return f;
        int point = (index + pattern) % 3;
        return f with
        {
            Left = pattern is 1 or 3 ? Remove(f.Left, point) : f.Left,
            Right = pattern is 2 or 3 ? Remove(f.Right, (point+1)%3) : f.Right
        };
    }

    public static IEnumerable<Frame> Hold(double l, double r, int n = 12, int step = 17) =>
        Enumerable.Range(1, n).Select(i => At(i * step, l, r));
}
