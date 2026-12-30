using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.Portable;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private const string ConfirmLabel = "确认当前目标";
    private readonly ActionSettings settings;
    private readonly Func<LocalStore> open;
    private readonly Func<bool> desktop;
    private readonly string? previous;
    private readonly TextBlock[] lights = new TextBlock[2], counts = new TextBlock[2];
    private readonly List<string> ledger = [];
    private Recognition? source;
    private Window? window;
    private enum Stage { Idle, Opening, Active, Ending, Done }
    private Stage stage;
    private string? problem, reload;
    private bool exiting, share, restart, savedNow, matched;
    private int background, resumes, saved;
    private int? away;
    private long returnAt;
    private WindowState before;
    private bool SupportsCover => false;
    private bool CanEdit => settings.Saved != null && stage is Stage.Idle or Stage.Active &&
        rendered.Phase is Phase.Paused or Phase.Running;
    private bool Dirty => settings.Saved != null && settings.Saved != session.Read().Plan;
    private bool HasReport => previous != null || ledger.Count != 0;
    private string Fingerprint => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new { settings.HasFile, settings.Saved })));

    internal Panel(ActionSettings file, Func<LocalStore> open, Func<bool> desktop, string? previous = null)
    {
        settings = file;
        this.open = open;
        this.desktop = desktop;
        this.previous = previous;
        clock = Session.Micros;
        session = new Session();
        try { ReadSettings(); BuildPanel(); }
        catch { Dispose(); throw; }
    }

    internal void ShowDesk()
    {
        window = CreateWindow("rightpad · 面部辅助输入 · 仅模拟");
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

    // Only a local, redirected supervisor receives the in-memory continuation.
    // An ordinary Exit (including the window close box) discards all results.
    internal void Finish()
    {
        if (!share && !restart) { Console.WriteLine("DISCARD"); return; }
        foreach (var line in ledger) Console.WriteLine(line);
        Console.WriteLine($"SETTINGS {saved},{(settings.HasFile ? 1 : 0)},{(previous == null ? 0 : matched ? 1 : 2)}");
        Console.WriteLine(share ? "SHARE" : "REOPEN " + Fingerprint);
    }

    private void ReadSettings()
    {
        try
        {
            var plan = settings.Load();
            if (!session.Apply(session.Read().Version,plan)) throw new InvalidOperationException();
            problem = null;
            if (previous != null)
            {
                matched = previous == Fingerprint;
                reload = matched ? settings.HasFile ? "已重开，已核对保存的设置。" : "已重开，仍为默认设置。"
                    : "重开后设置有变化，请先核对。";
            }
        }
        catch { problem = "动作设置读取失败，原文件未改动。"; }
    }

    private void Save()
    {
        var v = session.Read();
        if (v.Phase != Phase.Paused || v.Version != rendered.Version || !CanEdit) return;
        try
        {
            settings.Save(v.Plan);
            problem = null;
            saved++;
            savedNow = true;
        }
        catch { problem = "保存失败，原设置未改动。请重试或撤销修改。"; }
        Render();
    }

    private void Undo()
    {
        if (settings.Saved == null || session.Read().Phase != Phase.Paused) return;
        session.Apply(session.Read().Version,settings.Saved);
        problem = null;
        retryEdit = savedNow = false;
        Render();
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
        if (!HasReport || source != null) return;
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

    private void TryBackground()
    {
        if (stage != Stage.Active || session.Read() is not { Phase: Phase.Running, Target: > 0 }) return;
        returnAt = clock() + 4_000_000;
        if (window != null)
        {
            before = window.WindowState;
            window.WindowState = WindowState.Minimized;
        }
    }

    private void RestoreWindow()
    {
        if (returnAt == 0) return;
        returnAt = 0;
        if (window is { WindowState: WindowState.Minimized }) window.WindowState = before;
        RecordBackground(false);
    }

    private void OnFault() => source?.Close(rendered.Reason.ToString());

    private void Power()
    {
        if (Dirty || timing != null || !CanEdit) return;
        problem = null;
        savedNow = false;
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
                source = new Recognition(session,open,desktop);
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
        savedNow = false;
    }

    private void Stop()
    {
        if (source == null || stage == Stage.Ending) return;
        source.Close();
        RestoreWindow();
        stage = Stage.Ending;
        Render();
    }

    private void Complete()
    {
        loop.Stop();
        var run = source!;
        run.Dispose();
        RestoreWindow();
        RecordBackground(false);
        source = null;
        var total = session.Summary();
        var phases = session.Counts();
        problem = run.Problem switch
        {
            "model" => "无法加载当前轻闭方案 B，未切换模型。",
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
        if (problem == null)
        {
            ledger.Add(total.Report(run.Ended - run.First) + $" {background},{resumes},{run.Confirmations} {phases.Report()}");
        }
        stage = Stage.Done;
        timing = null;
        picker = false;
        if (exiting) Exit();
        else Render();
    }

    private void Back()
    {
        if (source != null || stage != Stage.Done) return;
        var plan = session.Read().Plan;
        session.Dispose();
        session = new Session();
        if (!session.Apply(session.Read().Version,plan)) throw new InvalidOperationException();
        stage = Stage.Idle;
        problem = reload = null;
        savedNow = retryEdit = false;
        lastShown = null;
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
        if (stage == Stage.Opening && source.First > 0)
        {
            stage = Stage.Active;
            if (window is { IsActive:false }) RecordBackground(true);
            Render();
            return;
        }
        if (returnAt != 0 && clock() >= returnAt)
        {
            RestoreWindow();
            Pause(Cause.Paused);
            Render();
            return;
        }
        v = session.Read();
        if (rendered.Version != v.Version || rendered.Confirmation != v.Confirmation ||
            rendered.Phase != v.Phase) Render();
        else { rendered = v; Display(v); }
    }

    private void ConfigureFooter(bool running, bool canStart)
    {
        if (compact)
        {
            HeadingHeight.Height = new GridLength(rendered.Confirmation != null ? 36 : 48);
            Notice.Margin = new Thickness(4,0,4,0);
        }
        else Notice.Margin = new Thickness(4,8,4,0);
        PowerButton.Content = running ? "暂停识别" : stage == Stage.Active ? "继续识别" : "开始识别";
        PowerButton.IsEnabled = CanEdit && (running || canStart && !picker && !Dirty);
        ReleaseButton.IsEnabled = running;
        StopButton.IsEnabled = stage is Stage.Opening or Stage.Active;
        ExitButton.Content = "仅退出";
    }

    private bool ResultPanel()
    {
        if (settings.Saved == null)
        {
            Row(Fitted(Text("动作设置暂时不可用",font+3,"Amber",true)));
            Row(Btn("retry","重新读取设置",()=>{ ReadSettings(); Render(); },marked:true),line);
            if (HasReport) Row(Btn("share","交给助手并关闭",HandBack),line);
            return true;
        }
        if (stage is Stage.Opening or Stage.Ending)
        {
            Row(Fitted(Text(stage == Stage.Opening ? "正在准备识别，请自然看屏幕" : "正在关闭摄像头和定位程序",font+2,"Muted")));
            return true;
        }
        if (stage != Stage.Done) return false;
        var total = session.Summary();
        Row(Fitted(Text(problem ?? "识别已关闭，全部模拟动作已松开",font+2,problem == null ? "Mint" : "Amber",true)),line);
        if (problem == null)
        {
            foreach (var side in new[] { Left,Right })
            {
                var c = side == Left ? total.L : total.R;
                Row(Fitted(Text($"{Eye(side)}    亮灯 {c.Lights} 次    模拟动作 {c.Applied} 次",font+1)));
            }
            bool dark = total.L.Lights + total.R.Lights == 0;
            Row(Fitted(Text(dark ? session.Counts().NoLight : total.Message,font,dark ? "Amber" : "Muted")));
            Row(Fitted(Text($"后台有效帧 {background}     暂停 {total.Pauses} 次     继续 {resumes} 次",font-2,"Muted")));
        }
        else Row(Fitted(Text(HasReport ? "之前的完整统计仍可交回。" : "可以返回设置，检查后重新开始。",font,"Muted")));
        Row(Strip(Btn("back","返回设置",Back),Btn("reopen","重开并核对设置",()=>{ restart = true; Exit(); },
            HasReport && !Dirty && problem == null,marked:previous == null)),line);
        if (HasReport) Row(Btn("share","交给助手并关闭",HandBack,marked:true),line+4);
        return true;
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

        if (Dirty)
            Row(Strip(Btn("undo","撤销修改",Undo),Btn("save","保存设置",Save,marked:true)),line);
        else if (stage == Stage.Idle)
        {
            UIElement setting = settings.HasFile ? Fitted(Text("设置已保存",font-2,"Mint")) : Btn("save","保存设置",Save);
            Row(Strip(setting, HasReport ? Btn("share","交给助手并关闭",HandBack,marked:true) :
                Fitted(Text("每轮最长 5 分钟",font-2,"Muted"))),line);
        }
        else if (v.Phase == Phase.Running)
            Row(Btn("background","后台运行 4 秒后自动暂停",TryBackground,v.Target > 0),line);
        else
            Row(Fitted(Text($"已暂停   ·   后台有效帧 {background}   ·   摄像头仍开",font-2,"Amber")),line);
    }

    private void SourceStatus(View v)
    {
        bool running = stage == Stage.Active && v.Phase == Phase.Running;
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
            _ when v.Confirmation != null => "等待确认",
            _ when v.Target == 0 => "寻找双眼",
            _ => "识别中"
        });
        RunState.Foreground = ColorOf(running && v.Target > 0 ? "Mint" : stage == Stage.Idle ? "Muted" : "Amber");
        noticeText.Foreground = ColorOf(problem != null || Dirty ? "Amber" : "Muted");
        noticeText.Text = stage switch
        {
            Stage.Opening => "只读加载当前模型，启动摄像头。",
            Stage.Ending => "正在等待退出确认。",
            Stage.Done when Dirty => "设置未保存，请返回设置。仅退出会放弃修改。",
            Stage.Done when problem != null => HasReport ? "只交回之前完整的统计。" : "本轮没有可交回的统计。",
            Stage.Done when previous == null => "请点「重开并核对设置」，新窗口再交回。",
            Stage.Done => "交回才分享。仅退出会丢弃统计。",
            _ when problem != null => problem,
            _ when retryEdit => "状态已变化，原设置已保留，请重新选择。",
            _ when timing != null => "点「应用」预览修改，再点「保存设置」。",
            _ when Dirty => "设置未保存。保存或撤销后可继续。",
            _ when !v.Plan.LeftEye.Enabled && !v.Plan.RightEye.Enabled => "请绑定按键并打开动作开关。",
            Stage.Idle when savedNow => "设置已保存。点「开始识别」打开摄像头。",
            Stage.Idle => reload ?? "点「开始识别」后，左右眼各自然轻闭几次。",
            _ when !running => "动作已松开。点「继续识别」后确认当前目标。",
            _ when v.Confirmation != null => "",
            _ when v.Target == 0 => "请自然看屏幕，等待双眼稳定。",
            _ when v.Reason == Cause.MouseTimeout && !v.Any => "鼠标保护已生效，动作已松开。",
            _ => "左右眼各轻闭几次，中间放松。再点「关闭识别」。"
        };
        if (stage is not (Stage.Idle or Stage.Active) || picker || timing != null || settings.Saved == null) return;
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
