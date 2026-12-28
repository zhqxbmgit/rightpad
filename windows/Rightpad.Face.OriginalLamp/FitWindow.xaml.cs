using System.Windows;
using Rightpad.Face.GameCheck;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.Binocular;


namespace Rightpad.Face.PersonalFit;

internal sealed partial class FitWindow : Window
{
    private readonly FitRun run;
    private readonly bool offline;
    private readonly DispatcherTimer tick = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly float[] display = new float[EyeCrop.Pair];
    private Brush Mint => (Brush)Resources["Mint"];
    private Brush Sky => (Brush)Resources["Sky"];
    private Brush Muted => (Brush)Resources["Muted"];
    private Brush Soft => (Brush)Resources["Soft"];
    private View? press;
    private long searchAfter;
    private bool closing;
    internal bool Ended { get; private set; }
    internal bool Failed { get; private set; }
    internal string? Shared { get; private set; }
    internal View Shown { get; private set; }
    internal bool Empty => LeftTile.Clear && RightTile.Clear && display.AsSpan().IndexOfAnyExcept(0f) < 0;
    internal bool FixtureWiped => offline && Empty;

    internal FitWindow(FitRun owner)
    {
        run = owner;
        offline = !PairWindow.Claimed;
        InitializeComponent();
        Width = Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height = Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Title = "rightpad · 双眼辅助 · 自然睁眼与动作恢复";
        Privacy.Text = "CPU 识别   ·   不保存眼图   ·   不发送按键";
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
            ("当前模型", "点开预览后只读加载旧 B，不重新训练。"),
            ("确认预览", "自然看屏幕，程序自动适应本次睁眼状态。"),
            ("自由试灯", "双灯显示恢复版，另两种方案自动对照。")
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
        if (Ended) return;
        var old = Shown;
        var v = Shown = run.Pulse(display);
        Tagline.Text = (offline ? "构造示例  ·  " : "") + (v.Stage == Stage.Done ? "本场结果" : "试灯");
        if (v.Stage == Stage.Fault) Failed = true;
        if (closing && run.Settled)
        {
            Ended = true;
            tick.Stop();
            ClearTiles();
            if (!offline) Dispatcher.BeginInvoke(Close);
            return;
        }
        bool preview = v.Preview && v.Stable;
        if (!v.Preview) searchAfter = 0;
        else if (preview) searchAfter = v.Now+450_000;
        bool quiet = v.Preview && !preview && v.Now < searchAfter;
        bool lighting = v.Stage == Stage.Lighting;
        if (preview)
        {
            LeftTile.Display("本人左眼", false, display.AsSpan(0, EyeCrop.Size));
            RightTile.Display("本人右眼", false, display.AsSpan(EyeCrop.Size));
            Array.Clear(display);
        }
        else if (lighting)
        {
            LeftTile.Display("本人左眼",v.Light.Side == Intent.Left);
            RightTile.Display("本人右眼",v.Light.Side == Intent.Right);
        }
        else ClearTiles();
        if (!v.Ended && !v.Preview && !lighting &&
            old.Token == v.Token && old.Stage == v.Stage && old.Ready == v.Ready &&
            old.Seconds == v.Seconds && Headline.Text.Length != 0) return;
        Show(Instructions,v.Stage == Stage.Welcome);
        Show(Pair,preview || lighting);
        Show(Waiting,quiet);
        Show(Card,!preview && !quiet && !lighting);
        Show(Progress,false);
        Show(Prompt,false);
        switch (v.Stage)
        {
            case Stage.Welcome:
                TitleLine("自然睁眼与动作恢复", "沿用旧 B。仅在本次体验中适应，不更改模型。", "约 1 分钟",
                    "结束试灯后可选择交回统计。切出窗口会停止并清空。");
                Buttons("退出", "打开摄像头，先预览");
                break;
            case Stage.LampPreview:
                TitleLine("试灯前再看一眼", "按你自己的左右显示。看不清、方向有误或有其他人时请停止。",
                    $"预览  {v.Seconds} 秒", "确认后开始计时。自由操作约一分钟，只看灯，不会发送按键。");
                if (!preview && !quiet) Center("保持平时的姿势", "正在寻找双眼", "不用睁大眼睛，准备好再点开始");
                Buttons("停止并清空","看清了，开始试灯",enable:preview);
                break;
            case Stage.Finishing:
                TitleLine("可以休息了", "正在关闭摄像头和定位程序。", "", "不需要再做动作。");
                Center("请稍候","正在结束取景","等待设备释放");
                Buttons("停止并清空");
                break;
            case Stage.Lighting:
                TitleLine("按平时的习惯自由试灯", "左右眼各试一试，也可以正常眨眼。", $"剩 {v.Seconds} 秒",
                    v.Notice ? "正在寻找双眼。重新定位后先自然放松。" : "CPU 识别。只看这两盏灯，不用配合提示。");
                Buttons("停止并清空","结束试灯",enable:v.Ready);
                break;
            case Stage.Done:
                TitleLine("本次试灯结束", "摄像头已关闭。持续亮灯只算一次，次数多也可能有误触。", "已清空眼图",
                    "仅在点「交给助手并关闭」时交回汇总数字，不传眼图、逐帧分数或模型。");
                var stats=run.Stats;
                if (run.Reportable)
                {
                    var test=run.Comparison;
                    var e=test.Adapt.Counts;
                    var f=test.Full.Counts;
                    Center($"原版   左 {stats.Left}  右 {stats.Right}　　　 仅适应   左 {e.Left}  右 {e.Right}",
                        $"恢复版　左 {f.Left}　右 {f.Right}",test.Note(stats),true);
                    Buttons("仅关闭","交给助手并关闭",enable:v.Ready && Empty);
                }
                else
                {
                    Center("双眼辅助",run.Settled ? "没有完整结果" : "正在清空","本次没有交给助手任何结果。");
                    Buttons("仅关闭");
                }
                break;
            default:
                TitleLine(Failed ? "本场未能完成" : "本场已停止","不需要继续做动作。","","本次没有交给助手任何结果。");
                Center("双眼辅助",run.Settled ? "已停止" : "正在结束",run.Settled ? "请关闭窗口" : "正在释放本次资源");
                Buttons("关闭");
                break;
        }
    }

    private bool Accept()
    {
        var previous = press;
        press = null;
        if (closing || !offline && !IsActive || previous is not { } down) return false;
        if (down.Stage is Stage.Lighting or Stage.Done && !down.Ready) return false;
        var live = run.Snapshot;
        return down.Token == Shown.Token && down.Token == live.Token && down.Stage == Shown.Stage &&
            down.Stage == live.Stage && (!down.Preview || down.Stable && live.Stable);
    }

    private void Primary(object sender, RoutedEventArgs e)
    {
        if (!MainButton.IsEnabled || !Accept()) return;
        switch (Shown.Stage)
        {
            case Stage.Welcome: run.Begin(); break;
            case Stage.LampPreview: run.ConfirmPreview(Shown.Token); break;
            case Stage.Lighting: run.Finish(Shown.Token); break;
            case Stage.Done:
                if (!run.Reportable || !Empty || Failed) return;
                if (!offline) Shared = run.Stats.Result()+run.Comparison.Totals();
                RequestClose();
                return;
        }
        Refresh();
    }

    // Original XAML also declares the second, always hidden, button.
    private void Secondary(object sender, RoutedEventArgs e) { }

    private void Leave(object sender, RoutedEventArgs e) => RequestClose();
    internal void LoseFocus()
    {
        if (Shown.Stage != Stage.Welcome && !Ended) RequestClose();
    }

    internal void RequestClose()
    {
        if (Ended) return;
        closing = true;
        press = null;
        run.Stop();
        ClearTiles();
        Refresh();
    }

    internal void TestClick(int which, View? down = null)
    {
        if (!offline || IsLoaded) throw new InvalidOperationException("Detached only");
        var button = which switch
        {
            -1 => ExitButton, -2 => MainButton, -3 => SecondButton,
            _ => throw new InvalidOperationException("Unexpected button")
        };
        if (!button.IsEnabled || button.Visibility != Visibility.Visible) return;
        press = down ?? Shown;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
