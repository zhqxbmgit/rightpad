using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Stream;

// A pulse can begin and end between two paints. Sequence numbers detect overwritten
// events. This bounded diagnostic view is never a dispatch queue.
public readonly record struct KeyChange(long Sequence, StreamVersion Version, long Holder,
    FaceAction Action, FaceBinding Key, bool Down, TimeSpan At, StopReason Reason, int Remaining, TimeSpan ProcessedAt);

public sealed partial class StreamSession : IFaceHolders
{
    private FaceEvaluator? actions;
    private readonly long[] owners = new long[5];
    private readonly KeyChange[] history = new KeyChange[64];
    public long Changes { get; private set; }
    public StopReason LastStop { get; private set; }
    public bool Calibrating { get; private set; }
    public bool Held => actions?.IsHeld == true;
    public TimeSpan? LossUntil => actions?.LossUntil;
    public TimeSpan? LeftUntil => actions?.LeftUntil;
    public TimeSpan? RightUntil => actions?.RightUntil;
    public int Conflicts => actions?.Conflicts ?? 0;
    public int FaceHolders(FaceBinding key) => actions?.CountHolders(key) ?? 0;
    public ActionStatus Status(FaceAction action) => actions?.Status(action)
        ?? throw new InvalidOperationException("This source cannot simulate keys");

    public KeyChange? ReadChange(long sequence) =>
        sequence > 0 && sequence <= Changes && Changes - sequence < history.Length
            ? history[sequence % history.Length] : null;

    private void Publish(TimeSpan at, StopReason reason = StopReason.None)
    {
        if (actions == null) return;
        for (int i = 0; i < owners.Length; i++)
        {
            var action = (FaceAction)i;
            var status = actions.Status(action);
            if (status.Contributing == (owners[i] != 0)) continue;
            var key = Plan[action].Binding!.Value;
            long n = checked(++Changes);
            long holder = status.Contributing ? n : owners[i];
            owners[i] = status.Contributing ? n : 0;
            var cause = status.Reason == DecisionReason.BothEyes ? StopReason.Classification : reason;
            history[n % history.Length] = new(n, Version, holder, action, key, status.Contributing,
                at, cause, FaceHolders(key), Now);
        }
    }

    private void Decide(FaceSignals signals, bool covered, TimeSpan taken)
    {
        if (actions == null) return;
        actions.Evaluate(signals, covered, taken, Now,
            out _, out bool expired);
        if (expired) Protect(StopReason.LossTimeout);
        else Publish(Now);
    }

    private void ExpireTap(TimeSpan due) => Publish(due);

    private void ClearActions(StopReason reason)
    {
        if (actions == null) return;
        LastStop = reason;
        actions.Reset(reason is StopReason.TargetLost or StopReason.Fault or StopReason.Reconfigured);
        Publish(Now, reason);
    }

    private void Protect(StopReason reason)
    {
        ClearActions(reason);
        // Old samples cannot restore neutral evidence after automatic release.
        Fence();
    }

    public bool SetCalibration(StreamVersion expected, bool sampling)
    {
        if (!Current(expected) || actions == null || Calibrating == sampling) return false;
        Calibrating = sampling;
        Paused = true;
        ClearActions(sampling ? StopReason.Calibration : StopReason.Paused);
        Fence();
        return true;
    }
}
