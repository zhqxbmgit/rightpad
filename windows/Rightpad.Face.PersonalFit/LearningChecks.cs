using System.Diagnostics;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

internal static class LearningChecks
{
    private static void Require(bool ok, string message)
    {
        if (Host.Claimed || !ok) throw new InvalidDataException(message);
    }

    internal static TrainingSet Draw(int seed, bool wrong, bool transition = false, bool blinkChoice = false, bool wrongLeft = false)
    {
        using var shapes = new Patterns();
        var set = new TrainingSet();
        long seq = 0;
        for (int i = 0; i < Lesson.Count; i++)
        {
            Intent role = Lesson.At(i);
            for (int j = 0; j < (role == Intent.None ? 24 : 1); j++)
            {
                var scene = Scene.Make(seed+100*i+j);
                var pose = role switch
                {
                    Intent.Left => new Lids(.05 + (i%3)*.06, .45 + (i%4)*.1),
                    Intent.Right => new Lids(.5+(i%4)*.07,.03+(i%3)*.06),
                    _ => j switch
                    {
                        3 or 18 => Lids.Blink, 14 => new Lids(.17,.19),
                        8 => new Lids(.52,.5), _ => Lids.Open
                    }
                };
                if (wrong && i == (wrongLeft ? 2 : 1)) pose = blinkChoice ? Lids.Blink : wrongLeft ? new Lids(.59,.06) : new Lids(.03,.6);
                if (transition && i == 3) pose = pose.Approach(.22);
                var pair = shapes.Pair(scene, pose);
                var key = new Ticket(1,++seq,seq*25_000,seq*100,(int)(seq%3));
                set.Add(i,role,key,pair);
                Array.Clear(pair);
            }
        }
        Require(set.Freeze() && set.Fit.Count == 56 && set.Check.Count == 26, "Whole segments");
        return set;
    }

    private static async Task Fit(int seed, bool wrong, bool transition, bool blinkChoice = false, bool profile = false, bool noNumbers = false, bool wrongLeft = false)
    {
        using var set = Draw(seed,wrong,transition,blinkChoice,wrongLeft);
        int fault = set.Fit.FindIndex(t => t.Segment == (wrongLeft ? 2 : 1));
        var images = set.Fit.Concat(set.Check).Select(e => e.Pixels).ToArray();
        var probe = new FitProbe { Profile = profile, MissingSegment = blinkChoice ? 12 : 0, MissingNumbers = noNumbers };
        var timer = Stopwatch.StartNew();
        using var product = await Trainer.Fit(set, CancellationToken.None,probe);
        Require(set.Empty && probe.Reaped && images.All(p => p.AsSpan().IndexOfAnyExcept(0f) < 0), "Release after training");
        Require(probe.Weights != null && probe.NoControl == noNumbers && probe.Tested == 26 &&
            probe.Missing == (noNumbers ? 26 : blinkChoice ? 1 : 0) &&
            (product.Control == CrossCheck.Unavailable) == (probe.Missing != 0), "Independent control");
        if (profile) VerifyProfile(probe.ProfileFile!);
        Console.WriteLine($"FIT synthetic seed={seed} wrong={wrong} transition={transition} blinkChoice={blinkChoice} wrongLeft={wrongLeft} steps=150 tensors=12 cuda=4080-SUPER peakMiB={probe.Peak} ms={timer.ElapsedMilliseconds} bytes={probe.Bytes} parity={probe.MaxError:G4} check={product.Check}");
        Console.WriteLine($"HOLDOUT cnn={probe.Cnn}/{probe.Tested} numericHits={probe.Numeric} available={probe.Tested-probe.Missing} unavailable={probe.Missing} reduced={probe.Reduced} selectedWeight={probe.Weights![fault]:F3}");
        Require(product.Model.Cleared, "Uncleared inference buffers");
        if (seed == 99) Require(probe.Weights![fault] < .5, "Disputed example was not downweighted");
        using var patterns = new Patterns();
        int n = 0, rest = 0, blink = 0, left = 0, right = 0, opposite = 0, falseLight = 0;
        for (int j=0; j<24; j++)
        {
            var scene = Scene.Make(seed+10000+j);
            foreach (var (lids,expected) in new (Lids,Evidence)[]
                { (Lids.Open,Evidence.Rest), (Lids.Blink,Evidence.Veto),
                  (new(.05,.56),Evidence.Left), (new(.58,.08),Evidence.Right) })
            {
                var input = patterns.Pair(scene,lids);
                var p = product.Model.Predict(input);
                var guess = Decisions.Decide(p);
                if (guess == expected)
                {
                    if (guess == Evidence.Rest) rest++;
                    if (guess == Evidence.Veto) blink++;
                    if (guess == Evidence.Left) left++;
                    if (guess == Evidence.Right) right++;
                }
                if (guess != expected && guess is Evidence.Left or Evidence.Right)
                {
                    if (expected is Evidence.Rest or Evidence.Veto) falseLight++;
                    else opposite++;
                }
                Array.Clear(input);
                n++;
            }
        }
        Console.WriteLine($"TRANSFER synthetic count={n} rest={rest} veto={blink} left={left} right={right} opposite={opposite} falseSide={falseLight}");
        Require(rest > 0 && left > 0 && right > 0 && blink > 0 && falseLight == 0 && opposite == 0,
            "Natural reset or direction");
        if (profile)
        {
            var input = patterns.Pair(Scene.Make(seed+88881),Lids.Open);
            try
            {
                var time = new double[1000];
                for (int i=0;i<time.Length;i++)
                {
                    long start = Stopwatch.GetTimestamp();
                    _ = product.Model.Predict(input);
                    time[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                }
                Array.Sort(time);
                Require(product.Model.Cleared,"Repeated inference wipe");
                Console.WriteLine($"WARM n={time.Length} medianMs={time[499]:F4} p95Ms={time[949]:F4} p99Ms={time[989]:F4} maxMs={time[^1]:F4}");
                input[0]=float.NaN;
                try { product.Model.Predict(input); throw new Exception("Invalid pixel accepted"); }
                catch (InvalidDataException) { Require(product.Model.Cleared,"Invalid pixel leaked"); }
            }
            finally { Array.Clear(input); }
        }
    }

    internal static void RejectIncompatible(byte[] bytes, byte[] hash)
    {
        Require(!Host.Claimed && bytes.Length > 1024,"Synthetic graph only");
        static void Refuse(byte[] blob,byte[] digest)
        {
            try { using var m = new PersonalModel(blob,digest); }
            catch (Exception e) when (e is InvalidDataException or OnnxRuntimeException) { return; }
            throw new InvalidDataException("Incompatible graph accepted");
        }
        void Mutate(ReadOnlySpan<byte> pattern, int offset)
        {
            var changed = bytes.ToArray();
            try
            {
                int index = changed.AsSpan().LastIndexOf(pattern);
                Require(index >= 0, "Missing graph field");
                changed[index+offset] ^= 1;
                Refuse(changed,hash);
                Refuse(changed,SHA256.HashData(changed));
            }
            finally { Array.Clear(changed); }
        }
        Mutate("rp-fit-1"u8,7);
        Mutate("paired-cpu-v1"u8,12);
        Mutate("none,left,right|typical-natural"u8,5);
        Mutate("anatomical-LR"u8,11);
        // TensorShapeProto for [1,2,64,128], changed to [1,2,65,128].
        Mutate([10,2,8,1,10,2,8,2,10,2,8,64,10,3,8,128,1],11);
        Console.WriteLine("PASS rejected digest, version, policy, class order, crop and tensor shape changes");
    }

    private static void VerifyProfile(string path)
    {
        Require(Path.GetDirectoryName(path)==Host.Evidence,"External profile");
        using var trace = JsonDocument.Parse(File.ReadAllBytes(path));
        var nodes = trace.RootElement.EnumerateArray().Where(t=>t.GetProperty("cat").GetString()=="Node").ToList();
        Require(nodes.Count > 0 && nodes.All(t=>t.GetProperty("args").GetProperty("provider").GetString()
            == "CPUExecutionProvider"),"Unexpected execution provider");
        using var self = Process.GetCurrentProcess();
        var modules = self.Modules.Cast<ProcessModule>().Select(m=>m.ModuleName.ToLowerInvariant()).ToArray();
        Require(modules.Contains("onnxruntime.dll") && !modules.Any(s=>s.StartsWith("onnxruntime_providers_cuda")
            || s.StartsWith("cudnn") || s.StartsWith("cublas") || s.StartsWith("torch_cuda")
            || s.StartsWith("cudart") || s=="nvcuda.dll"), "GPU in host");
        Console.WriteLine($"CPU nodes={nodes.Count} only=CPUExecutionProvider version={PersonalModel.Version} gpuModules=0");
    }

    private static async Task Interrupt(int at)
    {
        using var stop = new CancellationTokenSource();
        using var set = Draw(320+at,false);
        var retained = set.Fit.Concat(set.Check).Select(t=>t.Pixels).ToArray();
        var probe = new FitProbe { CancelAt=at, Interrupt=stop };
        try
        {
            using var unexpected = await Trainer.Fit(set,stop.Token,probe);
            throw new InvalidDataException("Cancelled trainer completed");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        Require(probe.Reaped && set.Empty && retained.All(p=>p.AsSpan().IndexOfAnyExcept(0f)<0),"Cancellation wipe");
    }

    internal static async Task Run()
    {
        Require(!Host.Claimed, "Fixture required");
        Receipt.Stamp();
        await Fit(99,true,true);
        await Fit(415,false,false);
        await Fit(415,true,false,blinkChoice:true);
        await Fit(66,false,false,profile:true);
        await Fit(191,false,false,noNumbers:true);
        // Fresh drawings and an error on the other side, independent of
        // the examples that motivated the reliability calculation.
        await Fit(7843,false,false);
        await Fit(6917,true,false,wrongLeft:true);
        await Interrupt(1);
        await Interrupt(2);
        Console.WriteLine("PASS cancelled jobs, no surviving trainer or retained images");
    }
}
