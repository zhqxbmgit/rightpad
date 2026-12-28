extern alias capture;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Imaging;
using static Rightpad.Face.Imaging.ImagingRun;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalTail;

// Single-setting optical check. Nothing in this window can change camera
// settings, run a gesture classifier, retain a trial or issue an input.
internal sealed partial class Baseline : Window
{
    private enum Page { Home, Preview, Running, Releasing, Result }
    private enum End { Complete, Focus, Closed, Stalled, Deadline, Heartbeat, Worker, PreviewTimeout, NoFreshFrame, Failure }
    private End reason;
    private Page page;
    private readonly bool fixture;
    private readonly Func<long> clock;
    private readonly Func<N.PersonalIngress,CancellationToken,Task> driver;
    private readonly CancellationTokenSource stop=new();
    private readonly N.PersonalIngress source;
    private readonly ImagingRun run=new();
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(33) };
    private Task? work;
    private bool complete,abandon,closing,released,insufficient;
    private long entered,last,previewAt,eyeAt,lastReceipt;
    private static readonly Brush Ink=Paint(12,23,33),Pane=Paint(22,41,56),Mint=Paint(112,226,198),
        Sky=Paint(140,212,255),Muted=Paint(185,205,220),Gold=Paint(255,207,130);
    private static Brush Paint(byte r,byte g,byte b)=>new SolidColorBrush(Color.FromRgb(r,g,b));
    private static TextBlock Label(double size,Brush color)=>new()
    {
        Foreground=color,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,
        FontWeight=size>=26?FontWeights.SemiBold:FontWeights.Normal
    };
    private static Button ActionButton(Brush bg,Brush fg)=>new()
    {
        Background=bg,Foreground=fg,FontSize=25,FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),
        Cursor=System.Windows.Input.Cursors.Hand,Height=74
    };
    private readonly Button go=ActionButton(Mint,Ink),cancel=ActionButton(Pane,Brushes.White);
    private readonly TextBlock heading=Label(34,Brushes.White),hint=Label(21,Muted),note=Label(23,Gold);
    private readonly Grid board=new() { Width=1120,Height=690,Background=Ink };
    private readonly Viewbox surface=new();
    private readonly Grid content=new();
    private readonly byte[] preview=new byte[640*360*4];
    private readonly WriteableBitmap raster=new(640,360,96,96,PixelFormats.Bgr32,null);
    private readonly Image photo=new() { Stretch=Stretch.Uniform };
    private readonly EyeCard left=new("左眼",Mint),right=new("右眼",Sky);
    private sealed class EyeCard
    {
        internal readonly Border Card;
        internal readonly byte[] Bytes=new byte[N.TailEyeFeed.Length];
        private readonly WriteableBitmap bitmap=new(240,132,96,96,PixelFormats.Bgr32,null);
        private readonly Image picture=new() { Width=396,Height=218,Stretch=Stretch.Uniform };
        private readonly TextBlock info=Label(22,Brushes.White);
        internal EyeCard(string title,Brush accent)
        {
            var stack=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
            var name=Label(26,accent);
            name.Text=title;
            stack.Children.Add(name);
            stack.Children.Add(picture);
            stack.Children.Add(info);
            Card=new Border { CornerRadius=new CornerRadius(16),Margin=new Thickness(7),Padding=new Thickness(24,8,24,8),
                Background=Pane,Child=stack };
            Draw(null);
        }
        internal void Draw(Detail? data)
        {
            if(!data.HasValue) Array.Clear(Bytes);
            bitmap.WritePixels(new(0,0,240,132),Bytes,960,0);
            Array.Clear(Bytes);
            picture.Source=data.HasValue?bitmap:null;
            info.Text=data is {} d ? $"亮度 {d.Light:F0}    对比度 {d.Contrast:F1}    边缘 {d.Edge:F1}" : "等待定位";
        }
    }

    private Baseline(Func<N.PersonalIngress,CancellationToken,Task> start,bool test,Func<long>? ticks=null)
    {
        fixture=test;
        clock=ticks??Stopwatch.GetTimestamp;
        driver=start;
        source=new(_=>throw new InvalidOperationException("no recording"),imaging:Receive);
        Title="rightpad · 双眼成像检查";
        Width=1140;Height=750;MinWidth=856;MinHeight=570;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        Background=Ink;
        Content=surface;
        surface.Child=board;
        void Place(FrameworkElement item,int x,int y,int w,int h)
        {
            var host=new Grid { Width=w,Height=h,Margin=new Thickness(x,y,0,0),
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top };
            host.Children.Add(item);
            board.Children.Add(host);
        }
        Place(heading,34,16,1052,56);
        Place(hint,34,75,1052,50);
        Place(content,27,132,1066,370);
        Place(note,34,507,1052,70);
        Place(cancel,34,589,306,78);
        Place(go,360,589,726,78);
        heading.Text="双眼成像检查    /    当前设置";
        hint.Text="点击「开始预览」才会打开 Tail 2S 和本机模型。保持平时姿势，照常眨眼。";
        Message("先确认画面方向和双眼位置\n\n然后自然看屏幕 15 秒，不用做动作。\n相机和模型关闭后，结果只在这里显示。");
        note.Text="不调整镜头和曝光，不保存画面或数字，不发送按键。切换窗口会结束并清空。";
        cancel.Content="关闭";go.Content="开始预览";
        go.Click+=(_,_)=>Proceed();
        cancel.Click+=(_,_)=>{ if(ActiveSession) Stop(End.Closed); else Close(); };
        Closing+=(_,e)=>
        {
            if(ActiveSession)
            {
                e.Cancel=true;
                // An explicit window close waits for release. A stop-button
                // click shows the cause instead of disappearing immediately.
                closing=true;
                Stop(End.Closed);
            }
            else { timer.Stop(); Purge(); }
        };
        Deactivated+=(_,_)=>Lost();
        StateChanged+=(_,_)=>{ if(WindowState==WindowState.Minimized) Lost(); };
        timer.Tick+=(_,_)=>Tick();
        if(!fixture) ContentRendered+=(_,_)=>
        {
            entered=clock();
            timer.Start();
            Console.WriteLine("IMAGING waiting for click");
        };
    }
    private bool ActiveSession=>page is Page.Preview or Page.Running or Page.Releasing;
    private bool ForegroundReady=>fixture || IsActive && WindowState!=WindowState.Minimized;
    private void Message(string body)
    {
        content.Children.Clear();
        var text=Label(26,Brushes.White);
        text.Text=body;
        content.Children.Add(new Border { Background=Pane,CornerRadius=new CornerRadius(18),
            Padding=new Thickness(40,16,40,16),Margin=new Thickness(7),Child=text });
    }
    private void Receive(long seq,N.Reading reading,N.Optics optics,byte[] pixels,byte[] ticket)
    {
        if(stop.IsCancellationRequested) return;
        long now=clock();
        if(run.Submit(Exposure.Current,seq,reading,optics,pixels,ticket,now))
            Interlocked.Exchange(ref lastReceipt,now);
    }
    private void Proceed()
    {
        if(!ForegroundReady) { Lost(); return; }
        long now=clock();
        if(page==Page.Result) { Close(); return; }
        // A second click at the old confirmation location must not abort the run.
        if(page==Page.Running) return;
        if(page==Page.Home)
        {
            page=Page.Preview;
            last=entered=now;
            heading.Text="请确认画面方向和双眼位置";
            hint.Text="保持自然姿势。若方向不合适或脸不在画面中，点「停止并丢弃」。";
            content.Children.Clear();
            content.Children.Add(photo);
            note.Text="正在准备相机和本机模型…";
            cancel.Content="停止并丢弃";go.Content="方向正确，开始";go.IsEnabled=false;
            stop.CancelAfter(2000);
            try { work=driver(source,stop.Token); }
            catch(Exception ex) { work=Task.FromException(ex);Stop(End.Failure); }
            return;
        }
        if(page!=Page.Preview) return;
        if(now-entered>=T(60000)) { Stop(End.PreviewTimeout);return; }
        if(stop.IsCancellationRequested) { Stop(End.Heartbeat); return; }
        if(!source.Preview.Confirm(now)) { go.IsEnabled=false;return; }
        page=Page.Running; entered=last=now;
        run.Begin(Exposure.Current,now);
        ClearPreview();
        content.Children.Clear();
        var eyes=new UniformGrid { Rows=1,Columns=2 };
        eyes.Children.Add(left.Card);eyes.Children.Add(right.Card);
        content.Children.Add(eyes);
        heading.Text="正在等待画面稳定";
        hint.Text="自然看屏幕，照常眨眼。无须闭眼或盯着数字。";
        note.Text="正在定位双眼";
        go.IsEnabled=false;
        go.Visibility=Visibility.Collapsed;
        cancel.Content="停止并丢弃";
    }

    private void Tick()
    {
        long now=clock();
        if(!ActiveSession)
        {
            if(now-entered>=T(300000)) Close();
            return;
        }
        if(page==Page.Releasing) { if(work!.IsCompleted) Finish(); return; }
        if(!ForegroundReady) { Stop(End.Focus);return; }
        if(now<last || now-last>T(750)) { Stop(End.Stalled);return; }
        if(stop.IsCancellationRequested) { Stop(End.Heartbeat);return; }
        if(work!.IsCompleted) { Stop(End.Worker);return; }
        last=now;
        stop.CancelAfter(2000);
        if(page==Page.Preview)
        {
            if(now-entered>=T(60000)) { Stop(End.PreviewTimeout);return; }
            if(source.Preview.Take(preview))
            {
                raster.WritePixels(new(0,0,640,360),preview,640*4,0);
                Array.Clear(preview);
                photo.Source=raster;
                go.IsEnabled=true;
                previewAt=now;
                note.Text="只测当前设置   ·   确认后先等 1 秒，再测量 15 秒";
            }
            else if(previewAt!=0 && now-previewAt>=T(250)) { ClearPreview();go.IsEnabled=false;note.Text="等待新画面"; }
            return;
        }
        long elapsed=now-entered;
        if(elapsed>=T(16000))
        {
            Stop(elapsed>=T(16500)?End.Deadline :
                Interlocked.Read(ref lastReceipt)<=now-T(1000)?End.NoFreshFrame:End.Complete);
            return;
        }
        if(elapsed>=T(1000)) heading.Text=$"自然看屏幕    /    还剩 {Math.Ceiling((T(16000)-elapsed)/(double)Stopwatch.Frequency)} 秒";
        var pair=run.Take(now,left.Bytes,right.Bytes);
        if(pair.At>0)
        {
            eyeAt=pair.At;
            left.Draw(pair.Left);right.Draw(pair.Right);
            if(pair.Left is {} a && pair.Right is {} b)
            {
                double d=Math.Round(a.Light)-Math.Round(b.Light);
                note.Text=d==0?"这一帧双眼亮度接近":$"这一帧{(d>0?"右眼":"左眼")}较暗    ·    相差 {Math.Abs(d)} 级";
            }
            else note.Text="双眼定位不足，照常看屏幕即可。";
        }
        else if(eyeAt>0 && now-eyeAt>=T(150))
        {
            ClearEyes();
            note.Text="等待新测量";
        }
    }
    private void ClearPreview()
    {
        Array.Clear(preview);photo.Source=null;
        raster.WritePixels(new(0,0,640,360),preview,640*4,0);
        previewAt=0;
    }
    private void ClearEyes() { eyeAt=0;left.Draw(null);right.Draw(null); }
    private void Purge()
    {
        run.Dispose();source.Preview.Clear();
        ClearPreview();ClearEyes();
        heading.Text=hint.Text=note.Text="";
        content.Children.Clear();
    }
    private void Lost()
    {
        if(ActiveSession) Stop(End.Focus);
        else if(page==Page.Result)
        {
            Purge();
            heading.Text="本次显示已清空";
        }
    }
    private void Stop(End cause)
    {
        if(reason==End.Complete) reason=cause;
        if(cause!=End.Complete) abandon=true;
        if(page==Page.Releasing) return;
        page=Page.Releasing;
        stop.Cancel();
        ClearPreview();ClearEyes();content.Children.Clear();
        heading.Text="正在关闭摄像头与本机模型";
        hint.Text=note.Text="";
        go.IsEnabled=cancel.IsEnabled=false;
    }

    private void Finish()
    {
        released=work!.IsCompletedSuccessfully;
        if(!released) _=work.Exception;
        source.Preview.Clear();
        entered=clock();
        page=Page.Result;
        go.Visibility=Visibility.Visible;
        go.IsEnabled=true; go.Content="清空并关闭";cancel.Visibility=Visibility.Collapsed;
        if(released && !abandon && !closing && ForegroundReady)
        {
            run.FinishGroup(entered);
            var rows=run.Release(true);
            if(rows is [var result])
            {
                complete=true;
                ShowResult(result);
                Array.Clear(rows);
                return;
            }
        }
        Purge();
        if(!released) reason=End.Failure;
        heading.Text=released?"本次检查已停止":"未能完成检查";
        hint.Text="没有保留画面或测量结果。请关闭窗口，无需补做。";
        Message(reason switch
        {
            End.Focus=>"检查窗口失去焦点或已最小化。",
            End.Closed=>"已收到停止或关闭请求。",
            End.Stalled=>"窗口刷新中断，检查已停止。",
            End.Deadline=>"计时结束时窗口响应过晚。",
            End.Heartbeat=>"窗口长时间没有响应，保护已停止采集。",
            End.Worker=>"采集或模型进程提前结束。",
            End.PreviewTimeout=>"预览等待超过了 60 秒。",
            End.NoFreshFrame=>"最后一秒没有及时收到新的测量回包。",
            _=>"未能确认相机和模型正常启动并退出。"
        });
        if(closing) Close();
    }

    private void ShowResult(Result s)
    {
        heading.Text="双眼成像检查结束    /    当前设置";
        hint.Text="摄像头和模型均已关闭。结果仅在这里显示，切换窗口即清空。";
        note.Text=$"双眼有效覆盖 {s.Coverage}%     ·     最长间隔 {s.LongestMs} 毫秒     ·     未保存";
        if(s.Left is not {} a || s.Right is not {} b)
        {
            insufficient=true;
            Message("双眼连续测量不足\n\n部分时段没有同时看清两只眼睛，无法可靠比较。\n这次无需补做。");
            return;
        }
        string direction=s.Direction switch { -1=>"左眼较暗",1=>"右眼较暗",_=>"没有固定暗侧" };
        var panel=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
        var title=Label(28,Mint);
        title.Text=$"{direction}     ·     同帧亮度差中位数 {s.Difference:F1} 级";
        title.Margin=new Thickness(0,0,0,16);
        panel.Children.Add(title);
        void Line(string name,string l,string r,Brush brush)
        {
            var grid=new UniformGrid { Columns=3,Rows=1,Height=37 };
            foreach(string value in new[]{name,l,r})
            {
                var text=Label(21,brush);
                text.Text=value;
                grid.Children.Add(text);
            }
            panel.Children.Add(grid);
        }
        Line("眼周测量","左眼","右眼",Sky);
        void Metric(string name,Func<Detail,double> get)=>Line(name,$"{get(a.Value):F1}",$"{get(b.Value):F1}",Brushes.White);
        Metric("亮度  0–255",x=>x.Light);
        Line("亮度波动",$"{a.Swing:F1}",$"{b.Swing:F1}",Brushes.White);
        Metric("对比度",x=>x.Contrast);Metric("边缘强度",x=>x.Edge);Metric("高频残差",x=>x.Residual);
        Line("近黑 / 近白占比",$"{a.Value.Black:F1}% / {a.Value.White:F1}%",$"{b.Value.Black:F1}% / {b.Value.White:F1}%",Brushes.White);
        content.Children.Add(new Border { Background=Pane,CornerRadius=new CornerRadius(16),Child=panel,
            Padding=new Thickness(30,0,24,0),Margin=new Thickness(7) });
    }
    private void Join()
    {
        timer.Stop();
        stop.Cancel();
        try { work?.GetAwaiter().GetResult(); }
        finally { Purge();stop.Dispose(); }
    }

    internal static int ShowOnce(string runtime,string work)
    {
        var w=new Baseline((source,token)=>Task.Run(()=>N.Session.ObservePersonal(runtime,work,source,token)),false);
        try { w.ShowDialog(); }
        finally { w.Join(); }
        if(w.work!=null && !w.complete) Console.WriteLine("IMAGING stop="+w.reason);
        if(w.work!=null && !w.released) throw new InvalidDataException("release");
        Console.WriteLine(w.work==null?"STOP P3v not started":w.complete?"PASS P3v released complete":"STOP P3v released early");
        return 0;
    }
}
