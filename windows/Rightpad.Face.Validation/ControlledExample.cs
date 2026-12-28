using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// Internal feasibility fixture, not a user-facing playback mode. It consumes ticks
// from a controlled source. No manual observation is ever stored as a recipe.
internal sealed record ExamplePattern(FaceAction Action, int Strength, int Companion = 0)
{
    internal bool Valid => Strength is > 0 and <= 100 && Companion is >= 0 and <= 100 &&
        (Action == FaceAction.LeftEye || (Action == FaceAction.Brows && Companion == 0));

    internal FaceSignals Raw => Action == FaceAction.LeftEye
        ? new(Strength, Companion, 0, 0, 0) : new(0, 0, Strength, 0, 0);
}

internal sealed class ProbeId { }
internal enum ProbePhase { None, WaitingForNatural, Playing, Finished, Cancelled, Interrupted }
internal readonly record struct ProbeState(ProbeId? Id, ProbePhase Phase, bool Trial,
    RoundId? Round, int Admitted, int Skipped);

internal sealed partial class ValidationWorkspace
{
    internal bool CanProbe => Exit == ExitState.Open && Pending == null &&
        sampling == null && CanSaveSettings && Available(Draft.Capture.Device);

    internal ProbeId? BeginProbe(ExamplePattern pattern) =>
        CanProbe ? Simulation?.BeginProbe(this, pattern) : null;

    internal ProbeId? TryReplay(ProbeId source, ActionRule next) =>
        CanProbe ? Simulation?.TryReplay(this, source, next) : null;

    // Called synchronously by the workspace owner inside the simulation command.
    // No storage, UI or external callback is involved.
    internal (long Draft, long Saved) ProbeRevision => (draftRevision, baseline.Revision);

    internal bool TryPublishTrial(ExampleSession session, ObservationRound result, long rest,
        TrialSettings next)
    {
        if (next.InvalidField != null || next != Draft.WithRule(result.Action, next.Plan[result.Action]) ||
            !session.TryTrial(result, rest, next.Plan with { Only = scope })) return false;
        Draft = next;
        draftRevision++;
        return true;
    }
}

internal sealed partial class ScheduledSimulation
{
    private sealed class Probe(ExamplePattern pattern, ValidationWorkspace owner,
        ExampleSession session)
    {
        internal readonly ExamplePattern Pattern = pattern;
        internal readonly TrialSettings Settings = owner.Draft;
        internal readonly (long Draft, long Saved) Revision = owner.ProbeRevision;
        internal readonly CalibrationSet Calibration = owner.UsableCalibration;
        internal readonly CalibrationBasis Basis = owner.Basis;
        internal readonly ExampleVersion Version = session.Version;
        internal readonly long Target = session.TargetRevision;
        internal readonly LatestFrame Filter = new();
        internal readonly TimeSpan Boundary = session.Now;
        internal ExampleFrame? Frame = session.LastCapture;
        internal TimeSpan PriorNatural;
        internal long NextNumber;
        internal TimeSpan? Origin;
        internal int Step;
        internal ObservationRound? Result;
        internal long RestRevision;
    }

    private Probe? probe;
    private ProbeState probeState;

    private ProbeId Arm(ValidationWorkspace owner, ExamplePattern pattern, bool trial, ExampleFrame prior)
    {
        probe = new(pattern, owner, session);
        var id = new ProbeId();
        probeState = new(id, ProbePhase.WaitingForNatural, trial, null, 0, 0);
        probe.PriorNatural = prior.CapturedAt;
        probe.NextNumber = prior.Number + 1;
        return id;
    }

    internal ProbeId? BeginProbe(ValidationWorkspace owner, ExamplePattern pattern) => Apply(s =>
    {
        if (practice.Check != null || practice.Playing != null || !ReferenceEquals(owner.Simulation, this) || !owner.CanProbe || !pattern.Valid ||
            probeState.Phase is ProbePhase.WaitingForNatural or ProbePhase.Playing ||
            !s.SafeRest || s.LastInference?.Track != 1 || s.Facts.Current != null ||
            !s.Plan[pattern.Action].Enabled || (s.Plan.Only != null && s.Plan.Only != pattern.Action))
            return null;
        return Arm(owner, pattern, false, s.LastCapture!.Value);
    });

    internal ProbeId? TryReplay(ValidationWorkspace owner, ProbeId source, ActionRule next) => Apply(s =>
    {
        if (practice.Check != null || practice.Playing != null || probe is not { Result: { } result } old || probeState.Phase != ProbePhase.Finished ||
            probeState.Id != source || !ReferenceEquals(owner.Simulation, this) || !owner.CanProbe ||
            old.Revision != owner.ProbeRevision || old.Settings != owner.Draft ||
            old.Calibration != owner.UsableCalibration ||
            old.Basis != owner.Basis || s.LastInference?.Track != 1) return null;
        var settings = owner.Draft.WithRule(old.Pattern.Action, next);
        var prior = s.LastCapture!.Value;
        if (!owner.TryPublishTrial(s, result, old.RestRevision, settings)) return null;
        return Arm(owner, old.Pattern, true, prior);
    });

    // A single source tick is delivered at its actual time. No time advances,
    // heartbeats, backdating or catch-up frames are generated by this command.
    internal bool SupplyProbe(ProbeId id, int step) => Apply(s =>
    {
        if (probe is not { Result: null } p || probeState.Id != id || p.Step != step ||
            step < 0 || step >= Offsets.Length || s.Now <= p.Boundary) return false;
        p.Origin ??= s.Now;
        var elapsed = s.Now - p.Origin.Value;
        if (elapsed != TimeSpan.FromMilliseconds(Offsets[step])) return AbortProbe();

        p.Step++;
        long sequence = elapsed.Ticks * p.Settings.Capture.Fps / TimeSpan.TicksPerSecond;
        if (!p.Filter.Take(sequence, s.Now, p.Settings.RecognitionLimit))
        {
            probeState = probeState with { Skipped = probeState.Skipped + 1 };
            if (step == Offsets.Length - 1) return AbortProbe();
            return true;
        }

        var frame = new ExampleFrame(s.Version, p.NextNumber++, s.Now);
        bool final = step == Offsets.Length - 1;
        var raw = step == 0 || final ? FaceSignals.Natural : p.Pattern.Raw;
        var observation = ExampleDevices.Observe(frame, p.Settings.Capture, p.Settings.Area,
            p.Calibration.Scale(raw), false);
        s.Observe(observation, probeState.Round);
        if (s.Facts.Evaluated != frame || !s.Confirmed) return AbortProbe();
        p.Frame = frame;
        probeState = probeState with { Admitted = probeState.Admitted + 1 };
        if (step == 0)
        {
            if (s.BeginSample(p.Pattern.Action) is not { } round) return AbortProbe();
            probeState = probeState with { Phase = ProbePhase.Playing, Round = round };
        }
        if (final && s.Facts.Current is { Contribution: null } pending && !s.FinishSample(pending.Id))
            return AbortProbe();
        return true;
    });

    // Rest, five opportunities (0..195 ms), rest. Filtering may remove points.
    private static readonly int[] Offsets = [0, 100, 150, 200, 250, 295, 395];

    private void SettleProbe()
    {
        if (probe is not { } p) return;
        if (!session.Active || !session.Confirmed || p.Version != session.Version ||
            (p.Step == 0 && session.Now - p.PriorNatural > session.Plan.MaxSampleGap) ||
            p.Target != session.TargetRevision || (p.Result == null && p.Frame != session.LastCapture) ||
            (p.Result != null && session.RestRevision != p.RestRevision))
        {
            AbortProbe();
            return;
        }
        if (p.Result != null || probeState.Round is not { } id || session.Facts.Current?.Id == id) return;
        if (p.Step != Offsets.Length || session.Facts.Last is not { } last || last.Id != id ||
            last.Result is not (RoundResult.Completed or RoundResult.NotTriggered))
        {
            AbortProbe();
            return;
        }
        p.Result = last;
        p.RestRevision = session.RestRevision;
        probeState = probeState with { Phase = ProbePhase.Finished };
    }

    internal bool CancelProbe(ProbeId id) => Apply(s =>
    {
        if (probe == null || probeState.Id != id || probe.Result != null) return false;
        AbortProbe();
        probeState = probeState with { Phase = ProbePhase.Cancelled };
        return true;
    });

    internal void InvalidateProbe() => Apply(_ =>
    {
        anchor = null;
        InterruptCheck("帧率变化，检查中断");
        if (practice.Playing != null) StopPractice();
        return AbortProbe();
    });

    private bool AbortProbe()
    {
        if (probe == null) return false;
        if (probeState.Round is { } id) session.EndObservation(id, cancel: true);
        probe = null;
        probeState = probeState with { Phase = ProbePhase.Interrupted };
        return false;
    }
}
