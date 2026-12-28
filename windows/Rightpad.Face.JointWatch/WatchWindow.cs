extern alias capture;
using System.Diagnostics;
using JointTrace=capture::Rightpad.Face.Camera.JointTrace;
using JointStage=capture::Rightpad.Face.Camera.JointStage;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Rightpad.Face.JointWatch;

// All timestamps are Stopwatch ticks. Cancel must be safe on a timer thread.
// Start returns the whole lifetime, including release of both workers.
internal interface IWatchSession : IDisposable
{
    JointTrace? Trace=>null;
    Task Start();
    bool Preview(byte[] bgra,out long at);
    bool Confirm(out long origin);
    ReplyTimes Replies { get; }
    void Cancel();
    Signal Display(long now);
    void Finish(long stopped);
}

internal sealed partial class WatchWindow : Window
{
    private enum Phase { Home, Preview, Timing, Releasing, Result, Stopped }
    private enum End { Complete, Closed, Focus, PreviewTimeout, Stalled, Heartbeat, Worker, Deadline, Silent, SourceTime, Expired, Failure }
    private Phase phase;
    private End reason;
    private readonly IWatchSession session;
    private readonly Func<long> clock;
    private readonly bool fixture;
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(16) };
    private readonly CancellationTokenSource alarm=new();
    private CancellationTokenRegistration guard;
    private Task? worker;
    private long entered,last,previewAt,stopped;
    private int cancelled;
    private bool closing,complete,disposed;
    private volatile bool failed;
    private readonly Grid lights=new() { Visibility=Visibility.Collapsed,Margin=new Thickness(24,36,24,36) };
    private readonly TextBlock left=Label(54,Soft,true),right=Label(54,Soft,true);
    private Signal shown=Signal.Preparing;
    private long changedAt;
    private bool missingNotice;
    private bool ready;
    private bool Busy=>phase is Phase.Preview or Phase.Timing or Phase.Releasing;
    private bool ForegroundReady=>fixture || IsActive && WindowState!=WindowState.Minimized;
    private static long T(int ms)=>ms*Stopwatch.Frequency/1000;

    private static Brush ColorOf(byte r,byte g,byte b)=>new SolidColorBrush(Color.FromRgb(r,g,b));
    private static readonly Brush Ink=ColorOf(11,24,36),Card=ColorOf(19,41,58),Alt=ColorOf(24,49,69),
        Text=ColorOf(239,247,252),Soft=ColorOf(188,209,225),Mint=ColorOf(104,225,190),
        Sky=ColorOf(144,209,255),Gold=ColorOf(255,207,136);
    private static TextBlock Label(int size,Brush color,bool bold=false)=>new()
    {
        FontSize=size,Foreground=color,VerticalAlignment=VerticalAlignment.Center,
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal
    };
    private static Button Control(Brush background,Brush color)=>new()
    {
        Background=background,Foreground=color,BorderThickness=new Thickness(0),
        FontWeight=FontWeights.SemiBold,FontSize=26,Cursor=System.Windows.Input.Cursors.Hand
    };
    private readonly Viewbox surface=new() { Stretch=Stretch.Uniform };
    private readonly Button stop=Control(Alt,Text),go=Control(Mint,Ink);
    private readonly TextBlock title=Label(34,Text,true),badge=Label(20,Sky),hint=Label(23,Soft),note=Label(21,Gold);
    private readonly TextBlock headline=Label(38,Text,true),detail=Label(25,Soft),countdown=Label(104,Mint,true);
    private readonly StackPanel message=new() { VerticalAlignment=VerticalAlignment.Center };
    private readonly byte[] preview=new byte[640*360*4];
    private readonly WriteableBitmap raster=new(640,360,96,96,PixelFormats.Bgr32,null);
    private readonly Image photo=new() { Width=640,Height=360,Stretch=Stretch.Uniform };

    private WatchWindow(IWatchSession session,Func<long>? ticks=null)
    {
        this.session=session;
        clock=ticks??Stopwatch.GetTimestamp;
        fixture=ticks!=null;
        Title="rightpad · 单眼亮灯体验";
        Background=Ink;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1180,SystemParameters.WorkArea.Width);
        Height=Math.Min(832,SystemParameters.WorkArea.Height);
        var root=new Canvas { Width=1160,Height=780,Background=Ink };
        TextElement.SetFontFamily(root,new FontFamily("Microsoft YaHei UI, Segoe UI"));
        void Place(FrameworkElement element,int x,int y,int w,int h)
        {
            var host=new Grid { Width=w,Height=h };
            host.Children.Add(element);
            Canvas.SetLeft(host,x);Canvas.SetTop(host,y);
            root.Children.Add(host);
        }
        badge.TextAlignment=TextAlignment.Right;
        Place(title,32,18,704,66);
        Place(badge,748,18,380,66);
        Place(hint,32,87,1096,52);
        var area=new Grid();
        foreach(var line in new[]{headline,countdown,detail})
        {
            line.TextAlignment=TextAlignment.Center;
            message.Children.Add(line);
        }
        detail.Margin=new Thickness(0,20,0,0);
        detail.LineHeight=43;
        area.Children.Add(message);
        area.Children.Add(photo);
        area.Children.Add(lights);
        foreach(var label in new[]{left,right})
        {
            lights.ColumnDefinitions.Add(new ColumnDefinition());
            label.TextAlignment=TextAlignment.Center;
            var tile=new Border { CornerRadius=new CornerRadius(18),Margin=new Thickness(12),
                Background=Alt,Child=label };
            Grid.SetColumn(tile,label==left?0:1);
            lights.Children.Add(tile);
        }
        Place(new Border { Background=Card,CornerRadius=new CornerRadius(12),Child=area },32,160,1096,414);
        Place(note,32,584,1096,66);
        Place(stop,32,664,306,82);
        Place(go,362,664,766,82);
        surface.Child=root;
        Content=surface;
        title.Text="单眼亮灯体验";
        badge.Text=fixture?"生成示例    /    未使用摄像头":"4K 60    /    尚未开始预览";
        hint.Text="点「开始预览」才会打开 Tail 2S 和本机模型。只读取当前设置，不调整曝光或镜头。";
        Message("轻闭一只眼，看同侧灯是否亮起",$"确认画面后自然看屏幕 4 秒，再自由试 {WatchFeed.PracticeSeconds} 秒。\n先试右眼就好。另一只眼可以跟着眯，不用使劲。");
        note.Text="不保存画面或测量结果，不发送按键。切换窗口会停止并清空。";
        stop.Content="关闭";go.Content="开始预览";
        stop.Click+=(_,_)=>{ if(Busy) Request(End.Closed); else Close(); };
        go.PreviewMouseDown+=(_,e)=>{if(e.ClickCount>1) e.Handled=true;};
        go.Click+=(_,_)=>Proceed();
        Closing+=(_,e)=>
        {
            closing=true;
            if(Busy) { e.Cancel=true;Request(End.Closed); }
            else { timer.Stop();Erase(); }
        };
        Deactivated+=(_,_)=>Lost();
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized) Lost();};
        timer.Tick+=(_,_)=>Tick();
        entered=clock();
    }

    private void Message(string top,string body)
    {
        message.Visibility=Visibility.Visible;
        headline.Text=top;detail.Text=body;
        countdown.Visibility=Visibility.Collapsed;
    }

    private void Proceed()
    {
        if(!ForegroundReady) { Lost();return; }
        long now=clock();
        if(phase==Phase.Home)
        {
            if(now-entered>=T(300000)) { Close();return; }
            phase=Phase.Preview;
            entered=last=now;
            title.Text="确认画面方向和双眼位置";
            hint.Text="头顶朝上，两眼都在画面内即可。若画面不合适，请点左下角「停止并丢弃」。";
            Message("正在准备预览","等待新画面");
            note.Text="确认后画面会消失。先自然看屏幕，出现两盏灯后再试。";
            stop.Content="停止并丢弃";go.Content="方向正确，开始";go.IsEnabled=false;
            UpdatePreviewTime(now);
            guard=alarm.Token.Register(CancelOnce);
            Pulse();
            try { worker=session.Start(); }
            catch(Exception ex) { session.Trace?.Fail(JointStage.Window,ex);worker=Task.FromException(ex);Request(End.Failure); }
            return;
        }
        if(phase!=Phase.Preview || !Healthy(now)) return;
        if(!go.IsEnabled || previewAt==0 || now-previewAt>=T(250)) { ClearPreview();return; }
        try
        {
            if(!session.Confirm(out long origin)) { ClearPreview();return; }
            long after=clock();
            if(origin<now || origin>after) { Request(End.Failure);return; }
            if(!Healthy(after)) return;
            if(origin-previewAt>=T(250)) { Request(End.PreviewTimeout);return; }
            phase=Phase.Timing;
            entered=origin;
            ClearPreview();
            go.Visibility=Visibility.Collapsed;
            title.Text="单眼亮灯体验";
            hint.Text="保持平时的姿势，可以照常眨眼。";
            badge.Text=fixture?"生成示例    /    未使用摄像头":"4K 60    /    当前设置";
            Message("请自然看屏幕","两盏灯出现后再试");
            note.Text="只亮灯，不发送按键。随时可以停止，切换窗口也会停止。";
        }
        catch(Exception ex) { session.Trace?.Fail(JointStage.Window,ex);Request(End.Failure); }
    }

    // This watchdog also cancels a worker if the dispatcher stops pumping.
    private void Pulse() { if(!fixture) alarm.CancelAfter(2000); }
    private void CancelOnce()
    {
        if(Interlocked.Exchange(ref cancelled,1)!=0) return;
        try { session.Cancel(); } catch { failed=true; }
    }
    private void Revoke()
    {
        alarm.CancelAfter(Timeout.Infinite);
        guard.Dispose();
        CancelOnce();
    }
    private bool Healthy(long now)
    {
        if(!ForegroundReady) Request(End.Focus);
        else if(alarm.IsCancellationRequested) Request(End.Heartbeat);
        else if(now<last || now-last>T(750)) Request(End.Stalled);
        else if(worker!.IsCompleted) Request(End.Worker);
        else if(phase==Phase.Preview && now-entered>=T(60000)) Request(End.PreviewTimeout);
        else { last=now;Pulse();return true; }
        return false;
    }
    private void Tick()
    {
        long now=clock();
        if(!Busy) { if(now-entered>=T(300000)) Close();return; }
        if(phase==Phase.Releasing) { if(worker!.IsCompleted) Release();return; }
        if(!Healthy(now)) return;
        try
        {
            if(phase==Phase.Preview) { PreviewTick();return; }
            long elapsed=now-entered;
            if(elapsed>=T(WatchFeed.TotalMs))
            {
                var recent=session.Replies;
                now=clock();
                Request(now-entered>=T(WatchFeed.TotalMs+500)?End.Deadline:
                    ReplyTimes.Recent(recent.Timely,now)?End.Complete:
                    !ReplyTimes.Recent(recent.Received,now)?End.Silent:
                    !ReplyTimes.Recent(recent.WithSource,now)?End.SourceTime:End.Expired);
                return;
            }
            if(elapsed>=T(1000)) session.Trace?.Mark(JointStage.Timing);
            if(elapsed<T(4000))
            {
                countdown.Visibility=Visibility.Visible;
                countdown.Text=$"{Math.Ceiling((T(4000)-elapsed)/(double)Stopwatch.Frequency)} 秒";
                return;
            }
            badge.Text=$"{(fixture?"生成示例    /    ":"")}剩余  {Math.Ceiling((T(WatchFeed.TotalMs)-elapsed)/(double)Stopwatch.Frequency)} 秒";
            ShowLights(session.Display(now),now);
        }
        catch(Exception ex) { session.Trace?.Fail(JointStage.Window,ex);Request(End.Failure); }
    }
    private void ShowLights(Signal next,long now=0)
    {
        // Never delay an extinguish. Only the explanatory text waits for
        // sustained loss/recovery, so a short gap cannot flash the page.
        if((shown==Signal.Missing)!=(next==Signal.Missing)) changedAt=now;
        if(!missingNotice && next==Signal.Missing && now-changedAt>=T(500))
        {
            missingNotice=true;
            hint.Text="暂时没有稳定信号。自然看屏幕就好，不用使劲。";
        }
        if(missingNotice && (next is Signal.Left or Signal.Right ||
            next==Signal.Ready && now-changedAt>=T(250)))
        {
            missingNotice=false;
            hint.Text=PracticeHint;
        }
        if(next==shown) return;
        if(shown==Signal.Preparing) hint.Text=PracticeHint;
        shown=next;
        void Paint(TextBlock label,string name,bool lit)
        {
            ((Border)label.Parent).Background=lit?Mint:Alt;
            label.Foreground=lit?Ink:Soft;
            label.Text=lit?name+"  亮":name;
        }
        Paint(left,"左眼",next==Signal.Left);
        Paint(right,"右眼",next==Signal.Right);
        bool available=next is Signal.Left or Signal.Right or Signal.Ready;
        ready|=available;
        lights.Visibility=available || next==Signal.Missing ? Visibility.Visible : Visibility.Collapsed;
        if(next==Signal.Preparing) return;
        if(next==Signal.Insufficient)
        {
            hint.Text="暂时不亮灯，无需用力。";
            Message("开场没有看清双眼","本次无法亮灯，可以直接停止。");
            return;
        }
        message.Visibility=Visibility.Collapsed;
    }
    private const string PracticeHint="轻闭右眼，保持一下再睁开。想试另一边或连续轻闭也可以。";
    private void UpdatePreviewTime(long now)=>
        badge.Text=$"预览    /    {Math.Ceiling((T(60000)-(now-entered))/(double)Stopwatch.Frequency)} 秒后停止";
    private void PreviewTick()
    {
        bool received;
        long at;
        try
        {
            received=session.Preview(preview,out at);
            long now=clock();
            if(!Healthy(now)) return;
            UpdatePreviewTime(now);
            if(received && at>=entered && at>previewAt && at<=now && now-at<T(250))
            {
                raster.WritePixels(new Int32Rect(0,0,640,360),preview,640*4,0);
                photo.Source=raster;
                message.Visibility=Visibility.Collapsed;
                previewAt=at;go.IsEnabled=true;
                session.Trace?.Mark(JointStage.Preview);
            }
            else if(received || previewAt!=0 && now-previewAt>=T(250)) ClearPreview();
        }
        finally { Array.Clear(preview); }
    }
    private void ClearPreview()
    {
        photo.Source=null;
        Array.Clear(preview);
        raster.WritePixels(new Int32Rect(0,0,640,360),preview,640*4,0);
        previewAt=0;go.IsEnabled=false;
        if(phase==Phase.Preview) Message("等待新画面","画面更新后才可以开始");
    }
    private void Lost()
    {
        if(Busy) Request(End.Focus);
        else if(!closing && phase==Phase.Result)
        {
            Erase();
            Stopped("本次体验已结束","窗口失去焦点或已最小化。");
        }
    }
    private void Request(End cause)
    {
        if(!Busy) return;
        if(reason==End.Complete) reason=cause;
        if(phase==Phase.Releasing) return;
        if(reason==End.Complete && worker!.IsCompleted) reason=End.Worker;
        phase=Phase.Releasing;
        stopped=clock();
        Revoke();
        if(alarm.IsCancellationRequested) reason=End.Heartbeat;
        if(cause==End.Failure) failed=true;
        ClearPreview();
        go.Visibility=Visibility.Collapsed;
        stop.IsEnabled=false;
        stop.Visibility=Visibility.Collapsed;
        ShowLights(Signal.Preparing);
        title.Text="正在结束体验";
        hint.Text=note.Text=badge.Text="";
        Message("正在关闭摄像头和本机模型","请稍候");
    }
    private void DisposeSession()
    {
        if(disposed) return;
        disposed=true;
        try { session.Dispose(); } catch { failed=true; }
    }
    private void Release()
    {
        if(!worker!.IsCompletedSuccessfully) { _=worker.Exception;failed=true; }
        if(reason==End.Complete && !ForegroundReady) reason=End.Focus;
        bool finished=false;
        try
        {
            if(!failed && !closing && reason==End.Complete)
            {
                session.Finish(stopped);
                finished=true;
            }
        }
        catch(Exception ex) { session.Trace?.Fail(JointStage.Session,ex);failed=true; }
        finally { DisposeSession(); }
        entered=clock();
        if(finished && !failed && !closing && ForegroundReady && reason==End.Complete)
        {
            Stopped(ready?"体验结束":"本次未能进入亮灯状态",
                "摄像头和本机模型已关闭。没有保存画面或动作。");
            phase=Phase.Result;
            complete=true;
            return;
        }
        if(failed) reason=End.Failure;
        Stopped(failed?"未能完成体验":"本次体验已停止",reason switch
        {
            End.Closed=>"已收到停止或关闭请求。",
            End.Focus=>"窗口失去焦点或已最小化。",
            End.PreviewTimeout=>"没有在预览时限内确认新画面。",
            End.Stalled=>"窗口刷新中断。",
            End.Heartbeat=>"窗口长时间没有响应，保护已停止采集。",
            End.Worker=>"采集或模型提前结束。",
            End.Deadline=>"计时结束时窗口响应过晚。",
            End.Silent=>"最后一秒没有收到定位回包。",
            End.SourceTime=>"最后一秒收到了定位回包，但原帧时间缺失或重复。",
            End.Expired=>"最后一秒收到了定位回包，但未能及时完成处理。",
            End.Failure=>session.Trace?.First switch
            {
                JointStage.Waiting or JointStage.Acquired=>"等待相机画面时中断。",
                JointStage.Format or JointStage.Header=>"画面格式或帧头未通过检查。",
                JointStage.Metadata or JointStage.Controls=>"读取画面时间或曝光信息时中断。",
                JointStage.Pixels or JointStage.Slot or JointStage.Published=>"原始画面复制或接收失败。",
                JointStage.Request or JointStage.Sent or JointStage.Packet or JointStage.Source=>"画面传输或同帧检查失败。",
                JointStage.Model=>"本机模型工作端未能正常完成。",
                JointStage.Shutdown=>"工作端未能正常关闭。",
                _=>"未能确认采集、测量和释放流程正常完成。"
            },
            _=>"未能确认采集、测量和释放流程正常完成。"
        });
        if(closing) Close();
    }
    private void Stopped(string top,string body)
    {
        phase=Phase.Stopped;
        title.Text="单眼亮灯体验";badge.Text="";
        hint.Text="不保存画面或测量结果。无需补做。";
        note.Text="";
        Message(top,body);
        stop.Content="关闭";stop.IsEnabled=true;stop.Visibility=Visibility.Visible;
        Content=surface;
    }
    private void Erase()
    {
        ShowLights(Signal.Preparing);
        Content=null;
        ClearPreview();
    }
    private void Join()
    {
        timer.Stop();
        try
        {
            if(worker!=null && !disposed)
            {
                Revoke();
                worker.GetAwaiter().GetResult();
            }
        }
        finally { DisposeSession();alarm.Dispose();Erase(); }
    }
    internal static int ShowOnce(IWatchSession session)
    {
        WatchWindow? window=null;
        bool error=false;
        try
        {
            window=new(session);
            window.timer.Start();
            window.ShowDialog();
        }
        catch(Exception ex) { session.Trace?.Fail(JointStage.Window,ex);error=true; }
        finally
        {
            try { if(window==null) session.Dispose(); else window.Join(); }
            catch { error=true; }
        }
        if(error || window==null || window.failed)
        {
            Console.WriteLine("FAIL Joint release");
            return 1;
        }
        Console.WriteLine(window.worker==null?"STOP Joint not started":
            window.complete?"PASS Joint released complete":"STOP Joint released early");
        return 0;
    }
}
