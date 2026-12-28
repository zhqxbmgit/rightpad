using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

// Reuse the existing archive validation and the exact P7 timing fixtures.
// Read only development round 5. No access to the confirm rounds here.
internal static partial class Screening
{
    internal static IEnumerable<(string Name,Input[] Path)> Short14()
    {
        foreach (var task in ReadRound(Archives.Single(a => a.Round == 5)))
            if (task.Number is 2 or 6 or 8) yield return ($"5-{task.Number:D2}", ConvertPath(task));
    }

    internal static Input[] Slow14(int axis, int phase, int burst)
    {
        var u = Unit(axis * Math.PI / 2);
        int begin = 40 + phase;
        List<Input> p = [Pt(0,default,Contact.Down)];
        for (int t = 0; t <= 800; t += 8) p.Add(Pt(begin+t,u*(Math.Min(t,800-t)*40/1000d)));
        p.Add(Pt(begin+1100,default,Contact.Up));
        return Deliver(p.ToArray(),burst);
    }
}

internal static partial class PhaseFourteen
{
    private static readonly Lazy<(string Name,Input[] Path)[]> ShortData = new(() => Screening.Short14().ToArray());
    private static (string Name,Input[] Path)[] ShortInputs => ShortData.Value;
    private static Input D(int t=0, float x=0,float y=0) => new(t*1000L,t*1000L,Contact.Down,x,y);
    private static Input M(int t,float x,float y=0) => D(t,x,y) with {Kind=Contact.Move};
    private static Input U(int t,float x=0,float y=0) => D(t,x,y) with {Kind=Contact.Up};
    private static Input Cancel(int t) => D(t) with {Kind=Contact.Cancel};
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }
    private static string Digest<T>(T item) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(item)));
    private static string FileHash(string name) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(name)));
    private static string Evidence(string name) => Path.Combine(TestPaths.EvidenceDirectory,name);
    private static Point2 Total(Trace t) => new(t.Events.Sum(e=>(long)e.X),t.Events.Sum(e=>(long)e.Y));
    private static double Axis(Point2 d) => Math.Max(Math.Abs(d.X),Math.Abs(d.Y));
    private static double Length(Point2 d) => Math.Sqrt(d.Dot(d));

    private static SortedDictionary<string,string> Sources()
    {
        string root = TestPaths.SourceRoot;
        string[] files =
        [
            "windows/Rightpad.Receiver/GestureProcessor.cs", "windows/Rightpad.Receiver/Motion/ResampledMotion.cs",
            "windows/Rightpad.Receiver/Motion/CanonicalPositionQuantizer.cs",
            "windows/Rightpad.Receiver/Motion/ZhqTrackpadDynamics.cs",
            "windows/Rightpad.Receiver.Tests/MStudy/PersonalReplay.cs",
            "windows/Rightpad.Receiver.Tests/MStudy/Screening.cs",
            "windows/Rightpad.Receiver.Tests/MStudy/Replay.cs",
            "tools/Rightpad.MStudy/Damping.cs", "tools/Rightpad.MStudy/RoundTwoReplay.cs",
            "docs/M_MODE_P7_FREEZE.json"
        ];
        var result = new SortedDictionary<string,string>(StringComparer.Ordinal);
        foreach (var file in files) result.Add(file,FileHash(Path.Combine(root,file)));
        foreach (var path in Directory.GetFiles(Path.Combine(root,"tools","Rightpad.MStudyP14")))
            if (Path.GetExtension(path) is ".cs" or ".ps1" or ".targets")
                result.Add("tools/Rightpad.MStudyP14/"+Path.GetFileName(path),FileHash(path));
        return result;
    }

    private static void Same(Trace a, Trace b, string label) =>
        Check(a.Events.SequenceEqual(b.Events) && a.CompletedUs.SequenceEqual(b.CompletedUs) &&
              a.Late==b.Late && a.Missed==b.Missed && a.Duplicates==b.Duplicates,label+" trace mismatch");

    private static object Baselines()
    {
        Check(PhaseSix.Main(["--m-study-p6"]) == 0, "P6 regression");
        string p6 = FileHash(Evidence("m-study-p6.json"));
        Check(p6 == "0C8DA5468175E09787C192A36B21BA836C63086D388F9EB5467E7DD68822E285",
            "P6 archive mismatch: "+p6);
        List<object> oracle = [];
        foreach (var cadence in new[]{Cz1Cadence.Hz250,Cz1Cadence.Hz500})
        {
            Cz1CadenceSwitchTests.DeterministicOracle(cadence, Replay.Reference, original =>
            {
                var path = original.InputsMs.Select(e => new Input(e.T*1000,e.T*1000,e.Type switch
                {
                    TouchEventType.Down => Contact.Down,
                    TouchEventType.Move => Contact.Move,
                    TouchEventType.Up => Contact.Up,
                    _ => throw new InvalidDataException()
                },e.X,e.Y,Gain:10)).ToArray();
                var full = Replay14.Play(path,cinematic:true,cadence:cadence);
                Check(full.Events.SequenceEqual(original.OutputsUs.Select(o=>new Output(o.At,o.X,o.Y))) &&
                    full.CompletedUs.Single()==original.CompletionUs, original.Name+" C oracle");
                int period = Cz1Cadences.PeriodMs(cadence);
                var held = Probe14.Held(path,new(12,period,QuietSteps:period==2 ? 2 : 0));
                var cutoff = path[^1].StampUs+12000;
                Check(Probe14.Quantize(held,12000,period,false).SequenceEqual(full.Events.Where(e=>e.AtUs<cutoff)),
                    original.Name+" C held integers");
                oracle.Add(new {original.Name,period,steps=held.Count,trace=Digest(full)});
            });
        }
        Check(oracle.Count==8,"C oracle count");
        Console.WriteLine("PASS P6 r2 archive, C 250/500 reference states, integer traces, glide & completion");
        return new { p6,oracle };
    }

    private static Input[] Ramp14(int speed)
    {
        List<Input> path=[D()];
        for (int t=8;t<=320;t+=8) path.Add(M(t,t*speed*.0008f,-t*speed*.0006f));
        path.Add(U(640,path[^1].X,path[^1].Y));
        return path.ToArray();
    }

    private static object CheckHeld()
    {
        List<object> probes=[];
        var specs = new HeldSpec[]
        {
            new(12,4),new(12,2),new(12,2,QuietSteps:2),
            new(8,4),new(8,2),new(8,1),new(8,4,19),new(8,4,18)
        };
        void Run(string label, Input[] path, HeldSpec spec, HashSet<long>? skip=null)
        {
            var frames = Probe14.Held(path,spec,skip);
            Check(frames.Count>0 && frames.All(f=>double.IsFinite(Length(f.Step.P)) &&
                f.AtUs>=f.DueUs && skip?.Contains(f.AtUs)!=true),label+" held");
            if(spec.CapSpeed) Check(frames.All(f=>Length(f.Step.V)<=Replay.Reference.MaxVelocity+1e-7),"speed cap");
            var outputs = new List<object>();
            foreach(int period in new[]{1,2,4}.Where(p=>p>=spec.StepMs))
            foreach(bool q in new[]{false,true})
            {
                var events = Probe14.Quantize(frames, spec.DelayMs*1000L,period,q);
                int i=0;
                Point2 sent=default;
                foreach (var f in frames)
                {
                    if (i>=events.Length || events[i].AtUs != f.AtUs) continue;
                    var e=events[i++];
                    sent+=new Point2(e.X,e.Y);
                    Check(Axis(f.Step.P-sent) <= (q ? 1 : .5),label+" rounding");
                }
                Check(i==events.Length,label+" cadence");
                outputs.Add(new {period,q,count=i,hash=Digest(events)});
            }
            int a=frames.Count(f=>f.Step.CappedA),v=frames.Count(f=>f.Step.CappedV);
            if(label=="normal") Check(a==0 && v==0,label+" unexpected limit");
            var last=frames[^1].X;
            double beyond=Length(last)==0 ? 0 : Math.Max(0,frames.Max(f=>(f.Step.P-last).Dot(last)/Length(last)));
            if (label=="stress" && spec is {StepMs:4,TauMs:20,CapSpeed:true,CapAcceleration:true})
                Check(a==155 && v==107 && Math.Abs(beyond-136.04)<.01,"P6 cap counts");
            probes.Add(new {label,spec,steps=frames.Count,a,v,snap=frames.Count(f=>f.Step.Snap),
                beyond,states=Digest(frames),outputs});
        }

        foreach (int speed in new[]{100,1600})
        {
            var path=Ramp14(speed);
            foreach(var spec in specs) Run(speed==100?"normal":"stress",path,spec);
            var c=Probe14.Held(path,new(12,4));
            var m=Probe14.Held(path,new(8,4));
            Check(c.Count==160 && m.Count==c.Count && c.Zip(m).All(pair=>
                pair.First.AtUs==pair.Second.AtUs+4000 && pair.First.X==pair.Second.X &&
                pair.First.Step==pair.Second.Step),"P6 4 ms shift");
            if (speed==1600)
                foreach(int tau in new[]{20,19,18})
                foreach(bool a in new[]{false,true})
                foreach(bool v in new[]{false,true})
                    if (!a || !v) Run("cap-control",path,new(8,4,tau,0,a,v));
        }
        foreach (int phase in new[]{2,3})
        foreach (int burst in new[]{0,8,16})
        foreach (var spec in specs)
            Run($"phase-{phase}-batch-{burst}",Screening.Slow14(0,phase,burst),spec);
        foreach (var spec in specs)
        {
            Run("missed",Ramp14(100),spec,[16000,17000,18000,19000,20000,64000]);
            Run("tiny",[D(),M(8,.01f),M(16,.02f),U(48,.02f)],spec);
        }
        var immediate=new Held14(new(12,2));
        var delayed=new Held14(new(12,2,QuietSteps:2));
        var tiny=new Point2(.001,0);
        Check(immediate.Step(tiny).Snap && !delayed.Step(tiny).Snap && !delayed.Step(tiny).Snap &&
              delayed.Step(tiny).Snap && !delayed.Step(default).Snap,"500 Hz snap gate");
        Console.WriteLine($"PASS A: {probes.Count} held probes, phase/batch, held parity, limit and snap controls");
        return probes;
    }

    public static int Main(string[] args)
    {
        if (args is not ["--m-study-p14"]) return 2;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var sources=Sources();
            var reference=Baselines();
            var parity=CheckParity();
            var a=CheckHeld();
            var b=FirSpec.All.Select(CheckFinite).ToArray();
            var corrections=Corrections();
            var clicks=Clicks();
            var timelines=Timelines();
            Check(sources.SequenceEqual(Sources()),"Source changed");
            var report=new {phase="P14",clockHz=1_000_000,gridUs=1000,gain=15,oracleGain=10,
                sources,reference,parity,a,b,corrections,clicks,timelines};
            using var file = File.Open(Evidence("p14.json"),FileMode.CreateNew,FileAccess.Write);
            JsonSerializer.Serialize(file,report,new JsonSerializerOptions{WriteIndented=true});
            Console.WriteLine($"PASS P14 memory-only checks {Digest(report)}");
            return 0;
        }
        catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
    }
}
