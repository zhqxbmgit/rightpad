using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.Portable;
using Rightpad.Face.TcnLibrary;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private enum Stage { Idle, Opening, Active, Ending, Done }
    private Stage state;
    private readonly TrialRun run;
    private bool pauseAtReady, closing = false;
    private long elapsed;
    private string? fault;
    internal string? Shared { get; private set; }
    private const string ConfirmLabel = "确认当前目标";
    private bool SupportsCover => false;
    private bool Active => state is Stage.Opening or Stage.Active;
    private bool CanEdit => state is Stage.Idle or Stage.Active && rendered.Phase != Phase.Faulted;
    private readonly TextBlock[] counts = new TextBlock[2], lights = new TextBlock[2];
    private TextBlock? instruction;
    private bool Reportable => state == Stage.Done && run.Clean && fault == null &&
        elapsed >= 500_000 && session.Summary().Complete && session.Read() is { Phase: Phase.Closed, Any: false };

    internal Panel(LocalStore store)
    {
        clock = LocalSession.NowUs;
#if TCN_FIXTURE
        session = new Session(clock);
#else
        session = new Session();
#endif
        try
        {
            if (!session.Apply(session.Read().Version, Plan.DefaultTaps)) throw new InvalidOperationException();
            BuildPanel();
            run = new TrialRun(store, session);
        }
        catch { session.Dispose(); throw; }
    }

    internal void ShutDown()
    {
        loop.Stop();
        run.Dispose();
        Dispose();
        if (!run.Clean || session.Read().Any) throw new InvalidDataException("Shutdown");
    }

    private void Power()
    {
        if (state == Stage.Idle)
        {
            state = Stage.Opening;
            picker = false;
            Render();
            run.Start();
#if !TCN_FIXTURE
            loop.Start();
#endif
            return;
        }
        if (state != Stage.Active || run.Ending) return;
        if (session.Read().Phase == Phase.Running) Pause(Cause.Paused);
        else session.Resume(rendered.Version);
        Render();
    }

    private void ResetPose() { }
    private void Exit() => closeWindow?.Invoke();
    private void OnFault() { if (Active) { fault = run.Failure ?? "watch"; run.Stop(); } }
    private void Pause(Cause cause)
    {
        if (state == Stage.Opening) pauseAtReady = true;
        if (session.Read().Phase == Phase.Running) session.Interrupt(cause);
    }
    private void Deactivate()
    {
        if (!Active) return;
        Pause(Cause.FocusLost);
        Render();
    }
    private void Stop()
    {
        if (!Active) return;
        state = Stage.Ending;
        elapsed = run.First == 0 ? 0 : Math.Clamp(clock() - run.First, 0, TrialRun.Duration);
        run.Stop();
        picker = false;
        timing = null;
        Render();
    }
    private void End()
    {
        loop.Stop();
        run.Dispose();
        fault ??= run.Failure;
        if (session.Read().Phase == Phase.Faulted) fault ??= "watch";
        session.Dispose();
        state = Stage.Done;
        if (closing) Exit();
        else Render();
    }

    private void Step()
    {
        if (disposed || state is Stage.Idle or Stage.Done) return;
        if (Active && (run.Ending || run.Finished)) Stop();
        if (state == Stage.Ending)
        {
            if (run.Finished) End();
            return;
        }
        run.Beat();
        if (state == Stage.Opening && run.First != 0 && !run.Ending)
        {
            state = Stage.Active;
            if (!pauseAtReady) session.Resume(session.Read().Version);
            Render();
        }
        var v = session.Read();
        if (v.Phase == Phase.Running) session.Pulse(v.Version);
        v = session.Read();
        if (v.Phase == Phase.Faulted) { fault = run.Failure ?? "watch"; Stop(); return; }
        if (rendered.Phase != v.Phase || rendered.Confirmation != v.Confirmation ||
            (rendered.Target == 0) != (v.Target == 0)) Render();
        else { rendered = v; Display(v); }
    }

    private void ConfigureFooter(bool running, bool canStart)
    {
        PowerButton.Content = state == Stage.Idle ? "开始识别" : running ? "暂停识别" : "继续识别";
        PowerButton.IsEnabled = state is Stage.Idle or Stage.Active && (running || canStart);
        StopButton.IsEnabled = Active;
        ExitButton.Content = state == Stage.Done ? "仅关闭" : "退出";
    }

    private void SourceControls(View v)
    {
        var heading=Text("本轮对照   ·   识别亮灯与模拟动作",font,"Muted",true);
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
        bool running = state == Stage.Active && v.Phase == Phase.Running;
        SourceLabel.Text = "TCN 轻闭 B";
        long remaining = state == Stage.Active ? Math.Max(0, run.First + TrialRun.Duration - clock() + 999_999) / 1_000_000 : 0;
        DeviceLabel.Text = state == Stage.Active ? $"CPU  {remaining / 60:00}:{remaining % 60:00}" : "CPU · 不留图";
        RunState.Text = state switch
        {
            Stage.Idle => "●  摄像头未开", Stage.Opening => "●  正在准备",
            Stage.Active when !running => "●  暂停 · 摄像头仍开",
            Stage.Active when v.Confirmation != null => "●  等待确认",
            Stage.Active when v.Target == 0 => "●  寻找双眼",
            Stage.Active => "●  识别中", Stage.Ending => "●  正在关闭",
            _ => fault == null ? "●  已关闭" : "●  已中止"
        };
        RunState.Foreground = ColorOf(running && v.Target != 0 ? "Mint" : state == Stage.Idle ? "Muted" : "Amber");
        noticeText.Text = state switch
        {
            Stage.Idle => "已只读加载轻闭方案 B。点「开始识别」才打开摄像头。",
            Stage.Opening => "请自然看屏幕，双眼稳定后自动开始。",
            Stage.Ending => "正在等待摄像头和定位程序退出。",
            Stage.Done => "",
            _ when retryEdit => "状态变化，已保留原设置，请重新选择。",
            _ when !running => v.Reason == Cause.FocusLost ? "窗口失焦，已暂停并松开动作。" : "已暂停并松开动作，点「继续识别」恢复。",
            _ when v.Confirmation != null => "",
            _ when v.Target == 0 => "正在寻找双眼，已松开全部动作。",
            _ when v.Reason == Cause.MouseTimeout && !v.Any => "鼠标保护已生效，动作已松开。",
            _ => ""
        };
        if (instruction == null || picker || timing != null || state is Stage.Done or Stage.Ending) return;
        instruction.Text = state switch
        {
            Stage.Idle => "自然轻闭即可。最长 5 分钟，可随时结束，不用记次数。",
            Stage.Opening => "不采集示范，不训练，不发送按键。",
            _ when !running => "暂停期间仍在取景。点「关闭识别」结束本轮。",
            _ when v.Confirmation != null => "请点左侧「确认当前目标」后再继续。",
            _ => "点「关闭识别」查看结果，再选「交给助手并关闭」。"
        };
        var summary = session.Summary();
        for (int i = 0; i < 2; i++)
        {
            Intent side = i == 0 ? Left : Right;
            bool on = running && v.Target != 0 && v.Light == side;
            lights[i].Text = Eye(side) + (on ? "  ●" : "  ○");
            lights[i].Foreground = ColorOf(on ? "Mint" : "Muted");
            var c = i == 0 ? summary.L : summary.R;
            counts[i].Text = $"亮灯 {c.Lights} 次   ·   动作 {c.Applied} 次";
        }
    }

    private bool ResultPanel()
    {
        if (state is not (Stage.Ending or Stage.Done)) return false;
        if (state == Stage.Ending)
        {
            Row(Fitted(Text("正在关闭摄像头，请稍候", font + 2, "Muted")));
            return true;
        }
        if (!Reportable)
        {
            var message = fault switch
            {
                "eyes" => "未能稳定定位双眼，本轮已停止。",
                "watch" => "识别更新超时，已松开全部动作。",
                "release" => "关闭检查未通过，本轮不交回。",
                "stream" => "取景或识别中断，本轮已停止。",
                _ => "本轮已结束，没有可交回的完整结果。"
            };
            Row(Fitted(Text(message, font, "Amber", true)));
            return true;
        }
        var result = session.Summary();
        Row(Fitted(Text("摄像头已关闭，全部动作已松开", font + 3, "Mint", true)), line);
        foreach (var side in new[] { Left, Right })
        {
            var c = side == Left ? result.L : result.R;
            Row(Fitted(Text($"{Eye(side)}    亮灯 {c.Lights} 次    模拟动作 {c.Applied} 次", font + 2)));
        }
        Row(Fitted(Text(result.Message, font, "Amber", true)));
        Row(Fitted(Text("选择交回才分享本轮汇总数字，点「仅关闭」不分享。", font - 2, "Muted")), compact ? 32 : 58);
        Row(Btn("share", "交给助手并关闭", () =>
        {
            if (Shared != null || !Reportable) return;
            Shared = result.Report(elapsed);
            Exit();
        }, marked: true), line + 8);
        return true;
    }
}
