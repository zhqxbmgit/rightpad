using System.Diagnostics;

namespace Rightpad.Receiver;

internal enum ReceiverPage { Overview, LeftHand, Controls, Motion, Layout, Diagnostics }

internal sealed class MainViewModel(ReceiverRuntime runtime, SettingsViewModel settings, StartupViewModel startup) : ObservableModel
{
    public ReceiverRuntime Runtime => runtime;
    private bool LocalKernelActive => Stats.ActiveMotionProfile is "01" or "03" or "SmoothBrake";
    private bool CinematicActive => Stats.ActiveMotionProfile == "C";
    private MotionConfiguration? activeConfiguration;
    private Cz1Parameters? activeCz1;
    private Cz1Cadence activeCz1Cadence = Cz1Cadences.Default;
    private bool DirectReconstruction => activeConfiguration?.IsDirectReconstruction == true;
    public string MotionQuantizerName => LocalKernelActive || CinematicActive ? "quantizer=Java-compatible rounding" : $"quantizer={MotionModes.QuantizerName(runtime.ActiveMotionMode)}";
    private string CParametersText => (activeCz1 ?? Settings?.CommittedSettings.Cz1 ?? Cz1Parameters.Default).Description;
    public string MotionModeName => LocalKernelActive ? Stats.ActiveMotionKernel : CinematicActive ? $"C-Z1 / Reconstruction 12 ms / zhq-derived servo / {CParametersText} / {Cz1Cadences.StepDescription(activeCz1Cadence)} / true glide" : runtime.ActiveMotionMode switch
    {
        MotionMode.M_R1 => MotionModes.Mr1Algorithm,
        MotionMode.RESAMPLED_250HZ_BOXCAR_4MS => "RESAMPLED_250HZ / BOXCAR 4 ms / quantizer=Q0I",
        MotionMode.RESAMPLED_250HZ_BOXCAR_8MS => "RESAMPLED_250HZ / BOXCAR 8 ms / quantizer=Q0I",
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5 => "RESAMPLED_250HZ / FINITE CRITICAL K24-r5 / quantizer=Q0C",
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE => "RESAMPLED_250HZ / FINITE CRITICAL K24-r5 SETTLE / quantizer=Q0C",
        MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE => "RESAMPLED_500HZ / FINITE CRITICAL K24-r5 SETTLE / quantizer=Q0C",
        MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE => "M-F1 / Reconstruction 8 ms / RESAMPLED_1000HZ / FINITE CRITICAL SETTLE / quantizer=Q0C",
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K35_R4 => "RESAMPLED_250HZ / FINITE CRITICAL K35-r4 / quantizer=Q0C",
        _ => $"{runtime.ActiveMotionMode} / quantizer=Q0I"
    };
    public string MotionExplanation
    {
        get
        {
            if (LocalKernelActive) return Stats.ActiveMotionKernel;
            if (CinematicActive) return $"C-Z1: fixed zhq-derived servo, {CParametersText}. {Cz1Cadences.StepDescription(activeCz1Cadence)} ({Cz1Cadences.SnapDescription(activeCz1Cadence)}), Java-compatible rounding and true glide after the UP playout marker. Cadence and C parameter changes wait for an idle chain; Sensitivity applies after Save.";
            MotionConfiguration configuration = runtime.ActiveMotionConfiguration;
            return runtime.ActiveMotionMode switch
            {
        MotionMode.M_R1 => MotionModes.Mr1Algorithm + ". Sensitivity changes apply to new real displacement after Save. Saved Tau/Support are retained for the filtered baseline; they do not shape M-R1.",
        MotionMode.RAW => "RAW applies a fixed gain without filtering.",
        MotionMode.RESAMPLED_250HZ => "Experimental motion: 250 Hz output opportunities with a fixed 12 ms playback delay.",
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5 => "Experimental fixed K24-r5: 250 Hz, 12 ms playback, tau 24 ms, support 120 ms, Q0C. Sensitivity changes apply immediately after Save.",
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K24_R5_SETTLE => "Research K24-r5 SETTLE: 250 Hz, 12 ms playback, tau 24 ms, support 120 ms, Q0C. Earned movement settles after release; the next contact continues the unfinished movement. Sensitivity changes apply immediately after Save.",
        MotionMode.RESAMPLED_500HZ_FINITE_CRITICAL_K24_R5_SETTLE => "Research K24-r5 SETTLE: 500 Hz, 12 ms playback, tau 24 ms, support 120 ms, Q0C. Earned movement settles after release; the next contact continues the unfinished movement. Sensitivity changes apply immediately after Save.",
        MotionMode.RESAMPLED_1000HZ_FINITE_CRITICAL_K24_R5_SETTLE => $"M-F1 finite-critical SETTLE: fixed 1000 Hz, 8 ms reconstruction/playback, tau {configuration.FiniteCriticalTauMs} ms, support {configuration.FiniteCriticalSupportMs} ms, Q0C. Earned movement settles after release; the next contact continues the unfinished movement. Sensitivity changes apply immediately after Save. Tau and Support require a Receiver restart.",
        MotionMode.RESAMPLED_250HZ_FINITE_CRITICAL_K35_R4 => "Experimental fixed K35-r4: 250 Hz, 12 ms playback, tau 35 ms, support 140 ms, Q0C. Sensitivity changes apply immediately after Save.",
        _ => $"Experimental motion: 250 Hz output opportunities, fixed 12 ms playback delay and fixed {MotionModes.BoxcarWindowMs(runtime.ActiveMotionMode)} ms causal boxcar position average."
            };
        }
    }
    internal const ReceiverPage DefaultPage = ReceiverPage.Overview;
    private ReceiverPage currentPage = DefaultPage;
    private bool freezingHitchTrace;
    private string hitchTraceStatus = "Keeps up to 60 seconds in memory. Export only on manual freeze.";
    public bool CanFreezeHitchTrace => !freezingHitchTrace;
    public string HitchTraceStatus => hitchTraceStatus;
    public async Task FreezeHitchTraceAsync()
    {
        if (freezingHitchTrace) return;
        freezingHitchTrace = true;
        Changed(nameof(CanFreezeHitchTrace));
        Set(ref hitchTraceStatus, "Exporting hitch trace...", nameof(HitchTraceStatus));
        try
        {
            var result = await runtime.HitchTrace.FreezeAsync();
            Set(ref hitchTraceStatus, result.Error is null ? $"Saved: {result.Directory}" :
                $"Hitch export failed: {result.Error}", nameof(HitchTraceStatus));
        }
        catch (Exception e) { Set(ref hitchTraceStatus, $"Hitch export failed: {e.Message}", nameof(HitchTraceStatus)); }
        finally { freezingHitchTrace = false; Changed(nameof(CanFreezeHitchTrace)); }
    }
    private bool busy;
    private bool running;
    private bool starting;
    private bool canToggle = true;
    private bool isRestarting;
    private string restartError = "";
    public bool IsRestarting => isRestarting;
    public string RestartText => IsRestarting ? "Restarting..." : "Restart Receiver";
    public string RestartError => restartError;
    public int? ActiveTauMs => DirectReconstruction ? null : activeConfiguration?.FiniteCriticalTauMs;
    public int? ActiveSupportMs => DirectReconstruction ? null : activeConfiguration?.FiniteCriticalSupportMs;
    public string ActiveMotionText => LocalKernelActive ? Stats.ActiveMotionKernel : CinematicActive ? $"Active C-Z1: Reconstruction 12 ms · zhq-derived servo · {CParametersText} · {Cz1Cadences.StepDescription(activeCz1Cadence)} · Java-compatible rounding · true glide" : ActiveTauMs is int tau
        ? $"Active: Tau {tau} ms · Support {ActiveSupportMs} ms" : DirectReconstruction && running ? "Active: " + MotionModes.Mr1Algorithm + " · Tau N/A · Support N/A" : "Active: Receiver stopped";
    public bool RestartRequired => running && !DirectReconstruction && (ActiveTauMs != Settings.CommittedSettings.SmoothingTauMs ||
        ActiveSupportMs != Settings.CommittedSettings.SmoothingSupportMs);
    public bool CanRestart => RestartRequired && !Settings.IsSaving && !busy && !IsRestarting;
    public ReceiverPage CurrentPage
    {
        get => currentPage;
        set
        {
            if (currentPage == value) return;
            Set(ref currentPage, value);
            UpdateBatteryView();
            if (value is ReceiverPage.Diagnostics or ReceiverPage.Controls or ReceiverPage.Motion) Refresh();
        }
    }
    internal RemoteLayoutClient? LayoutClient => runtime.Layout;
    public SettingsViewModel Settings { get; } = settings;
    private string modeStatus = "";
    public string ModeStatus => modeStatus;
    private byte? leftPercent, rightPercent;
    private bool windowForeground;
    private PhoneBatteryLevels? visibleBatteries;
    private string leftDevice = "三星 Galaxy S21", rightDevice = "小米 14";
    public string LeftDeviceName => leftDevice;
    public string RightDeviceName => rightDevice;
    // WPF binds these values directly to the width of the icon's 100-unit fill track.
    public double? LeftBatteryPercent => leftPercent;
    public double? RightBatteryPercent => rightPercent;
    public bool CanRefreshBatteries => visibleBatteries is not null;
    internal void SetWindowForeground(bool value)
    {
        if (windowForeground == value) return;
        windowForeground = value;
        UpdateBatteryView();
    }

    internal void UpdateBatteryView(bool refresh = false)
    {
        var levels = windowForeground && CurrentPage == ReceiverPage.Overview ? runtime.PhoneBatteries : null;
        if (levels != visibleBatteries)
        {
            visibleBatteries?.SetOverviewActive(false);
            visibleBatteries = levels;
            visibleBatteries?.SetOverviewActive(true);
            Changed(nameof(CanRefreshBatteries));
        }
        else if (refresh) levels?.SetOverviewActive(true, refresh: true);

        var batteries = levels?.Read(Stopwatch.GetTimestamp()) ?? default;
        Set(ref leftPercent, batteries.Left?.Percent, nameof(LeftBatteryPercent));
        Set(ref rightPercent, batteries.Right?.Percent, nameof(RightBatteryPercent));
        Set(ref leftDevice, batteries.Left?.Model == 0 ? "左手手机" : "三星 Galaxy S21", nameof(LeftDeviceName));
        Set(ref rightDevice, batteries.Right?.Model == 0 ? "右手手机" : "小米 14", nameof(RightDeviceName));
    }
    public StartupViewModel Startup { get; } = startup;
    public RuntimeStatsViewModel Stats { get; } = new();
    public string ActionText => running ? "停止接收器" : starting ? "取消启动" : "启动接收器";
    public bool CanToggle => canToggle;
    public bool IsStopped => !running && !starting;
    public bool CanSelectTouchMode => runtime.UsesLocalTouchMode && !Settings.IsSaving && !busy && !IsRestarting;
    public string SelectedTouchModeText => "已选择　" + TouchModes.Label(Settings.CommittedSettings.TouchMode);
    private bool lastCanSelectTouchMode;
    private TouchMode? lastSelection;
    private string activeTouch = "接收器未运行", pendingTouch = "";
    public string ActiveTouchModeText => activeTouch;
    public string PendingTouchModeText => pendingTouch;
    public string TouchModeNotice => !runtime.UsesLocalTouchMode ? "开发模式已接管运动引擎。" :
        Settings.CommittedSettings.TouchMode == TouchMode.SmoothBrake
            ? "选择模式自动保存，当前动作结束后切换。"
            : "此模式固定使用 250 Hz。切回 M 可继续编辑草稿。";
    private void RefreshTouchMode(RuntimeStatsSnapshot s)
    {
        Settings.SmoothBrake.Observe(s);
        string active = s.ActiveTouchMode is { } mode
            ? $"正在使用　{TouchModes.Label(mode)} · {s.NativeOutputCadence}"
            : s.RuntimeState != ReceiverState.Running ? "接收器未运行"
            : !s.LocalTouchModeEnabled ? "开发模式　" + s.MotionModeName : "等待运动引擎启动";
        string pending = s.PendingTouchMode is { } next
            ? "等待生效　" + TouchModes.Label(next) + (next == TouchMode.SmoothBrake && s.SelectedSmooth is { } m
                ? " · " + Cz1Cadences.Label(m.Cadence) : " · 250 Hz")
            : s.ActiveSmooth is { } current && s.SelectedSmooth is { } request && current != request
                ? "等待生效　" + Cz1Cadences.Label(request.Cadence) +
                    (current.Parameters != request.Parameters ? " · 新 M 参数" : "") : "";
        Set(ref activeTouch, active, nameof(ActiveTouchModeText));
        Set(ref pendingTouch, pending, nameof(PendingTouchModeText));
        if (lastSelection != Settings.CommittedSettings.TouchMode)
        {
            lastSelection = Settings.CommittedSettings.TouchMode;
            Changed(nameof(SelectedTouchModeText));
            Changed(nameof(TouchModeNotice));
        }
    }
    public async Task<bool> SelectTouchModeAsync(TouchMode mode)
    {
        if (!CanSelectTouchMode) return false;
        try { return await Settings.SelectTouchModeAsync(mode); }
        finally { Refresh(); }
    }
    public void SelectCz1Cadence(Cz1Cadence cadence)
    {
        Settings.Cz1.SelectCadence(cadence);
        Refresh();
    }
    private string sensitivityStatus = "";
    public string SensitivityStatus => sensitivityStatus;
    public void Refresh()
    {
        var snapshot = runtime.CaptureSnapshot();
        string previousProfile = Stats.ActiveMotionProfile;
        string previousKernel = Stats.ActiveMotionKernel;
        Stats.Refresh(snapshot, Stopwatch.GetTimestamp(), CurrentPage == ReceiverPage.Diagnostics);
        if (windowForeground && CurrentPage == ReceiverPage.Overview) UpdateBatteryView();
        if (CurrentPage == ReceiverPage.Controls) Set(ref modeStatus, runtime.ModeStatus, nameof(ModeStatus));
        RefreshTouchMode(snapshot);
        Set(ref lastCanSelectTouchMode, CanSelectTouchMode, nameof(CanSelectTouchMode));
        bool wasRunning = running;
        bool wasStarting = starting;
        running = snapshot.RuntimeState == ReceiverState.Running;
        if (CurrentPage is ReceiverPage.Motion or ReceiverPage.Diagnostics or ReceiverPage.Overview)
            Set(ref sensitivityStatus, running ? runtime.SensitivityStatus : "", nameof(SensitivityStatus));
        starting = snapshot.RuntimeState == ReceiverState.Starting;
        if (running != wasRunning || starting != wasStarting) { Changed(nameof(ActionText)); Changed(nameof(IsStopped)); }
        Set(ref canToggle, !busy && snapshot.RuntimeState != ReceiverState.Stopping, nameof(CanToggle));
        var parameters = runtime.CaptureCz1State();
        var cadence = runtime.CaptureCz1CadenceState();
        Settings.Cz1.Refresh(parameters, cadence);
        MotionConfiguration? configuration = running ? runtime.ActiveMotionConfiguration : null;
        var nextCz1 = CinematicActive ? parameters?.Active ?? Settings.CommittedSettings.Cz1 : null;
        var nextCadence = cadence?.Active ?? Settings.Cz1.ActiveCadence;
        bool motionChanged = previousKernel != Stats.ActiveMotionKernel || previousProfile != Stats.ActiveMotionProfile || configuration != activeConfiguration || nextCz1 != activeCz1 ||
            (CinematicActive && nextCadence != activeCz1Cadence);
        activeConfiguration = configuration;
        activeCz1 = nextCz1;
        activeCz1Cadence = nextCadence;
        if (motionChanged) Changed(nameof(ActiveMotionText));
        if (motionChanged)
        {
            Changed(nameof(MotionQuantizerName));
            Changed(nameof(MotionModeName));
            Changed(nameof(MotionExplanation));
        }
    }
    public async Task StartAsync()
    {
        busy = true; Refresh();
        try { await runtime.StartAsync(); }
        finally { busy = false; Refresh(); }
    }
    public async Task ToggleAsync(Func<bool> confirmStop)
    {
        if (!CanToggle) return;
        bool stop = !IsStopped;
        long runId = runtime.CaptureSnapshot().RunId;
        busy = true; Refresh();
        try
        {
            if (!stop) await runtime.StartAsync();
            else if (confirmStop() && runtime.CaptureSnapshot().RunId == runId) await runtime.StopAsync();
        }
        finally { busy = false; Refresh(); }
    }
    public async Task RestartAsync()
    {
        if (!CanRestart) return;
        busy = isRestarting = true;
        Set(ref restartError, "", nameof(RestartError));
        Settings.SetRestarting(true);
        Refresh();
        try
        {
            var result = await runtime.RestartAsync();
            Set(ref restartError, result.Error ?? "", nameof(RestartError));
        }
        finally
        {
            busy = isRestarting = false;
            Settings.SetRestarting(false);
            Refresh();
        }
    }
}
