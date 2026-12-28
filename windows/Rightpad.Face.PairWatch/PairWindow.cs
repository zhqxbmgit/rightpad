using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.ExposurePair;

namespace Rightpad.Face.PairWatch;

// Start returns the complete two-stage lifetime. Only the UI can approve
// the first preview. The session owns format changes, timing and releases.
internal sealed partial class NightWindow : Window
{
    private enum Phase { Home, Preview, Running, Draining, Result, Stopped }
    private enum End { None, Closed, Focus, PreviewLimit, Timeout, Stalled, Heartbeat, Cancelled, Failure }
    private Phase phase;
    private End reason;
    private readonly INightSession session;
    private readonly Func<long> clock;
    private readonly bool fixture;
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(33) };
    private readonly CancellationTokenSource alarm=new();
    private CancellationTokenRegistration guard;
    private Task? worker;
    private ExposurePair.Panel? report;
    private string? approved;
    private long entered,last,previewAt;
    private long homeCheck;
    private int cancelled;
    private volatile bool failed;
    private bool closing,disposed,complete;
    private bool Busy=>phase is Phase.Preview or Phase.Running or Phase.Draining;
    private bool ForegroundReady=>fixture || IsActive && WindowState!=WindowState.Minimized;
    private bool ExpectedTransfer=>phase==Phase.Running &&
        session.ExpectedTransfer(WindowState==WindowState.Minimized);
    private static long T(int ms)=>ms*Stopwatch.Frequency/1000;

    private static Brush ColorOf(uint color)=>new SolidColorBrush(Color.FromRgb((byte)(color>>16),(byte)(color>>8),(byte)color));
    private static readonly Brush Ink=ColorOf(0x091824),Card=ColorOf(0x122B3F),Raised=ColorOf(0x193850),
        Paper=ColorOf(0xEFF7FF),Muted=ColorOf(0xBCD0DD),Sky=ColorOf(0x90D2FF),
        Mint=ColorOf(0x76E6C3),Amber=ColorOf(0xFFCE86);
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
    private readonly Button stop=Control(Raised,Paper),go=Control(Mint,Ink);
    private readonly TextBlock title=Label(34,Paper,true),badge=Label(21,Sky),hint=Label(23,Muted),note=Label(21,Amber);
    private readonly TextBlock headline=Label(38,Paper,true),detail=Label(25,Muted),countdown=Label(94,Mint,true);
    private readonly StackPanel message=new() { VerticalAlignment=VerticalAlignment.Center };
    private readonly byte[] preview=new byte[640*360*4];
    private readonly WriteableBitmap raster=new(640,360,96,96,PixelFormats.Bgr32,null);
    private readonly Image photo=new() { Width=640,Height=360,Stretch=Stretch.Uniform };

    private static NightWindow Prepare(INightSession session,Func<long>? ticks=null)
    {
        session.Arm();
        session.CheckHome();
        return new NightWindow(session,ticks);
    }

    private NightWindow(INightSession session,Func<long>? ticks=null)
    {
        this.session=session;
        clock=ticks??Stopwatch.GetTimestamp;
        fixture=ticks!=null;
        Title="rightpad · 夜间成像对照";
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
        Place(title,32,18,640,66);
        Place(badge,683,18,445,66);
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
        Place(new Border { Background=Card,CornerRadius=new CornerRadius(12),Child=area },32,160,1096,414);
        Place(note,32,584,1096,66);
        Place(stop,32,664,306,82);
        Place(go,362,664,766,82);
        surface.Child=root;
        Content=surface;
        title.Text="夜间成像对照";
        HomeTime(0);
        hint.Text="点「开始预览」才会打开 Tail 2S 和本机模型。确认后会切换曝光，结束后恢复。";
        Message("自然看屏幕，照常眨眼","固定 4K60，先自动，再手动 1/60 秒、ISO 6400。\n每档等待 1 秒、统计 4 秒，换档还需稍候。");
        note.Text="眼图只在内存中显示，关窗清空。数字可选交给助手。换档时寻影大师会短暂出现。";
        stop.Content="关闭";go.Content="开始预览";
        stop.Click+=(_,_)=>{ if(Busy) Stop(End.Closed); else Close(); };
        go.PreviewMouseDown+=(_,e)=>{if(e.ClickCount>1) e.Handled=true;};
        go.Click+=(_,_)=>Proceed();
        Closing+=(_,e)=>
        {
            closing=true;
            if(Busy) { e.Cancel=true;Stop(End.Closed); }
            else { timer.Stop();Erase(); }
        };
        Deactivated+=(_,_)=>Lost();
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized) Lost();};
        timer.Tick+=(_,_)=>Tick();
        entered=clock();
    }

    private void Badge(string text)=>badge.Text=fixture?"构造示例    /    "+text:text;
    private void HomeTime(long elapsed)
    {
        int seconds=WatchTiming.Home-(int)(elapsed/Stopwatch.Frequency);
        Badge($"保护已就绪    /    {seconds/60}:{seconds%60:00} 后关闭");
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
            if(now<entered || now-entered>=T(WatchTiming.Home*1000)) { Close();return; }
            phase=Phase.Preview;
            entered=last=now;
            title.Text="确认画面方向和双眼位置";
            hint.Text="头顶朝上，两眼都在画面内即可。若画面不合适，请点左下角「停止并丢弃」。";
            Message("正在准备预览","等待新画面");
            note.Text="预览不计入测量。确认后画面会立即消失，换档时也不再显示。";
            stop.Content="停止并丢弃";go.Content="方向正确，开始两档对照";go.IsEnabled=false;
            PreviewTime(now);
            guard=alarm.Token.Register(CancelOnce);
            Pulse();
            try
            {
                if(!fixture && session is NightSession live)
                    live.BindViewer(new System.Windows.Interop.WindowInteropHelper(this).Handle,()=>
                    {
                        var check=Dispatcher.InvokeAsync(()=>ForegroundReady && phase is Phase.Running or Phase.Draining);
                        return check.Task.Wait(1200) && check.Task.Result;
                    });
                worker=session.Start();
            }
            catch(Exception error) { worker=Task.FromException(error);Stop(End.Failure); }
            return;
        }
        if(phase!=Phase.Preview || !Healthy(now)) return;
        if(worker!.IsCompleted) { Release();return; }
        if(!go.IsEnabled || previewAt==0 || now-previewAt>=T(250)) { ClearPreview();return; }
        try
        {
            if(!session.Confirm(out long origin)) { ClearPreview();return; }
            long after=clock();
            if(origin<now || origin>after) { Stop(End.Failure);return; }
            if(!Healthy(after)) return;
            if(origin-previewAt>=T(250)) { Stop(End.PreviewLimit);return; }
            phase=Phase.Running;
            entered=origin;
            ClearPreview();
            go.Visibility=Visibility.Collapsed;
            title.Text="夜间成像对照";
            hint.Text="请自然看屏幕。程序会短暂打开寻影大师设置页，自动换档和恢复，无需点击。";
            Badge("第 1 档 / 共 2 档");
            Message("自动曝光  ·  4K60","等待 1 秒后自动计时");
            note.Text="恢复自动曝光后显示结果。自行切换窗口或最小化将停止并清空。";
        }
        catch { Stop(End.Failure); }
    }

    // Arm an independent cancellation even if the UI dispatcher stops entirely.
    private void Pulse() { if(!fixture) alarm.CancelAfter(2000); }
    private void CancelOnce()
    {
        if(Interlocked.Exchange(ref cancelled,1)!=0) return;
        try { session.Cancel(); } catch { failed=true; }
    }
    private void Disarm()
    {
        alarm.CancelAfter(Timeout.Infinite);
        guard.Dispose();
    }
    private bool Healthy(long now)
    {
        if(!ForegroundReady && !ExpectedTransfer) Stop(End.Focus);
        else if(alarm.IsCancellationRequested) Stop(End.Heartbeat);
        else if(now<last || now-last>T(750)) Stop(End.Stalled);
        else if(phase==Phase.Preview && now-entered>=T(WatchTiming.Preview*1000)) Stop(End.PreviewLimit);
        else if(phase==Phase.Running && now-entered>=T(WatchTiming.Comparison*1000)) Stop(End.Timeout);
        else { last=now;Pulse();return true; }
        return false;
    }

    private void Tick()
    {
        long now=clock();
        if(phase==Phase.Home)
        {
            if(now<entered || now-entered>=T(WatchTiming.Home*1000)) { Close();return; }
            if(now>=homeCheck)
            {
                try { session.CheckHome(); }
                catch { failed=true;Close();return; }
                homeCheck=now+T(1000);
                HomeTime(now-entered);
            }
            return;
        }
        if(!Busy) { if(now-entered>=T(300000)) Close();return; }
        if(phase==Phase.Draining) { if(worker!.IsCompleted) Release();return; }
        if(!Healthy(now)) return;
        if(worker!.IsCompleted) { Release();return; }
        try
        {
            if(phase==Phase.Preview) PreviewTick();
            else RunningTick();
        }
        catch { Stop(End.Failure); }
    }
    private void RunningTick()
    {
        var status=session.Status;
        if(status.Phase==NightPhase.Releasing && status.Leg==1)
        {
            Badge("第 1 档 / 共 2 档");
            Message("自动曝光已结束","正在关闭本档采集和模型，随后自动换档。");
            return;
        }
        if(status.Phase is NightPhase.Releasing or NightPhase.Complete or NightPhase.Cancelled)
        {
            Badge("正在结束");
            Message("正在关闭采集，核对曝光恢复","请稍候");
            return;
        }
        int stage=status.Leg;
        string mode=stage==1?"自动曝光":"手动曝光";
        Badge($"第 {stage} 档 / 共 2 档");
        if(status.Phase==NightPhase.Switching)
        {
            Message($"正在切换到 {mode}","正在核对寻影大师设置，请稍候，无需操作。");
            return;
        }
        if(status.Phase is not (NightPhase.Warmup or NightPhase.Timing) || status.Origin<entered)
            throw new InvalidDataException("stage clock");
        long elapsed=clock()-status.Origin;
        if(elapsed<0) throw new InvalidDataException("stage origin");
        if(elapsed<T(1000)) Message($"{mode}","等待 1 秒后自动计时");
        else if(elapsed<T(5000))
        {
            headline.Text=$"{mode}";
            countdown.Visibility=Visibility.Visible;
            countdown.Text=$"{Math.Ceiling((T(5000)-elapsed)/(double)Stopwatch.Frequency)} 秒";
            detail.Text="本档剩余时间";
        }
        else Message($"{mode}","本档计时结束，正在关闭采集和模型。");
    }
    private void PreviewTime(long now)=>
        Badge($"预览    /    {Math.Ceiling((T(WatchTiming.Preview*1000)-(now-entered))/(double)Stopwatch.Frequency)} 秒后停止");

    private void PreviewTick()
    {
        try
        {
            bool received=session.Preview(preview,out long at);
            long now=clock();
            if(!Healthy(now)) return;
            PreviewTime(now);
            if(received && at>=entered && at>previewAt && at<=now && now-at<T(250))
            {
                raster.WritePixels(new Int32Rect(0,0,640,360),preview,640*4,0);
                photo.Source=raster;
                message.Visibility=Visibility.Collapsed;
                previewAt=at;go.IsEnabled=true;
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
        if(ExpectedTransfer) return;
        if(Busy) Stop(End.Focus);
        else if(!closing && phase==Phase.Result)
        {
            Erase();
            Stopped("已清空本次结果","窗口失去焦点或已最小化。");
        }
    }

    private void Stop(End cause)
    {
        if(!Busy || phase==Phase.Draining) return;
        phase=Phase.Draining;reason=cause;
        if(cause==End.Failure) failed=true;
        Disarm();
        CancelOnce();
        ClearPreview();
        go.Visibility=stop.Visibility=Visibility.Collapsed;
        stop.IsEnabled=false;
        title.Text="正在结束对照";
        hint.Text=note.Text="";
        Badge("停止后丢弃");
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
        // Only reached after the entire session (including the last release)
        // completes. No caller-side cancellation is necessary on success.
        Disarm();
        if(!worker!.IsCompletedSuccessfully) { _=worker.Exception;failed=true; }
        if(alarm.IsCancellationRequested) reason=End.Heartbeat;
        if(reason==End.None && !ForegroundReady) reason=End.Focus;
        Comparison? data=null;
        try
        {
            if(reason==End.None && !failed && !closing)
            {
                if(session.Status.Phase==NightPhase.Cancelled) reason=End.Cancelled;
                else if(phase!=Phase.Running || session.Status.Phase!=NightPhase.Complete) failed=true;
                else data=session.Finish();
            }
        }
        catch { failed=true; }
        finally { DisposeSession(); }
        entered=clock();
        if(data is {} result && !failed && !closing && ForegroundReady && reason==End.None)
        {
            try
            {
                report=new ExposurePair.Panel(result,fixture,send=>{if(send) Submit(result);else Close();});
                phase=Phase.Result;
                Content=report.Surface;
                complete=true;
                return;
            }
            catch { result.Dispose();failed=true;Erase(); }
        }
        if(failed) reason=End.Failure;
        Stopped(failed?"未能完成两档对照":"本次检查已停止",reason switch
        {
            End.Closed=>"已收到停止或关闭请求。",
            End.Focus=>"窗口失去焦点或已最小化。",
            End.PreviewLimit=>"没有在预览时限内确认新画面。",
            End.Stalled=>"窗口刷新中断。",
            End.Heartbeat=>"窗口长时间没有响应，保护已停止采集。",
            End.Timeout=>"两档对照等待超时。",
            End.Failure=>"检查未完成。请勿再次切换，需核对自动曝光恢复。",
            _=>"对照提前结束，已丢弃本次测量。"
        });
        if(closing) Close();
    }

    private void Stopped(string top,string body)
    {
        phase=Phase.Stopped;
        ClearPreview();
        entered=clock();
        title.Text="夜间成像对照";Badge("已结束");
        hint.Text="不保存画面或测量结果。无需补做。";
        note.Text="";
        Message(top,body);
        go.Visibility=Visibility.Collapsed;
        stop.Content="关闭";stop.IsEnabled=true;stop.Visibility=Visibility.Visible;
        Content=surface;
    }
    private void Submit(Comparison data)
    {
        if(phase!=Phase.Result || closing || failed || !complete || approved!=null || report==null) return;
        long now=clock();
        if(!ForegroundReady || now<entered || now-entered>=T(300000)) { Close();return; }
        try { approved=Summary.Encode(data); }
        catch { failed=true; }
        Close();
    }
    private void Erase()
    {
        report?.Erase();
        report=null;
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
                Disarm();
                CancelOnce();
                worker.GetAwaiter().GetResult();
            }
        }
        finally { DisposeSession();alarm.Dispose();Erase(); }
    }
    internal static int ShowOnce(INightSession session,out string? summary)
    {
        summary=null;
        NightWindow? window=null;
        bool error=false;
        try
        {
            window=Prepare(session);
            window.timer.Start();
            window.ShowDialog();
        }
        catch { error=true; }
        finally
        {
            try { if(window==null) session.Dispose(); else window.Join(); }
            catch { error=true; }
        }
        if(error || window==null || window.failed)
        {
            Console.WriteLine("FAIL Night release");
            return 1;
        }
        Console.WriteLine(window.worker==null?"STOP Night not started":
            window.complete?"PASS Night released complete":"STOP Night released early");
        if(window.complete) summary=window.approved;
        window.approved=null;
        return 0;
    }
}
