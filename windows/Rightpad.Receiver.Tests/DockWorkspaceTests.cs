using System.Diagnostics;
using System.Net;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ellipse = System.Windows.Shapes.Ellipse;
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
            TouchMode = TouchMode.SmoothBrake, SensitivityX = 12, SensitivityY = 12, LeftRing = new() { Slots = new() { Top = new(ModeBindingKind.Keyboard, "Esc") } } };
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
            foreach (var id in new[] { "LeftPhoneBattery", "RightPhoneBattery" })
            {
                var text = Descendants(host).OfType<TextBlock>().Single(t => AutomationProperties.GetAutomationId(t) == id);
                var row = (StackPanel)text.Parent;
                var icon = row.Children.OfType<Control>().Single();
                Check(row.DataContext is null, "a stopped receiver has no battery reading");
                Check(System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(text)?.IsControlElement() == true,
                    "the percentage is available in the Windows automation control view");
                foreach (double? percent in new double?[] { null, 0, 38, 100, null })
                {
                    row.SetCurrentValue(FrameworkElement.DataContextProperty, percent);
                    Flush();
                    var fill = (System.Windows.Shapes.Rectangle)icon.Template.FindName("ChargeFill", icon);
                    var iconParts = ((Canvas)fill.Parent).Children.OfType<System.Windows.Shapes.Rectangle>();
                    Check(iconParts.Count() == 3 && iconParts.All(shape => Equals(shape.Fill ?? shape.Stroke, icon.FindResource("GreenBrush"))) &&
                        Equals(text.Foreground, text.FindResource("TextBrush")), "green battery icon with a separate light percentage");
                    Check(text.Text == (percent is null ? "—" : $"{percent}%") && fill.Width == (percent ?? 0),
                        $"{id} reading {percent?.ToString() ?? "unknown"} rendered as '{text.Text}' with fill {fill.Width}");
                    Check(AutomationProperties.GetAutomationId(text) == id &&
                        AutomationProperties.GetName(text) == (percent is null ? "电量未知" : $"电量 {percent}%"),
                        $"{id} accessible label '{AutomationProperties.GetName(text)}' for reading {percent?.ToString() ?? "unknown"}");
                }
                row.GetBindingExpression(FrameworkElement.DataContextProperty)!.UpdateTarget();
            }
            Button FindButton(string id) => Descendants(panel).OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == id);
            Check(!FindButton("RefreshPhoneBatteries").IsEnabled, "manual battery refresh requires a running receiver");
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
            Check(Descendants(host).OfType<TextBlock>().Any(t => t.Text == "触控板 · B / M"),
                "the overview lists the current right-hand controls");
            CheckPhoneLights(panel, model, Picture);
            Click(FindButton("OpenLeftHand"));
            var left = (LeftHandView)host.Content;
            Check(model.CurrentPage == ReceiverPage.LeftHand, "left berth uses the same primary navigation");
            Picture("left");
            var doubleTap = (ComboBox)left.FindName("DoubleTapAction");
            var ringOptions = (Border)left.FindName("LeftRingOptions");
            var ringNavigation = (StackPanel)left.FindName("RingNavigationEditor");
            Check(doubleTap.Items.Count == 2 && Equals(doubleTap.SelectedValue, LeftDoubleTapAction.Ring), "old settings select Ring");
            doubleTap.SelectedValue = LeftDoubleTapAction.FnLayer;
            Flush();
            Check(settings.LeftDoubleTapAction == LeftDoubleTapAction.FnLayer && store.Current == baseline &&
                !ringOptions.IsVisible && !ringNavigation.IsVisible, "FN draft shows its fixed mapping and hides Ring options");
            Picture("left-fn");
            doubleTap.SelectedValue = LeftDoubleTapAction.Ring;
            Flush();
            Check(ringOptions.IsVisible && ringNavigation.IsVisible, "Ring editors return with their settings");
            var output = (ComboBox)left.FindName("MoveOutput");
            output.IsDropDownOpen = true;
            Flush();
            var popup = (System.Windows.Controls.Primitives.Popup)output.Template.FindName("PART_Popup", output);
            Check(popup.IsOpen && output.Items.Count == 2, "styled MOVE dropdown opens with both choices");
            output.IsDropDownOpen = false;
            output.SelectedValue = LeftMoveOutputMode.KeyboardWasd;
            var source = (ComboBox)left.FindName("MoveSource");
            Check(source.IsVisible && source.Items.Count == 2 && Equals(source.SelectedValue, LeftMoveDirectionSource.RelativeMotion),
                "MOVE has an independent source selector with the existing relative behavior selected");
            source.SelectedValue = LeftMoveDirectionSource.SystemCursor;
            var appearance = (ComboBox)left.FindName("MoveAppearance");
            Check(appearance.IsVisible && appearance.Items.Cast<ComboBoxItem>().Select(i => i.Content).SequenceEqual(
                new[] { "13 · 烟熏光锥环", "16 · 八片光环罗盘", "17 · 极光双弧舵" }) &&
                Equals(appearance.SelectedValue, LeftMoveAppearance.SmokyCone), "all three final MOVE designs are selectable");
            appearance.SelectedValue = LeftMoveAppearance.AuroraHelm;
            Flush();
            Go(ReceiverPage.Overview);
            Check(store.Current == baseline && settings.HasUnsavedChanges && !File.Exists(path), "navigation preserves the draft without publishing");
            var summary = Descendants(panel).OfType<TextBlock>().Single(t => t.IsVisible && AutomationProperties.GetAutomationId(t) == "SavedMoveOutput");
            Check(summary.Text.Contains("Xbox"), "overview shows committed output while WASD is a draft");
            Click(FindButton("SaveSettings"));
            WaitFor(() => !settings.IsSaving);
            Check(SettingsFileStore.Load(path).Settings == (baseline with { LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd,
                LeftMoveSource = LeftMoveDirectionSource.SystemCursor, LeftMoveAppearance = LeftMoveAppearance.AuroraHelm }) &&
                summary.Text.Contains("WASD"), "global Save writes the selected change and refreshes the overview");
            Click(FindButton("OpenRightHand"));
            Check(model.CurrentPage == ReceiverPage.Controls && host.Content is ControlsView, "right berth opens the combined tap and Mode editor");
            var slideCards = Descendants(host).OfType<ContentControl>().Select(c => c.Content).OfType<string>()
                .Where(title => title.EndsWith("滑动键")).ToArray();
            Check(slideCards.SequenceEqual(new[] { "B 滑动键" }) &&
                Descendants(host).OfType<NumericEditor>().Count(e => e.DataContext is NumericField field && settings.BControl.Fields.Contains(field)) == 4,
                "only B has a slide settings card, with its four bound fields");
            var touchpad = (Border)((ControlsView)host.Content).FindName("Touchpad");
            Check(Descendants(touchpad).OfType<NumericEditor>().Select(editor => editor.DataContext)
                .SequenceEqual(new[] { settings.TapMaxDuration, settings.MovementThreshold, settings.ClickHold, settings.DoubleTapInterval }),
                "the right-hand page edits all four touchpad fields on the shared settings draft");
            Click(FindButton("ModePurposeMenu"));
            Check(Descendants(host).OfType<RingEditor>().Any(r => r.IsVisible), "right Ring appears inline");
            Click(FindButton("ModePurposeGesture"));
            Check(Descendants(host).OfType<ModeGestureEditor>().Any(g => g.IsVisible), "gesture controls appear on the right page");
            var priorMode = store.Current.ModeControl;
            Click(FindButton("ModePurposeFireAndAim"));
            Check(((TextBlock)((ControlsView)host.Content).FindName("FireAndAimHelp")).IsVisible &&
                !Descendants(host).OfType<ModeGestureEditor>().Any(g => g.IsVisible) &&
                !Descendants(host).OfType<RingEditor>().Any(r => r.IsVisible) && !FindButton("ModeToggle").IsVisible &&
                store.Current.ModeControl == priorMode, "fire-and-aim shows its instructions and stays a draft");
            Click(FindButton("SaveSettings"));
            WaitFor(() => !settings.IsSaving);
            Check(store.Current.ModeControl == (priorMode with { Purpose = ModePurpose.FireAndAim }) &&
                SettingsFileStore.Load(path).Settings.ModeControl == store.Current.ModeControl, "Save persists only the new purpose");
            model.Refresh();
            Flush();
            Check(Descendants(host).OfType<TextBlock>().Single(t => AutomationProperties.GetAutomationId(t) == "ModeRuntimeStatus")
                .Text.Contains("按住开火，滑动瞄准"), "live status reflects the committed purpose after refresh");
            Picture("right-fire-and-aim");
            Click(FindButton("ModePurposeMenu"));
            var rightGroups = Descendants(host).OfType<ComboBox>().Single(c => c.IsVisible && AutomationProperties.GetName(c) == "槽位绑定 · 按键组");
            rightGroups.SelectedItem = "攀爬模式切换";
            Check(settings.Mode.Draft.Slots.Top.Selected == ModeKeys.Climb, "right Ring can select the same output type");
            Go(ReceiverPage.LeftHand);
            Click(FindButton("MenuSlot_2"));
            var leftGroups = Descendants(host).OfType<ComboBox>().Single(c => c.IsVisible && AutomationProperties.GetName(c) == "槽位绑定 · 按键组");
            leftGroups.SelectedItem = "攀爬";
            var climbGroups = Descendants(host).OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == "三星攀爬时输出 · 按键组");
            var climbKeys = Descendants(host).OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == "三星攀爬时输出 · 按键");
            Check(climbGroups.IsVisible && Equals(climbGroups.SelectedItem, "Xbox 360 手柄") && climbGroups.Items.Contains("攀爬模式切换") &&
                climbKeys.SelectedItem is ModeKey { Id: "A" }, "Samsung climb output offers the switch and defaults to A");
            var doubleTapPicker = (ComboBox)((LeftHandView)host.Content).FindName("DoubleTapAction");
            doubleTapPicker.SelectedValue = LeftDoubleTapAction.FnLayer;
            Flush();
            Check(!leftGroups.IsVisible && climbGroups.IsVisible, "Samsung climb output can be edited with FN selected");
            climbGroups.SelectedItem = "键盘 · 常用与锁定";
            climbKeys.SelectedItem = climbKeys.Items.OfType<ModeKey>().Single(k => k.Id == "Space");
            Check(settings.LeftRing.Draft.Slots.LowerRight.Selected == ModeKeys.Climb && store.Current.LeftRing.Slots == baseline.LeftRing.Slots,
                "left slot is a draft until Save");
            Click(FindButton("SaveSettings"));
            WaitFor(() => !settings.IsSaving);
            var climbSettings = SettingsFileStore.Load(path).Settings;
            Check(climbSettings.LeftRing.Slots == baseline.LeftRing.Slots.With(2,new(ModeBindingKind.Climb,"toggle")) &&
                climbSettings.ModeControl == (priorMode with { Purpose = ModePurpose.ShortcutMenu, ClimbButton = new(ModeBindingKind.Keyboard,"Space"),
                    Slots = priorMode.Slots.With(0,new(ModeBindingKind.Climb,"toggle")) }), "left and right slots and Samsung output save independently");
            Picture("left-climb");
            Go(ReceiverPage.Controls);
            Click(FindButton("ModePurposeSingle"));
            var singleGroups = Descendants(host).OfType<ComboBox>().Single(c => c.IsVisible && AutomationProperties.GetName(c) == "Mode 输出 · 按键组");
            singleGroups.SelectedItem = ModeKeys.Climb.Name;
            Check(settings.Mode.Draft.Selected == ModeKeys.Climb && !FindButton("ModeToggle").IsVisible, "M single switch has no physical hold selector");
            Click(FindButton("SaveSettings"));
            WaitFor(() => !settings.IsSaving);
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

    private static void CheckPhoneLights(DockWorkspace panel, MainViewModel model, Action<string> picture)
    {
        (Ellipse Light, TextBlock Label) StatusInCard(string id)
        {
            var card = Descendants(panel).OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == id);
            var light = Descendants(card).OfType<Ellipse>().Single();
            var label = ((StackPanel)light.Parent).Children.OfType<TextBlock>().Single();
            return (light, label);
        }

        var left = StatusInCard("OpenLeftHand");
        var right = StatusInCard("OpenRightHand");
        Check(Descendants(panel).OfType<Ellipse>().Count() == 2 &&
            !Descendants(panel).OfType<TextBlock>().Any(t => AutomationProperties.GetAutomationId(t) == "GlobalStatus"),
            "the overview shows one connection light per phone and removes the global header status");
        Check(AutomationProperties.GetAutomationId(right.Label) == "Status", "right status remains available to automation");

        var green = ((SolidColorBrush)panel.FindResource("GreenBrush")).Color;
        var gray = ((SolidColorBrush)panel.FindResource("MutedBrush")).Color;
        long now = Stopwatch.GetTimestamp();
        var running = new RuntimeStatsSnapshot(1, ReceiverState.Running);
        var online = new SenderPresence(1, now, true);
        void Expect(RuntimeStatsSnapshot snapshot, Color leftColor, string leftText, Color rightColor, string rightText)
        {
            model.Stats.Refresh(snapshot, now);
            Flush();
            Check(((SolidColorBrush)left.Light.Fill).Color == leftColor && left.Label.Text == leftText, $"left lamp and caption: {leftText}");
            Check(((SolidColorBrush)right.Light.Fill).Color == rightColor && right.Label.Text == rightText, $"right lamp and caption: {rightText}");
        }
        Expect(running, gray, "等待左手机", gray, "等待右手机");
        Expect(running with { Presence = online }, gray, "等待左手机", green, "右手机已连接");
        picture("overview-right-connected");
        var both = running with { LeftHandConnected = true, Presence = online };
        Expect(both, green, "左手机已连接", green, "右手机已连接");
        var expired = online with { LastSeenAtTicks = now - Stopwatch.Frequency * 3 };
        Expect(both with { Presence = expired }, green, "左手机已连接", gray, "右手机已断开");
        Expect(both with { RuntimeState = ReceiverState.Stopping }, gray, "接收器停止中", gray, "接收器停止中");
        Expect(both with { RuntimeState = ReceiverState.Error }, Colors.Coral, "接收器异常", Colors.Coral, "接收器异常");
        Expect(both with { RuntimeState = ReceiverState.Starting }, gray, "接收器启动中", gray, "接收器启动中");
        Expect(both, green, "左手机已连接", green, "右手机已连接");
        Expect(model.Runtime.CaptureSnapshot(), gray, "接收器已停止", gray, "接收器已停止");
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
