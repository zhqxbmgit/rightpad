using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

internal static class LogicChecks
{
    private static int count;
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


    private static void Scoring(float[][] art)
    {
        using var clip=new Clip();
        for(int n=1;n<=100;n++)
        {
            long us=n*50_000;
            if(n==20) clip.Prompt(us);
            if(n==66) clip.Release(us);
            Require(clip.Add(new(1,n,us,n,n%3),us+1000,art[n>=25 && n<45 ? 1 : 0]),"Scoring frame");
        }
        Require(clip.Seal(Intent.Left,true),"Scoring clip");
        var hint=clip.Estimate(0);
        Require(hint.Start==1_250_000 && hint.Back==2_250_000,"Motion timing");
        Comparison.Report Flash(TaskKind kind,params (int first,int last,Intent side)[] times)
        {
            var row=new Comparison.Report(Method.Original);
            var trace=new Intent[100];
            foreach(var (a,b,t) in times) Array.Fill(trace,t,a-1,b-a);
            row.Record(new(kind is TaskKind.Blink or TaskKind.Natural ? Intent.None : Intent.Left,kind),clip,trace,hint);
            return row;
        }
        const Intent L=Intent.Left, R=Intent.Right;
        Require(Flash(TaskKind.Single,(26,46,L)).Left==1 &&
            Flash(TaskKind.Single,(26,46,R)).Wrong==1 && Flash(TaskKind.Single).Miss==1 &&
            Flash(TaskKind.Single,(26,46,L),(51,59,L)).Repeats==1 &&
            Flash(TaskKind.Single,(26,101,L)).Sticky==1 &&
            Flash(TaskKind.Hold,(26,46,L)).Interrupted==1 &&
            Flash(TaskKind.Hold,(26,69,L)).Left==1 &&
            Flash(TaskKind.Natural,(26,46,L)).RestLights==1 &&
            Flash(TaskKind.Blink,(26,46,L)).BlinkLights==1,"Scoring cases");
        var rows=Enum.GetValues<Method>().Select(m=>new Comparison.Report(m)
            { TotalLeft=5,TotalRight=5,Left=5,Right=5 }).ToArray();
        var a=rows[0]; var b=rows[1]; var c=rows[2];
        Outcome Choose()=>Comparison.Decide(rows,true);
        Require(Choose()==new Outcome(Method.Original,Difference.Close,Difference.Close) &&
            Comparison.Decide([a,b,b],true).Pick==null,"Tie or incomplete");
        a.Left=4;
        Require(Choose().Pick==Method.Original,"One missed single must not force a replacement");
        a.Right=4;
        Require(Choose().Pick==Method.Automatic,"Single wins tie with multi");
        b.Left=3;
        Require(Choose()==new Outcome(Method.Neighbours,Difference.Better,Difference.Better) &&
            Comparison.Decide(rows,false)==new Outcome(Method.Original,Difference.Unknown,Difference.Unknown),
            "Decisive multi or no support");
        b.BlinkLights++; a.Interrupted++; Require(Choose().Pick==Method.Neighbours,"Hold and veto");
        a.Wrong++; c.Right=0;
        Require(Choose().Pick==null && Choose().Old==Difference.Neither,"Unsafe set");
        c.Right=5;
        Require(Choose().Pick==Method.Neighbours && Comparison.Decide(rows,false).Pick==null,"No neighbours, no D");
        a.Left=a.Right=b.Left=b.Right=5;
        a.Wrong=a.Interrupted=b.BlinkLights=0;
        foreach(var r in rows)
        {
            r.TimedCues.AddRange([1,2,3,4]);
            r.Onset.AddRange([90000,90000,90000,90000]);
            r.Release.AddRange([70000,70000,70000,70000]);
            r.Inference.AddRange([120,120,120,120]);
        }
        c.Onset.Clear(); c.Onset.AddRange([30000,30000,30000,30000]);
        Require(Choose().Pick==Method.Neighbours,"Paired timing");
        c.TimedCues[2]=5;
        Require(Choose().Pick==Method.Original,"Different observations");
        c.TimedCues[2]=3;
        c.Inference.Clear(); c.Inference.AddRange([2500,2500,2500,2500]);
        Require(Choose().Pick==Method.Original,"CPU regression");
        using var verify=new Comparison();
        Require(!verify.Complete,"Empty check");
        Rejected(()=>verify.Replay([],default));
        using var gap=new Clip();
        gap.Missing();
        Rejected(()=>verify.Add(0,gap));
        using var choices=new Clip();
        for(int n=1;n<=38;n++)
        {
            if(n==10) choices.Prompt(n*40_000);
            if(n==31) choices.Release(n*40_000);
            if(n==15) choices.Missing();
            Require(choices.Add(new(1,n,n*40_000,n,n%3),n*40_000+3000,
                art[n>=14 && n<19 ? 2 : n>=23 && n<28 ? 5 : 0]),"Choice frame");
        }
        Require(choices.Seal(Intent.Right),"Automatic choice");
        using var first=choices.Select(1,1);
        var id=first.For(Method.Automatic).Single().Key;
        Rejected(()=>first.For(Method.Original).ToArray());
        Rejected(()=>choices.Select(1,2));
        var support=first.For(Method.Neighbours).ToArray();
        Require(support.Length is >=1 and <=5 && support.All(f=>(f.Key.Source<15)==(id.Source<15)),"Crossed gap");
        using var demos=new Demonstrations();
        demos.Include(first);
        Rejected(()=>demos.Include(first));
        Rejected(()=>demos.Split());
    }

    private static void Interrupt(float[][] art,int test)
    {
        long now=1_000_000;
        using var open=new ManualResetEventSlim();
        async Task Observe(FitRun run,bool light,CancellationToken stop)
        {
            open.Set();
            try { await Task.Delay(-1,stop); }
            catch (OperationCanceledException) when(stop.IsCancellationRequested) { }
            if(test==3) throw new InvalidDataException("Simulated release failure");
        }
        using var session=new FitRun(Observe,true,()=>now);
        var w=new FitWindow(session);
        w.TestClick(-2);
        Require(open.Wait(2500),"Source pending");
        for(int i=1;i<=14;i++)
        {
            now+=40_000;
            var k=new Ticket(1,i,now-1500,i,i%3);
            session.Receive(k,Site(k),art[0]);
            w.Refresh();
        }
        Require(w.Shown.Stable,"Preview");
        var old=w.Shown;
        w.TestClick(-2);
        Require(w.Shown.Stage==Stage.Settle && w.Empty,"Begin");
        now+=360_000;
        w.Refresh();
        Require(w.Shown is {Stage:Stage.Preview,Stable:false} && w.Empty,"Stalled capture");
        w.TestClick(-2,old);
        Require(w.Shown.Stage==Stage.Preview,"Stale click");
        if(test==0) w.LoseFocus();
        if(test==1) { now+=500_000; w.Refresh(); }
        if(test==2) for(int i=0;i<151;i++) { now+=400_000; w.Refresh(); }
        if(test==3) session.Stop();
        Require(SpinWait.SpinUntil(()=>session.Settled,2500),"Capture release");
        w.Refresh();
        Require(session.Clear && w.FixtureWiped && (test==3 ? w.Failed : w.Shown.Stage==Stage.Stopped),"Exit");
    }

    private static void Pick(float[][] art,int test)
    {
        long now = 10_000_000, seq = 0;
        int jobs = 0;
        async Task Hold(FitRun owner, bool lights, CancellationToken stop)
        {
            if (lights) throw new InvalidOperationException("Unexpected lights");
            Interlocked.Increment(ref jobs);
            try { await Task.Delay(Timeout.Infinite,stop); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }

        }
        using var run = new FitRun(Hold,true,() => now);
        var w = new FitWindow(run);
        void Frame(bool missing=false)
        {
            now += missing ? 30_000 : 50_000;
            var v = run.Snapshot;
            var k = new Ticket(1,++seq,now-3000,seq*100,(int)(seq%3));
            int pose = 0;
            if (v.Stage == Stage.Cue && (test==0 || v.Index==0))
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

        for(int i=0;w.Shown.Running && w.Shown.Index<2 && i<220;i++) Frame();
        if(test==0)
        {
            Require(w.Shown.Stage==Stage.Settle && w.Shown.Index==2 && run.Counts()==(0,1,1,false) &&
                w.FixtureWiped && jobs==1,"Automatic next gesture");
            Save(w,"next");
            w.LoseFocus();
        }
        else
        {
            Require(w.Shown is {Stage:Stage.Retry,Index:1} && jobs==1 && run.Paused && w.FixtureWiped,
                "No motion must not invent training data");
            Save(w,"retry");
            var stale=w.Shown;
            Wait();
            w.TestClick(-2,stale);
            Require(w.Shown.Stage==Stage.Retry,"Fast acceptance");
            if(test==1)
            {
                for (int i=0;i<155;i++) { now+=400_000; w.Refresh(); }
                Require(w.Shown.Stage==Stage.Stopped,"Retry timeout");
            }
            else
            {
                w.TestClick(test==2 ? -2 : -3);
                Require(w.Shown.Stage==Stage.Settle && w.Shown.Index==(test==2 ? 1 : 2) &&
                    run.Counts()==(0,0,1,false),"Failed retry or skip");
                w.RequestClose();
            }
        }
        End();
    }

    internal static void Run()
    {
        using var shapes=new Patterns();
        var scene=Scene.Make(42) with {Mirror=false};
        float[][] art=new[] { Lids.Open,new Lids(0,.6),new Lids(.55,0),Lids.Blink,
            new Lids(.85,.75),new Lids(.75,.4),new Lids(.6,.13),new Lids(.7,.7) }
            .Select(l=>shapes.Pair(scene,l)).ToArray();
        try
        {
            Lamps(); Receipt.Test(); ReleaseLog.Test(); Groups(art);
            Scoring(art);
            for(int test=0;test<4;test++) Pick(art,test);
            for(int test=0;test<4;test++) Interrupt(art,test);
        }
        finally { foreach(var pixels in art) Array.Clear(pixels); }
        Console.WriteLine("PASS automatic anchor, neighbour bounds, retry and no manual picks");
        Console.WriteLine("PASS comparison, exclusions, tie, missed, hold, repeat, blink, wrong, incomplete, reset and wipe");
        Console.WriteLine($"PASS logic checks={count} screens={saved.Count} desktop=0");
    }
}
