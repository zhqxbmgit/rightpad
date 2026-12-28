using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.Face.ExposureCheck;

internal static class Program
{
    private static bool EmptyTarget(string path)
    {
        if(!Regex.IsMatch(path,@"\AC:\\rightpad-artifacts\\test-results\\20261227-face-aecheck-r[1-9][0-9]*\\evidence\\patterns\z"))
            return false;
        for(DirectoryInfo? entry=new(path);entry!=null;entry=entry.Parent)
            if(!entry.Exists || (entry.Attributes&FileAttributes.ReparsePoint)!=0) return false;
        return !Directory.EnumerateFileSystemEntries(path).Any();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool demo=args is ["--demo"];
        if(!demo && (args is not ["--fixture",var folder] || !EmptyTarget(folder))) return 64;
        try
        {
            var data=Enum.GetValues<Example>().Select(Examples.Run).ToArray();
            if(demo) Panel.Demo(data);
            else
            {
                Checks.Run();
                Checks.ExamplesCheck(data);
                Panel.Verify(data,args[1]);
                Console.WriteLine("PASS isolated exposure check");
            }
            return 0;
        }
        catch(Exception e)
        {
            Console.WriteLine("FAIL synthetic exposure check "+e);
            return 1;
        }
    }
}
