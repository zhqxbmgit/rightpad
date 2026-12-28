using Microsoft.ML.OnnxRuntime;
using Rightpad.Face.Binocular;
using System.Security.Cryptography;

namespace Rightpad.Face.Tcn;

// Fixed shape CPU-only graphs. No session profiling, engine cache or file lookup.
internal sealed class Graph : IDisposable
{
    private readonly InferenceSession session;
    private readonly RunOptions options;
    private readonly OrtValue[] inputs,outputs;
    private readonly string[] inputNames,outputNames;
    internal readonly float[] Input,Output;
    private bool closed;

    internal Graph(byte[] bytes, string digest, bool vision)
    {
        if (bytes.Length is <1024 or >512000 || Convert.ToHexString(SHA256.HashData(bytes))!=digest)
            throw new InvalidDataException("Graph envelope");
        var env=OrtEnv.Instance();
        env.DisableTelemetryEvents();
        var providers=env.GetAvailableProviders();
        if(env.GetVersionString()!="1.32.0" || !providers.Contains("CPUExecutionProvider") ||
            providers.Any(s=>s is not ("CPUExecutionProvider" or "AzureExecutionProvider")))
            throw new InvalidOperationException("Unexpected CPU runtime");
        using var settings=new SessionOptions
        {
            IntraOpNumThreads=1,InterOpNumThreads=1,ExecutionMode=ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel=GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        settings.AddSessionConfigEntry("session.intra_op.allow_spinning","0");
        settings.AddSessionConfigEntry("session.inter_op.allow_spinning","0");
        settings.AppendExecutionProvider_CPU(1);
        session=new(bytes,settings);
        try
        {
            var meta=session.ModelMetadata.CustomMetadataMap;
#if TCN_TRIAL
            const string family="rp-tcn-memory-1";
#else
            const string family="rp-tcn-fixture-1";
#endif
            if(meta.Count!=5 || meta["Format"]!=family || meta["Preprocess"]!=EyeCrop.Version ||
               meta["States"]!="rest,left,right,block,release-left,release-right,moving" ||
               meta["Policy"]!="causal15-1-2-4-dt-valid-v1" || meta["Role"]!=(vision?"image":"time"))
                throw new InvalidDataException("Wrong graph role, model family or signal contract");
            inputNames=[vision?"eyes":"history"];
            outputNames=[vision?"feature":"phase"];
            int[] x=vision?[1,2,64,128]:[1,26,15],y=vision?[1,28]:[1,7,1];
            static bool Match(IReadOnlyDictionary<string,NodeMetadata> ports,string name,int[] dims)=>
                ports.Count==1 && ports.TryGetValue(name,out var port) && port.IsTensor &&
                port.ElementType==typeof(float) && port.Dimensions.SequenceEqual(dims);
            if(!Match(session.InputMetadata,inputNames[0],x)||!Match(session.OutputMetadata,outputNames[0],y))
                throw new InvalidDataException("Graph shape");
            Input=new float[vision?EyeCrop.Pair:26*15];
            Output=new float[vision?28:7];
            options=new();
            inputs=[OrtValue.CreateTensorValueFromMemory(Input,Array.ConvertAll(x,k=>(long)k))];
            outputs=[OrtValue.CreateTensorValueFromMemory(Output,Array.ConvertAll(y,k=>(long)k))];
        }
        catch
        {
            outputs?[0].Dispose();
            inputs?[0].Dispose();
            options?.Dispose();
            session.Dispose();
            throw;
        }
    }

    internal void Predict()
    {
        ObjectDisposedException.ThrowIf(closed,this);
        session.Run(options,inputNames,inputs,outputNames,outputs);
        foreach(float x in Output)
            if(!float.IsFinite(x)) throw new InvalidDataException("Non-finite prediction");
    }
    public void Dispose()
    {
        if(closed)return;
        closed=true;
        Array.Clear(Input);
        Array.Clear(Output);
        outputs[0].Dispose();
        inputs[0].Dispose();
        options.Dispose();
        session.Dispose();
    }
}

// Only the fixed generated fixture uses the single-frame head. An independently
// supplied baseline receives the same pair, never the future or a prompt.
internal delegate Scores ReferencePredict(ReadOnlySpan<float> pair);
internal interface IRecognizer
{
    Prediction Predict(ReadOnlySpan<float> pair,long at);
    void Reset();
    bool Empty {get;}
}
internal readonly record struct Prediction(Scores Baseline,Phase Phase);

internal sealed class Neural(Graph image, Graph time, ReferencePredict? reference=null) : IRecognizer
{
    private long previous;
    private const int Window=15;
    private static bool Blank(float[] data)=>data.AsSpan().IndexOfAnyExcept(0f)<0;
    public bool Empty=>previous==0 && Blank(image.Input) && Blank(image.Output) && Blank(time.Input) && Blank(time.Output);
    internal float LargestError {get;private set;}
    public void Reset()
    {
        previous=0;
        Array.Clear(time.Input);
        ClearOutputs();
    }
    private void ClearOutputs()
    {
        Array.Clear(image.Input);
        Array.Clear(image.Output);
        Array.Clear(time.Output);
    }
    public Prediction Predict(ReadOnlySpan<float> pair,long at)=>Forward(pair,at,default);
    internal Prediction Forward(ReadOnlySpan<float> pair,long at,ReadOnlySpan<float> expected)
    {
        try
        {
            if(!Contract.ValidImage(pair) || at<=previous) throw new InvalidDataException("Image or timestamp");
            if(previous!=0 && at-previous>=Ticket.Deadline) Reset();
            pair.CopyTo(image.Input);
            image.Predict();
            for(int i=0;i<26;i++)
            {
                var row=time.Input.AsSpan(i*Window,Window);
                row[1..].CopyTo(row);
                row[^1]=i<24?image.Output[i]:i==24?(previous==0?0:(at-previous)/50000f):1f;
            }
            previous=at;
            time.Predict();
            var phase=Classifier.Read(time.Output);
            var baseline=reference==null?Scores.FromLogits(image.Output.AsSpan(24)):reference(pair);
            // Comparison is strictly after both predictions. Expectations cannot
            // reach the input tensors, history, or decision logic.
            if(!expected.IsEmpty)
            {
                if(expected.Length!=35) throw new InvalidDataException("Reference width");
                for(int i=0;i<35;i++)
                {
                    float diff=Math.Abs((i<28?image.Output[i]:time.Output[i-28])-expected[i]);
                    if(!float.IsFinite(diff)||diff>.0003f) throw new InvalidDataException($"CPU graph mismatch {i} {diff}");
                    LargestError=Math.Max(LargestError,diff);
                }
            }
            return new(baseline,phase);
        }
        catch { Reset();throw; }
        finally { ClearOutputs(); }
    }
}
