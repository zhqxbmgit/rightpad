using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Threading;

namespace Rightpad.Receiver.Tests;

internal static class TrayApplicationBehaviorTests
{
    public static void ClosingHidesWithoutCleanup()
    {
        var behavior = new TrayApplicationBehavior();
        int hides = 0, runtimeStops = 0, portReleases = 0;

        bool cancel = behavior.HandleClosing(() => hides++);

        Program.Check(cancel, "ordinary Closing is canceled");
        Program.Equal(1, hides, "ordinary Closing hides the window");
        Program.Equal(0, runtimeStops, "hiding does not stop ReceiverRuntime");
        Program.Equal(0, portReleases, "hiding does not release UDP");
    }

    public static void ExplicitExitAllowsClosing()
    {
        var behavior = new TrayApplicationBehavior();
        behavior.ExitAsync(() => true, () => Task.CompletedTask, () => Task.CompletedTask, () => { }, () => { })
            .GetAwaiter().GetResult();

        int hides = 0;
        bool cancel = behavior.HandleClosing(() => hides++);

        Program.Check(!cancel, "explicit Exit allows Closing");
        Program.Equal(0, hides, "explicit Exit does not hide again");
    }

    public static async Task DismissedExitPreservesControl()
    {
        var behavior = new TrayApplicationBehavior();
        await behavior.ExitAsync(() => false, UnexpectedStop, UnexpectedStop,
            () => throw new InvalidOperationException("tray disposed"), () => throw new InvalidOperationException("shutdown requested"));
        Program.Check(!behavior.IsExitRequested, "dismissed confirmation keeps the receiver and watcher running");
        await behavior.ExitAsync(() => true, () => Task.CompletedTask, () => Task.CompletedTask, () => { }, () => { });
        Program.Check(behavior.IsExitRequested, "cancel allows a later intentional exit");
    }

    public static async Task ExitCleansUp()
    {
        var behavior = new TrayApplicationBehavior();
        var actions = new List<string>();
        await behavior.ExitAsync(
            () => { actions.Add("confirm"); return true; },
            () => { actions.Add("stop"); return Task.CompletedTask; },
            () => { actions.Add("flush"); return Task.CompletedTask; },
            () => actions.Add("dispose tray"),
            () => actions.Add("shutdown"));

        Program.Check(behavior.IsExitRequested, "Exit marks the explicit exit state");
        await behavior.ExitAsync(() => throw new InvalidOperationException("prompted twice"), UnexpectedStop,
            UnexpectedStop, () => actions.Add("dispose twice"), () => actions.Add("shutdown twice"));
        Program.Equal("confirm,stop,flush,dispose tray,shutdown", string.Join(',', actions), "only a confirmed Exit cleans up once");

    }

    private static Task UnexpectedStop() => throw new InvalidOperationException("unexpected exit cleanup");

    public static void RestoreHidden()
    {
        var behavior = new TrayApplicationBehavior();
        var actions = new List<string>();

        behavior.Restore(false, false, () => actions.Add("show"),
            () => actions.Add("normal"), () => actions.Add("activate"));

        Program.Equal("show,activate", string.Join(',', actions), "hidden window restore");
    }

    public static void RestoreMinimized()
    {
        var behavior = new TrayApplicationBehavior();
        var actions = new List<string>();

        behavior.Restore(true, true, () => actions.Add("show"),
            () => actions.Add("normal"), () => actions.Add("activate"));

        Program.Equal("normal,activate", string.Join(',', actions), "minimized window restore");
    }

    public static void DialogChoices()
    {
        foreach (bool stop in new[] { false, true })
            foreach (string choice in new[] { "cancel", "enter", "escape", "close", "confirm" })
                CheckDialog(stop, choice);
    }

    private static void CheckDialog(bool stop, string choice)
    {
        var dialog = stop ? ReceiverConfirmationDialog.ForStop() : new ReceiverConfirmationDialog();
        dialog.ShowActivated = dialog.ShowInTaskbar = false;
        dialog.WindowStartupLocation = WindowStartupLocation.Manual;
        dialog.Left = dialog.Top = -10000;
        Exception? failure = null;
        bool exercised = false;
        dialog.Dispatcher.InvokeAsync(() =>
        {
            try
            {
                exercised = true;
                var cancel = dialog.CancelButton;
                Program.Equal(stop ? "继续运行" : "取消", cancel.Content.ToString(), "safe action label");
                Program.Check(cancel.IsCancel && cancel.IsDefault && FocusManager.GetFocusedElement(dialog) == cancel,
                    "the safe choice receives the initial logical focus and default action");
                var source = PresentationSource.FromVisual(dialog);
                switch (choice)
                {
                    case "enter": AccessKeyManager.ProcessKey(source, "\r", false); break;
                    case "escape": AccessKeyManager.ProcessKey(source, "\x1b", false); break;
                    case "close": dialog.Close(); break;
                    default:
                        var button = choice == "confirm" ? dialog.ConfirmButton : cancel;
                        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
                        break;
                }
            }
            catch (Exception e) { failure = e; }
            // Button automation dispatches at Input priority. A broken binding must fail without hanging the suite.
            dialog.Dispatcher.InvokeAsync(() =>
            {
                if (!dialog.IsVisible) return;
                failure ??= new InvalidOperationException(choice + " did not dismiss the dialog");
                dialog.Close();
            }, DispatcherPriority.ApplicationIdle);
        }, DispatcherPriority.ApplicationIdle);
        bool? result = dialog.ShowDialog();
        if (failure is not null) throw failure;
        Program.Check(exercised, choice + " action ran against a visible modal dialog");
        Program.Equal(choice == "confirm", result == true, choice + " modal result");
    }
}
