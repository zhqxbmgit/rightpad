using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Display only, until this session has enough independent natural blinks.
// The rest gate also prevents a late, one-sided tail of a blink from firing.
internal sealed class ImmediateBlink
{
    private Side direction;
    private long since=-1;
    private bool armed;
    internal bool Exclude { get; private set; }
    internal Side Step(long us,bool valid,double left,double right)
    {
        if(!valid || !(left is >=0 and <=100 && right is >=0 and <=100))
        {
            armed=false;
            Exclude=true;
            return Side.None;
        }
        double peak=Math.Max(left,right);
        if(peak<35)
        {
            armed=true;
            direction=Side.None;
            Exclude=false;
            return Side.None;
        }
        if(!armed) return Side.None;
        if(peak<60)
        {
            if(direction!=Side.None) armed=false;
            return Side.None;
        }
        if(Math.Abs(left-right)<18 || Math.Min(left,right)>65)
        {
            armed=false;
            return Side.None;
        }
        Exclude=true;
        var side=left>right?Side.Left:Side.Right;
        if(direction==Side.None) { direction=side; since=us; }
        if(direction!=side) { armed=false; return Side.None; }
        if(us-since<70_000) return Side.None;
        armed=false;
        return side;
    }
}

internal sealed partial class EyeLights
{
    internal const int Seconds=180;
    private readonly object gate=new();
    private int left,right;
    private Side last;
    private long reset=-1,shown;
    internal void Pulse(Side side,long capture,long received)
    {
        lock(gate)
        {
            if(capture<=reset || side==Side.None) return;
            if(side==Side.Left) left++; else right++;
            oldPublished++;
            last=side;
            shown=received;
        }
    }
    internal void Reset(long now)
    {
        lock(gate)
        {
            reset=now;
            left=right=fastLeft=fastRight=0;
            last=fastLast=Side.None;
            resets++;
        }
    }
    internal (int Left,int Right,Side Lit) Read(long now)
    {
        lock(gate)
            return (left,right,Stopwatch.GetElapsedTime(shown,now).TotalMilliseconds<1200?last:Side.None);
    }
}

internal static class LightsWindow
{
    private static Brush Ink(byte r,byte g,byte b)
    {
        var brush=new SolidColorBrush(Color.FromRgb(r,g,b));
        brush.Freeze();
        return brush;
    }
    private static readonly Brush Night=Ink(12,23,40),Tile=Ink(32,52,78),Mint=Ink(107,238,203),
        White=Ink(238,245,255),Muted=Ink(184,205,230),Red=Ink(255,175,160);
    private static TextBlock Label(string text,int size,Brush paint)=>new() {
        Text=text,FontSize=size,Foreground=paint,TextAlignment=TextAlignment.Center,
        TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.Medium };

    internal sealed class Lamp
    {
        internal readonly Border Box=new() { CornerRadius=new(14),Padding=new(8,8,8,8),Margin=new(6,5,6,5) };
        internal readonly TextBlock Name,Count=Label("",36,White),State=Label("",17,Muted);
        private readonly Brush color;
        private int number=-1;
        private bool lit;
        internal Lamp(string name,Brush color)
        {
            this.color=color;
            Name=Label(name,18,White);
            var stack=new StackPanel();
            stack.Children.Add(Name); stack.Children.Add(Count); stack.Children.Add(State);
            Box.Child=stack;
            Show(0,false);
        }
        internal void Show(int n,bool on)
        {
            if(n==number && lit==on) return;
            number=n; lit=on;
            Box.Background=on?color:Tile;
            Count.Text=n.ToString();
            Name.Foreground=Count.Foreground=on?Night:White;
            State.Foreground=on?Night:Muted;
            State.Text=on?"已触发":"累计次数";
        }
    }

    internal sealed class Meter
    {
        internal readonly StackPanel Root=new() { Margin=new(10,0,10,6) };
        private readonly TextBlock title=Label("",22,White);
        private readonly ProgressBar bar=new() { Minimum=0,Maximum=100,Height=14,
            Background=Tile,Foreground=Mint,BorderThickness=new(0),Margin=new(0,6,0,0) };
        private readonly string eye;
        internal Meter(string eye)
        {
            this.eye=eye;
            Root.Children.Add(title); Root.Children.Add(bar);
            Show(-1);
        }
        internal void Show(int n)
        {
            bar.Value=Math.Max(n,0);
            title.Text=eye+"　"+(n<0?"—":n.ToString());
        }
    }

    internal sealed class Board
    {
        internal readonly StackPanel Root=new() { Margin=new(18,14,18,16) };
        private static readonly Brush Blue=Ink(150,211,255);
        internal readonly Lamp Left=new("原版",Blue),Right=new("原版",Blue);
        internal readonly Lamp FastLeft=new("高灵敏度",Mint),FastRight=new("高灵敏度",Mint);
        private readonly Meter leftScore=new("左眼"),rightScore=new("右眼");
        internal readonly TextBlock Status=Label("闭眼对照　3 分钟",26,Mint);
        internal readonly TextBlock Hint=Label("点击开始即可自由体验，不用准备。",18,Muted);
        internal readonly TextBlock Footer=Label("切换窗口会停止，结束后可选择保留诊断统计",16,Muted);
        internal readonly Button Main,Other;
        private readonly EyeLights lights;
        internal Board(EyeLights lights)
        {
            this.lights=lights;
            Status.MinHeight=38;
            Root.Children.Add(Status);
            Root.Children.Add(Hint);
            Root.Children.Add(Label("闭眼分数  ·  0 到 100，越高表示闭得越紧",16,Muted));
            var pair=new System.Windows.Controls.Primitives.UniformGrid { Columns=2,Margin=new(0,6,0,6) };
            pair.Children.Add(leftScore.Root); pair.Children.Add(rightScore.Root);
            Root.Children.Add(pair);
            pair=new System.Windows.Controls.Primitives.UniformGrid { Columns=2,Margin=new(0,0,0,6) };
            pair.Children.Add(FastLeft.Box); pair.Children.Add(FastRight.Box);
            pair.Children.Add(Left.Box); pair.Children.Add(Right.Box);
            Root.Children.Add(pair);
            Root.Children.Add(Label("只亮灯和计数  ·  不发按键  ·  不录像",16,White));
            Root.Children.Add(Footer);
            var buttons=new System.Windows.Controls.Primitives.UniformGrid { Columns=2,Margin=new(0,10,0,0) };
            Button Add(string title,Brush color)
            {
                var button=new Button { Content=title,Background=color,Foreground=Night,BorderThickness=new(0),
                    FontSize=21,FontWeight=FontWeights.SemiBold,Height=62,Margin=new(6,0,6,0) };
                buttons.Children.Add(button);
                return button;
            }
            Main=Add("开始体验",Mint);
            Other=Add("关闭",Muted);
            Root.Children.Add(buttons);
        }
        internal void Refresh(long now,bool active)
        {
            var view=lights.SnapshotAt(now);
            leftScore.Show(active?view.ScoreL:-1);
            rightScore.Show(active?view.ScoreR:-1);
            Left.Show(view.L,active && view.Old==Side.Left);
            Right.Show(view.R,active && view.Old==Side.Right);
            FastLeft.Show(view.FastL,active && view.Fast==Side.Left);
            FastRight.Show(view.FastR,active && view.Fast==Side.Right);
            if(active) lights.Applied(view);
        }
    }

    internal static int Run(string work,Func<UnpromptedSession,CancellationToken,Task> observe)
    {
        var lights=new EyeLights();
        using var run=new UnpromptedRun(observe,lights:lights);
        var ui=new Board(lights);
        var area=SystemParameters.WorkArea;
        var window=new Window {
            Title="引力船坞 · 闭眼对照",Background=Night,FontFamily=new FontFamily("Microsoft YaHei UI"),
            Width=Math.Min(616,area.Width),MaxHeight=area.Height,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.CanMinimize,
            Content=new ScrollViewer { Content=ui.Root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }
        };
        var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(33) };
        var loop=new DispatcherFrame();
        long opened=Stopwatch.GetTimestamp(),finished=0;
        bool ready=false,standard=false,joined=false,keep=false;
        void Stop()
        {
            if(!run.Started || finished!=0 || run.Stopped) return;
            run.Stop();
            ui.Main.IsEnabled=ui.Other.IsEnabled=false;
            ui.Refresh(Stopwatch.GetTimestamp(),false);
            ui.Status.Text="正在关闭摄像头…";
        }
        ui.Main.Click+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            if(finished!=0 && ready)
            {
                keep=true;
                window.Close();
            }
            else if(!run.Started)
            {
                ui.Main.Content="清零显示"; ui.Main.IsEnabled=false;
                ui.Other.Content="停止体验"; ui.Other.Background=Red;
                ui.Status.Text="正在启动摄像头和识别模型";
                ui.Hint.Text="看到双眼后自动开始计时。";
                run.Start(now);
            }
            else if(ready && finished==0 && !run.Stopped)
            {
                lights.Reset(now);
                ui.Refresh(now,false);
            }
        };
        ui.Other.Click+=(_,_)=>{ if(!run.Started || finished!=0) window.Close(); else Stop(); };
        window.Deactivated+=(_,_)=>Stop();
        window.StateChanged+=(_,_)=>{ if(window.WindowState==WindowState.Minimized) Stop(); };
        window.Closing+=(_,_)=>{ timer.Stop(); Stop(); };
        window.Closed+=(_,_)=>loop.Continue=false;
        window.ContentRendered+=(_,_)=>Console.WriteLine("LIGHTS waiting for click");
        timer.Tick+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            if(!run.Started || finished!=0)
            {
                if(Stopwatch.GetElapsedTime(finished==0?opened:finished,now).TotalSeconds>=120) window.Close();
                return;
            }
            run.Tick(now);
            if(run.Drained)
            {
                finished=now;
                joined=true;
                try { run.Join(); }
                catch { window.Close(); throw; }
                var phase=run.Session.Status().Phase;
                ui.Refresh(now,false);
                ui.Status.Text=phase switch {
                    WatchPhase.Complete=>"体验结束",
                    WatchPhase.NoBaseline=>"自然眨眼参考不足",
                    WatchPhase.Lost=>"未能持续看到双眼",
                    WatchPhase.Stopped=>"体验已停止",
                    _=>"本次体验未完成" };
                ui.Hint.Text="摄像头已关闭";
                ui.Footer.Text=ready?"保留本场数字统计可帮助排查漏报，包含清零前的数据。":"本场没有可保留的结果。";
                if(!ready) ui.Main.Visibility=Visibility.Collapsed;
                ui.Main.IsEnabled=ready; ui.Main.Content="保留统计并关闭";
                ui.Other.Content=ready?"不保留并关闭":"关闭"; ui.Other.IsEnabled=true; ui.Other.Background=Muted;
                Console.WriteLine($"LIGHTS released end={phase}");
                return;
            }
            var (state,start,face)=run.Session.Status();
            bool tracking=face>=0 && Stopwatch.GetElapsedTime(face,now).TotalMilliseconds<250;
            bool measuring=(state is WatchPhase.Rest or WatchPhase.Reference or WatchPhase.Measuring) && !run.Stopped;
            ui.Refresh(now,measuring && tracking);
            if(run.Stopped || state is WatchPhase.Complete or WatchPhase.NoBaseline or WatchPhase.Lost or WatchPhase.Failed)
            {
                ui.Status.Text="正在关闭摄像头…";
                ui.Hint.Text="";
                ui.Main.IsEnabled=ui.Other.IsEnabled=false;
                return;
            }
            if(start<0) return;
            int sec=(int)Stopwatch.GetElapsedTime(start,now).TotalSeconds;
            if(measuring && !ready)
            {
                ready=true;
                ui.Main.IsEnabled=true;
                Console.WriteLine("LIGHTS ready immediate");
            }
            if(state==WatchPhase.Measuring && !standard)
            {
                standard=true;
                Console.WriteLine("LIGHTS ready Standard70");
            }
            int left=Math.Max(1,run.Session.Duration-sec);
            ui.Status.Text=!tracking?"正在等待双眼画面":$"自由体验　剩余 {left/60}:{left%60:00}";
            ui.Hint.Text="上排高灵敏度　·　下排原版"+(standard?" Standard70":"即时识别");
        };
        try
        {
            window.Show();
            timer.Start();
            Dispatcher.PushFrame(loop);
            if(run.Started && !joined) run.Join();
            if(keep)
            {
                using var stream=new FileStream(Path.Combine(work,"lights-summary.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using var writer=new StreamWriter(stream);
                writer.WriteLine(lights.Report());
                Console.WriteLine("LIGHTS retained");
            }
            Console.WriteLine($"LIGHTS started={run.Started} end={run.Session.Status().Phase}");
            Console.WriteLine("PASS lights closed");
            return 0;
        }
        finally { timer.Stop(); lights.Reset(Stopwatch.GetTimestamp()); }
    }
}
