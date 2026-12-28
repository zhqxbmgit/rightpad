using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Natural;
using static Rightpad.Face.Imaging.ImagingRun;

namespace Rightpad.Face.Imaging;

internal partial class ImagingWindow : Window
{
    private sealed class Pane
    {
        internal readonly byte[] Bytes=new byte[TailEyeFeed.Length];
        private readonly WriteableBitmap bitmap=new(TailEyeFeed.W,TailEyeFeed.H,96,96,PixelFormats.Bgr32,null);
        internal readonly Image Photo=new() { Width=360,Height=198,Stretch=Stretch.Uniform };
        private readonly TextBlock light=new() { FontSize=25,HorizontalAlignment=HorizontalAlignment.Right };
        private readonly TextBlock detail=new() { FontSize=19,HorizontalAlignment=HorizontalAlignment.Center };
        internal Pane(ImagingWindow w,string name,string color)
        {
            var header=new Grid { Margin=new Thickness(0,0,0,6) };
            header.Children.Add(new TextBlock { Text=name,Foreground=(Brush)w.FindResource(color),
                FontSize=25,FontWeight=FontWeights.SemiBold });
            header.Children.Add(light);
            var body=new StackPanel();
            body.Children.Add(header);
            body.Children.Add(new Border { Background=(Brush)w.FindResource("Ink"),Child=Photo });
            body.Children.Add(detail);
            detail.Margin=new Thickness(0,12,0,0);
            w.Eyes.Children.Add(new Border { Margin=new Thickness(9,0,9,0),CornerRadius=new CornerRadius(16),
                Background=(Brush)w.FindResource("Pane"),Child=body,Padding=new Thickness(20,14,20,12) });
            Draw(null);
        }
        internal void Draw(Detail? metric)
        {
            if(metric==null) Array.Clear(Bytes);
            bitmap.WritePixels(new Int32Rect(0,0,TailEyeFeed.W,TailEyeFeed.H),Bytes,TailEyeFeed.W*4,0);
            Array.Clear(Bytes);
            Photo.Source=metric.HasValue?bitmap:null;
            light.Text=metric is {} d ? $"亮度  {d.Light:F0}" : "等待定位";
            detail.Text=metric is {} v ? $"对比度 {v.Contrast:F1}     边缘 {v.Edge:F1}     黑位占比 {v.Black:F1}%" : "没有新画面";
        }
    }

    private readonly Pane left,right;
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(40) };
    private readonly bool fixture;
    private readonly Func<long> clock;
    private readonly ImagingRun run=new();
    private PatternSource? source;
    private long begin,last,displayed,shown;
    private int group;
    private bool finished,details;
    private Result[] rows=[];
    internal bool Cleared=>source==null && rows.Length==0 && NoImages && Numbers.Children.Count==0;
    internal bool NoImages=>left.Photo.Source==null && right.Photo.Source==null;
    internal bool OnlyLeft=>left.Photo.Source!=null && right.Photo.Source==null;
    internal IReadOnlyList<Result> Rows=>rows;

    internal ImagingWindow(Func<long>? ticks=null)
    {
        InitializeComponent();
        fixture=ticks!=null;
        clock=ticks??Stopwatch.GetTimestamp;
        left=new(this,"左眼","Mint");
        right=new(this,"右眼","Sky");
        timer.Tick+=(_,_)=>Tick();
        Deactivated+=(_,_)=>Lost();
        StateChanged+=(_,_)=>{ if(WindowState==WindowState.Minimized) Lost(); };
        Closing+=(_,_)=>Clean();
        if(!fixture) ContentRendered+=(_,_)=>{ shown=clock(); timer.Start(); };
    }

    private void Proceed(object sender,RoutedEventArgs args)
    {
        if(finished || (!fixture && !IsActive)) return;
        if(rows.Length>0) { details=!details; Table(); return; }
        if(source!=null) { Halt(); return; }
        try
        {
            Home.Visibility=Visibility.Collapsed;
            Live.Visibility=Visibility.Visible;
            Cancel.Content="关闭";
            Go.Content="停止并清空";
            source=new PatternSource();
            begin=last=clock();
            run.Begin(PatternSource.Order[0],begin);
            Tick();
        }
        catch { Halt(); }
    }

    private void Dismiss(object sender,RoutedEventArgs args)=>Close();
    internal void Lost()
    {
        if(source!=null || rows.Length>0) Halt();
    }

    private void Wipe()
    {
        displayed=0;
        left.Draw(null); right.Draw(null);
        Difference.Text="等待同一帧的双眼";
    }

    internal void Tick()
    {
        if(finished) return;
        long now=clock();
        if(source==null)
        {
            if(!fixture && shown>0 && now-shown>=T(300000)) Close();
            return;
        }
        if(now<last || now-last>T(250) || !fixture && (!IsActive || WindowState==WindowState.Minimized))
        {
            Halt();
            return;
        }
        last=now;
        try
        {
            if(now-begin>=T(PeriodMs))
            {
                run.FinishGroup(now);
                Wipe();
                if(++group==PatternSource.Order.Length)
                {
                    source.Dispose(); source=null;
                    rows=run.Release(true);
                    if(rows.Length!=group) { Halt(); return; }
                    shown=now;
                    Live.Visibility=Visibility.Collapsed;
                    Report.Visibility=Visibility.Visible;
                    Cancel.Content="清空并关闭";
                    Table();
                    return;
                }
                begin=now;
                run.Begin(PatternSource.Order[group],begin);
            }
            int elapsed=(int)((now-begin)*1000/Stopwatch.Frequency);
            var label=PatternSource.Order[group];
            Stage.Text=$"{group+1} / {PatternSource.Order.Length}    {label.Caption()}";
            TimerText.Text=elapsed<SettleMs ? "等待稳定   ·   暂不计入" :
                $"正在对照   ·   本组还剩 {(PeriodMs-elapsed+999)/1000} 秒";
            Progress.Width=1052d*(group+elapsed/(double)PeriodMs)/PatternSource.Order.Length;
            int missing=label==Exposure.PatternLoss && elapsed is >=1600 and <3600 ? 2 : 0;
            source.Send(run,label,elapsed,now,missing);
            Refresh(now);
        }
        catch { Halt(); }
    }

    internal void Refresh(long now)
    {
        Pair frame=run.Take(now,left.Bytes,right.Bytes);
        if(frame.At==0)
        {
            if(displayed!=0 && (now<displayed || now-displayed>=T(150))) Wipe();
            return;
        }
        displayed=frame.At;
        left.Draw(frame.Left); right.Draw(frame.Right);
        if(frame.Left is {} a && frame.Right is {} b)
        {
            double d=Math.Round(a.Light)-Math.Round(b.Light);
            Difference.Text=d==0 ? "双眼亮度接近" :
                $"{(d>0?"右眼":"左眼")}较暗    ·    相差 {Math.Abs(d):F0} 级";
        }
        else Difference.Text="等待同一帧的双眼";
    }

    private void Table()
    {
        Numbers.Children.Clear();
        Numbers.ColumnDefinitions.Clear();
        Numbers.RowDefinitions.Clear();
        Sheet.Text=details?"细节与暗部":"亮度与定位";
        Go.Content=details?"查看亮度与定位":"查看细节与暗部";
        Footnote.Text=details
            ? "边缘越强，轮廓通常越明显，噪声也会抬高它。高频残差受纹理和降噪影响，不能单独代表噪点。\n黑位和白位是接近纯黑、纯白的像素占比。数据只来自生成图案，不能替相机选参数。"
            : "亮度差按同一帧计算，超过一半的有效画面偏向同一侧时标出暗侧。波动看亮度起伏的幅度。\n覆盖只计双眼连续定位的时间。低于 70% 或不足 20 对时不比较。这里的数字均来自生成图案。";
        string[] labels=details ? ["构造画面","对比度","边缘强度","高频残差","黑位 %","白位 %"] :
            ["构造画面","亮度","亮度差","波动","覆盖","最长间隔"];
        int[] widths=details ? [173,166,194,175,172,172] : [172,190,166,181,133,210];
        foreach(int width in widths) Numbers.ColumnDefinitions.Add(new() { Width=new GridLength(width) });
        void Row(int row,string[] values,bool valid)
        {
            Numbers.RowDefinitions.Add(new() { Height=new GridLength(55) });
            var stripe=new Border { Background=row%2==0 ? Brushes.Transparent : (Brush)FindResource("Pane"),
                CornerRadius=new CornerRadius(10) };
            Grid.SetRow(stripe,row); Grid.SetColumnSpan(stripe,widths.Length);
            Numbers.Children.Add(stripe);
            for(int i=0;i<values.Length;i++)
            {
                var t=new TextBlock { Text=values[i],FontSize=row==0?19:21,HorizontalAlignment=HorizontalAlignment.Center,
                    Foreground=row==0?(Brush)FindResource("Muted"):!valid?(Brush)FindResource("Amber"):
                        i==0?(Brush)FindResource("Mint"):Brushes.White };
                Grid.SetRow(t,row);Grid.SetColumn(t,i);
                Numbers.Children.Add(t);
            }
        }
        Row(0,labels,true);
        int index=0;
        foreach(var s in rows)
        {
            string name=s.Label.Caption();
            string direction=s.Direction switch { -1=>"左暗 ",1=>"右暗 ", _=>"" };
            string[] cells;
            string coverage=$"{s.Coverage}%",gap=$"{s.LongestMs} ms";
            if(s.Left is {} l && s.Right is {} r)
            {
                string D(Func<Detail,double> f)=>$"{f(l.Value):F1} / {f(r.Value):F1}";
                cells=details?[name,D(v=>v.Contrast),D(v=>v.Edge),D(v=>v.Residual),D(v=>v.Black),D(v=>v.White)]:
                    [name,$"{l.Value.Light:F1} / {r.Value.Light:F1}",$"{direction}{s.Difference:F1}",$"{l.Swing:F1} / {r.Swing:F1}",coverage,gap];
            }
            else cells=[name,"测量不足","—","—",details?"—":coverage,details?"—":gap];
            Row(++index,cells,s.Comparable);
        }
    }

    private void Clean()
    {
        finished=true;
        timer.Stop();
        source?.Dispose();source=null;
        run.Dispose();
        Wipe();
        Numbers.Children.Clear();
        Array.Clear(rows); rows=[];
    }

    private void Halt()
    {
        Clean();
        Live.Visibility=Report.Visibility=Visibility.Collapsed;
        Home.Visibility=Visibility.Visible;
        Headline.Text="演示已结束";
        Intro.Text="本次画面与数字均已清空。";
        Go.Visibility=Visibility.Collapsed;
        Cancel.Content="关闭";
    }
}
