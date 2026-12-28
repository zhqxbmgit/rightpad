using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.LoadStudy;

// The prototype is a detached visual. There is no Window or HWND.
internal sealed class Panel(Study study)
{
    private const string Ink="#0B1926", Paper="#F3F8FC", Soft="#B4CADB", Card="#142C40",
        Mint="#66E2BF", Blue="#8DCBFF", Rose="#FFAD9F", ButtonFill="#26455E";
    private const int W=1024, H=640;
    private readonly Dictionary<string,Button> buttons = [];
    private readonly List<TextBlock> text = [];
    private readonly Grid root = new()
    {
        Width=W,Height=H,Background=Brush(Ink),UseLayoutRounding=true,SnapsToDevicePixels=true
    };
    private int revision;

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private TextBlock Label(string value, int size, string color=Paper, bool bold=false)
    {
        var label=new TextBlock
        {
            Text=value, FontSize=size, Foreground=Brush(color), FontFamily=new FontFamily("Microsoft YaHei UI"),
            FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment=VerticalAlignment.Center
        };
        text.Add(label);
        return label;
    }

    private static void Place(Grid grid, FrameworkElement child, int row, int col=0)
    {
        Grid.SetRow(child,row);
        Grid.SetColumn(child,col);
        grid.Children.Add(child);
    }

    private static Grid Rows(params int[] heights)
    {
        var grid=new Grid();
        foreach (int size in heights)
            grid.RowDefinitions.Add(new() { Height=size == 0 ? new(1,GridUnitType.Star) : new(size) });
        return grid;
    }

    private static Grid Columns(params int[] widths)
    {
        var grid=new Grid();
        foreach (int size in widths)
            grid.ColumnDefinitions.Add(new() { Width=size == 0 ? new(1,GridUnitType.Star) : new(size) });
        return grid;
    }

    internal void Draw()
    {
        revision++;
        buttons.Clear();
        text.Clear();
        root.Children.Clear();
        var page=Rows(48,98,0,114,42);
        page.Margin=new(44,24,44,20);
        root.Children.Add(page);
        var header=Columns(0,300);
        Place(page,header,0);
        Place(header,Label("双眼辅助    /    游戏负载对照",19,Blue,true),0);
        var badge=Label("构造演练     ·     无取景     ·     无输出",17,Mint);
        badge.HorizontalAlignment=HorizontalAlignment.Right;
        Place(header,badge,0,1);
        var actions=new UniformGrid { Rows=1, Margin=new(-6,20,-6,14) };
        Place(page,actions,3);
        var content=Rows(0);
        var card=new Border { Background=Brush(Card), CornerRadius=new(18), Padding=new(30,20,30,20), Child=content };
        Place(page,card,2);

        void Action(string id,string title,Action click,string fill=ButtonFill)
        {
            var caption=Label(title,20,fill==ButtonFill ? Paper : Ink,true);
            var button=new Button
            {
                Content=caption, Margin=new(6,0,6,0), Background=Brush(fill), BorderThickness=new(0),
                VerticalContentAlignment=VerticalAlignment.Center, HorizontalContentAlignment=HorizontalAlignment.Center,
                Focusable=false
            };
            int owner=revision;
            button.Click+=(_,_)=> { if (revision==owner) { click(); Draw(); } };
            buttons.Add(id,button);
            actions.Children.Add(button);
        }

        void Info(string headline,string first,string second,string third,string foot,string color=Mint)
        {
            Place(page,Label(headline,34,Paper,true),1);
            var rows=Rows(0,0,0);
            Place(content,rows,0);
            Place(rows,Label(first,28,color,true),0);
            Place(rows,Label(second,22),1);
            Place(rows,Label(third,20,Soft),2);
            Place(page,Label(foot,17,Soft),4);
        }

        void Exit() => Action("exit","仅关闭",()=>study.Close(false));
        void Stop() => Action("stop","立即停止",study.Stop,Rose);
        const string safety="需要提前结束时，打开游戏菜单，用鼠标点到游戏外。切出即停，不会自动恢复。";
        string stage=study.Second ? "第 2 段    开启识别" : "第 1 段    关闭识别";
        switch (study.Page)
        {
            case Page.Choose:
                Info("两段连测，中途不用切出来","赛博朋克 2077    /    原地转视角","选一个安全的地方，站在原地，像平时那样看周围。",
                    $"先关闭识别，再自动开启。每段记录 {Study.MeasureSeconds} 秒，最后自动停止。","构造演练不启动游戏，不读取桌面。");
                Exit();
                Action("select","选择《赛博朋克 2077》",()=>study.Select(Fixtures.Target,1,1),Mint);
                break;
            case Page.Confirm:
                Info("只需开始一次",$"关闭识别 {Study.MeasureSeconds} 秒    →    自动开启 {Study.MeasureSeconds} 秒",
                    $"点击后有 {Round.EntryMinutes} 分钟回到游戏。准备好再从菜单继续。",
                    "进入游玩画面后约 2 分 10 秒自动结束。结果可以稍后看。",safety);
                Exit();
                Action("confirm","一次开始两段",study.Confirm,Mint);
                break;
            case Page.Switch:
                long seconds=study.Current!.EntrySecondsLeft;
                Info("准备好再从游戏菜单继续",$"准备时间还剩 {seconds/60} 分 {seconds%60:00} 秒",
                    "可以先停在菜单里。回到游玩画面后自动开始。",
                    "准备时间不占用两段记录。中途不用切出来。","时间到了还没进入游玩画面，本次会自动取消。",Blue);
                Stop();
                break;
            case Page.Transition:
                Info("第一段结束，正在自动切换","请继续留在游戏里","正在核对第一段和游戏状态。",
                    "条件不再满足时，第二段不会启动。",safety,Blue);
                Stop();
                break;
            case Page.Active:
                string title = study.Current!.Phase switch
                {
                    Phase.Starting=>"准备中",Phase.Warming=>"预热不计入结果",_=>"正在记录"
                };
                Info(title,stage,study.Current.Phase==Phase.Starting ? "已确认目标，正在准备。" :
                    $"赛博朋克 2077    /    原地转视角      ·      剩余 {study.Remaining} 秒",
                    study.Second ? "继续正常转视角。完成后会自动停止。" : "保持正常操作，下一段会自动开始。",safety);
                Stop();
                break;
            case Page.Saving:
                Info("正在结束本轮","已经停止接收新结果","等待本轮任务退出并释放资源。",
                    "退出确认前不会显示对照结论。",study.Second ? "两段结束后不会重开。" : safety,Blue);
                Stop();
                break;
            case Page.Feedback:
                Info("两段都已自动结束",Study.Title(study.Result.Advice),"刚才操作时，鼠标和视角有没有变差？",
                    "不必记切换时间。说不准也可以看结果。","选择只用于本次对照，结果由你决定是否交给助手。");
                Action("same","都差不多",()=>study.Feedback(Feel.Same,Feel.Same),Mint);
                Action("mouse","鼠标变差",()=>study.Feedback(Feel.Worse,Feel.Same));
                Action("view","视角变差",()=>study.Feedback(Feel.Same,Feel.Worse));
                Action("both","都变差",()=>study.Feedback(Feel.Worse,Feel.Worse));
                Action("unsure","说不准",()=>study.Feedback(Feel.Unknown,Feel.Unknown));
                break;
            case Page.Summary:
                var result=study.Result;
                if (result.FpsPct.HasValue)
                {
                    var a=study.Before!;
                    var b=study.After!;
                    Place(page,Label(Study.Title(result.Advice),32,Paper,true),1);
                    var table=Rows(0,0,0,0,0);
                    Place(content,table,0);
                    void Row(int row,string label,string x,string y,string delta)
                    {
                        var line=Columns(304,180,180,0);
                        string[] fields=[label,x,y,delta];
                        for (int i=0;i<fields.Length;i++)
                            Place(line,Label(fields[i],row==0 ? 17 : 21,row==0 ? Soft : i==3 ? Blue : Paper,i==0),0,i);
                        Place(table,line,row);
                    }
                    Row(0,a.Basis==Timeline.Submitted ? "游戏提交帧  ·  构造" : "显示帧  ·  构造","关闭识别","开启识别","变化");
                    Row(1,"平均帧率",a.Fps.ToString("F1"),b.Fps.ToString("F1"),$"{result.FpsPct:+0.0;-0.0;0}%");
                    Row(2,"1% 低帧",a.LowOne.ToString("F1"),b.LowOne.ToString("F1"),$"{result.LowPct:+0.0;-0.0;0}%");
                    Row(3,"慢帧时间   P99",$"{a.P99Ms:F1} ms",$"{b.P99Ms:F1} ms",$"{result.P99Ms:+0.0;-0.0;0} ms");
                    Row(4,"超过 50 ms",a.Over50+" 帧",b.Over50+" 帧",$"{b.Over50-a.Over50:+0;-0;0} 帧");
                    Place(page,Label(study.DeliveryFailed ? "未能交回结果，本次没有再次发送。可直接关闭。" :
                        "演练结果不代表实际游戏表现。只在点击交给助手后生成回传摘要。",17,Soft),4);
                }
                else Info(Study.Title(result.Advice),"未得到完整识别数据","不依据缺失的记录判断性能。",
                    "本次已经结束。","实际游戏未测。",Rose);
                Exit();
                if (!study.DeliveryFailed) Action("share","交给助手并关闭",()=>study.Close(true),Mint);
                break;
            case Page.Stopped:
                if (study.Failure==End.EntryTimeout)
                {
                    Info("本次没有开始",$"{Round.EntryMinutes} 分钟准备时间已到","没有记录游戏数据，也没有开启识别。",
                        "不会自动重试。你可以继续游戏。","演练不改变日常输入。",Blue);
                    Exit();
                    break;
                }
                string reason=study.Failure switch
                {
                    End.Target=>"目标窗口已切出或发生变化", End.User=>"已主动停止", End.Control=>"操作异常或连接中断",
                    End.Heartbeat=>"界面响应超时",End.Timeout=>"等待超时",End.Hidden=>"停止按钮不可用",
                    End.Menu=>"已返回游戏菜单",End.Unknown=>"无法确认仍在游玩",
                    End.Device=>"画面或设备异常",End.Cleanup=>"未能确认资源释放",_=>"记录不完整或条件已变化"
                };
                Info("本次不做比较",reason,"已停止接收结果，不会自动继续。",
                    "这段数据不用于判断游戏表现。","演练不改变日常输入。",Rose);
                Exit();
                break;
            case Page.Closed:
                root.Children.Clear();
                break;
        }
    }

    internal Button Find(string id) => buttons[id];
    internal void Click(string id) => Find(id).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    internal void Render(string? name=null)
    {
        root.Measure(new(W,H));
        root.Arrange(new(0,0,W,H));
        root.UpdateLayout();
        Require(PresentationSource.FromVisual(root)==null,"Desktop visual");
        foreach (var button in buttons.Values)
            Require(button.ActualHeight>=64 && button.ActualWidth>=150,"Small button");
        foreach (var block in text)
        {
            var point=block.TranslatePoint(new(0,0),root);
            Require(point.X>=0 && point.Y>=0 && point.X+block.ActualWidth<=W+1 &&
                point.Y+block.ActualHeight<=H+1 && block.ActualWidth>=block.DesiredSize.Width-.5,
                "Clipped text "+block.Text);
        }
        if (name==null) return;
        var bitmap=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=new FileStream(Path.Combine(Host.Output,name+".png"),FileMode.CreateNew);
        png.Save(file);
    }
}
