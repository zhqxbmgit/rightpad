using System.Security.Cryptography;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

internal static class SyntheticChecks
{
    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidDataException(message);
    }

    private static string Digest<T>(T data) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data)));

    private static Dictionary<string,string> SourceDigests()
    {
        const string tests = "windows/Rightpad.Receiver.Tests/";
        const string receiver = "windows/Rightpad.Receiver/";
        string[] paths =
        [
            tests+"Program.cs", tests+"Mr1MotionTests.cs", tests+"Cz1CadenceSwitchTests.cs",
            tests+"MStudy/Kernels.cs", tests+"MStudy/Replay.cs", tests+"MStudy/SyntheticChecks.cs",
            receiver+"Motion/ResampledMotion.cs", receiver+"Motion/CanonicalPositionQuantizer.cs",
            receiver+"Motion/ZhqTrackpadDynamics.cs", receiver+"Motion/LiveSensitivity.cs",
            receiver+"Settings/Cz1Parameters.cs", receiver+"Settings/Cz1Cadence.cs"
        ];
        return paths.ToDictionary(p=>p,p=>Convert.ToHexString(SHA256.HashData(
            File.ReadAllBytes(Path.Combine(TestPaths.SourceRoot,p)))));
    }

    private static int CheckBaselines()
    {
        // Only the in-memory reconstruction oracles, not Runtime, device or settings tests.
        var proofs = Mr1MotionTests.Cases.Where(c =>
            c.Name.StartsWith("M-R1 independent ", StringComparison.Ordinal) ||
            c.Name is "M-R1 ordinary independent golden" or "M-R1 missed-tick independent golden"
                or "M-R1 UP final delta once no flush reconstruction completion"
                or "M-R1 native failure abort no retry and uncommitted ledger").ToArray();
        Require(proofs.Length == 11, "Review M-R1 reference cases");
        foreach (var proof in proofs) proof.Run();
        int czPaths = 0;
        Cz1CadenceSwitchTests.DeterministicOracle(Cz1Cadence.Hz250, Replay.Reference, path =>
        {
            var inputs = path.InputsMs.Select(e => new Input(e.T*1000, e.T*1000, e.Type switch
            {
                TouchEventType.Down => Contact.Down,
                TouchEventType.Move => Contact.Move,
                TouchEventType.Up => Contact.Up,
                _ => throw new InvalidDataException(path.Name)
            }, e.X, e.Y)).ToArray();
            var trace = Replay.Play(inputs, 10, cinematic:true);
            Require(trace.Events.SequenceEqual(path.OutputsUs.Select(e=>new Output(e.At,e.X,e.Y))) &&
                trace.CompletedUs.Single()==path.CompletionUs, path.Name+" C-Z1 replay parity");
            czPaths++;
        });
        Require(czPaths==4, "Review C-Z1 reference cases");
        CheckMr1Turn(false);
        CheckMr1Turn(true);
        Console.WriteLine($"PASS {proofs.Length} M-R1 proofs, 2 replay turns, C-Z1 250 Hz / {czPaths} replay paths");

        Input[] ramp = [Down(), Move(4,4,-2), Up(8,8,-4)];
        var m = Replay.Play(ramp, 10);
        var expected = Enumerable.Range(9,8).Select(t => new Output(t*1000,10,-5));
        Require(m.Events.SequenceEqual(expected) && m.CompletedUs.SequenceEqual([16000L]), "M8 timing");
        var c = Replay.Play(ramp, 10, cinematic: true);
        Require(c.Events.Length > 0 && c.Events[0] == new Output(16000,2,-1) &&
            c.Events.All(e => (e.AtUs - 12000) % 4000 == 0) && c.CompletedUs.Single() >= 20000,
            "C12 timing / first 4 ms step");
        return proofs.Length;
    }

    // The triangle has exact binary coordinates. Compute its integer output without
    // asking the reconstruction or Q0-C implementation for the expected position.
    private static void CheckMr1Turn(bool missed)
    {
        List<Input> inputs = [Down()];
        for (int i=4; i<80; i+=4)
        {
            int d = Math.Min(i,80-i);
            inputs.Add(Move(i,d/4f,-d/8f));
        }
        inputs.Add(Up(80,0));
        HashSet<long> skips = [];
        List<Output> expected = [];
        int x=0, y=0;
        int end = missed ? 97 : 88;
        for (int t=8; t<=end; t++)
        {
            if (missed && (t is >=25 and <43 || t is >=85 and <97))
            {
                skips.Add(t*1000L);
                continue;
            }
            int d = Math.Max(0,Math.Min(t-8,88-t));
            int dx = (18*d-4*x)/4, dy = (-18*d-8*y)/8;
            if (dx!=0 || dy!=0) expected.Add(new(t*1000L,dx,dy));
            x+=dx; y+=dy;
        }
        var trace = Replay.Play(inputs,18,missedUs:skips);
        Require(trace.Events.SequenceEqual(expected) && trace.CompletedUs.Single()==end*1000L &&
            trace.Missed==skips.Count,"M8 exact turn missed="+missed);
    }

    private static Input Down(int t = 0, float x = 0, float y = 0) => new(1000L*t,1000L*t,Contact.Down,x,y);
    private static Input Move(int t, float x, float y = 0) => new(1000L*t,1000L*t,Contact.Move,x,y);
    private static Input Up(int t, float x, float y = 0) => new(1000L*t,1000L*t,Contact.Up,x,y);

    private static void CheckKernel(Kernel k)
    {
        int r = k.LagMs;
        Require(Math.Abs(k.Weights.Sum()-1) < 1e-12 && k.Weights.SequenceEqual(k.Weights.Reverse()),
            k.Id + " weights");
        var line = Enumerable.Range(-r, k.SpanMs+1).Select(t => new Point2(12+t*.1, -4-t*.3)).ToArray();
        Point2 p = k.Evaluate(line);
        Require(Math.Abs(p.X-12)<1e-10 && Math.Abs(p.Y+4)<1e-10, k.Id+" affine");
        if (k.Shape == Shape.Quadratic)
        {
            var curve = Enumerable.Range(-r, k.SpanMs+1).Select(t => new Point2(t,t*t+t*2)).ToArray();
            var q = k.Evaluate(curve);
            Require(q.Dot(q) < 1e-18, k.Id+" polynomial");
        }
        var spike = new Point2[k.SpanMs+1];
        spike[r] = new(1,0);
        if (k.Shape != Shape.Delay) Require(k.Evaluate(spike).X is > 0 and < 1, k.Id+" smoothing");
        if (k.Shape == Shape.Directional)
        {
            for (int j=0; j<spike.Length; j++) spike[j] = new(j-r,0);
            spike[r] = new(1,1);
            p = k.Evaluate(spike);
            Require(Math.Abs(p.X-1d/6)<1e-10 && Math.Abs(p.Y-1d/r)<1e-10, k.Id+" split axes");
            // The last point bends away from an accelerating stroke. A world-axis
            // clamp can conceal spurious lateral motion in just one orientation.
            var bend = Enumerable.Range(0,k.SpanMs+1)
                .Select(i => new Point2(i*i*.02, i == k.SpanMs ? 4 : 0)).ToArray();
            foreach (double angle in new[] { .37, 1.52, 2.36, 3.73 })
            {
                double cos = Math.Cos(angle), sin = Math.Sin(angle);
                Point2 Rotate(Point2 a) => new(cos*a.X-sin*a.Y, sin*a.X+cos*a.Y);
                var error = k.Evaluate(bend.Select(Rotate).ToArray()) - Rotate(k.Evaluate(bend));
                Require(error.Dot(error) < 1e-18, k.Id+" rotated bend");
            }
        }
    }

    private static void CheckLifecycle(Kernel k)
    {
        Trace Play(params Input[] points) => Replay.Play(points,18,filter:k);
        static (int,int) Sum(Trace t) => (t.Events.Sum(e=>e.X), t.Events.Sum(e=>e.Y));
        Require(Play(Down(),Up(100,0)).Events.Length == 0, k.Id+" idle");

        // The first leg contributes 2.25 counts. At the new DOWN, the previous tail
        // and the fractional ledger must survive, but repositioning is not motion.
        foreach (int at in new[]{5,12,13})
        {
            var joined = Play(Down(), Up(4,.125f), Down(at,100,100), Up(at+4,100.875f,101));
            Require(Sum(joined) == (18,18) && joined.CompletedUs.Length == 1, k.Id+" join "+at);
        }
        // Both DOWNs are mapped to 24 ms by the receiver. The first contact's last
        // point is still pending. Changing only the arrival must not rotate its tail.
        Input[] Rejoin(int at) => [Down(), Move(4,4,2) with {StampUs=8000},
            Up(5,10,6) with {StampUs=16000}, Down(at,100,100), Up(22,101,99)];
        Require(Replay.Play(Rejoin(6),18).Events.SequenceEqual(Replay.Play(Rejoin(16),18).Events),
            "M8 join reference");
        Require(Play(Rejoin(6)).Events.SequenceEqual(Play(Rejoin(16)).Events),
            k.Id+" pending mapped endpoint at rejoin");
        var separate = Play(Down(),Up(4,.125f),Down(100,100,100),Up(104,100.875f,101));
        Require(Sum(separate) == (17,18) && separate.CompletedUs.Length == 2, k.Id+" fresh ledger");
        var save = Play(Down(),Move(4,1),Up(8,2) with {Gain=10});
        Require(Sum(save)==(28,0), k.Id+" incremental gain");

        var cancel = Play(Down(),Move(4,10),new(6000,6000,Contact.Cancel,0,0));
        Require(cancel.Events.Length==0 && cancel.CompletedUs.Length==0,k.Id+" cancel");
        var reset = Play(Down(),Move(4,10),Down(7,40) with {Run=2}, Up(10,41) with {Run=2});
        Require(Sum(reset)==(18,0),k.Id+" run change");
        var during = Play(Down(),Move(4,10),Up(10,30),new(17000,17000,Contact.Cancel,0,0));
        Require(during.Events.All(e=>e.AtUs<17000),k.Id+" cancel pending");
        var pause = Play(Down(),Move(8,1),Move(200,2),Up(208,2));
        Require(!pause.Events.Any(e=>e.AtUs > (16+k.SpanMs)*1000 && e.AtUs<200000),k.Id+" hold");
        var dup = Play(Down(),Move(8,2),Move(8,3),Up(12,3));
        Require(dup.Duplicates==1 && Sum(dup)==(54,0),k.Id+" duplicate");
        var early = Play(Down(),Move(4,3),Up(90,3));
        var late = Play(Down(),Move(4,3),Move(32,21) with {ArrivalUs=70000},Up(90,21));
        Require(late.Late>0 && early.Events.Where(e=>e.AtUs<70000)
            .SequenceEqual(late.Events.Where(e=>e.AtUs<70000)),k.Id+" immutable prefix");
        var skipped = Replay.Play([Down(),Move(4,2),Up(8,3)],18,filter:k,
            missedUs:new HashSet<long>{10000,11000,12000});
        Require(skipped.Missed==3 && Sum(skipped)==(54,0) &&
            !skipped.Events.Any(e=>e.AtUs>=10000 && e.AtUs<=12000),k.Id+" missed tick");
        var missedJoin = Replay.Play(Rejoin(6),18,filter:k,missedUs:new HashSet<long>{23000,24000,25000});
        Require(missedJoin.Missed==3 && Sum(missedJoin)==(198,90) &&
            !missedJoin.Events.Any(e=>e.AtUs>=23000 && e.AtUs<=25000), k.Id+" missed join");
        var backward = Play(Down(), Move(3,1), Move(5,2) with {StampUs=1000},
            Up(8,3) with {StampUs=500000});
        Require(backward.CompletedUs.Single()==16000+k.SpanMs*1000 && Sum(backward)==(54,0),
            k.Id+" backward stamp fallback");
        var fault = new FilterStage(k);
        fault.Begin(0,default);
        int attempts = 0;
        try
        {
            for (int i=0;i<=k.SpanMs;i++)
                fault.Step(1000*i,new(20,10),true,true,(_,_) => { attempts++; throw new IOException(); });
            throw new InvalidDataException(k.Id+" missing output fault");
        }
        catch (IOException) when (attempts == 1) { }
        fault.Begin(100000,default);
        for (int i=0;i<=k.SpanMs;i++)
            fault.Step(100000+1000*i,default,true,true,(_,_) => attempts++);
        Require(attempts==1,k.Id+" output fault cleared");
        var turn = Play(Down(),Move(8,3),Move(100,3,.25f),Move(200,3,1),Up(350,3,3));
        Require(Sum(turn)==(54,54) && turn.Events.Where(e=>e.AtUs>=100000).All(e=>e.X==0)
            && turn.Events.Any(e=>e.AtUs<200000 && e.Y>0), k.Id+" tiny orthogonal leg");
        var fold = Play(Down(), Move(8,40,-12), Move(120,40,-12), Up(128,10,20));
        Require(Sum(fold)==(180,360) && fold.Events.Any(e=>e.X<0) &&
            fold.Events.Where(e=>e.AtUs<120000).Sum(e=>e.X)==720,k.Id+" deliberate return");
    }

    private static IEnumerable<(string Name,Input[] Points)> Paths()
    {
        // Paired inputs: no future data or hidden clean path is supplied to the kernel.
        foreach (var path in new[]{"straight","arc","reverse","diagonal"})
        foreach (int hz in new[]{0,5,10,20,30})
        {
            List<Input> points = [Down()];
            for (int t=8;t<=400;t+=8)
            {
                double s=t/400.0, angle=s*Math.PI/2;
                double n=.4*Math.Sin(2*Math.PI*hz*t/1000);
                var xy = path switch
                {
                    "straight" => new Point2(40*s,n),
                    "arc" => new Point2((25+n)*Math.Sin(angle),25-(25+n)*Math.Cos(angle)),
                    "reverse" => new Point2(40*Math.Min(s,1-s),n),
                    _ => new Point2(32*s+0.6*n,-24*s+0.8*n)
                };
                points.Add(Move(t,(float)xy.X,(float)xy.Y));
            }
            points.Add(Up(420,points[^1].X,points[^1].Y));
            yield return ($"{path}-{hz}",points.ToArray());
        }
        yield return ("subms", [Down(),new(8426,8426,Contact.Move,1.75f,0),
            new(32100,16700,Contact.Move,2.5f,-1),new(32100,24980,Contact.Move,3,-1),
            new(38040,38040,Contact.Up,3,1)]);
    }

    internal static int Run()
    {
        try
        {
            string path = Path.Combine(TestPaths.EvidenceDirectory, "m-study-p2.json");
            if (File.Exists(path)) throw new IOException("Use a fresh task for study evidence");
            var sources = SourceDigests();
            int mr1 = CheckBaselines();
            var kernels = Kernel.Candidates.Concat(Kernel.Candidates.Select(k=>k.LagMs)
                .Distinct().Select(Kernel.Delay)).ToArray();
            foreach (var k in kernels)
            {
                CheckKernel(k);
                CheckLifecycle(k);
                Console.WriteLine($"PASS {k.Id} fixed kernel and lifecycle");
            }
            var paths = Paths().ToArray();
            List<object> rows = [];
            foreach (var (name,inputs) in paths)
            foreach (int gain in new[]{10,15,18,20})
            {
                var m0 = Replay.Play(inputs,gain);
                var c = Replay.Play(inputs,gain,cinematic:true);
                void Record(string id, Trace t) => rows.Add(new { name,gain,id,hash=Digest(t),
                    outputs=t.Events.Length,completed=t.CompletedUs.Single(),t.Missed,t.Late });
                Record("M0",m0);
                Record("C-Z1",c);
                var pass = Replay.Play(inputs,gain,filter:Kernel.Delay(0));
                Require(pass.Events.SequenceEqual(m0.Events) && pass.CompletedUs.SequenceEqual(m0.CompletedUs),
                    name+" unfiltered M0 identity");
                foreach (var k in kernels)
                {
                    var t = Replay.Play(inputs,gain,filter:k);
                    string tag = $"{name} {gain} {k.Id}";
                    Require(t.Events.All(e=>e.AtUs>=8000 && e.AtUs<=t.CompletedUs.Single()) &&
                        t.Events.Zip(t.Events.Skip(1)).All(p=>p.First.AtUs < p.Second.AtUs), tag+" chronology");
                    Require(t.CompletedUs.Single() == m0.CompletedUs.Single()+k.SpanMs*1000, tag+" bound");
                    var end = inputs[^1];
                    Require(Math.Abs((double)end.X*gain-t.Events.Sum(e=>e.X))<1 &&
                            Math.Abs((double)end.Y*gain-t.Events.Sum(e=>e.Y))<1, tag+" endpoint");
                    if (k.Shape == Shape.Delay)
                        Require(t.Events.SequenceEqual(m0.Events.Select(e=>e with {AtUs=e.AtUs+k.LagMs*1000})),
                            tag+" delay control");
                    Record(k.Id,t);
                }
            }

            Require(sources.SequenceEqual(SourceDigests()), "Study sources changed during the run");
            var report = new { stage="P2", syntheticOnly=true, sources, clockHz=1000000, gridUs=1000,
                baselineMr1=mr1, cz1=Replay.Reference, cz1Hz=250, inputs=paths.Select(p=>new {p.Name,hash=Digest(p.Points)}),
                kernels=kernels.Select(k=>new {k.Id, shape=k.Shape.ToString(), k.SpanMs,k.LagMs,
                    k.TangentSpanMs,k.Weights,k.TangentWeights}),rows };
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            JsonSerializer.Serialize(file, report, new JsonSerializerOptions{WriteIndented=true});
            Console.WriteLine($"PASS P2 synthetic only: {paths.Length} paths, {kernels.Length} filters/controls, {rows.Count} traces");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
