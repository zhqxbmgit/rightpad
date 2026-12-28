using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnLibrary;
using Rightpad.Face.TcnTrial;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.PersonalFit;

// The separate r6 fault suite supplies this hook. No injection in this flow.
internal sealed partial class Vault
{
    private static Action<string>? BeforePublish => null;
}

internal static class Checks
{
    private static long clock=1_000_000;
    private static byte[] drawings=[],face=[];
    private static volatile LiveSource? active;
    internal static long Clock()=>face.Length==0?Interlocked.Read(ref clock):Time.Now;
    internal static async Task Capture(LiveSource current,bool lighting,CancellationToken stop)
    {
        Require(!Host.Claimed && active==null,"No hardware");
        active=current;
        try
        {
            if(face.Length>0)
            {
                await current.Stream(async (bridge,token)=>{
                    while(!token.IsCancellationRequested)
                    {
                        long now=Stopwatch.GetTimestamp(),n=bridge.Slots.Published+1;
                        var packet=Readings.Pack(new(60,n,Time.Us(now)),new FrameInfo(new(3840,2160,60,1,"NV12"),n,default));
                        bridge.Slots.PublishFixture(face,now,slot=>bridge.Slots.Metadata(slot,n,now,n,packet,null));
                        await Task.Delay(16);
                    }
                },stop);
            }
            else
            {
                try { await Task.Delay(Timeout.Infinite,stop); } catch(OperationCanceledException)when(stop.IsCancellationRequested){}
            }
        }
        finally { active=null; }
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


    private static void Spin(Func<bool> ok,Action refresh,string what)
    {
        var timer=Stopwatch.StartNew();
        while (!ok() && timer.ElapsedMilliseconds<140000){Thread.Sleep(10);refresh();}
        Require(ok(),what);
    }
    private static void LocatorCheck()
    {
        face=DrawnFace.Create(Host.Scratch);
        using var host=LocalSession.Training(true);
        using var w=new LessonWindow(host);
        Thread.Sleep(550);
        w.Refresh();
        w.Click();
        var watch=Stopwatch.StartNew();
        while(!w.MainButton.IsEnabled && watch.ElapsedMilliseconds<18000 && !w.Ended)
        {Thread.Sleep(20);w.Refresh();}
        Require(w.Page==Lesson.Preview && w.MainButton.IsEnabled,"Stable 4K");
        w.Abort();
        Spin(()=>w.Ended,w.Refresh,"Cancel preview");
        Require(w.Clean && active==null && !Path.Exists(Host.Store),"No model on stop");
        Array.Clear(face);
        face=[];
        Console.WriteLine("PASS UHD, CPU locator, r4 alignment, cancellation and no store");
    }
    private static int n;
    private static readonly float[] pair=new float[EyeCrop.Pair];
    private static void Send(int g,int i,long at)
    {
        clock=at;
        Draw(g,i,pair);
        var key=new Ticket(1,++n,clock,n,n%3);
        var site=new Location(key,EyeCrop.Angle,false,true,true,new(new(1050,540),new(1120,540)),
            new(new(880,540),new(950,540)));
        active!.Receive(key,site,pair);
        Array.Clear(pair);
    }
    private static void LessonCheck(LocalSession session)
    {
        using var w=new LessonWindow(session);
        clock+=550_000; w.Refresh();
        Shot(w.Board,"01-welcome");
        w.Click();
        Spin(()=>active!=null,w.Refresh,"Start demonstration source");
        for(int i=0;i<25;i++){Send(0,i,clock+25000);w.Refresh();}
        Require(w.MainButton.IsEnabled,"Stable drawn preview");
        Shot(w.Board,"02-preview");
        w.Click();
        Require(w.Page==Lesson.Prepare,"Explicit guide");
        for(int i=0;i<25;i++){clock+=100_000;w.Refresh();}
        long start=clock;
        Spin(()=>active?.Attached==true,w.Refresh,"Lesson ready");
        for(int g=0;g<24;g++)
        for(int j=0;j<144;j++)
        {
            if(g==0 && j%7==3)continue;
            Send(g,j,start+g*Recorder.Span+12500+j*25000);
            w.Refresh();
            if(j==39 && g==1)Shot(w.Board,"03-prompt");
            if(j==39 && g==21)Shot(w.Board,"04-held");
        }
        clock+=150000;
        w.Refresh();
        Spin(()=>w.Page==Lesson.Train || w.Ended,w.Refresh,"Start training");
        Shot(w.Board,"05-training");
        Spin(()=>w.Ended || w.Page is Lesson.Failed or Lesson.Insufficient,w.Refresh,"Finish training");
        Require(w.Page==Lesson.Ready && w.Clean && active==null && session.FixtureReview.CheckClips==8 &&
            session.FixtureReview.NewClean>=6 && session.Shared==null,"No premature sharing");
        Console.WriteLine("PASS 24 clips, 8 withheld, training acknowledged, source fully released");
    }
    internal static void Verify(bool cold)
    {
        drawings=File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"drawings.bin"));
        Require(drawings.Length==24*144*8192,"Generated data");
        if(!cold)LocatorCheck();
        using var scope=cold?LocalSession.Current():LocalSession.Training(true);
        if(!cold)LessonCheck(scope);
        var input=new LiveSource(true);
        var panel=(FitWindow)scope.Panel(input.Lights);
        panel.Bind(input);
        var trial=panel.Run;
        string trace=Trace(trial.FixtureModel);
        string file=Path.Combine(Host.Store,"tcn.rpt");
        if(cold)
        {
            Require(trial.Current?.Id.ToString("N")==File.ReadAllText(Proof("drawn.id")) &&
                trace==File.ReadAllText(Proof("drawn.trace")),"Exact ID and full CPU trace");
        }
        else
        {
            Require(!Path.Exists(file),"No silent save");
            File.WriteAllText(Proof("drawn.trace"),trace);
        }
        Advance(panel);
        Shot(panel.Board,cold?"12-cold":"06-ready");
        Require(active==null,"No automatic preview");
        panel.Click(panel.MainButton);
        Spin(()=>active?.Attached==true,panel.Refresh,"Light source");
        for(int i=0;i<25;i++){Send(0,i,clock+25000);panel.Refresh();}
        panel.Click(panel.MainButton);
        Require(trial.Page==Step.Lights,"Lights");
        bool left=false,right=false;
        for(int j=0;j<144;j++)
        {
            Send(21,j,clock+25000);
            panel.Refresh();
            if(!left && panel.LeftTile.Lit)Shot(panel.Board,cold?"13-cold-left":"07-left");
            if(!right && panel.RightTile.Lit)Shot(panel.Board,cold?"14-cold-right":"08-right");
            left|=panel.LeftTile.Lit;
            right|=panel.RightTile.Lit;
        }
        Require(left && right,"Both eyes");
        panel.Click(panel.MainButton);
        Advance(panel);
        Wait(panel,()=>trial.Page is Step.Offer or Step.Done or Step.Failed,"Clean release");
        Require(active==null && input.Empty && scope.Shared==null,"No premature share");
        Advance(panel);
        if(!cold)
        {
            Require(trial.Page==Step.Offer,"Choice");
            Shot(panel.Board,"09-offer");
            panel.Click(panel.MainButton);
            Advance(panel);
            Shot(panel.Board,"10-confirm");
            Require(!Path.Exists(file) && trial.Page==Step.Confirm,"Not saved yet");
            panel.Click(panel.MainButton);
            Wait(panel,()=>trial.Page==Step.Done,"Commit");
            Require(trial.Saved.HasValue,"Committed");
            File.WriteAllText(Proof("drawn.id"),trial.Saved!.Value.Id.ToString("N"));
            Advance(panel);
        }
        Require(trial.Page==Step.Done && trial.Clean && panel.Empty && scope.Shared==null,"Done");
        Shot(panel.Board,cold?"15-cold-done":"11-done");
        panel.Click(panel.MainButton);
        Require(panel.Ended && scope.Shared is {Left:1,Right:1,Frames:144},"Active share");
        Array.Clear(drawings);
        Console.WriteLine(cold?"PASS cold same ID and 40320 floats, CPU, left/right, no training":
            "PASS confirmed paired save after live adapter, no camera, no outputs");
    }
}
