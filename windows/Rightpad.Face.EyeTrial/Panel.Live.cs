using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.GameCheck;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.EyeActions;

// No artificial buttons or timer-generated observations in the live executable.
internal sealed partial class Panel
{
    private enum State { Idle, Opening, Active, Ending, Done }
    private State state;
    private Vision? live;
    private readonly byte[]? fixture;
    private const string ConfirmLabel="确认当前目标";
    private bool SupportsCover=>false;
    private bool CanEdit=>free==null && study==null && state is State.Idle or State.Active && rendered.Phase!=Phase.Faulted;
    private readonly FreeStudy? free;
    private FreeStep freeStep;
    private readonly FourWays? study;
    private GuideStep guideStep;
    private bool closing,pauseAtReady,shared,balanced=true;
    private string? fault;
    private long first,elapsed,seen,downs,ups;
    private readonly int[] presses=new int[2];
    private readonly long[] longest=new long[2];
    private readonly TextBlock[] counts=new TextBlock[2];
    private readonly TextBlock[] lights=new TextBlock[2];
    private TextBlock? instruction;
    private bool Active=>state is State.Opening or State.Active;
    private bool Reportable=>state==State.Done && first!=0 && fault==null && balanced &&
        downs==ups && session.Comparison.Valid(downs) && study?.Valid!=false && free?.Valid!=false;

    private Panel(byte[]? drawing,Func<long>? artificial=null,bool guided=false,bool freeMode=false)
    {
        Require((drawing==null)==PairWindow.Claimed && (drawing!=null || artificial==null),"Trial source");
        fixture=drawing;
        clock=artificial??Session.Micros;
        session=artificial==null?new Session():new Session(artificial);
        Require(session.Apply(session.Read().Version,Plan.DefaultTaps),"Initial bindings");
        Require(!(guided && freeMode) && (freeMode || drawing!=null),"Real trial requires free comparison");
        if(guided) session.Attach(study=new FourWays());
        if(freeMode) session.AttachFree(free=new FreeStudy());
        BuildPanel();
    }

    internal static void ShowLive()
    {
        using var panel=new Panel(null,freeMode:true);
        var w=panel.CreateWindow("rightpad 面部辅助输入 · 四方案自由对照 · 不发送按键");
        w.Closing+=(_,e)=>{
            if(panel.live==null) return;
            e.Cancel=true;
            panel.closing=true;
            panel.Stop();
        };
        w.ContentRendered+=(_,_)=>Console.WriteLine("READY panel=idle");
        try {w.ShowDialog();}
        finally {
            panel.loop.Stop();
            panel.live?.Dispose();
            panel.live=null;
        }
    }

    private void Power()
    {
        if(state==State.Idle) {
            state=State.Opening;
            picker=false;
            Console.WriteLine("STAGE starting");
            Render();
            try {
                live=new Vision(session,fixture);
                loop.Start();
            }
            catch {
                fault="starting";
                End();
            }
            return;
        }
        if(state!=State.Active || live==null || live.Stopping) return;
        var v=session.Read();
        if(v.Phase==Phase.Running) Pause(Cause.Paused);
        else if(v.Phase==Phase.Paused) session.Resume(v.Version);
        Render();
    }

    private void Pause(Cause reason)
    {
        if(state==State.Opening) pauseAtReady=true;
        if(session.Read().Phase==Phase.Running) session.Interrupt(reason);
    }

    private void Deactivate()
    {
        if(!Active) return;
        Pause(Cause.FocusLost);
        Render();
    }

    private void ResetPose() { } // No pose can be supplied by the operator.
    private void Exit()=>closeWindow?.Invoke();
    private void OnFault()
    {
        if(Active) {fault=live?.Failure??"watch";live?.Stop();}
    }

    private void Stop()
    {
        if(!Active) return;
        state=State.Ending;
        Console.WriteLine("STAGE releasing");
        elapsed=first==0?0:Math.Max(0,clock()-first);
        session.FinishComparison();
        live?.Stop();
        picker=false;
        timing=null;
        Render();
    }

    private void End()
    {
        loop.Stop();
        if(live!=null) {
            live.Dispose();
            fault??=live.Failure;
            live=null;
        }
        session.Dispose();
        state=State.Done;
        Collect(session.Read());
        if(!balanced || downs!=ups || !session.Comparison.Valid(downs) || study?.Valid==false || free?.Valid==false)
            fault??="balance";
        if(fault!=null) Console.WriteLine("STOP "+fault);
        else if(Reportable) Console.WriteLine("STAGE complete");
        else Console.WriteLine("STOP cancelled");
        if(closing) closeWindow?.Invoke();
        else Render();
    }

    // The producer and release timer own the action stream. This reader only counts
    // transitions already accepted in memory. Neither frames nor scores enter the report.
    private void Collect(View v)
    {
        if(v.Changes-seen>64) {balanced=false;seen=v.Changes;return;}
        while(seen<v.Changes) {
            if(session.History(++seen) is not { } change) {balanced=false;continue;}
            int i=change.Eye==Left?0:1;
            if(change.Down) {presses[i]++;downs++;}
            else {
                ups++;
                longest[i]=Math.Max(longest[i],change.At-change.Since);
            }
        }
    }

    private void Step()
    {
        if(disposed || live==null) return;
        if(Active && (live.Stopping || live.Finished || live.Remaining==0)) Stop();
        if(state==State.Ending) {
            if(live.Finished) End();
            return;
        }
        live.Beat();
        if(state==State.Opening && live.First!=0 && !live.Stopping) {
            first=live.First;
            state=State.Active;
            if(!pauseAtReady) session.Resume(session.Read().Version);
            Console.WriteLine("STAGE running");
            Render();
        }
        var v=session.Read();
        if(v.Phase==Phase.Running) session.Pulse(v.Version);
        v=session.Read();
        if(v.Phase==Phase.Faulted) {
            fault=live.Failure??"watch";
            Stop();
            return;
        }
        if(free!=null) freeStep=session.FreeProgress();
        if(study!=null && AdvanceCue()) return;
        if(rendered.Phase!=v.Phase || rendered.Confirmation!=v.Confirmation ||
            (rendered.Target==0)!=(v.Target==0)) Render();
        else {
            // Repeated unusable frames must not rebuild buttons under the pointer.
            rendered=v;
            Display(v);
        }
    }

    private void ConfigureFooter(bool running,bool canStart)
    {
        PowerButton.Content=state==State.Idle?"开始识别":running?"暂停识别":"继续识别";
        PowerButton.IsEnabled=state is State.Idle or State.Active && (running || canStart);
        StopButton.IsEnabled=Active;
        ExitButton.Content=state==State.Done?"仅关闭":"退出";
    }

    private void SourceControls(View v)
    {
        var heading=Text("同场对照   ·   原试灯与动作",font,"Muted",true);
        Row(new Border {Margin=new Thickness(6,0,6,0),BorderBrush=ColorOf("Line"),
            BorderThickness=new Thickness(0,1,0,0),Child=heading},compact?30:56);
        Border Lamp(int i)
        {
            var stack=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
            lights[i]=Text("",font+6,null,true);
            lights[i].TextAlignment=TextAlignment.Center;
            stack.Children.Add(lights[i]);
            counts[i]=Text("",font,"Muted");
            counts[i].TextAlignment=TextAlignment.Center;
            stack.Children.Add(counts[i]);
            return new Border {Margin=new Thickness(4),Background=ColorOf("Slate"),
                CornerRadius=new CornerRadius(7),Child=Fitted(stack)};
        }
        Row(Strip(Lamp(0),Lamp(1)));
        instruction=Text("",font-2,"Muted");
        Row(Fitted(instruction),compact?32:64);
    }

    private void SourceStatus(View v)
    {
        Collect(v);
        bool running=state==State.Active && v.Phase==Phase.Running;
        long left=(Math.Max(0,first+Vision.Duration-clock())+999_999)/1_000_000;
        SourceLabel.Text=state switch {
            State.Idle=>"旧 B · 待加载", State.Opening=>"正在准备", State.Active=>"个人模型 B",
            State.Ending=>"停止中", _=>"本次结束"
        };
        DeviceLabel.Text=state switch {
            State.Idle=>"CPU · 不留图",State.Active=>$"CPU    {left/60:00}:{left%60:00}",
            State.Done=>"不留图",_=>"CPU"
        };
        RunState.Text=state switch {
            State.Idle=>"●  摄像头未开", State.Opening=>"●  启动中",
            State.Active when !running=>"●  暂停 · 摄像头仍开",
            State.Active when v.Confirmation!=null=>"●  等待确认",
            State.Active when v.Target==0=>"●  寻找双眼",
            State.Active=>"●  识别中",State.Ending=>"●  正在关闭",
            _=>fault==null?"●  已关闭":"●  已中止"
        };
        RunState.Foreground=ColorOf(running && v.Target!=0?"Mint":state==State.Idle?"Muted":"Amber");
        noticeText.Text=state switch {
            State.Idle=>"点击开始后才打开 Tail 2S，只读使用旧 B。",
            State.Opening=>"准备中，随时可以关闭识别。",
            State.Ending=>"正在等待摄像头和定位程序退出。",
            State.Done=>"",
            _ when retryEdit=>"状态变化，已保留原设置，请重新选择。",
            _ when !running=>v.Reason==Cause.FocusLost?"窗口失焦，动作已松开。":"识别已暂停，动作已松开。",
            _ when v.Confirmation!=null=>"",
            _ when v.Target==0=>"目标不可用，已松开全部动作。",
            _ when v.Reason==Cause.MouseTimeout && v.Last?.Cause==Cause.MouseTimeout && !v.Any=>
                "鼠标保护已生效，动作已松开。",
            _=>""
        };
        if(free!=null) {
            FreeStatus(v,running);
            return;
        }
        if(study!=null) {
            GuideStatus(v,running);
            return;
        }
        if(instruction==null || picker || timing!=null || state is State.Done or State.Ending) return;
        instruction.Text=state switch {
            State.Idle=>"自然轻闭就好，自动对照，不用记次数。",
            State.Opening=>"请自然看向屏幕。",
            _ when !running=>"点「继续识别」恢复，点「关闭识别」结束取景。",
            _ when v.Confirmation!=null=>"动作已暂停，请点左侧「确认当前目标」。",
            _ when v.Target==0=>"正在寻找双眼，请保持自然。",
            _=>"自然闭眼试用即可。点「关闭识别」查看本轮结果。"
        };
        var comparison=session.Comparison;
        for(int i=0;i<2;i++) {
            Intent side=i==0?Left:Right;
            bool active=running && v.Target!=0 && v.Light==side;
            lights[i].Text=Eye(side)+(active?"  ●":"  ○");
            lights[i].Foreground=ColorOf(active?"Mint":"Muted");
            int reference=i==0?comparison.LeftStarts:comparison.RightStarts;
            counts[i].Text=$"试灯 {reference} 次   ·   动作 {presses[i]} 次";
        }
    }

    private string ResultLine()=>$"RESULT seconds={elapsed/1_000_000} left={presses[0]} right={presses[1]}"+
        $" longestMs={longest[0]/1000},{longest[1]/1000} releases={ups}"+session.Comparison.Totals()+
        (free?.Totals()??study?.Totals()??"");

    private bool ResultPanel()
    {
        if(state is not (State.Ending or State.Done)) return (free!=null || study!=null) && GuidePage();
        if(state==State.Ending) {
            Row(Fitted(Text("正在关闭摄像头，请稍候",font+2,"Muted")));
            return true;
        }
        if(!Reportable) {
            string message=fault switch {
                "model"=>"旧 B 未能通过只读加载检查，未换版。",
                "control" or "desktop"=>"控制连接或桌面不可用，已停止体验。",
                "locator"=>"双眼定位未就绪。",
                "camera"=>"未能持续取得 Tail 2S 画面。",
                "eyes"=>"双眼画面未就绪或处理已中断。",
                "watch"=>"识别更新超时，保护已生效。",
                "releasing"=>"未取得完整的关闭确认，请告知助手。",
                null=>"已取消本次体验。",_=>"本次体验中断，动作已松开。"
            };
            Row(Fitted(Text(message,font,"Amber",true)));
            return true;
        }
        if(free!=null) FreeResult(free);
        else if(study!=null) StudyResult(study);
        else ComparisonResult();
        Row(Btn("share","交给助手并关闭",()=>{
            if(!PairWindow.Claimed || shared || !Reportable) return;
            shared=true;
            Console.WriteLine(ResultLine());
            Exit();
        },marked:true),line+8);
        return true;
    }

    private void ComparisonResult()
    {
        var summary=session.Comparison;
        Row(Fitted(Text("摄像头已关闭，全部动作已松开",font+3,"Mint",true)),line);
        for(int i=0;i<2;i++) {
            int reference=i==0?summary.LeftStarts:summary.RightStarts;
            Row(Fitted(Text($"{(i==0?"左眼":"右眼")}    试灯 {reference} 次    动作 {presses[i]} 次",font+2)));
        }
        Row(Fitted(Text(summary.Note,font,"Amber",true)));
        Row(Fitted(Text($"寻找 {summary.SearchUs/1e6:0.0} 秒   等确认 {summary.ConfirmUs/1e6:0.0} 秒   暂停 {summary.PausedUs/1e6:0.0} 秒",font-2,"Muted")));
        Row(Fitted(Text("点击交回才分享动作、判定与等待的汇总数字。",font-2,"Muted")),compact?30:48);
    }
}
