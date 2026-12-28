using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseSix
{
    private static Input Down(int ms = 0, float x = 0, float y = 0) =>
        new(ms * 1000L, ms * 1000L, Contact.Down, x, y);
    private static Input Move(int ms, float x, float y = 0) => Down(ms,x,y) with { Kind = Contact.Move };
    private static Input Up(int ms, float x, float y = 0) => Down(ms,x,y) with { Kind = Contact.Up };
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private static string Digest<T>(T data) => Hash(JsonSerializer.SerializeToUtf8Bytes(data));
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidDataException(name);
    }

    private static SortedDictionary<string,string> Sources()
    {
        const string test = "windows/Rightpad.Receiver.Tests/";
        const string core = "windows/Rightpad.Receiver/";
        const string study = "tools/Rightpad.MStudy/";
        string[] paths =
        [
            test+"MStudy/Replay.cs", test+"MStudy/SyntheticChecks.cs", test+"MStudy/Kernels.cs",
            test+"Mr1MotionTests.cs", test+"Cz1CadenceSwitchTests.cs",
            core+"Motion/ResampledMotion.cs", core+"Motion/ITouchMotion.cs",
            core+"Motion/CausalFiniteCritical.cs", core+"Motion/CanonicalPositionQuantizer.cs",
            core+"Motion/LiveSensitivity.cs", core+"Motion/ZhqTrackpadDynamics.cs",
            core+"Settings/Cz1Cadence.cs", core+"Settings/Cz1Parameters.cs",
            study+"Study.targets", study+"Invoke-P6.ps1",
            .. Directory.GetFiles(Path.Combine(TestPaths.SourceRoot, study), "*.cs")
                .Select(path => study + Path.GetFileName(path))
        ];
        var result = new SortedDictionary<string,string>(StringComparer.Ordinal);
        foreach (string path in paths)
            result.Add(path, Hash(File.ReadAllBytes(Path.Combine(TestPaths.SourceRoot, path))));
        return result;
    }

    private static object Baselines()
    {
        Check(SyntheticChecks.Run() == 0, "P2 regression failed");
        using var p2 = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(TestPaths.EvidenceDirectory, "m-study-p2.json")));
        // Only immutable data sections from the P2 r5 report. Later P3 changed the test dispatcher.
        string Section(string name) => Hash(Encoding.UTF8.GetBytes(
            p2.RootElement.GetProperty(name).GetRawText().Replace("\r\n", "\n")));
        string inputs = Section("inputs"), kernels = Section("kernels"), rows = Section("rows");
        Check(inputs == "7B6AA3D94924ACF43182B5D791E4C19E77226E8877DA74A98FC023318BD693E8" &&
            kernels == "435D4B4A3F0B8D75EE719DA95A8BD4072D809504D8B462499E2D4CF932B0914B" &&
            rows == "64DB4F96C753D041DCB8EB0A402FEFDC391C41C9C6F65A9C61F53BCE7FD112A7",
            "Archived P2 inputs, kernels or output signatures differ");

        // Independent box average of a binary-exact line: +25 / -50 counts per ms.
        // One sample contributes 1 / -2 counts after division by the window length.
        Input[] line = [Down(), Move(4,5,-10), Up(8,10,-20)];
        var box = Kernel.Candidates.Single(k => k.Id == "M5-L24");
        var b = Replay.Play(line, 20, filter:box);
        for (int t = 8; t <= 40; t++)
        {
            var sum = Enumerable.Range(0,25).Sum(i => Math.Clamp(t - 8 - i, 0, 8));
            var history = Enumerable.Range(t-24,25).Select(i => new Point2(25,-50)*Math.Clamp(i-8,0,8));
            var mean = box.Evaluate(history.ToArray());
            var actual = b.Events.Where(o=>o.AtUs<=t*1000).ToArray();
            Check(Math.Abs(mean.X-sum)<1e-10 && Math.Abs(mean.Y+2*sum)<1e-10 &&
                Math.Abs(actual.Sum(o=>o.X)-mean.X)<1 && Math.Abs(actual.Sum(o=>o.Y)-mean.Y)<1,
                "M5-L24 independent mean");
        }
        Check(b.CompletedUs.Single()==40000 && b.Events.Sum(o=>o.X)==200 && b.Events.Sum(o=>o.Y)==-400,
            "M5-L24 endpoint");
        Console.WriteLine("PASS M0 / M5-L24 / C-Z1 and P2 r5 input, weight, 1512 result signatures");
        return new { inputs, kernels, rows, meanTrace=Digest(b), c=Replay.Reference };
    }

    // Compare position and velocity on the actual C12 grid before doing any
    // one-factor changes. The samples stop at the release fence, excluding glide.
    private static object CheckHeld(string name, Input[] path)
    {
        var reference = new HeldFollower(20,4);
        List<Point2> targets = [];
        var c = Replay.Play(path,15,cinematic:true,afterCStep: state =>
        {
            if (state.Gliding) return;
            var target = new Point2(state.Target.X,state.Target.Y);
            targets.Add(target);
            var actual = reference.Step(target);
            Check(actual == new Point2(state.Position.X,state.Position.Y) &&
                reference.Velocity == new Point2(state.Velocity.X,state.Velocity.Y), name+" C-Z1 held mismatch");
        });
        Check(targets.Count == path[^1].ArrivalUs/4000, name+" C held duration");
        List<Point2> m8 = [];
        Candidate.All[0].Play(path,15,observe:(t,target,_) =>
        {
            if (t >= 8000 && t < path[^1].ArrivalUs+8000) m8.Add(target);
        });
        var m8Four = m8.Where((_,i)=>i%4==0).ToArray();
        Check(m8Four.SequenceEqual(targets), name+" reconstruction grids do not agree after shifting 4 ms");
        List<object> probes = [];
        void Probe(int delay, int period, IReadOnlyList<Point2> points, int tau, bool a, bool v)
        {
            var held = new HeldFollower(tau,period,a,v);
            var trace = points.Select(held.Step).ToArray();
            Check(trace.All(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)), name+" invalid C dynamics");
            var u = points[^1] * (1/Math.Sqrt(points[^1].Dot(points[^1])));
            double beyond = trace.Max(p=>(p-points[^1]).Dot(u));
            probes.Add(new { delay,period,tau,limitAcceleration=a,limitVelocity=v,
                held.AccelerationHits,held.VelocityHits,overshootCounts=Math.Max(0,beyond),hash=Digest(trace) });
        }
        foreach (int tau in new[]{20,12,14,16})
        {
            foreach (bool a in new[]{true,false})
            foreach (bool v in new[]{true,false})
                Probe(12,4,targets,tau,a,v);
            Probe(8,4,m8Four,tau,true,true);
            Probe(8,1,m8,tau,true,true);
        }
        if (name=="stress")
            Check(reference.AccelerationHits>0 && reference.VelocityHits>0, "C limit probes not exercised");
        else
            Check(reference.AccelerationHits==0 && reference.VelocityHits==0, "Unexpected C reference limit");
        Console.WriteLine($"PASS {name}: {targets.Count} exact C12 held steps, {probes.Count} diagnostics");
        return new { name, input=Digest(path), output=Digest(c), steps=targets.Count, probes };
    }

    public static int Main(string[] args)
    {
        if (args is not ["--m-study-p6"]) return 2;
        try
        {
            var sources = Sources();
            var reference = Baselines();
            var held = new List<object>();
            foreach (var (name, speed) in new[]{("normal",100),("stress",1600)})
            {
                List<Input> ramp = [Down()];
                for (int t=8; t<=320; t+=8)
                    ramp.Add(Move(t, t*speed*.0008f, -t*speed*.0006f));
                ramp.Add(Up(640,ramp[^1].X,ramp[^1].Y));
                held.Add(CheckHeld(name, ramp.ToArray()));
            }
            var results = Candidate.All.Select(Verify).ToArray();
            Check(sources.SequenceEqual(Sources()), "Study source changed");
            var report = new { phase="P6", syntheticOnly=true, clockHz=1_000_000, gridUs=1000,
                sources, reference, held, results };
            using var file = File.Open(Path.Combine(TestPaths.EvidenceDirectory, "m-study-p6.json"),
                FileMode.CreateNew, FileAccess.Write);
            JsonSerializer.Serialize(file, report, new JsonSerializerOptions{WriteIndented=true});
            Console.WriteLine($"PASS P6 {results.Length} finite paths, synthetic only, digest {Digest(report)}");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
