using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Rightpad.FingerStudy.StudyReader;

namespace Rightpad.FingerStudy;

public partial class TargetView : UserControl
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Pixel { public int X, Y; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Pixel point);

    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(12) };
    private readonly List<TargetRecord> saved = [];
    private readonly Func<IReader> open;
    private readonly Func<Point>? simulatedCursor;
    private readonly string root;
    private readonly TargetLayout layout;
    private int Total => TargetRun.Total(layout);
    private bool Precision => layout == TargetLayout.Precision && !warmup;
    private CancellationTokenSource? cancel;
    private IReader? reader;
    private TargetRun? run;
    private int next = 1;
    private string? folder;
    private bool warmup, visible, checking;
    private double readyAfter;
    private static readonly Brush Mint = (Brush)new BrushConverter().ConvertFromString("#70F1D4")!;

    public TargetView() : this(TargetLayout.Original) { }
    internal TargetView(TargetLayout layout) : this(Records.DefaultRoot + "-Targets", () => new AdbReader(), null, layout) { }

    internal TargetView(string path, Func<IReader> factory, Func<Point>? simulation, TargetLayout layout = TargetLayout.Original)
    {
        root = path;
        open = factory;
        simulatedCursor = simulation;
        this.layout = layout;
        InitializeComponent();
        if (layout == TargetLayout.Precision)
        {
            Title.Text = "短距离重复精度测量";
            Detail.Text = "先移到起点并松手。接下来有 18 个小圈，可以多次抬指。\n进圈后轻轻停住，看到「可以抬手」再松手。费力就跳过。";
        }
        if (layout == TargetLayout.Equal) Title.Text = "新位置 · 把鼠标移到圆圈里";
        if (layout == TargetLayout.Distance)
        {
            Title.Text = "远近目标 · 左上和右下";
            Detail.Text = "先到起点，再移动到 10 个不同远近的小圈。\n移进圈里，松手稍停。可以多次抬指，费力就跳过或暂停。";
        }
        if (layout == TargetLayout.Diagonal)
        {
            Title.Text = "左上和右下 · 日常移动";
            Detail.Text = "先到起点，再交替移到左上和右下，各 4 次。到圈内松手稍停。\n按平时的方式移动。可以多次抬指，费力就跳过或暂停。";
        }
        timer.Tick += Tick;
    }

    private void ExitClick(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();
    private void PauseClick(object sender, RoutedEventArgs e) => Stop("已暂停，已完成的目标会保留。");
    private void SkipClick(object sender, RoutedEventArgs e)
    {
        if (!visible || warmup || checking || run == null) return;
        run.Clear();
        next++;
        Transition("已跳过，先松开手指。");
    }

    private async void StartClick(object sender, RoutedEventArgs e) => await Run();

    internal async Task Run()
    {
        if (cancel != null || (simulatedCursor == null && Window.GetWindow(this)?.IsActive != true)) return;
        if (next > Total)
        {
            next = 1;
            saved.Clear();
            folder = null;
        }
        folder ??= new Records(root).NewSession();
        using var cts = new CancellationTokenSource();
        cancel = cts;
        var token = cts.Token;
        Task? stream = null, watch = null;
        Intro.Visibility = Info.Visibility = Visibility.Collapsed;
        Controls.Visibility = Field.Visibility = Visibility.Visible;
        Spot.Visibility = Skip.Visibility = Visibility.Hidden;
        Status.Text = "正在确认小米 14 连接";
        Hint.Text = "准备中，请先松开手指。";
        try
        {
            var input = reader = open();
            var surface = await input.Prepare(token);
            token.ThrowIfCancellationRequested();
            var session = run = new TargetRun(surface.Screen, simulatedCursor != null, layout);
            IProgress<Touch> sink = new Progress<Touch>(p =>
            {
                if (token.IsCancellationRequested || run != session) return;
                try
                {
                    session.Receive(p);
                    if (!visible) readyAfter = p.HostMs + 500;
                }
                catch (Exception ex) { Stop(Why(ex)); }
            });
            stream = Task.Run(() => input.Stream(surface, sink.Report, token), token);
            watch = Watch(input, token);
            warmup = true;
            Transition("准备好后，把鼠标移到起点。");
            if (simulatedCursor == null) timer.Start();
            await await Task.WhenAny(stream, watch);
            if (!token.IsCancellationRequested) Stop("读取结束，已暂停。");
        }
        catch (Exception ex) { if (!token.IsCancellationRequested) Stop(Why(ex)); }
        finally
        {
            cts.Cancel();
            foreach (var job in new[] { stream, watch })
                if (job != null) try { await job; } catch (Exception) when (token.IsCancellationRequested) { }
        }
    }

    private void Transition(string text)
    {
        checking = visible = false;
        Cue.Visibility = Visibility.Collapsed;
        Spot.Visibility = Skip.Visibility = Visibility.Hidden;
        if (next > Total) { Stop("本轮结束。"); return; }
        Status.Text = warmup ? "准备起点   ·   不计入结果" : $"已保存 {saved.Count} 项";
        Hint.Text = text;
        readyAfter = reader!.Now + 650;
    }

    internal Goal Place(int index, Goal? custom = null)
    {
        var goal = custom ?? TargetRun.Layout(index, Field.ActualWidth, Field.ActualHeight, layout);
        Spot.Width = Spot.Height = goal.Radius * 2;
        CenterDot.Width = CenterDot.Height = Math.Min(10,goal.Radius*.75);
        Ring.StrokeThickness = Math.Min(4,goal.Radius/4);
        Canvas.SetLeft(Spot, goal.X - goal.Radius);
        Canvas.SetTop(Spot, goal.Y - goal.Radius);
        Spot.Visibility = Visibility.Visible;
        Ring.Stroke = Mint;
        Status.Text = warmup ? "先到起点   ·   不计入结果" : $"第 {index} 个圆圈   /   共 {Total} 个";
        Hint.Text = "移到圈里，松手稍停。可以多次抬指，不用点击。";
        Skip.Visibility = warmup ? Visibility.Hidden : Visibility.Visible;
        return goal;
    }

    private Goal PlaceDistance(CursorPoint point)
    {
        Point Local(double x,double y) => simulatedCursor == null ? Field.PointFromScreen(new Point(x,y)) : new Point(x,y);
        var w = Field.ActualWidth;
        var h = Field.ActualHeight;
        var step = simulatedCursor == null ? 1 / VisualTreeHelper.GetDpi(Field).DpiScaleX : 1;
        if (step <= 0 || Math.Min(w,h) < 560 * step)
            throw new InvalidDataException("请最大化测量窗口后继续。");
        var actual = TargetRun.DistanceGoal(next,point,layout);
        var center = Local(actual.X,actual.Y);
        var margin = (actual.Radius+6)*step;
        if (center.X < margin || center.Y < margin || center.X > w-margin || center.Y > h-margin)
            warmup = true;
        if (warmup)
        {
            // After a skip the cursor may be over the footer. Give an unscored
            // starting point instead of clipping the next measured distance.
            double offset = layout == TargetLayout.Precision ? 0 : (next % 2 == 1 ? 212 : -212);
            var anchor = new Goal(w/2 + offset*step,h/2 + offset*step,40*step);
            Place(0,anchor);
            var p = simulatedCursor == null ? Field.PointToScreen(new Point(anchor.X,anchor.Y)) : new Point(anchor.X,anchor.Y);
            return new Goal(p.X,p.Y,40);
        }
        Place(next,new Goal(center.X,center.Y,actual.Radius*step));
        if (Precision)
        {
            Canvas.SetLeft(Cue, Math.Clamp(center.X - 100,0,Math.Max(0,w-200)));
            Canvas.SetTop(Cue, center.Y >= 110 ? center.Y-96 : center.Y+52);
            Hint.Text = "移进小圈，轻轻停住，看到「可以抬手」再松手。";
        }
        return actual;
    }

    private async void Tick(object? sender, EventArgs e) => await Sample();

    internal async Task Sample()
    {
        if (checking || run == null || reader == null || cancel == null) return;
        var token = cancel.Token;
        try
        {
            if (simulatedCursor == null && Window.GetWindow(this)?.IsActive != true) { Stop("窗口失去焦点，已暂停。"); return; }
            if (!visible && (run.Down || reader.Now < readyAfter)) return;
            Point pos;
            if (simulatedCursor != null) pos = simulatedCursor();
            else if (GetCursorPos(out var pixel)) pos = new Point(pixel.X, pixel.Y);
            else throw new InvalidDataException("暂时无法读取光标，已暂停。");
            var point = new CursorPoint(reader.Now, pos.X, pos.Y);
            if (!visible)
            {
                if (layout is TargetLayout.Distance or TargetLayout.Precision)
                {
                    var target = PlaceDistance(point);
                    run.Show(warmup ? 0 : next,target,point);
                    visible = true;
                    return;
                }
                var goal = Place(warmup ? next - 1 : next);
                Point ToScreen(Point p) => simulatedCursor == null ? Field.PointToScreen(p) : p;
                var center = ToScreen(new Point(goal.X, goal.Y));
                var edge = ToScreen(new Point(goal.X + goal.Radius, goal.Y));
                run.Show(warmup ? 0 : next, new Goal(center.X, center.Y, edge.X-center.X), point);
                visible = true;
                return;
            }
            bool done = run.Poll(point);
            Ring.Stroke = run.InCircle ? Brushes.White : Mint;
            Hint.Text = run.MissingContact ? "没收到完整触摸，请在普通触控板上再轻挪一下。" :
                run.InCircle ? "已到圈内，稍停一下。" : "移到圈里，松手稍停。可以多次抬指，不用点击。";
            if (Precision)
            {
                Cue.Visibility = run.InsideDown ? Visibility.Visible : Visibility.Collapsed;
                CueText.Text = run.CanLift ? "可以抬手" : "轻轻停住";
                CueText.Foreground = run.CanLift ? Mint : Brushes.White;
                Ring.Stroke = run.CanLift ? Brushes.Gold : run.InsideDown ? Brushes.White : Mint;
                if (run.InsideDown) Hint.Text = run.CanLift ? "可以抬手了。" : "先别抬手，轻轻停住。";
                else if (!run.InCircle) Hint.Text = "移进小圈，轻轻停住，看到「可以抬手」再松手。";
            }
            if (!done) return;
            if (warmup)
            {
                warmup = false;
                run.Clear();
                Transition("起点已就绪。");
                return;
            }

            checking = true;
            var result = run.Finish();
            Skip.Visibility = Spot.Visibility = Visibility.Hidden;
            Hint.Text = "已到达，正在保存。";
            await reader.CheckForeground(token);
            token.ThrowIfCancellationRequested();
            result.Save(folder!);
            saved.Add(result);
            next++;
            Transition("已保存，可以休息。");
        }
        catch (Exception ex) { if (!token.IsCancellationRequested) Stop(Why(ex)); }
    }

    internal void Stop(string message)
    {
        if (cancel == null) return;
        timer.Stop();
        cancel.Cancel();
        cancel = null;
        reader = null;
        run = null;
        checking = visible = false;
        Cue.Visibility = Visibility.Collapsed;
        Controls.Visibility = Visibility.Collapsed;
        Field.Visibility = Visibility.Hidden;
        Intro.Visibility = Info.Visibility = Visibility.Visible;
        Status.Text = "已停止读取";
        bool finished = next > Total;
        Title.Text = finished ? "本轮结束" : "测量已暂停";
        Detail.Text = $"已保存 {saved.Count} 项，跳过 {next - 1 - saved.Count} 项，共记录 {saved.Sum(r => r.Contacts)} 次落指。\n" +
            (finished ? "可以退出工具。记录已保存在本机。" : "继续时先回到起点，未完成的这一次不计入。");
        Message.Text = finished ? "" : message;
        Start.Content = finished ? "再测一轮" : "继续测量";
    }
}
