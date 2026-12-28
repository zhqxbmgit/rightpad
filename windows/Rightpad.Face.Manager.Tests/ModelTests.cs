using System.Diagnostics;
using System.Text.Json;
using Rightpad.Face.Core;
using static Rightpad.Face.Manager.SyntheticCase;

namespace Rightpad.Face.Manager.Tests;

internal static partial class Program
{
    private static readonly ExampleLimits ModelLimits = new(Ms(1000), Ms(20000), Ms(1500), Ms(1800), Ms(2200));
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static async Task<int> ModelTests()
    {
        var owner = new WorkerManager();
        Console.WriteLine($"QPC={Stopwatch.Frequency}, synthetic images only, CPU, two faces");
        SyntheticCase[] scenarios = [Image, Video, Video60, Pressure, InvalidModel, WrongPixels, WrongProof,
            WrongTime, Stall, Abort, StopBusy, Recovery];
        foreach (var scenario in scenarios)
        {
            await Test(scenario.ToString(), () => Probe(owner, scenario));
            if (scenario == Image && passed == 0) break;
        }
        Console.WriteLine($"{passed}/{total} passed");
        return passed == scenarios.Length && total == scenarios.Length ? 0 : 1;
    }

    private static async Task Probe(WorkerManager owner, SyntheticCase scenario)
    {
        string work = Directory.CreateDirectory(Path.Combine(evidence, scenario.ToString())).FullName;
        var probe = new SyntheticProbe(scenario, work);
        var watch = Stopwatch.StartNew();
        await using var run = owner.StartSynthetic(folder, probe, ModelLimits, Ms(16000));
        await Until(() => run.State.Ready || !run.State.Active, 22000);
        double ready = watch.Elapsed.TotalMilliseconds;
        double? localStop = null;
        if (scenario == StopBusy && run.State.Active)
        {
            await Until(() => run.State.Results >= 4 || !run.State.Active);
            await Task.Delay(140);
            long stop = Stopwatch.GetTimestamp();
            run.Stop();
            localStop = Stopwatch.GetElapsedTime(stop).TotalMilliseconds;
            Check(!run.State.Active && !run.Completion.IsCompleted, "stop blocked");
        }
        var exit = await run.Completion.WaitAsync(Ms(42000));
        double elapsed = watch.Elapsed.TotalMilliseconds;
        var state = run.State;
        var samples = probe.Samples;
        Console.WriteLine($"  {scenario} ready/stop={ready:F1} ms, total={elapsed:F1} ms, {exit} {state}");
        string summary = Path.Combine(work, "manager.json");
        var stats = new Dictionary<string, object>();
        var warm = samples.Skip(10).ToArray();
        if (warm.Length > 0)
        {
            void Stats(string label, Func<Sample,double> read)
            {
                var values = warm.Select(read).Order().ToArray();
                double Quantile(double q) => values[(int)Math.Ceiling(q * values.Length) - 1];
                stats[label] = new { median = (Quantile(.5) + values[values.Length/2])/2,
                    p95 = Quantile(.95), p99 = Quantile(.99), max = values[^1] };
            }
            Stats("dispatchToWorkerMs", s => s.OutboundMs);
            Stats("prepareMs", s => s.PrepareMs);
            Stats("inferenceMs", s => s.InferenceMs);
            Stats("returnMs", s => s.ReturnMs);
            Stats("captureToManagerMs", s => s.TotalMs);
            stats["deliveredHz"] = (warm.Length - 1) * 1000 /
                (warm[^1].CaptureMs + warm[^1].TotalMs - warm[0].CaptureMs - warm[0].TotalMs);
            stats["maxDeliveryGapMs"] = warm.Zip(warm.Skip(1)).Max(p =>
                p.Second.CaptureMs + p.Second.TotalMs - p.First.CaptureMs - p.First.TotalMs);
        }
        File.WriteAllText(summary, JsonSerializer.Serialize(new { scenario = scenario.ToString(),
            exit, state, elapsedMs = elapsed, readyOrEndMs = ready, stopCallMs = localStop, samples = samples.Count,
            warmCount = warm.Length, stats, first = samples.FirstOrDefault() }, Json));
        Check(!state.Active && !state.Ready && samples.Count == state.Results, "progress mismatch");
        Check(samples.Zip(samples.Skip(1)).All(p => p.Second.Number > p.First.Number &&
            p.Second.CaptureMs > p.First.CaptureMs), "observation order");
        Check(samples.All(p => p.OutboundMs >= 0 && p.PrepareMs >= 0 && p.InferenceMs > 0 &&
            p.ReturnMs >= 0 && p.TotalMs + .001 >= p.OutboundMs + p.PrepareMs + p.InferenceMs + p.ReturnMs),
            "inconsistent clocks");
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(work, "worker.json")));
        var record = doc.RootElement;
        int calls = record.GetProperty("calls").GetInt32();
        Check(record.GetProperty("pid").GetUInt32() == exit.Pid && calls == record.GetProperty("empty").GetInt32() &&
            calls == record.GetProperty("pixelChecks").GetInt32() && record.GetProperty("maxSlots").GetInt32() <= 2,
            "unexpected worker, image lifetime or result");
        switch (scenario)
        {
            case InvalidModel:
                Check(exit.Fault == ExampleFault.InvalidModel && state.Results == 0 && calls == 0 &&
                    record.GetProperty("error").GetString()!.Contains("model integrity"), "bad model accepted");
                return;
            case WrongPixels:
                Check(exit.Fault == ExampleFault.IncompatibleProtocol && state.Results == 3 && calls == 3 &&
                    record.GetProperty("error").GetString()!.Contains("pixel checksum"), "changed input accepted");
                return;
            case WrongProof:
            case WrongTime:
                Check(exit.Fault == ExampleFault.IncompatibleProtocol && state.Results == (scenario == WrongProof ? 3 : 4) && calls == 4 &&
                    exit.Detail == "Frame time or pixel checksum mismatch", "bad proof accepted");
                return;
            case Stall:
                Check(exit.Fault == ExampleFault.InferenceTimeout && exit.Forced && state.Results == 4 &&
                    state.Captures > 20 && state.Heartbeats > 15, "stall masked by heartbeats");
                return;
            case Abort:
                Check(exit.Fault is ExampleFault.ChannelLost or ExampleFault.WorkerExited &&
                    exit.Code == 73 && state.Results == 4, "unexpected exit lost");
                return;
            case StopBusy:
                Check(record.GetProperty("stopBusy").GetBoolean() && calls == 5 && state.Results == 4,
                    "in-flight result escaped stop");
                break;
            case Pressure:
                Check(state.Replaced > 0 && state.Heartbeats > 10 && samples.Any(s => s.PrepareMs >= 75),
                    "no overlapping frames");
                goto default;
            default:
                Check(state.Results == probe.Limit && calls == state.Results, "incomplete sample count");
                break;
        }
        Check(exit is { Fault: ExampleFault.None, Code: 0, Forced: false, Closing: true, Acknowledged: true,
            Detail: null } && record.GetProperty("closeMs").GetDouble() >= 0, "unclean model shutdown");
        Check(record.GetProperty("mode").GetString() == (scenario == Image ? "IMAGE" : "VIDEO") &&
            record.GetProperty("targetFps").GetInt32() == (scenario == Video60 ? 60 : 30) &&
            record.GetProperty("numFaces").GetInt32() == 2 && record.GetProperty("blendshapes").GetBoolean() &&
            (record.GetProperty("lastVideoMs").GetInt64() >= 0) == (scenario != Image), "mode");
    }
}
