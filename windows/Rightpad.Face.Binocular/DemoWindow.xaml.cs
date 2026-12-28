using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.Face.Binocular;

internal sealed partial class DemoWindow : Window
{
    private enum Page { Home, Preview, Marking, Review, Marked, Lights, Finished, Stopped }
    private readonly string directory;
    private readonly Func<long> clock;
    private readonly bool manual;
    private readonly bool offscreen;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private MarkDemo? segment;
    private LightDemo? lights;
    private Page page;
    private long entered;
    private bool closed;
    private bool ActivePage => !closed && (page is Page.Preview or Page.Marking or Page.Review or Page.Lights);
    private const string StopNote = "随时可以停止。切换窗口或最小化会停止并清空本次演示。";

    internal DemoWindow(string directory) : this(directory, null) { }

    private DemoWindow(string directory, Func<long>? manualClock, bool pumped = false)
    {
        this.directory = directory;
        offscreen = manualClock != null;
        manual = offscreen && !pumped;
        clock = manualClock ?? (() => Stopwatch.GetElapsedTime(0).Ticks / 10);
        InitializeComponent();
        Width = Math.Min(1080, SystemParameters.WorkArea.Width);
        Height = Math.Min(746, SystemParameters.WorkArea.Height);
        timer.Tick += (_, _) => Pulse();
        Closing += (_, _) => { closed = true; Release(); };
        Deactivated += (_, _) => LostFocusOrMinimized();
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) LostFocusOrMinimized(); };
        foreach (var button in new[] { MainButton, SecondButton })
            button.PreviewMouseDown += (_, e) => { if (e.ClickCount > 1) e.Handled = true; };
        Home();
    }

    private void Text(string title, string hint, string badge = "", string note = StopNote)
    {
        Headline.Text = title;
        Hint.Text = hint;
        Badge.Text = badge;
        Note.Text = note;
    }

    private void Buttons(string exit, string? second, string? main)
    {
        ExitButton.Content = exit;
        SecondButton.Content = second;
        MainButton.Content = main;
        SecondButton.Visibility = second == null ? Visibility.Collapsed : Visibility.Visible;
        MainButton.Visibility = main == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Tiles(Light state = default, float[]? image = null)
    {
        Report.Visibility = Visibility.Collapsed;
        Pair.Visibility = Visibility.Visible;
        LeftTile.Display("左眼", state.Side == Intent.Left, image == null ? default : image.AsSpan(0, EyeCrop.Size));
        RightTile.Display("右眼", state.Side == Intent.Right, image == null ? default : image.AsSpan(EyeCrop.Size));
    }

    private void Home()
    {
        Release();
        page = Page.Home;
        Text("双眼动作与亮灯", "看看一只眼轻闭、另一只眼跟着眯时，两盏灯会怎样响应。",
            note: "图案由程序生成。你只需观看或点击按钮，不用做动作。");
        Buttons("关闭", "体验分段标记", "播放双灯演示");
    }

    private void Leave(object sender, RoutedEventArgs e)
    {
        if (ActivePage) Stop("已停止并清空");
        else Close();
    }

    private void Guarded(Action action)
    {
        if (closed) return;
        if (offscreen ? IsVisible : !IsActive || WindowState == WindowState.Minimized)
        {
            LostFocusOrMinimized();
            return;
        }
        try { action(); }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Stopped without fallback: " + ex.GetType().Name);
            Stop("演示遇到问题，已停止并清空");
        }
    }

    private void MainAction(object sender, RoutedEventArgs e) => Guarded(() =>
    {
        switch (page)
        {
            case Page.Home:
                lights = new LightDemo(directory, clock, manual);
                page = Page.Lights;
                Buttons("停止演示", null, null);
                entered = clock();
                if (!manual) timer.Start();
                Tick();
                break;
            case Page.Preview:
                entered = clock();
                segment!.Begin(entered);
                page = Page.Marking;
                Buttons("停止并清空", null, "跳过这段");
                Tick();
                break;
            case Page.Marking:
                segment!.Skip(clock());
                Tick();
                break;
            case Page.Review:
                Confirm(true);
                break;
            default:
                if (!ActivePage) Home();
                break;
        }
    });

    private void Second(object sender, RoutedEventArgs e) => Guarded(() =>
    {
        if (page == Page.Home)
        {
            segment = new MarkDemo();
            page = Page.Preview;
            entered = clock();
            Text("先确认左右方向", "画面按你自己的左右排列。两眼都看清后，可以开始看三段示例。",
                "仅预览", "预览不参与标记。示例会自动播放，你不用跟着做。");
            Tiles(image: segment.Image);
            Buttons("停止并清空", null, "方向正确，开始演示");
            if (!manual) timer.Start();
        }
        else if (page == Page.Review) Confirm(false);
    });

    private void Pulse() { if (ActivePage) Guarded(Tick); }

    private void Tick()
    {
        long now = clock();
        if (now < entered || now - entered >= 120_000_000)
        {
            Stop("本次演示已超时，内容已清空");
            return;
        }
        if (page == Page.Lights)
        {
            if (lights!.Tick() is not { } frame)
            {
                if (!lights.Cancelled) return;
                if (!lights.Completed) { Stop("播放中断，已清空"); return; }
                Release();
                page = Page.Finished;
                Text("双灯演示结束", "演示已停止，两盏灯都已熄灭。",
                    note: "这次使用的是合成图案。实际手感要等本人体验后才能判断。");
                Buttons("关闭", null, "返回首页");
                return;
            }
            Tiles(frame.Light);
            Text("双灯演示", frame.Description, $"剩余  {frame.Seconds} 秒",
                frame.Notice ? "暂时没有稳定信号。双灯已经熄灭，无需做动作。" : StopNote);
        }
        else if (page == Page.Marking)
        {
            segment!.Tick(now);
            if (segment.Complete)
            {
                page = Page.Review;
                entered = now;
                Text("确认这组示例", "只需确认一次。跳过、有歧义或中断的片段都会排除。",
                    note: "选择「不确定」会排除整组。确认仅用于本次演示，不会保存或训练。");
                ShowRows(segment.Pending);
                Buttons("停止并清空", "不确定，全部排除", "确认按提示完成");
                return;
            }
            string title = !segment.Cued ? "准备下一段" : segment.Index switch
            {
                0 => "自然观看与眨眼",
                1 => "右眼轻闭，左眼跟眯",
                _ => "左眼轻闭，右眼跟眯"
            };
            Text(title, "这是合成图案，不用跟着做。可以随时跳过这一段。",
                $"第 {segment.Index + 1} 段  /  共 3 段");
            Tiles(image: segment.Image);
        }
    }

    private void Confirm(bool yes)
    {
        Disposition[] result = segment!.Confirm(yes);
        Release();
        page = Page.Marked;
        int count = result.Count(v => v == Disposition.Included);
        Text("标记演示结束", $"纳入 {count} 段，排除 {result.Length - count} 段。合成眼图已清空。",
            note: "只为动作清楚的片段选取代表帧。等待和回睁不标成闭眼。");
        ShowRows(result.Select(d => (Disposition?)d).ToArray());
        Buttons("关闭", null, "返回首页");
    }

    private void ShowRows(Disposition?[] results)
    {
        Tiles();
        Pair.Visibility = Visibility.Collapsed;
        Report.Visibility = Visibility.Visible;
        Rows.Children.Clear();
        string[] names = ["自然观看与眨眼", "右眼轻闭", "左眼轻闭"];
        for (int i = 0; i < names.Length; i++)
        {
            var row = new Grid();
            var value = results[i];
            string status = value switch
            {
                null => "待确认",
                Disposition.Included => "已纳入",
                Disposition.Skipped => "已跳过",
                Disposition.Unconfirmed => "未确认，已排除",
                Disposition.Interrupted => "播放中断，已排除",
                Disposition.Multiple => "多次变化，已排除",
                _ => "动作不明确，已排除"
            };
            row.Children.Add(new TextBlock { Text = $"{i + 1}     {names[i]}", FontSize = 24 });
            row.Children.Add(new TextBlock { Text = status, FontSize = 23,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = value == Disposition.Included ? Brushes.Aquamarine :
                    value == null ? Brushes.LightSkyBlue : Brushes.Wheat });
            Rows.Children.Add(row);
        }
    }

    private void LostFocusOrMinimized()
    {
        if (ActivePage) Stop("窗口已切换，演示已停止");
    }

    private void Stop(string reason)
    {
        Release();
        page = Page.Stopped;
        Text(reason, "本次内容已清空。返回首页后可以重新开始。",
            note: "没有保存样本或发出按键。");
        Buttons("关闭", null, "返回首页");
    }

    private void Release()
    {
        timer.Stop();
        lights?.Cancel();
        Tiles();
        Rows.Children.Clear();
        lights?.Dispose();
        segment?.Dispose();
        lights = null;
        segment = null;
    }
}
