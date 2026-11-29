using System.Diagnostics;

namespace Rightpad.Receiver;

internal enum ReceiverPage { Overview, LeftHand, Controls, Motion, Layout, Diagnostics }

internal sealed class MainViewModel(ReceiverRuntime runtime, SettingsViewModel settings, StartupViewModel startup) : ObservableModel
{
    public ReceiverRuntime Runtime => runtime;
    private bool CinematicActive => Stats.ActiveMotionProfile == "C";
    private bool DirectReconstruction => runtime.ActiveMotionConfiguration.IsDirectReconstruction;
    private Cz1Cadence ActiveCz1Cadence => runtime.CaptureCz1CadenceState()?.Active ?? Settings?.Cz1.ActiveCadence ?? Cz1Cadences.Default;
    public string MotionQuantizerName => CinematicActive ? "quantizer=Java-compatible rounding" : $"quantizer={MotionModes.QuantizerName(runtime.ActiveMotionMode)}";
    private string CParametersText => (runtime.CaptureCz1State()?.Active ?? Settings?.CommittedSettings.Cz1 ?? Cz1Parameters.Default).Description;
    public string MotionModeName => CinematicActive ? $"C-Z1 / Reconstruction 12 ms / zhq-derived servo / {CParametersText} / {Cz1Cadences.StepDescription(ActiveCz1Cadence)} / true glide" : runtime.ActiveMotionMode switch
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
            if (CinematicActive) return $"C-Z1: fixed zhq-derived servo, {CParametersText}. {Cz1Cadences.StepDescription(ActiveCz1Cadence)} ({Cz1Cadences.SnapDescription(ActiveCz1Cadence)}), Java-compatible rounding and true glide after the UP playout marker. Cadence and C parameter changes wait for an idle chain; Sensitivity applies after Save.";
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
    public int? ActiveTauMs => DirectReconstruction ? null : runtime.CaptureActiveRuntimeSnapshot()?.Motion.FiniteCriticalTauMs;
    public int? ActiveSupportMs => DirectReconstruction ? null : runtime.CaptureActiveRuntimeSnapshot()?.Motion.FiniteCriticalSupportMs;
    public string ActiveMotionText => CinematicActive ? $"Active C-Z1: Reconstruction 12 ms · zhq-derived servo · {CParametersText} · {Cz1Cadences.StepDescription(ActiveCz1Cadence)} · Java-compatible rounding · true glide" : ActiveTauMs is int tau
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
        }
    }
    internal RemoteLayoutClient? LayoutClient => runtime.Layout;
    public SettingsViewModel Settings { get; } = settings;
    public string ModeStatus => runtime.ModeStatus;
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
    public string SelectedTouchModeText => "Selected：" + TouchModes.Label(Settings.CommittedSettings.TouchMode);
    private string activeTouchModeText = "Active：Receiver stopped", pendingTouchModeText = "";
    public string ActiveTouchModeText => activeTouchModeText;
    public string PendingTouchModeText => pendingTouchModeText;
    public string TouchModeNotice => runtime.UsesLocalTouchMode
        ? "选择后自动保存；触摸或未完成运动期间，将在安全空闲时生效。"
        : "当前使用显式开发模式覆盖；生产触控模式选择器未启用。";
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
    public void Refresh()
    {
        var snapshot = runtime.CaptureSnapshot();
        Stats.Refresh(snapshot, Stopwatch.GetTimestamp());
        if (windowForeground && CurrentPage == ReceiverPage.Overview) UpdateBatteryView();
        Set(ref activeTouchModeText, snapshot.ActiveTouchMode is { } active
            ? "Active：" + TouchModes.Label(active) : "Active：" + (runtime.UsesLocalTouchMode ? snapshot.RuntimeState.ToString() : "开发模式 " + snapshot.MotionModeName), nameof(ActiveTouchModeText));
        Set(ref pendingTouchModeText, snapshot.PendingTouchMode is { } pending
            ? "Pending：" + TouchModes.Label(pending) + "（等待当前运动完成）" : "", nameof(PendingTouchModeText));
        bool wasRunning = running;
        bool wasStarting = starting;
        running = snapshot.RuntimeState == ReceiverState.Running;
        starting = snapshot.RuntimeState == ReceiverState.Starting;
        if (running != wasRunning || starting != wasStarting) { Changed(nameof(ActionText)); Changed(nameof(IsStopped)); }
        Set(ref canToggle, !busy && snapshot.RuntimeState != ReceiverState.Stopping, nameof(CanToggle));
        Settings.RefreshNotice();
        Changed(nameof(ModeStatus));
        Settings.Cz1.Refresh(runtime.CaptureCz1State(), runtime.CaptureCz1CadenceState());
        foreach (string name in new[] { nameof(ActiveTauMs), nameof(ActiveSupportMs), nameof(ActiveMotionText),
            nameof(RestartRequired), nameof(CanRestart),
            nameof(IsRestarting), nameof(RestartText), nameof(RestartError), nameof(MotionExplanation),
            nameof(MotionQuantizerName), nameof(MotionModeName), nameof(CanSelectTouchMode),
            nameof(SelectedTouchModeText), nameof(TouchModeNotice) }) Changed(name);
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
        restartError = "";
        Settings.SetRestarting(true);
        Refresh();
        try
        {
            var result = await runtime.RestartAsync();
            restartError = result.Error ?? "";
        }
        finally
        {
            busy = isRestarting = false;
            Settings.SetRestarting(false);
            Refresh();
        }
    }
}
