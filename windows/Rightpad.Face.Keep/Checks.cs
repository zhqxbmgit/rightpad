using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.PersonalFit;

internal static class Checks
{
    private static readonly string root=Path.Combine(Scratch,"copies","keep");
    private static string Digest(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    private static void Wait(FitWindow page,Func<bool> ready)
    {
        var watch=Stopwatch.StartNew();
        while(!ready() && watch.Elapsed.TotalSeconds<30)
        {
            Thread.Sleep(15);page.Pump();
            Require(!page.Failed);
        }
        Require(ready());
    }
    private static void Shot(FitWindow page,string name)
    {
        var b=page.Board;
        Require(!page.IsLoaded && PresentationSource.FromVisual(b)==null);
        b.Measure(new Size(1040,700));b.Arrange(new Rect(0,0,1040,700));b.UpdateLayout();
        foreach(var button in new[]{page.ExitButton,page.MainButton})
            Require(button.ActualWidth>=190 && button.ActualHeight>=60);
        var image=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        image.Render(b);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Open(Path.Combine(EvidencePath,name+".png"),FileMode.CreateNew);
        png.Save(file);
    }
    private static void Seed(LocalStore store)
    {
        var source=File.ReadAllBytes(@"C:\rightpad-artifacts\test-results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin");
        Require(Convert.ToHexString(SHA256.HashData(source))==
            "1E6E837B673B01D6D73A284C96E0008EE454B6427776EF7352B6FA3123A6606D");
        EyeFrame Row(int g,int n)
        {
            var pair=new float[EyeCrop.Pair];
            // The r105 adversarial fixture injected a unilateral hold into
            // blink #3 at 97..100. Use quiet frames of the SAME synthetic
            // clip for the positive save rehearsal, never the third round.
            int frame=g==3 && n is >=97 and <101?n-6:n;
            var a=MemoryMarshal.Cast<byte,short>(source.AsSpan((g*144+frame)*8192,8192));
            for(int y=0;y<64;y++)
            for(int x=0;x<64;x++)
            {
                int k=y*256+x*2;
                pair[k]=pair[k+1]=pair[k+128]=pair[k+129]=a[y*64+x]/8192f;
            }
            return EyeFrame.Normalized(12500+n*25000,pair);
        }
        IEnumerable<EyeFrame> Rows(int g)
        {
            for(int i=0;i<144;i++)
            {
                using var row=Row(g,i);
                yield return row;
            }
        }
        var clips=Enumerable.Range(0,24).Select(g=>new ClipInput(g,Omission.None,Rows(g)));
        store.PreviewSamples(Guid.NewGuid()).Confirm(DateTime.UtcNow,"Generated only",Partition.Train,clips);
    }
    private static void Reject(Action doIt)
    {
        try {doIt();}
        catch(Exception e)when(e is InvalidDataException or InvalidOperationException or OperationCanceledException){return;}
        throw new Exception("Unexpected approval");
    }
    internal static void Run(bool cold)
    {
        string currentRoot=cold?Path.Combine(Scratch,"copies","cold"):root;
        var store=LocalStore.Generated(currentRoot);
        string file=Path.Combine(Scratch,"fixture-proof");
        using var initial=store.OpenCurrent(Family.Tcn);
        using var oldB=store.OpenCurrent(Family.LegacyB);
        string old=Path.Combine(currentRoot,"models","legacy-b");
        var baseline=Directory.GetFiles(old,"*",SearchOption.AllDirectories).ToDictionary(x=>x,Digest);
        if(cold)
        {
            Require(store.Sessions().Length==0);
            Candidate.Reload(store,File.ReadAllText(file));
            Reject(()=>Candidate.Reload(store,new string('0',64)));
            var prior=initial.Info.Parent??throw new Exception("No previous");
            var abandoned=store.PreviewChange(Family.Tcn,initial.Info.Id);
            var back=store.PreviewChange(Family.Tcn,prior);
            back.Confirm();
            Reject(()=>back.Confirm());
            Reject(()=>abandoned.Confirm());
            using var restored=store.OpenCurrent(Family.Tcn);
            Require(restored.Info.Id==prior);
            store.PreviewChange(Family.Tcn,initial.Info.Id).Confirm();
            Candidate.Reload(store,File.ReadAllText(file));
            Require(baseline.All(p=>Digest(p.Key)==p.Value));
            Console.WriteLine("PASS cold reload without samples, mismatched proof, stale and repeat rejected, rollback and return, old B unchanged");
            return;
        }
        Require(store.List(Family.Tcn).Length==1 && store.Sessions().Length==0);
        Seed(store);
        using var item=Candidate.Prepare(store);
        var cancel=new FitWindow(item);
        cancel.TestClick(false);
        cancel.CancelPage();
        Require(cancel.Ended && !item.Saved.HasValue && store.List(Family.Tcn).Length==1);
        Reject(()=>item.Enable(CancellationToken.None));
        var card=new FitWindow(item);
        Wait(card,()=>card.MainButton.IsEnabled);
        Shot(card,"01-save");
        card.TestClick(false);
        Require(card.Page==0 && !item.Saved.HasValue);
        card.TestClick();
        Wait(card,()=>card.Page==2 && card.MainButton.IsEnabled);
        Require(item.Saved.HasValue && item.Cleared && !item.Enabled && store.List(Family.Tcn).Length==2);
        using var still=store.OpenCurrent(Family.Tcn);
        Require(still.Info.Id==initial.Info.Id && still.Info.PayloadSha256==initial.Info.PayloadSha256);
        Reject(()=>item.Save(CancellationToken.None));
        card.TestClick(false);
        Require(!item.Enabled);
        Shot(card,"02-enable");
        card.TestClick();
        Wait(card,()=>card.Ended);
        Require(item.Enabled && !card.Failed);
        Reject(()=>item.Enable(CancellationToken.None));
        Candidate.Reload(store,item.Receipt!);
        Require(baseline.All(p=>Digest(p.Key)==p.Value));
        File.WriteAllText(file,item.Receipt!);
        Console.WriteLine("PASS generated onset, cancel, stale press, two separate confirmations, exact CPU replay, old B unchanged");
    }
}
