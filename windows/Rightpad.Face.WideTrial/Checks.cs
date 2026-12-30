#if !DESK_CHECK
#error Never link tests into the local application.
#endif
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Rightpad.Face.TcnTrial;
using static Rightpad.Face.Binocular.EyeCrop;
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

    private static void Reject(Action attempt)
    {
        try { attempt(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Expected rejection");
    }

    internal static void Seed(LocalStore store)
    {
        Guid id=Guid.NewGuid();
        var source=File.ReadAllBytes(@"C:\rightpad-artifacts\test-results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin");
        Require(Convert.ToHexString(SHA256.HashData(source))==
            "1E6E837B673B01D6D73A284C96E0008EE454B6427776EF7352B6FA3123A6606D");
        // Same positive rehearsal as Keep r23, encoded as aligned gray.
        // This only changes a procedural fixture's injected unilateral event.
        EyeFrame Draw(int g,int n)
        {
            var gray=new double[Pair];
            int frame=g==3 && n is >=97 and <101?n-6:n;
            var a=MemoryMarshal.Cast<byte,short>(source.AsSpan((g*144+frame)*8192,8192));
            for(int y=0;y<64;y++)
            for(int x=0;x<64;x++)
            {
                int k=y*256+x*2;
                gray[k]=gray[k+1]=gray[k+128]=gray[k+129]=128+30*a[y*64+x]/8192d;
            }
            return EyeFrame.Aligned(12500+n*25000,gray);
        }
        IEnumerable<EyeFrame> Rows(int g)
        {
            for(int i=0;i<144;i++)
            {
                using var row=Draw(g,i);
                yield return row;
            }
        }
        store.PreviewSamples(id).Confirm(DateTime.UnixEpoch,"generated",Partition.Train,
            Recorder.Plan.Select(p=>new ClipInput(p.Group,Omission.None,Rows(p.Group))));
        var lesson=store.Inspect(id,false);
        Require(Adapt.Program.Complete(lesson) && !FirstLesson(lesson.CapturedUtc));
        Reject(()=>store.LoadClip(id,16,Partition.Train));
        using var data=new Examples();
        using var f=Draw(16,0);
        Reject(()=>data.Add(Recorder.Plan[16],Enumerable.Repeat(f,80).ToArray()));
        Reject(()=>Trainer.Train("wide",new EyeFrame[24][],out _,out _));
        Expect(store.Sessions().Single()==id,"Unique lesson");
        Console.WriteLine("PASS generated lesson, rejected third-round training, 16 group limit");
    }

    private static void Replay(Neural cpu)
    {
        var store=LocalStore.Generated(Path.Combine(Program.Scratch,"copies","onset"));
        var id=store.Sessions().Single();
        var pixels=new float[EyeCrop.Pair];
        var expected=new[]{"","L","R","","LL","RR","LR","RL"};
        for(int group=0;group<expected.Length;group++)
        {
            var rows=store.LoadClip(id,group,Partition.Train);
            try
            {
                using var model=new OnsetModel(cpu);
                long now=1_000_000,n=0;
                using var s=new Session(()=>now);
                Require(s.Apply(s.Read().Version,Plan.DefaultTaps) && s.Resume(s.Read().Version));
                string sequence="";
                int starts=0;
                foreach(var row in rows)
                {
                    row.ToNetwork(pixels);
                    now=1_000_000+row.RelativeUs;
                    s.Pulse(s.Read().Version);
                    n++;
                    model.Observe(s,new(1,n,now,n,(int)(n%3)),pixels,true,now);
                    var t=s.Summary();
                    if(t.L.Lights+t.R.Lights!=starts)
                    {
                        starts++;
                        sequence+=s.Read().Light==Left?"L":"R";
                    }
                }
                s.Dispose();
                var end=s.Summary();
                Expect(end.Complete && s.Counts().Matches(end) && sequence==expected[group] &&
                    end.L.Lights==end.L.Taps && end.R.Lights==end.R.Taps &&
                    end.L.Instant+end.R.Instant==starts && !s.Read().Any,"Generated gestures "+group+" "+sequence);
            }
            finally { foreach(var row in rows)row.Dispose(); Array.Clear(pixels); }
        }
        Expect(cpu.Empty,"Replay did not reset");
        Console.WriteLine("PASS actual trained CPU, taps per lamp, watch, blink, holds, double, alternate, release");
    }

    // Check only, with the generated Wide. Alternate four synthetic UHD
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
        internal void Compare(Totals totals, Neural reference)
        {
            Expect(inputs.Count == totals.Frames && Decided.Count == inputs.Count &&
                totals.Frames > 110 && totals.Lost == 0,"Direct frame count");
            Expect(reference.Empty,"Clean history");
            var cycle = new Tcn.Cycle();
            int left = 0, right = 0;
            double leftChange = 0, rightChange = 0;
            for (int i=0;i<inputs.Count;i++)
            {
                var (key,pixels) = inputs[i];
                var phase = reference.Predict(pixels,key.ArrivalUs).Phase;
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
            reference.Reset();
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

    private static void DirectImages(Neural cpu,string summary)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Program.Scratch,"direct")).FullName;
        var path = PathCheck = new DrawingPath([Drawing,DrawnFace.Create(folder,1),DrawnFace.Create(folder,2),DrawnFace.Create(folder,3)]);
        using var p = new Panel(cpu,()=>true);
        try
        {
            p.Snapshot("01-ready");
            p.Snapshot("02-compact",780,510);
            p.Start();
            p.Step();
            p.Snapshot("03-running");
            foreach (int index in new[]{1,0,2,0,3,0})
            {
                path.Index = index;
                p.More(21);
            }
            p.Click("share");
            p.WaitFor(()=>p.stage == Stage.Done,"Direct images close");
            Expect(p.problem == null && p.source == null && p.session.Summary().Complete,"Direct images");
            Expect(p.share && p.disposed && p.result!=null,"One-click share");
            path.Compare(p.session.Summary(),cpu);
            p.Finish(summary);
        }
        finally
        {
            p.source?.Dispose();
            PathCheck = null;
            path.Clear();
        }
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

    private static void Lifecycle(Neural cpu,string summary)
    {
        using var p=new Panel(cpu,()=>true);
        try
        {
            Expect(p.session.Read().Plan==Plan.DefaultTaps,"Single taps");
            p.Click("modeHold");
            Expect(p.session.Read().Plan.LeftEye.Mode==Hold,"Edit");
            p.Click("modeTap");
            p.Start();
            p.source!.Pose=None;
            p.Click("power");
            Expect(!p.session.Read().Any && p.session.Read().Phase==Phase.Paused,"Pause");
            p.Snapshot("04-paused",780,510);
            p.Click("power");
            p.WaitFor(()=>p.buttons.ContainsKey("confirm"),"Confirmation");
            p.Snapshot("05-confirm",780,510);
            p.Click("confirm");
            p.More(19);
            p.source.Lose=true;
            p.WaitFor(()=>p.session.Read() is {NeedConfirmation:true,Any:false},"Loss guard");
            p.source.Lose=false;
            p.WaitFor(()=>p.buttons.ContainsKey("confirm"),"Recovery");
            p.Click("confirm");
            p.More(17);
            p.Click("stop");
            p.WaitFor(()=>p.stage==Stage.Done,"Review");
            Expect(p.problem==null && p.result!=null && p.buttons.ContainsKey("share") &&
                p.session.Summary().Complete && cpu.Empty && !p.loop.IsEnabled,"Ready for return");
            p.Snapshot("06-result",780,510);
            p.Click("exit");
            Expect(!p.share && p.disposed,"Discard");
            p.Finish(summary);
        }
        finally {p.source?.Dispose();}
        Console.WriteLine("PASS detached dispatcher, edit, pause, manual confirmation, lost target, stop, discard");
    }

    internal static void Check(Neural cpu,string summary)
    {
        Dark();
        Replay(cpu);
        Drawing=DrawnFace.Create(Directory.CreateDirectory(Path.Combine(Program.Scratch,"verify")).FullName);
        try
        {
            Lifecycle(cpu,summary);
            DirectImages(cpu,summary);
            using var p=new Panel(cpu,()=>false);
            p.Click("power");
            p.WaitFor(()=>p.stage==Stage.Done,"Desktop fault");
            Expect(p.problem!=null && p.result==null && !p.buttons.ContainsKey("share") && cpu.Empty,"Failed closed");
            Console.WriteLine("PASS desktop fault and memory cleanup");
        }
        finally {Array.Clear(Drawing);}
    }
}
