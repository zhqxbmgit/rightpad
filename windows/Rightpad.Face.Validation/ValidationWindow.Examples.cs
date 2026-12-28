using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private enum Interruption { None, Brief, Covered, Lost }
    private Interruption interruption;
    private TimeSpan clearCover;
    private readonly int[] strengths = [92, 92, 92, 92, 92];
    private FaceAction? gesture;
    private bool manual;
    private ExampleFrame? displayed, latched;
    private bool mouseDown;
    private bool hidden;
    private bool previewPage;
    private long feedbackFloor;
    private ExampleVersion? retryTarget;

    private void ResetSignals()
    {
        interruption = Interruption.None;
        gesture = null;
        manual = false;
        displayed = latched = null;
        mouseDown = false;
        feedbackFloor = 0;
        retryTarget = null;
    }

    private static FaceSignals Signal(FaceAction action, double level) => action switch
    {
        FaceAction.LeftEye => new(level, 0, 0, 0, 0),
        FaceAction.RightEye => new(0, level, 0, 0, 0),
        FaceAction.Brows => new(0, 0, level, 0, 0),
        FaceAction.JawLeft => new(0, 0, 0, level, 0),
        FaceAction.JawRight => new(0, 0, 0, 0, level),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private void SupplyExample(ScheduledSimulation sim, SimulationSnapshot state, TimeSpan at)
    {
        // Keep the displayed candidate stable during a click. Age and identity
        // are still checked by the session at admission, including after a stall.
        if (!state.Confirmed && interruption == Interruption.None && (Confirm.IsPressed || confirmTarget?.IsPressed == true) &&
            latched is { } pin && pin == state.Candidate && at - pin.CapturedAt < Limits.Age) return;
        if (interruption == Interruption.Brief && at >= clearCover) interruption = Interruption.None;
        var sample = new ExampleFrame(state.Version, ++frame, at);
        if (interruption != Interruption.None)
        {
            bool obscured = interruption != Interruption.Lost;
            sim.Observe(new(sample, at, obscured ? null : 0, 0, 0, false, default, obscured));
            return;
        }
        FaceSignals signals;
        if (calibration == CalibrationStep.Sampling && example != null && workspace.CalibrationCurrent)
        {
            signals = example.Next(at);
            sim.Observe(ExampleDevices.Observe(sample,Trial.Capture,Trial.Area,signals,bystander));
            if (sim.Snapshot.Observation?.Frame == sample && workspace.CalibrationCurrent && example.Admit(at))
                SampleProgress();
            return;
        }
        if (state.Practice.Playing is { } source)
        {
            sim.PracticeFrame(source,sample,Trial,workspace.UsableCalibration,bystander,
                strengths[(int)source.Action],source.Kind == DemoKind.Hold && gesture == null);
            return;
        }
        if (!manual && !state.Confirmed)
        {
            double phase = at.TotalSeconds % 5;
            double wave = Math.Clamp(Math.Min(phase - 1.2, 3.4 - phase) * 2, 0, 1);
            signals = Signal(selected, strengths[(int)selected] * wave);
        }
        else signals = gesture is { } held ? Signal(held, strengths[(int)held]) : FaceSignals.Natural;
        sim.Observe(ExampleDevices.Observe(sample, Trial.Capture, Trial.Area,
            workspace.UsableCalibration.Scale(signals), bystander));
    }

    private void LatchCandidate(object sender, MouseButtonEventArgs e) => PinCandidate();

    internal void PinCandidate()
    {
        latched = displayed;
        mouseDown = true;
    }

    private void ConfirmClicked(object sender, RoutedEventArgs e)
    {
        var requested = mouseDown ? latched : displayed;
        mouseDown = false;
        latched = null;
        if (Session is not { } sim || requested == null) return;
        if (sim.Confirm(requested.Value))
        {
            manual = true;
            retryTarget = null;
        }
        else retryTarget = requested.Value.Version;
        Refresh();
    }

    private void SimulateClicked(object sender, RoutedEventArgs e)
    {
        StartDemo(DemoKind.Hold);
    }

    private void RelaxClicked(object sender, RoutedEventArgs e)
    {
        manual = true;
        gesture = null;
        SendNow();
    }

    private void SendNow()
    {
        if (playback != null) NextFrame(null, EventArgs.Empty);
        else Refresh();
    }

    private void DisplayPreview(FaceSignals signals, bool fault)
    {
        Diagram.Visibility = Show(!hidden && signals != default);
        EyeOpen.Visibility = Show(signals.LeftEye < 70);
        EyeClosed.Visibility = Show(signals.LeftEye >= 70);
        OtherOpen.Visibility = Show(signals.RightEye < 70);
        OtherClosed.Visibility = Show(signals.RightEye >= 70);
        BrowLift.Y = -(signals.Brows ?? 0) * 0.09;
        JawShift.X = ((signals.JawLeft ?? 0) - (signals.JawRight ?? 0)) * 0.11;
        PreviewLabel.Text = fault ? "示例已停止" : signals == default ? "等待示例" : "自然放松";
        if (fault || signals == default) return;
        // Multiple raw channels have nonzero resting levels during calibration.
        double strongest = calibration == CalibrationStep.Sampling ? 25 : 0;
        for (int i = 0; i < rows.Length; i++)
            if (signals[(FaceAction)i] is double level && level > strongest)
            {
                strongest = level;
                PreviewLabel.Text = Names[i];
            }
    }

    private void DisplayExample(SimulationSnapshot? state)
    {
        bool active = state is { Active: true };
        bool confirmed = state?.Confirmed == true;
        displayed = state?.Candidate;
        Confirm.Visibility = Show(active && !confirmed);
        Confirm.IsEnabled = displayed.HasValue;
        if (active && !confirmed && (bystander || !TargetInside))
            Confirm.Content = bystander ? "多人，无法确认" : "目标在框外";
        else Confirm.Content = displayed is { } fresh && fresh.Version == retryTarget
            ? "目标已更新，请再确认" : "确认示例目标";
        if (state is { Active: false, Fault: not ExampleFault.None } failed)
            Keys.Text = failed.Fault switch
            {
                ExampleFault.DeviceDisconnected when !CanPlay && workspace.Available(Trial.Capture.Device)
                    => "请重选采集规格",
                ExampleFault.DeviceDisconnected => "示例相机已断开",
                ExampleFault.WorkerExited => "示例识别已停止",
                _ => "示例超时，已清键"
            };
        if (state is not { Active: true } live) return;
        if (interruption != Interruption.None)
        {
            RunState.Text = interruption == Interruption.Lost ? "目标丢失" : "暂时遮挡";
            PreviewLabel.Text = RunState.Text;
            return;
        }
        var lane = live[selected];
        if (!confirmed || live.Mode != SimulationMode.Running) return;
        RunState.Text = lane.Contributing ? rows[(int)selected].State.Text :
            live.Facts[selected] is { Change:Activation.Tap, Expired:true, Deadline:{ } due } tap &&
            tap.Frame.Version == live.Version && tap.Frame == live.Facts.LastDecision?.Frame &&
            tap.Frame.Number > Math.Max(feedbackFloor,live.Practice.AfterFrame) &&
            live.Now < due + TimeSpan.FromMilliseconds(1500) ? "已单击" :
            live.Practice.BlinkUntil > live.Now && live.Practice.Example?.Version == live.Version &&
            feedbackFloor < live.Facts.Evaluated?.Number && feedbackFloor <= live.Practice.AfterFrame ?
                "眨眼已过滤" :
            lane.Reason switch
            {
                DecisionReason.NeedNatural => "请恢复自然", DecisionReason.Disabled => "未启用",
                DecisionReason.ObservingEyes => "观察双眼", DecisionReason.WaitingDelay => "等待延时",
                DecisionReason.FinalCheck => "等待达线", DecisionReason.Conflict => "同时达标",
                DecisionReason.Unavailable => "信号缺失", DecisionReason.Suppressed => "其他动作优先",
                DecisionReason.Ambiguous => "动作不明", DecisionReason.BothEyes => "双眼闭合",
                DecisionReason.BelowTrigger => "未达线", _ => "已放松"
            };
        if (live.Practice.Playing == null && gesture == null && live.Facts.Evaluated != null &&
            live.PracticeReady && lane.Reason != DecisionReason.Disabled && RunState.Text is not ("已单击" or "眨眼已过滤"))
            RunState.Text = "面部已放松";
    }

    private void HideClicked(object sender, RoutedEventArgs e)
    {
        if (region != null) return;
        if (!Trial.Preview) { hidden = false; workspace.Edit(Trial with { Preview = true }); }
        else hidden = !hidden;
        PreviewVisibilityChanged();
        RefreshPage();
        Refresh();
    }

    private bool StackedPreview => Surface.ActualHeight < (FontSize >= 23 ? 795 : 715) || Surface.ActualWidth < 1000;

    private void ArrangePreview()
    {
        if (!StackedPreview) previewPage = false;
        PreviewTab.Content = previewPage ? "动作列表" : smallTools ? "预览" : "示例预览";
        Preview.Visibility = Show(!StackedPreview || previewPage);
        SignalHeading.Visibility = Show(!previewPage);
        SignalList.Visibility = Show(!previewPage);
        Grid.SetRowSpan(Preview, previewPage ? 3 : 1);
        Preview.Height = previewPage ? double.NaN : Surface.ActualHeight >= 810 ? 84 : 70;
        PreviewHeading.VerticalAlignment = HidePreview.VerticalAlignment =
            previewPage ? VerticalAlignment.Top : VerticalAlignment.Center;
        Diagram.VerticalAlignment = previewPage ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        Diagram.Width = previewPage ? 166 : 126;
        HidePreview.Margin = PreviewHeading.Margin = previewPage ? new Thickness(0, 10, 0, 0) : new Thickness(0);
    }

    private void PreviewClicked(object sender, RoutedEventArgs e)
    {
        CloseDetail();
        if (StackedPreview) previewPage = !previewPage;
        ArrangePreview();
    }

    private void StrengthClicked(object sender, RoutedEventArgs e)
    {
        CloseDetail();
        Mark(PreviewTab, false);
        Mark(StrengthTab, true);
        StrengthPage();
    }

    private void StrengthPage()
    {
        int index = (int)selected;
        Layout(StrengthPage, Auto, Star, Auto, Star, Auto);
        Header(ActionTitleText + " · 模拟强度");
        Put(1, Caption($"示例强度  {strengths[index]}%", true));
        void Adjust(int value)
        {
            if (Session is { } sim && sim.Snapshot is { Active:true, Mode:SimulationMode.Running } state &&
                interruption == Interruption.None && (!state.Confirmed || gesture == null || gesture == selected))
            {
                // Before confirmation the session only previews the calibrated signal.
                // After confirmation a rejected start must not fall through to Observe.
                bool accepted = state.Practice.Playing switch
                {
                    null when !state.Confirmed => !bystander && state.Observation is not { WholeCount: > 1 },
                    null => sim.StartPractice(state.Version,state.TargetRevision,selected,DemoKind.Hold,value),
                    { Kind:DemoKind.Hold } held when gesture == selected =>
                        sim.ContinueHold(held,workspace.UsableCalibration.Scale(selected,value)),
                    _ => false
                };
                if (accepted)
                {
                    strengths[index] = value;
                    manual = true;
                    gesture = selected;
                    SendNow();
                }
            }
            else if (gesture != selected) strengths[index] = value;
            StrengthPage();
        }
        bool blocked = Session?.Snapshot.Observation is { WholeCount: > 1 } && gesture == null;
        var steps = Steps(strengths[index], 10, n => Math.Clamp(strengths[index] + n, 0, 100), Adjust);
        steps.IsEnabled = !blocked;
        Put(2, steps);
        Put(3, Caption(blocked ? CrowdHint : "只改变示例信号，判定阈值保持不变。"));
        Put(4, Command("DefaultStrength", "恢复默认强度", () => Adjust(92), !blocked));
    }

    private void FaultClicked(object sender, RoutedEventArgs e)
    {
        CloseDetail();
        Mark(PreviewTab, false);
        Mark(FaultTab, true);
        FaultPage();
    }

    private void FaultPage()
    {
        Layout(FaultPage, Auto, Star, Star, Star, Star, Star);
        Header("异常模拟");
        bool active = Session?.Snapshot.Active == true;
        Put(5, Line((Command("JawMissing", jawMissing ? "取消下巴信号不足" : "下次自然校准下巴信号不足",
            () => { jawMissing = !jawMissing; FaultPage(); }, true, jawMissing), 1),
            (Command("MissThird", missThird ? "取消第三次采样失败" : "下次动作校准第三次失败",
            () => { missThird = !missThird; FaultPage(); }, true, missThird), 1)));
        Put(1, Command("FailNextSave", nextFault == WriteFault.None ? "模拟下次保存失败" : "取消下次保存失败", () =>
        {
            nextFault = nextFault == WriteFault.None ? WriteFault.NoSpace : WriteFault.None;
            CloseDetail();
            RefreshSaveBar();
        }, workspace.Pending == null, nextFault != WriteFault.None));
        Put(2, Line((Command("Brief", "短暂遮挡", () => Interrupt(Interruption.Brief), active), 1),
                    (Command("Covered", "持续遮挡", () => Interrupt(Interruption.Covered), active), 1)));
        Put(3, Line((Command("Lost", "丢失目标", () => Interrupt(Interruption.Lost), active), 1),
                    (Command("Disconnect", "相机断开", () => Fail(ExampleFault.DeviceDisconnected), active), 1)));
        Put(4, Line((Command("Stopped", "识别停止", () => Fail(ExampleFault.WorkerExited), active), 1),
                    (Command("Recover", "恢复正常", () =>
                    {
                        if (Session?.Snapshot.Active == true) Interrupt(Interruption.None);
                        else PlayClicked(Play, new RoutedEventArgs());
                    }, Session != null), 1)));
    }

    private void Interrupt(Interruption fault)
    {
        interruption = fault;
        if (fault == Interruption.Brief && Session is { } sim)
            clearCover = sim.Elapsed + TimeSpan.FromMilliseconds(150);
        if (fault != Interruption.None) { gesture = null; feedbackFloor = frame; }
        CloseDetail();
        SendNow();
    }

    private void Fail(ExampleFault fault)
    {
        if (Session is { } sim) sim.Fail(sim.Snapshot.Version, fault);
        CloseDetail();
        Refresh();
    }
}
