using System;
using System.Threading;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void ReviewExit(string evidence)
    {
        foreach (bool footer in new[] { false, true })
        foreach (int count in new[] { 0, 1, 2 })
        {
            var original = Initial with { Settings = ReviewBaseline, Calibration = Summary(new(1,1,ReviewBaseline.Capture)) };
            var store = new MemoryValidationStore(original);
            var w = OpenReviewWindow(store);
            try
            {
                void Exit() { if (footer) Press(w.ExitButton); else w.Close(); }
                if (count == 0)
                {
                    Press(w.Play);
                    OfferSample(w.Workspace, new(LeftEye: new(w.Workspace.Basis, 90)));
                    Exit();
                    Check(!w.IsVisible && w.Workspace.Candidate == null && store.Read() == original, "candidate saved");
                    continue;
                }
                Press(w.Easier);
                if (count == 2) Press(w.ToggleButton);
                var draft = w.Trial;
                Exit();
                Check(w.IsVisible && w.Workspace.Exit == ExitState.Choose && !w.ActionsTab.IsEnabled, "no exit choice");
                if (count == 2 && footer) Render(w,evidence,"exit");
                Click(w,"Return");
                Check(w.Trial == draft && w.Workspace.Exit == ExitState.Open && w.ActionsTab.IsEnabled, "lost on return");
                Exit();
                Click(w,footer ? "Commit" : "Abandon");
                WaitFor(() => !w.IsVisible);
                Check(store.Read().Calibration == original.Calibration &&
                    store.Read().Settings == (footer ? draft : original.Settings), "exit publication");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void LateReview(string evidence)
    {
        var store = new MemoryValidationStore(Initial with { Settings = ReviewBaseline });
        Action? receipt = null;
        var w = OpenReviewWindow(store, callback => receipt = callback);
        try
        {
            Press(w.Easier);
            Press(w.Easier);
            w.NextWriteFault = WriteFault.Interrupted;
            w.Close();
            Click(w,"Commit");
            var old = receipt!;
            Check(!w.SaveButton.IsEnabled && !w.Discard.IsEnabled && w.Workspace.Save() == SaveResult.Busy, "duplicate");
            w.Close();
            Check(w.IsVisible && w.Workspace.Pending?.Purpose == SavePurpose.Exit, "closed mid-write");
            old();
            w.Surface.UpdateLayout();
            Check(w.IsVisible && HasText(w.DetailArea,"尚未退出") && store.Read().Settings == ReviewBaseline, "failure exit");
            Render(w,evidence,"exit-failed");
            Click(w,"Commit");
            var success = receipt!;
            old();
            Check(w.Workspace.Pending?.Purpose == SavePurpose.Exit, "old completion consumed retry");
            Press(w.Easier);
            success();
            Check(w.IsVisible && w.Trial.LeftEye.Trigger == 50 && store.Read().Settings.LeftEye.Trigger == 55 &&
                w.Workspace.Dirty && w.Workspace.Exit == ExitState.Open, "late completion");
            Render(w,evidence,"newer");
            Click(w,"Return");
            Press(w.ExitButton);
            Click(w,"Commit");
            receipt!();
            success();
            Check(!w.IsVisible && store.Read().Settings.LeftEye.Trigger == 50 && store.Read().Revision == 5, "retry exit");
        }
        finally { CloseTrial(w); }
    }

    private static void ReviewProtection()
    {
        var w = OpenShell(Fixture(TriggerMode.Toggle));
        try
        {
            Press(w.Easier);
            var sim = ShellHold(w);
            w.Close();
            Check(w.Pause.IsEnabled && w.Release.IsEnabled && sim.Snapshot.Held, "exit blocked protection");
            Thread.Sleep(1120);
            Check(sim.Snapshot is { Active: true, Held: false }, "expiry blocked");
            Press(w.Pause);
            Press(w.Release);
            Check(sim.Snapshot.Mode == SimulationMode.Paused && w.Workspace.Exit == ExitState.Choose,"lost pause");
            Click(w,"Abandon");
            Check(!sim.Snapshot.Active && sim.Snapshot.Next == null, "leaked deadline");
        }
        finally { CloseTrial(w); }

        Action? receipt = null;
        var store = new MemoryValidationStore(Initial with { Settings = Fixture(TriggerMode.Tap) });
        var tap = OpenReviewWindow(store, callback => receipt = callback);
        try
        {
            Press(tap.Easier);
            Press(tap.SaveButton);
            var sim = ShellHold(tap);
            Thread.Sleep(180);
            Check(!sim.Snapshot.Held && tap.Workspace.Pending != null, "tap blocked by pending write");
            sim.Fail(sim.Snapshot.Version, ExampleFault.WorkerExited);
            receipt!();
            Check(!sim.Snapshot.Active && !tap.Workspace.Dirty, "save revived fault");
            tap.Close();
            receipt!();
            Check(!tap.IsVisible && tap.Session == null && store.Read().Revision == 4, "stale callback");
        }
        finally { CloseTrial(tap); }

        using var owner = new ValidationWorkspace(store);
        var session = owner.StartExample(Limits);
        StartTimed(session);
        OfferSample(owner, Summary(owner.Basis));
        Check(owner.ConfirmCalibration() == SaveResult.Started, "candidate not staged");
        var next = TimedInput(session,3,Neutral) with { Track = 99 };
        session.Observe(next);
        Check(session.Confirm(next.Frame) && owner.Complete(owner.Pending!) == SaveResult.Stale &&
            store.Read().Revision == 4 && owner.Candidate == null, "new target inherited old result");
        foreach (bool cancel in new[] { true, false })
        {
            OfferSample(owner, Summary(owner.Basis));
            Check(owner.ConfirmCalibration() == SaveResult.Started, "retry not staged");
            var late = owner.Pending!;
            if (cancel) owner.CancelCalibration();
            else session.ReleaseAll(session.Snapshot.Version);
            Check(owner.Complete(late) == SaveResult.Stale && owner.Candidate == null &&
                store.Read().Revision == 4, "cancelled result was published");
        }
    }

    private static void SmallReview(string evidence)
    {
        var w = OpenShell();
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            Press(w.BindingButton);
            Pick(w,Pad("B"));
            Press(w.LeftEye.Switch);
            Press(w.TapButton);
            Press(w.Advanced);
            Click(w,"Less",0);
            Click(w,"Back");
            Press(w.FaultTab);
            Click(w,"FailNextSave");
            Press(w.ViewChanges);
            VerifyLayout(w);
            Render(w,evidence,"small-review");
            Click(w,"Later");
            VerifyLayout(w);
            Render(w,evidence,"small-page");
            Click(w,"Earlier");
            Click(w,"Restore");
            VerifyLayout(w);
            Click(w,"Commit");
            WaitFor(() => w.Workspace.Pending == null);
            VerifyLayout(w);
            Render(w,evidence,"small-failed");
            Click(w,"Return");
            Press(w.ExitButton);
            VerifyLayout(w);
            Render(w,evidence,"small-exit");
            Click(w,"Abandon");
            Check(!w.IsVisible,"small exit");
        }
        finally { CloseTrial(w); }
    }
}
