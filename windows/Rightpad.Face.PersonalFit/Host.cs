global using Entry = Rightpad.Face.PersonalFit.Host;
global using Guide = Rightpad.Face.PersonalFit.FitRun;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Media;

namespace Rightpad.Face.PersonalFit;

// The two aliases adapt the existing same-frame bridge and candidate
// picker without touching the signed-off demonstration source or packages.
internal static class Host
{
    internal const string Results = @"C:\rightpad-artifacts\test-results";
    internal const string Runtime = Results + @"\20261227-face-guided-core-r1\candidate\runtime";
    internal static readonly string Here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    internal static readonly string TaskPath = Directory.GetParent(Here)?.Parent?.FullName ?? "";
    internal static readonly string Evidence = Path.Combine(TaskPath,"evidence");
    internal static bool Claimed { get; private set; }
    internal static bool LightsAllowed { get; private set; }

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        bool fixture = Here == Path.Combine(TaskPath,"candidate","check") &&
            !Path.Exists(Path.Combine(Here,"TinyVideo.exe")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_FIT_ONCE")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_FIT_LIGHTS"));
        try
        {
            if (!Regex.IsMatch(TaskPath,@"\AC:\\rightpad-artifacts\\test-results\\20261227-face-fit-r[1-9][0-9]*\z"))
                return 64;
            if (Here == Path.Combine(TaskPath,"candidate","once") && args is ["--proof" or "--once"])
            {
                var receipt = Receipt.VerifyPackage();
                if (args[0] == "--proof")
                {
                    Console.WriteLine(receipt);
                    return 0;
                }
                LightsAllowed = Receipt.Authorize(receipt);
                Claimed = true;
                return ShowOnce();
            }
            if (fixture && args is ["--check"])
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LogicChecks.Run();
                app.Shutdown();
                return 0;
            }
            if (fixture && args is ["--learn"])
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Task.Run(LearningChecks.Run).GetAwaiter().GetResult();
                LogicChecks.TrainingRoutes();
                app.Shutdown();
                Console.WriteLine("PASS in-memory synthetic GPU fit and CPU inference");
                return 0;
            }
            if (fixture && args is ["--rehearse" or "--minute"])
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                TimedChecks.Run(args[0] == "--minute");
                app.Shutdown();
                return 0;
            }
            return 64;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(fixture ? e.ToString() : "FAIL fit session");
            return 1;
        }
    }

    private static int ShowOnce()
    {
        var original = Console.Out;
        var log = new ReleaseLog(original);
        Console.SetOut(log);
        Console.SetError(TextWriter.Null);
        string? shared = null;
        bool success;
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            using var run = new FitRun(Source.Device,LightsAllowed);
            var window = new FitWindow(run);
            int code = app.Run(window);
            run.Dispose();
            success = code == 0 && window.Ended && !window.Failed && window.Empty && run.Clear &&
                run.Snapshot.Stage == Stage.Stopped && !log.Invalid;
            if (success) shared = window.Shared;
        }
        catch { success = false; }
        original.WriteLine(success ? "PASS fit shutdown" : "FAIL fit shutdown");
        // Only the opt-in status may follow a successful, verified release.
        if (success && shared != null) original.WriteLine(shared);
        return success ? 0 : 1;
    }
}
