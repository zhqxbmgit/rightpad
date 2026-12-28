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
    private static void AdaptiveChecks(string dir)
    {
        ChangeChecks.Run();
        string home=Path.Combine(dir,"profile");
        EyeVault Open()=>EyeVault.Isolated(home,()=>DateTime.UtcNow);
        foreach(string mode in new[]{"focus","cancel","failure","once","decline","skip","cap","adaptive"})
        {
            long now=Stopwatch.GetTimestamp();
            var done=new TaskCompletionSource();
            N.PersonalIngress? feed=null;
            var link=TailLink.GuidedFixture((source,_)=>{feed=source;return done.Task;},()=>now,true);
            var w=new ObservationWindow(null,true,link,testVault:Open);
            Need(link.Adaptive && !w.PreviewStarted && feed==null && w.OnceMark.Text.Contains('✓'),"idle and private");
            if(mode!="once") Click(w,w.Compare);
            if(mode=="adaptive") Capture(w,dir,"adaptive-home");
            Click(w,w.Go);
            now=Stopwatch.GetTimestamp();
            feed!.Preview.Measuring(now,-22,new byte[1920*1080*4],new byte[640*360*4]);
            w.TailTick();
            Click(w,w.Go);
            var l=new N.MeasuredEye(new(2300,1200,260),21,null,110,30,12);
            var r=new N.MeasuredEye(new(1500,900,240),19,null,120,28,14);
            long origin=now;
            for(int n=1;n<=4;n++)
            {
                now=origin+Clock.T(n*20);
                var at=now-Clock.T(10);
                Need(link.RepeatMeasurement(new(n,n*2,at,at,18,27,l,r,default)),"adaptive opening");
                w.TailTick();
            }
            Need(link.Count==0 && link.StartTime>0,"preview and opening excluded");
            int ms=0;
            while(w.State==PageState.Running)
            {
                ms+=20;
                Need(ms<=AdaptivePace.LimitMs,"bounded schedule");
                now=link.StartTime+Clock.T(ms);
                long at=now-Clock.T(10);
                int n=ms/20+4;
                bool narrow=mode switch
                {
                    "adaptive"=>ms is >=17100 and <17800 or >=18500 and <21600,
                    "cap"=>ms>=14000 && (ms-14000)%8840>=5800,
                    "skip"=>ms is >=17100 and <19500,
                    _=>false
                };
                var input=new N.PersonalReading(n,2*n,at,at,narrow?60:18,narrow?68:27,
                    narrow?l with {Band=10}:l,narrow?r with {Band=7}:r,default);
                Need(link.RepeatMeasurement(input),"adaptive input "+mode);
                w.TailTick();
                if(ms==17400 && mode is "adaptive" or "skip")
                    Need(w.CueCount==0 && w.Cue.Text=="自然看屏幕","no cue over contraction");
                if(ms==18000 && mode=="adaptive")
                {
                    Need(w.CueCount==1 && w.Cue.Text=="轻闭右眼","delayed single cue");
                    Capture(w,dir,"adaptive-cue");
                }
                if(ms==21200 && mode=="adaptive")
                {
                    Need(w.StageTag.Text.Contains("3 / 8") && w.Cue.Text=="自然看屏幕","wait for return");
                    Capture(w,dir,"adaptive-return");
                }
                if(ms==19300 && mode=="skip")
                    Need(w.StageTag.Text.Contains("跳过") && w.Cue.Text=="自然看屏幕","deadline skip");
                if(ms==18000 && mode=="focus") w.LoseFocus();
                if(ms==18000 && mode=="cancel") Click(w,w.Go);
            }
            Need(!w.Stopped && w.State!=PageState.Review,"wait for device release");
            if(mode=="failure") done.SetException(new IOException("fixture only"));
            else done.SetResult();
            Drain();
            Need(w.Stopped && link.Count==0 && w.SavedSummary==null,"no premature consent");
            if(mode is "failure" or "focus" or "cancel")
                Need(w.State is PageState.Error or PageState.Result,"abort and clear");
            else
            {
                Need(w.State==PageState.Review && w.PreviewReleased && ms>=51800,"released before review "+mode);
                if(mode=="cap") Need(ms==67040,"all six deadlines");
                if(mode=="skip") Need(w.Message.Text.Contains("7 / 8"),"skip redacted");
                if(mode=="adaptive") Need(ms>52500 && w.Message.Text.Contains("8 / 8"),"adaptive duration");
                Click(w,w.Followed);
                if(mode=="once") Need(w.State==PageState.Result,"default no retention");
                else
                {
                    Need(w.State==PageState.Choice && w.SavedSummary==null,"explicit final consent");
                    if(mode=="adaptive") Capture(w,dir,"adaptive-choice");
                    if(mode=="decline") Click(w,w.Back);
                    else if(mode is "adaptive" or "skip") Click(w,w.Go);
                    else w.LoseFocus();
                }
            }
            Need((w.SavedSummary!=null)==(mode is "adaptive" or "skip"),"double consent "+mode);
            w.Close();
            using var vault=Open();
            if(mode is "adaptive" or "skip")
            {
                var id=vault.Sweep().Single();
                var bundle=vault.Read(id);
                var trial=bundle.Trial;
                Need(bundle.Header.Version==3 && bundle.Header.Marker==AdaptivePace.Marker &&
                    trial.Bounds?.Length==9 && trial.Labels.End==Clock.T(ms),"adaptive protected clock");
                var run=CurveRun.Read(trial);
                if(mode=="adaptive")
                {
                    Need(run.Blocks.Length==8 && trial.Labels.Cues[0].Shown>Clock.T(17800) &&
                        trial.Boundary(3)>Clock.T(21600) && run.Blocks[2].Reviewed.Status==MatchStatus.Candidate,
                        "delayed and complete P3n replay");
                    var fake=trial.Labels.Cues.ToArray();
                    fake[0]=fake[0] with {Shown=Clock.T(17300)};
                    Reject(()=>(trial with {Labels=trial.Labels with {Cues=fake}}).Analyze(),"cue during closure");
                }
                else Need(trial.Skipped==4 && run.Blocks.Length==7 &&
                    trial.Frames.Where(x=>trial.Part(x.Frame.At)==2).All(x=>x.Frame.Left==PersonalTrial.Empty &&
                        x.Frame.Right==PersonalTrial.Empty && x.Left==default && x.Right==default),"complete redaction");
                var invalid=trial.Bounds!.ToArray();
                invalid[3]=invalid[2]+Clock.T(6200);
                Reject(()=>(trial with {Bounds=invalid}).Analyze(),"invalid variable boundaries");
                vault.Delete(id);
            }
            Need(vault.Sweep().Length==0,"no residual fixture");
            Console.WriteLine("PASS adaptive "+mode);
        }
        Console.WriteLine("PASS P3o adaptive fixture, delayed cue, natural recovery, deadline, redaction, replay, consent and exit");
    }
}
