global using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Camera;

// Joint diagnostics only. Each checkpoint is logged at most once. Never
// serialize exception text, device paths, pixels, timestamps or camera values.
internal enum JointStage
{
    Waiting=20,Acquired,Format,Metadata,Pixels,Controls,Sent,Shutdown,Request,
    Header,Packet,Slot,Published,Preview,Confirmed,Timing,Source,Camera,Model,Session,Window,Clock,Cancelled
}

internal sealed class JointTrace(Action<string>? output=null,int nightFps=0)
{
    internal int NightFps { get; }=nightFps is 0 or 60 or 50 or 30 ? nightFps :
        throw new InvalidDataException("night frame rate");
    private int failure,confirmed;
    private readonly int[] seen=new int[64];
    internal bool Confirmed=>Volatile.Read(ref confirmed)!=0;
    internal JointStage? First=>Volatile.Read(ref failure) is int n && n>0 ? (JointStage)n : null;
    private void Write(string line)
    {
        if(output!=null) output(line); else Console.WriteLine(line);
    }
    internal void Mark(JointStage stage)
    {
        if(stage==JointStage.Confirmed) Volatile.Write(ref confirmed,1);
        if(Interlocked.Exchange(ref seen[(int)stage],1)==0) Write($"JOINT stage={stage}");
    }
    internal void Fail(JointStage stage,Exception ex)
    {
        int hr=ex.HResult;
        if(ex is Program.CaptureError worker)
        {
            stage=worker.Stage is >=20 and <=28 ? (JointStage)worker.Stage : JointStage.Camera;
            hr=worker.RawCode;
        }
        if(Interlocked.CompareExchange(ref failure,(int)stage,0)==0)
            Write($"JOINT fault={stage} hr=0x{hr:X8}");
    }
}

// Optional transport for the isolated UHD observer. Pipe ownership, timing,
// message validation and worker shutdown stay in the regular capture loop.
internal interface IUhdTransport
{
    bool Joint => false;
    JointTrace? Trace=>null;
    // Optional suffix buffers are borrowed until this synchronous call returns.
    void Metadata(int slot,long number,long at,long source,byte[] packet,byte[]? poll)
        => throw new InvalidOperationException();
    bool Deferred { get; }
    bool Requested { get; }
    void StartAfter(long count);
    long Attach(OwnedChild child);
    int Reserve();
    ReadOnlySpan<byte> Complete(int slot,long sequence,long at);
    bool Publish(long at);
}

internal sealed class Frames(int height=720,bool raw=false,IUhdTransport? transport=null)
{
    internal IUhdTransport? Transport=>transport;
    internal bool Raw { get; }=raw;
    internal const int Width = 1280, Height = 720, Bytes = Width*Height*4;
    internal int Rows { get; }=height is 720 or 1080 or 2160 ? height : throw new ArgumentOutOfRangeException(nameof(height));
    internal int Columns => Rows*16/9;
    internal int Length => Rows*Columns*4;
    private readonly object gate = new();
    private readonly byte[] latest = transport is {Deferred:false} ? [] : new byte[height*16/9*height*4];
    private long stamp;
    private long published;
    internal long Published { get { lock(gate) return published; } }
    private bool closed;

    // T10-1, historical Tiny 3 setup. Reverse complete BGRA pixels in the
    // tightly packed frame, never the bytes within a pixel. Mirror is UI-only.
    internal static void Rotate180(Span<byte> data)
    {
        if (data.Length is not (Bytes or 8294400 or 33177600)) throw new InvalidDataException("size");
        MemoryMarshal.Cast<byte,uint>(data).Reverse();
    }
    internal bool Publish(byte[] data,long at,bool checkRepeat=false)
    {
        if(latest.Length==0) throw new InvalidOperationException("shared publish");
        lock (gate)
        {
            if (closed) return false;
            bool repeated=checkRepeat && data.AsSpan().SequenceEqual(latest);
            Buffer.BlockCopy(data,0,latest,0,Length);
            stamp = at;
            published++;
            return repeated;
        }
    }
    internal bool Copy(byte[] target,out long at)
    {
        if(latest.Length==0) throw new InvalidOperationException("shared copy");
        lock (gate)
        {
            at = stamp;
            if (closed || at == 0) return false;
            stamp = 0;
            Buffer.BlockCopy(latest,0,target,0,Length);
            return true;
        }
    }
    internal void Close()
    {
        lock (gate) { closed = true; stamp = 0; Array.Clear(latest); }
    }
}

internal static class Program
{
    // Tail only. Leave room for startup, foreground alignment and the final measurement.
    internal const int TailCaptureLimit=360;
    private static readonly string Worker = Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe");
    internal sealed class CaptureError(int stage,int code) : Exception($"stage={stage} hr=0x{code:X8}")
    {
        internal int Stage => stage;
        internal int RawCode => code;
    }
    private static void Require(bool value,string reason)
    {
        if (!value) throw new InvalidDataException(reason);
    }
    internal static byte SlotCommand(int slot,bool confirmed)
    {
        Require(slot is >=0 and <3,"joint slot");
        return (byte)((confirmed?32:16)+slot);
    }

    // The outer TailUhd60 capture path supplies the existing UHD lease and
    // strict shutdown checks. Only a dedicated per-stage trace selects this wire.
    internal static (string Mode,byte Command) NightSource(int fps)=>fps switch
    {
        60=>("NightUhd60",(byte)19), 50=>("NightUhd50",(byte)20), 30=>("NightUhd30",(byte)21),
        _=>throw new InvalidDataException("night source")
    };

    internal static bool NightRate(int fps,int numerator,int denominator)
    {
        if(fps is not (60 or 50 or 30) || numerator<=0 || denominator<=0) return false;
        long nominal=(long)fps*denominator;
        return numerator==nominal || fps!=50 &&
            (numerator*1001L==nominal*1000 || numerator*1000L==nominal*999);
    }

    private static void CheckNightPacket(int fps,long number,long at,long source,byte[] frame,byte[]? poll)
    {
        long hz=Stopwatch.Frequency;
        long us=checked(at/hz*1_000_000L + at%hz*1_000_000L/hz);
        Require(number>0 && at>0 && source>=-1 && BitConverter.ToUInt32(frame,0)==0x31465345 &&
            BitConverter.ToInt32(frame,4)==fps && BitConverter.ToInt64(frame,8)==number &&
            BitConverter.ToInt64(frame,16)==us && BitConverter.ToInt64(frame,24)==source,
            "night frame ticket");
        if(poll!=null)
            Require(BitConverter.ToUInt32(poll,0)==0x31505345 && BitConverter.ToInt32(poll,4)==fps &&
                BitConverter.ToInt64(poll,8)>=us && BitConverter.ToInt64(poll,16)>=BitConverter.ToInt64(poll,8),
                "night poll ticket");
    }

    // The host knows the announced source format. The transport is responsible
    // for validating the frame key, payload values and slot ownership before use.
    internal static async Task ReadJointAsync(Stream pipe,IUhdTransport link,int slot,long number,long at,long source,
        int numerator,int denominator,int codec,CancellationToken token,Action? consumed=null)
    {
        Require(link.Joint && !link.Deferred && slot is >=0 and <3,"joint transport");
        var packet=new byte[80];
        byte[]? poll=null;
        try
        {
            await pipe.ReadExactlyAsync(packet,token);
            int observed=packet[48] switch { 0=>1,1=>2,2 or 3=>3,4 or 5=>4,_=>0 };
            Require(observed!=0 && observed==codec &&
                BitConverter.ToInt32(packet,32)==3840 && BitConverter.ToInt32(packet,36)==2160 &&
                BitConverter.ToInt32(packet,40)==numerator && BitConverter.ToInt32(packet,44)==denominator,
                "joint source format");
            var present=new byte[1];
            await pipe.ReadExactlyAsync(present,token);
            Require(present[0]<=1,"joint control flag");
            if (present[0]==1)
            {
                poll=new byte[58];
                await pipe.ReadExactlyAsync(poll,token);
            }
            consumed?.Invoke();
            if(link.Trace is {NightFps:>0} night)
            {
                Require(NightRate(night.NightFps,numerator,denominator),"night frame rate");
                CheckNightPacket(night.NightFps,number,at,source,packet,poll);
            }
            link.Trace?.Mark(JointStage.Packet);
            if(poll!=null) link.Trace?.Mark(JointStage.Controls);
            link.Metadata(slot,number,at,source,packet,poll);
        }
        catch(Exception ex) { link.Trace?.Fail(JointStage.Packet,ex); throw; }
        finally
        {
            Array.Clear(packet);
            if(poll!=null) Array.Clear(poll);
        }
    }

    // A within-frame method comparison uses the user's existing framing.
    // Historical cross-format trials still require the original zero setting.
    private static void CheckZoom(byte[] controls,bool currentFraming)
    {
        double value=BitConverter.ToDouble(controls,24);
        Require(BitConverter.ToDouble(controls,32)==0 && BitConverter.ToDouble(controls,40)==100 &&
            (currentFraming ? value is >=0 and <=100 : value==0),"unexpected baseline zoom");
    }

    internal static async Task Capture(string mode,int seconds,Frames? frames=null, CancellationToken stop=default,
        string? zoomWork=null, bool compare=false, bool currentFraming=false, bool requireClean=false)
    {
        if(currentFraming)
            Require(compare && mode is ("Rate60" or "Rate60Lights" or "PatternRate60" or "PatternGuideRate60") && zoomWork==null,"current framing mode");
        if(mode=="Rate60Lights") Require(currentFraming && requireClean && frames is {Raw:true,Rows:1080} && seconds==195,"lights capture");
        bool zoom = mode is "ZoomTrial" or "ZoomReturn";
        bool probe=mode is "RateProbe" or "PatternProbe";
        int fps=mode switch {
            "Rate30" or "PatternRate30"=>30, "Rate60" or "Rate60Lights" or "PatternRate60" or "PatternGuideRate60"=>60,
            "PatternUhdRate60" or "PatternBenchRate60"=>60, "Rate120" or "PatternRate120"=>120, _=>0 };
        var link=frames?.Transport;
        bool switching=link?.Deferred==true;
        bool joint=link?.Joint==true;
        var trace=link?.Trace;
        int nightFps=trace?.NightFps??0;
        Require(nightFps==0 || joint,"night joint transport required");
        Require(!mode.StartsWith("NightUhd",StringComparison.Ordinal),"night transport selection");
        JointStage step=JointStage.Camera;
        if(joint) Require(mode=="TailUhd60" && !switching,"joint mode");
        var transfer=switching ? null : link;
        bool bench=mode=="PatternBenchRate60";
        if(link!=null || bench)
            Require((switching ? mode is "PatternUhdRate60" or "TailUhd60" : bench || mode=="TailUhd60") && frames is {Raw:true,Rows:2160} && compare &&
                requireClean && !currentFraming && zoomWork==null,"shared transport mode");
        bool rates=fps!=0 && mode.StartsWith("Rate",StringComparison.Ordinal);
        bool diagnostics = zoom || rates || mode is "OpticsVideo" or "Optics1080" or "Optics2160";
        bool tail=mode is "Tail60" or "TailUhd60";
        if(tail)
        {
            Require(!diagnostics && !currentFraming && zoomWork==null && compare && requireClean &&
                frames is { Raw:true } && frames.Rows==(mode=="TailUhd60"?2160:1080) &&
                seconds==(mode=="TailUhd60" && link==null ? 25 : TailCaptureLimit),"tail framing mode");
            fps=nightFps==0 ? 60 : nightFps;
        }
        string workerMode=mode;
        byte jointCommand=15;
        if(nightFps!=0) (workerMode,jointCommand)=NightSource(nightFps);
        bool hardware = tail || mode=="TinyVideo" || diagnostics;
        if (zoom && zoomWork==null) throw new InvalidDataException("zoom work");
        var name = "rptiny-"+Guid.NewGuid().ToString("N");
        using var pipe = LocalWorker.Server(name);
        using var child = new OwnedChild(Worker,zoom ? zoomWork! : AppContext.BaseDirectory,name,Environment.ProcessId.ToString(),workerMode);
        using var deadline = new CancellationTokenSource(5000);
        using var interrupt = stop.Register(() => deadline.CancelAfter(zoom ? 4000 : 800));
        var token = deadline.Token;
        var origin = Stopwatch.GetTimestamp();
        var header = new byte[36];
        int frameBytes=frames?.Length ?? Frames.Bytes;
        var data = transfer==null ? new byte[frameBytes] : Array.Empty<byte>();
        var request = new byte[1];
        int Int(int off) => BitConverter.ToInt32(header,off);
        long Long(int off) => BitConverter.ToInt64(header,off);
        async Task Send(byte value)
        {
            request[0] = value;
            await pipe.WriteAsync(request,token);
        }
        async Task Expect(int kind)
        {
            await pipe.ReadExactlyAsync(header.AsMemory(0,4),token);
            if (Int(0) == -1)
            {
                await pipe.ReadExactlyAsync(header.AsMemory(0,8),token);
                throw new CaptureError(Int(0),Int(4));
            }
            Require(Int(0)==kind,"unexpected message");
        }

        bool ack = false, tailFailure=false, terminalError=false, boundary=false;
        void Consumed()=>boundary=true;
        async Task Shutdown()
        {
            step=JointStage.Shutdown;
            boundary=false;
            if(joint) interrupt.Dispose();
            deadline.CancelAfter(4500);
            await Send(0);
            await Expect(3);
            ack=true;
            trace?.Mark(JointStage.Shutdown);
        }
        try
        {
            await pipe.WaitForConnectionAsync(token);
            Require(LocalWorker.Matches(pipe,child),"foreign client");
            await Expect(0x31435052);
            await pipe.ReadExactlyAsync(header.AsMemory(0,8),token);
            Require(Long(0)==Stopwatch.Frequency,"clock");
            if (stop.IsCancellationRequested) return;
            deadline.CancelAfter(12000);
            if(link!=null)
            {
                var hello=new byte[9];
                hello[0]=joint ? jointCommand : switching ? (tail ? (byte)14 : (byte)13) : bench ? (byte)11 : (byte)12;
                BitConverter.TryWriteBytes(hello.AsSpan(1),link.Attach(child));
                await pipe.WriteAsync(hello,token);
            }
            else await Send(mode=="TailUhd60" ? (byte)10 : tail ? (byte)9 : mode=="RateProbe" ? (byte)7 : rates ? (byte)8 : zoom ? (mode=="ZoomTrial" ? (byte)5 : (byte)6) : diagnostics ? (byte)3 : hardware ? (byte)2 : (byte)1);
            if(probe || rates)
            {
                await Expect(7);
                await pipe.ReadExactlyAsync(header.AsMemory(0,4),token);
                Require(Int(0) is >0 and <=32768,"report size");
                var report=new byte[Int(0)];
                await pipe.ReadExactlyAsync(report,token);
                Require(report.All(b=>b is 10 or 13 or >=32 and <=126),"report encoding");
                string content=System.Text.Encoding.ASCII.GetString(report);
                Require(content.StartsWith(probe ? "FORMAT " : "READER ",StringComparison.Ordinal),"report type");
                Console.WriteLine(content.TrimEnd());
                if(probe)
                {
                    await Expect(3);
                    ack=true;
                    return;
                }
            }
            await Expect(1);
            await pipe.ReadExactlyAsync(header,token);
            if(nightFps!=0) Require(NightRate(nightFps,Int(8),Int(12)),"night negotiated rate");
            Require(Int(0)==(frames?.Columns ?? Frames.Width) && Int(4)==(frames?.Rows ?? Frames.Height) && Int(12)>0 &&
                Math.Abs((double)Int(8)/Int(12)-(fps==0 ? 30 : fps))<.1 && Int(16) is >=1 and <=4 &&
                Int(20) is >=0 and <=7 && Int(24)>0 && Long(28)==Stopwatch.Frequency,"format");
            var codec = new[]{"","NV12","YUY2","MJPG","RGB32"}[Int(16)];
            int numerator=Int(8),denominator=Int(12),encoding=Int(16);
            Console.WriteLine($"READY source={workerMode} pid={child.Pid} width={Int(0)} height={Int(4)} rate={Int(8)}/{Int(12)} codec={codec} formats={Int(24)} flags={Int(20)}");
            long first=0, prior=0, firstSource=-1, lastSource=-1;
            int count=0, varied=0, changed=0, previous=-1;
            int repeats=0,missing=0,transferStart=int.MaxValue;
            long transferTicks=0,prepared=0;
            double largestGap=0;
            var duration = Stopwatch.StartNew();
            var absoluteLimit = TimeSpan.FromSeconds(seconds+5);
            while (!stop.IsCancellationRequested && duration.Elapsed < absoluteLimit)
            {
                // The worker owns its 6s startup / 2.5s steady wait. Allow
                // time to release the reader and send a structured error.
                deadline.CancelAfter(joint ? (first==0?11000:6500) : mode=="Hang" ? 450 : first==0 ? 5000 : 3000);
                if ((diagnostics && (rates ? count==fps || count==fps*6 : compare ? count is 10 or 90 : count is 60 or 450)) || (mode=="PatternOptics" && count==8))
                {
                    await Send(3);
                    await Expect(4);
                    string[] names=["zoom","min","max","zoomRaw","rawMin","rawMax","focusAuto","focusRaw",
                        "focusMode","focusState","exposureAuto","exposureRaw","exposureControlAuto","exposureMs","has2160p30"];
                    var controls=new byte[names.Length*8];
                    await pipe.ReadExactlyAsync(controls,token);
                    string Field(int i)
                    {
                        double v=BitConverter.ToDouble(controls,8*i);
                        if (mode=="PatternOptics") Require(i==14 ? v==0 : double.IsNaN(v),"control unavailable");
                        return names[i]+"="+(double.IsFinite(v) ? v.ToString("0.####",System.Globalization.CultureInfo.InvariantCulture) : "?");
                    }
                    Console.WriteLine($"READ_ONLY frame={count} "+string.Join(" ",Enumerable.Range(0,names.Length).Select(Field)));
                    if (compare && hardware && !zoom) CheckZoom(controls,currentFraming);
                    if (stop.IsCancellationRequested) break;
                }
                if(switching && transfer==null && link!.Requested)
                {
                    link.StartAfter(count);
                    transferStart=count;
                    transfer=link;
                    frames!.Close();
                    Array.Clear(data);
                    Console.WriteLine("TRANSFER switched in stream");
                }
                step=JointStage.Slot;
                int slot=transfer?.Reserve() ?? -1;
                if(joint) Require(slot is >=0 and <3,"joint slot");
                step=JointStage.Request;
                boundary=false;
                await Send(slot<0 ? (byte)1 : SlotCommand(slot,joint && trace?.Confirmed==true));
                step=JointStage.Waiting;
                trace?.Mark(step);
                await Expect(2);
                step=JointStage.Header;
                await pipe.ReadExactlyAsync(header.AsMemory(0,28),token);
                long at = Long(8), source = Long(16);
                Require(Int(24)==frameBytes,"size");
                Require(Long(0)==count+1 && at>=origin && at>prior && at<=Stopwatch.GetTimestamp() &&
                    (source == -1 || source>=0 && (joint ? source>=lastSource : source>lastSource)),"frame sequence");
                if(transfer==null) await pipe.ReadExactlyAsync(data,token);
                if(joint)
                {
                    trace?.Mark(JointStage.Acquired);
                    trace?.Mark(JointStage.Header);
                    step=JointStage.Packet;
                    await ReadJointAsync(pipe,transfer!,slot,Long(0),at,source,numerator,denominator,encoding,token,Consumed);
                }
                step=JointStage.Slot;
                ReadOnlySpan<byte> pixels=transfer==null ? data : transfer.Complete(slot,Long(0),at);
                long received=Stopwatch.GetTimestamp();
                if (stop.IsCancellationRequested) break;
                if(frames?.Raw!=true) Frames.Rotate180(data);
                if (first==0) { first=at; firstSource=source; }
                else largestGap = Math.Max(largestGap,Stopwatch.GetElapsedTime(prior,at).TotalMilliseconds);
                count++;
                prior=at;
                if(!joint || source>=0) lastSource=source;
                // Coarse in-memory liveness check; never export pixels, frame signatures or a history.
                int min=255,max=0,sum=0;
                for(int i=1;i<pixels.Length;i+=4*997)
                {
                    int green=pixels[i];
                    min=Math.Min(min,green); max=Math.Max(max,green); sum+=green;
                }
                if (max-min>8) varied++;
                if (previous>=0 && sum!=previous) changed++;
                previous=sum;
                if(transfer!=null ? transfer.Publish(at) : frames?.Publish(data,at,fps!=0 && count>1)==true) repeats++;
                trace?.Mark(JointStage.Published);
                if(source<0) missing++;
                transferTicks+=received-at;
                prepared+=Stopwatch.GetTimestamp()-received;
                if (first!=0 && Stopwatch.GetElapsedTime(first,prior).TotalSeconds>=seconds) break;
            }
            frames?.Close();
            if(!joint && fps!=0 && count>0)
            {
                double scale=1000d/count/Stopwatch.Frequency;
                Console.WriteLine(FormattableString.Invariant($"FRAMES repeatBGRA={repeats} pairs={count-1} missingTime={missing} readMeanMs={transferTicks*scale:F2} prepareMeanMs={prepared*scale:F2} capturePeakMiB={PeakMiB(child):F1}"));
                if(!hardware) Require(repeats==(bench ? 0 : count-1-(count>transferStart ? 1 : 0)),"pattern repeats");
            }
            await Shutdown();
            double span = Stopwatch.GetElapsedTime(first,prior).TotalSeconds;
            double sourceSpan = firstSource<0 ? 0 : (lastSource-firstSource)/1e7;
            if(!joint) Console.WriteLine(FormattableString.Invariant($"VIDEO frames={count} seconds={span:F3} deliveryHz={(span>0?(count-1)/span:0):F2} sourceHz={(sourceSpan>0?(count-1)/sourceSpan:0):F2} maxGapMs={largestGap:F1} firstMs={(first>0?Stopwatch.GetElapsedTime(origin,first).TotalMilliseconds:0):F1} contrast={varied>0} changing={changed>0} userStop={stop.IsCancellationRequested}"));
            if (!stop.IsCancellationRequested)
                Require(count>=3 && span>=seconds && varied>0 && (!hardware || changed>0),"no usable moving image");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            trace?.Mark(JointStage.Cancelled);
            Console.WriteLine("STOP cancelled pending camera request");
        }
        catch(Exception ex) when(joint)
        {
            tailFailure=true;
            terminalError=ex is CaptureError;
            trace?.Fail(step,ex);
            // Never interpret leftover frame bytes as a release response.
            if(boundary && !terminalError && !token.IsCancellationRequested)
            {
                try { await Shutdown(); }
                catch(Exception close) { terminalError=close is CaptureError; }
            }
            throw;
        }
        catch when (tail) { tailFailure=true; throw; }
        finally
        {
            frames?.Close();
            Array.Clear(data);
            pipe.Dispose();
            var timer=Stopwatch.StartNew();
            if (ack || terminalError)
                while (!child.Exited && timer.ElapsedMilliseconds<1500) await Task.Delay(10);
            bool forced=!child.Exited;
            child.CloseJob();
            while (!child.Exited && timer.ElapsedMilliseconds<5000) await Task.Delay(10);
            Require(child.Exited,"exit unverified");
            if (compare && !joint) Console.WriteLine($"CAPTURE_CPU ms={CpuTime(child):F0}");
            Console.WriteLine($"EXIT pid={child.Pid} ack={ack} forced={forced} code={child.ExitCode}");
            if (ack) Require(!forced && child.ExitCode==0,"unclean exit");
            if (requireClean && !tailFailure) Require(ack,"capture release not acknowledged");
        }
    }

    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool GetProcessTimes(Microsoft.Win32.SafeHandles.SafeProcessHandle handle,
        out long created,out long exited,out long kernel,out long user);
    internal static double CpuTime(OwnedChild child) =>
        GetProcessTimes(child.Handle,out _,out _,out long kernel,out long user) ? (kernel+user)/10000d : -1;

    [DllImport("psapi.dll",SetLastError=true)]
    private static extern bool GetProcessMemoryInfo(Microsoft.Win32.SafeHandles.SafeProcessHandle process,
        [Out] byte[] counters,int size);
    internal static double PeakMiB(OwnedChild child)
    {
        var data=new byte[80]; // PROCESS_MEMORY_COUNTERS, x64
        return GetProcessMemoryInfo(child.Handle,data,data.Length) ? BitConverter.ToUInt64(data,8)/1048576d : -1;
    }

    private static void Offline()
    {
        VideoRotation.Check();
        var controls=new byte[15*8];
        void Check(double raw,bool current,bool accept,double max=100)
        {
            BitConverter.TryWriteBytes(controls.AsSpan(24),raw);
            BitConverter.TryWriteBytes(controls.AsSpan(40),max);
            try { CheckZoom(controls,current); }
            catch(InvalidDataException) when(!accept) { return; }
            Require(accept,"unexpected zoom acceptance");
        }
        Check(0,false,true); Check(15,false,false);
        Check(0,true,true); Check(15,true,true); Check(100,true,true);
        Check(-1,true,false); Check(101,true,false); Check(double.NaN,true,false); Check(15,true,false,90);
        Console.WriteLine("PASS read-only framing 0/15/100, invalid range and original zero-only comparison");
        var mailbox = new Frames();
        var result = Capture("Pattern",1,mailbox);
        var bytes = new byte[Frames.Bytes];
        try
        {
            long at=0;
            bool got = SpinWait.SpinUntil(() => mailbox.Copy(bytes,out at) || result.IsCompleted,5000);
            if (result.IsCompleted) result.GetAwaiter().GetResult();
            Require(got && at>0,"pattern missing");
            Finder.CheckPixels(bytes);
            Console.WriteLine("PASS target filter, 180-degree rotation, four corners and display-only mirror on/off");
        }
        finally { result.GetAwaiter().GetResult(); }
        Require(!mailbox.Copy(bytes,out _),"retained frame");
        Require(Finder.AlignSeconds+5<60,"alignment exceeds worker deadline");
        var raw=new Frames(1080,raw:true);
        var original=new byte[raw.Length];
        using(var stop=new CancellationTokenSource())
        {
            var capture=Capture("PatternGuideRate60",Finder.AlignSeconds,raw,stop.Token,compare:true,requireClean:true);
            try
            {
                Require(SpinWait.SpinUntil(()=>raw.Copy(original,out _) || capture.IsCompleted,5000)
                    && !capture.IsCompleted,"raw pattern missing");
                var turn=new VideoRotation(raw.Columns,raw.Rows);
                var rotated=turn.Apply(original,VideoRotation.NearClockwise);
                var image=MemoryMarshal.Cast<byte,uint>(rotated.AsSpan());
                int center=raw.Rows/2*raw.Columns+raw.Columns/2;
                Require(image[0]==0xff000000 && image[center-200]==0xff0000ff &&
                    image[center+200]==0xffff8000 && image[center-200*raw.Columns]==0xff0080ff &&
                    image[center+200*raw.Columns]==0xffff0000,"near orientation");
                turn.Clear();
            }
            finally { stop.Cancel(); capture.GetAwaiter().GetResult(); }
        }
        Require(!raw.Copy(original,out _),"raw frame retained");
        Console.WriteLine($"PASS raw pattern clockwise={VideoRotation.NearClockwise} mirror=False clean stop");
        try { Capture("BadSize",1).GetAwaiter().GetResult(); throw new Exception(); }
        catch(InvalidDataException e) when(e.Message=="size") { Console.WriteLine("PASS oversized frame rejected"); }
        try { Capture("Hang",1).GetAwaiter().GetResult(); throw new Exception(); }
        catch(OperationCanceledException) { Console.WriteLine("PASS blocked capture reclaimed"); }
        Capture("Pattern",1).GetAwaiter().GetResult();
        Console.WriteLine("PASS fresh worker after hang");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length!=1 || !BitConverter.IsLittleEndian) return 64;
            switch (args[0])
            {
                case "offline": Offline(); break;
                case "probe":
                    Capture("TinyVideo",4).GetAwaiter().GetResult();
                    Thread.Sleep(900);
                    Capture("TinyVideo",3).GetAwaiter().GetResult();
                    break;
                case "view":
                    Finder.Show((frames,stop) => Task.Run(() => Capture("TinyVideo",35,frames,stop)));
                    break;
                case "align":
                    Finder.Show((frames,stop) => Task.Run(() => Capture("TinyVideo",Finder.AlignSeconds,frames,stop)),true);
                    break;
                default: return 64;
            }
            Console.WriteLine("PASS "+args[0]);
            return 0;
        }
        catch(Exception e)
        {
            string detail = e is CaptureError or InvalidDataException ? e.Message : $"hr=0x{e.HResult:X8}";
            Console.WriteLine($"FAIL {e.GetType().Name} {detail}");
            return 1;
        }
    }
}
