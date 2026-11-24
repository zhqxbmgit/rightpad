namespace Rightpad.Receiver;

// Phase Z1: fixed reference dynamics only. The caller owns scheduling, release
// playout, lifecycle fences and native submission. No earned-distance correction.
internal sealed class ZhqTrackpadDynamics
{
    public const double Dt = 0.004, Tau = 0.035, DampingRatio = 1.0;
    public const double MaxVelocity = 15000, MaxAcceleration = 80000, GlideDeceleration = 120000;
    public const double PositionThreshold = 0.5, VelocityThreshold = 2.0;
    public Cz1Parameters Parameters { get; private set; } = Cz1Parameters.Default;
    public Cz1Cadence Cadence { get; private set; } = Cz1Cadences.Default;
    public int PeriodMs => Cz1Cadences.PeriodMs(Cadence);
    public int CadenceHz => Cz1Cadences.Hz(Cadence);
    public double StepDt => Cz1Cadences.DtSeconds(Cadence);
    // Caller holds the motion gate and calls this only when the chain is idle.
    public void Configure(Cz1Parameters parameters) => Configure(parameters, Cadence);
    public void Configure(Cz1Parameters parameters, Cz1Cadence cadence)
    {
        parameters.Validate();
        Cz1Cadences.Validate(cadence);
        Parameters = parameters;
        if (Cadence != cadence)
        {
            Cadence = cadence;
            Reset();
        }
    }
    public (double X, double Y) Target { get; private set; }
    public (double X, double Y) Position { get; private set; }
    public (double X, double Y) Velocity { get; private set; }
    public (double X, double Y) LastSent { get; private set; }
    public (double X, double Y) CarryOver { get; private set; }
    public bool Gliding { get; private set; }
    private int unchangedTargetSteps;

    public void Down()
    {
        Target = Position = CarryOver;
        Velocity = LastSent = default;
        Gliding = false;
        unchangedTargetSteps = 0;
    }
    public void SetTarget(double x, double y)
    {
        var target = (x, y);
        if (target != Target) unchangedTargetSteps = 0;
        Target = target;
    }
    public void Release() => Gliding = true;

    // Return true only at reference natural shouldStop. Emission still follows
    // this step, then the caller saves the remainder after successful submission.
    public bool Step()
    {
        var p = Parameters;
        double dt = StepDt;
        double px = Position.X, py = Position.Y, vx = Velocity.X, vy = Velocity.Y;
        bool shouldStop = false;
        if (Gliding)
        {
            double speed = Math.Sqrt(vx * vx + vy * vy);
            double decel = p.GlideDeceleration * dt;
            if (speed <= decel + p.VelocityThreshold) { vx = vy = 0; shouldStop = true; }
            else
            {
                double scale = (speed - decel) / speed;
                vx *= scale; vy *= scale;
                px += vx * dt; py += vy * dt;
            }
        }
        else
        {
            double dx = Target.X - px, dy = Target.Y - py;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double speed = Math.Sqrt(vx * vx + vy * vy);
            // 250 Hz uses 0 (immediate snap); 500 Hz requires 2 steps (~4 ms) of unchanged target.
            int requiredUnchangedSteps = Cz1Cadences.RequiredUnchangedSteps(Cadence);
            bool targetStill = unchangedTargetSteps >= requiredUnchangedSteps;
            if (!targetStill) unchangedTargetSteps++;
            if (targetStill && distance < p.PositionThreshold && speed < p.VelocityThreshold)
            { px = Target.X; py = Target.Y; vx = vy = 0; }
            else
            {
                double omega = 1.0 / p.TauSeconds;
                double ax = dx * omega * omega - vx * 2.0 * p.DampingRatio * omega;
                double ay = dy * omega * omega - vy * 2.0 * p.DampingRatio * omega;
                double acceleration = Math.Sqrt(ax * ax + ay * ay);
                if (acceleration > p.MaxAcceleration)
                { double scale = p.MaxAcceleration / acceleration; ax *= scale; ay *= scale; }
                vx += ax * dt; vy += ay * dt;
                double velocity = Math.Sqrt(vx * vx + vy * vy);
                if (velocity > p.MaxVelocity)
                { double scale = p.MaxVelocity / velocity; vx *= scale; vy *= scale; }
                px += vx * dt; py += vy * dt;
            }
        }
        Position = (px, py); Velocity = (vx, vy);
        return shouldStop;
    }

    public (int X, int Y) IntegerDelta() =>
        (JavaRound(Position.X - LastSent.X), JavaRound(Position.Y - LastSent.Y));
    public void Commit(int x, int y) => LastSent = (LastSent.X + x, LastSent.Y + y);
    public void SaveNaturalCarry() => CarryOver = (Position.X - LastSent.X, Position.Y - LastSent.Y);
    public void Reset()
    {
        Target = Position = Velocity = LastSent = CarryOver = default;
        Gliding = false;
        unchangedTargetSteps = 0;
    }

    internal static int JavaRound(double value)
    {
        if (!double.IsFinite(value)) throw new OverflowException("C motion delta is not finite.");
        // Compare the fraction directly: adding 0.5 would round the binary64
        // value immediately below +0.5 up to 1 before floor can classify it.
        double floor = Math.Floor(value);
        double rounded = value - floor >= 0.5 ? floor + 1 : floor;
        return checked((int)rounded);
    }
}
