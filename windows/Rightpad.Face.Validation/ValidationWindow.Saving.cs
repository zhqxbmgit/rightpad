using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private readonly Action<Action> postReceipt;
    private WriteFault nextFault;
    private SaveResult saveError;
    private bool published;

    // Only the isolated tests and the explicit "next save" example use fault injection.
    internal WriteFault NextWriteFault { set => nextFault = value; }
    internal ValidationWorkspace Workspace => workspace;

    private void RefreshSaveBar()
    {
        var items = workspace.Changes;
        bool waiting = workspace.Pending != null;
        bool dirty = items.Length != 0;
        bool invalid = !workspace.CanSaveSettings;
        bool simulateFailure = nextFault != WriteFault.None;
        Changes.Text = waiting ? "正在保存" : invalid ? "原记录异常" : simulateFailure ? "下次模拟失败" :
            dirty ? $"未保存 {items.Length} 项" : published ? "✓ 已保存" : "暂无修改";
        Changes.Foreground = (Brush)FindResource(dirty || invalid || simulateFailure ? "Amber" : "Muted");
        if (review == ReviewKind.None && calibration is not (CalibrationStep.None or CalibrationStep.Inspect))
        {
            Changes.Text = calibration switch
            {
                CalibrationStep.Confirm => "等待确认目标",
                CalibrationStep.Sampling => "校准采样中",
                CalibrationStep.Writing => "校准保存中",
                CalibrationStep.Failed => "校准保存失败",
                CalibrationStep.Invalid => "校准未完成",
                CalibrationStep.Saved => "校准已保存",
                _ => "校准待保存"
            };
            Changes.Foreground = (Brush)FindResource(calibration == CalibrationStep.Saved ? "Mint" : "Amber");
        }
        TrialNote.Text = waiting ? "正在保存本次修改" : invalid ? ProblemText() : "仅本次验证进程有效";
        TrialNote.FontSize = Surface.ActualWidth < 940 ? 16 : FontSize;
        bool details = dirty && !waiting;
        ViewChanges.Visibility = Show(details);
        TrialNote.Visibility = Show(!details);
        string separator = Surface.ActualWidth < 990 ? "\n" : "　";
        ViewLabel.Text = items.Length == 1 ? $"待保存{separator}{items[0].Title}  ›" : $"查看修改（{items.Length} 项） ›";
        System.Windows.Automation.AutomationProperties.SetName(ViewChanges, items.Length == 1
            ? "查看修改，" + items[0].Title : $"查看修改，{items.Length} 项");
        ViewLabel.FontSize = Surface.ActualWidth < 990 ? 16 : FontSize;
        SaveButton.Content = waiting ? "保存中" : "保存设置";
        SaveButton.IsEnabled = details && !invalid;
        Discard.IsEnabled = details;
        Play.IsEnabled = workspace.Exit != ExitState.Choose && CanPlay && region == null;
    }

    private string ProblemText() => workspace.LoadProblem switch
    {
        "Schema" => "格式未知，原记录已保留",
        "Revision" => "版本无效，原记录已保留",
        "DuplicateBinding" => "绑定重复，原记录已保留",
        "Calibration" => "校准损坏，原记录已保留",
        null => workspace.Available(Trial.Capture.Device) ? "请在摄像头页重选规格" : "请在摄像头页重选设备",
        _ => "设置损坏，原记录已保留"
    };

    private void SaveClicked(object sender, RoutedEventArgs e) => StartSave(false);

    private void StartSave(bool exit)
    {
        if (closed || workspace.Pending != null) return;
        if (exit && workspace.Exit == ExitState.Open && workspace.RequestExit() == ExitState.Closed)
        {
            Close();
            return;
        }
        var result = exit ? workspace.Choose(ExitChoice.Save) : workspace.Save();
        if (workspace.Exit == ExitState.Closed) { Close(); return; }
        if (result == SaveResult.Unchanged) { CloseDetail(); RefreshSaveBar(); return; }
        if (result != SaveResult.Started)
        {
            SaveFailed(result, exit);
            return;
        }

        var request = workspace.Pending!;
        var fault = nextFault;
        nextFault = WriteFault.None;
        CloseDetail();
        RefreshSaveBar();
        if (calibration != CalibrationStep.None) ShowCalibration();
        // The memory store stages an immutable image. Publication is a separate
        // dispatcher turn so edits, safety operations and shutdown can interleave.
        postReceipt(() => Receive(request, fault));
    }

    private void Receive(PendingSave receipt, WriteFault fault)
    {
        if (closed || !ReferenceEquals(receipt, workspace.Pending)) return;
        var result = workspace.Complete(receipt, fault);
        if (workspace.Exit == ExitState.Closed) { Close(); return; }
        if (result != SaveResult.Saved)
        {
            SaveFailed(result, receipt.Purpose == SavePurpose.Exit);
            return;
        }
        published = true;
        RefreshPage();
        Refresh();
        if (workspace.Dirty) OpenReview(ReviewKind.Newer);
        else detailPage?.Invoke();
    }

    private void SaveFailed(SaveResult error, bool exit)
    {
        saveError = error;
        RefreshSaveBar();
        OpenReview(exit ? ReviewKind.ExitFailed : ReviewKind.Failed);
    }

    private void DiscardTrial()
    {
        if (!workspace.Discard()) return;
        CloseDetail();
        RefreshPage();
        Refresh();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || closed || workspace.Exit == ExitState.Closed) return;
        if (workspace.Pending != null)
        {
            e.Cancel = true;
            TrialNote.Text = "保存中，请稍后退出";
            return;
        }
        if (review is ReviewKind.Exit or ReviewKind.ExitFailed)
        {
            e.Cancel = true;
            return;
        }
        if (workspace.RequestExit() == ExitState.Closed) return;
        e.Cancel = true;
        SetZoom(false);
        region = null;
        OpenReview(ReviewKind.Exit);
    }

    private void DiscardExit()
    {
        if (workspace.Exit == ExitState.Open) workspace.RequestExit();
        if (workspace.Exit == ExitState.Choose) workspace.Choose(ExitChoice.Discard);
        if (workspace.Exit == ExitState.Closed) Close();
    }

    private void ReturnToTrial()
    {
        if (workspace.Exit == ExitState.Choose) workspace.Choose(ExitChoice.Return);
        CloseDetail();
        RefreshSaveBar();
        if (calibration != CalibrationStep.None) ShowCalibration();
    }

    private string FailureReason() => saveError switch
    {
        SaveResult.NoSpace => "模拟空间不足",
        SaveResult.Busy => "存储正被占用",
        SaveResult.Conflict => "保存版本冲突，原记录未覆盖",
        SaveResult.Interrupted => "写入中断",
        SaveResult.Invalid => workspace.LoadProblem == null ? "设置无效" : ProblemText(),
        _ => "模拟写入失败"
    };
}
