using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class GamepadSessionTests
{
    public static readonly (string Name, Func<Task> Run)[] Cases =
    [
        ("gamepad shared left and right phones on loopback", SharedPhones),
        ("left keyboard, side button and trigger on the unified Receiver loopback", SharedCustomPhones),
        Sync("left contact ordering, retirement and lease", LeftLifecycle),
        Sync("MOVE anchor, steering, lock, stop and cancellation", LeftMoveLifecycle),
        ("gamepad left face disk-first settings round trip", LeftSettings),
        Sync("authority before admission and source correlation", Authority),
        Sync("Neutral/B/Y/A full replacements", Replacements),
        Sync("climb directions, slide takeover, late refreshes and disconnect", ClimbDirections),
        Sync("duplicate ignored without lease renewal", Duplicate),
        Sync("stale/out of order do not renew lease", Stale),
        Sync("uint32 wrap and ambiguous half range", Wrap),
        Sync("lease exact 300ms and expired replay rejection", Lease),
        Sync("valid held refresh extends lease", Refresh),
        Sync("sender change neutral/reset", SenderChange),
        Sync("presence disconnect neutral preserves sequence", Disconnect),
        Sync("same-run source change neutral preserves sequence", SourceChange),
        Sync("Stop neutral/idempotent/reject later input", Stop),
        Sync("output exception isolated", Failure),
        ("gamepad idle socket independent lease maintenance", IdleLease),
        ("gamepad real UDP held refresh above one second", HeldRefresh),
        ("gamepad transport malformed and Touch counters isolated", Transport),
        ("gamepad UDP output failure preserves mouse", RuntimeFailure),
        ("gamepad UDP Stop/Safe Restart neutral and new authority", RuntimeRestart)
    ];
    private static (string, Func<Task>) Sync(string name, Action action) =>
        ("gamepad session " + name, () => { action(); return Task.CompletedTask; });
    private static long T(double ms) => (long)(ms * Stopwatch.Frequency / 1000);
    private static readonly IPAddress Ip = IPAddress.Loopback;
    private static readonly XboxGamepadState B = new(XboxGamepadButtons.B), Y = new(XboxGamepadButtons.Y), A = new(XboxGamepadButtons.A);
    private sealed class Fixture
    {
        public readonly List<XboxGamepadState> Output = [];
        public readonly List<string> Log = [];
        public readonly GamepadSessionProcessor Processor;
        public Fixture(bool connected = true)
        {
            Processor = new(s => { Output.Add(s); return true; }, Log.Add);
            if (connected) Processor.UpdatePresence(new(1, 0, true, Ip.ToString()));
        }
        public bool Send(uint seq, XboxGamepadState state, double ms, ulong run = 1, IPAddress? ip = null) =>
            Processor.Process(new(run, seq, state), ip ?? Ip, T(ms));
    }
    private static void ClimbDirections()
    {
        var f = new Fixture();
        var p = f.Processor;
        f.Send(1, B, 0);
        p.SetClimbLayer(true);
        f.Send(2, Y, 1);
        Check(p.State == default, "held B cannot turn into climb even on slide takeover");
        f.Send(3, default, 2);
        f.Send(4, B, 3);
        Equal(new XboxGamepadState(LeftThumbX:short.MaxValue), p.State, "right");
        f.Send(5, Y, 4);
        Equal(new XboxGamepadState(LeftThumbY:short.MaxValue), p.State, "forward clears X");
        f.Send(6, default, 5);
        f.Send(7, A, 6);
        Equal(new XboxGamepadState(LeftThumbY:short.MinValue), p.State, "back without A");
        p.SetClimbLayer(false);
        f.Send(8, A, 7);
        Check(p.State == default, "exit blocks late refresh");
        f.Send(9, default, 8);
        f.Send(10, A, 9);
        Equal(A, p.State, "fresh base A");
        f.Send(11, default, 10);
        p.SetClimbLayer(true);
        f.Send(12, B, 11);
        p.UpdatePresence(new(1,0,false,Ip.ToString()));
        p.SetClimbLayer(false);
        p.UpdatePresence(new(1,0,true,Ip.ToString()));
        f.Send(13, B, 12);
        Check(p.State == default, "same-run reconnect does not resurrect right as B");
        f.Send(14, default, 13);
        f.Send(15, B, 14);
        Equal(B, p.State, "fresh B restored");
    }
    private static void Authority()
    {
        var f = new Fixture(false); Check(!f.Send(0, B, 0), "type5 cannot establish run");
        f.Processor.UpdatePresence(new(1, 0, true, Ip.ToString()));
        Check(!f.Send(0, B, 0, 2), "other run rejected");
        Check(!f.Send(0, B, 0, ip: IPAddress.Parse("127.0.0.2")), "different source rejected");
        Check(f.Send(0, B, 0), "current sender accepted"); Equal(3L, f.Processor.Stats.Rejected, "authority rejections");
    }
    private static void Replacements()
    {
        var f = new Fixture(); f.Send(0, default, 0); f.Send(1, B, 1); f.Send(2, Y, 2); f.Send(3, A, 3); f.Send(4, default, 4);
        Check(f.Output.SequenceEqual(new[] {B, Y, A, XboxGamepadState.Neutral}), "one complete report per changed state");
    }
    private static void Duplicate()
    {
        var f = new Fixture(); f.Send(7, B, 0); Check(!f.Send(7, Y, 299), "same sequence even changed payload ignored");
        Equal(1, f.Output.Count, "no duplicate output"); f.Processor.CheckLease(T(300));
        Equal(XboxGamepadState.Neutral, f.Output.Last(), "duplicate did not renew");
    }
    private static void Stale()
    {
        var f = new Fixture(); f.Send(10, B, 0); f.Send(12, Y, 10);
        Check(!f.Send(11, B, 200) && !f.Send(9, A, 300), "reordered/old ignored");
        f.Processor.CheckLease(T(310)); Equal(default, f.Processor.State, "stale did not renew");
        Equal(2L, f.Processor.Stats.Stale, "stale counter independent");
    }
    private static void Wrap()
    {
        var f = new Fixture(); Check(f.Send(uint.MaxValue - 1, B, 0), "high baseline");
        Check(f.Send(uint.MaxValue, Y, 1) && f.Send(0, A, 2) && f.Send(1, B, 3), "wrap forward");
        Check(!f.Send(uint.MaxValue, Y, 4), "prewrap stale");
        Check(!f.Send(0x80000001, Y, 5), "half range rejected");
    }
    private static void Lease()
    {
        var f = new Fixture(); f.Send(5, B, 0); f.Processor.CheckLease(T(299.99)); Equal(B, f.Processor.State, "not early");
        f.Processor.CheckLease(T(300)); Equal(default, f.Processor.State, "deadline neutral");
        Check(!f.Send(5, B, 301) && !f.Send(4, Y, 302), "expired watermark retained");
        f.Processor.CheckLease(T(1000)); Equal(1L, f.Processor.Stats.LeaseExpirations, "once per lease");
        Check(f.Log.Any(l => l.StartsWith("gamepad_lease_expired")), "expiry logged");
    }
    private static void Refresh()
    {
        var f = new Fixture(); f.Send(0, B, 0); f.Send(1, B, 100); f.Send(2, B, 200);
        f.Processor.CheckLease(T(499)); Equal(B, f.Processor.State, "new sequences extend");
        Equal(1, f.Output.Count, "unchanged state does not duplicate HID output");
        f.Processor.CheckLease(T(500)); Equal(default, f.Processor.State, "expires from latest refresh");
    }
    private static void SenderChange()
    {
        var f = new Fixture(); f.Send(999, B, 0); f.Processor.UpdatePresence(new(2, 0, true, Ip.ToString()));
        Equal(default, f.Processor.State, "old neutral immediately"); Check(!f.Send(1000, B, 1), "old owner rejected");
        Check(f.Send(0, Y, 2, 2), "new sequence zero baseline");
    }
    private static void Disconnect()
    {
        var f = new Fixture(); f.Send(99, B, 0); f.Processor.UpdatePresence(new(1, 0, false, Ip.ToString()));
        Equal(default, f.Processor.State, "disconnect neutral"); Check(!f.Send(100, B, 1), "disconnected cannot reacquire with type5");
        f.Processor.UpdatePresence(new(1, 0, true, Ip.ToString()));
        Check(!f.Send(99, B, 2) && f.Send(100, Y, 3), "reconnect keeps watermark");
    }
    private static void SourceChange()
    {
        var f = new Fixture(); f.Send(10, B, 0); var ip = IPAddress.Parse("127.0.0.2");
        f.Processor.UpdatePresence(new(1, 0, true, ip.ToString()));
        Equal(default, f.Processor.State, "source transition clears held state");
        Check(!f.Send(11, B, 1), "prior source rejected");
        Check(!f.Send(10, B, 2, ip: ip) && f.Send(11, Y, 3, ip: ip), "new source keeps serial watermark");
    }
    private static void Stop()
    {
        var f = new Fixture(); f.Send(0, Y, 0); f.Processor.Stop(); f.Processor.Stop();
        Check(f.Output.SequenceEqual(new[] {Y, XboxGamepadState.Neutral}), "one release");
        Check(!f.Send(1, A, 1), "stopped rejects");
    }
    private static void Failure()
    {
        var processor = new GamepadSessionProcessor(_ => throw new IOException("injected"));
        processor.UpdatePresence(new(1, 0, true, Ip.ToString()));
        Check(!processor.Process(new(1, 0, B), Ip, 0), "exception contained");
        Check(!processor.Process(new(1, 1, Y), Ip, 1), "failed processor unavailable"); processor.Stop();
    }
    private static async Task IdleLease()
    {
        var state = XboxGamepadState.Neutral;
        var processor = new GamepadSessionProcessor(s => { state = s; return true; });
        using var receiver = new UdpReceiver(new(Ip, 0), TextWriter.Null, gamepad: processor);
        using var cancel = new CancellationTokenSource(); var run = receiver.RunAsync(cancel.Token);
        using var sender = new UdpClient();
        try
        {
            await sender.SendAsync(PresenceTests.Heartbeat(1), receiver.LocalEndpoint);
            await sender.SendAsync(GamepadPacketTests.Encode(1, 0, B), receiver.LocalEndpoint);
            await RuntimeTests.Until(() => processor.Stats.Accepted == 1);
            var time = Stopwatch.StartNew();
            await RuntimeTests.Until(() => processor.Stats.LeaseExpirations == 1);
            Check(time.ElapsedMilliseconds < 1000 && state == default, "idle timer releases without another UDP datagram");
            Check(receiver.Presence.Connected, "lease independent of 2-second presence");
        }
        finally { cancel.Cancel(); await run; }
    }
    private static async Task HeldRefresh()
    {
        var processor = new GamepadSessionProcessor(_ => true);
        using var receiver = new UdpReceiver(new(Ip, 0), TextWriter.Null, gamepad: processor);
        using var cancel = new CancellationTokenSource(); var run = receiver.RunAsync(cancel.Token);
        using var sender = new UdpClient();
        try
        {
            await sender.SendAsync(PresenceTests.Heartbeat(1), receiver.LocalEndpoint);
            for (uint seq = 0; seq < 13; seq++) {
                await sender.SendAsync(GamepadPacketTests.Encode(1, seq, Y), receiver.LocalEndpoint);
                await Task.Delay(100);
                Equal(Y, processor.State, "continuous held refresh");
            }
            Equal(0L, processor.Stats.LeaseExpirations, "no false lease");
        }
        finally { cancel.Cancel(); await run; }
        Equal(default, processor.State, "stop releases held state");
    }
    private static Task Transport()
    {
        var f = new Fixture(false); using var r = new UdpReceiver(new(Ip, 0), TextWriter.Null, gamepad: f.Processor);
        var remote = new IPEndPoint(Ip, 55555);
        r.ProcessDatagram(GamepadPacketTests.Encode(1, 0, B), remote, T(0));
        Equal(0L, f.Processor.Stats.Accepted, "type5 cannot admit run");
        r.ProcessDatagram(PresenceTests.Heartbeat(1), remote, T(1));
        r.ProcessDatagram(GamepadPacketTests.Encode(1, 0, B), remote, T(2));
        r.ProcessDatagram(GamepadPacketTests.Encode(1, 0, B), remote, T(3));
        r.ProcessDatagram(GamepadPacketTests.Encode(1, 1, Y)[..25], remote, T(4));
        Equal(1L, r.Statistics.InvalidPackets, "bad GP counted invalid");
        Equal(0L, r.Statistics.DuplicatePackets, "GP duplicates do not touch Touch counters");
        Equal(0L, r.Statistics.AcceptedPackets, "GP no Touch samples");
        r.ProcessDatagram(PresenceTests.Touch(1, TouchEventType.Down, 0, 1, 100), remote, T(5));
        Equal(0U, r.Statistics.LastSequence!.Value, "Touch baseline independent");
        r.CheckTimeouts(T(2005)); Equal(default, f.Processor.State, "presence disconnect neutral");
        Check(!r.Presence.Connected, "gamepad cannot renew presence");
        return Task.CompletedTask;
    }
    private sealed class Native : IVirtualHidGamepad
    {
        public string DeviceIdentity => "fake-transport";
        public readonly List<XboxGamepadState> States = [];
        public bool Fail;
        public int Disposals;
        public void SetState(XboxGamepadState state) { lock (States) States.Add(state); if (Fail) throw new IOException("gamepad transport failure"); }
        public void Dispose() { Disposals++; }
    }
    internal static byte[] Left(ulong run, uint sequence, uint contact, byte phase)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)2); writer.Write((byte)11); writer.Write(run);
        writer.Write(sequence); writer.Write(contact); writer.Write(phase);
        return stream.ToArray();
    }

    private static void LeftLifecycle()
    {
        var reports = new List<XboxGamepadState>();
        var settings = RuntimeSettings.Default with { LeftFaceButton = XboxGamepadButtons.B };
        var session = new LeftHandSession(() => settings, s => { reports.Add(s); return true; }, () => default);
        bool Send(ulong run, uint seq, uint contact, byte phase, int ms) =>
            session.Receive(Left(run, seq, contact, phase), Ip, T(ms));
        Check(!session.Receive(new byte[18], Ip, 0) && !Send(2, 0, 1, 5, 0), "reject malformed");
        Send(2, uint.MaxValue, 1, 1, 0);
        Send(2, 0, 1, 2, 90);
        Send(2, 0, 1, 2, 380);
        session.CheckTimeout(T(391));
        Send(2, 1, 1, 2, 400); // A late refresh cannot re-press an expired hold.
        Send(2, 2, 2, 1, 410);
        Send(3, 0, 0, 0, 420);
        Send(2, 3, 3, 1, 430); // Retired run.
        Send(3, 1, 1, 1, 440);
        Send(3, 2, 1, 3, 450);
        Send(3, 3, 2, 1, 460);
        Check(!session.Connected && reports.SequenceEqual(new[] { B, default, B, default, B, default }),
            "lease, run replacement and departure release exactly their contributions");
    }

    private static async Task LeftSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new RuntimeSettingsStore();
            var vm = new SettingsViewModel(store, new SettingsFileStore(path));
            foreach (var purpose in vm.LeftPurposes)
            {
                var previous = store.Current.LeftPurpose;
                vm.LeftPurpose = purpose;
                if (purpose == LeftPurpose.Custom) vm.LeftSelectedKey = vm.LeftKeyChoices.First(key => key.Id == "W");
                Equal(previous, store.Current.LeftPurpose, "draft isolated");
                Check(await vm.SaveAsync(), "explicit save");
                Equal(purpose, SettingsFileStore.Load(path).Settings.LeftPurpose, "reload binding");
            }
        }
        finally { File.Delete(path); }
    }

    internal sealed class MoveCursor : IModeMenuCursor
    {
        public volatile int X, Y;
        public bool Failed;
        public double Scale = 1;
        private System.Windows.Point Position => Failed ? throw new IOException("cursor unavailable") : new(X, Y);
        public MenuPlacement Capture(int size)
        {
            var position = Position;
            return MenuPlacement.Create(new(0, 0, 1920, 1080, Scale), position.X, position.Y, size);
        }
        public System.Windows.Point Read(MenuPlacement placement) => Position;
    }

    private static void LeftMoveLifecycle()
    {
        var cursor = new MoveCursor { X = 100, Y = 100 };
        var settings = RuntimeSettings.Default with { LeftMoveEnabled = true, LeftFaceButton = XboxGamepadButtons.A };
        XboxGamepadState state = default;
        (long X, long Y) submitted = (7000, -1100);
        var session = new LeftHandSession(() => settings, s => { state = s; return true; }, () => submitted, cursor);
        uint sequence = 0, contact = 0;
        void Frame(byte phase, int ms) => session.Receive(Left(1, ++sequence, phase == 1 ? ++contact : contact, phase), Ip, T(ms));
        Frame(1, 0);
        submitted.X += 2; session.CheckTimeout(T(18));
        Equal(default(XboxGamepadState), state, "inclusive two-count neutral");
        submitted.X += 2; submitted.Y -= 3; session.CheckTimeout(T(38));
        Equal(new XboxGamepadState(LeftThumbX:26214, LeftThumbY:19660), state, "normalized diagonal, Windows y inverted");
        var view = session.MoveView!;
        Equal((4d, -3d), (view.OffsetX, view.OffsetY), "knob follows relative output with cursor fixed");
        Equal((100d, 100d), (view.Placement.CenterX, view.Placement.CenterY), "overlay anchor remains at opening cursor");
        submitted.X -= 4; submitted.Y += 3; session.CheckTimeout(T(59));
        Equal(default(XboxGamepadState), state, "return to center while held");
        Frame(4, 70); Frame(0, 71);
        Check(state.LeftThumbX == 26214 && session.MoveView == null, "last direction locked after UP and idle");
        cursor.X = 400; Frame(1, 80);
        Check(state.LeftThumbX == 26214 && session.MoveView!.Placement.CenterX == 400, "new anchor preserves old lock until selection");
        cursor.X = 900; session.CheckTimeout(T(97));
        Check(session.MoveView!.OffsetX == 0 && state.LeftThumbX == 26214, "cursor warp alone cannot select");
        submitted.X -= 20; Frame(4, 98);
        Equal(short.MinValue, state.LeftThumbX, "final UP samples redirection");
        Frame(1, 99); Frame(4, 100);
        Equal(default(XboxGamepadState), state, "tap stops on UP");
        Frame(1, 110); submitted.Y -= 20; Frame(4, 115); session.CheckTimeout(T(2120));
        Equal(default(XboxGamepadState), state, "lost idle presence clears locked movement");
        Frame(1, 2140); submitted.Y -= 20; session.CheckTimeout(T(2160)); Frame(0, 2170);
        Equal(default(XboxGamepadState), state, "unconfirmed release cannot lock");
        Frame(1, 2200); submitted.Y -= 20; session.CheckTimeout(T(2220)); session.CheckTimeout(T(2501)); Frame(4, 2510);
        Equal(default(XboxGamepadState), state, "expired lease and late UP cannot lock");
        Frame(1, 2520); submitted.X += 8; Frame(4, 2530); settings = settings with { LeftMoveEnabled = false }; session.CheckTimeout(T(2540));
        Equal(default(XboxGamepadState), state, "switching away clears the lock");
        settings = settings with { LeftMoveEnabled = true }; Frame(1, 2550); submitted.X += 9; session.CheckTimeout(T(2570));
        cursor.Failed = true; Frame(4, 2580);
        Check(state == default && session.MoveView == null, "cursor fault clears output and overlay");
        cursor.Failed = false; Frame(1, 2600); submitted.Y -= 15;
        var contactView = session.MoveView!;
        Frame(4, 2610); contactView.Contact.PresentationFailed = true; session.CheckTimeout(T(2620));
        Equal(default(XboxGamepadState), state, "presentation fault also clears a just-locked contact");
    }

    private static async Task SharedPhones()
    {
        var native = new Native();
        var mouse = new VirtualHidTests.FakeNative();
        var settings = new RuntimeSettingsStore();
        int devices = 0;
        var runtime = new ReceiverRuntime(settings, TextWriter.Null, MouseBackend.VirtualHid, new(Ip, 0),
            () => new LibVirtualHidMouseOutput(mouse), gamepadFactory: () =>
            { devices++; return new LibVirtualHidXboxGamepad(native); });
        using var left = new UdpClient();
        using var right = new UdpClient();
        async Task Expect(XboxGamepadState state) => await RuntimeTests.Until(() =>
        { lock (native.States) return native.States.Count > 0 && native.States[^1] == state; });
        try
        {
            await runtime.StartAsync();
            var endpoint = runtime.LocalEndpoint!;
            await right.SendAsync(PresenceTests.Heartbeat(8), endpoint);
            await RuntimeTests.Until(() => runtime.CaptureSnapshot() is { LeftHandConnected: false, Presence.Connected: true });
            uint seq = 0;
            foreach (var face in new[] { XboxGamepadButtons.A, XboxGamepadButtons.B, XboxGamepadButtons.X, XboxGamepadButtons.Y })
            {
                settings.Publish(settings.Current with { LeftFaceButton = face });
                await left.SendAsync(Left(9, ++seq, seq, 1), endpoint);
                await Expect(new(face));
                await left.SendAsync(Left(9, ++seq, seq - 1, 0), endpoint);
                await Expect(default);
            }
            Check(runtime.CaptureSnapshot().LeftHandConnected, "ordinary left-hand traffic also appears in the overview snapshot");
            uint finger = ++seq;
            await left.SendAsync(Left(9, seq, finger, 1), endpoint);
            await Expect(Y);
            settings.Publish(settings.Current with { LeftFaceButton = XboxGamepadButtons.A });
            var axis = new XboxGamepadState(XboxGamepadButtons.Y | XboxGamepadButtons.B, LeftThumbX:12345);
            await right.SendAsync(GamepadPacketTests.Encode(8, 1, axis), endpoint);
            await Expect(axis);
            await right.SendAsync(GamepadPacketTests.Encode(8, 2, B), endpoint);
            await Expect(new(XboxGamepadButtons.Y | XboxGamepadButtons.B));
            await left.SendAsync(Left(9, ++seq, finger, 3), endpoint);
            await Expect(B);
            await right.SendAsync(PresenceTests.Touch(8, TouchEventType.Down, 0, 0, 0), endpoint);
            await right.SendAsync(PresenceTests.Touch(8, TouchEventType.Move, 1, 10, 1000), endpoint);
            await RuntimeTests.Until(() => mouse.Events.Any(e => e.Kind == "move"));
            await right.SendAsync(GamepadPacketTests.Encode(8, 3, default), endpoint);
            await Expect(default);
            await left.SendAsync(Left(10, 0, 1, 1), endpoint);
            await Expect(A);
            await Expect(default); // No more traffic; left lease fires on the real socket loop.
            Equal(1, devices, "one virtual Xbox created");
            Equal(8UL, runtime.CaptureSnapshot().Presence!.RunId!.Value, "right run preserved");
        }
        finally { await runtime.StopAsync(); }
    }

    private static async Task SharedCustomPhones()
    {
        var keyboard = new LeftRingTests.Keyboard();
        var mouse = new VirtualHidTests.FakeNative();
        var pad = new Native();
        var settings = new RuntimeSettingsStore(RuntimeSettings.Default with { LeftCustomEnabled = true,
            LeftCustomBinding = new(ModeBindingKind.Keyboard, "W") });
        var runtime = new ReceiverRuntime(settings, TextWriter.Null, MouseBackend.VirtualHid, new(Ip, 0),
            () => new LibVirtualHidMouseOutput(mouse), gamepadFactory: () => new LibVirtualHidXboxGamepad(pad),
            modeKeyboardFactory: () => keyboard, leftMoveCursor: new MoveCursor());
        using var left = new UdpClient();
        using var right = new UdpClient();
        async Task Expect(XboxGamepadState state) => await RuntimeTests.Until(() =>
        { lock (pad.States) return pad.States.Count > 0 && pad.States[^1] == state; });
        try
        {
            await runtime.StartAsync();
            var endpoint = runtime.LocalEndpoint!;
            await left.SendAsync(Left(9, 1, 1, 1), endpoint);
            await RuntimeTests.Until(() => keyboard.Edges.Count == 1);
            settings.Publish(settings.Current with { LeftCustomBinding = new(ModeBindingKind.Mouse, "x2") });
            await left.SendAsync(Left(9, 2, 1, 4), endpoint);
            await left.SendAsync(Left(9, 3, 2, 1), endpoint);
            await RuntimeTests.Until(() => mouse.Events.Any(e => e.Kind == "x2-down"));
            Check(keyboard.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }), "release uses the DOWN snapshot");
            await left.SendAsync(Left(9, 4, 2, 4), endpoint);
            await RuntimeTests.Until(() => mouse.Events.Any(e => e.Kind == "x2-up"));
            settings.Publish(settings.Current with { LeftCustomBinding = new(ModeBindingKind.Gamepad, "RT") });
            await right.SendAsync(PresenceTests.Heartbeat(8), endpoint);
            await right.SendAsync(GamepadPacketTests.Encode(8, 1, B), endpoint);
            await Expect(B);
            await left.SendAsync(Left(9, 5, 3, 1), endpoint);
            await Expect(B with { RightTrigger = 255 });
            await left.SendAsync(Left(9, 6, 3, 3), endpoint);
            await Expect(B);
        }
        finally { await runtime.StopAsync(); }
    }

    internal static async Task SharedJavaPhones(string java, string classes)
    {
        await SharedJavaPhones(java, classes, TouchMode.C_Z1);
        await SharedJavaPhones(java, classes, TouchMode.M_R1);
    }

    private static async Task SharedJavaPhones(string java, string classes, TouchMode profile)
    {
        var fnCues = new System.Collections.Concurrent.ConcurrentQueue<bool>();
        var climbCues = new System.Collections.Concurrent.ConcurrentQueue<bool>();
        var native = new Native();
        var mouse = new VirtualHidTests.FakeNative();
        int created = 0;
        var settings = new RuntimeSettingsStore(RuntimeSettings.Default with { TouchMode = profile });
        var cursor = new MoveCursor { X = 960, Y = 540 };
        var keyboard = new LeftRingTests.Keyboard();
        var start = new ProcessStartInfo(java) { UseShellExecute = false, RedirectStandardInput = true,
            RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var arg in new[] { "-cp", classes, "com.rightpad.capture.SharedPhoneLoopback" }) start.ArgumentList.Add(arg);
        using var phones = Process.Start(start)!;
        int feedbackPort = int.Parse((await phones.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)))!);
        var runtime = new ReceiverRuntime(settings, TextWriter.Null, MouseBackend.VirtualHid, new(Ip, 0),
            () => new LibVirtualHidMouseOutput(mouse), gamepadFactory: () =>
            { created++; return new LibVirtualHidXboxGamepad(native); }, leftMoveCursor:cursor,
            motionMode: MotionMode.M_R1, useProductMotionSettings: true,
            modeKeyboardFactory: () => keyboard, feedbackPort: feedbackPort,
            fnSoundFactory: () => new FnLayerSound(play: active => { fnCues.Enqueue(active); return true; },
                playClimb: active => { climbCues.Enqueue(active); return true; }));
        try
        {
            try
            {
                await runtime.StartAsync();
                await phones.StandardInput.WriteLineAsync(runtime.LocalEndpoint!.Port.ToString());
                async Task Send(string command) => await phones.StandardInput.WriteLineAsync(command);
                async Task WaitForMode()
                {
                    await Send("mode-ready");
                    await Send(runtime.ModeSession!.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    Equal("mode-ready", await phones.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(6)),
                        "Android received the current M generation");
                }
                async Task Swipe(string command)
                {
                    await Send(command);
                    Equal("swiped", await phones.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)),
                        "Android sender completed the swipe");
                }
                async Task Expect(XboxGamepadButtons buttons) => await RuntimeTests.Until(() =>
                { lock (native.States) return native.States.Last().Buttons == buttons; });
                await RuntimeTests.Until(() => runtime.LeftHandConnected && runtime.CaptureSnapshot().Presence?.Connected == true);
                await Send("left-down"); await Expect(XboxGamepadButtons.X);
                await Send("right-b"); await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                await Task.Delay(650); // Exceeds both hold leases; actual sender refreshes must sustain both.
                await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                await Send("right-x"); await Expect(XboxGamepadButtons.X);
                await Send("left-up");
                await Send("right-b"); await Expect(XboxGamepadButtons.B);
                settings.Publish(settings.Current with { LeftMoveEnabled = true });
                async Task Stick(short y) => await RuntimeTests.Until(() =>
                { lock (native.States) return native.States.Last() == new XboxGamepadState(XboxGamepadButtons.B, LeftThumbY:y); });
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Swipe("swipe-up"); await Stick(short.MaxValue);
                await RuntimeTests.Until(() => runtime.LeftMoveView is { OffsetX: 0, OffsetY: < -2 } view
                    && view.OffsetY == mouse.Events.Sum(e => e.Y));
                var selected = runtime.LeftMoveView!;
                Equal((960d, 540d), (selected.Placement.CenterX, selected.Placement.CenterY), "fixed cursor anchor");
                await Send("left-up"); await RuntimeTests.Until(() => runtime.LeftMoveView == null);
                await Task.Delay(650); await Stick(short.MaxValue);
                int beforeCamera;
                lock (native.States) beforeCamera = native.States.Count;
                await Swipe("swipe-right");
                await RuntimeTests.Until(() => mouse.Events.Any(e => e.Kind == "move" && e.X > 0));
                await Send("right-up");
                await RuntimeTests.Until(() => {lock(native.States) return native.States.Last() == new XboxGamepadState(LeftThumbY:short.MaxValue);});
                lock (native.States)
                    Check(native.States.Skip(beforeCamera).All(s => s.LeftThumbX == 0 && s.LeftThumbY == short.MaxValue),
                        "lateral right mouse output and button release preserve the forward lock");
                await Send("right-b"); await Stick(short.MaxValue);
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Send("left-up"); await Stick(0);
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Swipe("swipe-up"); await Stick(short.MaxValue);
                await Send("left-cancel"); await Stick(0);
                settings.Publish(settings.Current with { LeftMoveSource = LeftMoveDirectionSource.SystemCursor });
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                int beforeCursorSwipe = mouse.Events.Count;
                await Swipe("swipe-right");
                await RuntimeTests.Until(() => mouse.Events.Skip(beforeCursorSwipe).Any(e => e.Kind == "move" && e.X > 0));
                await Stick(0);
                cursor.Y -= 12;
                await Stick(short.MaxValue);
                await RuntimeTests.Until(() => runtime.LeftMoveView is { OffsetX: 0, OffsetY: -12 });
                await Send("left-up"); await RuntimeTests.Until(() => runtime.LeftMoveView == null);
                cursor.Y += 12;
                await Stick(short.MaxValue);
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Send("left-up"); await Stick(0);
                Console.WriteLine($"PASS {profile}: system cursor MOVE ignores relative output at a pinned cursor, follows cursor displacement, locks and stops");
                // Keep the simulated system cursor fixed for both Ring entry paths.
                settings.Publish(settings.Current with { LeftMoveSource = LeftMoveDirectionSource.RelativeMotion, LeftRing = new() {
                    NavigationMode = LeftRingNavigationMode.RelativeMotion,
                    Slots = new() { Top = new(ModeBindingKind.Gamepad, "X") } } });
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Swipe("swipe-up"); await Stick(short.MaxValue);
                await Send("left-up"); await RuntimeTests.Until(() => runtime.LeftMoveView == null);
                await Task.Delay(450); await Stick(short.MaxValue);
                async Task DoubleTapLeft()
                {
                    await Send("left-double-tap");
                    Equal("double-tapped", await phones.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)),
                        "Android contact sender completed both taps");
                }
                async Task OpenMoveRing()
                {
                    await DoubleTapLeft();
                    await RuntimeTests.Until(() => runtime.ModeSession!.MenuOpen && runtime.LeftMoveView == null);
                    await Stick(0);
                    await SelectRingTop();
                }
                async Task SelectRingTop()
                {
                    var initialRing = runtime.ModeSession!.MenuSnapshot!;
                    Equal(-1, initialRing.Hovered, "the Ring opens neutral despite prior mouse output");
                    int before = mouse.Events.Count;
                    await Swipe("swipe-up");
                    await RuntimeTests.Until(() => runtime.ModeSession!.MenuSnapshot?.Hovered == 0);
                    var selectedRing = runtime.ModeSession!.MenuSnapshot!;
                    Equal((960d, 540d), (selectedRing.Placement.CenterX, selectedRing.Placement.CenterY),
                        "the Ring opens at the fixed system cursor");
                    Check(selectedRing.CursorY < 540 && mouse.Events.Skip(before).Any(e => e.Kind == "move" && e.Y < 0),
                        "the Ring selects and preserves real mouse output with the system cursor pinned");
                }
                async Task DismissWithRightTap()
                {
                    int beforePad;
                    lock (native.States) beforePad = native.States.Count;
                    int beforeMouse = mouse.Events.Count;
                    await Send("right-tap");
                    await RuntimeTests.Until(() => !runtime.ModeSession!.MenuOpen &&
                        mouse.Events.Skip(beforeMouse).Any(e => e.Kind == "up"));
                    var edges = mouse.Events.Skip(beforeMouse).Where(e => e.Kind is "down" or "up").Select(e => e.Kind);
                    Check(edges.SequenceEqual(new[] {"down","up"}), "one normal mouse click closes the left Ring");
                    await Stick(0);
                    lock (native.States)
                        Check(native.States.Skip(beforePad).All(s => s == new XboxGamepadState(XboxGamepadButtons.B)),
                            "right tap never executes the highlighted left X");
                }
                await OpenMoveRing(); await DismissWithRightTap();
                await OpenMoveRing();
                await Send("left-down"); await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                Check(runtime.LeftMoveView == null && !runtime.ModeSession!.MenuOpen, "MOVE double-tap Ring confirms without steering");
                await Send("left-up"); await Stick(0);
                Equal(LeftPurpose.MOVE, settings.Current.LeftPurpose, "confirmation keeps the saved MOVE purpose");
                Console.WriteLine($"PASS {profile}: Android MOVE double tap stops the locked stick, opens the shared left Ring, " +
                    "right tap dismisses with one mouse click, left confirmation selects and releases X while retaining right B");

                settings.Publish(settings.Current with { LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd });
                int beforeWasd;
                lock (native.States) beforeWasd = native.States.Count;
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Swipe("swipe-up");
                await RuntimeTests.Until(() => keyboard.Edges.Contains(("W", true)));
                await Send("left-up"); await RuntimeTests.Until(() => runtime.LeftMoveView == null);
                int beforeTurn = mouse.Events.Count;
                await Swipe("swipe-right");
                await RuntimeTests.Until(() => mouse.Events.Skip(beforeTurn).Any(e => e.Kind == "move" && e.X > 0));
                await Send("right-up"); await Expect(XboxGamepadButtons.None);
                await Send("right-b"); await Stick(0);
                Check(keyboard.Edges.SequenceEqual(new[] { ("W", true) }), "camera input and right buttons preserve the keyboard walk");
                await Send("left-down"); await RuntimeTests.Until(() => runtime.LeftMoveView != null);
                await Send("left-up"); await RuntimeTests.Until(() => keyboard.Edges.Contains(("W", false)));
                Check(keyboard.Edges.SequenceEqual(new[] { ("W", true), ("W", false) }), "a neutral MOVE tap releases W once");
                lock (native.States)
                    Check(native.States.Skip(beforeWasd).All(s => s.LeftThumbX == 0 && s.LeftThumbY == 0),
                        "keyboard MOVE never drives the shared Xbox stick");
                Console.WriteLine($"PASS {profile}: keyboard MOVE holds W through right mouse and B, neutral tap releases W; Xbox stick stays neutral");

                settings.Publish(settings.Current with { LeftMoveEnabled = false, LeftFaceButton = XboxGamepadButtons.Y });
                async Task OpenFaceRing()
                {
                    int beforePad;
                    lock (native.States) beforePad = native.States.Count;
                    await DoubleTapLeft();
                    await RuntimeTests.Until(() => runtime.ModeSession!.MenuOpen);
                    await Stick(0);
                    lock (native.States)
                    {
                        var last = XboxGamepadButtons.B;
                        var changes = new List<XboxGamepadButtons>();
                        foreach (var state in native.States.Skip(beforePad))
                        {
                            if (state.Buttons == last) continue;
                            last = state.Buttons;
                            changes.Add(last);
                        }
                        Check(changes.SequenceEqual(new[] { XboxGamepadButtons.Y | XboxGamepadButtons.B, XboxGamepadButtons.B }),
                            "face double tap passes one Y press/release and reserves the second contact for the Ring");
                    }
                    await SelectRingTop();
                }
                await OpenFaceRing(); await DismissWithRightTap();
                await OpenFaceRing();
                await Send("left-down"); await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                Check(!runtime.ModeSession!.MenuOpen, "left confirmation closes");
                await Task.Delay(650); await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                await Send("right-x"); await Expect(XboxGamepadButtons.X);
                int beforeLeftUp;
                lock (native.States) beforeLeftUp = native.States.Count;
                await Send("left-up");
                await RuntimeTests.Until(() => { lock (native.States) return native.States.Count > beforeLeftUp; });
                lock (native.States)
                    Check(native.States.Skip(beforeLeftUp).All(s => s.Buttons == XboxGamepadButtons.X), "left release preserves right X");
                await Send("right-b"); await Expect(XboxGamepadButtons.B);
                await OpenFaceRing(); await Send("left-down"); await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                await Send("left-cancel"); await Expect(XboxGamepadButtons.B);
                Console.WriteLine($"PASS {profile}: face double tap passes one Y press and opens Ring, right tap dismisses with one mouse click, " +
                    "left confirms X, holds past lease, overlaps right X, route cancellation preserves right B");
                settings.Publish(settings.Current with { LeftCustomEnabled = true, LeftCustomBinding = new(ModeBindingKind.Keyboard, "W"),
                    ModeControl = settings.Current.ModeControl with { Purpose = ModePurpose.FireAndAim } });
                await Send("aim-ready");
                Equal("aim-ready", await phones.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(6)), "real Mode handshake");
                int keyStart = keyboard.Edges.Count, mouseStart = mouse.Events.Count;
                await Send("left-down"); await RuntimeTests.Until(() => keyboard.Edges.Count == keyStart + 1);
                await Send("aim-down"); await RuntimeTests.Until(() => mouse.Events.Skip(mouseStart).Any(e => e.Kind == "down"));
                await Task.Delay(700);
                Check(runtime.ModeSession!.Held, "stationary aim held beyond the Mode lease");
                await Send("aim-move");
                await RuntimeTests.Until(() => mouse.Events.Skip(mouseStart).Any(e => e.Kind == "move" && e.X > 0));
                await Send("aim-up"); await RuntimeTests.Until(() => mouse.Events.Skip(mouseStart).Any(e => e.Kind == "up"));
                await Send("aim-tap");
                await RuntimeTests.Until(() => mouse.Events.Skip(mouseStart).Count(e => e.Kind == "up") == 2);
                await Send("right-tap");
                await RuntimeTests.Until(() => mouse.Events.Skip(mouseStart).Count(e => e.Kind == "up") == 3);
                Check(mouse.Events.Skip(mouseStart).Where(e => e.Kind is "down" or "up").Select(e => e.Kind)
                    .SequenceEqual(new[] { "down","up","down","up","down","up" }), "hold, point shot and ordinary click have one edge pair each");
                Check(keyboard.Edges.Skip(keyStart).SequenceEqual(new[] { ("W",true) }), "left forward held during all right input");
                await Send("left-up"); await RuntimeTests.Until(() => keyboard.Edges.Count == keyStart + 2);
                Check(keyboard.Edges.Last() == ("W",false), "only the left lift releases forward");
                Console.WriteLine($"PASS {profile}: two Android senders, physical left W hold, stationary fire, aim across M, single shot and ordinary click");
                await Send("right-up"); await Expect(XboxGamepadButtons.None);
                settings.Publish(settings.Current with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
                await DoubleTapLeft();
                await RuntimeTests.Until(() => runtime.ModeSession!.FnActive);
                Check(!runtime.ModeSession!.MenuOpen, "FN double tap does not open Ring");
                int padStart;
                lock (native.States) padStart = native.States.Count;
                await Send("b-tap");
                await RuntimeTests.Until(() => { lock (native.States) return
                    native.States.Skip(padStart).Any(s => s.Buttons == XboxGamepadButtons.RightShoulder) &&
                    native.States.Last().Buttons == XboxGamepadButtons.None; });
                foreach (var (command, expected) in new[] { ("b-slide-up", XboxGamepadButtons.DpadUp), ("b-slide-down", XboxGamepadButtons.DpadDown) })
                {
                    await Send(command); await Expect(expected);
                    await Send("b-lift"); await Expect(XboxGamepadButtons.None);
                }
                lock (native.States) Check(native.States.Skip(padStart).Select(s => s.Buttons).SequenceEqual(new[] {
                    XboxGamepadButtons.RightShoulder, XboxGamepadButtons.None, XboxGamepadButtons.DpadUp,
                    XboxGamepadButtons.None, XboxGamepadButtons.DpadDown, XboxGamepadButtons.None }), "real B gestures emit exactly their FN actions");
                int mouseBeforeFnM = mouse.Events.Count;
                await Send("aim-down"); await Expect(XboxGamepadButtons.LeftShoulder);
                await Send("aim-move"); await DoubleTapLeft();
                await RuntimeTests.Until(() => !runtime.ModeSession.FnActive);
                await Expect(XboxGamepadButtons.LeftShoulder);
                await Send("aim-up"); await Expect(XboxGamepadButtons.None);
                Check(!mouse.Events.Skip(mouseBeforeFnM).Any(e => e.Kind is "down" or "up" or "move"),
                    "FN M suppresses saved fire and aim through lift after changing layers");

                await DoubleTapLeft(); await RuntimeTests.Until(() => runtime.ModeSession.FnActive);
                int dragStart = mouse.Events.Count;
                await Send("pad-drag-start");
                await RuntimeTests.Until(() => mouse.Events.Skip(dragStart).Count(e => e.Kind == "down") == 2);
                await DoubleTapLeft(); await RuntimeTests.Until(() => !runtime.ModeSession.FnActive);
                await Send("pad-drag-move");
                await RuntimeTests.Until(() => mouse.Events.Skip(dragStart).Any(e => e.Kind == "move" && e.X > 0));
                Check(mouse.Events.Skip(dragStart).Count(e => e.Kind == "up") == 1, "ongoing drag survives layer change");
                await Send("pad-drag-lift");
                await RuntimeTests.Until(() => mouse.Events.Skip(dragStart).Count(e => e.Kind == "up") == 2);
                await Send("b-slide-up"); await Expect(XboxGamepadButtons.Y);
                await Send("b-lift"); await Expect(XboxGamepadButtons.None);
                await RuntimeTests.Until(() => fnCues.Count >= 4);
                Check(fnCues.SequenceEqual(new[] { true, false, true, false }), "exactly one audio cue per accepted FN switch across both Android senders");
                Console.WriteLine($"PASS {profile}: FN and base via two Android senders, four ordered sound cues, RB tap, both D-pad slides, LB over fire/aim, continuous ordinary click-drag across toggle");
                settings.Publish(settings.Current with { ModeControl = new(ModeBindingKind.Climb, "toggle"),
                    LeftCustomEnabled = false, LeftMoveEnabled = true });
                await WaitForMode();
                await Send("climb-switch");
                await RuntimeTests.Until(() => runtime.ModeSession!.ClimbActive);
                await WaitForMode();
                async Task ExpectClimb(short x = 0, short y = 0, bool jump = true) => await RuntimeTests.Until(() =>
                {
                    lock (native.States) return native.States.Last() == new XboxGamepadState(
                        jump ? XboxGamepadButtons.A : XboxGamepadButtons.None, LeftThumbX:x, LeftThumbY:y);
                });
                await Send("left-down"); await ExpectClimb();
                await Send("aim-down"); await ExpectClimb(short.MinValue);
                await Send("aim-up"); await ExpectClimb();
                await Send("b-hold"); await ExpectClimb(short.MaxValue);
                await Send("b-lift"); await ExpectClimb();
                await Send("b-slide-up"); await ExpectClimb(y:short.MaxValue);
                await Send("b-lift"); await ExpectClimb();
                await Send("b-slide-down"); await ExpectClimb(y:short.MinValue);
                await Send("left-up"); await ExpectClimb(y:short.MinValue,jump:false);
                await Send("b-lift"); await ExpectClimb(jump:false);
                await Send("left-down"); await ExpectClimb();
                await Send("aim-down"); await ExpectClimb(short.MinValue);
                await Send("climb-exit"); await RuntimeTests.Until(() => !runtime.ModeSession!.ClimbActive);
                await ExpectClimb(jump:false);
                await Send("left-up");
                await Send("b-slide-up"); await Expect(XboxGamepadButtons.Y);
                await Send("b-lift"); await ExpectClimb(jump:false);
                Check(!runtime.ModeSession!.FnActive && runtime.LeftMoveView == null, "no MOVE or FN leak");
                await RuntimeTests.Until(() => climbCues.Count >= 2);
                Check(climbCues.SequenceEqual(new[]{true,false}), "one climb sound per switch, no replay");
                Console.WriteLine($"PASS {profile}: climb layer with real B hold and slides, M left, independent Samsung A, swipe exit and base Y");
                settings.Publish(settings.Current with { ModeControl = new(ModeBindingKind.Driving, "toggle"),
                    LeftCustomEnabled = true, LeftMoveEnabled = false, LeftCustomBinding = new(ModeBindingKind.Gamepad, "RT") });
                await WaitForMode();
                async Task ExpectSteering(short x) => await RuntimeTests.Until(() =>
                {
                    lock (native.States) return native.States.Last() == new XboxGamepadState(RightTrigger:255, LeftThumbX:x);
                });
                await Send("left-down"); await ExpectSteering(0);
                int beforeDriving = mouse.Events.Count;
                await Send("drive-switch"); await RuntimeTests.Until(() => runtime.ModeSession!.DrivingActive);
                await Send("steer-down"); await Send("steer-right"); await ExpectSteering(16384);
                await Task.Delay(2250); await ExpectSteering(16384);
                await Send("steer-left"); await ExpectSteering(short.MinValue);
                await Send("steer-lift"); await ExpectSteering(0);
                await Send("drive-switch"); await RuntimeTests.Until(() => !runtime.ModeSession!.DrivingActive);
                settings.Publish(settings.Current with { Driving = new(DrivingOutput.KeyboardAD) });
                await Send("drive-switch"); await RuntimeTests.Until(() => runtime.ModeSession!.DrivingActive);
                int edgeCount = keyboard.Edges.Count;
                await Send("steer-down"); await Send("steer-right");
                await RuntimeTests.Until(() => keyboard.Edges.LastOrDefault() == ("D",true));
                await Send("steer-left"); await RuntimeTests.Until(() => keyboard.Edges.LastOrDefault() == ("A",true));
                await Send("steer-lift"); await RuntimeTests.Until(() => keyboard.Edges.LastOrDefault() == ("A",false));
                Check(keyboard.Edges.Skip(edgeCount).SequenceEqual(new[] { ("D",true), ("D",false), ("A",true), ("A",false) }),
                    "digital reversal releases the old key before pressing the new one");
                await ExpectSteering(0);
                await Send("drive-switch"); await RuntimeTests.Until(() => !runtime.ModeSession!.DrivingActive);
                Check(beforeDriving == mouse.Events.Count && fnCues.Count == 4, "ordinary pad produces no mouse edges, displacement or FN audio while steering");
                await Send("left-up"); await RuntimeTests.Until(() => { lock (native.States) return native.States.Last() == default; });
                await Swipe("swipe-right"); await RuntimeTests.Until(() => mouse.Events.Skip(beforeDriving).Any(e => e.Kind == "move"));
                Console.WriteLine($"PASS {profile}: driving over two Android senders, held RT + diagonal half-right, stationary 2.25s, full-left, lift centered, A/D reversal, silent switch and fresh mouse recovery");
                await Send("right-b"); await Expect(XboxGamepadButtons.B);
                settings.Publish(settings.Current with { LeftCustomEnabled = false, LeftFaceButton = XboxGamepadButtons.X });
                await Send("left-down"); await Expect(XboxGamepadButtons.X | XboxGamepadButtons.B);
                await Send("left-off"); await Expect(XboxGamepadButtons.B);
                await Send("right-up"); await Expect(XboxGamepadButtons.None);
                int clicksBefore = mouse.Events.Count(e => e.Kind == "up");
                await Send("right-tap");
                await RuntimeTests.Until(() => mouse.Events.Count(e => e.Kind == "up") == clicksBefore + 1);
                Equal(1, created, "one shared fake Xbox");
                Console.WriteLine($"PASS {profile}: fixed cursor (960,540), knob=(0,{selected.OffsetY}), forward=32767, " +
                    "locked during relative mouse and right button, tap/cancel neutral, one Xbox, right click");
            }
            finally
            {
                phones.StandardInput.Close();
                await phones.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Equal(0, phones.ExitCode, "host phone fixture exit");
            }
        }
        finally { await runtime.StopAsync(); }
    }

    private static async Task RuntimeFailure()
    {
        var native = new Native(); var mouse = new VirtualHidTests.FakeNative();
        var runtime = new ReceiverRuntime(new(), TextWriter.Null, MouseBackend.VirtualHid, new(Ip, 0),
            () => new LibVirtualHidMouseOutput(mouse), gamepadFactory: () => new LibVirtualHidXboxGamepad(native));
        using var sender = new UdpClient();
        try
        {
            await runtime.StartAsync(); native.Fail = true;
            await sender.SendAsync(PresenceTests.Heartbeat(1), runtime.LocalEndpoint!);
            await sender.SendAsync(GamepadPacketTests.Encode(1, 0, B), runtime.LocalEndpoint!);
            await RuntimeTests.Until(() => runtime.CaptureSnapshot().GamepadFailures > 0);
            await sender.SendAsync(PresenceTests.Touch(1, TouchEventType.Down, 0, 0, 0), runtime.LocalEndpoint!);
            await sender.SendAsync(PresenceTests.Touch(1, TouchEventType.Move, 1, 10, 1000), runtime.LocalEndpoint!);
            await RuntimeTests.Until(() => mouse.Events.Any(e => e.Kind == "move"));
            var s = runtime.CaptureSnapshot(); Equal(ReceiverState.Running, s.RuntimeState, "mouse running");
            Equal(0L, s.MouseOutputFailures, "no mouse failures"); Check(s.LastError is null && !s.GamepadAvailable, "independent error");
        }
        finally { await runtime.StopAsync(); }
    }
    private static async Task RuntimeRestart()
    {
        var devices = new List<Native>();
        var runtime = new ReceiverRuntime(new(), TextWriter.Null, MouseBackend.VirtualHid, new(Ip, 0),
            () => new LibVirtualHidMouseOutput(new VirtualHidTests.FakeNative()), gamepadFactory: () =>
            { var native = new Native(); devices.Add(native); return new LibVirtualHidXboxGamepad(native); });
        using var sender = new UdpClient();
        try
        {
            await runtime.StartAsync();
            await sender.SendAsync(PresenceTests.Heartbeat(1), runtime.LocalEndpoint!);
            await sender.SendAsync(GamepadPacketTests.Encode(1, 100, B, 1000), runtime.LocalEndpoint!);
            await RuntimeTests.Until(() => { lock (devices[0].States) return devices[0].States.Contains(B); });
            await sender.SendAsync(GamepadPacketTests.Encode(1, 101, default), runtime.LocalEndpoint!);
            Check((await runtime.RestartAsync()).Succeeded, "restart succeeds");
            Equal(default, devices[0].States.Last(), "old neutral"); Equal(1, devices[0].Disposals, "old disposed");
            Check(devices[1].States.All(s => s == default), "fresh neutral");
            await sender.SendAsync(PresenceTests.Heartbeat(2), runtime.LocalEndpoint!);
            await sender.SendAsync(GamepadPacketTests.Encode(2, 0, Y), runtime.LocalEndpoint!);
            await RuntimeTests.Until(() => { lock (devices[1].States) return devices[1].States.Contains(Y); });
        }
        finally { await runtime.StopAsync(); }
        Equal(default, devices[1].States.Last(), "Stop neutral");
    }
}
