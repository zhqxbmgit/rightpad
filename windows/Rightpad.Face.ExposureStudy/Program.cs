using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.Face.ExposureStudy;

internal static class Program
{
    private static bool CleanFolder(string path)
    {
        if (!Regex.IsMatch(path,@"\AC:\\rightpad-artifacts\\test-results\\20261226-face-exposure-study-r[1-9][0-9]*\\evidence\\patterns\z") ||
            !Directory.Exists(path) || Directory.EnumerateFileSystemEntries(path).Any()) return false;
        for (DirectoryInfo? item=new(path);item!=null;item=item.Parent)
            if ((item.Attributes&FileAttributes.ReparsePoint)!=0) return false;
        return true;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try
        {
            if (args is ["--demo"])
            {
                PanelView.Demo(Examples.Generate(false),Examples.Generate(true));
                return 0;
            }
            if (args is not ["--fixture",var folder] || !CleanFolder(folder)) return 64;
            ExposureChecks.Run();
            ProjectionChecks.Run();
            Console.WriteLine("PASS exposure");
            RateChecks.Run();
            Console.WriteLine("PASS cadence");
            EyeChecks.Run();
            Console.WriteLine("PASS eyes");
            var full=Examples.Generate(false);
            var missing=Examples.Generate(true);
            Checks.Timeline(full,missing);
            Console.WriteLine("PASS timeline");
            PanelView.Verify(full,missing,folder);
            Console.WriteLine("PASS views");
            Console.WriteLine("PASS exposure study generated only");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("FAIL generated exposure study "+e);
            return 1;
        }
    }
}
