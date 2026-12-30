using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rightpad.Face.Portable;

internal static class LocalProgram
{
    private const string DefaultFolder=@"C:\rightpad-personal\face";
    private static LocalStore Open(string path)=>LocalStore.Open(path,@"C:\rightpad",@"C:\rightpad-artifacts");
    [STAThread]
    private static int Main(string[] args)
    {
        if(args.Length!=1 || !Environment.Is64BitProcess)return 64;
        try
        {
            if(args[0] is "--manage" or "--choose")
            {
                if(!Environment.UserInteractive)return 64;
                RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                return Viewer.Show(args[0]=="--choose");
            }
            if(args[0] is not ("--source-check" or "--write-current" or "--compare-current" or "--cold-copy") ||
                Environment.GetEnvironmentVariable("RIGHTPAD_PORTABLE_ACTION")!=args[0] ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
                !Console.IsOutputRedirected || !Console.IsErrorRedirected) return 64;
            Environment.SetEnvironmentVariable("RIGHTPAD_PORTABLE_ACTION",null);
            string dir=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            Demand(System.Text.RegularExpressions.Regex.IsMatch(dir,
                @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\\candidate\\Manager\z"));
            NoLinks(dir);
            var folder=Open(DefaultFolder);
            string action=args[0][2..];
            CurrentPair.Run(folder,action);
            Console.WriteLine("PASS "+action);
            return 0;
        }
        catch(Exception ex)
        {
            // Never put a filename, a GUID or a prediction in the technical log.
            Console.Error.WriteLine("STOP "+ex.GetType().Name);
            return 65;
        }
    }

}
