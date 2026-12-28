extern alias capture;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;
using static Rightpad.Face.Natural.Clock;
using static Rightpad.Face.PersonalWindow.WindowChecks;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static void TestLocation(string dir)
    {
        foreach(string mode in new[]{"quick","position","scale","noReturn","unstable","lost","focus","fault","cancel"})
        {
            long now=Stopwatch.GetTimestamp();
            var done=new TaskCompletionSource();
            N.PersonalIngress? source=null;
            var link=TailLink.CheckFixture((s,token)=>{source=s;return done.Task;},()=>now,location:true);
            var w=new ObservationWindow(null,true,link);
            Need(source==null && w.Stopped && !link.Guided && !w.PreviewStarted && w.State==PageState.Home,"location idle");
            if(mode=="quick") Capture(w,dir,"home");
            Click(w,w.Go);
            now=Stopwatch.GetTimestamp();
            source!.Preview.Measuring(now,-22,new byte[1920*1080*4],new byte[640*360*4]);
            now=Stopwatch.GetTimestamp();
            w.TailTick();
            long confirmed=now;
            var l=new N.MeasuredEye(new(2300,1200,260),17,null,110,30,12);
            var r=new N.MeasuredEye(new(1500,900,240),16,null,120,28,14);
            for(int i=1;i<=5;i++)
            {
                now=confirmed+T(i*20);
                long at=now-T(10);
                Need(i==1?link.MissFixture(i,at):link.RepeatMeasurement(new(i,i*2,at,at+T(5),10,15,l,r,default)),"opening");
                w.TailTick();
                Need((link.StartTime>0)==(i==5) && link.Count==0,"exclude opening");
            }
            long origin=link.StartTime;
            for(int i=1;i<=750;i++)
            {
                now=origin+T(i*20);
                long at=now-T(i==251?25:10); // a pre-cue capture delivered after the first cue
                bool miss=i==280 || mode=="noReturn" && i is >280 and <317 || mode=="lost" && i>280;
                var p=new N.PersonalReading(i+5,(i+5)*2,at,at+T(5),15,20,l,r,default,Box:N.BoxCheck.Inside);
                if(i==100) p=p with { NoSites=true,L=default,R=default,Box=N.BoxCheck.Unavailable };
                if(i==281 && mode=="position") p=p with { R=r with { Site=new(1700,900,240) } };
                if(i==281 && mode=="scale") p=p with { L=l with { Site=new(2300,1200,330) } };
                if(mode=="unstable" && i is >280 and <317) p=p with { R=r with { Band=null } };
                if(i==540) p=p with { L=l with { Band=null }, Box=N.BoxCheck.NearEdge };
                Need(miss?link.MissFixture(i+5,at):link.RepeatMeasurement(p),"location input");
                w.TailTick();
                Need(w.Raster.Source==null && link.Count==0 && w.CueCount==0 && w.CheckSummary==null,"no rows or early report");
                if(i==250 || i==500)
                {
                    Need(w.LocationPrompts==i/250 && w.Cue.Text==(i==250?"轻闭右眼":"轻闭左眼"),"cue order");
                    if(mode=="quick") Capture(w,dir,i==250?"right":"left");
                }
                if(i==400 && mode=="quick") { Need(w.Cue.Text=="自然看屏幕","relax");Capture(w,dir,"relax"); }
                if(i==350 && mode=="focus") { w.LoseFocus();break; }
                if(i==200 && mode=="cancel") { Click(w,w.Go);break; }
                if(mode=="lost" && i==429) break;
            }
            Need(!w.Stopped && w.CheckSummary==null && link.Count==0,"release barrier");
            if(mode=="fault") done.SetException(new IOException("synthetic release failure"));
            else done.SetResult();
            Drain();
            Need(w.Stopped && w.PreviewReleased==(mode!="fault") && w.SavedSummary==null && link.Count==0,"release terminal");
            if(mode is "focus" or "cancel" or "fault") Need(w.CheckSummary==null,"cancelled");
            else
            {
                var summary=w.CheckSummary??throw new InvalidDataException("missing technical report "+mode);
                string Part(string stage)=>summary.Split('\n').Single(line=>line.StartsWith("LOCATE "+stage+" "));
                string right=Part("rightPrompt");
                string reason=mode switch { "position"=>"Position", "scale"=>"Scale", "unstable"=>"Unstable",
                    "noReturn" or "lost"=>"NoReturn", _=>"none" };
                Need(Part("opening").Contains("results=5 noFace=1") && Part("natural").Contains("results=251 noFace=0 noSites=1") &&
                    Part("natural").Contains("firstBlock=NoSites") && right.Contains("firstBlock="+reason+" "),"specific stop "+mode);
                if(mode=="lost")
                {
                    Need(summary.StartsWith("LOCATION status=incomplete prompts=1 ") && w.LocationPrompts==1 &&
                        right.Contains("returned=0 stable=0") && Part("leftPrompt").Contains("results=0 "),"no second cue");
                    Capture(w,dir,"early");
                }
                else
                {
                    Need(summary.StartsWith("LOCATION status=complete prompts=2 ") && w.LocationPrompts==2 &&
                        right.Contains("results=249 ") && right.Contains("returned=1 stable=1") &&
                        Part("leftPrompt").Contains("noBandL=1 noBandR=0 good=249") && Part("leftPrompt").Contains("nearEdge=1"),"coverage");
                    if(mode=="quick")
                    {
                        Need(right.Contains("passed=1") && right.Contains("maxAbsentMs=20 maxReturnMs=30 maxStableMs=90"),"timed recovery");
                        Capture(w,dir,"complete");
                    }
                    if(mode=="noReturn") Need(right.Contains("maxReturnMs=750 "),"exact cutoff");
                }
            }
            w.Close();
            Console.WriteLine("PASS location "+mode+" rows=0");
        }
    }
}
