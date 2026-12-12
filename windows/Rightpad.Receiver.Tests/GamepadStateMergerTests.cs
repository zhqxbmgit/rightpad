using static Rightpad.Receiver.Tests.Program;
using static Rightpad.Receiver.GamepadSource;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Receiver.Tests;

internal static class GamepadStateMergerTests
{
    public static readonly (string Name, Action Run)[] Cases =
    [
        ("shared pad M temporarily overrides locked MOVE without skew", LockedMove),
        ("shared pad stick priority is independent of update order", Priority),
        ("shared pad overlapping buttons and triggers release per source", Overlap),
        ("shared pad steering zero, override and release expose the latest vector", Steering),
        ("shared pad cleanup and run isolation", Cleanup)
    ];

    private static void LockedMove()
    {
        var pad = new GamepadStateMerger();
        var locked = new XboxGamepadState(LeftThumbX: short.MinValue);
        var up = new XboxGamepadState(LeftThumbY: short.MaxValue);
        Equal(locked, pad.Update(Left, locked), "Samsung locked left");
        Equal(up, pad.Update(Mode, up), "Xiaomi M takes both coordinates");
        Equal(locked, pad.Update(Mode, default), "M release restores locked left");
        Equal(default, pad.Update(Left, default), "Samsung tap stops MOVE");
    }

    private static void Priority()
    {
        var states = new Dictionary<GamepadSource, XboxGamepadState>
        {
            [Right] = new(LeftThumbX: 10, RightThumbY: 11),
            [Left] = new(LeftThumbY: 20),
            [LeftBinding] = new(LeftThumbX: 30, RightThumbX: 31),
            [Mode] = new(LeftThumbY: 40)
        };
        foreach (var first in states.Keys)
        foreach (var second in states.Keys.Where(s => s != first))
        foreach (var third in states.Keys.Where(s => s != first && s != second))
        {
            var last = states.Keys.Single(s => s != first && s != second && s != third);
            var pad = new GamepadStateMerger();
            foreach (var source in new[] { first, second, third }) pad.Update(source, states[source]);
            Equal(new XboxGamepadState(LeftThumbY: 40, RightThumbX: 31), pad.Update(last, states[last]),
                $"independent sticks for {first}, {second}, {third}, {last}");
            Equal(states[LeftBinding], pad.Update(Mode, default), "left binding precedes MOVE");
            Equal(new XboxGamepadState(LeftThumbY: 20, RightThumbY: 11),
                pad.Update(LeftBinding, default), "each stick falls back independently");
            Equal(states[Right], pad.Update(Left, default), "screen still holds its vector");
        }
    }

    private static void Overlap()
    {
        var pad = new GamepadStateMerger();
        pad.Update(Right, new(Buttons.B, 230, 12));
        pad.Update(LeftBinding, new(Buttons.B | Buttons.X, 10, 240));
        Equal(new XboxGamepadState(Buttons.B | Buttons.X | Buttons.A, 230, 240),
            pad.Update(Mode, new(Buttons.A, 22, 80)), "button union and per-trigger maxima");
        Equal(new XboxGamepadState(Buttons.B | Buttons.A, 230, 80),
            pad.Update(LeftBinding, default), "other B owner and lower RT survive");
        Equal(new XboxGamepadState(Buttons.A, 22, 80), pad.Update(Right, default), "right disconnect");
        Equal(default, pad.Update(Mode, default), "last owner released");
    }

    private static void Steering()
    {
        var pad = new GamepadStateMerger();
        var held = new XboxGamepadState(Buttons.B, 20, 255, 800, 600, -100, 150);
        pad.Update(Left, held);
        Equal(held with { LeftThumbX = 0 }, pad.Update(Driving, default, 0), "center still owns X");
        Equal(held with { LeftThumbX = -123 }, pad.Update(Driving, default, -123), "only X overridden");
        var changed = held with { LeftThumbX = -700, LeftThumbY = 500 };
        Equal(changed with { LeftThumbX = -123 }, pad.Update(Left, changed), "MOVE updates under steering");
        Equal(changed, pad.Update(Driving, default, null), "exit reveals latest MOVE instead of old X");
    }

    private static void Cleanup()
    {
        var pad = new GamepadStateMerger();
        pad.Update(Right, new(Buttons.B));
        pad.Update(Left, new(LeftThumbY: 123));
        pad.Update(LeftBinding, new(Buttons.A));
        pad.Update(Mode, new(RightTrigger: 255));
        pad.Update(Driving, default, 456);
        Equal(default, new GamepadStateMerger().Update(Right, default), "new run has no old state");
        pad.Clear();
        pad.Clear();
        Equal(default, pad.Update(Mode, default), "shutdown clears all sources and steering");
        var fresh = new XboxGamepadState(LeftThumbX: 77);
        Equal(fresh, pad.Update(Left, fresh), "no stale steering owner");
    }
}
