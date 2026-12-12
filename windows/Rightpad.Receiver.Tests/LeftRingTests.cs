using System.Diagnostics;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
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
        ("left custom button catalog routes one DOWN and UP per key", () => { CustomButtons(); return Task.CompletedTask; }),
        ("left custom binding snapshots, ring and loss boundaries", () => { CustomLifecycle(); return Task.CompletedTask; }),
        ("left custom held key releases after saving a mode switch", () => { RebindToSwitch(); return Task.CompletedTask; }),
        ("left custom buttons share keys and mouse buttons with the right hand", () => { CustomOverlap(); return Task.CompletedTask; }),
        ("left custom settings, legacy migration and disk-first save", CustomSettings),
        ("left custom picker preserves saved keys from removed groups until explicitly rebound", RemovedPickerGroups),
        ("MOVE stops on first UP, opens on second UP, and confirms through the left Ring", () => { MoveMenuSequence(); return Task.CompletedTask; }),
        ("MOVE double-tap gap and short-hold boundaries", () => { MoveTapTiming(); return Task.CompletedTask; }),
        ("MOVE direction during either tap suppresses the Ring", () => { MoveDirectionCancelsTap(); return Task.CompletedTask; }),
        ("MOVE keyboard eight directions, re-steering, stop and Ring", () => { WasdSteering(); return Task.CompletedTask; }),
        ("MOVE keyboard overlapping owners and partial device failures", () => { WasdOwnership(); return Task.CompletedTask; }),
        ("MOVE output switches, contact cancellation and lost senders", () => { MoveOutputLifecycle(); return Task.CompletedTask; }),
        ("MOVE appearance snapshots preserve held and locked directions", () => { MoveAppearanceSnapshot(); return Task.CompletedTask; }),
        ("MOVE output defaults, invalid files and disk-first Save", MoveOutputSettings),
        ("MOVE system cursor steering uses physical pixels and snapshots the source on DOWN", () => { MoveDirectionSource(); return Task.CompletedTask; }),
        ("MOVE double taps cannot bridge contact, connection, or purpose loss", () => { MoveTapFences(); return Task.CompletedTask; }),
        ("MOVE Ring shares menu ownership and releases on purpose change", () => { MoveRingOwnership(); return Task.CompletedTask; }),
        ("MOVE double-tap interval saves live for fresh pairs only", MoveIntervalSave),
        ("left Ring independent disk-first bindings and legacy settings", Settings),
        ("FN face, custom and MOVE double taps, sound ordering and connection boundaries", FnDoubleTaps),
        ("FN sound stays silent for Ring, invalid taps and automatic reset", FnSoundBoundaries),
        ("FN sound preserves real switch order and isolates a blocked or failed audio device", FnSoundWorker),
        ("FN high and low recordings, attribution and playback level", () => { FnSoundWaves(); return Task.CompletedTask; }),
        ("FN choice saves independently and old or invalid settings use Ring", FnSettings)
    ];

    internal sealed class Keyboard : IModeKeyboard
    {
        internal readonly System.Collections.Concurrent.ConcurrentQueue<(string Key, bool Down)> Edges = new();
        public bool FailNext;
        public string? FailPress;
        public void Set(ModeKey key, bool down)
        {
            Edges.Enqueue((key.Id, down));
            if (FailNext || down && key.Id == FailPress)
            {
                FailNext = false; FailPress = null;
                throw new IOException("simulated keyboard loss");
            }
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
        public readonly ModeMouseButtonTests.Output Mouse = new();
        public readonly MouseButtonMerge MouseButtons;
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
            LeftRingNavigationMode navigation = LeftRingNavigationMode.RelativeMotion, FnLayerSound? fnSound = null)
        {
            Store = new(RuntimeSettings.Default with { LeftMoveEnabled = move, LeftFaceButton = face,
                LeftRing = new() { Slots = slots, NavigationMode = navigation },
                ModeControl = right ?? new() { Purpose = ModePurpose.ShortcutMenu } });
            MouseButtons = new(Mouse);
            Mode = new(Store, _ => true, (_, _) => { }, () => Keys, clock: () => Now,
                menuCursor: Cursor, leftGamepad: s => {
                    LeftPad.Add(s);
                    if (!FailNextPad) return true;
                    FailNextPad = false; return false;
                }, submitMouseClick: MouseClicks.Add, submittedDisplacement: () => SubmittedDisplacement,
                mouse: (key, down) => MouseButtons.Set(MouseButtonSource.Mode, key, down),
                leftMouse: (key, down) => MouseButtons.Set(MouseButtonSource.Left, key, down), fnSound: fnSound);
            Mode.LeftMenuBoundary = open =>
            {
                if (open) ringOrigin = SubmittedDisplacement;
            };
            Left = new(() => Store.Current, s => { PrimaryPad.Add(s); return true; },
                () => SubmittedDisplacement, Cursor, menus: Mode);
            Mode.UpdatePresence(new(7, Now, true, "127.0.0.1"));
            Right(ModeContactPhase.Idle);
        }
        public void Frame(byte phase, uint? finger = null, uint? serial = null, ulong? run = null) =>
            Left.Receive(GamepadSessionTests.Left(run ?? LeftRun, serial ?? ++Serial, finger ?? Finger, phase), IPAddress.Loopback, Now);
        public void Down() => Frame(1, ++Finger);
        public void Up() => Frame(4);
        public void Bind(ModeBindingKind kind, string id) => Store.Publish(Store.Current with {
            LeftMoveEnabled = false, LeftCustomEnabled = true, LeftCustomBinding = new(kind, id) });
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

    private static async Task FnDoubleTaps()
    {
        foreach (var purpose in new[] { LeftPurpose.B, LeftPurpose.Custom, LeftPurpose.MOVE })
        {
            var cues = new ConcurrentQueue<bool>();
            var sound = new FnLayerSound(play: active => { cues.Enqueue(active); return true; });
            using var h = new Harness(move: purpose == LeftPurpose.MOVE, face: XboxGamepadButtons.B, fnSound: sound);
            if (purpose == LeftPurpose.Custom) h.Bind(ModeBindingKind.Keyboard, "W");
            h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
            Tap(h); h.Advance(30); h.Down();
            Check(h.Mode.FnActive == (purpose != LeftPurpose.MOVE), "buttons switch on second DOWN and MOVE waits for release");
            await sound.WhenIdle;
            Equal(purpose == LeftPurpose.MOVE ? 0 : 1, cues.Count, "sound follows the actual commit edge");
            h.Frame(1, serial: h.Serial); h.Frame(2); h.Up(); h.Frame(4, serial: h.Serial); h.Frame(0);
            Check(h.Mode.FnActive && !h.Mode.MenuOpen, "retries and matching idle do not toggle twice or open a menu");
            if (purpose == LeftPurpose.B) Check(h.PrimaryPad.SequenceEqual(new[] { new XboxGamepadState(XboxGamepadButtons.B), default }), "one ordinary left B");
            if (purpose == LeftPurpose.Custom) Check(h.Keys.Edges.SequenceEqual(new[] { ("W",true), ("W",false) }), "one ordinary left W");
            Tap(h); h.Advance(30); Tap(h);
            Check(!h.Mode.FnActive && !h.Mode.MenuOpen, "a second pair restores base");
            Tap(h); h.Advance(30); Tap(h);
            await sound.WhenIdle;
            Check(cues.SequenceEqual(new[] { true, false, true }), "one high, low and high for three committed switches");
            h.Advance(2600);
            Check(!h.Left.Connected && !h.Mode.FnActive, "idle left phone loss restores base");
            Tap(h); h.Advance(30); Tap(h);
            Check(h.Mode.FnActive, "fresh pair after reconnect");
            await sound.WhenIdle;
            h.Mode.UpdatePresence(new(7,h.Now,false,"127.0.0.1"));
            Check(!h.Mode.FnActive, "right disconnect restores base");
            await sound.WhenIdle;
            Check(cues.SequenceEqual(new[] { true, false, true, true }), "both forced returns were silent");
        }
    }

    private static async Task FnSoundBoundaries()
    {
        var cues = new ConcurrentQueue<bool>();
        var sound = new FnLayerSound(play: active => { cues.Enqueue(active); return true; });
        using var h = new Harness(new(ModeBindingKind.Keyboard, "F13"), fnSound: sound);
        h.Open(); Tap(h);
        h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        h.RightTouch(TouchEventType.Down, 1); h.RightTouch(TouchEventType.Up, 1);
        Tap(h, 330); h.Advance(30); Tap(h); h.Advance(400); Tap(h);
        h.Mode.UpdatePresence(new(7, h.Now, false, "127.0.0.1"));
        Tap(h); h.Advance(30); Tap(h);
        h.Mode.UpdatePresence(new(7, h.Now, true, "127.0.0.1"));
        h.Store.Publish(h.Store.Current with { LeftMoveEnabled = true });
        Tap(h); h.Advance(30); h.Down(); h.SubmittedDisplacement.X += 24; h.Up();
        await sound.WhenIdle;
        Check(!h.Mode.FnActive && cues.IsEmpty, "Ring, ordinary inputs, rejected pairs, right loss and MOVE steering are silent");
        h.Store.Publish(h.Store.Current with { LeftMoveEnabled = false });
        Tap(h); h.Advance(30); Tap(h);
        await sound.WhenIdle;
        h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.Ring });
        h.Open(); Tap(h); h.Dispose();
        await sound.WhenIdle;
        Check(!h.Mode.FnActive && cues.SequenceEqual(new[] { true }), "Save, Ring and stopping never synthesize an exit sound");
    }

    private static async Task FnSoundWorker()
    {
        var cues = new ConcurrentQueue<bool>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim(false);
        var sound = new FnLayerSound(play: active =>
        {
            cues.Enqueue(active);
            if (started.TrySetResult())
            {
                if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
                throw new IOException("simulated unavailable audio device");
            }
            return true;
        });
        using var h = new Harness(fnSound: sound);
        h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
        void Toggle() { Tap(h); h.Advance(30); Tap(h); }
        Toggle(); await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        try
        {
            Toggle(); Toggle();
            Check(h.Mode.FnActive && cues.Count == 1, "blocked device does not hold up input or subsequent switches");
            h.Mode.LeftDisconnected(); // The old queued low/high belong to the retired left session.
            Toggle(); Toggle(); Toggle();
            Check(h.Mode.FnActive && cues.Count == 1, "switches are committed while audio is busy");
        }
        finally { release.Set(); }
        await sound.WhenIdle.WaitAsync(TimeSpan.FromSeconds(2));
        Check(cues.SequenceEqual(new[] { true, true, false, true }), "stale cues discarded, failed cue never retried, later switches delivered in order");
    }

    private static void FnSoundWaves()
    {
        var assembly = typeof(FnLayerWaves).Assembly;
        foreach (var (active, file, digest, frames) in new[] {
            (true, "mode-on-complete135.wav", "DA1408D51C320D7D62E8E1FEA4038B67CF532DE37DFB9DF9EF543B29A7A01BD3", 6480),
            (false, "mode-off-minus7-complete170.wav", "3890DF8F1B035F8DB9E032938D8DA03FEE4CFDBCFE218F7EEB02D12003F361DA", 8160) })
        {
            using var stream = assembly.GetManifestResourceStream(FnLayerWaves.ResourcePrefix + file)!;
            byte[] original = new byte[stream.Length]; stream.ReadExactly(original);
            Equal(digest, Convert.ToHexString(SHA256.HashData(original)), "user-selected recording");
            byte[] played = FnLayerWaves.WaveFor(active);
            var climb = FnLayerWaves.ClimbWaveFor(active);
            int gap = 35 * 48 * 4;
            Equal(44 + 8 * frames + gap, climb.Length, "two full climb clicks and a 35ms gap");
            Check(BinaryPrimitives.ReadInt32LittleEndian(climb.AsSpan(4)) == climb.Length - 8 &&
                BinaryPrimitives.ReadInt32LittleEndian(climb.AsSpan(40)) == climb.Length - 44 &&
                climb.AsSpan(44, 4 * frames).SequenceEqual(played.AsSpan(44)) &&
                climb.AsSpan(played.Length, gap).IndexOfAnyExcept((byte)0) == -1 &&
                climb.AsSpan(played.Length + gap).SequenceEqual(played.AsSpan(44)), "valid double cue from original samples");
            Equal(44 + 4 * frames, played.Length, "full 48 kHz stereo cue");
            Check(original.AsSpan(0, 44).SequenceEqual(played.AsSpan(0, 44)), "original WAV format");
            for (int i = 44; i < original.Length; i += 2)
                if (BinaryPrimitives.ReadInt16LittleEndian(played.AsSpan(i)) != BinaryPrimitives.ReadInt16LittleEndian(original.AsSpan(i)) * 30 / 100)
                    throw new Exception("Playback must use the selected pitch, both channels and the fixed gain");
        }
        using var notice = new StreamReader(assembly.GetManifestResourceStream(FnLayerWaves.ResourcePrefix + "LICENSE-source.txt")!);
        Check(notice.ReadToEnd().Contains("Copyright (c) 2021 Hai Nguyen"), "audio license is distributed in the assembly");
    }

    private static async Task FnSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            using var h = new Harness(new() { Purpose = ModePurpose.GestureBinding });
            var vm = new SettingsViewModel(h.Store, new SettingsFileStore(path));
            vm.LeftDoubleTapAction = LeftDoubleTapAction.FnLayer;
            Tap(h);
            Check(h.Store.Current.LeftDoubleTapAction == LeftDoubleTapAction.Ring && !File.Exists(path), "choice is only a draft");
            Check(await vm.SaveAsync(), "FN saves without right-hand geometry");
            var saved = SettingsFileStore.Load(path);
            Check(saved.Warning == null && saved.Settings == h.Store.Current && saved.Settings.LeftRing.Slots == slots, "FN and Ring slots round-trip together");
            h.Advance(30); Tap(h); Check(!h.Mode.FnActive, "a tap cannot bridge the action change");
            h.Advance(30); Tap(h); Check(h.Mode.FnActive, "new complete pair enters FN");
            vm.LeftDoubleTapAction = LeftDoubleTapAction.Ring;
            Check(h.Mode.FnActive && await vm.SaveAsync() && !h.Mode.FnActive, "committing Ring returns to base");
            h.Open();
            var file = JsonNode.Parse(await File.ReadAllTextAsync(path))!.AsObject();
            file.Remove("leftDoubleTapAction");
            await File.WriteAllTextAsync(path, file.ToJsonString());
            Check(SettingsFileStore.Load(path) == (h.Store.Current, null), "missing choice preserves legacy Ring");
            file["leftDoubleTapAction"] = 99;
            await File.WriteAllTextAsync(path, file.ToJsonString());
            var invalid = SettingsFileStore.Load(path);
            Check(invalid.Warning != null && invalid.Settings == h.Store.Current, "invalid choice falls back without resetting other settings");
        }
        finally { File.Delete(path); }
    }

    private static void CustomButtons()
    {
        using var h = new Harness();
        var keys = ModeKeys.LeftButtons;
        Equal(keys.Count, keys.Select(k => (k.Kind, k.Id)).Distinct().Count(), "unique device and key pairs");
        Check(keys.Count(k => k.Kind == ModeBindingKind.Keyboard) == 123 && keys.Count(k => k.Kind == ModeBindingKind.Mouse) == 5 &&
            keys.Count(k => k.Kind == ModeBindingKind.Gamepad) == 25, "keyboard catalog, five-button mouse and the shared Xbox");
        // Local mode actions have their own single/double-tap tests and do not pulse a device.
        foreach (var key in keys.Where(k => !k.IsModeSwitch))
        {
            h.Bind(key.Kind, key.Id);
            h.Down(); h.Frame(1); h.Frame(2); h.Advance(40); h.Up(); h.Up();
            switch (key.Kind)
            {
                case ModeBindingKind.Keyboard:
                    Check(h.Keys.Edges.SequenceEqual(new[] { (key.Id, true), (key.Id, false) }), "keyboard " + key.Id);
                    break;
                case ModeBindingKind.Mouse:
                    Check(h.Mouse.Events.SequenceEqual(new[] { key.Mouse + " down", key.Mouse + " up" }), "mouse " + key.Id);
                    break;
                case ModeBindingKind.Gamepad:
                    Check(h.LeftPad.SequenceEqual(new[] { key.Gamepad, XboxGamepadState.Neutral }), "Xbox " + key.Id);
                    break;
            }
            Check(h.Keys.Edges.Count + h.Mouse.Events.Count + h.LeftPad.Count == 2 && h.PrimaryPad.Count == 0,
                "only the configured device receives edges");
            h.Keys.Edges.Clear(); h.Mouse.Events.Clear(); h.LeftPad.Clear();
        }
    }

    private static void CustomLifecycle()
    {
        using var h = new Harness();
        h.Bind(ModeBindingKind.Keyboard, "W"); h.Down(); h.Advance(40);
        h.Bind(ModeBindingKind.Mouse, "x2"); h.Frame(2); h.Up();
        Check(h.Keys.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }) && h.Mouse.Events.Count == 0,
            "a binding Save during a hold releases the original key on UP");
        Tap(h); h.Advance(20); h.Down();
        Check(h.Mode.MenuOpen && h.Mouse.Events.SequenceEqual(new[] { "X2 down", "X2 up" }),
            "fresh first tap passes through and second DOWN opens the Ring without a second mouse press");
        h.Up(); h.Aim(0); h.Down(); h.Up();
        Check(!h.Mode.MenuOpen && h.Keys.Edges.TakeLast(2).SequenceEqual(new[] { ("F13", true), ("F13", false) }),
            "confirming a slot owns the contact and releases its own output");
        Tap(h); h.Bind(ModeBindingKind.Keyboard, "Space"); h.Down(); h.Advance(301); h.Frame(2); h.Up();
        Check(!h.Mode.MenuOpen && h.Keys.Edges.TakeLast(2).SequenceEqual(new[] { ("Space", true), ("Space", false) }),
            "a new binding fences the prior tap pair and lease loss releases without replay");
        h.Bind(ModeBindingKind.Mouse, "x1"); h.Down(); h.Down(); h.Frame(3); h.Up();
        Check(h.Mouse.Events.TakeLast(4).SequenceEqual(new[] { "X1 down", "X1 up", "X1 down", "X1 up" }),
            "replacement contact and sender retirement release exactly once");
        h.LeftRun++; h.Mouse.FailButton = ModeMouseButton.X1; h.Mouse.FailOnlyDown = true;
        h.Down(); h.Frame(2); h.Up();
        Check(h.Mouse.Events.TakeLast(2).SequenceEqual(new[] { "X1 down", "X1 up" }) && h.MouseButtons.DeviceMask == 0,
            "ambiguous press is cleaned up without a replay");
        h.Mouse.FailButton = null;
        h.Down(); h.Mode.Dispose(); h.Up();
        Check(h.Mouse.Events.TakeLast(2).SequenceEqual(new[] { "X1 down", "X1 up" }) && h.MouseButtons.DeviceMask == 0,
            "stop releases an ordinary held side button");
    }

    private static void RebindToSwitch()
    {
        foreach (var target in new[] { ModeBindingKind.Driving, ModeBindingKind.Climb })
        foreach (var boundary in new[] { "up", "lease", "retire", "stop" })
        foreach (var (kind, id) in new[] { (ModeBindingKind.Keyboard, "W"), (ModeBindingKind.Mouse, "x1"), (ModeBindingKind.Gamepad, "RT") })
        {
            using var h = new Harness();
            h.Bind(kind, id);
            h.Down();
            h.Bind(target, "toggle");
            h.Frame(2);
            int Edges() => h.Keys.Edges.Count + h.Mouse.Events.Count + h.LeftPad.Count;
            Equal(1, Edges(), "save keeps the original output until release");
            switch (boundary)
            {
                case "up": h.Up(); break;
                case "lease": h.Advance(301); break;
                case "retire": h.Frame(3); break;
                case "stop": h.Mode.Dispose(); break;
            }
            Check(kind switch
            {
                ModeBindingKind.Keyboard => h.Keys.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }),
                ModeBindingKind.Mouse => h.Mouse.Events.SequenceEqual(new[] { "X1 down", "X1 up" }),
                _ => h.LeftPad.SequenceEqual(new[] { new XboxGamepadState(RightTrigger:255), default })
            }, $"{kind} to {target} must release on {boundary}");
            h.Up();
            Equal(2, Edges(), "late UP cannot repeat the release");
            if (boundary != "up") continue;
            h.Advance(350);
            Check(!h.Mode.DrivingActive && !h.Mode.ClimbActive && !h.Mode.MenuOpen, "old UP does not trigger the new binding");
            h.Bind(ModeBindingKind.Keyboard, "Space");
            h.Down(); h.Up();
            Check(h.Keys.Edges.TakeLast(2).SequenceEqual(new[] { ("Space", true), ("Space", false) }), "fresh press admitted");
        }
    }

    private static void CustomOverlap()
    {
        foreach (bool leftFirstUp in new[] { true, false })
        {
            using var h = new Harness(new(ModeBindingKind.Keyboard, "W"));
            h.Bind(ModeBindingKind.Keyboard, "W"); h.Down(); h.Right(ModeContactPhase.Down); h.Advance(40);
            if (leftFirstUp) { h.Up(); h.Right(ModeContactPhase.Up); }
            else { h.Right(ModeContactPhase.Up); h.Up(); }
            Check(h.Keys.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }), "two owners of W, either release order");
        }
        using var mouse = new Harness(new(ModeBindingKind.Mouse, "left"));
        mouse.Bind(ModeBindingKind.Mouse, "left");
        mouse.Down(); mouse.Right(ModeContactPhase.Down);
        mouse.MouseButtons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
        mouse.Advance(40); mouse.Right(ModeContactPhase.Up); mouse.Left.Retire();
        Equal(1, mouse.Mouse.Events.Count, "the touchpad still owns its drag after both phones release their bindings");
        mouse.MouseButtons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, false);
        Check(mouse.Mouse.Events.SequenceEqual(new[] { "Left down", "Left up" }), "last mouse owner releases the device");
    }

    private static async Task CustomSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var original = RuntimeSettings.Default with { LeftMoveEnabled = true, LeftFaceButton = XboxGamepadButtons.B,
                ModeControl = new() { Purpose = ModePurpose.GestureBinding }, LeftRing = new() { Slots = slots } };
            var store = new RuntimeSettingsStore(original);
            var file = new SettingsFileStore(path);
            Check(await file.SaveNowAsync(original), "create old config");
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            json.Remove("leftCustomEnabled"); json.Remove("leftCustomBinding"); json["extraField"] = 17;
            string oldBytes = json.ToJsonString(); File.WriteAllText(path, oldBytes);
            var legacy = SettingsFileStore.Load(path);
            Check(legacy.Warning == null && legacy.Settings == original && File.ReadAllText(path) == oldBytes,
                "old MOVE and face bindings load without rewriting the file");
            var vm = new SettingsViewModel(store, file) { LeftPurpose = LeftPurpose.Custom };
            Check(!vm.CanSave && vm.LeftSelectedKey == null, "first custom binding requires choosing a key");
            vm.LeftKeyGroup = "鼠标"; vm.LeftSelectedKey = vm.LeftKeyChoices.Single(k => k.Id == "x1");
            vm.LeftKeyGroup = "Xbox 360 手柄";
            Check(vm.LeftSelectedKey == null && vm.DraftSettings.LeftCustomBinding.Key == "x1", "browsing another group retains the draft");
            Check(store.Current == original && File.ReadAllText(path) == oldBytes && await vm.SaveAsync(),
                "left-only disk-first Save works with right geometry unavailable");
            var saved = SettingsFileStore.Load(path);
            Check(saved.Warning == null && saved.Settings == store.Current && saved.Settings.LeftCustomBinding.Selected?.Mouse == ModeMouseButton.X1 &&
                saved.Settings.LeftFaceButton == XboxGamepadButtons.B && saved.Settings.LeftRing == original.LeftRing &&
                saved.Settings.ModeControl == original.ModeControl, "specific key round-trips without changing other controls");
            foreach (var purpose in new[] { LeftPurpose.MOVE, LeftPurpose.Y, LeftPurpose.Custom })
            {
                vm.LeftPurpose = purpose;
                Check(await vm.SaveAsync() && SettingsFileStore.Load(path).Settings.LeftCustomBinding == saved.Settings.LeftCustomBinding,
                    "switching purpose remembers the chosen key");
            }
            var failing = new SettingsViewModel(store, new SettingsFileStore(Path.Combine(path, "failed")));
            failing.LeftKeyGroup = "Xbox 360 手柄"; failing.LeftSelectedKey = failing.LeftKeyChoices.Single(k => k.Id == "RT");
            Check(!await failing.SaveAsync() && store.Current.LeftCustomBinding.Key == "x1", "failed write cannot activate a draft");
            json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Equal(17, json["extraField"]!.GetValue<int>(), "unrelated disk fields survive");
            json["leftCustomBinding"]!["key"] = "unrecognized"; File.WriteAllText(path, json.ToJsonString());
            var damaged = SettingsFileStore.Load(path);
            Check(damaged.Warning != null && damaged.Settings.LeftPurpose == LeftPurpose.Custom && damaged.Settings.LeftCustomBinding.Selected == null &&
                damaged.Settings.LeftRing == original.LeftRing, "unknown active key stays silent and other settings survive");
        }
        finally { File.Delete(path); }
    }

    private static async Task RemovedPickerGroups()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var file = new SettingsFileStore(path);
            foreach (string id in new[] { "VolumeMute", "Home", "F13" })
            {
                var binding = new LeftButtonBinding(ModeBindingKind.Keyboard, id);
                Check(await file.SaveNowAsync(RuntimeSettings.Default with { LeftCustomEnabled = true, LeftCustomBinding = binding }),
                    "create an existing binding for " + id);
                var loaded = SettingsFileStore.Load(path);
                var store = new RuntimeSettingsStore(loaded.Settings);
                var vm = new SettingsViewModel(store, file);
                Check(loaded.Warning == null && vm.LeftDraftKeyName == binding.DisplayName && !vm.HasUnsavedChanges &&
                    vm.LeftKeyGroup == "键盘 · 字母" && vm.LeftSelectedKey == null, "open a visible group and preserve " + id);
                vm.LeftKeyGroup = "键盘 · " + binding.Selected!.Group;
                vm.LeftSelectedKey = binding.Selected;
                Check(vm.LeftKeyGroup == "键盘 · 字母" && vm.LeftSelectedKey == null, "a removed group cannot be selected");
                vm.LeftDoubleTapInterval.Text = "300";
                Check(await vm.SaveAsync() && SettingsFileStore.Load(path).Settings.LeftCustomBinding == binding,
                    "an unrelated Save preserves the original key");
                vm.LeftSelectedKey = vm.LeftKeyChoices.Single(k => k.Id == "W");
                Check(await vm.SaveAsync() && SettingsFileStore.Load(path).Settings.LeftCustomBinding.Key == "W",
                    "explicit replacement persists");
            }
        }
        finally { File.Delete(path); }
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
        Check(h.Mode.MenuObservation!.Value.Snapshot.IsLeftRing == false, "right opening presents the Mode ring");
        h.Down(); h.Up();
        Check(ReferenceEquals(right, h.Mode.MenuSnapshot?.Placement), "left cannot confirm right menu");
        h.Right(ModeContactPhase.Down); h.Right(ModeContactPhase.Up);
        h.Open();
        var left = h.Mode.MenuSnapshot!.Placement;
        Check(h.Mode.MenuObservation!.Value.Snapshot.IsLeftRing, "left opening presents the smoky lens ring");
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

    private static void SetMoveOutput(Harness h, LeftMoveOutputMode mode) =>
        h.Store.Publish(h.Store.Current with { LeftMoveOutput = mode });

    private static void MoveDirectionSource()
    {
        using var h = new Harness(move: true);
        h.Cursor.Scale = 2;
        h.Down();
        h.SubmittedDisplacement.X += 10; h.Advance(20);
        h.Store.Publish(h.Store.Current with { LeftMoveSource = LeftMoveDirectionSource.SystemCursor });
        h.Cursor.X = -120; h.Advance(20);
        Equal(10d, h.Left.MoveView!.OffsetX, "source change during relative hold keeps its original reference");
        h.Up(); h.Advance(20);
        Equal(short.MaxValue, h.PrimaryPad.Last().LeftThumbX, "source change preserves the locked output");

        h.Down();
        h.SubmittedDisplacement.Y += 500;
        h.Cursor.X -= 2; h.Advance(20);
        Equal((-2d, 0d), (h.Left.MoveView!.OffsetX, h.Left.MoveView.OffsetY), "two screen pixels at 200% DPI");
        Equal(short.MaxValue, h.PrimaryPad.Last().LeftThumbX, "pinned or neutral cursor preserves the previous lock");
        h.Cursor.X--; h.Cursor.Y -= 4; h.Advance(20);
        var diagonal = new XboxGamepadState(LeftThumbX: -19661, LeftThumbY: 26214);
        Equal(diagonal, h.PrimaryPad.Last(), "full normalized cursor direction from a negative desktop coordinate");
        h.Cursor.X += 3; h.Cursor.Y += 4; h.Advance(20);
        Equal(default(XboxGamepadState), h.PrimaryPad.Last(), "back at the opening cursor while held");
        h.Up();
        Equal(diagonal, h.PrimaryPad.Last(), "release at the anchor locks the last valid direction");
        h.Down(); h.Up();
        Equal(default(XboxGamepadState), h.PrimaryPad.Last(), "stationary tap stops");

        SetMoveOutput(h, LeftMoveOutputMode.KeyboardWasd);
        h.Down(); h.Cursor.X -= 3; h.Up();
        Equal(("A", true), h.Keys.Edges.Last(), "the final cursor position on UP also selects WASD");
        h.Down(); h.Cursor.Failed = true; h.Advance(20);
        Check(h.Left.MoveView == null && h.Keys.Edges.Last() == ("A", false), "cursor read failure releases the key");
    }

    private static void WasdSteering()
    {
        using var h = new Harness(move: true);
        SetMoveOutput(h, LeftMoveOutputMode.KeyboardWasd);
        h.Down();
        void Aim(int x, int y) { h.SubmittedDisplacement = (x, y); h.Advance(20); }
        string Held() => string.Concat(h.Keys.Edges.GroupBy(edge => edge.Key)
            .Where(group => group.Last().Down).Select(group => group.Key).Order());
        Aim(0, -2); Equal("", Held(), "inclusive two-count neutral");
        foreach (var (x, y, keys) in new[] {
            (0, -20, "W"), (8, -20, "W"), (9, -20, "DW"), (20, -20, "DW"),
            (20, 0, "D"), (20, 20, "DS"), (0, 20, "S"), (-20, 20, "AS"),
            (-20, 0, "A"), (-20, -20, "AW") })
        {
            Aim(x, y); Equal(keys, Held(), $"keyboard direction at {x},{y}");
        }
        int before = h.Keys.Edges.Count;
        Aim(20, -20); Aim(21, -22);
        Check(h.Keys.Edges.Skip(before).SequenceEqual(new[] { ("A", false), ("D", true) }),
            "re-steering releases the old side first, keeps W held, and de-duplicates one sector");
        Aim(0, 0); Equal("", Held(), "return to center temporarily releases the selected directions");
        h.Up(); h.Frame(0); Equal("DW", Held(), "UP locks the last selected diagonal");
        h.Advance(40); h.Down(); h.Advance(30); Equal("DW", Held(), "neutral DOWN keeps the lock");
        h.Up(); Equal("", Held(), "neutral UP stops immediately");
        h.Advance(30); h.Down(); h.Up();
        Check(h.Mode.MenuOpen && h.PrimaryPad.Count == 0 && h.LeftPad.Count == 0, "second neutral UP opens the Ring without Xbox output");
    }

    private static void WasdOwnership()
    {
        foreach (bool rightFirst in new[] { false, true })
        foreach (bool rightFirstUp in new[] { false, true })
        {
            using var h = new Harness(new(ModeBindingKind.Keyboard, "W"), move: true);
            SetMoveOutput(h, LeftMoveOutputMode.KeyboardWasd);
            if (rightFirst) h.Right(ModeContactPhase.Down);
            h.Down(); h.SubmittedDisplacement = (0, -20); h.Up();
            if (!rightFirst) h.Right(ModeContactPhase.Down);
            h.Advance(35);
            if (rightFirstUp) { h.Right(ModeContactPhase.Up); h.Left.Retire(); }
            else { h.Left.Retire(); h.Right(ModeContactPhase.Up); }
            Check(h.Keys.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }),
                "one physical W until the final owner releases, including left disconnect");
        }
        using var failed = new Harness(new(ModeBindingKind.Keyboard, "W"), move: true);
        SetMoveOutput(failed, LeftMoveOutputMode.KeyboardWasd);
        failed.Down(); failed.SubmittedDisplacement.Y -= 20; failed.Advance(20);
        failed.Right(ModeContactPhase.Down); failed.Keys.FailPress = "D";
        failed.SubmittedDisplacement.X += 20; failed.Advance(20); failed.Frame(2); failed.Up();
        Check(failed.Left.MoveView == null && !failed.Mode.Held &&
            failed.Keys.Edges.SequenceEqual(new[] { ("W", true), ("D", true), ("W", false), ("D", false) }),
            "ambiguous diagonal failure withdraws both keys, cancels all their owners and never replays on UP");
        failed.Down(); failed.SubmittedDisplacement.Y -= 20; failed.Up();
        Equal(("W", true), failed.Keys.Edges.Last(), "a fresh MOVE can use a recovered keyboard");

        using var rightLoss = new Harness(new(ModeBindingKind.Keyboard, "Q"), move: true);
        SetMoveOutput(rightLoss, LeftMoveOutputMode.KeyboardWasd);
        rightLoss.Down(); rightLoss.SubmittedDisplacement.Y -= 20; rightLoss.Advance(20);
        rightLoss.Keys.FailPress = "Q"; rightLoss.Right(ModeContactPhase.Down);
        rightLoss.SubmittedDisplacement.X += 60; rightLoss.Up();
        Check(rightLoss.Left.MoveView == null && rightLoss.Keys.Edges.Count(edge => edge.Down) == 2 &&
            rightLoss.Keys.Edges.Contains(("W", false)), "a failure on the other hand cannot re-arm MOVE on the old contact");

        // The settings thread can close the shared device just before a new MOVE begins.
        using var restart = new Harness(new(ModeBindingKind.Keyboard, "Q"), move: true);
        var move = new LeftMove(restart.Cursor, () => restart.SubmittedDisplacement, _ => false, restart.Mode);
        move.Begin(restart.Now, LeftMoveOutputMode.KeyboardWasd, restart.Store.Current.LeftMoveSource, restart.Store.Current.LeftMoveAppearance);
        restart.SubmittedDisplacement.Y -= 20; move.Finish(restart.Now);
        restart.Keys.FailPress = "Q"; restart.Right(ModeContactPhase.Down);
        move.Begin(restart.Now, LeftMoveOutputMode.KeyboardWasd, restart.Store.Current.LeftMoveSource, restart.Store.Current.LeftMoveAppearance);
        restart.SubmittedDisplacement.Y -= 20; move.Finish(restart.Now);
        Equal(2, restart.Keys.Edges.Count(edge => edge == ("W", true)), "a fresh selection of the same direction reaches the new device");
        move.Clear();
    }

    private static void MoveOutputLifecycle()
    {
        using var h = new Harness(move: true);
        h.Down(); h.SubmittedDisplacement.Y -= 20; h.Up();
        SetMoveOutput(h, LeftMoveOutputMode.KeyboardWasd); h.Advance(10);
        Check(h.PrimaryPad.Last() == default && h.Keys.Edges.IsEmpty, "switching a locked stick withdraws only the old output");
        h.Down(); h.SubmittedDisplacement.Y -= 20; h.Advance(20);
        SetMoveOutput(h, LeftMoveOutputMode.XboxLeftStick);
        h.Frame(2); h.SubmittedDisplacement.X += 20; h.Up();
        Check(h.Left.MoveView == null && h.Keys.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }) &&
            h.PrimaryPad.Count == 2 && !h.Mode.MenuOpen, "a mid-contact switch cancels old HELD and UP without sending to the new device");

        SetMoveOutput(h, LeftMoveOutputMode.KeyboardWasd);
        h.Down(); h.SubmittedDisplacement.X -= 20; h.Up();
        h.Store.Publish(h.Store.Current with { LeftDoubleTapIntervalMs = 300 }); h.Advance(20);
        Equal(("A", true), h.Keys.Edges.Last(), "unrelated Save preserves locked walking");
        h.Advance(2100); Equal(("A", false), h.Keys.Edges.Last(), "lost idle presence releases locked movement");
        h.Down(); h.SubmittedDisplacement.Y += 20; h.Advance(20); h.Advance(400); h.Up();
        Equal(("S", false), h.Keys.Edges.Last(), "expired contact releases movement and late UP cannot re-lock it");
        h.Down(); h.SubmittedDisplacement.Y -= 20; h.Up();
        h.Store.Publish(h.Store.Current with { LeftMoveEnabled = false }); h.Advance(10);
        Equal(("W", false), h.Keys.Edges.Last(), "changing purpose releases the keyboard lock");
    }

    private static void MoveAppearanceSnapshot()
    {
        foreach (var output in Enum.GetValues<LeftMoveOutputMode>())
        {
            using var h = new Harness(move: true);
            SetMoveOutput(h, output);
            h.Down();
            var opening = h.Left.MoveView!.Contact;
            h.SubmittedDisplacement.Y -= 20; h.Advance(20);
            h.Store.Publish(h.Store.Current with { LeftMoveAppearance = LeftMoveAppearance.SectorCompass });
            h.Advance(20);
            Check(h.Left.MoveView?.Contact == opening && opening.Appearance == LeftMoveAppearance.SmokyCone &&
                opening.OutputMode == output, "an open MOVE keeps its selected design and output");
            h.Up();
            h.Store.Publish(h.Store.Current with { LeftMoveAppearance = LeftMoveAppearance.AuroraHelm });
            h.Advance(20);
            Check(output == LeftMoveOutputMode.KeyboardWasd ? h.Keys.Edges.SequenceEqual(new[] { ("W", true) })
                : h.PrimaryPad.Last().LeftThumbY == short.MaxValue, "an appearance-only Save preserves the latched direction");
            h.Down();
            Equal(LeftMoveAppearance.AuroraHelm, h.Left.MoveView!.Contact.Appearance, "next DOWN reads the latest appearance");
            h.Up();
        }
    }

    private static async Task MoveOutputSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var original = RuntimeSettings.Default with { LeftMoveEnabled = true, LeftDoubleTapIntervalMs = 300,
                ModeControl = new() { Purpose = ModePurpose.GestureBinding }, LeftRing = new() { Slots = slots } };
            var file = new SettingsFileStore(path);
            Check(await file.SaveNowAsync(original), "seed old file");
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            json.Remove("leftMoveOutput"); json.Remove("leftMoveSource"); json.Remove("leftMoveAppearance"); json["futureSetting"] = 17;
            string bytes = json.ToJsonString(); File.WriteAllText(path, bytes);
            var legacy = SettingsFileStore.Load(path);
            Check(legacy.Settings == original && legacy.Warning == null && File.ReadAllText(path) == bytes,
                "the missing field preserves MOVE, 300 ms and the shared menu without rewriting");
            var store = new RuntimeSettingsStore(legacy.Settings);
            var vm = new SettingsViewModel(store, file) { LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd };
            Check(store.Current == original && await vm.SaveAsync(), "MOVE-only edit is disk-first even with the right phone offline");
            var expected = original with { LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd };
            Check(store.Current == expected && store.Current.LeftPurposeName == "MOVE · 键盘 WASD" &&
                SettingsFileStore.Load(path).Settings == expected &&
                JsonNode.Parse(File.ReadAllText(path))!["futureSetting"]!.GetValue<int>() == 17, "selection survives reload and preserves other fields");
            vm.LeftMoveSource = LeftMoveDirectionSource.SystemCursor;
            Check(store.Current == expected && await vm.SaveAsync(), "source-only Save works with the right phone offline");
            expected = expected with { LeftMoveSource = LeftMoveDirectionSource.SystemCursor };
            Check(store.Current == expected && SettingsFileStore.Load(path).Settings == expected, "MOVE source round-trips independently of Ring navigation and WASD output");
            foreach (var appearance in new[] { LeftMoveAppearance.SectorCompass, LeftMoveAppearance.AuroraHelm, LeftMoveAppearance.SmokyCone })
            {
                vm.LeftMoveAppearance = appearance;
                Check(store.Current == expected && await vm.SaveAsync(), "appearance-only draft saves without a connected right phone");
                expected = expected with { LeftMoveAppearance = appearance };
                Check(store.Current == expected && SettingsFileStore.Load(path).Settings == expected, "appearance survives reload");
            }
            var failing = new SettingsViewModel(store, new SettingsFileStore(Path.Combine(path, "invalid"))) {
                LeftMoveOutput = LeftMoveOutputMode.XboxLeftStick, LeftMoveSource = LeftMoveDirectionSource.RelativeMotion,
                LeftMoveAppearance = LeftMoveAppearance.AuroraHelm };
            Check(!await failing.SaveAsync() && store.Current == expected, "failed Save leaves the committed output in force");
            foreach (JsonNode? invalid in new JsonNode?[] { 19, "W", new JsonObject(), null })
            {
                json["leftMoveOutput"] = invalid; File.WriteAllText(path, json.ToJsonString());
                var result = SettingsFileStore.Load(path);
                Check(result.Warning != null && result.Settings == original, "an invalid output falls back to stick without resetting other fields");
                json.Remove("leftMoveOutput");
                json["leftMoveSource"] = invalid?.DeepClone(); File.WriteAllText(path, json.ToJsonString());
                result = SettingsFileStore.Load(path);
                Check(result.Warning != null && result.Settings == original, "an invalid source falls back to relative motion without resetting other fields");
                json.Remove("leftMoveSource");
                json["leftMoveAppearance"] = invalid?.DeepClone(); File.WriteAllText(path, json.ToJsonString());
                result = SettingsFileStore.Load(path);
                Check(result.Warning != null && result.Settings == original, "an invalid design falls back to 13 independently");
                json.Remove("leftMoveAppearance");
            }
        }
        finally { File.Delete(path); }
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
            json.Remove("leftCustomBinding");
            json.Remove("leftCustomEnabled");
            json.Remove("leftRing");
            json.Remove("leftMoveDoubleTapIntervalMs");
            json["otherSetting"] = 19; File.WriteAllText(path,json.ToJsonString());
            var loaded = SettingsFileStore.Load(path);
            Check(loaded.Warning is null && loaded.Settings == legacy, "older MOVE file retains all settings");
            var store = new RuntimeSettingsStore(loaded.Settings);
            var vm = new SettingsViewModel(store, file);
            Check(vm.LeftPurposes.SequenceEqual(new[] { LeftPurpose.A, LeftPurpose.B, LeftPurpose.X, LeftPurpose.Y, LeftPurpose.MOVE, LeftPurpose.Custom }),
                "the chooser preserves all old controls and adds custom buttons");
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
