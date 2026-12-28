using System;
using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private void AdvancedClicked(object sender, RoutedEventArgs e)
    {
        if (sender == Protection) SafetyPage();
        else Parameters();
    }

    private Grid Steps(int current, int large, Func<int, int> adjusted, Action<int> change, int small = 1)
    {
        Button Step(int step, string name)
        {
            int next = adjusted(step);
            return Command(name, (step > 0 ? "+" : "−") + Math.Abs(step), () => change(next), next != current);
        }
        return Line((Step(-large, "LessLarge"), 1), (Step(-small, "Less"), 1),
                    (Step(small, "More"), 1), (Step(large, "MoreLarge"), 1));
    }

    private void Parameters()
    {
        var rule = Rule;
        var saved = SavedRule;
        bool tap = rule.Mode == TriggerMode.Tap;
        Layout(Parameters, Auto, Star, Star, Star, tap ? Star : new GridLength(0), Auto);
        Header(ActionTitleText + " · 高级参数");
        void Row(int row, string title, RuleParameter parameter, int value, int previous, int large, string unit)
        {
            ActionRule Changed(int n) => rule.Adjust(parameter, n > 0, Math.Abs(n) == large);
            int Read(ActionRule r) => parameter switch
            {
                RuleParameter.Trigger => r.Trigger, RuleParameter.Release => r.Release,
                RuleParameter.DelayMs => r.DelayMs, _ => r.TapMs
            };
            var steps = Steps(value, large, n => Read(Changed(n)), next =>
            {
                ChangeRule(rule with { Trigger = parameter == RuleParameter.Trigger ? next : rule.Trigger,
                    Release = parameter == RuleParameter.Release ? next : rule.Release,
                    DelayMs = parameter == RuleParameter.DelayMs ? next : rule.DelayMs,
                    TapMs = parameter == RuleParameter.TapMs ? next : rule.TapMs });
                Parameters();
            });
            Put(row, Line((Caption($"{title}  {value}{unit}  ·  已保存 {previous}{unit}", previous != value), 1.2), (steps, 1)));
        }
        Row(1, "触发", RuleParameter.Trigger, rule.Trigger, saved.Trigger, 5, "%");
        Row(2, "释放", RuleParameter.Release, rule.Release, saved.Release, 5, "%");
        Row(3, "触发延时", RuleParameter.DelayMs, rule.DelayMs, saved.DelayMs, 10, " ms");
        if (tap) Row(4, "单击持续", RuleParameter.TapMs, rule.TapMs, saved.TapMs, 10, " ms");
        void Shift(Button button)
        {
            SensitivityClicked(button, new RoutedEventArgs());
            Parameters();
        }
        Put(5, Line((Command("Easy", "更容易触发", () => Shift(Easier), Easier.IsEnabled), 1),
                    (Command("Hard", "更难触发", () => Shift(Harder), Harder.IsEnabled), 1),
                    (Command("Reset", "恢复已保存灵敏度", () => Shift(ResetSensitivity), ResetSensitivity.IsEnabled), 1.4)));
    }

    private void SafetyPage()
    {
        var safety = Trial.Safety;
        Layout(SafetyPage, Auto, Star, Auto, Star, Auto, Star);
        Header("安全保护 · 五项共用");
        void Apply(FaceSafety value)
        {
            if (workspace.Edit(Trial with { Safety = value })) Updated();
            SafetyPage();
        }
        Put(1, Caption($"遮挡宽限  {safety.LossMs} 毫秒　期间不新增触发", true));
        Put(2, Steps(safety.LossMs, 100, n => safety.AdjustLoss(n > 0, Math.Abs(n) == 100).LossMs,
            next => Apply(safety with { LossMs = next }), 10));
        Put(3, Caption($"鼠标左、右键最长按住  {safety.MouseSeconds} 秒　分别计时", true));
        Put(4, Steps(safety.MouseSeconds, 10, n => safety.AdjustMouse(n > 0, Math.Abs(n) == 10).MouseSeconds,
            next => Apply(safety with { MouseSeconds = next })));
        Put(5, Caption("任一保护到期即松开全部面部模拟键。正常放松立即松开按住键。"));
    }
}
