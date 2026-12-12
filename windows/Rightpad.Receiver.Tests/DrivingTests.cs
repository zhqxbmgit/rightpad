using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class DrivingTests
{
    private static readonly ModeBinding single = new(ModeBindingKind.Driving, "toggle");
    private static readonly ModeMenuSlots slots = new() { Top = new(ModeBindingKind.Driving, "toggle") };
    private static readonly ModeGeometry geometry = new(1, 1200, 2670, 2, new(600, 772, 264, 1881), 0, 90, 1200, 2670);
    public static IEnumerable<(string, Func<Task>)> Cases => new (string, Action)[] {
        ("driving Xbox uses only horizontal displacement and the original DOWN", Analog),
        ("driving output and scaling change together at the configuration boundary", PublishBoundary),
        ("driving holds stationary through live reports and neutralizes a lost UP", ReportLease),
        ("driving contact observation strictly decodes the shared little-endian wire format", Codec),
        ("driving fences incompatible peers, stale reports and output loss", Boundaries),
        ("driving A/D reverses in order and preserves the left hand keyboard owner", Digital),
        ("driving is selectable on all M fixed regions and both Rings can toggle it back", Menus),
        ("driving survives ordinary touch superseding aim and left Ring entry", AimReset),
        ("Mode cancellation ends driving and keeps diagnostic reason", CancelReset),
        ("driving custom Samsung single tap coexists with double-tap FN", LeftCustom)
    }.Select(test => (test.Item1, (Func<Task>)(() => { test.Item2(); return Task.CompletedTask; })))
        .Append(("driving draft, disk round trip and legacy defaults", Settings));

    private sealed class Harness : IDisposable
    {
        public readonly LeftRingTests.Keyboard Keys = new();
        public readonly GamepadSessionTests.MoveCursor Cursor = new() { X = 450, Y = 300 };
        public readonly RuntimeSettingsStore Store;
        public readonly ModeSession Mode;
        public readonly List<short?> Axis = [];
        public readonly List<string> Log = [];
        public readonly List<bool> MouseEdges = [];
        public int Moves, Gestures, Cues, Boundaries;
        public bool FailAxis;
        public long Now = Stopwatch.GetTimestamp();
        public uint Session, Sequence;
        private uint mContact, mSeq;
        private ModeContact lastMode;
        private byte[]? query;

        public Harness(RuntimeSettings? settings = null, Action? beforeConfigure = null)
        {
            Store = new(settings ?? RuntimeSettings.Default with { ModeControl = single });
            if (beforeConfigure != null) Store.Published += beforeConfigure;
            Mode = new(Store, _ => true, (_, bytes) => { if (bytes.AsSpan().StartsWith("RPDQ"u8)) query = bytes; },
                () => Keys, log: Log.Add, clock: () => Now, menuCursor: Cursor, haptic: (_, _) => Cues++,
                mouse: (_, down) => MouseEdges.Add(down),
                submitMouseClick: _ => Cues++, steeringAxis: value => { Axis.Add(value); return !FailAxis; });
            Mode.DrivingBoundary = () => Boundaries++;
            Mode.UpdatePresence(new(7, Now, true, "127.0.0.1"));
            M(ModeContactPhase.Idle);
        }
        public void M(ModeContactPhase phase, byte selected = 0)
        {
            if (phase == ModeContactPhase.Down) mContact++;
            lastMode = new(7, Mode.Generation, phase == ModeContactPhase.Idle ? 0 : ++mSeq, mContact, phase, 1, selected, geometry);
            Mode.Process(lastMode, IPAddress.Loopback, Now);
        }
        public void TapM(byte selected = 0) { M(ModeContactPhase.Down); M(ModeContactPhase.Up, selected); }
        public void Advance(int ms)
        {
            Now += Stopwatch.Frequency * ms / 1000;
            Mode.Process(lastMode, IPAddress.Loopback, Now);
        }
        public DrivingContactReport Report(byte phase = 0, uint seq = 0, uint session = 0)
        {
            Check(query is { Length: 32 } && query[4] == 1, "receiver queried a configured right phone");
            return new(7, BinaryPrimitives.ReadUInt64LittleEndian(query.AsSpan(16)),
                BinaryPrimitives.ReadInt64LittleEndian(query.AsSpan(24)), phase, seq, session, 2);
        }
        public void Reply(byte phase = 0, uint seq = 0, uint session = 0) =>
            Mode.ObserveDriving(Report(phase, seq, session), IPAddress.Loopback, Now);
        public void Touch(TouchEventType kind, float x, float y = 0, uint? sequence = null)
        {
            if (kind == TouchEventType.Down) Session++;
            var packet = new TouchPacket(new(2, kind, 1, Session, sequence ?? ++Sequence, 7),
                [new((ulong)(Stopwatch.GetElapsedTime(0, Now).Ticks * 100), x, y)]);
            Mode.RouteTouch(packet, Store.Current, () => Moves++, () => Gestures++);
        }
        public void Start() { Reply(); TapM(); Check(Mode.DrivingActive, "driving entered"); }
        public void AimTop()
        {
            var p = Mode.MenuSnapshot!.Placement.SlotCenter(0);
            Cursor.X = (int)p.X; Cursor.Y = (int)p.Y;
        }
        public void Dispose() => Mode.Dispose();
    }

    private static void PublishBoundary()
    {
        // Publish replaces Current before notifying Mode. Deliver a MOVE in that
        // interval deterministically, without sleeping or relying on thread order.
        Action? deliver = null;
        using var h = new Harness(beforeConfigure: () => deliver?.Invoke());
        h.Start();
        h.Touch(TouchEventType.Down, 100);
        deliver = () => h.Touch(TouchEventType.Move, 128);
        h.Store.Publish(h.Store.Current with { Driving = new(DrivingOutput.KeyboardAD) });
        Equal((short?)16384, h.Axis[1], "last Xbox MOVE still uses analog scaling");
        Check(!h.Mode.DrivingActive && h.Axis.Last() == null && h.Keys.Edges.IsEmpty, "Save ends old driving without pressing D");
        h.TapM();
        h.Touch(TouchEventType.Down, 100);
        h.Touch(TouchEventType.Move, 128);
        h.Touch(TouchEventType.Up, 128);
        Check(h.Keys.Edges.SequenceEqual(new[] { ("D",true), ("D",false) }), "fresh driving uses the new output");
    }

    private static void Analog()
    {
        using var h = new Harness();
        h.Start();
        h.Touch(TouchEventType.Down, 100, 900);
        h.Touch(TouchEventType.Move, 106, -200); h.Touch(TouchEventType.Move, 94, 600);
        Check(h.Axis.SequenceEqual(new short?[] { 0 }), "both exact 3 dp boundaries are neutral, Y ignored");
        h.Touch(TouchEventType.Move, 128, 16); h.Touch(TouchEventType.Move, 300, 42);
        h.Touch(TouchEventType.Move, 150, 30); h.Touch(TouchEventType.Move, 128, 20);
        h.Touch(TouchEventType.Move, 72, 50); h.Touch(TouchEventType.Move, 49, -200);
        h.Touch(TouchEventType.Up, 49, 0);
        Check(h.Axis.SequenceEqual(new short?[] { 0, 16384, 32767, 16384, -16384, -32768, 0 }), "linear, capped, fixed center and immediate UP");
        Check(h.Moves == 0 && h.Gestures == 0 && h.Cues == 0, "pad never emits mouse or a cue");
        h.Touch(TouchEventType.Down, 300); h.Touch(TouchEventType.Move, 270);
        h.TapM(); h.Advance(10);
        h.Touch(TouchEventType.Move, 299); h.Touch(TouchEventType.Up, 299);
        Check(!h.Mode.DrivingActive && h.Axis.Last() == null && h.Gestures == 0, "switch and repeated M UP consume old contact tail");
        h.Touch(TouchEventType.Down, 13); h.Touch(TouchEventType.Up, 13);
        Equal((2, 2), (h.Moves, h.Gestures), "next mouse contact fully restored");
    }

    private static void ReportLease()
    {
        using var h = new Harness();
        h.Start(); h.Touch(TouchEventType.Down, 100); uint down = h.Sequence;
        h.Touch(TouchEventType.Move, 158, 800);
        for (int i = 0; i < 22; i++) { h.Advance(150); h.Reply(1, down, h.Session); }
        Check(h.Mode.DrivingActive && h.Axis.Last() == short.MaxValue, "3.3-second stationary bend remains held");
        h.Advance(110); uint lostUp = ++h.Sequence; h.Reply(2, lostUp, h.Session);
        Equal((short?)0, h.Axis.Last(), "a confirmed lost UP neutralizes the stick");
        h.Touch(TouchEventType.Move, 450, sequence: lostUp - 1);
        h.Touch(TouchEventType.Up, 450, sequence: lostUp);
        h.Advance(110); h.Reply(1, lostUp + 1, h.Session + 1);
        Check(h.Axis.Last() == 0 && h.Moves == 0, "reports alone cannot originate displacement");
        h.Touch(TouchEventType.Down, 300); h.Touch(TouchEventType.Move, 260);
        Check(h.Axis.Last() < 0, "raw matching next DOWN starts from its new origin");
        for (int i = 0; i < 7; i++) h.Advance(100);
        Check(!h.Mode.DrivingActive && h.Axis.Last() == null, "M refresh alone cannot renew steering health");
        h.Touch(TouchEventType.Up, 260); Equal(0, h.Gestures, "lost-contact tail stays fenced");
    }

    private static void Boundaries()
    {
        using var h = new Harness();
        h.TapM();
        var report = h.Report();
        h.Mode.ObserveDriving(report with { Cookie = report.Cookie + 1 }, IPAddress.Loopback, h.Now);
        h.Mode.ObserveDriving(report with { Stamp = report.Stamp + 1 }, IPAddress.Loopback, h.Now + 2);
        h.Mode.ObserveDriving(report, IPAddress.Parse("127.0.0.2"), h.Now);
        h.Mode.ObserveDriving(report with { Run = 8 }, IPAddress.Loopback, h.Now);
        Check(!h.Mode.DrivingActive && h.Axis.Count == 0, "wrong source, unknown query, old run or cookie cannot enter");
        for (int i = 0; i < 7; i++) h.Advance(100);
        h.Mode.ObserveDriving(report, IPAddress.Loopback, h.Now);
        h.Touch(TouchEventType.Down, 0); h.Touch(TouchEventType.Up, 0);
        Check(!h.Mode.DrivingActive && h.Gestures == 2, "old phone or delayed reply leaves mouse usable");
        h.Reply(); h.TapM(); h.Touch(TouchEventType.Down, 10);
        h.FailAxis = true; h.Touch(TouchEventType.Move, 90);
        Check(!h.Mode.DrivingActive && h.Axis.Last() == null, "output failure revokes steering");
        h.FailAxis = false; h.TapM(); Check(h.Mode.DrivingActive, "fresh explicit action may retry");
        h.Store.Publish(h.Store.Current with { Driving = new(DrivingOutput.KeyboardAD) });
        Check(!h.Mode.DrivingActive && h.Axis.Last() == null, "changing the output releases the old one before use");
        h.TapM(); Check(h.Mode.DrivingActive, "new output requires a fresh explicit entry");
        h.Mode.UpdatePresence(new(7, h.Now, false, "127.0.0.1"));
        Check(!h.Mode.DrivingActive && h.Axis.Last() == null, "right disconnect resets mode");
        h.Mode.ObserveDriving(h.Report(), IPAddress.Loopback, h.Now);
        Check(!h.Mode.DrivingActive, "late report cannot reactivate it");
    }

    private static void Codec()
    {
        byte[] bytes = Convert.FromHexString("020D0700000000000000110000000000000015000000000000000100000000000100000000003040");
        Check(DrivingContactProtocol.Decode(bytes, out var held) && held == new DrivingContactReport(7,17,21,1,0,1,2.75f),
            "matches Android held DOWN, including valid zero sequence");
        foreach (int length in new[] { 0, 2, 32, 39, 41 }) Check(!DrivingContactProtocol.Decode(new byte[length], out _), "exact length");
        foreach (var (offset, value) in new (int,byte)[] { (0,1), (1,12), (10,0), (18,0), (26,3), (27,1), (26,0) })
        {
            var bad = (byte[])bytes.Clone(); bad[offset] = value;
            Check(!DrivingContactProtocol.Decode(bad, out _), "invalid field at " + offset);
        }
        foreach (float value in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, 17f })
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(36), value);
            Check(!DrivingContactProtocol.Decode(bytes, out _), "invalid dp scale");
        }
    }

    private static void Digital()
    {
        using var h = new Harness(RuntimeSettings.Default with { ModeControl = single, Driving = new(DrivingOutput.KeyboardAD) });
        h.Start(); h.Touch(TouchEventType.Down, 60);
        h.Mode.SetMoveKeyboard(new(LeftThumbY: short.MaxValue), h.Mode.KeyboardGeneration);
        h.Touch(TouchEventType.Move, 54, 800); h.Touch(TouchEventType.Move, 53);
        h.Touch(TouchEventType.Move, 150); h.Touch(TouchEventType.Up, 150);
        Check(h.Keys.Edges.SequenceEqual(new[] { ("W",true), ("A",true), ("A",false), ("D",true), ("D",false) }), "reverse releases before press, independent W stays down");
        h.Mode.SetMoveKeyboard(new(LeftThumbX: short.MinValue, LeftThumbY: short.MaxValue), h.Mode.KeyboardGeneration);
        h.Touch(TouchEventType.Down, 60); h.Touch(TouchEventType.Move, 35); h.Mode.LeftDisconnected();
        Check(!h.Mode.DrivingActive && h.Keys.Edges.Last() == ("A",true) && h.Axis.Count == 0, "left owner retains its A after driving exits");
        h.Mode.SetMoveKeyboard(default, h.Mode.KeyboardGeneration);
        Equal(1, h.Keys.Edges.Count(x => x == ("W",false)), "left W released once");
        h.TapM(); h.Touch(TouchEventType.Down, 12); h.Keys.FailPress = "D"; h.Touch(TouchEventType.Move, 140);
        Check(!h.Mode.DrivingActive && h.Keys.Edges.Last() == ("D",false), "failed physical press cleaned up");
    }

    private static void Menus()
    {
        var action = new ModeGestureAction(ModeBindingKind.Driving, "toggle");
        using (var fixedRegions = new Harness(RuntimeSettings.Default with { ModeControl = new() {
            Purpose = ModePurpose.GestureBinding, Gesture = new() { Origin = action, First = action, Second = action } } }))
        {
            fixedRegions.Reply();
            for (byte region = 1; region <= 3; region++)
            {
                bool was = fixedRegions.Mode.DrivingActive;
                fixedRegions.M(ModeContactPhase.Down); Equal(was, fixedRegions.Mode.DrivingActive, "wait for selected UP");
                fixedRegions.M(ModeContactPhase.Up, region); Equal(!was, fixedRegions.Mode.DrivingActive, "each region switches");
            }
        }
        using (var right = new Harness(RuntimeSettings.Default with { ModeControl = new() { Purpose = ModePurpose.ShortcutMenu, Slots = slots } }))
        {
            right.Reply();
            foreach (bool expected in new[] { true, false })
            {
                right.TapM(); Check(right.Mode.MenuOpen, "M opens the right Ring"); right.AimTop();
                right.Touch(TouchEventType.Down, 100); right.Touch(TouchEventType.Up, 100);
                Check(!right.Mode.MenuOpen && right.Mode.DrivingActive == expected, "same right slot enters and exits");
            }
            Equal((0, 0), (right.Gestures, right.Cues), "right Ring does not leak a click or confirmation");
        }
        using var left = new Harness(RuntimeSettings.Default with { LeftFaceButton = XboxGamepadButtons.B,
            LeftRing = new() { Slots = slots, NavigationMode = LeftRingNavigationMode.SystemCursor } });
        left.Reply();
        foreach (bool expected in new[] { true, false })
        {
            left.Mode.BeginLeftTap(LeftPurpose.B, left.Now); left.Mode.FinishLeftTap(left.Now, true);
            left.Mode.BeginLeftTap(LeftPurpose.B, left.Now);
            Check(left.Mode.MenuOpen, "Samsung opens its Ring"); left.AimTop();
            Check(left.Mode.ConfirmLeftRing(LeftPurpose.B) && left.Mode.DrivingActive == expected && !left.Mode.MenuOpen, "same left slot enters and exits");
            if (expected) { left.Touch(TouchEventType.Down, 5); left.Touch(TouchEventType.Move, 90); }
        }
        Check(left.Axis.TakeLast(2).SequenceEqual(new short?[] { 0, null }) && left.Cues == 0, "menu opening centers active steering");
    }

    private static void AimReset()
    {
        foreach (bool openRing in new[] { false, true })
        {
            using var h = new Harness(RuntimeSettings.Default with {
                ModeControl = new() { Purpose = ModePurpose.FireAndAim },
                LeftFaceButton = XboxGamepadButtons.B, LeftDoubleTapAction = LeftDoubleTapAction.Ring,
                LeftRing = new() { Slots = slots, NavigationMode = LeftRingNavigationMode.SystemCursor }
            });
            void OpenRing()
            {
                h.Mode.BeginLeftTap(LeftPurpose.B, h.Now);
                h.Mode.FinishLeftTap(h.Now, true);
                Check(h.Mode.BeginLeftTap(LeftPurpose.B, h.Now) && h.Mode.MenuOpen, "left Ring opened");
            }
            h.Reply();
            OpenRing();
            h.AimTop();
            Check(h.Mode.ConfirmLeftRing(LeftPurpose.B) && h.Mode.DrivingActive, "left Ring starts driving");
            ulong generation = h.Mode.Generation;
            var down = new TouchPacket(new(2, TouchEventType.Down, 1, ++h.Session, ++h.Sequence, 7),
                [new(1_000_000, 850, 800)]);
            var aim = new ModeAimPacket(generation, 1, 1, 1, geometry.Identity, down);
            var order = new PacketStatistics();
            Check(h.Mode.ProcessAim(aim, IPAddress.Loopback, h.Now, order), "M owns aim while driving");
            if (openRing) OpenRing();
            else h.Touch(TouchEventType.Down, 100);

            string reason = openRing ? "left_ring_enter" : "touch_supersedes_aim";
            Check(h.Log.Contains($"mode_reset: reason={reason} generation={h.Mode.Generation}"), "reset reason preserved");
            Check(h.Mode.DrivingActive && h.Mode.MenuOpen == openRing && !h.Axis.Contains(null), "steering still owned");
            Check(h.Mode.Generation != generation && !h.Mode.ProcessAim(aim, IPAddress.Loopback, h.Now, order),
                "previous aim generation retired");
            Check(h.MouseEdges.SequenceEqual(new[] { true, false }), "one aim press and release");
            if (!openRing)
            {
                h.Touch(TouchEventType.Move, 200);
                Check(h.Axis.Last() == short.MaxValue && h.Moves == 0 && h.Gestures == 0, "new contact still steers");
            }
        }
    }

    private static void CancelReset()
    {
        using var h = new Harness();
        h.Start();
        h.Touch(TouchEventType.Down, 100);
        h.Touch(TouchEventType.Move, 200);
        h.M(ModeContactPhase.Cancel);
        Check(!h.Mode.DrivingActive && h.Axis.SequenceEqual(new short?[] { 0, short.MaxValue, null }),
            "explicit cancellation relinquishes the axis");
        Check(h.Log.Contains("driving: inactive reason=cancel") &&
            h.Log.Contains($"mode_reset: reason=cancel generation={h.Mode.Generation}"), "cancel diagnostics preserved");
    }

    private static void LeftCustom()
    {
        using var h = new Harness(RuntimeSettings.Default with { LeftCustomEnabled = true, LeftCustomBinding = new(ModeBindingKind.Driving, "toggle"),
            LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
        void Tap()
        {
            h.Mode.BeginLeftButton(h.Now, out bool consumed);
            if (!consumed) h.Mode.FinishLeftTap(h.Now, h.Mode.LeftButtonUp());
        }
        h.Reply(); Tap(); h.Advance(40); Tap(); h.Advance(170);
        Check(h.Mode.FnActive && !h.Mode.DrivingActive && h.Boundaries == 0, "double tap only switches FN");
        Tap(); h.Advance(h.Store.Current.LeftDoubleTapIntervalMs + 1);
        Check(h.Mode.FnActive && h.Mode.DrivingActive, "delayed single tap can switch driving independently");
        h.Mode.CancelTouch(); Check(!h.Mode.DrivingActive, "right touch cancellation releases");
    }

    private static async Task Settings()
    {
        var directory = Directory.CreateTempSubdirectory("driving-");
        try
        {
            string path = Path.Combine(directory.FullName, "settings.json");
            File.WriteAllText(path, "{\"sensitivityX\":3}");
            var old = SettingsFileStore.Load(path).Settings;
            Equal(new DrivingSettings(), old.Driving, "legacy file defaults");
            var store = new RuntimeSettingsStore(old);
            var vm = new SettingsViewModel(store, new SettingsFileStore(path));
            vm.LeftPurpose = LeftPurpose.Custom; vm.LeftKeyGroup = ModeKeys.Driving.Name;
            vm.DrivingFullTravel.Text = "";
            vm.DrivingOutput = DrivingOutput.KeyboardAD;
            Check(vm.CanSave && !vm.LeftKeyChoiceVisible && store.Current.Driving.Output == DrivingOutput.XboxLeftStickX, "hidden analog editor cannot block digital save; draft stays isolated");
            Check(await vm.SaveAsync(), "disk-first common Save");
            var loaded = SettingsFileStore.Load(path).Settings;
            Check(loaded.LeftCustomBinding.Selected == ModeKeys.Driving && loaded.Driving.Output == DrivingOutput.KeyboardAD, "reload action and output");
            Check(!new DrivingSettings(DrivingOutput.XboxLeftStickX, 25, 25).IsValid &&
                new DrivingSettings(DrivingOutput.KeyboardAD, 25, 25).IsValid, "full travel is an analog-only constraint");
        }
        finally { directory.Delete(true); }
    }
}
