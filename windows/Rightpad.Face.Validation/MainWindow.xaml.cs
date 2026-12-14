using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.Face.Validation;

internal partial class MainWindow : Window
{
    private DispatcherTimer? timer;
    private ExampleRun run = new();
    private bool hasResult;
    private bool closed;

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Refresh();
    }

    internal ExampleRun Current => run;
    internal event Action<bool>? ExampleFinished;

    private void StartClicked(object sender, RoutedEventArgs e) => StartExample();

    internal void StartExample()
    {
        if (closed || run.Running) return;
        run = new ExampleRun();
        // This timer only paces the five invented inputs. It never determines sample age.
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += NextSample;
        timer.Start();
        NextSample(timer, EventArgs.Empty);
    }

    private void NextSample(object? sender, EventArgs e)
    {
        if (timer is null || sender != timer) return;
        run.Advance();
        if (run.Stage == ExampleStage.Relaxed && run.Presses == 1 && run.Releases == 1)
            hasResult = true;
        if (!run.Running) StopTimer();
        Refresh();
        if (run.Stage == ExampleStage.Finished) ExampleFinished?.Invoke(run.Passed);
    }

    private void StopTimer()
    {
        if (timer is null) return;
        timer.Stop();
        timer.Tick -= NextSample;
        timer = null;
    }

    private void AbortClicked(object sender, RoutedEventArgs e)
    {
        if (!run.Running) return;
        StopTimer();
        run.Abort();
        Refresh();
    }

    private void CloseClicked(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        StopTimer();
        run.Abort();
        run = new ExampleRun();
        hasResult = false;
        Refresh();
        base.OnClosed(e);
    }

    private void Refresh()
    {
        var amber = (Brush)FindResource("Amber");
        var mint = (Brush)FindResource("Mint");
        var muted = (Brush)FindResource("Muted");
        StartButton.IsEnabled = !closed && !run.Running;
        AbortButton.IsEnabled = run.Running;
        StartButton.Content = run.Running ? "模拟进行中" : run.Stage == ExampleStage.Ready ? "开始模拟" : "再模拟一次";
        OpenEye.Visibility = run.EyeClosed == true ? Visibility.Collapsed : Visibility.Visible;
        ClosedEye.Visibility = run.EyeClosed == true ? Visibility.Visible : Visibility.Collapsed;
        EyeState.Text = run.EyeClosed switch { true => "左眼闭合", false => "自然放松", null => "暂无信号" };
        KeyDisc.Background = run.XboxAHeld ? amber : Brushes.Transparent;
        KeySymbol.Foreground = run.XboxAHeld ? Background : Foreground;
        KeyState.Foreground = run.XboxAHeld ? amber : Foreground;
        KeyState.Text = run.XboxAHeld
            ? run.Stage == ExampleStage.Holding ? "持续按住" : "已按下"
            : run.Releases > 0 ? "已松开" : "未按下";
        PressCount.Text = $"本次按下　{run.Presses} 次";
        ReleaseCount.Text = $"本次松开　{run.Releases} 次";
        LateState.Text = run.RejectedExpired ? "已忽略" : "—";
        LateState.Foreground = run.RejectedExpired ? mint : muted;
        LastResult.Text = hasResult ? "左眼闭合 · 模拟 Xbox A 已按下并松开" : "暂无";
        LastResult.Foreground = hasResult ? mint : muted;
        Explanation.Text = run.Stage switch
        {
            ExampleStage.Ready => "点击「开始模拟」自动播放一次，无需做表情。",
            ExampleStage.Natural => "1 / 5　示例从自然状态开始，模拟键尚未按下。",
            ExampleStage.Closed => "2 / 5　左眼闭合，模拟 Xbox A 按下一次。",
            ExampleStage.Holding => "3 / 5　左眼保持闭合，模拟键持续按住，不重复按下。",
            ExampleStage.Relaxed => "4 / 5　左眼恢复自然，模拟键松开。接下来会送入一条过期消息。",
            ExampleStage.Finished when run.Passed => "5 / 5　已忽略过期的闭眼消息，模拟 Xbox A 仍为松开状态。",
            ExampleStage.Finished => "示例结果与预期不符，请核对按下、松开次数和过期消息。",
            ExampleStage.Aborted => "本次模拟已中止，当前没有按住的模拟键。",
            _ => throw new InvalidOperationException()
        };
    }
}
