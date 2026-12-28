using System.Windows;
using Rightpad.Face.GameCheck;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.Binocular;


using Rightpad.Face.TcnTrial;
using Page=Rightpad.Face.TcnTrial.Page;
namespace Rightpad.Face.PersonalFit;

internal sealed partial class FitWindow : Window
{
    private readonly Trial run;
    private readonly bool offline;
    private readonly DispatcherTimer tick = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly float[] display = new float[EyeCrop.Pair];
    private Brush Mint => (Brush)Resources["Mint"];
    private Brush Sky => (Brush)Resources["Sky"];
    private Brush Muted => (Brush)Resources["Muted"];
    private Brush Soft => (Brush)Resources["Soft"];
    private Screen? press;
    private long searchAfter;
    private bool closing;
    internal bool Ended { get; private set; }
    internal bool Failed { get; private set; }
    internal string? Shared { get; private set; }
    internal Screen Shown { get; private set; }
    internal bool Empty => LeftTile.Clear && RightTile.Clear && display.AsSpan().IndexOfAnyExcept(0f) < 0;
    internal bool FixtureWiped => offline && Empty;

    internal FitWindow(Trial owner)
    {
        run = owner;
        offline = !PairWindow.Claimed;
        InitializeComponent();
        Width = Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height = Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Title = "rightpad · 双眼辅助 · 个人时序试灯";
        Privacy.Text = "仅本次使用   ·   不留图   ·   不发键";
        CreateCards();
        PreviewMouseLeftButtonDown += (_,_) => press = Shown;
        Deactivated += (_,_) => LoseFocus();
        StateChanged += (_,_) => { if (WindowState == WindowState.Minimized) LoseFocus(); };
        Closing += (_,e) =>
        {
            if (Ended) return;
            e.Cancel = true;
            RequestClose();
        };
        Closed += (_,_) => tick.Stop();
        tick.Tick += (_,_) => Refresh();
        if (!offline) Loaded += (_,_) => tick.Start();
        Refresh();
    }

    private static TextBlock Label(string text, int size, Brush ink) => new()
    {
        Text = text, FontSize = size, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center,
        FontWeight = FontWeights.SemiBold
    };

    private void CreateCards()
    {
        int n = 0;
        (string,string)[] steps =
        [
            ("跟着提示", "每次只做屏幕上的动作。共三轮，约 86 秒。"),
            ("自动训练", "训练时关闭摄像头，新模型随本场结束清除。"),
            ("自由试灯", "自动恢复预览。时序版亮灯，旧 B 只读对照。")
        ];
        foreach (var (name,detail) in steps)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Border { CornerRadius = new(14), Width = 58, Height = 54, Background = Soft,
                Child = Label((++n).ToString("00"), 22, Sky) });
            row.Children.Add(new TextBlock { Text = name, FontSize = 24, FontWeight = FontWeights.SemiBold,
                Width = 150, Margin = new(20, 0, 0, 0) });
            row.Children.Add(new TextBlock { Text = detail, Foreground = Muted, FontSize = 22 });
            Instructions.Children.Add(row);
        }
    }

    private static void Show(UIElement item, bool visible) =>
        item.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    private void TitleLine(string title, string hint, string badge, string note)
    {
        Headline.Text = title;
        Hint.Text = hint;
        Badge.Text = badge;
        Note.Text = note;
    }
    private void Center(string lead, string prompt, string detail, bool emphasis = false)
    {
        Show(Prompt, true);
        Lead.Text = lead;
        ActionText.Text = prompt;
        ActionText.Foreground = emphasis ? Mint : Brushes.White;
        Detail.Text = detail;
    }

    private void Buttons(string exit, string main = "", string secondary = "", bool enable = true)
    {
        ExitButton.Content = exit;
        SecondButton.IsEnabled = true;
        MainButton.Content = main;
        SecondButton.Content = secondary;
        MainButton.IsEnabled = enable;
        bool quiet = !enable;
        MainButton.Background = quiet ? Soft : Mint;
        MainButton.Foreground = quiet ? Brushes.White : (Brush)ExitButton.Background;
        Show(MainButton, main.Length != 0);
        Show(SecondButton, secondary.Length != 0);
    }

    private void ClearTiles()
    {
        Array.Clear(display);
        LeftTile.Display("左眼", false);
        RightTile.Display("右眼", false);
    }

    internal void Refresh()
    {
        if(Ended)return;
        var v=Shown=run.Read(display);
        if(v.Page==Page.Fault)Failed=true;
        if(closing && run.Settled)
        {
            Ended=true;
            tick.Stop();
            ClearTiles();
            if(!offline)Dispatcher.BeginInvoke(Close);
            return;
        }
        bool preview=v.Page is Page.Preview or Page.Check;
        bool lit=v.Page==Page.Lights;
        if(!preview)searchAfter=0;
        else if(v.Stable)searchAfter=long.MaxValue;
        bool quiet=preview && !v.Stable && searchAfter>0;
        Tagline.Text=(offline?"构造示例  ·  ":"")+(v.Page switch
        {
            Page.Demo=>"动作示范",Page.Train=>"本场训练",Page.Check or Page.Lights=>"试灯",
            Page.Done=>"本场结果",_=>"个人时序识别"
        });
        if(preview && v.Stable)
        {
            LeftTile.Display("本人左眼",false,display.AsSpan(0,EyeCrop.Size));
            RightTile.Display("本人右眼",false,display.AsSpan(EyeCrop.Size));
            Array.Clear(display);
        }
        else if(lit)
        {
            LeftTile.Display("本人左眼",v.Lit==Intent.Left);
            RightTile.Display("本人右眼",v.Lit==Intent.Right);
        }
        else ClearTiles();
        Show(Instructions,v.Page==Page.Welcome);
        Show(Pair,preview && v.Stable || lit);
        Show(Waiting,quiet);
        Show(Card,!lit && (!preview || !v.Stable && !quiet));
        Show(Progress,false);
        Show(Prompt,false);
        switch(v.Page)
        {
            case Page.Welcome:
                TitleLine("让程序学会你的连续动作","按平时的习惯轻闭、松开。不用刻意用力。","首次体验",
                    "预览后再确认开始。切出窗口会停止并清空，旧 B 保持不变。");
                Buttons("退出","打开摄像头，先预览");
                break;
            case Page.Preview:
            case Page.Check:
                bool test=v.Page==Page.Check;
                TitleLine(test?"个人模型已就绪，准备试灯":"先看清两只眼睛",
                    test?run.Review.Insight:"按你自己的左右显示。看不清或有其他人时请停止。",
                    $"预览  {v.Seconds} 秒",test?"双灯显示新模型，旧 B 在后台对照。可以随时结束试灯。":
                    "确认后自动示范、训练，再打开试灯预览。全程不保存模型和画面。");
                if(!v.Stable && !quiet)Center("保持平时的姿势","正在寻找双眼","不用睁大眼睛，准备好再点开始");
                Buttons("停止并清空",test?"看清了，开始试灯":"看清了，开始示范",enable:v.Stable);
                break;
            case Page.Prepare:
                TitleLine("准备开始","每次只看中间的大字。","准备","不用记顺序。做完后自然看屏幕，等下一个动作。");
                Center("放松一下","自然看屏幕",$"{v.Seconds} 秒后开始");
                Buttons("停止并清空");
                break;
            case Page.Demo:
                var cue=Recorder.Plan[v.Group];
                TitleLine($"第 {cue.Pass+1} 轮　·　第 {v.Group%8+1} 项，共 8 项",
                    cue.Check?"这一轮只用来比较，动作和平时一样就好。":"按自己的节奏，做完就放松。",$"约剩 {v.Seconds} 秒",
                    "程序会自己统计。做漏了也不用补，跟着下一条提示继续。");
                Center(v.Step==0?"准备":v.Step==1?"现在做":"休息",
                    v.Step==1?cue.Message:"自然看屏幕",
                    v.Step==0?"等下一条提示":v.Step==2?"不用保持动作":"做完后自然松开",v.Step==1);
                Bar.Width=892d*(v.Group+(v.Step+1)/3d)/24d;
                Show(Progress,true);
                Buttons("停止并清空");
                break;
            case Page.Train:
                TitleLine("示范已结束","摄像头已关闭。程序正在整理示范、训练和对照。","","完成后自动打开试灯预览。请保持窗口在前台。");
                Center("可以休息了","正在学习你的动作","新模型只在本次使用");
                Buttons("停止并清空");
                break;
            case Page.Lights:
                TitleLine("按平时的习惯自由试灯","左右眼各试一试，也可以正常眨眼。",$"剩 {v.Seconds} 秒",
                    v.Missing?"正在寻找双眼。重新定位后先自然放松。":"CPU 识别。只看这两盏灯，不用配合提示。");
                Buttons("停止并清空","结束试灯",enable:v.Ready);
                break;
            case Page.ClosingDemo:
            case Page.ClosingLights:
                TitleLine("可以休息了","正在关闭摄像头和定位程序。","","请稍候。");
                Center("暂时不用做动作","正在结束取景",v.Page==Page.ClosingDemo?"接下来自动训练":"正在清空本场模型");
                Buttons("停止并清空");
                break;
            case Page.Done:
                var review=run.Review;
                TitleLine(review.Reason==0?"本次试灯结束":"本次示范结束",
                    "摄像头已关闭，眼图和新模型已清除。旧 B 未更改。","仅本次",
                    "只有点「交给助手并关闭」才交回汇总数字，不传眼图、逐帧分数或模型。");
                if(review.Reason==0)
                    Center($"旧 B　左 {run.OldLeft}　右 {run.OldRight}　　　检查符合提示　旧 B {review.OldClean}　时序版 {review.NewClean}",
                        $"时序版　左 {run.Left}　右 {run.Right}",review.Insight,true);
                else Center("没有启动自由试灯","本次示范不足",review.Insight);
                Buttons("仅关闭","交给助手并关闭",enable:v.Ready && Empty);
                break;
            default:
                TitleLine(Failed?"本场未能完成":"本场已停止","不需要继续做动作。","","本次未交回任何结果。");
                Center("双眼辅助",run.Settled?"已清空":"正在结束",run.Settled?"请关闭窗口":"等待释放本次资源");
                Buttons("关闭");
                break;
        }
        if(closing)
        {
            Buttons("正在关闭");
            ExitButton.IsEnabled=false;
        }
    }

    private void Primary(object sender,RoutedEventArgs e)
    {
        var down=press;
        press=null;
        if(closing || !MainButton.IsEnabled || !offline && !IsActive || down is not {} d ||
            d.Page!=Shown.Page || d.Serial!=Shown.Serial)return;
        if(d.Page==Page.Done)
        {
            if(!Failed && Empty && d.Ready && run.Take(d) is {} summary)
            {
                Shared=summary;
                RequestClose();
            }
            return;
        }
        run.Click(d);
        Refresh();
    }
    private void Leave(object sender,RoutedEventArgs e)=>RequestClose();
    private void Secondary(object sender,RoutedEventArgs e){}
    internal void LoseFocus()
    {
        if(Shown.Page!=Page.Welcome && !Ended)RequestClose();
    }
    internal void RequestClose()
    {
        if(Ended)return;
        closing=true;
        press=null;
        run.Stop();
        ClearTiles();
        Refresh();
    }
    internal void Press(bool cancel=false,Screen? down=null)
    {
        if(!offline || IsLoaded)throw new InvalidOperationException("Detached fixtures only");
        press=down??Shown;
        var button=cancel?ExitButton:MainButton;
        if(button.IsEnabled && button.Visibility==Visibility.Visible)
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
