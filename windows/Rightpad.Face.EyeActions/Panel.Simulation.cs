using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Face.EyeActions;

// This source is compiled only into the synthetic panel. No device or model dependencies.
internal sealed partial class Panel
{
    private readonly Func<Session> newSession;
    private readonly bool automatic;
    private Evidence pose=Evidence.Rest;
    private int blink;
    private long number,lastFrame;
    private bool started;
    private const string ConfirmLabel="确认示例目标";
#if TCN_ACTIONS
    private bool SupportsCover=>false;
#else
    private bool SupportsCover=>true;
#endif
    private bool CanEdit=>rendered.Phase!=Phase.Faulted;
    private bool ResultPanel()=>false;

    private Panel(Func<long>? artificial=null)
    {
        automatic=artificial==null;
        clock=artificial??Session.Micros;
        newSession=artificial==null ? ()=>new Session() : ()=>new Session(artificial);
        session=newSession();
#if TCN_ACTIONS
        if(!session.Apply(session.Read().Version,Plan.DefaultTaps)) throw new InvalidOperationException();
#endif
        BuildPanel();
    }

    internal static void Show()
    {
        using var panel=new Panel();
        var w=panel.CreateWindow("rightpad 面部辅助输入 · 仅模拟 · 不发送按键");
        w.Closing+=(_,_)=>panel.Dispose();
        w.ShowDialog();
    }

    private void Exit() {Dispose();closeWindow?.Invoke();}
    private void OnFault() {loop.Stop();ResetPose();}
    private void ConfigureFooter(bool running,bool canStart)
    {
        PowerButton.Content=running?"暂停识别":started?"继续识别":"开始识别";
        PowerButton.IsEnabled=running || canStart;
        StopButton.IsEnabled=started;
    }

    private void Power()
    {
        ResetPose();
        if(rendered.Phase==Phase.Running) Pause(Cause.Paused);
        else {
            started=true;
            if(session.Resume(rendered.Version) && automatic) loop.Start();
        }
        Render();
    }

    private void Pause(Cause reason)
    {
        loop.Stop();
        ResetPose();
        if(session.Read().Phase==Phase.Running) session.Interrupt(reason);
    }

    private void Stop()
    {
        loop.Stop();
        ResetPose();
        var plan=session.Read().Plan;
        session.Dispose();
        // Retire all old commands and owners, preserving only this window's verified settings.
        session=newSession();
        session.Apply(session.Read().Version,plan);
        started=false;
        timing=null;
        retryEdit=false;
        lastFrame=number=0;
        Render();
    }

    private void Deactivate()
    {
        if(session.Read().Phase!=Phase.Running) return;
        Pause(Cause.FocusLost);
        Render();
    }

    private void SetPose(Evidence value) { blink=0; pose=value; }
    private void ResetPose()=>SetPose(Evidence.Rest);

    private void Step()
    {
        if(disposed) return;
        var v=session.Read();
        if(v.Phase==Phase.Running) {
            session.Pulse(v.Version);
            long now=clock();
            if(now>lastFrame) {
                lastFrame=now;
                var evidence=blink switch {4=>Evidence.Left,3 or 2=>Evidence.Veto,1=>Evidence.Right,_=>pose};
                if(blink>0) blink--;
                session.Submit(Examples.FrameAt(v.Version,++number,now,evidence));
            }
        }
        var updated=session.Read();
        if(rendered.Version!=updated.Version || rendered.Confirmation!=updated.Confirmation) {
            if(updated.Target==0 || rendered.Target==0) ResetPose();
            Render();
        } else Display(updated);
    }

    private void SourceStatus(View v)
    {
        bool fault=v.Phase==Phase.Faulted, running=v.Phase==Phase.Running;
        RunState.Text=fault?"●  模拟已中止":running?"●  模拟识别中":started?"●  已暂停":"●  未启动";
#if TCN_ACTIONS
        SourceLabel.Text="TCN 构造数据";
        if(running && v.Light!=None) RunState.Text="●  "+Eye(v.Light)+"亮灯";
#endif
        RunState.Foreground=ColorOf(running?"Mint":fault?"Amber":"Muted");
        noticeText.Text=v.Phase switch {
            Phase.Faulted=>"保护已停止本轮模拟，动作已松开。请先关闭识别。",
            _ when retryEdit=>"状态已变化，原设置已保留，请重新选择。",
            Phase.Paused when v.Reason==Cause.FocusLost=>"窗口失焦，已暂停并松开全部动作。",
            Phase.Paused when v.Plan.LeftEye.Key==null && v.Plan.RightEye.Key==null=>"先选按键，再打开相应的动作开关。",
            Phase.Paused when !v.Plan.LeftEye.Enabled && !v.Plan.RightEye.Enabled=>"按键已保留，请打开要使用的动作开关。",
            Phase.Paused when started=>"已暂停并松开全部动作。",
            Phase.Running when v.Confirmation!=null=>"",
            Phase.Running when v.Target==0=>"正在等待示例目标稳定…",
            Phase.Running when v.Reason==Cause.MouseTimeout && v.Last?.Cause==Cause.MouseTimeout && !v.Any=>
                "鼠标保护已生效，所有动作已松开。",
            _=>""
        };
    }

    private void SourceControls(View v)
    {
        var plan=v.Plan;
        bool editable=CanEdit;
        if(!plan.LeftEye.Enabled && !plan.RightEye.Enabled) {
            Row(new Border());
            string promptText=plan==Plan.Empty?"可先试用手柄示例，退出后清空。":
                plan.LeftEye.Key==null && plan.RightEye.Key==null?"选择一个按键即可启用动作。":"打开左侧开关后即可开始模拟。";
            Row(Fitted(Text(promptText,font-2,"Muted")),compact?32:52);
            if(plan==Plan.Empty)
                Row(Btn("sample","载入示例    A 单击  ·  B 单击",()=>Commit(Plan.DefaultTaps),
                    editable,marked:true),line+6);
            return;
        }
        bool ready=v.Phase==Phase.Running && v.Target!=0;
        var prompt=Fitted(Text(ready?"模拟动作  ·  点选后保持，点放松结束":"模拟动作",font,"Muted",true),HorizontalAlignment.Left);
        Row(new Border {Margin=new Thickness(6,compact?0:8,6,0),BorderBrush=ColorOf("Line"),
            BorderThickness=new Thickness(0,1,0,0),Child=prompt},compact?32:78);
        Row(Strip(Btn("left","闭左眼",()=>SetPose(Evidence.Left),ready),
            Btn("rest","放松",ResetPose,ready),Btn("right","闭右眼",()=>SetPose(Evidence.Right),ready)));
        Row(Strip(Btn("blink","模拟眨眼",()=>{ResetPose();blink=4;},ready),
            Btn("lost","模拟目标丢失",()=>{session.Interrupt(Cause.TargetLost);ResetPose();Render();},ready)));
    }

}
