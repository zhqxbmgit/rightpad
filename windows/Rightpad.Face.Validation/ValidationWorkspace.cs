using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal enum ExitState { Open, Choose, Closed }
internal enum ExitChoice { Save, Discard, Return }

// Commands and write receipts are serialized by the window owner. The simulation
// has its own timer and never waits for a choice, a store lock or a save receipt.
internal sealed class ValidationWorkspace : IDisposable
{
    private readonly MemoryValidationStore store;
    private readonly int model, algorithm;
    private StoredTrial baseline;
    private long draftRevision;
    private ExampleVersion? sampling;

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
    internal CalibrationSet Confirmed => baseline.Calibration;
    internal CalibrationBasis Basis => new(model, algorithm, Draft.Capture);
    internal CalibrationSet UsableCalibration => Confirmed.CompatibleWith(Basis);
    internal CalibrationSet? Candidate { get; private set; }
    internal PendingSave? Pending { get; private set; }
    internal ScheduledSimulation? Simulation { get; private set; }
    internal ExitState Exit { get; private set; }

    internal ScheduledSimulation StartExample(ExampleLimits limits)
    {
        if (Exit != ExitState.Open || Simulation != null) throw new InvalidOperationException();
        return Simulation = new(limits, Draft.Plan);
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
                sim.Reconfigure(sim.Snapshot.Version, capture, next.Plan);
        }
        Draft = next;
        draftRevision++;
        return true;
    }

    internal bool Discard() => Pending == null && Edit(Saved);

    internal ExampleVersion? BeginCalibration()
    {
        if (Exit != ExitState.Open || Pending != null || Simulation is not { } sim ||
            sim.BeginCalibration(sim.Snapshot.Version) == HoldChange.Ignored) return null;
        Candidate = null;
        return sampling = sim.Snapshot.Version;
    }

    private bool CalibrationCurrent => Simulation?.Snapshot is
        { Active: true, Mode: SimulationMode.Calibrating or SimulationMode.Paused } state && state.Version == sampling;

    internal bool Offer(ExampleVersion version, CalibrationSet patch)
    {
        if (sampling != version || !CalibrationCurrent || Simulation!.Snapshot.Mode != SimulationMode.Calibrating ||
            Pending?.Purpose == SavePurpose.Calibration) return false;
        Candidate = Confirmed.Merge(patch, Basis) == null ? null : patch;
        return Candidate != null;
    }

    internal void CancelCalibration()
    {
        if (Pending?.Purpose == SavePurpose.Calibration) return;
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
        if (LoadProblem != null) return SaveResult.Invalid;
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
        if (calibration && !CalibrationCurrent)
        {
            store.Finish(request, WriteFault.Interrupted);
            CancelCalibration();
            return SaveResult.Stale;
        }
        var result = store.Finish(request, fault);
        if (result == SaveResult.Saved) baseline = request.Image;
        if (calibration && result == SaveResult.Saved) CancelCalibration();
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
        Simulation?.Dispose();
        Simulation = null;
        if (Pending != null) store.Finish(Pending, WriteFault.Interrupted);
        Pending = null;
        sampling = null;
        Candidate = null;
        Draft = Saved;
    }
}
