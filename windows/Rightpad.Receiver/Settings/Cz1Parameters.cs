using System.Globalization;

namespace Rightpad.Receiver;

// Counts are Receiver logical displacement, before the existing integer HID output.
// At DT=.004 and tau>=.020, r=DT/tau<=.2. With damping<=2 the
// semi-implicit Euler stability condition r*r+4*damping*r<4 holds.
// V<=30000 bounds normal steps to 120 counts; glide>=10000 bounds a
// full-speed glide to 3 seconds. These are conservative engineering limits,
// not a claim that every allowed configuration has been accepted in games.
// A>=20000 also excludes the long cap-limited oscillations observed in the
// A1000/tau20/damping.25/V30000 offline corner test. Allowed corners settle
// the tested 1000/-500 count step while retaining the exact production defaults.
internal sealed record Cz1Parameters(double MaxAcceleration = 80000,
    double MaxVelocity = 15000, double TauMs = 35, double DampingRatio = 1,
    double GlideDeceleration = 120000, double PositionThreshold = .5,
    double VelocityThreshold = 2)
{
    public static Cz1Parameters Default { get; } = new();
    public static readonly SettingRange AccelerationRange = new(20000, 320000),
        VelocityRange = new(100, 30000), TauRange = new(20, 100), DampingRange = new(.25, 2),
        GlideRange = new(10000, 240000), PositionRange = new(.01, 2), StopVelocityRange = new(.1, 10);
    public double TauSeconds => TauMs / 1000.0;
    public bool IsValid => AccelerationRange.Contains(MaxAcceleration) && VelocityRange.Contains(MaxVelocity) &&
        TauRange.Contains(TauMs) && DampingRange.Contains(DampingRatio) && GlideRange.Contains(GlideDeceleration) &&
        PositionRange.Contains(PositionThreshold) && StopVelocityRange.Contains(VelocityThreshold);
    public void Validate()
    {
        if (!IsValid) throw new ArgumentOutOfRangeException(nameof(Cz1Parameters), "Invalid C-Z1 parameter snapshot.");
    }
    public string Description => string.Create(CultureInfo.InvariantCulture,
        $"Amax {MaxAcceleration:G} counts/s² · Vmax {MaxVelocity:G} counts/s · Tau {TauMs:G} ms · 阻尼比 {DampingRatio:G} · Glide {GlideDeceleration:G} counts/s² · 位置阈值 {PositionThreshold:G} counts · 速度阈值 {VelocityThreshold:G} counts/s");
}
