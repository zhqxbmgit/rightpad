using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Natural;
using static Rightpad.Face.Imaging.ImagingRun;

namespace Rightpad.Face.Imaging;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if(args is ["--demo"])
        {
            new ImagingWindow().ShowDialog();
            return 0;
        }
        if(args is not ["--fixture",var folder] ||
            !Regex.IsMatch(folder,@"\AC:\\rightpad-artifacts\\test-results\\20261226-face-imaging-p3u-r[1-9][0-9]*\\evidence\\patterns\z") ||
            !Directory.Exists(folder) || Directory.EnumerateFileSystemEntries(folder).Any()) return 64;
        for(DirectoryInfo? d=new(folder);d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0) return 64;

        TailEyeFeed.Check();
        Pixels();
        Boundaries();
        TimeSeries();
        Windows(folder);
        Console.WriteLine("PASS P3u generated eyes only, no camera, model, personal storage or input");
        return 0;
    }

    private static void Need(bool value,string test)
    {
        if(!value) throw new InvalidDataException(test);
    }
    private static void Reject<T>(Action action) where T:Exception
    {
        try { action(); }
        catch(T) { return; }
        throw new InvalidDataException("unexpected acceptance");
    }
    private const Exposure Face=Exposure.PatternDark, Other=Exposure.PatternShade;

    private static void Pixels()
    {
        long t=Stopwatch.GetTimestamp();
        using var r=new ImagingRun();
        using var s=new PatternSource();
        r.Begin(Face,t);
        var a=new byte[TailEyeFeed.Length];
        var b=new byte[TailEyeFeed.Length];
        Pair Solid(byte l,byte h)
        {
            var row=s.Make(Face,0,t);
            for(int side=0;side<2;side++)
            {
                int x=side==0 ? 1120 : 800;
                for(int j=-66;j<66;j++)
                    Array.Fill(s.Pixels,side==0?l:h,((540+j)*1920+x-120)*4,240*4);
                s.Measure(side,x,540,120);
            }
            Need(r.Submit(Face,s.Number,row,s.Optics,s.Pixels,s.Ticket,t),"solid");
            var pair=r.Take(t,a,b);
            t+=T(40);
            return pair;
        }
        var p=Solid(5,250);
        Need(a.All(v=>v==5) && b.All(v=>v==250) && p.Left is { Light:5, Contrast:0, Black:100, White:0 }
            && p.Right is { Light:250, Black:0, White:100 } && p.Left.Value.Edge<1e-8,"clipping or sides");
        p=Solid(249,6);
        Need(p.Left is { White:0, Residual:0 } && p.Right is { Black:0, Residual:0 },"clip outside");
        p=Solid(0,0);
        Need(p.Left is { Light:0, Black:100 } && p.Right.HasValue,"black is not missing");
        s.Send(r,Face,110,t); var dark=r.Take(t,a,b);
        t+=T(40);
        var row=s.Make(Exposure.PatternEven,110,t);
        r.Submit(Face,s.Number,row,s.Optics,s.Pixels,s.Ticket,t);
        var clean=r.Take(t,a,b);
        t+=T(40);
        row=s.Make(Exposure.PatternBright,110,t);
        r.Submit(Face,s.Number,row,s.Optics,s.Pixels,s.Ticket,t);
        var bright=r.Take(t,a,b);
        Need(dark.Left?.Residual>clean.Left?.Residual && bright.Left?.White>clean.Left?.White &&
            bright.Left?.Light>clean.Left?.Light && clean.Left?.Edge>bright.Left?.Edge,"bright need not be sharp");
        t+=T(40);
        s.Send(r,Face,200,t,1);
        var one=r.Take(t,a,b);
        Need(one.Left==null && one.Right!=null && a.All(x=>x==0) && b.Any(x=>x!=0),"left absent");
        t+=T(40);
        s.Send(r,Face,240,t,3);
        Need(r.Take(t,a,b)==new Pair(t,null,null) && b.All(x=>x==0),"both absent");
        s.Dispose();
        Need(s.Pixels.All(x=>x==0) && s.Optics.Buffer.All(x=>x==0) && s.Ticket.All(x=>x==0),"source cleanup");
        Console.WriteLine("PASS pixels, sides, clipping boundaries, residual, texture, lost eye and zeroization");
    }

    private static void Boundaries()
    {
        long t=Stopwatch.GetTimestamp();
        using var s=new PatternSource();
        var a=new byte[TailEyeFeed.Length]; var b=new byte[TailEyeFeed.Length];
        foreach(string failure in new[]{"sequence","time","nan","negative","future","truncated","image","side"})
        {
            using var r=new ImagingRun();
            r.Begin(Face,t);
            s.Send(r,Face,1,t);
            var row=s.Make(Face,50,t+T(50));
            var image=s.Pixels;
            var opt=s.Optics;
            if(failure=="sequence") s.Ticket[0]^=1;
            if(failure=="time") s.Ticket[8]^=1;
            if(failure=="nan") BitConverter.TryWriteBytes(opt.Buffer.AsSpan(10*8),double.NaN);
            if(failure=="negative") BitConverter.TryWriteBytes(opt.Buffer.AsSpan(21*8),-2d);
            if(failure=="image") image=[];
            if(failure=="truncated") opt=new Optics();
            if(failure=="side") BitConverter.TryWriteBytes(s.Ticket.AsSpan(24),1920);
            Reject<InvalidDataException>(()=>r.Submit(Face,s.Number,row,opt,image,s.Ticket,
                failure=="future"?t:row.At));
            Need(r.Take(row.At,a,b)==default && r.Release(true).Length==0,"invalid frame blocked");
        }
        using var gate=new ImagingRun();
        gate.Begin(Face,t);
        Reject<InvalidOperationException>(()=>gate.Begin(Other,t));
        Reject<InvalidOperationException>(()=>gate.FinishGroup(t+T(4999)));
        Need(!s.Send(gate,Other,0,t) && !s.Send(gate,Face,0,t-1),"wrong group or old capture");
        s.Send(gate,Face,0,t);
        Need(!s.Send(gate,Face,0,t),"duplicate time");
        s.Send(gate,Face,20,t+T(20),2);
        Need(gate.Take(t+T(169),a,b).Right==null && a.Any(v=>v>0) && b.All(v=>v==0),"latest only");
        Need(gate.Take(t+T(169),a,b)==default && a.All(v=>v==0),"consume once");
        s.Send(gate,Face,200,t+T(200));
        Need(gate.Take(t+T(350),a,b)==default && a.All(v=>v==0),"preview expiry");
        var old=s.Make(Face,2000,t+T(2000));
        Need(!gate.Submit(Face,s.Number,old,s.Optics,s.Pixels,s.Ticket,t+T(2150)),"stale data");
        var late=s.Make(Face,4950,t+T(4950));
        Need(!gate.Submit(Face,s.Number,late,s.Optics,s.Pixels,s.Ticket,t+T(5000)),"time limit");
        var no=gate.FinishGroup(t+T(5000));
        Need(!no.Comparable && no.Count==0 && no.Coverage==0 && no.LongestMs==4000 &&
            no.Difference==null,"warmup or missing");
        Reject<InvalidOperationException>(()=>gate.Begin(Face,t+T(5000)));
        Reject<InvalidOperationException>(()=>gate.Begin(Exposure.Manual,t+T(5000)));
        gate.Begin(Other,t+T(5000));
        Need(!s.Send(gate,Face,0,t+T(5020)) && !s.Send(gate,Other,0,t+T(4990)),"crossing");
        Need(gate.Release(true).Length==0 && !s.Send(gate,Other,0,t+T(5050)),"early close");
        Console.WriteLine("PASS receipt, freshness, deadline, group boundaries, incomplete and malformed frames");
    }

    private static void TimeSeries()
    {
        using var s=new PatternSource();
        long t=Stopwatch.GetTimestamp();
        Result[] Compare(bool clean)
        {
            using var r=new ImagingRun();
            Exposure[] labels=[Exposure.Face,Exposure.Global,Exposure.GlobalPlus,Exposure.FacePlus,Exposure.Manual];
            Need(labels.Select(x=>x.Caption()).Distinct().Count()==5,"separate exposure names");
            foreach(var label in labels)
            {
                r.Begin(label,t);
                for(int i=0;i<5000;i+=50)
                {
                    if(label==Exposure.Face && i>3800 || label==Exposure.Global && i>3750) break;
                    if(label==Exposure.Manual && i%100==50) continue;
                    var row=s.Make(Exposure.PatternEven,0,t+T(i),label==Exposure.FacePlus && i%100==50?2:0);
                    if(label==Exposure.GlobalPlus)
                    {
                        // Alternating sides have the same marginal distributions.
                        // Every paired difference must still be 80.
                        BitConverter.TryWriteBytes(s.Optics.Buffer.AsSpan(10*8),i%100==0?30d:110d);
                        BitConverter.TryWriteBytes(s.Optics.Buffer.AsSpan(17*8),i%100==0?110d:30d);
                    }
                    if(label==Exposure.Manual && i>=1000)
                        BitConverter.TryWriteBytes(s.Optics.Buffer.AsSpan(10*8),63d);
                    Need(r.Receive(label,s.Number,row.At,row.Found,row.Values,s.Optics.Buffer,s.Pixels,s.Ticket,row.At),"ordered series");
                }
                t+=T(5000);
                r.FinishGroup(t);
            }
            return r.Release(clean);
        }
        var v=Compare(true);
        Need(v.Length==5 && v[0] is {Comparable:true,Coverage:70,LongestMs:1200}
            && !v[1].Comparable && v[1].Count==56 && v[2].Difference==80 && v[2].Left?.Swing==80 &&
            v[2].Right?.Swing==80 && v[2].Direction==0 && v[3] is {Comparable:false,Coverage:0} &&
            v[4] is {Comparable:true,Direction:-1} && v[4].Label==Exposure.Manual,
            "coverage, paired difference, swing and no bridging");
        Array.Clear(v);
        Need(Compare(false).Length==0,"failed release");
        Console.WriteLine("PASS five groups, 70 percent boundary, paired statistics, breaks and failed release");
    }

    private static void Windows(string dir)
    {
        long now=Stopwatch.GetTimestamp();
        ImagingWindow Window()=>new(()=>now);
        var w=Window();
        void Step(int n)
        {
            for(int i=0;i<n;i++) { now+=T(50); w.Tick(); }
        }
        void Draw(string? name=null,int width=1120,int height=690)
        {
            w.Surface.Measure(new Size(width,height));
            w.Surface.Arrange(new Rect(0,0,width,height));
            w.Surface.UpdateLayout();
            var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            target.Render(w.Surface);
            if(name==null) return;
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(target));
            using var f=new FileStream(Path.Combine(dir,name+".png"),FileMode.CreateNew);
            png.Save(f);
            Console.WriteLine("RENDER "+name);
        }
        void Click(Button btn)
        {
            Draw();
            Need(btn.IsEnabled && btn.Visibility==Visibility.Visible && btn.ActualHeight>=70,"large target");
            var center=btn.TransformToAncestor(w.Board).Transform(new Point(btn.ActualWidth/2,btn.ActualHeight/2));
            DependencyObject? hit=VisualTreeHelper.HitTest(w.Board,center)?.VisualHit;
            while(hit!=null && hit!=btn) hit=VisualTreeHelper.GetParent(hit);
            Need(hit==btn,"target obstructed");
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,btn));
        }
        Draw("home");
        Click(w.Go);
        Step(146);
        Need(w.Live.Visibility==Visibility.Visible && w.Difference.Text.StartsWith("右眼较暗"),"uneven preview");
        Draw("live");
        w.Refresh(now+T(150));
        Need(w.NoImages,"clear stalled photos");
        Step(295);
        Need(w.OnlyLeft && !w.Difference.Text.Contains("相差"),"missing side");
        Draw("lost",840,525);
        Step(59);
        Need(w.Rows.Count==5 && w.Rows.Take(4).All(x=>x.Comparable) && w.Rows[1].Direction==1 &&
            !w.Rows[4].Comparable && w.NoImages,"table");
        Draw("compare");
        Click(w.Go);
        Draw("texture");
        Click(w.Go);
        Need(w.Sheet.Text=="亮度与定位","pages");
        w.Lost();
        Need(w.Cleared,"late focus loss");
        Click(w.Cancel);
        foreach(string end in new[]{"stop","focus","stall","close"})
        {
            w=Window();
            Click(w.Go);
            Step(3);
            if(end=="stop") Click(w.Go);
            if(end=="focus") w.Lost();
            if(end=="stall") { now+=T(251); w.Tick(); }
            if(end=="close") Click(w.Cancel);
            Need(w.Cleared,end);
            if(end!="close") w.Close();
        }
        Console.WriteLine("PASS WPF paired view, stale clearing, missing, pages, focus, stop, stall and close");
    }
}
