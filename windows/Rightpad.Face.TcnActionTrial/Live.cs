using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using Rightpad.Face.EyeActions;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Portable;
using Rightpad.Face.PersonalFit;

namespace Rightpad.Face.TcnTrial { } // Namespace imported by the shared desktop check.

namespace Rightpad.Face.PersonalFit
{
    internal static class Host
    {
        internal static volatile bool Claimed;
        internal static readonly string Here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        internal static readonly string Folder = Directory.GetParent(Here)!.Parent!.FullName;
        internal static string Scratch => Path.Combine(Folder, "scratch");
    }

    internal static class Live
    {
        private static int grant;
        internal static bool Authorized(bool lighting) => lighting && Host.Claimed && Interlocked.Exchange(ref grant, 0) == 1;

        [STAThread]
        private static int Main(string[] args)
        {
            if (args is not ["--onset-actions"] || !Environment.UserInteractive || !Environment.Is64BitProcess ||
                !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1" ||
                Environment.GetEnvironmentVariable("RIGHTPAD_ACTION_ONCE") != "OnsetActionsOnly" ||
                !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE") ?? "", @"\A[A-Za-z0-9&_%.-]+\z") ||
                !Regex.IsMatch(Host.Here, @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-onsetactions-r[1-9][0-9]*\\candidate\\once\z"))
                return 64;
            Environment.SetEnvironmentVariable("RIGHTPAD_ACTION_ONCE", null);
            string stage = "desktop";
            try
            {
                var evidence = Path.Combine(Host.Folder, "evidence");
                foreach (var path in new[] { Host.Here, Host.Scratch, evidence })
                    for (var d = new DirectoryInfo(path); d != null; d = d.Parent)
                        if (!d.Exists || d.Attributes.HasFlag(FileAttributes.ReparsePoint)) return 64;
                if (!Desktop.Available() || !File.Exists(Path.Combine(Host.Here, "TinyVideo.exe")) ||
                    !File.Exists(Path.Combine(Host.Here, "locator.py"))) return 64;
                // The operator confirmed another way to control the desktop while
                // testing a new phone. Only this single-use package is independent
                // of the receiver. No persistent switch or change to shared guards.
                const string phoneTrial = @"C:\rightpad-artifacts\test-results\20261229-face-onsetactions-r2\candidate\once";
                Protection? control = Host.Here == phoneTrial ? null : new Protection(false);
                if (control != null)
                {
                    control.Poll(true);
                    Thread.Sleep(1050);
                    control.Poll(true);
                }
                using var single = new Mutex(false, @"Global\Rightpad.EyeTcn.v1");
                try { if (!single.WaitOne(0)) return 64; } catch (AbandonedMutexException) { }
                try
                {
                    using (File.Open(Path.Combine(evidence, "claimed"), FileMode.CreateNew)) { }
                    Host.Claimed = true;
                    stage = "loading";
                    RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    string? summary;
                    try
                    {
                        var store = LocalStore.Open(@"C:\rightpad-personal\face", @"C:\rightpad", @"C:\rightpad-artifacts");
                        var panel = new Panel(store);
                        stage = "trial";
                        try
                        {
                            if (!Desktop.Available()) throw new IOException();
                            control?.Poll(true);
                            Interlocked.Exchange(ref grant, 1);
                            panel.ShowTrial(control);
                        }
                        finally
                        {
                            Interlocked.Exchange(ref grant, 0);
                            panel.ShutDown();
                        }
                        summary = panel.Shared;
                    }
                    finally { app.Shutdown(); }
                    if (summary != null) Console.WriteLine(summary);
                    Console.WriteLine("CLOSED");
                    return 0;
                }
                finally { Host.Claimed = false; single.ReleaseMutex(); }
            }
            catch { Console.Error.WriteLine("STOP " + stage); return 67; }
        }
    }
}

namespace Rightpad.Face.EyeActions
{
    internal sealed partial class Panel
    {
        internal void ShowTrial(Protection? control)
        {
            var page = CreateWindow("rightpad · TCN 轻闭方案 B · 双眼动作体验 · 不发送按键");
            page.Closing += (_, e) =>
            {
                if (state is Stage.Idle or Stage.Done) return;
                e.Cancel = true;
                closing = true;
                Stop();
            };
            page.ContentRendered += (_, _) => Console.WriteLine("READY actions");
            using var stop = new CancellationTokenSource();
            var monitor = Task.Run(async () =>
            {
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        await Task.Delay(250, stop.Token);
                        if (!Desktop.Available()) throw new IOException();
                        control?.Poll(true);
                    }
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
                catch
                {
                    session.Interrupt(Cause.Control);
                    _ = page.Dispatcher.BeginInvoke((Action)Exit, System.Windows.Threading.DispatcherPriority.Send);
                    throw;
                }
            });
            try { page.ShowDialog(); }
            finally { stop.Cancel(); monitor.GetAwaiter().GetResult(); }
        }
    }
}
