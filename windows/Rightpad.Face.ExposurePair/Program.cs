using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.Face.ExposurePair;

internal static class Program
{
    private static bool EmptyTarget(string path)
    {
        if(!Regex.IsMatch(path,@"\AC:\\rightpad-artifacts\\test-results\\20261227-face-aepair-r[1-9][0-9]*\\evidence\\patterns\z"))
            return false;
        for(DirectoryInfo? entry=new(path);entry!=null;entry=entry.Parent)
            if(!entry.Exists || (entry.Attributes&FileAttributes.ReparsePoint)!=0) return false;
        return !Directory.EnumerateFileSystemEntries(path).Any();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args is ["--virtual-guard"] && Console.IsInputRedirected && Console.IsOutputRedirected)
            return Protection.ExerciseHost();
        if(args is ["--summary-fixture", "full" or "lost" or "skip"] && Console.IsOutputRedirected)
        {
            // Only the built-in patterns can reach the isolated pipe contract.
            using var example=Simulated.Run(args[1]=="lost"?Scene.Lost:Scene.Equal,args[1]!="lost");
            using var action=new Handoff(example,0);
            if(args[1]!="skip") action.Click(10,true);
            if(action.ReceiveLocally(true) is {} line) Console.WriteLine(line);
            return 0;
        }
        bool demo=args is ["--demo"];
        if(!demo && (args is not ["--fixture",var folder] || !EmptyTarget(folder))) return 64;
        try
        {
            if(demo) Panel.Demo();
            else
            {
                Checks.Run();
                Panel.CheckView(args[1]);
                Console.WriteLine("PASS isolated exposure pair");
            }
            return 0;
        }
        catch(Exception e)
        {
            if(!demo) Console.WriteLine("FAIL synthetic exposure pair "+e);
            return 1;
        }
    }
}
