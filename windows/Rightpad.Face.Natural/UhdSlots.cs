using System.Buffers;
using System.ComponentModel;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.Camera;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Natural;

internal delegate void FrameTelemetry(int slot,long number,long at,long source,
    byte[] packet,byte[]? poll,ReadOnlySpan<byte> pixels);

// Single producer (camera pump) and single consumer (Observe). Only metadata
// crosses the control pipe. No public name, backing file or inherited handle.
internal sealed class UhdSlots : IUhdTransport, IDisposable
{
    internal const int Bytes=3840*2160*4;
    private const int Stride=64+Bytes,Capacity=3*Stride;
    private readonly object gate=new();
    private readonly MemoryMappedFile section;
    private readonly Storage storage;
    private int writing=-1,latest=-1,reading=-1;
    private long sequence,stamp,consumed;
    private bool attached,closed;
    private readonly FrameTelemetry? telemetry;
    private long boundAt;
    public bool Joint=>telemetry!=null;
    public JointTrace? Trace { get; }
    public void Metadata(int slot,long number,long at,long source,byte[] packet,byte[]? poll)
    {
        if(telemetry==null || boundAt!=0) throw new InvalidDataException("unexpected frame packet");
        ReadOnlySpan<byte> raw;
        try { raw=Complete(slot,number,at); }
        catch(Exception ex) { Trace?.Fail(JointStage.Slot,ex);throw; }
        Trace?.Mark(JointStage.Slot);
        try { telemetry(slot,number,at,source,packet,poll,raw); }
        catch(Exception ex) { Trace?.Fail(JointStage.Source,ex);throw; }
        boundAt=at;
    }
    internal int HeldSlot(long number,long at,ReadOnlySpan<byte> raw)
    {
        lock(gate)
        {
            if(!Joint || HeldNumber(at,raw)!=number) throw new InvalidDataException("metadata lease");
            return reading;
        }
    }
    internal long Published { get { lock(gate) return sequence; } }
#if TCN_ENDURANCE
    // Single publisher, single consumer. No queued frames: the consumer
    // still takes only the latest ticket after the notification.
    private readonly SemaphoreSlim available=new(0,1);
    private long latestPublished;
    internal long HeldPublished {get;private set;}
    internal Task<bool> WaitNext()=>available.WaitAsync(30);
#endif
    // Published can advance while inference runs. Only the held ticket
    // identifies the native raster associated with this model reply.
    internal long HeldNumber(long at,ReadOnlySpan<byte> raw)
    {
        lock(gate)
        {
            if (closed || reading<0) throw new InvalidOperationException("UHD not held");
            if (raw!=Pixels(reading).Span) throw new InvalidDataException("UHD raster mismatch");
            Verify(reading,consumed,at);
            return consumed;
        }
    }

    internal void PublishFixture(byte[] raster,long at,Action<int>? beforePublish=null)
    {
        lock(gate)
        {
            if (attached || Deferred || closed || raster.Length!=Bytes) throw new InvalidOperationException("fixture only");
            int slot=Reserve();
            var target=storage.GetSpan().Slice(slot*Stride,Stride);
            BitConverter.TryWriteBytes(target,sequence+1);
            BitConverter.TryWriteBytes(target[8..],at);
            raster.CopyTo(target[64..]);
            Complete(slot,sequence+1,at);
            beforePublish?.Invoke(slot);
            Publish(at);
        }
    }

    // Lifetime is bounded by the session. Dispose only after the camera
    // task, model and synchronous parallel reduction have all stopped.
    private sealed unsafe class Storage : MemoryManager<byte>
    {
        private readonly MemoryMappedViewAccessor view;
        private byte* start;
        internal Storage(MemoryMappedFile file)
        {
            view=file.CreateViewAccessor(0,Capacity,MemoryMappedFileAccess.ReadWrite);
            try
            {
                if(view.Capacity!=Capacity || view.PointerOffset!=0) throw new InvalidDataException("UHD size");
                byte* p=null;
                view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
                start=p;
            }
            catch { view.Dispose(); throw; }
        }
        public override Span<byte> GetSpan()=>start==null ? throw new ObjectDisposedException(nameof(Storage)) : new(start,Capacity);
        public override MemoryHandle Pin(int index=0)=>throw new NotSupportedException();
        public override void Unpin()=>throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if(start==null) return;
            GetSpan().Clear();
            start=null;
            view.SafeMemoryMappedViewHandle.ReleasePointer();
            view.Dispose();
        }
    }

    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool DuplicateHandle(IntPtr sourceProcess,SafeMemoryMappedFileHandle source,
        SafeProcessHandle target,out IntPtr copy,uint access,bool inherit,uint flags);
    public bool Deferred { get; }
    private int requested;
    public bool Requested=>Volatile.Read(ref requested)!=0;
    internal void Request()
    {
        if(!Deferred || Interlocked.Exchange(ref requested,1)!=0) throw new InvalidOperationException("UHD switch");
    }
    public void StartAfter(long count)
    {
        lock(gate)
        {
            if(!Requested || count<=0 || sequence!=0 || writing>=0 || closed || !attached)
                throw new InvalidDataException("UHD handover");
            consumed=sequence=count;
        }
    }
    internal UhdSlots(bool deferred=false,FrameTelemetry? telemetry=null,JointTrace? trace=null)
    {
        if(deferred && telemetry!=null) throw new InvalidOperationException("joint mode cannot switch");
        this.telemetry=telemetry;
        Trace=trace;
        Deferred=deferred;
        section=MemoryMappedFile.CreateNew(null,Capacity,MemoryMappedFileAccess.ReadWrite);
        try { storage=new Storage(section); }
        catch { section.Dispose(); throw; }
    }
    public long Attach(OwnedChild child)
    {
        lock(gate)
        {
            if(attached || closed || child.Exited) throw new InvalidOperationException("UHD link");
            if(!DuplicateHandle(new IntPtr(-1),section.SafeMemoryMappedFileHandle,child.Handle,out var target,
                2,false,0)) throw new Win32Exception();
            attached=true;
            return target.ToInt64();
        }
    }
    private ReadOnlyMemory<byte> Pixels(int slot)=>storage.Memory.Slice(slot*Stride+64,Bytes);
    public int Reserve()
    {
        lock(gate)
        {
            if(closed || writing>=0) throw new InvalidOperationException("UHD reservation");
            for(int i=0;i<3;i++)
                if(i!=reading && i!=latest) return writing=i;
            throw new InvalidOperationException("UHD busy");
        }
    }
    private void Verify(int slot,long num,long at)
    {
        var header=storage.GetSpan().Slice(slot*Stride,16);
        Thread.MemoryBarrier();
        if(BitConverter.ToInt64(header)!=num || BitConverter.ToInt64(header[8..])!=at)
            throw new InvalidDataException("UHD slot ticket");
    }
    public ReadOnlySpan<byte> Complete(int slot,long num,long at)
    {
        lock(gate)
        {
            if(closed || slot<0 || slot!=writing || num!=sequence+1 || at<=stamp)
                throw new InvalidDataException("UHD slot order");
            Verify(slot,num,at);
            return Pixels(slot).Span;
        }
    }
    public bool Publish(long at)
    {
        if(writing<0 || Joint && boundAt!=at) throw new InvalidOperationException("UHD publish");
        Verify(writing,sequence+1,at);
        bool repeat=latest>=0 && Pixels(writing).Span.SequenceEqual(Pixels(latest).Span);
        lock(gate)
        {
            if(closed || at<=stamp) throw new InvalidDataException("UHD publish order");
            latest=writing;
            boundAt=0;
            writing=-1;
            stamp=at;
            sequence++;
#if TCN_ENDURANCE
            latestPublished=Demonstration.Time.Now;
            if(available.CurrentCount==0) available.Release();
#endif
        }
        return repeat;
    }
    internal bool Take(out ReadOnlyMemory<byte> raw,out long at)
    {
        lock(gate)
        {
            ObjectDisposedException.ThrowIf(closed,this);
            if(reading>=0) throw new InvalidOperationException("unreleased UHD frame");
            at=stamp;
            raw=default;
            if(consumed==sequence) return false;
            Verify(latest,sequence,stamp);
            reading=latest;
            consumed=sequence;
#if TCN_ENDURANCE
            HeldPublished=latestPublished;
#endif
            raw=Pixels(reading);
            return true;
        }
    }
    internal void Release(long at)
    {
        lock(gate)
        {
            if(reading<0) throw new InvalidOperationException("UHD not held");
            Verify(reading,consumed,at);
            reading=-1;
        }
    }
    public void Dispose()
    {
        lock(gate)
        {
            if(closed) return;
            closed=true;
#if TCN_ENDURANCE
            available.Dispose();
#endif
            try { ((IDisposable)storage).Dispose(); } finally { section.Dispose(); }
        }
    }
    internal static void Check()
    {
        using var slots=new UhdSlots();
        static void Require(bool ok) { if(!ok) throw new InvalidDataException("UHD test"); }
        static void Reject(Action action)
        {
            try { action(); }
            catch(Exception e) when(e is InvalidDataException or InvalidOperationException) { return; }
            throw new InvalidDataException("UHD stale allowed");
        }
        Require(!slots.Take(out _,out _));
        for(int i=1;i<=9;i++)
        {
            int slot=slots.Reserve();
            Reject(()=>slots.Reserve());
            var h=slots.storage.GetSpan().Slice(slot*Stride,Stride);
            BitConverter.TryWriteBytes(h,(long)i);
            BitConverter.TryWriteBytes(h[8..],(long)i*10);
            h[64]=(byte)i;
            Reject(()=>slots.Complete(slot,i+1,i*10));
            Reject(()=>slots.Complete(slot,i,i*10+1));
            Reject(()=>slots.Complete((slot+1)%3,i,i*10));
            slots.Complete(slot,i,i*10);
            Require(!slots.Publish(i*10));
            if(i==1) Require(slots.Take(out _,out _));
            Require(slots.Pixels(slots.reading).Span[0]==1);
        }
        Reject(()=>slots.Release(90));
        slots.Release(10);
        Require(slots.Take(out var raw,out var time) && time==90 && raw.Span[0]==9);
        slots.Release(time);
        Require(!slots.Take(out _,out _));
        using var check=slots.section.CreateViewAccessor(0,Capacity,MemoryMappedFileAccess.Read);
        slots.Dispose();
        Require(check.ReadInt64(0)==0 && check.ReadByte(Stride+64)==0 && check.ReadByte(2*Stride+64)==0);
        Reject(()=>slots.Reserve());
        Reject(()=>slots.Request());
        using var pending=new UhdSlots(true);
        Reject(()=>pending.StartAfter(0));
        pending.Request();
        Reject(()=>pending.Request());
        Require(!pending.Take(out _,out _));
        Console.WriteLine("PASS UHD slot order, overwrite protection, late reader, wrong ticket, zero on close");
    }
}
