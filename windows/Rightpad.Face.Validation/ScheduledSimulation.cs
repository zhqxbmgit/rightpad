using System;
using System.Threading;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// A render reads one instant, even if a deadline expires halfway through painting.
internal readonly record struct SimulationSnapshot(ExampleVersion Version, bool Active, bool Held,
    ExampleFault Fault, TimeSpan Now, TimeSpan? Next, SimulationMode Mode, bool Confirmed, int Conflicts,
    FacePlan Plan, ExampleObservation? Observation, ExampleFrame? Candidate, ActionStatus LeftEye, ActionStatus RightEye,
    ActionStatus Brows, ActionStatus JawLeft, ActionStatus JawRight, long TargetRevision,
    DecisionFacts Facts, ProbeState Probe, PracticeStatus Practice, bool PracticeReady, bool TrialReady = false,
    bool SafeRest = false)
{
    internal ActionStatus this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}

// Drives the same artificial observations as the manual harness, using elapsed local time.
// Never call the UI or user code under the lock. A wakeup only rechecks live deadlines.
internal sealed partial class ScheduledSimulation : IDisposable
{
    private readonly object gate = new();
    private readonly ExampleSession session;
    private readonly TimeProvider clock;
    private readonly long origin;
    private readonly ITimer timer;
    private bool disposed;

    internal ScheduledSimulation(ExampleLimits limits, FacePlan plan, TimeProvider? timeProvider = null)
    {
        clock = timeProvider ?? TimeProvider.System;
        session = new(limits, plan);
        origin = clock.GetTimestamp();
        timer = clock.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        lock (gate) Schedule();
    }

    internal TimeSpan Elapsed => clock.GetElapsedTime(origin);

    // Reading a snapshot never advances the clock. Expiry must work without a reader.
    internal SimulationSnapshot Snapshot
    {
        get
        {
            lock (gate) return new(session.Version, session.Active, session.IsHeld, session.Fault,
                session.Now, session.NextDeadline, session.Mode, session.Confirmed, session.Conflicts,
                session.Plan, session.LastInference, session.Candidate, session.Status(FaceAction.LeftEye),
                session.Status(FaceAction.RightEye), session.Status(FaceAction.Brows),
                session.Status(FaceAction.JawLeft), session.Status(FaceAction.JawRight), session.TargetRevision,
                session.Facts, probeState, practice, session.ReadyForPractice,
                offered != null && ReferenceEquals(practice.VisibleLast,offered) &&
                anchor != null && savedAtEnd == baselineEpoch && session.CanTrial(anchor,settledRest),
                session.SafeRest);
        }
    }

    private void Schedule()
    {
        var wait = session.NextDeadline is { } due
            ? TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling((due - Elapsed).TotalMilliseconds), 1, int.MaxValue))
            : Timeout.InfiniteTimeSpan;
        timer.Change(wait, Timeout.InfiniteTimeSpan);
    }

    private void Wake(object? state)
    {
        lock (gate)
        {
            if (disposed) return;
            session.AdvanceTo(Elapsed);
            SettleProbe();
            SettlePractice();
            Schedule();
        }
    }

    private T Apply<T>(Func<ExampleSession, T> command)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            session.AdvanceTo(Elapsed);
            SettleProbe();
            SettlePractice();
            var result = command(session);
            SettleProbe();
            SettlePractice();
            Schedule();
            return result;
        }
    }

    internal bool Heartbeat(ExampleVersion version, TimeSpan at) => Apply(s => s.Heartbeat(version, at));
    internal bool Capture(ExampleFrame frame) => Apply(s => s.Capture(frame));
    internal HoldChange Observe(ExampleObservation observation) => Apply(s => s.Observe(observation));
    internal bool Confirm(ExampleFrame frame) => Apply(s => s.ConfirmExample(frame));
    internal RoundId? BeginObservation(ExampleVersion version, long target, long previous, FaceAction action) =>
        Apply(s => practice.Check != null || practice.Playing != null || probeState.Phase is ProbePhase.WaitingForNatural or ProbePhase.Playing
            ? null : s.BeginObservation(version, target, previous, action));
    internal bool EndObservation(RoundId id, bool cancel) => Apply(s => s.EndObservation(id, cancel));
    internal HoldChange ReleaseAll(ExampleVersion version) => Apply(s => s.ReleaseAll(version));
    internal HoldChange Pause(ExampleVersion version) => Apply(s => s.Pause(version));
    internal HoldChange Resume(ExampleVersion version) => Apply(s => s.Resume(version));
    internal HoldChange Reconfigure(ExampleVersion version, bool captureChanged, FacePlan plan) =>
        Apply(s => s.Reconfigure(version, captureChanged, plan));
    internal HoldChange BeginCalibration(ExampleVersion version) => Apply(s => s.BeginCalibration(version));
    internal HoldChange FinishCalibration(ExampleVersion version) => Apply(s => s.FinishCalibration(version));
    // This is the acceptance instant for a staged calibration. Apply settles
    // due deadlines even if the independent timer has not yet been dispatched.
    internal bool AcceptCalibration(ExampleVersion version, long target) => Apply(s =>
        s.Active && s.Mode == SimulationMode.Paused && s.Version == version && s.TargetRevision == target);
    internal HoldChange Fail(ExampleVersion version, ExampleFault reason) => Apply(s => s.Fail(version, reason));

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            session.End(session.Version);
            SettlePractice();
            probe = null;
            probeState = default;
            timer.Dispose();
        }
    }
}
