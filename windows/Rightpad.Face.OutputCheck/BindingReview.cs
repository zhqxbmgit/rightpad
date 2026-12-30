using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal sealed record Duplicate(string Key, string[] Positions, bool Conditional)
{
    internal string Text => $"{Key}　{(Conditional ? "按模式复用" : "按键重复")}\n{string.Join("　·　", Positions)}";
}

internal static class BindingReview
{
    [Flags]
    private enum Layers { Normal = 1, Fn = 2, Climb = 4, Any = Normal | Fn | Climb }
    private sealed record Use(ModeKey Key, string Source, Layers Layers);

    // Enumerate *reachable* bindings, including fixed controls not shown in a picker.
    // A remembered value behind a different purpose is not a second assignment.
    internal static Duplicate[] Find(RuntimeSettings settings, Routes? face)
    {
        var uses = new List<Use>();
        bool driving = false, climb = false;
        void Add(ModeKey? key, string path, Layers layers)
        {
            if (key == null) return;
            if (key.Kind == ModeBindingKind.Driving) { driving = true; return; }
            if (key.Kind == ModeBindingKind.Climb) { climb = true; return; }
            uses.Add(new(key, path, layers));
        }
        void Fixed(ModeBindingKind kind, string id, string path, Layers layers) =>
            Add(ModeKeys.LeftButtons.Single(k => k.Kind == kind && k.Id == id), path, layers);
        void Ring(ModeMenuSlots slots, string name)
        {
            for (int i = 0; i < 6; i++) Add(slots[i].Selected, name + " · " + ModeMenuSlots.Directions[i], Layers.Normal);
        }

        const ModeBindingKind xbox = ModeBindingKind.Gamepad;
        const Layers common = Layers.Normal | Layers.Fn;
        Fixed(ModeBindingKind.Mouse, "left", "右手触控板 · 点击和拖动", Layers.Any);
        Fixed(xbox, "B", "右手 B · 点按或按住", Layers.Normal);
        Fixed(xbox, "Y", "右手 B · 上滑", Layers.Normal);
        Fixed(xbox, "A", "右手 B · 下滑", Layers.Normal);

        if (settings.LeftDoubleTapAction == LeftDoubleTapAction.FnLayer)
        {
            Fixed(xbox, "RB", "FN · 右手 B", Layers.Fn);
            Fixed(xbox, "LB", "FN · 右手 M", Layers.Fn);
            Fixed(xbox, "DpadUp", "FN · 右手 B 上滑", Layers.Fn);
            Fixed(xbox, "DpadDown", "FN · 右手 B 下滑", Layers.Fn);
        }
        else Ring(settings.LeftRing.Slots, "左手环形菜单");

        switch (settings.LeftPurpose)
        {
            case LeftPurpose.MOVE:
                if (settings.LeftMoveOutput == LeftMoveOutputMode.KeyboardWasd)
                    foreach (char k in "WASD") Fixed(ModeBindingKind.Keyboard, k.ToString(), "左手 MOVE", common);
                break;
            case LeftPurpose.Custom: Add(settings.LeftCustomBinding.Selected, "左手整屏 · 自定义", common); break;
            default: Fixed(xbox, settings.LeftFaceButton.ToString(), "左手整屏", common); break;
        }
        var m = settings.ModeControl;
        switch (m.Purpose)
        {
            case ModePurpose.SingleBinding: Add(m.Selected, "右手 M · 单键", Layers.Normal); break;
            case ModePurpose.FireAndAim: Fixed(ModeBindingKind.Mouse, "left", "右手 M · 按住开火", Layers.Normal); break;
            case ModePurpose.ShortcutMenu: Ring(m.Slots, "右手 M 环形菜单"); break;
            case ModePurpose.GestureBinding:
                string[] zones = ["原地", "一档", "二档"];
                for (int i = 0; i < 3; i++) Add(m.Gesture[i].Selected, "右手 M · " + zones[i], Layers.Normal);
                if (m.Gesture.Second.Menu) Ring(m.Slots, "右手 M 二档环形菜单");
                break;
        }
        if (driving && settings.Driving.Output == DrivingOutput.KeyboardAD)
            foreach (char k in "AD") Fixed(ModeBindingKind.Keyboard, k.ToString(), "右手驾驶 · 转向", common);
        if (climb) Add(m.ClimbButton.Selected, "攀爬 · 左手跳跃", Layers.Climb);

        for (int i = 0; i < 2; i++)
        {
            if (face?[i] is not {} route) continue;
            string action = route.Mode switch { TriggerMode.Hold => "按住", TriggerMode.Toggle => "切换", _ => "单击" };
            Add(KeyMap.Get(route.Key), (i == 0 ? "左眼" : "右眼") + " · " + action, Layers.Any);
        }

        return uses.GroupBy(u => (u.Key.Kind, u.Key.Id)).Where(g => g.Count() > 1).Select(g =>
        {
            var key = g.First().Key;
            string name = key.Kind switch
            {
                xbox => "Xbox " + key.Name,
                ModeBindingKind.Keyboard => "键盘 " + key.Name,
                _ => key.Name
            };
            var rows = g.ToArray();
            bool simultaneous = rows.Any(a => rows.Any(b => a != b && (a.Layers & b.Layers) != 0));
            return new Duplicate(name, rows.Select(r => r.Source).ToArray(), !simultaneous);
        }).OrderBy(d => d.Conditional).ThenBy(d => d.Key, StringComparer.Ordinal).ToArray();
    }
}
