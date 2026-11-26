namespace Rightpad.Receiver;

internal enum MotionMode
{
    RAW, RESAMPLED_250HZ, RESAMPLED_250HZ_BOXCAR_4MS, RESAMPLED_250HZ_BOXCAR_8MS,
    RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5, RESAMPLED_250HZ_FINITE_CRITICAL_K35_R4,
    RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE,
    RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE,
    RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE, M_R1
}

internal static class MotionModes
{
    public const MotionMode ProductionMode = MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE;
    public static int PeriodMs(MotionMode mode) => mode switch
    {
        MotionMode.RAW => 0,
        MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE => 2,
        MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE or MotionMode.M_R1 => 1,
        _ when Enum.IsDefined(mode) => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
    public static bool UsesCanonicalQuantizer(MotionMode mode) => IsFiniteCritical(mode) || mode == MotionMode.M_R1;
    public static bool SupportsProfiles(MotionMode mode) => mode is ProductionMode or MotionMode.M_R1;
    public static bool WaitsForPlayout(MotionMode mode) => IsEarnedSettle(mode) || mode == MotionMode.M_R1;
    public static bool KeepsCausalHistory(MotionMode mode) => UsesCanonicalQuantizer(mode) || BoxcarWindowMs(mode) != 0;
    public static int ReconstructionDelayMs(MotionMode mode) => mode == MotionMode.RAW ? 0 : SupportsProfiles(mode) ? 8 : 12;
    public const string Mr1Algorithm = "M-R1 · Reconstruction 8 ms · Direct reconstructed position / No position filter · Q0-C · 1 ms / 1000 Hz opportunities · Reconstruction-completion / No glide";
    public static string QuantizerName(MotionMode mode) => UsesCanonicalQuantizer(mode) ? "Q0C" : "Q0I";
    public static int BoxcarWindowMs(MotionMode mode) => mode switch
    {
        MotionMode.RAW or MotionMode.M_R1 or MotionMode.RESAMPLED_250HZ or
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5 or MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K35_R4 or
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE or
        MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE or
        MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE => 0,
        MotionMode.RESAMPLED_250HZ_BOXCAR_4MS => 4,
        MotionMode.RESAMPLED_250HZ_BOXCAR_8MS => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
    public static bool IsFiniteCritical(MotionMode mode) => mode is
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5 or MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K35_R4 or
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE or
        MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE or
        MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE;
    public static bool IsEarnedSettle(MotionMode mode) => mode is
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE or
        MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE or
        MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE;
    public static (int TauMs, int SupportMs, double Normalization) FiniteCriticalParameters(MotionMode mode)
    {
        (int tau, int support) = mode switch
        {
            MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5 or MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE or
            MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE or MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE => (24, 120),
            MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K35_R4 => (35, 140),
            _ => (0, 0)
        };
        double r = tau == 0 ? 0 : support / (double)tau;
        return (tau, support, tau == 0 ? 0 : 1 - Math.Exp(-r) * (1 + r));
    }

    public static MotionConfiguration FixedConfiguration(MotionMode mode)
    {
        // M-R1 retains the bounded history recorder only; these are not shaping parameters.
        var kernel = FiniteCriticalParameters(mode == MotionMode.M_R1 ? ProductionMode : mode);
        return new(mode, kernel.TauMs, kernel.SupportMs);
    }
}

// Immutable configuration captured once at Receiver run construction. Development modes use
// their fixed mode parameters; only the ordinary production path substitutes saved Tau/Support.
internal readonly record struct MotionConfiguration(MotionMode Mode, int FiniteCriticalTauMs, int FiniteCriticalSupportMs)
{
    public int PeriodMs => MotionModes.PeriodMs(Mode);
    public bool IsFiniteCritical => MotionModes.IsFiniteCritical(Mode);
    public bool IsEarnedSettle => MotionModes.IsEarnedSettle(Mode);
    public bool IsDirectReconstruction => Mode == MotionMode.M_R1;
    public bool UsesCanonicalQuantizer => MotionModes.UsesCanonicalQuantizer(Mode);
    public bool SupportsProfiles => MotionModes.SupportsProfiles(Mode);
    public bool WaitsForPlayout => MotionModes.WaitsForPlayout(Mode);
    public bool KeepsCausalHistory => MotionModes.KeepsCausalHistory(Mode);
    public double KernelNormalization
    {
        get
        {
            if (!IsFiniteCritical) return 0;
            double r = FiniteCriticalSupportMs / (double)FiniteCriticalTauMs;
            return 1 - Math.Exp(-r) * (1 + r);
        }
    }

    public static MotionConfiguration Product(RuntimeSettings settings) =>
        new(MotionModes.ProductionMode, settings.SmoothingTauMs, settings.SmoothingSupportMs);
}

// Shared accepted-input boundary; RAW's calculations and lifecycle remain in its original class.
internal interface ITouchMotion
{
    uint? ActiveSessionId { get; }
    long ProcessedMotionSamples { get; }
    long IgnoredSessionPackets { get; }
    long OutputEvents { get; }
    long LastOutputAtTicks { get; }
    long TotalDx { get; }
    long TotalDy { get; }
    // Called on the receive loop. A motion engine with a separate writer must snapshot both axes together.
    (long X, long Y) SubmittedDisplacement() => (TotalDx, TotalDy);
    void Process(TouchPacket packet);
    void Process(TouchPacket packet, double sensitivityX, double sensitivityY);
    void Reset();
    void ProcessAt(TouchPacket packet, long receivedAt, RuntimeSettings? settings)
    {
        if (settings is null) Process(packet);
        else Process(packet, settings.SensitivityX, settings.SensitivityY);
    }
}
