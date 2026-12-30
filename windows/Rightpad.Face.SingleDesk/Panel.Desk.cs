using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private const string ConfirmLabel = "确认当前目标";
    private readonly ActionSettings settings;
    private readonly Func<bool> desktop;
    private readonly bool supervised;
    private bool Dirty => settings.Saved != null && settings.Saved != session.Read().Plan;
    private readonly TextBlock[] lights = new TextBlock[2], counts = new TextBlock[2];
    private string? result, diagnostic;
    private TextBlock? cueHeading;
    private readonly ConfirmationNotice notice=new();
    private bool retryConfirmation, mouseStarted;
    private bool confirming=>notice.Visible;
    private int notices;

    private bool UpdateNotice(View v)
    {
        bool changed=notice.Refresh(v);
        if(changed && confirming) notices++;
        return changed;
    }

    private void RememberPress()
    {
        mouseStarted=true;
        notice.Press();
    }

    private void ConfirmationControl()
    {
        UpdateNotice(rendered);
        mouseStarted=false;
        if(!confirming) { retryConfirmation=false; return; }
        var confirm=Btn("confirm",ConfirmLabel,SelectCurrent,marked:true);
        confirm.PreviewMouseLeftButtonDown+=(_,_)=>RememberPress();
        confirm.Height=line;
        Notice.Children.Add(confirm);
    }

    private void SelectCurrent()
    {
        if(!mouseStarted) notice.Press();
        mouseStarted=false;
        retryConfirmation=source?.Confirm(notice)!=true;
        Display(rendered);
    }

    private Recognition? source;
    private Window? window;
    private enum Stage { Idle, Opening, Active, Ending, Done }
    private Stage stage;
    private string? problem;
    private bool exiting, share;
    private int background, resumes;
    private int? away;
    private bool SupportsCover => false;
    private bool CanEdit => settings.Saved != null && stage is Stage.Idle or Stage.Active &&
        rendered.Phase is Phase.Paused or Phase.Running;

    internal Panel(ActionSettings file, Func<bool> desktop, bool supervised)
    {
        settings = file;
        this.desktop = desktop;
        this.supervised = supervised;
#if DESK_CHECK
        clock = () => Session.Micros() + displayOffset;
#else
        clock = Session.Micros;
#endif
        session = new Session();
        try { ReadSettings(); BuildPanel(); }
        catch { Dispose(); throw; }
    }

    private void ReadSettings()
    {
        try
        {
            var plan = settings.Load();
            if (!session.Apply(session.Read().Version, plan)) throw new InvalidOperationException();
            problem = null;
        }
        catch { problem = "无法读取动作设置，原文件未改动。"; }
    }

    private void Save()
    {
        var v = session.Read();
        if (v.Phase != Phase.Paused || v.Version != rendered.Version || !CanEdit) return;
        try
        {
            settings.Save(v.Plan);
            problem = null;
        }
        catch { problem = "保存失败，原设置未改动。请重试或撤销修改。"; }
        Render();
    }

    private void Undo()
    {
        if (settings.Saved == null || session.Read().Phase != Phase.Paused) return;
        retryEdit = !session.Apply(session.Read().Version, settings.Saved);
        problem = null;
        Render();
    }

    internal void ShowDesk()
    {
        window = CreateWindow("rightpad · 轻闭方案 B · 单人定位 · 仅模拟");
        window.ContentRendered += Ready;
        window.Activated += (_,_) => RecordBackground(false);
        window.StateChanged += (_,_) => RecordBackground(window.WindowState == WindowState.Minimized || !window.IsActive);
        window.Closing += (_,e) =>
        {
            if (source == null) return;
            e.Cancel = true;
            exiting = true;
            Stop();
        };
        try { window.ShowDialog(); }
        finally { source?.Dispose(); Dispose(); }
        void Ready(object? sender,EventArgs args)
        {
            window.ContentRendered -= Ready;
            Console.WriteLine("READY desk");
        }
    }

    internal void Finish()
    {
        if (!supervised || !share || result == null || diagnostic == null || problem != null) { Console.WriteLine("DISCARD"); return; }
        Console.WriteLine(result);
        Console.WriteLine("FLOW " + diagnostic);
        Console.WriteLine("SHARE");
    }

    private void Exit()
    {
        exiting = true;
        if (source != null) { Stop(); return; }
        Dispose();
        closeWindow?.Invoke();
    }

    private void HandBack()
    {
        if (!supervised || exiting || Dirty || !(stage == Stage.Active && session.Summary().Frames > 0 || stage == Stage.Done && result != null)) return;
        share = true;
        Exit();
    }

    private void ResetPose() { }
    private void Deactivate() => RecordBackground(true);

    private void RecordBackground(bool inactive)
    {
        if (source == null) return;
        int frames = session.Summary().Frames;
        if (inactive) away ??= frames;
        else if (away is int start)
        {
            background += frames - start;
            away = null;
        }
    }

    private void OnFault() => source?.Close(rendered.Reason.ToString());

    private void Power()
    {
        if (timing != null || !CanEdit || Dirty) return;
        problem = null;
        if (session.Read().Phase == Phase.Running) Pause(Cause.Paused);
        else
        {
            if (picker || rendered.Plan != settings.Saved ||
                !rendered.Plan.LeftEye.Enabled && !rendered.Plan.RightEye.Enabled) return;
            if (source == null)
            {
                stage = Stage.Opening;
                background = resumes = 0;
                away = null;
                source = new Recognition(session,desktop);
                loop.Start();
            }
            else if (stage == Stage.Active && !source.Closing && session.Resume(rendered.Version)) resumes++;
        }
        Render();
    }

    private void Pause(Cause cause)
    {
        if (session.Read().Phase == Phase.Running) session.Interrupt(cause);
        problem = null;
    }

    private void Stop()
    {
        if (source == null || stage == Stage.Ending) return;
        source.Close();
        stage = Stage.Ending;
        Render();
    }

    private void Complete()
    {
        loop.Stop();
        var run = source!;
        run.Dispose();
        RecordBackground(false);
        source = null;
        var total = session.Summary();
        var phases = session.Counts();
        problem = run.Problem switch
        {
#if DESK_LIVE
            "model" when TailDevice.Missing => "未找到唯一的 Tail 2S，请检查设备后重试。",
#endif
            "model" => "未能只读加载当前 TCN 轻闭方案 B，已停止。",
            "locator" => "定位程序未就绪，已停止。",
            "camera" => "摄像头未就绪或取景意外中断。",
            "desktop" => "桌面不可用，已停止识别。",
            "Heartbeat" or "NoProgress" => "更新超时，已停止并松开动作。",
            "release" => "退出核对未通过，本轮不交回。",
            null when total.Frames == 0 => "本轮没有有效识别帧。",
            null when !total.Complete || session.Read().Any => "动作核对未通过，本轮不交回。",
            null when !phases.Matches(total) => "判定帧与亮灯核对未通过。",
            null => null,
            _ => "定位或识别中断，全部模拟动作已松开。"
        };
        if (problem == null && supervised)
        {
            var info=session.ContinuityReport();
            diagnostic=run.Report(info,notices);
            result = total.Report(run.Ended - run.First) + $" {background},{resumes},{info.Confirmed} {phases.Report()}";
        }
        stage = Stage.Done;
        timing = null;
        picker = false;
        if (exiting) Exit();
        else Render();
    }

    // A stopped session is never resumed. Only the action draft survives a
    // return to settings. Starting again requires an explicit saved plan.
    private void Back()
    {
        if (source != null || stage != Stage.Done || exiting) return;
        var plan = session.Read().Plan;
        session.Dispose();
        session = new Session();
        if (!session.Apply(session.Read().Version, plan)) throw new InvalidOperationException();
        result = diagnostic = problem = null;
        lastShown = null;
        notices = background = resumes = 0;
        away = null;
        retryEdit = retryConfirmation = mouseStarted = share = false;
        stage = Stage.Idle;
        Render();
    }

    private void Step()
    {
        if (disposed || source == null) return;
        source.Pulse();
        var v = session.Read();
        if (v.Phase == Phase.Running) session.Pulse(v.Version);
        if (source.Done) { Complete(); return; }
        if (source.Closing && stage != Stage.Ending) { Stop(); return; }
        if (source.First > 0 && clock() - source.First >= Recognition.Limit) { Stop(); return; }
        if (stage == Stage.Opening && source.First > 0)
        {
            stage = Stage.Active;
            if (window is { IsActive:false }) RecordBackground(true);
            Render();
            return;
        }
        v = session.Read();
        if(stage==Stage.Active) Refresh(v);
    }

    private void Refresh(View v)
    {
        // Losing a candidate still clears every safety token. Only the mounted
        // controls, their dimensions and text survive a single manual wait.
        if (UpdateNotice(v) || rendered.Phase!=v.Phase ||
            !confirming && rendered.Version!=v.Version) Render();
        else { rendered = v; Display(v); }
    }

    private void ConfigureFooter(bool running, bool canStart)
    {
        if (compact)
        {
            HeadingHeight.Height = new GridLength(confirming ? 36 : 48);
            Notice.Margin = new Thickness(4,0,4,0);
        }
        else Notice.Margin = new Thickness(4,8,4,0);
        PowerButton.Content = running ? "暂停识别" : stage == Stage.Active ? "继续识别" : "开始识别";
        PowerButton.IsEnabled = CanEdit && (running || canStart && !picker && !Dirty);
        ReleaseButton.IsEnabled = running;
        StopButton.IsEnabled = stage is Stage.Opening or Stage.Active;
        ExitButton.Content = supervised ? "仅退出" : "退出";
    }

    private bool ResultPanel()
    {
        if (settings.Saved == null)
        {
            Row(Fitted(Text("动作设置暂时不可用", font+3,"Amber",true)));
            Row(Btn("retry","重新读取设置",()=>{ ReadSettings(); Render(); },marked:true),line);
            return true;
        }
        if (stage is Stage.Opening or Stage.Ending)
        {
            Row(Fitted(Text(stage == Stage.Opening ? "正在准备识别，请自然看屏幕" : "正在关闭摄像头和定位程序",font+2,"Muted")));
            return true;
        }
        if (stage != Stage.Done) return false;
        var total = session.Summary();
        Row(Fitted(Text(problem ?? "识别已关闭，模拟动作已松开",font+2,problem == null ? "Mint" : "Amber",true)),line);
        if (problem == null)
        {
            foreach (var side in new[] { Left,Right })
            {
                var c = side == Left ? total.L : total.R;
                Row(Fitted(Text($"{Eye(side)}    亮灯 {c.Lights} 次    模拟动作 {c.Applied} 次",font+1)));
            }
            bool dark = total.L.Lights + total.R.Lights == 0;
            Row(Fitted(Text(dark ? session.Counts().NoLight : total.Message,font,dark ? "Amber" : "Muted")));
            var info=session.ContinuityReport();
            Row(Fitted(Text($"中断 {info.Episodes} 次     自动恢复 {info.Automatic} 次     确认提示 {notices} 次",font-2,"Muted")));
        }
        var back = Btn("back","返回设置",Back,marked:result == null || Dirty);
        Row(result != null && !Dirty ? Strip(back,Btn("share","交给助手并关闭",HandBack,marked:true)) : back,line+4);
        return true;
    }

    private void SourceControls(View v)
    {
        cueHeading=Text("",font+8,"Mint",true);
        cueHeading.TextAlignment=TextAlignment.Center;
        Row(new Border {Margin=new Thickness(5,0,5,0),BorderBrush=ColorOf("Line"),
            BorderThickness=new Thickness(0,1,0,0),Child=Fitted(cueHeading)},compact?36:62);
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

        if (Dirty)
            Row(Strip(Btn("undo","撤销修改",Undo),Btn("save","保存设置",Save,marked:true)),line);
        else if (stage == Stage.Idle)
            Row(Strip(Fitted(Text(settings.HasFile ? "设置已保存" : "默认设置",font-2,"Mint")),
                Fitted(Text("每轮最长 5 分钟",font-2,"Muted"))),line);
        else if (supervised)
            Row(Btn("share","交给助手并关闭",HandBack,marked:true),line);
        else
            Row(Fitted(Text("可最小化运行，点「关闭识别」结束本轮。",font-2,"Muted")),line);
    }

    private void SourceStatus(View v)
    {
        bool running = stage == Stage.Active && v.Phase == Phase.Running;
        var info=stage==Stage.Active ? session.ContinuityReport() : default;
#if DESK_CHECK
        SourceLabel.Text = "构造验证";
#else
        SourceLabel.Text = "TCN 轻闭 B";
#endif
        long remaining = source == null ? 0 : Math.Max(0,source.First + Recognition.Limit - clock() + 999_999)/1_000_000;
        DeviceLabel.Text = stage == Stage.Active ? $"CPU  {remaining / 60:00}:{remaining % 60:00}" : "CPU · 不留图";
        RunState.Text = "●  " + (stage switch
        {
            Stage.Idle => "摄像头未开",
            Stage.Opening => "准备中",
            Stage.Ending => "正在关闭",
            Stage.Done => "已停止",
            _ when !running => "暂停 · 摄像头仍开",
            _ when confirming => "等待确认",
            _ when info.State is RecoveryState.Relax or RecoveryState.Stabilizing => "自动恢复中",
            _ when v.Target == 0 => "寻找双眼",
            _ => "识别中"
        });
        RunState.Foreground = ColorOf(running && v.Target > 0 ? "Mint" : stage == Stage.Idle ? "Muted" : "Amber");
        noticeText.Foreground = ColorOf(problem != null || Dirty ? "Amber" : "Muted");
        noticeText.Text = stage switch
        {
            Stage.Opening => "请自然看屏幕，双眼稳定后自动开始。",
            Stage.Ending => "正在等待摄像头和定位程序退出。",
            Stage.Done when Dirty => "修改尚未保存，请返回设置。退出会放弃修改。",
            Stage.Done when problem != null => "请返回设置，检查后重新开始。",
            Stage.Done when !supervised => "点「返回设置」可以再次开始。",
            Stage.Done => "交回才分享汇总。仅退出会丢弃统计。",
            _ when problem != null => problem,
            _ when retryEdit => "状态已变化，原设置已保留，请重新选择。",
            _ when timing != null => "点「应用」预览修改，再点「保存设置」。",
            _ when Dirty => "修改尚未保存。保存或撤销后可继续，退出会放弃修改。",
            _ when !v.Plan.LeftEye.Enabled && !v.Plan.RightEye.Enabled => "请绑定按键并打开动作开关。",
            Stage.Idle => "点「开始识别」才打开摄像头。请单独使用。",
            _ when !running => "动作已松开。点「继续识别」后确认当前目标。",
            _ when confirming => "",
            _ when v.Target == 0 => "已松开动作。自然看屏幕，等待双眼稳定。",
            _ when v.Reason == Cause.MouseTimeout && !v.Any => "鼠标保护已生效，动作已松开。",
            _ => $"中断 {info.Episodes} 次，自动恢复 {info.Automatic} 次。"
        };
#if DESK_CHECK
        // This build never discovers devices, even if launched by mistake.
        if (stage == Stage.Idle && !Dirty && problem == null && timing == null)
            noticeText.Text = "仅处理程序插画，不使用摄像头。";
        if (stage == Stage.Idle) RunState.Text = "●  未启动";
        if (stage == Stage.Active && !running) RunState.Text = "●  已暂停";
#endif
        if (stage is not (Stage.Idle or Stage.Active) || picker || timing != null || settings.Saved == null) return;
        if(cueHeading!=null)
        {
            cueHeading.Text=stage==Stage.Idle?"左右眼动作设置" :
                !running?"已暂停":confirming?(retryConfirmation?"定位刚有变化，请看向屏幕再点确认":"请点左侧「确认当前目标」"):
                v.Target==0?(info.Status.Length==0?"请自然看屏幕":info.Status):"识别亮灯与模拟动作";
            cueHeading.Foreground=ColorOf(!running || v.Target==0?"Muted":"Mint");
        }
        var total = session.Summary();
        for (int i=0;i<2;i++)
        {
            var side = i == 0 ? Left : Right;
            bool on = running && v.Light == side;
            lights[i].Text = Eye(side) + (on ? "  ●" : "  ○");
            lights[i].Foreground = ColorOf(on ? "Mint" : "Muted");
            var c = i == 0 ? total.L : total.R;
            counts[i].Text = $"亮灯 {c.Lights} 次   ·   动作 {c.Applied} 次";
        }
    }
}
