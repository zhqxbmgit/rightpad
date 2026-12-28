using System;
using System.Linq;
using System.Windows.Controls;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static Button CalibrationButton(ValidationWindow w, int part) =>
        Buttons(w.CalibrationRows).Single(b => b.Name == "Calibrate" && Equals(b.CommandParameter,part));

    private static void BeginWindowSample(ValidationWindow w, int part)
    {
        Press(w.CalibrationTab);
        Press(CalibrationButton(w,part));
        if (w.Session?.Snapshot.Confirmed != true)
        {
            Check(w.Workspace.Candidate == null && w.Session?.Snapshot.Mode != SimulationMode.Calibrating,
                "started before confirmation");
            WaitFor(() => Find(w,"ConfirmTarget").IsEnabled);
            Click(w,"ConfirmTarget");
        }
        Check(w.Session!.Snapshot is { Mode: SimulationMode.Calibrating, Held: false, Confirmed: true } &&
            w.Release.IsEnabled && !w.Pause.IsEnabled, "missing calibration gate");
    }

    private static void CalibrationEntry()
    {
        var w = OpenShell(ReviewBaseline);
        try
        {
            var sim = ShellHold(w);
            var previous = sim.Snapshot;
            Press(w.CalibrationTab);
            Check(sim.Snapshot == previous && sim.Snapshot.Held, "view stopped simulation");
            Press(CalibrationButton(w,0));
            Check(sim.Snapshot is { Mode: SimulationMode.Calibrating, Held: false }, "held while sampling");
            Click(w,"CancelCalibration");
            Check(sim.Snapshot.Mode == SimulationMode.Paused && w.Pause.IsEnabled && !w.Workspace.Dirty, "cancel");
            Press(w.Pause);
            EyeGesture(sim,6);
            Check(!sim.Snapshot.Held, "resumed old gesture");
            sim.Observe(ShellInput(sim,8,Neutral));
            EyeGesture(sim,9);
            Check(sim.Snapshot.Held, "new gesture rejected");
            Press(CalibrationButton(w,2));
            Press(w.Release);
            Check(!sim.Snapshot.Held && sim.Snapshot.Mode == SimulationMode.Calibrating &&
                w.Workspace.Candidate == null, "release reversed mode");
            Click(w,"CancelCalibration");
            Check(sim.Snapshot.Mode == SimulationMode.Paused, "cancel did not finish");
        }
        finally { CloseTrial(w); }
    }

    private static void NaturalWindow(string evidence)
    {
        var basis = new CalibrationBasis(1,1,new());
        var old = new ActionLevel(basis with { Model = 2 },14);
        var original = new CalibrationSet(new(JawLeft:old), LeftEye:new(basis,75));
        var store = new MemoryValidationStore(Initial with { Settings = TrialSettings.Empty, Calibration = original });
        var w = OpenReviewWindow(store);
        try
        {
            Press(w.FaultTab);
            Click(w,"JawMissing");
            Click(w,"Back");
            BeginWindowSample(w,-1);
            WaitFor(() => HasText(w.DetailArea,"已采集"));
            Render(w,evidence,"natural-sampling");
            WaitFor(() => w.Workspace.Candidate != null);
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"保留原值") && HasText(w.DetailArea,"仍无数据") &&
                w.Workspace.Confirmed == original, "partial review");
            Render(w,evidence,"natural-result");
            UseDisplay(w,800,530);
            w.UpdateLayout();
            VerifyLayout(w);
            Render(w,evidence,"small-natural");
            Click(w,"AcceptCalibration");
            WaitFor(() => w.Workspace.Pending == null);
            Click(w,"CancelCalibration");
            Check(store.Read().Calibration.Natural is { LeftEye.Value:10, RightEye.Value:8, Brows.Value:7,
                JawRight:null } n && n.JawLeft == old && store.Read().Calibration.LeftEye == original.LeftEye &&
                w.Workspace.UsableCalibration.Natural?.JawLeft == null, "partial acceptance changed old data");
            VerifyLayout(w);
            Render(w,evidence,"small-natural-home");
        }
        finally { CloseTrial(w); }
    }

    private static void ActionCalibration(string evidence)
    {
        var store = new MemoryValidationStore();
        var w = OpenReviewWindow(store);
        try
        {
            Press(w.Easier);
            var draft = w.Trial;
            Press(w.FaultTab);
            Click(w,"MissThird");
            Click(w,"Back");
            Press(w.CalibrationTab);
            VerifyLayout(w);
            Render(w,evidence,"calibration-home");
            BeginWindowSample(w,0);
            var cancel = Find(w,"CancelCalibration");
            WaitFor(() => HasText(w.DetailArea,"自动补采"));
            Check(HasText(w.DetailArea,"2 / 3") && !w.Session!.Snapshot.Held &&
                w.PreviewLabel.Text == "自然放松" && Find(w,"CancelCalibration") == cancel, "retry lost data or moved cancel");
            Render(w,evidence,"calibration-sampling");
            WaitFor(() => w.Workspace.Candidate != null);
            Check(w.Workspace.Candidate!.LeftEye?.Value == 76 && store.Read() == StoredTrial.Empty, "wrong result");
            Render(w,evidence,"calibration-result");
            Click(w,"SampleDetails");
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"72%") && HasText(w.DetailArea,"21%") && HasText(w.DetailArea,"100%"), "details");
            Render(w,evidence,"calibration-details");
            Click(w,"BackToResult");
            Click(w,"Resample");
            Check(w.Workspace.Candidate == null && w.Trial == draft, "resample retained old result");
            WaitFor(() => w.Workspace.Candidate != null);
            Click(w,"AcceptCalibration");
            WaitFor(() => w.Workspace.Pending == null);
            Check(w.Session!.Snapshot.Mode == SimulationMode.Paused && w.Trial == draft && w.Workspace.Dirty &&
                store.Read().Settings == TrialSettings.Empty && w.Workspace.Confirmed.LeftEye?.Value == 76 &&
                w.Workspace.Candidate == null, "calibration included ordinary draft");
            Render(w,evidence,"calibration-saved");
            Click(w,"CancelCalibration");
            Press(w.Discard);
            Check(w.Trial == TrialSettings.Empty && w.Workspace.Confirmed.LeftEye?.Value == 76 &&
                w.CalibrationCount.Text == "已校准 1 / 6", "discard removed calibration");
            Press(w.Pause);
            WaitFor(() => w.Session.Snapshot.Mode == SimulationMode.Running);
            Press(w.StrengthTab);
            for (int i=0; i<3; i++) Click(w,"LessLarge");
            var actual = w.Session!.Snapshot.Observation!.Value.Signals.LeftEye;
            Check(actual.HasValue && Math.Abs(actual.Value - 6200d/76) < .001, "scale not applied to playback");
        }
        finally { CloseTrial(w); }
    }

    private static void ExitDuringCalibration()
    {
        var store = new MemoryValidationStore();
        var w = OpenReviewWindow(store);
        try
        {
            Press(w.Easier);
            BeginWindowSample(w,2);
            WaitFor(() => w.Workspace.Candidate != null);
            var pending = w.Workspace.Candidate;
            w.Close();
            Click(w,"Return");
            Check(w.Workspace.Candidate == pending && Find(w,"AcceptCalibration").IsEnabled, "return lost candidate");
            Press(w.ExitButton);
            Click(w,"Commit");
            WaitFor(() => !w.IsVisible);
            Check(store.Read().Settings.LeftEye.Trigger == 65 && store.Read().Calibration == new CalibrationSet() &&
                w.Workspace.Candidate == null && w.Session == null, "ordinary exit saved pending calibration");
        }
        finally { CloseTrial(w); }
    }

    private static void RetryCalibrationWindow(string evidence)
    {
        var store = new MemoryValidationStore();
        var w = OpenReviewWindow(store);
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            Press(w.FaultTab);
            VerifyLayout(w);
            Click(w,"FailNextSave");
            Press(w.CalibrationTab);
            VerifyLayout(w);
            for (int i = -1; i < 5; i++)
                Check(CalibrationButton(w,i).ActualHeight >= 52, "calibration target too small");
            Render(w,evidence,"small-calibration");
            BeginWindowSample(w,4);
            WaitFor(() => w.Workspace.Candidate != null);
            var sample = w.Workspace.Candidate;
            Click(w,"SampleDetails");
            VerifyLayout(w);
            Render(w,evidence,"small-details");
            Click(w,"BackToResult");
            Click(w,"AcceptCalibration");
            WaitFor(() => w.Workspace.Pending == null);
            Check(w.Changes.Text == "校准保存失败" && w.Workspace.Candidate == sample && w.Session!.Snapshot.Mode == SimulationMode.Paused &&
                !w.Pause.IsEnabled && store.Read() == StoredTrial.Empty, "failed result lost");
            VerifyLayout(w);
            Render(w,evidence,"small-retry");
            Click(w,"RetryCalibration");
            WaitFor(() => w.Workspace.Pending == null);
            Check(store.Read().Calibration == sample && w.Workspace.Candidate == null &&
                w.Session!.Snapshot.Mode == SimulationMode.Paused && w.Pause.IsEnabled, "retry lost sample");
            Press(w.Pause);
            Check(w.Session!.Snapshot.Mode == SimulationMode.Running && w.CalibrationRows.IsEnabled,
                "unexpected pause or inaccessible controls after resume");
        }
        finally { CloseTrial(w); }
    }

    private static void CalibrationCallbacks()
    {
        var store = new MemoryValidationStore();
        Action? receipt = null;
        var w = OpenReviewWindow(store, callback => receipt = callback);
        try
        {
            foreach (int cause in new[] { 0, 1, 2 })
            {
                BeginWindowSample(w,1);
                WaitFor(() => w.Workspace.Candidate != null);
                Click(w,"AcceptCalibration");
                var old = receipt!;
                if (cause == 0) Click(w,"CancelCalibration");
                if (cause == 1) Press(w.Release);
                if (cause == 2)
                {
                    var sim = w.Session!;
                    sim.Fail(sim.Snapshot.Version, ExampleFault.WorkerExited);
                    WaitFor(() => !w.Release.IsEnabled);
                }
                old();
                if (cause != 0) Click(w,"CancelCalibration");
                old();
                Check(w.Workspace.Candidate == null && store.Read() == StoredTrial.Empty &&
                    !w.Session!.Snapshot.Held, "stale save or key");
            }
            w.Close();
            receipt!();
            Check(!w.IsVisible && store.Read() == StoredTrial.Empty,"closed callback");
        }
        finally { CloseTrial(w); }
    }
}
