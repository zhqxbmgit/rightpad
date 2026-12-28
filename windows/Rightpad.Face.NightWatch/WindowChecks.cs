using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.NightStudy;

namespace Rightpad.Face.NightWatch;

internal static class WindowChecks
{
    internal static void Run(string folder,Results data)=>NightWindow.CheckWindows(folder,data);
}

internal sealed partial class NightWindow
{
    // This fake is the only source used by the snapshot writer. No worker,
    // device, user image or external session can be supplied to it.
    private sealed class Simulated(Results generated,string test) : INightSession
    {
        internal readonly TaskCompletionSource Done=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal long Now=T(10000),Frame,Origin;
        internal int Started,Confirmed,Cancelled,Finished,Disposed;
        internal bool Reject;
        public Progress Status { get; set; }=new(NightPhase.Preview,60,0);
        public Task Start()
        {
            Started++;
            if(test=="start-fault") throw new IOException();
            return Done.Task;
        }
        public bool Preview(byte[] bgra,out long at)
        {
            at=Frame;Frame=0;
            if(at==0) return false;
            for(int y=0;y<360;y++)
            for(int x=0;x<640;x++)
            {
                int i=(y*640+x)*4;
                bool bar=Math.Abs(x-320)<2 || Math.Abs(y-180)<2;
                bgra[i]=bar?(byte)250:(byte)(70+y/3);
                bgra[i+1]=bar?(byte)250:(byte)(90+30*(x/160));
                bgra[i+2]=bar?(byte)250:(byte)(42+x/4);
                bgra[i+3]=255;
            }
            if(test=="preview-fault") throw new IOException();
            return true;
        }
        public bool Confirm(out long origin)
        {
            Confirmed++;
            if(test=="confirm-fault") throw new IOException();
            Now+=T(3);
            origin=Origin=Now;
            if(!Reject) Status=new(NightPhase.Warmup,60,origin);
            return !Reject;
        }
        public void Cancel()
        {
            Cancelled++;
            if(test=="cancel-fault") throw new IOException();
        }
        public Results Finish()
        {
            Finished++;
            if(test=="finish-fault") throw new IOException();
            if(Cancelled!=0 || Status.Phase!=NightPhase.Complete ||
                !Done.Task.IsCompletedSuccessfully || Disposed!=0 || Finished!=1)
                throw new InvalidOperationException("premature report");
            return generated;
        }
        public void Dispose() { Disposed++; }
    }

    internal static void CheckWindows(string folder,Results generated)
    {
        string[] cases=["complete","idle","preview-focus","preview-limit","confirm-limit","stale","stop",
            "focus","close","stalled","heartbeat","late","switch-focus","switch-stop","release-close",
            "release-focus","result-focus","result-timeout","start-fault","preview-fault","confirm-fault",
            "worker-fault","cancel-fault","finish-fault","worker-cancelled","early","premature","bad-clock",
            "share","share-expired","share-after-focus","share-missing"];
        foreach(string test in cases)
        {
            bool share=test is "share" or "share-missing";
            var sample=test=="share-missing"?generated with {Middle=generated.Middle with
            {
                Eyes=default,Methods=default,Exposure=default,Limit=new(0,0,0,0,"未知","未提供")
            }}:generated;
            var fake=new Simulated(sample,test);
            var w=new NightWindow(fake,()=>fake.Now);
            bool main=test=="complete";
            void Need(bool pass,string name)
            {
                if(!pass) throw new InvalidDataException("night fixture "+test+" "+name);
            }
            void Click(Button b)
            {
                Need(b.IsEnabled && b.Visibility==Visibility.Visible,"disabled");
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
            }
            void Advance(int ms)
            {
                fake.Now+=T(ms);
                w.Tick();
            }
            void Clear()
            {
                Need(w.photo.Source==null && w.previewAt==0 && !w.go.IsEnabled &&
                    w.preview.All(x=>x==0),"preview retained");
                var pixels=new byte[640*360*4];
                w.raster.CopyPixels(pixels,640*4,0);
                Need(pixels.All(x=>x==0),"raster retained");
            }
            void Draw(string name)
            {
                var view=(Viewbox)w.Content!;
                view.Measure(new Size(1160,780));
                view.Arrange(new Rect(0,0,1160,780));
                view.UpdateLayout();
                var image=new RenderTargetBitmap(1160,780,96,96,PixelFormats.Pbgra32);
                image.Render(view);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using var file=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew);
                png.Save(file);
            }
            try
            {
                Need(w.phase==Phase.Home && fake.Started==0 && w.worker==null && w.photo.Source==null,"idle");
                if(main) Draw("home");
                if(test=="idle")
                {
                    Advance(299999);
                    Need(!w.closing && fake.Started==0,"early close");
                    fake.Now=w.entered+T(300000);
                    w.Tick();
                    Need(w.closing && fake.Started==0 && fake.Cancelled==0,"idle timeout");
                    continue;
                }
                Click(w.go);
                if(w.phase==Phase.Preview)
                {
                    Need(!w.go.IsEnabled && fake.Started==1 && fake.Confirmed==0,"start once");
                    fake.Frame=fake.Now;
                    w.Tick();
                }
                if(w.phase==Phase.Preview)
                {
                    Need(w.go.IsEnabled && w.photo.Source==w.raster && w.preview.All(x=>x==0),"preview");
                    if(main) Draw("preview");
                    if(test=="preview-focus") w.Lost();
                    else if(test is "preview-limit" or "confirm-limit")
                    {
                        for(int i=0;i<119;i++) Advance(500);
                        fake.Frame=fake.Now+T(480);
                        Advance(480);
                        if(test=="preview-limit") Advance(20);
                        else { fake.Now+=T(20);Click(w.go); }
                        Need(fake.Confirmed==0,"late confirm");
                    }
                    else if(test=="stale")
                    {
                        Advance(250);Clear();
                        fake.Frame=fake.Now-T(250);w.Tick();Clear();
                        fake.Frame=fake.Now+1;w.Tick();Clear();
                        fake.Frame=fake.Now;w.Tick();
                        fake.Now+=T(250);Click(w.go);Clear();
                        Need(fake.Confirmed==0,"stale click");
                        fake.Frame=fake.Now;w.Tick();fake.Reject=true;Click(w.go);Clear();
                        Need(w.phase==Phase.Preview,"rejected confirm");
                        Click(w.stop);
                    }
                    else Click(w.go);
                }
                if(w.phase==Phase.Running)
                {
                    Clear();
                    Need(w.entered==fake.Origin && w.go.Visibility==Visibility.Collapsed &&
                        w.stop.IsEnabled && fake.Confirmed==1,"confirmation");
                    w.Proceed();
                    Need(fake.Cancelled==0 && fake.Confirmed==1,"second click");
                    if(test=="focus") w.Lost();
                    else if(test=="close") w.Close();
                    else if(test is "stop" or "cancel-fault") Click(w.stop);
                    else if(test=="stalled") Advance(751);
                    else if(test=="heartbeat") { w.alarm.Cancel();w.Tick(); }
                    else if(test=="late")
                    {
                        fake.Status=new(NightPhase.Switching,50,0);
                        for(int i=0;i<180;i++) Advance(500);
                        Need(w.reason==End.Timeout,"global deadline");
                    }
                    else if(test=="bad-clock")
                    {
                        fake.Status=new(NightPhase.Timing,60,fake.Origin+1);
                        w.Tick();
                    }
                    else
                    {
                        foreach(int fps in new[]{60,50,30})
                        {
                            if(fps!=60)
                            {
                                fake.Status=new(NightPhase.Switching,fps,0);
                                Advance(400);
                                Need(w.headline.Text.Contains("切换") && w.countdown.Visibility==Visibility.Collapsed,"switch");
                                if(main && fps==50) Draw("switching");
                                if(test=="switch-focus") { w.Lost();break; }
                                if(test=="switch-stop") { Click(w.stop);break; }
                            }
                            long origin=fake.Now;
                            fake.Status=new(NightPhase.Warmup,fps,origin);
                            Advance(500);
                            Need(w.countdown.Visibility==Visibility.Collapsed,"warmup");
                            fake.Status=new(NightPhase.Timing,fps,origin);
                            for(int i=2;i<=10;i++)
                            {
                                Advance(500);
                                if(i==4)
                                {
                                    Need(w.countdown.Visibility==Visibility.Visible && w.countdown.Text=="3 秒","timing");
                                    if(main && fps==50) Draw("timing");
                                }
                            }
                            Need(w.phase==Phase.Running && fake.Confirmed==1 && fake.Finished==0,"changed without preview");
                            if(fps!=30)
                            {
                                fake.Status=new(NightPhase.Releasing,fps,0);
                                Advance(100);
                                Need(w.detail.Text.Contains("自动换档") && fake.Finished==0,"pending intermediate release");
                            }
                        }
                        if(w.phase==Phase.Running)
                        {
                            fake.Status=new(NightPhase.Releasing,30,0);
                            Advance(250);
                            Need(w.report==null && fake.Finished==0 && fake.Cancelled==0,"pending release");
                            if(test=="release-close") w.Close();
                            if(test=="release-focus") w.Lost();
                        }
                    }
                }
                Clear();
                bool cancelled=w.phase==Phase.Draining;
                if(test=="worker-fault") fake.Done.SetException(new IOException());
                else if(test=="worker-cancelled") fake.Done.SetCanceled();
                else
                {
                    if(test!="premature") fake.Status=new(test=="early"?NightPhase.Cancelled:NightPhase.Complete,30,0);
                    fake.Done.SetResult();
                }
                w.Tick();
                bool ok=main || test is "result-focus" or "result-timeout" || test.StartsWith("share",StringComparison.Ordinal);
                bool fault=test.EndsWith("-fault",StringComparison.Ordinal) || test is "worker-cancelled" or "premature" or "bad-clock";
                Need(w.complete==ok && w.failed==fault && fake.Disposed==1 &&
                    fake.Finished==(ok || test=="finish-fault"?1:0) && fake.Cancelled==(cancelled?1:0),"outcome");
                if(!ok)
                {
                    Need(w.phase==Phase.Stopped && w.report==null,"partial result");
                    if(test=="switch-focus") Draw("stopped");
                    continue;
                }
                Need(w.phase==Phase.Result,"complete");
                var result=w.report!.Surface;
                var buttons=((Canvas)result.Child!).Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<Button>()).ToArray();
                Need(buttons.Length==6 && w.approved==null,"four tabs, explicit submit and close");
                var send=buttons.Single(b=>Equals(b.Content,ReportView.ShareLabel));
                var leave=buttons.Single(b=>Equals(b.Content,ReportView.CloseLabel));
                if(main)
                {
                    Draw("result");
                    foreach(var b in buttons.Where(b=>b!=send && b!=leave)) Click(b);
                    Click(leave);
                }
                else if(share)
                {
                    Click(send);
                    string? line=w.approved;
                    Need(line==AssistantSummary.Encode(sample) && w.closing && !send.IsEnabled,"explicit submission");
                    send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,send));
                    Need(w.approved==line,"duplicate submission");
                    if(test=="share-missing")
                    {
                        string middle=line!.Split(" | ")[1];
                        Need(middle.EndsWith("eyes=insufficient",StringComparison.Ordinal) &&
                            middle.Contains("ms=na ISO=na") && !middle.Contains("lightLR"),"withheld group");
                    }
                    // Only the artificial example reaches the isolated parser check.
                    Console.WriteLine(line);
                    w.approved=null;
                }
                else if(test=="share-expired") { fake.Now=w.entered+T(300000);Click(send); }
                else if(test=="share-after-focus")
                {
                    w.Lost();
                    send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,send));
                }
                else if(test=="result-focus") w.Lost();
                else
                {
                    Advance(299999);
                    Need(!w.closing && w.report!=null,"early result close");
                    fake.Now=w.entered+T(300000);
                    w.Tick();
                    Need(w.closing,"result timeout");
                }
                Need(w.report==null && result.Child==null && w.Content!=result,"report retained");
            }
            finally
            {
                if(w.Busy) w.Stop(End.Closed);
                fake.Done.TrySetResult();
                if(w.phase==Phase.Draining) w.Tick();
                if(!w.closing) w.Close();
                w.Join();
                Need(w.approved==null,"unrequested share");
                Need(fake.Disposed==1 && fake.Cancelled<=1,"dispose and cancel only once");
            }
        }
        Console.WriteLine("PASS Night window fixtures");
    }
}
