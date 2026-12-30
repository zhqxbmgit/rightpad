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
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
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
        WaitFor(() => session.Summary().Frames > 27 && buttons.TryGetValue("background",out var b) && b.IsEnabled,
            "First accepted frames",30);
    }

    private void More(int count)
    {
        int n = session.Summary().Frames;
        WaitFor(()=>session.Summary().Frames >= n + count,"Additional frames");
    }

    private void StartAndReopen()
    {
        Expect(settings.Saved == Plan.DefaultTaps && !settings.HasFile && source == null,"Defaults");
        Snapshot("01-ready");
        Click("save");
        Expect(settings.HasFile && saved == 1,"Save default");
        Click("modeHold");
        Expect(!PowerButton.IsEnabled,"Unsaved plan");
        Snapshot("02-draft",780,510);
        Click("save");
        Start();
        source!.Pose = Left;
        WaitFor(()=>session.Read().Any,"Left hold");
        Step();
        Snapshot("03-active");
        Click("background");
        Deactivate();
        WaitFor(()=>session.Read().Phase == Phase.Paused,"Automatic pause");
        Expect(!session.Read().Any && background > 35 && session.Summary().L is {Holds:1,Released:1},"Background hold");
        Snapshot("04-paused");
        var paused = session.Summary();
        long stopAt = clock() + 240_000;
        WaitFor(()=>clock() > stopAt,"Paused");
        Expect(paused == session.Summary(),"Paused inference");
        source.Pose = None;
        Click("power");
        WaitFor(()=>buttons.ContainsKey("confirm"),"Manual confirmation");
        Snapshot("05-confirm",780,510);
        Expect(!session.Read().Any && session.Summary().Frames == paused.Frames,"No automatic re-entry");
        Click("confirm");
        More(28);
        source.Pose = Right;
        WaitFor(()=>session.Summary().R.Released == 1,"Right tap");
        More(20);
        Click("stop");
        WaitFor(()=>stage == Stage.Done,"Stop");
        var t = session.Summary();
        Expect(t.Complete && t.L.Lights == 1 && t.R is {Taps:1,Lights:1} &&
            t.Pauses == 1 && resumes == 1 && ledger.Count == 1 && problem == null && !loop.IsEnabled,"Complete ledger");
        Snapshot("06-result",780,510);
        Click("reopen");
        Expect(disposed && restart && !share,"Reopen command");
        Finish();
        Console.WriteLine("PASS generated UHD, real CPU locator, hold, background, pause, confirm, tap, close, reopen");
    }

    private void Reopened()
    {
        Expect(matched && settings.HasFile && settings.Saved!.LeftEye.Mode == Hold && source == null,"Read after restart");
        Snapshot("07-reopened");
        Start();
        source!.Pose = Left;
        WaitFor(()=>session.Read().Any,"Hold on restart");
        source.Lose = true;
        WaitFor(()=>session.Read() is {NeedConfirmation:true,Any:false},"Lost");
        source.Pose = None;
        source.Lose = false;
        WaitFor(()=>buttons.ContainsKey("confirm"),"Recovery");
        var old = session.Read().Confirmation!.Value;
        Click("power");
        Click("power");
        WaitFor(()=>buttons.ContainsKey("confirm"),"New candidate");
        source.Confirm(old);
        long when = clock() + 180_000;
        WaitFor(()=>clock()>when,"Stale confirmation");
        Expect(session.Read().Confirmation is not null && source.Confirmations == 0,"Stale request");
        Click("confirm");
        More(22);
        source.Pose = Left;
        WaitFor(()=>session.Read().Any,"Second hold");
        Click("modeTap");
        Expect(!session.Read().Any && Dirty && !PowerButton.IsEnabled,"Edit fences owner");
        Click("undo");
        Click("stop");
        WaitFor(()=>stage == Stage.Done,"Restart stop");
        Expect(session.Summary().Complete && ledger.Count == 1,"Validated after restart");
        Click("back");
        Start();
        source!.Pose = Left;
        WaitFor(()=>session.Read().Any,"Same window hold");
        Click("stop");
        WaitFor(()=>stage == Stage.Done,"Same window close");
        Expect(ledger.Count == 2 && session.Summary().Complete && !session.Read().Any,"Same window results");
        Snapshot("08-share");
        Click("share");
        Expect(disposed && share && !restart,"User return");
        Finish();
        Console.WriteLine("PASS settings matched, stale request rejected, manual recovery, edit, second cycle, handoff");
    }

    private static void Failures()
    {
        Inputs();
        Dark();
        DirectImages();
        using (var wrong = new Panel(new ActionSettings(Program.Settings),
            () => LocalStore.Generated(Path.Combine(Program.Scratch,"copies","only")),()=>true))
        {
            wrong.Click("power");
            wrong.WaitFor(()=>wrong.stage == Stage.Done,"Wrong model");
            Expect(wrong.problem != null && !wrong.HasReport,"Refuse wrong version");
            wrong.Snapshot("09-failed");
        }
        bool available = true;
        using var p = new Panel(new ActionSettings(Program.Settings),Program.Store,()=>Volatile.Read(ref available));
        try
        {
            p.Start();
            p.source!.Pose = Left;
            p.WaitFor(()=>p.session.Read().Any,"Hold before desktop loss");
            Volatile.Write(ref available,false);
            p.WaitFor(()=>p.stage == Stage.Done,"Desktop stop");
            Expect(!p.session.Read().Any && p.problem != null && !p.HasReport,"Unavailable desktop");
            Volatile.Write(ref available,true);
            p.Click("back"); p.Start();
            p.source!.Pose = Left;
            p.WaitFor(()=>p.session.Read().Any,"Hold before heartbeat loss");
            Thread.Sleep(800);
            Expect(!p.session.Read().Any && p.session.Read().Reason == Cause.Heartbeat,"Lost UI pulse");
            p.WaitFor(()=>p.stage == Stage.Done,"Lost pulse");
            Expect(!p.HasReport && p.problem != null,"Fault discarded");
            p.Click("back"); p.Start();
            p.source!.Pose = Left;
            p.WaitFor(()=>p.session.Read().Any,"Hold before exit");
            p.Click("exit");
            p.WaitFor(()=>p.disposed,"Exit while active");
            Expect(!p.share && !p.restart && p.session.Summary().Complete && !p.session.Read().Any,"No return on exit");
            p.Finish();
        }
        finally { p.source?.Dispose(); }
        Console.WriteLine("PASS detached dispatcher, wrong model, desktop, heartbeat, exit, no output");
    }

    // Check only, with the generated library. Alternate four synthetic UHD
    // rasters and give their actual crops to the model without pose encoding.
    // Replay sequentially only after the live-shaped fixture worker is closed.
    internal static DrawingPath? PathCheck;
    internal sealed class DrawingPath(byte[][] pictures)
    {
        internal volatile int Index;
        internal byte[] Current => pictures[Index];
        private readonly EyeAlignment original = new();
        private readonly float[] expected = new float[EyeCrop.Pair];
        internal readonly List<Tcn.Phase> Decided = [];
        private readonly List<(Ticket Key,float[] Pixels)> inputs = [];
        internal void VerifyCrop(scoped HeldFrame frame, Mesh mesh, ReadOnlySpan<float> pixels)
        {
            Expect(original.Crop(frame,mesh,Time.Now,expected,out _,out _) &&
                expected.AsSpan().SequenceEqual(pixels),"Earlier crop differs");
            Array.Clear(expected);
        }
        internal void Observe(Ticket key, float[] pair) => inputs.Add((key,pair.ToArray()));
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
                var phase = (Tcn.Phase)reference.Observe(pixels,key.ArrivalUs).Phase;
                Expect(phase == Decided[i],"Earlier model invocation differs");
                var result = cycle.Receive(key.ArrivalUs,phase);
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
            original.Reset();
            Array.Clear(expected);
        }
    }

    private static void DirectImages()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Program.Scratch,"direct")).FullName;
        var path = PathCheck = new DrawingPath([Drawing,DrawnFace.Create(folder,1),DrawnFace.Create(folder,2),DrawnFace.Create(folder,3)]);
        using var p = new Panel(new ActionSettings(Program.Settings),Program.Store,()=>true);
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
        var folder = Path.Combine(Program.Scratch,"verify");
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

    internal static int Check(string arg)
    {
        Drawing = Demonstration.DrawnFace.Create(Directory.CreateDirectory(Path.Combine(Program.Scratch,arg[2..])).FullName);
        try
        {
            if (arg == "--verify") { Failures(); return 0; }
            using var p = new Panel(new ActionSettings(Program.Settings),Program.Store,()=>true,
                arg == "--reopen" ? Environment.GetEnvironmentVariable("RIGHTPAD_DESK_PREVIOUS") : null);
            try
            {
                if (arg == "--first") p.StartAndReopen();
                else if (arg == "--reopen") p.Reopened();
                else return 64;
            }
            finally { p.source?.Dispose(); }
            return 0;
        }
        finally { Array.Clear(Drawing); }
    }
}
