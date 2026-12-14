using System;

namespace Rightpad.Face.Core;

public enum SimulationMode { Running, Paused, Calibrating }

public sealed partial class ExampleSession
{
    private static readonly FaceBinding Left = new(BindingKind.Mouse, "Left");
    private static readonly FaceBinding Right = new(BindingKind.Mouse, "Right");
    private TimeSpan? clearedAt;

    public SimulationMode Mode { get; private set; }
    public TimeSpan? LossUntil { get; private set; }
    public TimeSpan? LeftUntil { get; private set; }
    public TimeSpan? RightUntil { get; private set; }
    public int FaceHolders(FaceBinding key) => evaluator.CountHolders(key);

    // The first face holder starts a mouse deadline. Phone state is deliberately excluded.
    private TimeSpan? MouseDeadline(FaceBinding key, TimeSpan? current) =>
        FaceHolders(key) == 0 ? null : current ?? Now + TimeSpan.FromSeconds(Plan.Safety.MouseSeconds);

    private void RefreshDeadlines()
    {
        LeftUntil = MouseDeadline(Left, LeftUntil);
        RightUntil = MouseDeadline(Right, RightUntil);
        if (!IsHeld || (LastInference is { Obscured: false } last && !evaluator.LostRequiredSignal(last.Signals)))
            LossUntil = null;
    }

    private HoldChange Evaluate(ExampleObservation observation)
    {
        bool recovering = LossUntil.HasValue;
        bool missing = observation.Obscured || evaluator.LostRequiredSignal(observation.Signals);
        // After expiry there is nothing left to protect. More obscured frames must not
        // keep re-arming a timer or give an unfinished gesture another chance.
        if (missing && IsHeld)
        {
            LossUntil ??= observation.Frame.CapturedAt + TimeSpan.FromMilliseconds(Plan.Safety.LossMs);
            if (LossUntil <= Now) return ClearOutputs();
        }
        else LossUntil = null;

        // Reconcile existing holds on the first reliable frame, never replay a hidden gesture.
        var change = evaluator.Observe(observation.Signals, observation.Frame.CapturedAt, Now,
            suppress: missing || recovering);
        RefreshDeadlines();
        return change;
    }

    private static TimeSpan? Earlier(TimeSpan? a, TimeSpan? b) =>
        a == null || b < a ? b : a;

    private TimeSpan? ProtectionDeadline => Earlier(LossUntil, Earlier(LeftUntil, RightUntil));
    public TimeSpan? NextDeadline => Active
        ? Earlier(HealthDeadline().Due, Earlier(ProtectionDeadline, evaluator.NextTap)) : null;

    // Wakeups carry no release command. Re-read current deadlines on every wake, including late ones.
    public HoldChange AdvanceTo(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Now);
        Now = time;
        if (!Active) return HoldChange.None;
        var health = HealthDeadline();
        if (health.Due <= Now) return Stop(health.Fault);

        bool held = IsHeld;
        while (evaluator.NextTap is { } tap && tap <= Now &&
               (ProtectionDeadline is not { } safety || tap < safety))
        {
            evaluator.AdvanceTo(tap);
            RefreshDeadlines();
        }
        if (ProtectionDeadline <= Now) ClearOutputs();
        return held && !IsHeld ? HoldChange.Released : HoldChange.None;
    }

    private HoldChange ClearOutputs(bool clearConflicts = false)
    {
        clearedAt = Now;
        LossUntil = LeftUntil = RightUntil = null;
        return evaluator.Reset(clearConflicts);
    }

    public HoldChange ReleaseAll(ExampleVersion expected)
    {
        if (!Current(expected)) return HoldChange.Ignored;
        // Invalidate queued decisions without restarting health clocks or dropping a known target.
        Version = Version with { Decision = checked(Version.Decision + 1) };
        versionBoundary = Now;
        candidate = null;
        return ClearOutputs();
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
        return ReleaseAll(expected);
    }
}
