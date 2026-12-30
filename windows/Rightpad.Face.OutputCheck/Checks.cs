using Rightpad.Face.EyeActions;
using Rightpad.Receiver;
using System.Diagnostics;
using System.Net;
using PadButton = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static void Catalog()
    {
        var all = FaceBinding.All;
        Check(all.Count == 145 && all.Select(KeyMap.Get).Distinct().Count() == 145, "catalog bijection");
        Check(KeyMap.Get(new(BindingKind.Keyboard,"Enter")).ScanCode !=
            KeyMap.Get(new(BindingKind.Keyboard,"NumpadEnter")).ScanCode, "enter identities");
        foreach (var key in all)
        {
            using var r = new Run(One(new(key, Tap, 25)));
            r.Press();
            var k = KeyMap.Get(key);
            Check(k.Kind switch
            {
                ModeBindingKind.Keyboard => r.Desk.Key(k.Id),
                ModeBindingKind.Mouse => r.Desk.Mouse(k.Mouse),
                ModeBindingKind.Gamepad => r.Desk.PadState == k.Gamepad && k.Gamepad != default,
                _ => false
            }, "press " + key);
            r.Now += 24_999;
            r.End.Tick();
            Check(!r.Desk.Empty, "tap not early");
            r.Now++;
            r.End.Tick();
            Check(r.Desk.Empty, "receiver-only release");
            r.Press(n: 2);
            Check(r.Desk.Empty, "no repeated tap");
        }
        Passed("145 mappings through r20 actions and merged outputs, 25 ms deadlines");
    }

    private static void Sessions()
    {
        // Drive both actual phone session processors with synthetic packets.
        // Addresses are in-memory identifiers, never bound to a socket.
        using (var r = new Run(One(Key("A", BindingKind.Xbox, Toggle))))
        {
            long Ticks() => (long)((Int128)r.Now * Stopwatch.Frequency / 1_000_000);
            var ip = IPAddress.Loopback;
            var right = new GamepadSessionProcessor(state => r.Desk.Pad(GamepadSource.Right,state), timestamp:Ticks);
            var left = new LeftHandSession(() => RuntimeSettings.Default,
                state => r.Desk.Pad(GamepadSource.Left,state), () => default, cursor:r.Desk);
            byte[] down = [2,LeftHandSession.Type, 7,0,0,0,0,0,0,0, 1,0,0,0, 1,0,0,0, 1];
            right.UpdatePresence(new(42, Ticks(), true, ip.ToString()));
            Check(left.Receive(down, ip, Ticks()) &&
                right.Process(new(42,1,new(PadButton.B)), ip, Ticks(), fnActive:true), "both synthetic contacts");
            r.Press();
            Check(r.Desk.PadState.Buttons == (PadButton.X|PadButton.RightShoulder|PadButton.A), "FN remaps only phone");
            r.Rest(17);
            right.CheckLease(Ticks());
            Check(r.Desk.PadState.Buttons == (PadButton.X|PadButton.A), "face does not refresh right lease");
            left.CheckTimeout(Ticks());
            Check(r.Desk.PadState.Buttons == PadButton.A, "face does not refresh left lease");
            Check(!right.Process(new(42,1,new(PadButton.B)), ip, Ticks()), "old right packet stays retired");
            left.Receive(down, ip, Ticks());
            Check(r.Desk.PadState.Buttons == PadButton.A, "old left packet stays retired");
            right.Process(new(42,2,default), ip, Ticks());
            right.Process(new(42,3,new(PadButton.Y)), ip, Ticks());
            down[10] = down[14] = 2;
            left.Receive(down, ip, Ticks());
            r.Session.Interrupt(Cause.ReleasedAll);
            r.Flush();
            Check(r.Desk.PadState.Buttons == (PadButton.X|PadButton.Y), "manual release keeps both phones");
            left.Retire();
            right.Stop();
            Check(r.Desk.Empty, "both contacts retired");
        }
        using (var r = new Run(One(Key("W"))))
        {
            var mode = r.Desk.Mode;
            int gen = mode.KeyboardGeneration;
            Check(mode.SetMoveKeyboard(new(LeftThumbY: short.MaxValue), gen), "MOVE W");
            r.Press();
            r.Rest();
            Check(r.Desk.Key("W") && r.Desk.Edges.Length == 1, "phone hold survives face up");
            r.Rest(6);
            r.Press();
            Check(mode.SetMoveKeyboard(default, gen) && r.Desk.Key("W"), "face survives phone up");
            r.Rest();
            Check(r.Desk.Empty && r.Desk.Edges.Length == 2, "one down and final up");
        }
        foreach (var first in new[]{true, false})
        {
            using var r = new Run(One(Key("Left", BindingKind.Mouse)));
            var b = r.Desk.Buttons;
            if (first) b.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
            r.Press();
            if (!first) b.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
            if (first) r.Rest(); else b.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, false);
            r.Desk.Move(13, -7);
            Check(r.Desk.Mouse(ModeMouseButton.Left) && r.Desk.Edges.Length == 1 && r.Desk.Dx == 13, "drag preserved");
            if (first) b.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, false); else r.Rest();
            Check(r.Desk.Empty && r.Desk.Edges.Length == 2, "last mouse up");
        }
        using (var r = new Run(new(Rule(Key("A", BindingKind.Xbox, Toggle)), Rule(Key("RT", BindingKind.Xbox, Tap)), new())))
        {
            r.Desk.Pad(GamepadSource.Left, new(PadButton.X, LeftThumbX: 812, LeftThumbY: 1400));
            r.Desk.Pad(GamepadSource.Right, new(PadButton.B, RightTrigger: 109));
            r.Desk.Pad(GamepadSource.Driving, default, 0);
            r.Press();
            r.Rest();
            r.Press(false);
            Check(r.Desk.PadState == new XboxGamepadState(PadButton.A|PadButton.X|PadButton.B,
                RightTrigger:255, LeftThumbY:1400), "both eyes, two phones, driving held at center");
            r.Rest(8);
            Check(r.Desk.PadState.RightTrigger == 109 && r.Desk.PadState.Buttons.HasFlag(PadButton.A), "tap preserves toggle");
            r.Press();
            Check(r.Desk.PadState.Buttons == (PadButton.X|PadButton.B), "unlock only A");
            r.Desk.Pad(GamepadSource.Driving, default, null);
            Check(r.Desk.PadState.LeftThumbX == 812, "restore underlying stick");
        }
        using (var r = new Run(One(Key("B", BindingKind.Xbox))))
        {
            r.Press();
            r.Desk.Pad(GamepadSource.Right, new(PadButton.B));
            r.Rest();
            Check(r.Desk.PadState.Buttons == PadButton.B, "same pad key remains held by phone");
            r.Desk.Pad(GamepadSource.Right, default);
            r.Rest(6);
            r.Press();
            r.Desk.Pad(GamepadSource.Right, new(PadButton.B));
            r.Desk.Pad(GamepadSource.Right, default);
            Check(r.Desk.PadState.Buttons == PadButton.B, "phone up leaves face hold");
        }
        using (var r = new Run(One(Key("E"), 80)))
        {
            r.Press();
            Check(r.Desk.Empty, "delay pending");
            r.Rest();
            r.Rest(8);
            Check(r.Desk.Edges.Length == 0, "delay cancelled");
            r.Press(n:6);
            Check(r.Desk.Key("E"), "delay applied once");
            var old = r.Session.Read().Version;
            Check(r.Session.Apply(old, One(Key("F"))), "change binding");
            r.Flush();
            r.Session.Submit(new(old, new(1, 777, r.Now, 777, 0), 1, Sight.Visible, Tcn.Phase.Left));
            r.Flush();
            Check(r.Desk.Empty && r.End.Current?.Left?.Key.Key == "F", "no stale press after rebind");
        }
        Passed("independent keyboard, drag, both eyes, LT/RT, pad, sticks, toggles and rebind");
    }
}
