#if PAIR_LIVE == PAIR_CHECK
#error Exactly one role required.
#endif
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.GameCheck;

namespace Rightpad.Face.LocatorPair;

internal static class Program
{
    internal static readonly string Root=Directory.GetParent(
        Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.Parent!.FullName;
    internal static string Scratch=>Path.Combine(Root,"scratch");

    [STAThread]
    private static int Main(string[] args)
    {
        string path=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if(!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
            !System.Text.RegularExpressions.Regex.IsMatch(Root,
            @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-continuity-r[1-9][0-9]*\z"))return 64;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
#if PAIR_CHECK
        if(path!=Path.Combine(Root,"candidate","check") || args is not ["--verify"])return 64;
#else
        if(path!=Path.Combine(Root,"candidate","once") || args is not ["--compare"] ||
            Environment.GetEnvironmentVariable("RIGHTPAD_LOCATOR_PAIR")!=Path.GetFileName(Root) ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !Environment.UserInteractive || !Desktop.Available()) return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_LOCATOR_PAIR",null);
#endif
        try
        {
            using var mutex=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
            try {if(!mutex.WaitOne(0))return 65;}catch(AbandonedMutexException){}
            try
            {
#if PAIR_CHECK
                Checks.Verify();
#else
                using(File.Open(Path.Combine(Root,"evidence","claimed"),FileMode.CreateNew)){}
                var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
                try
                {
                    using var panel=new Panel();
                    panel.ShowDialog();
                    panel.HandBack();
                }
                finally {app.Shutdown();}
#endif
                Console.WriteLine("CLOSED");
                return 0;
            }
            finally {mutex.ReleaseMutex();}
        }
        catch(Exception e)
        {
#if PAIR_CHECK
            Console.Error.WriteLine(e);
#else
            Console.Error.WriteLine("STOP "+e.GetType().Name);
#endif
            return 67;
        }
    }
}
