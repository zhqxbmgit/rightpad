using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    // A wrong winner can release after the observation round has already finished.
    // Match the original contribution, never a later press on the same key.
    private sealed record OutcomeView(PracticeResult Result, PracticeConditions Current,
        bool StillHeld, string KeysNow, long Conflicts, bool CanAdjust, string? Blocked, UndoOffer? Undo, bool Crowd)
    {
        internal ObservationRound Round => Result.Round;
        internal bool Old => Result.Conditions != Current;
        internal FaceAction Actual => Round.Contribution?.Action ?? Round.Action;
        internal bool Tie => Round.Result == RoundResult.Conflict;
        internal bool Wrong => Round.Result == RoundResult.WrongAction;
        internal string KeyState => Round.Contribution?.Change switch
        {
            Activation.Press => StillHeld ? "已按下" : "已释放",
            Activation.Lock => StillHeld ? "已锁定" : "锁定已解除",
            Activation.Unlock => "已解锁",
            Activation.Tap => StillHeld ? "单击中" : "已单击",
            _ => "未触发"
        };

        internal IEnumerable<FaceAction> Members()
        {
            yield return Round.Action;
            for (int i = 0; i < 5; i++)
                if (i != (int)Round.Action && Round.Decision?.Includes((FaceAction)i) == true)
                    yield return (FaceAction)i;
        }
    }

    private OutcomeView? outcome, displayedOutcome;

    private void UpdateOutcome(SimulationSnapshot? state, PracticeConditions conditions)
    {
        var result = state?.Practice.VisibleLast;
        Why.IsEnabled = result != null && region == null;
        outcome = null;
        OutcomeTitle.Text = state?.Practice.Example == null ? "上一轮  " : "示例  ";
        OutcomeTitle.Foreground = Ink(result?.Check != null ? "CheckBlue" : "Muted");
        if (result?.Check != null) OutcomeTitle.Text = "检查完成  ";
        OutcomeDetail.Foreground = Foreground;
        if (result == null)
        {
            Outcome.Foreground = Ink("Muted");
            var example = state?.Practice.Example;
            Outcome.Text = example == null ? "暂无结果" : DemoNames[(int)example.Kind];
            OutcomeDetail.Text = example == null ? "完成动作后在这里查看" :
                state?.Practice.Playing != null ? "正在模拟" :
                state?.Practice.Notice == "分类保护" ?
                    example.Action is FaceAction.LeftEye or FaceAction.RightEye ?
                        "双眼变化，未判为单眼闭合" : "方向不明确，未触发" :
                state?.Practice.BlinkUntil != null ? "眨眼已过滤，未新增按键" : "本次没有独立结果";
        }
        else
        {
            var live = state!.Value;
            var r = result.Round;
            var item = r.Contribution;
            bool stays = item != null && live.Facts[item.Action] is { Active:true } current &&
                current.Frame == item.Frame && current.Key == item.Key;
            string keys = !live.Held ? "当前无模拟键" : Keys.Text == "查看全部按键 ›" ?
                "仍有按键，点左侧查看全部按键" : "当前  "+AutomationProperties.GetName(KeyList);
            string? blocked = live.Practice.Check != null ? "请先结束当前检查" :
                live.Practice.Playing != null ? "请先等待动作结束" :
                live.Held ? "仍有模拟键，请先松开再重新检查" :
                !live.Confirmed ? "请确认目标后重新检查" :
                live.Mode != SimulationMode.Running ? "请恢复模拟后重新检查" :
                !live.TrialReady || !workspace.CanProbe ? "条件已变化，请重新检查" : null;
            var view = outcome = new OutcomeView(result,conditions,stays,keys,live.Facts.Conflicts,
                blocked == null,blocked,workspace.UndoFor(live),live.Observation is { WholeCount: > 1 });
            bool narrow = Surface.ActualWidth < 1080;
            string name = Names[(int)view.Actual];
            string key = KeyDirectory.Full(r.Plan[view.Actual].Binding);
            string original = view.Old ? "原参数 · " : "";
            Outcome.Foreground = Ink(view.Old ? "Muted" : view.Tie || view.Wrong ? "Amber" :
                item == null ? "Miss" : "Mint");
            if (view.Old) OutcomeDetail.Foreground = Ink("Muted");
            string summaryKey = narrow && key.Length > 9 ? KeyDirectory.RowLabel(item?.Key ?? r.Plan[r.Action].Binding) : key;
            string PeakDetail()
            {
                var rule = r.Plan[r.Action];
                if (item == null && result.Peak is { } level && level < rule.Trigger)
                    return (narrow && view.Old ? "" : $"最高 {Advice.Level(level,rule.Trigger)} · ") +
                        $"差 {Advice.Amount(rule.Trigger-level)} 个百分点";
                if (item == null && r.Reason == DecisionReason.WaitingDelay && r.SpanAtLine is { } elapsed)
                    return $"持续 {Advice.Duration(elapsed.TotalMilliseconds,rule.DelayMs)} 毫秒 · 差 {Advice.Amount(rule.DelayMs-elapsed.TotalMilliseconds)} 毫秒";
                return $"{summaryKey} {view.KeyState}" + (narrow && view.Old ? "" : $" · 峰值 {result.Peak:0.##}%");
            }
            if (result.Comparison is { } prior)
            {
                OutcomeTitle.Text = prior.Undo ? "已撤销 · 复测完成  " : "复测完成  ";
                Outcome.Text = name;
                OutcomeDetail.Text = original + Verdict(prior.Key) + " → " + Verdict(item) +
                    (item == null || narrow && view.Old ? "" : " · " +
                        (narrow && item.Key.Kind != BindingKind.Xbox ? "" : KeyDirectory.Label(item.Key)+" ") + view.KeyState);
            }
            else if (result.Check is { } report)
            {
                if (view.Wrong || view.Tie)
                {
                    Outcome.Text = view.Wrong ? "动作误认" : "动作冲突";
                    OutcomeDetail.Text = original + (view.Wrong ?
                        (narrow ? $"{Names[(int)r.Action]} → {name} · {KeyDirectory.RowLabel(item!.Key)}" :
                        $"检查{Names[(int)r.Action]} · {name}触发 {key}") :
                        report.HeldMask != 0 ? "未新增按键 · 当时保留已有键" : "未新增按键 · 当时无模拟键");
                }
                else
                {
                    string verdict = item?.Change switch
                    {
                        Activation.Lock => "已锁定", Activation.Unlock => "已解锁",
                        null => "未触发", _ => "已触发"
                    };
                    Outcome.Text = name + " · " + verdict;
                    OutcomeDetail.Text = original + PeakDetail();
                }
            }
            else if (view.Wrong)
            {
                Outcome.Text = $"预期{Names[(int)r.Action]} · {name}抢先";
                string wanted = KeyDirectory.Full(r.Plan[r.Action].Binding);
                if (narrow)
                {
                    wanted = KeyDirectory.RowLabel(r.Plan[r.Action].Binding);
                    key = KeyDirectory.RowLabel(r.Plan[view.Actual].Binding);
                }
                OutcomeDetail.Text = original + (narrow ? $"{wanted} → {key} {view.KeyState}" :
                    $"预期 {wanted} · 实际 {key} {view.KeyState}");
            }
            else if (view.Tie)
            {
                string members = "";
                foreach (var action in view.Members())
                    members += (members.Length == 0 ? "" : "、")+Names[(int)action];
                Outcome.Text = members+"同时达标";
                OutcomeDetail.Text = original + (live.Held ? "未新增按键 · 已有键保留" : "未新增按键 · 当前无模拟键");
            }
            else
            {
                string status = item == null ? "未触发" : item.Change is Activation.Lock or Activation.Unlock ?
                    view.KeyState : "已触发";
                Outcome.Text = name+" · "+status;
                OutcomeDetail.Text = original + PeakDetail();
            }
        }
        if (result?.Comparison != null && shownComparison != result.Round.Id)
        {
            shownComparison = result.Round.Id;
            if (detailPage == null && currentPage == ActionsTab && workspace.Exit == ExitState.Open)
                OutcomePage();
        }
        if (detailPage != OutcomePage || outcome == displayedOutcome) return;
        if (outcome == null) CloseDetail();
        else OutcomePage();
    }

    private void WhyClicked(object sender, RoutedEventArgs e)
    {
        CloseDetail();
        OutcomePage();
    }

    private static string RuleText(ActionRule rule) =>
        (rule.Mode == TriggerMode.Hold ? "按住" : rule.Mode == TriggerMode.Toggle ? "切换" : $"单击 {rule.TapMs} 毫秒") +
        $" · 触发 {rule.Trigger}% · 释放 {rule.Release}% · 延时 {rule.DelayMs} 毫秒";

    private static (string Reason, string Advice) Explain(OutcomeView view)
    {
        var r = view.Round;
        if (view.Tie) return ("同时达标，本次未新增按键","想分开试时，可选单项调试");
        if (view.Wrong) return (Names[(int)view.Actual]+"先触发","可选单项调试，先看想做的动作");
        if (r.Result == RoundResult.Completed)
            return ("已触发 · "+view.KeyState,view.Result.Source.Kind == DemoKind.Short ?
                "短动作也触发了。若非本意，可考虑增加延时" : "符合预期就保留当前设置");
        var info = Advice.For(view.Result);
        return (info.Reason,info.Hint);
    }

    private void OutcomePage()
    {
        if (outcome is not { } view) { CloseDetail(); return; }
        if (view.Result != displayedOutcome?.Result) furtherAdvice = false;
        displayedOutcome = view;
        Mark(Why,true);
        var r = view.Round;
        var rule = r.Plan[r.Action];
        if (view.Old && view.Undo is { } undo && !view.Tie && !view.Wrong)
        {
            var rows = UndoRows(undo.Step);
            Report(Names[(int)r.Action]+" · 原参数",
                [ReportText("原参数 · "+Verdict(r.Contribution),"Muted"),
                 ReportText("撤销后等待新动作，不自动播放"),.. rows],
                [ReportText("原 "+RuleText(rule)),ReportText("现 "+RuleText(view.Current.Plan[r.Action])),
                 ReportText(view.KeysNow)],UndoButton(view,undo));
            return;
        }
        if (view.Result.Check != null && (view.Wrong || view.Tie) && !view.Old)
        {
            CompetitionPage(view);
            return;
        }
        if (!view.Old && !view.Tie && !view.Wrong)
        {
            if (view.Result.Comparison is { } before && !furtherAdvice) ComparisonPage(view,before);
            else AdvicePage(view);
            return;
        }
        var (reason,advice) = Explain(view);
        bool small = expanded;
        string[] main = [], data = [];
        void Fact(string line) => main = [.. main,line];
        void DetailLine(string line) => data = [.. data,line];
        string Key(FaceAction a) => KeyDirectory.Full(r.Plan[a].Binding);
        if (view.Tie || view.Wrong)
        {
            foreach (var member in view.Members())
            {
                var level = r.Decision!.Signals[member];
                string role = view.Tie ? "" : member == r.Action ? "预期 " : "抢先 ";
                Fact($"{role}{Names[(int)member]} · {Key(member)}"+(view.Tie ? " 未新增" : ""));
                DetailLine($"{Names[(int)member]} · 判定时 {level:0.##}% · 触发 {r.Plan[member].Trigger}%");
            }
            if (view.Tie) DetailLine($"本次播放累计冲突 {view.Conflicts} 次");
            else Fact($"{Key(view.Actual)} {view.KeyState}");
        }
        else
        {
            Fact($"{Key(r.Action)} · 峰值 {view.Result.Peak:0.##}% · 触发 {rule.Trigger}%");
            if (view.Result.Check?.Recent is { } recent && recent != view.Result.Peak)
                Fact($"整轮最高 {view.Result.Peak:0.##}% · 最近一次 {recent:0.##}%");
            if (view.Result.Companion is > 0 and var other)
                Fact($"{(r.Action == FaceAction.LeftEye ? "右眼" : "左眼")}伴随 {other:0.##}%");
            if (r.SpanAtLine is { } span)
            {
                string timing = r.Contribution != null ? "从达线到触发" : "连续达线";
                int observe = r.Action switch
                {
                    FaceAction.LeftEye => r.Plan.LeftProfile.ObserveMs,
                    FaceAction.RightEye => r.Plan.RightProfile.ObserveMs,
                    _ => 0
                };
                string limit = r.Reason == DecisionReason.ObservingEyes ||
                    r.Contribution != null && observe > rule.DelayMs ? $"双眼观察 {observe}" : $"延时 {rule.DelayMs}";
                Fact($"{timing} {span.TotalMilliseconds:0.##} 毫秒 · {limit} 毫秒");
            }
            if (!view.Old) DetailLine(RuleText(rule));
        }

        if (view.Old)
        {
            foreach (var a in view.Members())
            {
                var before = r.Plan[a];
                var after = view.Current.Plan[a];
                if (before == after) continue;
                string Describe(ActionRule item) => KeyDirectory.Full(item.Binding)+(item.Enabled ? "" : " · 关闭");
                bool bindingChanged = before.Binding != after.Binding || before.Enabled != after.Enabled;
                if (bindingChanged) DetailLine($"{Names[(int)a]} · 原 {Describe(before)} → 现 {Describe(after)}");
                if (before with { Binding = after.Binding, Enabled = after.Enabled } != after)
                {
                    string subject = !bindingChanged && (view.Tie || view.Wrong) ? Names[(int)a]+" · " : "";
                    DetailLine(subject+"原 "+RuleText(before));
                    DetailLine("现 "+RuleText(after));
                }
            }
            string changes = "";
            void Changed(string what) => changes += (changes.Length == 0 ? "" : "、")+what;
            if (view.Result.Conditions.Calibration != view.Current.Calibration) Changed("校准");
            if (r.Plan.Only != view.Current.Plan.Only) Changed("调试范围");
            if (view.Result.Conditions.Capture != view.Current.Capture || view.Result.Conditions.Area != view.Current.Area)
                Changed("采集");
            if (view.Result.Conditions.RecognitionLimit != view.Current.RecognitionLimit) Changed("帧率上限");
            if (r.Plan.Safety != view.Current.Plan.Safety) Changed("安全保护");
            if (changes.Length != 0) DetailLine(changes+"已变化");
            if (data.Length == 0) DetailLine("其他参数已变化");
            advice = !view.Current.Plan[r.Action].Enabled ? "原参数仅供参考，当前动作未启用" :
                view.Current.Plan.Only is { } only && only != r.Action ? "原动作不在当前调试范围内" :
                view.Result.Comparison is { Undo:false } ? "撤销条件已变化，请按当前设置重新检查" :
                "原参数结果仅供参考，请按当前设置再试";
        }

        string[] summary = [reason,.. main,view.KeysNow,advice];
        string[] lines = [.. summary,.. data];
        var heights = new GridLength[lines.Length + 1];
        Array.Fill(heights,Star);
        heights[0] = Auto;
        Layout(OutcomePage,heights);
        string title = view.Old ? "原参数" : view.Result.Check != null ? "检查完成" : DemoNames[(int)view.Result.Source.Kind];
        string name = Names[(int)r.Action];
        Header(title.StartsWith(name,StringComparison.Ordinal) ? title : name+" · "+title);
        int i = 1;
        foreach (string line in lines)
        {
            var caption = Caption(line);
            if (small) caption.FontSize = 17;
            if (line == reason)
            {
                caption.FontWeight = FontWeights.Bold;
                caption.Foreground = Outcome.Foreground;
                caption.FontSize = small ? 19 : FontSize + 2;
            }
            else if (line == view.KeysNow && line != "当前无模拟键") caption.Foreground = Ink("Amber");
            else if (line == advice || line.StartsWith("原 ")) caption.Foreground = Ink("Muted");
            if (!small && i > summary.Length)
            {
                caption.FontSize = FontSize - 1;
                if (i == summary.Length+1)
                    Put(i,new Border { BorderBrush = Ink("Line"), BorderThickness = new Thickness(0,1,0,0),
                        Margin = new Thickness(14,0,14,0) });
            }
            Put(i++,caption);
        }
    }
}
