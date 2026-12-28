namespace Rightpad.Receiver.Tests.MStudy;

// Held C-Z1 only. This test model can vary tau below the product's valid range.
// No release velocity, glide or accumulated integer output participates in the model.
internal sealed class HeldFollower
{
    private readonly double omega, dt;
    private readonly bool limitAcceleration, limitVelocity, snap;
    public Point2 Position { get; private set; }
    public Point2 Velocity { get; private set; }
    public int AccelerationHits { get; private set; }
    public int VelocityHits { get; private set; }

    public HeldFollower(int tauMs, int periodMs, bool limitAcceleration = true,
        bool limitVelocity = true, bool snap = true)
    {
        if (tauMs is not (12 or 14 or 16 or 20) || periodMs is not (1 or 4))
            throw new ArgumentOutOfRangeException();
        omega = 1.0 / (tauMs / 1000.0);
        dt = periodMs / 1000.0;
        this.limitAcceleration = limitAcceleration;
        this.limitVelocity = limitVelocity;
        this.snap = snap;
    }

    private static double Length(Point2 v) => Math.Sqrt(v.Dot(v));

    public Point2 Step(Point2 target)
    {
        var reference = Replay.Reference;
        var error = target - Position;
        if (snap && Length(error) < reference.PositionThreshold && Length(Velocity) < reference.VelocityThreshold)
        {
            Velocity = default;
            return Position = target;
        }
        var a = error * omega * omega - Velocity * 2 * omega;
        double length = Length(a);
        if (limitAcceleration && length > reference.MaxAcceleration)
        {
            a *= reference.MaxAcceleration / length;
            AccelerationHits++;
        }
        Velocity += a * dt;
        double speed = Length(Velocity);
        if (limitVelocity && speed > reference.MaxVelocity)
        {
            Velocity *= reference.MaxVelocity / speed;
            VelocityHits++;
        }
        Position += Velocity * dt;
        return Position;
    }
}

// The linear (no caps, no snap) 1 ms held dynamics is time invariant.
// Truncate its unit impulse at 4*tau, then normalize once, never per stroke.
// Do not carry the diagnostic model's velocity into a release.
internal sealed class FiniteFollower
{
    private readonly double[] weights;
    private readonly Point2[] history;
    private int head;
    private long lastChangeUs = long.MinValue;
    private Point2 last;
    public int WindowMs => weights.Length - 1;

    public FiniteFollower(int tauMs)
    {
        var model = new HeldFollower(tauMs, 1, false, false, false);
        weights = new double[4 * tauMs + 1];
        history = new Point2[weights.Length];
        for (int i = 0; i < weights.Length; i++)
            weights[i] = model.Step(i == 0 ? new(1, 0) : default).X;
        if (!weights.All(w => double.IsFinite(w) && w > 0))
            throw new InvalidDataException("Expected a positive impulse response");
        double sum = weights.Sum();
        for (int i = 0; i < weights.Length; ++i) weights[i] /= sum;
    }

    public void Clear()
    {
        Array.Clear(history);
        head = 0;
        last = default;
        lastChangeUs = long.MinValue;
    }

    // Null means the 1 ms wake was missed. Only the previously observed point is known.
    public (Point2 Position, bool Settled) Step(long timeUs, Point2? observed)
    {
        if (observed is Point2 p && p != last)
        {
            last = p;
            lastChangeUs = timeUs;
        }
        head = head == 0 ? WindowMs : head - 1;
        history[head] = last;
        // Anchor the weighted sum at the current point so a constant history is exact.
        Point2 offset = default;
        for (int i = 1; i < weights.Length; i++)
            offset += (history[(head + i) % history.Length] - last) * weights[i];
        return (last + offset, timeUs >= lastChangeUs + 1000L * WindowMs);
    }
}
