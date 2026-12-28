using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Rightpad.Face.Binocular;
using Rightpad.Face.Manager;

using Rightpad.Face.PersonalFit;
using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

// SEL3 transfer from TcnTrial r4. Keep the original memory-only project and
// its receipts immutable. This adapter transfers ownership only after parity.
internal static class Teach
{
    internal const string Python=@"C:\Users\zhq\AppData\Local\Programs\Python\Python314\python.exe";
    private static void Check(bool ok)
    {
        if(!ok)throw new InvalidDataException("TCN transfer");
    }
    private sealed class Package : IDisposable
    {
        internal int Reason,Mask,Weak;
        internal readonly int[] Accepted=new int[8];
        internal byte[] Image=[],Time=[],Refs=[];
        public void Dispose()
        {
            Array.Clear(Image);
            Array.Clear(Time);
            Array.Clear(Refs);
        }
    }

    private static async Task Transfer(NamedPipeServerStream pipe,Examples set,Package pack,CancellationToken stop)
    {
        var header=new byte[48];
        var data=new byte[EyeCrop.Pair*4];
        var hash=new byte[32];
        int Get(int i)=>BitConverter.ToInt32(header,i);
        void Put(int i,int v)=>BitConverter.TryWriteBytes(header.AsSpan(i),v);
        async Task Read(byte[] bytes)
        {
            await pipe.ReadExactlyAsync(hash,stop);
            await pipe.ReadExactlyAsync(bytes,stop);
            Check(SHA256.HashData(bytes).AsSpan().SequenceEqual(hash));
        }
        try
        {
            "TSEQ"u8.CopyTo(header);
            Put(4,set.FitCount);
            await pipe.WriteAsync(header.AsMemory(0,8),stop);
            for(int k=0;k<16;k++)
            {
                var rows=set.Groups[k];
                if(rows.Count==0)continue;
                Check(!Recorder.Plan[k].Check && rows.Count is >=72 and <=256);
                Put(0,k);Put(4,rows.Count);
                await pipe.WriteAsync(header.AsMemory(0,8),stop);
                foreach(var row in rows)
                {
                    Put(0,checked((int)row.Time));
                    await pipe.WriteAsync(header.AsMemory(0,4),stop);
                    Buffer.BlockCopy(row.Pair,0,data,0,data.Length);
                    await pipe.WriteAsync(data,stop);
                }
            }
            "TEND"u8.CopyTo(header);
            await pipe.WriteAsync(header.AsMemory(0,4),stop);
            await pipe.ReadExactlyAsync(header,stop);
            Check(header.AsSpan(0,4).SequenceEqual("SEL3"u8));
            pack.Reason=Get(4);
            Check(pack.Reason is >=0 and <=5);
            for(int i=0;i<8;i++) {pack.Accepted[i]=Get(12+4*i);Check(pack.Accepted[i] is >=0 and <=2);}
            pack.Mask=Get(8);
            Check(pack.Mask is >=0 and <=65535);
            int total=0;
            var tally=new int[8];
            for(int k=0;k<16;k++)if((pack.Mask&(1<<k))!=0)
            {
                Check(set.Groups[k].Count>0);
                total+=set.Groups[k].Count;
                tally[(int)Recorder.Plan[k].Cue]++;
            }
            Check(tally.SequenceEqual(pack.Accepted));
            pack.Weak=Get(44);
            Check(pack.Weak==0 || pack.Weak==tally[(int)Cue.Blink]);
            if(pack.Reason==0)
            {
                Check(tally.Sum()>=8 && tally.Take(4).All(n=>n>0) && tally[4]+tally[5]>0 && tally[6]+tally[7]>0);
                for(int i=0;i<2;i++)
                {
                    await pipe.ReadExactlyAsync(header.AsMemory(0,8),stop);
                    int n=Get(4);
                    Check(header.AsSpan(0,4).SequenceEqual("GRPH"u8) && n is >=1024 and <=512000);
                    byte[] bytes=new byte[n];
                    if(i==0)pack.Image=bytes;else pack.Time=bytes;
                    await Read(bytes);
                }
                await pipe.ReadExactlyAsync(header.AsMemory(0,12),stop);
                Check(header.AsSpan(0,4).SequenceEqual("REFS"u8) && pack.Mask==Get(4) && Get(8)==total*35*4);
                pack.Refs=new byte[Get(8)];
                await Read(pack.Refs);
            }
            await pipe.ReadExactlyAsync(header.AsMemory(0,4),stop);
            Check(header.AsSpan(0,4).SequenceEqual("DONE"u8));
        }
        finally{Array.Clear(data);Array.Clear(hash);Array.Clear(header);}
    }

    private static async Task Train(Examples set, Package result, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        Check(Host.Mode is Use.Train or Use.Memory);
        string name = "rptcn-" + Guid.NewGuid().ToString("N");
        string work = Path.Combine(Host.Scratch,Host.Claimed ? "teach" : "generated-teach");
        Directory.CreateDirectory(work);
        Check(!new DirectoryInfo(work).Attributes.HasFlag(FileAttributes.ReparsePoint));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
        deadline.CancelAfter(120_000);
        using var pipe = LocalWorker.Server(name);
        using var child = new OwnedChild(Python, work, "-I","-B","-S","-u",Path.Combine(AppContext.BaseDirectory,"teach.py"),
            name,Environment.ProcessId.ToString(),Host.Claimed ? "once" : "pattern");
        Console.WriteLine($"TRAINER pid={child.Pid}");
        bool ack = false;
        try
        {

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
            Check(hello.AsSpan(0,4).SequenceEqual("TCH1"u8) &&
                BitConverter.ToInt32(hello,4) == (Host.Claimed ? 2 : 1) &&
                BitConverter.ToInt64(hello,8) == child.Pid);
            await Transfer(pipe,set,result,token);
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

            if (ack) Check(!forced && child.ExitCode == 0);
        }
    }


    // Transfer the example set to the training call even if the task is cancelled.
    internal static async Task<Trial?> Run(Examples set,Review review,CancellationToken stop)
    {
        using (set) return await Fit(set,review,stop);
    }

    private static async Task<Trial?> Fit(Examples set,Review review,CancellationToken stop)
    {
        using var package=new Package();
        review.Complete=set.FitCount;
        review.CheckClips=set.CheckCount;
        await Train(set,package,stop);
        stop.ThrowIfCancellationRequested();
        review.Reason=package.Reason;
        review.Weak=package.Weak;
        package.Accepted.CopyTo(review.Accepted,0);
        if(package.Reason!=0)return null;

        // Only construct CPU sessions after the CUDA worker acknowledged and exited.
        Network model = new(package.Image,package.Time);
        try
        {
            var cpu = model.Cpu;
            int p=0;
            try
            {
                for(int k=0;k<16;k++)if((package.Mask&(1<<k))!=0)
                {
                    foreach(var row in set.Groups[k])
                    {
                        stop.ThrowIfCancellationRequested();
                        cpu.Forward(row.Pair,row.Time,MemoryMarshal.Cast<byte,float>(package.Refs.AsSpan(p,140)));
                        p+=140;
                    }
                    cpu.Reset();
                }
                Check(p==package.Refs.Length && cpu.Empty);
                if(!Host.Claimed)Console.WriteLine($"PASS frozen GPU and CPU {p/140} training frames max={cpu.LargestError:G5}");
            }
            finally{cpu.Reset();}
            review.Evaluate(set,cpu,stop);
            stop.ThrowIfCancellationRequested();
            // The independent prompt check is informative, not a save choice.
            var keep = Host.Mode == Use.Train ? Frozen.FromCheckedPair(package.Image,package.Time) : null;
            try { return new Trial(model,keep,review); }
            catch { keep?.Dispose(); throw; }
        }
        catch { model.Dispose(); throw; }
    }
}
