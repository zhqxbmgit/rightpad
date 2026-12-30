#if DESK_CHECK == DESK_LOCAL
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
#if DESK_CHECK
    internal static readonly string Root = Directory.GetParent(
        Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.Parent!.FullName;
    internal static string Scratch => Path.Combine(Root, "scratch");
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

    // Called only by the dedicated read-only model button. No discovery on startup.
    internal static LocalStore Store() => LocalStore.Open(
        @"C:\rightpad-personal\face", @"C:\rightpad", @"C:\rightpad-artifacts");
    private const string LockName = @"Global\Rightpad.EyeTcn.v1";
#endif

    [STAThread]
    private static int Main(string[] args)
    {
        if (!Environment.Is64BitProcess) return 64;
        Environment.SetEnvironmentVariable("CUDA_VISIBLE_DEVICES", "-1");
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
#if DESK_CHECK
        if (!System.Text.RegularExpressions.Regex.IsMatch(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
            @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\\candidate\\Verify\z"))
            return 64;
        bool testing = args is ["--first" or "--reopen" or "--verify" or "--busy"] && Console.IsOutputRedirected;
#else
        const bool testing = false;
#endif
        if (!testing && (args.Length != 0 || !Environment.UserInteractive || !Desktop.Available())) return 64;
        try
        {
            using var mutex = new Mutex(false, LockName);
            bool owned;
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned)
            {
                if (!testing) MessageBox.Show("已有面部程序在运行。请从任务栏返回该窗口。", "面部辅助输入");
                return 65;
            }
            try
            {
#if DESK_CHECK
                if (testing) return Panel.Check(args[0]);
#endif
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                try
                {
                    using var panel = new Panel(new ActionSettings(Settings), Store, Desktop.Available);
                    panel.ShowDesk();
                }
                finally { app.Shutdown(); }
                return 0;
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception e)
        {
#if DESK_CHECK
            if (testing) { Console.Error.WriteLine(e); return 1; }
#endif
            _ = e;
            MessageBox.Show("面部辅助输入无法继续，模拟已停止。请关闭后重新打开。", "面部辅助输入");
            return 67;
        }
    }
}
