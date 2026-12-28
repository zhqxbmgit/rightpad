using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Stream;

// Local identities, never deserialized. One run owns one monotonic time origin.
// An operation on an earlier capture or decision must present its ORIGINAL token.
public sealed class StreamRun { internal StreamRun() { } }
public readonly record struct StreamVersion(StreamRun Run, long Capture, long Decision);
public readonly record struct CaptureStamp(StreamVersion Version, long Number, TimeSpan Taken);

public sealed class Inference
{
    internal Inference(CaptureStamp frame, TimeSpan started)
    {
        Frame = frame;
        Started = started;
    }

    public CaptureStamp Frame { get; }
    public TimeSpan Started { get; }
    public long VideoMilliseconds => Frame.Taken.Ticks / TimeSpan.TicksPerMillisecond;
}

// Opaque identity of the uninterrupted candidate displayed at pointer-down.
// An association number on its own must never authorize a click.
public sealed class Candidate { internal Candidate() { } }

// Whole = 2 means at least two. A reliable association is evidence supplied by
// the local tracker, not a face list index, name or persistent identity.
public readonly record struct Scene(int? Whole, int Inside, long Association, bool Continuous,
    FaceSignals Signals, bool Obscured = false)
{
    // A single-track observation can establish continuity but cannot certify a head count.
    public Anchor? Location { get; internal init; }
    public bool Valid =>
        (Whole is null or >= 0 and <= 2) && Inside >= 0 && Inside <= (Whole ?? (Location.HasValue ? 1 : 0)) &&
        (!Obscured || Whole is null) &&
        (Association == 0 ? !Continuous && Signals == default :
            Association > 0 && Inside > 0 && Signals.Valid);

    internal bool Unique => Whole == 1 && Inside == 1 && Association > 0;
}

public readonly record struct Observation(CaptureStamp Frame, TimeSpan Completed,
    TimeSpan Received, TimeSpan Evaluated, Scene Scene);

public enum Admission
{
    Ignored, Invalid, Expired, Observed, TargetLost, Obscured, Applied
}

// A checked integer conversion for two readers of the same verified counter.
// Transport must still establish the shared origin and clock before use.
public readonly record struct StreamClock(long Origin, long Frequency)
{
    public bool TryElapsed(long counter, long frequency, out TimeSpan elapsed)
    {
        elapsed = default;
        if (frequency <= 0 || frequency != Frequency || Origin < 0 || counter < Origin) return false;
        Int128 ticks = (Int128)(counter - Origin) * TimeSpan.TicksPerSecond / frequency;
        if (ticks > long.MaxValue) return false;
        elapsed = TimeSpan.FromTicks((long)ticks);
        return true;
    }
}
