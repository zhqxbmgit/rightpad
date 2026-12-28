using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.Face.JointStudy;

internal static class Program
{
    private static bool EmptyTask(string folder)
    {
        if(!Regex.IsMatch(folder,@"\AC:\\rightpad-artifacts\\test-results\\20261226-face-jointstudy-r[1-9][0-9]*\\evidence\\patterns\z"))
            return false;
        for(DirectoryInfo? p=new(folder);p!=null;p=p.Parent)
            if(!p.Exists || (p.Attributes&FileAttributes.ReparsePoint)!=0) return false;
        return !Directory.EnumerateFileSystemEntries(folder).Any();
    }

    private static void Verify(Report full,Report limited)
    {
        var e=full.Eyes;var q=e.Quality;var p=e.Signals.Pair;
        if(full.Rate.Frames!=900 || full.Rate.FreshFrames!=900 || full.Frame.Polls!=15 ||
            full.Light.Count!=900 || full.Steps.Count!=899 || full.CaptureBreaks!=0 ||
            full.Frame.Time.Count!=900 || full.Frame.Iso.Count!=840 || full.Frame.BothReported!=840 ||
            full.Frame.Analog.Count!=900 || full.Frame.Digital.Count!=900 ||
            full.Frame.Analog.Median!=4 || full.Frame.Digital.Median!=1.25 ||
            full.Frame.Time.Median!=15 || full.Frame.Last.ExposureMs!=8 ||
            q.Count!=450 || !q.Comparable || q.Direction!=-1 || q.Coverage is <99.7 or >99.9 ||
            e.Loss.Excluded!=0 || e.Loss.Requests!=450 || e.Loss.Skipped!=0 ||
            p.Count!=450 || p.COnly<245 || p.BandOnly<45 || p.Neither<30 || p.Both<100 ||
            e.Left.LowReference!=250 || e.Right.LowReference!=25 ||
            e.Left.BothReported!=e.Left.Total-30 || e.Right.BothReported!=e.Right.Total ||
            e.Left.Time.Median!=15 || e.Right.Iso.Median!=2000 || p.C.Four==0)
            throw new InvalidDataException("full interval "+full);
        var l=limited.Eyes;
        if(limited.Rate is not {Frames:900,MissingSource:1,RepeatedSource:1,FreshFrames:898} ||
            limited.Frame.Time.Count!=0 || limited.Frame.Iso.Count!=0 || limited.Frame.Last.Iso!=900 ||
            limited.Frame.BothReported!=0 || limited.Steps.Count!=896 || l.Quality.Comparable ||
            l.Signals!=default || l.Left!=default || l.Right!=default || l.Quality.Count!=269 ||
            l.Loss is not {Face:90,Site:90,Source:1,Requests:450} || l.Quality.Coverage>=70)
            throw new InvalidDataException("limited interval "+limited);
        Console.WriteLine($"PASS generated 4K60 1+15 s, full frames=900 loc=450 both={p.Both} oldOnly={p.BandOnly} COnly={p.COnly} neither={p.Neither} sharedTwo={e.Signals.COnlyTwoRegions}");
        Console.WriteLine($"PASS generated missing reference L={e.Left.LowReference} R={e.Right.LowReference} same-frame time and ISO L={e.Left.BothReported} R={e.Right.BothReported}");
        Console.WriteLine($"PASS insufficient 269/450 coverage={l.Quality.Coverage:F2}% no comparisons, no control substitution");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try
        {
            if(args is ["--demo"])
            {
                Panel.Demo(Simulation.Run(false),Simulation.Run(true));
                return 0;
            }
            if(args is not ["--fixture",var folder] || !EmptyTask(folder)) return 64;
            var raw=new byte[JointStudy.Bytes];
            try
            {
                ChecksSignals.Run(raw);
                ChecksClock.Run(raw);
                Console.WriteLine("PASS ticket, clock, sequence, age before and after measurement, release");
                ChecksJoint.Run(raw);
            }
            finally { Array.Clear(raw); }
            var full=Simulation.Run(false);
            var limited=Simulation.Run(true);
            Verify(full,limited);
            Panel.Verify(full,limited,folder);
            Console.WriteLine("PASS offscreen six tabs, both examples, restore and close");
            Console.WriteLine("PASS joint study generated only");
            return 0;
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine("FAIL generated study "+ex);
            return 1;
        }
    }
}
