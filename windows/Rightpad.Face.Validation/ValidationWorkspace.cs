using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal enum ExitState { Open, Choose, Closed }
internal enum ExitChoice { Save, Discard, Return }

// Commands and write receipts are serialized by the window owner. The simulation
// has its own timer and never waits for a choice, a store lock or a save receipt.
internal sealed partial class ValidationWorkspace : IDisposable
{
    private readonly MemoryValidationStore store;
    private readonly int model, algorithm;
    private StoredTrial baseline;
    private long draftRevision;
    private ExampleVersion? sampling;
    private long samplingTarget;
    private FaceAction? scope;

    internal ValidationWorkspace(MemoryValidationStore store, int model = 1, int algorithm = 1)
    {
        this.store = store;
        this.model = model;
        this.algorithm = algorithm;
        var image = store.Read();
        LoadProblem = image.Problem;
        baseline = LoadProblem == null ? image : store.LastGood;
        Draft = baseline.Settings;
    }

    internal string? LoadProblem { get; }
    internal TrialSettings Saved => baseline.Settings;
    internal TrialSettings Draft { get; private set; }
    internal bool Dirty => Saved != Draft;
    internal bool CanSaveSettings => LoadProblem == null && ExampleDevices.Supports(Draft.Capture);
    internal TrialChange[] Changes => TrialChange.Compare(Saved, Draft);
    internal CalibrationSet Confirmed => baseline.Calibration;
    internal CalibrationBasis Basis => new(model, algorithm, Draft.Capture, Draft.Area);
    internal CalibrationSet UsableCalibration => Confirmed.CompatibleWith(Basis);
    internal CalibrationSet? Candidate { get; private set; }
    internal PendingSave? Pending { get; private set; }
    internal ScheduledSimulation? Simulation { get; private set; }
    internal ExitState Exit { get; private set; }
    internal bool RequiresConfirmation { get; private set; }
    // Loss belongs to this simulated run, never to the saved request.
    private readonly bool[] disconnected = new bool[3];
    internal bool Available(int id) => id is >= 0 and <= 2 && !disconnected[ExampleDevices.Resolved(id)];
    internal bool HasDisconnected => disconnected[1] || disconnected[2];
    internal void ReconnectExamples() => Array.Clear(disconnected);

    internal ScheduledSimulation StartExample(ExampleLimits limits, FaceAction? only = null, TimeProvider? clock = null)
    {
        if (Exit != ExitState.Open || Simulation != null || !Available(Draft.Capture.Device) ||
            !ExampleDevices.Supports(Draft.Capture))
            throw new InvalidOperationException();
        scope = only;
        RequiresConfirmation = false;
        LatestStep = null;
        return Simulation = new(limits, Draft.Plan with { Only = scope }, clock);
    }

    internal void StopExample()
    {
        Simulation?.Dispose();
        Simulation = null;
        LatestStep = null;
        sampling = null;
        Candidate = null;
    }

    internal bool SetScope(FaceAction? only)
    {
        if (Exit != ExitState.Open || sampling != null || only is < FaceAction.LeftEye or > FaceAction.JawRight)
            return false;
        if (scope == only) return true;
        LatestStep = null;
        scope = only;
        if (Simulation is { } sim)
            sim.Reconfigure(sim.Snapshot.Version, false, Draft.Plan with { Only = only });
        return true;
    }

    internal bool Bind(FaceAction action, FaceBinding? key)
    {
        if (key is { } binding && (!binding.Valid || Draft.Owner(binding, action) != null)) return false;
        var current = Draft.Plan[action];
        return Edit(Draft.WithRule(action, current with { Binding = key, Enabled = key != null && current.Enabled }));
    }

    internal bool Edit(TrialSettings next)
    {
        if (Exit == ExitState.Closed || next.InvalidField != null) return false;
        if (Draft == next) return true;
        bool capture = Draft.Capture != next.Capture || Draft.Area != next.Area;
        if (capture || Draft.Plan != next.Plan)
        {
            if (Pending?.Purpose == SavePurpose.Calibration) return false;
            CancelCalibration();
            if (Simulation is { } sim)
            {
                if (capture) PauseForCapture(sim);
                var prior = sim.Snapshot;
                sim.Reconfigure(prior.Version, capture, next.Plan with { Only = scope });
                // A separate rule edit requires normal target confirmation. Keep only
                // a field undo, never a replay across this configuration boundary.
                if (LatestStep is { } step)
                {
                    var live = sim.Snapshot;
                    LatestStep = !capture && step.Matches(next.Plan[step.Action]) &&
                        prior.Version == step.Version && prior.TargetRevision + (prior.Confirmed ? 0 : 1) == step.Target &&
                        live.Active && !live.Confirmed && live.Plan == next.Plan with { Only = scope }
                        ? step with { Version = live.Version, Target = live.TargetRevision + 1, Recheck = true }
                        : null;
                }
                // Restore and discard may select an earlier, now absent device.
                if (capture && (!Available(next.Capture.Device) || !ExampleDevices.Supports(next.Capture)))
                    sim.Fail(sim.Snapshot.Version, ExampleFault.DeviceDisconnected);
            }
        }
        else if (Draft.RecognitionLimit != next.RecognitionLimit)
        {
            LatestStep = null;
            Simulation?.InvalidateProbe();
        }
        Draft = next;
        draftRevision++;
        return true;
    }

    private void PauseForCapture(ScheduledSimulation sim)
    {
        if (!sim.Snapshot.Active) return;
        sim.Pause(sim.Snapshot.Version);
        RequiresConfirmation = true;
    }

    internal bool TryCapture(TrialSettings request, CaptureOutcome outcome)
    {
        if (request.InvalidField != null || !ExampleDevices.Supports(request.Capture) || !Available(request.Capture.Device) ||
            Pending?.Purpose == SavePurpose.Calibration || Exit != ExitState.Open) return false;
        if (Simulation is not { } sim || !sim.Snapshot.Active || outcome == CaptureOutcome.Success)
            return Edit(request);
        PauseForCapture(sim);
        sim.Reconfigure(sim.Snapshot.Version, true, Draft.Plan with { Only = scope });
        if (outcome == CaptureOutcome.Disconnected)
        {
            disconnected[ExampleDevices.Resolved(Draft.Capture.Device)] = true;
            sim.Fail(sim.Snapshot.Version, ExampleFault.DeviceDisconnected);
        }
        return false;
    }

    internal bool Discard()
    {
        if (Pending != null || !Edit(Saved)) return false;
        LatestStep = null;
        return true;
    }

    internal RestoreResult Restore(TrialChange item)
    {
        if (Pending != null || Exit != ExitState.Open) return RestoreResult.Busy;
        // A stale page must never undo changes made after it was drawn.
        if (item.Saved != Saved || item.Trial != Draft) return RestoreResult.Stale;
        if (item.Field == TrialField.Binding)
        {
            var binding = Saved.Plan[item.Action].Binding;
            if (binding is { } key && Draft.Owner(key, item.Action) != null) return RestoreResult.Occupied;
            bool disable = binding == null && Draft.Plan[item.Action].Enabled;
            if (!Bind(item.Action, binding)) return RestoreResult.Invalid;
            return disable ? RestoreResult.Disabled : RestoreResult.Restored;
        }
        var next = item.Revert();
        if (item.Field == TrialField.Enabled && next.Plan[item.Action] is { Enabled: true, Binding: null })
            return RestoreResult.NeedsBinding;
        return Edit(next) ? RestoreResult.Restored : RestoreResult.Invalid;
    }

    internal ExampleVersion? BeginCalibration()
    {
        if (Exit != ExitState.Open || Pending != null || Simulation is not { } sim ||
            sim.BeginCalibration(sim.Snapshot.Version) == HoldChange.Ignored) return null;
        Candidate = null;
        LatestStep = null;
        var state = sim.Snapshot;
        samplingTarget = state.TargetRevision;
        return sampling = state.Version;
    }

    internal bool CalibrationCurrent => Simulation?.Snapshot is
        { Active: true, Mode: SimulationMode.Calibrating or SimulationMode.Paused } state &&
        state.Version == sampling && state.TargetRevision == samplingTarget;

    internal bool Offer(ExampleVersion version, CalibrationSet patch)
    {
        if (sampling != version || !CalibrationCurrent || Simulation!.Snapshot.Mode != SimulationMode.Calibrating ||
            Pending?.Purpose == SavePurpose.Calibration) return false;
        Candidate = Confirmed.Merge(patch, Basis) == null ? null : patch;
        return Candidate != null;
    }

    internal void CancelCalibration()
    {
        if (Pending is { Purpose: SavePurpose.Calibration } cancelled)
        {
            store.Finish(cancelled, WriteFault.Interrupted);
            Pending = null;
        }
        if (sampling.HasValue && Simulation is { } sim)
            sim.FinishCalibration(sim.Snapshot.Version);
        sampling = null;
        Candidate = null;
    }

    internal SaveResult Save() => Begin(SavePurpose.Settings);
    internal SaveResult ConfirmCalibration() => Begin(SavePurpose.Calibration);

    private SaveResult Begin(SavePurpose purpose)
    {
        if (Exit == ExitState.Closed) return SaveResult.Stale;
        if (Pending != null) return SaveResult.Busy;
        if (!CanSaveSettings) return SaveResult.Invalid;
        var image = baseline with { Revision = baseline.Revision + 1 };
        if (purpose == SavePurpose.Calibration)
        {
            if (!CalibrationCurrent || Candidate == null ||
                Confirmed.Merge(Candidate, Basis) is not { } merged) return SaveResult.Invalid;
            // Freeze the accepted sample before waiting for storage. A failed write can
            // then be retried while paused, without asking for another expression.
            var sim = Simulation!;
            if (sim.Snapshot.Mode == SimulationMode.Calibrating)
            {
                if (sim.FinishCalibration(sampling!.Value) == HoldChange.Ignored) return SaveResult.Stale;
                sampling = sim.Snapshot.Version;
            }
            image = image with { Calibration = merged };
        }
        else
        {
            if (!Dirty) return SaveResult.Unchanged;
            image = image with { Settings = Draft };
        }
        var request = new PendingSave(image, purpose, draftRevision);
        var result = store.Stage(baseline, request);
        if (result == SaveResult.Started) Pending = request;
        return result;
    }

    internal SaveResult Complete(PendingSave request, WriteFault fault = WriteFault.None)
    {
        if (Pending == null || !ReferenceEquals(Pending, request)) return SaveResult.Stale;
        Pending = null;
        bool calibration = request.Purpose == SavePurpose.Calibration;
        bool Accept() => sampling is { } version && Simulation?.AcceptCalibration(version, samplingTarget) == true;
        var result = store.Finish(request, fault, calibration ? Accept : null);
        if (result == SaveResult.Saved)
        {
            baseline = request.Image;
            LatestStep = null;
            Simulation?.BaselineChanged();
        }
        if (calibration && result is SaveResult.Saved or SaveResult.Stale) CancelCalibration();
        if (request.Purpose == SavePurpose.Exit)
        {
            if (result == SaveResult.Saved && draftRevision == request.DraftRevision && !Dirty)
                Dispose();
            else Exit = ExitState.Open;
        }
        return result;
    }

    internal ExitState RequestExit()
    {
        if (Exit == ExitState.Closed || Pending != null) return Exit;
        if (Dirty) Exit = ExitState.Choose;
        else Dispose();
        return Exit;
    }

    internal SaveResult Choose(ExitChoice choice)
    {
        if (Exit != ExitState.Choose) return SaveResult.Stale;
        if (Pending != null) return SaveResult.Busy;
        switch (choice)
        {
            case ExitChoice.Return: Exit = ExitState.Open; break;
            case ExitChoice.Discard: Dispose(); break;
            case ExitChoice.Save:
                if (!Dirty) { Dispose(); break; }
                var result = Begin(SavePurpose.Exit);
                if (result != SaveResult.Started) Exit = ExitState.Open;
                return result;
            default: return SaveResult.Invalid;
        }
        return SaveResult.Unchanged;
    }

    public void Dispose()
    {
        if (Exit == ExitState.Closed) return;
        Exit = ExitState.Closed;
        StopExample();
        if (Pending != null) store.Finish(Pending, WriteFault.Interrupted);
        Pending = null;
        Draft = Saved;
    }
}
