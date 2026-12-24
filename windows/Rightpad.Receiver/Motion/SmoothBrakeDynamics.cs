namespace Rightpad.Receiver;

// State belongs to one motion chain. An UP freezes only the endpoint already
// earned by the finger. There is no free-running glide or velocity prediction.
internal sealed class SmoothBrakeDynamics
{
    public SmoothBrakeConfiguration Configuration { get; }
    public int PeriodMs => Configuration.PeriodMs;
    private readonly double dt, omega, extraBrake, maxStep, responseScale;
    private readonly int holdDelay, holdSteps, liftSteps, stationarySteps;
    private (double X, double Y) target, velocity, sent;
    private int stillSteps, taper, remaining;
    private long? endpointAt;
    public (double X, double Y) Position { get; private set; }
    public (double X, double Y) Carry { get; private set; }
    public (double X, double Y) Residual => (Position.X - sent.X, Position.Y - sent.Y);

    public SmoothBrakeDynamics(SmoothBrakeConfiguration configuration, (double X, double Y) carry = default)
    {
        configuration.Validate();
        Configuration = configuration;
        dt = PeriodMs / 1000d;
        omega = 1000d / configuration.Parameters.TauMs;
        // The explicit damping impulse must not remove more than one old
        // velocity per tick. Scale both terms together to keep their balance.
        // Fixed at configuration time. Exactly 1 for both recommended rates.
        responseScale = 1 / Math.Max(1, 2 * configuration.Parameters.DampingRatio * omega * dt);
        extraBrake = configuration.Parameters.Brake - 1;
        maxStep = configuration.Parameters.MaxVelocity * dt;
        holdDelay = 32 / PeriodMs;
        holdSteps = 80 / PeriodMs;
        liftSteps = 64 / PeriodMs;
        stationarySteps = Cz1Cadences.RequiredUnchangedSteps(configuration.Cadence);
        Carry = carry;
        Reset(keepCarry: true);
    }

    public void Reset(bool keepCarry = false)
    {
        if (!keepCarry) Carry = default;
        Position = target = Carry;
        velocity = sent = default;
        stillSteps = taper = 0;
        Resume();
    }

    public void Lift(long at) => endpointAt ??= at;

    // A motionless re-touch may change the release marker but cannot extend
    // the countdown. Only a real displacement cancels the frozen endpoint.
    public void Resume()
    {
        endpointAt = null;
        remaining = liftSteps;
    }

    public (int X, int Y) Delta() =>
        (ZhqTrackpadDynamics.JavaRound(Residual.X), ZhqTrackpadDynamics.JavaRound(Residual.Y));

    public void Commit(int x, int y) => sent = (sent.X + x, sent.Y + y);
    public void SaveCarry() => Carry = Residual;

    // True means the UP endpoint has been reached. The caller commits the
    // integer delta before saving any fractional carry for the next contact.
    public bool Step(long at, double x, double y, double endX, double endY)
    {
        if (endpointAt is long end && at >= end)
        {
            if (taper > 0 && target == (endX, endY)) remaining = taper;
            stillSteps = taper = 0;
            target = (endX, endY);
            return Finish(ref remaining);
        }

        if (target != (x, y)) stillSteps = taper = 0;
        target = (x, y);
        double dx = x - Position.X, dy = y - Position.Y;
        bool canSnap = stillSteps >= stationarySteps;
        if (stillSteps < holdDelay) stillSteps++;
        else
        {
            // Start the taper only if its first step fits the current
            // velocity projected toward the unchanged endpoint.
            double gap2 = dx * dx + dy * dy;
            double toward = velocity.X * dx + velocity.Y * dy;
            if (taper == 0 && gap2 > 0 && gap2 <= toward * dt * (holdSteps + 1) * .5)
                taper = holdSteps;
            if (taper > 0)
            {
                if (Finish(ref taper)) taper = 0;
                return false;
            }
        }

        double vx = velocity.X, vy = velocity.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        var p = Configuration.Parameters;
        if (canSnap && distance <= maxStep && distance < p.PositionThreshold &&
            Math.Sqrt(vx * vx + vy * vy) < p.VelocityThreshold)
        {
            Position = target;
            velocity = default;
            return false;
        }
        double ax = dx * omega * omega - vx * 2 * p.DampingRatio * omega;
        double ay = dy * omega * omega - vy * 2 * p.DampingRatio * omega;
        ax *= responseScale;
        ay *= responseScale;
        Limit(ref ax, ref ay, p.MaxAcceleration);
        vx += ax * dt;
        vy += ay * dt;

        // A coefficient of 1 disables only the additional resistance.
        // It must not disable the distance limit, axis stops or held taper.
        double old2 = velocity.X * velocity.X + velocity.Y * velocity.Y;
        double along = vx * velocity.X + vy * velocity.Y;
        if (extraBrake > 0 && along > 0 && along < old2)
        {
            double remove = Math.Min(along, (old2 - along) * extraBrake) / old2;
            vx -= remove * velocity.X;
            vy -= remove * velocity.Y;
        }
        double v2 = vx * vx + vy * vy;
        double limit2 = 2 * p.MaxAcceleration * distance;
        if (v2 > limit2 && vx * dx + vy * dy > 0)
        {
            double ratio = Math.Sqrt(limit2 / v2);
            vx *= ratio;
            vy *= ratio;
        }
        Limit(ref vx, ref vy, p.MaxVelocity);
        Position = (Advance(Position.X, x, ref vx), Advance(Position.Y, y, ref vy));
        velocity = (vx, vy);
        return false;
    }

    private static void Limit(ref double x, ref double y, double limit)
    {
        double length = Math.Sqrt(x * x + y * y);
        if (length <= limit) return;
        double scale = limit / length;
        x *= scale;
        y *= scale;
    }

    private double Advance(double from, double to, ref double speed)
    {
        double next = from + speed * dt;
        if (from == to || (from < to ? next >= to : next <= to))
        {
            speed = 0;
            return to;
        }
        return next;
    }

    // Spend weights N..1. A velocity-limited step leaves the weight intact.
    private bool Finish(ref int steps)
    {
        double dx = target.X - Position.X, dy = target.Y - Position.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double share = 2d / (steps + 1);
        if (distance * share > maxStep) share = maxStep / distance;
        else if (steps == 1 || (distance < .5 && distance <= maxStep))
        {
            Position = target;
            velocity = default;
            return true;
        }
        else steps--;
        double x = Position.X + dx * share, y = Position.Y + dy * share;
        velocity = ((x - Position.X) / dt, (y - Position.Y) / dt);
        Position = (x, y);
        return false;
    }
}
