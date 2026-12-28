using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void CloseTrial(ValidationWindow w)
    {
        if (!w.IsVisible) return;
        w.Workspace.Dispose();
        w.Close();
    }

    private static bool HasText(DependencyObject node, string part)
    {
        if (node is TextBlock t && t.IsVisible && t.Text.Contains(part)) return true;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (HasText(VisualTreeHelper.GetChild(node, i), part)) return true;
        return false;
    }

    private static TrialSettings ReviewBaseline => TrialSettings.Empty with
    {
        LeftEye = Rule("A") with { Trigger = 65, Release = 40 }, RecognitionLimit = 60
    };

    private static TrialSettings WithRates(TrialSettings trial) => trial with
        { Capture = trial.Capture with { Fps = 60 }, RecognitionLimit = 90 };

    private static void CrossPage(string evidence)
    {
        var w = OpenShell(ReviewBaseline);
        try
        {
            Press(w.Easier);
            Press(w.Easier);
            foreach (var tab in new[] { w.CameraTab, w.PerformanceTab, w.CalibrationTab, w.ActionsTab })
            {
                Press(tab);
                Check(w.Workspace.Saved == ReviewBaseline && w.Trial.LeftEye is { Trigger: 55, Release: 30 } &&
                    w.ViewLabel.Text.Contains("左眼闭合灵敏度") && w.Changes.Text == "未保存 1 项", "lost draft");
            }
            foreach (var setup in new[] { w.Workspace.Saved, w.Trial })
            {
                var core = OpenActions(setup.Plan);
                var sample = Neutral with { LeftEye = 60 };
                Feed(core, 10, sample);
                Feed(core, 80, sample);
                Check(core.IsHeld == (setup == w.Trial), "60% comparison failed");
            }
            Press(w.CameraTab);
            Format(w,60);
            Press(w.PerformanceTab);
            Limit(w,90);
            Check(w.Value1.Text == "90 FPS" && w.ViewLabel.Text.Contains("3 项"),
                $"performance {w.Value1.Text}, bar {w.ViewLabel.Text}");
            Press(w.ViewChanges);
            VerifyLayout(w);
            Render(w, evidence, "review");
            var changes = w.Workspace.Changes;
            Check(changes.Length == 3 && changes[2].Field == TrialField.Recognition &&
                HasText(w.DetailArea, "释放 30%") && HasText(w.DetailArea, "释放 40%"), "comparison labels");
            Press(Find(w, "Restore", changes[2]));
            Check(w.Trial.RecognitionLimit == 60 && w.Value1.Text == "60 FPS" &&
                w.Trial.LeftEye.Trigger == 55 && w.Trial.Capture.Fps == 60 && w.Workspace.Changes.Length == 2, "3 to 2");
            Click(w, "Restore", 1);
            Check(w.Workspace.Changes.Single().Field == TrialField.Sensitivity, "2 to 1");
            Click(w, "Restore");
            Check(!Find(w,"Commit").IsEnabled && !Find(w,"Abandon").IsEnabled, "review not clean");
            Click(w, "Return");
            Check(!w.SaveButton.IsEnabled && !w.Discard.IsEnabled && w.Trial == ReviewBaseline, "not restored");
        }
        finally { CloseTrial(w); }
    }

    private static void RestoreOrder()
    {
        using var w = new ValidationWorkspace(new(Initial with { Settings = ReviewBaseline }));
        Check(w.Edit(WithRates(ReviewBaseline) with { LeftEye = Rule("A") }), "fixture");
        var stale = w.Changes[0];
        Check(w.Restore(w.Changes[2]) == RestoreResult.Restored && w.Restore(stale) == RestoreResult.Stale &&
            w.Restore(w.Changes[0]) == RestoreResult.Restored && w.Changes.Single().Field == TrialField.CaptureRate &&
            w.Restore(w.Changes[0]) == RestoreResult.Restored && !w.Dirty, "order or stale restore");
        var big = w.Saved with { Capture = new(0,1280,720), Area = new(0,0,1000,640), RecognitionLimit = null };
        Check(w.Edit(big) && w.Changes.Length == 3 && w.Restore(w.Changes[0]) == RestoreResult.Invalid &&
            !w.Edit(big with { RecognitionLimit = 14 }) && !w.Edit(big with { RecognitionLimit = 121 }) &&
            w.Draft == big && w.Discard(), "crop or limit validation");

        var store = new MemoryValidationStore();
        foreach (int? limit in new int?[] { 15, 37, 120, null })
        {
            using var window = new ValidationWorkspace(store);
            Check(window.Edit(window.Draft with { RecognitionLimit = limit }) &&
                window.Changes.Single().Field == TrialField.Recognition, "manual limit or follow");
            Commit(window,window.Save());
            using var reopened = new ValidationWorkspace(store);
            Check(reopened.Draft.RecognitionLimit == limit && reopened.Draft.Capture.Fps == 30, "limit lost on reopen");
        }
    }

    private static void RestoreBinding(string evidence)
    {
        foreach (int count in new[] { 3, 2, 1 })
        {
            var w = OpenShell();
            try
            {
                Press(w.BindingButton);
                Pick(w, Pad("A"));
                if (count >= 2) Press(w.LeftEye.Switch);
                if (count == 3) Press(w.Easier);
                var sim = count >= 2 ? ShellHold(w) : null;
                Check(w.Workspace.Changes.Length == count, "binding count");
                Press(w.ViewChanges);
                Click(w,"Restore");
                w.Surface.UpdateLayout();
                Check(w.Trial.LeftEye is { Enabled: false, Binding: null } && w.Workspace.Saved == TrialSettings.Empty &&
                    w.Workspace.Changes.Length == (count == 3 ? 1 : 0) &&
                    (sim == null || sim.Snapshot is { Held: false, Confirmed: false }) &&
                    HasText(w.DetailArea,"动作已自动关闭") == (count >= 2), "dependent restore");
                if (count == 3)
                {
                    Check(w.Trial.LeftEye.Trigger == 65, "lost sensitivity");
                    Render(w, evidence, "restored");
                }
                Click(w,"Return");
                Check(w.SaveButton.IsEnabled == (count == 3) && w.Discard.IsEnabled == (count == 3), "dirty bar");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void RestoreReservation()
    {
        var w = OpenShell(ReviewBaseline);
        try
        {
            Press(w.BindingButton);
            Pick(w, Pad("B"));
            Press(w.RightEye.Choose);
            Press(w.BindingButton);
            Pick(w, Pad("A"));
            var before = w.Trial;
            Press(w.ViewChanges);
            Click(w,"Restore");
            w.Surface.UpdateLayout();
            Check(w.Trial == before && HasText(w.DetailArea,"未启用"), "stole key");
            Click(w,"Restore",1);
            Click(w,"Restore");
            Check(w.Trial == ReviewBaseline, "lost enabled state");
            Click(w,"Return");
            Press(w.LeftEye.Choose);
            Press(w.BindingButton);
            Click(w,"Unbind");
            Press(w.ViewChanges);
            Click(w,"Restore",1);
            Check(w.Workspace.Changes.Length == 2 && !w.Trial.LeftEye.Enabled, "enabled without key");
            Click(w,"Restore");
            Check(w.Trial.LeftEye.Binding == Pad("A") && !w.Trial.LeftEye.Enabled, "restored switch too");
        }
        finally { CloseTrial(w); }
    }

    private static void ReopenReview()
    {
        var calibration = Summary(new(1, 1, ReviewBaseline.Capture));
        var store = new MemoryValidationStore(Initial with { Settings = ReviewBaseline, Calibration = calibration });
        var w = OpenReviewWindow(store, finish => finish());
        try
        {
            Press(w.Easier);
            var sim = ShellHold(w);
            var before = sim.Snapshot;
            Press(w.CameraTab);
            Press(w.SaveButton);
            Check(store.Read().Settings == w.Trial && !w.Workspace.Dirty && sim.Snapshot == before, "save withdrew hold");
            Check(w.Workspace.Edit(w.Trial with { Mirror = true }) && sim.Snapshot == before, "preview withdrew hold");
            Press(w.ActionsTab);
            Press(w.Harder);
            Press(w.CalibrationTab);
            Press(w.Discard);
            Check(w.Trial == store.Read().Settings && store.Read().Calibration == calibration, "discard");
            w.Close();
            Check(!w.IsVisible && !sim.Snapshot.Active, "clean close");
        }
        finally { CloseTrial(w); }
        var reopened = OpenReviewWindow(store);
        try
        {
            Check(reopened.Trial.LeftEye.Trigger == 60 && reopened.Workspace.Confirmed == calibration &&
                reopened.Session == null && !reopened.Workspace.Dirty && reopened.Workspace.Candidate == null, "reopen");
        }
        finally { CloseTrial(reopened); }
    }

    private static void ReviewFailures(string evidence)
    {
        var store = new MemoryValidationStore();
        var w = OpenReviewWindow(store);
        try
        {
            Press(w.Easier);
            foreach (var (fault, reason) in new[] { (WriteFault.Occupied,"占用"), (WriteFault.Interrupted,"中断"),
                (WriteFault.Failed,"写入失败"), (WriteFault.NoSpace,"空间不足") })
            {
                if (fault == WriteFault.NoSpace) { Press(w.FaultTab); Click(w,"FailNextSave"); }
                else w.NextWriteFault = fault;
                Press(w.SaveButton);
                WaitFor(() => w.Workspace.Pending == null);
                w.Surface.UpdateLayout();
                Check(store.Read() == StoredTrial.Empty && w.Trial.LeftEye.Trigger == 65 &&
                    HasText(w.DetailArea, reason) && HasText(w.DetailArea, "触发 70%") &&
                    HasText(w.DetailArea,"触发 65%"), "missing reason or values " + fault);
                if (fault != WriteFault.NoSpace) Click(w,"Return");
            }
            Render(w,evidence,"save-failed");
            Click(w,"Commit");
            WaitFor(() => w.Workspace.Pending == null);
            Check(store.Read().Revision == 1 && !w.Workspace.Dirty && w.IsVisible, "failed to retry");
            using var other = new ValidationWorkspace(store);
            other.Edit(ReviewBaseline);
            Commit(other,other.Save());
            Press(w.Harder);
            Press(w.SaveButton);
            w.Surface.UpdateLayout();
            Check(HasText(w.DetailArea,"版本冲突") && store.Read().Settings == ReviewBaseline, "concurrent save");
            Click(w,"Abandon");
            Check(!w.Workspace.Dirty && w.IsVisible, "failed discard");
        }
        finally { CloseTrial(w); }

        foreach (var bad in new[] { Initial with { Schema = -1 },
            Initial with { Settings = TrialSettings.Empty with { PreviewFps = -1 } } })
        {
            var invalid = new MemoryValidationStore(bad, bad.Schema < 0 ? Initial : null);
            var fallback = OpenReviewWindow(invalid);
            try
            {
                Check(fallback.Trial == invalid.LastGood.Settings && fallback.TrialNote.Text.Contains("原记录已保留"), "fallback");
                Press(fallback.TapButton);
                Press(fallback.Harder);
                Check(!fallback.SaveButton.IsEnabled && fallback.Workspace.Dirty, "invalid record save");
                fallback.Close();
                Check(!Find(fallback,"Commit").IsEnabled && ReferenceEquals(invalid.Read(),bad), "overwrote record");
                Click(fallback,"Abandon");
            }
            finally { CloseTrial(fallback); }
        }
    }
}
