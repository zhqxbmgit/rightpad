using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.FingerStudy;

public partial class StudyView : UserControl
{
    private const string Reminder = "开始后通过 ADB 读取小米触摸屏，每完成一项自动保存到本机。请让 rightpad 保持前台，避开 B、M。";
    private readonly Records basicRecords;
    private Records records;
    private Lesson[] lessons = Plan.Basic;
    private readonly HashSet<Lesson> skipped = [];
    private readonly Func<IReader> open;
    private readonly List<Trial> trials = [];
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private string? session;
    private Lesson selected;
    private int attempt;
    private bool example;
    private Capture? capture;
    private IReader? reader;
    private CancellationTokenSource? stop;
    private Lesson? Next => lessons.Where(l => !skipped.Contains(l) && !trials.Any(t => t.Lesson == l))
        .Cast<Lesson?>().FirstOrDefault();
    private Brush Mint => (Brush)Resources["Mint"];
    private Brush Muted => (Brush)Resources["Muted"];
    private Brush Gold => (Brush)Resources["Gold"];

    public StudyView() : this(new Records(Records.DefaultRoot), () => new AdbReader(), directions: true) { }

    internal StudyView(Records store, Func<IReader> factory, bool directions = false)
    {
        basicRecords = records = store;
        open = factory;
        InitializeComponent();
        timer.Tick += (_, _) =>
        {
            if (capture is not null && capture.Pulse(reader!.Now)) ShowGuide(capture);
        };
        SetPlan(directions);
    }

    private void SwapPlanClick(object sender, RoutedEventArgs e) => SetPlan(!records.IsDirectional);

    private void SetPlan(bool directions)
    {
        if (capture != null) return;
        records = directions ? basicRecords.Directions() : basicRecords;
        lessons = directions ? Plan.Directions : Plan.Basic;
        session = null;
        trials.Clear();
        skipped.Clear();
        example = false;
        Plot.Show(null);
        Heading.Text = directions ? "右手方向测量   /   第二阶段" : "右手单指运动测量";
        Introduction.Text = directions ? "每个方向，轻松滑一次" : "照平常的方式滑就好";
        HomeAdvice.Text = directions
            ? "不追求距离，也不用对准角度。挪一点点就够了，费力时可以跳过。两项之间可以休息，准备好再落指。"
            : "每项之间都可以休息，准备好再落指。测量中不画轨迹，结束后可以回看，也可以只重测一项。";
        PlanNote.Text = directions ? "一次落指就好，不用抬指再补距离。" : "每项做一次，不要求左右一样远。";
        StartButton.Content = directions ? "开始八方向测量" : "开始六项测量";
        SwapPlan.Content = directions ? "切换到原六项" : "切换到八方向";
        AdjustLegend.Visibility = directions ? Visibility.Collapsed : Visibility.Visible;
        LiveNote.Text = directions ? "只滑一回，能挪一点就够了。费力时可以跳过，已完成的项目会保留。" :
            "可以随时暂停。已完成的项目会保留，这次没做完的动作可以重新来。";
        PlanList.Children.Clear();
        ReviewList.Children.Clear();
        Steps.Children.Clear();
        PlanList.Rows = ReviewList.Rows = lessons.Length;
        for (int i = 0; i < lessons.Length; ++i)
        {
            var lesson = lessons[i];
            var item = Plan.For(lesson);
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock { Text = $"{i + 1:00}", Width = 48, Foreground = Muted, FontSize = 17, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = lesson == Lesson.Adjust ? "→ ↑" : item.Symbol, Width = 61, Foreground = Mint, FontSize = 23, FontFamily = new("Segoe UI Symbol") });
            row.Children.Add(new TextBlock { Text = item.Name, FontSize = 19, VerticalAlignment = VerticalAlignment.Center });
            PlanList.Children.Add(row);
            var button = new Button { Content = $"{i + 1}    {item.Name}", Height = directions ? 43 : 55, HorizontalContentAlignment = HorizontalAlignment.Left };
            button.Click += (_, _) => Select(lesson);
            ReviewList.Children.Add(button);
            Steps.Children.Add(new Border { Margin = new Thickness(3, 0, 3, 0), CornerRadius = new CornerRadius(3) });
        }
        ShowHome();
    }

    private void Page(FrameworkElement show, string label)
    {
        Home.Visibility = HomeFooter.Visibility = show == Home ? Visibility.Visible : Visibility.Collapsed;
        Live.Visibility = LiveFooter.Visibility = show == Live ? Visibility.Visible : Visibility.Collapsed;
        Review.Visibility = ReviewFooter.Visibility = show == Review ? Visibility.Visible : Visibility.Collapsed;
        Badge.Text = label;
        Badge.Foreground = Mint;
    }

    private void ShowHome(string? warning = null)
    {
        Page(Home, "未采集   ·   本地独立工具");
        HomeNote.Text = warning ?? Reminder;
        HomeNote.Foreground = warning != null ? Gold : Muted;
    }

    private void HomeClick(object sender, RoutedEventArgs e) => ShowHome();
    private void ExitClick(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();
    private void PauseClick(object sender, RoutedEventArgs e) => Stop("已暂停，可继续未完成的动作。");
    private void SkipClick(object sender, RoutedEventArgs e)
    {
        if (capture is not { CanSkip: true } run || reader == null) return;
        skipped.Add(run.Lesson);
        run.Skip(reader.Now, Next);
        if (run.Stage == Stage.Stopped) Stop("本轮结束，跳过的方向未计入。");
        else ShowGuide(run);
    }
    private void StartClick(object sender, RoutedEventArgs e)
    {
        trials.Clear();
        session = records.NewSession();
        example = false;
        _ = Run(lessons[0], false);
    }
    private void RepeatClick(object sender, RoutedEventArgs e) => _ = Run(selected, true);
    private void ResumeClick(object sender, RoutedEventArgs e)
    {
        if (Next is { } next) _ = Run(next, false);
    }

    internal async Task Run(Lesson first, bool repeat)
    {
        if (capture != null || example || !lessons.Contains(first)) return;
        var run = capture = new Capture(first, repeat);
        using var cancel = stop = new CancellationTokenSource();
        var token = cancel.Token;
        Task? stream = null;
        Task? monitor = null;
        try
        {
            session ??= records.NewSession();
            ShowGuide(run);
            var input = reader = open();
            var surface = await input.Prepare(token);
            token.ThrowIfCancellationRequested();
            var progress = new Progress<Touch>(p => Receive(run, input, p, token));
            stream = Task.Run(() => input.Stream(surface, ((IProgress<Touch>)progress).Report, token), token);
            monitor = Watch(input, token);
            run.Begin(surface.Screen, input.Now);
            ShowGuide(run);
            timer.Start();
            await await Task.WhenAny(stream, monitor);
            if (!token.IsCancellationRequested) Stop("采集已结束，没有继续读取触点。");
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            Stop(Why(ex));
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        finally
        {
            cancel.Cancel();
            foreach (var job in new[] { stream, monitor })
                if (job != null) try { await job; } catch (Exception) when (token.IsCancellationRequested) { }
        }
    }

    private static async Task Watch(IReader input, CancellationToken token)
    {
        while (true)
        {
            await Task.Delay(3500, token);
            await input.CheckForeground(token);
        }
    }

    private static string Why(Exception ex) => ex switch
    {
        InvalidDataException or FileNotFoundException => ex.Message,
        IOException io when io.Message.StartsWith("ADB") || io.Message.StartsWith("小米") ||
                            io.Message.StartsWith("等待小米") => io.Message,
        _ => "读取或保存遇到问题，已暂停。已完成的记录仍在本机。"
    };

    private async void Receive(Capture run, IReader input, Touch p, CancellationToken token)
    {
        if (token.IsCancellationRequested || capture != run) return;
        try
        {
            Stage before = run.Stage;
            var trial = run.Input(p);
            if (run.Stage != before) ShowGuide(run);
            if (trial == null) return;
            await input.CheckForeground(token);
            if (token.IsCancellationRequested || capture != run) return;
            records.Save(session!, trial);
            trials.Add(trial);
            run.Saved(input.Now, Next);
            if (run.Stage == Stage.Stopped) Stop(null);
            else ShowGuide(run);
        }
        catch (Exception ex)
        {
            if (capture == run) Stop(Why(ex));
        }
    }

    internal void Stop(string? reason)
    {
        if (capture == null) return;
        capture.Stop();
        timer.Stop();
        capture = null;
        reader = null;
        stop?.Cancel();
        stop = null;
        // A skip applies only within this pass. Resume offers any missing directions.
        if (skipped.Count > 0) reason ??= "本轮结束，跳过的方向未计入。";
        skipped.Clear();
        if (trials.Count == 0) ShowHome(reason);
        else
        {
            Select(trials[^1].Lesson);
            if (reason != null)
            {
                Badge.Text = reason;
                Badge.Foreground = Gold;
            }
        }
    }

    internal void ShowGuide(Capture run)
    {
        var item = Plan.For(run.Lesson);
        int number = Plan.Number(run.Lesson) - 1;
        SkipButton.Visibility = run.CanSkip ? Visibility.Visible : Visibility.Collapsed;
        Page(Live, run.Stage == Stage.Connecting ? "正在确认小米 14" : "小米 14   ·   测量中");
        Counter.Text = $"第 {number + 1} 项   /   共 {lessons.Length} 项      {item.Name}";
        for (int i = 0; i < Steps.Children.Count; ++i)
            ((Border)Steps.Children[i]).Background = i == number ? Mint :
                trials.Any(t => t.Lesson == lessons[i]) ? Muted : new SolidColorBrush(Color.FromRgb(54, 76, 91));

        (Arrow.Text, Prompt.Text, Detail.Text, LiveStatus.Text) = run.Stage switch
        {
            Stage.Connecting => ("…", "正在准备", "请先松开手指，让手机停留在普通触控板", "只读取触点，不会切换手机应用"),
            Stage.ReleaseFirst => ("↺", "请先抬手", "等看到动作提示，再自然落指", "这次没有计入结果"),
            Stage.Rest when run.EarlyLift => ("↺", "刚才抬早了，没关系", "等下一条提示再试一次", "这次没有计入结果"),
            Stage.Rest => ("·", "先放松一下", "等下一条提示再落指", "下一项准备中"),
            Stage.Ready => (item.Symbol, item.Prompt, item.Detail, "准备好就自然落指  ·  等提示再抬手"),
            Stage.Checking => ("✓", "正在保存", "手指可以休息一下", "正在确认这次记录"),
            _ => run.Phase switch
            {
                Phase.Move => (item.Symbol, item.Prompt, item.Detail, "到舒服的位置就停  ·  先别抬手"),
                Phase.Hold => ("◎", "轻松保持", "不用刻意纠正位置", run.Lesson == Lesson.Adjust ? "稍后会提示向上挪动" : "等提示再抬手"),
                Phase.Adjust => ("↑", "现在，向上挪一点", "只挪一点点，然后停住", "等提示再抬手"),
                _ => ("✓", "可以抬手了", "自然松开手指", "松开后会自动保存")
            }
        };
        Arrow.Foreground = run.Stage == Stage.Contact && run.Phase == Phase.Hold ? Gold : Mint;
    }

    private void ExampleClick(object sender, RoutedEventArgs e) => ShowExample();
    internal void ShowExample()
    {
        example = true;
        session = null;
        trials.Clear();
        trials.AddRange(lessons.Select(Example.Make));
        Select(records.IsDirectional ? Lesson.NorthWest : Lesson.Right);
    }

    private void HistoryClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (records.Latest() is not { } result)
            {
                ShowHome("暂时没有已保存的测量，可以先看模拟结果。");
                return;
            }
            example = false;
            session = result.Directory;
            trials.Clear();
            trials.AddRange(result.Trials);
            Select(trials[^1].Lesson);
        }
        catch (Exception) { ShowHome("无法读取上次记录，原文件已保留。"); }
    }

    private void FolderClick(object sender, RoutedEventArgs e)
    {
        if (session == null || example) return;
        try { Process.Start(new ProcessStartInfo(session) { UseShellExecute = true })?.Dispose(); }
        catch (Exception) { Badge.Text = "未能打开目录，记录仍在本机。"; }
    }
    private void EarlierClick(object sender, RoutedEventArgs e) => Select(selected, attempt - 1);
    private void LaterClick(object sender, RoutedEventArgs e) => Select(selected, attempt + 1);

    private void Metric(string title, string value)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, Foreground = Muted, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center });
        text.Children.Add(new TextBlock { Text = value, FontSize = 20, FontWeight = FontWeights.DemiBold, Margin = new Thickness(0, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
        Stats.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(33, 50, 64)), Margin = new Thickness(3, 0, 3, 0), CornerRadius = new CornerRadius(10), Child = text });
    }

    internal void Select(Lesson lesson, int? index = null)
    {
        var attempts = trials.Where(t => t.Lesson == lesson).ToArray();
        if (attempts.Length == 0) return;
        attempt = Math.Clamp(index ?? attempts.Length - 1, 0, attempts.Length - 1);
        selected = lesson;
        var a = new Analysis(attempts[attempt]);
        Page(Review, example ? "模拟数据   ·   未连接手机   ·   未保存" : "测量已保存   ·   已停止读取");
        if (example) Badge.Foreground = Gold;
        RecordCount.Text = example ? $"{lessons.Length} 项示例" : $"已完成 {trials.Select(t => t.Lesson).Distinct().Count()} / {lessons.Length} 项";
        for (int i = 0; i < ReviewList.Children.Count; ++i)
        {
            var b = (Button)ReviewList.Children[i];
            b.IsEnabled = trials.Any(t => t.Lesson == lessons[i]);
            b.Background = lessons[i] == lesson ? Mint : new SolidColorBrush(Color.FromRgb(39, 57, 72));
            b.Foreground = lessons[i] == lesson ? Brushes.Black : Brushes.White;
        }
        Earlier.IsEnabled = attempt > 0;
        Later.IsEnabled = attempt + 1 < attempts.Length;
        ReviewTitle.Text = $"{Plan.For(lesson).Name}    {attempt + 1} / {attempts.Length} 次";
        Plot.Show(a);
        Stats.Children.Clear();
        if (records.IsDirectional)
        {
            Metric("提示保持时左右", a.AtHold.Horizontal);
            Metric("提示保持时上下", a.AtHold.Vertical);
            Metric("直线距离", $"{a.AtHold.Length:0.0}");
            Metric("与提示方向夹角", a.Separation is double angle ? $"{angle:0.0}°" : "—");
        }
        else if (lesson == Lesson.Still)
        {
            Metric("保持时左右净变化", a.HoldChange.Horizontal);
            Metric("保持时上下净变化", a.HoldChange.Vertical);
            Metric("保持时最大偏离", $"{a.MaxExcursion:0.0}");
            Metric("保持时坐标更新", $"{a.HoldReports} 次");
        }
        else
        {
            Metric("提示保持时左右", a.AtHold.Horizontal);
            if (a.Adjustment == null) Metric("水平半程时上下", a.Halfway?.Position.Vertical ?? "—");
            Metric("提示保持时上下", a.AtHold.Vertical);
            Metric("保持段上下净变化", a.HoldChange.Vertical);
            if (a.Adjustment is { } delta) Metric("微调时上下净变化", delta.Vertical);
        }
        Caution.Text = "按手机像素估算，阴影为保持统计段。 " + a.Caution;
        Repeat.Visibility = Folder.Visibility = example ? Visibility.Collapsed : Visibility.Visible;
        Resume.Visibility = !example && Next != null ? Visibility.Visible : Visibility.Collapsed;
        Resume.Content = Next is { } next ? $"继续第 {Plan.Number(next)} 项" : "";
    }
}
