using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.Face.Natural;

// The direct viewer never makes decisions. Only the separate comparison
// entry point attaches a consumer of the unmodified scores.
internal sealed class OfficialScores(SimpleComparison? comparison=null)
{
    private readonly object gate=new();
    private long reset=-1;
    private Reading? latest;
    private double peakLeft=-1,peakRight=-1;

    internal void Publish(Reading reading,long received,bool gap)
    {
        comparison?.Observe(reading,received,gap);
        lock(gate)
        {
            latest=reading.Found ? reading : null;
            if(latest==null || reading.At<=reset) return;
            peakLeft=Math.Max(peakLeft,reading.Values[0]);
            peakRight=Math.Max(peakRight,reading.Values[1]);
        }
    }

    private void ClearPeaks(long now)
    {
        lock(gate) { reset=now; peakLeft=peakRight=-1; }
    }

    private (double Left,double Right,double MaxLeft,double MaxRight) View(long now)
    {
        lock(gate)
        {
            var values=latest!=null && Stopwatch.GetElapsedTime(latest.At,now).TotalMilliseconds<250
                ? latest.Values : null;
            return (values?[0]??-1,values?[1]??-1,peakLeft,peakRight);
        }
    }

    private static readonly Brush Mint=new SolidColorBrush(Color.FromRgb(104,237,207)),
        Sky=new SolidColorBrush(Color.FromRgb(142,202,255)),Night=new SolidColorBrush(Color.FromRgb(13,25,43)),
        Faint=new SolidColorBrush(Color.FromRgb(189,209,232));
    private static TextBlock Text(string caption,int size,Brush brush)=>new() {
        Text=caption,FontSize=size,Foreground=brush,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap };

    private sealed class Meter
    {
        internal readonly Border Card=new() { Padding=new(15),Margin=new(6,0,6,0),
            Background=new SolidColorBrush(Color.FromRgb(29,49,74)),CornerRadius=new(16) };
        private readonly TextBlock number=Text("—",46,Brushes.White),peak=Text("最高值　—",18,Faint);
        private readonly Border bar=new() { Height=18,HorizontalAlignment=HorizontalAlignment.Stretch,
            RenderTransformOrigin=new(0,.5),RenderTransform=new ScaleTransform(0,1) };
        internal Meter(string side,string field,Brush color)
        {
            var column=new StackPanel();
            column.Children.Add(Text(side,25,color));
            column.Children.Add(Text(field,16,Faint));
            number.FontFamily=new FontFamily("Consolas");
            number.Margin=new(0,10,0,8);
            column.Children.Add(number);
            bar.Background=color;
            column.Children.Add(new Border { Background=Night,Child=bar,Margin=new(0,0,0,12) });
            column.Children.Add(peak);
            Card.Child=column;
        }
        internal void Show(double score,double max)
        {
            static string Format(double value)=>value<0?"—":value.ToString("F4",System.Globalization.CultureInfo.InvariantCulture);
            number.Text=Format(score);
            ((ScaleTransform)bar.RenderTransform).ScaleX=Math.Max(score,0);
            peak.Text="最高值　"+Format(max);
        }
    }

    internal sealed class Scoreboard
    {
        internal readonly StackPanel Root=new();
        private readonly TextBlock[] scores=[Text("左眼",21,Mint),Text("右眼",21,Sky)];
        private readonly TextBlock[,] counts;
        private static readonly Brush Tile=new SolidColorBrush(Color.FromRgb(29,49,74));
        internal Scoreboard(ScoreStudy study):this(study switch {
                ScoreStudy.Hold=>["B1　80 毫秒","B2　120 毫秒","B3　180 毫秒"],
                ScoreStudy.Right=>["L3　当前版","R1　轻微增强","R2　适度增强"],
                ScoreStudy.Left=>["A4　当前版","L1　小差值","L2　轻闭眼","L3　快速轻闭"],
                _=>["A1　单眼阈值","A2　两眼差值","A3　短暂确认","A4　高灵敏度"] },false) { }
        internal Scoreboard(string[] labels,bool large)
        {
            var grid=new System.Windows.Controls.Primitives.UniformGrid { Columns=3,Margin=new(0,0,0,10) };
            grid.Children.Add(Text("判定方式",large?24:19,Faint));
            foreach(var score in scores)
            {
                if(large) score.FontSize=28;
                grid.Children.Add(score);
            }
            Root.Children.Add(grid);
            counts=new TextBlock[labels.Length,2];
            for(int i=0;i<labels.Length;i++)
            {
                var row=new System.Windows.Controls.Primitives.UniformGrid { Columns=3,Height=large?92:70 };
                var name=Text(labels[i],large?26:20,Brushes.White);
                name.VerticalAlignment=VerticalAlignment.Center;
                row.Children.Add(name);
                for(int j=0;j<2;j++)
                {
                    var number=counts[i,j]=Text("0",large?32:24,Brushes.White);
                    number.VerticalAlignment=VerticalAlignment.Center;
                    row.Children.Add(new Border { Child=number,CornerRadius=new(10),Margin=new(5,4,5,4),Background=Tile });
                }
                Root.Children.Add(row);
            }
        }
        internal void Show(double l,double r,SimpleComparison.Counts[] rows,bool active)
        {
            static string Value(double x)=>x<0?"—":x.ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
            scores[0].Text="左眼　"+Value(l);
            scores[1].Text="右眼　"+Value(r);
            ShowRows(rows,active);
        }
        internal void ShowRows(SimpleComparison.Counts[] rows,bool active,bool lastReady=true)
        {
            for(int i=0;i<counts.GetLength(0);i++)
            for(int j=0;j<2;j++)
            {
                var item=counts[i,j];
                int n=j==0?rows[i].L:rows[i].R;
                bool on=active && (j==0?rows[i].LitL:rows[i].LitR);
                item.Text=!lastReady && i==rows.Length-1?"准备中":on?$"触发  {n}":n.ToString();
                bool recent=active && (j==0?rows[i].RecentL:rows[i].RecentR);
                item.Foreground=on?Night:recent?(j==0?Mint:Sky):Brushes.White;
                ((Border)item.Parent).Background=on?(j==0?Mint:Sky):Tile;
            }
        }
    }

    internal static int Run(Func<UnpromptedSession,CancellationToken,Task> observe,string? comparisonWork,ScoreStudy study)
    {
        var comparison=comparisonWork==null?null:new SimpleComparison(study);
        var board=comparison==null?null:new Scoreboard(study);
        var scores=new OfficialScores(comparison);
        using var run=new UnpromptedRun(observe,direct:scores);
        var root=new StackPanel { Margin=new(20) };
        string heading=board==null?"MediaPipe 原始分数":study switch {
            ScoreStudy.Hold=>"闭眼时间对照",
            ScoreStudy.Right=>"右眼灵敏度对照",ScoreStudy.Left=>"左眼灵敏度对照",_=>"闭眼判定对照" };
        var title=Text(heading+"　·　3 分钟",25,Mint);
        root.Children.Add(title);
        var hint=Text(board==null?"分数越高，模型检测到的闭眼特征越明显。":study switch {
            ScoreStudy.Hold=>"自然闭眼即可。亮底表示触发，睁眼后只保留次数。",
            ScoreStudy.Right=>"自然试左右眼即可。后两行只调右眼，亮起表示触发。",
            ScoreStudy.Left=>"自然试左右眼即可。后三行只调左眼，亮起表示触发。",
            _=>"自由闭眼即可。最上方是实时分数，下方是触发次数。" },18,Faint);
        root.Children.Add(hint);
        var columns=new System.Windows.Controls.Primitives.UniformGrid { Columns=2,Margin=new(0,18,0,14) };
        var left=new Meter("左眼","eyeBlinkLeft",Mint);
        var right=new Meter("右眼","eyeBlinkRight",Sky);
        columns.Children.Add(left.Card); columns.Children.Add(right.Card);
        if(board==null)
        {
            root.Children.Add(columns);
            root.Children.Add(Text("左右最高值分别记录，可能来自不同时刻。",16,Faint));
        }
        else
        {
            board.Root.Margin=new(0,14,0,10);
            root.Children.Add(board.Root);
        }
        var footer=Text(board==null?"不判定动作，不发按键，不保存。切换窗口会停止。":
            "不录像、不发按键。切换窗口会停止，结束后可选择保留统计。",16,Faint);
        root.Children.Add(footer);
        var row=new System.Windows.Controls.Primitives.UniformGrid { Columns=2,Margin=new(0,18,0,0) };
        Button Button(string label,Brush fill)
        {
            var button=new Button { Content=label,FontSize=21,Height=62,Margin=new(6,0,6,0),
                Background=fill,Foreground=Night,BorderThickness=new(0) };
            row.Children.Add(button);
            return button;
        }
        var start=Button("开始体验",Mint);
        var stop=Button("关闭",Faint);
        root.Children.Add(row);
        var window=new Window {
            Title="rightpad · "+heading,Background=Night,FontFamily=new FontFamily("Microsoft YaHei UI"),
            Width=Math.Min(650,SystemParameters.WorkArea.Width),MaxHeight=SystemParameters.WorkArea.Height,
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterScreen,
            ResizeMode=ResizeMode.CanMinimize,Content=new ScrollViewer { Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }
        };
        var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(25) };
        var loop=new DispatcherFrame();
        long opened=Stopwatch.GetTimestamp(),ended=0;
        bool keep=false,canKeep=false;
        void Stop()
        {
            if(run.Started && ended==0 && !run.Stopped) run.Stop();
        }
        start.Click+=(_,_)=>{
            if(ended!=0 && canKeep)
            {
                keep=true;
                window.Close();
            }
            else if(!run.Started)
            {
                start.Content=board==null?"清空最高值":"清零显示";
                stop.Content="停止体验";
                title.Text="正在启动 MediaPipe 和摄像头";
                run.Start(Stopwatch.GetTimestamp());
            }
            else if(ended==0)
            {
                if(comparison!=null) comparison.Reset(Stopwatch.GetTimestamp());
                else scores.ClearPeaks(Stopwatch.GetTimestamp());
            }
        };
        stop.Click+=(_,_)=>{ if(!run.Started || ended!=0) window.Close(); else Stop(); };
        window.Closing+=(_,_)=>{ timer.Stop(); Stop(); };
        window.Deactivated+=(_,_)=>Stop();
        window.StateChanged+=(_,_)=>{ if(window.WindowState==WindowState.Minimized) Stop(); };
        window.Closed+=(_,_)=>loop.Continue=false;
        window.ContentRendered+=(_,_)=>Console.WriteLine("DIRECT waiting for click");
        timer.Tick+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            if(ended!=0 || !run.Started)
            {
                if(Stopwatch.GetElapsedTime(ended!=0?ended:opened,now).TotalSeconds>=120) window.Close();
                return;
            }
            run.Tick(now);
            var (phase,first,_)=run.Session.Status();
            var (l,r,ml,mr)=scores.View(now);
            bool active=phase==WatchPhase.Measuring && !run.Stopped && !run.Drained;
            if(board!=null) board.Show(active?l:-1,active?r:-1,comparison!.Snapshot(now),active && l>=0);
            else { left.Show(active?l:-1,ml); right.Show(active?r:-1,mr); }
            if(run.Drained)
            {
                if(run.Session.Status().Phase==WatchPhase.Failed) { window.Close(); return; }
                ended=now;
                title.Text=phase switch {
                    WatchPhase.Lost=>"未持续检测到人脸　·　摄像头已关闭",
                    WatchPhase.Complete=>"体验结束　·　摄像头已关闭",
                    _=>"体验停止　·　摄像头已关闭" };
                canKeep=board!=null && first>=0 && phase is WatchPhase.Complete or WatchPhase.Stopped;
                start.IsEnabled=canKeep; stop.Content=canKeep?"不保留并关闭":"关闭";
                if(canKeep)
                {
                    start.Content="保留统计并关闭";
                    hint.Text="可保留本场数字汇总，便于比较各行触发情况。";
                    footer.Text=study==ScoreStudy.Hold?"含清零前次数、即时对照和未触发原因，不含图像或逐帧数据。":
                        "统计包含清零前的次数，不含图像或逐帧数据。";
                }
                Console.WriteLine($"DIRECT released end={phase}");
            }
            else if(run.Stopped || phase is WatchPhase.Complete or WatchPhase.Lost)
                title.Text="正在关闭摄像头…";
            else if(active)
            {
                int seconds=Math.Max(1,run.Session.Duration-(int)Stopwatch.GetElapsedTime(first,now).TotalSeconds);
                title.Text=l<0?"等待人脸画面":$"{heading}　{seconds/60}:{seconds%60:00}";
            }
        };
        try
        {
            window.Show();
            timer.Start();
            Dispatcher.PushFrame(loop);
            if(run.Started) run.Join();
            if(keep)
            {
                string name=study.ToString().ToLowerInvariant()+"-summary.txt";
                using var file=new FileStream(Path.Combine(comparisonWork!,name),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using(var writer=new StreamWriter(file)) writer.Write(comparison!.Finish());
                Console.WriteLine(study.ToString().ToUpperInvariant()+" retained");
            }
            Console.WriteLine($"DIRECT started={run.Started} end={run.Session.Status().Phase}");
            Console.WriteLine("PASS direct closed");
            return 0;
        }
        finally { timer.Stop(); }
    }

    internal static void Test()
    {
        var raw=new OfficialScores();
        using var session=new UnpromptedSession(direct:raw);
        long at=Stopwatch.GetTimestamp()-Stopwatch.Frequency;
        void Feed(long n,double l,double r)
        {
            var bytes=new byte[112];
            void Put(int offset,long v)=>BitConverter.TryWriteBytes(bytes.AsSpan(offset),v);
            Put(0,n); Put(8,at+n); Put(16,at+n); Put(24,at+n);
            if(l>=0) bytes[32]=bytes[36]=1;
            foreach(var (i,v) in new[]{(40,l),(48,r),(56,-1d),(64,-1d),(72,-1d)})
                Put(i,BitConverter.DoubleToInt64Bits(v));
            var result=Reading.Decode(bytes,n,at+n,new byte[32],out _,true);
            if(!session.Record(result,[],n,at+n)) throw new InvalidDataException("raw session");
        }
        Feed(1,.87456321,.99);
        Feed(2,0,1);
        if(raw.View(at+2)!=(0,1,.87456321,1)) throw new InvalidDataException("raw scale or smoothing");
        raw.ClearPeaks(at+2);
        Feed(3,.345678,.123456);
        if(raw.View(at+3)!=(.345678,.123456,.345678,.123456)) throw new InvalidDataException("raw values");
        Feed(4,-1,-1);
        if(raw.View(at+4)!=(-1,-1,.345678,.123456)) throw new InvalidDataException("raw absent");
        var meter=new Meter("左眼","eyeBlinkLeft",Mint);
        meter.Show(.55,1);
        meter.Card.Measure(new Size(270,double.PositiveInfinity));
        if(meter.Card.DesiredSize.Height<150 || session.TakeSummary()!=null) throw new InvalidDataException("raw meter");
        foreach(var study in Enum.GetValues<ScoreStudy>())
        {
            var board=new Scoreboard(study);
            board.Show(.63,.41,new SimpleComparison(study).Snapshot(at),true);
            board.Root.Measure(new Size(570,double.PositiveInfinity));
            int rowHeight=study is ScoreStudy.Right or ScoreStudy.Hold?210:280;
            if(board.Root.DesiredSize.Height<rowHeight || board.Root.DesiredSize.Height>rowHeight+100)
                throw new InvalidDataException("comparison layout");
        }
        SimpleComparison.Test();
        Console.WriteLine("PASS direct scores offline");
    }
}
