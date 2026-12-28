using System.Globalization;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

internal static class PhaseFifteen
{
    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args is not (["--m-study-p15","synthetic" or "confirm"] or
                        ["--m-study-p15","development",_])) return 2;
        try { Screening.Run15(args[1],args.ElementAtOrDefault(2)); return 0; }
        catch(Exception error){ Console.Error.WriteLine(error); return 1; }
    }
}

internal static partial class Screening
{
    private const int Gain15=15;
    private static readonly Path7 Reference15=new("C-Z1");
    private sealed record Path15(string Id,FirSpec? Fir=null,HeldSpec? Probe=null)
    {
        public bool C=>Id=="C-Z1";
        public int Align=>C?50:Fir==null?8:8+(int)Math.Round(new Finite14(Fir).MeanAgeMs);

        public Trace Play(Input[] path,out bool limited,bool single=true)
        {
            if(C) return Reference15.Play(path,Gain15,out limited,single);
            if(Probe is HeldSpec s)
            {
                var frames=Probe14.Held(path,s);
                limited=frames.Any(f=>f.Step.CappedA||f.Step.CappedV);
                var steps=Probe14.Quantize(frames,path[0].ArrivalUs+1000L*s.DelayMs,s.StepMs,false);
                // No release, completion or simulation of glide for A.
                return new(steps,[],0,0,0);
            }
            limited=false;
            var trace=Replay14.Play(path,Fir);
            if(single)
            {
                Check(trace.CompletedUs.Length==1 && AxisError(End(trace)-
                    (Position(path[^1])-Position(path[0]))*Gain15)<1,Id+" incomplete displacement");
            }
            return trace;
        }
    }
    private static readonly Path15[] Complete15=[new("M0"),new("C-Z1"),
        .. FirSpec.All.Select(f=>new Path15(f.Id,f))];
    private static readonly Path15[] Diagnostics15=[
        new("A1",Probe:new(8,4)),new("A2-2",Probe:new(8,2)),new("A2-1",Probe:new(8,1)),
        new("A3-19",Probe:new(8,4,19)),new("A3-18",Probe:new(8,4,18))];
    private static bool Base15(Path15 p)=>p.Id is "C-Z1" or "Z-16" or "M0";

    private static SortedDictionary<string,string> Methods15()
    {
        var m=Methods();
        foreach(var path in new[]{"docs/M_MODE_P15_PROTOCOL.md","docs/M_MODE_P7_FREEZE.json",
            "windows/Rightpad.Receiver/GestureProcessor.cs","tools/Invoke-Development.ps1"})
            m[path]=FileHash(Repo(path));
        foreach (string d in new[]{"tools/Rightpad.MStudyP14","tools/Rightpad.MStudyP15"})
            foreach(string path in Directory.GetFiles(Repo(d)).Where(p=>Path.GetExtension(p) is ".py" or ".cs" or ".ps1" or ".targets"))
                m[d+"/"+Path.GetFileName(path)]=FileHash(path);
        return m;
    }

    private static string Prior15(string task)
    {
        Check(System.Text.RegularExpressions.Regex.IsMatch(task,@"^[0-9]{8}-m-study-p15-[a-z0-9-]+$"),"task id");
        return Path.GetFullPath(Path.Combine(Evidence,"..","..",task,"evidence"));
    }
    private static void Verify15(string task,string stage,string digest,string evaluation)
    {
        string dir=Prior15(task), file=Path.Combine(dir,"p15.json");
        Check(FileHash(file)==digest,"changed prior manifest");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(file));
        var root=doc.RootElement;
        Check(root.GetProperty("stage").GetString()==stage && root.GetProperty("evaluation").GetString()==evaluation,
            "stage or method mismatch");
        foreach(var p in root.GetProperty("files").EnumerateObject())
            Check(FileHash(Path.Combine(dir,p.Name))==p.Value.GetString(),"changed prior row "+p.Name);
    }

    private sealed record Freeze15(string Evaluation,string SyntheticTask,string DevelopmentTask,
        string Synthetic,string Development,string Ranking,string Analysis,string[] Candidates,int Gain,
        string SyntheticSummary,string DevelopmentSummary,string Exclusions,string Protocol);
    internal static void Run15(string stage,string? synthetic)
    {
        var sources=Methods15();
        string evaluation=Digest(sources);
        var methods=Complete15;
        string? lockHash=null;
        Console.WriteLine($"P15 {stage} methods={evaluation}");
        if(stage=="development")
        {
            var file=Path.Combine(Prior15(synthetic!),"p15.json");
            Verify15(synthetic!,"synthetic",FileHash(file),evaluation);
            Check(File.Exists(Path.Combine(Prior15(synthetic!),"summary.json")),"synthetic summary required");
        }
        if(stage=="confirm")
        {
            var file=Repo("docs/M_MODE_P15_FREEZE.json");
            var locked=JsonSerializer.Deserialize<Freeze15>(File.ReadAllBytes(file))!;
            lockHash=FileHash(file);
            Check(locked.Evaluation==evaluation && locked.Gain==15 && locked.Candidates.Length<=2 &&
                locked.Analysis==FileHash(Repo("tools/Rightpad.MStudyP15/analyze.py")),"freeze mismatch");
            Verify15(locked.SyntheticTask,"synthetic",locked.Synthetic,evaluation);
            Verify15(locked.DevelopmentTask,"development",locked.Development,evaluation);
            Check(locked.SyntheticSummary==FileHash(Path.Combine(Prior15(locked.SyntheticTask),"summary.json")) &&
                locked.DevelopmentSummary==FileHash(Path.Combine(Prior15(locked.DevelopmentTask),"summary.json")) &&
                locked.Exclusions==FileHash(Path.Combine(Prior15(locked.SyntheticTask),"excluded.json")) &&
                locked.Protocol==sources["docs/M_MODE_P15_PROTOCOL.md"],"changed summaries or protocol");
            var rank=Path.Combine(Prior15(locked.DevelopmentTask),"ranking.json");
            Check(FileHash(rank)==locked.Ranking,"changed selection");
            using var doc=JsonDocument.Parse(File.ReadAllBytes(rank));
            Check(locked.Candidates.SequenceEqual(doc.RootElement.GetProperty("selected").EnumerateArray()
                .Select(x=>x.GetString())),"incorrect shortlist");
            methods=Complete15.Where(v=>Base15(v)||locked.Candidates.Contains(v.Id)).ToArray();
            Check(methods.Length==3+locked.Candidates.Length,"unknown or repeated representative");
            synthetic=locked.SyntheticTask;
            Console.WriteLine("PASS P15 freeze, selection, manifests, prior raw evidence, gain and sources");
        }
        TestMetrics();
        if(stage=="synthetic")
        {
            Check(PhaseSix.Main(["--m-study-p6"])==0 &&
                FileHash(Path.Combine(Evidence,"m-study-p6.json"))=="0C8DA5468175E09787C192A36B21BA836C63086D388F9EB5467E7DD68822E285",
                "P6 parity");
            methods=[..Complete15,..Diagnostics15];
            Timing15(methods);
            Turns15();
            Routes15(methods);
            Corrections15();
            Clicks15();
        }
        else Archive15(stage=="confirm",methods);
        Check(Digest(Methods15())==evaluation,"sources changed");
        var files=Directory.GetFiles(Evidence,"*.jsonl").Order().ToDictionary(p=>Path.GetFileName(p),FileHash);
        var manifest=new {stage,synthetic,evaluation,sources,files,methods,lockHash,
            gain=Gain15,clock=1_000_000,gridUs=1000,reference=Replay.Reference};
        using var stream=File.Open(Path.Combine(Evidence,"p15.json"),FileMode.CreateNew,FileAccess.Write);
        JsonSerializer.Serialize(stream,manifest,new JsonSerializerOptions{WriteIndented=true});
        Console.WriteLine($"PASS P15 {stage} {methods.Length} paths, {files.Count} tables");
    }
}
