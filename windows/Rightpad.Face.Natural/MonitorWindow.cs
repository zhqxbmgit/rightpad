using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Camera;

namespace Rightpad.Face.Natural;

internal static class MonitorWindow
{
    public static bool Run(Func<DisplaySlot,CancellationToken,Task> start,bool optics=false,
        string? trial=null,int seconds=10,bool pattern=false)
    {
        int height=trial==null ? Frames.Height : 360;
        int width=height*16/9;
        var slot=new DisplaySlot(height);
        var data=new byte[width*height*4];
        var rect=new Int32Rect(0,0,width,height);
        var bitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Bgr32,null);
        using var stop=new CancellationTokenSource();
        var area=SystemParameters.WorkArea;
        double w=Math.Min(848,Math.Min(area.Width*.68,(area.Height-258)*16/9));
        w=Math.Max(Math.Min(530,area.Width-40),w);
        var ink=new SolidColorBrush(Color.FromRgb(221,235,250));
        var accent=new SolidColorBrush(Color.FromRgb(111,226,194));
        var window=new Window {
            Title="rightpad    ·    自然状态观察",ShowActivated=false,Topmost=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=area.Right-w-20,Top=area.Top+18,
            Width=w,Height=Math.Min(area.Height-36,w*9/16+210),
            Background=new SolidColorBrush(Color.FromRgb(14,24,39)),
            ShowInTaskbar=!pattern,Opacity=pattern ? 0 : 1,IsHitTestVisible=!pattern,
            FontFamily=new FontFamily("Microsoft YaHei UI"),ResizeMode=ResizeMode.CanMinimize
        };
        var root=new DockPanel { Margin=new Thickness(16,10,16,14) };
        TextBlock Line(string text, int size) => new() {Text=text,Foreground=ink,FontSize=size,
            TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center };
        var title=Line("自然观察    ·    不发按键，不录像    ·    保持平时姿势即可",17);
        title.Margin=new Thickness(0,0,0,10);
        DockPanel.SetDock(title,Dock.Top); root.Children.Add(title);
        var footer=new StackPanel { Margin=new Thickness(0,8,0,0) };
        var upper=Line("左眼 —      右眼 —      双眉 —",19);
        var jaw=Line("下巴左 —      下巴右 —    ·    面罩下读数待验证",16);
        if (optics)
        {
            window.Title="rightpad    ·    成像质量观察";
            title.Text="成像质量观察    ·    不调相机、不发按键、不录像";
            upper.Text="自然看屏幕即可，无需做动作";
            jaw.Text="正在测量眼部细节和画面边距";
            if (trial!=null)
            {
                title.Text=trial+"    ·    不发按键，不录像";
                jaw.Text="点击立即停止可结束本轮全部剩余观察";
            }
        }
        upper.Foreground=accent;
        footer.Children.Add(upper); footer.Children.Add(jaw);
        var actions=new DockPanel { Margin=new Thickness(0,8,0,0) };
        var close=new Button { Content="立即停止",FontSize=19,Width=150,Height=54,
            Background=new SolidColorBrush(Color.FromRgb(157,47,62)), Foreground=Brushes.White,
            BorderThickness=new Thickness(0) };
        DockPanel.SetDock(close,Dock.Right); actions.Children.Add(close);
        var status=Line("正在加载本机模型…",16);
        actions.Children.Add(status);
        footer.Children.Add(actions);
        DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
        root.Children.Add(new Border {Background=Brushes.Black,
            Child=new Image {Source=bitmap,Stretch=Stretch.Uniform}});
        window.Content=root;
        var pulse=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromMilliseconds(15) };
        Task? worker=null;
        int drawn=0;
        long first=0,last=0;
        void Clear()
        {
            Array.Clear(data);
            bitmap.WritePixels(rect,data,width*4,0);
            last=0;
            if(!optics)
            {
                upper.Text="左眼 —      右眼 —      双眉 —";
                jaw.Text="下巴左 —      下巴右 —    ·    面罩下读数待验证";
            }
            status.Text="等待新画面…";
        }
        pulse.Tick+=(_,_) =>
        {
            if (worker?.IsCompleted==true) { window.Close(); return; }
            if (window.WindowState==WindowState.Minimized)
            {
                if (last!=0) Clear();
                return;
            }
            var reading=slot.Take(data);
            if (reading==null)
            {
                if (last!=0 && Stopwatch.GetElapsedTime(last).TotalMilliseconds>=250) Clear();
                return;
            }
            bitmap.WritePixels(rect,data,width*4,0);
            last=reading.At;
            if (first==0) first=last;
            drawn++;
            string Score(int i) => reading.Values[i]<0 ? "—" : reading.Values[i].ToString("F1");
            if(!optics)
            {
                upper.Text=$"左眼 {Score(0)}      右眼 {Score(1)}      双眉 {Score(2)}";
                jaw.Text=$"下巴左 {Score(3)}      下巴右 {Score(4)}    ·    面罩下读数待验证";
            }
            int left=Math.Max(0,(trial!=null ? seconds : optics ? Optics.Seconds : 35)-(int)Stopwatch.GetElapsedTime(first).TotalSeconds);
            status.Text=(reading.Found ? "检测到面部" : "暂未检测到面部")+$"    ·    {left} 秒后结束";
        };
        close.Click+=(_,_)=>window.Close();
        window.Closing+=(_,_)=>{
            pulse.Stop();
            if (worker?.IsCompleted!=true) stop.Cancel();
            slot.Clear(); Clear();
        };
        window.ContentRendered+=(_,_)=>{
            if (worker!=null || stop.IsCancellationRequested) return;
            worker=start(slot,stop.Token);
            pulse.Start();
        };
        var loop=new DispatcherFrame();
        window.Closed+=(_,_)=>loop.Continue=false;
        try
        {
            window.Show();
            Dispatcher.PushFrame(loop);
        }
        catch
        {
            pulse.Stop();
            stop.Cancel();
            worker?.GetAwaiter().GetResult();
            throw;
        }
        worker?.GetAwaiter().GetResult();
        Console.WriteLine($"VIEW drawn={drawn} earlyClose={stop.IsCancellationRequested}");
        if (stop.IsCancellationRequested) return false;
        if (drawn==0) throw new InvalidDataException("no preview updates");
        return true;
    }
}
