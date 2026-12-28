using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Rightpad.Face.Camera;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Natural;

internal static class Session
{
    internal static void SamplePreview(byte[] source,byte[] target,int height)
    {
        var full=MemoryMarshal.Cast<byte,uint>(source);
        var small=MemoryMarshal.Cast<byte,uint>(target.AsSpan());
        int step=height/360, width=height*16/9;
        for(int y=0;y<360;y++)
        {
            int start=(y*step+step/2)*width+step/2;
            for(int x=0;x<640;x++) small[y*640+x]=full[start+x*step];
        }
    }

    private static async Task Observe(string runtime,string work,DisplaySlot? display,CancellationToken stop,
        EyeStudy? study=null, CancellationTokenSource? testStop=null, Optics? optics=null,
        int comparison=0,bool zoom=false,int fps=0,UnpromptedSession? unprompted=null,
        UnpromptedPattern? pattern=null,TailFraming? tail=null,UhdTrial? trial=null,PersonalIngress? personal=null,
        PersonalPattern? generated=null,bool nativePattern=false,IJointFixture? jointFixture=null)
    {
        stop.ThrowIfCancellationRequested();
        bool passive=unprompted!=null;
        bool direct=unprompted?.Direct==true;
        bool near=unprompted?.Near==true;
        if(near && pattern is { Native:false }) throw new InvalidDataException("near requires raw frames");
        if (passive && (display!=null || study!=null || testStop!=null || comparison!=1080 || fps!=60 || (optics==null)!=direct || zoom))
            throw new InvalidDataException("passive mode");
        if (pattern!=null && !passive) throw new InvalidDataException("missing pattern session");
        if(tail!=null && (display!=null || study!=null || testStop!=null || passive || pattern!=null ||
            optics==null || comparison!=1080 || fps!=60 || zoom)) throw new InvalidDataException("tail mode");
        bool offline=tail?.Synthetic ?? (pattern!=null || (display==null && !passive));
        bool compare=comparison!=0;
        int height=compare ? comparison : 720;
        using var host=Process.GetCurrentProcess();
        var initialCpu=host.TotalProcessorTime;
        bool rates=fps!=0;
        if(rates && (fps is not (30 or 60 or 120) || height!=1080 || zoom || (optics==null && !direct)))
            throw new InvalidDataException("rate mode");
        bool joint=tail!=null || study?.Joint!=null || passive && !direct;
        var viewer=tail?.Viewer;
        var resolution=tail?.Resolution;
        bool uhd=resolution?.Scale==2;
        if(trial!=null && (!offline || !uhd || tail?.Synthetic!=true || viewer!=null))
            throw new InvalidDataException("UHD benchmark is synthetic only");
        var comparisonRoot=tail?.Transfer==true ? tail : null;
        bool switching=comparisonRoot!=null;
        bool measurePixels=tail?.Pixels!=null;
        if(personal!=null && (offline || !measurePixels || tail!=personal.Preview || tail.Angle!=-22 ||
            tail.Cues!=null || tail.Lamps!=null || tail.Trio!=null))
            throw new InvalidDataException("personal capture isolation");
        if(generated!=null && (personal==null || File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe"))))
            throw new InvalidDataException("generated personal source only");
        if(nativePattern && (personal==null || generated!=null))
            throw new InvalidDataException("personal native pattern only");
        if(measurePixels && (!uhd || switching || trial!=null || viewer!=null)) throw new InvalidDataException("pixel mode");
        if(switching && (!uhd || trial!=null || viewer!=null)) throw new InvalidDataException("transfer mode");
        if(personal?.Telemetry!=null && (generated!=null || nativePattern || offline || switching || !measurePixels))
            throw new InvalidDataException("joint capture source");
        if(jointFixture!=null && (personal?.Telemetry==null || File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe"))))
            throw new InvalidDataException("joint fixture isolation");
        var trace=personal?.Trace;
        using var link=switching || measurePixels || trial?.Shared==true ? new UhdSlots(switching,personal?.Telemetry,trace) : null;
        var slots=switching ? null : link;
        byte[] centers=viewer==null && resolution==null ? [] : new byte[TailEyeFeed.Bytes];
        if(joint && fps!=60) throw new InvalidDataException("joint mode");
        byte[] trailer=joint ? new byte[JointReading.Bytes] : [];
        string prefix=joint ? "joint-" : rates ? "rates-" : compare ? $"compare{height}-" : optics==null ? "" : "optics-";
        if(near && offline) prefix="joint-near-";
        if(direct) prefix="direct-";
        if(centers.Length!=0) prefix="joint-eyes-";
        if(trial!=null || measurePixels && offline) prefix="joint-eyes-transfer-";
        string name="rpnatur-"+Guid.NewGuid().ToString("N");
        using var pipe=LocalWorker.Server(name);
        using var child=new OwnedChild(Path.Combine(runtime,"python.exe"),work,
            "-I","-B","-S",Path.Combine(runtime,"natural.py"),name,Environment.ProcessId.ToString(),
            prefix+(offline ? "offline" : "view"));
        using var timeout=new CancellationTokenSource();
        using var startupStop=stop.Register(timeout.Cancel);
        var token=timeout.Token;
        var mailbox=new Frames(uhd ? 2160 : height,raw:near || tail!=null,transport:link);
        var rotation=mailbox.Raw ? new VideoRotation(height*16/9,height) : null;
        var stats=new Summary();
        var sourcePixels=slots==null ? new byte[mailbox.Length] : Array.Empty<byte>();
        var modelPixels=uhd ? new byte[1920*1080*4] : sourcePixels;
        var preview=compare && !passive ? new byte[640*360*4] : Array.Empty<byte>();
        var request=new byte[24];
        var reply=new byte[112];
        bool ack=false,modelIdle=false,modelClosing=false,preservingFailure=false;
        async Task CloseModel(CancellationToken closeToken)
        {
            modelClosing=true;
            Array.Clear(request);
            await pipe.WriteAsync(request,closeToken);
            await pipe.ReadExactlyAsync(reply.AsMemory(0,4),closeToken);
            if (!reply.AsSpan(0,4).SequenceEqual("DONE"u8)) throw new InvalidDataException("model release");
            ack=true;
        }
        string stage="startup";
        var start=Stopwatch.GetTimestamp();
        Task? camera=null;
        using var endCamera=CancellationTokenSource.CreateLinkedTokenSource(stop);
        try
        {
            timeout.CancelAfter(20000);
            await pipe.WaitForConnectionAsync(token);
            if (!LocalWorker.Matches(pipe,child)) throw new InvalidDataException("model peer");
            await pipe.ReadExactlyAsync(reply.AsMemory(0,24),token);
            if (!reply.AsSpan(0,4).SequenceEqual(centers.Length!=0 ? "RFE1"u8 : direct ? "RFB1"u8 : joint ? "RFJ1"u8 : rates ? "RFR1"u8 : compare ? "RCO1"u8 : optics==null ? "RNO1"u8 : "ROP1"u8) ||
                BitConverter.ToInt32(reply,4)!=comparison+(offline ? 1 : 2) ||
                BitConverter.ToInt64(reply,8)!=Stopwatch.Frequency || BitConverter.ToInt64(reply,16)!=child.Pid)
                throw new InvalidDataException("model capability");
            if(joint && offline)
            {
                await pipe.ReadExactlyAsync(trailer,token);
                JointReading.Fixture(trailer);
            }
            Console.WriteLine($"MODEL pid={child.Pid} official=1.4.0 VIDEO=1 CPU=1 startupMs={Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} observeOnly=true");
            if(direct) Console.WriteLine("DIRECT RFB1 eyeBlinkLeft eyeBlinkRight");
            // Once connected, stop capture immediately but allow one bounded
            // in-flight response to drain before sending the normal close.
            startupStop.Dispose();
            modelIdle=true;
            stop.ThrowIfCancellationRequested();
            token.ThrowIfCancellationRequested();
            stage="capture";
            string source=optics==null ? (offline ? "Pattern" : "TinyVideo") : (offline ? "PatternOptics" : "OpticsVideo");
            if(height!=720) source=(offline ? "Pattern" : "Optics")+height;
            if(zoom && !offline) source="ZoomTrial";
            if(rates) source=(offline ? "PatternRate" : "Rate")+fps;
            if(offline && study?.Stream!=null) source="PatternGuideRate60";
            if (pattern?.Native==true) source="PatternGuideRate60";
            if (unprompted?.FreePlay==true && !offline) source="Rate60Lights";
            if (near) Console.WriteLine($"ORIENTATION raw clockwise={VideoRotation.NearClockwise} mirror=False");
            if(tail!=null) source=offline ? "PatternGuideRate60" : "Tail60";
            if(uhd) source=offline ? "PatternUhdRate60" : "TailUhd60";
            if(nativePattern || trial!=null || measurePixels && offline) source="PatternBenchRate60";
            stop.ThrowIfCancellationRequested();
            // Keep the same RFE1 wire protocol for the in-memory test producer.
            // It cannot start the native capture process, even on test failure.
            camera=jointFixture!=null ? jointFixture.Produce(slots!,endCamera.Token) :
                generated!=null ? generated.Produce(slots!,personal!.Preview,endCamera.Token) :
                pattern is { Native:false } ? pattern.Produce(mailbox,endCamera.Token) :
                Camera.Program.Capture(source,tail!=null ? (offline ? (tail.Lamps!=null || tail.Cues!=null ? 40 : 30) : uhd && link==null ? 25 : Camera.Program.TailCaptureLimit) : offline ? (height==2160 ? 4 : 2) : source=="Rate60Lights" ? 195 : (study!=null || passive) ? 57 : compare ? 10 : optics!=null ? Optics.Seconds : 35,
                mailbox,endCamera.Token,zoom ? work : null,compare,currentFraming:study?.CompareMethods==true || passive,
                requireClean:passive || tail!=null);
            long firstAt=0;
            var acquire=new Histogram();
            var prepare=new Histogram();
            var finish=new Histogram();
            var cadence=new Histogram();
            var inference=new Histogram();
            long prevReady=0;
            long number=0, previous=0;
            timeout.CancelAfter(trace==null?24000:32000);
            while (!camera.IsCompleted && !stop.IsCancellationRequested)
            {
                token.ThrowIfCancellationRequested();
                long at;
                ReadOnlyMemory<byte> raw=sourcePixels;
                bool available=slots!=null ? slots.Take(out raw,out at) : mailbox.Copy(sourcePixels,out at);
                if (!available)
                {
                    await Task.Delay(2,token);
                    continue;
                }
                using var lease=new UhdLease(slots,at);
                if (at<=previous) throw new InvalidDataException("clock regression");
                if (Stopwatch.GetElapsedTime(at).TotalMilliseconds>=250) continue;
                long picked=Stopwatch.GetTimestamp();
                long captured=switching || measurePixels ? slots?.Published ?? mailbox.Published : 0;
                var angle=tail?.Angle ?? VideoRotation.NearClockwise;
                if(uhd) TailResolution.Reduce(raw,modelPixels);
                var pixels=rotation?.Apply(modelPixels,angle) ?? modelPixels;
                if(tail!=null && trial==null && !tail.Measuring(at,angle,pixels,preview))
                {
                    timeout.CancelAfter(6500);
                    continue;
                }
                if(stop.IsCancellationRequested) break;
                if(firstAt==0) firstAt=at;
                previous=at;
                stage="inference";
                timeout.CancelAfter(2500);
                modelIdle=false;
                BitConverter.TryWriteBytes(request.AsSpan(),++number);
                BitConverter.TryWriteBytes(request.AsSpan(8),at);
                BitConverter.TryWriteBytes(request.AsSpan(16),(long)pixels.Length);
                await pipe.WriteAsync(request,token);
                await pipe.WriteAsync(pixels,token);
                if(jointFixture!=null) await jointFixture.AfterWrite(number,stop,token);
                if(generated!=null) await generated.AfterWrite(number,stop,token);
                if (pattern!=null) await pattern.AfterWrite(number,stop,token);
                if (offline && number==8) testStop?.Cancel();
                var digest=SHA256.HashData(pixels);
                await pipe.ReadExactlyAsync(reply,token);
                var reading=Reading.Decode(reply,number,at,digest,out double ms,direct);
                if (optics!=null) await pipe.ReadExactlyAsync(optics.Buffer,token);
                JointReading? details=null;
                if(joint)
                {
                    await pipe.ReadExactlyAsync(trailer,token);
                    if (!passive) details=JointReading.Decode(trailer,number,at,reading.Found);
                    if(centers.Length!=0) await pipe.ReadExactlyAsync(centers,token);
                }
                modelIdle=true;
                if(rates)
                {
                    long ready=Stopwatch.GetTimestamp();
                    if(personal!=null) inference.Add(ms);
                    acquire.Add(Stopwatch.GetElapsedTime(at,picked).TotalMilliseconds);
                    prepare.Add(Stopwatch.GetElapsedTime(picked,BitConverter.ToInt64(reply,16)).TotalMilliseconds);
                    finish.Add(Stopwatch.GetElapsedTime(BitConverter.ToInt64(reply,24),ready).TotalMilliseconds);
                    if(prevReady!=0) cadence.Add(Stopwatch.GetElapsedTime(prevReady,ready).TotalMilliseconds);
                    prevReady=ready;
                }
                if (offline && reading.Found) throw new InvalidDataException("unexpected face");
                if(jointFixture!=null)
                {
                    PersonalPattern.RequireEmpty(number,reading,details!.Value,centers,optics!);
                    jointFixture.EmptyReply(number,slots!.HeldNumber(at,raw.Span));
                }
                generated?.CheckEmpty(number,reading,details!.Value,centers,optics!,slots!.HeldNumber(at,raw.Span),ms);
                pattern?.CheckEmpty(number,reading,digest,optics?.Buffer??[],trailer,ms,direct);
                if(tail!=null)
                {
                    if(!tail.Warm(at))
                    {
                        Array.Clear(centers);
                        stage="capture";
                        timeout.CancelAfter(6500);
                        continue;
                    }
                    if(personal!=null)
                    {
                        try
                        {
                            if(stop.IsCancellationRequested || !personal.Accept(slots!,number,reading,details!.Value,
                                angle,raw.Span,centers,optics!,stop,pixels))
                            {
                                endCamera.Cancel();
                                break;
                            }
                        }
                        finally { Array.Clear(centers); }
                        stage="capture";
                        timeout.CancelAfter(6500);
                        continue;
                    }
                    if(resolution!=null && !stop.IsCancellationRequested)
                    {
                        resolution.Inspect(number,reading,angle,raw.Span,centers,optics!,tail.Pixels);
                        Array.Clear(centers);
                    }
                    bool more=!stop.IsCancellationRequested && (trial!=null
                        ? trial.Record(raw.Span,modelPixels,reading,picked,number,resolution!,slots?.Published ?? mailbox.Published)
                        : tail.Record(reading,details!.Value,optics!,switching || measurePixels ? captured : mailbox.Published,picked));
                    if(!more && switching && tail.Done && !stop.IsCancellationRequested)
                    {
                        if(slots==null)
                        {
                            tail=tail.NextTransfer(stop);
                            resolution=tail.Resolution;
                            Array.Clear(optics!.Buffer);
                            optics=new Optics(true,true);
                            slots=link!;
                            slots.Request();
                            Array.Clear(sourcePixels);
                            stage="capture";
                            timeout.CancelAfter(6500);
                            continue;
                        }
                        comparisonRoot!.FinishTransfer(tail);
                        Console.WriteLine("TRANSFER complete");
                    }
                    if(!more && switching && !tail.Done && slots!=null)
                        comparisonRoot!.TransferStopped(tail);
                    if(viewer!=null && !stop.IsCancellationRequested)
                    {
                        viewer.Publish(number,reading,optics!,pixels,centers);
                        Array.Clear(centers);
                    }
                    if(!more)
                    {
                        endCamera.Cancel();
                        break;
                    }
                }
                else if (unprompted!=null)
                {
                    if(unprompted.Near && !direct && !stop.IsCancellationRequested) optics!.Record(reading);
                    if (stop.IsCancellationRequested || !unprompted.Record(reading,trailer,number))
                    {
                        endCamera.Cancel();
                        break;
                    }
                    pattern?.Accepted(unprompted);
                }
                else if (!stop.IsCancellationRequested)
                {
                    if (study!=null || !compare || offline || Stopwatch.GetElapsedTime(firstAt,at).TotalSeconds>=2)
                        optics?.Record(reading);
                    study?.Record(reading,Stopwatch.GetTimestamp(),optics?.Buffer,details,number);
                    if (stats.Record(reading,ms) && !camera.IsCompleted)
                    {
                        if(compare) SamplePreview(pixels,preview,height);
                        display?.Post(compare ? preview : pixels,reading);
                    }
                }
                stage="capture";
                timeout.CancelAfter(6500);
            }
            // The last reply has drained. Camera shutdown owns its deadlines,
            // and must not consume the in-flight inference budget.
            if(personal?.Telemetry!=null)
            {
                token.ThrowIfCancellationRequested();
                timeout.CancelAfter(Timeout.Infinite);
            }
            if(trace!=null) stage="source";
            await camera;
            token.ThrowIfCancellationRequested();
            stage="model close";
            if(rates && personal?.Telemetry==null)
            {
                acquire.Report("pickupMs"); prepare.Report("beforeModelMs");
                finish.Report("afterModelMs"); cadence.Report("resultSpacingMs");
                if(personal!=null) inference.Report("inferenceMs");
                Console.WriteLine($"MEMORY modelPeakMiB={Camera.Program.PeakMiB(child):F1} managerPeakMiB={host.PeakWorkingSet64/1048576d:F1}");
            }
            timeout.CancelAfter(5000);
            await CloseModel(token);
            if(generated!=null) generated.Acknowledged=true;
            if (pattern!=null) pattern.Acknowledged=true;
            if (passive || tail!=null) return;
            if (compare)
            {
                stats.Report(true);
                double span=Stopwatch.GetElapsedTime(firstAt,previous).TotalSeconds;
                Console.WriteLine(FormattableString.Invariant($"COMPARE height={height} zoom={zoom} span={span:F3} resultHz={(span>0?(stats.Total-1)/span:0):F2}"));
            }
            if (optics!=null && (testStop==null || !rates)) optics.Report(offline);
            else if (study==null) stats.Report();
            else Console.WriteLine($"EYE_OBS calls={stats.Total} fresh={stats.Fresh} found={stats.Found}");
            if (!stop.IsCancellationRequested && stats.Fresh<3) throw new InvalidDataException("no fresh observation");
            if (offline && testStop==null && study?.Stream is {} stream)
            {
                if (stream.Rows!=stats.Total || stream.Attempts.Count!=0)
                    throw new InvalidDataException("unexpected pattern comparison");
                Console.WriteLine($"PASS Q empty model replies rows={stream.Rows} attempts=0");
                study.Report(false);
            }
            if (offline) Console.WriteLine("PASS adapter fixtures, rotated RGB pattern, official VIDEO, empty results");
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested && stage=="startup")
        {
            Console.WriteLine("STOP requested");
        }
        catch(Exception failure)
        {
            if(trace==null) Console.WriteLine("FAILED_STAGE "+stage);
            else
            {
                preservingFailure=true;
                trace.Fail(stage switch
                {
                    "source"=>JointStage.Source,
                    "startup" or "inference" or "model close"=>JointStage.Model,
                    _=>JointStage.Session
                },failure);
                // An upstream error must not skip a healthy model's DONE.
                // Never send a second request into an incomplete reply.
                endCamera.Cancel();
                if(modelIdle && !modelClosing && !child.Exited)
                {
                    using var closeTimeout=new CancellationTokenSource(5000);
                    try { await CloseModel(closeTimeout.Token); }
                    catch(Exception close) { trace.Fail(JointStage.Shutdown,close); }
                }
            }
            throw;
        }
        finally
        {
            endCamera.Cancel();
            mailbox.Close();
            display?.Clear();
            Array.Clear(sourcePixels);
            if(uhd) Array.Clear(modelPixels);
            rotation?.Clear();
            Array.Clear(preview);
            Array.Clear(request);
            Array.Clear(reply);
            Array.Clear(trailer);
            Array.Clear(centers);
            viewer?.Close();
            if (optics!=null) Array.Clear(optics.Buffer);
            pipe.Dispose();
            try
            {
                if (camera!=null) await camera;
            }
            catch(Exception secondary) when(preservingFailure) { trace!.Fail(JointStage.Source,secondary); }
            finally
            {
                var timer=Stopwatch.StartNew();
                if (ack)
                    while(!child.Exited && timer.ElapsedMilliseconds<1800) await Task.Delay(10);
                bool forced=!child.Exited;
                child.CloseJob();
                while(!child.Exited && timer.ElapsedMilliseconds<5000) await Task.Delay(10);
                if (!child.Exited) throw new InvalidDataException("unverified model exit");
                if(compare && personal?.Telemetry==null) Console.WriteLine($"LOAD modelCpuMs={Camera.Program.CpuTime(child):F0} managerCpuMs={(host.TotalProcessorTime-initialCpu).TotalMilliseconds:F0} elapsedMs={Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0}");
                Console.WriteLine($"MODEL_EXIT pid={child.Pid} ack={ack} forced={forced} code={child.ExitCode}");
                if (ack && (forced || child.ExitCode!=0) || tail!=null && !ack && !stop.IsCancellationRequested && stage=="model close" ||
                    personal?.Telemetry!=null && !ack && !preservingFailure)
                    throw new InvalidDataException("model exit");
                if (testStop!=null && (!ack || !testStop.IsCancellationRequested))
                    throw new InvalidDataException("early stop handshake");
            }
        }
    }

    // Internal only. No new hardware command or change to existing viewers.
    internal static Task ObservePersonal(string runtime,string work,PersonalIngress ingress,CancellationToken stop) =>
        Observe(runtime,work,null,stop,optics:new Optics(true,true),comparison:1080,fps:60,
            tail:ingress.Preview,personal:ingress);

    internal static Task TestJointWorker(string runtime,string work,PersonalIngress ingress,
        IJointFixture fixture,CancellationToken stop) =>
        Observe(runtime,work,null,stop,optics:new Optics(true,true),comparison:1080,fps:60,
            tail:ingress.Preview,personal:ingress,jointFixture:fixture??throw new ArgumentNullException(nameof(fixture)));

    internal static Task TestPersonalPipeline(string runtime,string work,PersonalIngress ingress,CancellationToken stop) =>
        Observe(runtime,work,null,stop,optics:new Optics(true,true),comparison:1080,fps:60,
            tail:ingress.Preview,personal:ingress,nativePattern:true);

    internal static Task TestPersonalWorker(string runtime,string work,PersonalIngress ingress,
        PersonalPattern generated,CancellationToken stop) =>
        Observe(runtime,work,null,stop,optics:new Optics(true,true),comparison:1080,fps:60,
            tail:ingress.Preview,personal:ingress,generated:generated??throw new ArgumentNullException(nameof(generated)));

    private static int Compare(string[] args)
    {
        string mode=args[0],runtime=args[1],work=args[2];
        bool offline=mode is "compare-offline" or "rates-offline", zoom=mode=="zoom-view";
        bool rates=mode.StartsWith("rates-",StringComparison.Ordinal);
        if(rates && mode!="rates-view")
        {
            Camera.Program.Capture(offline ? "PatternProbe" : "RateProbe",0).GetAwaiter().GetResult();
            if(!offline) { Console.WriteLine("PASS rates-probe"); return 0; }
        }
        if(mode=="zoom-return")
        {
            Camera.Program.Capture("ZoomReturn",1,new Frames(1080),default,work,true).GetAwaiter().GetResult();
            return 0;
        }
        int phase=0;
        foreach(int height in rates ? new[]{1080,1080,1080} : zoom ? new[]{1080,1080} : new[]{720,1080,2160})
        {
            phase++;
            bool adjusted=zoom && phase==2;
            int fps=rates ? 30<<(phase-1) : 0;
            Console.WriteLine($"TRIAL height={height} offline={offline} zoom={adjusted} fps={(rates ? fps : 30)}");
            var metrics=new Optics(true,rates);
            Task Run(DisplaySlot? display,CancellationToken stop) =>
                Task.Run(()=>Observe(runtime,work,display,stop,optics:metrics,comparison:height,zoom:adjusted,fps:fps));
            if(offline)
            {
                Reading.Test(); Optics.Test();
                if(!MonitorWindow.Run(async (slot,token)=>{
                    var source=new byte[height*16/9*height*4];
                    Array.Fill(source,(byte)128);
                    var small=new byte[640*360*4];
                    SamplePreview(source,small,height);
                    if(small.Any(b=>b!=128)) throw new InvalidDataException("preview size");
                    for(int i=0;i<8;i++)
                    {
                        slot.Post(small,new Reading(Stopwatch.GetTimestamp(),false,[]));
                        await Task.Delay(25,token);
                    }
                    await Task.Delay(320,token);
                },true,"离线绘制",pattern:true)) throw new InvalidDataException("preview stopped");
                Console.WriteLine("PASS WPF trial draw and clear");
                Run(null,default).GetAwaiter().GetResult();
            }
            else if(!MonitorWindow.Run(Run,true,rates ? $"帧率对照  {phase} / 3    1080p  {fps} FPS" :
                zoom ? (adjusted ? "1080p  临时变焦，结束后恢复" : "1080p  当前取景") : $"分辨率对照  {phase} / 3    {height}p"))
            {
                Console.WriteLine("STOP comparison");
                return 0;
            }
        }
        Console.WriteLine(offline ? "PASS offline" : "PASS "+mode);
        return 0;
    }

    private static int ObserveUnprompted(string runtime,string work,bool near=false)
    {
        string path=Path.Combine(work,"observation-summary.txt");
        if (File.Exists(path) || !Environment.UserInteractive) return 64;
        var optics=new Optics(true,true);
        var result=UnpromptedWindow.Run((session,stop)=>Task.Run(()=>Observe(runtime,work,null,stop,
            optics:optics,comparison:1080,fps:60,unprompted:session),stop),near);
        if (result==null)
        {
            Console.WriteLine("STOP observation discarded");
            return 0;
        }
        if(near) result+=Environment.NewLine+$"ORIENTATION raw clockwise={VideoRotation.NearClockwise} mirror=False"+Environment.NewLine+optics.NearSummary();
        using (var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using (var writer=new StreamWriter(file)) writer.WriteLine(result);
        Console.WriteLine("PASS observation complete");
        return 0;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if(args is ["--tail-motion-offline"]) return TailMotionTests.Check();
            if(args is ["--uhd-transfer-offline",var benchRuntime,var benchWork] && BitConverter.IsLittleEndian)
                return UhdTrial.Run((trial,token)=>Observe(benchRuntime,benchWork,null,token,
                    optics:new Optics(true,true),comparison:1080,fps:60,tail:new TailFraming(true,scale:2),trial:trial));
            if(args is ["--tail-pixels-pattern" or "tail-pixels-view" or "--tail-cues-pattern" or "tail-cues-view" or "--tail-lamps-pattern" or "tail-lamps-view" or "--tail-trio-pattern" or "tail-trio-view",var pixelRuntime,var pixelWork] && BitConverter.IsLittleEndian)
                return TailWindow.Run(args[0].StartsWith("--",StringComparison.Ordinal),false,pixelWork,(tail,token)=>Task.Run(()=>
                    Observe(pixelRuntime,pixelWork,null,token,optics:new Optics(true,true),
                        comparison:1080,fps:60,tail:tail),token),pixels:true,cued:args[0].Contains("-cues-"),
                    lamps:args[0].Contains("-lamps-") || args[0].Contains("-trio-"),trio:args[0].Contains("-trio-"));
            if(args is ["--tail-transfer-pattern" or "tail-transfer-view",var transferRuntime,var transferWork] && BitConverter.IsLittleEndian)
                return TailWindow.Run(args[0]=="--tail-transfer-pattern",false,transferWork,(tail,token)=>Task.Run(()=>
                    Observe(transferRuntime,transferWork,null,token,optics:new Optics(true,true),
                        comparison:1080,fps:60,tail:tail),token),transfer:true);
            if(args is ["--tail-resolution-pattern" or "tail-resolution-view",var resolutionRuntime,var resolutionWork] && BitConverter.IsLittleEndian)
                return TailWindow.Run(args[0]=="--tail-resolution-pattern",false,resolutionWork,(tail,token)=>Task.Run(()=>
                    tail.Compare((part,ct)=>Observe(resolutionRuntime,resolutionWork,null,ct,optics:new Optics(true,true),
                        comparison:1080,fps:60,tail:part),token),token),true);
            if(args is ["--tail-pattern" or "tail-view" or "--tail-eyes-pattern" or "tail-eyes-view",var tailRuntime,var tailWork] && BitConverter.IsLittleEndian)
                return TailWindow.Run(args[0].StartsWith("--",StringComparison.Ordinal),args[0].Contains("-eyes-"),tailWork,(tail,token)=>Task.Run(()=>
                    Observe(tailRuntime,tailWork,null,token,optics:new Optics(true,true),comparison:1080,fps:60,tail:tail),token));
            if (args is ["--unprompted-offline"] && BitConverter.IsLittleEndian) return UnpromptedTests.Run();
            if (args is ["--near-offline"] && BitConverter.IsLittleEndian) return UnpromptedTests.Near();
            if (args is ["--official-pipeline",var directRuntime,var directWork] && BitConverter.IsLittleEndian)
                return UnpromptedPattern.Run((pattern,session,stop)=>Task.Run(()=>Observe(directRuntime,directWork,null,stop,
                    comparison:1080,fps:60,unprompted:session,pattern:pattern),stop),true,direct:true);
            if (args is ["--unprompted-model" or "--unprompted-pipeline" or "--near-pipeline",var runtime,var work] && BitConverter.IsLittleEndian)
                return UnpromptedPattern.Run((pattern,session,stop)=>Task.Run(()=>Observe(runtime,work,null,stop,
                    optics:new Optics(true,true),comparison:1080,fps:60,unprompted:session,pattern:pattern),stop),
                    args[0]!="--unprompted-model",near:args[0]=="--near-pipeline");
            if (args.Length!=3 || !BitConverter.IsLittleEndian) return 64;
            if (args[0] is "official-view" or "simple-view" or "left-view" or "right-view" or "hold-view" && Environment.UserInteractive)
            {
                if(args[0]=="simple-view") Console.WriteLine("SIMPLE A1 A2 A3 A4");
                var study=args[0] switch {
                    "hold-view"=>ScoreStudy.Hold,
                    "left-view"=>ScoreStudy.Left,"right-view"=>ScoreStudy.Right,_=>ScoreStudy.Simple };
                if(study==ScoreStudy.Left) Console.WriteLine("LEFT A4 L1 L2 L3");
                if(study==ScoreStudy.Right) Console.WriteLine("RIGHT L3 R1 R2");
                if(study==ScoreStudy.Hold) Console.WriteLine("HOLD B1 B2 B3");
                return OfficialScores.Run((session,stop)=>Task.Run(()=>Observe(args[1],args[2],null,stop,
                    comparison:1080,fps:60,unprompted:session),stop),args[0]=="official-view"?null:args[2],study);
            }
            if (args[0]=="lights-view" && Environment.UserInteractive)
                return LightsWindow.Run(args[2],(session,stop)=>Task.Run(()=>Observe(args[1],args[2],null,stop,
                    optics:new Optics(true,true),comparison:1080,fps:60,unprompted:session),stop));
            if (args[0]=="unprompted-view") return ObserveUnprompted(args[1],args[2]);
            if (args[0]=="near-view") return ObserveUnprompted(args[1],args[2],true);
            if (args[0] is "eyeguide-offline" or "eyeguide-view")
                return ReplayGuide.Run(args[1],args[2],args[0]=="eyeguide-offline");
            bool continuous=args[0] is "eyecompare-offline" or "eyecompare-view";
            bool compareMethods=continuous || args[0] is "eyeparallel-offline" or "eyeparallel-view";
            if(compareMethods || args[0] is "eyemotion-offline" or "eyemotion-view" or "eyejoint-offline" or "eyejoint-view")
            {
                bool joint=compareMethods || args[0].StartsWith("eyejoint-",StringComparison.Ordinal);
                Task Run(DisplaySlot? slot,EyeStudy study,CancellationToken token,CancellationTokenSource? early=null)=>
                    Task.Run(()=>Observe(args[1],args[2],slot,token,study,early,new Optics(true,true),1080,fps:60));
                if(args[0] is "eyemotion-offline" or "eyejoint-offline" or "eyeparallel-offline" or "eyecompare-offline")
                {
                    Reading.Test(); Optics.Test(); EyeStudy.Test(); EyeMotion.Test(); EyeWindow.Test(true,joint);
                    if(joint) JointStudy.Test();
                    if(compareMethods)
                    {
                        ParallelStudy.Test();
                        PreparationTests.Run();
                        BlinkReferenceTests.Run();
                        RightComparisonTests.Run();
                        if (continuous) StreamComparisonTests.Run();
                    }
                    using var early=new CancellationTokenSource();
                    Run(null,new EyeStudy(true,joint,compareMethods,continuous:continuous),early.Token,early).GetAwaiter().GetResult();
                    Console.WriteLine("PASS 1080p60 stop with pending inference");
                    Run(null,continuous ? StreamComparisonTests.NoFaceGuide() :
                        new EyeStudy(true,joint,compareMethods),default).GetAwaiter().GetResult();
                    Console.WriteLine("PASS offline");
                    return 0;
                }
                bool completed=EyeWindow.Run((slot,study,stop)=>Run(slot,study,stop),true,joint,compareMethods,continuous);
                Console.WriteLine(completed ? "PASS guide finished" : "STOP guide incomplete");
                return 0;
            }
            if (args[0] is "compare-offline" or "compare-view" or "zoom-view" or "zoom-return" or
                "rates-offline" or "rates-probe" or "rates-view")
                return Compare(args);
            if (
                args[0] is not ("offline" or "view" or "eyes-offline" or "eyes-view" or "optics-offline" or "optics-view")) return 64;
            var optics=args[0].StartsWith("optics-",StringComparison.Ordinal) ? new Optics() : null;
            if (args[0] is "offline" or "eyes-offline" or "optics-offline")
            {
                Reading.Test();
                if(optics!=null) Optics.Test();
                if (args[0]=="eyes-offline")
                {
                    EyeStudy.Test();
                    EyeWindow.Test();
                    using var early=new CancellationTokenSource();
                    Task.Run(()=>Observe(args[1],args[2],null,early.Token,new EyeStudy(),early)).GetAwaiter().GetResult();
                    Console.WriteLine("PASS stop during inference and normal model close");
                }
                Task.Run(()=>Observe(args[1],args[2],null,default,optics:optics)).GetAwaiter().GetResult();
            }
            else if (args[0]=="eyes-view")
            {
                bool complete=EyeWindow.Run((slot,study,stop)=>Task.Run(()=>Observe(args[1],args[2],slot,stop,study)));
                Console.WriteLine(complete ? "PASS guide finished" : "STOP guide incomplete");
                return 0;
            }
            else if (!MonitorWindow.Run((slot,stop)=>Task.Run(()=>Observe(args[1],args[2],slot,stop,optics:optics)), optics!=null))
            {
                Console.WriteLine("STOP view");
                return 0;
            }
            Console.WriteLine("PASS "+(args[0].EndsWith("offline",StringComparison.Ordinal) ? "offline" : args[0]));
            return 0;
        }
        catch (Exception ex)
        {
            var detail=ex is InvalidDataException || ex.GetType().Name=="CaptureError" ? ex.Message : $"hr=0x{ex.HResult:X8}";
            Console.WriteLine($"FAIL {ex.GetType().Name} {detail}");
            return 1;
        }
    }
}
