using System.Net;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class DockWorkspaceTests
{
    // Mount the shipping workspace without MainWindow's tray, startup or output devices.
    internal static void Run(StartupViewModel startup, string pictures)
    {
        string directory = Directory.CreateTempSubdirectory("rightpad-dock-ui-").FullName;
        string path = Path.Combine(directory, "settings.json");
        var baseline = RuntimeSettings.Default with { LeftMoveEnabled = true, LeftDoubleTapIntervalMs = 300,
            TouchMode = TouchMode.C_Z1, SensitivityX = 12, SensitivityY = 12, LeftRing = new() { Slots = new() { Top = new(ModeBindingKind.Keyboard, "Esc") } } };
        var store = new RuntimeSettingsStore(baseline);
        var settings = new SettingsViewModel(store, new(path));
        var runtime = new ReceiverRuntime(store, TextWriter.Null, MouseBackend.VirtualHid, new(IPAddress.Loopback, 0),
            motionMode: MotionMode.M_R1, useProductMotionSettings: true);
        var model = new MainViewModel(runtime, settings, startup);
        model.Refresh();
        var panel = new DockWorkspace { DataContext = model };
        var window = new Window { Content = panel, Width = 1100, Height = 720, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false, Left = -15000, Top = -15000 };
        try
        {
            window.Show();
            Flush();
            Directory.CreateDirectory(pictures);
            var nav = (ListBox)panel.FindName("Navigation");
            var host = (ContentControl)panel.FindName("PageHost");
            Check(nav.Items.Count == 6 && host.Content is OverviewView && model.CurrentPage == ReceiverPage.Overview,
                "the normal shell opens the dock overview with six direct destinations");
            Button FindButton(string id) => Descendants(panel).OfType<Button>().Single(b => b.IsVisible && AutomationProperties.GetAutomationId(b) == id);
            void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(); }
            void Go(ReceiverPage page)
            {
                nav.SelectedValue = page;
                Flush();
                Check(model.CurrentPage == page, "sidebar reaches " + page);
            }
            void Picture(string name)
            {
                panel.UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(panel);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(Path.Combine(pictures, name + ".png"));
                encoder.Save(file);
            }
            Picture("overview");
            Click(FindButton("OpenLeftHand"));
            var left = (LeftHandView)host.Content;
            Check(model.CurrentPage == ReceiverPage.LeftHand, "left berth uses the same primary navigation");
            Picture("left");
            var output = (ComboBox)left.FindName("MoveOutput");
            output.IsDropDownOpen = true;
            Flush();
            var popup = (System.Windows.Controls.Primitives.Popup)output.Template.FindName("PART_Popup", output);
            Check(popup.IsOpen && output.Items.Count == 2, "styled MOVE dropdown opens with both choices");
            output.IsDropDownOpen = false;
            output.SelectedValue = LeftMoveOutputMode.KeyboardWasd;
            Flush();
            Go(ReceiverPage.Overview);
            Check(store.Current == baseline && settings.HasUnsavedChanges && !File.Exists(path), "navigation preserves the draft without publishing");
            var summary = Descendants(panel).OfType<TextBlock>().Single(t => t.IsVisible && AutomationProperties.GetAutomationId(t) == "SavedMoveOutput");
            Check(summary.Text.Contains("Xbox"), "overview shows committed output while WASD is a draft");
            Click(FindButton("SaveSettings"));
            WaitFor(() => !settings.IsSaving);
            Check(SettingsFileStore.Load(path).Settings == (baseline with { LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd }) &&
                summary.Text.Contains("WASD"), "global Save writes the selected change and refreshes the overview");
            Click(FindButton("OpenRightHand"));
            Check(model.CurrentPage == ReceiverPage.Controls && host.Content is ControlsView, "right berth opens the combined tap and Mode editor");
            var touchpad = (Border)((ControlsView)host.Content).FindName("Touchpad");
            Check(Descendants(touchpad).OfType<NumericEditor>().Select(editor => editor.DataContext)
                .SequenceEqual(new[] { settings.TapMaxDuration, settings.MovementThreshold, settings.ClickHold, settings.DoubleTapInterval }),
                "the right-hand page edits all four touchpad fields on the shared settings draft");
            Click(FindButton("ModePurposeMenu"));
            Check(Descendants(host).OfType<RingEditor>().Any(r => r.IsVisible), "right Ring appears inline");
            Click(FindButton("ModePurposeGesture"));
            Check(Descendants(host).OfType<ModeGestureEditor>().Any(g => g.IsVisible), "gesture controls appear on the right page");
            Click(FindButton("ModePurposeSingle"));
            Picture("right");
            DispatcherTimer? polling = null;
            foreach (var page in new[] { ReceiverPage.Motion, ReceiverPage.Layout, ReceiverPage.Diagnostics })
            {
                Go(page);
                if (page == ReceiverPage.Layout)
                {
                    var editor = (RemoteLayoutView)((ContentControl)panel.FindName("LayoutHost")).Content;
                    polling = (DispatcherTimer)typeof(RemoteLayoutView).GetField("timer",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(editor)!;
                    Check(polling.IsEnabled, "layout starts its existing query timer on entry");
                    panel.SetHostMinimized(true);
                    Check(!polling.IsEnabled, "minimizing suspends layout polling");
                    panel.SetHostMinimized(false);
                    Check(polling.IsEnabled, "restoring resumes the sole layout timer");
                }
                if (page == ReceiverPage.Diagnostics) Check(polling?.IsEnabled == false, "leaving the layout page suspends its timer");
                Picture(page.ToString().ToLowerInvariant());
            }
            window.Width = 860; window.Height = 600;
            foreach (var page in Enum.GetValues<ReceiverPage>())
            {
                Go(page);
                var scroll = (ScrollViewer)panel.FindName("PageScroll");
                if (scroll.IsVisible)
                    Check(scroll.ExtentWidth <= scroll.ViewportWidth + 1, "main content fits minimum window on " + page);
            }
            Check(!settings.HasUnsavedChanges && store.Current.LeftDoubleTapIntervalMs == 300, "page visits preserve committed settings");
        }
        finally
        {
            panel.CloseLayout();
            window.Close();
            Directory.Delete(directory, true);
        }
    }

    private static void Flush() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void WaitFor(Func<bool> condition)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(5)) { Flush(); Thread.Sleep(5); }
        Flush();
        Check(condition(), "fixture save completed");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
