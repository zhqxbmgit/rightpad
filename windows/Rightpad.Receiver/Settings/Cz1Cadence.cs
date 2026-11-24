namespace Rightpad.Receiver;

internal enum Cz1Cadence : byte
{
    Hz250 = 0,
    Hz500 = 1
}

internal static class Cz1Cadences
{
    public const Cz1Cadence Default = Cz1Cadence.Hz250;

    public static bool IsValid(Cz1Cadence cadence) => cadence is Cz1Cadence.Hz250 or Cz1Cadence.Hz500;

    public static void Validate(Cz1Cadence cadence)
    {
        if (!IsValid(cadence))
            throw new ArgumentOutOfRangeException(nameof(cadence), "Invalid C-Z1 cadence.");
    }

    public static int Hz(Cz1Cadence cadence) => cadence switch
    {
        Cz1Cadence.Hz250 => 250,
        Cz1Cadence.Hz500 => 500,
        _ => throw new ArgumentOutOfRangeException(nameof(cadence))
    };

    public static int PeriodMs(Cz1Cadence cadence) => cadence switch
    {
        Cz1Cadence.Hz250 => 4,
        Cz1Cadence.Hz500 => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(cadence))
    };

    // 250 Hz retains the original 0.004 literal; 500 Hz matches the round-2 candidate (2 / 1000.0).
    public static double DtSeconds(Cz1Cadence cadence) => cadence switch
    {
        Cz1Cadence.Hz250 => ZhqTrackpadDynamics.Dt,
        Cz1Cadence.Hz500 => 2 / 1000.0,
        _ => throw new ArgumentOutOfRangeException(nameof(cadence))
    };

    // 250 Hz retains original immediate low-speed snap; 500 Hz requires ~4 ms (2 steps at 2 ms)
    // of unchanged sampled target before allowing low-speed snap, matching the round-2 candidate.
    public static int RequiredUnchangedSteps(Cz1Cadence cadence) => cadence switch
    {
        Cz1Cadence.Hz250 => 0,
        Cz1Cadence.Hz500 => 4 / 2,
        _ => throw new ArgumentOutOfRangeException(nameof(cadence))
    };

    public static string Label(Cz1Cadence cadence) => cadence == Cz1Cadence.Hz500 ? "500 Hz" : "250 Hz";

    public static string StepDescription(Cz1Cadence cadence) => cadence == Cz1Cadence.Hz500
        ? "2 ms / 500 Hz nominal"
        : "4 ms / 250 Hz nominal";

    public static string SnapDescription(Cz1Cadence cadence) => cadence == Cz1Cadence.Hz500
        ? "4 ms stationary-target snap"
        : "original immediate low-speed snap";

    public static string Detail(Cz1Cadence cadence) => cadence == Cz1Cadence.Hz500
        ? "500 Hz（2 ms 输出机会 / 2 ms 步长 · 4 ms 目标静止吸附）"
        : "250 Hz（4 ms 输出机会 / 4 ms 步长 · 原版 C-Z1）";
}
