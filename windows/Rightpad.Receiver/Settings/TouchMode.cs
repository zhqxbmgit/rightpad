using System.Text.Json.Serialization;

namespace Rightpad.Receiver;

[JsonConverter(typeof(JsonStringEnumConverter<TouchMode>))]
internal enum TouchMode { M_R1 = 0, C_Z1 = 1, ReducedInertia = 2, SteadyFollow = 3, SmoothBrake = 4 }

internal static class TouchModes
{
    // Historical values still identify archived runs and explicit engine comparisons.
    public static bool IsValid(TouchMode mode) => mode is TouchMode.SmoothBrake or TouchMode.ReducedInertia or TouchMode.SteadyFollow;
    public static MotionProfile Profile(TouchMode mode) => mode switch
    {
        TouchMode.M_R1 => MotionProfile.Normal,
        TouchMode.C_Z1 => MotionProfile.Cinematic,
        TouchMode.SmoothBrake => MotionProfile.SmoothBrake,
        TouchMode.ReducedInertia => MotionProfile.ReducedInertia,
        TouchMode.SteadyFollow => MotionProfile.SteadyFollow,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
    public static TouchMode FromProfile(MotionProfile profile) =>
        profile switch
        {
            MotionProfile.ReducedInertia => TouchMode.ReducedInertia,
            MotionProfile.SteadyFollow => TouchMode.SteadyFollow,
            MotionProfile.Cinematic => TouchMode.C_Z1,
            MotionProfile.SmoothBrake => TouchMode.SmoothBrake,
            _ => TouchMode.M_R1
        };
    public static string Label(TouchMode mode) => mode switch
    {
        TouchMode.ReducedInertia => "01 适度减惯性原版",
        TouchMode.SteadyFollow => "03 稳速跟手",
        TouchMode.C_Z1 => "C — 重量模式 (C-Z1)",
        TouchMode.SmoothBrake => "M — 平滑轻刹",
        _ => "M — 直接模式 (M-R1)"
    };
}
