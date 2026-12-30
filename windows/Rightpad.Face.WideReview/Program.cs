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
    private const string LockName = @"Global\Rightpad.EyeTcn.v1";

    [STAThread]
    private static int Main(string[] args)
    {
        if (!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1" ||
            !System.Text.RegularExpressions.Regex.IsMatch(Root,
            @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\z")) return 64;
        string path = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
#if DESK_CHECK
        if (path != Path.Combine(Root, "candidate", "check")) return 64;
        if (args is ["--notice"])
        {
            try { Panel.CheckNotice(true); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e); return 67; }
        }
        if (args is not ["--verify"]) return 64;
#else
        if (path != Path.Combine(Root, "candidate", "once") || args is not ["--retest"] ||
            Environment.GetEnvironmentVariable("RIGHTPAD_WIDE_RETEST") != Path.GetFileName(Root) ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !Environment.UserInteractive || !Desktop.Available()) return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_WIDE_RETEST",null);
#endif
        try
        {
            using var mutex = new Mutex(false,LockName);
            try { if (!mutex.WaitOne(0)) return 65; } catch (AbandonedMutexException) { }
            try
            {
                TcnTrial.Trainer.NoGame();
#if DESK_CHECK
                var store = LocalStore.Generated(Path.Combine(Scratch,"copies","onset"));
                Panel.Seed(store);
#else
                using (File.Open(Path.Combine(Root,"evidence","claimed"),FileMode.CreateNew)) { }
                var store = LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
#endif
                // Before the dispatcher exists, finish training, acknowledge exit,
                // verify the CPU stream, then dispose all lesson buffers.
                using (var wide = Adapt.Program.Prepare(store,out var summary))
                {
                    var cpu = wide.Model.Cpu;
                    Require(cpu.Empty);
                    Console.WriteLine("CHECKED wide");
#if DESK_CHECK
                    Panel.Check(cpu,summary);
#else
                    if (!Desktop.Available()) return 66;
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    try
                    {
                        using var panel = new Panel(cpu,Desktop.Available);
                        panel.ShowDesk();
                        Require(cpu.Empty);
                        panel.Finish(summary);
                    }
                    finally { app.Shutdown(); }
#endif
                }
                Console.WriteLine("CLOSED");
                return 0;
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception e)
        {
#if DESK_CHECK
            Console.Error.WriteLine(e);
#else
            Console.Error.WriteLine("STOP " + e.GetType().Name);
#endif
            return 67;
        }
    }
}
