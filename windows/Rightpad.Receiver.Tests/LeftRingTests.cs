using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class LeftRingTests
{
    public static readonly (string Name, Func<Task> Run)[] Cases =
    [
        ("left Ring six slots and final displacement on confirmation", () => { Selection(); return Task.CompletedTask; }),
        ("left Ring selects from fresh relative motion while the system cursor is pinned", () => { RelativeNavigation(); return Task.CompletedTask; }),
        ("left Ring navigation Save switches sources on the next opening", NavigationSwitch),
        ("left Ring contention, cursor faults and presentation identity", () => { Ownership(); return Task.CompletedTask; }),
        ("left Ring contact loss, leases and purpose changes", () => { Lifecycle(); return Task.CompletedTask; }),
        ("left Ring independent overlapping keyboard owners", () => { SharedKeyboard(); return Task.CompletedTask; }),
        ("left Ring output failures release without replay", () => { OutputFailures(); return Task.CompletedTask; }),
        ("right tap closes the face or MOVE Ring and submits only one mouse click", () => { RightTapDismisses(); return Task.CompletedTask; }),
        ("left Ring mouse dismissal fences old contacts, swipes, long presses and cancellation", () => { RightTapFences(); return Task.CompletedTask; }),
        ("face buttons pass the first tap and reserve the second contact for the Ring", () => { FaceDoubleTap(); return Task.CompletedTask; }),
        ("face double taps require a short first hold, a fresh gap and matching release", () => { FaceTapTiming(); return Task.CompletedTask; }),
        ("MOVE stops on first UP, opens on second UP, and confirms through the left Ring", () => { MoveMenuSequence(); return Task.CompletedTask; }),
        ("MOVE double-tap gap and short-hold boundaries", () => { MoveTapTiming(); return Task.CompletedTask; }),
        ("MOVE direction during either tap suppresses the Ring", () => { MoveDirectionCancelsTap(); return Task.CompletedTask; }),
        ("MOVE double taps cannot bridge contact, connection, or purpose loss", () => { MoveTapFences(); return Task.CompletedTask; }),
        ("MOVE Ring shares menu ownership and releases on purpose change", () => { MoveRingOwnership(); return Task.CompletedTask; }),
        ("MOVE double-tap interval saves live for fresh pairs only", MoveIntervalSave),
        ("left Ring independent disk-first bindings and legacy settings", Settings)
    ];

    internal sealed class Keyboard : IModeKeyboard
    {
        internal readonly List<(string Key, bool Down)> Edges = [];
        public bool FailNext;
        public void Set(ModeKey key, bool down)
        {
            Edges.Add((key.Id, down));
            if (FailNext) { FailNext = false; throw new IOException("simulated keyboard loss"); }
        }
        public void Dispose() { }
    }

    private static readonly ModeMenuSlots slots = new() {
        Top = new(ModeBindingKind.Keyboard, "F13"), UpperRight = new(ModeBindingKind.Gamepad, "A"),
        LowerRight = new(ModeBindingKind.Gamepad, "LT"), Bottom = new(ModeBindingKind.Keyboard, "W"),
        LowerLeft = new(ModeBindingKind.Gamepad, "LB")
    };
    private sealed class Harness : IDisposable
    {
        public readonly GamepadSessionTests.MoveCursor Cursor = new() { X = 480, Y = 360 };
        public readonly Keyboard Keys = new();
        public readonly List<XboxGamepadState> LeftPad = [];
        public readonly List<XboxGamepadState> PrimaryPad = [];
        public readonly List<TouchPacket> MouseClicks = [];
        public bool FailNextPad;
        public readonly RuntimeSettingsStore Store;
        public readonly ModeSession Mode;
        public readonly LeftHandSession Left;
        public (long X, long Y) SubmittedDisplacement;
        private (long X, long Y) ringOrigin;
        public ulong LeftRun = 1;
        public long Now;
        public uint Serial, Finger;
        private uint rightSerial, rightFinger;
        private uint touchSequence;
        public int MovementCalls, OrdinaryGestureCalls;

        public Harness(ModeBinding? right = null, bool move = false, XboxGamepadButtons face = XboxGamepadButtons.X,
            LeftRingNavigationMode navigation = LeftRingNavigationMode.RelativeMotion)
        {
            Store = new(RuntimeSettings.Default with { LeftMoveEnabled = move, LeftFaceButton = face,
                LeftRing = new() { Slots = slots, NavigationMode = navigation },
                ModeControl = right ?? new() { Purpose = ModePurpose.ShortcutMenu } });
            Mode = new(Store, _ => true, (_, _) => { }, () => Keys, clock: () => Now,
                menuCursor: Cursor, leftGamepad: s => {
                    LeftPad.Add(s);
                    if (!FailNextPad) return true;
                    FailNextPad = false; return false;
                }, submitMouseClick: MouseClicks.Add, submittedDisplacement: () => SubmittedDisplacement);
            Mode.LeftMenuBoundary = open =>
            {
                if (open) ringOrigin = SubmittedDisplacement;
            };
            Left = new(() => Store.Current.LeftPurpose, s => { PrimaryPad.Add(s); return true; },
                () => SubmittedDisplacement, Cursor, menus: Mode);
            Mode.UpdatePresence(new(7, Now, true, "127.0.0.1"));
            Right(ModeContactPhase.Idle);
        }
        public void Frame(byte phase, uint? finger = null, uint? serial = null, ulong? run = null) =>
            Left.Receive(GamepadSessionTests.Left(run ?? LeftRun, serial ?? ++Serial, finger ?? Finger, phase), IPAddress.Loopback, Now);
        public void Down() => Frame(1, ++Finger);
        public void Up() => Frame(4);
        public void Open()
        {
            Tap(this); Advance(30); Tap(this);
            Check(Mode.MenuOpen, "a fresh double tap opens the Ring and matching idle leaves it open");
        }
        public void Aim(int slot)
        {
            var placement = Mode.MenuSnapshot!.Placement;
            var point = placement.SlotCenter(slot);
            Offset((long)Math.Round((point.X - placement.CenterX) / placement.Area.Scale),
                (long)Math.Round((point.Y - placement.CenterY) / placement.Area.Scale));
        }
        public void Offset(long x, long y) => SubmittedDisplacement = (ringOrigin.X + x, ringOrigin.Y + y);
        public void Right(ModeContactPhase phase)
        {
            if (phase == ModeContactPhase.Down) rightFinger++;
            Mode.Process(new(7, Mode.Generation, phase == ModeContactPhase.Idle ? 0 : ++rightSerial, rightFinger, phase),
                IPAddress.Loopback, Now);
        }
        public TouchPacket RightTouch(TouchEventType type, uint touchId, float x = 0)
        {
            var packet = new TouchPacket(new(2, type, 1, touchId, ++touchSequence, 7),
                [new((ulong)Now * 1_000_000_000 / (ulong)Stopwatch.Frequency, x, 0)]);
            Mode.RouteTouch(packet, Store.Current, () => MovementCalls++, () => OrdinaryGestureCalls++);
            return packet;
        }
        public void Advance(int ms)
        {
            Now += Stopwatch.Frequency * ms / 1000;
            Left.CheckTimeout(Now); Mode.Tick(Now);
        }
        public void Dispose() { Left.Retire(); Mode.Dispose(); }
    }

    private static void Selection()
    {
        using var h = new Harness();
        for (int slot = 0; slot < 6; slot++)
        {
            h.Open();
            h.Aim((slot + 1) % 6); h.Mode.Tick(h.Now);
            Equal((slot + 1) % 6, h.Mode.MenuSnapshot!.Hovered, "highlight");
            h.Aim(slot); h.Down();
            Check(!h.Mode.MenuOpen, "confirmation closes immediately");
            h.Frame(1, serial: h.Serial); h.Frame(1); h.Frame(2);
            var key = slots[slot].Selected;
            if (key?.Kind == ModeBindingKind.Keyboard) Equal((key.Id, true), h.Keys.Edges.Single(), "keyboard press");
            else if (key != null) Equal(key.Gamepad, h.LeftPad.Single(), "gamepad press");
            h.Cursor.X += 60;
            for (int i = 0; i < 5; i++) { h.Advance(100); h.Frame(2); }
            h.Up(); h.Frame(4, serial: h.Serial); h.Frame(0);
            if (key?.Kind == ModeBindingKind.Keyboard)
                Check(h.Keys.Edges.SequenceEqual(new[] {(key.Id,true),(key.Id,false)}) && h.LeftPad.Count == 0, "one held keyboard target");
            else if (key != null)
                Check(h.LeftPad.SequenceEqual(new[] {key.Gamepad,default}) && h.Keys.Edges.Count == 0, "one held gamepad target");
            else Check(h.Keys.Edges.Count == 0 && h.LeftPad.Count == 0, "unbound closes quietly");
            h.Keys.Edges.Clear(); h.LeftPad.Clear();
        }
        h.Open(); h.Offset(12, 0); h.Down(); h.Up();
        Check(!h.Mode.MenuOpen && h.Keys.Edges.Count == 0 && h.LeftPad.Count == 0, "neutral boundary closes quietly");
        h.Open(); h.Aim(0);
        h.Store.Publish(h.Store.Current with { LeftRing = h.Store.Current.LeftRing with {
            Slots = slots.With(0, new(ModeBindingKind.Keyboard,"F14")), MenuSizePercent = 55 } });
        h.Down(); h.Up();
        Equal(("F13",false), h.Keys.Edges.Last(), "open ring keeps saved snapshot");
        h.Open(); Equal(264d, h.Mode.MenuSnapshot!.Placement.Diameter, "new opening uses saved size");
        h.Aim(0); h.Down(); h.Up(); Equal(("F14",false), h.Keys.Edges.Last(), "new opening uses saved slot");
    }

    private static void RelativeNavigation()
    {
        using var h = new Harness();
        h.Cursor.Scale = 2;
        h.SubmittedDisplacement = (300, -600);
        // Simulate an old mouse report completing during the input fence.
        h.Mode.LeftMenuBoundary = open =>
        {
            if (open) h.SubmittedDisplacement.X += 30;
        };
        h.Open();
        var placement = h.Mode.MenuSnapshot!.Placement;
        h.Advance(16);
        Equal(-1, h.Mode.MenuSnapshot!.Hovered, "opening ignores output before and during the fence");
        h.SubmittedDisplacement.Y -= 12;
        h.Advance(16);
        Equal(-1, h.Mode.MenuSnapshot!.Hovered, "twelve counts remain neutral at 200 percent scale");
        h.SubmittedDisplacement.Y--;
        h.Advance(16);
        var selected = h.Mode.MenuSnapshot!;
        Equal(0, selected.Hovered, "relative counts select the top slot at a pinned cursor");
        Equal(placement.CenterY - 26, selected.CursorY, "pointer follows the relative position in physical pixels");
        Equal((placement.CenterX, placement.CenterY), ((double)h.Cursor.X, (double)h.Cursor.Y),
            "the system cursor stayed at the opening anchor");
        h.Cursor.X += 600;
        h.Advance(16);
        Equal(0, h.Mode.MenuSnapshot!.Hovered, "a system cursor warp does not steer the left Ring");
        h.SubmittedDisplacement.Y += 13;
        h.Advance(16);
        Equal(-1, h.Mode.MenuSnapshot!.Hovered, "opposite motion returns to neutral");
        h.Down(); h.Up();
        Check(!h.Mode.MenuOpen && h.Keys.Edges.Count == 0, "neutral confirmation only closes");
        h.Open();
        h.Advance(16);
        Equal(-1, h.Mode.MenuSnapshot!.Hovered, "the next opening takes a fresh baseline");
    }

    private static async Task NavigationSwitch()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            using var h = new Harness(navigation: LeftRingNavigationMode.SystemCursor);
            var vm = new SettingsViewModel(h.Store, new SettingsFileStore(path));
            h.Open();
            h.Cursor.Y -= 40;
            h.Offset(0, 50);
            h.Advance(16);
            var system = h.Mode.MenuSnapshot!;
            Equal(0, system.Hovered, "system mode follows the actual cursor when relative counts point elsewhere");
            Equal(((double)h.Cursor.X, (double)h.Cursor.Y), (system.CursorX, system.CursorY), "arrow uses the actual coordinates");

            vm.LeftRingNavigation = LeftRingNavigationMode.RelativeMotion;
            Check(await vm.SaveAsync() && ReferenceEquals(system, h.Mode.MenuSnapshot), "Save leaves the active system Ring open");
            h.Down(); h.Up();
            Equal(("F13", false), h.Keys.Edges.Last(), "confirmation still uses system selection after Save");

            h.Open();
            h.Offset(0, 50);
            h.Advance(16);
            var relative = h.Mode.MenuSnapshot!;
            Equal(3, relative.Hovered, "the next Ring uses relative selection at a pinned system cursor");
            Equal(relative.Placement.CenterY + 50, relative.CursorY, "arrow uses the relative coordinates");

            vm.LeftRingNavigation = LeftRingNavigationMode.SystemCursor;
            Check(await vm.SaveAsync() && ReferenceEquals(relative, h.Mode.MenuSnapshot), "Save leaves the active relative Ring open");
            h.Cursor.Y -= 40;
            h.Down(); h.Up();
            Equal(("W", false), h.Keys.Edges.Last(), "confirmation still uses relative selection after Save");

            h.Open();
            h.Cursor.Y -= 40;
            h.Offset(0, 50);
            h.Advance(16);
            Equal(0, h.Mode.MenuSnapshot!.Hovered, "switching back takes effect on the next opening");
        }
        finally { File.Delete(path); }
    }

    private static void Ownership()
    {
        using var h = new Harness();
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        var right = h.Mode.MenuSnapshot!.Placement;
        h.Down(); h.Up();
        Check(ReferenceEquals(right, h.Mode.MenuSnapshot?.Placement), "left cannot confirm right menu");
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        h.Open();
        var left = h.Mode.MenuSnapshot!.Placement;
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        h.Mode.MenuFault("old right frame", right);
        Check(ReferenceEquals(left, h.Mode.MenuSnapshot?.Placement), "right cannot close or replace left ring");
        h.Cursor.Failed = true; h.Advance(10);
        Check(!h.Mode.MenuOpen, "cursor fault closes");
        Tap(h); h.Advance(30); Tap(h);
        Check(!h.Mode.MenuOpen && h.PrimaryPad.TakeLast(2).SequenceEqual(new[] {new XboxGamepadState(XboxGamepadButtons.X), default}),
            "a face press falls through when the menu cannot capture the cursor");
        h.Cursor.Failed = false; h.Open(); h.Mode.MenuFault("display unavailable", h.Mode.MenuSnapshot!.Placement);
        Check(!h.Mode.MenuOpen, "renderer fault closes current ring");
        h.Open();
        h.Advance(1500); h.Frame(0); h.Mode.MenuPresented(right); h.Advance(500);
        Check(!h.Mode.MenuOpen && h.Keys.Edges.Count == 0 && h.LeftPad.Count == 0, "stale presentation cannot extend a new opening");
    }

    private static void Lifecycle()
    {
        foreach (string cause in new[] {"retire","replace","idle","hold lease","purpose","stop"})
        {
            using var h = new Harness(); h.Open(); h.Aim(1); h.Down();
            h.Frame(4, h.Finger - 1);
            Equal(1, h.LeftPad.Count, "old contact cannot release current hold");
            switch (cause)
            {
                case "retire": h.Frame(3); break;
                case "replace": h.Frame(0, 0, 0, 2); break;
                case "idle": h.Frame(0); break;
                case "hold lease": h.Advance(300); break;
                case "purpose": h.Store.Publish(h.Store.Current with { LeftMoveEnabled = true }); break;
                case "stop": h.Mode.Dispose(); break;
            }
            h.Frame(2); h.Up();
            Check(h.LeftPad.SequenceEqual(new[] { slots.UpperRight.Selected!.Gamepad, default }), "release once at " + cause);
        }
        using var lost = new Harness(); lost.Open(); lost.Advance(2001);
        Check(!lost.Mode.MenuOpen && !lost.Left.Connected, "left presence expiry closes an idle ring");
        Tap(lost); lost.Advance(30); lost.Down();
        Check(lost.Mode.MenuOpen, "face second DOWN opens before UP");
        lost.Frame(0);
        Check(!lost.Mode.MenuOpen, "lost opener UP cancels");
        lost.Open(); lost.Aim(0); lost.Frame(1, lost.Finger + 2);
        Check(!lost.Mode.MenuOpen && lost.Keys.Edges.Count == 0, "missing left contact cannot confirm an old slot");
    }

    private static void SharedKeyboard()
    {
        foreach (string rightKey in new[] {"F13","W"})
        foreach (bool leftFirstUp in new[] {true,false})
        {
            using var h = new Harness(new(ModeBindingKind.Keyboard,rightKey));
            h.Right(ModeContactPhase.Down); h.Open(); h.Aim(0); h.Down(); h.Advance(40);
            if (leftFirstUp) { h.Up(); h.Right(ModeContactPhase.Up); }
            else { h.Right(ModeContactPhase.Up); h.Up(); }
            (string, bool)[] expected = rightKey == "F13" ? [("F13",true),("F13",false)] :
                [(rightKey,true),("F13",true),(leftFirstUp?"F13":rightKey,false),(leftFirstUp?rightKey:"F13",false)];
            Check(h.Keys.Edges.SequenceEqual(expected), "keyboard co-ownership and release order");
        }
        using var independent = new Harness(new(ModeBindingKind.Keyboard, "F13"));
        independent.Open(); independent.Aim(0); independent.Down();
        independent.Right(ModeContactPhase.Down);
        independent.Mode.UpdatePresence(new(7, independent.Now, false, "127.0.0.1"));
        Equal(1, independent.Keys.Edges.Count, "right disconnect preserves held left key");
        independent.Up(); Equal(("F13",false), independent.Keys.Edges.Last(), "last owner releases");
    }

    private static void OutputFailures()
    {
        using var h = new Harness();
        h.Open(); h.Aim(0); h.Keys.FailNext = true; h.Down(); h.Frame(2); h.Up();
        Check(!h.Mode.MenuOpen && h.Keys.Edges.SequenceEqual(new[] {("F13",true),("F13",false)}),
            "ambiguous keyboard press is released, held refresh and UP cannot replay it");
        h.Open(); h.Aim(1); h.FailNextPad = true; h.Down(); h.Frame(2); h.Up();
        Check(!h.Mode.MenuOpen && h.LeftPad.SequenceEqual(new[] {slots.UpperRight.Selected!.Gamepad,default}),
            "ambiguous Xbox press withdraws the left contribution");
        h.Open(); h.Aim(0); h.Down(); h.Keys.FailNext = true; h.Up(); h.Frame(2); h.Up();
        Check(h.Keys.Edges.Count(e => e.Down) == 2 && h.Keys.Edges.Last() == ("F13",false), "failed release never re-presses");
        h.Open(); h.Aim(0); h.Now += Stopwatch.Frequency * 2; h.Down(); h.Up();
        Check(!h.Mode.MenuOpen && h.Keys.Edges.Count(e => e.Down) == 2,
            "confirmation past the presentation deadline is fenced before the next maintenance tick");
    }

    private static void Tap(Harness h, int duration = 40)
    {
        h.Down();
        if (duration >= 200)
        {
            h.Advance(180);
            h.Frame(2);
            duration -= 180;
        }
        h.Advance(duration);
        h.Up();
        h.Frame(0);
    }

    private static void RightTapDismisses()
    {
        foreach (bool move in new[] { false, true })
        foreach (int slot in new[] { 0, 1 })
        {
            using var h = new Harness(move: move);
            h.Mode.LeftMenuBoundary += open =>
            {
                if (!open) Check(h.MouseClicks.Count == 0, "close the Ring before submitting the ordinary click");
            };
            h.Open();
            h.Aim(slot); h.Mode.Tick(h.Now);
            Equal(slot, h.Mode.MenuSnapshot!.Hovered, "bound slot highlighted");
            h.RightTouch(TouchEventType.Down, 1);
            Check(h.Mode.MenuOpen && h.MouseClicks.Count == 0, "right DOWN alone only starts tap recognition");
            h.Advance(50);
            var up = h.RightTouch(TouchEventType.Up, 1);
            Check(!h.Mode.MenuOpen && h.LeftPad.Count == 0 && h.Keys.Edges.Count == 0, "dismissal never confirms the highlighted slot");
            Check(h.MouseClicks.SequenceEqual(new[] { up }) && h.MovementCalls == 2 && h.OrdinaryGestureCalls == 0,
                "one normal click with the qualifying UP identity and exactly one motion route per packet");
            h.RightTouch(TouchEventType.Up, 1);
            Check(h.MouseClicks.Count == 1 && h.MovementCalls == 2 && h.OrdinaryGestureCalls == 0,
                "trailing UP stays fenced");
            h.RightTouch(TouchEventType.Down, 2); h.RightTouch(TouchEventType.Up, 2);
            Check(h.MouseClicks.Count == 1 && h.OrdinaryGestureCalls == 2, "fresh touch returns to the ordinary gesture route");
        }
    }

    private static void RightTapFences()
    {
        using var h = new Harness();
        h.RightTouch(TouchEventType.Down, 1);
        h.Open();
        h.RightTouch(TouchEventType.Up, 1);
        Check(h.Mode.MenuOpen && h.MouseClicks.Count == 0, "a touch that began before open cannot dismiss the Ring");
        h.RightTouch(TouchEventType.Down, 2);
        h.RightTouch(TouchEventType.Move, 2, x:20);
        h.RightTouch(TouchEventType.Up, 2);
        Check(h.Mode.MenuOpen && h.MouseClicks.Count == 0, "moving away and back is still a swipe");
        h.RightTouch(TouchEventType.Down, 3);
        h.Advance(301);
        h.RightTouch(TouchEventType.Up, 3);
        Check(h.Mode.MenuOpen && h.MouseClicks.Count == 0, "a long stationary press is not a tap");
        h.RightTouch(TouchEventType.Down, 4);
        h.Mode.CancelTouch();
        h.RightTouch(TouchEventType.Up, 4);
        Check(h.Mode.MenuOpen && h.MouseClicks.Count == 0, "canceled contact cannot later dismiss");

        h.RightTouch(TouchEventType.Down, 5);
        h.Aim(1); h.Down();
        h.RightTouch(TouchEventType.Up, 5);
        Check(!h.Mode.MenuOpen && h.LeftPad.SequenceEqual(new[] {slots.UpperRight.Selected!.Gamepad}) && h.MouseClicks.Count == 0,
            "an earlier left confirmation owns that action, and the unfinished right tap is fenced");
        h.Up();
        h.Open();
        h.RightTouch(TouchEventType.Up, 5);
        Check(h.Mode.MenuOpen && h.MouseClicks.Count == 0, "a reopened Ring needs a fresh right DOWN");
        h.RightTouch(TouchEventType.Down, 6); h.RightTouch(TouchEventType.Up, 6);
        Check(!h.Mode.MenuOpen && h.MouseClicks.Count == 1, "the next fresh tap still dismisses");
    }

    private static void FaceDoubleTap()
    {
        foreach (var face in new[] { XboxGamepadButtons.A, XboxGamepadButtons.B, XboxGamepadButtons.X, XboxGamepadButtons.Y })
        {
            using var h = new Harness(face: face);
            var pressed = new XboxGamepadState(face);
            h.Down();
            Check(!h.Mode.MenuOpen && h.PrimaryPad.SequenceEqual(new[] { pressed }), "the first DOWN is immediate");
            h.Advance(40); h.Up(); h.Frame(0);
            Check(!h.Mode.MenuOpen && h.PrimaryPad.SequenceEqual(new[] { pressed, default }), "a single tap releases normally");

            h.Advance(150); h.Down();
            Check(h.Mode.MenuOpen && h.PrimaryPad.Count == 2, "the second DOWN at the interval boundary opens without a face press");
            h.Frame(4, h.Finger - 1);
            h.Advance(80); h.Frame(2); h.Up(); h.Frame(0);
            Check(h.Mode.MenuOpen && h.PrimaryPad.Count == 2 && h.LeftPad.Count == 0,
                "held refresh, duplicate old UP and opener release cannot execute a slot or a face event");

            h.Aim(1); h.Down();
            var slot = slots.UpperRight.Selected!.Gamepad;
            Check(!h.Mode.MenuOpen && h.LeftPad.SequenceEqual(new[] { slot }) && h.PrimaryPad.Count == 2,
                "a fresh left DOWN confirms and holds only the slot");
            h.Advance(40); h.Up();
            Check(h.LeftPad.SequenceEqual(new[] { slot, default }) && h.PrimaryPad.Count == 2, "only the slot releases");
            h.Advance(30); h.Down(); h.Up();
            Check(!h.Mode.MenuOpen && h.PrimaryPad.SequenceEqual(new[] { pressed, default, pressed, default }),
                "confirmation does not seed a pair and the face key works again");
        }
    }

    private static void FaceTapTiming()
    {
        var pressed = new XboxGamepadState(XboxGamepadButtons.X);
        foreach (var (duration, gap, opens) in new[] { (300, 150, true), (301, 50, false), (40, 151, false) })
        {
            using var h = new Harness();
            Tap(h, duration);
            h.Advance(gap); h.Down(); h.Up();
            Equal(opens, h.Mode.MenuOpen, $"face first hold {duration} ms, gap {gap} ms");
            Check(h.PrimaryPad.SequenceEqual(opens ? new[] { pressed, default } : new[] { pressed, default, pressed, default }),
                "a long hold or an expired interval keeps normal face output");
        }

        using var lost = new Harness();
        lost.Down(); lost.Advance(40); lost.Frame(0); lost.Up();
        lost.Advance(40); Tap(lost);
        Check(!lost.Mode.MenuOpen && lost.PrimaryPad.Count == 4, "fallback idle releases the face but cannot seed a double tap");
        lost.Advance(40); lost.Down();
        Check(lost.Mode.MenuOpen, "a fresh pair works after the missed UP");
        lost.Aim(1);
        lost.RightTouch(TouchEventType.Down, 1); lost.Advance(40); lost.RightTouch(TouchEventType.Up, 1);
        lost.Up();
        Check(!lost.Mode.MenuOpen && lost.MouseClicks.Count == 1 && lost.PrimaryPad.Count == 4 && lost.LeftPad.Count == 0,
            "right dismissal while the opener is held consumes its UP and leaves the slot idle");
    }

    private static void MoveMenuSequence()
    {
        using var h = new Harness(move: true);
        h.Down(); h.SubmittedDisplacement.Y -= 20; h.Advance(33); h.Up();
        var forward = new XboxGamepadState(LeftThumbY: short.MaxValue);
        Equal(forward, h.PrimaryPad.Last(), "MOVE direction locks");
        h.Advance(50); h.Down(); h.Advance(40);
        Equal(forward, h.PrimaryPad.Last(), "stationary DOWN retains lock");
        h.Up();
        Check(!h.Mode.MenuOpen && h.Left.MoveView is null && h.PrimaryPad.Last() == default,
            "first neutral UP stops synchronously without opening");
        h.Frame(4, serial: h.Serial);
        h.Frame(0);
        h.Frame(1);
        Check(h.Left.MoveView is null && !h.Mode.MenuOpen, "retransmitted UP and same-contact DOWN cannot open");

        h.Advance(150); h.Down(); h.Advance(35);
        Check(h.Left.MoveView is not null && !h.Mode.MenuOpen, "second DOWN remains a MOVE hold");
        h.Cursor.X = 520;
        h.Up();
        Check(h.Left.MoveView is null && h.PrimaryPad.Last() == default, "second UP ends MOVE before displaying Ring");
        var menu = h.Mode.MenuSnapshot!;
        Check(menu.Placement.CenterX == 520 && menu.Hovered == -1 && menu.Configuration.Slots == slots,
            "MOVE entry captures current cursor and uses the shared left slots");
        h.Frame(4, serial: h.Serial); h.Frame(0);
        Check(ReferenceEquals(menu, h.Mode.MenuSnapshot), "second UP and idle preserve the one opening");
        h.Aim(1); h.Down();
        var pressed = slots.UpperRight.Selected!.Gamepad;
        Check(!h.Mode.MenuOpen && h.Left.MoveView is null && h.LeftPad.Last() == pressed,
            "confirmation presses the slot without starting MOVE");
        h.Cursor.X += 60; h.SubmittedDisplacement.X += 200; h.Advance(100);
        Equal(pressed, h.LeftPad.Last(), "mouse movement cannot change the captured action");
        h.Up(); h.Frame(0);
        Equal(default(XboxGamepadState), h.LeftPad.Last(), "confirmation UP releases captured action");
        h.Advance(30); Tap(h);
        Check(!h.Mode.MenuOpen, "the confirmation did not count as a MOVE tap");
    }

    private static void MoveTapTiming()
    {
        foreach (var (first, gap, second, opens) in new[] {
            (300, 150, 300, true), (301, 80, 40, false), (40, 80, 301, false), (40, 151, 40, false)
        })
        {
            using var h = new Harness(move: true);
            Tap(h, first);
            h.Advance(gap);
            Tap(h, second);
            Equal(opens, h.Mode.MenuOpen, $"MOVE durations {first}/{second} and gap {gap}");
            Check(h.PrimaryPad.Count == 0, "neutral releases produce no axis report when already neutral");
            if (gap == 151)
            {
                h.Advance(60); Tap(h);
                Check(h.Mode.MenuOpen, "the later tap starts a fresh pair after the gap expires");
            }
        }
    }

    private static void MoveDirectionCancelsTap()
    {
        foreach (bool sampleBeforeRelease in new[] { false, true })
        {
            using var h = new Harness(move: true);
            Tap(h); h.Advance(50); h.Down();
            h.SubmittedDisplacement.X += 20;
            if (sampleBeforeRelease)
            {
                h.Advance(19);
                h.SubmittedDisplacement.X -= 20;
                h.Advance(19);
                Equal(default(XboxGamepadState), h.PrimaryPad.Last(), "return to center while selecting");
            }
            h.Up(); h.Frame(0);
            Check(!h.Mode.MenuOpen && h.PrimaryPad.Last().LeftThumbX == short.MaxValue,
                "a direction sampled during the hold or on UP still locks without opening");
            h.Advance(30); Tap(h);
            Check(!h.Mode.MenuOpen && h.PrimaryPad.Last() == default, "one later clean tap stops without pairing");
        }
    }

    private static void MoveTapFences()
    {
        foreach (string cause in new[] { "new run", "retire", "purpose", "right connection", "contact gap",
            "missing UP", "expired hold", "capture failure", "read failure" })
        {
            using var h = new Harness(move: true);
            Tap(h);
            h.Advance(20);
            switch (cause)
            {
                case "new run":
                case "retire":
                    if (cause == "retire") h.Frame(3);
                    h.LeftRun++; h.Finger = h.Serial = 0; h.Frame(0);
                    break;
                case "purpose":
                    var settings = h.Store.Current;
                    h.Store.Publish(settings with { LeftMoveEnabled = false });
                    h.Store.Publish(settings);
                    break;
                case "right connection":
                    h.Mode.UpdatePresence(new(7, h.Now, false, "127.0.0.1"));
                    break;
                case "contact gap":
                    h.Finger++;
                    break;
                case "missing UP":
                    h.Down(); h.Advance(20); h.Frame(0);
                    break;
                case "expired hold":
                    h.Down(); h.Advance(300); h.Up();
                    break;
                case "capture failure":
                    h.Cursor.Failed = true; h.Down(); h.Cursor.Failed = false; h.Up();
                    break;
                case "read failure":
                    h.Down(); h.Cursor.Failed = true; h.Up(); h.Cursor.Failed = false;
                    break;
            }
            Check(!h.Mode.MenuOpen && h.Left.MoveView is null, "interrupted tap stayed closed after " + cause);
            h.Advance(20); Tap(h);
            Check(!h.Mode.MenuOpen && h.PrimaryPad.Count == 0, "cannot pair across " + cause);
            h.Advance(20); Tap(h);
            Check(h.Mode.MenuOpen, "fresh pair after " + cause);
        }
    }

    private static void MoveRingOwnership()
    {
        using var h = new Harness(move: true);
        Tap(h);
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        var right = h.Mode.MenuSnapshot;
        Tap(h);
        Check(right is not null && ReferenceEquals(right, h.Mode.MenuSnapshot), "MOVE cannot replace the right Ring");
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        Tap(h);
        Check(!h.Mode.MenuOpen, "the right Ring fenced the earlier tap");
        h.Advance(20); Tap(h);
        Check(h.Mode.MenuOpen, "a fresh MOVE pair opens the left Ring");
        h.Aim(1); h.Down();
        Check(h.LeftPad.Last().Buttons == XboxGamepadButtons.A, "MOVE Ring holds its selected slot");
        var settings = h.Store.Current;
        h.Store.Publish(settings with { LeftMoveEnabled = false });
        h.Up(); h.Frame(0);
        Check(!h.Mode.MenuOpen && h.LeftPad.SequenceEqual(new[] {slots.UpperRight.Selected!.Gamepad,default}),
            "switching to a face button releases the MOVE slot once");
        h.Open();
        h.Store.Publish(settings);
        Check(!h.Mode.MenuOpen, "switching back to MOVE closes the face double-tap opening");
        Tap(h);
        Check(!h.Mode.MenuOpen, "face contacts do not qualify as MOVE taps");
    }

    private static async Task MoveIntervalSave()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            using var h = new Harness(new() { Purpose = ModePurpose.GestureBinding }, move: true);
            var vm = new SettingsViewModel(h.Store, new SettingsFileStore(path));
            var interval = vm.LeftDoubleTapInterval;
            foreach (var invalid in new[] {"49", "1001", "250.5"})
            {
                interval.Text = invalid;
                Check(!vm.CanSave && !interval.IsCompleteValid, "invalid MOVE interval " + invalid);
            }
            interval.Text = "250";
            Check(vm.CanSave && h.Store.Current.LeftDoubleTapIntervalMs == 150, "entering the interval only edits the draft");
            Tap(h); h.Advance(180); Tap(h);
            Check(!h.Mode.MenuOpen, "an unsaved increase cannot open Ring at a 180 ms gap");

            Check(await vm.SaveAsync(), "left interval saves with unsynchronized right Mode geometry");
            var saved = SettingsFileStore.Load(path);
            Check(saved.Warning is null && saved.Settings == h.Store.Current &&
                saved.Settings.LeftDoubleTapIntervalMs == 250 && saved.Settings.DoubleTapIntervalMs == 130,
                "saved left and right intervals round-trip independently");
            h.Advance(80); Tap(h);
            Check(!h.Mode.MenuOpen, "Save fences the tap that happened before it");
            h.Advance(250); Tap(h);
            var opened = h.Mode.MenuSnapshot;
            Check(opened is not null, "the new 250 ms limit applies to the next pair at its boundary");

            interval.Text = "350";
            Check(await vm.SaveAsync() && ReferenceEquals(opened, h.Mode.MenuSnapshot), "interval-only Save leaves the open Ring active");
            h.Aim(1); h.Down();
            interval.Text = "50";
            Check(await vm.SaveAsync() && h.LeftPad.SequenceEqual(new[] { slots.UpperRight.Selected!.Gamepad }),
                "saving during confirmation preserves the held slot");
            h.Up(); h.Frame(0);
            Check(h.LeftPad.Last() == default, "confirmation releases normally after Save");
            Tap(h); h.Advance(51); Tap(h);
            Check(!h.Mode.MenuOpen, "reducing the interval rejects a gap just beyond the new limit");
            h.Advance(50); Tap(h);
            Check(h.Mode.MenuOpen, "reducing the interval keeps its new boundary inclusive");

            var failing = new SettingsViewModel(h.Store, new SettingsFileStore(Path.Combine(path, "impossible")));
            failing.LeftDoubleTapInterval.Text = "1000";
            Check(failing.CanSave && !await failing.SaveAsync() && h.Store.Current.LeftDoubleTapIntervalMs == 50,
                "the upper bound is editable and a failed disk Save preserves the live interval");
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            json["leftMoveDoubleTapIntervalMs"] = 50.5;
            File.WriteAllText(path, json.ToJsonString());
            var malformed = SettingsFileStore.Load(path);
            Check(malformed.Warning is not null && malformed.Settings == h.Store.Current with { LeftDoubleTapIntervalMs = 150 },
                "a malformed persisted interval falls back by field");
        }
        finally { File.Delete(path); }
    }

    private static async Task Settings()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var file = new SettingsFileStore(path);
            var legacy = RuntimeSettings.Default with { LeftFaceButton = XboxGamepadButtons.Y, LeftMoveEnabled = true,
                ModeControl = new() { Purpose = ModePurpose.GestureBinding, Slots = slots.With(0,new(ModeBindingKind.Keyboard,"F12")) } };
            Check(await file.SaveNowAsync(legacy), "fixture save");
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            json.Remove("leftRing");
            json.Remove("leftMoveDoubleTapIntervalMs");
            json["otherSetting"] = 19; File.WriteAllText(path,json.ToJsonString());
            var loaded = SettingsFileStore.Load(path);
            Check(loaded.Warning is null && loaded.Settings == legacy, "older MOVE file retains all settings");
            var store = new RuntimeSettingsStore(loaded.Settings);
            var vm = new SettingsViewModel(store, file);
            Check(vm.LeftPurposes.SequenceEqual(new[] { LeftPurpose.A, LeftPurpose.B, LeftPurpose.X, LeftPurpose.Y, LeftPurpose.MOVE }),
                "the chooser lists the five primary controls");
            Equal(LeftRingNavigationMode.SystemCursor, vm.LeftRingNavigation, "old files default to the system cursor");
            vm.LeftRingNavigation = LeftRingNavigationMode.RelativeMotion;
            vm.LeftPurpose = LeftPurpose.Y; vm.LeftRing.Slot(0, ModeBindingKind.Gamepad, "LT"); vm.LeftRing.StepMenuSize(-1);
            Check(store.Current == legacy && SettingsFileStore.Load(path).Settings == legacy, "draft does not publish");
            Check(await vm.SaveAsync(), "independent left Save with right gesture geometry unavailable");
            var saved = SettingsFileStore.Load(path).Settings;
            Check(saved == store.Current && saved.LeftPurpose == LeftPurpose.Y && saved.LeftFaceButton == XboxGamepadButtons.Y &&
                !saved.LeftMoveEnabled && saved.LeftRing.Slots.Top.Key == "LT" && saved.LeftRing.MenuSizePercent == 95 &&
                saved.LeftRing.NavigationMode == LeftRingNavigationMode.RelativeMotion &&
                saved.ModeControl == legacy.ModeControl && JsonNode.Parse(File.ReadAllText(path))!["otherSetting"]!.GetValue<int>() == 19,
                "a face button and its Ring configuration save together");
            json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var ring = json["leftRing"]!.AsObject();
            ring["enabled"] = true;
            ring["futureField"] = 19;
            ring.Remove("navigationMode");
            var fromStandalone = json.ToJsonString();
            File.WriteAllText(path, fromStandalone);
            var migrated = SettingsFileStore.Load(path);
            var fallback = saved with { LeftRing = saved.LeftRing with { NavigationMode = LeftRingNavigationMode.SystemCursor } };
            Check(migrated.Warning is null && migrated.Settings == fallback && File.ReadAllText(path) == fromStandalone,
                "an old standalone file uses the saved face button with its slots and size without rewriting on load");
            ring["navigationMode"] = new JsonObject { ["invalid"] = 9 };
            File.WriteAllText(path, json.ToJsonString());
            Equal(fallback, SettingsFileStore.Load(path).Settings, "an invalid navigation preference preserves the other settings");
            vm.LeftPurpose = LeftPurpose.MOVE; Check(await vm.SaveAsync(), "switch back to MOVE");
            Check(store.Current.LeftRing == saved.LeftRing && store.Current.LeftPurpose == LeftPurpose.MOVE,
                "switching primary usage keeps the Ring configuration");
            var diskRing = JsonNode.Parse(File.ReadAllText(path))!["leftRing"]!.AsObject();
            Check(!diskRing.ContainsKey("enabled") && diskRing["futureField"]!.GetValue<int>() == 19,
                "explicit Save removes the retired standalone flag and retains unrelated settings");
            var failing = new SettingsViewModel(store, new SettingsFileStore(Path.Combine(path, "impossible")));
            failing.LeftPurpose = LeftPurpose.A;
            failing.LeftRingNavigation = LeftRingNavigationMode.SystemCursor;
            Check(!await failing.SaveAsync() && store.Current.LeftPurpose == LeftPurpose.MOVE &&
                store.Current.LeftRing.NavigationMode == LeftRingNavigationMode.RelativeMotion,
                "failed Save leaves the committed left settings live");
        }
        finally { File.Delete(path); }
    }
}
