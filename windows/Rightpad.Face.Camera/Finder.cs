using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Rightpad.Face.Camera;

internal static class Finder
{
    private static readonly Int32Rect Full = new(0,0,Frames.Width,Frames.Height);
    private static WriteableBitmap Bitmap() => new(Frames.Width,Frames.Height,96,96,PixelFormats.Bgr32,null);
    private static Image Picture(WriteableBitmap bitmap) => new() {
        Source=bitmap, Stretch=Stretch.Uniform, RenderTransformOrigin=new(.5,.5)
    };
    private static void Mirror(Image picture,bool mirror) =>
        picture.RenderTransform = new ScaleTransform(mirror ? -1 : 1,1);

    internal static void CheckPixels(byte[] data)
    {
        // Raw pattern is cyan-ish / orange-red above blue / red. Check
        // transport orientation before any display transform, then WPF output.
        static void CheckCorners(byte[] pixels, int w, int h, bool mirror)
        {
            void Check(int x, int y, byte b, byte g, byte r)
            {
                int i=(y*w+(mirror ? w-1-x : x))*4;
                if (pixels[i]!=b || pixels[i+1]!=g || pixels[i+2]!=r || pixels[i+3]!=255)
                    throw new System.IO.InvalidDataException($"corner {x},{y} mirror={mirror}");
            }
            Check(0,0,0,0,255);
            Check(w-1,0,255,0,0);
            Check(0,h-1,0,128,255);
            Check(w-1,h-1,255,128,0);
        }
        CheckCorners(data,Frames.Width,Frames.Height,false);
        var bitmap=Bitmap();
        bitmap.WritePixels(Full,data,Frames.Width*4,0);
        var picture=Picture(bitmap);
        var container=new Grid();
        container.Children.Add(picture);
        foreach(bool mirror in new[]{false,true,false})
        {
            Mirror(picture,mirror);
            container.Measure(new Size(640,360));
            container.Arrange(new Rect(0,0,640,360));
            container.UpdateLayout();
            var offscreen=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
            offscreen.Render(container);
            var bytes=new byte[640*360*4];
            offscreen.CopyPixels(bytes,640*4,0);
            CheckCorners(bytes,640,360,mirror);
            CheckCorners(data,Frames.Width,Frames.Height,false);
        }
    }

    // Leave room for first frame and shutdown before TinyVideo's 60 s limit.
    internal const int AlignSeconds=45;
    public static void Show(Func<Frames,CancellationToken,Task> start,bool align=false)
    {
        var frames=new Frames(raw:align);
        var rotation=align?new VideoRotation(Frames.Width,Frames.Height):null;
        int angle=0;
        int? selected=null;
        Button? confirm=null;
        var data=new byte[Frames.Bytes];
        var bitmap=Bitmap();
        var picture=Picture(bitmap);
        using var stop = new CancellationTokenSource();
        var area=SystemParameters.WorkArea;
        double w=Math.Min(900,Math.Min(area.Width*.68,(area.Height-180)*16/9));
        var ink=new SolidColorBrush(Color.FromRgb(225,238,255));
        var window=new Window {
            Title=align?"rightpad · Tiny 3 方向校正":"rightpad   ·   Tiny 3 取景",ShowActivated=align,Topmost=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=area.Right-w-24,Top=area.Top+24,
            Width=w,Height=w*9/16+(align?298:174),MinWidth=520,MinHeight=416,
            Background=new SolidColorBrush(Color.FromRgb(14,24,39)),Foreground=ink,
            FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=17,ResizeMode=ResizeMode.CanMinimize
        };
        var root=new DockPanel { Margin=new Thickness(16,10,16,14) };
        var title=new TextBlock { Text="OBSBOT Tiny 3    ·    仅取景    ·    不识别、不录像、不发按键",
            Foreground=ink,Margin=new Thickness(0,0,0,10) };
        DockPanel.SetDock(title,Dock.Top); root.Children.Add(title);
        var row=new DockPanel { Margin=new Thickness(0,12,0,0) };
        Button ActionButton(string label, Color color) => new() { Content=label, Width=140,Height=54,
            Background=new SolidColorBrush(color), Foreground=Brushes.White, BorderThickness=new Thickness(0),
            FontSize=18, Margin=new Thickness(10,0,0,0) };
        var close=ActionButton("立即关闭",Color.FromRgb(164,49,65));
        var flip=ActionButton("镜像显示",Color.FromRgb(38,84,127));
        DockPanel.SetDock(close,Dock.Right); row.Children.Add(close);
        DockPanel.SetDock(flip,Dock.Right); row.Children.Add(flip);
        var status=new TextBlock { Text="正在打开相机…",Foreground=ink,VerticalAlignment=VerticalAlignment.Center,
            TextWrapping=TextWrapping.Wrap };
        row.Children.Add(status);
        DockPanel.SetDock(row,Dock.Bottom); root.Children.Add(row);
        if(align)
        {
            var controls=new System.Windows.Controls.Primitives.UniformGrid { Columns=4,Rows=2 };
            void Change(int next)
            {
                angle=VideoRotation.Normalize(next);
                confirm!.IsEnabled=false;
            }
            Button Add(string text,Action action,bool primary=false)
            {
                var b=ActionButton(text,primary?Color.FromRgb(13,115,92):Color.FromRgb(38,84,127));
                b.Width=double.NaN;
                b.Margin=new Thickness(3);
                b.Click+=(_,_)=>action();
                controls.Children.Add(b);
                return b;
            }
            Add("逆时针 5°",()=>Change(angle-5));
            Add("逆时针 1°",()=>Change(angle-1));
            Add("顺时针 1°",()=>Change(angle+1));
            Add("顺时针 5°",()=>Change(angle+5));
            Add("原始方向",()=>Change(0));
            Add($"顺时针 {VideoRotation.NearClockwise}°",()=>Change(VideoRotation.NearClockwise));
            Add("转半圈",()=>Change(angle+180));
            confirm=Add("确认方向",()=>{ selected=angle; window.Close(); },true);
            confirm.IsEnabled=false;
            DockPanel.SetDock(controls,Dock.Bottom);
            root.Children.Add(controls);
        }
        root.Children.Add(new Border { Background=Brushes.Black,Child=picture });
        window.Content=root;
        var pulse=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromMilliseconds(15) };
        Task? worker=null;
        long first=0,last=0;
        int drawn=0;
        bool mirror=false, blank=true;
        void Clear()
        {
            if(confirm!=null) confirm.IsEnabled=false;
            rotation?.Clear();
            Array.Clear(data);
            bitmap.WritePixels(Full,data,Frames.Width*4,0);
            blank=true;
        }
        flip.Click+=(_,_) =>
        {
            mirror=!mirror;
            if(confirm!=null) confirm.IsEnabled=false;
            Mirror(picture,mirror);
            flip.Content=mirror ? "取消镜像" : "镜像显示";
        };
        close.Click+=(_,_) => window.Close();
        window.Closing+=(_,_) =>
        {
            pulse.Stop();
            if (worker?.IsCompleted!=true) stop.Cancel();
            frames.Close();
            Clear();
        };
        pulse.Tick+=(_,_) =>
        {
            if (worker?.IsCompleted==true) { window.Close(); return; }
            if (window.WindowState==WindowState.Minimized)
            {
                if (!blank) Clear();
                return;
            }
            if (frames.Copy(data,out long at) && Stopwatch.GetElapsedTime(at).TotalMilliseconds<250)
            {
                if (first==0) first=at;
                var pixels=rotation?.Apply(data,angle)??data;
                bitmap.WritePixels(Full,pixels,Frames.Width*4,0);
                if(confirm!=null) confirm.IsEnabled=!mirror;
                last=at;
                drawn++;
                blank=false;
                var left=Math.Max(0,(align?AlignSeconds:35)-(int)Stopwatch.GetElapsedTime(first).TotalSeconds);
                var turn=align ? (angle==0?"原始方向":angle>0?$"顺时针 {angle}°":$"逆时针 {-angle}°") : "旋转 180°";
                status.Text=$"1280 × 720   ·   {turn}{(mirror?"＋镜像":"")}   ·   {left} 秒后关闭";
            }
            else if (!blank && Stopwatch.GetElapsedTime(last).TotalMilliseconds>=250)
            {
                Clear();
                status.Text="正在等待新画面…";
            }
        };
        window.ContentRendered+=(_,_) =>
        {
            if (worker!=null || stop.IsCancellationRequested) return;
            worker=start(frames,stop.Token);
            pulse.Start();
        };
        var loop=new DispatcherFrame();
        window.Closed+=(_,_) => loop.Continue=false;
        window.Show();
        Dispatcher.PushFrame(loop);
        worker?.GetAwaiter().GetResult();
        Console.WriteLine($"VIEW drawn={drawn} earlyClose={stop.IsCancellationRequested}");
        if (!stop.IsCancellationRequested && drawn==0) throw new System.IO.InvalidDataException("no visible frame");
        if(selected is int value) Console.WriteLine($"ORIENTATION clockwise={value} mirror=False");
    }
}
