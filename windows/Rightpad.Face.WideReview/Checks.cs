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
    private Request? selectedForCheck;

    // No device, inference or model constructor. Exercise the real dispatcher
    // controls and session on an injected clock, never a bound desktop.
    private Panel(Func<long> testClock)
    {
        clock=testClock;
        model=null!;
        desktop=()=>false;
        session=new Session(testClock);
        session.EnableContinuity();
        Expect(session.Apply(session.Read().Version,Plan.DefaultTaps) &&
            session.Resume(session.Read().Version),"Notice setup");
        stage=Stage.Active;
        BuildPanel();
    }

    internal static void CheckNotice(bool snapshots)
    {
        long now=1_000_000,n=0;
        using var p=new Panel(()=>now);
        var s=p.session;
        int oldChanges=0;
        bool prior=false;
        Ticket Feed(Loss fault=Loss.None,int offset=0,Tcn.Phase phase=Tcn.Phase.Rest)
        {
            now+=20_000;
            s.Pulse(s.Read().Version);
            var k=new Ticket(1,++n,now,n,(int)(n%3));
            s.Present(new(s.Read().Version,k,1,Sight.Visible,phase),
                new Position(new(800+offset,500),new(1100+offset,500)),fault);
            var v=s.Read();
            // Previous UI exactly followed the nullable request.
            if(prior!=(v.Confirmation!=null)) oldChanges++;
            prior=v.Confirmation!=null;
            p.Refresh(v);
            return k;
        }
        for(int i=0;i<8;i++) Feed();
        Feed(Loss.NoFace);
        for(int i=0;i<6;i++) Feed();
        Expect(p.notices==0 && s.ContinuityReport().Automatic==1,"Clean gap");
        Feed(Loss.NoFace);
        for(int i=0;i<4;i++) Feed(offset:72);
        Expect(s.ContinuityReport().ManualCauses[(int)Recheck.Continuity]==1 &&
            p.buttons.ContainsKey("confirm"),"Spatial discontinuity");
        p.Snapshot(snapshots?"01-pending":null,780,510);
        var initial=p.buttons["confirm"];
        var heading=p.cueHeading!.Text;
        int stamp=p.generation;
        for(int i=0;i<64;i++)
        {
            Request stale=s.Read().Confirmation!.Value;
            p.RememberPress();
            Feed(Loss.NoFace);
            Expect(s.Read().Confirmation==null && !s.Read().Any && p.confirming &&
                p.cueHeading.Text==heading && p.buttons["confirm"]==initial,"Hold notice during dropout");
            if(i==0) p.Snapshot(snapshots?"02-lost":null,780,510);
            Feed(); Feed(); var k=Feed();
            Expect(s.Read().Confirmation is { } current && current!=stale &&
                !s.ConfirmFresh(stale,k) && p.generation==stamp && p.buttons["confirm"]==initial &&
                p.cueHeading.Text==heading,"Stable view and invalid token");
        }
        Expect(oldChanges==129 && p.notices==1 && s.ContinuityReport() is
            { Episodes:2, Automatic:1, Manual:1, Requests:65, Confirmed:0 },"Independent request count");
        p.Click("confirm");
        Expect(p.retryConfirmation && p.selectedForCheck==null,"Reject press across candidate change");
        Feed(Loss.NoFace);
        p.Click("confirm");
        Expect(p.selectedForCheck==null,"No queued click");
        Feed(); Feed(); Feed();
        p.RememberPress();
        p.Click("confirm");
        var choice=p.selectedForCheck!.Value;
        Expect(s.ConfirmFresh(choice,Feed()),"Fresh confirmation");
        p.Refresh(s.Read());
        Expect(!p.buttons.ContainsKey("confirm") && !p.confirming && !s.Read().Any,"Cleared");
        Feed(Loss.Ambiguous);
        for(int i=0;i<8;i++) Feed();
        Expect(p.notices==2 && s.Read().Confirmation!=null && !s.Read().Any,"New hazard still visible");
        s.Interrupt(Cause.Paused);
        p.Refresh(s.Read());
        Expect(!p.confirming && !p.buttons.ContainsKey("confirm"),"Pause clears notice");
        Console.WriteLine("PASS repeated candidate losses: 65 requests, 129 old visibility changes, 1 continuous prompt, no stale click, no replay, fresh confirmation and new hazard");
    }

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
                long now=1_000_000,n=0;
                using var s=new Session(()=>now);
                s.EnableContinuity();
                using var model=new Tracking(s,(p,at)=>cpu.Predict(p,at).Phase,cpu.Reset,()=>now);
                Require(s.Apply(s.Read().Version,Plan.DefaultTaps) && s.Resume(s.Read().Version));
                string sequence="";
                int starts=0;
                foreach(var row in rows)
                {
                    row.ToNetwork(pixels);
                    now=1_000_000+row.RelativeUs;
                    s.Pulse(s.Read().Version);
                    n++;
                    model.End(model.Begin(),new(1,n,now,n,(int)(n%3)),new Position(new(800,500),new(1100,500)),Loss.None,pixels);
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
        private readonly List<(VersionTag Version,Ticket Key,float[] Pixels)> inputs = [];
        internal void VerifyCrop(scoped HeldFrame frame, Mesh mesh, ReadOnlySpan<float> pixels)
        {
            Expect(original.Crop(frame,mesh,Time.Now,expected,out _,out _) &&
                expected.AsSpan().SequenceEqual(pixels),"Earlier crop differs");
            Array.Clear(expected);
        }
        internal void Observe(VersionTag version,Ticket key, float[] pair) => inputs.Add((version,key,pair.ToArray()));
        internal void Compare(Totals totals, Neural reference,RecoveryInfo recovery)
        {
            Expect(inputs.Count == totals.Frames && Decided.Count == inputs.Count &&
                totals.Frames > 110 && totals.Lost == recovery.Failures,"Direct frame count");
            Expect(reference.Empty,"Clean history");
            var cycle = new Tcn.Cycle();
            int left = 0, right = 0, boundaries=0, continuous=0, longest=0;
            double leftChange = 0, rightChange = 0;
            for (int i=0;i<inputs.Count;i++)
            {
                var (version,key,pixels) = inputs[i];
                if(i>0 && version!=inputs[i-1].Version)
                {
                    boundaries++;
                    continuous=0;
                    reference.Reset();
                    cycle.Break();
                }
                longest=Math.Max(longest,++continuous);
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
            Expect(longest>110 && boundaries>0 && boundaries==recovery.Automatic &&
                boundaries==recovery.Episodes && recovery.Manual==0 &&
                totals.L.Complete && totals.R.Complete && totals.L.Lights==totals.L.Taps &&
                totals.R.Lights==totals.R.Taps,"Every recovery starts an independent series");
            Console.WriteLine($"PASS continuous reference {longest} uninterrupted frames, {boundaries} verified resets");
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
            // Deliberately cross a recovery boundary even on a perfectly fast run.
            var before=p.session.ContinuityReport();
            p.source!.Lose=true;
            p.WaitFor(()=>p.session.Read() is {NeedConfirmation:true,Any:false},"Introduction release");
            p.source.Lose=false;
            p.WaitFor(()=>p.session.ContinuityReport().Automatic>before.Automatic && p.session.Read().Target!=0,
                "Introduction recovery");
            p.More(15);
            p.WaitFor(()=>p.cue==1,"Right cue",18);
            Expect(p.trial.Passed && ProbeTrace.Cues[1]==2 && p.trial.Accepted>=Retest.Intro,"Right first after intro");
            p.Snapshot("07-right");
            p.WaitFor(()=>p.GuidedDone,"Free practice",32);
            p.Snapshot("08-free",780,510);
            p.More(12);
            p.Click("share");
            p.WaitFor(()=>p.stage == Stage.Done,"Direct images close");
            Expect(p.problem == null && p.source == null && p.session.Summary().Complete,"Direct images");
            Expect(p.share && p.disposed && p.result!=null,"One-click share");
            using var doc=System.Text.Json.JsonDocument.Parse(p.diagnostic!);
            var root=doc.RootElement;
            var info=p.session.ContinuityReport();
            Expect(root.GetProperty("complete").GetBoolean() &&
                root.GetProperty("guided").GetProperty("seen").GetInt32()==9 &&
                root.GetProperty("stages").EnumerateArray().All(b=>b.GetProperty("n").GetInt32()>0) &&
                root.GetProperty("windows").GetProperty("overlap").EnumerateArray().Sum(i=>i.GetInt32())==info.Episodes &&
                root.GetProperty("windows").GetProperty("recovered").EnumerateArray().Sum(i=>i.GetInt32())==info.Automatic &&
                info.Episodes==info.Automatic && info.Requests==0 && p.early==Early.None,
                "Guidance coverage and continuity");
            path.Compare(p.session.Summary(),cpu,info);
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
            p.Click("power");
            Expect(!p.session.Read().Any && p.session.Read().Phase==Phase.Paused,"Pause");
            p.Snapshot("04-paused",780,510);
            p.Click("power");
            p.WaitFor(()=>p.buttons.ContainsKey("confirm"),"Confirmation");
            p.Snapshot("05-confirm",780,510);
            p.Click("confirm");
            p.More(19);
            var before=p.session.ContinuityReport();
            p.source!.Lose=true;
            p.WaitFor(()=>p.session.Read() is {NeedConfirmation:true,Any:false},"Loss guard");
            p.source.Lose=false;
            p.WaitFor(()=>p.session.ContinuityReport().Automatic>before.Automatic && p.session.Read().Target!=0,"Automatic recovery");
            Expect(p.session.ContinuityReport().Requests==before.Requests && !p.session.Read().Any,"No request or replay");
            p.More(17);
            p.source.Ambiguous=true;
            p.WaitFor(()=>p.session.Read() is {NeedConfirmation:true,Any:false},"Ambiguity guard");
            p.source.Ambiguous=false;
            p.WaitFor(()=>p.buttons.ContainsKey("confirm"),"Manual recovery");
            Expect(p.session.ContinuityReport().ManualCauses[(int)Recheck.Ambiguous]>0,"Manual reason");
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
        Console.WriteLine("PASS detached dispatcher, edit, pause, manual confirmation, automatic recovery, ambiguity, stop, discard");
    }

    private static void TrialTiming()
    {
        var t=new Retest();
        long now=1_000_000;
        for(int i=0;i<100;i++) Expect(t.Tick(now+=100_000,true,true,true,0,0)==Early.None && !t.Passed,"Intro");
        t.Tick(now+=100_000,true,true,true,1,0);
        for(int i=0;i<19;i++) Expect(t.Tick(now+=100_000,true,true,true,1,0)==Early.None && !t.Passed,"Tail");
        t.Tick(now+=100_000,true,true,true,1,0);
        Expect(t.Passed && t.Accepted>=Retest.Intro,"Stable before cues");
        t=new Retest();
        t.Tick(now,true,true,false,1,1);
        Expect(t.Tick(now+3_999_999,true,true,false,1,1)==Early.None &&
            t.Tick(now+4_000_000,true,true,false,1,1)==Early.Waiting,"No prolonged wait");
        t=new Retest();
        t.Tick(now,true,true,true,1,0);
        Expect(t.Tick(now+10_000_001,true,true,true,4,0)==Early.None &&
            t.Tick(now+10_000_002,true,true,true,5,0)==Early.Repeated,"Sliding interval");
        t=new Retest();
        t.Tick(now,true,true,false,1,1);
        Expect(t.Tick(now+1,true,true,false,2,2)==Early.Manual,"Second manual stop");
        t=new Retest();
        for(int i=0;i<140;i++)t.Tick(now+=100_000,true,false,true,0,0);
        t.Tick(now+=100_000,false,true,false,0,0);
        Expect(t.Tick(now+=6_000_000,true,true,false,0,0)==Early.None && !t.Passed &&
            t.Accepted==0,"Pause and background cannot pass or count as failures");
        Console.WriteLine("PASS retest stable tail, rolling episodes, manual, timeout, pause and foreground");
    }

    private static void EarlyPanel(Neural cpu,string summary)
    {
        using var p=new Panel(cpu,()=>true);
        try
        {
            p.Start();
            var feed=p.source!;
            Interlocked.Exchange(ref feed.OffsetNext,1);
            p.WaitFor(()=>p.session.ContinuityReport().Automatic==1,"Blink guard auto");
            Expect(feed.Blink.BeforeGap==1 && p.session.ContinuityReport().Requests==0,"10.6 connected");
            p.More(9);
            feed.Ambiguous=true;
            p.WaitFor(()=>p.session.Read().NeedConfirmation,"Visible hazard");
            feed.Ambiguous=false;
            p.WaitFor(()=>p.buttons.ContainsKey("confirm"),"Persistent manual");
            p.WaitFor(()=>p.stage==Stage.Done,"Auto stop");
            Expect(p.early==Early.Waiting && p.problem==null && p.result!=null && p.cue==0 &&
                !p.trial.Passed && p.notices==1 && !p.share && p.buttons.ContainsKey("share") &&
                !p.session.Read().Any && !p.loop.IsEnabled && cpu.Empty,"Early return idle");
            p.Snapshot("09-early",780,510);
            p.Click("share");
            Expect(p.disposed && p.share && p.diagnostic!=null,"Early explicit hand back");
            Console.WriteLine("FIXTURE "+p.result);
            Console.WriteLine("FIXTURE DIAG "+p.diagnostic);
            Console.WriteLine("PASS early panel with guard, spontaneous recovery, no right cue, clean stop and explicit share");
        }
        finally {p.source?.Dispose();}
    }

    internal static void Check(Neural cpu,string summary)
    {
        CheckNotice(false);
        TrialTiming();
        Dark();
        Replay(cpu);
        Drawing=DrawnFace.Create(Directory.CreateDirectory(Path.Combine(Program.Scratch,"verify")).FullName);
        try
        {
            Lifecycle(cpu,summary);
            EarlyPanel(cpu,summary);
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
