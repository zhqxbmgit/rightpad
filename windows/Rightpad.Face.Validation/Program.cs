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
        var window = new MainWindow();
        if (args.Length == 0) return app.Run(window);

        // Exercise the actual apphost and dispatcher without taking desktop focus.
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -32000;
        window.ShowActivated = window.ShowInTaskbar = false;
        window.Opacity = 0;
        bool passed = false;
        window.Loaded += (_, _) => window.StartExample();
        window.ExampleFinished += ok =>
        {
            passed = ok;
            window.Close();
        };
        app.Run(window);
        return passed ? 0 : 1;
    }
}
