#if !DESK_CHECK
#error Never link tests into the local application.
#endif
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Step = Rightpad.Face.Tcn.Phase;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.EyeActions;

internal static class Examples
{
    internal static Frame Generate(VersionTag version, Ticket key, Step phase)
    {
        Span<float> scores = stackalloc float[7];
        scores.Clear();
        if (phase != Step.Uncertain) scores[(int)phase] = 8;
        return Frame.FromLogits(version, key, 1, Sight.Visible, scores);
    }
}

internal sealed partial class Panel
{
    private long displayOffset;
    private static string Folder(string name) => Path.Combine(Program.Scratch, name);
    private static Panel TestPanel(string name, bool supervised = false) =>
        new(new ActionSettings(Folder(name)), () => true, supervised);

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


    internal static byte[] Drawing = [];

    private void WaitFor(Func<bool> ready, string what, int seconds = 12)
    {
        var frame = new DispatcherFrame();
        long end = Session.Micros() + seconds*1_000_000L;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        timer.Tick += (_,_) => { if (ready() || stage == Stage.Done || Session.Micros() > end) frame.Continue = false; };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Expect(ready() && PresentationSource.FromVisual(this) == null,
            $"{what} {stage} {session.Read().Reason} {problem} {session.Summary().Report(0)}");
    }

    private void Start()
    {
        Click("power");
        WaitFor(() => stage == Stage.Active && session.Summary().Frames > 27,
            "First accepted frames",30);
    }

    private void More(int count)
    {
        int n = session.Summary().Frames;
        WaitFor(()=>session.Summary().Frames >= n + count,"Additional frames");
    }

    internal static DrawingPath? PathCheck;
    internal sealed class DrawingPath(byte[][] pictures)
    {
        internal volatile int Index;
        internal byte[] Current => pictures[Index];
        internal readonly List<Tcn.Phase> Decided = [];
        private readonly List<(long At,float[] Pixels)> inputs = [];
        internal void Observe(long at, ReadOnlySpan<float> pair) => inputs.Add((at,pair.ToArray()));
        internal void Compare(Totals totals)
        {
            Expect(inputs.Count == totals.Frames && Decided.Count == inputs.Count &&
                totals.Frames > 110 && totals.Lost == 0,"Direct frame count");
            using var reference = Program.Store().OpenTcnStream();
            var cycle = new Tcn.Cycle();
            int left = 0, right = 0;
            double leftChange = 0, rightChange = 0;
            for (int i=0;i<inputs.Count;i++)
            {
                var (key,pixels) = inputs[i];
                var phase = (Tcn.Phase)reference.Observe(pixels,key).Phase;
                Expect(phase == Decided[i],"Earlier model invocation differs");
                var result = cycle.Receive(key,phase);
                if (result.Start == Left) left++;
                if (result.Start == Right) right++;
                double l = 0, r = 0;
                for (int j=0;j<EyeCrop.Size;j++)
                {
                    l += Math.Abs(pixels[j]-inputs[0].Pixels[j]);
                    r += Math.Abs(pixels[EyeCrop.Size+j]-inputs[0].Pixels[EyeCrop.Size+j]);
                }
                leftChange = Math.Max(leftChange,l);
                rightChange = Math.Max(rightChange,r);
            }
            Expect(leftChange > 1 && rightChange > 1 && left == totals.L.Lights && right == totals.R.Lights,
                "Changed eye pixels and reference starts");
            Console.WriteLine($"PASS direct unmodified drawing crops, both inputs change, {inputs.Count} phases and both lamp counts match sequential reference");
        }
        internal void Clear()
        {
            foreach (var item in inputs) Array.Clear(item.Pixels);
            foreach (var picture in pictures.Skip(1)) Array.Clear(picture);
        }
    }

    private static void DirectImages()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Program.Scratch,"direct")).FullName;
        var path = PathCheck = new DrawingPath([Drawing,DrawnFace.Create(folder,1),DrawnFace.Create(folder,2),DrawnFace.Create(folder,3)]);
        using var p = TestPanel("direct",true);
        try
        {
            p.Start();
            foreach (int index in new[]{1,0,2,0,3,0})
            {
                path.Index = index;
                p.More(21);
            }
            p.Click("stop");
            p.WaitFor(()=>p.stage == Stage.Done,"Direct images close");
            Expect(p.problem == null && p.source == null && p.session.Summary().Complete,"Direct images");
            path.Compare(p.session.Summary());
            Expect(p.session.ContinuityReport().Episodes == 0 && p.notices == 0,"Uninterrupted illustrations");
            p.Snapshot("07-dark",780,510);
            p.Click("exit");
            p.Finish();
        }
        finally
        {
            p.source?.Dispose();
            PathCheck = null;
            path.Clear();
        }
    }

    private static void Inputs()
    {
        var oldPixels = new byte[FrameBridge.Reduced];
        var newPixels = new byte[FrameBridge.Reduced];
        var prior = new Camera.VideoRotation(1920,1080);
        var current = new PixelKernel();
        var folder = Directory.CreateDirectory(Folder("rotation")).FullName;
        for (int state=0;state<4;state++)
        {
            byte[] raw = state == 0 ? Drawing : DrawnFace.Create(folder,state);
            try
            {
                FrameBridge.Reduce(raw,oldPixels);
                PixelKernel.Reduce(raw,newPixels);
                Expect(newPixels.AsSpan().SequenceEqual(oldPixels),"UHD reduction");
                Expect(prior.Apply(oldPixels,EyeCrop.Angle).AsSpan().SequenceEqual(current.Rotate(newPixels)),
                    "Locator image");
            }
            finally
            {
                if (state != 0) Array.Clear(raw);
                prior.Clear(); current.Clear(); Array.Clear(oldPixels); Array.Clear(newPixels);
            }
        }
        Console.WriteLine("PASS reduction and rotation identical to the earlier path, 4 UHD illustrations");
    }

    private static void Dark()
    {
        long now = 1_000_000, n = 0;
        using var s = new Session(()=>now);
        Expect(s.Apply(s.Read().Version,Plan.DefaultTaps) && s.Resume(s.Read().Version),"Prepare");
        void Emit(Tcn.Phase phase, int repeat)
        {
            for (int i=0;i<repeat;i++)
            {
                now += 16_667;
                s.Pulse(s.Read().Version);
                n++;
                s.Submit(new(s.Read().Version,new(1,n,now,n,(int)(n%3)),1,Sight.Visible,phase));
            }
        }
        Emit(Tcn.Phase.Uncertain,3); // Acquire the target.
        Emit(Tcn.Phase.Rest,5);
        Expect(s.Counts().Frames[0] == 5 && s.Counts().NoLight.Contains("未判出"),"No unilateral evidence");
        Emit(Tcn.Phase.Left,2);
        Emit(Tcn.Phase.Uncertain,2);
        Expect(s.Counts().Longest[1] == 2 && s.Counts().NoLight.Contains("未形成"),"Short evidence");
        Emit(Tcn.Phase.Block,1);
        Emit(Tcn.Phase.Right,3);
        Expect(s.Counts().Denied[(int)Tcn.Reason.Veto] == 1 && s.Counts().NoLight.Contains("未放行")
            && s.Summary() is { L.Lights:0, R.Lights:0, Complete:true } && s.Counts().Matches(s.Summary()),
            "Veto without light");
        Emit(Tcn.Phase.Rest,6);
        Emit(Tcn.Phase.Left,5);
        Emit(Tcn.Phase.Rest,8);
        Emit(Tcn.Phase.Right,5);
        Emit(Tcn.Phase.Rest,8);
        Expect(s.Counts().Matches(s.Summary()) && s.Summary() is { L.Taps:1, R.Taps:1, Complete:true } &&
            s.Counts().ByRest == 2,"Positive controls");
        Console.WriteLine("PASS no direction, incomplete evidence, blocked direction, both positive controls");
    }

    private void Exercise()
    {
        Expect(source==null && session.Read().Plan==Plan.DefaultTaps,"Default taps");
        Snapshot("08-ready");
        Snapshot("09-compact",780,510);
        Click("modeHold"); Click("save");
        Start();
        var run=source!;
        run.Pose=Left;
        WaitFor(()=>session.Read().Any,"Hold acquired");
        Step();
        Snapshot("10-active");
        for(int i=1;i<=4;i++)
        {
            run.Lose=true;
            WaitFor(()=>session.Read() is {Target:0, Any:false} && session.ContinuityReport().Episodes==i,
                "Missing frame releases");
            Expect(session.Summary().L is {Released:1,Holds:1},"Immediate balanced release");
            run.Pose=None;
            run.Lose=false;
            WaitFor(()=>session.ContinuityReport().Automatic==i,"Automatic reacquisition");
            More(15);
            Expect(!session.Read().Any && notices==0 && session.Summary().L.Lights==1,"No replay");
        }
        run.Reject=true;
        WaitFor(()=>session.ContinuityReport().Manual==1,"Rejected target");
        run.Reject=false;
        WaitFor(()=>buttons.ContainsKey("confirm"),"Manual notice");
        Snapshot("11-confirm",780,510);
        // Compare the mounted control only after switching to compact layout.
        var button=buttons["confirm"];
        RememberPress();
        run.Lose=true;
        WaitFor(()=>rendered.Confirmation==null,"Candidate lost");
        Expect(confirming && buttons["confirm"]==button,"No flicker");
        run.Lose=false;
        WaitFor(()=>rendered.Confirmation!=null,"Candidate returned");
        Click("confirm");
        Expect(retryConfirmation && session.Read().Target==0 && notices==1,"Old press cannot confirm");
        Click("confirm");
        More(22);
        Expect(session.ContinuityReport() is {Automatic:4,Manual:1,Confirmed:1},"Recovery accounting");
        Deactivate();
        run.Pose=Right;
        WaitFor(()=>session.Summary().R.Released==1,"Right tap");
        RecordBackground(false);
        Click("power");
        Expect(background>0 && !session.Read().Any,"Background and pause");
        Snapshot("12-pause",780,510);
        run.Pose=None;
        Click("power");
        WaitFor(()=>buttons.ContainsKey("confirm"),"Resume confirmation");
        Click("confirm");
        More(20);
        Click("share");
        WaitFor(()=>stage==Stage.Done,"Clean close");
        Expect(share && disposed && problem==null && !loop.IsEnabled && notices==2 &&
            session.Summary() is {Complete:true,L.Lights:1,R.Lights:1,R.Taps:1,Pauses:1} &&
            session.Counts().Matches(session.Summary()),"Handback and totals");
        Finish();
        Console.WriteLine("PASS single CPU, immediate release, four automatic recoveries, no replay, stable prompt, stale press rejected, hold/tap, pause, background, handback");
    }

    private static readonly Plan Custom = new(new(new(BindingKind.Keyboard,"G"),true,Hold,10,35),
        new(new(BindingKind.Mouse,"X1"),true,Toggle),new(MouseSeconds:31));

    private static void Persistence(bool reopen)
    {
        using var p = TestPanel("desk");
        string disk = Path.Combine(Program.Settings,"actions.json");
        var first = p.session.Read();
        Expect(first.Phase == Phase.Paused && !first.Any && first.Light == None &&
            first.Changes == 0 && p.source == null && Program.Opens == 0, "No auto-run, restoration or model read");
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
            Expect(!p.Dirty && p.settings.Saved == Custom && new ActionSettings(Program.Settings).Load() == Custom,
                "First save");
            try
            {
                p.Start();
                p.source!.Pose = Right;
                p.WaitFor(() => p.session.Read().RightOwner?.Mode == Toggle,"Right locked");
                p.source.Pose = None;
                p.More(18);
                p.source.Pose = Left;
                p.WaitFor(() => p.session.Read().LeftOwner?.Mode == Hold,"Left held");
                Expect(p.session.Read().RightOwner?.Mode == Toggle, "Both owners");
                p.Click("exit");
                p.WaitFor(() => p.stage == Stage.Done, "Exit with active owners");
                Expect(p.disposed && p.source == null && p.session.Summary().Complete &&
                    !p.session.Read().Any && !p.loop.IsEnabled && !p.share,"Exit audit");
                p.Finish();
            }
            finally { p.source?.Dispose(); }
            Console.WriteLine("PASS first process defaults, seven sizes, keyboard/mouse, explicit save, exit with hold and toggle");
        }
        else
        {
            Expect(first.Plan == Custom && p.settings.Saved == Custom && p.stage == Stage.Idle && !p.Dirty,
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
                File.ReadAllBytes(disk).SequenceEqual(prior) && Directory.GetFiles(Program.Settings).Length == 1,
                "Locked file must survive");
            p.Snapshot("05-write-error",780,510);
            p.Click("save");
            Expect(p.problem == null && !p.Dirty && new ActionSettings(Program.Settings).Load() ==
                Custom.Set(Left,Custom.LeftEye with {Mode=Tap}), "Retry replace");
            p.Click("enable0"); p.Click("enable1"); p.Click("save");
            Expect(!p.PowerButton.IsEnabled, "Both disabled");
            p.Click("enable0"); p.Click("undo");
            Expect(!p.session.Read().Plan.LeftEye.Enabled && Program.Opens == 0, "No auto model");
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
        Console.WriteLine("PASS malformed settings, blocked start, retry and concurrent change guard");
    }

    private void StopAndReturn()
    {
        var old = session;
        Click("stop");
        Expect(!old.Read().Any && !PowerButton.IsEnabled, "Immediate close fence");
        WaitFor(() => stage == Stage.Done, "Stopped");
        Expect(source == null && !loop.IsEnabled && old.Summary().Complete && problem == null &&
            !buttons.ContainsKey("share"), "Unsupervised stop");
        Click("back");
        Expect(IdleAfter(old), "New session after shutdown");
    }

    private bool IdleAfter(Session old) => source == null && !loop.IsEnabled && !confirming &&
        session.Read() is {Phase:Phase.Paused,Any:false,Target:0,Changes:0,Confirmation:null} fresh &&
        fresh.Version.Run != old.Read().Version.Run && session.Summary().Frames == 0 &&
        fresh.Light == None && notices == 0 && result == null && diagnostic == null && !share;

    private void Cycles()
    {
        Click("modeHold"); Click("save");
        Start();
        var old = session;
        var first = source!;
        first.Pose = Left;
        WaitFor(() => session.Read().Any, "Holding");
        // Editing a live binding pauses and releases. The paused worker must
        // not run on the draft or continue when it is merely saved.
        Click("modeToggle");
        var count = session.Summary().Frames;
        Expect(Dirty && !PowerButton.IsEnabled && session.Read() is {Any:false,Phase:Phase.Paused}, "Paused edit");
        Click("save");
        Expect(!Dirty && session.Summary().Frames == count && session.Read().Phase == Phase.Paused,"No auto resume");
        first.Pose = None;
        Click("power");
        WaitFor(() => buttons.ContainsKey("confirm"),"Manual restart");
        var stale = buttons["confirm"];
        RememberPress();
        StopAndReturn();
        Expect(first.Done && session.Read().Plan.LeftEye.Mode == Toggle,"Saved plan after stop");
        Start();
        Expect(source != first && !session.Read().Any && session.Read().Changes == 0 &&
            session.ContinuityReport().Episodes == 0 && resumes == 0, "Clean second stream");
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(!retryConfirmation && !confirming, "Old control rejected");
        source!.Pose = Left;
        WaitFor(() => session.Read().Any, "Toggle");
        Deactivate();
        More(18);
        RecordBackground(false);
        Expect(background >= 18 && session.Read().LeftOwner?.Mode == Toggle, "Background maintained");
        Click("release");
        Expect(!session.Read().Any, "Release all");
        source.Pose = None;
        More(18);
        source.Pose = Left;
        WaitFor(() => session.Read().Any, "Hold until time limit");
        displayOffset = Recognition.Limit;
        Step();
        Expect(!session.Read().Any && stage == Stage.Ending,"Stop at display deadline");
        displayOffset = 0;
        WaitFor(() => stage == Stage.Done, "Time limit");
        Expect(session.Summary().Complete && problem == null && source == null, "Timed cleanup");
        Snapshot("13-timeout",780,510);
        Click("back");
        Expect(IdleAfter(old) && background == 0 && !Dirty, "No timing carry-over");
        Click("modeTap"); Click("save");
        Start();
        source!.Pose = Right;
        WaitFor(() => session.Summary().R.Released == 1, "Third round tap");
        Click("power");
        Expect(!session.Read().Any, "Pause");
        Click("modeToggle");
        StopAndReturn();
        Expect(Dirty && !PowerButton.IsEnabled, "Uncommitted draft retained, cannot restart");
        Click("undo");
        Expect(!Dirty && session.Read().Plan == Plan.DefaultTaps && Program.Opens == 3, "Only explicit starts load");
        Click("exit");
        Finish();
        Console.WriteLine("PASS repeat three streams, live edit, stop during confirmation, old button, background toggle, release, virtual limit, third tap and draft rollback");
    }

    private static void Faults()
    {
        int available = 1;
        using var p = new Panel(new ActionSettings(Folder("fault")), () => Volatile.Read(ref available) != 0, true);
        try
        {
            p.Click("modeHold"); p.Click("save");
            p.Start();
            p.source!.Pose = Left;
            p.WaitFor(() => p.session.Read().Any,"Desktop precondition");
            Volatile.Write(ref available,0);
            p.WaitFor(() => p.stage == Stage.Done, "Desktop loss");
            Expect(p.problem != null && p.source == null && !p.buttons.ContainsKey("share") &&
                p.session.Summary().Complete && !p.session.Read().Any, "Desktop guard");
            p.Snapshot("14-desktop",780,510);
            p.Click("back");
            Volatile.Write(ref available,1);
            using (File.Open(Path.Combine(Program.Scratch,"copies","onset","models","tcn","current.json"),
                FileMode.Open, FileAccess.Read, FileShare.None))
            {
                p.Click("power");
                p.WaitFor(() => p.stage == Stage.Done, "Unreadable constructed model");
                Expect(p.problem?.Contains("轻闭") == true && p.source == null &&
                    !p.buttons.ContainsKey("share") && p.session.Summary().Frames == 0, "No fallback");
                p.Snapshot("15-model",780,510);
            }
            p.Click("back");
            p.Start();
            p.source!.Pose = Left;
            p.WaitFor(() => p.session.Read().Any, "Blocked dispatcher precondition");
            Thread.Sleep(800);
            Expect(!p.session.Read().Any && p.session.Read().Reason == Cause.Heartbeat, "Independent heartbeat");
            p.WaitFor(() => p.stage == Stage.Done, "Heartbeat shutdown");
            Expect(p.problem != null && p.source == null && !p.buttons.ContainsKey("share") &&
                p.session.Summary().Complete, "Fault cleanup");
            p.Click("back");
            p.Click("power"); p.Click("stop");
            p.WaitFor(() => p.stage == Stage.Done, "Stopped while opening");
            Expect(!p.buttons.ContainsKey("share") && !p.loop.IsEnabled && p.source == null,"No partial handback");
            p.Click("exit");
            p.Finish();
            Console.WriteLine("PASS desktop loss under hold, bad model, no fallback, blocked dispatcher, release and cancel during opening");
        }
        finally { p.source?.Dispose(); }
    }

    internal static int Check(string arg)
    {
        if (arg == "--busy") return 64;
        if (arg == "--reopen") { Persistence(true); Invalid(); return 0; }
        if (arg == "--discard")
        {
            Checks.Run();
            Scenarios.Verify();
            BlinkCases.Verify();
            Illustrated.Verify(Program.Root);
            Demonstration.LocalWorker.Forget();
        }
        Drawing=DrawnFace.Create(Directory.CreateDirectory(Folder("images-" + arg[2..])).FullName);
        try
        {
            switch (arg)
            {
                case "--first": Persistence(false); break;
                case "--discard": Inputs(); DirectImages(); break;
                case "--fault": Faults(); break;
                case "--cycles":
                case "--verify":
                    Dark();
                    using (var p = TestPanel(arg[2..], arg == "--verify"))
                    {
                        try
                        {
                            if (arg == "--verify") p.Exercise();
                            else p.Cycles();
                        }
                        finally { p.source?.Dispose(); }
                    }
                    break;
                default: return 64;
            }
            return 0;
        }
        finally { Array.Clear(Drawing); }
    }
}
