using System.Text.Json.Serialization;

namespace Rightpad.Receiver;

[JsonConverter(typeof(JsonStringEnumConverter<TouchMode>))]
internal enum TouchMode { M_R1, C_Z1, ReducedInertia, SteadyFollow }

internal static class TouchModes
{
    public static bool IsValid(TouchMode mode) => mode is TouchMode.M_R1 or TouchMode.C_Z1 or TouchMode.ReducedInertia or TouchMode.SteadyFollow;
    public static MotionProfile Profile(TouchMode mode) => mode switch
    {
        TouchMode.M_R1 => MotionProfile.Normal,
        TouchMode.C_Z1 => MotionProfile.Cinematic,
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
            _ => TouchMode.M_R1
        };
    public static string Label(TouchMode mode) => mode switch
    {
        TouchMode.ReducedInertia => "01 适度减惯性原版",
        TouchMode.SteadyFollow => "03 稳速跟手",
        TouchMode.C_Z1 => "C — 重量模式 (C-Z1)",
        _ => "M — 直接模式 (M-R1)"
    };
}
