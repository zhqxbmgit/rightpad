using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Stream;

// Serialized reference model. The caller advances the manager clock before
// each batch, processing stop/configuration commands before matching results.
// Only frame metadata is queued. No image, worker, clock reader or output.
public sealed partial class StreamSession
{
    private readonly ExampleLimits limits;
    private readonly TimeSpan continuity;
    private TimeSpan readyAt, captureProgress, inferenceProgress;
    private TimeSpan? boundary, lastSeen, confirmedAt;
    private long association;
    private long lastVideoMs = -1;
    private int restMask;

    public StreamSession(ExampleLimits limits, TimeSpan continuity, FacePlan plan)
    {
        if (limits.Age <= TimeSpan.Zero || limits.Startup <= TimeSpan.Zero ||
            limits.Heartbeat <= TimeSpan.Zero || limits.Capture <= TimeSpan.Zero ||
            limits.Inference <= TimeSpan.Zero || continuity <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(limits));
        if (!plan.Valid) throw new ArgumentException("Invalid plan", nameof(plan));
        this.limits = limits;
        this.continuity = continuity;
        Plan = plan;
    }

    public StreamVersion Version { get; private set; } = new(new StreamRun(), 1, 1);
    public FacePlan Plan { get; private set; }
    public TimeSpan Now { get; private set; }
    public bool Active { get; private set; } = true;
    public bool Paused { get; private set; }
    public ExampleFault Fault { get; private set; }
    public TimeSpan? LastHeartbeat { get; private set; }
    public CaptureStamp? LastCapture { get; private set; }
    public CaptureStamp? Waiting { get; private set; }
    public Inference? Running { get; private set; }
    public Observation? LastInference { get; private set; }
    public Observation? LastApplied { get; private set; }
    public long Replaced { get; private set; }
    public Candidate? Candidate { get; private set; }
    public bool Confirmed => confirmedAt.HasValue;
    public long TargetRevision { get; private set; }

    // Startup ends only at model readiness, not at transport connect.
    public bool Ready(StreamVersion expected, TimeSpan at)
    {
        // Ready describes this worker, not an action. A local decision fence
        // may have advanced while the already-sent handshake was in transit.
        if (!Current(expected) || LastHeartbeat != null || !InTime(at) ||
            Now - at >= limits.Heartbeat || Now - at >= limits.Capture ||
            Now - at >= limits.Inference) return false;
        LastHeartbeat = readyAt = captureProgress = inferenceProgress = at;
        return true;
    }

    public bool Heartbeat(StreamVersion expected, TimeSpan at)
    {
        if (!Current(expected) || LastHeartbeat is not { } last || at <= last ||
            !Fresh(at) || Now - at >= limits.Heartbeat) return false;
        LastHeartbeat = at;
        return true;
    }

    private bool Current(StreamVersion expected) => Active && Version == expected;
    public bool BehindDecision(TimeSpan at) => boundary is { } cut && at <= cut;
    private bool InTime(TimeSpan at) => at >= TimeSpan.Zero && at <= Now && Now - at < limits.Age;
    private bool Fresh(TimeSpan at) => InTime(at) && !BehindDecision(at);

    public bool Capture(CaptureStamp frame)
    {
        if (!Current(frame.Version) || LastHeartbeat == null || !Fresh(frame.Taken) ||
            frame.Number <= 0 || frame.Taken < readyAt || Now - frame.Taken >= limits.Capture ||
            (LastCapture is { } last && (frame.Number <= last.Number || frame.Taken <= last.Taken)))
            return false;

        if (Waiting != null) Replaced++;
        Waiting = LastCapture = frame;
        captureProgress = frame.Taken;
        return true;
    }

    public Inference? StartLatest()
    {
        if (Running != null || Waiting is not { } frame) return null;
        Waiting = null;
        if (!Fresh(frame.Taken)) return null;
        var work = new Inference(frame, Now);
        // VIDEO cannot represent two samples in one millisecond. Never invent time.
        if (work.VideoMilliseconds <= lastVideoMs) return null;
        lastVideoMs = work.VideoMilliseconds;
        return Running = work;
    }

    public Admission Complete(Inference work, TimeSpan completed, TimeSpan received, Scene scene)
    {
        if (profile != null) return Admission.Ignored;
        return Admit(work, completed, received, scene);
    }

    private Admission Admit(Inference work, TimeSpan completed, TimeSpan received, Scene scene)
    {
        // Only the original dispatch may consume the slot. No completed result
        // is replaced by a later capture or silently coalesced with another.
        if (Running == null || work != Running) return Admission.Ignored;
        Running = null;
        var frame = work.Frame;
        if (!Current(frame.Version))
        {
            // The exact job draining across pause/clear may disprove the SAME
            // surviving target. It cannot confirm, apply, or advance any clock.
            // Reconfiguration already forgot the target. While this slot is
            // occupied there can be no later result and no new confirmation.
            if (Confirmed && (!scene.Valid || !KeepsTarget(scene, frame.Taken)))
            {
                ForgetTarget();
                return Admission.TargetLost;
            }
            return Admission.Ignored;
        }
        if (!scene.Valid || completed < work.Started || received < completed || received > Now ||
            (LastInference is { } prior && (completed <= prior.Completed || frame.Number <= prior.Frame.Number)))
        {
            ForgetTarget();
            return Admission.Invalid;
        }
        if (!Fresh(frame.Taken) || Now - completed >= limits.Inference)
        {
            ForgetTarget();
            return Admission.Expired;
        }
        var result = new Observation(frame, completed, received, Now, scene);
        LastInference = result;
        // Keep ordering evidence, but a late single-person result must never
        // keep a stalled recognizer alive or provide positive action evidence.
        bool late = profile != null && Now - frame.Taken > Plan.MaxSampleGap;
        if (!late) inferenceProgress = completed;
        return Apply(result, late);
    }

    private bool KeepsTarget(Scene scene, TimeSpan taken)
    {
        // Single-person evidence is mandatory through the end of the click.
        // Only a later bystander can coexist with a reliable original track.
        if (taken <= confirmedAt && !Eligible(scene)) return false;
        return scene.Obscured || (scene.Continuous && scene.Association == association);
    }

    private Admission Apply(Observation result, bool late)
    {
        var scene = result.Scene;
        var taken = result.Frame.Taken;
        // A valid inference can be too old for identity even though it still
        // proves progress. Reject here, without waiting for another timer tick.
        if (Now - taken >= TargetLifetime)
        {
            bool lost = Confirmed;
            ForgetTarget();
            return lost ? Admission.TargetLost : Admission.Observed;
        }
        if (Confirmed)
        {
            if (!KeepsTarget(scene, taken))
            {
                ForgetTarget();
                return Admission.TargetLost;
            }
            if (scene.Obscured || late)
            {
                // Negative evidence still wins above. Missing action evidence
                // cannot create rest or cancel/extend a running loss deadline.
                LastApplied = null;
                restMask = 0;
                if (!Paused) Decide(default, scene.Obscured, taken);
                return scene.Obscured ? Admission.Obscured : Admission.Observed;
            }
            anchor = scene.Location;
            lastSeen = taken;
            // Even frames captured before the click can BREAK continuity.
            // They can never authorize a new decision.
            if (Paused || taken <= confirmedAt) return Admission.Observed;
            if (LastApplied is { } prior && taken - prior.Frame.Taken > Plan.MaxSampleGap)
                restMask = 0;
            LastApplied = result;
            RecordRest(scene.Signals);
            Decide(scene.Signals, false, taken);
            return Admission.Applied;
        }

        if (!Eligible(scene) || late || Calibrating || (Paused && profile == null))
            ForgetTarget();
        else
        {
            if (profile != null)
                TrackCandidate(scene, taken);
            else if (Candidate == null || !scene.Continuous || scene.Association != association)
                Candidate = new Candidate();
            lastSeen = taken;
            association = scene.Association;
            if (profile != null && !Paused && !NeedsConfirmation && Candidate is { } initial) Confirm(initial);
        }
        return Admission.Observed;
    }

    public bool Confirm(Candidate displayed)
    {
        if (Candidate == null || displayed != Candidate ||
            (profile != null && Now - lastSeen > Plan.MaxSampleGap)) return false;
        Candidate = null;
        NeedsConfirmation = false;
        confirmedAt = Now;
        TargetRevision++;
        return true;
    }

    // Per-action evidence since confirmation/clear. This does not trigger,
    // classify gestures or override the evaluator's own rearming rules.
    private void RecordRest(FaceSignals signals)
    {
        for (int i = 0; i < 5; i++)
        {
            var action = (FaceAction)i;
            if (!signals.Available(action)) restMask &= ~(1 << i);
            else if (signals[action] <= Plan[action].Release) restMask |= 1 << i;
        }
    }

    public bool HasFreshRest(FaceAction action) =>
        LastApplied is { } last && Now - last.Frame.Taken <= Plan.MaxSampleGap &&
        action is >= FaceAction.LeftEye and <= FaceAction.JawRight && (restMask & (1 << (int)action)) != 0;

    private void ForgetTarget(StopReason reason = StopReason.TargetLost)
    {
        ClearActions(reason);
        if (Confirmed)
        {
            if (profile != null) NeedsConfirmation = true;
            TargetRevision++;
        }
        anchor = null;
        stable = 0;
        Candidate = null;
        association = 0;
        lastSeen = confirmedAt = null;
        LastApplied = null;
        restMask = 0;
    }

    public bool Reconfigure(StreamVersion expected, bool captureChanged, FacePlan next)
    {
        if (!Current(expected) || !next.Valid || (profile != null && captureChanged)) return false;
        ForgetTarget(StopReason.Reconfigured);
        Plan = next;
        if (actions != null) actions = new FaceEvaluator(next);
        if (captureChanged)
        {
            Version = Version with { Capture = checked(Version.Capture + 1) };
            LastCapture = null;
        }
        Fence();
        return true;
    }

    public bool SetPaused(StreamVersion expected, bool pause)
    {
        if (!Current(expected) || Calibrating || Paused == pause || (!pause && NeedsConfirmation)) return false;
        ClearActions(pause ? StopReason.Paused : StopReason.Resumed);
        Paused = pause;
        Fence();
        return true;
    }

    public bool ReleaseAll(StreamVersion expected)
    {
        if (!Current(expected)) return false;
        ClearActions(StopReason.ReleasedAll);
        Fence();
        return true;
    }

    private void Fence()
    {
        Version = Version with { Decision = checked(Version.Decision + 1) };
        boundary = Now;
        // Drain the old in-flight slot before another start. Never relabel it.
        Waiting = null;
        LastApplied = LastInference = null;
        restMask = 0;
        if (!Confirmed) ForgetTarget(LastStop);
    }

    private (TimeSpan Due, ExampleFault Fault) Health()
    {
        if (LastHeartbeat is not { } beat) return (limits.Startup, ExampleFault.StartupTimeout);
        var due = beat + limits.Heartbeat;
        var fault = ExampleFault.HeartbeatTimeout;
        if (captureProgress + limits.Capture < due)
            (due, fault) = (captureProgress + limits.Capture, ExampleFault.CaptureTimeout);
        if (inferenceProgress + limits.Inference < due)
            (due, fault) = (inferenceProgress + limits.Inference, ExampleFault.InferenceTimeout);
        return (due, fault);
    }

    private TimeSpan TargetLifetime => continuity < limits.Age ? continuity : limits.Age;
    public TimeSpan? NextDeadline => !Active ? null : FaceEvaluator.Earlier(actions?.NextDeadline,
        lastSeen is { } seen && seen + TargetLifetime < Health().Due ? seen + TargetLifetime : Health().Due);

    public void AdvanceTo(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Now);
        Now = time;
        if (!Active) return;
        var health = Health();
        if (Now >= health.Due) Stop(Version.Run, health.Fault);
        else if (Now - lastSeen >= TargetLifetime) ForgetTarget();
        else if (profile != null && !Confirmed && Now - lastSeen > Plan.MaxSampleGap)
        {
            // A pointer-down on a stale preview must not survive a stalled source.
            Candidate = null;
            stable = 0;
        }
        else if (actions != null)
        {
            var reason = actions.Settle(Now, ExpireTap);
            if (reason != StopReason.None) Protect(reason);
        }
    }

    // A real process failure belongs to the run, even after an edit or pause.
    public bool Stop(StreamRun owner, ExampleFault fault = ExampleFault.None)
    {
        if (!Active || Version.Run != owner) return false;
        Active = false;
        Fault = fault;
        ForgetTarget(fault == ExampleFault.None ? StopReason.Closed : StopReason.Fault);
        Waiting = LastCapture = null;
        LastInference = null;
        Running = null;
        LastHeartbeat = null;
        return true;
    }
}
