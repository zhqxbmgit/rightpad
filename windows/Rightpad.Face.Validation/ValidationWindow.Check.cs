using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private const string CrowdHint = "多人，请等画面恢复单人";
    private CheckRequest? editingCheck;
    private CheckRequest? pinnedCheck;
    private Button? pinnedButton;

    private void PinCheck(object sender, MouseButtonEventArgs e)
    {
        pinnedButton = (Button)sender;
        pinnedCheck = pinnedButton.CommandParameter as CheckRequest;
    }

    private CheckRequest? Requested(Button button)
    {
        var request = button.CommandParameter as CheckRequest;
        bool stale = pinnedButton == button && pinnedCheck != request;
        pinnedButton = null;
        pinnedCheck = null;
        return stale || closed || !button.IsEnabled || !button.IsVisible ? null : request;
    }

    private void StartCheckClicked(object sender, RoutedEventArgs e)
    {
        if (Requested(CheckOnce) is not { } request || Session is not { } sim) return;
        if (ReferenceEquals(request,editingCheck)) editingCheck = null;
        else if (request.Action == selected) sim.StartCheck(request);
        Refresh();
    }

    private void EndCheckClicked(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        if (Requested(button) is not { } request || Session is not { } sim) return;
        if (sim.EndCheck(request,button == CancelCheck) && (gesture != null || sim.Snapshot.Practice.Playing != null))
        {
            manual = true;
            gesture = null;
            SendNow();
        }
        else Refresh();
    }

    private void CheckSettingsClicked(object sender, RoutedEventArgs e)
    {
        editingCheck = Session?.Snapshot.Practice.Check?.Request;
        Refresh();
    }

    private void DisplayCheck(SimulationSnapshot? snapshot, PracticeConditions conditions)
    {
        var current = snapshot?.Practice.Check;
        bool replay = current?.Trial is { Replay:true };
        EndCheck.Visibility = Show(!replay);
        CancelCheck.Content = replay ? "取消复测" : "取消检查";
        var request = current?.Request;
        if (!ReferenceEquals(editingCheck,request)) editingCheck = null;
        bool showing = request != null && editingCheck == null;
        Editor.Visibility = Show(currentPage == ActionsTab && !showing);
        CheckHome.Visibility = Show(currentPage == ActionsTab && showing);
        bool small = Surface.ActualWidth < 1080;
        bool shortView = Surface.ActualHeight < 615;
        bool concise = small && Grid.GetRow(PracticeHelp) == 0;
        string? blocked = Rule.Binding == null ? "先绑定，再启用" : !Rule.Enabled ? "请点左侧动作开关" :
            snapshot is not { Active:true } ? "请播放示例" :
            snapshot.Value.Mode == SimulationMode.Calibrating ? "请先结束校准" :
            interruption != Interruption.None ? "请恢复正常" :
            !snapshot.Value.Confirmed ? "请确认示例目标" :
            snapshot.Value.Mode == SimulationMode.Paused ? "请先恢复模拟" :
            snapshot.Value.Observation is { WholeCount: > 1 } ? (concise ? "多人，等单人" : CrowdHint) :
            snapshot.Value.Facts.Evaluated == null || snapshot.Value.Observation is not { WholeCount:1, RegionCount:1, Continuous:true } last ||
            !last.Signals.Available(selected) ? "等待有效信号" : null;

        CheckRequest? next = request;
        if (blocked == null && snapshot is { } live && request == null)
            next = new(live.Version,live.TargetRevision,live.Practice.CheckNumber+1,selected,conditions);
        if (CheckOnce.CommandParameter as CheckRequest != next)
            CheckOnce.CommandParameter = next;
        CheckOnce.IsEnabled = CheckOnce.CommandParameter != null;
        CheckOnce.Width = small ? 176 : FontSize >= 23 ? 264 : 216;
        CheckOnce.Content = request != null ? "返回检查 · " + Names[(int)request.Action] :
            "检查一次 · " + ActionTitleText;
        if (AutomationProperties.GetHelpText(CheckOnce) != (blocked ?? ""))
            AutomationProperties.SetHelpText(CheckOnce,blocked ?? "");
        PracticeTitle.Text = request == null ? "自由试做" : "检查中";
        string help = blocked ?? (gesture != null ? (concise ? "点恢复自然" : "点恢复自然结束保持") :
            snapshot?.Practice.Playing != null ? (concise ? "模拟中" : "模拟完成后自动放松") :
            !CanTry(snapshot) ? "等待自然信号" :
            concise ? "可模拟一次" : "单击模拟一次，或保持动作");
        if (snapshot?.Practice.Notice is { } notice && request == null && blocked == null)
        {
            help = notice;
            if (concise && notice.Length > 7)
            {
                if (notice.StartsWith("已撤销"))
                    help = notice.Contains("采样") ? "采样中断" : notice.Contains("信号") ? "信号变化" : "条件变化";
                else if (notice.Contains("撤销")) help = "已撤销";
                else if (notice.StartsWith("试用保留")) help = "请重新检查";
                else if (notice.Contains("取消")) help = "保留试用值";
                else help = notice.Contains("判断") ? "无法判断" : "检查已中断";
            }
        }
        PracticeHelp.Text = help;
        if (current == null || request == null || snapshot is not { } state) return;
        EndCheck.CommandParameter = CancelCheck.CommandParameter = request;
        CancelCheck.IsEnabled = !current.Finishing;
        EndCheck.IsEnabled = !current.Finishing && !replay;
        CheckSettings.Width = small ? 100 : 148;
        CheckSettings.MinHeight = EndCheck.MinHeight = CancelCheck.MinHeight = shortView ? 40 : 54;
        string scope = request.Conditions.Plan.Only == null ? "联合调试" : "单项调试";
        CheckHeading.Text = "正在检查 · " + Names[(int)request.Action] + (small ? "" : "    " + scope);
        var rule = request.Conditions.Plan[request.Action];
        var key = KeyDirectory.Full(rule.Binding);
        CheckRule.Text = $"触发 {rule.Trigger}%    释放 {rule.Release}%    {key}";
        if (replay)
        {
            CheckHeading.Text = "正在复测 · " + Names[(int)request.Action];
            CheckStatus.Text = current.WaitingForRest ? "等待新的自然信号" :
                state.Facts.Current?.RelaxedAt != null ? "等待单击结束" : "正在复测相同示例";
            CheckHint.Text = "只播放一次，无需做表情。";
            CheckRule.Text += $"    延时 {rule.DelayMs} 毫秒";
            CheckGuide.Text = current.Trial!.Undo ? "已撤销，取消复测不会再改参数。" : "取消后保留试用值，不会自动保存。";
            return;
        }
        CheckGuide.Text = small ? scope + " · 结束或取消会自动恢复自然" :
            "手动尝试不限时。结束或取消时自动恢复自然，保留切换锁定。";
        string status = "等待模拟动作";
        string hint = "点击左下方「模拟一次」，无需本人做表情。";
        if (current.Trial != null)
        {
            CheckHeading.Text = "重新检查 · " + Names[(int)request.Action];
            CheckGuide.Text = current.Trial.Undo ? "已撤销，等待新动作。其他修改保留。" :
                "已试用。点「查看原因」可撤销上次调整。";
        }
        if (current.Trial != null && current.WaitingForRest)
        {
            status = "等待新的自然信号";
            hint = current.Trial.Undo ? "已撤销，稍后可重新模拟。" : "已试用，稍后可重新模拟。";
        }
        else if (current.Finishing)
        {
            status = state.Facts.Current?.RelaxedAt != null ? "等待单击结束" : "正在恢复自然";
            hint = "无需再次点击。";
        }
        else if (current.WaitingForRest)
        {
            var prior = state.Practice.Playing?.Action ?? request.Action;
            if (state.Facts.LastDecision is { Trigger: { Active:true } trigger } &&
                state.Practice.Playing is { } priorSource && trigger.Frame.Number > priorSource.AfterFrame &&
                state.Facts[trigger.Action]?.Active == true)
                prior = trigger.Action;
            status = "等待" + Names[(int)prior] + "放松";
            hint = gesture != null ? "点「恢复自然」" : "放松后自动继续";
            if (state[prior].ActiveBinding is { } held)
                hint += "  " + KeyDirectory.Full(held) +
                    (state.Plan[prior].Mode == TriggerMode.Toggle ? " 已锁定" : " 仍按下");
        }
        else if (state.Practice.Playing is { } source)
        {
            status = state.Facts.Current?.RelaxedAt != null ? "等待单击结束" :
                state.Facts.Current?.Contribution != null ? "已触发，等待放松" : "正在观察模拟动作";
            hint = source.Kind == DemoKind.Hold ? "可直接结束检查，或恢复自然再试。" : "本次模拟结束后自动放松。";
        }
        else if (state.Observation is { WholeCount: > 1 })
        {
            status = CrowdHint;
            hint = "恢复后可继续本次检查。";
        }
        else if (current.Best is { } best)
        {
            status = "可继续尝试，或结束查看结果";
            hint = $"整轮最高 {best.Peak:0.##}%    最近一次 {current.Recent:0.##}%";
        }
        else if (selected != request.Action)
            hint = "当前模拟" + ActionTitleText + "，检查目标不变。";
        CheckStatus.Text = status;
        CheckHint.Text = hint;
    }
}
