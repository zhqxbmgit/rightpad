#if FACE_OUTPUT_CHECK
using System.Diagnostics;

namespace Rightpad.Receiver;

// Per local start. The phone can only invalidate a start, never create or renew
// permission to press a key. No IO, release, dispatcher or endpoint lock on Mode.
internal enum FaceStopReason
{
    None, ModeHold, ModeUnavailable, FocusLost, DesktopLost, TargetClosed,
    TimeLimit, SingleTapComplete, InvalidAction, ConnectionLost, Operator, OutputFault
}

internal sealed class FaceStopSignal : IDisposable
{
    internal const int HoldSeconds = 10;
    private readonly ManualResetEventSlim wake = new();
    private int reason;
    private long seen;
    private long? start;
    internal FaceStopReason Reason => (FaceStopReason)Volatile.Read(ref reason);
    internal bool Stop(FaceStopReason cause)
    {
        if (cause == FaceStopReason.None || Interlocked.CompareExchange(ref reason, (int)cause, 0) != 0) return false;
        try { wake.Set(); } catch (ObjectDisposedException) { }
        return true;
    }

    // Called only under ModeSession.gate. 'seen' advances solely with admitted
    // edges or their valid lease renewals. A maintenance tick is not a renewal.
    internal void Observe(long accepted, bool touching)
    {
        if (Reason != FaceStopReason.None) return;
        if (accepted < seen) { Stop(FaceStopReason.ModeUnavailable); return; }
        Volatile.Write(ref seen, accepted);
        if (start is long since && accepted - since >= Stopwatch.Frequency * HoldSeconds)
            Stop(FaceStopReason.ModeHold);
        if (!touching) start = null;
        else start ??= accepted;
    }

    internal bool Ready(long now)
    {
        long last = Volatile.Read(ref seen);
        if (now >= last && Stopwatch.GetElapsedTime(last, now) >= ModeSession.Lease)
            Stop(FaceStopReason.ModeUnavailable);
        return Reason == FaceStopReason.None;
    }

    internal void Wait(int ms) => wake.Wait(ms);
    public void Dispose() => wake.Dispose();
}

internal sealed partial class ModeSession
{
    private FaceStopSignal? faceStop;

    internal bool WatchFace(FaceStopSignal next, long now)
    {
        lock (gate)
        {
            if (PhonesOnly || TrialOnly && (beginTap == null || issued || faulted || TrialBusy || PhoneModifierHeld ||
                !ReferenceEquals(settings.Current, phoneSnapshot)) ||
                faceStop != null || stopped || !presence.Connected || !armed || touching || held ||
                error != null || now < seen || Stopwatch.GetElapsedTime(seen, now) >= Lease) return false;
            faceStop = next;
            next.Observe(seen, false);
            return true;
        }
    }

    internal void ForgetFace(FaceStopSignal old)
    {
        lock (gate) { if (faceStop == old) faceStop = null; }
    }
}
#endif
