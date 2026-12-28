using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

// The only load path is the in-memory result of the verified training job.
// No user path, cache, external data file, optimizer or GPU execution provider.
internal sealed class PersonalModel : IDisposable
{
    internal const string Format = "rp-fit-1", Classes = "none,left,right|typical-natural", Policy = "paired-cpu-v1";
    private readonly InferenceSession session;
    private readonly RunOptions run;
    private readonly float[] pair = new float[EyeCrop.Pair], logits = new float[4];
    private readonly OrtValue[] input, output;
    private static readonly string[] InputNames = ["eyes"], OutputNames = ["logits"];
    private bool closed;
    internal bool Cleared => pair.AsSpan().IndexOfAnyExcept(0f) < 0 && logits.AsSpan().IndexOfAnyExcept(0f) < 0;
    internal static string Version => OrtEnv.Instance().GetVersionString();
    private static string[] Providers => OrtEnv.Instance().GetAvailableProviders();

    internal PersonalModel(byte[] bytes, byte[] hash, string? syntheticProfile = null)
    {
        if (bytes.Length is < 1024 or > 256_000 || !SHA256.HashData(bytes).AsSpan().SequenceEqual(hash) ||
            Host.Claimed && syntheticProfile != null)
            throw new InvalidDataException("Model envelope");
        OrtEnv.Instance().DisableTelemetryEvents();
        if (Version != "1.32.0" || !Providers.Contains("CPUExecutionProvider") ||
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
            if (!metadata.TryGetValue("Format", out var format) || format != Format ||
                !metadata.TryGetValue("Preprocess", out var prep) || prep != EyeCrop.Version ||
                !metadata.TryGetValue("Classes", out var classes) || classes != Classes ||
                !metadata.TryGetValue("Policy", out var policy) || policy != Policy)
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
