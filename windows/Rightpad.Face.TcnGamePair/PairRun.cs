using System.Diagnostics;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal sealed record Pass(Pacing Data,ResourcesReport Usage);
internal sealed record Report(Pass Off,Pass On,Work Activity)
{
    internal Difference Compare(bool played,Feel mouse,Feel view)
    {
        return played ? Difference.Compare(Off.Data,On.Data,mouse,view,
            Activity.Count>=Study.MeasureSeconds && Activity.GapMs<2500 && Activity.Released) : new(Advice.Incomplete);
    }
    internal string Summary(bool played,Feel mouse,Feel view)
    {
        if(!played) return "RESULT scene=unconfirmed";
        static string One(Pass pass) {
            var p=pass.Data;
            var r=pass.Usage;
            return FormattableString.Invariant($"{p.Intervals},{p.Fps:F2},{p.LowOne:F2},{p.P95Ms:F3},{p.P99Ms:F3},{p.WorstMs:F3},{p.Over33},{p.Over50},{p.Over100},{r.AverageLogicalCores:F3},{r.PrivatePeakMiB:F1},{r.PrivateDeltaMiB:F1},{r.HandlesStart},{r.HandlesEnd}");
        }
        var a=Activity;
        return FormattableString.Invariant($"RESULT off={One(Off)} on={One(On)} work={a.Count},{a.P95:F1},{a.P99:F1},{a.GapMs:F2},{a.Gap100} actions={a.LeftLights},{a.RightLights},{a.LeftTaps},{a.RightTaps} mouse={mouse} view={view} advice={Compare(played,mouse,view).Advice}");
    }
}

internal sealed partial class Controller
{
    private Vision? active;
    private bool stopping;
    private bool deskLost;
    internal void Halt()
    {
        stopping=true;
        active?.Stop();
        pipe?.Dispose();
    }
    private void Check()
    {
        Require(!stopping,"Stopped");
        if (!simulated && !Desktop.Available()) { deskLost=true; Halt(); throw new IOException("Desktop"); }
        active?.Beat();
    }
    internal string Diagnostic=>deskLost ? "control" :
        (Stage is "preparing" or "closing" || issue=="lost") ? issue : Stage;
    private string issue="opening";

    private async Task<Pass> Measure(Target target,Action<string> status)
    {
        bool on=active!=null;
        var owner=active?.Owner ?? new Round(target,1,Mode.Off,Study.WarmUs,Study.MeasureUs,Clock);
        // Playing here is the timer's active flag for the selected foreground
        // window. A gameplay comparison still requires the user's confirmation.
        var front=new Safety(target,View:GameView.Playing);
        owner.Observe(front);
        owner.Ready();
        Require(owner.Window.HasValue,"Missing window");
        var win=owner.Window!.Value;
        Require(win.Target==target && win.Mode==(on?Mode.On:Mode.Off),"Mismatched window");
        Mark(on?"onWarm":"offWarm");
        status(on?"第二段预热中，轻闭方案 B 已在 CPU 上运行":"第一段预热中，识别已关闭");
        using var own=Process.GetCurrentProcess();
        using var usage=new Resources(win,null);
        long next=win.From;
        bool measured=false;
        int left=61;
        while(true)
        {
            await Task.Delay(40);
            Check();
            Send("P");
            Require(await Next(1000)=="ACTIVE","Foreground lost");
            owner.Observe(front);
            long now=Clock();
            if(now>=next)
            {
                var main=Resources.Read(own.SafeHandle);
                var peers=active?.SampleChildren()??default;
                usage.Add(new(now,main,peers,null));
                next=now>=win.Until ? long.MaxValue :
                    Math.Min(win.Until,win.From+((now-win.From)/1_000_000+1)*1_000_000);
            }
            if (owner.Ending && (owner.Reason!=End.Complete || next==long.MaxValue)) break;
            if (owner.Phase!=Phase.Measuring) continue;
            if (!measured) { measured=true; Mark(on?"on":"off"); }
            int seconds=(int)Math.Max(1,(win.Until-now+999999)/1000000);
            if(seconds<left) {
                status((on?"第二段　开启识别":"第一段　关闭识别")+$"　剩余 {seconds} 秒");
                left=seconds;
            }
        }
        Require(measured && owner.Reason==End.Complete,"Aborted");
        Mark(on?"onDrain":"offDrain");
        Send("DRAIN");
        active?.Stop();
        long[] ticks=await ReadFrames(win.Until);
        try {
            if (on) await Closed();
            owner.Released(true);
            var data=Calculate(owner,ticks) ?? throw new InvalidDataException("Incomplete data");
            var resources=usage.Summary();
            Require(resources.Samples==61 && Math.Abs(resources.SpanSeconds-60)<.2,"Resources");
            if (!simulated && !Desktop.Available()) { deskLost=true; throw new IOException("Desktop"); }
            Require(!stopping,"Stopped");
            return new(data,resources);
        }
        finally { Array.Clear(ticks); }
    }

    internal async Task<Report?> Compare(Action<string> status,byte[]? drawing=null)
    {
        Require(simulated==(drawing!=null) && simulated!=PairWindow.Claimed,"Source mismatch");
        Check();
        var target=await Enter(status,()=>Check());
        if(!target.Valid) return null;
        var off=await Measure(target,status);
        Check();
        long cutoff=off.Data.Slice.Until;
        Require(Clock()-cutoff<Round.Heartbeat,"Late handover");
        Send("NEXT");
        Require(await Next()=="PREPARE" && Clock()-cutoff<Round.Heartbeat,"No second stage");
        Check();
        Mark("preparing");
        status("正在准备轻闭方案 B 和摄像头，不计入测量");
        await using var vision=new Vision(target,drawing);
        active=vision;
        try
        {
            while(true)
            {
                await Task.Delay(40);
                issue=vision.Step;
                Check();
                bool start=vision.Ready;
                Send(start?"ON":"P");
                string response=await Next(2400);
                if (start) {
                    Require(response is "START 0" or "START 1","Trace not started");
                    break;
                }
                Require(response=="ALIVE","No foreground");
            }
            var on=await Measure(target,status);
            Mark("closing");
            status("测量结束，正在确认设备和追踪已停止");
            var work=await vision.Complete();
            Require(!stopping && vision.Step=="stopped" &&
                on.Data.Slice.From>=cutoff+Study.WarmUs,"Final release");
            Require(work.Released,"Action release");
            Mark("complete");
            return new(off,on,work);
        }
        finally {
            if(vision.Step!="stopped") issue=vision.Step;
            else if(Stage=="closing") issue="closing";
            active=null;
            vision.Stop();
        }
    }
}
