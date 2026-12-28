using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    // This changes only the offscreen WPF content. It cannot test the monitor's DPI.
    private static void ScaledContent()
    {
        var w = OpenShell();
        try
        {
            foreach (double scale in new[] { 1.25, 1.5 })
            {
                UseDisplay(w,1300,830);
                w.Surface.LayoutTransform = new ScaleTransform(scale,scale);
                w.UpdateLayout();
                Console.WriteLine($"  layout scale {scale}, content {w.Surface.RenderSize}");
                foreach (var tab in new[] { w.CalibrationTab, w.CameraTab, w.PerformanceTab, w.ActionsTab })
                {
                    Press(tab);
                    VerifyLayout(w);
                }
                Press(w.Advanced);
                Click(w,"Easy");
                Click(w,"Back");
                Press(w.ExitButton);
                VerifyLayout(w);
                Click(w,"Return");
                Press(w.Discard);
            }
        }
        finally { CloseTrial(w); }
    }

    private static void SignalsAndScope()
    {
        var w = OpenShell();
        try
        {
            SignalRow[] rows = [w.LeftEye, w.RightEye, w.Brows, w.JawLeft, w.JawRight];
            string[] keys = ["A","B","X","Y","LB"];
            Press(w.Play);
            var sim = w.Session!;
            foreach (var action in Enum.GetValues<FaceAction>())
            {
                var row = rows[(int)action];
                Press(row.Choose);
                Check(!w.Trial.Plan[action].Enabled && sim.Snapshot.Plan.Only == action, "selected and enabled");
                Press(w.BindingButton);
                Pick(w,Pad(keys[(int)action]));
                Check(!w.Trial.Plan[action].Enabled, "binding enabled action");
                Press(row.Switch);
                Check(sim.Snapshot.Plan[action].Enabled && sim.Snapshot.Plan.Only == action, "wrong scope");
                var draft = w.Trial;
                Press(w.StrengthTab);
                foreach (var (id, expected) in new[] { ("LessLarge",82), ("More",83), ("Less",82),
                    ("MoreLarge",92), ("Less",91), ("DefaultStrength",92) })
                {
                    Click(w,id);
                    var signals = sim.Snapshot.Observation!.Value.Signals;
                    foreach (var part in Enum.GetValues<FaceAction>())
                        Check(signals[part] == (part == action ? expected : 0), $"wrong signal {part} on {id}");
                }
                Click(w,"Back");
                Check(w.Trial == draft && row.Strength.Text == "92%", "signal edited draft");
            }
            Press(w.Joint);
            Press(w.RightEye.Choose);
            Press(w.Easier);
            Check(sim.Snapshot.Plan.Only == null && w.Trial.RightEye.Trigger == 65 &&
                Enum.GetValues<FaceAction>().All(a => sim.Snapshot.Plan[a].Enabled), "joint edit scope");
            Press(w.Single);
            Check(sim.Snapshot.Plan.Only == FaceAction.RightEye && w.Workspace.Changes.Length == 11, "scope or count");
            WaitFor(() => w.Confirm.IsEnabled);
            Press(w.Confirm);
            Press(w.Relax);
            Check(rows.All(r => r.Strength.Text == "0%"), "zero missing");
            Press(w.FaultTab);
            Click(w,"Covered");
            Check(rows.All(r => r.Strength.Text == "—"), "missing read as zero");
        }
        finally { CloseTrial(w); }
    }

    private static void RestartExample()
    {
        foreach (var fault in new[] { "Disconnect", "Stopped" })
        {
            var w = OpenShell(ReviewBaseline);
            try
            {
                Press(w.Easier);
                var draft = w.Trial;
                var sim = ShellHold(w);
                var old = sim.Snapshot.Observation!.Value;
                Press(w.FaultTab);
                Click(w,fault);
                Check(sim.Snapshot is { Active:false, Held:false, Confirmed:false } &&
                    !w.Scene.HasImage && w.LeftEye.Strength.Text == "—", "stale frame or hold");
                Press(w.FaultTab);
                Click(w,"Recover");
                var next = w.Session!;
                Check(next.Snapshot.Version.Run != old.Frame.Version.Run &&
                    next.Observe(old) == HoldChange.Ignored && !next.Confirm(old.Frame) &&
                    next.Snapshot is { Active:true, Confirmed:false, Held:false } &&
                    w.Trial == draft && w.Workspace.Dirty, "stale restart");
                ConfirmFresh(w);
            }
            finally { CloseTrial(w); }
        }
    }

    private static void UnbindMatrix()
    {
        Check(FaceBinding.All.Count(k => k.Kind == BindingKind.Keyboard) == 123 &&
            FaceBinding.All.Count(k => k.Kind == BindingKind.Xbox) == 17 &&
            FaceBinding.All.Count(k => k.Kind == BindingKind.Mouse) == 5, "catalog counts");
        foreach (bool enabled in new[] { true,false })
        foreach (var category in new[] { "Pad","Keyboard","Mouse" })
        {
            var initial = ReviewBaseline with { LeftEye = Rule("B") with { Enabled = enabled }, Brows = Rule("X") };
            var w = OpenShell(initial);
            try
            {
                var sim = enabled ? ShellHold(w) : null;
                Press(w.BindingButton);
                Rect Position(bool bound)
                {
                    var b = Find(w,"Unbind");
                    var rect = b.TransformToAncestor(w.DetailArea).TransformBounds(new Rect(b.RenderSize));
                    Check(b.IsEnabled == bound && rect.Right > w.DetailArea.ActualWidth * .9 &&
                        rect.Top < w.DetailArea.ActualHeight * .1, "unbind corner or state");
                    return rect;
                }
                var original = Position(true);
                Click(w,category);
                if (category == "Keyboard")
                {
                    Check(Position(true) == original, "group list moved unbind");
                    Click(w,"Group3");
                }
                if (category != "Mouse")
                {
                    Click(w,"Next");
                    Check(Position(true) == original, "next moved unbind");
                    Click(w,"Prev");
                }
                Check(Position(true) == original && w.Trial == initial, "navigation changed binding");
                Click(w,"Unbind");
                Check(w.Trial.LeftEye is { Enabled:false, Binding:null } && w.Trial.Brows == initial.Brows &&
                    w.Workspace.Changes.Length == (enabled ? 2 : 1) && w.Workspace.Saved == initial &&
                    sim?.Snapshot.Held != true, "unbind consequences");
                Press(w.BindingButton);
                Check(Position(false) == original, "unbound corner");
                Click(w,"Back");
                Press(w.Discard);
                Check(w.Trial == initial && sim?.Snapshot.Held != true, "discard replayed");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void Ownership()
    {
        foreach (var key in new[] { Pad("B"), new FaceBinding(BindingKind.Keyboard,"Space") })
        {
            var initial = TrialSettings.Empty with { RightEye = new(true,key), Brows = Rule("X") };
            var store = new MemoryValidationStore(Initial with { Settings = initial });
            var w = OpenReviewWindow(store);
            try
            {
                void ConflictCheck(bool enabled)
                {
                    Press(w.Brows.Choose);
                    var before = w.Trial;
                    int count = w.Workspace.Changes.Length;
                    Press(w.BindingButton);
                    if (key.Kind == BindingKind.Keyboard)
                    {
                        Click(w,"Keyboard");
                        Click(w,"Group3");
                    }
                    var b = Find(w,"Key",key);
                    Check(HasText(b,"右眼闭合") && HasText(b,"未启用") != enabled, "owner not shown");
                    Press(b);
                    Click(w,"Keep");
                    Check(w.Trial == before && w.Workspace.Changes.Length == count &&
                        w.Session?.Snapshot.Held != true, "duplicate changed trial");
                }
                Press(w.Play);
                ConflictCheck(true);
                Press(w.Joint);
                ConflictCheck(true);
                Press(w.RightEye.Switch);
                ConflictCheck(false);
                Press(w.SaveButton);
                WaitFor(() => !w.Workspace.Dirty);
                w.Close();
                w = OpenReviewWindow(store);
                ConflictCheck(false);
                Press(w.RightEye.Switch);
                Check(w.Trial == initial, "wrong key after re-enable");
                Press(w.RightEye.Choose);
                Press(w.BindingButton);
                Click(w,"Pad");
                Pick(w,Pad("A"));
                Press(w.Brows.Choose);
                Press(w.BindingButton);
                Click(w,"Keyboard");
                Click(w,"Group0");
                Pick(w,new(BindingKind.Keyboard,"A"));
                Check(w.Trial.RightEye.Binding == Pad("A") &&
                    w.Trial.Brows.Binding == new FaceBinding(BindingKind.Keyboard,"A"), "false cross-device conflict");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void RestoreFreeKey()
    {
        foreach (bool enabled in new[] { true,false })
        {
            var initial = TrialSettings.Empty with { LeftEye = Rule("A",Toggle) with { Enabled = enabled } };
            var w = OpenShell(initial);
            try
            {
                Press(w.BindingButton);
                Pick(w,Pad("B"));
                Press(w.Play);
                var sim = w.Session!;
                if (enabled)
                {
                    ConfirmFresh(w);
                    Press(w.Simulate);
                    WaitFor(() => sim.Snapshot.Held);
                }
                var old = sim.Snapshot.Observation!.Value;
                Press(w.ViewChanges);
                Click(w,"Restore");
                Click(w,"Return");
                Check(w.Trial == initial && !sim.Snapshot.Held && !sim.Snapshot.Confirmed &&
                    sim.Observe(old) == HoldChange.Ignored && !sim.Confirm(old.Frame), "stale restored binding");
                if (!enabled) continue;
                WaitFor(() => w.Confirm.IsEnabled);
                Press(w.Confirm);
                WaitFor(() => sim.Snapshot.LeftEye.Reason == DecisionReason.NeedNatural);
                Check(!sim.Snapshot.Held, "continuous lock replayed");
                Press(w.Relax);
                WaitFor(() => sim.Snapshot.LeftEye.Reason == DecisionReason.Natural);
                Press(w.Simulate);
                WaitFor(() => sim.Snapshot.LeftEye.ActiveBinding == Pad("A"));
            }
            finally { CloseTrial(w); }
        }
    }

    private static void Reassign()
    {
        var initial = TrialSettings.Empty with { RightEye = Rule("B") with { Enabled=false }, Brows = Rule("X") };
        foreach (bool unbind in new[] { true,false })
        {
            var w = OpenShell(initial);
            try
            {
                Press(w.RightEye.Choose);
                Press(w.BindingButton);
                if (unbind) Click(w,"Unbind"); else Pick(w,Pad("A"));
                Press(w.Brows.Choose);
                Press(w.BindingButton);
                Pick(w,Pad("B"));
                var draft = w.Trial;
                Check(draft.Brows.Binding == Pad("B") && !draft.RightEye.Enabled, "key unavailable");
                Press(w.ViewChanges);
                Press(Find(w,"Restore",w.Workspace.Changes.Single(x =>
                    x.Action == FaceAction.RightEye && x.Field == TrialField.Binding)));
                w.UpdateLayout();
                Check(HasText(w.DetailArea,"双方绑定保留") && w.Trial == draft, "overwrote other owner");
                Click(w,"Return");
                Press(w.Discard);
                Check(w.Trial == initial && !w.Workspace.Dirty, "discard kept reassignment");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CompactJourney(string evidence)
    {
        var store = new MemoryValidationStore();
        var w = OpenReviewWindow(store);
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            VerifyLayout(w);
            Press(w.BindingButton);
            Pick(w,Pad("A"));
            Press(w.LeftEye.Switch);
            Press(w.Play);
            ConfirmFresh(w);
            Press(w.Simulate);
            WaitFor(() => w.Session!.Snapshot.Held);
            Press(w.ViewChanges);
            Click(w,"Restore");
            Click(w,"Return");
            Check(!w.Session!.Snapshot.Held && !w.Workspace.Dirty, "restore left key");
            WaitFor(() => w.Confirm.IsEnabled);
            Press(w.Confirm);
            Press(w.Relax);
            BeginWindowSample(w,0);
            WaitFor(() => w.Workspace.Candidate != null);
            VerifyLayout(w);
            Click(w,"AcceptCalibration");
            WaitFor(() => w.Workspace.Pending == null);
            Click(w,"CancelCalibration");
            var confirmed = store.Read().Calibration;
            Check(confirmed.LeftEye != null, "lost calibration");
            Press(w.CameraTab);
            CheckHit(w,w.ManualArea,w.Zoom);
            Press(w.ManualArea);
            w.UpdateLayout();
            w.PickCorner(w.Scene.Mapping.Display(new(100,40)));
            w.PickCorner(w.Scene.Mapping.Display(new(540,440)));
            CheckHit(w,Find(w,"ConfirmArea"),w.Release,w.ExitButton);
            Click(w,"ConfirmArea");
            Click(w,"GoCamera");
            Check(w.Trial.Area == new CaptureArea(100,40,540,440), "area missing");
            Press(w.ActionsTab);
            Press(w.FaultTab);
            Click(w,"FailNextSave");
            Press(w.ExitButton);
            Click(w,"Commit");
            WaitFor(() => w.Workspace.Pending == null);
            VerifyLayout(w);
            Check(w.IsVisible && HasText(w.DetailArea,"尚未退出") &&
                store.Read().Settings.Area == null, "closed or published on failure");
            Render(w,evidence,"journey-retry");
            CheckHit(w,Find(w,"Commit"),Find(w,"Abandon"),Find(w,"Return"),w.Release);
            Click(w,"Commit");
            WaitFor(() => !w.IsVisible);
            Check(store.Read().Settings.Area == new CaptureArea(100,40,540,440) &&
                store.Read().Calibration == confirmed, "retry lost data");
        }
        finally { CloseTrial(w); }
    }

    private static void BlockedDispatcher()
    {
        // Isolate the mouse deadline from the independent health deadlines for this test only.
        var plan = Five with { JawLeft = new(true,Mouse("Left"),Toggle),
            JawRight = new(true,Mouse("Right"),Toggle), Safety = new(MouseSeconds:30), MaxSampleGap = Ms(500) };
        var health = Limits with { Heartbeat = Ms(45000), Capture = Ms(45000), Inference = Ms(45000) };
        using var sim = new ScheduledSimulation(health,plan);
        StartTimed(sim);
        sim.Observe(TimedInput(sim,3,LeftJaw));
        var due = sim.Snapshot.Next ?? throw new InvalidOperationException("no mouse deadline");
        Check(sim.Snapshot.JawLeft.Contributing && due - sim.Snapshot.Now == Ms(30000), "wrong first deadline");
        sim.Observe(TimedInput(sim,4,Neutral));
        Thread.Sleep(120);
        sim.Observe(TimedInput(sim,5,RightJaw));
        Check(sim.Snapshot is { JawLeft.Contributing:true, JawRight.Contributing:true } &&
            sim.Snapshot.Next == due, "second holder changed deadline");
        Thread.Sleep(due - sim.Elapsed + Ms(250));
        var after = sim.Snapshot;
        Check(after.Active && !after.Held && after.Now >= due, "dispatcher required");
        Console.WriteLine($"  two face mouse locks, no UI loop or frames, wake {(after.Now-due).TotalMilliseconds:F1} ms after first deadline");
    }
}
