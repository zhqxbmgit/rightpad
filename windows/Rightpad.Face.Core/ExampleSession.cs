using System;

namespace Rightpad.Face.Core;

// One serialized artificial timeline. No wall clock, background tasks or input backend.
public sealed partial class ExampleSession : IFaceHolders
{
    private readonly ExampleLimits limits;
    private FaceEvaluator evaluator;
    private TimeSpan startedAt;
    private TimeSpan captureProgress;
    private TimeSpan inferenceProgress;
    private long lastFrameNumber;
    private TimeSpan? versionBoundary;
    private TimeSpan? confirmedAt;
    private long track;
    private ExampleFrame? candidate;

    public ExampleSession(ExampleLimits limits, FacePlan? plan = null)
    {
        if (limits.Age <= TimeSpan.Zero || limits.Startup <= TimeSpan.Zero ||
            limits.Heartbeat <= TimeSpan.Zero || limits.Capture <= TimeSpan.Zero ||
            limits.Inference <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(limits));
        this.limits = limits;
        Plan = plan ?? FacePlan.Demo;
        evaluator = new(Plan);
    }

    public ExampleVersion Version { get; private set; } = new(new ExampleRunId(), 1, 1);
    public TimeSpan Now { get; private set; }
    public bool Active { get; private set; } = true;
    public ExampleFault Fault { get; private set; }
    public TimeSpan? LastHeartbeat { get; private set; }
    public ExampleFrame? LastCapture { get; private set; }
    public ExampleObservation? LastInference { get; private set; }
    public bool Confirmed => confirmedAt.HasValue;
    public long TargetRevision { get; private set; }
    public ExampleFrame? Candidate => candidate is { } frame && Now - frame.CapturedAt < limits.Age
        ? frame : null;
    public FacePlan Plan { get; private set; }
    public bool IsHeld => evaluator.IsHeld;
    public FaceAction? LastTriggered => evaluator.Triggered;
    public int Conflicts => evaluator.Conflicts;
    public ActionStatus Status(FaceAction action) => evaluator.Status(action);

    private (TimeSpan Due, ExampleFault Fault) HealthDeadline()
    {
        if (LastHeartbeat is null)
            return (limits.Startup, ExampleFault.StartupTimeout);
        var due = LastHeartbeat.Value + limits.Heartbeat;
        var fault = ExampleFault.HeartbeatTimeout;
        if (captureProgress + limits.Capture < due)
            (due, fault) = (captureProgress + limits.Capture, ExampleFault.CaptureTimeout);
        if (inferenceProgress + limits.Inference < due)
            (due, fault) = (inferenceProgress + limits.Inference, ExampleFault.InferenceTimeout);
        return (due, fault);
    }

    private bool Current(ExampleVersion version) => Active && version == Version;
    private bool Comparable(TimeSpan at) => at >= TimeSpan.Zero && at <= Now &&
        (versionBoundary is null || at > versionBoundary);

    public bool Heartbeat(ExampleVersion version, TimeSpan at)
    {
        if (!Current(version) || !Comparable(at) || at <= LastHeartbeat ||
            Now - at >= limits.Age || Now - at >= limits.Heartbeat) return false;
        if (LastHeartbeat is null)
        {
            if (Now - at >= limits.Capture || Now - at >= limits.Inference) return false;
            startedAt = captureProgress = inferenceProgress = at;
        }
        LastHeartbeat = at;
        return true;
    }

    private bool Newer(ExampleFrame frame) =>
        frame.Number > lastFrameNumber && (LastCapture is null || frame.CapturedAt > captureProgress);

    private bool InSession(ExampleFrame frame) =>
        Current(frame.Version) && LastHeartbeat.HasValue &&
        Comparable(frame.CapturedAt) && frame.CapturedAt >= startedAt;

    // A standalone capture can prove acquisition while inference is stalled.
    public bool Capture(ExampleFrame frame)
    {
        if (!InSession(frame) || !Newer(frame) || Now - frame.CapturedAt >= limits.Age ||
            Now - frame.CapturedAt >= limits.Capture) return false;
        RecordCapture(frame);
        return true;
    }

    private void RecordCapture(ExampleFrame frame)
    {
        LastCapture = frame;
        lastFrameNumber = frame.Number;
        captureProgress = frame.CapturedAt;
        candidate = null;
    }

    public HoldChange Observe(ExampleObservation observation) => Observe(observation, null);

    internal HoldChange Observe(ExampleObservation observation, RoundId? producer)
    {
        if (producer.HasValue && ((producer != controlledRound && producer != practiceRound) ||
            producer != currentRound?.Id))
            return HoldChange.Ignored;
        var frame = observation.Frame;
        if (!InSession(frame) || !observation.Valid ||
            observation.CompletedAt < frame.CapturedAt || observation.CompletedAt > Now ||
            observation.CompletedAt <= LastInference?.CompletedAt ||
            frame.Number <= LastInference?.Frame.Number ||
            (frame != LastCapture && !Newer(frame))) return HoldChange.Ignored;
        if (Now - frame.CapturedAt >= limits.Age || Now - frame.CapturedAt >= limits.Capture ||
            Now - observation.CompletedAt >= limits.Inference) return HoldChange.Expired;

        // Commit both watermarks together only after the entire message is valid.
        RecordCapture(frame);
        LastInference = observation;
        inferenceProgress = observation.CompletedAt;
        if (!Confirmed || (!observation.Obscured && (observation.WholeCount is null ||
            !observation.Continuous || observation.Track != track)))
        {
            var change = ForgetTarget(Confirmed ? StopReason.TargetLost : lastStop);
            if (observation.WholeCount == 1 && observation.RegionCount == 1)
            {
                candidate = frame;
                track = observation.Track;
            }
            return change;
        }
        if (frame.CapturedAt <= confirmedAt || frame.CapturedAt <= clearedAt ||
            Mode != SimulationMode.Running) return HoldChange.Ignored;
        // An unrelated but valid input still drives the normal evaluator. It must
        // never finish an in-flight controlled example on behalf of its source.
        if (currentRound is { } watching && (watching.Id == controlledRound || watching.Id == practiceRound)
            && producer == null)
            Interrupt(StopReason.Incomparable);
        return Evaluate(observation);
    }

    public bool ConfirmExample(ExampleFrame frame)
    {
        if (!Current(frame.Version) || candidate != frame || Now - frame.CapturedAt >= limits.Age)
            return false;
        candidate = null;
        confirmedAt = Now;
        TargetRevision++;
        return true;
    }

    public HoldChange Reconfigure(ExampleVersion expected, bool captureChanged, FacePlan? plan = null)
    {
        if (!Current(expected) || plan is { Valid: false }) return HoldChange.Ignored;
        Version = new(Version.Run, checked(Version.Capture + (captureChanged ? 1 : 0)),
                      checked(Version.Decision + 1));
        versionBoundary = Now;
        // Do not grant extra time to stalled streams when settings change.
        if (captureChanged) lastFrameNumber = 0;
        LastCapture = null;
        LastInference = null;
        var change = ForgetTarget(StopReason.Reconfigured);
        if (plan != null)
        {
            Plan = plan;
            evaluator = new(plan);
        }
        return change;
    }

    public HoldChange Fail(ExampleVersion expected, ExampleFault error)
    {
        if (!Current(expected) || error is < ExampleFault.WorkerExited or > ExampleFault.IncompatibleProtocol)
            return HoldChange.Ignored;
        return Stop(error);
    }

    public HoldChange End(ExampleVersion expected) =>
        Current(expected) ? Stop(ExampleFault.None) : HoldChange.Ignored;

    private HoldChange Stop(ExampleFault error)
    {
        Active = false;
        Fault = error;
        LastHeartbeat = null;
        LastCapture = null;
        LastInference = null;
        return ForgetTarget(error == ExampleFault.None ? StopReason.Closed : StopReason.Fault);
    }

    private HoldChange ForgetTarget(StopReason reason)
    {
        if (Confirmed) TargetRevision++;
        candidate = null;
        track = 0;
        confirmedAt = null;
        return ClearOutputs(reason, clearConflicts: true);
    }
}
