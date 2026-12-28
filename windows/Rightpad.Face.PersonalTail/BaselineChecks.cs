extern alias capture;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Rightpad.Face.Imaging.ImagingRun;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalTail;

internal sealed partial class Baseline
{
    private static void Need(bool valid,string label)
    {
        if(!valid) throw new InvalidDataException(label);
    }
    private void Click(Button target)
    {
        Need(fixture && target.IsEnabled && target.Visibility==Visibility.Visible,"fixture click");
        target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,target));
    }
    internal static int NativePattern(string runtime,string work)
    {
        var w=new Baseline((src,ct)=>Task.Run(()=>N.Session.TestPersonalPipeline(runtime,work,src,ct)),true);
        try
        {
            w.Click(w.go);
            var timer=Stopwatch.StartNew();
            while(w.page!=Page.Result && timer.ElapsedMilliseconds<55000)
            {
                Thread.Sleep(28);
                w.Tick();
                if(w.page==Page.Preview && w.go.IsEnabled) w.Click(w.go);
            }
            Need(w.released && w.complete && w.insufficient && timer.ElapsedMilliseconds>=16000 &&
                w.photo.Source==null && w.eyeAt==0 && w.preview.All(v=>v==0),"pattern release");
        }
        finally { w.Join();w.Close(); }
        Console.WriteLine("PASS P3v native pattern no face, no measurement, released");
        Console.WriteLine("PASS P3v pattern only");
        return 0;
    }
    internal static int Checks(string folder)
    {
        if(!Regex.IsMatch(folder,@"\AC:\\rightpad-artifacts\\test-results\\20261226-face-personal-p3v(?:-recheck)?-r[1-9][0-9]*\\evidence\\imaging\z") ||
            !Directory.Exists(folder) || Directory.EnumerateFileSystemEntries(folder).Any()) return 64;
        N.TailEyeFeed.Check();
        var image=new byte[1920*1080*4];
        var ticket=new byte[32];
        var optics=new N.Optics(true,true);
        for(int side=0;side<2;side++)
        {
            int cx=side==0?1140:780;
            BitConverter.TryWriteBytes(ticket.AsSpan(16+side*8),cx);
            BitConverter.TryWriteBytes(ticket.AsSpan(20+side*8),540);
            int k=7+7*side;
            void Set(int field,double v)=>BitConverter.TryWriteBytes(optics.Buffer.AsSpan(field*8),v);
            Set(k,120);Set(k+3,135-75*side);Set(k+4,44-20*side);Set(k+6,62-27*side);Set(21+side,1.2+side);
            for(int j=-66;j<66;j++)
            for(int i=-120;i<120;i++)
            {
                int pos=4*((540+j)*1920+cx+i);
                int val=i*i+j*j<270?32:Math.Abs(j)<16*(1-i*i/3600d)?210:135;
                for(int c=0;c<3;c++) image[pos+c]=(byte)(side==0?val:val/2);
                image[pos+3]=255;
            }
        }
        foreach(var test in new[]{"complete","missing","focus","stop","stalled","fault","close","preview","result-focus",
            "repeat","no-receipt","release-focus","deadline","worker","heartbeat","preview-limit"})
        {
            long now=Stopwatch.GetTimestamp();
            var done=new TaskCompletionSource();
            bool cancelled=false;
            var w=new Baseline((_,ct)=>{ct.Register(()=>cancelled=true);return done.Task;},true,()=>now);
            void Render(string name)
            {
                Need(w.fixture,"generated only");
                w.surface.Measure(new Size(1120,690));w.surface.Arrange(new Rect(0,0,1120,690));w.surface.UpdateLayout();
                var target=new RenderTargetBitmap(1120,690,96,96,PixelFormats.Pbgra32);
                target.Render(w.surface);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(target));
                using var f=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew);
                png.Save(f);
            }
            bool main=test=="complete";
            if(main) Render("home");
            Need(w.work==null && w.page==Page.Home,"idle");
            // DisplaySlot checks wall-clock age. Timestamp the synthetic frame after cold WPF rendering.
            now=Stopwatch.GetTimestamp();
            w.Click(w.go);
            Need(!w.go.IsEnabled,"no stale confirmation");
            w.source.Preview.Measuring(now,-22,image,new byte[640*360*4]);
            w.Tick();
            Need(w.go.IsEnabled && w.photo.Source!=null,"preview");
            if(main) Render("preview");
            if(test=="preview") w.Lost();
            else if(test=="preview-limit")
            {
                w.entered=now-T(60000);
                w.Tick();
            }
            else
            {
                now+=T(10); w.Click(w.go);
                Need(w.page==Page.Running && w.photo.Source==null,"preview cleared");
                if(test=="repeat")
                {
                    Need(!w.go.IsEnabled && w.go.Visibility==Visibility.Collapsed,"no stop under confirm");
                    w.Proceed();
                    Need(w.page==Page.Running && !cancelled,"repeat confirmation");
                }
                for(int i=1;i<=320;i++)
                {
                    now+=T(50);
                    if(test=="deadline" && i==320) now+=T(500);
                    if(test=="missing") Interlocked.Exchange(ref w.lastReceipt,now);
                    else if(test!="no-receipt" || i<300)
                    {
                        BitConverter.TryWriteBytes(ticket.AsSpan(),(long)i);
                        BitConverter.TryWriteBytes(ticket.AsSpan(8),now);
                        w.Receive(i,new(now,true,[10,15,0,0,0]),optics,image,ticket);
                    }
                    w.Tick();
                    if(i==40 && main) Render("live");
                    if(i==5)
                    {
                        if(test=="focus") w.Lost();
                        if(test=="stop") w.Click(w.cancel);
                        if(test=="worker") { done.SetResult(); w.Tick(); }
                        if(test=="heartbeat") { w.stop.Cancel();w.Tick(); }
                        if(test=="stalled") { now+=T(800);w.Tick(); }
                        if(test=="close") w.Close();
                    }
                    if(w.page==Page.Releasing) break;
                }
            }
            Need(cancelled && w.page==Page.Releasing && !w.complete && w.photo.Source==null &&
                w.eyeAt==0 && w.content.Children.Count==0,"withhold until release");
            if(test=="release-focus") w.Lost();
            if(test=="fault") done.SetException(new IOException()); else done.TrySetResult();
            w.Tick();
            Need(w.page==Page.Result && w.complete==(test is "complete" or "missing" or "result-focus" or "repeat") &&
                w.released==(test!="fault") && w.insufficient==(test=="missing"),"release "+test);
            Need(w.reason==(test switch
            {
                "preview" or "focus" or "release-focus"=>End.Focus,
                "stop" or "close"=>End.Closed,
                "stalled"=>End.Stalled,
                "no-receipt"=>End.NoFreshFrame,
                "deadline"=>End.Deadline,
                "worker"=>End.Worker,
                "heartbeat"=>End.Heartbeat,
                "preview-limit"=>End.PreviewTimeout,
                "fault"=>End.Failure,
                _=>End.Complete
            }),"diagnostic "+test);
            if(test=="no-receipt") Render("stopped");
            if(main) Render("result");
            if(test=="missing") Render("missing");
            if(test=="result-focus") { w.Lost();Need(w.content.Children.Count==0 && w.note.Text=="","erase result"); }
            if(test!="close") w.Close();
            try { w.Join(); } catch(IOException) when(test=="fault") {}
            Console.WriteLine("PASS baseline "+test);
        }
        Console.WriteLine("PASS P3v imaging fixtures");
        return 0;
    }
}
