using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Rightpad.Face.Demonstration;

internal static class Entry
{
    internal static bool Claimed { get; private set; }
    internal const string Results = @"C:\rightpad-artifacts\test-results";
    internal const string Runtime = Results + @"\20261227-face-guided-core-r1\candidate\runtime";
    internal static readonly string Here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    internal static readonly string TaskPath = Directory.GetParent(Here)?.Parent?.FullName ?? "";
    internal static readonly string Evidence = Path.Combine(TaskPath, "evidence");

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        bool fixture = Here == Path.Combine(TaskPath, "candidate", "check");
        try
        {
            if (!Regex.IsMatch(TaskPath, @"\AC:\\rightpad-artifacts\\test-results\\20261227-face-choices-r[1-9][0-9]*\z"))
                return 64;
            if (Here == Path.Combine(TaskPath, "candidate", "once") && args is ["--proof" or "--once"])
            {
                string receipt = Receipt.VerifyPackage();
                if (args[0] == "--proof")
                {
                    Console.WriteLine(receipt);
                    return 0;
                }
                Receipt.Authorize(receipt);
                Claimed = true;
                return ShowOnce();
            }
            if (fixture && args is ["--check"] && !File.Exists(Path.Combine(Here, "TinyVideo.exe")))
            {
                Checks.Run();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                WindowChecks.Run();
                app.Shutdown();
                return 0;
            }
            if (fixture && args is ["--locate" or "--rehearse"] && !File.Exists(Path.Combine(Here, "TinyVideo.exe")))
            {
                var drawn = Enumerable.Range(0,4).Select(i => DrawnFace.Create(Evidence, i)).ToArray();
                try
                {
                    AlignmentChecks.Run(drawn);
                    Task.Run(() => LocationChecks.Run(drawn)).GetAwaiter().GetResult();
                    if (args[0] == "--rehearse")
                    {
                        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                        Rehearsal.Run(drawn);
                        app.Shutdown();
                    }
                }
                finally { foreach (var image in drawn) Array.Clear(image); }
                Console.WriteLine("PASS generated locator checks");
                return 0;
            }
            return 64;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(fixture ? ex.ToString() : "FAIL guided session");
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
            using var session = new Session(Session.Hardware);
            var window = new GuideWindow(session, false);
            int code = app.Run(window);
            session.Stop();
            session.Completion.GetAwaiter().GetResult();
            success = code == 0 && !window.Failed && session.Failure == null &&
                      session.Book.Clear && !log.Invalid && window.Ended && window.Empty;
            if (success) shared = window.SharedResult;
        }
        catch { success = false; }
        original.WriteLine(success ? "PASS guided shutdown" : "FAIL guided shutdown");
        // The launcher decodes this one optional line separately, after
        // verifying shutdown. It never goes through the technical log.
        if (success && shared != null) original.WriteLine(shared);
        return success ? 0 : 1;
    }
}
