using System.Globalization;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

// Reuse the P3 dataset readers and metric definitions without changing their frozen files.
internal static partial class Screening
{
    private sealed record Path7(string Id, Candidate? Spec = null)
    {
        public bool C => Id=="C-Z1";
        public Trace Play(Input[] inputs,int gain,out bool limited,bool single=true)
        {
            bool hit=false;
            Point2 previous=default;
            void Watch(ZhqTrackpadDynamics c)
            {
                if (c.Gliding) return;
                var v=new Point2(c.Velocity.X,c.Velocity.Y);
                hit |= Norm(v)>=c.Parameters.MaxVelocity-1e-6 ||
                    Norm(v-previous)/c.StepDt>=c.Parameters.MaxAcceleration-1e-6;
                previous=v;
            }
            var trace = Spec?.Play(inputs,gain) ?? Replay.Play(inputs,gain,C,
                Id=="M5-L24" ? Kernel.Candidates.Single(k=>k.Id==Id) : null,afterCStep:Watch);
            limited=hit;
            Check(trace.Events.Zip(trace.Events.Skip(1)).All(p=>p.First.AtUs<p.Second.AtUs),
                "Output order "+Id);
            if (single)
            {
                Check(trace.CompletedUs.Length==1,"Missing release "+Id);
                if (!C) Check(AxisError(End(trace)-(Position(inputs[^1])-Position(inputs[0]))*gain)<1,
                    "Endpoint "+Id);
            }
            return trace;
        }
    }

    private static readonly Path7[] Paths7 = [new("M0"),new("M5-L24"),new("C-Z1"),
        .. Candidate.All.Select(c=>new Path7(c.Id,c))];
    private static IEnumerable<(int Gain,int Burst)> Conditions()
    {
        foreach (int delivery in Deliveries) yield return (15,delivery);
        yield return (18,0);
    }
    private sealed record Stop7(double Distance,double Net,double? T90,double Last,double MaxStep);
    private static Stop7 Residual(Output[] events,long from)
    {
        var tail=events.Where(e=>e.AtUs>=from).ToArray();
        if (tail.Length==0) return new(0,0,null,0,0);
        double length=tail.Sum(e=>Norm(Delta(e))), accumulated=0;
        double? time=null;
        foreach (var e in tail)
        {
            accumulated+=Norm(Delta(e));
            if (accumulated>=.9*length) { time=(e.AtUs-from)/1000d; break; }
        }
        Check(time!=null,"Tail percentile");
        return new(length,Norm(new(tail.Sum(e=>e.X),tail.Sum(e=>e.Y))),time,
            (tail[^1].AtUs-from)/1000d,tail.Max(e=>Norm(Delta(e))));
    }

    private sealed record Lock7(string Evaluation,string[] Candidates,int Gain,int CShiftMs,
        string Synthetic,string Development,string Analysis,string Ranking);

    private static string FileHash(string path) => Hash(File.ReadAllBytes(path));
    private static SortedDictionary<string,string> Methods()
    {
        var sources=Sources();
        foreach(string path in new[]{"docs/M_MODE_P7_PROTOCOL.md","docs/M_MODE_P3_FREEZE.json",
            "windows/Rightpad.Receiver/Motion/CausalFiniteCritical.cs","windows/Rightpad.Receiver/Motion/ITouchMotion.cs"})
            sources.Add(path,FileHash(Repo(path)));
        foreach(string path in Directory.GetFiles(Repo("tools/Rightpad.MStudy"),"*",SearchOption.AllDirectories)
            .Where(p=>Path.GetExtension(p) is ".cs" or ".targets" or ".ps1"))
            sources.Add(Path.GetRelativePath(TestPaths.SourceRoot,path).Replace('\\','/'),FileHash(path));
        return sources;
    }
    private static void VerifyPrior(string folder,string stage,string sha,string evaluation)
    {
        string path=Path.Combine(folder,"p7.json");
        Check(FileHash(path)==sha,"Prior stage manifest changed");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        var root=doc.RootElement;
        Check(root.GetProperty("stage").GetString()==stage &&
            root.GetProperty("evaluation").GetString()==evaluation,"Different methods");
        foreach(var file in root.GetProperty("files").EnumerateObject())
            Check(FileHash(Path.Combine(folder,file.Name))==file.Value.GetString(),"Prior data changed");
    }

    public static int Main(string[] args)
    {
        if (args is not ["--m-study-p7", "synthetic" or "development" or "confirm"]) return 2;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            string stage=args[1];
            var sources=Methods();
            var evaluation=Digest(sources);
            Console.WriteLine($"P7 {stage} {evaluation}");
            Check(PhaseSix.Main(["--m-study-p6"])==0,"P6 regression");
            TestMetrics();
            var methods=Paths7;
            Lock7? frozen=null;
            int cShiftMs=0;
            if (stage=="confirm")
            {
                var lockFile=Repo("docs/M_MODE_P7_FREEZE.json");
                frozen=JsonSerializer.Deserialize<Lock7>(File.ReadAllBytes(lockFile))!;
                Check(frozen.Evaluation==evaluation && frozen.Gain==15 && frozen.Candidates.Length<=2 &&
                    frozen.Candidates.Distinct().Count()==frozen.Candidates.Length,"Invalid freeze");
                methods=Paths7.Where(x=>x.Spec==null || frozen.Candidates.Contains(x.Id)).ToArray();
                Check(methods.Length==3+frozen.Candidates.Length,"Bad candidate ID");
                Check(FileHash(Repo("tools/Rightpad.MStudy/P7/report.py"))==frozen.Analysis,"Analysis changed");
                using var doc=JsonDocument.Parse(File.ReadAllBytes(lockFile));
                string Prior(string key)
                {
                    string id=doc.RootElement.GetProperty(key).GetString()!;
                    Check(id.StartsWith("20261224-m-study-p7-") && id.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'),
                        "Invalid task");
                    return Path.GetFullPath(Path.Combine(Evidence,"..","..",id,"evidence"));
                }
                VerifyPrior(Prior("SyntheticTask"),"synthetic",frozen.Synthetic,evaluation);
                VerifyPrior(Prior("DevelopmentTask"),"development",frozen.Development,evaluation);
                Check(FileHash(Path.Combine(Prior("DevelopmentTask"),"ranking.json"))==frozen.Ranking,"Ranking changed");
                using var rank=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Prior("DevelopmentTask"),"ranking.json")));
                Check(rank.RootElement.GetProperty("selected").EnumerateArray().Select(v=>v.GetString())
                    .SequenceEqual(frozen.Candidates),"Selection differs");
                Console.WriteLine("PASS freeze, methods, prior evidence and selection");
            }
            if (stage=="synthetic")
            {
                cShiftMs=Timing7();
                Turns7();
                Routes7();
            }
            else
            {
                cShiftMs=CAlignment();
                if (frozen!=null) Check(cShiftMs==frozen.CShiftMs,"C alignment changed");
                Archive7(stage=="confirm",methods,cShiftMs);
            }
            Check(Digest(Methods())==evaluation,"Method changed during replay");
            var files=Directory.GetFiles(Evidence,"*.jsonl").Order().ToDictionary(p=>Path.GetFileName(p),FileHash);
            var report=new {stage,evaluation,sources,files,methods,cShiftMs,frozen,
                reference=Replay.Reference,clock=1000000,gridUs=1000,conditions=Conditions().Select(x=>new{x.Gain,x.Burst})};
            using var file=File.Open(Path.Combine(Evidence,"p7.json"),FileMode.CreateNew,FileAccess.Write);
            JsonSerializer.Serialize(file,report,new JsonSerializerOptions{WriteIndented=true});
            Console.WriteLine($"PASS P7 {stage} methods={methods.Length} C alignment={cShiftMs} ms");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
