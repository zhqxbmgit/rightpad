using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;
using Rightpad.Face.TcnLibrary;

namespace Rightpad.Face.PersonalFit;

internal static partial class Checks
{
    private static long clock = 1_000_000;
    private static byte[] drawings = [];
    internal static long Clock() => Interlocked.Read(ref clock);
    private static void Require(bool ok, string what)
    {
        if (!ok) throw new InvalidDataException(what);
    }
    internal static void Reject(Action action, string what)
    {
        try { action(); }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or
            IOException or CryptographicException or OperationCanceledException or
            Microsoft.ML.OnnxRuntime.OnnxRuntimeException) { return; }
        throw new InvalidDataException("Unexpected acceptance: " + what);
    }
    private static string Proof(string leaf) => Path.Combine(Host.Evidence,leaf);
    private static void Shot(Grid board, string name)
    {
        Require(!Host.Claimed && PresentationSource.FromVisual(board) == null,"Detached only");
        board.Measure(new Size(1040,700));
        board.Arrange(new Rect(0,0,1040,700));
        board.UpdateLayout();
        void Visit(DependencyObject obj)
        {
            if (obj is UIElement e && e.Visibility != Visibility.Visible) return;
            if (obj is Button or TextBlock)
            {
                var item = (FrameworkElement)obj;
                var point = item.TranslatePoint(new(0,0),board);
                Require(point.X >= 0 && point.Y >= 0 && point.X + item.ActualWidth <= 1040 &&
                    point.Y + item.ActualHeight <= 700,"Overflow " + name + " " + item);
                if (item is Button b) Require(b.ActualHeight >= 60 && b.ActualWidth >= 190,"Button target");
            }
            for (int i=0; i<VisualTreeHelper.GetChildrenCount(obj); i++) Visit(VisualTreeHelper.GetChild(obj,i));
        }
        Visit(board);
        var bitmap = new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        bitmap.Render(board);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Open(Proof(name + ".png"),FileMode.CreateNew);
        encoder.Save(file);
    }

    private static void Draw(int g,int n,float[] pair)
    {
        var values = MemoryMarshal.Cast<byte,short>(drawings.AsSpan((g*144+n)*8192,8192));
        for (int y=0; y<64; y++)
        for (int x=0; x<64; x++)
        {
            int k=y*256+x*2;
            pair[k]=pair[k+1]=pair[k+128]=pair[k+129]=values[y*64+x]/8192f;
        }
    }

    private static Task Record(bool weak, LocalSession.Deliver deliver,CancellationToken stop)
    {
        long begin=clock;
        long seq=0;
        var pixels = new float[EyeCrop.Pair];
        for (int g=0; g<24; g++)
        for (int i=0; i<144; i++)
        {
            if (g==0 && i%7==3) continue;
            bool flat = weak && g<16 && Recorder.Plan[g].Cue==Cue.LR;
            Draw(flat ? 0 : weak && g==3 ? 0 : weak && g==10 ? 15 : g,flat ? 0 : i,pixels);
            stop.ThrowIfCancellationRequested();
            clock=begin+g*Recorder.Span+12500+i*25000;
            deliver(++seq,clock,seq,(int)(seq%3),pixels,true);
        }
        Array.Clear(pixels);
        return Task.CompletedTask;
    }

    // Fixture-only fingerprint over ALL 28+7 float outputs and decisions on
    // held-out clips, not merely a model hash or the number of lit lamps.
    private static string Trace(Network model)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var (image,time) = model.FixtureGraphs;
        var pixels = new float[EyeCrop.Pair];
        var expected = new float[144*35];
        int left=0,right=0;
        for (int g=16; g<24; g++)
        {
            for (int i=0; i<144; i++)
            {
                Draw(g,i,image.Input);
                image.Predict();
                for (int k=0; k<26; k++)
                {
                    var row=time.Input.AsSpan(k*15,15);
                    row[1..].CopyTo(row);
                    row[^1]=k<24 ? image.Output[k] : k==24 ? (i==0 ? 0 : .5f) : 1f;
                }
                time.Predict();
                image.Output.CopyTo(expected,35*i);
                time.Output.CopyTo(expected,35*i+28);
            }
            hash.AppendData(MemoryMarshal.AsBytes(expected.AsSpan()));
            model.Cpu.Reset();
            var cycle=new Cycle();
            for (int i=0; i<144; i++)
            {
                long t=12500+25000*i;
                Draw(g,i,pixels);
                var phase=model.Cpu.Forward(pixels,t,expected.AsSpan(35*i,35)).Phase;
                var d=cycle.Receive(t,phase);
                hash.AppendData(new byte[]{(byte)phase,(byte)d.Start,(byte)d.Light});
                if (d.Start==Intent.Left) left++;
                if (d.Start==Intent.Right) right++;
            }
            model.Cpu.Reset();
        }
        Array.Clear(pixels);
        Array.Clear(expected);
        Require(model.Cpu.Empty && left>0 && right>0,"History and nontrivial output");
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void Advance(FitWindow w,int ms=550)
    {
        while (ms>0)
        {
            int step=Math.Min(100,ms);
            clock+=step*1000;
            w.Refresh();
            ms-=step;
        }
    }

    private static void Wait(FitWindow w,Func<bool> ok,string what)
    {
        for (int i=0; i<3000 && !ok(); i++) { Thread.Sleep(2); w.Refresh(); }
        Require(ok(),what + " " + w.Headline.Text);
    }

    private static FitWindow Light(Trial? run,string? shot=null,bool sourceFailure=false,string? expected=null,
        LocalSession? scope=null)
    {
        var delivered=new TaskCompletionSource<LocalSession.Deliver>(TaskCreationOptions.RunContinuationsAsynchronously);
        var close=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Stream(LocalSession.Deliver lamps,CancellationToken stop)
        {
            stop.Register(() => {
                if (sourceFailure) close.SetException(new IOException("fixture stop"));
                else close.SetResult();
            });
            delivered.SetResult(lamps);
            return close.Task;
        }
        var w=scope!=null ? (FitWindow)scope.Panel(Stream) : new FitWindow(run!,LocalSession.Adapt(Stream));
        run=w.FixtureTrial;
        clock+=1_000_000;
        w.Refresh();
        Require(run.Page==Step.Ready && !delivered.Task.IsCompleted,"No premature preview or cold-start timeout");
        if (expected!=null)
        {
            Require(run.Loaded && run.FixtureCandidate==null && run.Current is { Current:true },"Load only");
            Require(Trace(run.FixtureModel)==expected,"Full CPU parity");
        }
        Advance(w);
        if (shot=="load") Shot(w.Board,"06-loaded");
        w.Click(w.MainButton);
        Require(delivered.Task.Wait(3000),"Explicit preview");
        var session=delivered.Task.Result;
        var pixels=new float[EyeCrop.Pair];
        int seq=0;
        void Send(int g,int n)
        {
            Draw(g,n,pixels);
            clock+=25000;
            session(++seq,clock,seq,seq%3,pixels,true);
            w.Refresh();
        }
        for (int j=0; j<24; j++) Send(0,j);
        Require(!w.Empty && w.MainButton.IsEnabled,"Live preview only");
        w.Click(w.MainButton);
        Require(run.Page==Step.Lights && w.Empty,"Preview cleared");
        bool left=false,right=false;
        for (int j=0; j<144; j++)
        {
            Send(21,j);
            if (shot=="load" && !left && w.LeftTile.Lit) Shot(w.Board,"07-light");
            left|=w.LeftTile.Lit;
            right|=w.RightTile.Lit;
        }
        Array.Clear(pixels);
        if (shot=="load") Require(left && right,"Both lamps from cold model");
        w.Click(w.MainButton);
        Advance(w);
        Wait(w,()=>run.Page is Step.Offer or Step.Done or Step.Failed,"Source finished");
        Advance(w);
        Require(close.Task.IsCompleted && w.Empty && w.Shared==null,"Quiescent, no automatic sharing");
        return w;
    }

    private static void Train(bool second)
    {
        using var host=LocalSession.Training(true);
        Require(LocalSession.Prompts.Count==24 && host.Shared==null &&
            LocalSession.LeadMs+LocalSession.ActionMs+LocalSession.RestMs==3600,"New lesson");
        Require(host.LearnAsync(clock,(deliver,stop)=>Record(second,deliver,stop),CancellationToken.None)
            .GetAwaiter().GetResult(),"Training failed");
        var review=host.FixtureReview;
        var trial=host.FixtureTrial;
        Require(review.Complete==16 && review.CheckClips==8 && review.Weak==(second ? 2 : 0) && review.NewClean>=6,
            "Trained two distinct fixtures");
        string signature=Trace(trial.FixtureModel);
        if (second) Require(signature!=File.ReadAllText(Proof("first.sha256")),"Distinct outputs");
        File.WriteAllText(Proof(second ? "second.sha256" : "first.sha256"),signature);
        byte[] before=Vault.Snapshot();
        if (!second) Safeguards(trial);
        var window=Light(null,scope:host);
        Require(trial.Page==Step.Offer && !trial.Clean && window.Shared==null,"Offer after lamps only");
        if (!second) Shot(window.Board,"01-offer");
        window.Click(window.MainButton);
        window.Click(window.MainButton);
        Require(trial.Page==Step.Confirm,"No double click");
        Advance(window);
        if (second) Shot(window.Board,"04-new-version");
        else Shot(window.Board,"02-confirm");
        window.Click(window.SecondButton);
        Advance(window);
        Require(trial.Page==Step.Offer,"Back from confirm");
        window.Click(window.MainButton);
        Advance(window);
        window.Click(window.MainButton,true);
        Require(trial.Page==Step.Confirm && Vault.Snapshot().SequenceEqual(before),"No stale save");
        window.Click(window.MainButton);
        Wait(window,()=>trial.Page!=Step.Saving,"Save completed");
        Require(trial.Page==Step.Done && trial.Saved.HasValue && trial.Clean && window.Shared==null,
            "Explicit save with release");
        Advance(window);
        if (!second) Shot(window.Board,"03-saved");
        window.Click(second ? window.ExitButton : window.MainButton);
        Require(window.Ended && (host.Shared!=null)==!second && trial.Clean,"Sharing independent of save");
        Console.WriteLine("PASS r4 constructed training, 8 held-out, clean release, optional save, one opt-in");
    }

    private static void Reload(bool second,bool shot)
    {
        byte[] before=Vault.Snapshot();
        var timestamp=File.GetLastWriteTimeUtc(Vault.FixtureFile);
        using var host=LocalSession.Current();
        Reject(()=>new Vault().List(),"manage while read-only");
        Reject(()=>new Vault().PreviewSave(),"train while read-only");
        string expected=File.ReadAllText(Proof(second ? "second.sha256" : "first.sha256"));
        var w=Light(null,shot ? "load" : null,expected:expected,scope:host);
        var loaded=w.FixtureTrial;
        Require(loaded.Page==Step.Done && loaded.Clean && loaded.Saved==null,"No save on reload");
        w.Click(w.MainButton);
        Require(w.Ended && host.Shared is { Frames:144 },"Explicit share only");
        Require(Vault.Snapshot().SequenceEqual(before) && File.GetLastWriteTimeUtc(Vault.FixtureFile)==timestamp,
            "Read-only across load and lamps");
        Console.WriteLine($"PASS cold CPU {(second ? 2 : 1)}: 1152 frames, 40320 floats and every phase/start/light bit-identical, 144 free frames, unchanged file");
    }

    private static void Rollback()
    {
        using var host=LocalSession.Management();
        var vault=new Vault();
        var versions=vault.List();
        Require(versions.Length==2 && versions[0].Current && !versions[1].Current,"New active");
        var w=(VersionWindow)host.Panel();
        Shot(w.Board,"08-versions");
        w.TestClick("使用这版");
        clock+=550_000;
        w.TestClick("使用这版",true);
        w.TestClick("使用这版");
        Shot(w.Board,"09-rollback");
        w.TestClick("确认使用这版");
        clock+=550_000;
        w.TestClick("取消，返回");
        Require(vault.List().SequenceEqual(versions),"Cancel keeps both");
        clock+=550_000;
        w.TestClick("使用这版");
        clock+=550_000;
        w.TestClick("确认使用这版");
        Shot(w.Board,"10-rolled-back");
        var after=vault.List();
        Require(after.Length==2 && !after[0].Current && after[1].Current &&
            after.Select(v=>v.Id).SequenceEqual(versions.Select(v=>v.Id)),"Explicit rollback");
        Console.WriteLine("PASS version manager, distinct confirm, cancel, rollback preserving newer version");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (!Host.ValidPath() || Host.Claimed || args.Length!=1 || args[0] is not
            ("--first" or "--second" or "--reload-first" or "--reload-second" or "--rollback" or
             "--reload-rollback" or "--faults" or "--final")) return 64;
        try
        {
            RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            string name=args[0][2..];
            drawings=File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"drawings.bin"));
            Require(drawings.Length==24*144*8192,"Generated only");
            switch (name)
            {
                case "first": Train(false); break;
                case "second": Train(true); break;
                case "rollback": Rollback(); break;
                case "faults": Faults(); break;
                default: Reload(name=="reload-second",name=="reload-first"); break;
            }
            Array.Clear(drawings);
            app.Shutdown();
            Console.WriteLine("PASS isolated "+name);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
