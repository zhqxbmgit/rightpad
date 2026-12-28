using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal enum RestoreResult { Restored, Disabled, Occupied, NeedsBinding, Invalid, Stale, Busy }
internal enum TrialField
{
    Binding, Enabled, Mode, Sensitivity, Delay, Duration,
    Loss, MouseLimit, Device, Resolution, CaptureRate, Area, Mirror, Recognition, Preview, PreviewRate
}

// Ephemeral, immutable references to the two images used to draw a comparison.
// Only ordinary settings are compared. Scope, sampling and live keys stay in the session.
internal readonly record struct TrialChange(TrialSettings Saved, TrialSettings Trial, TrialField Field,
    FaceAction Action = default)
{
    internal static readonly string[] Actions = ["左眼闭合", "右眼闭合", "双眉抬起", "下巴左移", "下巴右移"];
    private static readonly TrialField[] Fields = Enum.GetValues<TrialField>();

    internal static TrialChange[] Compare(TrialSettings saved, TrialSettings trial)
    {
        if (saved == trial) return [];
        var result = new TrialChange[Actions.Length * (int)TrialField.Loss + Fields.Length - (int)TrialField.Loss];
        int count = 0;
        void Add(TrialChange item)
        {
            if (item.Revert() != trial) result[count++] = item;
        }
        for (int i = 0; i < Actions.Length; i++)
            foreach (var field in Fields)
                if (field < TrialField.Loss) Add(new(saved, trial, field, (FaceAction)i));
        foreach (var field in Fields)
            if (field >= TrialField.Loss) Add(new(saved, trial, field));
        Array.Resize(ref result, count);
        return result;
    }

    // Compare and restore the same typed fields, never parse a displayed value.
    // The workspace applies binding + required switch-off atomically after checking ownership.
    internal TrialSettings Revert()
    {
        var x = Trial;
        var y = Saved;
        if (Field < TrialField.Loss)
        {
            var rule = x.Plan[Action];
            var baseline = y.Plan[Action];
            return x.WithRule(Action, Field switch
            {
                TrialField.Binding => rule with { Binding = baseline.Binding },
                TrialField.Enabled => rule with { Enabled = baseline.Enabled },
                TrialField.Mode => rule with { Mode = baseline.Mode },
                TrialField.Sensitivity => rule with { Trigger = baseline.Trigger, Release = baseline.Release },
                TrialField.Delay => rule with { DelayMs = baseline.DelayMs },
                TrialField.Duration => rule with { TapMs = baseline.TapMs },
                _ => throw new ArgumentOutOfRangeException()
            });
        }
        return Field switch
        {
            TrialField.Loss => x with { Safety = x.Safety with { LossMs = y.Safety.LossMs } },
            TrialField.MouseLimit => x with { Safety = x.Safety with { MouseSeconds = y.Safety.MouseSeconds } },
            TrialField.Device => x with { Capture = x.Capture with { Device = y.Capture.Device } },
            TrialField.Resolution => x with { Capture = x.Capture with { Width = y.Capture.Width, Height = y.Capture.Height } },
            TrialField.CaptureRate => x with { Capture = x.Capture with { Fps = y.Capture.Fps } },
            TrialField.Area => x with { Area = y.Area },
            TrialField.Mirror => x with { Mirror = y.Mirror },
            TrialField.Recognition => x with { RecognitionLimit = y.RecognitionLimit },
            TrialField.Preview => x with { Preview = y.Preview },
            TrialField.PreviewRate => x with { PreviewFps = y.PreviewFps },
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    internal string Title => (Field < TrialField.Loss ? Actions[(int)Action] : "") + (Field switch
    {
        TrialField.Binding => "绑定", TrialField.Enabled => "开关", TrialField.Mode => "触发方式",
        TrialField.Sensitivity => "灵敏度", TrialField.Delay => "触发延时", TrialField.Duration => "单击时长",
        TrialField.Loss => "遮挡宽限", TrialField.MouseLimit => "最长按住时间",
        TrialField.Device => "示例摄像头", TrialField.Resolution => "采集分辨率",
        TrialField.CaptureRate => "摄像头采集帧率", TrialField.Area => "识别区域",
        TrialField.Mirror => "镜像预览", TrialField.Recognition => "识别帧率上限",
        TrialField.Preview => "显示预览", TrialField.PreviewRate => "预览刷新率",
        _ => throw new ArgumentOutOfRangeException()
    });

    internal static string RecognitionText(int? limit) => limit is int fps ? $"{fps} FPS" : "跟随采集";

    internal string Describe(TrialSettings settings)
    {
        var rule = settings.Plan[Action];
        var capture = settings.Capture;
        return Field switch
        {
            TrialField.Binding => KeyDirectory.Full(rule.Binding),
            TrialField.Enabled => rule.Enabled ? "已启用" : "已关闭",
            TrialField.Mode => rule.Mode switch { TriggerMode.Hold => "按住", TriggerMode.Toggle => "切换", _ => "单击" },
            TrialField.Sensitivity => $"触发 {rule.Trigger}%\n释放 {rule.Release}%",
            TrialField.Delay => $"{rule.DelayMs} 毫秒", TrialField.Duration => $"{rule.TapMs} 毫秒",
            TrialField.Loss => $"{settings.Safety.LossMs} 毫秒",
            TrialField.MouseLimit => $"{settings.Safety.MouseSeconds} 秒",
            TrialField.Device => capture.Device == 0 ? "默认设备" : $"设备 {capture.Device}",
            TrialField.Resolution => $"{capture.Width} × {capture.Height}",
            TrialField.CaptureRate => $"{capture.Fps} FPS",
            TrialField.Area => settings.Area is { } a ? $"({a.Left}, {a.Top})\n({a.Right}, {a.Bottom})" : "全画面",
            TrialField.Mirror => settings.Mirror ? "开启" : "关闭",
            TrialField.Recognition => RecognitionText(settings.RecognitionLimit),
            TrialField.Preview => settings.Preview ? "显示" : "隐藏",
            TrialField.PreviewRate => $"{settings.PreviewFps} FPS",
            _ => throw new ArgumentOutOfRangeException()
        };
    }
}
