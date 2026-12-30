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
    private static string LockName => @"Local\Rightpad.Face.SingleDesk.Check." + Path.GetFileName(Root);
    internal static int Opens;
    internal static LocalStore Store()
    {
        Interlocked.Increment(ref Opens);
        return LocalStore.Generated(Path.Combine(Scratch, "copies", "onset"));
    }
#else
    private const string LockName = @"Global\Rightpad.EyeTcn.v1";
    private static string Settings
    {
        get
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!Path.IsPathFullyQualified(local) || local.StartsWith(@"\\"))
                throw new IOException();
            return Path.Combine(local, "Rightpad.Face.Desk");
        }
    }

    // Only Recognition.Produce calls this, after an explicit Start. Refresh the
    // device binding per run, including when the same window is used again.
    internal static LocalStore Store()
    {
        TailDevice.Bind();
        return LocalStore.Open(@"C:\rightpad-personal\face", @"C:\rightpad", @"C:\rightpad-artifacts");
    }
#endif

    [STAThread]
    private static int Main(string[] args)
    {
        string path = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if (!Environment.Is64BitProcess || !System.Text.RegularExpressions.Regex.IsMatch(Root,
            @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\z")) return 64;
        Environment.SetEnvironmentVariable("CUDA_VISIBLE_DEVICES", "-1");
        Environment.SetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE", null);
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
#if DESK_CHECK
        if (path != Path.Combine(Root, "candidate", "Verify") || !Console.IsOutputRedirected ||
            args is not ["--first" or "--reopen" or "--discard" or "--verify" or "--cycles" or "--fault" or "--busy"])
            return 64;
#else
        bool supervised = args is ["--panel"] && Console.IsOutputRedirected && Console.IsErrorRedirected &&
            Environment.GetEnvironmentVariable("RIGHTPAD_SINGLE_DESK") == Path.GetFileName(Root);
        if (path != Path.Combine(Root, "candidate", "Local") || (!supervised && args.Length != 0) ||
            !Environment.UserInteractive || !Desktop.Available() ||
            new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)) return 64;
        if (!supervised) Console.SetOut(TextWriter.Null);
#endif
        try
        {
            using var mutex = new Mutex(false, LockName);
            bool owned;
            try { owned = mutex.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned)
            {
#if DESK_LIVE
                if (!supervised) MessageBox.Show("已有面部程序在运行。请从任务栏返回该窗口。", "面部辅助输入");
#endif
                return 65;
            }
            try
            {
#if DESK_CHECK
                return Panel.Check(args[0]);
#else
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                try
                {
                    using var panel = new Panel(new ActionSettings(Settings), Desktop.Available, supervised);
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
            if (!supervised) MessageBox.Show("面部辅助输入已停止，模拟动作已松开。请重新打开。", "面部辅助输入");
            else Console.Error.WriteLine("STOP panel");
#endif
            return 67;
        }
    }
}
