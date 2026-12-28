using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Validation.SaveResult;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static TrialSettings Trial(int trigger = 65) => TrialSettings.Empty with
    {
        LeftEye = Rule("LT") with { Trigger = trigger, Release = 38 },
        RightEye = Rule("RT", TriggerMode.Toggle, 42),
        Brows = Rule("A", TriggerMode.Tap) with { TapMs = 60 },
        Safety = new(180, 45),
        Capture = new(2, 1280, 720, 60),
        Area = new(50, 30, 900, 700), Preview = false, Mirror = true, PreviewFps = 15
    };

    private static StoredTrial Initial => new(StoredTrial.CurrentSchema, 3, Trial(), new());
    private static CalibrationSet Summary(CalibrationBasis basis) => new(
        new(new(basis, 10), new(basis, 11), new(basis, 12), new(basis, 13), new(basis, 14)), new(basis, 75), new(basis, 80), new(basis, 85));

    private static void Commit(ValidationWorkspace w, SaveResult started)
    {
        Check(started == Started && w.Pending != null, "write not staged");
        Check(w.Complete(w.Pending!) == Saved && w.Pending == null, "not published");
    }

    private static ExampleVersion OfferSample(ValidationWorkspace w, CalibrationSet patch)
    {
        var token = w.BeginCalibration() ?? throw new InvalidOperationException("calibration not started");
        Check(w.Offer(token, patch), "valid summary rejected");
        return token;
    }

    private static void ReopenSettings()
    {
        var store = new MemoryValidationStore();
        using var w = new ValidationWorkspace(store);
        Check(w.Simulation == null && w.Saved == TrialSettings.Empty && w.Edit(Trial()), "first open");
        Commit(w, w.Save());
        w.StartExample(Limits);
        var patch = Summary(w.Basis);
        OfferSample(w, patch);
        Commit(w, w.ConfirmCalibration());
        Check(w.RequestExit() == ExitState.Closed, "clean exit");
        using var reopened = new ValidationWorkspace(store);
        Check(reopened.Saved == Trial() && reopened.Draft == Trial() && !reopened.Dirty &&
              reopened.Confirmed == patch && reopened.Confirmed.JawLeft == null &&
              reopened.Confirmed.JawRight == null && reopened.Simulation == null && reopened.Candidate == null,
              "wrong reopen payload");
    }

    private static void PartialCalibration()
    {
        var store = new MemoryValidationStore(Initial);
        using var w = new ValidationWorkspace(store);
        w.StartExample(Limits);
        var patch = Summary(w.Basis);
        OfferSample(w, patch);
        Commit(w, w.ConfirmCalibration());
        w.Edit(Trial(55));
        var natural = patch.Natural! with { LeftEye = new(w.Basis, 9), JawLeft = new(w.Basis, 7) };
        OfferSample(w, new(Natural: natural));
        Commit(w, w.ConfirmCalibration());
        var jaw = new ActionLevel(w.Basis, 88);
        OfferSample(w, new(JawLeft: jaw));
        Commit(w, w.ConfirmCalibration());
        Check(w.Confirmed == (patch with { Natural = natural, JawLeft = jaw }) &&
              w.Saved == Trial() && w.Draft == Trial(55) && w.Dirty, "calibration saved the trial");
        Check(w.Discard() && !w.Dirty, "cannot discard trial");
        using var reopened = new ValidationWorkspace(store);
        Check(reopened.Confirmed == w.Confirmed && reopened.Draft == Trial(), "discard undid confirmation");
    }

    private static void SeparateCommits()
    {
        foreach (var choice in new[] { ExitChoice.Save, ExitChoice.Discard, ExitChoice.Return })
        {
            var store = new MemoryValidationStore(Initial);
            using var w = new ValidationWorkspace(store);
            w.Edit(Trial(55));
            w.StartExample(Limits);
            OfferSample(w, Summary(w.Basis));
            if (choice == ExitChoice.Return)
            {
                Commit(w, w.Save());
                Check(w.Candidate != null && w.RequestExit() == ExitState.Closed, "candidate blocked exit");
            }
            else
            {
                w.RequestExit();
                var result = w.Choose(choice);
                if (choice == ExitChoice.Save) Commit(w, result);
            }
            Check(w.Exit == ExitState.Closed && w.Candidate == null && store.Read().Calibration == new CalibrationSet()
                && store.Read().Settings == (choice == ExitChoice.Discard ? Trial() : Trial(55)), "implicit confirmation");
        }
    }

    private static void LiveTrial()
    {
        var store = new MemoryValidationStore(Initial);
        using var w = new ValidationWorkspace(store);
        var sim = w.StartExample(Limits);
        StartTimed(sim);
        sim.Observe(TimedInput(sim, 3, Raised(90)));
        var original = sim.Snapshot.Version;
        Check(sim.Snapshot.Held && w.Edit(Trial() with { Preview = true }) &&
              sim.Snapshot.Version == original && sim.Snapshot.Held, "preview reset action");
        Check(w.Edit(Trial(55)) && !sim.Snapshot.Held && sim.Snapshot.Version != original &&
              !sim.Snapshot.Confirmed && w.Saved == Trial() && w.Dirty, "trial did not replace old plan");
        StartAfterEdit(sim, 4);
        var left = Neutral with { LeftEye = 60 };
        sim.Observe(TimedInput(sim, 6, left));
        Thread.Sleep(65);
        sim.Observe(TimedInput(sim, 7, left));
        Check(sim.Snapshot.Held, "55% threshold not applied");
        var version = sim.Snapshot.Version;
        Check(w.Discard() && !sim.Snapshot.Held && w.Draft == Trial() && w.Exit == ExitState.Open, "discard");
        StartAfterEdit(sim, 8);
        sim.Observe(TimedInput(sim, 10, left));
        Thread.Sleep(65);
        sim.Observe(TimedInput(sim, 11, left));
        Check(!sim.Snapshot.Held && sim.Snapshot.Version.Capture == version.Capture, "65% threshold not restored");
        w.Edit(Trial() with { Area = null });
        Check(sim.Snapshot.Version.Capture > version.Capture && !sim.Snapshot.Confirmed, "old capture still valid");
    }

    private static void StartAfterEdit(ScheduledSimulation sim, long frame)
    {
        var sample = TimedInput(sim, frame, Neutral);
        sim.Observe(sample);
        Check(sim.Confirm(sample.Frame), "new plan confirmation");
        sim.Observe(TimedInput(sim, frame + 1, Neutral));
    }

    private static void CleanExit()
    {
        foreach (int change in new[] { 0, 1, 2 })
        {
            var store = new MemoryValidationStore(Initial);
            using var w = new ValidationWorkspace(store);
            if (change != 0) w.Edit(Trial(55));
            if (change == 1) w.Edit(Trial());
            if (change == 2)
            {
                var sim = w.StartExample(Limits);
                StartTimed(sim);
                sim.Observe(TimedInput(sim, 3, Raised(90)));
                var before = sim.Snapshot.Version;
                Commit(w, w.Save());
                Check(w.Exit == ExitState.Open && before == sim.Snapshot.Version && sim.Snapshot.Held,
                    "saving repeated the live change");
            }
            Check(w.Save() == Unchanged && !w.Dirty && w.RequestExit() == ExitState.Closed &&
                  store.Read().Revision == (change == 2 ? 4 : 3), "unnecessary prompt or write");
        }
    }

    private static void ExitChoices()
    {
        foreach (var choice in Enum.GetValues<ExitChoice>())
        {
            var store = new MemoryValidationStore(Initial);
            using var w = new ValidationWorkspace(store);
            w.Edit(Trial(55));
            Check(w.RequestExit() == ExitState.Choose, "missing choice");
            var result = w.Choose(choice);
            if (choice == ExitChoice.Return)
                Check(w.Dirty && w.Draft == Trial(55) && w.Exit == ExitState.Open, "return lost edits");
            else
            {
                if (choice == ExitChoice.Save) Commit(w, result);
                Check(w.Exit == ExitState.Closed && !w.Dirty, "did not close");
            }
            Check(store.Read().Settings == (choice == ExitChoice.Save ? Trial(55) : Trial()), "wrong next open");
        }
    }

    private static void FailedSaves()
    {
        foreach (var (error, expected) in new[] { (WriteFault.Interrupted, Interrupted), (WriteFault.Occupied, Busy),
                     (WriteFault.NoSpace, NoSpace), (WriteFault.Failed, SaveResult.Failed) })
        {
            var store = new MemoryValidationStore(Initial);
            using var w = new ValidationWorkspace(store);
            var next = Trial() with { Safety = new(300, 80) };
            w.Edit(next);
            w.RequestExit();
            Check(w.Choose(ExitChoice.Save) == Started && store.Read() == Initial, "published early");
            Check(w.Complete(w.Pending!, error) == expected && store.Read() == Initial && w.Saved == Trial() &&
                  w.Draft == next && w.Exit == ExitState.Open, "lost baseline or draft");
            Commit(w, w.Save());
            using var reopened = new ValidationWorkspace(store);
            Check(reopened.Saved.Safety == next.Safety, "retry lost mouse protection");
        }
    }

    private static void WriterConflict()
    {
        var store = new MemoryValidationStore(Initial);
        using var a = new ValidationWorkspace(store);
        using var b = new ValidationWorkspace(store);
        a.Edit(Trial(55));
        b.Edit(Trial(50));
        Check(a.Save() == Started && a.Save() == Busy && b.Save() == Busy && !a.Discard(), "second writer");
        using (var reader = new ValidationWorkspace(store)) Check(reader.Draft == Trial(), "partial image visible");
        Check(a.Complete(a.Pending!) == Saved && b.Save() == Conflict && b.Draft == Trial(50) &&
              store.Read().Settings == Trial(55), "overwrote competing revision");
    }

    private static void EditDuringSave()
    {
        var store = new MemoryValidationStore(Initial);
        using var w = new ValidationWorkspace(store);
        w.Edit(Trial(55));
        w.RequestExit();
        Check(w.Choose(ExitChoice.Save) == Started, "save on exit");
        var old = w.Pending!;
        w.Edit(Trial(50));
        Check(w.Complete(old) == Saved && w.Exit == ExitState.Open && w.Saved == Trial(55) &&
              w.Draft == Trial(50) && w.Dirty, "newer draft lost");
        Check(w.Save() == Started && w.Complete(old) == Stale, "old receipt accepted");
        w.Edit(Trial(55));
        Check(!w.Dirty && w.RequestExit() != ExitState.Closed, "exited during pending write");
        Check(w.Complete(w.Pending!) == Saved && w.Saved == Trial(50) && w.Draft == Trial(55) &&
              w.Dirty && w.Complete(old) == Stale, "receipt changed draft");
    }

    private static void ExitProtection()
    {
        foreach (bool fault in new[] { false, true })
        {
            using var w = new ValidationWorkspace(new(Initial));
            w.Edit(Trial(55));
            var sim = w.StartExample(Limits);
            StartTimed(sim);
            sim.Observe(TimedInput(sim, 3, Raised(90)));
            Check(sim.Snapshot.Held && w.RequestExit() == ExitState.Choose, "exit setup");
            if (fault) sim.Fail(sim.Snapshot.Version, ExampleFault.DeviceDisconnected);
            Check(w.Choose(ExitChoice.Save) == Started, "prompt blocked save");
            Thread.Sleep(145);
            Check(!sim.Snapshot.Held && sim.Snapshot.Active != fault, "waiting for disk blocked protection");
            Check(w.Complete(w.Pending!, WriteFault.Failed) == SaveResult.Failed &&
                  !sim.Snapshot.Held && sim.Snapshot.Active != fault && w.Exit == ExitState.Open, "fault revived");
        }
    }

    private static void ExitMouseProtection()
    {
        using var w = new ValidationWorkspace(new(Initial));
        w.Edit(Trial() with { Brows = new(true, Mouse("Right")), Safety = new(300, 1) });
        var sim = w.StartExample(Limits);
        StartTimed(sim);
        sim.Observe(TimedInput(sim, 3, Raised(90)));
        Check(sim.Snapshot.Held && w.RequestExit() == ExitState.Choose, "mouse prompt setup");
        Thread.Sleep(1100);
        Check(sim.Snapshot is { Active: true, Held: false } && w.Exit == ExitState.Choose &&
              w.Choose(ExitChoice.Return) == Unchanged && !sim.Snapshot.Held && w.Dirty, "exit blocked expiry");
    }

    private static void CleanReopen()
    {
        foreach (var mode in Enum.GetValues<TriggerMode>())
        {
            var store = new MemoryValidationStore(Initial);
            using var w = new ValidationWorkspace(store);
            w.Edit(Trial() with { Brows = Rule("A", mode), JawLeft = Rule("Y") });
            var sim = w.StartExample(Limits);
            StartTimed(sim);
            sim.Observe(TimedInput(sim, 3, Raised(90) with { JawLeft = 90 }));
            sim.Observe(TimedInput(sim, 4, Neutral));
            sim.Observe(TimedInput(sim, 5, Raised(90)));
            Check(sim.Snapshot is { Held: true, Conflicts: 1 } && w.Save() == Started, "close setup");
            var late = w.Pending!;
            w.Dispose();
            Check(!sim.Snapshot.Active && !sim.Snapshot.Held && sim.Snapshot.Next == null &&
                  w.Complete(late) == Stale && store.Read() == Initial, "late write or live key");
            using var fresh = new ValidationWorkspace(store);
            Check(fresh.Simulation == null && !fresh.Dirty, "automatic startup");
            var reopened = fresh.StartExample(Limits);
            Check(reopened.Snapshot is { Held: false, Confirmed: false, Conflicts: 0 } &&
                  reopened.Snapshot.Version.Run != sim.Snapshot.Version.Run, "state crossed sessions");
            fresh.Edit(Trial(55));
            Commit(fresh, fresh.Save());
        }
    }

    private static void InvalidSettings()
    {
        var good = Initial;
        foreach (var (broken, field) in new[] {
            (good with { Schema = 99 }, "Schema"),
            (good with { Revision = -1 }, "Revision"),
            (good with { Settings = Trial(30) }, "LeftEye"),
            (good with { Settings = Trial() with { Brows = Rule("Invalid") } }, "Brows"),
            (good with { Settings = Trial() with { Safety = new(0, 121) } }, "Safety"),
            (good with { Settings = Trial() with { Capture = new(Fps: 0) } }, "Capture"),
            (good with { Settings = Trial() with { Area = new(0, 0, 5000, 40) } }, "Area"),
            (good with { Settings = Trial() with { PreviewFps = -1 } }, "PreviewFps"),
            (good with { Calibration = null! }, "Calibration") })
        {
            var store = new MemoryValidationStore(broken, good);
            using var w = new ValidationWorkspace(store);
            Check(w.LoadProblem == field && w.Saved == good.Settings && w.Simulation == null, "unsafe recovery");
            Check(!w.Edit(Trial(0)) && w.Edit(Trial(55)) && w.Save() == Invalid &&
                  ReferenceEquals(store.Read(), broken), "overwrote bad image");
        }
        using var empty = new ValidationWorkspace(new(Initial with { Schema = 0 }));
        Check(empty.Draft == TrialSettings.Empty && empty.LoadProblem != null, "unknown schema used");
    }

    private static void CalibrationCompatibility()
    {
        var basis = new CalibrationBasis(1, 1, Trial().Capture, Trial().Area);
        var levels = Summary(basis) with { RightEye = new(basis with { Algorithm = 2 }, 80), JawRight = new(basis, 800) };
        var store = new MemoryValidationStore(Initial with { Calibration = levels });
        using var w = new ValidationWorkspace(store);
        Check(w.UsableCalibration == (levels with { RightEye = null, JawRight = null }) &&
              levels.State(LeftEye, w.Basis) == CalibrationState.Compatible &&
              levels.State(RightEye, w.Basis) == CalibrationState.Incompatible &&
              levels.State(JawLeft, w.Basis) == CalibrationState.Missing &&
              levels.State(JawRight, w.Basis) == CalibrationState.Invalid, "did not isolate damaged item");
        using var upgraded = new ValidationWorkspace(store, model: 2);
        Check(levels.NaturalState(upgraded.Basis) == CalibrationState.Incompatible &&
              levels.State(Brows, upgraded.Basis) == CalibrationState.Incompatible &&
              upgraded.UsableCalibration == new CalibrationSet() && upgraded.Saved == Trial(), "incompatible model used");
        w.Edit(Trial() with { Capture = Trial().Capture with { Device = 3 } });
        Check(levels.State(Brows, w.Basis) == CalibrationState.Incompatible, "different device accepted");
        w.Edit(Trial() with { Area = null });
        Check(w.UsableCalibration == new CalibrationSet() && w.Confirmed == levels, "area relabeled old data");
        w.Edit(Trial() with { Mirror = false });
        Check(w.UsableCalibration.Brows == levels.Brows, "mirror invalidated data");
        w.Discard();
        w.StartExample(Limits);
        OfferSample(w, new(Natural: levels.Natural! with { LeftEye = new(basis, 76) }));
        Commit(w, w.ConfirmCalibration());
        Check(w.Confirmed.State(LeftEye, basis) == CalibrationState.Overlap && w.Confirmed.LeftEye == levels.LeftEye &&
              w.UsableCalibration.LeftEye == null && w.UsableCalibration.Brows == levels.Brows &&
              w.Confirmed.State(Brows, basis) == CalibrationState.Compatible, "natural rewrote action");
    }

    private static void CalibrationPause()
    {
        using var w = new ValidationWorkspace(new(Initial));
        w.Edit(Trial() with { Brows = Rule("A", TriggerMode.Toggle) });
        var sim = w.StartExample(Limits);
        StartTimed(sim);
        sim.Observe(TimedInput(sim, 3, Raised(90)));
        Check(sim.Snapshot.Held, "no initial lock");
        OfferSample(w, Summary(w.Basis));
        Check(!sim.Snapshot.Held && sim.Snapshot.Mode == SimulationMode.Calibrating, "did not stop first");
        Commit(w, w.ConfirmCalibration());
        Check(sim.Snapshot.Mode == SimulationMode.Paused && !sim.Snapshot.Held, "auto resume");
        sim.Resume(sim.Snapshot.Version);
        sim.Observe(TimedInput(sim, 4, Raised(90)));
        Check(!sim.Snapshot.Held, "missing natural");
        sim.Observe(TimedInput(sim, 5, Neutral));
        sim.Observe(TimedInput(sim, 6, Raised(90)));
        Check(sim.Snapshot.Held, "manual resume failed");
    }

    private static void CalibrationFailure()
    {
        var store = new MemoryValidationStore(Initial);
        using var w = new ValidationWorkspace(store);
        var sim = w.StartExample(Limits);
        var patch = Summary(w.Basis);
        var old = OfferSample(w, patch);
        w.CancelCalibration();
        var current = w.BeginCalibration()!.Value;
        Check(!w.Offer(old, patch) && !w.Offer(current, new()) &&
              !w.Offer(current, patch with { LeftEye = new(w.Basis, 5) }) &&
              !w.Offer(current, patch with { JawRight = new(w.Basis with { Algorithm = 2 }, 75) }) &&
              w.ConfirmCalibration() == Invalid, "bad samples");
        w.CancelCalibration();
        OfferSample(w, patch);
        Check(w.ConfirmCalibration() == Started && w.Save() == Busy &&
              w.Complete(w.Pending!, WriteFault.Interrupted) == Interrupted &&
              sim.Snapshot.Mode == SimulationMode.Paused && store.Read() == Initial, "interrupted calibration");
        OfferSample(w, patch);
        Check(w.ConfirmCalibration() == Started, "repeat attempt");
        sim.Fail(sim.Snapshot.Version, ExampleFault.WorkerExited);
        Check(w.Complete(w.Pending!) == Stale && !sim.Snapshot.Active && store.Read() == Initial, "fault revived");
        using var second = new ValidationWorkspace(store);
        second.StartExample(Limits);
        var token = OfferSample(second, patch);
        Check(second.ConfirmCalibration() == Started, "pending close");
        var request = second.Pending!;
        second.Dispose();
        Check(!second.Offer(token, patch) && second.Complete(request) == Stale && store.Read() == Initial,
            "closed receipt published");
    }

    private static void CalibrationRetry()
    {
        var store = new MemoryValidationStore(Initial);
        using var w = new ValidationWorkspace(store);
        var sim = w.StartExample(Limits);
        var patch = Summary(w.Basis);
        var old = OfferSample(w, patch);
        Check(w.ConfirmCalibration() == Started && sim.Snapshot.Mode == SimulationMode.Paused, "not paused");
        var first = w.Pending!;
        Check(w.Complete(first, WriteFault.NoSpace) == NoSpace && store.Read() == Initial &&
              w.Candidate == patch && !w.Offer(old, new()) && !w.Offer(sim.Snapshot.Version, new()),
              "lost or modified accepted sample");
        Check(w.ConfirmCalibration() == Started && w.Complete(first) == Stale, "stale completion");
        Check(w.Complete(w.Pending!) == Saved && w.Candidate == null && w.Confirmed == patch &&
              sim.Snapshot.Mode == SimulationMode.Paused, "failed retry");
    }

    private static void StorageBoundary()
    {
        Type[] summaries = [typeof(StoredTrial), typeof(TrialSettings), typeof(ActionRule), typeof(FaceBinding),
            typeof(FaceSafety), typeof(CaptureRequest), typeof(CaptureArea), typeof(CalibrationSet),
            typeof(NaturalLevels), typeof(ActionLevel), typeof(CalibrationBasis)];
        foreach (var type in summaries)
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            var t = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
            Check(summaries.Contains(t) || t.IsEnum || t == typeof(int) || t == typeof(long) || t == typeof(bool) ||
                (type == typeof(FaceBinding) && t == typeof(string)), $"unexpected persisted field {type}.{field.Name}");
        }
    }
}
