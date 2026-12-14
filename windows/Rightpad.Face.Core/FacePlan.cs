using System;
using System.Collections.Generic;

namespace Rightpad.Face.Core;

// All directions are the user's own. No mapping to device codes.
public enum FaceAction { LeftEye, RightEye, Brows, JawLeft, JawRight }
public enum TriggerMode { Hold, Toggle, Tap }
public enum RuleParameter { Trigger, Release, DelayMs, TapMs }
public enum BindingKind { Keyboard, Mouse, Xbox }

public readonly record struct FaceBinding(BindingKind Kind, string Key)
{
    public static System.Collections.ObjectModel.ReadOnlyCollection<FaceBinding> All { get; } = BuildCatalog().AsReadOnly();
    public bool Valid => All.Contains(this);

    private static List<FaceBinding> BuildCatalog()
    {
        var items = new List<FaceBinding>();
        void Add(BindingKind kind, params string[] keys)
        {
            foreach (string key in keys) items.Add(new(kind, key));
        }
        const BindingKind keyboard = BindingKind.Keyboard;
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789") Add(keyboard, c.ToString());
        for (int i = 1; i <= 24; i++) Add(keyboard, "F" + i);
        for (int i = 0; i <= 9; i++) Add(keyboard, "Numpad" + i);
        Add(keyboard, "Minus", "Equal", "LeftBracket", "RightBracket", "Backslash", "Semicolon", "Quote",
            "Backquote", "Comma", "Period", "Slash", "IntlBackslash", "Space", "Enter", "Tab", "Esc",
            "Backspace", "Caps Lock", "Num Lock", "Scroll Lock", "Print Screen", "Pause", "Application",
            "LeftShift", "RightShift", "LeftCtrl", "RightCtrl", "LeftAlt", "RightAlt", "LeftWin", "RightWin",
            "Left", "Up", "Right", "Down", "Insert", "Delete", "Home", "End", "Page Up", "Page Down",
            "NumpadMultiply", "NumpadAdd", "NumpadSubtract", "NumpadDecimal", "NumpadDivide", "NumpadEnter",
            "VolumeMute", "VolumeDown", "VolumeUp", "Select", "Execute", "Help");
        Add(BindingKind.Mouse, "Left", "Right", "Middle", "X1", "X2");
        Add(BindingKind.Xbox, "A", "B", "X", "Y", "LB", "RB", "Back", "Start", "Guide",
            "L3", "R3", "DpadUp", "DpadDown", "DpadLeft", "DpadRight", "LT", "RT");
        return items;
    }
}

public sealed record ActionRule(bool Enabled = false, FaceBinding? Binding = null,
    TriggerMode Mode = TriggerMode.Hold, int Trigger = 70, int Release = 40,
    int DelayMs = 0, int TapMs = 25)
{
    public static readonly ActionRule Off = new();
    public bool Valid => (Binding?.Valid ?? !Enabled) && Mode is >= TriggerMode.Hold and <= TriggerMode.Tap &&
        Release >= 0 && Release < Trigger && Trigger <= 100 &&
        DelayMs is >= 0 and <= 1000 && TapMs is >= 1 and <= 200;

    public ActionRule AdjustSensitivity(bool easier)
    {
        int shift = Math.Clamp(easier ? -5 : 5, -Release, 100 - Trigger);
        return this with { Trigger = Trigger + shift, Release = Release + shift };
    }

    public ActionRule Adjust(RuleParameter parameter, bool increase, bool coarse = false)
    {
        int Step(int value, int min, int max, int large)
        {
            int by = coarse ? large : 1;
            return Math.Clamp(value + (increase ? by : -by), min, max);
        }
        return parameter switch
        {
            RuleParameter.Trigger => this with { Trigger = Step(Trigger, Release + 1, 100, 5) },
            RuleParameter.Release => this with { Release = Step(Release, 0, Trigger - 1, 5) },
            RuleParameter.DelayMs => this with { DelayMs = Step(DelayMs, 0, 1000, 10) },
            RuleParameter.TapMs => this with { TapMs = Step(TapMs, 1, 200, 10) },
            _ => throw new ArgumentOutOfRangeException(nameof(parameter))
        };
    }
}

// Fixture values only. Later calibration can supply different evidence for each side.
public sealed record EyeProfile(int ObserveMs = 60, int MaxCompanion = 65, int MinDifference = 20,
    int Closed = 80)
{
    public bool Valid => ObserveMs >= 0 && MaxCompanion >= 0 && MaxCompanion < Closed &&
        Closed <= 100 && MinDifference is >= 1 and <= 100;
}

public sealed record FaceSafety(int LossMs = 300, int MouseSeconds = 30)
{
    public bool Valid => LossMs is >= 0 and <= 2000 && MouseSeconds is >= 1 and <= 120;

    public FaceSafety AdjustLoss(bool increase, bool coarse = false) =>
        this with { LossMs = Math.Clamp(LossMs + (increase ? 1 : -1) * (coarse ? 100 : 10), 0, 2000) };

    public FaceSafety AdjustMouse(bool increase, bool coarse = false) =>
        this with { MouseSeconds = Math.Clamp(MouseSeconds + (increase ? 1 : -1) * (coarse ? 10 : 1), 1, 120) };
}

public sealed record FacePlan(ActionRule LeftEye, ActionRule RightEye, ActionRule Brows,
    ActionRule JawLeft, ActionRule JawRight, FaceAction? Only = null)
{
    public EyeProfile LeftProfile { get; init; } = new();
    public EyeProfile RightProfile { get; init; } = new();
    public FaceSafety Safety { get; init; } = new();
    public TimeSpan MaxSampleGap { get; init; } = TimeSpan.FromMilliseconds(100);
    public static readonly FacePlan Demo = new(new(true, new(BindingKind.Xbox, "A")),
        ActionRule.Off, ActionRule.Off, ActionRule.Off, ActionRule.Off);

    public bool Valid => LeftEye?.Valid == true && RightEye?.Valid == true && Brows?.Valid == true &&
        JawLeft?.Valid == true && JawRight?.Valid == true && MaxSampleGap > TimeSpan.Zero &&
        LeftProfile?.Valid == true && RightProfile?.Valid == true && Safety?.Valid == true &&
        (Only is null or >= FaceAction.LeftEye and <= FaceAction.JawRight);

    public ActionRule this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}
