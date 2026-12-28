using System.Diagnostics;
using Rightpad.Face.Core;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Manager;

// V3 has only the numerical fixture capability. It cannot be selected by a peer.
public enum VectorCase
{
    Sequence, Hold, Jump, Cover, Mask, Blink, Stall, Partial, BadValue, MissingFlag,
    BadFrame, Replay, Disconnect, Exit, SlowClose, OldCapability, OldResult, Freeze, BadFlags, Return,
    QuickJump, LateBrow, QuietJaw
}
internal sealed record VectorSource(VectorCase Scenario, FacePlan Plan, SignalProfile Signals,
    PreviewCase? Preview = null, PreviewOptions? Initial = null, bool RequireReconfirmation = false);

public readonly record struct SimulationState(StreamVersion Version, bool Confirmed, Candidate? Candidate,
    bool Paused, bool Calibrating, bool Held, long Changes, StopReason LastStop, TimeSpan? LossUntil,
    bool NeedsConfirmation);

public sealed partial class WorkerRun
{
    private readonly VectorSource? vectors;
    private readonly DeadlineWake? deadline;
    internal bool PreciseDeadline => deadline?.Precise == true;
    private TimeSpan? scheduled;

    // Never poll the UI or wait for a worker to settle an existing contribution.
    private void Schedule()
    {
        if (deadline == null || !stream.Active || stream.NextDeadline is not { } due || scheduled == due) return;
        scheduled = due;
        deadline.Arm(due - Elapsed(Stopwatch.GetTimestamp()));
    }

    private void WakeDeadline(object? unused)
    {
        lock (gate)
        {
            if (!stream.Active) return;
            scheduled = null;
            Advance();
            Schedule();
        }
    }

    public SimulationState? Simulation
    {
        get
        {
            lock (gate)
            {
                if (vectors == null) return null;
                return new(stream.Version, stream.Confirmed, stream.Candidate, stream.Paused, stream.Calibrating,
                    stream.Held, stream.Changes, stream.LastStop, stream.LossUntil, stream.NeedsConfirmation);
            }
        }
    }

    public KeyChange? ReadChange(long sequence)
    {
        lock (gate) return stream.ReadChange(sequence);
    }

    private bool Apply(StreamVersion expected, Func<bool> control)
    {
        lock (gate)
        {
            if (vectors == null || !stream.Active) return false;
            Advance();
            if (!stream.Active || stream.Version != expected || !control()) return false;
            Schedule();
            return true;
        }
    }

    public bool ReleaseAll(StreamVersion expected) => Apply(expected, () => stream.ReleaseAll(expected));
    public bool SetPaused(StreamVersion expected, bool pause) => Apply(expected, () => stream.SetPaused(expected,pause));
    public bool SetCalibration(StreamVersion expected, bool sampling) =>
        Apply(expected, () => stream.SetCalibration(expected,sampling));
    public bool Confirm(StreamVersion expected, Candidate candidate) => Apply(expected, () => pictures == null && stream.Confirm(candidate));
    public bool ChangePlan(StreamVersion expected, FacePlan plan) =>
        Apply(expected, () => stream.Reconfigure(expected,false,plan));
}
