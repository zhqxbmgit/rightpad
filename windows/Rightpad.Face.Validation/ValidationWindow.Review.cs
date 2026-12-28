using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private enum ReviewKind { None, Changes, Exit, Failed, ExitFailed, Newer }
    private ReviewKind review;
    private int reviewPage;
    private string? notice;
    private DispatcherTimer? noticeTimer;

    private void ViewChangesClicked(object sender, RoutedEventArgs e) => OpenReview(ReviewKind.Changes);

    private void OpenReview(ReviewKind kind)
    {
        ClearNotice();
        review = kind;
        reviewPage = 0;
        RefreshSaveBar();
        // Keep this within the window. The four safety controls are outside both panes.
        LeftPane.IsEnabled = RightPane.IsEnabled = false;
        DrawReview();
    }

    private void DrawReview()
    {
        var changes = workspace.Changes;
        bool inspect = review == ReviewKind.Changes;
        bool exiting = review is ReviewKind.Exit or ReviewKind.ExitFailed;
        bool failed = review is ReviewKind.Failed or ReviewKind.ExitFailed;
        bool narrow = Body.ActualHeight < 480 || Surface.ActualHeight < 675;
        int perPage = narrow ? 2 : 3;
        int last = Math.Max(0, (changes.Length - 1) / perPage);
        reviewPage = Math.Clamp(reviewPage, 0, last);
        Layout(DrawReview, Auto, Auto, Star, Auto, Auto, Auto);
        string title = review switch
        {
            ReviewKind.Exit => "退出前保存修改吗？",
            ReviewKind.ExitFailed => "保存失败，尚未退出",
            ReviewKind.Failed => "保存失败，修改仍保留",
            ReviewKind.Newer => "上次保存后又有新修改",
            _ => "查看修改"
        };
        var heading = Caption(title, true);
        heading.HorizontalAlignment = HorizontalAlignment.Left;
        heading.Margin = new Thickness(10, narrow ? 3 : 12, 0, narrow ? 3 : 12);
        Put(0, Line((heading, 2), (Caption($"{changes.Length} 项修改"), 1)));
        var labels = new Border { Margin = new Thickness(0, 2, 0, 4) };
        Put(1, Line((Caption("修改项目"), 1.35), (Caption("已保存"), 1.15),
            (Caption("正在试用", true), 1.15), (labels, inspect ? .68 : 0)));
        var list = new UniformGrid { Columns = 1, Rows = perPage };
        int start = reviewPage * perPage;
        for (int i = start; i < Math.Min(start + perPage, changes.Length); i++)
        {
            var item = changes[i];
            var cell = Caption(item.Describe(item.Trial), true);
            var trial = new Border
            {
                Background = (Brush)FindResource("Tint"), Child = cell,
                CornerRadius = new CornerRadius(5), Margin = new Thickness(3)
            };
            var reset = Command("Restore", "恢复", () => RestoreOne(item));
            reset.Visibility = Show(inspect);
            reset.CommandParameter = item;
            var row = Line((Caption(item.Title), 1.35), (Caption(item.Describe(item.Saved)), 1.15),
                (trial, 1.15), (reset, inspect ? .68 : 0));
            System.Windows.Documents.TextElement.SetFontSize(row, narrow ? 16 : Math.Min(FontSize, 20));
            list.Children.Add(new Border
            {
                Background = (Brush)FindResource("BackgroundRow"), CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 3, 0, 3), Child = row
            });
        }
        Put(2, changes.Length == 0 ? Caption("普通设置已全部恢复") : list);
        if (last > 0)
        {
            Put(3, Line((Command("Earlier", "上一页", () => { reviewPage--; DrawReview(); }, reviewPage > 0), 1),
                (Caption($"第 {reviewPage + 1} / {last + 1} 页"), 1),
                (Command("Later", "下一页", () => { reviewPage++; DrawReview(); }, reviewPage < last), 1)));
        }
        var message = notice ?? (failed ? FailureReason() + "。已保存值和试用值均保留。" :
            !workspace.CanSaveSettings ? ProblemText() :
            review == ReviewKind.Newer ? "上次保存成功，较新的修改仍在试用。" :
            inspect && Running && (Trial.Capture != workspace.Saved.Capture || Trial.Area != workspace.Saved.Area) ?
                "恢复采集条件会暂停并松键，需重新确认目标。" :
            inspect ? "恢复只撤销这一项。保存全部修改，仅本次验证进程有效。" :
            "仅本次验证进程有效。返回可继续试用。");
        var note = Caption(message, failed || notice != null);
        note.FontSize = narrow ? 16 : 18;
        note.Margin = new Thickness(4, narrow ? 3 : 12, 4, narrow ? 3 : 12);
        Put(4, note);

        string save = exiting ? (failed ? "重试保存并退出" : "保存并退出") :
            failed ? "重试保存" : review == ReviewKind.Newer ? "再次保存" : "保存设置";
        var commit = Command("Commit", save, () => StartSave(exiting),
            changes.Length > 0 && workspace.CanSaveSettings, true);
        var abandon = Command("Abandon", exiting ? "放弃并退出" : "放弃修改",
            exiting ? DiscardExit : DiscardTrial, exiting || changes.Length > 0);
        var back = Command("Return", "返回", ReturnToTrial);
        Put(5, exiting || failed ? Line((commit, 1.45), (abandon, 1.15), (back, 1)) :
            Line((back, 1), (abandon, 1.3), (commit, 1.3)));
    }

    private void RestoreOne(TrialChange item)
    {
        ClearNotice();
        var result = workspace.Restore(item);
        string name = Names[(int)item.Action];
        notice = result switch
        {
            RestoreResult.Restored => null,
            RestoreResult.Disabled => name + "已恢复为未绑定，动作已自动关闭。",
            RestoreResult.Occupied => DescribeOwner(item),
            RestoreResult.NeedsBinding => name + "尚未绑定，请先恢复绑定或选择按键。",
            RestoreResult.Invalid => "恢复后设置不兼容，请先检查识别区域和采集规格。",
            _ => "修改已变化，请核对后重试。"
        };
        RefreshPage();
        Refresh();
        DrawReview();
        if (notice == null) return;
        noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        noticeTimer.Tick += EndNotice;
        noticeTimer.Start();
    }

    private string DescribeOwner(TrialChange item)
    {
        var key = item.Saved.Plan[item.Action].Binding!.Value;
        var owner = Trial.Owner(key, item.Action)!.Value;
        return $"{KeyDirectory.Full(key)} 已绑定给{Names[(int)owner]}" +
            (Trial.Plan[owner].Enabled ? "，双方绑定保留。" : "（未启用），双方绑定保留。");
    }

    private void EndNotice(object? sender, EventArgs e)
    {
        if (closed || noticeTimer == null || sender != noticeTimer) return;
        ClearNotice();
        if (review == ReviewKind.Changes) DrawReview();
    }

    private void ClearNotice()
    {
        notice = null;
        if (noticeTimer == null) return;
        noticeTimer.Stop();
        noticeTimer.Tick -= EndNotice;
        noticeTimer = null;
    }
}
