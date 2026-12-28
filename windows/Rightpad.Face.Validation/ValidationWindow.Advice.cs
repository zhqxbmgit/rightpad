using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private RoundId? shownComparison;
    private bool furtherAdvice;
    private static string Verdict(Contribution? key) => key == null ? "未触发" : "已触发";
    private static string EndState(Contribution? key) => key?.Change switch
    {
        Activation.Lock => "已锁定", Activation.Unlock => "已解锁",
        Activation.Tap => "已单击并释放", Activation.Press => "已按下并释放", _ => "无按键"
    };

    private TextBlock ReportText(string text, string? ink = null, bool bold = false)
    {
        var label = Caption(text);
        if (expanded) label.FontSize = 17;
        if (ink != null) label.Foreground = Ink(ink);
        if (bold) label.FontWeight = FontWeights.SemiBold;
        label.TextAlignment = TextAlignment.Left;
        label.HorizontalAlignment = HorizontalAlignment.Stretch;
        return label;
    }

    private void Report(string title, UIElement[] facts, UIElement[] data, UIElement? apply = null,
        UIElement[]? tail = null)
    {
        tail ??= [];
        UIElement[] rows = [.. facts,.. data,.. tail];
        var heights = new GridLength[1 + rows.Length + (apply == null ? 0 : 1)];
        Array.Fill(heights,Star);
        for (int i=0;i<rows.Length;i++)
            if (rows[i] is TextBlock label && label.Text.Contains('\n'))
                heights[i+1] = new GridLength(2,GridUnitType.Star);
        heights[0] = Auto;
        if (apply != null) heights[^1] = Auto;
        Layout(OutcomePage,heights);
        Header(title);
        if (tail.Length > 0)
        {
            var band = new Border { Background = Ink("BackgroundRow"), CornerRadius = new CornerRadius(6) };
            Grid.SetRowSpan(band,facts.Length);
            Put(1,band);
        }
        for (int i=0;i<rows.Length;i++) Put(i+1,rows[i]);
        if (apply != null) Put(rows.Length+1,apply);
    }

    private UIElement Values(string name, string before, string after, string color = "Amber", bool title = false)
    {
        var first = ReportText(name,title ? color : "Muted",title);
        var middle = ReportText(before,title ? color : null,title);
        var last = ReportText(after,color,true);
        return expanded ? Line((first,26),(middle,33),(ReportText("→","Muted"),8),(last,33)) :
            Line((first,27),(middle,29),(ReportText("→","Muted"),9),(last,35));
    }

    private void AdvicePage(OutcomeView view)
    {
        var result = view.Result;
        var r = view.Round;
        var rule = r.Plan[r.Action];
        var info = Advice.For(result,workspace.RecentlyEasier(r.Action));
        var key = KeyDirectory.Full(rule.Binding);
        var peak = Advice.Level(result.Peak!.Value,rule.Trigger);
        var fired = r.Contribution != null;
        var delay = r.Reason == DecisionReason.WaitingDelay;
        var time = r.SpanAtLine?.TotalMilliseconds;
        int observe = r.Action switch
        {
            FaceAction.LeftEye => r.Plan.LeftProfile.ObserveMs,
            FaceAction.RightEye => r.Plan.RightProfile.ObserveMs,
            _ => 0
        };
        UIElement[] facts = [], data = [];
        void Fact(UIElement row) => facts = [.. facts,row];
        void Detail(string text) => data = [.. data,ReportText(text,"Muted")];
        Fact(ReportText(fired ? key+" "+EndState(r.Contribution) : info.Reason,fired ? "Mint" : "Miss",true));
        if (delay && time.HasValue)
            Fact(ReportText($"连续达线 {Advice.Duration(time.Value,rule.DelayMs)} 毫秒 · 延时 {rule.DelayMs} 毫秒"));
        else Fact(ReportText((fired ? "" : key+" · ")+$"最高 {peak} · 触发线 {rule.Trigger}%"));
        if (result.Check?.Recent is { } recent && recent != result.Peak)
            Fact(ReportText($"整轮最高 {peak} · 最近一次 {Advice.Level(recent,rule.Trigger)}"));
        if (result.Companion is > 0 and var other)
            Detail($"{(r.Action == FaceAction.LeftEye ? "右眼" : "左眼")}伴随 {other:0.##}%");
        if (r.Decision != null)
            Detail($"触发时 {r.Decision.Signals[r.Action]:0.##}% · 最高 {peak}");
        else if (delay) Detail($"{key} 未触发 · 最高 {peak}");
        if (time != null)
        {
            string interval = fired ? "从达线到触发" : "连续达线";
            string limit = observe > rule.DelayMs || r.Reason == DecisionReason.ObservingEyes ?
                $"双眼观察 {observe}" : $"延时 {rule.DelayMs}";
            var line = $"{interval} {Advice.Duration(time.Value,Math.Max(observe,rule.DelayMs))} 毫秒 · {limit} 毫秒";
            if (expanded && fired && result.Source.Kind == DemoKind.Short) Fact(ReportText(line));
            else if (!delay) Detail(line);
        }
        if (expanded && rule.Mode == TriggerMode.Tap)
            Detail($"单击 {rule.TapMs} 毫秒 · 延时 {rule.DelayMs} 毫秒\n触发 {rule.Trigger}% · 释放 {rule.Release}%");
        else Detail(RuleText(rule));
        Detail(view.KeysNow);
        if (!furtherAdvice && view.Undo is { } undo)
        {
            if (fired && (undo.Step.Delay || undo.Step.After.Trigger < undo.Step.Before.Trigger))
                Fact(ReportText("如果刚才是误触，可撤销上次调整","Muted"));
            var again = info.Next != null && view.CanAdjust && info.Next != undo.Step.Restore(rule);
            Report(Names[(int)r.Action]+" · "+Verdict(r.Contribution),facts,data,
                UndoCommands(view,undo,again),UndoRows(undo.Step));
            return;
        }
        Button? button = null;
        if (fired)
            Fact(ReportText(result.Source.Kind == DemoKind.Short ?
                "若非本意，可降低灵敏度" : "如果刚才是误触","Muted",true));
        if (info.Next is { } next && view.CanAdjust)
        {
            bool harder = next.Trigger > rule.Trigger;
            if (!expanded) Fact(Values("参数","当前值","建议试用值","CheckBlue",true));
            if (delay)
                Fact(Values("延时",$"{rule.DelayMs} 毫秒",$"{next.DelayMs} 毫秒"));
            else
            {
                Fact(Values("触发阈值",rule.Trigger+"%",next.Trigger+"%"));
                Fact(Values("释放阈值",rule.Release+"%",next.Release+"%"));
            }
            Fact(ReportText(info.Hint,"Amber"));
            Fact(ReportText(harder ? "主动触发也更难。只试用，不自动保存" :
                "立即试用，不会自动保存","Muted"));
            var change = harder ? "更难触发" : delay ? "缩短延时" : "更容易触发";
            var text = change + (result.CompleteExample ? "并复测相同示例" : "并重新检查");
            button = Command("ApplyAdvice",text,() => TryAdvice(view));
            AutomationProperties.SetName(button,Names[(int)r.Action]+"，"+text);
            if (harder) button.Foreground = button.BorderBrush = Ink("Amber");
            else button.Tag = "primary";
        }
        else
        {
            Fact(ReportText(info.Next == null ? info.Hint : view.Blocked!,"Muted"));
            if (workspace.RecentlyEasier(r.Action) && fired && view.Blocked != null)
                Fact(ReportText(view.Blocked));
        }
        Report(Names[(int)r.Action]+" · "+Verdict(r.Contribution),facts,data,button);
    }

    private UIElement[] UndoRows(TrialStep step)
    {
        var heading = ReportText("撤销预告 · 仅"+Names[(int)step.Action],null,true);
        var keep = ReportText("其他修改保留","Muted");
        var current = step.After;
        var prior = step.Before;
        UIElement row = step.Delay ? Values("触发延时",current.DelayMs+" 毫秒",prior.DelayMs+" 毫秒") :
            expanded ? ReportText($"触发 {current.Trigger}% → {prior.Trigger}%　释放 {current.Release}% → {prior.Release}%","Amber",true) :
            Line((Values("触发",current.Trigger+"%",prior.Trigger+"%"),1),
                (Values("释放",current.Release+"%",prior.Release+"%"),1));
        return [Line((heading,63),(keep,37)),row];
    }

    private Button UndoButton(OutcomeView view, UndoOffer undo)
    {
        var text = undo.Replay ? "撤销上次调整并复测" : "撤销上次调整并重新检查";
        var button = Command("UndoAdvice",text,() => TryAdvice(view,undo));
        button.Foreground = button.BorderBrush = Ink("Amber");
        button.Background = Ink("Tint");
        var step = undo.Step;
        var change = step.Delay ? $"延时从 {step.After.DelayMs} 到 {step.Before.DelayMs} 毫秒" :
            $"触发从 {step.After.Trigger}% 到 {step.Before.Trigger}%，释放从 {step.After.Release}% 到 {step.Before.Release}%";
        AutomationProperties.SetName(button,Names[(int)step.Action]+"，"+text+"，"+change+"，其他修改保留");
        return button;
    }

    private UIElement UndoCommands(OutcomeView view, UndoOffer undo, bool offerNext)
    {
        var revert = UndoButton(view,undo);
        if (!offerNext) return revert;
        var further = Command("FurtherAdvice","再调一级 ›",() =>
        {
            if (!ReferenceEquals(view,displayedOutcome)) return;
            furtherAdvice = true;
            OutcomePage();
        });
        return Line((further,36),(revert,64));
    }

    private void TryAdvice(OutcomeView view, UndoOffer? undo = null)
    {
        if (detailPage != OutcomePage || !ReferenceEquals(displayedOutcome,view)) return;
        // Reading the panel can leave a periodic tick due on the dispatcher.
        // Service it before publication, still under the old rule and the normal
        // capture filter. A gap, a lost target or a stale click still invalidates
        // the offer. This cannot satisfy the post-publication neutral gate.
        if (Session is { } sim && sim.Snapshot is { PracticeReady:true, Practice.Playing:null,
            Observation:{ } previous } && sim.Elapsed - previous.Frame.CapturedAt >= ExampleInterval)
        {
            SupplyPeriodicFrame();
            if (!ReferenceEquals(displayedOutcome,view) || detailPage != OutcomePage) return;
        }
        if (!(undo == null ? workspace.ApplyAdvice(view.Result) : workspace.UndoAdvice(undo)))
        {
            Refresh();
            if (detailPage == OutcomePage && ReferenceEquals(displayedOutcome,view))
                Report(undo == null ? "未试用" : "未撤销",[ReportText("条件已变化，草稿未改变。请重新检查。")],
                    [ReportText("确认目标、放松并检查当前动作。")]);
            return;
        }
        manual = true;
        gesture = null;
        selected = view.Round.Action;
        SelectPage(ActionsTab);
        // If the next capture is already due, do not wait another dispatcher
        // interval. This is the regular, rate-limited producer, not SendNow.
        SupplyPeriodicFrame();
    }

    private void ComparisonPage(OutcomeView view, Comparison before)
    {
        var r = view.Round;
        var now = r.Plan[r.Action];
        var old = before.Before;
        var key = r.Contribution;
        var text = (before.Key != null,key != null) switch
        {
            (false,true) => "调整后可以触发了", (true,false) => "调整后未触发",
            (true,true) => "调整后仍能触发", _ => "调整后仍未触发"
        };
        if (before.Undo) text = text.Replace("调整后","撤销后");
        var same = old.DelayMs == now.DelayMs ?
            $"最高 {Advice.Level(view.Result.Peak!.Value,now.Trigger)} · 触发线 {old.Trigger}% → {now.Trigger}%" :
            (before.Span is { } span ? $"原达线 {Advice.Duration(span.TotalMilliseconds,old.DelayMs)} 毫秒" :
                before.Peak < old.Trigger ? "原动作未达触发线" : "原达线时长未知") +
            $" · 延时 {old.DelayMs} → {now.DelayMs} 毫秒";
        string KeyName(Contribution? item) => item == null ? "无" : KeyDirectory.Full(item.Key);
        var color = key == null ? "Miss" : "Mint";
        UIElement[] facts = [
            ReportText(text+" · 相同示例",color,true),ReportText(same),
            ReportText(key == null ? Advice.For(view.Result).Reason+" · 无按键" : KeyName(key)+" "+EndState(key))
        ];
        var from = before.Undo ? "撤销前" : "调整前";
        var current = workspace.Saved.Plan[r.Action] == now ? "当前值" : "当前试用值";
        var to = before.Undo ? "撤销后" : "调整后";
        bool limitedHeight = Surface.ActualHeight < (FontSize >= 23 ? 824 : 741);
        UIElement[] data = limitedHeight ? [
            Values("参数变化",from,before.Undo ? to : current,"CheckBlue",true),
            Values("触发/释放",$"{old.Trigger}%/{old.Release}%",$"{now.Trigger}%/{now.Release}%"),
            Values("延时",old.DelayMs+" 毫秒",now.DelayMs+" 毫秒"),
            Values("实际结果",Verdict(before.Key),Verdict(key),color,true),
            ReportText("模拟键　"+(KeyName(before.Key)==KeyName(key) ? KeyName(key)+"（两次相同）" :
                KeyName(before.Key)+" → "+KeyName(key))),
            Values("结束状态",EndState(before.Key),EndState(key),color)
        ] : [
            Values("参数变化",from,before.Undo ? to : current,"CheckBlue",true),
            Values("触发阈值",old.Trigger+"%",now.Trigger+"%"),
            Values("释放阈值",old.Release+"%",now.Release+"%"),
            Values("延时",old.DelayMs+" 毫秒",now.DelayMs+" 毫秒"),
            Values("实际结果",from,to,"CheckBlue",true),
            Values("触发结果",Verdict(before.Key),Verdict(key),color),
            Values("模拟键",KeyName(before.Key),KeyName(key),color),
            Values("结束状态",EndState(before.Key),EndState(key),color)
        ];
        UIElement? commands = null;
        UIElement[] tail;
        if (before.Undo)
        {
            tail = [ReportText("已撤销"+Names[(int)r.Action]+"的上次调整","CheckBlue",true),
                ReportText(old.DelayMs == now.DelayMs ? $"已恢复触发 {now.Trigger}%、释放 {now.Release}%" :
                    $"已恢复触发延时 {now.DelayMs} 毫秒"),
                ReportText(workspace.Dirty ? "其他修改保留，仍有未保存项" : "当前与已保存值一致","Muted")];
        }
        else if (view.Undo is { } undo)
        {
            tail = UndoRows(undo.Step);
            commands = UndoCommands(view,undo,
                key == null && before.Key == null && view.CanAdjust && Advice.For(view.Result).Next != null);
        }
        else tail = [ReportText(workspace.Saved.Plan[r.Action] == now ? "当前与已保存值一致" :
            view.Blocked ?? "上次调整已失效，请重新检查","Muted")];
        Report(Names[(int)r.Action]+"复测",facts,data,commands,tail);
    }
}
