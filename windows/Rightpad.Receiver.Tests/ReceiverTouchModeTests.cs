using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Xml.Linq;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static partial class ReceiverTouchModeTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases =>
    [
        ("Receiver mode defaults / strict fallback / settings preservation", Schema),
        ("Smooth M migration, field repair and rollback backup", Migrate),
        ("Smooth M disk failure and independent temporary application", SaveSmooth),
        ("Smooth M latest request through hold, reconnect and runtime restart", SwitchSmooth),
        ("Smooth M and Lake pairwise tail and first contact parity", Pairwise),
        ("Smooth M startup, mixed-rate flight log and trace export", SmoothDiagnostics),
        ("Receiver mode disk-first GUI Save / failure / unsaved draft isolation", Save),
        ("Receiver GUI M/03/01 actual runtime / restart / type7 / reconnect / device lifetime", Runtime),
        ("Receiver GUI touching and release Pending/Active truth", Pending),
        ("dual gain: GUI save through observer, loopback Touch and fake HID", DualSensitivity),
        ("Receiver M/C shared raw Touch produces native Mouse / X-B full state unchanged", InputAndXbox),
        ("Receiver mode safe M-R1 to C-Z1 exact old chain / fresh state", () => Boundary(TouchMode.M_R1)),
        ("Receiver mode safe C-Z1 to M-R1 exact glide / fresh state", () => Boundary(TouchMode.C_Z1)),
        ("Lake reset, interruption, stale generation, H1 and long stall", LakeReset),
        ("Lake 01 and 03 live loopback, fixed cadence, smooth M restored", LakeLoop),
        ("Lake 01 to C-Z1 finite completion", () => Boundary(TouchMode.ReducedInertia)),
        ("Lake 03 to C-Z1 finite completion", () => Boundary(TouchMode.SteadyFollow)),
        ("Receiver mode GUI binding / Selected-Pending-Active contract", Markup)
    ];

    private sealed class Files : IDisposable
    {
        public readonly string DirectoryPath = Path.Combine(Path.GetTempPath(), "rightpad-local-mode-" + Guid.NewGuid().ToString("N"));
        public string PathName => Path.Combine(DirectoryPath, "settings.json");
        public Files() => Directory.CreateDirectory(DirectoryPath);
        public void Dispose() => Directory.Delete(DirectoryPath, true);
    }
    private static Task Schema()
    {
        using var files = new Files();
        Equal(TouchMode.SmoothBrake, SettingsFileStore.Load(files.PathName).Settings.TouchMode, "first launch smooth M");
        foreach (string value in new[] { "\"M_F1\"", "\"unknown\"", "1", "null", "true", "\"C\"", "{}" })
        {
            File.WriteAllText(files.PathName, "{\"sensitivityX\":6,\"sensitivityY\":5,\"tapMaxDurationMs\":300,\"tapMovementThresholdPx\":8,\"clickHoldMs\":25,\"smoothingTauMs\":13,\"smoothingSupportMs\":85,\"touchMode\":" + value + "}");
            var loaded = SettingsFileStore.Load(files.PathName);
            Equal(TouchMode.SmoothBrake, loaded.Settings.TouchMode, "invalid mode safely falls back to smooth M");
            Check(loaded.Warning is not null, "invalid mode diagnostic");
            Equal((6.0, 5.0, 13, 85), (loaded.Settings.SensitivityX, loaded.Settings.SensitivityY, loaded.Settings.SmoothingTauMs, loaded.Settings.SmoothingSupportMs), "other saved values retained");
        }
        Check(!(RuntimeSettings.Default with { TouchMode = (TouchMode)99 }).IsProductValid, "unknown mode rejected");
        Equal(MotionMode.M_R1, Receiver.Program.NormalGuiMotionMode, "no historical ProductionMode reuse");
        return Task.CompletedTask;
    }
    private static async Task Save()
    {
        using var files = new Files();
        var initial = RuntimeSettings.Default with { SensitivityX = 6, SmoothingTauMs = 13, SmoothingSupportMs = 85 };
        var store = new RuntimeSettingsStore(initial);
        var file = new SettingsFileStore(files.PathName);
        var vm = new SettingsViewModel(store, file);
        vm.SensitivityX.Text = "8";
        foreach (var mode in new[] { TouchMode.ReducedInertia, TouchMode.SteadyFollow, TouchMode.SmoothBrake })
        {
            bool sawDurable = false;
            void Published() => sawDurable = SettingsFileStore.Load(files.PathName).Settings == store.Current;
            store.Published += Published;
            Check(await vm.SelectTouchModeAsync(mode), "direct mode click saves");
            store.Published -= Published;
            Check(sawDurable, "disk success precedes publication");
            Equal(initial with { TouchMode = mode }, store.Current, "mode changes only committed mode");
            Equal(mode, SettingsFileStore.Load(files.PathName).Settings.TouchMode, "restart restores last selected");
            Equal(8.0, vm.DraftSettings.SensitivityX, "other draft retained without applying");
            Check(vm.HasUnsavedChanges && vm.CanSave, "unrelated draft still dirty");
            using var json = JsonDocument.Parse(File.ReadAllText(files.PathName));
            Equal(mode.ToString(), json.RootElement.GetProperty("touchMode").GetString(), "explicit product JSON identity");
        }
        Check(await vm.SaveAsync(), "subsequent ordinary Settings Save");
        Equal(TouchMode.SmoothBrake, store.Current.TouchMode, "ordinary Save cannot revert selected mode");
        Equal(8.0, store.Current.SensitivityX, "only explicit Save commits other draft");
        await file.FlushAsync();
        string blocked = Path.Combine(files.DirectoryPath, "blocked"); Directory.CreateDirectory(blocked);
        var badFile = new SettingsFileStore(blocked);
        var badVm = new SettingsViewModel(store, badFile);
        badVm.Mode.Purpose(ModePurpose.GestureBinding);
        Check(!await badVm.SaveAsync() && badVm.Notice.Contains("尚未同步"), "unsynced layout blocks general save");
        Check(!await badVm.SelectTouchModeAsync(TouchMode.SteadyFollow), "failed mode Save reported");
        Equal(TouchMode.SmoothBrake, store.Current.TouchMode, "failed Save cannot select or apply mode");
        Equal(TouchMode.SmoothBrake, badVm.CommittedSettings.TouchMode, "failed GUI remains truthful");
        Check(badVm.Notice.Contains("save failed") && badVm.Notice.Contains("尚未同步"),
            "an unrelated layout rejection cannot mask the mode write error");
        badVm.Mode.Purpose(ModePurpose.SingleBinding);
        Equal(badFile.SaveError, badVm.Notice, "changing the binding clears only the layout rejection");
        Check(!await badVm.SelectTouchModeAsync((TouchMode)123), "illegal GUI mode rejected");
        await badFile.FlushAsync();
    }
    private sealed class StartupMemory : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name, string command) => throw new InvalidOperationException("no startup mutation in mode tests");
        public void Delete(string name) => throw new InvalidOperationException("no startup mutation in mode tests");
    }
    private sealed class FakePad : IVirtualGamepad
    {
        public readonly ConcurrentQueue<XboxGamepadState> States = new();
        public string BackendName => "fake-xbox";
        public string DeviceIdentity => "fake-local-mode";
        public bool Available => true;
        public string? LastError => null;
        public GamepadOutputStats Stats => new(States.Count, 0);
        public bool SetState(XboxGamepadState state) { States.Enqueue(state); return true; }
        public void Dispose() { }
    }
    private sealed class Harness : IAsyncDisposable
    {
        public readonly Files Files = new();
        public readonly RuntimeSettingsStore Store;
        public readonly SettingsFileStore File;
        public readonly ReceiverRuntime R;
        public readonly MainViewModel Gui;
        public readonly UdpClient Sender = new();
        public readonly FakePad Pad = new();
        public readonly VirtualHidTests.FakeNative Mouse = new();
        public int MouseCreates, PadCreates;
        public Harness(TouchMode mode, Func<long,ViewFrame>? viewSample=null)
        {
            Store = new(RuntimeSettings.Default with { TouchMode = mode, SensitivityX = 1, SensitivityY = 1 });
            File = new(Files.PathName);
            R = new(Store, TextWriter.Null, MouseBackend.VirtualHid, new(IPAddress.Loopback, 0),
                () => { MouseCreates++; return new LibVirtualHidMouseOutput(Mouse); }, motionMode: MotionMode.M_R1,
                useProductMotionSettings: true, gamepadFactory: () => { PadCreates++; return Pad; }, viewSample:viewSample);
            Gui = new(R, new(Store, File), new(new(new StartupMemory(), @"C:\rightpad\fake.exe")));
        }
        public async Task Send(byte[] bytes) => await Sender.SendAsync(bytes, R.LocalEndpoint!);
        public async Task Profile(ulong run, uint seq, MotionProfile profile)
        {
            byte[] bytes = new byte[16]; bytes[0] = 2; bytes[1] = 7;
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(2), run);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(10), seq); bytes[14] = (byte)profile;
            await Send(bytes);
        }
        public async ValueTask DisposeAsync()
        {
            await R.StopAsync(); await File.FlushAsync(); Sender.Dispose(); Files.Dispose();
        }
    }
    private static void Actual(Harness h, TouchMode mode)
    {
        h.Gui.Refresh(); var s = h.R.CaptureSnapshot();
        Equal(mode, s.SelectedTouchMode, "local selection"); Equal((TouchMode?)mode, s.ActiveTouchMode, "actual runtime mode");
        Check(s.PendingTouchMode is null, "idle has no pending request");
        Equal(TouchModes.Profile(mode), s.ActiveMotionProfile, "actual engine profile");
        Check(h.Gui.SelectedTouchModeText.Contains(TouchModes.Label(mode))
            && h.Gui.ActiveTouchModeText.Contains(TouchModes.Label(mode)), "GUI projection matches runtime");
        if (TouchModes.Profile(mode).IsLake())
        {
            Equal("250 Hz", s.NativeOutputCadence, "fixed lake step");
            Check(s.MotionModeName.StartsWith(TouchModes.Label(mode)) &&
                h.Gui.ActiveMotionText == s.ActiveMotionAlgorithm, "lake algorithm projection");
        }
        else if (mode == TouchMode.SmoothBrake)
        {
            Equal(16d, s.ActiveMotionTauMs, "new M tau");
            Equal("250 Hz", s.NativeOutputCadence, "M default");
            Equal(SmoothBrakeConfiguration.Default.Description, h.Gui.ActiveMotionText, "M engine identity");
        }
        else if (mode == TouchMode.C_Z1) { Equal(35, s.ActiveMotionTauMs, "real C servo tau"); Equal("250 Hz", s.NativeOutputCadence, "real C step cadence"); }
        else { Equal(MotionModes.Mr1Algorithm, s.ActiveMotionAlgorithm, "real direct M-R1 algorithm"); Equal("1000 Hz", s.NativeOutputCadence, "real M opportunities"); }
    }
    private static async Task DualSensitivity()
    {
        int reads=0, menu=0;
        ViewWindow window = new(1,2,3,new(40,40,840,640),new(0,0,1920,1080));
        ViewFrame Read(long start)
        {
            bool visible=Interlocked.Increment(ref reads)<=5 || Volatile.Read(ref menu)!=0;
            return new(start,Stopwatch.GetTimestamp(),window,visible ? PointerArea.Free : PointerArea.Client,visible,0,0);
        }
        await using var h=new Harness(TouchMode.SmoothBrake,Read);
        await h.Gui.StartAsync();
        var vm=h.Gui.Settings;
        vm.GameDisplay.Text="3";
        vm.AutoSwitchSensitivity=true;
        await h.Send(PresenceTests.Heartbeat(1));
        await RuntimeTests.Until(()=>h.R.CaptureSnapshot().Presence?.Connected==true);
        Equal(0,Volatile.Read(ref reads),"draft does not arm observation");
        Check(await vm.SaveAsync(),"save through GUI");
        await RuntimeTests.Until(()=>h.R.SensitivityStatus.Contains("下次落指 · 游戏视角"));
        await h.Send(PresenceTests.Touch(1,TouchEventType.Down,0));
        await h.Send(PresenceTests.Touch(1,TouchEventType.Move,1,10,4_000_000));
        int Total() => h.Mouse.Events.Sum(e=>e.X);
        await RuntimeTests.Until(()=>Total()==30);
        Volatile.Write(ref menu,1);
        await RuntimeTests.Until(()=>h.R.SensitivityStatus.Contains("当前 · 普通鼠标"));
        await h.Send(PresenceTests.Touch(1,TouchEventType.Up,2,11,8_000_000));
        await RuntimeTests.Until(()=>Total()==31 && h.R.CaptureSnapshot().ActiveTouchSessionId<0);
        Equal(1,h.MouseCreates,"live switching keeps fake HID");
        Equal(1,h.PadCreates,"live switching keeps fake Xbox");
        vm.AutoSwitchSensitivity=false;
        Check(await vm.SaveAsync(),"disable by save");
        Check(h.R.SensitivityStatus.Contains("普通鼠标"),"ordinary after disable");
    }
    private static async Task Runtime()
    {
        await using var h = new Harness(TouchMode.SmoothBrake); await h.Gui.StartAsync();
        foreach (var mode in new[] { TouchMode.ReducedInertia, TouchMode.SteadyFollow, TouchMode.SmoothBrake })
        {
            int mouseCreates = h.MouseCreates, padCreates = h.PadCreates;
            Check(await h.Gui.SelectTouchModeAsync(mode), "GUI mode click"); Actual(h, mode);
            await h.Send(PresenceTests.Heartbeat(1)); await RuntimeTests.Until(() => h.R.CaptureSnapshot().Presence?.Connected == true);
            for (uint seq = 0; seq < 4; seq++) await h.Profile(1, seq, mode == TouchMode.C_Z1 ? MotionProfile.Normal : MotionProfile.Cinematic);
            // Wait for a later Touch packet on the same receive loop; this proves all prior type7 packets were handled.
            long accepted = h.R.CaptureSnapshot().AcceptedPackets;
            await h.Send(PresenceTests.Touch(1, TouchEventType.Down, 0));
            await h.Send(PresenceTests.Touch(1, TouchEventType.Up, 1, 0, 1_000_000));
            await RuntimeTests.Until(() => h.R.CaptureSnapshot().AcceptedPackets >= accepted + 2 && h.R.CaptureSnapshot().ActiveTouchSessionId < 0);
            await Task.Delay(35); Actual(h, mode);
            Check(h.R.CaptureSnapshot().AndroidMotionProfile != TouchModes.Profile(mode), "legacy profile parsed but has no authority");
            foreach (ulong run in new ulong[] { 2, 3 })
            {
                await h.Send(PresenceTests.Heartbeat(run)); await h.Profile(run, 0, MotionProfile.Normal);
                await RuntimeTests.Until(() => h.R.CaptureSnapshot().Presence?.RunId == run);
                await Task.Delay(15); Actual(h, mode);
            }
            Equal(mouseCreates, h.MouseCreates, "mode click never recreates mouse"); Equal(padCreates, h.PadCreates, "mode click never recreates Xbox");
            await h.R.StopAsync();
            Equal(mode, SettingsFileStore.Load(h.Files.PathName).Settings.TouchMode, "persistent restart selection");
            await using var restarted = new Harness(SettingsFileStore.Load(h.Files.PathName).Settings.TouchMode);
            await restarted.Gui.StartAsync(); Actual(restarted, mode);
            await h.R.StartAsync();
        }
    }
    private static async Task Pending()
    {
        foreach (var old in new[] { TouchMode.SmoothBrake, TouchMode.SteadyFollow, TouchMode.ReducedInertia })
        {
            await using var h = new Harness(old); await h.Gui.StartAsync();
            var next = old == TouchMode.SmoothBrake ? TouchMode.SteadyFollow : TouchMode.SmoothBrake;
            await h.Send(PresenceTests.Touch(1, TouchEventType.Down, 0));
            await RuntimeTests.Until(() => h.R.CaptureSnapshot().ActiveTouchSessionId >= 0);
            Check(await h.Gui.SelectTouchModeAsync(next), "select while touching");
            var s = h.R.CaptureSnapshot();
            Equal(next, s.SelectedTouchMode, "Selected updates after disk Save"); Equal((TouchMode?)next, s.PendingTouchMode, "Pending retains desired mode");
            Equal((TouchMode?)old, s.ActiveTouchMode, "stationary held touch retains old algorithm");
            Check(h.Gui.PendingTouchModeText.Contains(TouchModes.Label(next)), "GUI pending is visible");
            Check(h.Gui.ActiveTouchModeText.Contains(TouchModes.Label(old)), "GUI shows old Active truthfully");
            await h.Send(PresenceTests.Touch(1, TouchEventType.Up, 1, 0, 2_000_000));
            await RuntimeTests.Until(() => h.R.CaptureSnapshot().ActiveTouchMode == next);
            Actual(h, next); Equal(1, h.MouseCreates, "safe boundary preserves HID"); Equal(1, h.PadCreates, "safe boundary preserves Xbox");
        }
    }
    private static async Task InputAndXbox()
    {
        foreach(var mode in Enum.GetValues<TouchMode>())
        {
            await using var h=new Harness(mode); await h.Gui.StartAsync();
            await h.Send(PresenceTests.Heartbeat(1));
            await RuntimeTests.Until(()=>h.R.CaptureSnapshot().Presence?.Connected==true);
            await h.Send(PresenceTests.Touch(1,TouchEventType.Down,0));
            await h.Send(PresenceTests.Touch(1,TouchEventType.Move,1,40,4_000_000));
            await h.Send(PresenceTests.Touch(1,TouchEventType.Up,2,100,16_000_000));
            await RuntimeTests.Until(()=>h.R.CaptureSnapshot().AcceptedPackets>=3 && h.R.CaptureSnapshot().MotionOutputEvents>0);
            var snapshot=h.R.CaptureSnapshot();
            Equal((TouchMode?)mode,snapshot.ActiveTouchMode,"same raw transport uses actual locally selected engine");
            Check(h.Mouse.Events.Any(x=>x.Kind=="move" && x.X!=0),"nonzero actual native adapter output");
            Equal(0L,snapshot.MouseOutputFailures,"no Mouse failures");
            uint seq=0;
            foreach(var button in new[]{XboxGamepadButtons.X,XboxGamepadButtons.B})
            {
                await h.Send(GamepadPacketTests.Encode(1,seq++,new(button)));
                await RuntimeTests.Until(()=>h.Pad.States.Any(x=>x.Buttons==button));
                await h.Send(GamepadPacketTests.Encode(1,seq++,XboxGamepadState.Neutral,force:true));
                await RuntimeTests.Until(()=>h.Pad.States.LastOrDefault()==XboxGamepadState.Neutral);
            }
            Equal(1,h.MouseCreates,"input channels retain Mouse device"); Equal(1,h.PadCreates,"input channels retain Xbox device");
            Equal(0L,h.R.CaptureSnapshot().GamepadFailures,"no Gamepad failures");
            // M/C keep their original deadline. 01/03 use 100 fixed 4 ms taps.
            await Task.Delay(TouchModes.Profile(mode).IsLake() ? LakeMotion.SupportMs + 40 : 180);
            long finished=h.R.CaptureSnapshot().MotionOutputEvents;
            await Task.Delay(25);
            Equal(finished,h.R.CaptureSnapshot().MotionOutputEvents,"released finite input parks without persistent drift");
        }
    }
    private static Task Boundary(TouchMode old, TouchMode? target = null)
    {
        long now = 100_000; const long frequency = 1_000_000;
        var next = target ?? (old == TouchMode.C_Z1 ? TouchMode.M_R1 : TouchMode.C_Z1);
        List<(long, int, int)> changed = [], reference = [], fresh = [];
        ResampledMotion Engine(List<(long, int, int)> outputs) => new((x,y) => outputs.Add((now,x,y)),
            monotonicNow: () => now, clockFrequency: frequency, finiteCriticalMode: MotionMode.M_R1);
        using var a = Engine(changed); using var b = Engine(reference); using var c = Engine(fresh);
        a.RequestProfile(TouchModes.Profile(old)); b.RequestProfile(TouchModes.Profile(old)); c.RequestProfile(TouchModes.Profile(next));
        TouchPacket Packet(TouchEventType type, int t, float x, uint session) => new(new(2,type,1,session,(uint)t,1), [new((ulong)t*1_000_000,x,x*.37f)]);
        void Input(ResampledMotion m, int t, uint session) => m.Process(Packet(t == 0 || t == 2000 ? TouchEventType.Down : t == 80 || t == 2080 ? TouchEventType.Up : TouchEventType.Move,
            t, t <= 80 ? t*8.125f : (t-2000)*1.1375f, session));
        for (int t=0; t<1900; t++)
        {
            now=100_000+t*1000L;
            if(t<=80 && t%4==0) { Input(a,t,1); Input(b,t,1); }
            if(t==8) a.RequestProfile(TouchModes.Profile(next));
            if(t<=80) Equal(TouchModes.Profile(old),a.ActiveMotionProfile,"touching retains old profile");
            a.Tick(now,a.Schedule.Generation); b.Tick(now,b.Schedule.Generation);
            Check(changed.SequenceEqual(reference), "every old native delta/time exact through reconstruction/glide completion");
        }
        Check(changed.Count>0 && a.Schedule.Deadline is null && b.Schedule.Deadline is null,"nonvacuous finite completion");
        Equal(TouchModes.Profile(next),a.ActiveMotionProfile,"only idle applies request");
        Equal((0.0,0.0),a.CinematicDynamics.Velocity,"no old servo velocity"); Equal((0.0,0.0),a.CinematicDynamics.CarryOver,"no cross-mode carry");
        int count=changed.Count; a.Tick(now+1_000_000,a.Schedule.Generation-1); Equal(count,changed.Count,"stale generation cannot write");
        changed.Clear();
        for(int t=2000;t<3900;t++)
        {
            now=100_000+t*1000L;
            if(t<=2080 && t%4==0) { Input(a,t,2); Input(c,t,2); }
            a.Tick(now,a.Schedule.Generation); c.Tick(now,c.Schedule.Generation);
            Check(changed.SequenceEqual(fresh),"new chain exactly matches fresh target-mode engine and ledger");
        }
        Check(changed.Count>0 && a.Schedule.Deadline is null,"new finite chain parks");
        count=changed.Count; for(int t=4000;t<6000;t++) {now=100_000+t*1000L;a.Tick(now,a.Schedule.Generation);}
        Equal(count,changed.Count,"no persistent drift after completion");
        return Task.CompletedTask;
    }
    private static Task LakeReset()
    {
        foreach (var profile in new[] { MotionProfile.ReducedInertia, MotionProfile.SteadyFollow })
        {
            long now = 100_000;
            var h1 = new HitchTraceRecorder(512);
            using var engine = new ResampledMotion((_, _) => { }, monotonicNow: () => now, clockFrequency: 1_000_000,
                finiteCriticalMode: MotionMode.M_R1, hitchTrace: h1);
            engine.RequestProfile(profile);
            void Touch(TouchEventType e, uint id, int ms, float x)
            {
                now = 100_000 + ms * 1000L;
                engine.Process(new(new(2, e, 1, id, (uint)ms, 1), [new((ulong)ms * 1_000_000, x, 0)]));
            }
            Touch(TouchEventType.Down, 1, 0, 10);
            Touch(TouchEventType.Move, 1, 8, 100);
            var gen = engine.Schedule.Generation;
            engine.Tick(now = 120_000, gen);
            Check(engine.OutputEvents > 0 && engine.MissedTicks == 2, "fixed catch-up steps");
            Touch(TouchEventType.Up, 1, 24, 100);
            Touch(TouchEventType.Down, 2, 32, 400);
            var events = engine.OutputEvents;
            engine.Tick(now = 160_000, gen);
            engine.Tick(now, engine.Schedule.Generation);
            Equal(events, engine.OutputEvents, "no inherited tail");
            var expected = profile == MotionProfile.SteadyFollow ? HitchMotionKind.SteadyFollow : HitchMotionKind.ReducedInertia;
            var records = h1.Snapshot().Records.Where(x => x.Kind is HitchKind.Tick or HitchKind.Output).ToArray();
            Check(records.Length > 3 && records.All(x => x.Motion == expected && x.PeriodMs == 4 && x.CadenceHz == 250), "H1 profile");
            engine.Tick(now = 500_000, engine.Schedule.Generation);
            Check(engine.Schedule.Deadline == null && engine.OutputEvents == events, "long stall aborts without burst");
            Touch(TouchEventType.Down, 3, 500, 20);
            Touch(TouchEventType.Move, 3, 508, 120);
            engine.Reset();
            engine.Tick(now = 620_000, engine.Schedule.Generation);
            Equal(events, engine.OutputEvents, "cancel discards pending movement");
            Touch(TouchEventType.Down, 4, 700, 0);
            Touch(TouchEventType.Move, 4, 708, 100);
            Touch(TouchEventType.Up, 4, 716, 100);
            for (int ms = 712; ms < 1128; ms += 4)
                engine.Tick(now = 100_000 + ms * 1000L, engine.Schedule.Generation);
            Check(engine.Schedule.Deadline is not null, "reference tail still scheduled");
            engine.Tick(now = 1_228_000, engine.Schedule.Generation);
            Check(engine.Schedule.Deadline is null, "finite tail ends exactly 400 ms after release marker");
        }
        return Task.CompletedTask;
    }
    private static async Task LakeLoop()
    {
        await using var h = new Harness(TouchMode.SmoothBrake);
        await h.Gui.StartAsync();
        var id = h.R.CaptureSnapshot().RunId;
        h.Store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
        await h.Send(PresenceTests.Heartbeat(1));
        await RuntimeTests.Until(() => h.R.CaptureSnapshot().Presence?.Connected == true);
        uint sid = 0, seq = 0;
        foreach (var mode in new[] { TouchMode.SteadyFollow, TouchMode.ReducedInertia, TouchMode.SteadyFollow })
        {
            Check(await h.Gui.SelectTouchModeAsync(mode), "select on live runtime");
            Actual(h, mode);
            var before = h.R.CaptureSnapshot().MotionOutputEvents;
            await h.Send(PacketDecoderTests.Encode(TouchEventType.Down, ++sid, seq++, new TouchSample(0, 0, 0)));
            await h.Send(PacketDecoderTests.Encode(TouchEventType.Move, sid, seq++, new TouchSample(8_000_000, 100, 0)));
            await RuntimeTests.Until(() => h.R.CaptureSnapshot().MotionOutputEvents > before + 3);
            Check(await h.Gui.SelectTouchModeAsync(TouchMode.SmoothBrake), "save while held");
            Equal((TouchMode?)TouchMode.SmoothBrake, h.R.CaptureSnapshot().PendingTouchMode, "busy chain");
            await h.Send(PacketDecoderTests.Encode(TouchEventType.Up, sid, seq++, new TouchSample(24_000_000, 100, 0)));
            await RuntimeTests.Until(() => h.R.CaptureSnapshot().ActiveTouchMode == TouchMode.SmoothBrake);
            Equal("500 Hz", h.R.CaptureSnapshot().NativeOutputCadence, "new M cadence restored");
            Equal(id, h.R.CaptureSnapshot().RunId, "no runtime restart");
            Equal(1, h.MouseCreates, "same fake mouse");
        }
    }
    private static Task Markup()
    {
        var xml=XDocument.Load(Path.Combine(TestPaths.SourceRoot,"windows","Rightpad.Receiver","Views","MotionView.xaml"));
        string markup=xml.ToString();
        foreach(string binding in new[]{"SelectedTouchModeText","ActiveTouchModeText","PendingTouchModeText","CanSelectTouchMode"})
            Check(markup.Contains("{Binding "+binding+"}"),"actual binding "+binding);
        Check(xml.Descendants().Any(x=>(string?)x.Attribute("Click")=="SelectSmoothBrake") && !markup.Contains("SelectCinematic") && !markup.Contains("SelectDirect"),"only current M selectable");
        foreach (string handler in new[] { "SelectReducedInertia", "SelectSteadyFollow" })
            Check(xml.Descendants().Any(x => (string?)x.Attribute("Click") == handler), handler);
        return Task.CompletedTask;
    }
}
