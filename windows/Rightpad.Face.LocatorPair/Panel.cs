using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.Demonstration;
using Rightpad.Face.GameCheck;

namespace Rightpad.Face.LocatorPair;

internal sealed class Panel : Window,IDisposable
{
    private static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString("#"+hex));
    private static readonly SolidColorBrush Ink=Paint("152C40"),Soft=Paint("486176"),Teal=Paint("086C65");
    private static TextBlock Label(int size,Brush tone,bool strong=false)=>new()
    {
        FontSize=size,Foreground=tone,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center
    };
    private readonly TextBlock tag=Label(15,Teal,true),headline=Label(28,Ink,true),
        instruction=Label(18,Soft),caption=Label(15,Soft),counter=Label(17,Teal,true);
    private readonly ProgressBar progress=new(){Maximum=Schedule.Total,Height=8,Foreground=Teal,
        Background=Paint("D6E6E6"),BorderThickness=new(0)};
    private readonly Button main=new(){FontWeight=FontWeights.SemiBold,Background=Teal,
        Foreground=Brushes.White,BorderThickness=new(0),FontSize=18};
    private readonly Button exit=new(){FontSize=16,Content="仅退出",Foreground=Ink,
        Background=Paint("E3EAF0"),BorderThickness=new(0)};
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(40)};
    private Session? run;
    private bool shared,finished;
    private long lastTick;
    private int background;
    internal readonly Grid Body=new(){Width=526,Height=366,Background=Paint("F3F7FA")};

    internal Panel()
    {
        Title="双眼定位对照 · 10.9";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        ResizeMode=ResizeMode.CanMinimize;
        SizeToContent=SizeToContent.WidthAndHeight;
        FontFamily=new FontFamily("Microsoft YaHei UI");
        double zoom=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-20)/526,
            (SystemParameters.WorkArea.Height-65)/366));
        Content=new Viewbox {Width=526*zoom,Height=366*zoom,Child=Body};
        void Place(FrameworkElement element,int x,int y,int width,int height)
        {
            element.Margin=new(x,y,0,0);element.Width=width;element.Height=height;
            element.HorizontalAlignment=HorizontalAlignment.Left;
            element.VerticalAlignment=VerticalAlignment.Top;
            Body.Children.Add(element);
        }
        var banner=Label(20,Ink,true);banner.Text="双眼定位对照";
        Place(banner,26,18,250,32);
        tag.TextAlignment=TextAlignment.Right;
        Place(tag,258,22,242,26);
        Place(new Border{Background=Brushes.White,CornerRadius=new(12)},24,64,478,152);
        Place(headline,44,82,438,48);
        Place(instruction,44,137,438,69);
        Place(progress,26,232,474,8);
        Place(caption,26,250,375,34);
        counter.TextAlignment=TextAlignment.Right;
        Place(counter,397,248,103,34);
        Place(main,26,298,326,48);
        Place(exit,364,298,136,48);
        main.MouseEnter+=(_,_)=>main.Foreground=Ink;
        main.MouseLeave+=(_,_)=>main.Foreground=Brushes.White;
        main.Click+=(_,_)=>Primary();
        exit.Click+=(_,_)=>Close();
        Closing+=(_,_)=>{timer.Stop();run?.Finish("closed");};
        timer.Tick+=(_,_)=>Tick();
        Loaded+=(_,_)=>Console.WriteLine("READY compare");
        Ready();
    }
    private void Ready()
    {
        tag.Text="CPU  ·  约 30 秒";
        headline.Text="保持平常的坐姿";
        instruction.Text="开始后自然看屏幕。看到左眼或右眼提示时，轻轻闭一下，再睁开。";
        caption.Text="只比较定位，不留图，不发送按键。";
        counter.Text="待开始";
        main.Content="开始对照";
    }
    private void Primary()
    {
        if(finished){shared=true;Close();return;}
        if(run!=null)
        {
            run.Finish("stopped");
            ClosingView();
            return;
        }
        if(!Desktop.Available()){Close();return;}
        tag.Text="正在准备";
        headline.Text="请自然看屏幕";
        instruction.Text="正在准备通用定位器和摄像头。准备好后自动开始计时。";
        caption.Text="无需确认目标，等待提示即可。";
        counter.Text="";
        main.Content="提前结束";
        run=new Session();
        timer.Start();
    }
    private void ClosingView()
    {
        main.IsEnabled=false;
        tag.Text="正在收尾";
        headline.Text="可以放松了";
        instruction.Text="正在关闭摄像头和定位器，随后显示比较结果。";
        caption.Text="请稍候";counter.Text="";
    }
    internal void Prompt(int index,int remaining,int elapsed)
    {
        main.Content="提前结束";
        string cue=Schedule.Cue[index];
        tag.Text=index==0?"自然眨眼":$"单眼轻闭  ·  {(index-1)/2+1} / 4";
        headline.Text=cue switch {"自然眨眼"=>"正常看屏幕，自然眨眼","放松"=>"双眼放松",_=>"轻闭"+cue+"一次"};
        instruction.Text=cue switch {
            "自然眨眼"=>"像平时一样看屏幕，不必特意多眨眼。",
            "放松"=>"保持自然睁眼，等待下一条提示。",
            _=>"轻轻闭一下，再自然睁开。做过一次后放松即可。"};
        progress.Value=elapsed;
        counter.Text=$"剩 {(Schedule.Total-elapsed+999)/1000} 秒";
        caption.Text=$"本段还剩 {(remaining+999)/1000} 秒    ·    两种设置自动比较";
    }
    internal void Summary(Measure results,string end)
    {
        var b=results.All;
        bool complete=end=="complete";
        tag.Text=complete?$"已比较 {b.N} 帧":"已提前结束";
        headline.Text=b.Compare();
        instruction.Text=b.N==0?"本次没有取得可比较的画面。可以交回本次状态。":
            $"定位有效　　单人 {b.One.Good} 帧　　双人 {b.Two.Good} 帧\n未找到人脸　单人 {b.One.Missing} 帧　　双人 {b.Two.Missing} 帧";
        if(complete)progress.Value=Schedule.Total;
        caption.Text=end switch {
            "camera"=>"取景异常，已停止本次对照。","locator"=>"定位异常，已停止本次对照。",
            "timeout"=>"等待超时，已停止本次对照。","desktop"=>"桌面变化，已停止本次对照。",
            _=>"已结束取景。仅退出将丢弃统计。"};
        counter.Text="";
        main.IsEnabled=true;main.Content="交给助手并关闭";
    }
    private void Tick()
    {
        if(run==null)return;
        run.Pulse();
        long now=Time.Now;
        if(run.Work.IsCompleted)
        {
            timer.Stop();
            run.Work.GetAwaiter().GetResult();
            run.Results.Background=background;
            Summary(run.Results,run.Ended);
            finished=true;
            return;
        }
        if(run.Ended!=""){ClosingView();return;}
        if(!run.Started)return;
        if(lastTick!=0 && (!IsActive || WindowState==WindowState.Minimized))
            background+=(int)((now-lastTick)/1000);
        lastTick=now;
        var cues=run.Cues;
        cues.Advance(now);
        if(cues.Index==Schedule.Cue.Length){run.Finish("complete");ClosingView();return;}
        Prompt(cues.Index,cues.Remaining(now),cues.Elapsed(now));
    }
    internal void HandBack()
    {
        run?.Work.GetAwaiter().GetResult();
        if(shared && finished && run!=null)
        {
            Console.WriteLine("SUMMARY "+run.Results.Report(run.Ended));
            Console.WriteLine("SHARE");
        }
        else Console.WriteLine("DISCARD");
    }
    public void Dispose()
    {
        timer.Stop();
        run?.Dispose();
    }
}
