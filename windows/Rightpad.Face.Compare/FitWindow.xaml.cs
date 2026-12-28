using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.Binocular;

using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

internal sealed partial class FitWindow : Window
{
    private readonly FitRun run;
    private readonly bool offline;
    private readonly DispatcherTimer tick = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly float[] display = new float[EyeCrop.Pair];
    private readonly ChoiceRow[] choices = new ChoiceRow[CandidatePicker.PageSize];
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
    internal bool Empty => LeftTile.Clear && RightTile.Clear && display.AsSpan().IndexOfAnyExcept(0f) < 0 &&
        choices.All(c => c.Empty);
    internal bool FixtureWiped => offline && Empty && choices.All(c => c.FixtureWiped());

    internal FitWindow(FitRun owner)
    {
        run = owner;
        offline = !Host.Claimed;
        InitializeComponent();
        Width = Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height = Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Privacy.Text = run.Standalone ? "CPU 识别   ·   不保存眼图   ·   不发送按键" :
            run.CanSave ? "眼图只在内存   ·   保存模型需确认   ·   不发送按键" :
            "仅本机内存   ·   不保存眼图或模型   ·   不发送按键";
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

    private static string NameOf(Intent side) => side switch
        { Intent.Left => "左眼", Intent.Right => "右眼", _ => "自然观看" };

    private static TextBlock Label(string text, int size, Brush ink) => new()
    {
        Text = text, FontSize = size, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center,
        FontWeight = FontWeights.SemiBold
    };

    private void CreateCards()
    {
        int n = 0;
        (string,string)[] steps = run.Standalone ?
        [
            ("当前模型", "已在本机加载。直接使用 CPU 识别，不重新训练。"),
            ("确认预览", "按自己的左右看清双眼，再点开始。"),
            ("自由试灯", "可轻闭、保持、松开、普通眨眼，随时能停止。")
        ] :
        [
            ("自然做动作", "轻闭一次就放松，另一只眼跟着眯也可以。"),
            ("当场选图", "只看刚刚这一次。可以重做、跳过或再做一轮。"),
            ("自动比较", "训练后跟提示做一次检查。只试推荐的一版。")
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
        for (int i=0; i<choices.Length; i++)
        {
            int slot = i;
            var row = choices[slot] = new ChoiceRow(Mint);
            row.Button.Click += (_,_) =>
            {
                if (Accept() && Shown.Stage == Stage.Pick) run.Choose(Shown.Token,slot);
                Refresh();
            };
            Options.Children.Add(row.Button);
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
        ExitButton.Content = run.Standalone && exit=="停止并清空" ? "停止试灯" : exit;
        Show(RetryButton, Shown.Stage==Stage.Pick);
        SecondButton.IsEnabled = true;
        MainButton.Content = main;
        SecondButton.Content = secondary;
        MainButton.IsEnabled = enable;
        bool quiet = Shown.Running || Shown.Stage == Stage.Pick || !enable;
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
        PickTitle.Text = $"刚才的第 {v.Index+1} 段　轻闭{NameOf(v.Target)}";
        bool left = v.Target == Intent.Left;
        PickLeft.Text = left ? "本人左眼  ·  轻闭" : "本人左眼";
        PickRight.Text = left ? "本人右眼" : "本人右眼  ·  轻闭";
        PickLeft.Foreground = left ? Mint : Muted;
        PickRight.Foreground = left ? Muted : Mint;
        for (int i = 0; i < choices.Length; i++)
        {
            try
            {
                if (run.CopyOption(v.Token, i, display))
                    choices[i].Paint(v.Offset+i, false, display);
                else choices[i].Clear();
            }
            finally { Array.Clear(display); }
        }
        Buttons("停止并清空", "跳过这次",
            v.Offers <= choices.Length ? "" : v.Offset == 0 ? $"再看 {v.Offers-choices.Length} 组" : "看前 3 组");
    }

    private static string Missing(int left,int right,int normal)
    {
        var needs=new List<string>();
        if(left<4) needs.Add($"左眼 {4-left} 次");
        if(right<4) needs.Add($"右眼 {4-right} 次");
        if(normal<2) needs.Add($"自然观看 {2-normal} 段");
        return "还差"+string.Join("、",needs);
    }

    private void Review(View v)
    {
        var count = run.Counts();
        TitleLine($"第 {run.Round} 轮已完成", "摄像头已关闭。可以休息，切出窗口会结束并清空。", $"剩 {v.Seconds} 秒",
            "累计至少需要左右眼各 4 次、自然观看 2 段。后面的检查动作只用来比较。");
        Center("本场累计",$"左眼 {count.Left} 次　右眼 {count.Right} 次",
            $"自然观看 {count.Natural} 段　·　"+(count.Enough ? "可以训练了" : run.CanExtend ? Missing(count.Left,count.Right,count.Natural) : "示范不足，无法训练"),true);
        Buttons("停止并清空",count.Enough ? "确认并训练" : "",run.CanExtend ? "再做一轮" : "",
            v.Ready && run.Settled);
        SecondButton.IsEnabled=v.Ready && run.Settled;
    }

    private static string Result(Method? method) => method switch
    {
        Method.Manual => "你选的一张",
        Method.Automatic => "程序选的一张",
        Method.Neighbours => "你选的一张和相邻画面",
        _ => "无推荐"
    };

    internal void Refresh()
    {
        if (Ended) return;
        var old = Shown;
        var v = Shown = run.Pulse(display);
        Tagline.Text = (offline ? "构造示例  ·  " : "") + (run.Standalone ? "独立试灯" :
            v.Stage is Stage.LampPreview or Stage.Lighting or Stage.Finishing ? "试灯" :
            v.Stage is Stage.Done or Stage.ConfirmSave ? "本场结果" : v.Stage==Stage.ExamReady || v.Exam ? "独立检查" : $"第 {run.Round} 轮");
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
        else ClearTiles(v.Stage == Stage.Pick);
        if (v.Running)
        {
            long duration = v.Stage==Stage.Settle ? Lesson.Settle :
                v.Stage==Stage.Cue ? (v.Exam ? v.Question.Length : Lesson.Cue) : (v.Exam ? 1_250_000 : Lesson.Relax);
            double progress = (v.Now-v.Began) / (double)duration;
            Bar.Width = 892 * Math.Clamp(progress,0,1);
        }
        if (v.Stage == Stage.Pick)
        {
            PickTime.Text = $"摄像头连接中，暂停采样  ·  剩 {v.Seconds} 秒";
            if (old.Stage == Stage.Pick && old.Token == v.Token && v.Offers>0) return;
        }
        if (!v.Ended && !v.Preview && !lighting && v.Stage != Stage.Review &&
            old.Token == v.Token && old.Stage == v.Stage && old.Ready == v.Ready &&
            old.Pass==v.Pass && old.Seconds == v.Seconds && Headline.Text.Length != 0) return;
        Show(Instructions,v.Stage == Stage.Welcome);
        Show(Pair,preview || lighting);
        Show(Heading,v.Stage != Stage.Pick);
        Show(Note,v.Stage != Stage.Pick);
        Show(Picking,v.Stage == Stage.Pick);
        Show(Waiting,quiet);
        Show(Card,!preview && !quiet && !lighting && v.Stage != Stage.Pick);
        Show(Progress,v.Running);
        Show(Prompt,false);
        switch (v.Stage)
        {
            case Stage.Welcome:
                if (run.Standalone)
                    TitleLine("使用已保存的模型", "准备好后再开摄像头。预览画面不会用于训练。", "约 1 分钟",
                        "只看两盏灯。切出窗口会停止试灯，不会更改已保存的版本。");
                else
                    TitleLine("按平时的习惯做示范", run.CanExtend ?
                        $"每轮 13 段，最多 {run.RoundLimit} 轮。做完一轮就能选是否继续。" :
                        "确认看清双眼后，再按提示做示范。", "每轮最多选 10 次",
                        "选图时摄像头仍连接。三版分别用你选的、程序选的、你选的加附近画面。");
                Buttons("退出", "打开摄像头，先预览");
                break;
            case Stage.Between:
                TitleLine("可以休息一下", "上一轮已确认，眼图只留在本场内存中。", $"剩 {v.Seconds} 秒",
                    "点开预览并确认才继续。切出窗口、停止或超时会清空全部轮次。");
                Center("摄像头已关闭",$"准备第 {run.Round} 轮","按平常的姿势就好，不用刻意改变位置",true);
                Buttons("停止并清空","打开下一轮预览",enable:v.Ready);
                break;
            case Stage.Preview:
            case Stage.LampPreview:
                bool second = v.Stage == Stage.LampPreview;
                string title = second ? "试灯前再看一眼" :
                    v.Reason.Length == 0 ? "看一看左右和清晰度" : v.Reason;
                TitleLine(title, "按你自己的左右显示。看不清、方向有误或有其他人时请停止。",
                    $"预览  {v.Seconds} 秒", second ? "确认后开始计时。自由操作约一分钟，只看灯，不会发送按键。" :
                    "本页只预览。确认前的画面不会进入训练。切出窗口会停止并清空。");
                if (!preview && !quiet) Center("保持平时的姿势", "正在寻找双眼", "不用睁大眼睛，准备好再点开始");
                Buttons("停止并清空",second ? "看清了，开始试灯" : v.Exam ? "看清了，开始检查" : v.Index == 0 ? "看清了，开始示范" :
                    $"看清了，从第 {v.Index+1} 段继续", secondary:v.Reason.Length>0 ? "跳过本段" : "", enable:preview);
                break;
            case Stage.Settle:
            case Stage.Cue:
            case Stage.Relax:
                TitleLine(v.Exam ? "只跟提示做，无需选图" : "跟着中间的提示做",
                    v.Exam ? "按平时的习惯做，看到放松就松开。" : "正常眨眼就好，不需要用力，也不用一直闭着。",
                    $"第 {v.Index+1} 段  /  共 {(v.Exam ? Rightpad.Face.PersonalFit.Prompt.Schedule.Length : Lesson.Count)} 段",
                    v.Exam ? "休息可重做本段。跳过必需动作可能无法推荐。" : "休息可重做本段。跳过的段不会用于训练。");
                bool twice=v.Exam && v.Question.Kind==TaskKind.Twice;
                if (v.Stage == Stage.Settle) Center("准备", "自然看屏幕", "等下一条提示");
                else if (v.Stage == Stage.Relax) Center("放松", "自然看屏幕", twice && v.Pass==1 ? "等下一次提示" : "这一段不用再做了");
                else if(v.Exam && v.Question.Kind==TaskKind.Blink) Center("照常眨眼","双眼眨一下","自然放松就好",true);
                else if(v.Exam && v.Question.Kind==TaskKind.Hold) Center("保持到提示放松",$"轻闭{NameOf(v.Target)}保持","不用用力，看到放松再松开",true);
                else if (v.Target == Intent.None) Center("自然观看", "照常看屏幕", "可以像平时一样眨眼",true);
                else Center(twice ? $"分两次  ·  第 {v.Pass} 次" : "只做一次", $"轻闭{NameOf(v.Target)}一次", "随即放松，另一只眼跟着眯也可以",true);
                Buttons("停止并清空","跳过本段","休息一下",v.Ready);
                break;
            case Stage.Releasing:
            case Stage.Finishing:
                TitleLine("可以休息了", "正在关闭摄像头和定位程序。", "", "不需要再做动作。");
                Center("请稍候","正在结束取景","等待设备释放");
                Buttons("停止并清空");
                break;
            case Stage.Pick:
                if(v.Offers>0) PaintChoices(v);
                else
                {
                    Show(Picking,false);
                    Show(Card,true);
                    Show(Heading,true);
                    Show(Note,true);
                    TitleLine("本段没有清晰的候选图","摄像头连接中，已暂停采样。",$"剩 {v.Seconds} 秒","不用补做之前的动作。");
                    Center("第 "+(v.Index+1)+" 段",NameOf(v.Target),"可以只重做这一次");
                    Buttons("停止并清空","跳过这次");
                }
                break;
            case Stage.Review:
                Review(v);
                break;
            case Stage.Training:
                TitleLine("已确认示范", "只用保留的片段，依次训练三版。", "摄像头已关闭", "请稍等，保持窗口在前面。点停止会放弃这次训练。");
                Center("RTX 4080 SUPER",$"正在训练第 {v.Pass} 版  /  3","完成后会提示你开始检查",true);
                Buttons("停止并清空");
                break;
            case Stage.ExamReady:
                TitleLine("三版已训练完成","接下来按提示轻闭、保持、放松、眨眼。",$"剩 {v.Seconds} 秒",
                    "摄像头已关闭。点开预览并确认后才开始检查，画面只用于比较。");
                Center("约一分钟  ·  无需选图","再做一组新动作","三版看同一组动作，程序自动比较",true);
                Buttons("停止并清空","打开检查预览",enable:v.Ready && run.Settled);
                break;
            case Stage.Ranking:
                TitleLine("正在比较三版","同一组动作由 CPU 分别检查。","摄像头已关闭","请保持窗口在前面。");
                Center("优先排除误触与错侧","正在比较","检查眼图用后清空",true);
                Buttons("停止并清空");
                break;
            case Stage.Trained:
                TitleLine("只试推荐的这一版", "试试自然轻闭、保持、松开和普通眨眼。", "摄像头已关闭",
                    $"试灯预览由你启动。不会自动保存模型。{v.Seconds} 秒内没有选择会清空。");
                Center("本场推荐",Result(v.Winner),"检查结果接近时优先沿用你选的一张",true);
                Buttons("停止并清空", "打开试灯预览",enable:v.Ready && run.Settled);
                break;
            case Stage.Lighting:
                TitleLine("按平时的习惯自由试灯", "左右眼各试一试，也可以正常眨眼。", $"剩 {v.Seconds} 秒",
                    v.Notice ? "正在寻找双眼。重新定位后先自然放松。" : "CPU 识别。只看这两盏灯，不用配合提示。");
                Buttons("停止并清空","结束试灯",enable:v.Ready);
                break;
            case Stage.ConfirmSave:
                TitleLine("把这版模型留在本机", "仅保存模型和版本信息，不保存眼图、视频、分数或数字对照。", $"剩 {v.Seconds} 秒",
                    "按当前 Windows 用户加密。旧版保留，可在版本管理中回退或删除。");
                Center("本机双眼试灯","保存并使用这版","保留到你主动删除  ·  %LOCALAPPDATA%\\Rightpad.EyeModels",true);
                Buttons("不保存并关闭","确认保存并使用","不保存，看结果",v.Ready);
                break;
            case Stage.Done when run.Pending:
                TitleLine("试灯结束，留下这版吗", "摄像头和训练程序已关闭。选保存后还有一步确认。", $"剩 {v.Seconds} 秒",
                    "眼图已清空。关闭、切出或超时会放弃这版，原有模型不变。");
                Center("以刚才的实际体验为准","这版用着顺手吗",Result(v.Winner),true);
                Buttons("不保存并关闭","查看保存选项",enable:v.Ready && run.Settled && Empty);
                break;
            case Stage.Done when run.Standalone:
                TitleLine("本次试灯结束", "摄像头和定位程序已关闭。", "已停止", "已保存的模型未改变。");
                Center("仅在本机识别","可以关闭了","没有采集训练样本，没有发送按键",true);
                Buttons("关闭");
                break;
            case Stage.Done:
                string? missing = run.Shortage;
                string outcome = missing != null ? "本场未推荐" : "已结束试灯";
                TitleLine(run.Saved switch { true => "已保存为当前版", false => "未能保存，原版不变", _ => "本场结束，未保存" },
                    "可以直接关闭，也可以把推荐方式或无推荐交给助手。","眼图已清空",
                    "只交付结果文字。不会发送眼图、分数或模型，无需截图。");
                Center("本场结果",outcome,missing ?? Result(v.Winner),true);
                Buttons("仅关闭","交给助手并关闭",enable:v.Ready && run.Clear);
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
        if (down.Stage is Stage.Pick or Stage.Review or Stage.ExamReady or Stage.Trained or Stage.Lighting or Stage.Done or Stage.Between or Stage.ConfirmSave && !down.Ready)
            return false;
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
            case Stage.Between: run.Resume(Shown.Token); break;
            case Stage.ConfirmSave: if (!Failed && Empty) run.ConfirmSave(Shown.Token,true); break;
            case Stage.Preview: case Stage.LampPreview: run.ConfirmPreview(Shown.Token); break;
            case Stage.Pick: run.Choose(Shown.Token,null); break;
            case Stage.Review: run.Train(Shown.Token); break;
            case Stage.ExamReady: run.StartExam(Shown.Token); break;
            case Stage.Trained: run.StartLampPreview(Shown.Token); break;
            case Stage.Lighting: run.Finish(Shown.Token); break;
            case Stage.Done:
                if (run.Standalone) return;
                if (run.Pending && Empty && !Failed) { run.AskToSave(Shown.Token); break; }
                if (!run.Clear || !Empty || Failed) return;
                Shared = "RESULT PICK=" + (Shown.Winner?.ToString() ?? "None");
                RequestClose();
                return;
            default: if (Shown.Running) run.PauseOrSkip(Shown.Token,true); break;
        }
        Refresh();
    }

    private void Retry(object sender, RoutedEventArgs e)
    {
        if(!Accept() || Shown.Stage!=Stage.Pick) return;
        run.PauseOrSkip(Shown.Token,false);
        Refresh();
    }

    private void Secondary(object sender, RoutedEventArgs e)
    {
        if (!Accept()) return;
        if (Shown.Running) run.PauseOrSkip(Shown.Token,false);
        else if (Shown.Stage == Stage.Preview) run.PauseOrSkip(Shown.Token,true);
        else if (Shown.Stage == Stage.Pick) run.More(Shown.Token);
        else if (Shown.Stage == Stage.Review) run.MoreSamples(Shown.Token);
        else if (Shown.Stage == Stage.ConfirmSave) run.ConfirmSave(Shown.Token,false);
        Refresh();
    }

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
            -4 => RetryButton, _ => choices[which].Button
        };
        if (!button.IsEnabled || button.Visibility != Visibility.Visible) return;
        press = down ?? Shown;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
