using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Rightpad.Receiver;

public partial class MainWindow : Window
{
    private readonly MainViewModel model;
    private readonly ReceiverRuntime runtime;
    private readonly SettingsFileStore settingsFile;
    private readonly TrayApplicationBehavior trayBehavior = new();
    private readonly Action plannedExit;
    private readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly Forms.NotifyIcon trayIcon;
    private readonly System.Drawing.Icon trayIconImage;
    private readonly ModeMenuPresenter menuPresenter;
    private ReceiverConfirmationDialog? exitDialog;

    internal MainWindow(ReceiverRuntime runtime, SettingsViewModel settings, StartupViewModel startup,
        SettingsFileStore settingsFile, Action plannedExit)
    {
        this.runtime = runtime;
        this.plannedExit = plannedExit;
        menuPresenter = new(() => runtime.ModeSession, () => runtime.LeftMoveView);
        this.settingsFile = settingsFile;
        settings.ModeGeometry=()=>runtime.ModeSession?.Geometry;
        model = new(runtime, settings, startup);
        InitializeComponent();
        DataContext = model;
        Activated += (_, _) => UpdateWindowForeground();
        Deactivated += (_, _) => model.SetWindowForeground(false);
        IsVisibleChanged += (_, _) => UpdateWindowDisplay();
        StateChanged += (_, _) =>
        {
            Workspace.SetHostMinimized(WindowState == WindowState.Minimized);
            UpdateWindowDisplay();
        };
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        timer.Tick += (_, _) => model.Refresh();

        var iconUri = new Uri("/Rightpad.Receiver;component/Resources/Rightpad.ico", UriKind.Relative);
        using var iconStream = System.Windows.Application.GetResourceStream(iconUri).Stream;
        using var smallIcon = new System.Drawing.Icon(iconStream, Forms.SystemInformation.SmallIconSize);
        trayIconImage = (System.Drawing.Icon)smallIcon.Clone();
        trayIcon = new Forms.NotifyIcon
        {
            Icon = trayIconImage,
            Text = "rightpad Receiver",
            ContextMenuStrip = CreateTrayMenu(),
            Visible = true
        };
        trayIcon.DoubleClick += (_, _) => Dispatcher.InvokeAsync(RestoreWindow);
    }
    private void UpdateWindowForeground() => model.SetWindowForeground(IsActive && IsVisible && WindowState != WindowState.Minimized);

    private void UpdateWindowDisplay()
    {
        UpdateWindowForeground();
        UpdateRefreshTimer(timer, model, IsLoaded && IsVisible && !trayBehavior.IsExitRequested,
            WindowState == WindowState.Minimized);
    }

    internal static void UpdateRefreshTimer(DispatcherTimer timer, MainViewModel model, bool visible, bool minimized)
    {
        if (!visible || minimized)
        {
            timer.Stop();
            return;
        }
        if (timer.IsEnabled) return;
        model.Stats.ResetRates();
        timer.Start();
        model.Refresh();
    }

    private async void WindowLoaded(object sender, RoutedEventArgs e)
    {
        UpdateWindowDisplay();
        await model.StartAsync();
    }
    private void WindowSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(ObserveSessionEnd);
        int enabled = 1;
        if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
    }
    private IntPtr ObserveSessionEnd(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmEndSession = 0x0016;
        if (message == wmEndSession && wParam != IntPtr.Zero) plannedExit();
        return IntPtr.Zero;
    }
    private void WindowClosing(object? sender, CancelEventArgs e)
    {
        e.Cancel = trayBehavior.HandleClosing(Hide);
    }

    private Forms.ContextMenuStrip CreateTrayMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        var open = new Forms.ToolStripMenuItem("Open rightpad Receiver");
        open.Click += (_, _) => Dispatcher.InvokeAsync(RestoreWindow);
        var exit = new Forms.ToolStripMenuItem("Exit");
        exit.Click += (_, _) => Dispatcher.InvokeAsync(RequestExitAsync);
        menu.Items.Add(open);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exit);
        return menu;
    }

    private void RestoreWindow() => trayBehavior.Restore(
        IsVisible,
        WindowState == WindowState.Minimized,
        Show,
        () => WindowState = WindowState.Normal,
        () => Activate());

    private bool ConfirmTrayExit()
    {
        if (exitDialog is not null)
        {
            exitDialog.Activate();
            return false;
        }
        var dialog = new ReceiverConfirmationDialog();
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            dialog.Owner = this;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.ShowInTaskbar = false;
        }
        exitDialog = dialog;
        try { return dialog.ShowDialog() == true; }
        finally { exitDialog = null; }
    }

    private Task RequestExitAsync() => trayBehavior.ExitAsync(ConfirmTrayExit, StopForTrayExitAsync,
        settingsFile.FlushAsync, DisposeTray, () => Application.Current.Shutdown());

    private Task StopForTrayExitAsync()
    {
        plannedExit();
        IsEnabled = false;
        timer.Stop();
        menuPresenter.Dispose();
        Workspace.CloseLayout();
        return runtime.StopAsync();
    }

    private void DisposeTray()
    {
        trayIcon.Visible = false;
        trayIcon.ContextMenuStrip?.Dispose();
        trayIcon.Dispose();
        trayIconImage.Dispose();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);
}
