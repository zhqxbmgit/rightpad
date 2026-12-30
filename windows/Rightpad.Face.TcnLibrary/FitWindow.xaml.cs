using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

// Reuse AutoFit's three buttons, two lamps and result card. The save choice is
// separate from both sharing and leaving. No key bindings, file dialogs or typing.
internal sealed partial class FitWindow : Window
{
    private readonly Trial trial;
    private readonly Trial.Stream open;
    private readonly float[] pixels = new float[EyeCrop.Pair];
    private readonly DispatcherTimer tick = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
    private (Button Button,long Serial)? down;
    private bool closing;
    internal bool Ended { get; private set; }
    internal Report? Shared { get; private set; }
    internal bool Empty => LeftTile.Clear && RightTile.Clear && pixels.AsSpan().IndexOfAnyExcept(0f) < 0;

    internal FitWindow(Trial run, Trial.Stream stream)
    {
        trial = run;
        open = stream;
        InitializeComponent();
        Width = Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height = Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Title = "rightpad · 双眼辅助 · TCN";
        Tagline.Text = (Host.Claimed ? "" : "构造示例  ·  ") + (run.Loaded ? "TCN 只读试灯" : "TCN 试灯");
        Privacy.Text = "不留眼图   ·   不发键   ·   旧 B 独立保留";
        Instructions.Visibility = Visibility.Collapsed;
        foreach (var b in new[] { MainButton, SecondButton })
            b.PreviewMouseLeftButtonDown += (_,_) => Press(b);
        Deactivated += (_,_) => RequestClose();
        StateChanged += (_,_) => { if (WindowState == WindowState.Minimized) RequestClose(); };
        Closing += (_,e) => { if (!Ended) { e.Cancel = true; RequestClose(); } };
        Closed += (_,_) => Release();
        tick.Tick += (_,_) => Refresh();
        if (Host.Claimed) Loaded += (_,_) => tick.Start();
        Refresh();
    }

    private void CardText(string title,string hint,string lead,string focus,string detail,string note,
        string main = "",string other = "",string exit = "关闭，不保存")
    {
        Headline.Text = title;
        Hint.Text = hint;
        Lead.Text = lead;
        ActionText.Text = focus;
        Detail.Text = detail;
        Note.Text = note;
        ExitButton.Content = exit;
        MainButton.Content = main;
        SecondButton.Content = other;
        MainButton.Visibility = main == "" ? Visibility.Collapsed : Visibility.Visible;
        SecondButton.Visibility = other == "" ? Visibility.Collapsed : Visibility.Visible;
        MainButton.IsEnabled = SecondButton.IsEnabled = trial.CanClick;
    }

    internal void Refresh()
    {
        if (Ended) return;
        var view = trial.Refresh(pixels);
        bool preview = trial.Page == Step.Preview && view.Stable;
        bool lights = trial.Page == Step.Lights && view.Stage == Stage.Lighting;
        bool tiles = preview || lights;
        Pair.Visibility = tiles ? Visibility.Visible : Visibility.Collapsed;
        Card.Visibility = Prompt.Visibility = tiles ? Visibility.Collapsed : Visibility.Visible;
        LeftTile.Display("本人左眼",lights && view.Light == Intent.Left,preview ? pixels.AsSpan(0,EyeCrop.Size) : default);
        RightTile.Display("本人右眼",lights && view.Light == Intent.Right,preview ? pixels.AsSpan(EyeCrop.Size) : default);
        Array.Clear(pixels);
        Badge.Text = "";
        string tally = $"左眼 {trial.Left} 次　　右眼 {trial.Right} 次";
        switch (trial.Page)
        {
            case Step.Ready:
                CardText(trial.Loaded ? "已加载当前 TCN" : "本场训练已完成", trial.Notice,
                    trial.Current?.Caption ?? "已完成 CPU 核对", "准备试灯",
                    trial.Loaded ? "不需要重新示范或训练" : "按平时的习惯轻闭和松开",
#if !RETAIN_LESSON
                    Host.Mode == Use.Train ? "试灯结束后可选择保存。未经确认，关闭时会清空本场新模型。" :
#endif
                    "本次只在内存中试灯，不写入模型。切出窗口会停止。", "开始预览", exit:"关闭");
                break;
            case Step.Preview:
                CardText("看清双眼后再开始","看不清或出现其他人时，请停止。",
                    "保持平时的姿势","正在寻找双眼","不用刻意睁大眼睛","确认后开始自由试灯。",
                    "看清了，开始试灯",exit:"停止并清空");
                MainButton.IsEnabled &= view.Stable;
                Badge.Text = $"预览  {view.Seconds} 秒";
                break;
            case Step.Lights:
                CardText("按平时的习惯自由试灯","正常眨眼，也可以试试左右换眼。","","正在结束试灯","",
                    view.Missing ? "正在寻找双眼。重新定位后先自然放松。" : "CPU 识别。只看这两盏灯，不用配合提示。",
                    lights ? "结束试灯" : "",exit:"停止并清空");
                MainButton.IsEnabled &= view.Ready;
                if (lights) Badge.Text = $"剩 {view.Seconds} 秒";
                break;
            case Step.Releasing:
                CardText("试灯结束","","请稍候","正在结束取景","","等待本场资源释放。");
                break;
#if !RETAIN_LESSON
            case Step.Offer:
                CardText("要保留这次的 TCN 吗",trial.Notice,"本次试灯亮起次数",tally,
                    "保存后，下次可直接加载这版","还没有保存。选择不保存或关闭，将清空本场新模型。",
                    "查看保存选项","不保存，看结果");
                break;
            case Step.Confirm:
                CardText("确认保存并使用这版 TCN 吗","只保存模型和必要版本信息，按当前 Windows 用户加密。",
                    trial.Current is {} v ? "当前版    " + v.Caption : "目前没有启用的 TCN",
                    "另存为新版","下次试灯默认使用这版，可在版本管理里回退。",
                    "原有版本均保留。保存的版本会保留到你主动删除。", "确认保存并使用","返回");
                break;
            case Step.Saving:
                CardText("正在另存","","请稍候","正在核对新版","核对通过后才切换。","",exit:"关闭");
                break;
#endif
            case Step.Done:
                CardText(trial.Saved.HasValue ? "已保存并设为当前 TCN" : "试灯结束",
                    trial.Saved is {} s ? "当前版    " + s.Caption : trial.Loaded ? "本机版本没有变化。" :
                    "本场新模型已清空，没有保存。","本次试灯亮起次数",tally,trial.CheckText,
                    "仅在你主动交回时提供本次汇总，不传眼图或模型。","交给助手并关闭",exit:"仅关闭");
                break;
            default:
                CardText(trial.Page == Step.Failed ? "本次操作未完成" : "已停止",trial.Failure,
                    trial.Saved.HasValue ? "确认的版本已保存" : "没有更改当前版",
                    trial.Clean ? "已清空本场内存" : "正在清空","未交回结果。","",exit:"关闭");
                break;
        }
        if (closing && trial.Clean && Empty)
        {
            Ended = true;
            tick.Stop();
            if (Host.Claimed) Dispatcher.BeginInvoke(Close);
        }
    }

    private void Press(Button b) => down = b.IsEnabled && trial.CanClick ? (b,trial.Serial) : null;
    private void Choose(Button b)
    {
        var press = down;
        down = null;
        if (closing || Ended || !b.IsEnabled || b.Visibility != Visibility.Visible ||
            Host.Claimed && !IsActive || press is not {} p || p.Button != b) return;
        if (trial.Click(p.Serial,b == SecondButton,open) is {} result)
        {
            Shared = result;
            RequestClose();
        }
        else Refresh();
    }
    private void Primary(object sender,RoutedEventArgs e) => Choose(MainButton);
    private void Secondary(object sender,RoutedEventArgs e) => Choose(SecondButton);
    private void Leave(object sender,RoutedEventArgs e) => RequestClose();
    internal void RequestClose()
    {
        if (Ended || closing) return;
        closing = true;
        down = null;
        trial.Stop();
        Refresh();
    }
    internal void Release()
    {
        tick.Stop();
        trial.Dispose();
        down = null;
        LeftTile.Display("本人左眼",false);
        RightTile.Display("本人右眼",false);
        Array.Clear(pixels);
        Ended = true;
    }
#if TCN_FIXTURE
    internal Trial FixtureTrial => trial;
    internal void Click(Button b, bool stale = false)
    {
        if (IsLoaded || Host.Claimed) throw new InvalidOperationException();
        if (!stale) Press(b);
        if (b.IsEnabled && b.Visibility == Visibility.Visible)
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
#endif
}
