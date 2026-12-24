namespace Rightpad.Receiver;

internal enum MotionProfile : byte { Normal = 0, Cinematic = 1, ReducedInertia = 2, SteadyFollow = 3, SmoothBrake = 4 }

// The additional profiles are local only. Wire type 7 still accepts just 0/1.
internal static class MotionProfiles
{
    public static bool IsLake(this MotionProfile profile) =>
        profile is MotionProfile.ReducedInertia or MotionProfile.SteadyFollow;
    public static string Code(this MotionProfile profile) => profile switch
    {
        MotionProfile.Cinematic => "C",
        MotionProfile.ReducedInertia => "01",
        MotionProfile.SteadyFollow => "03",
        MotionProfile.SmoothBrake => "SmoothBrake",
        _ => "M"
    };
}

internal readonly record struct MotionProfilePacket(ulong SenderRunId, uint Sequence, MotionProfile Profile);
