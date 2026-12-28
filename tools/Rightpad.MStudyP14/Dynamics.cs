namespace Rightpad.Receiver.Tests.MStudy;

// Fixed parameters for one run. There is deliberately no release/glide in A.
internal sealed record HeldSpec(int DelayMs, int StepMs, int TauMs = 20, int QuietSteps = 0,
    bool CapAcceleration = true, bool CapSpeed = true);
internal readonly record struct ServoStep(Point2 P, Point2 V, bool CappedA, bool CappedV, bool Snap);

internal sealed class Held14
{
    private readonly HeldSpec spec;
    private readonly double dt, omega;
    private Point2 p, v, target;
    private int quiet;

    public Held14(HeldSpec s)
    {
        if (s.DelayMs is not (8 or 12) || s.StepMs is not (1 or 2 or 4) ||
            s.TauMs is not (18 or 19 or 20) || (s.QuietSteps != 0 && (s.StepMs != 2 || s.QuietSteps != 2)))
            throw new ArgumentOutOfRangeException(nameof(s));
        spec = s;
        dt = s.StepMs / 1000d;
        omega = 1 / (s.TauMs / 1000d);
    }

    private static double Norm(Point2 a) => Math.Sqrt(a.Dot(a));

    public ServoStep Step(Point2 x)
    {
        var c = Replay.Reference;
        if (target != x) quiet = 0;
        target = x;
        bool still = quiet >= spec.QuietSteps;
        if (!still) quiet++;
        var e = x - p;
        if (still && Norm(e) < c.PositionThreshold && Norm(v) < c.VelocityThreshold)
        {
            p = x;
            v = default;
            return new(p, v, false, false, true);
        }
        var a = e * omega * omega - v * 2 * omega;
        double acc = Norm(a);
        bool capA = spec.CapAcceleration && acc > c.MaxAcceleration;
        if (capA) a *= c.MaxAcceleration / acc;
        v += a * dt;
        double speed = Norm(v);
        bool capV = spec.CapSpeed && speed > c.MaxVelocity;
        if (capV) v *= c.MaxVelocity / speed;
        p += v * dt;
        return new(p, v, capA, capV, false);
    }
}

internal sealed record FirSpec(string Id, int TauMs, int SpacingMs, int WindowMs)
{
    // First row is a compatibility control. A 4 ms spacing still uses a 1 ms history.
    public static readonly FirSpec[] All =
    [
        new("Z-16", 16, 1, 64),
        new("B1-16-80", 16, 1, 80),
        new("B1-20-80", 20, 1, 80),
        new("B1-20-120", 20, 1, 120),
        new("B2-20-80", 20, 4, 80),
        new("B2-20-120", 20, 4, 120)
    ];
}

internal sealed class Finite14
{
    private readonly FirSpec spec;
    private readonly Point2[] history;
    private readonly double[] weights;
    private int head;
    private long? previousUs, changeUs;
    private Point2 last;
    public IReadOnlyList<double> Weights { get; }
    public double MeanAgeMs { get; }

    public Finite14(FirSpec s)
    {
        if (!FirSpec.All.Contains(s)) throw new ArgumentOutOfRangeException(nameof(s));
        spec = s;
        history = new Point2[s.WindowMs + 1];
        weights = new double[1 + s.WindowMs / s.SpacingMs];
        // Original semi-implicit update, unit impulse, no caps/snap.
        // Keep the operation order of Z-16 to retain its integer traces at ties.
        double dt = s.SpacingMs / 1000d, omega = 1 / (s.TauMs / 1000d);
        double pos = 0, velocity = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            double error = (i == 0 ? 1 : 0) - pos;
            velocity += (error * omega * omega - velocity * 2 * omega) * dt;
            pos += velocity * dt;
            weights[i] = pos;
        }
        double sum = weights.Sum();
        if (!(sum > 0) || !double.IsFinite(sum) || weights.Any(w => w < 0))
            throw new InvalidDataException("Invalid impulse weights");
        for (int i = 0; i < weights.Length; i++) weights[i] /= sum;
        Weights = Array.AsReadOnly(weights);
        MeanAgeMs = weights.Select((w, k) => w * k * s.SpacingMs).Sum();
    }

    public void Reset()
    {
        Array.Clear(history);
        head = 0;
        last = default;
        changeUs = previousUs = null;
    }

    // Every grid slot advances time. A missed wake holds the previously observed
    // value, never a point reconstructed after the missing slot.
    public (Point2 Position, bool Settled) Step(long atUs, Point2? observed)
    {
        if (previousUs is long prior && atUs != prior + 1000)
            throw new InvalidDataException("Expected a 1 ms history");
        previousUs = atUs;
        if (observed is Point2 next && next != last)
        {
            if (!double.IsFinite(next.X) || !double.IsFinite(next.Y)) throw new InvalidDataException();
            last = next;
            changeUs = atUs;
        }
        head = head == 0 ? history.Length - 1 : head - 1;
        history[head] = last;
        bool settled = changeUs == null || atUs - changeUs.Value >= 1000L * spec.WindowMs;
        if (settled) return (last, true);
        Point2 delta = default;
        for (int k = 1; k < weights.Length; k++)
        {
            var priorPoint = history[(head + k * spec.SpacingMs) % history.Length];
            delta += (priorPoint - last) * weights[k];
        }
        return (last + delta, false);
    }
}
