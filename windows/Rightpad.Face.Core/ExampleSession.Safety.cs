using System;

namespace Rightpad.Face.Core;

public enum SimulationMode { Running, Paused, Calibrating }

public sealed partial class ExampleSession
{
    private TimeSpan? clearedAt;

    public SimulationMode Mode { get; private set; }
    public TimeSpan? LossUntil => evaluator.LossUntil;
    public TimeSpan? LeftUntil => evaluator.LeftUntil;
    public TimeSpan? RightUntil => evaluator.RightUntil;
    public int FaceHolders(FaceBinding key) => evaluator.CountHolders(key);

    private HoldChange Evaluate(ExampleObservation observation)
    {
        var change = evaluator.Evaluate(observation.Signals, observation.Obscured,
            observation.Frame.CapturedAt, Now, out bool suppressed, out bool expired);
        if (expired) return ClearOutputs(StopReason.LossTimeout);
        RecordDecision(observation, suppressed);
        return change;
    }

    public TimeSpan? NextDeadline => Active
        ? FaceEvaluator.Earlier(HealthDeadline().Due, evaluator.NextDeadline) : null;

    // Wakeups carry no release command. Re-read current deadlines on every wake, including late ones.
    public HoldChange AdvanceTo(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Now);
        Now = time;
        if (!Active) return HoldChange.None;
        var health = HealthDeadline();
        if (health.Due <= Now) return Stop(health.Fault);

        bool held = IsHeld;
        var reason = evaluator.Settle(Now, RecordTapExpiry);
        if (reason != StopReason.None) ClearOutputs(reason);
        return held && !IsHeld ? HoldChange.Released : HoldChange.None;
    }

    private HoldChange ClearOutputs(StopReason reason, bool clearConflicts = false)
    {
        RecordClear(reason);
        clearedAt = Now;
        return evaluator.Reset(clearConflicts);
    }

    public HoldChange ReleaseAll(ExampleVersion expected) => ReleaseAll(expected, StopReason.ReleasedAll);

    private HoldChange ReleaseAll(ExampleVersion expected, StopReason reason)
    {
        if (!Current(expected)) return HoldChange.Ignored;
        // Invalidate queued decisions without restarting health clocks or dropping a known target.
        Version = Version with { Decision = checked(Version.Decision + 1) };
        versionBoundary = Now;
        candidate = null;
        return ClearOutputs(reason);
    }

    public HoldChange Pause(ExampleVersion expected) =>
        ChangeMode(expected, SimulationMode.Running, SimulationMode.Paused);

    public HoldChange Resume(ExampleVersion expected) =>
        ChangeMode(expected, SimulationMode.Paused, SimulationMode.Running);

    public HoldChange BeginCalibration(ExampleVersion expected) =>
        ChangeMode(expected, Mode, SimulationMode.Calibrating);

    public HoldChange FinishCalibration(ExampleVersion expected) =>
        ChangeMode(expected, SimulationMode.Calibrating, SimulationMode.Paused);

    private HoldChange ChangeMode(ExampleVersion expected, SimulationMode from, SimulationMode to)
    {
        if (!Current(expected) || Mode != from || from == to) return HoldChange.Ignored;
        Mode = to;
        return ReleaseAll(expected, to == SimulationMode.Calibrating ? StopReason.Calibration :
            to == SimulationMode.Running ? StopReason.Resumed : StopReason.Paused);
    }
}
