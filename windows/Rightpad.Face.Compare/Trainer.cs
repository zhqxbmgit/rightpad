using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Rightpad.Face.Binocular;
using Rightpad.Face.Manager;

namespace Rightpad.Face.PersonalFit;

internal enum Screen { Ready, Mixed, Weak }

internal enum CrossCheck { Unavailable, Same, Different }
internal sealed record FitProduct(PersonalModel Model, Screen Check, CrossCheck Control) : IDisposable
{
    private VerifiedGraph? graph;
    internal FitProduct Retain(VerifiedGraph verified) { graph = verified; return this; }
    internal VerifiedGraph? Take() => Interlocked.Exchange(ref graph,null);
    public void Dispose()
    {
        Take()?.Dispose();
        Model.Dispose();
    }
}

// Created after every CPU/PyTorch comparison has passed. Never contains
// training inputs, reference scores, a numeric classifier or optimizer state.
internal sealed class VerifiedGraph(byte[] onnx, byte[] digest) : IDisposable
{
    internal byte[] Bytes { get; } = onnx;
    internal byte[] Hash { get; } = digest;
    public void Dispose() { Array.Clear(Bytes); Array.Clear(Hash); }
}

// Available only to built-in synthetic tests. No persistent per-user report.
internal sealed class FitProbe
{
    internal int Peak, Reduced, Cnn, Numeric, Tested, Missing, Bytes;
    internal bool NoControl;
    internal int MissingSegment = -1;
    internal bool Profile, MissingNumbers;
    internal string? ProfileFile;
    internal double MaxError;
    internal float[]? Weights;
    internal int CancelAt { get; init; }
    internal CancellationTokenSource? Interrupt { get; init; }
    internal bool Reaped;
}

internal static class Trainer
{
    internal const string Python = @"C:\Users\zhq\AppData\Local\Programs\Python\Python314\python.exe";
    private static void Check(bool condition)
    {
        if (!condition) throw new InvalidDataException("Training protocol");
    }

    private sealed class Export : IDisposable
    {
        internal byte[] Bytes = [], Hash = new byte[32], References = [];
        internal bool Numeric;
        public void Dispose()
        {
            Array.Clear(Bytes);
            Array.Clear(Hash);
            Array.Clear(References);
        }
    }

    private static async Task Transfer(NamedPipeServerStream pipe, TrainingSet set, Export package,
        FitProbe? test, CancellationToken stop)
    {
        var header = new byte[28];
        var data = new byte[EyeCrop.Pair * sizeof(float)];
        var sum = new byte[32];
        try
        {
            "PAIR"u8.CopyTo(header);
            BitConverter.TryWriteBytes(header.AsSpan(4), set.Fit.Count);
            BitConverter.TryWriteBytes(header.AsSpan(8),(int)set.Method);
            await pipe.WriteAsync(header.AsMemory(0,12),stop);
            foreach (var sample in set.Fit)
            {
                BitConverter.TryWriteBytes(header.AsSpan(0),sample.Segment);
                BitConverter.TryWriteBytes(header.AsSpan(4),(int)sample.Side);
                bool missing = test?.MissingNumbers == true || test?.MissingSegment == sample.Segment;
                BitConverter.TryWriteBytes(header.AsSpan(8),missing ? 0 : 1);
                await pipe.WriteAsync(header.AsMemory(0,12),stop);
                Buffer.BlockCopy(sample.Pixels,0,data,0,data.Length);
                await pipe.WriteAsync(data,stop);
                if (test?.CancelAt == 2) test.Interrupt!.Cancel();
            }

            await pipe.ReadExactlyAsync(header,stop);
            int size = BitConverter.ToInt32(header,4);
            int baseline = BitConverter.ToInt32(header,16);
            int peak = BitConverter.ToInt32(header,20), lowered = BitConverter.ToInt32(header,24);
            Check(header.AsSpan(0,4).SequenceEqual("ONNX"u8) && size is >= 1024 and <= 256_000 &&
                BitConverter.ToInt32(header,8) == 150 && BitConverter.ToInt32(header,12) == 12 &&
                baseline is 0 or 1 && (Host.Claimed ? peak == 0 && lowered == 0 :
                    peak > 0 && lowered >= 0 && lowered <= set.Fit.Count));
            if (test != null) { test.Peak = peak; test.Reduced = lowered; test.Bytes = size; }
            package.Numeric = baseline == 1;
            package.Bytes = new byte[size];
            await pipe.ReadExactlyAsync(package.Hash,stop);
            await pipe.ReadExactlyAsync(package.Bytes,stop);
            Check(SHA256.HashData(package.Bytes).AsSpan().SequenceEqual(package.Hash));

            // No held-out data has left this process until the graph is frozen.
            "TEST"u8.CopyTo(header);
            BitConverter.TryWriteBytes(header.AsSpan(4), set.Check.Count);
            await pipe.WriteAsync(header.AsMemory(0,8),stop);
            foreach (var sample in set.Check)
            {
                Buffer.BlockCopy(sample.Pixels,0,data,0,data.Length);
                await pipe.WriteAsync(data,stop);
            }
            package.References = new byte[(set.Fit.Count+set.Check.Count)*32];
            await pipe.ReadExactlyAsync(sum,stop);
            await pipe.ReadExactlyAsync(package.References,stop);
            Check(SHA256.HashData(package.References).AsSpan().SequenceEqual(sum));
            await pipe.ReadExactlyAsync(header.AsMemory(0,4),stop);
            Check(header.AsSpan(0,4).SequenceEqual("DONE"u8));
        }
        finally { Array.Clear(header); Array.Clear(data); Array.Clear(sum); }
    }

    private static async Task Train(TrainingSet set, Export result, CancellationToken stop, FitProbe? test)
    {
        stop.ThrowIfCancellationRequested();
        string name = "rpfit-" + Guid.NewGuid().ToString("N");
        string work = Path.Combine(Host.TaskPath,"scratch",Host.Claimed ? "fit" : "generated-fit");
        Directory.CreateDirectory(work);
        Check(!new DirectoryInfo(work).Attributes.HasFlag(FileAttributes.ReparsePoint));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
        deadline.CancelAfter(90_000);
        using var pipe = LocalWorker.Server(name);
        using var child = new OwnedChild(Python, work, "-I","-B","-S","-u",Path.Combine(Host.Here,"fit.py"),
            name,Environment.ProcessId.ToString(),Host.Claimed ? "once" : "pattern");
        Console.WriteLine($"TRAINER pid={child.Pid}");
        bool ack = false;
        try
        {
            if (test?.CancelAt == 1) test.Interrupt!.Cancel();
            var token = deadline.Token;
            var connect = pipe.WaitForConnectionAsync(token);
            while (!connect.IsCompleted)
            {
                if (child.Exited)
                {
                    deadline.Cancel();
                    try { await connect; } catch (OperationCanceledException) { }
                    throw new IOException("Trainer startup");
                }
                await Task.WhenAny(connect,Task.Delay(25,token));
                token.ThrowIfCancellationRequested();
            }
            await connect;
            Check(LocalWorker.Matches(pipe,child));
            byte[] hello = new byte[16];
            await pipe.ReadExactlyAsync(hello,token);
            Check(hello.AsSpan(0,4).SequenceEqual("PFH1"u8) &&
                BitConverter.ToInt32(hello,4) == (Host.Claimed ? 2 : 1) &&
                BitConverter.ToInt64(hello,8) == child.Pid);
            await Transfer(pipe,set,result,test,token);
            ack = true;
        }
        finally
        {
            pipe.Dispose();
            var timer = Stopwatch.StartNew();
            while (ack && !child.Exited && timer.ElapsedMilliseconds < 6000) await Task.Delay(20);
            bool forced = !child.Exited;
            child.CloseJob();
            while (!child.Exited && timer.ElapsedMilliseconds < 10_000) await Task.Delay(20);
            Check(child.Exited);
            Console.WriteLine($"TRAINER_EXIT pid={child.Pid} ack={ack} forced={forced} code={child.ExitCode}");
            if (test != null) test.Reaped = true;
            if (ack) Check(!forced && child.ExitCode == 0);
        }
    }

    internal static double Compare(Scores a, Scores b)
    {
        double max = Math.Max(Math.Max(Math.Abs(a.None-b.None),Math.Abs(a.Relax-b.Relax)),
            Math.Max(Math.Abs(a.Left-b.Left),Math.Abs(a.Right-b.Right)));
        Check(max <= Contract.Tolerance && Decisions.Top(a) == Decisions.Top(b) &&
              Decisions.Decide(a) == Decisions.Decide(b));
        return max;
    }

    private static (Screen Grade, CrossCheck Control) Evaluate(PersonalModel cpu, TrainingSet set, Export package,
        FitProbe? test, CancellationToken stop)
    {
        int actions = set.Check.Count(x => x.Side != Intent.None);
        int n = 0, sides = 0, normal = 0, falseSide = 0;
        int paired = 0, agree = 0, naturalCount = 0;
        if (test != null)
        {
            test.Weights = new float[set.Fit.Count];
            test.NoControl = !package.Numeric;
        }
        foreach (var sample in set.Fit.Concat(set.Check))
        {
            stop.ThrowIfCancellationRequested();
            int index = n++;
            var values = MemoryMarshal.Cast<byte,float>(package.References.AsSpan(index*32,32));
            foreach (var value in values) Check(float.IsFinite(value));
            bool held = index >= set.Fit.Count;
            Check(Host.Claimed || held ? values[7] == 0 : values[7] is >= .039f and <= 1);
            if (!held && test != null) test.Weights![index] = values[7];
            var before = Scores.FromLogits(values[..4]);
            var after = cpu.Predict(sample.Pixels);
            double error = Compare(before,after);
            if (test != null) test.MaxError = Math.Max(test.MaxError,error);
            if (!held) continue;
            Intent expected = sample.Side;
            var decision = Decisions.Decide(after);
            var side = decision == Evidence.Left ? Intent.Left :
                decision == Evidence.Right ? Intent.Right : Intent.None;
            if (side != Intent.None && side != expected) falseSide++;
            if (expected != Intent.None && side == expected) sides++;
            if (expected == Intent.None)
            {
                if (decision == Evidence.Rest) normal++;
                naturalCount++;
            }

            // Numeric control is evaluated on exactly the same withheld
            // events. It does not vote on, replace, or veto the CNN.
            bool available = package.Numeric && sample.Segment != test?.MissingSegment;
            var numeric = Decisions.Top(new(values[4],values[5],values[6],0));
            if (available)
            {
                paired++;
                if (Decisions.Top(after) == numeric) agree++;
            }
            if (test != null)
            {
                test.Tested++;
                if (Decisions.Top(after) == expected) test.Cnn++;
                if (!available) test.Missing++;
                else if (numeric == expected) test.Numeric++;
            }
        }
        Check(cpu.Cleared && n*32 == package.References.Length);
        var cross = paired != set.Check.Count ? CrossCheck.Unavailable :
            agree == paired ? CrossCheck.Same : CrossCheck.Different;
        var grade = sides == 0 || normal < 2 || normal*2 < naturalCount ? Screen.Weak :
            falseSide == 0 && sides == actions ? Screen.Ready : Screen.Mixed;
        return (grade,cross);
    }

    internal static async Task<FitProduct> Fit(TrainingSet set, CancellationToken stop, FitProbe? test = null, bool retain = false)
    {
        using (set)
        using (var package = new Export())
        {
            Check(set.Ready && (!Host.Claimed || test == null && Host.Mode == Use.Train && (!retain || Host.AllowSave)));
            await Train(set,package,stop,test);
            stop.ThrowIfCancellationRequested();
            // Train returns only after the owned Python process has exited.
            string? profile = test?.Profile == true ? Path.Combine(Host.Evidence,"cpu") : null;
            if (profile != null) LearningChecks.RejectIncompatible(package.Bytes,package.Hash);
            var model = new PersonalModel(package.Bytes,package.Hash,profile);
            try
            {
                var check = Evaluate(model,set,package,test,stop);
                if (profile != null) test!.ProfileFile = model.FinishProfile();
                stop.ThrowIfCancellationRequested();
                var product = new FitProduct(model,check.Grade,check.Control);
                return retain ? product.Retain(new(package.Bytes.ToArray(),package.Hash.ToArray())) : product;
            }
            catch { model.Dispose(); throw; }
        }
    }
}
