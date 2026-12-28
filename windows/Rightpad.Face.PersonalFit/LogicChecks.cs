using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

internal static class LogicChecks
{
    private static int count;
    private static bool trainingRoutes;
    private static readonly HashSet<string> saved = [];

    internal static void Require(bool ok, string name)
    {
        if (Host.Claimed || !ok) throw new InvalidDataException(name);
        count++;
    }

    internal static void Save(FitWindow w, string name)
    {
        if (Host.Claimed || w.IsLoaded || !Host.Here.EndsWith(@"\candidate\check", StringComparison.Ordinal))
            throw new InvalidOperationException("Generated display only");
        if (trainingRoutes && name is not ("training-only" or "lamp-loss")) return;
        if (!saved.Add(name)) return;
        var board = w.Board;
        board.Measure(new Size(board.Width, board.Height));
        board.Arrange(new Rect(0, 0, board.Width, board.Height));
        board.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)board.Width, (int)board.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(board);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new FileStream(Path.Combine(Host.Evidence,name+".png"), FileMode.CreateNew);
        encoder.Save(stream);
    }

    private static void Rejected(Action fn)
    {
        try { fn(); }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException)
            { count++; return; }
        throw new InvalidDataException("Invalid input accepted");
    }

    private static void Lamps()
    {
        var lights = new Signals();
        long seq = 0, now = 100_000;
        Ticket Next()
        {
            now += 32_000;
            return new(1,++seq,now-5_000,seq*2,(int)(seq%3));
        }
        void See(Evidence evidence, Intent side = Intent.None)
        {
            var k = Next();
            Require(lights.Receive(k,now,evidence).Side == side,"Light "+seq);
        }
        void Arm() { See(Evidence.Rest); See(Evidence.Rest); }
        See(Evidence.Left);
        See(Evidence.Left);
        Arm();
        See(Evidence.Right);
        See(Evidence.Rest); // one frame is not a command
        Arm();
        See(Evidence.Reject);
        See(Evidence.Right);
        See(Evidence.Right,Intent.Right);
        for (int i=0; i<40; i++) See(Evidence.Right,Intent.Right);
        Require(lights.Starts == 1,"No repeat");
        See(Evidence.Left);
        See(Evidence.Left);
        See(Evidence.Right);
        Arm();
        See(Evidence.Right);
        See(Evidence.Left);
        See(Evidence.Left);
        Arm();
        See(Evidence.Veto);
        See(Evidence.Right);
        See(Evidence.Right);
        Arm();
        See(Evidence.Left);
        See(Evidence.Left,Intent.Left);
        See(Evidence.Rest);
        See(Evidence.Right);
        See(Evidence.Right);
        Arm();
        See(Evidence.Left);
        See(Evidence.Left,Intent.Left);
        See(Evidence.Missing);
        See(Evidence.Left);
        See(Evidence.Left);
        Arm();
        See(Evidence.Right);
        var active = Next();
        Require(lights.Receive(active,now,Evidence.Right).Side == Intent.Right,"Held");
        Require(lights.Poll(active.ArrivalUs+99_999).Side == Intent.Right &&
            lights.Poll(active.ArrivalUs+100_000) == new Light(Intent.None,true),"Exact deadline");
        now = active.ArrivalUs+110_000;
        See(Evidence.Right);
        Arm();
        See(Evidence.Right);
        var duplicate = Next();
        Require(lights.Receive(duplicate,now,Evidence.Right).Side == Intent.Right,"Before duplicate");
        Require(lights.Receive(duplicate,now,Evidence.Right).Missing,"Reject replay");
        foreach (int i in Enumerable.Range(0,6))
        {
            Arm();
            See(Evidence.Left);
            var k = Next();
            var stale = i switch
            {
                0 => k with { Run=2 }, 1 => k with { Capture=k.Capture-1 }, 2 => k with { Source=k.Source-4 },
                3 => k with { ArrivalUs=now+1 }, 4 => k with { ArrivalUs=now-Ticket.Deadline },
                _ => k with { Slot=3 }
            };
            Require(lights.Receive(stale,now,Evidence.Left) == new Light(Intent.None,true),"Invalid stamp");
            See(Evidence.Left);
        }
        Arm();
        for(int j=0;j<10;j++) See(Evidence.Reject);
        See(Evidence.Left);
        See(Evidence.Left);
        Arm();
        See(Evidence.Left);
        See(Evidence.Left,Intent.Left);
        See(Evidence.Reject);
        See(Evidence.Left);
        See(Evidence.Left);
        See(Evidence.Missing);
        Require(!lights.Notice,"No flashing");
        lights.Poll(now+510_000);
        Require(lights.Notice,"Persistent loss");
        now += 530_000;
        for(int j=0;j<10;j++) See(Evidence.Rest);
        Require(!lights.Notice,"Recovered");
        lights.Stop();
        Arm(); See(Evidence.Right); See(Evidence.Right);
        Rejected(() => Decisions.Decide(new(double.NaN,0,0,0)));
        Rejected(() => Scores.FromLogits([1,2,3,float.PositiveInfinity]));
        Rejected(() => Trainer.Compare(new(.01,.98,.01,.01),new(.01,.01,.98,.01)));
        Rejected(() => Trainer.Compare(new(.75,.2,.05,.75),new(.74999,.2,.05001,.75)));
        Rejected(() => new PersonalModel(new byte[2048],new byte[32]));
        Console.WriteLine("PASS rest, lighting, release, no switch, veto, lost or repeated source and exact age");
    }

    private static void Groups(float[][] art)
    {
        using var set = new TrainingSet();
        long n=0;
        Ticket Key() => new(1,++n,n*30_000,n,(int)(n%3));
        var k = Key();
        set.Add(1, Intent.Right,k,art[2]);
        Rejected(() => set.Add(2,Intent.Left,k,art[1]));
        Rejected(() => set.Add(1,Intent.Right,Key(),art[2]));
        Rejected(() => set.Add(2,Intent.Right,Key(),art[2]));
        Rejected(() => set.Add(2,Intent.Left,Key(),[]));
        Rejected(() => set.Add(2,Intent.Left,Key() with {Run=3},art[1]));
        Require(!set.Freeze() && set.Empty,"Insufficient must clear");
        Rejected(() => set.Freeze());
        using var complete = LearningChecks.Draw(23,false);
        var audit = complete.Check.Select(t => t.Segment).Distinct().ToArray();
        Require(audit.SequenceEqual([10,11,12]) && complete.Fit.All(t => !audit.Contains(t.Segment)),
            "No held-out segment in fit");
        Rejected(() => complete.Add(12,Intent.Right,Key(),art[2]));
        Console.WriteLine("PASS whole-event split, duplicate refusal, invalid data and shortage wipe");
    }

    private static Location Site(Ticket k) => new(k,-22,false,true,true,
        new(new(1050,540),new(1120,540)), new(new(880,540),new(950,540)));

    private static void Window(float[][] art,int test)
    {
        long now = 10_000_000, seq = 0;
        int jobs = 0;
        async Task Hold(FitRun owner, bool lights, CancellationToken stop)
        {
            if (lights && test != 10) throw new InvalidOperationException("Unexpected lights");
            Interlocked.Increment(ref jobs);
            try { await Task.Delay(Timeout.Infinite,stop); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            if (test == 6) throw new IOException("Injected release failure");
        }
        using var run = new FitRun(Hold,test != 8,() => now);
        var w = new FitWindow(run);
        void Frame(bool missing=false)
        {
            now += missing ? 30_000 : 50_000;
            var v = run.Snapshot;
            var k = new Ticket(1,++seq,now-3000,seq*100,(int)(seq%3));
            int pose = 0;
            if (v.Stage == Stage.Cue)
            {
                long dt=v.Now-v.Began;
                if (dt is >= 500_000 and < 1_050_000)
                    pose = v.Target == Intent.None ? 3 : (int)v.Target;
                if (v.Index == 1 && dt is >= 1_200_000 and < 2_100_000)
                    pose = 3 + (int)((dt-1_200_000)/180_000);
            }
            run.Receive(k,Site(k),missing ? [] : art[pose]);
            w.Refresh();
        }
        void Wait()
        {
            for (int i=0;i<3;i++) { now += 200_000; w.Refresh(); }
        }
        void Preview()
        {
            for (int i=0;i<8;i++) Frame();
            Require(w.Shown.Preview && w.Shown.Stable && !w.Empty,"Ready preview");
        }
        void End()
        {
            Require(SpinWait.SpinUntil(()=>run.Settled,4000),"Release pending");
            w.Refresh();
            Require(run.Clear && w.FixtureWiped && w.Shared == null,"Wiped on stop");
        }

        Require(w.Empty && !w.IsVisible && jobs == 0,"No automatic camera");
        Save(w,"welcome");
        w.TestClick(-2);
        Require(SpinWait.SpinUntil(()=>jobs == 1,2000),"Start");
        w.TestClick(-2);
        Require(w.Shown.Stage == Stage.Preview,"No blind start");
        Save(w,"search");
        Preview();
        var old = w.Shown;
        Save(w,"preview");
        Frame(true);
        Require(!w.Shown.Stable && w.Empty,"Clear on missed frame");
        Frame();
        Require(w.Shown.Stable && w.Shown.Token != old.Token,"Recovery");
        w.TestClick(-2,old);
        Require(w.Shown.Preview,"No stale consent");
        w.TestClick(-2);
        Require(w.Shown.Running && w.Empty,"Start and release preview");
        for (int j=0;j<5;j++) Frame();
        if (test == 1) { w.LoseFocus(); End(); return; }
        if (test == 2) { now+=FitRun.HeartbeatLimit; w.Refresh(); End(); return; }
        if (test == 3)
        {
            now += 100_000;
            w.Refresh();
            Require(w.Shown.Preview && w.Shown.Index == 1 && w.Empty,"No stitching");
            Save(w,"lost");
            w.RequestClose();
            End(); return;
        }
        if (test == 4)
        {
            w.TestClick(-3);
            Preview();
            Require(w.Shown.Index==0,"Same trial");
            w.TestClick(-2);
            for(int j=0;j<12;j++) Frame();
            var previous = w.Shown;
            w.TestClick(-2); w.TestClick(-2,previous);
            Require(w.Shown.Index==1,"Skip exactly once");
            w.TestClick(-1); End(); return;
        }
        for (int i=0; w.Shown.Running && i<1400; i++)
        {
            Frame();
            if (w.Shown.Stage == Stage.Cue)
                Save(w,w.Shown.Target switch {Intent.Left=>"left",Intent.Right=>"right",_=>"natural"});
            if (w.Shown.Stage == Stage.Relax) Save(w,"relax");
        }
        Require(w.Shown.Stage == Stage.Releasing && w.Empty && !run.Train(w.Shown.Token),"Release barrier");
        Require(SpinWait.SpinUntil(()=>run.Settled,4000),"Job still running");
        w.Refresh();
        if (test==6)
        {
            Require(w.Shown.Stage == Stage.Fault && run.Clear && w.Empty,"Dirty release");
            Save(w,"fault");
            w.RequestClose(); End(); return;
        }
        Require(w.Shown.Stage == Stage.Pick && !w.Empty && w.Shown.Offers > 3,"Choices available");
        Save(w,"pick");
        if (test==5) { w.LoseFocus(); End(); return; }
        if (test==7)
        {
            for (int j=0;j<=800;j++) { now+=300_000; w.Refresh(); }
            Require(w.Shown.Stage == Stage.Stopped,"Expired review did not stop");
            End(); return;
        }
        w.TestClick(0);
        var pending = w.Shown;
        Wait(); w.TestClick(0,pending);
        Require(w.Shown.Index == 1,"No quick acceptance");
        var first = w.Shown;
        w.TestClick(-3); Wait();
        Require(w.Shown.Offset == 3,"Pagination"); Save(w,"more");
        w.TestClick(0,first);
        Require(w.Shown.Index == 1 && w.Shown.Offset == 3,"Stale page");
        w.TestClick(0);
        for (int i=0;i<9;i++)
        {
            Wait();
            Require(w.Shown.Stage == Stage.Pick,"Pick all actions");
            w.TestClick(0);
        }
        Require(w.Shown.Stage == Stage.Review && run.Counts() == (5,5,3,true) && w.FixtureWiped,"Complete review");
        w.TestClick(-2);
        Wait(); Save(w,"review");
        var before = w.Shown;
        w.TestClick(1); Wait();
        Require(w.Shown.Stage == Stage.Pick && w.Shown.Chosen == 3,"Edit right");
        w.TestClick(-2); Wait();
        w.TestClick(-2,before);
        Require(run.Counts() == (5,4,3,true) && w.FixtureWiped,"Uncertain skipped");
        w.TestClick(0);
        Require(run.Counts() == (5,4,2,true),"Remove natural");
        if (test is 8 or 9 or 10)
        {
            w.TestClick(2); Wait(); w.TestClick(-2); Wait();
            Require(run.Counts() == (4,4,2,true),"Minimum training set");
            using var inspected = new ManualResetEventSlim();
            using var resume = new ManualResetEventSlim(test != 9);
            float[][] retained = [];
            run.InspectDrawing = set =>
            {
                var all = set.Fit.Concat(set.Check).ToArray();
                Require(all.All(e=>e.Segment is not (0 or 1 or 2)) &&
                    all.GroupBy(e=>e.Segment).Count() == 10 && set.Check.Select(t=>t.Segment)
                    .Distinct().Order().SequenceEqual([10,11,12]), "Skipped data entered the model");
                retained = all.Select(x=>x.Pixels).ToArray();
                inspected.Set();
                if (!resume.Wait(4000)) throw new TimeoutException("Test gate");
            };
            w.TestClick(-2);
            Require(w.Shown.Stage==Stage.Training && w.Empty && inspected.Wait(5000),"Training gate");
            if (test == 9)
            {
                try { w.LoseFocus(); }
                finally { resume.Set(); }
                End();
                Require(w.Ended && !w.Failed && jobs==1,"Focus loss at confirmation");
            }
            else
            {
                Require(SpinWait.SpinUntil(()=>run.Settled,90000),"Trainer not finished");
                Wait();
                if (test == 8)
                {
                    Require(w.Shown.Stage==Stage.Done && w.Shown.Check != null && !w.Shown.AllowLights &&
                        !run.StartLampPreview(w.Shown.Token) && run.Clear && jobs==1,"Training only");
                    Save(w,"training-only");
                    string expected = $"RESULT SCREEN={w.Shown.Check} LIGHTS=Off";
                    w.TestClick(-2);
                    Require(w.Shared==expected && w.Ended && w.FixtureWiped,"No preview after training only");
                }
                else
                {
                    Require(w.Shown.Stage==Stage.Trained && jobs==1 && w.Empty,"No automatic second preview");
                    var grant = w.Shown;
                    w.TestClick(-2);
                    Require(SpinWait.SpinUntil(()=>jobs==2,3000),"Second preview missing");
                    Preview();
                    w.TestClick(-2,grant);
                    Require(w.Shown.Stage==Stage.LampPreview,"No click-through");
                    w.TestClick(-2);
                    for(int i=0;i<6;i++) Frame();
                    Frame(true);
                    Require(!w.Shown.Notice && w.Shown.Light.Missing && w.Shown.Light.Side==Intent.None,"Immediate clearing");
                    for(int i=0;i<18;i++) Frame(true);
                    Require(w.Shown.Notice && w.Shown.Stage==Stage.Lighting,"Persistent lamp loss");
                    Save(w,"lamp-loss");
                    w.LoseFocus();
                    End();
                    Require(w.Ended && !w.Failed && jobs==2,"Focus loss in second preview");
                }
            }
            Require(retained.Length > 0 && retained.All(a=>a.AsSpan().IndexOfAnyExcept(0f)<0), "Empty training set");
            return;
        }
        w.TestClick(4); Wait(); w.TestClick(-2); Wait();
        Require(run.Counts() == (5,3,2,false),"Insufficient");
        Save(w,"insufficient");
        w.TestClick(-2); Wait();
        Require(w.Shown.Stage == Stage.Done && w.Shown.Check == null && run.Clear && w.FixtureWiped,
            "No force training");
        Save(w,"shortage");
        w.TestClick(-2);
        Require(w.Ended && w.Shared == "RESULT SHORT=R" && run.Clear && jobs == 1,"Voluntary status");
    }

    internal static void TrainingRoutes()
    {
        trainingRoutes = true;
        Exercise(8,11);
        Console.WriteLine("PASS training without second capture and focus loss at training");
    }

    internal static void Run()
    {
        Exercise(0,8);
        Console.WriteLine("PASS detached 13 prompts, uncertain, revision, timeout, focus loss, failed release and zero previews");
        Console.WriteLine($"PASS logic checks={count} screens={saved.Count} desktop=0");
    }

    private static void Exercise(int first,int last)
    {
        using var shapes = new Patterns();
        var scene = Scene.Make(42) with {Mirror=false};
        float[][] art = new[] { Lids.Open, new Lids(0,.6), new Lids(.55,0), Lids.Blink,
            new Lids(.85,.75), new Lids(.75,.4), new Lids(.6,.13), new Lids(.7,.7) }
            .Select(l => shapes.Pair(scene,l)).ToArray();
        try
        {
            if (!trainingRoutes)
            {
                Lamps();
                Receipt.Test();
                ReleaseLog.Test();
                Groups(art);
            }
            for (int i=first; i<last; i++) Window(art,i);
        }
        finally { foreach (var row in art) Array.Clear(row); }
    }
}
