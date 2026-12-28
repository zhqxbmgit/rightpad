using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rightpad.Face.PersonalFit;

// The project contains the original AutoFit view, with only an offline source.
internal sealed partial class FitWindow : Window
{
    private readonly Session run;
    private readonly float[] display=new float[EyeCrop.Pair];
    private Brush Mint => (Brush)Resources["Mint"];
    private Brush Sky => (Brush)Resources["Sky"];
    private Brush Muted => (Brush)Resources["Muted"];
    private Brush Soft => (Brush)Resources["Soft"];
    private View? press;
    internal View Shown {get;private set;}
    internal string? Shared {get;private set;}
    internal bool Empty=>LeftTile.Clear && RightTile.Clear && display.AsSpan().IndexOfAnyExcept(0f)<0;
    internal bool Ended {get;private set;}

    internal FitWindow(Session session)
    {
        run=session;
        InitializeComponent();
        Width=Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height=Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Title="rightpad · 双眼辅助 · 短时序识别";
        Privacy.Text="构造画面   ·   不打开摄像头   ·   不发送按键";
        PreviewMouseLeftButtonDown+=(_,_)=>press=Shown;
        Deactivated+=(_,_)=>Stop();
        StateChanged+=(_,_)=>{ if(WindowState==WindowState.Minimized)Stop(); };
        Closing+=(_,_)=>ClearSession();
        CreateCards();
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
            ("看双眼", "预览使用绘制的左右眼，确认后开始计时。"),
            ("试亮灯", "双灯显示时序识别，单帧方案在后台对照。"),
            ("看结果", "自动统计连续动作、换眼和重复亮灯。")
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
        var v=Shown=run.Read(display,true);
        Tagline.Text=v.Stage==Stage.Done?"构造示例  ·  结果":"构造示例  ·  时序试灯";
        bool lighting=v.Stage==Stage.Lighting;
        if(v.Stable)
        {
            LeftTile.Display("本人左眼",false,display.AsSpan(0,EyeCrop.Size));
            RightTile.Display("本人右眼",false,display.AsSpan(EyeCrop.Size));
            Array.Clear(display);
        }
        else if(lighting)
        {
            LeftTile.Display("本人左眼",v.Light==Intent.Left);
            RightTile.Display("本人右眼",v.Light==Intent.Right);
        }
        else ClearTiles();
        Show(Instructions,v.Stage==Stage.Welcome);
        Show(Pair,v.Stable || lighting);
        Show(Waiting,false);
        Show(Card,!v.Stable && !lighting);
        Show(Progress,false);
        Show(Prompt,false);
        switch(v.Stage)
        {
            case Stage.Welcome:
                TitleLine("短时序识别与单帧对照","同一段画面，两种判断，全程只看双灯。","约 1 分钟",
                    "本次仅检查构造动作。没有加载个人模型。");
                Buttons("退出","查看构造预览");
                break;
            case Stage.Preview:
                TitleLine("试灯前再看一眼","按你自己的左右显示。",$"预览  {v.Seconds} 秒",
                    "看清双眼后再开始。预览不计入试灯。");
                if(!v.Stable)Center("准备预览","正在等待双眼","画面稳定后可以开始");
                Buttons("停止并清空","看清了，开始试灯",enable:v.Stable);
                break;
            case Stage.Lighting:
                TitleLine("按平时的习惯自由试灯","左右眼各试一试，也可以正常眨眼。",$"剩 {v.Seconds} 秒",
                    v.Missing?"正在寻找双眼。重新定位后先自然放松。":"CPU 识别。只看这两盏灯，不用配合提示。");
                Buttons("停止并清空","结束试灯",enable:v.Ready);
                break;
            case Stage.Done:
                var a=run.Same.Frame;
                var b=run.Same.Sequence;
                TitleLine("本次试灯结束","持续亮灯只算一次。次数多也可能有误触。","已清空眼图",
                    "仅点「交给助手并关闭」才交回统计。构造版只在内存中检查。");
                Center($"单帧对照　左 {a.Left}　右 {a.Right}",$"时序识别　左 {b.Left}　右 {b.Right}",
                    b.Close>0?"有两次亮灯很接近，请留意是否重复。":"构造示例，实际手感待本人确认。",true);
                Buttons("仅关闭","交给助手并关闭",enable:v.Ready && Empty && run.Empty);
                break;
            default:
                TitleLine("本场已停止","没有交回结果。","","");
                Center("双眼辅助","已停止","可以关闭窗口");
                Buttons("关闭");
                break;
        }
    }

    private void Primary(object sender,RoutedEventArgs e)
    {
        var captured=press;
        press=null;
        if(Ended || !MainButton.IsEnabled || captured is not {} v || v.Token!=Shown.Token ||
           v.Stage!=Shown.Stage || v.Token!=run.Read().Token)return;
        switch(Shown.Stage)
        {
            case Stage.Welcome:run.Start(v);break;
            case Stage.Preview:run.Confirm(v);break;
            case Stage.Lighting:run.Finish(v);break;
            case Stage.Done:
                if(!Empty || !v.Ready)return;
                Shared=run.Share(v);
                if(Shared!=null)Stop();
                break;
        }
        Refresh();
    }
    private void Secondary(object sender,RoutedEventArgs e) { }
    private void Leave(object sender,RoutedEventArgs e)=>Stop();
    private void ClearSession()
    {
        if(Ended)return;
        Ended=true;
        press=null;
        run.Stop();
        ClearTiles();
    }
    internal void Stop()
    {
        ClearSession();
        if(IsLoaded)Close();
    }
    internal void Press(View? down=null,bool cancel=false)
    {
        if(IsLoaded || PresentationSource.FromVisual(Board)!=null)throw new InvalidOperationException("Detached only");
        press=down??Shown;
        var button=cancel?ExitButton:MainButton;
        if(button.IsEnabled && button.Visibility==Visibility.Visible)
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
