using System;

namespace Rightpad.Face.Core;

// In-memory identities only. Each run owns a distinct token even if both clocks start at zero.
public sealed class ExampleRunId
{
    internal ExampleRunId() { }
}

public readonly record struct ExampleVersion(ExampleRunId Run, long Capture, long Decision);
public readonly record struct ExampleFrame(ExampleVersion Version, long Number, TimeSpan CapturedAt);

// Synthetic strengths use the same 0..100 scale as the rules. Missing is distinct from zero.
public readonly record struct FaceSignals(double? LeftEye, double? RightEye, double? Brows,
    double? JawLeft, double? JawRight)
{
    public static FaceSignals Natural => new(0, 0, 0, 0, 0);
    private static bool InRange(double? strength) => strength is null or >= 0 and <= 100;
    public bool Valid => InRange(LeftEye) && InRange(RightEye) && InRange(Brows) &&
                         InRange(JawLeft) && InRange(JawRight);
    public bool Available(FaceAction action) => action switch
    {
        FaceAction.LeftEye or FaceAction.RightEye => LeftEye.HasValue && RightEye.HasValue,
        FaceAction.JawLeft or FaceAction.JawRight => JawLeft.HasValue && JawRight.HasValue,
        FaceAction.Brows => Brows.HasValue,
        _ => false
    };
    public double? this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}

public readonly record struct ExampleObservation(
    ExampleFrame Frame, TimeSpan CompletedAt, int? WholeCount, int RegionCount,
    long Track, bool Continuous, FaceSignals Signals, bool Obscured = false)
{
    // Only an explicit temporary gap without evidence of a different person may use grace.
    public bool Valid =>
        (!Obscured || (WholeCount is null && RegionCount == 0)) &&
        RegionCount >= 0 && (WholeCount is null || RegionCount <= WholeCount) &&
        (RegionCount == 0 ? Track == 0 && Signals == default && !Continuous : Track > 0) &&
        Signals.Valid;
}

public sealed record ExampleLimits(TimeSpan Age, TimeSpan Startup, TimeSpan Heartbeat,
                                   TimeSpan Capture, TimeSpan Inference);

public enum ExampleFault
{
    None, StartupTimeout, HeartbeatTimeout, CaptureTimeout, InferenceTimeout,
    WorkerExited, ChannelLost, DeviceDisconnected, DeviceBusy, AccessDenied,
    NoDevice, InvalidModel, IncompatibleProtocol
}
