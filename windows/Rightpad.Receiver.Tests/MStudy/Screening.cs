using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

// Invoked only by the study command. The held-out set has a separate entry and
// requires an explicit shortlist bound to this implementation and evaluation plan.
internal static partial class Screening
{
    private static readonly int[] Gains = [18, 15, 20, 10];
    private static readonly int[] Speeds = [40, 100, 220];
    private static readonly int[] Deliveries = [0, 8, 16];
    private static string Evidence => TestPaths.EvidenceDirectory;
    private static string Repo(string path) => Path.Combine(TestPaths.SourceRoot, path);
    private static double Norm(Point2 p) => Math.Sqrt(p.Dot(p));
    private static Point2 Normal(Point2 p) => new(-p.Y,p.X);
    private static Point2 Delta(Output e) => new(e.X,e.Y);
    private static Point2 Position(Input e) => new(e.X,e.Y);
    private static double Rms(IEnumerable<double> a) => Math.Sqrt(a.Average(x=>x*x));
    private static double Quantile(IEnumerable<double> a, double fraction)
    {
        var b = a.Order().ToArray();
        double x = (b.Length-1)*fraction;
        int l = (int)x;
        return b[l]+(b[(int)Math.Ceiling(x)]-b[l])*(x-l);
    }
    private static Point2 Unit(double angle)
    {
        static double Snap(double v) => Math.Abs(v)<1e-12 ? 0 : v;
        return new(Snap(Math.Cos(angle)), Snap(Math.Sin(angle)));
    }
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private static string Digest<T>(T value) => Hash(JsonSerializer.SerializeToUtf8Bytes(value));
    private static void Check(bool condition,string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private sealed record Variant(string Id, Kernel? Shape = null)
    {
        public int Wait => Shape?.LagMs ?? 0;
        public bool IsC => Id=="C-Z1";
        public Trace Apply(Input[] inputs,int gain, Action<ZhqTrackpadDynamics>? observe=null)
        {
            var t=Replay.Play(inputs,gain,IsC,Shape,afterCStep:observe);
            Check(t.Events.Zip(t.Events.Skip(1)).All(pair=>pair.First.AtUs<pair.Second.AtUs),
                Id+" non-monotone output");
            return t;
        }
    }
    private static readonly Variant[] All =
    [
        new("M0"), new("C-Z1"),
        .. Kernel.Candidates.Concat(Kernel.Candidates.Select(k=>k.LagMs).Distinct().Order().Select(Kernel.Delay))
            .Select(k=>new Variant(k.Id,k))
    ];

    private static Input[] Deliver(Input[] path,int burst)
    {
        if (burst==0) return path;
        long grid=burst*1000;
        return path.Select(e=>e with {ArrivalUs=((e.StampUs+grid-1)/grid)*grid}).ToArray();
    }

    private static Point2 End(Trace t) => new(t.Events.Sum(e=>(long)e.X),t.Events.Sum(e=>(long)e.Y));
    private static double AxisError(Point2 d) => Math.Max(Math.Abs(d.X),Math.Abs(d.Y));

    private static void CheckSingle(Input[] path,int gain,Variant variant,Trace t,long m0End)
    {
        if (variant.IsC) return;
        var error = End(t) - (Position(path[^1])-Position(path[0]))*gain;
        Check(AxisError(error)<1 && t.CompletedUs.Single()==m0End+variant.Wait*2000L,
            $"Endpoint {variant.Id} {gain} {error} {t.CompletedUs.Single()} {m0End}");
    }

    private static object Tail(Output[] events,long start)
    {
        int i=Array.FindIndex(events,e=>e.AtUs>=start);
        if (i<0) return new {ms=0d,counts=0d,step=0d};
        double distance=0,step=0;
        for (;i<events.Length;i++)
        {
            double d=Norm(Delta(events[i]));
            distance+=d;
            step=Math.Max(d,step);
        }
        return new {ms=(events[^1].AtUs-start)/1000d,counts=distance,step};
    }

    private sealed class Rows(string name) : IDisposable
    {
        private readonly StreamWriter writer = new(new FileStream(Path.Combine(Evidence,name+".jsonl"),
            FileMode.CreateNew, FileAccess.Write),new UTF8Encoding(false));
        public int Count { get; private set; }
        public void Add<T>(T data)
        {
            writer.WriteLine(JsonSerializer.Serialize(data));
            Count++;
        }
        public void Dispose()
        {
            writer.Dispose();
            Console.WriteLine($"{name}: {Count} rows");
        }
    }

    private static SortedDictionary<string,string> Sources()
    {
        const string tests="windows/Rightpad.Receiver.Tests/";
        const string prod="windows/Rightpad.Receiver/";
        string[] source =
        [
            "docs/M_MODE_P3_PROTOCOL.md",tests+"Program.cs",tests+"Cz1CadenceSwitchTests.cs",tests+"Mr1MotionTests.cs",
            prod+"Motion/ResampledMotion.cs",prod+"Motion/ZhqTrackpadDynamics.cs",prod+"Motion/LiveSensitivity.cs",
            prod+"Motion/CanonicalPositionQuantizer.cs",prod+"Settings/Cz1Cadence.cs",prod+"Settings/Cz1Parameters.cs",
            .. Directory.GetFiles(Repo(tests+"MStudy"),"*.cs").Select(f=>tests+"MStudy/"+Path.GetFileName(f))
        ];
        var digest = new SortedDictionary<string,string>(StringComparer.Ordinal);
        foreach (string file in source) digest.Add(file,Hash(File.ReadAllBytes(Repo(file))));
        return digest;
    }

    private sealed record Freeze(string Evaluation, string[] Candidates, int Gain);

    internal static int Run(string stage)
    {
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Check(stage is "synthetic" or "development" or "confirm","Unknown P3 phase");
            var sources=Sources();
            string evaluation=Digest(sources);
            Console.WriteLine($"P3 {stage} {evaluation}");
            string manifest=Path.Combine(Evidence,"p3.json");
            Check(!File.Exists(manifest),"Use a new task");
            var variants=All;
            Freeze? locked=null;
            if (stage=="confirm")
            {
                locked=JsonSerializer.Deserialize<Freeze>(File.ReadAllBytes(Repo("docs/M_MODE_P3_FREEZE.json")))!;
                Check(locked.Evaluation==evaluation && locked.Candidates.Length is >=1 and <=2 &&
                    locked.Candidates.Distinct().Count()==locked.Candidates.Length && locked.Gain is 15 or 18,
                    "Evidence does not match preregistered shortlist");
                variants=All.Where(v=>v.Shape==null ||
                    (v.Shape.Shape!=Shape.Delay && locked.Candidates.Contains(v.Id))).ToArray();
                Check(variants.Length==locked.Candidates.Length+2,"Unknown shortlisted filter");
            }
            var sw=System.Diagnostics.Stopwatch.StartNew();
            Check(SyntheticChecks.Run()==0,"P2 regression failed");
            if (stage=="synthetic")
            {
                TestMetrics();
                Timing();
                Corners();
                Corridors();
            }
            else
            {
                if (stage=="development") HighRate();
                Personal(stage=="confirm",variants);
            }
            Check(evaluation==Digest(Sources()),"P3 sources changed during execution");
            var files=Directory.GetFiles(Evidence,"*.jsonl").Order().ToDictionary(
                f=>Path.GetFileName(f),f=>Hash(File.ReadAllBytes(f)));
            var data=new {stage,evaluation,sources,locked,files,reference=Replay.Reference,cadence=250,
                variants=variants.Select(v=>new {v.Id,v.Wait}),gains=Gains};
            using var file=File.Open(manifest,FileMode.CreateNew,FileAccess.Write);
            JsonSerializer.Serialize(file,data,new JsonSerializerOptions{ WriteIndented=true });
            Console.WriteLine($"PASS {stage} in {sw.Elapsed.TotalSeconds:F1}s");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
