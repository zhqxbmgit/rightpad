using System;
using System.Windows;

namespace Rightpad.Face.Validation;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length != 0 && args is not ["--verify-example"]) return 2;
        var app = new Application();
        if (args.Length == 0) return app.Run(new ValidationWindow());

        // Keep the original five-step regression separate from the unconfigured first run.
        var window = new MainWindow();
        var shell = new ValidationWindow();

        // Include the normal startup surface in the candidate's module audit.
        foreach (Window view in new Window[] { window, shell })
        {
            view.WindowStartupLocation = WindowStartupLocation.Manual;
            view.Left = view.Top = -32000;
            view.ShowActivated = view.ShowInTaskbar = false;
            view.Opacity = 0;
        }
        bool passed = false;
        window.Loaded += (_, _) =>
        {
            shell.Show();
            window.StartExample();
        };
        window.ExampleFinished += ok =>
        {
            passed = ok && shell.IsLoaded && shell.Session == null && !shell.CameraOff.IsEnabled;
            shell.Close();
            window.Close();
        };
        app.Run(window);
        return passed ? 0 : 1;
    }
}
