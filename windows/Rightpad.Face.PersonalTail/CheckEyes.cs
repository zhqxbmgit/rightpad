extern alias capture;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.Natural;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;
using static Rightpad.Face.PersonalWindow.WindowChecks;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static int CheckEyes(bool synthetic,string folder,bool location=false,bool tracking=false)
    {
        string package=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        string task=Path.GetFullPath(Path.Combine(package,"..",".."));
        string evidence=Path.Combine(task,"evidence");
        string runtime=Path.Combine(task,"candidate","natural","runtime");
        string mode=tracking?"tracking":location?"location":"check";
        if(package.StartsWith(@"\\",StringComparison.Ordinal) ||
            package!=Path.Combine(task,"candidate","personal-preview") ||
            folder!=Path.Combine(evidence,mode+(synthetic?"-pattern":"-once")) ||
            !Directory.Exists(folder) || Directory.EnumerateFileSystemEntries(folder).Any() ||
            !File.Exists(Path.Combine(package,"TinyVideo.exe")) || !File.Exists(Path.Combine(runtime,"natural.py"))) return 64;
        if(synthetic)
        {
            if(tracking)
            {
                TestTracking(folder);
                CheckPipeline(runtime,folder,tracking:true);
                Console.WriteLine("PASS P3j pattern only");
                return 0;
            }
            if(location)
            {
                TestLocation(folder);
                CheckPipeline(runtime,folder,location:true);
                Console.WriteLine("PASS P3h pattern only");
                return 0;
            }
            foreach(var end in new[]{"complete","focus","fault","short"}) CheckTiming(folder,end);
            CheckPipeline(runtime,folder);
            Console.WriteLine("PASS P3f pattern only");
            return 0;
        }
        if(!Environment.UserInteractive || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !File.Exists(Path.Combine(evidence,mode+"-ready.json"))) return 64;
        using var once=new FileStream(Path.Combine(folder,"used"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        var link=TailLink.Check(runtime,folder,false,location,tracking);
        var window=ShowOnce(link);
        if(!window.PreviewStarted)
        {
            Console.WriteLine("STOP check not started");
            return 0;
        }
        Need(window.PreviewReleased && window.Stopped && window.Raster.Source==null && window.SavedSummary==null &&
            window.CueCount==0 && link.Count==0 && link.StartTime==0,"check release");
        if(window.CheckSummary==null)
        {
            Console.WriteLine($"STOP check no summary lost={link.Lost}");
            return 0;
        }
        Console.WriteLine(window.CheckSummary);
        Console.WriteLine(tracking?"PASS P3j tracking released":location?"PASS P3h location released":"PASS P3f joint check released");
        return 0;
    }

    private static void CheckPipeline(string runtime,string work,bool guided=false,bool location=false,bool tracking=false)
    {
        var link=guided?TailLink.GuidedSession(runtime,work,true):TailLink.Check(runtime,work,true,location,tracking);
        var w=new ObservationWindow(null,true,link);
        try
        {
            Click(w,w.Go);
            var timer=Stopwatch.StartNew();
            while(!w.Stopped && timer.ElapsedMilliseconds<40000)
            {
                Thread.Sleep(24);
                w.TailTick();
                if(guided && w.State==PageState.Preview && w.Go.IsEnabled) Click(w,w.Go);
                Drain();
            }
            link.Completion.GetAwaiter().GetResult();
            if(tracking)
            {
                Need(w.PreviewReleased && w.Stopped && w.CheckSummary?.StartsWith("TRACKING status=opening ")==true &&
                    w.State==PageState.Result && w.Raster.Source==null && w.SavedSummary==null &&
                    w.LocationPrompts==0 && w.CueCount==0 && link.Count==0,"empty tracking check");
                Console.WriteLine("PASS tracking native 4K shared CPU no opening, no prompts, aggregate only");
                return;
            }
            if(location)
            {
                Need(w.PreviewReleased && w.Stopped && w.CheckSummary?.StartsWith("LOCATION status=opening prompts=0 ")==true &&
                    w.State==PageState.Result && w.Raster.Source==null && w.SavedSummary==null &&
                    w.LocationPrompts==0 && w.CueCount==0 && link.Count==0,"empty location check");
                Console.WriteLine("PASS native 4K pattern, shared, CPU, no opening, no prompts, aggregate only");
                return;
            }
            if(guided)
            {
                Need(timer.ElapsedMilliseconds>=OpeningSummary.LimitMs && w.Message.Text.Contains("未开始计时") &&
                    w.OpeningResult is { Ready:false,Total:>0,Usable:0,Best:0 } stats && stats.NoFace==stats.Total,
                    "bounded no-face wait and classification");
                Capture(w,work,"opening-no-face");
                Console.WriteLine("PASS opening native timeout 15000 ms all missing");
            }
            Need(w.PreviewReleased && w.Stopped && link.Lost && w.CheckSummary==null && w.SavedSummary==null &&
                w.State==PageState.Result && w.Raster.Source==null && w.CueCount==0 && link.Count==0,"empty pipeline");
            Console.WriteLine("PASS native 4K pattern, shared, CPU, no face, no summary, clean release");
        }
        finally
        {
            link.Stop();
            link.Completion.GetAwaiter().GetResult();
            Drain();
            w.Close();
        }
    }

    private static void CheckTiming(string folder,string end)
    {
        var done=new TaskCompletionSource();
        long now=Stopwatch.GetTimestamp();
        N.PersonalIngress? ingress=null;
        var link=TailLink.CheckFixture((source,token)=>{ingress=source;return done.Task;},()=>now);
        var w=new ObservationWindow(null,true,link);
        Need(ingress==null && w.Stopped && w.State==PageState.Home,"await click");
        if(end=="complete") Capture(w,folder,"home");
        Click(w,w.Go);
        Need(link.StartTime==0 && w.State==PageState.Running && w.Raster.Source==null,"warmup");
        byte[] hd=new byte[1920*1080*4],preview=new byte[640*360*4];
        now=Stopwatch.GetTimestamp();
        ingress!.Preview.Measuring(now,-22,hd,preview);
        now=Stopwatch.GetTimestamp();
        w.TailTick();
        long origin=link.StartTime;
        Need(origin!=0 && link.Count==0 && w.Raster.Source==null,"first excluded");
        var profile=new N.TailMotion.Profile(default,default,default,7);
        var left=new N.MeasuredEye(new(2300,1200,260),17,profile,110,30,12);
        var right=new N.MeasuredEye(new(1500,900,240),16,profile,120,28,14);
        var joint=new N.JointReading(12,20,new(130,7,-1,9),new(120,5,8,7));
        for(int i=1;i<=1000;i++)
        {
            now=origin+Clock.T(i*20);
            long at=now-Clock.T(10);
            var r=i==100?right with { Band=null }:
                i==200?right with { Regions=profile with { Mask=3 } }:right;
            if(end!="short" || i>35)
            {
                var frame=new N.PersonalReading(end=="short"?i-35:i,i+1,at,at+Clock.T(5),15,20,left,r,joint);
                Need(link.RepeatMeasurement(frame),"fixture delivery");
            }
            w.TailTick();
            if(i==500 && end=="complete") Capture(w,folder,"running");
            if(i==550 && end=="focus") { w.LoseFocus();break; }
        }
        Need(link.Count==0 && w.CueCount==0 && w.CheckSummary==null && !w.Stopped,"no rows or early summary");
        if(end=="fault") done.SetException(new IOException("generated exit failure"));
        else done.SetResult();
        Drain();
        Need(w.Stopped && w.CueCount==0 && w.PreviewReleased==(end!="fault"),"check stopped");
        if(end=="complete")
        {
            Need(w.CheckSummary!=null && w.CheckSummary.Contains("results=1000") &&
                w.CheckSummary.Contains("freshBlinkBand=999 freshAllCommon2plus=999 freshAll3=998") &&
                w.CheckSummary.Contains("signed3=1000 nonnegative3=0"),"joint coverage");
            Capture(w,folder,"complete");
        }
        else Need(w.CheckSummary==null,"incomplete check");
        w.Close();
        Console.WriteLine($"PASS check {end} rows=0 cues=0 summary={w.CheckSummary!=null}");
    }
}
