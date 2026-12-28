using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.Face.Natural;

// All actions except Record run on the dispatcher. Do not close over the
// dispatcher in the worker. A late completion can never undo a stop.
internal sealed class UnpromptedRun(Func<UnpromptedSession,CancellationToken,Task> observe,bool near=false,EyeLights? lights=null,OfficialScores? direct=null) : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    internal readonly UnpromptedSession Session = new(near,lights,direct);
    private Task? worker;
    private long began, lastTick;
    internal bool Started => worker != null;
    internal bool Stopped => stop.IsCancellationRequested;
    internal bool Drained => worker?.IsCompleted ?? true;

    internal void Start(long now)
    {
        if (Started || Stopped) return;
        lastTick = began = now;
        try { worker = observe(Session,stop.Token); }
        catch { Stop(WatchPhase.Failed); throw; }
    }

    internal void Stop(WatchPhase reason = WatchPhase.Stopped)
    {
        Session.Cancel(reason);
        stop.Cancel();
    }

    internal string Tick(long now)
    {
        if (Stopped) return "正在停止…";
        if (!Started) return "准备好后，点击开始观察";
        var (phase,start,face) = Session.Status();
        double elapsed = Stopwatch.GetElapsedTime(began,now).TotalSeconds;
        if (Stopwatch.GetElapsedTime(lastTick,now).TotalMilliseconds > 500)
            Stop();
        else if (phase == WatchPhase.Waiting && elapsed >= 12)
            Stop(WatchPhase.Lost);
        else if (phase is WatchPhase.Rest or WatchPhase.Reference or WatchPhase.Measuring &&
            Stopwatch.GetElapsedTime(face,now).TotalMilliseconds >= 1500)
            Stop(WatchPhase.Lost);
        lastTick = now;
        if (Stopped) return "正在停止…";
        if (phase == WatchPhase.Waiting) return "正在准备，请保持自然";
        if (phase is not (WatchPhase.Rest or WatchPhase.Reference or WatchPhase.Measuring)) return "正在结束…";
        int left = (int)Math.Ceiling(Session.Duration - Stopwatch.GetElapsedTime(start,now).TotalSeconds);
        return $"观察中　剩余 {Math.Clamp(left,1,Session.Duration)} 秒";
    }

    internal string? Join()
    {
        if (!Started) return null;
        try { worker!.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) when (Stopped && worker!.IsCanceled) { return null; }
        catch { Stop(WatchPhase.Failed); throw; }
        if (Stopped || Session.Status().Phase != WatchPhase.Complete)
        {
            Stop(WatchPhase.Failed);
            return null;
        }
        return Session.TakeSummary();
    }

    public void Dispose()
    {
        Stop();
        try { if (Started && !Drained) Join(); }
        finally { stop.Dispose(); Session.Dispose(); }
    }
}

internal static class UnpromptedWindow
{
    internal sealed class Panel
    {
        internal readonly StackPanel Root = new() { Margin = new Thickness(32) };
        internal readonly Button Begin, Stop;
        internal readonly TextBlock Status;
        internal readonly TextBlock Instruction;
        internal Panel(UnpromptedRun run, Action close)
        {
            var white = new SolidColorBrush(Color.FromRgb(236,242,255));
            var mint = new SolidColorBrush(Color.FromRgb(110,234,204));
            TextBlock Label(string text, double size, Brush color) => new() {
                Text=text, FontSize=size, Foreground=color, TextWrapping=TextWrapping.Wrap,
                Margin=new Thickness(0,0,0,14), FontFamily=new FontFamily("Microsoft YaHei UI") };
            bool near=run.Session.Near;
            Root.Children.Add(Label(near?"双眼观察　·　约 50 秒":$"自然观察　·　约 {UnpromptedSession.TotalSeconds} 秒",20,mint));
            Instruction=Label(near?"先自然看屏幕":"像平时一样看屏幕",32,white);
            if(near) Instruction.TextAlignment=TextAlignment.Center;
            Root.Children.Add(Instruction);
            Root.Children.Add(Label(near?
                "按提示轻闭左右眼，各两次。另一眼可以跟着眯。\n正常眨眼即可，不用刻意闭久。\n点击开始后取景，结束后确认是否保留统计。\n不录像，不发按键。切换窗口会停止。":
                "自然眨眼即可，无需做指定动作。\n点击开始后使用摄像头，只保存统计汇总。\n不录像，不发按键。切换窗口会停止。",19,white));
            Status = Label(run.Tick(0),22,mint);
            Root.Children.Add(Status);
            var row = new StackPanel { Orientation=Orientation.Horizontal };
            Button Make(string text, Brush background) => new() {
                Content=text, Width=208, Height=62, FontSize=21, Background=background,
                Foreground=Brushes.Black, BorderThickness=new Thickness(0) };
            Begin=Make("开始观察",mint);
            Stop=Make("取消",white);
            Stop.Margin=new Thickness(16,0,0,0);
            row.Children.Add(Begin); row.Children.Add(Stop);
            Root.Children.Add(row);
            Begin.Click+=(_,_)=>{
                if (run.Started || run.Stopped) return;
                Begin.IsEnabled=false;
                Stop.Content="立即停止";
                Status.Text="正在准备，请保持自然";
                run.Start(Stopwatch.GetTimestamp());
            };
            Stop.Click+=(_,_)=>{ run.Stop(); close(); };
        }
    }

    internal static StackPanel Confirmation(Action<string?> choose)
    {
        var root=new StackPanel { Margin=new Thickness(32) };
        root.Children.Add(new TextBlock { Text="摄像头已关闭",Foreground=Brushes.White,FontSize=30 });
        root.Children.Add(new TextBlock { Text="前两项仅保留本场统计，不确定的动作不计成绩。",
            TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White,FontSize=18,Margin=new Thickness(0,10,0,8) });
        void Option(string label,string? result)
        {
            var b=new Button { Content=label,Height=60,Margin=new Thickness(0,10,0,0),FontSize=21,
                Background=result=="Confirmed"?new SolidColorBrush(Color.FromRgb(110,234,204)):Brushes.White };
            b.Click+=(_,_)=>choose(result);
            root.Children.Add(b);
        }
        Option("都按提示做了","Confirmed");
        Option("有跳过或不确定","Uncertain");
        Option("不保留这次结果",null);
        return root;
    }

    internal static string? Run(Func<UnpromptedSession,CancellationToken,Task> observe,bool near=false)
    {
        using var run = new UnpromptedRun(observe,near);
        var window = new Window {
            Title=near?"引力船坞 · 双眼观察":"引力船坞 · 自然观察", Width=near?580:540, SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterScreen, ResizeMode=ResizeMode.CanMinimize,
            Background=new SolidColorBrush(Color.FromRgb(15,26,43)) };
        var panel = new Panel(run,window.Close);
        window.Content=panel.Root;
        var loop = new DispatcherFrame();
        window.ContentRendered+=(_,_)=>Console.WriteLine("WINDOW waiting for click");
        var timer = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
        long opened=Stopwatch.GetTimestamp();
        bool finished=false;
        string? retained=null;
        long confirming=0;
        void LostFocus()
        {
            if (!finished && run.Started && !run.Stopped) { run.Stop(); window.Close(); }
        }
        window.Deactivated+=(_,_)=>LostFocus();
        window.StateChanged+=(_,_)=>{ if (window.WindowState==WindowState.Minimized) LostFocus(); };
        window.Closing+=(_,_)=>{ timer.Stop(); if (!finished) run.Stop(); };
        window.Closed+=(_,_)=>loop.Continue=false;
        timer.Tick+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            if(confirming!=0)
            {
                if(Stopwatch.GetElapsedTime(confirming,now).TotalSeconds>=120) window.Close();
                return;
            }
            panel.Status.Text=run.Tick(now);
            if(near && run.Started && !run.Stopped)
                panel.Instruction.Text=run.Session.Instruction(now);
            if (run.Started && run.Drained) finished=true;
            if(near && finished && !run.Stopped)
            {
                string? data;
                try { data=run.Join(); }
                catch { run.Stop(WatchPhase.Failed); window.Close(); return; }
                if(data==null) { window.Close(); return; }
                confirming=now;
                window.Content=Confirmation(choice=>{
                    if(choice!=null) retained="FEEDBACK "+choice+Environment.NewLine+data;
                    window.Close();
                });
                return;
            }
            if (finished || run.Stopped || (!run.Started && Stopwatch.GetElapsedTime(opened,now).TotalSeconds>=120))
                window.Close();
        };
        try
        {
            window.Show();
            timer.Start();
            Dispatcher.PushFrame(loop);
            if (!finished) run.Stop();
            if(near && confirming==0 && run.Started) run.Join();
            var summary=near?retained:run.Join();
            Console.WriteLine($"WINDOW started={run.Started} end={run.Session.Status().Phase}");
            return summary;
        }
        finally { timer.Stop(); }
    }
}
