using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private enum CalibrationStep { None, Inspect, Confirm, Sampling, Result, Details, Writing, Failed, Invalid, Saved }
    private CalibrationStep calibration;
    private CalibrationExample? example;
    private FaceAction? subject;
    private bool jawMissing, missThird;
    private string? calibrationError;
    private string SubjectName => subject is { } action ? Names[(int)action] : "自然状态";
    private Button? confirmTarget;
    private static string StateLabel(CalibrationState state) => state switch
    {
        CalibrationState.Compatible => "已校准", CalibrationState.Partial => "分项查看",
        CalibrationState.Invalid => "数据无效", CalibrationState.Incompatible => "条件不符",
        CalibrationState.Overlap => "与自然重叠", _ => "未校准"
    };

    private void CalibrationOverview()
    {
        bool small = Surface.ActualHeight < 685;
        CalibrationRows.Columns = small ? 2 : 1;
        CalibrationRows.Rows = small ? 3 : 6;
        CalibrationRows.Children.Clear();
        var saved = workspace.Confirmed;
        var basis = workspace.Basis;
        int count = 0;
        for (int i = -1; i < 5; i++)
        {
            FaceAction? part = i < 0 ? null : (FaceAction)i;
            var state = part is { } a ? saved.State(a, basis) : saved.NaturalState(basis);
            bool valid = state == CalibrationState.Compatible;
            if (valid) count++;
            bool first = state == CalibrationState.Missing;
            var title = Caption(i < 0 ? "自然状态" : Names[i]);
            title.HorizontalAlignment = HorizontalAlignment.Left;
            var status = Caption(StateLabel(state));
            status.Foreground = (Brush)FindResource(valid ? "Mint" : first ? "Muted" : "Amber");
            var start = Command("Calibrate", first ? "开始校准" : "重新校准", () => ChooseCalibration(part),
                workspace.Pending == null);
            start.CommandParameter = i;
            if (small)
            {
                start.MinHeight = 0;
                start.FontSize = Surface.ActualWidth < 1000 ? 16 : 18;
                start.Margin = new Thickness(3);
                if (i < 0 && !first)
                {
                    var details = Command("NaturalReport", "", () =>
                    {
                        subject = null;
                        calibration = CalibrationStep.Inspect;
                        ShowCalibration();
                    }, workspace.Pending == null);
                    details.Content = Caption("自然状态\n" + StateLabel(state) + " ›", true);
                    details.MinHeight = 0;
                    details.FontSize = start.FontSize;
                    details.Margin = start.Margin;
                    CalibrationRows.Children.Add(Line((details, 1.1), (start, 1)));
                }
                else
                {
                    var tile = new StackPanel();
                    tile.Children.Add(Caption(title.Text, true));
                    tile.Children.Add(Caption(first ? "开始校准" : $"{status.Text} · 重新校准"));
                    start.Content = tile;
                    CalibrationRows.Children.Add(start);
                }
                continue;
            }
            UIElement middle = status;
            if (i < 0 && !first)
            {
                var details = Command("NaturalReport", StateLabel(state) + " ›", () =>
                {
                    subject = null;
                    calibration = CalibrationStep.Inspect;
                    ShowCalibration();
                }, workspace.Pending == null);
                details.Foreground = status.Foreground;
                middle = details;
            }
            var row = Line((title, 1.1), (middle, 1.17), (start, 1));
            foreach (UIElement item in row.Children)
                if (item is Button b) { b.MinHeight = 0; b.Margin = new Thickness(2, 4, 2, 4); }
            System.Windows.Documents.TextElement.SetFontSize(row, Surface.ActualWidth < 990 ? 16 : FontSize);
            CalibrationRows.Children.Add(row);
        }
        CalibrationCount.Text = $"已校准 {count} / 6";
        CalibrationHint.Visibility = Show(!small);
        CalibrationHint.FontSize = Math.Min(FontSize,18);
        CalibrationHint.Text = "可跳过。每项可单独校准，换了姿势可只更新自然状态。";
    }

    private void ChooseCalibration(FaceAction? part)
    {
        if (closed || workspace.Pending != null || calibration != CalibrationStep.None) return;
        if (!CanPlay || bystander || !TargetInside)
        {
            InvalidCalibration("请在摄像头页检查示例设备、画面人数和识别区域。");
            return;
        }
        subject = part;
        if (Session?.Snapshot.Active != true) PlayClicked(Play, new RoutedEventArgs());
        if (interruption != Interruption.None)
        {
            InvalidCalibration("示例信号中断，请在“异常模拟”中恢复正常后再试。");
            return;
        }
        if (Session?.Snapshot.Confirmed == true) StartSampling();
        else
        {
            calibration = CalibrationStep.Confirm;
            ShowCalibration();
        }
    }

    private void ConfirmForCalibration()
    {
        ConfirmClicked(Confirm, new RoutedEventArgs());
        if (Session?.Snapshot.Confirmed == true) StartSampling();
        else if (confirmTarget != null) confirmTarget.Content = "目标已变化，请再确认";
    }

    private void StartSampling()
    {
        workspace.CancelCalibration();
        if (Session?.Snapshot is not { Active: true, Confirmed: true } || workspace.BeginCalibration() == null)
        {
            InvalidCalibration("目标或会话已变化，请返回后重新确认。");
            return;
        }
        example = new(subject, jawMissing, missThird);
        if (subject == null) jawMissing = false;
        else missThird = false;
        calibration = CalibrationStep.Sampling;
        ShowCalibration();
    }

    private void SampleProgress()
    {
        var samples = example!.Samples;
        if (samples.Finished)
        {
            if (samples.Summary(workspace.Basis) is not { } patch ||
                !workspace.Offer(Session!.Snapshot.Version, patch))
            {
                InvalidCalibration("有效信号不足，或动作幅度与自然状态重叠。原校准已保留。");
                return;
            }
            calibration = CalibrationStep.Result;
        }
        if (review == ReviewKind.None) DrawCalibrationPage(!samples.Finished);
    }

    private void SaveCalibration()
    {
        if (workspace.Pending != null || calibration is not (CalibrationStep.Result or CalibrationStep.Failed)) return;
        var result = workspace.ConfirmCalibration();
        if (result != SaveResult.Started) { CalibrationResponse(result); return; }
        var request = workspace.Pending!;
        var fault = nextFault;
        nextFault = WriteFault.None;
        calibration = CalibrationStep.Writing;
        ShowCalibration();
        postReceipt(() =>
        {
            if (closed || !ReferenceEquals(workspace.Pending, request)) return;
            CalibrationResponse(workspace.Complete(request, fault));
        });
    }

    private void CalibrationResponse(SaveResult result)
    {
        if (result == SaveResult.Saved)
        {
            example = null;
            calibration = CalibrationStep.Saved;
            CalibrationOverview();
        }
        else if (workspace.CalibrationCurrent && workspace.Candidate != null)
        {
            saveError = result;
            calibrationError = FailureReason();
            calibration = CalibrationStep.Failed;
        }
        else
        {
            InvalidCalibration("校准条件已变化，旧结果已失效，原校准已保留。");
            return;
        }
        ShowCalibration();
    }

    private void InvalidCalibration(string reason)
    {
        calibrationError = reason;
        calibration = CalibrationStep.Invalid;
        example = null;
        if (review == ReviewKind.None) ShowCalibration();
    }

    private void LeaveCalibration()
    {
        if (calibration is not (CalibrationStep.Inspect or CalibrationStep.Confirm or CalibrationStep.Saved))
            workspace.CancelCalibration();
        calibration = CalibrationStep.None;
        example = null;
        confirmTarget = null;
        latched = null;
        mouseDown = false;
        SelectPage(CalibrationTab);
        Refresh();
    }

    private void ObserveCalibration(SimulationSnapshot? state)
    {
        if (calibration is CalibrationStep.None or CalibrationStep.Inspect or CalibrationStep.Invalid or CalibrationStep.Saved)
            return;
        if (calibration == CalibrationStep.Confirm)
        {
            if (state is not { Active: true }) InvalidCalibration("示例已停止，请返回后重新播放。");
            else if (confirmTarget != null) confirmTarget.IsEnabled = displayed.HasValue;
        }
        else if (!workspace.CalibrationCurrent)
        {
            InvalidCalibration("目标、会话或保护状态已变化，本次结果已失效。原校准已保留。");
        }
        else if (review == ReviewKind.None) Keys.Text = "校准期间无模拟键";
    }

    private void ShowCalibration()
    {
        LeftPane.IsEnabled = RightPane.IsEnabled = false;
        if (subject is { } part && calibration != CalibrationStep.Inspect) HighlightPart(part);
        DrawCalibration();
        Refresh();
    }
}
