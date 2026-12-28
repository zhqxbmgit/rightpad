global using Entry = Rightpad.Face.PersonalFit.Host;
global using Guide = Rightpad.Face.PersonalFit.FitRun;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Media;

namespace Rightpad.Face.PersonalFit;

internal enum Use { None, Train, Lamps, Manage }

// The two aliases adapt the existing same-frame bridge and candidate
// picker without touching the signed-off demonstration source or packages.
internal static class Host
{
    internal const string Results = @"C:\rightpad-artifacts\test-results";
    internal const string Runtime = Results + @"\20261227-face-guided-core-r1\candidate\runtime";
    internal static readonly string Here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string Package = Directory.GetParent(Here)?.Parent?.FullName ?? "";
    internal static string TaskPath { get; private set; } = Package;
    internal static readonly string Evidence = Path.Combine(Package,"evidence");
    internal static Use Mode { get; private set; }
    internal static int Rounds { get; private set; } = 1;
    internal static bool AllowSave { get; private set; }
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
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_AUTOFIT_ONCE")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_AUTOFIT_SCOPE"));
        try
        {
            if (!Regex.IsMatch(TaskPath,@"\AC:\\rightpad-artifacts\\test-results\\20261227-face-autofit-r[1-9][0-9]*\z"))
                return 64;
            if (Here == Path.Combine(TaskPath,"candidate","once") && args is ["--proof" or "--proof-cpu" or "--once"])
            {
                bool proof = args[0] != "--once";
                var scope = proof ? null : Receipt.Scope();
                bool train = proof ? args[0] == "--proof" : scope!.Mode == Use.Train;
                var receipt = Receipt.VerifyPackage(train);
                if (proof)
                {
                    Console.WriteLine(receipt);
                    return 0;
                }
                using var exclusive = new Mutex(false,@"Global\Rightpad.EyeModels.v1");
                try { if (!exclusive.WaitOne(0)) return 65; }
                catch (AbandonedMutexException) { }
                try
                {
                    Receipt.Authorize(receipt,scope!);
                    Mode=scope!.Mode;
                    AllowSave=scope.Save;
                    Rounds=scope.Rounds;
                    LightsAllowed=scope.Lights;
                    TaskPath=Path.Combine(Package,"scratch",scope.Id);
                    Claimed = true;
                    return ShowOnce();
                }
                finally { exclusive.ReleaseMutex(); }
            }
            if (fixture && args is ["--seed"])
            {
                TimedChecks.Seed().GetAwaiter().GetResult();
                return 0;
            }
            if (fixture && args is ["--rounds" or "--reopen" or "--reload-lamps"])
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (args[0]=="--rounds") LibraryChecks.Rounds();
                else if (args[0]=="--reopen") LibraryChecks.Reopen();
                else TimedChecks.Reload();
                app.Shutdown();
                return 0;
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
            if (Mode == Use.Manage)
                success = app.Run(new VersionWindow(Vault.Local()))==0 && !log.Invalid;
            else
            {
                FitRun? active=null;
                try
                {
                    var vault=Vault.Local();
                    active=Mode==Use.Lamps
                        ? new FitRun(Source.Device,true,loaded:vault.Current())
                        : new FitRun(Source.Device,LightsAllowed,rounds:Rounds,compare:vault,allowSave:AllowSave);
                }
                catch { app.Run(new VersionWindow(null)); }
                if(active==null) success=false;
                else
                {
                    using var run=active;
                    var window = new FitWindow(run);
                    int code = app.Run(window);
                    run.Dispose();
                    success = code == 0 && window.Ended && !window.Failed && window.Empty && run.Clear &&
                        run.Snapshot.Stage == Stage.Stopped && !log.Invalid;
                    if (success) shared = window.Shared;
                }
            }
        }
        catch { success = false; }
        original.WriteLine(success ? "PASS fit shutdown" : "FAIL fit shutdown");
        // Only the opt-in status may follow a successful, verified release.
        if (success && shared != null) original.WriteLine(shared);
        return success ? 0 : 1;
    }
}
