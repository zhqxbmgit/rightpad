using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Rightpad.Face.Binocular;

internal static partial class Checks
{
    private static int assertions;
    private static void Require(bool value, string reason)
    {
        if (!value) throw new InvalidOperationException(reason);
        assertions++;
    }

    private static void Invalid(Action test, string reason)
    {
        try { test(); }
        catch (InvalidDataException e) when (e.Message == reason) { assertions++; return; }
        throw new InvalidOperationException("Not rejected: " + reason);
    }

    private sealed record Reference(string Model, string Patterns, double[][] Scores, string[] Decisions,
        int[] Stream, string[] Lamps);
    private sealed record Timings(int Count, double MedianMs, double P95Ms, double P99Ms, double MaxMs,
        double MeanMs, double? TotalCpuMs, long PeakWorkingBytes);

    private static Timings Summary(double[] times, TimeSpan? used = null)
    {
        Array.Sort(times);
        double Percentile(double p) => times[(int)Math.Ceiling(times.Length * p) - 1];
        using var process = Process.GetCurrentProcess();
        return new(times.Length, Percentile(.5), Percentile(.95), Percentile(.99), times[^1],
            times.Average(), used?.TotalMilliseconds, process.PeakWorkingSet64);
    }

    internal static void Verify(string evidence, string candidate)
    {
        using var process = Process.GetCurrentProcess();
        string path = Path.Combine(evidence, "patterns.f32");
        Reference expected = JsonSerializer.Deserialize<Reference>(
            File.ReadAllText(Path.Combine(evidence, "reference.json")))!;
        Manifest manifest = CpuModel.ReadManifest(candidate);
        Require(manifest.Sha256 == expected.Model && Files.Hash(path) == expected.Patterns, "Same model and pairs");
        Require(expected.Scores.Length == 359 && expected.Decisions.Length == 359 &&
                expected.Stream.Length == 29 && expected.Lamps.Length == 29, "Reference lengths");

        long start = Stopwatch.GetTimestamp();
        using var model = CpuModel.Open(candidate);
        double load = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Console.WriteLine($"Loaded ORT {CpuModel.Version} in {load:F2} ms, available {string.Join(',', CpuModel.Providers)}");
        Require(CpuModel.Version == "1.32.0", "ORT version");
        double error = 0;
        var cpu = new Evidence[expected.Scores.Length];
        var pair = new float[EyeCrop.Pair];
        using (var stream = File.OpenRead(path))
        {
            for (int i = 0; i < cpu.Length; i++)
            {
                stream.ReadExactly(MemoryMarshal.AsBytes(pair.AsSpan()));
                var scores = model.Predict(pair);
                double[] actual = [scores.None, scores.Left, scores.Right, scores.Relax];
                var reference = expected.Scores[i];
                Require(reference.Length == 4, "Reference shape");
                for (int j = 0; j < 4; j++)
                    error = Math.Max(error, Math.Abs(actual[j] - reference[j]));
                cpu[i] = scores.Decide();
                Require(cpu[i].ToString() == expected.Decisions[i], $"Decision {i}");
                Require(Array.IndexOf(actual, actual[..3].Max()) ==
                        Array.IndexOf(reference, reference[..3].Max()), $"Top class {i}");
                Require(model.Cleared, $"Buffer clear {i}");
            }
            Require(stream.Position == stream.Length && error <= Contract.Tolerance, $"Score tolerance {error:E}");
        }
        Require(cpu.Skip(320).Contains(Evidence.Reject), "No reject coverage");
        var latch = new Lamps(1);
        for (int i = 0; i < expected.Stream.Length; i++)
        {
            Ticket key = Example.Key(i);
            var light = latch.Receive(key, key.ArrivalUs + 1000, cpu[expected.Stream[i]]);
            Require(!light.Missing && light.Side.ToString() == expected.Lamps[i], $"Lamp sequence {i}");
        }
        Require(latch.Starts == 5 && latch.Stop() == default, "Latch count");
        Console.WriteLine($"PASS {cpu.Length} pairs, max error {error:E4}, 29 lamp frames, five activations");

        var elapsed = new double[1000];
        TimeSpan begin = process.TotalProcessorTime;
        for (int i = 0; i < elapsed.Length; i++)
        {
            long tick = Stopwatch.GetTimestamp();
            _ = model.Predict(pair).Decide();
            elapsed[i] = Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
        }
        var timing = Summary(elapsed, process.TotalProcessorTime - begin);
        Console.WriteLine($"CPU single-thread inference {timing}");
        int kernels = VerifyProvider(evidence, candidate, manifest, pair);
        process.Refresh();
        var loaded = process.Modules.Cast<ProcessModule>().ToList();
        var runtime = loaded.Single(m => m.ModuleName.Equals("onnxruntime.dll", StringComparison.OrdinalIgnoreCase));
        Require(string.Equals(Path.GetDirectoryName(runtime.FileName), candidate, StringComparison.OrdinalIgnoreCase),
            "Wrong native inference library");
        Require(!loaded.Any(m => new[] { "nvcuda", "cudnn", "cublas", "torch", "python", "onnxruntime_providers_cuda" }
            .Any(prefix => m.ModuleName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))), "Training library in CPU process");
        var cropTiming = CropTests(model);
        SegmentTests();
        LampTests();
        ContractTests(evidence, candidate, manifest, model, pair);
        model.Dispose();
        try { model.Predict(pair); throw new InvalidOperationException("Disposed model still ran"); }
        catch (ObjectDisposedException) { assertions++; }
        Array.Clear(pair);
        Require(model.Cleared, "Clean shutdown");
        Files.WriteJson(Path.Combine(evidence, "cpu.json"), new
        {
            Runtime = CpuModel.Version, Available = CpuModel.Providers, Selected = "CPUExecutionProvider",
            Native = runtime.FileName, NativeHash = Files.Hash(runtime.FileName), TrainingLibrariesLoaded = false,
            Intra = 1, Inter = 1, Kernels = kernels, LoadMs = load, Model = expected.Model, Patterns = expected.Patterns,
            Count = cpu.Length, Tolerance = Contract.Tolerance, MaxProbabilityError = error,
            DecisionDifferences = 0, LampDifferences = 0, Rejections = cpu.Count(d => d == Evidence.Reject),
            LampFrames = expected.Stream.Length, Activations = latch.Starts, Inference = timing,
            CropAndInference = cropTiming, Process = Environment.ProcessId, Assertions = assertions, Released = model.Cleared
        });
        Console.WriteLine($"PASS CPU synthetic parity and protection, {assertions} checks");
    }

    private static int VerifyProvider(string evidence, string candidate, Manifest manifest, float[] pair)
    {
        // Separate untimed trace. Never profile an interactive session.
        using var traced = new CpuModel(File.ReadAllBytes(Path.Combine(candidate, "synthetic.onnx")),
            manifest, Path.Combine(evidence, "synthetic-cpu"));
        _ = traced.Predict(pair);
        string trace = traced.FinishProfile();
        Require(Path.GetDirectoryName(trace) == evidence, "Trace must stay in synthetic evidence");
        using var doc = JsonDocument.Parse(File.ReadAllText(trace));
        var kernels = doc.RootElement.EnumerateArray().Where(node =>
            node.GetProperty("cat").GetString() == "Node" &&
            node.GetProperty("name").GetString()!.EndsWith("_kernel_time", StringComparison.Ordinal)).ToArray();
        Require(kernels.Length > 0 && kernels.All(node =>
            node.GetProperty("args").GetProperty("provider").GetString() == "CPUExecutionProvider"),
            "Non-CPU or missing kernel assignment");
        Console.WriteLine($"PASS all {kernels.Length} traced ONNX kernels on CPU");
        return kernels.Length;
    }

    private static void ContractTests(string evidence, string candidate, Manifest manifest, CpuModel model, float[] pair)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(candidate, "synthetic.onnx"));
        foreach (Manifest wrong in new[] {
            manifest with { Format = "obsolete" }, manifest with { Preprocess = "RL" },
            manifest with { Classes = "left,right,none" }, manifest with { Policy = "other" } })
            Invalid(() => wrong.Check(bytes), "Incompatible manifest");
        bytes[bytes.Length / 2] ^= 1;
        Invalid(() => { using var broken = new CpuModel(bytes, manifest); }, "Model digest");
        foreach (string name in new[] { "wrong-version", "wrong-shape" })
        {
            string path = Path.Combine(evidence, name + ".onnx");
            var rebound = manifest with { Sha256 = Files.Hash(path) };
            Invalid(() => { using var bad = new CpuModel(File.ReadAllBytes(path), rebound); },
                name == "wrong-version" ? "ONNX contract" : "ONNX dimensions or type");
        }
        Invalid(() => model.Predict(pair.AsSpan(1)), "Invalid eye pair");
        Invalid(() => model.Predict(new float[EyeCrop.Pair]), "Invalid eye pair");
        Invalid(() => Scores.FromLogits([1, 2, 3]), "Output size");
        foreach (float invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            pair[^1] = invalid;
            Invalid(() => model.Predict(pair), "Invalid eye pair");
            Invalid(() => Scores.FromLogits([0, 1, invalid, 0]), "Nonfinite output");
            Invalid(() => new Scores(0, 0, 1, invalid).Decide(), "Invalid scores");
        }
        Require(new Scores(.01, .49, .50, 0).Decide() == Evidence.Reject, "Close scores");
        Require(new Scores(.23, .76, .01, 0).Decide() == Evidence.Reject, "Margin");
        Require(new Scores(.01, .96, .03, .96).Decide() == Evidence.Reject, "Contradictory rest");
        Require(new Scores(.95, .03, .02, .5).Decide() == Evidence.Reject, "No reliable relaxation");
        Require(model.Cleared, "Invalid input retained");
        Console.WriteLine("PASS damaged/incompatible model, wrong shape/order, nonfinite values and ambiguity");
    }
}
