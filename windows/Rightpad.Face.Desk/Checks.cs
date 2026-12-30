#if !DESK_CHECK
#error Never link tests into the local application.
#endif
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Portable;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private static long time = 1_000_000;
    private static string Folder(string name) => Path.Combine(Program.Scratch, "verification", name);
    private static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    private void Click(string name)
    {
        var b = buttons[name];
        Expect(b.IsEnabled, "Disabled " + name);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            time += 25_000;
            source.Tick();
            Step();
        }
    }

    private void Snapshot(string? name, int w = 1480, int h = 830)
    {
        var size = new Size(w,h);
        Fit(size); Measure(size); Arrange(new Rect(size)); UpdateLayout();
        Expect(PresentationSource.FromVisual(this) == null, "Detached only");
        var rects = new List<Rect>();
        foreach (var (id,b) in buttons)
        {
            var rect = new Rect(b.TranslatePoint(default,this),b.RenderSize);
            Expect(rect.Left >= 0 && rect.Top >= 0 && rect.Right <= w && rect.Bottom <= h &&
                rect.Width >= 72 && rect.Height >= 48 && !string.IsNullOrEmpty(AutomationProperties.GetName(b)),
                $"Bounds {id} {rect} at {w}x{h}");
            Expect(!rects.Any(r => Rect.Intersect(r,rect) is {Width:>0,Height:>0}), "Overlap " + id);
            rects.Add(rect);
            if (id == "confirm")
                Expect(rect.Bottom <= Body.TranslatePoint(new Point(0,Body.ActualHeight),this).Y, "Confirmation clipped");
            if (!b.IsEnabled) continue;
            var hit = VisualTreeHelper.HitTest(this,new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2));
            Expect(hit != null && (hit.VisualHit == b || b.IsAncestorOf(hit.VisualHit)), "Hit " + id);
        }
        if (name == null) return;
        var bitmap = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bitmap.Render(this);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Open(Path.Combine(Program.Root,"evidence",name+".png"),FileMode.CreateNew);
        png.Save(file);
    }

    private static Panel TestPanel(string name, Func<LocalStore>? open = null, Func<bool>? available = null) =>
        new(new ActionSettings(Folder(name)), open ?? Program.Store, available ?? (() => true), () => time);

    private static readonly Plan Custom = new(new(new(BindingKind.Keyboard,"G"),true,Hold,10,35),
        new(new(BindingKind.Mouse,"X1"),true,Toggle),new(MouseSeconds:31));

    private static void Persistence(bool reopen)
    {
        int opens = 0;
        using var p = TestPanel("saved", () => { opens++; return Program.Store(); });
        string disk = Path.Combine(Folder("saved"),"actions.json");
        var first = p.session.Read();
        Expect(first.Phase == Phase.Paused && !first.Any && first.Light == None &&
            first.Changes == 0 && !p.source.Loaded && opens == 0, "No auto-run, restoration or model read");
        if (!reopen)
        {
            Expect(!File.Exists(disk) && first.Plan == Plan.DefaultTaps, "Defaults");
            p.Snapshot("01-ready");
            p.Click("key0");
            foreach (var (w,h) in new[]{(780,510),(1000,630),(1120,680),(1280,710),(1480,830),(1672,941),(1920,1080)})
                p.Snapshot(null,w,h);
            Expect(!p.buttons["bindB"].IsEnabled, "Other eye reserved");
            p.Click("next"); p.Click("prev"); p.Click("typeKeyboard"); p.Click("group0");
            p.Snapshot("02-keys",780,510);
            p.Click("bindG"); p.Click("limits"); p.Click("by10"); p.Click("fieldTapLength"); p.Click("by10");
            p.Click("fieldMouse"); p.Click("by1"); p.Click("apply"); p.Click("modeHold");
            p.Click("key1"); p.Click("typeMouse"); p.Click("bindX1"); p.Click("modeToggle");
            p.Snapshot("03-draft");
            Expect(p.session.Read().Plan == Custom && p.Dirty && !p.PowerButton.IsEnabled &&
                !File.Exists(disk) && p.settings.Saved == Plan.DefaultTaps, "Draft must not start or publish");
            p.Click("save");
            Expect(!p.Dirty && p.settings.Saved == Custom && new ActionSettings(Folder("saved")).Load() == Custom,
                "First save");
            p.Click("power"); p.Frames(16); p.Click("right"); p.Frames(12);
            p.Click("rest"); p.Frames(12); p.Click("left"); p.Frames(12);
            Expect(p.session.Read() is { LeftOwner.Mode: Hold, RightOwner.Mode: Toggle }, "Close while held");
            p.Click("exit");
            Expect(p.disposed && p.session.Summary().Complete && !p.session.Read().Any && opens == 0, "Exit audit");
            Console.WriteLine("PASS first process, defaults, 7 sizes, keyboard/mouse, draft, save, exit with hold and toggle");
        }
        else
        {
            Expect(first.Plan == Custom && p.settings.Saved == Custom && !p.started && !p.Dirty,
                "New process did not restore actions");
            p.Snapshot("04-reopen");
            var prior = File.ReadAllBytes(disk);
            p.Click("enable1"); p.Click("undo");
            Expect(p.session.Read().Plan == Custom, "Undo");
            // Undo leaves the right card selected. Explicitly edit the left binding.
            p.Click("side0"); p.Click("modeTap");
            using (File.Open(disk,FileMode.Open,FileAccess.Read,FileShare.Read))
                p.Click("save");
            Expect(p.problem != null && p.Dirty && !p.PowerButton.IsEnabled && p.settings.Saved == Custom &&
                File.ReadAllBytes(disk).SequenceEqual(prior) && Directory.GetFiles(Folder("saved")).Length == 1,
                "Locked file must survive");
            p.Snapshot("05-write-error",780,510);
            p.Click("save");
            Expect(p.problem == null && !p.Dirty && new ActionSettings(Folder("saved")).Load() ==
                Custom.Set(Left,Custom.LeftEye with {Mode=Tap}), "Retry replace");
            p.Click("enable0"); p.Click("enable1"); p.Click("save");
            Expect(!p.PowerButton.IsEnabled, "Both disabled");
            p.Click("enable0"); p.Click("undo");
            Expect(!p.session.Read().Plan.LeftEye.Enabled && opens == 0, "No auto model");
            p.Click("exit");
            Console.WriteLine("PASS second process, exact reload, no active state, write denial, retry, undo, disabled");
        }
    }

    private static void Invalid()
    {
        var store = new ActionSettings(Folder("invalid"));
        var plan = store.Load();
        store.Save(plan);
        var path = Path.Combine(Folder("invalid"),"actions.json");
        var bytes = File.ReadAllBytes(path);
        var json = System.Text.Encoding.UTF8.GetString(bytes);
        foreach (var bad in new[]{ "{}", json[..^1], json.Replace("\"Version\":1","\"Version\":2"),
            json.Replace("\"Tap\"","\"HoldSomething\""), json.Replace("\"Key\":\"B\"","\"Key\":\"A\""),
            json.Replace("\"TapMs\":25","\"TapMs\":0"), json.Replace("\"MouseSeconds\":30","\"MouseSeconds\":121"),
            json.Replace("\"Enabled\":true","\"Enabled\":true,\"Enabled\":true"), new string('x',4097) })
        {
            Expect(bad != json, "Corruption injection");
            File.WriteAllText(path,bad);
            using var p = TestPanel("invalid");
            Expect(p.settings.Saved == null && !p.CanEdit && !p.PowerButton.IsEnabled && p.problem != null,
                "Invalid settings activated");
            if (bad == "{}") p.Snapshot("06-invalid");
            Expect(File.ReadAllText(path) == bad, "Invalid file overwritten");
            File.WriteAllBytes(path,bytes); p.Click("retry");
            Expect(p.settings.Saved == plan && p.PowerButton.IsEnabled, "Retry read");
        }
        var other = new ActionSettings(Folder("invalid"));
        other.Load(); other.Save(Custom);
        bool conflict = false;
        try { store.Save(plan); } catch (IOException) { conflict = true; }
        Expect(conflict && other.Load() == Custom, "Changed settings overwrite");
        int calls = 0;
        using var m = TestPanel("model", () => ++calls switch {
            1 => LocalStore.Generated(Path.Combine(Program.Scratch,"copies","only")),
            2 => LocalStore.Generated(Path.Combine(Program.Scratch,"copies","missing")),
            _ => Program.Store()
        });
        m.Click("load");
        Expect(m.problem != null && !m.source.Loaded && calls == 1, "Wrong TCN fallback");
        m.Snapshot("07-model-error");
        m.Click("load");
        Expect(m.problem != null && !m.source.Loaded && calls == 2, "Missing model fallback");
        m.Click("load");
        Expect(m.problem == null && m.source.Loaded && calls == 3, "Model recovery");
        m.Click("stop");
        Expect(!m.source.Loaded && !m.started, "Unload from idle");
        Console.WriteLine("PASS nine corruptions, concurrent change, incompatible and missing TCN, explicit recovery");
    }

    private static void Workflow()
    {
        bool desktop = true;
        using var p = TestPanel("workflow",available: () => desktop);
        p.Click("load"); p.Click("power"); p.Frames(24);
        Expect(p.source.Loaded && p.session.Read().Target == 1, "CPU ready");
        p.Click("left"); p.Frames(16); p.Snapshot("08-left");
        p.Click("rest"); p.Frames(12); p.Click("right"); p.Frames(24);
        Expect(p.session.Summary() is { L.Taps:1, L.Released:1, R.Taps:1, R.Released:1, Complete:true },
            "Long closures must each emit one tap");
        var old = p.session.Read().Version;
        p.Click("modeHold");
        Expect(p.session.Read().Phase == Phase.Paused && !p.session.Read().Any && p.Dirty, "Pause before edit");
        p.Click("side1"); p.Click("modeToggle"); p.Click("save");
        p.Snapshot("09-paused");
        p.Click("power"); p.Frames(12); p.Snapshot("10-confirm",780,510);
        Expect(p.session.Read().NeedConfirmation && !p.session.Read().Any, "No automatic rearm");
        p.Click("confirm"); p.Frames(16);
        p.source.Set(Left,old); p.Frames(12);
        Expect(!p.session.Read().Any, "Stale command");
        p.Click("right"); p.Frames(12); p.Click("rest"); p.Frames(12); p.Click("left"); p.Frames(12);
        p.Snapshot("11-mixed");
        var v = p.session.Read();
        Expect(v is {LeftOwner.Mode:Hold,RightOwner.Mode:Toggle}, "Both holders");
        p.Deactivate(); p.Frames(20);
        Expect(p.session.Read().LeftOwner == v.LeftOwner && p.session.Read().RightOwner == v.RightOwner,
            "Ordinary background transition");
        p.Click("power");
        Expect(!p.session.Read().Any && p.session.Summary().Complete, "Pause releases both");
        p.Click("power"); p.Frames(12); p.Click("confirm"); p.Frames(12);
        Expect(!p.session.Read().Any, "No replay after resume");
        p.Click("left"); p.Frames(12);
        Expect(p.session.Read().Any, "Hold after resume");
        p.Click("binding"); p.Click("next"); p.Click("release");
        Expect(!p.session.Read().Any && p.picker, "Release from picker");
        p.Click("back"); p.Frames(12);
        p.Click("left"); p.Frames(12); p.Click("binding"); p.Click("bindX");
        Expect(p.Dirty && p.session.Read() is {Any:false,Phase:Phase.Paused}, "Rebind while down");
        p.Click("undo"); p.Click("power"); p.Frames(12); p.Click("confirm"); p.Frames(12);
        p.Click("right"); p.Frames(12);
        Expect(p.session.Read().RightOwner != null, "Toggle before expiry");
        time += Ticket.Deadline; p.Step();
        Expect(p.session.Read() is {Any:false,NeedConfirmation:true,Reason:Cause.Expired}, "100 ms");
        p.Frames(8); p.Click("confirm"); p.Frames(12); p.Click("right"); p.Frames(12);
        desktop = false; p.Deactivate();
        Expect(p.session.Read() is {Phase:Phase.Faulted, Reason:Cause.Control, Any:false} &&
            !p.source.Loaded, "Desktop safety");
        Expect(p.session.Summary().Complete, "Release count on desktop loss " + p.session.Summary().Report(0));
        p.Snapshot("12-interrupted");
        desktop = true; p.Click("stop");
        for (int i = 0; i < 4; i++)
        {
            p.Click("load"); p.Click("power"); p.Frames(24);
            p.Click("left"); p.Frames(12);
            var before = p.session;
            Expect(before.Read().Any, "Held before stop");
            p.Click("stop");
            Expect(before.Read() is {Phase:Phase.Closed, Any:false} && before.Summary().Complete &&
                p.session.Read().Changes == 0 && !p.source.Loaded && !p.started, "In-place restart");
        }
        Console.WriteLine("PASS constructed CPU stream, taps, holds, toggle, background, pause, confirmation, expiry, release, rebind, desktop, four restarts");
    }

    private static void Protection()
    {
        bool desktop = true;
        using var p = TestPanel("protection", available: () => desktop);
        p.Click("binding"); p.Click("typeMouse"); p.Click("bindLeft"); p.Click("modeHold");
        p.Click("limits"); p.Click("fieldMouse");
        for (int i = 0; i < 3; i++) p.Click("by-10");
        p.Click("apply"); p.Click("save");
        Expect(p.settings.Saved!.Safety.MouseSeconds == 1, "Mouse setting");
        p.Click("power"); p.Frames(12); p.Click("left"); p.Frames(36);
        Expect(p.session.Read().Any, "Mouse before timeout");
        p.Frames(16);
        Expect(p.session.Read() is { Reason:Cause.MouseTimeout, Any:false } &&
            p.session.Summary().L is { Holds:1, Released:1 }, "Mouse protection");
        p.Click("left"); p.Frames(8); p.Click("binding"); p.Click("power");
        Expect(p.picker && p.session.Read() is {Phase:Phase.Paused, Any:false}, "Pause from picker");
        p.Click("back"); p.Click("power"); p.Frames(8); p.Click("confirm"); p.Frames(12);
        p.Click("left"); p.Frames(8);
        Expect(p.session.Read().Any, "Mouse after resume");
        p.Deactivate(); desktop = false;
        p.Frames(11);
        Expect(p.session.Read() is {Phase:Phase.Faulted, Reason:Cause.Control, Any:false} &&
            p.session.Summary().Complete, "Lock after deactivation");
        desktop = true;
        p.Click("stop"); p.Click("power"); p.Frames(16); p.Click("left"); p.Frames(8);
        Expect(p.session.Read().Any, "Missing hold before stall");
        // The window still responds, but the input producer no longer advances.
        time += 99_999; p.Step();
        Expect(p.session.Read().Any, "Premature release");
        time++; p.Step();
        Expect(p.session.Read() is {Reason:Cause.Expired, Any:false, NeedConfirmation:true}, "Freshness");
        for (int j = 0; j < 24; j++) { time += 100_000; p.Step(); }
        Expect(p.session.Read() is {Phase:Phase.Faulted, Reason:Cause.NoProgress, Any:false} &&
            p.session.Summary().L.Released == 1, "Frozen producer");
        p.Click("stop");
        p.Click("power"); p.Frames(12); p.Click("left"); p.Frames(8);
        var old = p.session.Read();
        Expect(old.Any, "Before invalid prediction");
        time += 25_000;
        p.session.Submit(new(old.Version,new(1,999,time,999,0),1,Sight.Visible,null));
        p.Step();
        Expect(p.session.Read() is {Phase:Phase.Faulted, Reason:Cause.Prediction, Any:false}
            && p.session.Summary().Complete, "Invalid prediction");
        Console.WriteLine("PASS mouse protection, pause from picker, lock after deactivation, 99999/100000 us, stalled producer, invalid prediction");
    }

    private static void RealTime()
    {
        using var p = new Panel(new ActionSettings(Folder("actual")), Program.Store, () => true);
        void WaitFor(Func<bool> ready)
        {
            var frame = new DispatcherFrame();
            long end = Session.Micros() + 3_000_000;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
            timer.Tick += (_,_) => { if (ready() || Session.Micros() > end) frame.Continue = false; };
            timer.Start();
            try { Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            Expect(ready() && PresentationSource.FromVisual(p) == null, "Real clock " + p.session.Read().Reason);
        }
        try
        {
            p.Click("modeHold"); p.Click("save"); p.Click("load"); p.Click("power");
            WaitFor(() => p.session.Summary().Frames > 10 && p.buttons["left"].IsEnabled);
            p.Click("left"); WaitFor(() => p.session.Read().Any);
            p.Deactivate();
            int prior = p.session.Summary().Frames;
            WaitFor(() => p.session.Summary().Frames >= prior + 42);
            Expect(p.session.Read().Any && p.session.Summary().L.Holds == 1, "Background CPU");
            p.Click("power");
            Expect(!p.source.Active && !p.session.Read().Any, "Paused worker");
            p.Click("power"); WaitFor(() => p.buttons.ContainsKey("confirm"));
            p.Click("confirm"); WaitFor(() => p.session.Summary().Frames > prior + 54);
            p.Click("left"); WaitFor(() => p.session.Read().Any);
            // Block only this detached dispatcher. The producer cannot impersonate a UI pulse.
            Thread.Sleep(750);
            Expect(p.session.Read() is {Phase:Phase.Faulted,Reason:Cause.Heartbeat,Any:false}, "Independent wake");
            p.Step(); p.Click("stop"); p.Click("power");
            WaitFor(() => p.session.Summary().Frames >= 10);
            p.Click("left"); WaitFor(() => p.session.Read().Any);
            p.Click("exit");
            Expect(p.session.Read().Phase == Phase.Closed && p.session.Summary().Complete &&
                !p.source.Active && !p.source.Loaded && !p.loop.IsEnabled, "Real worker cleanup");
        }
        finally { p.Shutdown(); }
        Console.WriteLine("PASS detached dispatcher, live timer, background producer, heartbeat expiry, stop, restart, exit");
    }

    internal static int Check(string arg)
    {
        switch (arg)
        {
            case "--first": Persistence(false); break;
            case "--reopen": Persistence(true); break;
            case "--verify": Invalid(); Workflow(); Protection(); RealTime(); break;
            default: return 64;
        }
        return 0;
    }
}
