using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow : Window
{
    private readonly ValidationWorkspace workspace;
    private readonly SignalRow[] rows;
    private readonly Button[] pages;
    private DispatcherTimer? playback;
    private readonly TimeProvider? clock;
    private long frame;
    private bool closed;
    private readonly Size normalSize;
    private static readonly DependencyProperty WorkAreaProperty = DependencyProperty.Register(
        "WorkArea",typeof(Rect),typeof(ValidationWindow),new PropertyMetadata(Rect.Empty,
            (window,change) =>
            {
                if (change.NewValue is Rect { IsEmpty:false } area)
                    ((ValidationWindow)window).FitWorkArea(area.Size);
            }));
    private ExampleVersion? released;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);
    private static readonly ExampleLimits Limits = new(TimeSpan.FromMilliseconds(500),
        Timeout, Timeout, Timeout, Timeout);

    internal ValidationWindow() : this(new MemoryValidationStore()) { }

    internal ValidationWindow(MemoryValidationStore store, Action<Action>? postReceipt = null, TimeProvider? clock = null)
    {
        this.clock = clock;
        workspace = new(store);
        this.postReceipt = postReceipt ?? (receipt => Dispatcher.BeginInvoke(DispatcherPriority.Background, receipt));
        InitializeComponent();
        normalSize = new(Width,Height);
        FitWorkArea(SystemParameters.WorkArea.Size);
        SetResourceReference(WorkAreaProperty,SystemParameters.WorkAreaKey);
        DpiChanged += (_, _) => FitWorkArea(SystemParameters.WorkArea.Size);
        rows = [LeftEye, RightEye, Brows, JawLeft, JawRight];
        for (int i = 0; i < rows.Length; i++)
        {
            var action = (FaceAction)i;
            rows[i].SetUp(Names[i], () => SelectAction(action), () => ToggleAction(action));
        }
        pages = [ActionsTab, CalibrationTab, CameraTab, PerformanceTab];
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal && GetValue(WorkAreaProperty) is Rect { IsEmpty:false } area)
                FitWorkArea(area.Size);
            PreviewVisibilityChanged();
        };
        IsVisibleChanged += (_, _) => PreviewVisibilityChanged();
        SelectPage(ActionsTab);
        Refresh();
    }

    internal ScheduledSimulation? Session => workspace.Simulation;

    // Use the normal layout as the resize floor. A reduced desktop work area
    // takes precedence so the bottom safety controls stay on screen.
    internal void FitWorkArea(Size area)
    {
        MinWidth = Math.Min(normalSize.Width,area.Width);
        MinHeight = Math.Min(normalSize.Height,area.Height);
        if (WindowState != WindowState.Normal) return;
        Width = Math.Clamp(Width,MinWidth,area.Width);
        Height = Math.Clamp(Height,MinHeight,area.Height);
    }

    // Reflow the status line and omit supplemental illustrations before reducing hit areas.
    private void Reflow(object sender, SizeChangedEventArgs e)
    {
        var size = e.NewSize;
        bool narrow = size.Width < 1120;
        bool shortView = size.Height < 640;
        bool large = size.Height >= 740 && size.Width >= 1260;
        double x = narrow ? 8 : 20, y = shortView ? 3 : 12;
        Body.Margin = new Thickness(x, y, x, y);
        FontSize = size.Width < 930 || size.Height < 555 ? 18 : large ? 23 : 20;
        PageHeading.FontSize = FontSize + 5;
        Play.Height = large ? 60 : 52;
        Tabs.Height = Footer.Height = large ? 62 : 52;
        ArrangePractice(size,large);
        ArrangePreview();
        compact = size.Height < 575;
        ActionTitle.Visibility = ThresholdBar.Visibility = Sensitivity.Visibility = Show(!compact);
        ActionName.FontSize = FontSize + 4;
        ActionTitle.Height = large ? 50 : 36;
        SensitivityRow.Height = compact ? new GridLength(0) : Star;
        // Cap the setting rows themselves so extra height cannot spread the buttons apart.
        bool stacked = size.Height >= 760;
        ThresholdRow.Height = stacked ? Star : GridLength.Auto;
        PracticeRow.Height = stacked ? new GridLength(1.36, GridUnitType.Star) : Star;
        PracticeHint.MaxHeight = stacked ? 112 : 58;
        Grid.SetRow(PracticeHelp, stacked ? 1 : 0);
        PracticeHelp.HorizontalAlignment = stacked ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        expanded = size.Height < 690 || size.Width < 1230;
        PlaceDetail();
        RefreshEditor();
        if (currentPage == CalibrationTab) CalibrationOverview();
        CameraLayout();
        RateRows.Rows = shortView ? 1 : 2;
        DetailsHeight.Height = new GridLength(shortView ? 1.48 : 1, GridUnitType.Star);
        LimitButton.Margin = new Thickness(0,2,shortView ? 4 : 0,2);
        PreviewRate.Margin = new Thickness(shortView ? 4 : 0,2,0,2);
        LimitTitle.Margin = RateTitle.Margin = new Thickness(0,0,0,shortView ? 24 : 0);
        Value1.Margin = Value2.Margin = new Thickness(0,shortView ? 24 : 0,0,0);
        Value1.HorizontalAlignment = Value2.HorizontalAlignment = shortView ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        LimitTitle.HorizontalAlignment = RateTitle.HorizontalAlignment = shortView ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        Metrics.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, size.Width < 980 ? 15d : Math.Min(FontSize,20));
        if (currentPage == CameraTab) CameraOverview();
        Refresh();
    }

    private void TabClicked(object sender, RoutedEventArgs e)
    {
        SelectPage((Button)sender);
        Refresh();
    }

    private void SelectPage(Button page)
    {
        currentPage = page;
        foreach (var button in pages) button.Tag = button == page ? "selected" : null;
        CloseDetail();
        RefreshPage();
    }

    private Button currentPage = null!;
    private void RefreshPage()
    {
        var page = currentPage;
        PreviewDirection.ScaleX = Trial.Mirror ? -1 : 1;
        Editor.Visibility = Show(page == ActionsTab);
        PerformanceHome.Visibility = Show(page == PerformanceTab);
        CalibrationHome.Visibility = Show(page == CalibrationTab);
        CameraHome.Visibility = Show(page == CameraTab);
        CameraLayout();
        RefreshEditor();
        if (page == CalibrationTab) CalibrationOverview();
        if (page == CameraTab) CameraOverview();
        if (page == PerformanceTab) PerformanceOverview();
    }

    private void PlayClicked(object sender, RoutedEventArgs e)
    {
        if (closed || region != null || !CanPlay) return;
        CloseDetail();
        bool stopping = Session?.Snapshot.Active == true;
        StopPlayback();
        workspace.StopExample();
        released = null;
        if (stopping) { RefreshPage(); Refresh(); return; }

        ResetSignals();
        workspace.StartExample(Limits, Only, clock);
        frame = 0;
        periodic = new();
        periodicCapture = Session!.Snapshot.Version.Capture;
        previewPacer = new();
        // This dispatcher supplies only synthetic frames. ScheduledSimulation owns all deadlines.
        playback = new DispatcherTimer(DispatcherPriority.Input) { Interval = ExampleInterval };
        playback.Tick += NextFrame;
        playback.Start();
        RefreshPage();
        SupplyPeriodicFrame();
    }

    // A 50 ms producer filtered to 15–19 Hz would only deliver every other
    // tick. Even a small dispatcher delay then breaks the 100 ms evidence gap.
    private TimeSpan ExampleInterval => TimeSpan.FromMilliseconds(
        Trial.RecognitionLimit is int rate && rate < 20 ? (1000 + rate - 1) / rate : 50);
    private long periodicCapture;
    private DemoSource? timedSource;
    private TimeSpan sourceStart, lastDelivery;
    private int slot;

    // Aim at the next admitted slot rather than polling a low frame cap.
    // Dispatcher latency is not added to every interval. No timer here owns
    // protection deadlines; ScheduledSimulation settles those independently.
    private TimeSpan NextSupply(SimulationSnapshot? state)
    {
        if (state is not { Active:true } live || Session is not { } sim) return ExampleInterval;
        var source = live.Practice.Playing;
        bool waiting = live.Practice.Check is { WaitingForRest:true,Trial:not null };
        if (source?.Timed != true && !waiting) return ExampleInterval;
        var due = source != null && ReferenceEquals(source,timedSource) ?
            sourceStart + source.Offset(slot,Trial.RecognitionLimit) :
            (live.Observation?.Frame.CapturedAt ?? periodic.Last ?? sim.Elapsed) + ExampleInterval;
        return TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling((due-sim.Elapsed).TotalMilliseconds),
            1, ExampleInterval.TotalMilliseconds));
    }

    // These are generated capture times, not times inferred from rendered frames.
    // A late tick can consume only the latest slot. Never fill in missing slots.
    private bool TakeExampleFrame(SimulationSnapshot state, ref TimeSpan at)
    {
        // An early click or dispatcher wake is not a generated observation.
        // At 15 Hz, 66 and 67 ms can share a 30 Hz capture slot. Submitting
        // the early one to LatestFrame would consume the slot before the
        // first eligible neutral frame. Leave the normal filter intact.
        if (state.Practice.Check is { WaitingForRest:true, Trial:not null } &&
            periodic.Last is { } previous && at - previous < ExampleInterval) return false;
        if (state.Practice.Playing is { Timed:true } source && interruption == Interruption.None)
        {
            if (!ReferenceEquals(timedSource,source))
            {
                // The first generated slot has no origin yet. An early wake
                // must neither start it nor consume its capture sequence.
                if (periodic.Last is { } last && Trial.RecognitionLimit is int cap &&
                    (at - last).Ticks * cap < TimeSpan.TicksPerSecond) return false;
                timedSource = source;
                sourceStart = lastDelivery = at;
                slot = 0;
            }
            var period = Trial.RecognitionLimit;
            var elapsed = at - sourceStart;
            if (elapsed < source.Offset(slot,period)) return false;
            if (at - lastDelivery <= state.Plan.MaxSampleGap)
            {
                while (source.Offset(slot+1,period) <= elapsed) slot++;
                lastDelivery = at;
                at = sourceStart + source.Offset(slot++,period);
            }
            else timedSource = null; // deliver the actual gap to normal protection
        }
        else timedSource = null;
        long sequence = at.Ticks * Trial.Capture.Fps / TimeSpan.TicksPerSecond;
        if (periodic.Take(sequence,at,Trial.RecognitionLimit)) return true;
        if (slot == 1) timedSource = null;
        return false;
    }

    internal TimeSpan PlaybackInterval => playback!.Interval;
    internal void SupplyPeriodicFrame() => NextFrame(playback, EventArgs.Empty);

    private void NextFrame(object? sender, EventArgs e)
    {
        if (closed || playback == null || (sender != null && sender != playback) || Session is not { } sim) return;
        var state = sim.Snapshot;
        var at = sim.Elapsed;
        if (state.Active && sim.Heartbeat(state.Version, at))
        {
            // Explicit diagnostic events are separate from the periodic image producer.
            // The synthetic source sequence is meaningful only within a capture
            // generation. Do not reset the session clock, deadlines or output frame counter.
            if (periodicCapture != state.Version.Capture)
            {
                periodic = new();
                periodicCapture = state.Version.Capture;
            }
            if (sender == null || TakeExampleFrame(state,ref at))
                SupplyExample(sim, state, at);
        }
        Refresh();
    }

    private void PauseClicked(object sender, RoutedEventArgs e)
    {
        if (Session is not { } sim) return;
        var state = sim.Snapshot;
        if (state.Mode == SimulationMode.Paused)
        {
            if (region != null || workspace.RequiresConfirmation && !state.Confirmed) return;
            sim.Resume(state.Version);
            if (calibration == CalibrationStep.Saved && review == ReviewKind.None) LeaveCalibration();
        }
        else
        {
            sim.Pause(state.Version);
            gesture = null;
        }
        Refresh();
    }

    private void ReleaseClicked(object sender, RoutedEventArgs e)
    {
        if (Session is not { } sim) return;
        if (sim.ReleaseAll(sim.Snapshot.Version) != HoldChange.Ignored)
        {
            released = sim.Snapshot.Version;
            gesture = null;
        }
        Refresh();
    }

    private void Refresh()
    {
        SimulationSnapshot? current = Session?.Snapshot;
        bool active = current is { Active: true };
        bool fault = current is { Active: false };
        bool paused = current?.Mode == SimulationMode.Paused;
        bool calibrating = current?.Mode == SimulationMode.Calibrating;
        if (fault) StopPlayback();
        var observation = current?.Observation;
        var signals = observation?.Signals ?? default;
        bool confirmed = current?.Confirmed == true;
        Target.Text = confirmed ? "目标已确认" : observation is { WholeCount: 1, RegionCount: 1 } ? "目标待确认" : "暂无目标";
        UpdatePreview(current, signals);
        var plan = current is { Active: true } running ? running.Plan : workspace.Draft.Plan;
        var conditions = new PracticeConditions(plan, Trial.Capture, Trial.Area,
            workspace.UsableCalibration, Trial.RecognitionLimit);
        for (int i = 0; i < rows.Length; i++)
        {
            var action = (FaceAction)i;
            var row = current?.Practice.VisibleRow(action);
            bool old = row != null && row.Result.Conditions != conditions;
            if (old && row!.Result.Conditions is { } original && original.Plan[action] == plan[action] &&
                original with { Plan = plan } == conditions && original.Plan.Only == plan.Only &&
                original.Plan.Safety == plan.Safety && original.Plan.LeftProfile == plan.LeftProfile &&
                original.Plan.RightProfile == plan.RightProfile)
                old = false;
            rows[i].Display(signals[action], plan[action], current?[action] ?? default, row,old);
        }

        Play.Content = active ? "停止示例" : fault ? "重新播放" : "播放示例";
        Pause.Content = paused || calibrating ? "恢复模拟" : "暂停模拟";
        Pause.IsEnabled = active && !calibrating && calibration is CalibrationStep.None or
            CalibrationStep.Saved or CalibrationStep.Inspect or CalibrationStep.Confirm;
        Release.IsEnabled = active;
        RunState.Text = fault ? "故障已停止" : !active ? "未开始" : calibrating ? "校准中" :
            paused ? "已暂停" : confirmed ? "模拟中" : "仅观察";
        if (current?.Held == true) released = null;
        if (!fault && current?.Held != true)
            Keys.Text = active && released == current?.Version ? "已全部松开" : "当前无模拟键";
        DisplayExample(current);
        DisplayPractice(current,conditions);
        ObserveCalibration(current);
        if (paused && (region != null || workspace.RequiresConfirmation && !confirmed)) Pause.IsEnabled = false;
        if (currentPage == CameraTab) CameraStatus(current);
        if (currentPage == PerformanceTab) PerformanceOverview();
        if (playback != null)
        {
            var interval = NextSupply(current);
            if (playback.Interval != interval) playback.Interval = interval;
        }
    }

    private void StopPlayback()
    {
        if (playback == null) return;
        playback.Stop();
        playback.Tick -= NextFrame;
        playback = null;
    }

    private void ExitClicked(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        example = null;
        calibration = CalibrationStep.None;
        ClearNotice();
        StopPlayback();
        workspace.Dispose();
        base.OnClosed(e);
    }
}
