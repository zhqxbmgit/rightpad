using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.Portable;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private const string ConfirmLabel = "确认模拟目标";
#if DESK_CHECK
    private const string ModelLabel = "构造模型";
    private const string LoadLabel = "加载构造模型";
#else
    private const string ModelLabel = "轻闭方案 B";
    private const string LoadLabel = "只读加载轻闭方案 B";
#endif
    private readonly ActionSettings settings;
    private readonly Func<LocalStore> open;
    private readonly Func<bool> desktop;
    private readonly bool manual;
    private Simulation source;
    private bool started;
    private string? problem;
    private bool savedNow;
    private TextBlock? summary;
    private readonly TextBlock[] lamps = new TextBlock[2];
    private bool SupportsCover => false;
    private bool CanEdit => settings.Saved != null && rendered.Phase is Phase.Paused or Phase.Running;
    private bool Dirty => settings.Saved != null && settings.Saved != session.Read().Plan;

    internal Panel(ActionSettings file, Func<LocalStore> open, Func<bool> desktop, Func<long>? artificial = null)
    {
        settings = file;
        this.open = open;
        this.desktop = desktop;
        manual = artificial != null;
        clock = artificial ?? Session.Micros;
        session = NewSession();
        source = new Simulation(session, clock, desktop);
        try { ReadSettings(); BuildPanel(); }
        catch { Shutdown(); throw; }
    }

    private Session NewSession() => manual ? new Session(clock) : new Session();

    internal void ShowDesk()
    {
        var window = CreateWindow("rightpad · 面部辅助输入 · 仅模拟");
        window.Closing += (_, _) => Shutdown();
        try { window.ShowDialog(); }
        finally { Shutdown(); }
    }

    private void Shutdown()
    {
        if (disposed) return;
        loop.Stop();
        try { source.Dispose(); }
        finally { Dispose(); }
    }

    private void ReadSettings()
    {
        try
        {
            var plan = settings.Load();
            if (!session.Apply(session.Read().Version, plan)) throw new InvalidOperationException();
            problem = null;
        }
        catch { problem = "无法读取动作设置。已停止模拟，原文件未改动。"; }
    }

    private void Save()
    {
        var v = session.Read();
        if (!Dirty || v.Phase != Phase.Paused || v.Version != rendered.Version) return;
        try
        {
            settings.Save(v.Plan);
            problem = null;
            savedNow = true;
        }
        catch { problem = "保存失败，原设置未改动。请重试或撤销修改。"; }
        Render();
    }

    private void Undo()
    {
        if (settings.Saved == null || session.Read().Phase != Phase.Paused) return;
        session.Apply(session.Read().Version, settings.Saved);
        problem = null;
        retryEdit = savedNow = false;
        Render();
    }

    private void LoadModel()
    {
        if (started || Dirty || source.Loaded || !CanEdit) return;
        try
        {
            source.Load(open());
            problem = null;
        }
        catch { problem = $"无法加载{ModelLabel}。请检查当前版本，未切换模型。"; }
        Render();
    }

    private void Exit() { Shutdown(); closeWindow?.Invoke(); }
    private void ResetPose() => source.Set(None, default);
    private void Deactivate()
    {
        // A normal change of foreground window must not stop background simulation.
        if (session.Read().Phase == Phase.Running && !desktop())
        {
            session.Interrupt(Cause.Control);
            Render();
        }
    }
    private void OnFault()
    {
        loop.Stop();
        source.Dispose();
        // An external control fault releases synchronously before Schedule.
        // Let the existing observer account for that release even with no producer left.
        session.Tick();
    }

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
            started = true;
            source.Start(rendered.Version, manual);
            if (!manual) loop.Start();
        }
        Render();
    }

    private void Pause(Cause cause)
    {
        loop.Stop();
        source.Pause(cause);
        problem = null;
        savedNow = false;
    }

    private void Stop()
    {
        loop.Stop();
        var plan = session.Read().Plan;
        source.Dispose();
        session.Dispose();
        session = NewSession();
        source = new Simulation(session, clock, desktop);
        if (!session.Apply(session.Read().Version, plan)) throw new InvalidOperationException();
        picker = started = retryEdit = savedNow = false;
        timing = null;
        problem = null;
        Render();
    }

    private void Step()
    {
        if (disposed) return;
        var v = session.Read();
        if (v.Phase == Phase.Running) session.Pulse(v.Version);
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
            Notice.Margin = new Thickness(4, 0, 4, 0);
        }
        else Notice.Margin = new Thickness(4, 8, 4, 0);
        PowerButton.Content = running ? "暂停模拟" : started ? "继续模拟" : "开始模拟";
        PowerButton.IsEnabled = running || canStart && CanEdit && !picker && !Dirty;
        ReleaseButton.IsEnabled = running;
        StopButton.Content = "关闭模拟";
        StopButton.IsEnabled = started || source.Loaded || rendered.Phase == Phase.Faulted;
    }

    private bool ResultPanel()
    {
        summary = null;
        if (settings.Saved == null)
        {
            Row(Fitted(Text("动作设置暂时不可用", font + 3, "Amber", true)));
            Row(Btn("retry", "重新读取设置", () => { ReadSettings(); Render(); }, marked: true), line);
            return true;
        }
        if (rendered.Phase != Phase.Faulted) return false;
        Row(Fitted(Text("模拟已停止，全部动作已松开", font + 3, "Amber", true)));
        Row(Fitted(Text("点「关闭模拟」清空本轮，再手动开始。", font, "Muted")));
        return true;
    }

    private void SourceControls(View v)
    {
        bool ready = v is { Phase: Phase.Running, Target: > 0, NeedConfirmation: false };
        summary = Text("", font - 1, "Muted");
        Row(Fitted(summary), compact ? 32 : 56);
        Button Pose(string id, int i, Intent side)
        {
            var button = Btn(id, "模拟" + Eye(side) + "闭合", () => source.Set(side, v.Version), ready);
            lamps[i] = Text("", font, null, true);
            button.Content = Fitted(lamps[i]);
            return button;
        }
        Row(Strip(Pose("left", 0, Left), Btn("rest", "放松", ResetPose, ready),
            Pose("right", 1, Right)));
        if (Dirty)
        {
            Row(Strip(Btn("undo", "撤销修改", Undo), Btn("save", "保存设置", Save, marked: true)), line);
        }
        else if (!source.Loaded && !started)
        {
            Row(Strip(Fitted(Text(settings.HasFile ? "设置已保存" : "默认设置", font - 2, "Mint")),
                Btn("load", LoadLabel, LoadModel, size: font - 2)), line);
        }
        else
        {
            string tip = ready ? "点选闭眼后保持，点「放松」结束。" :
                v.NeedConfirmation && v.Phase == Phase.Running ? "请确认左侧的模拟目标。" :
                "点底部按钮开始或继续模拟。";
            Row(Fitted(Text(tip, font - 2, "Muted")), line);
        }
    }

    private void SourceStatus(View v)
    {
        bool running = v.Phase == Phase.Running;
        RunState.Text = "●  " + (v.Phase switch
        {
            Phase.Faulted => "模拟已停止",
            Phase.Running when v.NeedConfirmation => "等待确认",
            Phase.Running when v.Target == 0 => "准备中",
            Phase.Running => "模拟中",
            _ when Dirty => "设置未保存",
            _ when started => "已暂停",
            _ => "未启动"
        });
        SourceLabel.Text = source.Loaded ? ModelLabel + "已加载" : "示例动作";
        DeviceLabel.Text = "CPU · 无摄像头";
        RunState.Foreground = ColorOf(v.Phase == Phase.Faulted || v.NeedConfirmation || Dirty || problem != null
            ? "Amber" : running ? "Mint" : "Muted");
        noticeText.Foreground = ColorOf(problem != null || Dirty || v.Phase == Phase.Faulted ? "Amber" : "Muted");
        noticeText.Text = v.Phase == Phase.Faulted ? v.Reason switch
        {
            Cause.Control => "桌面已锁定或不可用。返回后请手动重启模拟。",
            Cause.Heartbeat => "面板响应超时，已松开全部动作。",
            Cause.NoProgress => "输入更新中断，已松开全部动作。",
            Cause.Prediction => "识别结果异常，已松开全部动作。",
            _ => "模拟异常，已松开全部动作。"
        } : problem ?? (v switch
        {
            _ when retryEdit => "状态已变化，原设置已保留，请重新选择。",
            _ when timing != null => "点「应用」预览修改，再点「保存设置」。",
            _ when Dirty => "修改尚未保存。保存或撤销后可继续，退出会放弃修改。",
            _ when !v.Plan.LeftEye.Enabled && !v.Plan.RightEye.Enabled => "请先绑定按键，再打开对应的动作开关。",
            { Phase: Phase.Paused } when started => savedNow ? "设置已保存。点「继续模拟」恢复。" : "已暂停，全部动作已松开。",
            { Phase: Phase.Running, Confirmation: not null } => "",
            { Phase: Phase.Running, NeedConfirmation: true } => "已松开动作，等待模拟目标稳定。",
            { Reason: Cause.MouseTimeout, Any: false } => "鼠标保护已生效，全部动作已松开。",
            _ when source.Loaded => LoadedTip,
            _ when running => "可以最小化，模拟会在后台继续。",
            _ => "用右侧按钮演练动作。更改设置后请保存。"
        });
        if (summary == null) return;
        var totals = session.Summary();
        summary.Text = $"亮灯 / 模拟动作       左眼 {totals.L.Lights} / {totals.L.Applied}       右眼 {totals.R.Lights} / {totals.R.Applied}";
        for (int i = 0; i < 2; i++)
        {
            var side = i == 0 ? Left : Right;
            bool on = running && v.Light == side;
            lamps[i].Text = (on ? "●  " : "○  ") + Eye(side) + "闭合";
            lamps[i].Foreground = ColorOf(on ? "Mint" : "Muted");
        }
    }

#if DESK_CHECK
    private const string LoadedTip = "构造模型只处理生成的双眼数据，可最小化运行。";
#else
    private const string LoadedTip = "当前模型已只读核验。按钮演练使用示例信号，不取景。";
#endif
}
