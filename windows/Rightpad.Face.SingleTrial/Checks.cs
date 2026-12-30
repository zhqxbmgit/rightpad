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
        WaitFor(() => session.Summary().Frames > 27 && buttons.TryGetValue("share",out var b) && b.IsEnabled,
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
        using var p = new Panel(()=>true);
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
            p.Snapshot("06-result",780,510);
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

    private void Exercise()
    {
        Expect(source==null && session.Read().Plan==Plan.DefaultTaps,"Default taps");
        Snapshot("01-ready");
        Snapshot("02-compact",780,510);
        Click("modeHold");
        Start();
        var run=source!;
        run.Pose=Left;
        WaitFor(()=>session.Read().Any,"Hold acquired");
        Step();
        Snapshot("03-active");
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
        Snapshot("04-confirm",780,510);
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
        Snapshot("05-pause",780,510);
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

    internal static int Check(string arg)
    {
        Drawing=DrawnFace.Create(Directory.CreateDirectory(Path.Combine(Program.Scratch,arg=="--verify"?"actions":"verify")).FullName);
        try
        {
            if(arg=="--discard")
            {
                Inputs();
                DirectImages();
                using var failed=new Panel(()=>false);
                failed.Click("power");
                failed.WaitFor(()=>failed.stage==Stage.Done,"Desktop guard");
                Expect(failed.problem!=null && !failed.buttons.ContainsKey("share"),"No share after fault");
                Console.WriteLine("PASS desktop guard and discard");
                return 0;
            }
            Dark();
            using var p=new Panel(()=>true);
            try { p.Exercise(); }
            finally { p.source?.Dispose(); }
            return 0;
        }
        finally { Array.Clear(Drawing); }
    }
}
