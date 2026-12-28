using System.Diagnostics;
using System.Globalization;
using static Rightpad.Face.Natural.ReplayChecks;

namespace Rightpad.Face.Natural;

internal static class Program
{
    // A virtual delivery clock changes only batching. The decision always sees
    // the recorded capture and delivery ticks, never this scheduler's clock.
    private static IEnumerable<Sample> Play(Sample[] frames, int speed)
    {
        int next=0;
        long cursor=0;
        while(next<frames.Length)
        {
            cursor+=Clock.T(speed);
            while(next<frames.Length && frames[next].Received<=cursor) yield return frames[next++];
        }
    }

    private static void Compare(Tick[] expected, Tick[] actual, string test)
    {
        Require(actual.Length==expected.Length,test+" count");
        for(int j=0;j<expected.Length;j++)
            Require(actual[j]==expected[j],$"{test} first mismatch at {expected[j].Seq}");
    }

    private static void Run(string dir, string mode)
    {
        var references = typeof(Program).Assembly.GetReferencedAssemblies().Select(a=>a.Name!).Order().ToArray();
        Require(references.All(n=>n.StartsWith("System.",StringComparison.Ordinal) &&
            !n.StartsWith("System.Net",StringComparison.Ordinal) && !n.StartsWith("System.Windows",StringComparison.Ordinal)),
            "Framework isolation");
        if (mode=="--management")
        {
            ManagementChecks.Run(dir);
            return;
        }
        if (mode=="--reference")
        {
            ReferenceChecks.Run(dir);
            return;
        }
        Console.WriteLine("P1 synthetic only. Personal model NOT RUN. References "+string.Join(" ",references));
        Boundaries();
        var (source,answers)=Fixtures.Make();
        Samples.Validate(source);
        var direct=source.ToDictionary(r=>r.Id,r=>Replay.Run(r.Frames));
        Samples.Create(dir,source,answers);
        var (meta,saved)=Samples.Load(dir);
        var performance=new List<double>();
        var result=new Dictionary<int,Tick[]>();
        foreach(int speed in new[]{1,64})
        {
            var (check,runs)=Samples.Load(dir);
            Require(meta==check && runs.Length==source.Length,"stable index");
            if(speed>1) Array.Reverse(runs);
            double elapsed=0;
            foreach(var r in runs)
            {
                Require(r.Frames.SequenceEqual(source.Single(s=>s.Id==r.Id).Frames),"exact numeric roundtrip");
                var clock=Stopwatch.StartNew();
                var ticks=Replay.Run(Play(r.Frames,speed));
                elapsed+=clock.Elapsed.TotalMilliseconds;
                Compare(direct[r.Id],ticks,$"readback x{speed}");
                result[r.Id]=ticks;
            }
            performance.Add(elapsed);
            Console.WriteLine($"PASS x{speed} exact direct / readback {meta.Frames} frames, numeric loop {elapsed:F3} ms");
        }

        // The two readbacks above never opened the label file.
        byte[] labelBytes=Samples.Read(dir,"labels.json",128_000);
        var labels=Samples.Labels(meta,saved,labelBytes);
        Require(labels.SequenceEqual(answers),"label roundtrip");
        Integrity(meta,saved,labelBytes);
        var altered=Samples.Encode(labels.Reverse().Select((m,i)=>m with {
            Name="alt"+i, Intent=(Rightpad.Face.EyeStudy.Side)(((int)m.Intent+1)%3) }).ToArray());
        var shuffled=Samples.Labels(meta with {LabelHash=Samples.Hash(altered)},saved,altered);
        Require(shuffled[0].Name!=labels[0].Name && shuffled[0].Intent!=labels[^1].Intent,"different annotations");
        int prefixes=0;
        foreach(var r in saved)
        {
            Compare(direct[r.Id],Replay.Run(r.Frames),"permuted labels");
            // Cut before, during and after decisions and restarts. Also change
            // all future measurements in a fork, without touching the prefix.
            var ticks = direct[r.Id];
            var cuts=Enumerable.Range(1,ticks.Length-1).Where(k=>k%73==0 || ticks[k-1].Split ||
                ticks[k-1].V5.End || ticks[k].A4.Reset || ticks[k-1].V5.Report!=0).Append(1).Distinct();
            foreach(int k in cuts)
            {
                Compare(ticks[..k],Replay.Run(r.Frames.Take(k)),"truncated future");
                var fork=r.Frames.Select((s,i)=>i<k?s:s with {Left=Fixtures.Eye(0),Right=Fixtures.Eye(100)});
                Compare(ticks[..k],Replay.Run(fork)[..k],"changed future");
                prefixes++;
            }
        }
        Console.WriteLine($"PASS causality hidden / reordered / replaced labels, reversed sessions, {prefixes} truncated and changed suffixes");
        Episodes(result,labels);
        Report.CheckAccounting(result,labels,shuffled);
        Report.Write(dir,meta,result,labels,performance);
        Console.WriteLine("PASS P1 synthetic replay");
    }

    internal static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args is not ["--synthetic" or "--reference" or "--management",var dest] || !Path.IsPathFullyQualified(dest) ||
            dest.StartsWith(@"\\",StringComparison.Ordinal) || !Directory.Exists(dest) ||
            !dest.EndsWith(Path.Combine("evidence",args[0][2..]),StringComparison.Ordinal) ||
            Directory.EnumerateFileSystemEntries(dest).Any()) return 64;
        try { Run(dest,args[0]); return 0; }
        catch(Exception error) { Console.WriteLine("FAIL "+error); return 1; }
    }
}
