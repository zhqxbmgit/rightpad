using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// Presentation order only. Every symbol must resolve to the closed core catalog.
internal static class KeyDirectory
{
    internal static readonly string[] Groups =
    [
        "字母 A – L", "字母 M – X", "字母 Y、Z 和数字", "常用键", "方向与编辑", "左右修饰键",
        "符号", "功能键 F1 – F12", "功能键 F13 – F24", "数字小键盘", "小键盘运算符", "音量与其他"
    ];

    private static readonly string[] Pages =
    [
        "A B X Y LB RB LT RT L3 R3 Start Back", "DpadUp DpadDown DpadLeft DpadRight Guide",
        "Left Right Middle X1 X2",
        "A B C D E F G H I J K L", "M N O P Q R S T U V W X", "Y Z 1 2 3 4 5 6 7 8 9 0",
        "Space Enter Tab Esc Backspace Caps_Lock Num_Lock Scroll_Lock Print_Screen Pause Application",
        "Left Up Right Down Insert Delete Home End Page_Up Page_Down",
        "LeftShift RightShift LeftCtrl RightCtrl LeftAlt RightAlt LeftWin RightWin",
        "Minus Equal LeftBracket RightBracket Backslash Semicolon Quote Backquote Comma Period Slash IntlBackslash",
        "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12", "F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23 F24",
        "Numpad1 Numpad2 Numpad3 Numpad4 Numpad5 Numpad6 Numpad7 Numpad8 Numpad9 Numpad0",
        "NumpadMultiply NumpadAdd NumpadSubtract NumpadDecimal NumpadDivide NumpadEnter",
        "VolumeMute VolumeDown VolumeUp Select Execute Help"
    ];

    internal static int Count(BindingKind kind) => kind switch
    {
        BindingKind.Xbox => 2, BindingKind.Keyboard => Groups.Length, BindingKind.Mouse => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static FaceBinding[] Page(BindingKind kind, int page)
    {
        if (page < 0 || page >= Count(kind)) throw new ArgumentOutOfRangeException(nameof(page));
        var names = Pages[page + (kind == BindingKind.Xbox ? 0 : kind == BindingKind.Mouse ? 2 : 3)].Split(' ');
        var keys = new FaceBinding[names.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = new(kind, names[i].Replace('_', ' '));
            if (!keys[i].Valid) throw new InvalidOperationException(names[i]);
        }
        return keys;
    }

    internal static string Full(FaceBinding? binding) => binding is { } key ?
        (key.Kind switch { BindingKind.Xbox => "Xbox ", BindingKind.Keyboard => "键盘 ", _ => "鼠标 " }) +
        Label(key) : "未绑定";

    // The row is narrow. Keep the device and the distinguishing part of the key.
    // The selected action and the accessible name always use Full.
    internal static string RowLabel(FaceBinding? binding)
    {
        if (binding is not { } key) return Full(binding);
        if (key.Kind == BindingKind.Xbox && key.Key.StartsWith("Dpad",StringComparison.Ordinal))
            return "Xbox "+Label(key)[^1];
        if (key.Kind == BindingKind.Mouse) return "鼠标 "+Label(key).Replace("侧键 ","");
        if (key.Kind != BindingKind.Keyboard) return Full(binding);
        if (key.Key.StartsWith("Numpad",StringComparison.Ordinal)) return Label(key).Replace(" ","");
        return "键盘 "+(key.Key switch
        {
            "Print Screen" => "PrtSc", "Scroll Lock" => "ScrLk", "Caps Lock" => "Caps",
            "Num Lock" => "Num", "Page Up" => "PgUp", "Page Down" => "PgDn",
            "IntlBackslash" => "国际\\", "Backslash" => "\\", "Insert" => "Ins",
            "Delete" => "Del", "Execute" => "执行", "Select" => "选择",
            _ => Label(key).Replace(" ","")
        });
    }

    internal static string Label(FaceBinding key)
    {
        if (key.Kind == BindingKind.Mouse)
            return key.Key switch { "Left" => "左键", "Right" => "右键", "Middle" => "中键", _ => "侧键 " + key.Key };
        return key.Key switch
        {
            "DpadLeft" => "十字键 左", "DpadRight" => "十字键 右", "DpadUp" => "十字键 上", "DpadDown" => "十字键 下",
            "Space" => "空格", "Enter" => "回车", "Backspace" => "退格", "Application" => "菜单",
            "Left" => "左 ←", "Right" => "右 →", "Up" => "上 ↑", "Down" => "下 ↓",
            "LeftShift" => "左 Shift", "RightShift" => "右 Shift", "LeftCtrl" => "左 Ctrl", "RightCtrl" => "右 Ctrl",
            "LeftAlt" => "左 Alt", "RightAlt" => "右 Alt", "LeftWin" => "左 Win", "RightWin" => "右 Win",
            "Minus" => "−", "Equal" => "=", "LeftBracket" => "[", "RightBracket" => "]", "Backslash" => "反斜杠",
            "Semicolon" => "分号", "Quote" => "引号", "Backquote" => "反引号", "Comma" => "逗号",
            "Period" => "句点", "Slash" => "斜杠", "IntlBackslash" => "国际反斜杠",
            "NumpadMultiply" => "小键盘 ×", "NumpadAdd" => "小键盘 +", "NumpadSubtract" => "小键盘 −",
            "NumpadDecimal" => "小键盘 .", "NumpadDivide" => "小键盘 ÷", "NumpadEnter" => "小键盘回车",
            "VolumeMute" => "静音", "VolumeUp" => "音量加", "VolumeDown" => "音量减",
            _ when key.Key.StartsWith("Numpad", StringComparison.Ordinal) => "小键盘 " + key.Key[6..],
            _ => key.Key
        };
    }
}
