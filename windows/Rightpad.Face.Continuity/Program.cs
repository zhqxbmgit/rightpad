using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.Demonstration
{
    // The locator needs only the upright drawing size, no camera transport.
    internal static class FrameBridge { internal const int Reduced=1920*1080*4; }
}

namespace Rightpad.Face.EyeActions
{

internal static class Examples
{
    // UI gestures generate invented seven-class logits. Never emit a lamp or a key here.
    internal static Frame FrameAt(VersionTag version, long number, long captured, Evidence pose)
    {
        var phase = pose switch
        {
            Evidence.Rest => Step.Rest, Evidence.Left => Step.Left, Evidence.Right => Step.Right,
            Evidence.Veto => Step.Block, _ => Step.Uncertain
        };
        return Generate(version, new(1, number, captured, number, (int)(number % 3)), phase);
    }

    internal static Frame Generate(VersionTag version, Ticket key, Step phase)
    {
        Span<float> scores = stackalloc float[7];
        scores.Clear();
        if (phase != Step.Uncertain) scores[(int)phase] = 8;
        return Frame.FromLogits(version, key, 1, Sight.Visible, scores);
    }
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if(!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            !Regex.IsMatch(here,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-continuity-r[1-9][0-9]*\\candidate\\simulation\z") ||
            args is not ["--verify"] || Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1") return 64;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        try
        {
            Checks.Run();
            Scenarios.Verify();
            Illustrations.Verify(Directory.GetParent(here)!.Parent!.FullName);
            Console.WriteLine("PASS continuity, constructed sources, CPU only, no device, no real input");
            return 0;
        }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
}
