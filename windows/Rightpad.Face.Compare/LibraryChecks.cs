using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using static Rightpad.Face.PersonalFit.LogicChecks;

namespace Rightpad.Face.PersonalFit;

internal static class LibraryChecks
{
    private static void Refuse(Action attempt)
    {
        try { attempt(); }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException
            or CryptographicException or UnauthorizedAccessException) { return; }
        throw new Exception("Forbidden operation succeeded");
    }

    internal static void CheckCpu()
    {
        using var current=Process.GetCurrentProcess();
        var files=current.Modules.Cast<ProcessModule>().Select(m=>m.ModuleName.ToLowerInvariant()).ToArray();
        Require(files.Contains("onnxruntime.dll") && !files.Any(s=>s.Contains("cuda") ||
            s.Contains("cublas") || s.Contains("cudnn") || s.Contains("torch")), "Accelerator in CPU host");
        Console.WriteLine("PASS CPU-only process CUDA=0 Torch=0");
    }

    private static void SavePanel(VersionWindow w,string name)
    {
        Require(!Host.Claimed && !w.IsLoaded, "Only built-in UI");
        var board=w.Board;
        board.Measure(new Size(board.Width,board.Height));
        board.Arrange(new Rect(0,0,board.Width,board.Height));
        board.UpdateLayout();
        var image=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        image.Render(board);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Open(Path.Combine(Host.Evidence,name+".png"),FileMode.CreateNew);
        encoder.Save(output);
    }

    private static Scores Signature(PersonalModel model)
    {
        using var pattern=new Patterns();
        var x=pattern.Pair(Scene.Make(25341),new Lids(.09,.49));
        try { return model.Predict(x); }
        finally { Array.Clear(x); }
    }

    // Generated fixtures deliberately reset frame numbers every round.
    // Exercise the real selection, confirmation and CPU candidate paths.
    private static void Walk(Vault vault,int rounds,bool cancel,bool interrupt=false)
    {
        long now=3_000_000, frame=0;
        int starts=0, stops=0;
        async Task Capture(FitRun run,bool lamps,CancellationToken token)
        {
            Require(Interlocked.Increment(ref starts)==run.Round+(lamps ? 2 : run.Exam ? 1 : 0),"Unexpected preview");
            try { await Task.Delay(Timeout.Infinite,token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            Interlocked.Increment(ref stops);
        }
        using var patterns=new Patterns();
        using var session = new FitRun(Capture,true,()=>now,rounds:rounds,saveTo:vault);
        var w=new FitWindow(session);
        if (rounds==6) Save(w,"multi-start");
        using var captured=new ManualResetEventSlim();
        float[][]? buffers=null;
        session.InspectDrawing=sets =>
        {
            var set=sets[0];
            Require(sets.Length==3 && sets.Select(t=>t.Method).SequenceEqual(Enum.GetValues<Method>()) &&
                sets.All(t=>t.Rounds==rounds && t.Check.Select(x=>(x.Segment,x.Source)).SequenceEqual(set.Check.Select(x=>(x.Segment,x.Source))) &&
                    !t.Fit.Any(x=>t.Check.Any(y=>x.Segment==y.Segment))) &&
                sets[1].Fit.Count==set.Fit.Count && sets[2].Fit.Count>set.Fit.Count &&
                sets[2].Fit.Where(t=>t.Side!=Intent.None).GroupBy(t=>t.Segment).All(g=>g.Count()<=5),"Three matched sets");
            var all=set.Fit.Concat(set.Check).ToArray();
            buffers=sets.SelectMany(t=>t.Fit.Concat(t.Check)).Select(x=>x.Pixels).ToArray();
            Require(set.Rounds==rounds && set.Fit.All(x=>set.Check.All(y=>x.Segment!=y.Segment)) &&
                all.All(x=>Lesson.At(x.Segment%Lesson.Count)==x.Side) && stops==rounds,"Stage/group isolation");
            if (rounds==6)
            {
                Require(set.Fit.Count==624 && set.Check.Count==300 &&
                    set.Fit.Count(x=>x.Side==Intent.Left)==24 && set.Fit.Count(x=>x.Side==Intent.Right)==24 &&
                    set.Fit.Where(x=>x.Side==Intent.None).Select(x=>x.Segment).Distinct().Count()==12 &&
                    set.Check.Select(x=>x.Segment).Distinct().Order().SequenceEqual([10,11,12,23,24,25,36,37,38,49,50,51,62,63,64,75,76,77]),
                    "Six complete rounds");
                Console.WriteLine("PASS rounds=6 train=624 held=300 left=24 right=24 natural=12 noLeak=True");
            }
            if (rounds==2) Require(all.All(x=>x.Segment is not (1 or 4)) && set.Fit.Count==206 &&
                set.Check.Count==100, "Partial round not combined");
            captured.Set();
        };
        void Wait() { for (int i=0;i<3;i++) { now+=200_000; w.Refresh(); } }
        void Settled(int seconds=5)
        {
            Require(SpinWait.SpinUntil(()=>session.Settled,TimeSpan.FromSeconds(seconds)),"Release pending");
            w.Refresh();
        }
        for (int round=1;round<=rounds;round++)
        {
            var scene=Scene.Make(41+round) with { Mirror=false };
            var art=new[] { Lids.Open, new Lids(.05,.64), new Lids(.65,.04),Lids.Blink }
                .Select(l=>patterns.Pair(scene,l)).ToArray();
            void Next()
            {
                now+=40_000;
                var v=session.Snapshot;
                int pose=v.Stage==Stage.Cue && v.Now-v.Began is >= 560_000 and < 1_040_000 ?
                    v.Target==Intent.None ? 3 : (int)v.Target : 0;
                var key = new Ticket(1,++frame,now-3500,frame*85,(int)(frame%3));
                var location = new Location(key,-22,false,true,true,
                    new(new(1050,540),new(1120,540)),new(new(880,540),new(950,540)));
                session.Receive(key,location,art[pose]);
                w.Refresh();
            }
            frame=0;
            w.TestClick(-2);
            Require(SpinWait.SpinUntil(()=>starts==round,2500),"Round opening");
            for (int i=0;i<9;i++) Next();
            Require(w.Shown.Preview && w.Shown.Stable,"Preview after camera restart");
            w.TestClick(-2);
            int clicks=0;
            bool retry=true;
            for(int i=0;i<2200 && (w.Shown.Running || w.Shown.Stage==Stage.Pick);i++)
            {
                if(w.Shown.Running) { Next(); continue; }
                Require(10>clicks && w.Shown.Target!=Intent.None && !w.Empty && session.Paused &&
                    w.Shown.Offers>0 && starts==round && stops==round-1,"Immediate pick");
                var priorPick=w.Shown;
                w.TestClick(0);
                Wait();
                Require(w.Shown.Token==priorPick.Token,"Unarmed pick");
                if(retry)
                {
                    retry=false;
                    Save(w,"multi-pick");
                    w.TestClick(-4);
                    Require(w.Shown.Stage==Stage.Settle && w.Shown.Index==priorPick.Index && w.FixtureWiped,"Retry");
                    w.TestClick(-2,priorPick);
                    Require(w.Shown.Index==priorPick.Index,"Stale click");
                    continue;
                }
                bool skip=rounds==2 && round==1 && w.Shown.Index is 1 or 4;
                w.TestClick(skip ? -2 : 0);
                Require(w.Shown.Index==priorPick.Index+1 && w.FixtureWiped,"Old pictures retained");
                clicks++;
            }
            Settled();
            Require(stops==round && clicks==10,"Round ended before ten choices");
            foreach (var a in art) Array.Clear(a);
            Wait();
            var review=w.Shown;
            Require(review.Stage==Stage.Review && w.FixtureWiped && !Path.Exists(vault.FixturePath),"Review");
            if (round < rounds)
            {
                Save(w,rounds==2 ? "partial" : "multi-review");
                if (rounds==2)
                {
                    Require(!session.Counts().Enough,"Gap not found");
                    w.TestClick(-2);
                    Require(w.Shown.Stage==Stage.Review,"Shortage ended round early");
                }
                w.TestClick(-3);
                w.TestClick(-2);
                Wait();
                w.TestClick(-2,review);
                Require(w.Shown.Stage==Stage.Between && starts==round && w.Empty && !session.Clear,
                    "Next camera opened without consent");
                Save(w,"between");
                if (interrupt)
                {
                    w.LoseFocus();
                    Settled();
                    Require(w.Ended && session.Clear && !Path.Exists(vault.FixturePath),"Pooled samples on focus loss");
                    return;
                }
            }
            else
            {
                w.TestClick(-3);
                Require(w.Shown.Stage==Stage.Review && session.Counts().Enough,"Too many rounds");
                Save(w,rounds==2 ? "partial-recovered" : "multi-last");
                w.TestClick(-2);
            }
        }
        Settled(265);
        Wait();
        Require(captured.IsSet && buffers!.All(p=>p.AsSpan().IndexOfAnyExcept(0f)<0) &&
            w.Shown.Stage==Stage.ExamReady && !session.Pending && starts==rounds && !Path.Exists(vault.FixturePath),
            "Training wipe or export");
        Save(w,"exam-ready");
        session.AskToSave(w.Shown.Token);
        Require(session.Snapshot.Stage==Stage.ExamReady && !session.StartLampPreview(w.Shown.Token),"Bypass");
        bool scored=false;
        session.InspectScores=rows=>
        {
            foreach(var r in rows)
                Console.WriteLine($"DRAWN {r.Method} L={r.Left} R={r.Right} miss={r.Miss} errors={r.DiscreteErrors} hold={r.Interrupted}");
            Require(stops==rounds+1 && rows.All(r=>r.TotalLeft==5 && r.TotalRight==5 && r.Inference.Count>0),"Exam timeline");
            scored=true;
        };
        w.TestClick(-2);
        Require(SpinWait.SpinUntil(()=>starts==rounds+1,3000),"Check preview");
        var poseSet=new[] { Lids.Open,new Lids(.06,.65),new Lids(.64,.05),Lids.Blink }
            .Select(l=>patterns.Pair(Scene.Make(42) with {Mirror=false},l)).ToArray();
        frame=0;
        for(int i=0;i<2100 && (w.Shown.Preview || w.Shown.Running);i++)
        {
            now+=40_000;
            var v=session.Snapshot;
            long dt=v.Now-v.Began;
            int pose=v.Stage==Stage.Cue && dt>=480_000 && (v.Question.Kind==TaskKind.Hold || dt<930_000) ?
                v.Target==Intent.None ? 3 : (int)v.Target : 0;
            var k=new Ticket(1,++frame,now-3500,frame*85,(int)(frame%3));
            session.Receive(k,new Location(k,-22,false,true,true,
                new(new(1050,540),new(1120,540)),new(new(880,540),new(950,540))),poseSet[pose]);
            w.Refresh();
            Require(w.Shown.Stage!=Stage.Pick,"Unexpected choice during checks");
            if(w.Shown.Preview && w.Shown.Stable) w.TestClick(-2);
        }
        foreach(var pixels in poseSet) Array.Clear(pixels);
        Settled(60);
        Wait();
        Require(scored && w.Shown.Stage==Stage.Trained && w.Shown.Winner!=null && session.Pending,"No winner");
        session.AskToSave(w.Shown.Token);
        Require(session.Snapshot.Stage==Stage.Trained,"Save before lamps");
        w.TestClick(-2);
        Require(SpinWait.SpinUntil(()=>starts==rounds+2,3000),"Lamp preview");
        var pair=patterns.Pair(Scene.Make(888),Lids.Open);
        for(int j=1;j<=14;j++)
        {
            now+=40_000;
            var key=new Ticket(1,j,now-5000,j*81,j%3);
            session.Receive(key,new Location(key,-22,false,true,true,
                new(new(1050,540),new(1120,540)),new(new(880,540),new(950,540))),pair);
            w.Refresh();
        }
        Array.Clear(pair);
        Require(w.Shown is {Stage:Stage.LampPreview,Stable:true},"Lamp preview ready");
        w.TestClick(-2);
        Wait();
        Require(w.Shown.Stage==Stage.Lighting,"Lighting");
        w.TestClick(-2);
        Settled();
        Wait();
        Require(stops==rounds+2 && session.Pending && w.Shown.Stage==Stage.Done,"Pending consent");
        var old=w.Shown;
        w.TestClick(-2);
        w.TestClick(-2);
        Wait();
        w.TestClick(-2,old);
        Require(w.Shown.Stage==Stage.ConfirmSave && !Path.Exists(vault.FixturePath),"Premature save");
        if (cancel) w.LoseFocus();
        else w.TestClick(-2);
        Require(session.Clear && !session.Pending && (cancel ? !Path.Exists(vault.FixturePath) :
            session.Saved==true && vault.List().Single().Current),"Final choice");
        w.RequestClose();
        Require(w.Ended && !w.Failed && w.Empty && session.Clear && w.Shared==null,"Close without sharing");
    }

    internal static void Rounds()
    {
        var vault=Vault.Fixture();
        Require(vault.List().Length==0 && !Path.Exists(vault.FixturePath),"New fixture only");
        Refuse(()=>Vault.Local());
        Refuse(()=>vault.Current().Dispose());
        Walk(vault,2,true,true);
        Walk(vault,2,true);
        Walk(vault,6,false);
        using var before=vault.Current();
        var primary=Signature(before);
        using var set=LearningChecks.Draw(993,false);
        using var other=Task.Run(()=>Trainer.Fit(set,CancellationToken.None,retain:true)).GetAwaiter().GetResult();
        using var fresh=other.Take()!;
        var secondary=Signature(other.Model);
        Require(primary!=secondary,"Two distinct fixtures");
        var unchanged=File.ReadAllBytes(vault.FixturePath);
        Refuse(()=>vault.Save(fresh,true));
        using (File.Open(vault.FixturePath,FileMode.Open,FileAccess.Read,FileShare.Read))
            Refuse(()=>vault.Save(fresh));
        Require(unchanged.AsSpan().SequenceEqual(File.ReadAllBytes(vault.FixturePath)),"Transaction changed old data");
        var id=vault.Save(fresh);
        var blob=File.ReadAllBytes(vault.FixturePath);
        Require(blob.AsSpan().IndexOf(fresh.Bytes.AsSpan(2000,80))<0 &&
            blob.AsSpan().IndexOf("anatomical-LR"u8)<0 && blob.AsSpan().IndexOf("rp-fit-1"u8)<0 &&
            vault.List().Length==2 && vault.List()[0].Id==id,"Plaintext model or lost old version");
        fresh.Dispose();
        Require(fresh.Bytes.AsSpan().IndexOfAnyExcept((byte)0)<0,"Unwiped candidate");
        File.WriteAllText(Path.Combine(Host.Evidence,"generated-signatures.txt"),primary+"\n"+secondary);
        Console.WriteLine("PASS atomic publication denied before rename and on locked target; no plaintext graph");
        Console.WriteLine("PASS synthetic encrypted versions, multi-round UI and cancellation");
    }

    internal static void Reopen()
    {
        var vault=Vault.Fixture();
        var labels=File.ReadAllLines(Path.Combine(Host.Evidence,"generated-signatures.txt"));
        void Is(int index)
        {
            using var model=vault.Current();
            Require(Signature(model).ToString()==labels[index],"Restart prediction changed");
        }
        var entries=vault.List();
        Require(entries.Length==2 && entries[0].Current && !entries[1].Current,"Reopen");
        var first=entries[1].Id;
        var second=entries[0].Id;
        Is(1);
        string stage=Path.Combine(Path.GetDirectoryName(vault.FixturePath)!,Guid.NewGuid().ToString("N")+".pending");
        File.WriteAllBytes(stage,File.ReadAllBytes(vault.FixturePath)[..300]);
        Is(1);
        Require(File.Exists(stage),"Read-only mode mutated storage");
        long now=100;
        var panel=new VersionWindow(vault,()=>now);
        SavePanel(panel,"versions");
        panel.TestClick("使用这版");
        Is(1);
        now+=600;
        panel.TestClick("使用这版");
        SavePanel(panel,"restore");
        panel.TestClick("确认使用这版");
        now+=600;
        panel.TestClick("确认使用这版",true);
        Is(1);
        panel.TestClick("确认使用这版");
        Is(0);
        Require(!File.Exists(stage),"Interrupted publication not cleaned on next write");
        now+=600;
        panel.TestClick("删除");
        SavePanel(panel,"delete");
        now+=600;
        panel.TestClick("取消，返回");
        Require(vault.List().Length==2,"Cancel deleted data");
        vault.Choose(second);
        var raw=File.ReadAllBytes(vault.FixturePath);
        var altered=raw.ToArray();
        altered[10]^=1;
        File.WriteAllBytes(vault.FixturePath,altered);
        Refuse(()=>vault.List());
        File.WriteAllBytes(vault.FixturePath,raw[..^1]);
        Refuse(()=>vault.Current().Dispose());
        File.WriteAllBytes(vault.FixturePath,[..raw,1]);
        Refuse(()=>vault.List());
        altered=raw.ToArray();
        altered[8+BitConverter.ToInt32(raw,4)+55]^=1;
        File.WriteAllBytes(vault.FixturePath,altered);
        Refuse(()=>vault.Current().Dispose());
        Require(vault.List()[0].Current,"Silent fallback");
        vault.Choose(first);
        Is(0);
        Refuse(()=>vault.Choose(second));
        Is(0);
        var retained=File.ReadAllBytes(vault.FixturePath);
        vault.Delete(first);
        Require(!vault.List().Single().Current,"Deletion silently activated another model");
        Refuse(()=>vault.Current().Dispose());
        File.WriteAllBytes(vault.FixturePath,retained);
        Is(0);
        var finish=new VersionWindow(vault,()=>now);
        now+=600;
        finish.TestClick("删除");
        now+=600;
        finish.TestClick("确认删除这版");
        Require(vault.List().Single().Id==first,"Selective deletion");
        Is(0);
        vault.Delete(first);
        Require(vault.List().Length==0 && !Path.Exists(vault.FixturePath) &&
            !Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(vault.FixturePath)!).Any(),"Last delete");
        Refuse(()=>vault.Current().Dispose());
        SavePanel(new VersionWindow(null,()=>now),"disabled");
        CheckCpu();
        Console.WriteLine("PASS separate process, CPU, rollback, failure, corruption and deletion");
    }
}
