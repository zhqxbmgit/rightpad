using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

// Optional MenuContinuity fixture. The annotations are read only after all decisions have
// been made. No foreground queries, output backend or touch events are involved here.
internal static class DualSensitivityReplay
{
    private const long Ms = 10_000;
    private static ViewRect Rect(JsonElement r) => new(r[0].GetInt32(),r[1].GetInt32(),r[2].GetInt32(),r[3].GetInt32());
    private static ViewFrame Frame(JsonElement r)
    {
        var w = new ViewWindow(r.GetProperty("fg").GetBoolean() ? (nint)r.GetProperty("id").GetInt64() : 0,
            1,1,Rect(r.GetProperty("clientRect")),Rect(r.GetProperty("desktop")));
        var area = r.GetProperty("clip").GetString()=="unknown" ? PointerArea.Unknown : w.Area(Rect(r.GetProperty("clipRect")));
        string? cursor = r.GetProperty("cursor").GetString();
        long pad = r.GetProperty("padOK").GetBoolean() && r.TryGetProperty("allButtons",out var buttons)
            && buttons.GetInt64()==0 && r.TryGetProperty("packet",out var packet) ? packet.GetInt64() : -1;
        return new(r.GetProperty("a").GetInt64(),r.GetProperty("t").GetInt64(),w,area,cursor=="shown",
            cursor is "shown" or "hidden" ? r.GetProperty("buttons").GetInt32() : -1,pad);
    }

    public static void Run(string directory)
    {
        IEnumerable<string[]> Table(string name) => File.ReadLines(Path.Combine(directory,name+".csv"))
            .Skip(1).Select(line=>line.Split(','));
        var report = new List<string>();
        int total=0,view=0,menu=0,returns=0,stays=0;
        foreach (var source in Table("sources"))
        {
            string name=source[0],path=source[1];
            using(var input=File.OpenRead(path))
                Equal(source[3],Convert.ToHexStringLower(SHA256.HashData(input)),name+" fixture checksum");
            var cfg=new LiveSensitivity(10,10);
            cfg.Publish(RuntimeSettings.Default with {AutoSwitchSensitivity=true});
            var logic=new ViewRecognition(cfg.Settings.Activation!,1000*Ms);
            var feed=new ViewFeed(1000*Ms);
            var data=new List<(long Time,bool Before,bool After)>();
            foreach(string line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var doc=JsonDocument.Parse(line);
                var frame=Frame(doc.RootElement);
                bool previous=feed.Fresh(cfg.Settings,frame.Start,true)?.Permit!=null;
                var decision=logic.Observe(frame,frame.Mouse<0);
                feed.Publish(decision);
                data.Add((frame.End,previous,decision.Permit!=null));
            }
            Equal(int.Parse(source[2]),data.Count,name+" sample count");
            total+=data.Count;
            var first=Table("first").Where(r=>r[0]==name).ToArray();
            if(first.Length!=0)
            {
                bool windowed=name is "bag" or "map";
                using var meta=JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!,
                    windowed?"meta.json":"start.json")));
                long origin=meta.RootElement.GetProperty(windowed?"start":"t").GetInt64();
                foreach(var row in first)
                {
                    long t=origin+(long)Math.Round(double.Parse(row[3],CultureInfo.InvariantCulture)*Ms);
                    var point=data.Single(p=>p.Time==t);
                    bool expected=row[2]=="30";
                    report.Add($"{name} {row[1]} expectedView={expected} observedBefore={point.Before}");
                    if (point.Before==expected) { if(expected) view++; else menu++; }
                }
            }
            foreach(var row in Table("clicks").Where(r=>r[0]==name))
            {
                bool expected=row[3]=="view";
                int up=int.Parse(row[5]),down=int.Parse(row[4]),end=int.Parse(row[7]);
                bool high=expected ? data.Skip(up).TakeWhile(d=>d.Time-data[up].Time<=1000*Ms).Any(d=>d.After)
                    : data.Skip(down).Take(end-down).Any(d=>d.After);
                report.Add($"{name} click {row[1]} expectedView={expected} observedView={high}");
                if (expected==high) { if(expected) returns++; else stays++; }
            }
        }
        var summary=$"view replay rows={total} firstView={view}/11 firstMenu={menu}/8 returned={returns}/12 stayed={stays}/10";
        Console.WriteLine(summary);
        File.WriteAllLines(Path.Combine(TestPaths.EvidenceDirectory,"view-replay.txt"), report.Append(summary));
        Equal((142225,11,8,12,10),(total,view,menu,returns,stays),"archived observation labels");
    }
}
