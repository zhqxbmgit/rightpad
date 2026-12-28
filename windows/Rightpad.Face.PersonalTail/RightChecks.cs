extern alias capture;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using Rightpad.Face.Natural;
using Rightpad.Face.PersonalWindow;
using static Rightpad.Face.Natural.Clock;
using static Rightpad.Face.PersonalWindow.WindowChecks;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static int RightChecks(string dir)
    {
        if(!Path.IsPathFullyQualified(dir) || Path.GetFullPath(dir)!=dir ||
            !Regex.IsMatch(dir,@"^C:\\rightpad-artifacts\\test-results\\20261226-face-personal-p3[st]-r[1-9][0-9]*\\evidence\\right$") ||
            !Directory.Exists(dir) || Directory.EnumerateFileSystemEntries(dir).Any()) return 64;
        ChangeChecks.Run();
        RightConfirmChecks.Run();
        LiveRightChecks.Run();
        LeftMechanismChecks.Run();
        RightCourseChecks.Run();
        foreach(var scenario in new[]{"complete","uncertain","skip","focus","preview","stop","stalled",
            "loss","opening","error","discard","shutdown","end-focus","drift","silent","review-focus"})
            RightWindow(dir,scenario);
        Console.WriteLine("PASS P3s isolation no recorder, no model, no input backend, release before answer");
        Console.WriteLine("PASS P3s constructed only");
        return 0;
    }

    private static void RightWindow(string dir,string scenario)
    {
        long now=Stopwatch.GetTimestamp();
        N.PersonalIngress? source=null;
        var finished=new TaskCompletionSource();
        bool cancelled=false;
        var link=TailLink.RightFixture((s,token)=>
        {
            source=s;
            token.Register(()=>cancelled=true);
            return finished.Task;
        },()=>now);
        var w=new ObservationWindow(null,true,link);
        Need(link.Fixture && link.RightOnly && !link.Guided && !link.CheckOnly && !link.Adaptive &&
            w.HomePanel.Visibility==Visibility.Collapsed && w.State==PageState.Home && source==null &&
            !w.PreviewStarted && w.SavedSummary==null,"right home");
        bool standard=scenario=="complete";
        if(standard) Capture(w,dir,"home");
        Click(w,w.Go);
        Need(source!=null && !w.Go.IsEnabled && w.State==PageState.Preview && link.StartTime==0,"preview only");
        now=Stopwatch.GetTimestamp();
        source!.Preview.Measuring(now,-22,new byte[1920*1080*4],new byte[640*360*4]);
        w.TailTick();
        Need(w.Go.IsEnabled && link.Count==0,"fresh preview");
        Click(w,scenario=="preview"?w.Back:w.Go);
        static N.MeasuredEye Eye(bool left,double d)=>new(
            left?new(2300,1200,260):new(1500,900,240),21-3*d,null,110,30,12);
        bool Push(int n,double l,double r,bool drift=false)
        {
            long at=now-T(10);
            var left=Eye(true,l);
            if(drift) left=left with {Site=new(2650,1200,260)};
            var gaps=new N.JointReading(10,10,new(100,10-3*l,12-3*l,9-3*l),new(100,10-3*r,12-3*r,9-3*r));
            return link.RepeatMeasurement(new(n,2*n,at,at+T(5),12+18*l,12+18*r,left,Eye(false,r),gaps));
        }
        if(scenario=="opening")
        {
            now+=T(15000);
            w.TailTick();
        }
        else if(scenario!="preview")
        {
            Need(w.State==PageState.Running && w.Raster.Source==null,"clear preview");
            for(int i=1;i<=4;i++)
            {
                now+=T(20);
                Need(Push(i,0,0) && (link.StartTime!=0)==(i==4),"wait for four usable results");
                w.TailTick();
            }
            Need(link.StartTime!=0 && link.Count==0,"no holding area");
            for(int ms=20;ms<=38000;ms+=20)
            {
                now=link.StartTime+T(ms);
                int n=ms/20+4;
                if(scenario=="silent" && ms>=3000)
                {
                    w.TailTick();
                    if(cancelled) break;
                    continue;
                }
                bool action=ms is >=11660 and <11860 or >=34160 and <34360;
                bool left=ms is >=26660 and <26860;
                double l=action?1.25:left?2:0,r=action?2:left?1.25:0;
                if(scenario=="skip" && ms is >=11020 and <12520) l=r=2;
                if(scenario=="loss" && ms==11720) Need(link.MissFixture(n,now-T(10)),"short loss");
                else Need(Push(n,l,r,scenario=="drift" && ms is >=11720 and <11820),"right receipt "+scenario);
                if(scenario=="stalled" && ms==5000) now+=T(161);
                w.TailTick();
                Need(link.Count==0 && w.CueCount==0 && w.SavedSummary==null,"no recording");
                if(cancelled) break;
                if(standard && ms==11400)
                {
                    Need(w.Cue.Text=="轻闭右眼","right cue");
                    Capture(w,dir,"right");
                }
                if(standard && ms==11800)
                {
                    Need(w.SignalText.Text=="检测到右眼信号","right lamp");
                    Capture(w,dir,"pulse");
                }
                if(standard && ms==12300) Need(w.SignalText.Text=="右眼信号灯","short pulse");
                if(standard && ms==26700)
                {
                    Need(w.Cue.Text=="轻闭左眼" && w.SignalText.Text=="右眼信号灯","opposite cue");
                    Capture(w,dir,"left",860,580);
                }
                if(ms==12600 && scenario is "skip" or "loss" or "drift")
                {
                    Need(w.StageTag.Text.Contains("跳过") && w.SignalText.Text=="本段暂停","fault containment");
                    if(scenario=="skip") Capture(w,dir,"skipped");
                }
                if(ms==11800 && scenario is "focus" or "stop" or "shutdown")
                {
                    if(scenario=="focus") w.LoseFocus();
                    else if(scenario=="stop") Click(w,w.Go);
                    else w.Close();
                    break;
                }
            }
        }
        Need(cancelled && !w.Stopped && !w.PreviewReleased && w.State!=PageState.Review &&
            !Push(3000,2,2),"await workers with ingress stopped "+scenario);
        if(scenario=="end-focus") w.LoseFocus();
        if(scenario=="error") finished.SetException(new IOException("constructed release failure"));
        else finished.SetResult();
        Drain();
        Need(w.Stopped && w.PreviewReleased==(scenario!="error") && link.StartTime==0 && link.Count==0 &&
            w.Raster.Source==null && w.SavedSummary==null && !link.CheckPulse(),"release "+scenario);
        if(scenario=="error") Need(w.State==PageState.Error,"release failure cannot publish");
        else if(scenario is "focus" or "stop" or "stalled" or "preview" or "opening" or "shutdown" or "end-focus" or "silent")
            Need(w.State==PageState.Result && !w.Message.Text.Contains("可判断"),"drop "+scenario);
        else
        {
            Need(w.State==PageState.Review,"summary after release "+scenario);
            if(standard) Capture(w,dir,"review");
            if(scenario=="review-focus") w.LoseFocus();
            else Click(w,scenario=="uncertain"?w.Uncertain:scenario=="discard"?w.Back:w.Followed);
            Need(w.State==PageState.Result && w.SavedSummary==null,"no keep choice");
            if(scenario=="uncertain") Need(w.Message.Text.Contains("不确定") && !w.Message.Text.Contains("只报一次"),"no labels");
            else if(scenario is "discard" or "review-focus") Need(!w.Message.Text.Contains("可判断"),"review discard");
            else if(standard)
            {
                Need(w.Message.Text.Contains("2 / 2 段") && w.Message.Text.Contains("共 9.5 秒"),"counts");
                Capture(w,dir,"result");
                w.LoseFocus();
                Need(!w.Message.Text.Contains("2 / 2") && w.Message.Text.Contains("清空"),"result cleared on focus loss");
            }
            else Need(w.Message.Text.Contains("1 / 1 段"),"omit incomplete window");
        }
        if(scenario!="shutdown") w.Close();
        Console.WriteLine("PASS right window "+scenario);
    }
}
