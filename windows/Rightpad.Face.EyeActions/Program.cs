using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;

namespace Rightpad.Face.EyeActions;

internal static class Examples
{
    // Deliberately invented probabilities at the existing classifier boundary.
    // No image, file, camera, device or model input.
    internal static Scores Score(Evidence value)=>value switch {
        Evidence.Rest=>new(None:.96,Left:.02,Right:.02,Relax:.94),
        Evidence.Veto=>new(None:.88,Left:.04,Right:.08,Relax:.09),
        Evidence.Left=>new(None:.05,Left:.93,Right:.02,Relax:.04),
        Evidence.Right=>new(None:.05,Left:.03,Right:.92,Relax:.03),
        Evidence.Reject=>new(None:.07,Left:.46,Right:.47,Relax:.02),
        _=>default
    };
    internal static Frame FrameAt(VersionTag version,long number,long captured,Evidence value,long target=1,
        Sight sight=Sight.Visible)=>new(version,new Ticket(1,number,captured,number,(int)(number%3)),target,
            value==Evidence.Missing ? Sight.Unreliable : sight,Score(value));
}

internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if(!Environment.Is64BitProcess || !Regex.IsMatch(here,
            @"\AC:\\rightpad-artifacts\\test-results\\20261228-face-eyeactions-r[1-9][0-9]*\\candidate\\simulation\z"))
            return 64;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        if(args is ["--verify"]) {
            try {
                Checks.Run();
                string folder=Path.Combine(Directory.GetParent(here)!.Parent!.FullName,"evidence");
                Panel.Check(folder);
                Console.WriteLine("PASS complete, artificial scores only");
                return 0;
            } catch(Exception failure) {
                Console.Error.WriteLine(failure);
                return 1;
            }
        }
        // Opening the standalone app starts on the unbound, inactive page.
        if((args is [] or ["--demo"]) && Environment.UserInteractive) {
            Panel.Show();
            return 0;
        }
        return 64;
    }
}
