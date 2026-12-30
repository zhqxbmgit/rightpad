using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// Mounted in the existing six-page workspace. A separate notice never overwrites
// save errors, changes CanSave, takes focus or opens a window on connection.
internal sealed class DockNotice : IDisposable
{
    private readonly SettingsViewModel settings;
    private readonly Grid root;
    private readonly StackPanel header;
    internal readonly Button Summary = new() { Margin = new Thickness(26, 0, 0, 0), MinHeight = 40, MinWidth = 240 };
    private readonly TextBlock title = new() { FontSize = 15, FontWeight = FontWeights.SemiBold };
    private readonly StackPanel rows = new();
    private readonly Border detail;
    internal bool Open => detail.Visibility == Visibility.Visible;
    internal string[] Lines => rows.Children.OfType<TextBlock>().Select(t => t.Text).ToArray();
    private Routes? current, preview;
    private bool closed;
    private static readonly SolidColorBrush amber = new(Color.FromRgb(255, 203, 112));

    internal DockNotice(DockWorkspace workspace, SettingsViewModel settings)
    {
        this.settings = settings;
        root = (Grid)workspace.Content;
        header = (StackPanel)workspace.FindName("DockHeader");
        header.Children.Add(Summary);
        Summary.Content = title;
        Summary.Click += Toggle;
        AutomationProperties.SetAutomationId(Summary, "BindingReview");
        detail = new Border
        {
            Child = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            MaxHeight = 365, Width = 492, BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 10, 14, 10), CornerRadius = new CornerRadius(6),
            Margin = new Thickness(108, 4, 14, 10), Visibility = Visibility.Collapsed,
            VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left
        };
        detail.SetResourceReference(Border.BackgroundProperty, "NavigationBrush");
        detail.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        Grid.SetRow(detail, 1);
        root.Children.Add(detail);
        settings.PropertyChanged += SettingsChanged;
        Refresh();
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        detail.Visibility = Open ? Visibility.Collapsed : Visibility.Visible;
        Refresh();
    }

    private void SettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.DraftSettings) or nameof(SettingsViewModel.CommittedSettings))
            Refresh();
    }

    // A draft cannot grant output. Disconnection drops both snapshots.
    internal void Update(Routes? saved, Routes? draft = null)
    {
        if (!Summary.Dispatcher.CheckAccess())
        {
            Summary.Dispatcher.InvokeAsync(() => Update(saved, draft));
            return;
        }
        if (closed) return;
        current = saved;
        preview = saved == null ? null : draft;
        Refresh();
    }

    private void Refresh()
    {
        if (!Summary.Dispatcher.CheckAccess())
        {
            Summary.Dispatcher.InvokeAsync(Refresh);
            return;
        }
        if (closed) return;
        var saved = BindingReview.Find(settings.CommittedSettings, current);
        var draft = BindingReview.Find(settings.DraftSettings, preview ?? current);
        bool changed = !saved.Select(x => x.Text).SequenceEqual(draft.Select(x => x.Text));
        int count = draft.Count(r => !r.Conditional);
        bool warning = count > 0 || saved.Any(d => !d.Conditional);
        string text = count > 0 ? $"按键重复 {count} 项" : draft.Length > 0 ? $"按模式复用 {draft.Length} 项" : "未发现重复";
        if (changed) text = "草稿 · " + text;
        if (changed && count == 0 && warning) text += $"　已保存重复 {saved.Count(d => !d.Conditional)} 项";
        if (current == null) text += "　面部未连接";
        title.Text = text + (Open ? "　收起  ▴" : "　查看  ▾");
        AutomationProperties.SetName(Summary, text + "，查看或收起按键位置");
        title.SetResourceReference(TextBlock.ForegroundProperty, warning ? "AccentBrush" :
            current == null || draft.Length > 0 ? "MutedBrush" : "GreenBrush");
        rows.Children.Clear();
        void Line(string s, bool mark = false)
        {
            var line = new TextBlock { Text = s, FontSize = 15, LineHeight = 23,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 5, 8, 5) };
            if (mark) line.Foreground = amber;
            rows.Children.Add(line);
        }
        Line(current == null ? "面部未连接，仅检查双手机绑定" : "已检查双手机和已启用的双眼绑定");
        if (changed) Line("草稿 · 尚未生效");
        if (draft.Length == 0) Line("未发现重复");
        foreach (var d in draft) Line(d.Text, !d.Conditional);
        if (changed)
        {
            var old = saved.Where(d => !draft.Any(n => d.Text == n.Text)).ToArray();
            if (old.Length != 0) Line("已保存 · 仅列出有变化的重复项");
            foreach (var d in old) Line(d.Text);
        }
        Line("提示不影响保存和使用。");
    }

    public void Dispose()
    {
        closed = true;
        settings.PropertyChanged -= SettingsChanged;
        Summary.Click -= Toggle;
        header.Children.Remove(Summary);
        root.Children.Remove(detail);
    }
}
