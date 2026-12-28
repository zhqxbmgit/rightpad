using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

internal sealed partial class GuideWindow : Window
{
    private readonly Session session;
    private Guide Book => session.Book;
    private readonly bool offline;
    private readonly DispatcherTimer tick = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly float[] display = new float[EyeCrop.Pair];
    private readonly Button[] cards = new Button[Guide.Total];
    private readonly ChoiceRow[] choices = new ChoiceRow[CandidatePicker.PageSize];
    private readonly TextBlock[] labels = new TextBlock[Guide.Total];
    private readonly TextBlock[] answers = new TextBlock[3];
    private readonly TextBlock[] explanations = new TextBlock[3];
    private Brush Mint => (Brush)Resources["Mint"];
    private Brush Sky => (Brush)Resources["Sky"];
    private Brush Muted => (Brush)Resources["Muted"];
    private Brush Soft => (Brush)Resources["Soft"];
    private View? press;
    private long showSearchAfter;
    internal bool Searching => Card.Visibility == Visibility.Visible &&
        Prompt.Visibility == Visibility.Visible && Shown.Page == Page.Preview;
    private bool closing, allowClose, inactive;
    internal View Shown { get; private set; }
    internal bool Empty => LeftTile.Clear && RightTile.Clear && display.AsSpan().IndexOfAnyExcept(0f) < 0 &&
        choices.All(row => row.Empty);
    internal bool FixtureWiped => offline && Empty && choices.All(row => row.FixtureWiped());
    internal bool Ended => allowClose;
    internal bool Failed { get; private set; }
    internal string? SharedResult { get; private set; }

    internal GuideWindow(Session owner, bool generated)
    {
        session = owner;
        offline = generated;
        if (generated == Entry.Claimed) throw new InvalidOperationException("Window source");
        InitializeComponent();
        Width = Math.Min(1070, SystemParameters.WorkArea.Width * .96);
        Height = Math.Min(750, SystemParameters.WorkArea.Height * .95);
        if (generated) Tagline.Text = "构造示例";
        CreateCards();
        PreviewMouseLeftButtonDown += (_, _) => press = Shown;
        Deactivated += (_, _) => LoseFocus();
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) LoseFocus(); };
        Closing += (_, e) =>
        {
            if (allowClose) return;
            e.Cancel = true;
            RequestClose();
        };
        Closed += (_, _) => tick.Stop();
        tick.Tick += (_, _) => Refresh();
        if (!offline) Loaded += (_, _) => tick.Start();
        Refresh();
    }

    private static string NameOf(Intent i) => i switch
        { Intent.Left => "左眼", Intent.Right => "右眼", _ => "自然观看" };
    private static TextBlock Label(string text, int size, Brush ink) => new()
    {
        Text = text, FontSize = size, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center,
        FontWeight = FontWeights.SemiBold
    };

    private void CreateCards()
    {
        int n = 0;
        foreach (var (name, detail) in new[] {
            ("先看预览", "确认左右和清晰度。看不清就停，保持平时的姿势。"),
            ("跟着提示", "自然眨眼。轻闭一次就放松，另一只眼跟着眯也可以。"),
            ("看图选一组", "摄像头关闭后，每次轻闭选一组。不确定就排除。")
        })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Border { CornerRadius = new(14), Width = 58, Height = 54, Background = Soft,
                Child = Label((++n).ToString("00"), 22, Sky) });
            row.Children.Add(new TextBlock { Text = name, FontSize = 25, FontWeight = FontWeights.SemiBold,
                Width = 139, Margin = new(24, 0, 0, 0) });
            row.Children.Add(new TextBlock { Text = detail, Foreground = Muted, FontSize = 22 });
            Instructions.Children.Add(row);
        }
        for (int i = 0; i < choices.Length; i++)
        {
            int slot = i;
            var row = choices[i] = new ChoiceRow(Mint);
            row.Button.Click += (_, _) =>
            {
                if (AcceptPress() && Shown.Page == Page.Pick) Book.Decide(Shown.Candidate, slot);
                Refresh();
            };
            Options.Children.Add(row.Button);
        }
        for (int i = 0; i < Guide.Total; i++)
        {
            var row = new StackPanel();
            row.Children.Add(Label($"{i+1:00}   {NameOf(Guide.At(i))}", 25, Brushes.White));
            var label = labels[i] = Label("", 20, Mint);
            label.Margin = new(0, 11, 0, 0);
            row.Children.Add(label);
            var card = cards[i] = new Button { Content = row, Margin = new(7), Tag = i };
            card.Click += Edit;
            Rows.Children.Add(card);
        }
        foreach (var role in new[] { Intent.Left, Intent.Right, Intent.None })
        {
            var row = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(Label(NameOf(role), 26, Muted));
            var answer = answers[(int)role] = Label("", 37, Mint);
            answer.Margin = new(0, 20, 0, 0);
            row.Children.Add(answer);
            var explanation = explanations[(int)role] = Label("", 20, Muted);
            explanation.TextAlignment = TextAlignment.Center;
            explanation.Height = 58;
            explanation.Margin = new(0, 14, 0, 0);
            row.Children.Add(explanation);
            Results.Children.Add(row);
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
        MainButton.Content = main;
        SecondButton.Content = secondary;
        MainButton.IsEnabled = enable;
        bool quiet = Shown.Running || Shown.Page == Page.Pick || !enable;
        MainButton.Background = quiet ? Soft : Mint;
        MainButton.Foreground = quiet ? Brushes.White : (Brush)ExitButton.Background;
        Show(MainButton, main.Length != 0);
        Show(SecondButton, secondary.Length != 0);
    }

    private void ClearTiles(bool keepChoices = false)
    {
        Array.Clear(display);
        LeftTile.Display("左眼", false);
        RightTile.Display("右眼", false);
        if (!keepChoices) foreach (var row in choices) row.Clear();
    }

    private void PaintChoices(View v)
    {
        PickTitle.Text = $"第 {v.Index+1} 段　轻闭{NameOf(v.Intention)}";
        bool left = v.Intention == Intent.Left;
        PickLeft.Text = left ? "本人左眼  ·  轻闭" : "本人左眼";
        PickRight.Text = left ? "本人右眼" : "本人右眼  ·  轻闭";
        PickLeft.Foreground = left ? Mint : Muted;
        PickRight.Foreground = left ? Muted : Mint;
        for (int i = 0; i < choices.Length; i++)
        {
            try
            {
                if (Book.CopyOption(v.Candidate, i, display))
                    choices[i].Paint(v.Offset+i, v.Chosen == v.Offset+i, display);
                else choices[i].Clear();
            }
            finally { Array.Clear(display); }
        }
        Buttons("停止并清空", "都不合适，排除这段",
            v.Offers <= choices.Length ? "" : v.Offset == 0 ? $"再看 {v.Offers-choices.Length} 组" : "看前 3 组");
    }

    internal void Refresh()
    {
        if (allowClose) return;
        var old = Shown;
        View v = Shown = Book.Pulse(display);
        if (v.Page != Page.Welcome) session.Protect();
        if (v.Page == Page.Fault || session.Failure != null) Failed = true;
        if (v.Terminal && v.Page != Page.Done && session.Completion.IsCompleted && closing)
        {
            allowClose = true;
            tick.Stop();
            ClearTiles();
            if (!offline) Dispatcher.BeginInvoke(Close);
            return;
        }
        bool preview = v.CanStart;
        if (v.Page != Page.Preview) showSearchAfter = 0;
        else if (preview) showSearchAfter = v.Now + 450_000;
        bool waiting = !preview && v.Page == Page.Preview && v.Now < showSearchAfter;
        if (preview)
        {
            LeftTile.Display("本人左眼", false, display.AsSpan(0, EyeCrop.Size));
            RightTile.Display("本人右眼", false, display.AsSpan(EyeCrop.Size));
            Array.Clear(display);
        }
        else ClearTiles(v.Page == Page.Pick);
        string remaining = $"摄像头已关闭  ·  剩 {Math.Ceiling(v.Remaining / 1e6)} 秒";
        if (v.Page == Page.Pick) PickTime.Text = remaining;
        if (v.Running)
        {
            long offset = v.Page == Page.Settle ? 0 : v.Page == Page.Cue ? Guide.SettleUs : Guide.SettleUs + Guide.CueUs;
            double progress = (v.Now - v.Began + offset) / (double)(Guide.SettleUs + Guide.CueUs + Guide.RelaxUs);
            Bar.Width = 892 * Math.Clamp(progress, 0, 1);
        }
        bool canSkip = v.Page != Page.Settle || v.Now - v.Began >= 450_000;
        bool changed = old.Page != v.Page || old.Index != v.Index || old.Candidate != v.Candidate ||
            (v.Running && canSkip != MainButton.IsEnabled) ||
            old.Omit != v.Omit || old.Reason != v.Reason || Headline.Text.Length == 0;
        if (!changed && !v.Terminal && v.Page != Page.Preview && v.Page != Page.Review) return;
        Show(Instructions, v.Page == Page.Welcome);
        Show(Pair, preview);
        Show(Waiting, waiting);
        Show(Heading, v.Page != Page.Pick);
        Show(Note, v.Page != Page.Pick);
        Show(Picking, v.Page == Page.Pick);
        Show(Card, !preview && !waiting && v.Page is not (Page.Review or Page.Pick));
        Show(Rows, v.Page == Page.Review);
        Show(Progress, v.Running);
        Show(Prompt, false);
        Show(Results, v.Page == Page.Done);

        switch (v.Page)
        {
            case Page.Welcome:
                TitleLine("先试一轮双眼示范", "只检查每次动作能否找到对应的双眼画面。", "6 段  ·  约 27 秒",
                    "摄像头尚未打开。眼图用后清空，最后可以将结果文字交给助手。");
                Buttons("退出", "打开摄像头，先预览");
                break;
            case Page.Preview:
                string title = v.Reason switch { Reason.Rest => "已暂停，本段可以重新开始",
                    Reason.Lost => $"{v.Interruption}，刚才那段已排除", _ => "看一看左右和清晰度" };
                int left = (int)Math.Ceiling(Math.Min(v.Remaining, Guide.PreviewUs - (v.Now - v.Began)) / 1e6);
                TitleLine(title, "按你自己的左右显示。看不清、方向有误或出现其他人时，请停止。",
                    $"预览  {left} 秒", "本页只预览。确认前的画面不会进入示范，离开窗口会停止并清空。");
                if (!preview && !waiting) Center("保持平时的姿势", "正在寻找双眼", "不用睁大眼睛，准备好后再点开始");
                Buttons("停止并清空", v.Reason == Reason.First ? "看清了，开始示范" : $"看清了，从第 {v.Index+1} 段继续",
                    enable: preview);
                break;
            case Page.Settle:
            case Page.Cue:
            case Page.Relax:
                TitleLine("跟着中间的提示做", "正常眨眼就好，不需要用力，也不用一直闭着。", $"第 {v.Index+1} 段  /  共 6 段",
                    "休息会回到预览，本段可以重来。跳过的段会直接排除。");
                if (v.Page == Page.Settle) Center("准备", "自然看屏幕", "等下一条提示");
                else if (v.Page == Page.Relax) Center("放松", "自然看屏幕", "这一段不用再做了");
                else if (v.Intention == Intent.None) Center("自然观看", "照常看屏幕", "想眨眼时就眨眼", true);
                else Center("只做一次", $"轻闭{NameOf(v.Intention)}一次", "随即放松，另一只眼跟着眯也可以", true);
                Buttons("停止并清空", "跳过本段", "休息一下", canSkip);
                break;
            case Page.Releasing:
                TitleLine("示范结束", "正在关闭摄像头和定位程序。", "", "关闭完成后再确认，不需要继续做动作。");
                Center("请稍候", "可以休息了", "正在检查设备是否已经释放");
                Buttons("停止并清空");
                break;
            case Page.Pick:
                PaintChoices(v);
                break;
            case Page.Review:
                TitleLine("最后确认一下", "点左眼或右眼可以重选或排除。自然观看时正常眨眼也可以保留。", remaining,
                    "已排除的段不能恢复。确认只用于本场配对，随后清空眼图。");
                for (int i = 0; i < cards.Length; i++)
                {
                    bool excluded = (v.Omit & (1 << i)) != 0;
                    cards[i].IsEnabled = !excluded;
                    labels[i].Text = Book.ReviewText(i);
                    labels[i].Foreground = excluded ? Muted : Mint;
                    AutomationProperties.SetName(cards[i], $"第{i+1}段 {NameOf(Guide.At(i))} {labels[i].Text}");
                }
                Buttons("停止并清空", "确认余下各段", "全部排除", enable:
                    v.Omit != (1 << Guide.Total) - 1 && v.Ready);
                break;
            case Page.Done:
                TitleLine(v.Reviewed == 0 ? "已全部排除" : "这轮结束了",
                    v.Reviewed == 0 ? "这轮没有纳入任何片段，可以直接关闭。" : "每项找到一次对应画面就算已配对。待核对的项目不用现在重做。", "眼图已清空",
                    v.Reviewed == 0 ? "没有交给助手任何结果。" :
                    "只把上面的状态和原因交给助手，文字会进入本次对话。无需截图。");
                foreach (var role in Enum.GetValues<Intent>())
                {
                    var box = answers[(int)role];
                    box.Text = v.Paired(role) ? "已配对" : (v.Reviewed & (1 << (int)role)) != 0 ? "待核对" : "未纳入";
                    box.Foreground = v.Paired(role) ? Mint : Sky;
                    var explanation = explanations[(int)role];
                    explanation.Text = Book.Detail(role);
                    Show(explanation, v.Reviewed != 0 && v.Included != 7);
                }
                if (v.Reviewed == 0) Buttons("关闭");
                else Buttons("仅关闭", "交给助手并关闭", enable: v.Now-v.Began >= 500_000);
                break;
            default:
                TitleLine(Failed ? "这轮未能完成" : "示范已停止", "本次示范片段已清空，无需继续做动作。", "",
                    Failed ? "请关闭窗口，等待检查本次程序退出情况。" : "需要再试时，另行开始一场。");
                Center("短示范", !session.Completion.IsCompleted ? "正在结束" : Failed ? "需要检查" : "已停止",
                    !session.Completion.IsCompleted ? "正在等待工作程序退出" : "可以关闭窗口");
                Buttons("关闭");
                break;
        }
    }

    private bool AcceptPress()
    {
        var down = press;
        press = null;
        if (closing || inactive || !offline && !IsActive || !down.HasValue) return false;
        var v = down.Value;
        if (v.Page is Page.Pick or Page.Review or Page.Done && !v.Ready) return false;
        var live = Book.Snapshot;
        return (v.Page == Shown.Page && live.Page == Shown.Page || v.Running && live.Running && Shown.Running) &&
            live.Index == v.Index &&
            live.Candidate == v.Candidate && v.Index == Shown.Index && v.Candidate == Shown.Candidate;
    }
    private void Primary(object sender, RoutedEventArgs e)
    {
        if (!MainButton.IsEnabled || !AcceptPress()) return;
        switch (Shown.Page)
        {
            case Page.Welcome: session.Start(); break;
            case Page.Preview: Book.ConfirmPreview(Shown.Candidate); break;
            case Page.Pick: Book.Decide(Shown.Candidate, null); break;
            case Page.Review: Book.Confirm(true); break;
            case Page.Done:
                if (Shown.Reviewed == 0 || !session.Completion.IsCompletedSuccessfully ||
                    session.Failure != null || !Empty || Failed) return;
                SharedResult = Book.VisibleResult();
                RequestClose();
                return;
            default: if (Shown.Running) Book.Skip(Shown.Index); break;
        }
        Refresh();
    }
    private void Secondary(object sender, RoutedEventArgs e)
    {
        if (!AcceptPress()) return;
        if (Shown.Running) Book.Pause(Shown.Index);
        else if (Shown.Page == Page.Pick) Book.Flip(Shown.Candidate);
        else if (Shown.Page == Page.Review) Book.Confirm(false);
        Refresh();
    }
    private void Edit(object sender, RoutedEventArgs e)
    {
        if (AcceptPress() && Shown.Page == Page.Review) Book.Edit(Shown.Candidate, (int)((Button)sender).Tag);
        Refresh();
    }

    // Direct routed events in detached fixture windows only. No mouse APIs.
    internal void TestClick(int which, View? began = null)
    {
        if (!offline || IsLoaded) throw new InvalidOperationException("Detached fixture required");
        var button = which switch { -1 => ExitButton, -2 => MainButton, -3 => SecondButton,
            _ when Shown.Page == Page.Pick => choices[which].Button, _ => cards[which] };
        if (button.Visibility != Visibility.Visible || !button.IsEnabled) return;
        press = began ?? Shown;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    private void Leave(object sender, RoutedEventArgs e) => RequestClose();
    internal void LoseFocus()
    {
        if (Shown.Page == Page.Welcome || allowClose) return;
        inactive = true;
        RequestClose();
    }
    internal void RequestClose()
    {
        if (allowClose) return;
        closing = true;
        press = null;
        session.Stop();
        ClearTiles();
        Refresh();
    }
}
