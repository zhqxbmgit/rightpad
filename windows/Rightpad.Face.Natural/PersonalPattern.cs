using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rightpad.Face.Natural;

// Closed test path. Supplying this source replaces the capture process for
// the whole session. Only the isolated JointWatch host supplies it.
internal interface IJointFixture
{
    Task Produce(UhdSlots slots,CancellationToken stop);
    Task AfterWrite(long number,CancellationToken stop,CancellationToken timeout);
    void EmptyReply(long number,long held);
}

// Exercise the actual joint-eyes-view worker without any native producer,
// file input or camera fallback. One preview, at most one inference per run.
// The personal session must end on the very first valid no-face receipt.
internal sealed class PersonalPattern(bool stopAfterWrite)
{
    private readonly TaskCompletionSource written=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Written=>written.Task;
    internal bool Acknowledged { get; set; }
    internal bool Released { get; private set; }
    internal int Produced { get; private set; }
    internal int Replies { get; private set; }

    internal async Task Produce(UhdSlots slots,TailFraming preview,CancellationToken stop)
    {
        var bytes=new byte[UhdSlots.Bytes];
        try
        {
            // Use solid colour for the pending-stop case and bars for loss.
            var pixels=MemoryMarshal.Cast<byte,uint>(bytes.AsSpan());
            pixels.Fill(0xff394f68u);
            if(!stopAfterWrite)
            {
                pixels.Slice(3840*400,3840*190).Fill(0xffc28635u);
                pixels.Slice(3840*1500,3840*210).Fill(0xff93ccc4u);
            }
            slots.PublishFixture(bytes,Stopwatch.GetTimestamp());
            Produced++;
            while(preview.Confirmed==0) await Task.Delay(5,stop);
            stop.ThrowIfCancellationRequested();
            slots.PublishFixture(bytes,Stopwatch.GetTimestamp());
            Produced++;
            await Task.Delay(Timeout.Infinite,stop);
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) { }
        finally { Array.Clear(bytes); Released=true; }
    }

    internal async Task AfterWrite(long number,CancellationToken stop,CancellationToken timeout)
    {
        if(number!=1 || !written.TrySetResult()) throw new InvalidDataException("unexpected model request");
        if(!stopAfterWrite) return;
        // The model can finish in parallel. Wait for a real stop request
        // between writing the image and consuming any bytes of its reply.
        var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration=stop.Register(()=>cancelled.TrySetResult());
        await cancelled.Task.WaitAsync(timeout);
    }

    internal void CheckEmpty(long number,Reading reading,JointReading eyes,byte[] centers,
        Optics optics,long held,double ms)
    {
        if(held!=2 || number!=1 || Replies!=0 || !Written.IsCompletedSuccessfully)
            throw new InvalidDataException("unexpected personal worker request");
        RequireEmpty(number,reading,eyes,centers,optics);
        Replies++;
        Console.WriteLine(FormattableString.Invariant(
            $"EMPTY RFE1 source=generated held={held} request={number} digest=ok joints=empty optics=empty centers=empty inferenceMs={ms:F2}"));
    }
    internal static void RequireEmpty(long number,Reading reading,JointReading eyes,byte[] centers,Optics optics)
    {
        if(reading.Found || reading.Values.Length!=5 || reading.Values.Any(v=>v!=-100) ||
            eyes!=new JointReading(-1,-1,default,default) || optics.Buffer.Length!=23*sizeof(double) ||
            centers.Length!=32 || BitConverter.ToInt64(centers)!=number || BitConverter.ToInt64(centers,8)!=reading.At)
            throw new InvalidDataException("unexpected personal worker reply");
        foreach(double value in MemoryMarshal.Cast<byte,double>(optics.Buffer))
            if(value!=-1) throw new InvalidDataException("false optical value");
        foreach(int v in MemoryMarshal.Cast<byte,int>(centers.AsSpan(16)))
            if(v!=-1) throw new InvalidDataException("false eye center");
    }
}
