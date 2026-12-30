using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Manager;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private sealed class NoStartup : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name, string command) => throw new NotSupportedException();
        public void Delete(string name) => throw new NotSupportedException();
    }

    private static void Workspace(string path)
    {
        var face = new Routes(Key("A",BindingKind.Xbox,Tap),Key("E"),30);
        var config = RuntimeSettings.Default with
        {
            LeftMoveEnabled = true, LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd,
            LeftRing = new() { Slots = new() { UpperRight = new(ModeBindingKind.Keyboard,"E") } }
        };
        string Show(RuntimeSettings settings, Routes? f) => string.Join("\n", BindingReview.Find(settings,f).Select(x=>x.Text));
        var duplicates = Show(config, face);
        Check(duplicates.Contains("下滑") && duplicates.Contains("右上") && duplicates.Contains("右眼"), "fixed and menu conflicts");
        var fn = config with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer };
        Check(!Show(fn, face).Contains("右上") && Show(fn, new(Key("RB",BindingKind.Xbox),null,30)).Contains("FN"), "inactive ring");
        Check(!Show(config, new(Key("A"),null,30)).Contains("Xbox A"), "typed A");
        var regions = config with { ModeControl = new() { Purpose = ModePurpose.GestureBinding,
            Gesture = new() { First=new(ModeBindingKind.Climb, "toggle"), Second = new(Menu:true) },
            Slots = new() { Bottom = new(ModeBindingKind.Driving,"toggle"), Top = new(ModeBindingKind.Keyboard,"E") }},
            Driving = new(DrivingOutput.KeyboardAD) };
        string enabled = Show(regions,face);
        Check(enabled.Contains("攀爬") && enabled.Contains("驾驶") && enabled.Contains("二档环形菜单"), "indirect reachability");
        Check(BindingReview.Find(regions,null).Any(d=>d.Key=="Xbox A" && d.Conditional), "layer-only reuse");
        Check(!Show(config with { Driving = new(DrivingOutput.KeyboardAD) },face).Contains("驾驶"), "no switch, no warning");
        Check(Show(config with { ModeControl = new() { Purpose=ModePurpose.FireAndAim } },null).Contains("开火"), "fire and aim");
        Check(Show(config with { ModeControl = new(ModeBindingKind.Gamepad,"LS") },
            new(Key("L3",BindingKind.Xbox),null,30)).Contains("左摇杆按下"), "L3 alias");
        var app = new App();
        app.InitializeComponent();
        var store = new RuntimeSettingsStore(config);
        var settings = new SettingsViewModel(store,new(Path.Combine(path, "fixture-settings.json")));
        var runtime = new ReceiverRuntime(store,TextWriter.Null,MouseBackend.VirtualHid, new(IPAddress.Loopback, 0),
            mouseFactory: () => throw new NotSupportedException(), gamepadFactory: () => throw new NotSupportedException(),
            modeKeyboardFactory: () => throw new NotSupportedException(), useProductMotionSettings:true, motionMode:MotionMode.M_R1);
        var model = new MainViewModel(runtime,settings,new(new(new NoStartup(), Environment.ProcessPath!)));
        var workspace = new DockWorkspace { DataContext = model };
        using var notice = new DockNotice(workspace,settings);
        var nav = (ListBox)workspace.FindName("Navigation");
        void Layout(int width, int height)
        {
            workspace.Measure(new Size(width,height));
            workspace.Arrange(new Rect(0,0,width,height));
            workspace.UpdateLayout();
            Check(notice.Summary.ActualWidth >= 240 && notice.Summary.TranslatePoint(new(),workspace).X +
                notice.Summary.ActualWidth <= width, "summary fits");
        }
        Layout(860,600);
        Check(nav.Items.Count == 6 && notice.Lines[0].Contains("未连接"), "six pages and offline");
        using var limit = new CancellationTokenSource(10_000);
        var id = Guid.NewGuid();
        var name = LocalLink.Name(id);
        using var server = LocalWorker.Server(name);
        using var desk = new SimulatedDesk();
        using var child = new OwnedChild(Environment.ProcessPath!, Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
            "--source", name, id.ToString("N"), Environment.ProcessId.ToString(), "bindings");
        using var channel = new ReceiverChannel(server, desk, id, notice.Update);
        Task.Run(async () =>
        {
            await LocalLink.Accept(server, child, id, limit.Token);
            var transfer = await channel.Next(limit.Token);
            Check(transfer.Submitted == 0 && desk.Empty, "paused binding announcement cannot press");
        }).GetAwaiter().GetResult();
        workspace.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        notice.Summary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(notice.Open && notice.Lines.Any(x=>x.Contains("右眼")), "one click shows duplicate sources");
        notice.Update(face, new(Key("Esc"),null,30));
        Check(notice.Lines.Any(x=>x.Contains("尚未生效")) && notice.Lines.Any(x=>x.Contains("已保存")) &&
            notice.Lines.Any(x=>x.Contains("未发现重复")) && notice.Lines.Any(x=>x.Contains("右眼")),
            "removing a duplicate in a draft preserves the saved warning");
        notice.Update(face);
        settings.Mode.Select(ModeBindingKind.Keyboard, "E");
        Check(settings.CanSave && notice.Lines.Any(x=>x.Contains("草稿")) &&
            notice.Lines.Count(x=>x.Contains("右手 M"))==1, "separate drafts, save enabled");
        model.CurrentPage = ReceiverPage.Controls;
        Layout(860,600);
        Layout(1100,720);
        var image = new RenderTargetBitmap(1100,720,96,96,PixelFormats.Pbgra32);
        image.Render(workspace);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var stream = File.Open(Path.Combine(path,"dock-fixture.png"),FileMode.CreateNew)) png.Save(stream);
        // Mount no Window and never run App. Pump the existing dispatcher's
        // continuation just as WPF does on the interactive thread.
        var save = settings.SaveAsync();
        var frame = new System.Windows.Threading.DispatcherFrame();
        _ = save.ContinueWith(_ => workspace.Dispatcher.InvokeAsync(()=>frame.Continue=false,
            System.Windows.Threading.DispatcherPriority.ContextIdle));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        Check(save.GetAwaiter().GetResult() && !notice.Lines.Any(x=>x.Contains("草稿")) &&
            notice.Lines.Any(x=>x.Contains("右手 M")), "commit publishes notice");
        var failedSettings = new SettingsViewModel(new(config),
            new(Path.Combine(path, "fixture-settings.json", "cannot-write.json")));
        using (var failed = new DockNotice(workspace, failedSettings))
        {
            failed.Update(face);
            failedSettings.Mode.Select(ModeBindingKind.Keyboard, "E");
            Check(!failedSettings.SaveAsync().GetAwaiter().GetResult() && failedSettings.CommittedSettings == config &&
                failedSettings.Notice.Length > 0 && failed.Lines.Any(x => x.Contains("草稿")), "failed save retains draft and error");
        }
        Check(SpinWait.SpinUntil(() => child.Exited, 2000) && child.ExitCode == 0, "paused source retired");
        channel.Dispose();
        Check(notice.Lines[0].Contains("未连接") && notice.Lines.All(x=>!x.Contains("右眼")) &&
            notice.Lines.Any(x=>x.Contains("右手 M")), "offline still checks both phones");
        Check(runtime.LocalEndpoint == null && runtime.DiscoveryEndpoint == null && runtime.ModeSession == null, "shell not started");
        workspace.CloseLayout();
        Passed("binding review in offscreen dock, six pages, minimum size, draft, save and disconnect");
    }
}
