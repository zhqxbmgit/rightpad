using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Camera;

namespace Rightpad.Face.Natural;

internal static class EyeWindow
{
    private static SolidColorBrush Paint(byte r,byte g,byte b) => new(Color.FromRgb(r,g,b));
    internal sealed class Panel
    {
        internal readonly DockPanel Root = new() { Margin=new Thickness(24,18,24,20) };
        internal readonly Button Begin, Stop;
        internal readonly TextBlock Step, Main, Help, Counter, Readout;
        internal readonly WriteableBitmap Bitmap;
        private readonly Brush mint=Paint(109,234,204), white=Paint(235,242,255);
        internal Panel(bool motion=false)
        {
            Bitmap=new(motion ? 640 : Frames.Width,motion ? 360 : Frames.Height,96,96,PixelFormats.Bgr32,null);
            TextBlock Text(double size,Brush color,string value) => new() {
                FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=size,Foreground=color,
                Text=value,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center
            };
            Button Action(string caption,Brush bg,Brush fg) => new() {
                Content=caption,FontSize=21,FontWeight=FontWeights.SemiBold,Width=160,Height=58,
                FontFamily=new FontFamily("Microsoft YaHei UI"),Background=bg,Foreground=fg,
                BorderThickness=new Thickness(0),Margin=new Thickness(12,0,0,0)
            };
            var header=new DockPanel();
            Counter=Text(25,mint,"约 50 秒");
            DockPanel.SetDock(Counter,Dock.Right);
            header.Children.Add(Counter);
            Step=Text(19,Paint(166,197,232),"双眼观察    ·    不录像，不发按键");
            header.Children.Add(Step);
            var prompts=new StackPanel();
            prompts.Children.Add(header);
            Main=Text(38,white,"自然眨眼，再分别闭左眼和右眼");
            Main.FontWeight=FontWeights.Bold;
            Main.Margin=new Thickness(0,10,0,4);
            Help=Text(20,white,"按你自己的左右。每侧两次，闭一下就松开，不用使劲。");
            if(motion)
            {
                Step.Text="双眼观察  60 FPS    ·    不录像，不发按键";
                Help.Text="按自己的左右。每侧两次，另一眼自然跟着眯就好。";
            }
            Help.Margin=new Thickness(0,0,0,12);
            prompts.Children.Add(Main); prompts.Children.Add(Help);
            DockPanel.SetDock(prompts,Dock.Top); Root.Children.Add(prompts);

            var row=new DockPanel { Margin=new Thickness(0,14,0,0) };
            Stop=Action("取消",Paint(153,46,65),Brushes.White);
            Begin=Action("开始观察",mint,Paint(12,32,47));
            DockPanel.SetDock(Stop,Dock.Right); row.Children.Add(Stop);
            DockPanel.SetDock(Begin,Dock.Right); row.Children.Add(Begin);
            Readout=Text(18,white,"准备好再开始");
            row.Children.Add(Readout);
            DockPanel.SetDock(row,Dock.Bottom); Root.Children.Add(row);
            var image=new Image { Source=Bitmap,Stretch=Stretch.Uniform };
            Root.Children.Add(new Border { Background=Paint(7,14,25), Child=image, CornerRadius=new CornerRadius(10) });
        }
        internal void Loading()
        {
            Begin.Visibility=Visibility.Collapsed;
            Stop.Content="立即停止";
            Main.Text="正在准备画面";
            Help.Text="保持平时的姿势。累了可以随时停止。";
            Readout.Text="等待双眼读数…";
            Counter.Text="";
        }
        internal void Insufficient(bool preparation=false)
        {
            Step.Text="观察已提前结束";
            Main.Text=preparation ? "双眼准备读数不足" : "自然眨眼参考不足";
            Help.Text="这次无需做单眼动作。保持放松，窗口会自动关闭。";
            Counter.Text="";
            Readout.Text="已停止观察";
            Stop.Content="关闭";
        }
        internal void Prompt(Cue cue)
        {
            Step.Text=cue.Label;
            Main.Text=cue.Instruction;
            Main.Foreground=cue.Sample==null ? white : mint;
            Help.Text=cue.Help;
            Counter.Text=cue.Seconds+" 秒";
        }
    }

    internal static void Test(bool motion=false,bool joint=false)
    {
        foreach (var size in new[]{new Size(600,416),new Size(800,530)})
        {
            var panel=new Panel(motion);
            int stride=panel.Bitmap.PixelWidth*4;
            panel.Bitmap.WritePixels(new Int32Rect(0,0,panel.Bitmap.PixelWidth,panel.Bitmap.PixelHeight),
                new byte[stride*panel.Bitmap.PixelHeight],stride,0);
            void Check()
            {
                panel.Root.Measure(size);
                panel.Root.Arrange(new Rect(size));
                panel.Root.UpdateLayout();
                var btn=panel.Stop;
                var corner=btn.TranslatePoint(new Point(btn.ActualWidth,btn.ActualHeight),panel.Root);
                if (corner.X>size.Width || corner.Y>size.Height || btn.ActualWidth<150 ||
                    btn.ActualHeight<54 || panel.Main.ActualHeight<40 || panel.Help.ActualHeight<20 ||
                    panel.Root.Children[^1].RenderSize.Height<55)
                    throw new InvalidDataException("guide layout");
            }
            Check();
            panel.Loading();
            foreach(var cue in new EyeStudy(motion,joint).Cues) { panel.Prompt(cue); Check(); }
            if(joint) { panel.Insufficient(); Check(); panel.Insufficient(true); Check(); }
        }
        Console.WriteLine("PASS guide start, all cues and stop layout at two sizes");
    }

    internal static bool Run(Func<DisplaySlot,EyeStudy,CancellationToken,Task> start,bool motion=false,bool joint=false,bool compareMethods=false,
        bool continuous=false)
    {
        var area=SystemParameters.WorkArea;
        double w=Math.Min(842,area.Width-36), h=Math.Min(592,area.Height-44);
        var panel=new Panel(motion);
        var window=new Window {
            Title="rightpad    ·    双眼观察", ShowActivated=false, Topmost=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=area.Right-w-18,Top=area.Top+18,
            Background=Paint(14,24,39),Width=w,Height=h,
            ResizeMode=ResizeMode.CanMinimize,Content=panel.Root
        };
        var study=new EyeStudy(motion,joint,compareMethods,continuous:continuous);
        int height=panel.Bitmap.PixelHeight,width=panel.Bitmap.PixelWidth;
        var slot=new DisplaySlot(height);
        var pixels=new byte[width*height*4];
        var rect=new Int32Rect(0,0,width,height);
        var loop=new DispatcherFrame();
        using var stop=new CancellationTokenSource();
        Task? worker=null;
        var timer=new DispatcherTimer(DispatcherPriority.Normal){ Interval=TimeSpan.FromMilliseconds(20) };
        long since=Stopwatch.GetTimestamp(), last=0, lastPair=0, previousTick=0;
        int index=-1, drawn=0;
        bool complete=false,insufficient=false;
        string reason="user";
        void End(string why) { reason=why; window.Close(); }
        void Clear()
        {
            last=0;
            Array.Clear(pixels);
            panel.Bitmap.WritePixels(rect,pixels,width*4,0);
            panel.Readout.Text="等待读数…";
        }
        panel.Begin.Click+=(_,_)=>{
            if(worker!=null || stop.IsCancellationRequested) return;
            panel.Loading();
            since=Stopwatch.GetTimestamp();
            worker=start(slot,study,stop.Token);
        };
        panel.Stop.Click+=(_,_)=>End("button");
        window.StateChanged+=(_,_)=>{
            if(window.WindowState==WindowState.Minimized && worker!=null) End("minimized");
        };
        window.Deactivated+=(_,_)=>{ if (worker!=null && !stop.IsCancellationRequested) End("focus"); };
        timer.Tick+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            double elapsed=Stopwatch.GetElapsedTime(since,now).TotalSeconds;
            if(insufficient)
            {
                if(elapsed>=4) End("reference-insufficient");
                return;
            }
            if(worker==null)
            {
                if(elapsed>=120) End("idle");
                return;
            }
            if(worker.IsCompleted) { End("worker"); return; }
            if(index>=0 && Stopwatch.GetElapsedTime(previousTick,now).TotalMilliseconds>500)
            {
                End("ui-delay"); return;
            }
            previousTick=now;
            var reading=slot.Take(pixels);
            if(reading!=null)
            {
                last=reading.At;
                panel.Bitmap.WritePixels(rect,pixels,width*4,0);
                drawn++;
                if(EyeStudy.Pair(reading) && Stopwatch.GetElapsedTime(last).TotalMilliseconds<=100)
                {
                    lastPair=last;
                    panel.Readout.Text=$"左眼  {reading.Values[0]:F0}        右眼  {reading.Values[1]:F0}";
                }
                else panel.Readout.Text="等待读数…";
            }
            else if(last!=0 && Stopwatch.GetElapsedTime(last).TotalMilliseconds>=250) Clear();

            if (index<0 && lastPair==0)
            {
                if (elapsed>=(motion ? 12 : 7)) End("no-pair");
                return;
            }
            if (Stopwatch.GetElapsedTime(lastPair).TotalMilliseconds>=1500) { End("lost"); return; }
            if(index<0 || elapsed>=study.Cues[index].Seconds)
            {
                if (++index==study.Cues.Length)
                {
                    complete=true;
                    End("finished"); return;
                }
                since=Stopwatch.GetTimestamp();
                if(!study.Announce(index,since))
                {
                    insufficient=true;
                    stop.Cancel();
                    slot.Clear();
                    Clear();
                    panel.Insufficient(continuous && index==1);
                    return;
                }
                panel.Prompt(study.Cues[index]);
            }
            else panel.Counter.Text=(int)Math.Ceiling(study.Cues[index].Seconds-elapsed)+" 秒";
        };
        window.Closing+=(_,_)=>{
            timer.Stop();
            stop.Cancel();
            slot.Clear(); Clear();
        };
        window.Closed+=(_,_)=>loop.Continue=false;
        window.Show();
        timer.Start();
        Dispatcher.PushFrame(loop);
        try { worker?.GetAwaiter().GetResult(); }
        finally
        {
            slot.Clear();
            Console.WriteLine($"EYE_VIEW started={worker!=null} drawn={drawn} end={reason}");
            study.Report(complete && worker?.IsCompletedSuccessfully==true);
        }
        return complete;
    }
}
