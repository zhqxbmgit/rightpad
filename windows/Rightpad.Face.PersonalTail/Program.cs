extern alias capture;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using Rightpad.Face.PersonalWindow;
using Rightpad.Face.Natural;
using N=capture::Rightpad.Face.Natural;
using Camera=capture::Rightpad.Face.Camera;
using static Rightpad.Face.PersonalWindow.WindowChecks;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static void Need(bool pass,string text)
    {
        if(!pass) throw new InvalidDataException("personal Tail "+text);
    }
    private static void Reject(Action action,string text)
    {
        try { action(); }
        catch(InvalidDataException) { return; }
        throw new InvalidDataException("Accepted "+text);
    }
    private static void Long(byte[] bytes,int offset,long value)=>BitConverter.TryWriteBytes(bytes.AsSpan(offset),value);
    private static void Double(byte[] bytes,int index,double value)=>BitConverter.TryWriteBytes(bytes.AsSpan(8*index),value);
    private static void Int(byte[] bytes,int offset,int value)=>BitConverter.TryWriteBytes(bytes.AsSpan(offset),value);

    // Construct replies for the actual decoders. No Python process, camera,
    // landmark data, model package, sample import or live runtime parameters.
    private static (byte[] Reply,byte[] Joint,byte[] Centers,N.Optics Optics) Reply(long number,long at,byte[] proof)
    {
        var reply=new byte[112];
        var joint=new byte[N.JointReading.Bytes];
        var centers=new byte[N.TailEyeFeed.Bytes];
        foreach(var packet in new[]{reply,joint,centers}) { Long(packet,0,number);Long(packet,8,at); }
        Long(reply,16,at); Long(reply,24,Stopwatch.GetTimestamp());
        Int(reply,32,1); Int(reply,36,1);
        Double(reply,5,.16);Double(reply,6,.57);
        for(int i=7;i<=9;i++) Double(reply,i,-1);
        proof.CopyTo(reply,80);
        double[] values=[.17,.52,122,7,-1,9,140,8,-4096,6];
        for(int i=0;i<values.Length;i++) Double(joint,i+2,values[i]);
        Int(centers,16,1120);Int(centers,20,540);Int(centers,24,800);Int(centers,28,540);
        var optics=new N.Optics(true,true);
        double[] measures=[40,50,30,30,25,25,20,122,-1,-1,121,44,12,13,140,-1,-1,97,34,15,14,2,4];
        for(int i=0;i<measures.Length;i++) Double(optics.Buffer,i,measures[i]);
        return (reply,joint,centers,optics);
    }

    private static N.PersonalReading Native(string dir)
    {
        using var slots=new N.UhdSlots();
        var raster=new byte[N.UhdSlots.Bytes];
        var small=new byte[1920*1080*4];
        var preview=new byte[640*360*4];
        var rotation=new Camera.VideoRotation(1920,1080);
        var ingressSlot=new TaskCompletionSource();
        N.PersonalIngress? assigned=null;
        var source=TailLink.Constructed((s,token)=>{assigned=s;return ingressSlot.Task;},Stopwatch.GetTimestamp);
        var w=new ObservationWindow(null,true,source);
        Need(assigned==null && source.Count==0,"no implicit start");
        Click(w,w.Go);
        var ing=assigned!;
        Need(ing!=null && !w.Go.IsEnabled && !ing.Preview.Confirm(Stopwatch.GetTimestamp()),"preview gate");
        N.TailPixelTests.Paint(raster,2217,1201,244,22,.20,122);
        N.TailPixelTests.Paint(raster,1623,961,280,22,.09,93);
        void Preview()
        {
            slots.PublishFixture(raster,Stopwatch.GetTimestamp());
            Need(slots.Take(out var raw,out var time),"take preview");
            using var lease=new N.UhdLease(slots,time);
            N.TailResolution.Reduce(raw,small);
            Need(!ing!.Preview.Measuring(time,-22,rotation.Apply(small,-22),preview),"preview excluded");
            w.TailTick();
        }
        Preview();
        Need(w.Go.IsEnabled && w.Raster.Source!=null && source.Count==0,"preview handoff");
        Capture(w,dir,"native-fixture");
        Preview();
        Click(w,w.Go);
        Need(w.State==PageState.Running && w.Raster.Source==null && source.StartTime!=0,"confirmation");
        // Skip one sensor frame before acquiring. A newer slot can also be
        // published while this one is held, without changing the held number.
        slots.PublishFixture(raster,Stopwatch.GetTimestamp());
        long at=Stopwatch.GetTimestamp();
        slots.PublishFixture(raster,at);
        Need(slots.Take(out var held,out var actual) && actual==at,"slot");
        N.PersonalReading template;
        using(var lease=new N.UhdLease(slots,at))
        {
            N.TailResolution.Reduce(held,small);
            var upright=rotation.Apply(small,-22);
            Need(ing!.Preview.Measuring(at,-22,upright,preview),"measure after confirmation");
            byte[] digest=SHA256.HashData(upright);
            var (packet,joint,centers,optics)=Reply(1,at,digest);
            var r=N.Reading.Decode(packet,1,at,digest,out _);
            var j=N.JointReading.Decode(joint,1,at,true);
            Reject(()=>N.Reading.Decode(packet,2,at,digest,out _),"wrong request");
            Reject(()=>N.Reading.Decode(packet,1,at,new byte[32],out _),"wrong digest");
            Reject(()=>N.JointReading.Decode(joint,1,at+1,true),"wrong joint");
            bool Accept(int angle=-22) => ing.Accept(slots,1,r,j,angle,held.Span,centers,optics,default);
            Reject(()=>Accept(22),"opposite rotation");
            Reject(()=>ing.Accept(slots,1,r,j,-22,raster,centers,optics,default),"foreign raster");
            Long(centers,8,at-1);
            Reject(()=>Accept(),"centers");
            Long(centers,8,at);
            Int(centers,16,700);
            Reject(()=>Accept(),"swapped eyes");
            Int(centers,16,1120);
            Reject(()=>ing.Accept(slots,1,r with {Found=false},j,-22,held.Span,centers,optics,default),"lost face");
            Need(!ing.Accept(slots,1,r,j,-22,held.Span,centers,optics,new CancellationToken(true)) &&
                source.Count==0,"cancelled before result");
            Need(Accept(),"first paired sample");
            slots.PublishFixture(raster,Stopwatch.GetTimestamp());
            Need(slots.HeldNumber(at,held.Span)==4 && slots.Published==5,"sensor advance");
            Reject(()=>Accept(),"duplicate");
            var entry=source.LatestFixture;
            var f=entry.Frame;
            Need(entry.Capture==4 && f.Seq==1 && f.Left.Score==16 && Math.Abs(f.Right.Score!.Value-57)<.001 &&
                f.At==at-source.StartTime && f.At<=f.Measured && f.Measured<=f.Received &&
                entry.L.B==-1 && entry.R.B==null && entry.L.Squint==17 && entry.R.Squint==52,
                "measurement units or signed gaps");
            Need(f.Left.WidthPx==244 && f.Right.WidthPx==280 && f.Left.BandPct is >16 and <26 &&
                f.Right.BandPct is >6 and <14 && f.Left.Regions!=null && f.Right.Regions!=null,
                $"native profiles, capture to measurement {Clock.Ms(f.Measured-f.At):F2}ms");
            Need(Math.Abs(entry.L.NativeX-2217)<2 && Math.Abs(entry.R.NativeY-961)<2,"mapped sites");
            Console.WriteLine($"PASS native 3840x2160 -> 1920x1080 -22deg, ticket 4/1, bands {f.Left.BandPct:F2} {f.Right.BandPct:F2}, masks {f.Left.Regions?.Mask} {f.Right.Regions?.Mask}");
            N.MeasuredEye Measured(EyeData data,LocalEvidence more)
            {
                var p=data.Regions!.Value;
                static N.TailMotion.Edges Edge(TailMotion.Edges e)=>new(e.Top,e.Bottom);
                var profile=new N.TailMotion.Profile(Edge(p.Inner),Edge(p.Center),Edge(p.Outer),p.Mask);
                return new(new(more.NativeX,more.NativeY,data.WidthPx!.Value),data.BandPct,profile,
                    more.Luma,more.Contrast,more.Sharpness);
            }
            template=new(1,4,at,at,16,57,Measured(f.Left,entry.L),Measured(f.Right,entry.R),j);
            Need(entry.Compared==new Replay().Step(f),"same original algorithms");
        }
        Click(w,w.Go);
        Need(!w.Stopped && w.State!=PageState.Review,"await release");
        ingressSlot.SetResult();
        Drain();
        Need(w.Stopped && source.Count==0 && !source.RepeatMeasurement(template),"late arrival after stop");
        w.Close();
        rotation.Clear();
        Array.Clear(raster);Array.Clear(small);Array.Clear(preview);
        Console.WriteLine("PASS invalid proof, stale ticket, orientation, swapped sides, lost face, duplicate, release barrier");
        return template;
    }

    private static void Drain()
    {
        var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
        dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static void Timeline(string dir,N.PersonalReading template,bool failExit,bool missing=false)
    {
        long now=Stopwatch.GetTimestamp();
        var completion=new TaskCompletionSource();
        N.PersonalIngress? ingress=null;
        var link=TailLink.Constructed((s,t)=>{ingress=s;return completion.Task;},()=>now);
        var w=new ObservationWindow(null,true,link);
        Click(w,w.Go);
        byte[] hd=new byte[1920*1080*4],preview=new byte[640*360*4];
        now=Stopwatch.GetTimestamp();
        ingress!.Preview.Measuring(now,-22,hd,preview);
        w.TailTick();
        now+=Clock.T(250);
        Click(w,w.Go);
        Need(!w.Go.IsEnabled && link.StartTime==0,"stale preview");
        now=Stopwatch.GetTimestamp();
        ingress.Preview.Measuring(now,-22,hd,preview);
        w.TailTick();
        Click(w,w.Go);
        Need(w.State==PageState.Running,"fresh preview");
        for(int i=1;i<=2500;i++)
        {
            long stamp=link.StartTime+Clock.T(i*20-10);
            now=stamp+Clock.T(10);
            var next=template with {At=stamp,Measured=stamp+Clock.T(8),Number=i,Capture=i*2};
            if(missing && i>2494) next=next with {R=next.R with {Band=null}};
            Need(link.RepeatMeasurement(next),"delivery");
            w.TailTick();
            if(i==1050 && !failExit && !missing) Capture(w,dir,"cue-fixture");
        }
        Need(!w.Stopped && w.State!=PageState.Review && w.CueCount==6 && link.Count==2500,"review before ack");
        if(failExit) completion.SetException(new IOException("fake release failure"));
        else completion.SetResult();
        Drain();
        if(missing) Need(w.State==PageState.Result && w.Stopped && link.Count==0,"late missing must discard");
        else if(failExit) Need(w.State==PageState.Error && link.Count==0,"release failure");
        else
        {
            Need(w.State==PageState.Review && link.MeasuredPairs==2500,"ack before review");
            Click(w,w.Uncertain);
            Need(w.Stopped && link.Count==0 && w.State==PageState.Result && w.CueCount==0,"clear after review");
        }
        w.Close();
        Console.WriteLine($"PASS timeline 2500 constructed receipts, six cues, delayed release success={!failExit}, missing tail={missing}");
    }

    private enum Trial { PreviewStop, NoFace, PendingStop }

    private static void Worker(string work,Trial trial)
    {
        string runtime=Path.GetFullPath(Path.Combine(work,"..","..","candidate","natural","runtime"));
        var pattern=new N.PersonalPattern(trial==Trial.PendingStop);
        var link=TailLink.Constructed((ingress,stop)=>Task.Run(()=>
            N.Session.TestPersonalWorker(runtime,work,ingress,pattern,stop)),Stopwatch.GetTimestamp);
        var window=new ObservationWindow(null,true,link);
        Console.WriteLine($"BEGIN {trial} generated-only 3840x2160 -> 1920x1080 -22deg");
        try
        {
            Click(window,window.Go);
            var timer=Stopwatch.StartNew();
            while(!window.Go.IsEnabled && !link.Completion.IsCompleted && timer.ElapsedMilliseconds<24000)
            {
                Thread.Sleep(8);
                window.TailTick();
            }
            if(link.Completion.IsCompleted) link.Completion.GetAwaiter().GetResult();
            Need(window.State==PageState.Preview && window.Go.IsEnabled && window.Raster.Source!=null &&
                link.Count==0 && !pattern.Written.IsCompleted,"generated preview");
            if(trial==Trial.PreviewStop) Click(window,window.Back);
            else
            {
                Click(window,window.Go);
                Need(window.State==PageState.Running && window.Raster.Source==null,"preview clear");
                if(trial==Trial.PendingStop)
                {
                    pattern.Written.WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
                    window.LoseFocus();
                }
            }
            link.Completion.WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();
            window.TailTick();
            timer.Restart();
            while(!window.Stopped && timer.ElapsedMilliseconds<3000)
            {
                Drain();
                if(!window.Stopped) Thread.Sleep(5);
            }
            int expected=trial==Trial.PreviewStop?0:1;
            Need(pattern.Acknowledged && pattern.Released && pattern.Produced==expected+1 &&
                pattern.Written.IsCompleted==(expected==1) && pattern.Replies==expected,"worker release or receipt");
            Need(window.State==PageState.Result && window.Stopped && window.CueCount==0 &&
                window.Raster.Source==null && link.Count==0 && link.LastAt==0 &&
                link.Lost==(trial==Trial.NoFace) && window.Message.Text.Contains("未检测到人脸")==link.Lost &&
                window.Device.Text=="摄像头已关闭" && window.Message.Text.Contains("已丢弃"),"no publication");
            Console.WriteLine($"PASS worker {trial} preview=1 empty={expected} lost={link.Lost} samples=0 cues=0 released=True");
        }
        finally
        {
            link.Stop();
            link.Completion.WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();
            Drain();
            window.Close();
        }
    }

    [STAThread]
    internal static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args is ["--imaging-fixture",var dirV])
        {
            try { return Baseline.Checks(dirV); }
            catch(Exception error) { Console.WriteLine("FAIL imaging fixture "+error);return 1; }
        }
        if(args is ["--imaging-pattern" or "--imaging-proof" or "--imaging-once",var workV])
        {
            bool generated=args[0]=="--imaging-pattern";
            try { return RightWatch(workV,generated,args[0]=="--imaging-proof",true); }
            catch(Exception error)
            {
                Console.WriteLine("FAIL imaging "+(generated?error.ToString():error.GetType().Name));
                return 1;
            }
        }
        if(args.Length>0 && args[0].EndsWith("-once",StringComparison.Ordinal) &&
            AppContext.BaseDirectory.Contains("-face-personal-p3v-",StringComparison.OrdinalIgnoreCase)) return 64;
        if(args is ["--right-pattern" or "--right-proof" or "--right-once",var watchDir])
        {
            bool fixture=args[0]=="--right-pattern";
            try { return RightWatch(watchDir,fixture,args[0]=="--right-proof"); }
            catch(Exception e)
            {
                Console.WriteLine("FAIL right watch "+(fixture?e.ToString():e.GetType().Name));
                return 1;
            }
        }
        if(args.Length>0 && args[0].EndsWith("-once",StringComparison.Ordinal) &&
            AppContext.BaseDirectory.Contains("-face-personal-p3t-",StringComparison.OrdinalIgnoreCase)) return 64;
        if(args is ["--right-fixture",var rightDir])
        {
            try { return RightChecks(rightDir); }
            catch(Exception error) { Console.WriteLine("FAIL right fixture "+error);return 1; }
        }
        if(args is ["--tracking-fixture"])
        {
            try { N.TailEyeTracker.Checks.Run();return 0; }
            catch(Exception e) { Console.WriteLine("FAIL tracking "+e);return 1; }
        }
        if(args is ["--tracking-pattern" or "--tracking-once",var trackDir])
        {
            try { return CheckEyes(args[0]=="--tracking-pattern",trackDir,tracking:true); }
            catch(Exception ex)
            {
                Console.WriteLine("FAIL tracking check "+(args[0]=="--tracking-pattern"?ex.ToString():ex.GetType().Name));
                return 1;
            }
        }
        if(args is ["--location-pattern" or "--location-once",var locationDir])
        {
            try { return CheckEyes(args[0]=="--location-pattern",locationDir,location:true); }
            catch(Exception ex)
            {
                Console.WriteLine("FAIL location "+(args[0]=="--location-pattern"?ex.ToString():ex.GetType().Name));
                return 1;
            }
        }
        if(args is ["--sample-pattern" or "--sample-once",var trialDir])
        {
            try { return SampleSession(args[0]=="--sample-pattern",trialDir); }
            catch(Exception ex)
            {
                Console.WriteLine("FAIL sample "+(args[0]=="--sample-pattern"?ex.ToString():ex.GetType().Name));
                return 1;
            }
        }
        if(args is ["--check-pattern" or "--check-once",var checkDir])
        {
            try { return CheckEyes(args[0]=="--check-pattern",checkDir); }
            catch(Exception ex) { Console.WriteLine("FAIL eye check "+ex);return 1; }
        }
        if(args is ["--preview-pattern" or "--preview-once",var previewDir])
        {
            try { return Preview(args[0]=="--preview-pattern",previewDir); }
            catch(Exception ex) { Console.WriteLine("FAIL preview "+ex);return 1; }
        }
        if(args is not ["--fixture" or "--worker-fixture",var dir] || !Path.IsPathFullyQualified(dir) ||
            dir.StartsWith(@"\\",StringComparison.Ordinal) || Path.GetFullPath(dir)!=dir ||
            !dir.EndsWith(Path.Combine("evidence",args[0]=="--fixture"?"tail":"worker-work"),StringComparison.Ordinal)
            || !Directory.Exists(dir) || Directory.EnumerateFileSystemEntries(dir).Any()) return 64;
        try
        {
            if(args[0]=="--worker-fixture")
            {
                foreach(var trial in Enum.GetValues<Trial>()) Worker(dir,trial);
                Console.WriteLine("PASS P3d local model generated frames only");
                return 0;
            }
            N.UhdSlots.Check();
            N.TailResolution.Check();
            N.TailMotionTests.Check();
            var template=Native(dir);
            Timeline(dir,template,false);
            Timeline(dir,template,true);
            Timeline(dir,template,false,true);
            Console.WriteLine("PASS P3c constructed Tail bridge only");
            return 0;
        }
        catch(Exception e) { Console.WriteLine("FAIL "+e);return 1; }
    }
}
