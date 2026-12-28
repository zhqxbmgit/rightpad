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
            Require(Interlocked.Increment(ref starts)==run.Round+(lamps ? 1 : 0),"Unexpected preview");
            try { await Task.Delay(Timeout.Infinite,token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            Interlocked.Increment(ref stops);
        }
        using var patterns=new Patterns();
        using var session = new FitRun(Capture,true,()=>now,rounds:rounds,saveTo:vault);
        var w=new FitWindow(session);
        if (rounds==3) Save(w,"multi-start");
        using var captured=new ManualResetEventSlim();
        float[][]? buffers=null;
        session.InspectDrawing=set =>
        {
            var all=set.Fit.Concat(set.Check).ToArray();
            buffers=all.Select(x=>x.Pixels).ToArray();
            Require(set.Rounds==rounds && set.Fit.All(x=>set.Check.All(y=>x.Segment!=y.Segment)) &&
                all.All(x=>Lesson.At(x.Segment%Lesson.Count)==x.Side) && stops==rounds,"Stage/group isolation");
            if (rounds==3)
            {
                Require(set.Fit.Count==312 && set.Check.Count==150 &&
                    set.Fit.Count(x=>x.Side==Intent.Left)==12 && set.Fit.Count(x=>x.Side==Intent.Right)==12 &&
                    set.Fit.Where(x=>x.Side==Intent.None).Select(x=>x.Segment).Distinct().Count()==6 &&
                    set.Check.Select(x=>x.Segment).Distinct().Order().SequenceEqual([10,11,12,23,24,25,36,37,38]),
                    "Three complete rounds");
                Console.WriteLine("PASS rounds=3 train=312 held=150 left=12 right=12 natural=6 noLeak=True");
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
            for (int i=0;w.Shown.Running && i<1650;i++) Next();
            Settled();
            Require(w.Shown.Stage==Stage.Pick && stops==round,"Clean release before choices");
            for (int i=0;i<10;i++)
            {
                Wait();
                Require(w.Shown.Stage==Stage.Pick,"Expected ten choices");
                bool skip=rounds==2 && round==1 && w.Shown.Index is 1 or 4;
                w.TestClick(skip ? -2 : 0);
            }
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
        Settled(95);
        Wait();
        Require(captured.IsSet && buffers!.All(p=>p.AsSpan().IndexOfAnyExcept(0f)<0) &&
            w.Shown.Stage==Stage.Trained && session.Pending && !Path.Exists(vault.FixturePath),"Training wipe or export");
        session.AskToSave(w.Shown.Token);
        Require(session.Snapshot.Stage==Stage.Trained,"Save before lamps");
        w.TestClick(-2);
        Require(SpinWait.SpinUntil(()=>starts==rounds+1,3000),"Lamp preview");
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
        Require(stops==rounds+1 && session.Pending && w.Shown.Stage==Stage.Done,"Pending consent");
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
        Walk(vault,3,false);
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
