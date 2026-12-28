using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// All values come from one settled attempt. A rounded display never drives the decision.
internal sealed record Advice(string Reason, string Hint, ActionRule? Next = null)
{
    internal static string Amount(double n) => n is > 0 and < .01 ? "不足 0.01" : $"{n:0.##}";

    internal static string Level(double n, int line) =>
        n < line && Math.Round(n,2) >= line ? $"<{line}%" : $"{n:0.##}%";

    // Keep compact readouts on the same side of each boundary as the evaluator.
    internal static string LiveLevel(double? value, ActionRule rule)
    {
        if (value is not double n) return "—";
        if (n < rule.Trigger && n >= rule.Trigger - .5) return $"<{rule.Trigger}%";
        if (n > rule.Release && n < rule.Release + .5) return $">{rule.Release}%";
        return $"{n:0}%";
    }

    internal static string Duration(double ms, int required) =>
        ms < required && Math.Round(ms,2) >= required ? $"<{required}" : Amount(ms);

    internal static Advice For(PracticeResult result, bool recentlyEasier = false)
    {
        var r = result.Round;
        var rule = r.Plan[r.Action];
        if (r.Result == RoundResult.Completed)
        {
            if (recentlyEasier) return new("已触发","刚提高过灵敏度，先核对上一步调整");
            var next = rule.AdjustSensitivity(false);
            if (next == rule) return new("已触发","触发线已到上限，无法再降低灵敏度");
            string effect = result.Peak < next.Trigger ? "本次强度达不到新要求" :
                "本次强度仍够，仍可能触发";
            return new("已触发",effect,next);
        }
        if (r.Result != RoundResult.NotTriggered) return new("无法判断","请重新检查");
        if (r.Reason == DecisionReason.ObservingEyes)
            return new("双眼观察时间不足","可按舒适的节奏再试");
        if (r.Reason == DecisionReason.FinalCheck)
            return new("最后一次观测未达到触发线","放松后重新检查");
        if (r.Reason is DecisionReason.Ambiguous or DecisionReason.BothEyes or DecisionReason.Suppressed)
            return new("分类保护，本次未触发","放松后单独试这个动作");
        if (r.Reason == DecisionReason.WaitingDelay && r.SpanAtLine is { } time &&
            time >= TimeSpan.Zero && time < TimeSpan.FromMilliseconds(rule.DelayMs))
        {
            var next = rule.Adjust(RuleParameter.DelayMs,false,true);
            return new($"持续时间还差 {Amount(rule.DelayMs-time.TotalMilliseconds)} 毫秒",
                "缩短延时可能增加误触",next);
        }
        if (result.Peak is > 0 and var peak && peak < rule.Trigger && r.Reason == DecisionReason.BelowTrigger)
        {
            var next = rule.AdjustSensitivity(true);
            string gap = $"离触发线还差 {Amount(rule.Trigger-peak)} 个百分点";
            return next == rule ? new(gap,"释放线已到下限，可先查看校准") :
                new(gap,"不必用力，提高灵敏度可能增加误触",next);
        }
        return new("本次未触发，原因未确定","放松后重新检查");
    }
}
