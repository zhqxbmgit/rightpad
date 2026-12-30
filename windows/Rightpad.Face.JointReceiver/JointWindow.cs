using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// Reuse the receiver theme and its binding notice. The tray, settings pages,
// runtime controls and startup registration are intentionally never mounted.
internal sealed class JointWindow : IDisposable
{
    private readonly DockWorkspace workspace = new();
    private readonly TextBlock left = Label(20), right = Label(20), state = Label(18);
    private readonly DockNotice notice;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private Window? window;

    internal JointWindow(RuntimeSettings settings, Routes routes, SimulatedDesk desk, string scratch)
    {
        var layout = (Grid)workspace.Content;
        layout.Children.RemoveRange(1, layout.Children.Count - 1);
        var model = new SettingsViewModel(new(settings), new(Path.Combine(scratch, "unused.json")));
        var body = new StackPanel { Margin = new Thickness(30,20,30,12) };
        Grid.SetRow(body,1);
        layout.Children.Add(body);
        var heading = Label(25);
        heading.FontWeight = FontWeights.SemiBold;
        heading.Text = "面部辅助输入　·　联合模拟";
        body.Children.Add(heading);
        var sub = Label(16);
        sub.Text = "双手机绑定已只读载入。点击顶部查看重复位置。";
        sub.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        body.Children.Add(sub);
        foreach (var label in new[] {left,right})
        {
            var card = new Border { Padding = new Thickness(16,10,16,10), CornerRadius = new CornerRadius(7),
                Margin = new Thickness(0,8,0,4), Child = label };
            card.SetResourceReference(Border.BackgroundProperty, "CardBrush");
            body.Children.Add(card);
        }
        state.SetResourceReference(TextBlock.ForegroundProperty,"GreenBrush");
        body.Children.Add(state);
        var help = Label(16);
        help.Text = "仅在内存中模拟，未连接日常接收器。请在面部面板开始识别和交回。";
        help.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        body.Children.Add(help);
        notice = new DockNotice(workspace, model);
        Show(routes, null);
        void Refresh()
        {
            var (down, up) = desk.Counts();
            state.Text = $"已连接　　模拟按下 {down} 次　　松开 {up} 次";
        }
        timer.Tick += (_,_) => Refresh();
        Refresh();
        timer.Start();
#if DESK_LIVE
        window = new Window { Content = workspace, Title = "rightpad · 联合模拟接收器 · 只读", ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Width=870, Height=535, MinWidth=760, MinHeight=510 };
        window.Closing += (_,e) => { if (window != null) { e.Cancel = true; window.WindowState = WindowState.Minimized; } };
        window.Show();
#else
        workspace.Measure(new(870,535));
        workspace.Arrange(new Rect(0,0,870,535));
        workspace.UpdateLayout();
        notice.Summary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!notice.Open || !notice.Lines.Any(line => line.Contains("右手 B") && line.Contains("左眼")))
            throw new InvalidDataException("Cross-source duplicate not visible");
#endif
    }
    private static TextBlock Label(int size) => new() { FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,5,0,9) };
    private static string Describe(Route? route)
    {
        if (route == null) return "未启用";
        var key = KeyMap.Get(route.Key);
        string mode = route.Mode switch { Hold=>"按住", Toggle=>"切换", _=>$"单击 {route.TapMs} 毫秒" };
        string group = route.Key.Kind switch { BindingKind.Xbox=>"Xbox ", BindingKind.Keyboard=>"键盘 ", _=>"" };
        return group + key.Name + "　·　" + mode;
    }
    internal void Show(Routes? saved, Routes? draft)
    {
        if (saved == null) return;
        if (!workspace.Dispatcher.CheckAccess()) { workspace.Dispatcher.InvokeAsync(() => Show(saved,draft)); return; }
        notice.Update(saved,draft);
        left.Text = "左眼　　" + Describe(saved.Left);
        right.Text = "右眼　　" + Describe(saved.Right);
    }
    public void Dispose()
    {
        timer.Stop();
        notice.Dispose();
        var shown = window;
        window = null;
        shown?.Close();
    }
}
