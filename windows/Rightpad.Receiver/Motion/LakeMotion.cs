using System.Numerics;
using static System.Math;
namespace Rightpad.Receiver;

// One independent instance per contact. Real displacement only, finite tail.
// Preserve the reference's float vectors and double precision scalar operations.
internal sealed class LakeMotion(MotionProfile profile)
{
    internal const int PeriodMs = 4, SupportMs = 400;
    internal static string Description(MotionProfile mode) =>
        TouchModes.Label(TouchModes.FromProfile(mode)) + " · 重建 12 ms · 4 ms / 250 Hz · 有限收尾";
    internal (double X, double Y) Residual => (carryX, carryY);
    private Vector2 fast, slow, offset;
    private int age, gap;
    private double carryX, carryY;
    private static double Smooth(double a, double b, double v)
    {
        double t = Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
    private static double Dot(Vector2 a, Vector2 b) => a.X * b.X + a.Y * b.Y;
    private Vector2 Adjust(Vector2 q)
    {
        if (q == Vector2.Zero) { if (++gap >= 25) age = 0; return q; }
        if (age == 0 || Dot(q, fast) <= 0 || Dot(q, slow) <= 0) { fast = slow = default; age = 0; }
        int n = age == 0 ? 1 : gap + 1;
        gap = 0; age += n;
        fast = fast * (float)Exp(-n / 8d) + q;
        slow = slow * (float)Exp(-n / 70d) + q;
        if (age <= 16) return q;
        double f = fast.Length() * (1 - Exp(-1 / 8d)) / (1 - Exp(-age / 8d));
        double s = slow.Length() * (1 - Exp(-1 / 70d)) / (1 - Exp(-age / 70d));
        if (Min(f, s) < .01) return q;
        var axis = Vector2.Normalize(q);
        var dir = Vector2.Normalize(fast);
        double trust = Smooth(.68, .94, Min(Dot(axis, dir), Dot(dir, Vector2.Normalize(slow)))) * Smooth(16, 44, age);
        trust *= 1 - Smooth(.30, .58, Abs(s - f) / Max(f, s));
        double amount = q.Length(), limit = Min(.60, .38 * amount);
        double shift = Clamp(trust * (amount * ((s / f - 1) * .76) - Dot(offset, axis) * Min(.012, amount * .012)), -limit, limit);
        var change = axis * (float)shift;
        if ((offset + change).LengthSquared() > offset.LengthSquared()) change *= (float)(1 - Smooth(6, 9.4, offset.Length()));
        if (Abs(offset.Y + change.Y) > Abs(offset.Y)) change *= (float)(1 - Smooth(2.5, 4, Abs(offset.Y)));
        offset += change;
        return q + change;
    }
    private readonly record struct V(double X, double Y)
    {
        public static V operator +(V a, V b) => new(a.X + b.X, a.Y + b.Y);
        public static V operator -(V a, V b) => new(a.X - b.X, a.Y - b.Y);
        public static V operator *(V a, double b) => new(a.X * b, a.Y * b);
        public static V operator /(V a, double b) => new(a.X / b, a.Y / b);
        public double Dot(V v) => X * v.X + Y * v.Y;
        public double Length => Sqrt(Dot(this));
    }
    private readonly V[] hand = new V[256], camera = new V[256], queue = new V[100];
    private readonly Vector2[] input = new Vector2[100];
    private int clock, run, since = 400;
    private bool flipped;
    private V correction;
    private const double Rate = 22.5;
    private V Diff(V[] history, int n) => history[clock & 255] - history[(clock - n) & 255];
    private V Speed(int n) => Diff(hand, Min(clock, n)) * Rate / Min(clock, n);
    private V Guide(V d)
    {
        double v = d.Length * Rate;
        V axis = d * Rate / Max(v, 1e-10), u = Speed(8), w = Speed(22);
        double now = u.Dot(axis);
        bool flip = u.Dot(w) < 0 || now < 0 || since >= 100;
        run = flipped && !flip ? 1 : run + 1; flipped = flip;
        if (run <= 31 || since >= 100 || v >= 72) return d;
        double weight = Smooth(.08, .78, w.Dot(axis) / Max(.01, w.Length));
        if (u.Length >= .001) weight *= Smooth(-.4, .6, now / Max(.01, u.Length));
        double Project(V[] buffer, int n) => Diff(buffer, n).Dot(axis) * Rate / n;
        double Hand(int n) => Project(hand, Min(n, run));
        double recent = Max(0, Hand(43)), prior = Max(.001, .75 * Project(camera, Min(90, run - 30)) + .25 * Hand(90));
        double miss = Abs(recent - prior) / Max(2.5, Max(recent, prior));
        weight *= Smooth(120, 220, (run - 1) * 4) * (1 - Smooth(0, 100, since));
        weight *= (1 - .9 * Smooth(.48, .82, miss)) * (1 - Smooth(36, 72, Max(v, recent)));
        double a = Max(0, Hand(17)), b = Max(0, Hand(47));
        a = (a - prior) / Max(3, Max(a, prior)); b = (b - prior) / Max(3, Max(b, prior));
        if (a * b > 0) weight *= 1 - Smooth(.15, .36, Min(Abs(a), Abs(b)));
        if (weight <= 1e-9) return d;
        double err = Pow(prior, .78) * Pow(Max(.001, v), .22) - v;
        double step = Clamp(err, -v * .75, v * 1.10) * weight * .004;
        V change = axis * step, next = correction + change;
        double dist = correction.Length, p = 1, y = Abs(correction.Y);
        if (next.Dot(next) > dist * dist) p = Min(1 - Smooth(.58 * 4, 4, dist), Max(0, (4 - dist) / Max(Abs(step), 1e-12)));
        if (Abs(next.Y) > y)
            p = Min(p, Min(1 - Smooth(.58 * 1.6, 1.6, y), Max(0, (1.6 - y) / Max(Abs(change.Y), 1e-12))));
        correction += change * p;
        return d + axis * (step * p / .09);
    }
    private V Calculate(Vector2 q, bool held)
    {
        Vector2 shaped = held ? Adjust(q) : q;
        int pos = clock++ % 100;
        if (profile == MotionProfile.ReducedInertia)
        {
            input[pos] = shaped;
            V sum = default;
            for (int j = 0; j < 100; j++)
            {
                var r = input[(pos + 100 - j) % 100];
                sum += new V(r.X, r.Y) * LakeWeights.Original[j];
            }
            return sum;
        }
        int here = clock & 255, last = (clock - 1) & 255;
        hand[here] = hand[last] + new V(q.X, q.Y);
        since = q.LengthSquared() > 1e-14 ? 0 : since + 4;
        if (shaped != Vector2.Zero)
        {
            int len = Min(14, clock);
            double speed = Diff(hand, len).Length * Rate / len, ratio = speed / 32;
            double share = .32 / (1 + ratio * ratio), blend = Smooth(12, 84, speed);
            for (int branch = 0; branch < 2; branch++)
            {
                double part = branch == 0 ? blend : 1 - blend;
                if (part <= 0) continue;
                var h = branch == 0 ? LakeWeights.Fast : LakeWeights.BaseFast;
                var l = branch == 0 ? LakeWeights.Slow : LakeWeights.BaseSlow;
                V delta = new(shaped.X * part, shaped.Y * part), low = delta * share, high = delta - low;
                for (int i = 0; i < h.Length; i++) queue[(pos + i) % 100] += high * h[i];
                for (int i = 0; i < l.Length; i++) queue[(pos + i) % 100] += low * l[i];
            }
        }
        V output = queue[pos]; queue[pos] = default;
        if (!held) return output;
        camera[here] = camera[last] + output;
        return Guide(output);
    }
    internal (int X, int Y) Step(Vector2 q, bool held)
    {
        V d = Calculate(q, held);
        carryX += (float)d.X; carryY += (float)d.Y;
        int x = checked((int)Floor(carryX + .5)), y = checked((int)Floor(carryY + .5));
        carryX -= x; carryY -= y;
        return (x, y);
    }
}