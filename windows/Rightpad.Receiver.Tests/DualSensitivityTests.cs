using System.Diagnostics;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class DualSensitivityTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases =>
    [
        ("dual gain: legacy migration, save isolation and failure", Settings),
        ("dual gain: full desktop click sequence and time boundaries", Full),
        ("dual gain: window identity, clip, suppression, expiry and quiet gaps", Windows),
        ("dual gain: hold through menu, tiny first sample and final UP in all profiles", Contact),
        ("dual gain: activation, late recognition, live edits, stale observation", Lifecycle),
        ("dual gain: exact output and release parity including both C cadences", Parity),
        ("dual gain: isolated observer start, fault, re-enable and shutdown", Observer)
    ];

    private static RuntimeSettings Enabled => RuntimeSettings.Default with
    {
        SensitivityX = 10, SensitivityY = 9, GameSensitivityX = 30, GameSensitivityY = 20,
        AutoSwitchSensitivity = true
    };

    private static async Task Settings()
    {
        string directory = Directory.CreateTempSubdirectory("rp-dual-").FullName;
        try
        {
            var path = Path.Combine(directory, "settings.json");
            const string legacy = """{"sensitivityX":6.954,"sensitivityY":8.1234,"tapMaxDurationMs":300,"tapMovementThresholdPx":8,"clickHoldMs":25,"smoothingTauMs":8,"smoothingSupportMs":85}""";
            File.WriteAllText(path, legacy);
            var loaded = SettingsFileStore.Load(path);
            Check(loaded.Warning == null && !loaded.Settings.AutoSwitchSensitivity, "legacy stays off");
            Equal(legacy, File.ReadAllText(path), "loading never writes");
            var store = new RuntimeSettingsStore(loaded.Settings);
            var vm = new SettingsViewModel(store, new(path));
            Check(vm.SplitAxes && !vm.CanChangeAxes && !vm.HasUnsavedChanges, "different axes expanded");
            vm.SensitivityX.Normalize();
            Equal(("6.954","8.1234"),(vm.SensitivityX.Text,vm.SensitivityY.Text),"legacy values stay exact until changed");
            vm.SensitivityX.Step(1);
            Equal("9",vm.SensitivityX.Text,"stepping legacy gain enters integer range");
            vm.SensitivityX.Restore();
            Equal("6.954",vm.SensitivityX.Text,"restore preserves legacy precision");
            vm.GameY.Text = "24";
            vm.AutoSwitchSensitivity = true;
            Check(await vm.SelectTouchModeAsync(TouchMode.SteadyFollow), "save mode alone");
            store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
            store.ApplySmoothBrake(store.Current.SmoothBrake);
            Check(!SettingsFileStore.Load(path).Settings.AutoSwitchSensitivity &&
                store.Sensitivity.Settings.Activation == null && vm.HasUnsavedChanges, "other writes preserve draft");
            Equal(30d,store.Current.GameSensitivityY,"new game value is only a draft");
            var before = store.Sensitivity.Settings;
            Directory.CreateDirectory(path + ".tmp");
            Check(!await vm.SaveAsync() && vm.CanSave && vm.AutoSwitchSensitivity &&
                store.Sensitivity.Settings == before, "failed write preserves published values and editable draft");
            Directory.Delete(path + ".tmp");
            Check(await vm.SaveAsync(), "retry succeeds");
            var saved = SettingsFileStore.Load(path).Settings;
            Equal((6.954,8.1234,30d,24d,true),(saved.SensitivityX,saved.SensitivityY,saved.GameSensitivityX,
                saved.GameSensitivityY,saved.AutoSwitchSensitivity),"exact committed axes on disk");
            vm.CopyHorizontal(true);
            Check(!vm.CanChangeAxes, "ordinary remains split");
            vm.CopyHorizontal(false);
            vm.ToggleAxes();
            Check(!vm.SplitAxes, "explicit copy allows collapsing");
            vm.NormalDisplay.Text = "10";
            vm.GameDisplay.Step(-1);
            vm.AutoSwitchSensitivity = false;
            Check(await vm.SaveAsync(), "compact edits");
            Equal((10d,10d,28d,28d,false),(store.Current.SensitivityX,store.Current.SensitivityY,
                store.Current.GameSensitivityX,store.Current.GameSensitivityY,store.Current.AutoSwitchSensitivity),"paired edits");
            foreach (string suffix in new[]{"",",\"gameSensitivityY\":31",",\"gameSensitivityY\":\"bad\""})
            {
                File.WriteAllText(path, legacy[..^1]+",\"autoSwitchSensitivity\":true,\"gameSensitivityX\":12"+suffix+"}");
                var bad = SettingsFileStore.Load(path);
                Check(bad.Warning != null && !bad.Settings.AutoSwitchSensitivity &&
                    bad.Settings.GameSensitivityX == 12 && bad.Settings.SensitivityY == 8.1234, "fail closed per field");
            }
        }
        finally { Directory.Delete(directory,true); }
    }

    private static readonly ViewRect Desk = new(-800,0,800,900);
    private static readonly ViewWindow Borderless = new(1,2,3,Desk,Desk);
    private static readonly ViewWindow Small = Borderless with { Client = new(-600,20,700,800) };
    private sealed class Trace
    {
        private readonly ViewRecognition logic = new(new object(),1000);
        public int T;
        public ViewWindow Window = Borderless;
        public ViewDecision Step(int dt, bool visible, int mouse=0, long pad=0, PointerArea area=PointerArea.Full,
            bool fault=false, int cost=0)
        {
            T += dt;
            return logic.Observe(new(T-cost,T,Window,area,visible,mouse,pad),fault);
        }
        public ViewDecision Hold(int ms, bool visible, PointerArea area=PointerArea.Full)
        {
            while (ms>10) { Step(10,visible,area:area); ms-=10; }
            return Step(ms,visible,area:area);
        }
        public void Show(int ms=500) { Step(1,true); Hold(ms,true); }
        public ViewDecision Return(int wait=250, int stable=200, int press=1)
        {
            Step(1,true,press);
            Step(1,true);
            Hold(wait-1,true);
            Step(1,false);
            return Hold(stable,false);
        }
    }

    private static Task Full()
    {
        var t = new Trace();
        Check(t.Hold(4000,false).Permit == null,"hidden startup cannot qualify");
        t.Show(499);
        Check(t.Return(stable:199).Permit == null,"199 ms insufficient");
        var high = t.Step(1,false).Permit;
        Check(high != null, "500, 250, 200 inclusive");
        Check(t.Step(4,false,1,-1).Permit == high,"fire and controller input allowed");
        Check(t.Step(4,true).Permit == null && t.Hold(3000,false).Permit == null,"single visible frame revokes permanently");
        t.Show(498);
        Check(t.Return().Permit == null,"499 ms insufficient");
        t.Show();
        Check(t.Return(251).Permit == null,"251 ms too late");
        t.Show();
        Check(t.Return(press:2).Permit == null,"wrong button");
        t.Show();
        t.Step(4,true,1);
        Check(t.Hold(1000,false).Permit == null,"release not seen while visible");
        t.Show();
        t.Return(stable:120);
        t.Step(1,true);
        Check(t.Hold(2000,false).Permit == null,"candidate cancelled on reappearance");
        t.Show();
        t.Step(1,true,1);
        Check(t.Hold(1000,true).Permit == null && t.Hold(1000,false).Permit == null, "menu click alone");
        return Task.CompletedTask;
    }

    private static Task Windows()
    {
        Equal(PointerArea.Full,Borderless.Area(Desk),"whole desktop");
        Equal(PointerArea.Free,Small.Area(Desk),"free");
        Equal(PointerArea.Client,Small.Area(Small.Client),"locked");
        Equal(PointerArea.Unknown,Small.Area(default),"bad clip");
        var t = new Trace { Window = Small };
        Check(t.Hold(900,false,PointerArea.Client).Permit == null,"lock alone");
        t.Step(4,true,area:PointerArea.Free);
        t.Step(4,false,area:PointerArea.Client);
        Check(t.Hold(200,false,PointerArea.Client).Permit != null,"lock after free");
        Check(t.Step(4,false,area:PointerArea.Free).Permit == null,"unlock immediately revokes");
        foreach (var (gap,pad,ok) in new[]{(16,-1,true),(17,1,false),(17,-1,false),(32,0,true),(33,0,false)})
        {
            var u = new Trace();
            u.Show();
            u.Step(gap,true,pad:pad);
            Equal(ok,u.Return().Permit != null,"visible gap "+gap+" stamp "+pad);
        }
        foreach (var interruption in new Action<Trace>[]
        {
            u => u.Window = Borderless with { Process = 4 },
            u => u.Window = Borderless with { Client = new(0,0,40,50) },
            u => u.Step(4,false,fault:true), u => u.Step(4,false,area:PointerArea.Unknown),
            u => u.Step(17,false,pad:1), u => u.Step(33,false), u => u.Step(17,false,cost:17)
        })
        {
            var u = new Trace(); u.Show();
            Check(u.Return().Permit != null, "qualified before interruption");
            interruption(u);
            Check(u.Step(1,false).Permit == null, "revoked after interruption");
        }
        var v = new Trace(); v.Show(); v.Step(4,true,1); v.Step(17,true);
        Check(v.Hold(500,false).Permit == null,"gap across click");
        return Task.CompletedTask;
    }

    private sealed class Rig : IDisposable
    {
        public readonly RuntimeSettingsStore Store;
        public readonly ViewFeed Feed = new(1_000_000);
        public readonly List<(long Time,int X,int Y)> Output = [];
        public long Now=100_000;
        private uint sequence;
        public readonly ResampledMotion Motion;
        public Rig(MotionProfile profile, RuntimeSettings? initial=null, bool baseline=false)
        {
            Store = new(initial ?? Enabled);
            Motion = new((x,y)=>Output.Add((Now,x,y)),Store.Current.SensitivityX,Store.Current.SensitivityY,()=>Now,1_000_000,
                finiteCriticalMode:MotionMode.M_R1,liveSensitivity:baseline ? null : Store.Sensitivity,viewFeed:baseline ? null : Feed);
            Motion.RequestProfile(profile);
        }
        public void Publish(object? permit, long age=0) => Feed.Publish(new(Store.Sensitivity.Settings.Activation!,
            Now-age,Now-age,permit,false));
        public void Send(TouchEventType type, float x) =>
            Motion.Process(new(new(2,type,1,1,sequence++,1),[new((ulong)Now*1000,x,x)]));
        public void Drain(long until)
        {
            while (Motion.Schedule.Deadline is long due && due<=until)
            {
                Check(due>=Now && due<5_000_000,"bounded monotonic release");
                Now=due;
                Motion.Tick(due, Motion.Schedule.Generation);
            }
            Now=until;
        }
        public void Dispose() => Motion.Dispose();
    }
    private static Task Contact()
    {
        foreach (var profile in Enum.GetValues<MotionProfile>())
        {
            using var r = new Rig(profile);
            r.Publish(new object(),16_000);
            r.Send(TouchEventType.Down,0);
            Equal(profile,r.Motion.ActiveMotionProfile,"actual profile");
            Equal((0d,0d),r.Motion.Pending,"DOWN itself creates no displacement");
            r.Now+=1000;
            r.Send(TouchEventType.Move,1);
            Equal((30d,20d),r.Motion.Pending,"first segment");
            r.Now+=1000;
            r.Publish(null);
            r.Send(TouchEventType.Move,1.125f);
            Equal((31.25,21.125),r.Motion.Pending,"first fine movement in menu");
            r.Now+=1000;
            r.Publish(new object());
            Check(r.Motion.SensitivityStatus().Contains("下次落指 · 游戏视角"),"current and next distinguished");
            r.Send(TouchEventType.Up,1);
            Equal((30d,20d),r.Motion.Pending,"UP remains ordinary");
            using var still = new Rig(profile);
            still.Publish(new object());
            still.Send(TouchEventType.Down,0);
            still.Publish(null);
            still.Now+=1000;
            still.Publish(new object());
            still.Send(TouchEventType.Up,.125f);
            Equal((1.25,1.125),still.Motion.Pending,"menu and return between packets, including final UP");
        }
        return Task.CompletedTask;
    }
    private static Task Lifecycle()
    {
        using var r = new Rig(MotionProfile.Normal);
        var permit = new object();
        r.Publish(permit,16_001);
        r.Send(TouchEventType.Down,0);
        r.Now+=1000;
        r.Publish(permit);
        r.Send(TouchEventType.Up,1);
        Equal((10d,9d),r.Motion.Pending,"no late upgrade");
        r.Drain(200_000);
        r.Publish(permit);
        r.Send(TouchEventType.Down,1);
        r.Store.Publish(Enabled with {GameSensitivityX=15,GameSensitivityY=11});
        r.Now+=1000;
        r.Send(TouchEventType.Move,2);
        Equal((15d,11d),r.Motion.Pending,"next contact, next displacement uses saved game pair");
        r.Store.Publish(Enabled with {AutoSwitchSensitivity=false});
        r.Store.Publish(Enabled);
        r.Now+=1000;
        r.Send(TouchEventType.Move,3);
        Equal((25d,20d),r.Motion.Pending,"off/on cannot resurrect old observations");
        r.Publish(new object());
        r.Now+=1000;
        r.Send(TouchEventType.Up,4);
        Equal((35d,29d),r.Motion.Pending,"still ordinary");
        using var s = new Rig(MotionProfile.Normal);
        s.Publish(permit);
        s.Send(TouchEventType.Down,0);
        s.Now+=32_000;
        s.Send(TouchEventType.Move,1);
        Equal((30d,20d),s.Motion.Pending,"held 32 ms inclusive");
        s.Now++;
        s.Send(TouchEventType.Move,2);
        Equal((40d,29d),s.Motion.Pending,"held stale");
        return Task.CompletedTask;
    }
    private static Task Parity()
    {
        foreach (var profile in Enum.GetValues<MotionProfile>())
        foreach (var cadence in profile is MotionProfile.Cinematic or MotionProfile.SmoothBrake ? Enum.GetValues<Cz1Cadence>() : [Cz1Cadences.Default])
        foreach (bool high in new[]{false,true})
        {
            var fixedGain=Enabled with {AutoSwitchSensitivity=false,SensitivityX=high?30:10,SensitivityY=high?20:9};
            using var reference=new Rig(profile,fixedGain,baseline:true);
            using var actual=new Rig(profile,high?Enabled:fixedGain);
            foreach(var r in new[]{reference,actual})
            {
                if (profile == MotionProfile.SmoothBrake)
                    r.Motion.RequestSmoothBrake(new(SmoothBrakeParameters.Default, cadence));
                else r.Motion.RequestCz1Cadence(cadence);
                var p=new object();
                for(int i=0;i<=30;i++)
                {
                    r.Drain(100_000+i*4000);
                    if(high) r.Publish(p);
                    r.Send(i==0?TouchEventType.Down:i==30?TouchEventType.Up:TouchEventType.Move,i<6 ? -i : i*2-16);
                }
                r.Publish(null);
                r.Drain(4_000_000);
                Check(r.Motion.Schedule.Deadline == null && r.Output.Any(o=>o.Time>220_000), "output after release settles");
                if(profile==MotionProfile.Cinematic)
                    Check(r.Output.Any(o=>o.Time>240_000),"C-Z1 glide exercised beyond reconstruction");
            }
            Check(reference.Output.SequenceEqual(actual.Output),$"all times and deltas {profile} {cadence} {high}");
        }
        return Task.CompletedTask;
    }
    private static Task Observer()
    {
        var store=new RuntimeSettingsStore();
        var feed=new ViewFeed(Stopwatch.Frequency);
        int reads=0;
        using var worker=new WindowsViewObserver(store,feed,()=>0,start=>
        {
            Interlocked.Increment(ref reads);
            return new(start,Stopwatch.GetTimestamp(),default,PointerArea.Unknown,false,-1,-1);
        });
        Equal(0,Volatile.Read(ref reads),"disabled by default");
        bool FaultObserved() => feed.Fresh(store.Sensitivity.Settings,Stopwatch.GetTimestamp(),false)?.Fault==true;
        store.Publish(Enabled);
        Check(SpinWait.SpinUntil(FaultObserved,2000),"worker publishes injected fault");
        store.Publish(RuntimeSettings.Default);
        Check(!FaultObserved(),"disabled discards old generation");
        store.Publish(Enabled);
        Check(SpinWait.SpinUntil(FaultObserved,2000),"fresh activation");
        worker.Dispose();
        Check(!FaultObserved(),"shutdown revokes");
        return Task.CompletedTask;
    }
}
