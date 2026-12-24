namespace Rightpad.Receiver;

// Logical counts and seconds, except TauMs. No glide or sensitivity settings.
internal sealed record SmoothBrakeParameters(double MaxAcceleration = 160000,
    double MaxVelocity = 15000, double TauMs = 16, double DampingRatio = 1,
    double Brake = 1.25, double PositionThreshold = .5, double VelocityThreshold = 2)
{
    public static SmoothBrakeParameters Default { get; } = new();
    public static readonly SettingRange AccelerationRange = new(20000, 320000),
        VelocityRange = new(100, 30000), TauRange = new(8, 100), DampingRange = new(.25, 2),
        BrakeRange = new(1, 3), PositionRange = new(.01, 2), StopVelocityRange = new(.1, 10);
    public bool IsValid => AccelerationRange.Contains(MaxAcceleration) && VelocityRange.Contains(MaxVelocity) &&
        TauRange.Contains(TauMs) && DampingRange.Contains(DampingRatio) && BrakeRange.Contains(Brake) &&
        PositionRange.Contains(PositionThreshold) && StopVelocityRange.Contains(VelocityThreshold);

    public void Validate()
    {
        if (!IsValid) throw new ArgumentOutOfRangeException(nameof(SmoothBrakeParameters), "平滑轻刹参数超出允许范围。");
    }
}

// The manual rate is process-local. Only the two clock values are shared with C.
internal sealed record SmoothBrakeConfiguration(SmoothBrakeParameters Parameters, Cz1Cadence Cadence)
{
    public static SmoothBrakeConfiguration Default { get; } = new(SmoothBrakeParameters.Default, Cz1Cadences.Default);
    public int PeriodMs => Cz1Cadences.PeriodMs(Cadence);
    public string Description => FormattableString.Invariant(
        $"M — 平滑轻刹 · {Parameters.TauMs:G} ms · {Parameters.Brake:G} · {Cz1Cadences.Hz(Cadence)} Hz");

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Parameters);
        Parameters.Validate();
        if (!Cz1Cadences.IsValid(Cadence)) throw new ArgumentOutOfRangeException(nameof(Cadence));
    }
}
