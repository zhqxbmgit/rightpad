#if DESK_CHECK == DESK_LIVE
#error Choose exactly one isolated build.
#endif
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Portable;

namespace Rightpad.Face.EyeActions;

internal static class Program
{
    internal static readonly string Root = Directory.GetParent(
        Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.Parent!.FullName;
    internal static string Scratch => Path.Combine(Root, "scratch");
#if DESK_CHECK
    internal static string Settings => Path.Combine(Scratch, "desk");
    internal static LocalStore Store() => LocalStore.Generated(Path.Combine(Scratch, "copies", "onset"));
    private static string LockName => @"Local\Rightpad.Face.Desk.Check." + Path.GetFileName(Root);
#else
    internal static string Settings
    {
        get
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!Path.IsPathFullyQualified(local) || !Path.IsPathRooted(local) || local.StartsWith(@"\\"))
                throw new IOException();
            return Path.Combine(local, "Rightpad.Face.Desk");
        }
    }

    // Called only by the explicit start command. No discovery on startup.
    internal static LocalStore Store() => LocalStore.Open(
        @"C:\rightpad-personal\face", @"C:\rightpad", @"C:\rightpad-artifacts");
    private const string LockName = @"Global\Rightpad.EyeTcn.v1";
#endif


    [STAThread]
    private static int Main(string[] args)
    {
        if (!Environment.Is64BitProcess || !Console.IsOutputRedirected ||
            !System.Text.RegularExpressions.Regex.IsMatch(Root,
            @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\z")) return 64;
        string path = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        Environment.SetEnvironmentVariable("CUDA_VISIBLE_DEVICES", "-1");
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
#if DESK_CHECK
        if (path != Path.Combine(Root, "candidate", "Verify") ||
            args is not ["--first" or "--reopen" or "--verify" or "--busy"]) return 64;
#else
        if (path != Path.Combine(Root, "candidate", "Live") || args is not ["--panel"] ||
            Environment.GetEnvironmentVariable("RIGHTPAD_DESK_TRIAL") != Path.GetFileName(Root) ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !Environment.UserInteractive || !Desktop.Available()) return 64;
#endif
        try
        {
            using var mutex = new Mutex(false, LockName);
            bool owned;
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned) return 65;
            try
            {
#if DESK_CHECK
                return Panel.Check(args[0]);
#else
                string? previous = Environment.GetEnvironmentVariable("RIGHTPAD_DESK_PREVIOUS");
                if (previous == null)
                {
                    using var claim = File.Open(Path.Combine(Root,"evidence","claimed"),FileMode.CreateNew);
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                try
                {
                    using var panel = new Panel(new ActionSettings(Settings), Store, Desktop.Available, previous);
                    panel.ShowDesk();
                    panel.Finish();
                }
                finally { app.Shutdown(); }
                Console.WriteLine("CLOSED");
                return 0;
#endif
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception e)
        {
#if DESK_CHECK
            Console.Error.WriteLine(e);
#else
            _ = e;
            Console.Error.WriteLine("STOP panel");
#endif
            return 67;
        }
    }
}
