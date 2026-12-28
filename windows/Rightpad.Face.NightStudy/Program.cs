using System.Globalization;
using System.Text.RegularExpressions;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightStudy;

internal static class Program
{
    private static bool EmptyTarget(string path)
    {
        if(!Regex.IsMatch(path,@"\AC:\\rightpad-artifacts\\test-results\\2026122[67]-face-night-study-r[1-9][0-9]*\\evidence\\patterns\z"))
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
        var raw=new byte[Interval.Bytes];
        try
        {
            if(!demo) Checks.Run(raw);
            var data=Enum.GetValues<Example>().Select(sample=>Fixtures.Run(sample,raw)).ToArray();
            Checks.Verify(data);
            if(demo) Panel.Demo(data);
            else
            {
                Panel.Verify(data,args[1]);
                Console.WriteLine("PASS night fixtures");
            }
            return 0;
        }
        catch(Exception e)
        {
            Console.Error.WriteLine("FAIL generated night example "+e);
            return 1;
        }
        finally { Array.Clear(raw); }
    }
}
