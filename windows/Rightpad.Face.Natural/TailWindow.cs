using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Camera;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal sealed class TailWindow
{
    private static Brush Ink(byte r,byte g,byte b)=>new SolidColorBrush(Color.FromRgb(r,g,b));
    private static readonly Brush Dark=Ink(13,24,40),Mint=Ink(105,236,206),Pale=Ink(217,232,250);
    private readonly Grid root=new() { Margin=new Thickness(22) };
    private readonly TextBlock title=Label("Tail 2S   /   眼部取景",25,Mint);
    private readonly TextBlock hint=Label("已预设向左转 22°，不动镜头。确认方向后自然看屏幕 12 秒。",19,Pale);
    private readonly TextBlock note=Label("摄像头未打开\n\n不录像，不发按键\n切换窗口会停止",22,Pale);
    private readonly UniformGrid angles=new() { Columns=4,Rows=2,Visibility=Visibility.Hidden };
    private readonly Button main=Make("开始取景",Mint),close=Make("关闭",Pale);
    private readonly WriteableBitmap bitmap=new(640,360,96,96,PixelFormats.Bgr32,null);
    private readonly byte[] preview=new byte[640*360*4];
    private readonly Image image=new() { Stretch=Stretch.Uniform };
    private readonly TailFraming tail;
    private readonly TailEyePanel? panel;
    private readonly FrameworkElement? lamps;
    private readonly OfficialScores.Scoreboard? board;
    private readonly LightsWindow.Lamp? leftLamp,rightLamp;
    private const int AlignSeconds=300, StartupSeconds=16, CheckLimit=22;
    private long firstPreview,lastDraw;
    private static string? Deadline(long began,long preview,long confirmed,long now,int checkLimit=CheckLimit)
    {
        if(confirmed!=0)
            return Stopwatch.GetElapsedTime(confirmed,now).TotalSeconds>=checkLimit ? "check-timeout" : null;
        if(preview==0)
            return Stopwatch.GetElapsedTime(began,now).TotalSeconds>=StartupSeconds ? "startup-timeout" : null;
        return Stopwatch.GetElapsedTime(preview,now).TotalSeconds>=AlignSeconds ? "alignment-timeout" : null;
    }
    private static string StopText(string reason)=>reason switch {
        "focus" or "minimized"=>"切换了窗口，已停止取景。",
        "startup-timeout"=>"等待第一张画面超时，已停止。",
        "alignment-timeout"=>"5 分钟调整时间已到，已停止取景。",
        "check-timeout"=>"检查超时，已停止取景。",
        "watchdog"=>"窗口响应超时，已停止取景。",
        _=>"已停止取景。"
    };
    private static TextBlock Label(string text,double size,Brush brush)=>new() {
        Text=text,Foreground=brush,FontSize=size,TextAlignment=TextAlignment.Center,
        TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,5) };
    private static Button Make(string text,Brush brush)=>new() {
        Content=text,Background=brush,Foreground=Dark,FontSize=20,Height=56,
        BorderThickness=new Thickness(0),Margin=new Thickness(4),Focusable=false };

    private TailWindow(TailFraming tail)
    {
        this.tail=tail;
        void Row(FrameworkElement e,bool expand=false)
        {
            Grid.SetRow(e,root.RowDefinitions.Count);
            root.RowDefinitions.Add(new RowDefinition { Height=expand?new GridLength(1,GridUnitType.Star):GridLength.Auto });
            root.Children.Add(e);
        }
        Row(title); Row(hint);
        var canvas=new Grid { Background=Ink(7,15,26), Margin=new Thickness(4,8,4,10) };
        canvas.Children.Add(image);
        canvas.Children.Add(note);
        if(tail.Pixels!=null)
        {
            title.Text="Tail 2S   /   4K 眼部观察";
            hint.Text="默认向左转 22°。确认后自然看屏幕 12 秒，照常眨眼即可。";
            note.Text="摄像头未打开\n\n仅观察眼部变化，不判断按键动作\n不保存图像，切换窗口会停止";
            if(tail.Lamps!=null)
            {
                title.Text="Tail 2S   /   左右眼亮灯体验 · 第五版";
                hint.Text="确认后先自然看屏幕约 3 秒，看到「自由体验」再随意试。";
                note.Text="摄像头未打开\n\n全程约 30 秒，只亮灯，不发按键\n不保存图像，切换窗口会停止";
                if(tail.Trio!=null)
                {
                    title.Text="Tail 2S   /   A4、L3 和第五版同场对照";
                    note.Text="摄像头未打开\n\n三排灯同时看同一次动作，全程约 30 秒\n不发按键，不保存图像，切换窗口会停止";
                    board=new(["原版 A4","左 L3 ＋ 右 A4","第五版"],true);
                    board.Root.Width=800;
                    lamps=new Viewbox { Child=board.Root,StretchDirection=StretchDirection.DownOnly,
                        Visibility=Visibility.Collapsed,Margin=new Thickness(12) };
                }
                else
                {
                    var pair=new UniformGrid { Columns=2,Rows=1,Visibility=Visibility.Collapsed,Margin=new Thickness(12) };
                    lamps=pair;
                    leftLamp=new("左眼",Mint);
                    rightLamp=new("右眼",Ink(147,206,255));
                    foreach(var lamp in new[]{leftLamp,rightLamp})
                    {
                        lamp.Name.FontSize=32;
                        lamp.Count.FontSize=48;
                        lamp.State.FontSize=21;
                        lamp.Box.VerticalAlignment=VerticalAlignment.Center;
                        lamp.Box.Padding=new Thickness(5,24,5,24);
                        pair.Children.Add(lamp.Box);
                    }
                }
                canvas.Children.Add(lamps);
            }
            if(tail.Cues!=null)
            {
                title.Text="Tail 2S   /   眼部运动对照";
                hint.Text=$"确认后约 {TailCues.Seconds} 秒。左右眼各提示两次，每次轻松闭一下就好。";
                note.Text="摄像头未打开\n\n不用使劲，另一只眼可以跟着眯\n不显示灯，不发按键，不保存图像\n切换窗口会停止";
            }
        }
        else if(tail.Resolution!=null)
        {
            title.Text="Tail 2S   /   分辨率对照";
            hint.Text="已预设向左转 22°。确认后依次观察 1080p 和 4K，各 8 秒。";
            note.Text="摄像头未打开\n\n两段之间自动切换，保持镜头设置\n不录像，不发按键，切换窗口会停止";
            if(tail.Transfer)
            {
                title.Text="Tail 2S   /   4K 传输对照";
                hint.Text="预设向左转 22°。确认后自然看屏幕，原方式和新方式各 8 秒。";
                note.Text="摄像头未打开\n\n全程保持同一次 4K 取景，自动切换传输方式\n不录像，不发按键，切换窗口会停止";
            }
        }
        if(tail.Viewer!=null)
        {
            panel=new TailEyePanel();
            canvas.Children.Add(panel.Root);
            title.Text="Tail 2S   /   双眼放大观察";
            hint.Text="已预设向左转 22°。确认方向后并排观察双眼 30 秒。";
            note.Text="摄像头未打开\n\n仅本机实时显示，不保存眼图\n切换窗口会停止";
        }
        Row(canvas,true);
        void RotateButton(string label,int? delta)
        {
            var b=Make(label,Pale);
            b.Click+=(_,_)=>{
                tail.Turn(delta);
                main.IsEnabled=false;
                DrawAngle();
            };
            angles.Children.Add(b);
        }
        RotateButton("向左转 90°",-90); RotateButton("向左转 10°",-10);
        RotateButton("向右转 10°",10); RotateButton("向右转 90°",90);
        RotateButton("转半圈",180); RotateButton("向左转 1°",-1);
        RotateButton("向右转 1°",1); RotateButton("原始方向",null);
        Row(angles);
        var actions=new UniformGrid { Columns=2,Margin=new Thickness(0,6,0,0) };
        actions.Children.Add(main); actions.Children.Add(close);
        Row(actions);
    }

    private void DrawAngle()
    {
        int a=tail.Angle;
        string label=a==0?"原始方向":a==-180?"转半圈":(a>0?"向右转 ":"向左转 ")+Math.Abs(a)+"°";
        title.Text="Tail 2S   /   "+label;
    }
    private void Clear()
    {
        if(lamps!=null) lamps.Visibility=Visibility.Collapsed;
        panel?.Clear();
        image.Source=null;
        Array.Clear(preview);
        bitmap.WritePixels(new Int32Rect(0,0,640,360),preview,2560,0);
        tail.Clear();
    }
    private void Draw(long now)
    {
        if(!tail.Take(preview))
        {
            if(lastDraw>0 && Stopwatch.GetElapsedTime(lastDraw,now).TotalMilliseconds>=300)
            {
                main.IsEnabled=false;
                image.Source=null;
                note.Text="正在等待新画面";
            }
            return;
        }
        if(firstPreview==0)
        {
            firstPreview=now;
            hint.Text="脸部完整、下巴下方留有空间即可确认。有 5 分钟可微调，切换窗口会停止。";
            Console.WriteLine("TAIL preview ready");
        }
        else if(Stopwatch.GetElapsedTime(firstPreview,now).TotalSeconds>=AlignSeconds-30)
            hint.Text="调整时间还剩不到半分钟。到时会停止，不会自动开始检查。";
        lastDraw=now;
        bitmap.WritePixels(new Int32Rect(0,0,640,360),preview,2560,0);
        image.Source=bitmap;
        note.Text="";
        DrawAngle();
        angles.Visibility=Visibility.Visible;
        main.Content=board!=null ? "方向正确，开始三排对照" : lamps!=null ? "方向正确，开始亮灯体验" : tail.Cues!=null ? "方向正确，开始对照" : tail.Pixels!=null ? "方向正确，观察 12 秒" : tail.Resolution!=null ? "方向正确，开始两段对照" : panel==null ? "方向正确，开始检查" : "方向正确，观察双眼";
        main.IsEnabled=true;
    }
    private void DrawLamps(long now)
    {
        if(board!=null)
        {
            var trio=tail.Trio!.Read(now);
            title.Text=!trio.Started ? "准备中" : trio.Fresh ? "自由体验" : "等待双眼信号";
            hint.Text=!trio.Started ? "先自然看屏幕，照常眨眼即可。" :
                "轻松试左右眼，另一眼可以跟着眯。亮灯保留约 1.2 秒，方便睁眼看。";
            board.ShowRows(trio.Rows,trio.Started && trio.Fresh,trio.Ready);
        }
        else
        {
            var state=tail.Lamps!.Read(now);
            title.Text=!state.Ready ? "准备中" : state.Fresh ? "自由体验" : "等待双眼信号";
            hint.Text=!state.Ready ? "请自然看屏幕，照常眨眼即可。正在适应你的眼睛。" :
                "轻松闭眼就好，另一只眼可以跟着眯。只亮灯，不发按键。";
            leftLamp!.Show(state.Left,state.Lit==Side.Left);
            rightLamp!.Show(state.Right,state.Lit==Side.Right);
        }
        double left=tail.Seconds-Stopwatch.GetElapsedTime(tail.Confirmed,now).TotalSeconds;
        main.Content=left>0 ? $"剩余 {Math.Ceiling(left)} 秒" : "正在结束…";
    }
    private int DrawCue(long now)
    {
        int phase=tail.Cues!.Advance(now);
        note.FontSize=36;
        note.Foreground=phase%2==1 ? Mint : Pale;
        note.Text=phase switch
        {
            0=>"自然看屏幕，照常眨眼\n等左右眼提示再做",
            1 or 5=>"左眼\n自然闭一次就好",
            2 or 4 or 6=>"放松，照常眨眼\n等下一次提示",
            3 or 7=>"右眼\n自然闭一次就好",
            _=>"放松，观察即将结束"
        };
        main.Content=phase==0 ? "准备中" : $"第 {(phase+1)/2} 次，共 4 次";
        return phase;
    }
    private static string Reason(Exception error)=>error switch {
        Camera.Program.CaptureError e=>e.Stage switch {
            1=>"未找到唯一匹配的 Tail 2S。",
            2=>"无法打开 Tail 2S，可能正被其他程序占用。",
            3=>"设备身份不符或当前连接不支持 1080p60。",
            4 or 5=>"1080p60 视频启动失败。",
            _=>"视频采集中断。"},
        OperationCanceledException=>"等待超时或已取消。",
        _=>"未能完成检查或核实正常退出。"
    };

    private int Show(string work,Func<TailFraming,CancellationToken,Task> observe)
    {
        var area=SystemParameters.WorkArea;
        var window=new Window { Title=tail.Pixels!=null ? "rightpad · Tail 2S 4K 眼部观察" : tail.Transfer ? "rightpad · Tail 2S 4K 传输对照" : tail.Resolution!=null ? "rightpad · Tail 2S 分辨率对照" : panel==null ? "rightpad · Tail 2S 取景校正" : "rightpad · Tail 2S 双眼放大观察",Content=root,Background=Dark,
            FontFamily=new FontFamily("Microsoft YaHei UI"),ResizeMode=ResizeMode.CanMinimize,
            Width=Math.Min(area.Width,942),Height=Math.Min(area.Height,826),
            WindowStartupLocation=WindowStartupLocation.CenterScreen };
        using var stop=new CancellationTokenSource();
        if(lamps!=null) window.Title="rightpad · 左右眼亮灯体验";
        if(board!=null) window.Title="rightpad · Tail 2S 三排同场对照";
        if(tail.Cues!=null) window.Title="rightpad · 眼部运动对照";
        var tick=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(40) };
        Task? worker=null;
        long opened=Stopwatch.GetTimestamp(),ended=0,began=0;
        bool keep=false,failed=false;
        string reason="watchdog";
        void Stop(string cause)
        {
            if(worker==null || ended!=0 || stop.IsCancellationRequested) return;
            reason=cause;
            stop.Cancel();
            main.IsEnabled=angles.IsEnabled=false;
            Clear();
            note.Text="正在停止…";
        }
        main.Click+=(_,_)=>{
            if(ended!=0)
            {
                keep=tail.Done && tail.Summary!=null && !failed && !stop.IsCancellationRequested;
                window.Close();
            }
            else if(worker==null && window.IsActive)
            {
                began=Stopwatch.GetTimestamp();
                main.IsEnabled=false;
                main.Content="正在准备…";
                close.Content="立即停止";
                close.Background=Ink(255,167,153);
                note.Text="正在启动官方模型和 Tail 2S…";
                hint.Text="画面出现后有 5 分钟调整。头顶朝上、双眼大致水平、脸部完整即可。";
                stop.CancelAfter(TimeSpan.FromSeconds(18));
                worker=observe(tail,stop.Token);
                Console.WriteLine("TAIL clicked");
            }
            else if(!stop.IsCancellationRequested && window.IsActive && worker is { IsCompleted:false })
            {
                long now=Stopwatch.GetTimestamp();
                if(Deadline(began,firstPreview,tail.Confirmed,now,tail.TimeoutSeconds) is {} expired) { Stop(expired); return; }
                if(!tail.Confirm(now)) return;
                Console.WriteLine("TAIL confirmed");
                Clear();
                main.IsEnabled=false;
                angles.Visibility=Visibility.Hidden;
                main.Content="检查中";
                hint.Text="正常看屏幕、自然眨眼即可，不需要做任何指定动作。";
                note.Text="正在检查双眼成像";
                if(lamps!=null)
                {
                    note.Text="";
                    angles.Visibility=Visibility.Collapsed;
                    lamps.Visibility=Visibility.Visible;
                    DrawLamps(now);
                }
                if(tail.Cues!=null)
                {
                    title.Text="眼部运动对照";
                    hint.Text="不用使劲，闭一下就睁开。另一只眼可以跟着眯。";
                    angles.Visibility=Visibility.Collapsed;
                    DrawCue(now);
                }
                if(panel!=null)
                {
                    title.Text="双眼放大观察";
                    hint.Text="自然看屏幕即可。分数越高，模型越倾向于闭眼。";
                    note.Text="";
                    angles.Visibility=Visibility.Collapsed;
                    panel.Root.Visibility=Visibility.Visible;
                    main.Content="剩余 30 秒";
                }
            }
        };
        close.Click+=(_,_)=>{ if(worker==null || ended!=0) window.Close(); else Stop("button"); };
        window.Deactivated+=(_,_)=>Stop("focus");
        window.StateChanged+=(_,_)=>{ if(window.WindowState==WindowState.Minimized) Stop("minimized"); };
        window.Closing+=(_,_)=>{ tick.Stop(); Stop("close"); };
        window.ContentRendered+=(_,_)=>Console.WriteLine("TAIL waiting for click");
        void Finish(long now)
        {
            ended=now;
            if(!stop.IsCancellationRequested) stop.CancelAfter(Timeout.Infinite);
            string status;
            try
            {
                worker!.GetAwaiter().GetResult();
                status=stop.IsCancellationRequested ? StopText(reason) : tail.Result;
            }
            catch(OperationCanceledException) when(stop.IsCancellationRequested && worker!.IsCanceled)
            { status=StopText(reason); }
            catch(Exception e)
            {
                failed=true;
                status=Reason(e);
                if(tail.InUhd || tail.Transfer || tail.Pixels!=null) status=status.Replace("1080p60","4K60");
                Console.WriteLine("TAIL failure "+e.GetType().Name+" "+(e is Camera.Program.CaptureError or InvalidDataException ? e.Message : e.HResult.ToString("X8")));
            }
            if(stop.IsCancellationRequested) Console.WriteLine("TAIL stop="+reason);
            Clear();
            if(panel!=null) panel.Root.Visibility=Visibility.Collapsed;
            angles.Visibility=Visibility.Hidden;
            title.Text=failed?"取景检查未完成":"取景已结束";
            note.FontSize=22;
            note.Foreground=Pale;
            note.Text=status;
            bool offer=tail.Done && tail.Summary!=null && !failed && !stop.IsCancellationRequested;
            main.IsEnabled=offer;
            main.Visibility=offer?Visibility.Visible:Visibility.Hidden;
            main.Content="保留统计并关闭";
            close.Content=offer?"不保留并关闭":"关闭";
            close.Background=Pale;
            hint.Text=offer?"可保留本次角度和数字汇总供对照，不含图像或逐帧记录。":"本次没有保存个人统计。";
        }
        tick.Tick+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            if(worker==null || ended!=0)
            {
                if(Stopwatch.GetElapsedTime(ended==0?opened:ended,now).TotalSeconds>=300) window.Close();
                return;
            }
            if(worker.IsCompleted) { Finish(now); return; }
            if(stop.IsCancellationRequested) { image.Source=null; main.IsEnabled=false; if(lamps!=null) lamps.Visibility=Visibility.Collapsed; return; }
            if(!window.IsActive) { Stop("focus"); return; }
            if(Deadline(began,firstPreview,tail.Confirmed,now,tail.TimeoutSeconds) is {} expired) { Stop(expired); return; }
            // Also bound the session if the UI dispatcher stops running.
            stop.CancelAfter(1500);
            if(tail.Confirmed==0)
            {
                Draw(now);
            }
            else
            {
                double left=tail.Seconds-Stopwatch.GetElapsedTime(tail.Confirmed,now).TotalSeconds;
                if(lamps!=null) DrawLamps(now);
                else if(tail.Cues!=null) DrawCue(now);
                else if(tail.Resolution!=null && tail.Pixels==null) note.Text=tail.Progress();
                else if(panel!=null)
                {
                    panel.Draw(tail.Viewer!,now);
                    main.Content=left>0?$"剩余 {Math.Ceiling(left)} 秒":"正在结束…";
                }
                else note.Text=left>0?$"自然看屏幕即可\n\n剩余 {Math.Ceiling(left)} 秒":"正在结束…";
            }
        };
        try
        {
            tick.Start();
            window.ShowDialog();
        }
        finally
        {
            tick.Stop();
            Stop("close");
            if(worker!=null && ended==0) Finish(Stopwatch.GetTimestamp());
            Clear();
        }
        if(keep)
        {
            using var stream=new FileStream(Path.Combine(work,"tail-summary.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
            using var writer=new StreamWriter(stream);
            writer.WriteLine(tail.Summary);
            Console.WriteLine("TAIL retained");
        }
        Console.WriteLine($"TAIL started={worker!=null} failed={failed}");
        return failed?1:0;
    }

    internal static int Run(bool synthetic,bool detail,string work,Func<TailFraming,CancellationToken,Task> observe,bool compare=false,bool transfer=false,bool pixels=false,bool cued=false,bool lamps=false,bool trio=false)
    {
        if(trio && !lamps) throw new InvalidDataException("trio requires lamps");
        if(lamps && (!pixels || cued)) throw new InvalidDataException("independent pixel lamps");
        if(cued && !pixels) throw new InvalidDataException("cues require pixels");
        if(pixels && (compare || detail || transfer)) throw new InvalidDataException("pixel window");
        if(transfer && (compare || detail)) throw new InvalidDataException("transfer window");
        var state=new TailFraming(synthetic,detail,transfer || pixels ? 2 : compare?1:0,transfer,pixels,cued,lamps,trio);
        var ui=new TailWindow(state);
        if(!synthetic)
        {
            if(!Environment.UserInteractive || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")))
                return 64;
            return ui.Show(work,observe);
        }
        Check(state,ui,observe);
        Console.WriteLine(trio?"PASS Tail trio offline":lamps?"PASS Tail lamps offline":cued?"PASS Tail cues offline":pixels?"PASS Tail pixels offline":transfer?"PASS Tail transfer offline":compare?"PASS Tail resolution offline":detail?"PASS Tail eyes offline":"PASS Tail offline");
        return 0;
    }

    private static void Check(TailFraming state,TailWindow ui,Func<TailFraming,CancellationToken,Task> observe)
    {
        static void Require(bool ok) { if(!ok) throw new InvalidDataException("tail fixture"); }
        long second=Stopwatch.Frequency, began=second, preview=began+15*second;
        Require(Deadline(began,0,0,preview)==null && Deadline(began,0,0,began+16*second)=="startup-timeout");
        foreach(int elapsed in new[]{8,12,90,105,112,130,299})
            Require(Deadline(began,preview,0,preview+elapsed*second)==null);
        long confirm=preview+300*second-1;
        Require(Deadline(began,preview,0,confirm)==null && Deadline(began,preview,0,confirm+1)=="alignment-timeout");
        Require(Deadline(began,preview,confirm,confirm+12*second)==null &&
            Deadline(began,preview,confirm,confirm+22*second)=="check-timeout");
        Require(StartupSeconds+AlignSeconds+CheckLimit<Camera.Program.TailCaptureLimit);
        if(state.Resolution!=null)
        {
            Require(StartupSeconds+AlignSeconds+state.TimeoutSeconds<Camera.Program.TailCaptureLimit);
            TailResolution.Check();
            TailFraming.CheckTransition();
            if(state.Transfer || state.Pixels!=null) UhdSlots.Check();
            if(state.Pixels!=null) TailPixelTests.Check();
            if(state.Lamps!=null || state.Cues!=null)
            {
                TailLampTests.Check();
                TailCues.Check();
                TailMotionTests.CheckMotion();
            }
        }
        if(state.Viewer!=null)
        {
            Require(state.Seconds==30 && StartupSeconds+AlignSeconds+state.Seconds+10<Camera.Program.TailCaptureLimit);
            Require(Deadline(began,preview,confirm,confirm+30*second,40)==null &&
                Deadline(began,preview,confirm,confirm+40*second,40)=="check-timeout");
            TailEyeFeed.Check();
            ui.panel!.CheckLayout();
            Console.WriteLine("PASS Tail eyes two cards, 30s, independent preview clock");
        }
        Console.WriteLine("PASS Tail independent deadlines, 300s from first preview, late confirmation, timeout");
        var size=new Size(860,680);
        ui.root.Measure(size);
        ui.root.Arrange(new Rect(size));
        Require(!state.Confirm(Stopwatch.GetTimestamp()) && ui.main.ActualHeight>=55 && ui.close.ActualWidth>=200);
        Require(state.Angle==-22);
        using var limit=new CancellationTokenSource(state.Lamps==null && state.Cues==null ? 40000 : 50000);
        var worker=observe(state,limit.Token);
        try
        {
            void GetImage()
            {
                Require(SpinWait.SpinUntil(()=>state.Take(ui.preview) || worker.IsCompleted,10000));
                if(worker.IsCompleted) { worker.GetAwaiter().GetResult(); throw new InvalidDataException("early exit"); }
            }
            GetImage();
            bool Pixel(int x,int y,byte b,byte g,byte r)
            {
                int i=(y*640+x)*4;
                return ui.preview[i]==b && ui.preview[i+1]==g && ui.preview[i+2]==r;
            }
            Require(Pixel(0,0,0,0,0) && Pixel(250,180,255,128,0) && Pixel(390,180,0,0,255) &&
                Pixel(320,110,0,128,255) && Pixel(320,250,255,0,0));
            state.Turn(null);
            Require(state.Angle==0 && !state.Confirm(Stopwatch.GetTimestamp()));
            GetImage();
            Require(ui.preview[0]==255 && ui.preview[2]==0);
            Console.WriteLine("PASS Tail initial -22 preview, no mirror, reset invalidates displayed frame");
            // Reproduce taking longer than the previous short preview and the measurement itself.
            var delay=Stopwatch.StartNew();
            bool shortPreview=state.Transfer || state.Pixels!=null;
            while(delay.Elapsed.TotalSeconds<(shortPreview ? 1 : 15))
            {
                Thread.Sleep(75);
                GetImage();
                Require(state.Confirmed==0 && !state.Done && !worker.IsCompleted);
            }
            state.Turn(10);
            GetImage();
            state.Turn(-10);
            GetImage();
            Require(state.Angle==0 && state.Confirmed==0);
            Console.WriteLine(shortPreview ? "PASS Tail 4K preview, then manual rotation" : "PASS Tail 15s preview without measurement, then manual rotation");
            state.Turn(180);
            Require(!state.Confirm(Stopwatch.GetTimestamp()));
            GetImage();
            Require(ui.preview[0]==0 && ui.preview[2]==255);
            if(state.Pixels!=null)
            {
                state.Turn(158);
                GetImage();
                Require(state.Angle==-22 && Pixel(250,180,255,128,0));
            }
            Require(state.Confirm(Stopwatch.GetTimestamp()) && !state.Confirm(Stopwatch.GetTimestamp()));
            state.Turn(-1);
            Require(state.Angle==(state.Pixels!=null ? -22 : -180));
            if(state.Lamps!=null)
            {
                Require(state.Lamps.Report().StartsWith("LAMPS v=5 ") &&
                    ui.title.Text.EndsWith(state.Trio==null ? "第五版" : "第五版同场对照"));
                ui.angles.Visibility=Visibility.Collapsed;
                ui.lamps!.Visibility=Visibility.Visible;
                ui.note.Text="";
                ui.DrawLamps(Stopwatch.GetTimestamp());
                ui.root.Measure(size);
                ui.root.Arrange(new Rect(size));
                Require(ui.title.Text=="准备中" && ui.close.ActualHeight>=55);
                if(state.Trio!=null)
                {
                    var rows=ui.board!.Root.Children.OfType<UniformGrid>().Skip(1).ToArray();
                    Require(rows.Length==3 && rows.All(row=>row.Children.Count==3 && row.ActualHeight>=90 &&
                        row.Children.OfType<Border>().All(cell=>cell.ActualWidth>200 && cell.ActualHeight>=75)));
                    Require(ui.lamps.ActualHeight>=300 && ui.lamps.ActualWidth>=780);
                }
                else Require(ui.leftLamp!.Box.ActualWidth>200 && ui.rightLamp!.Box.ActualHeight>130);
                ui.Clear();
                Require(ui.lamps.Visibility==Visibility.Collapsed);
                Console.WriteLine(state.Trio==null ? "PASS Tail two lamps layout and clear" : "PASS Tail trio layout and clear");
            }
            if(state.Cues!=null)
            {
                int seen=-1;
                ui.angles.Visibility=Visibility.Collapsed;
                while(!worker.IsCompleted && !limit.IsCancellationRequested)
                {
                    int phase=ui.DrawCue(Stopwatch.GetTimestamp());
                    if(phase!=seen)
                    {
                        Require(phase==++seen);
                        Require(ui.note.Text.StartsWith("左眼")==(phase is 1 or 5));
                        Require(ui.note.Text.StartsWith("右眼")==(phase is 3 or 7));
                        ui.root.Measure(size);
                        ui.root.Arrange(new Rect(size));
                        Require(ui.lamps==null && ui.close.ActualHeight>=55 && ui.note.ActualHeight>=70);
                    }
                    Thread.Sleep(40);
                }
                worker.GetAwaiter().GetResult();
                Require(seen==8 && state.Cues.Complete(Stopwatch.GetTimestamp()) &&
                    state.Cues.Report().StartsWith("SHADOW LAMPS v=4 ready=False") && state.Cues.Empty);
            }
            worker.GetAwaiter().GetResult();
            Require(state.Done && state.Summary==null);
            if(state.Resolution!=null) Require(state.InUhd==(state.Pixels==null));
            Console.WriteLine(state.Lamps!=null ? "PASS Tail 4K shared, 30s no target, lamps off, release" :
                state.Cues!=null ? "PASS Tail 4K shared, 29s four cues, no target, no lights, release" :
                state.Pixels!=null ? "PASS Tail 4K shared, rotation lock, 12s no target, release" :
                state.Transfer ? "PASS Tail one 4K stream, rotation lock, two 8s intervals, release" :
                "PASS Tail identity fixtures, raw preview, rotation lock, 6 empty RFJ1 replies, release");
        }
        finally
        {
            limit.Cancel();
            worker.GetAwaiter().GetResult();
            ui.Clear();
        }
    }
}
