using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.JointStudy;

namespace Rightpad.Face.JointWatch;

internal static class WindowChecks
{
    internal static void Run(string folder,Report generated)=>WatchWindow.CheckWindows(folder,generated);
}

internal sealed partial class WatchWindow
{
    // No real window, clock, capture stream or model. Only this fixture can
    // reach the screenshot writer, and it never accepts a session argument.
    private sealed class Simulated(Report generated,string test) : IWatchSession
    {
        internal readonly TaskCompletionSource Done=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal long Now=T(10000),Frame,Origin,FinishAt;
        internal int Started,Confirmed,Cancelled,Finished,Disposed;
        internal bool Reject;
        public ReplyTimes Replies { get; set; }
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
            return !Reject;
        }
        public void Cancel()
        {
            Cancelled++;
            if(test=="cancel-fault") throw new IOException();
        }
        public Signal Display(long now)
        {
            long tick=(now-Origin)/T(50);
            if(tick is >=90 and <110 && tick%2==0 || tick is >=120 and <140) return Signal.Missing;
            return tick<100?Signal.Right:Signal.Ready;
        }
        public void Finish(long stopped)
        {
            Finished++;FinishAt=stopped;
            if(test=="finish-fault") throw new IOException();
            if(Cancelled!=1 || !Done.Task.IsCompletedSuccessfully || Disposed!=0 || Finished!=1)
                throw new InvalidOperationException("finish before release or repeated");
            _=generated;
        }
        public void Dispose() { Disposed++; }
    }

    internal static void CheckWindows(string folder,Report generated)
    {
        foreach(string test in new[]{"complete","idle","preview-focus","preview-limit","confirm-limit","stale",
            "focus","close","stop","stalled","worker","heartbeat","silent","late","release-focus","release-close",
            "result-focus","result-timeout","start-fault","preview-fault","confirm-fault","worker-fault","cancel-fault",
            "finish-fault","worker-cancelled","source-time","expired"})
        {
            var fake=new Simulated(generated,test);
            var w=new WatchWindow(fake,()=>fake.Now);
            bool main=test=="complete";
            void Need(bool value,string label)
            {
                if(!value) throw new InvalidDataException("joint window "+test+" "+label);
            }
            void Click(Button b)
            {
                Need(b.IsEnabled && b.Visibility==Visibility.Visible,"button disabled");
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
                using var file=File.Open(Path.Combine(folder,"watch-"+name+".png"),FileMode.CreateNew);
                png.Save(file);
            }
            try
            {
                Need(w.phase==Phase.Home && fake.Started==0 && w.worker==null && w.photo.Source==null,"idle");
                if(main) Draw("home");
                if(test=="idle")
                {
                    Advance(299999);
                    Need(!w.closing && fake.Started==0,"premature close");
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
                if(w.phase==Phase.Timing)
                {
                    Clear();
                    Need(w.entered==fake.Origin && w.go.Visibility==Visibility.Collapsed &&
                        w.stop.IsEnabled && fake.Confirmed==1,"confirmed origin and stop");
                    w.Proceed();
                    Need(fake.Cancelled==0 && fake.Confirmed==1,"second click");
                    const int lastTick=WatchFeed.TotalMs/50;
                    for(int i=1;i<=lastTick && w.phase==Phase.Timing;i++)
                    {
                        fake.Now=fake.Origin+T(50*i);
                        if(test=="late" && i==lastTick) fake.Now+=T(500);
                        long now=fake.Now;
                        fake.Replies=i<=lastTick-20?new(now,now,now):test switch
                        {
                            "silent"=>fake.Replies,
                            "source-time"=>fake.Replies with { Received=now },
                            "expired"=>fake.Replies with { Received=now,WithSource=now },
                            _=>new(now,now,now)
                        };
                        w.Tick();
                        if(i==19) Need(w.lights.Visibility==Visibility.Collapsed,"warmup");
                        if(i==20) Need(w.countdown.Text=="3 秒","first second");
                        if(i==82 && main)
                        {
                            Need(w.shown==Signal.Right && w.lights.Visibility==Visibility.Visible &&
                                w.right.Text=="右眼  亮" && w.left.Text=="左眼","right lamp");
                            Need(w.badge.Text.Contains("60 秒"),"full practice time");
                            Draw("timing");
                        }
                        if(main && i is >=90 and <140)
                        {
                            Need(w.lights.Visibility==Visibility.Visible && w.message.Visibility==Visibility.Collapsed,
                                "tracking loss replaced the lights");
                            if(w.shown==Signal.Missing) Need(w.right.Text=="右眼" && w.left.Text=="左眼","lit in gap");
                            Need(w.missingNotice==(i>=130) && (w.hint.Text==PracticeHint)==(i<130),"unstable warning");
                        }
                        if(i==145 && main) Need(!w.missingNotice && w.hint.Text==PracticeHint,"notice did not clear");
                        if(i==101 && main) Need(w.shown==Signal.Ready && w.right.Text=="右眼","release");
                        if(i==lastTick-1 && main) Need(w.phase==Phase.Timing &&
                            w.lights.Visibility==Visibility.Visible && w.badge.Text.Contains("1 秒"),"last second");
                        if(i!=84) continue;
                        Need(w.shown==Signal.Right,"stop with right lamp lit");
                        switch(test)
                        {
                            case "focus": w.Lost();break;
                            case "close": w.Close();break;
                            case "stop": Click(w.stop);break;
                            case "stalled": Advance(751);break;
                            case "worker": fake.Done.SetResult();w.Tick();break;
                            case "heartbeat":
                                w.alarm.Cancel();
                                Need(fake.Cancelled==1,"watchdog requires dispatcher");
                                w.Tick();break;
                        }
                    }
                }
                Need(w.phase==Phase.Releasing && fake.Cancelled==1 && fake.Finished==0 && w.lights.Visibility==Visibility.Collapsed &&
                    !w.complete && !w.stop.IsEnabled,"wait for worker");
                Clear();
                if(main) Draw("releasing");
                if(test=="release-focus") w.Lost();
                if(test=="release-close") w.Close();
                if(!w.worker!.IsCompleted)
                {
                    Advance(800);
                    Need(w.phase==Phase.Releasing && fake.Disposed==0 && fake.Finished==0,"release pending");
                }
                if(test=="worker-fault") fake.Done.SetException(new IOException());
                else if(test=="worker-cancelled") fake.Done.SetCanceled();
                else fake.Done.TrySetResult();
                w.Tick();
                var expected=test switch
                {
                    "complete" or "result-focus" or "result-timeout"=>End.Complete,
                    "focus" or "preview-focus" or "release-focus"=>End.Focus,
                    "close" or "stop" or "release-close" or "stale"=>End.Closed,
                    "preview-limit" or "confirm-limit"=>End.PreviewTimeout,
                    "late"=>End.Deadline,"silent"=>End.Silent,"worker"=>End.Worker,
                    "source-time"=>End.SourceTime,"expired"=>End.Expired,
                    "heartbeat"=>End.Heartbeat,"stalled"=>End.Stalled,
                    _=>End.Failure
                };
                bool ok=expected==End.Complete;
                Need(w.reason==expected && w.failed==(expected==End.Failure) && w.complete==ok &&
                    fake.Disposed==1 && fake.Cancelled==1 && fake.Finished==(ok || test=="finish-fault"?1:0),
                    "end or release order");
                if(!ok)
                {
                    Need(w.phase==Phase.Stopped && w.lights.Visibility==Visibility.Collapsed,"partial report");
                    if(test=="silent") Draw("stopped");
                    continue;
                }
                Need(w.phase==Phase.Result && fake.FinishAt==fake.Origin+T(WatchFeed.TotalMs),"release changed stop time");
                Need(w.headline.Text=="体验结束" && w.stop.IsEnabled,"closed devices");
                if(main)
                {
                    Draw("result");
                    Click(w.stop);
                }
                else if(test=="result-focus") w.Lost();
                else
                {
                    Advance(299999);
                    Need(!w.closing && w.phase==Phase.Result,"result time");
                    fake.Now=w.entered+T(300000);
                    w.Tick();
                    Need(w.closing,"result timeout");
                }
                Need(w.lights.Visibility==Visibility.Collapsed && w.shown==Signal.Preparing,"lamp retained");
            }
            finally
            {
                if(w.Busy) w.Request(End.Closed);
                fake.Done.TrySetResult();
                if(w.phase==Phase.Releasing) w.Tick();
                if(!w.closing) w.Close();
                w.Join();
                Need(fake.Disposed==1 && fake.Started==fake.Cancelled,"dispose and cancel once");
            }
        }
        Console.WriteLine("PASS Joint window fixtures");
    }
}
