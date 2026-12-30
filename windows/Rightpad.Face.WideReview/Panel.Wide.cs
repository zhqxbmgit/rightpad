using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private const string ConfirmLabel = "确认当前目标";
    private readonly Neural model;
    private readonly Func<bool> desktop;
    private readonly TextBlock[] lights = new TextBlock[2], counts = new TextBlock[2];
    private string? result, diagnostic;
    private TextBlock? cueHeading;
    private bool confirming, retryConfirmation, mouseStarted;
    private Request? atPress;
    private int notices;

    // A visible question is stable across changes to the short-lived candidate.
    // A click is never carried forward to a later request.
    private bool NeedsNotice(View v) => stage==Stage.Active && v.Phase==Phase.Running &&
        v.NeedConfirmation && v.Target==0 && (v.Confirmation!=null ||
        confirming && session.ContinuityReport().State==RecoveryState.Finding);

    private void RememberPress()
    {
        mouseStarted=true;
        atPress=rendered.Confirmation;
    }

    private void ConfirmationControl()
    {
        var visible=NeedsNotice(rendered);
        if(visible && !confirming) notices++;
        confirming=visible;
        mouseStarted=false;
        atPress=null;
        if(!visible) { retryConfirmation=false; return; }
        var confirm=Btn("confirm",ConfirmLabel,SelectCurrent,marked:true);
        confirm.PreviewMouseLeftButtonDown+=(_,_)=>RememberPress();
        confirm.Height=line;
        Notice.Children.Add(confirm);
    }

    private void SelectCurrent()
    {
        var choice=mouseStarted?atPress:rendered.Confirmation;
        mouseStarted=false;
        atPress=null;
        if(choice is { } current && current==rendered.Confirmation && current==session.Read().Confirmation)
        {
            retryConfirmation=false;
            source?.Confirm(current);
#if DESK_CHECK
            if(source==null) selectedForCheck=current;
#endif
        }
        else
        {
            retryConfirmation=true;
            Display(rendered);
        }
    }
    private readonly Retest trial=new();
    private Early early;
    private string EarlyLabel=>early switch
    {
        Early.Repeated=>"中断频繁，已提前停止",
        Early.Manual=>"多次需要确认，已提前停止",
        Early.Waiting=>"等待恢复过久，已提前停止",
        Early.Unstable=>"持续不稳定，已提前停止",
        Early.Preparing=>"取景未稳定，已提前停止",
        _=>"识别已关闭，全部模拟动作已松开"
    };
    private int cue=-1;
    private long cueTime, lastTick;
    private bool advancing;
    private bool GuidedDone => cue>=ProbeTrace.Cues.Length;
    private string CueLabel => cue<0 ? "请自然看屏幕" : GuidedDone ? "提示结束   ·   自由试灯" :
        cue==0 ? trial.Accepted<Retest.Intro ?
            $"自然眨眼   ·   还需 {(Retest.Intro-trial.Accepted+999_999)/1_000_000} 秒":"请放松，等待稳定" :
        $" {cue} / {ProbeTrace.Cues.Length-1}     " + (ProbeTrace.Cues[cue] switch {
            1=>"左眼轻闭一下",2=>"右眼轻闭一下",_=>"双眼自然放松"
        });
    private void Advance(View v)
    {
        long now=clock();
        if(stage!=Stage.Active || source==null || source.Closing)return;
        bool foreground=!picker && timing==null && (window?.IsActive??true);
        bool active=v.Phase==Phase.Running && v.Target!=0 && foreground;
        var info=session.ContinuityReport();
        early=trial.Tick(now,v.Phase==Phase.Running,foreground && cue>=0,v.Target!=0,
            info.Episodes,info.Manual-info.ManualCauses[(int)Recheck.Explicit]);
        if(early!=Early.None){Stop();return;}
        if(active && advancing && lastTick!=0) cueTime+=Math.Clamp(now-lastTick,0,100_000);
        lastTick=now;
        advancing=active;
        if(!active || GuidedDone || cue<0 && session.Summary().Frames==0) return;
        if(cue==0 && !trial.Passed || cue>0 && cueTime<ProbeTrace.Duration(cue)) return;
        cue++;
        cueTime=0;
        source!.Probe.Show(cue,now);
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
    private bool CanEdit => stage is Stage.Idle or Stage.Active &&
        rendered.Phase is Phase.Paused or Phase.Running;

    internal Panel(Neural model, Func<bool> desktop)
    {
        this.model = model;
        this.desktop = desktop;
        clock = Session.Micros;
        session = new Session();
        try
        {
            session.EnableContinuity();
            if (!model.Empty || !session.Apply(session.Read().Version, Plan.DefaultTaps))
                throw new InvalidOperationException();
            BuildPanel();
        }
        catch { Dispose(); throw; }
    }

    internal void ShowDesk()
    {
        window = CreateWindow("rightpad · Wide 自然眨眼与右眼复验 · 仅模拟");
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
            Console.WriteLine("READY retest");
        }
    }

    internal void Finish(string summary)
    {
        if (!share || result == null || diagnostic == null || problem != null) { Console.WriteLine("DISCARD"); return; }
        Console.WriteLine(result);
        Console.WriteLine("REPLAY " + summary);
        Console.WriteLine("DIAG " + diagnostic);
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
        if (exiting || !(stage == Stage.Active && session.Summary().Frames > 0 || stage == Stage.Done && result != null)) return;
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
        if (timing != null || !CanEdit) return;
        problem = null;
        if (session.Read().Phase == Phase.Running) Pause(Cause.Paused);
        else
        {
            if (picker ||
                !rendered.Plan.LeftEye.Enabled && !rendered.Plan.RightEye.Enabled) return;
            if (source == null)
            {
                stage = Stage.Opening;
                background = resumes = 0;
                away = null;
                source = new Recognition(session,model,desktop);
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
        if(run.PreparationEnded)early=Early.Preparing;
        bool noActions=early!=Early.None && total.Frames==0 && total.Balanced &&
            total.L.Equals(default(SideTotals)) && total.R.Equals(default(SideTotals));
        var phases = session.Counts();
        problem = run.Problem switch
        {
            "model" => "临时模型未就绪，已停止。",
            "locator" => "定位程序未就绪，已停止。",
            "camera" => "摄像头未就绪或取景意外中断。",
            "desktop" => "桌面不可用，已停止识别。",
            "Heartbeat" or "NoProgress" => "更新超时，已停止并松开动作。",
            "release" => "退出核对未通过，本轮不交回。",
            null when !noActions && total.Frames == 0 => "本轮没有有效识别帧。",
            null when !noActions && !total.Complete || session.Read().Any => "动作核对未通过，本轮不交回。",
            null when !phases.Matches(total) => "判定帧与亮灯核对未通过。",
            null => null,
            _ => "定位或识别中断，全部模拟动作已松开。"
        };
        if (problem == null)
        {
            diagnostic=run.Probe.Summarize(session,GuidedDone,run.Confirmations,notices,trial,early,run.Blink);
            result = total.Report(run.Ended - run.Started) + $" {background},{resumes},{run.Confirmations} {phases.Report()}";
        }
        stage = Stage.Done;
        timing = null;
        picker = false;
        if (exiting) Exit();
        else Render();
    }

    private void Step()
    {
        if (disposed || source == null) return;
        source.Pulse();
        var v = session.Read();
        if (v.Phase == Phase.Running) session.Pulse(v.Version);
        if (source.Done) { Complete(); return; }
        if (source.Closing && stage != Stage.Ending) { Stop(); return; }
        if (stage == Stage.Opening && source.First > 0)
        {
            stage = Stage.Active;
            if (window is { IsActive:false }) RecordBackground(true);
            Render();
            return;
        }
        v = session.Read();
        Advance(v);
        if(stage==Stage.Active) Refresh(v);
    }

    private void Refresh(View v)
    {
        // Losing a candidate still clears every safety token. Only the mounted
        // controls, their dimensions and text survive a single manual wait.
        var show=NeedsNotice(v);
        if (confirming!=show || rendered.Phase!=v.Phase ||
            !show && rendered.Version!=v.Version) Render();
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
        PowerButton.IsEnabled = CanEdit && (running || canStart && !picker);
        ReleaseButton.IsEnabled = running;
        StopButton.IsEnabled = stage is Stage.Opening or Stage.Active;
        ExitButton.Content = "仅退出";
    }

    private bool ResultPanel()
    {
        if (stage is Stage.Opening or Stage.Ending)
        {
            Row(Fitted(Text(stage == Stage.Opening ? "正在准备识别，请自然看屏幕" : "正在关闭摄像头和定位程序",font+2,"Muted")));
            return true;
        }
        if (stage != Stage.Done) return false;
        var total = session.Summary();
        Row(Fitted(Text(problem ?? EarlyLabel,font+2,problem == null && early==Early.None ? "Mint" : "Amber",true)),line);
        if (problem == null)
        {
            foreach (var side in new[] { Left,Right })
            {
                var c = side == Left ? total.L : total.R;
                Row(Fitted(Text($"{Eye(side)}    亮灯 {c.Lights} 次    模拟动作 {c.Applied} 次",font+1)));
            }
            bool dark = total.L.Lights + total.R.Lights == 0;
            Row(Fitted(Text(early!=Early.None ? "动作已松开，请直接交回统计" :
                dark ? session.Counts().NoLight : total.Message,font,dark ? "Amber" : "Muted")));
            var info=session.ContinuityReport();
            Row(Fitted(Text($"中断 {info.Episodes} 次     自动恢复 {info.Automatic} 次     确认提示 {notices} 次",font-2,"Muted")));
        }
        if (result != null) Row(Btn("share","交给助手并关闭",HandBack,marked:true),line+4);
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

        if (stage == Stage.Idle)
            Row(Fitted(Text("稳定后先试右眼   ·   中断频繁会自动停止",font-2,"Muted")),line);
        else
            Row(Btn("share","交给助手并关闭",HandBack,marked:true),line);
    }

    private void SourceStatus(View v)
    {
        bool running = stage == Stage.Active && v.Phase == Phase.Running;
        var info=session.ContinuityReport();
#if DESK_CHECK
        SourceLabel.Text = "构造验证";
#else
        SourceLabel.Text = "TCN Wide";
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
        noticeText.Foreground = ColorOf(problem != null ? "Amber" : "Muted");
        noticeText.Text = stage switch
        {
            Stage.Opening => "请自然看屏幕，双眼稳定后自动开始。",
            Stage.Ending => "正在等待摄像头和定位程序退出。",
            Stage.Done when problem != null => "本轮没有可交回的完整统计。",
            Stage.Done => "交回才分享汇总。仅退出会丢弃统计。",
            _ when retryEdit => "状态已变化，原设置已保留，请重新选择。",
            _ when timing != null => "点「应用」仅在本轮生效。",
            _ when !v.Plan.LeftEye.Enabled && !v.Plan.RightEye.Enabled => "请绑定按键并打开动作开关。",
            Stage.Idle => "点「开始识别」打开摄像头，跟随右侧提示。",
            _ when !running => "动作已松开。点「继续识别」后确认当前目标。",
            _ when confirming => "",
            _ when v.Target == 0 => "已松开动作。自然看屏幕，等待双眼稳定。",
            _ when cue<=0 => "自然看屏幕，正常眨眼即可，不用单眼闭合。",
            _ when !GuidedDone => "按右侧提示轻闭一次就睁开，不用使劲。",
            _ when v.Reason == Cause.MouseTimeout && !v.Any => "鼠标保护已生效，动作已松开。",
            _ => $"已自动恢复 {info.Automatic} 次。可自由试灯，试完直接交回。"
        };
        if (stage is not (Stage.Idle or Stage.Active) || picker || timing != null) return;
        if(cueHeading!=null)
        {
            cueHeading.Text=stage==Stage.Idle?"先自然眨眼约 10 秒" :
                !running?"已暂停":confirming?(retryConfirmation?"定位刚有变化，请看向屏幕再点确认":"请点左侧「确认当前目标」"):
                v.Target==0?(info.Status.Length==0?"请自然看屏幕":info.Status):CueLabel;
            cueHeading.Foreground=ColorOf(!running || v.Target==0?"Muted":
                !GuidedDone && cue>=0 && ProbeTrace.Cues[cue]!=0?"Amber":"Mint");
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
