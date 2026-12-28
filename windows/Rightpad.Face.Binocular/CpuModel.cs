using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.ML.OnnxRuntime;

namespace Rightpad.Face.Binocular;

internal sealed record Manifest(string Format, string Preprocess, string Classes, string Policy, string Sha256)
{
    internal void Check(byte[] model)
    {
        if (Format != Contract.Format || Preprocess != EyeCrop.Version ||
            Classes != Contract.Classes || Policy != Contract.Policy)
            throw new InvalidDataException("Incompatible manifest");
        if (model.Length is < 32 or > 2_000_000 || Convert.ToHexString(SHA256.HashData(model)) != Sha256)
            throw new InvalidDataException("Model digest");
    }
}

// One instance per serial worker. Fixed buffers and a single explicit CPU execution
// provider. Neither a Python process nor a GPU provider is part of this path.
internal sealed class CpuModel : IDisposable
{
    private readonly InferenceSession session;
    private readonly RunOptions run;
    private readonly float[] pair = new float[EyeCrop.Pair], logits = new float[4];
    private readonly OrtValue[] input, output;
    private static readonly string[] InputNames = ["eyes"], OutputNames = ["logits"];
    private bool closed;
    internal bool Cleared => pair.AsSpan().IndexOfAnyExcept(0f) < 0 && logits.AsSpan().IndexOfAnyExcept(0f) < 0;
    internal static string Version => OrtEnv.Instance().GetVersionString();
    internal static string[] Providers => OrtEnv.Instance().GetAvailableProviders();

    internal static Manifest ReadManifest(string directory)
    {
        string file = Path.Combine(directory, "model.json");
        if (new FileInfo(file).Length > 2048) throw new InvalidDataException("Manifest size");
        return JsonSerializer.Deserialize<Manifest>(File.ReadAllText(file)) ??
               throw new InvalidDataException("Manifest");
    }

    internal static CpuModel Open(string directory)
    {
        string file = Path.Combine(directory, "synthetic.onnx");
        if (new FileInfo(file).Length > 2_000_000) throw new InvalidDataException("Model size");
        return new(File.ReadAllBytes(file), ReadManifest(directory));
    }

    internal CpuModel(byte[] bytes, Manifest manifest, string? syntheticProfile = null)
    {
        manifest.Check(bytes);
        OrtEnv.Instance().DisableTelemetryEvents();
        if (!Providers.Contains("CPUExecutionProvider") ||
            Providers.Any(p => p is not ("CPUExecutionProvider" or "AzureExecutionProvider")))
            throw new InvalidOperationException("Unexpected runtime package");
        using var config = new SessionOptions
        {
            IntraOpNumThreads = 1, InterOpNumThreads = 1, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        config.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        config.AddSessionConfigEntry("session.inter_op.allow_spinning", "0");
        config.AppendExecutionProvider_CPU(1);
        if (syntheticProfile is not null)
        {
            config.ProfileOutputPathPrefix = syntheticProfile;
            config.EnableProfiling = true;
        }
        session = new(bytes, config);
        try
        {
            var metadata = session.ModelMetadata.CustomMetadataMap;
            if (!metadata.TryGetValue("Format", out var format) || format != manifest.Format ||
                !metadata.TryGetValue("Preprocess", out var prep) || prep != manifest.Preprocess ||
                !metadata.TryGetValue("Classes", out var classes) || classes != manifest.Classes ||
                !metadata.TryGetValue("Policy", out var policy) || policy != manifest.Policy)
                throw new InvalidDataException("ONNX contract");
            if (session.InputMetadata.Count != 1 || session.OutputMetadata.Count != 1 ||
                !session.InputMetadata.TryGetValue("eyes", out var x) ||
                !session.OutputMetadata.TryGetValue("logits", out var y) ||
                !x.IsTensor || !y.IsTensor || x.ElementType != typeof(float) || y.ElementType != typeof(float) ||
                !x.Dimensions.SequenceEqual([1, 2, EyeCrop.Height, EyeCrop.Width]) ||
                !y.Dimensions.SequenceEqual([1, 4]))
                throw new InvalidDataException("ONNX dimensions or type");

            run = new();
            input = [OrtValue.CreateTensorValueFromMemory(pair, [1, 2, EyeCrop.Height, EyeCrop.Width])];
            output = [OrtValue.CreateTensorValueFromMemory(logits, [1, 4])];
        }
        catch
        {
            input?[0].Dispose();
            output?[0].Dispose();
            run?.Dispose();
            session.Dispose();
            throw;
        }
    }

    internal string FinishProfile() => session.EndProfiling();

    internal Scores Predict(ReadOnlySpan<float> image)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (!Contract.ValidImage(image)) throw new InvalidDataException("Invalid eye pair");
        try
        {
            image.CopyTo(pair);
            session.Run(run, InputNames, input, OutputNames, output);
            return Scores.FromLogits(logits);
        }
        finally
        {
            Array.Clear(pair);
            Array.Clear(logits);
        }
    }

    public void Dispose()
    {
        if (closed) return;
        closed = true;
        output[0].Dispose();
        input[0].Dispose();
        run.Dispose();
        session.Dispose();
    }
}
