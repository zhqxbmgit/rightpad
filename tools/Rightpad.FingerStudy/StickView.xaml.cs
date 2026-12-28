using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Rightpad.FingerStudy;

public partial class StickView : UserControl
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(12) };
    private readonly string root;
    private readonly Func<IReader> open;
    private readonly bool synthetic;
    private readonly StickLayout layout;
    private bool Personal => PersonalStick.For(layout) != null;
    private bool practicing;
    private StickPractice? preview;
    private bool previewChanged;
    private int stayed;
    private double lastPaint;
    private int Count => layout switch
    {
        StickLayout.PersonalB or StickLayout.PersonalV2A => PersonalStick.RouteB.Length,
        StickLayout.Personal or StickLayout.PersonalV2AOrderA => PersonalStick.Route.Length,
        StickLayout.FourDirections => StickRun.FourRoute.Length,
        StickLayout.Short => StickRun.ShortRoute.Length,
        StickLayout.Comfort => StickRun.ComfortRoute.Length,
        _ => StickRun.Route.Length
    };
    private CancellationTokenSource? cancel;
    private IReader? reader;
    private Screen? screen;
    private string? folder;
    private StickRun? trial;
    private int next = 1, saved, completed;
    private bool down, saving;
    private double readyAfter;
    private static readonly Brush Mint = (Brush)new BrushConverter().ConvertFromString("#73F4C8")!;
    private static readonly Brush Amber = (Brush)new BrushConverter().ConvertFromString("#FFCB76")!;
    private static readonly Brush NearFill = (Brush)new BrushConverter().ConvertFromString("#5AEEAB42")!;
    private static readonly Brush FarFill = (Brush)new BrushConverter().ConvertFromString("#3959E9BD")!;

    public StickView() : this(StickLayout.Standard) { }
    internal StickView(StickLayout layout) : this(Records.DefaultRoot + (layout switch
        {
            StickLayout.PersonalV2A or StickLayout.PersonalV2AOrderA => "-Stick-Personal-V2A",
            StickLayout.Personal or StickLayout.PersonalB => "-Stick-Personal",
            StickLayout.FourDirections => "-Stick-Four",
            StickLayout.Short => "-Stick-Short",
            StickLayout.Comfort => "-Stick-Comfort",
            _ => "-Stick"
        }), () => new AdbReader(),false,layout) { }
    internal StickView(string path, Func<IReader> factory, bool fake, StickLayout layout = StickLayout.Standard)
    {
        root = path;
        open = factory;
        synthetic = fake;
        this.layout = layout;
        InitializeComponent();
        if (Personal)
        {
            Header.Text = layout switch
            {
                StickLayout.PersonalV2AOrderA => "RIGHTPAD    /    个性化标准摇杆 V2-A    ·    顺序 A",
                StickLayout.PersonalV2A => "RIGHTPAD    /    个性化标准摇杆 V2-A    ·    顺序 B",
                StickLayout.PersonalB => "RIGHTPAD    /    个性化标准摇杆    ·    顺序 B",
                _ => "RIGHTPAD    /    个性化标准摇杆"
            };
            Practice.Visibility = Visibility.Visible;
            PersonalHome();
        }
        else if (layout != StickLayout.Standard)
        {
            bool four = layout == StickLayout.FourDirections;
            bool single = four || layout == StickLayout.Short;
            Header.Text = four ? "RIGHTPAD    /    上、下、左、左下" :
                single ? "RIGHTPAD    /    左上与右下" : "RIGHTPAD    /    舒适行程";
            Title.Text = four ? "四方向舒适行程测量" : single ? "困难方向短行程测量" : "舒适行程测量";
            Detail.Text = single
                ? $"共 {Count} 项，每次一个绿圈。轻轻挪进去，停两秒。\n看到「可以抬手」再松手。挪不动就直接松手，不用等。"
                : $"共 {Count} 项。白点跟着手指走。黄圈停两秒，换绿圈后继续推。\n只有绿圈时直接推。全程不用力，挪不动就松手。";
            Footnote.Text = "挪不动就松手，提前松手也会记录。可以等准备好再落指。\n只用普通触控板，避开 B、M。仅在本机模拟，不发送手柄输入。";
            Cue.Visibility = Visibility.Visible;
        }
        timer.Tick += async (_, _) => await Sample();
    }

    private void ExitClick(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();
    private void PauseClick(object sender, RoutedEventArgs e) => Stop(practicing ? "" : "已暂停，已保存的项目保留。");
    private async void PracticeClick(object sender, RoutedEventArgs e) => await Run(practice:true);
    private async void StartClick(object sender, RoutedEventArgs e) => await Run();
    private void SkipClick(object sender, RoutedEventArgs e)
    {
        if (trial == null || saving) return;
        next++;
        Rest("已跳过，先松开手指。");
    }

    private bool Active => synthetic || Window.GetWindow(this)?.IsActive == true;

    internal async Task Run(bool practice = false)
    {
        if (cancel != null || !Active) return;
        if (practice && !Personal) throw new InvalidOperationException();
        practicing = practice;
        if (!practice && next > Count)
        {
            next = 1;
            saved = completed = stayed = 0;
            folder = null;
        }
        if (!practice) folder ??= new Records(root).NewSession();
        Preview.Visibility = practice ? Visibility.Visible : Visibility.Collapsed;
        Measurement.Visibility = Target.Visibility = practice ? Visibility.Collapsed : Visibility.Visible;
        if (Personal) Cue.Visibility = practice ? Visibility.Collapsed : Visibility.Visible;
        Skip.Visibility = Visibility.Collapsed;
        Pause.Content = practice ? "结束练习" : "暂停测量";
        using var cts = new CancellationTokenSource();
        cancel = cts;
        var token = cts.Token;
        Task? stream = null, watch = null;
        Actions.Visibility = Visibility.Collapsed;
        Title.Text = "先松开手指";
        Detail.Text = practice ? "等摇杆出现再落指。可以随时松手，手指不用一直滑动。" :
            layout == StickLayout.Comfort ? "看到圆圈再落指，黄圈停住，绿圈轻推。挪不动就松手。" :
            "手指放在普通触控板的舒适位置就可以。看到绿圈后再落指。";
        Status.Text = "正在确认小米 14 连接";
        Message.Text = "";
        try
        {
            var input = reader = open();
            var surface = await input.Prepare(token);
            token.ThrowIfCancellationRequested();
            screen = surface.Screen;
            IProgress<Touch> sink = new Progress<Touch>(p =>
            {
                if (token.IsCancellationRequested) return;
                try
                {
                    if (!Active) { Stop("窗口失去焦点，已暂停。"); return; }
                    if ((p.Action == ActionKind.Down) == down)
                        throw new InvalidDataException("触点顺序异常，已暂停。");
                    down = p.Action != ActionKind.Up;
                    if (practice)
                    {
                        if (preview == null || (p.Action == ActionKind.Down && p.HostMs < readyAfter))
                        {
                            preview = null;
                            readyAfter = Math.Max(readyAfter,p.HostMs+650);
                            return;
                        }
                        preview.Receive(p);
                        previewChanged = true;
                        if (p.Action == ActionKind.Down) lastPaint = p.HostMs;
                        if (!down) PaintPractice(preview,p.HostMs);
                        return;
                    }
                    if (trial == null || trial.Released || saving || (!trial.Started && p.HostMs < readyAfter))
                    {
                        if (trial is { Started:false }) Rest("请先松开手指。");
                        readyAfter = Math.Max(readyAfter,p.HostMs+650);
                        return;
                    }
                    trial.Receive(p);
                    if (trial.Released) Position(default);
                }
                catch (Exception e) { Stop(StudyReader.Why(e)); }
            });
            stream = Task.Run(() => input.Stream(surface,sink.Report,token),token);
            watch = StudyReader.Watch(input,token);
            Controls.Visibility = Visibility.Visible;
            if (practice)
            {
                readyAfter = input.Now+1000;
                Status.Text = "自由练习   ·   不保存触点";
                Footnote.Text = "金色准星固定，网格向镜头的反方向移动。松手就停，再落指重新起步。\n只在电脑上预览，忽略鼠标。请用普通触控板，避开 B、M。";
            }
            else Rest("轻轻挪一点就够了。白点从每次落指的位置出发。");
            if (!synthetic)
            {
                if (practice) CompositionTarget.Rendering += PreviewFrame;
                else timer.Start();
            }
            await await Task.WhenAny(stream,watch);
            if (!token.IsCancellationRequested) Stop("读取结束，已暂停。");
        }
        catch (Exception e) { if (!token.IsCancellationRequested) Stop(StudyReader.Why(e)); }
        finally
        {
            cts.Cancel();
            foreach (var job in new[] {stream, watch})
                if (job != null) try { await job; } catch (Exception) when (token.IsCancellationRequested) { }
        }
    }

    private void Rest(string note)
    {
        trial = null;
        saving = false;
        if (next > Count) { Stop("本轮结束。"); return; }
        Field.Visibility = Skip.Visibility = Visibility.Collapsed;
        Intro.Visibility = Visibility.Visible;
        Title.Text = layout == StickLayout.Comfort ? "先松手，等下一个圆圈" : "先松手，等绿圈出现";
        Detail.Text = note;
        Status.Text = $"已记录 {saved} 项";
        readyAfter = reader!.Now+1000;
        if (layout == StickLayout.FourDirections && next == 13)
        {
            Title.Text = "第一组结束，可以休息";
            Detail.Text = "第二组出现绿圈后，准备好再落指。不用点击。";
            readyAfter += 2000;
        }
        if (Personal && next is 9 or 17)
        {
            Title.Text = "这一组结束，可以休息";
            Detail.Text = "下一组出现绿圈后，等准备好了再落指。不用点击。";
            readyAfter += 2000;
        }
    }

    private void PersonalHome()
    {
        Title.Text = PersonalStick.For(layout) == PersonalStick.V2A ? "个性化标准摇杆模拟器 V2-A" : "个性化标准摇杆模拟器";
        bool done = next > Count;
        Start.Content = done ? "再测一轮" : folder == null ? "分档测量" : "继续测量";
        Detail.Text = folder == null
            ? "自由练习时看白点和准星，推住就能持续运镜。松手随时回中。\n分档测量共 3 组，每组 8 项。把白点挪进绿圈，等「可以抬手」。"
            : $"已记录 {saved} 项，走完整段观察 {completed} 项，全程留在圈内 {stayed} 项，跳过 {next-1-saved} 项。\n" +
              (done ? "记录已保存在本机，可以自由练习或退出。" : $"下次从第 {next} 项继续。自由练习不会占用测量次数。");
        Footnote.Text = "每次落指重新定中心。挪不动就松手，不用补做。请用普通触控板，避开 B、M。\n分档测量只在本机保存触点。自由练习不保存。两者均不发送手柄输入。";
    }

    // A held deflection continues scrolling even in the absence of MOVE.
    // Sample at WPF presentation opportunities, independently of the trial timer.
    private async void PreviewFrame(object? sender, EventArgs e)
    {
        if (practicing) await Sample();
    }

    private void PaintPractice(StickPractice practice, double now)
    {
        if (!previewChanged && !practice.Down) return;
        (GridShift.X,GridShift.Y) = practice.Offset(now);
        if (!previewChanged) return;
        previewChanged = false;
        Position(practice.Current);
        Power.Text = $"推幅   {practice.Current.Radius:0.#%}";
        Travel.Text = !practice.Down ? "已回中   ·   在舒适位置落指，轻轻挪动" :
            practice.DistancePx == 0 ? "已落指   ·   朝任意方向轻推" :
            $"已推 {practice.DistancePx:0.00} 像素     当前方向满程 {practice.FullPx:0.00} 像素";
    }

    private void Position(StickPoint p)
    {
        Arm.X2 = 240+218*p.X;
        Arm.Y2 = 240-218*p.Y;
        Canvas.SetLeft(Dot,Arm.X2-8);
        Canvas.SetTop(Dot,Arm.Y2-8);
    }

    private void Paint(StickRun run, double now)
    {
        Status.Text = $"第 {next} 项   /   共 {Count} 项";
        int target = run.Percent[run.Step];
        bool multi = run.Percent.Length > 1;
        Step.Text = Plan.For(run.Direction).Name + (multi ? $"    ·    第 {run.Step+1} / {run.Percent.Length} 个圈" : "    ·    单圈保持");
        Amount.Text = $"当前推幅   {run.Current.Radius:P0}        目标   {target}%";
        double radius = 218*StickRun.Tolerance;
        Target.Width = Target.Height = 2*radius;
        Canvas.SetLeft(Target,240+218*run.Goal.X-radius);
        Canvas.SetTop(Target,240-218*run.Goal.Y-radius);
        Position(run.Current);
        Bar.Width = 0;
        Prompt.Foreground = Brushes.White;
        if (layout != StickLayout.Standard)
        {
            PaintComfort(run,now);
            return;
        }
        if (run.LiftCueMs.HasValue)
        {
            Prompt.Text = "可以抬手";
            Prompt.Foreground = Mint;
            Guide.Text = run.TimedOut ? "这一项到这里就好，松手后继续。" : "自然松手，白点会自动回中。";
            Bar.Width = run.TimedOut ? 0 : 450;
        }
        else if (run.HoldStart is double start)
        {
            Prompt.Text = "轻轻停住";
            Guide.Text = multi && run.Step < 2 ? "先别松手，等绿圈换位置。" : "先别松手，等提示。偏一点也没关系。";
            Bar.Width = 450*Math.Clamp((now-start)/StickRun.HoldDuration,0,1);
        }
        else
        {
            Prompt.Text = !run.Started ? "落指，轻轻挪一点" : run.Inside ? "轻轻停住" :
                run.Step == 1 ? "往外推一点" : run.Step == 2 ? "往回收一点" : "把白点移进绿圈";
            Guide.Text = multi ? "不要抬手，跟着绿圈换位置。\n看到「可以抬手」再松开。" :
                "把白点移进绿圈，停住。\n看到「可以抬手」再松开。";
        }
    }

    private void PaintComfort(StickRun run, double now)
    {
        bool near = run.Percent.Length == 2 && run.Step == 0;
        bool waiting = run.HoldStart.HasValue || run.Inside;
        bool staged = run.Percent.Length == 2;
        Step.Text = Plan.For(run.Direction).Name + (near ? "    ·    先停，再推" :
            staged ? "    ·    继续往外推" : "    ·    直接推");
        if (layout is StickLayout.Short or StickLayout.FourDirections)
        {
            int perGroup = layout == StickLayout.FourDirections ? 12 : 6;
            Step.Text = $"{Plan.For(run.Direction).Name}    ·    第 {(next-1)/perGroup+1} / {Count/perGroup} 组";
            Amount.Text = $"当前推幅   {run.Current.Radius:P0}        圈心距离   {run.Percent[0]*StickRun.FullPx/100:0.#} 像素";
        }
        if (Personal)
        {
            string level = run.Percent[0] switch { 20 => "小幅", 50 => "中幅", _ => "大幅" };
            Step.Text = $"第 {(next-1)/8+1} / 3 组    ·    {Plan.For(run.Direction).Name}    ·    {level}";
        }
        Target.Stroke = Bar.Background = near ? Amber : Mint;
        Target.Fill = near ? NearFill : FarFill;
        Prompt.Foreground = Target.Stroke;
        Cue.Background = Target.Stroke;
        if (run.HoldStart is double start)
            Bar.Width = 450 * Math.Clamp((now-start)/StickRun.HoldDuration,0,1);
        if (run.LiftCueMs.HasValue)
        {
            Cue.Background = Prompt.Foreground = Brushes.White;
            CueText.Text = Prompt.Text = "可以抬手";
            Guide.Text = "自然松手，这一项就结束了。";
        }
        else if (near)
        {
            CueText.Text = waiting ? "先别抬手，等绿圈" : "先到黄圈";
            Prompt.Text = waiting ? "停住，等绿圈" : "轻轻挪进黄圈";
            Guide.Text = "黄圈里停两秒，先不抬手。\n换绿圈后再往外推。";
        }
        else
        {
            CueText.Text = waiting ? "停住，等提示" : staged ? "继续推向绿圈" : "直接推向绿圈";
            Prompt.Text = waiting ? "轻轻停住" : staged ? "继续往外推" : "轻推向绿圈";
            Guide.Text = "进绿圈就停两秒。\n挪不动就直接松手，不用等。";
        }
    }

    internal async Task Sample()
    {
        if (cancel == null || saving || screen == null || reader == null) return;
        var token = cancel.Token;
        try
        {
            if (!Active) { Stop("窗口失去焦点，已暂停。"); return; }
            double now = reader.Now;
            if (practicing)
            {
                if (preview == null)
                {
                    if (down || now < readyAfter) return;
                    preview = new StickPractice(screen,PersonalStick.For(layout)!);
                    previewChanged = true;
                    lastPaint = readyAfter = now;
                    Intro.Visibility = Visibility.Collapsed;
                    Field.Visibility = Visibility.Visible;
                }
                if (now-lastPaint > 250 && preview.Down)
                    throw new InvalidDataException("画面更新中断，练习已停止。");
                lastPaint = now;
                PaintPractice(preview,now);
                return;
            }
            if (trial == null)
            {
                if (down || now < readyAfter) return;
                trial = new StickRun(screen,next,synthetic,layout);
                // Keep the cue opposite the target so even the furthest downward ring is unobscured.
                if (layout == StickLayout.FourDirections || Personal)
                    Canvas.SetTop(Cue,trial.Direction is Lesson.South or Lesson.SouthWest or Lesson.SouthEast ? 25 : 407);
                readyAfter = now;
                trial.Show(now);
                Intro.Visibility = Visibility.Collapsed;
                Field.Visibility = Skip.Visibility = Visibility.Visible;
            }
            if (!trial.Released)
            {
                trial.Tick(now);
                Paint(trial,now);
                return;
            }
            saving = true;
            Skip.Visibility = Visibility.Collapsed;
            var result = trial.Finish();
            Prompt.Text = "已回中";
            if (layout != StickLayout.Standard) CueText.Text = "已回中";
            Guide.Text = "正在保存，等下一项再落指。";
            Amount.Text = "当前推幅   0%";
            await reader.CheckForeground(token);
            token.ThrowIfCancellationRequested();
            if (!Active) { Stop("窗口失去焦点，已暂停。"); return; }
            Records.SaveNumbered(folder!,next,result);
            if (result.Complete) completed++;
            if (result.Personal?.StayedInside == true) stayed++;
            saved++;
            next++;
            Rest(result.Complete ? "已记录。下一项可以等准备好再落指。" : "已保留这次尝试，不用费力。");
        }
        catch (Exception e) { if (!token.IsCancellationRequested) Stop(StudyReader.Why(e)); }
    }

    internal void Stop(string reason)
    {
        if (cancel == null) return;
        timer.Stop();
        if (practicing && !synthetic) CompositionTarget.Rendering -= PreviewFrame;
        cancel.Cancel();
        cancel = null;
        reader = null;
        screen = null;
        trial = null;
        saving = down = false;
        Position(default);
        Controls.Visibility = Field.Visibility = Skip.Visibility = Visibility.Collapsed;
        Intro.Visibility = Actions.Visibility = Visibility.Visible;
        bool done = next > Count;
        Status.Text = "已停止读取";
        if (Personal)
        {
            preview = null;
            bool practice = practicing;
            practicing = false;
            PersonalHome();
            if (!practice) Title.Text = done ? "本轮结束" : "测量已暂停";
            Message.Text = !practice && done ? "" : reason;
            return;
        }
        Title.Text = done ? "本轮结束" : "测量已暂停";
        Detail.Text = $"已记录 {saved} 项，其中走完整段观察 {completed} 项，跳过 {next-1-saved} 项。\n" +
            (done ? "已保存在本机，可以退出工具。" : "继续时从当前项重新落指。");
        Message.Text = done ? "" : reason;
        Start.Content = done ? "再测一轮" : "继续测量";
    }
}
