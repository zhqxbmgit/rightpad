using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Receiver;

public partial class DockWorkspace : UserControl
{
    private sealed record Destination(ReceiverPage Page, string Title, string Icon);
    private readonly Dictionary<ReceiverPage, UserControl> pages = new();
    private RemoteLayoutView? layout;
    private RemoteLayoutEditorWindow? expanded;
    private bool minimized;
    private bool closed;

    public DockWorkspace()
    {
        InitializeComponent();
        Navigation.ItemsSource = new Destination[] {
            new(ReceiverPage.Overview,"总览","\uE80F"), new(ReceiverPage.LeftHand,"左手","\uE7FC"),
            new(ReceiverPage.Controls,"右手","\uE962"), new(ReceiverPage.Motion,"运动","\uE945"),
            new(ReceiverPage.Layout,"布局","\uE8A5"), new(ReceiverPage.Diagnostics,"诊断","\uE9D9")
        };
        IsVisibleChanged += (_, _) => UpdatePolling();
    }

    private void PageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != Navigation || Navigation.SelectedValue is not ReceiverPage page) return;
        bool editingLayout = page == ReceiverPage.Layout;
        if (editingLayout && layout == null)
        {
            layout = new(() => (DataContext as MainViewModel)?.LayoutClient, ToggleLayoutWindow);
            layout.SetExpanded(false);
            LayoutHost.Content = layout;
        }
        if (!editingLayout)
        {
            if (!pages.TryGetValue(page, out var view))
            {
                view = page switch {
                    ReceiverPage.Overview => new OverviewView(), ReceiverPage.LeftHand => new LeftHandView(),
                    ReceiverPage.Controls => new ControlsView(), ReceiverPage.Motion => new MotionView(),
                    ReceiverPage.Diagnostics => new DiagnosticsView(), _ => throw new ArgumentOutOfRangeException(nameof(page))
                };
                pages.Add(page, view);
            }
            PageHost.Content = view;
            PageScroll.ScrollToTop();
        }
        PageScroll.Visibility = editingLayout ? Visibility.Collapsed : Visibility.Visible;
        LayoutPane.Visibility = editingLayout ? Visibility.Visible : Visibility.Collapsed;
        UpdatePolling();
    }

    private async void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) await model.Settings.SaveAsync();
    }

    internal void SetHostMinimized(bool value)
    {
        minimized = value;
        UpdatePolling();
    }

    private void UpdatePolling()
    {
        if (layout != null && LayoutHost.Content == layout)
            layout.SetPollingActive(!closed && !minimized && IsVisible && LayoutPane.IsVisible);
    }

    private void ToggleLayoutWindow()
    {
        if (layout == null || closed) return;
        if (expanded?.IsVisible == true) { expanded.ReturnToReceiver(); return; }
        layout.SetPollingActive(false);
        LayoutHost.Content = null;
        layout.SetExpanded(true);
        expanded ??= new(layout, ReturnFromLayout) { Owner = Window.GetWindow(this) };
        expanded.Content = layout;
        expanded.Open();
    }

    private void ReturnLayoutHere(object sender, RoutedEventArgs e) => expanded?.ReturnToReceiver();

    private void ReturnFromLayout()
    {
        if (expanded == null || layout == null) return;
        expanded.Content = null;
        layout.SetExpanded(false);
        LayoutHost.Content = layout;
        if (DataContext is MainViewModel model) model.CurrentPage = ReceiverPage.Layout;
        var owner = Window.GetWindow(this);
        if (owner != null)
        {
            owner.Show();
            if (owner.WindowState == WindowState.Minimized) owner.WindowState = WindowState.Normal;
            owner.Activate();
        }
        UpdatePolling();
    }

    internal void CloseLayout()
    {
        closed = true;
        layout?.SetPollingActive(false);
        expanded?.CloseForShutdown();
    }
}
