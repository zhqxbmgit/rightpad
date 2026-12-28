using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class F6Checks
{
    [STAThread]
    public static int Main(string[] args)
    {
        if(args is not ["--f6"]) return Program.Main(args).GetAwaiter().GetResult();
        Equal(2,F6Entry.Main([]),"no bare startup");
        Equal(2,F6Entry.Main(["--dev-settings-path","settings.json"]),"no daily settings");
        foreach(bool live in new[]{false,true})
        {
            var plan=JsonSerializer.SerializeToElement(new{live,round=19,freeDesktop=true,key="expected",testExe="test"});
            Equal(live,F6Entry.Allowed(plan,"expected","test"),"inspection lock");
            Check(!F6Entry.Allowed(plan,"wrong","test") && !F6Entry.Allowed(plan,"expected","other"),"binding");
        }
        var startup=new StartupRegistration(new F6Entry.NoStartup(),@"C:\fake\Rightpad.Receiver.exe");
        Check(!startup.SetEnabled(true).Enabled && startup.SetEnabled(false).Notice!="","startup isolation");
        ReceiverTouchModeTests.F6Switch().GetAwaiter().GetResult();
        Console.WriteLine("PASS F6 lease, startup lock, cold 03/01, custom M 500 switches");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {Source=new Uri("/Rightpad.Receiver;component/Resources/GravityDockTheme.xaml",UriKind.Relative)});
        var (panel,label,finish)=MainWindow.F6Panel();
        var body=(FrameworkElement)panel.Content;
        label.Text="临时体验   15:00";
        body.Measure(new Size(210,98));
        body.Arrange(new Rect(0,0,210,98));
        body.UpdateLayout();
        Check(finish.ActualWidth>175 && finish.ActualHeight>=46 && label.ActualWidth<204,"control bounds");
        bool clicked=false;
        finish.Click+=(_,_)=>clicked=true;
        finish.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Check(clicked && !panel.ShowActivated && panel.Topmost && MainWindow.Remaining(0)==900 &&
            MainWindow.Remaining(899999)==1 && MainWindow.Remaining(900000)==0,"exit/time");
        var bmp=new RenderTargetBitmap(420,196,192,192,PixelFormats.Pbgra32);
        bmp.Render(body);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(Path.Combine(TestPaths.EvidenceDirectory,"f6-window.png"))) png.Save(file);
        app.Shutdown();
        Console.WriteLine("PASS desktop controls F6");
        return 0;
    }
}

internal static partial class ReceiverTouchModeTests
{
    internal static async Task F6Switch()
    {
        foreach(var start in new[]{TouchMode.SteadyFollow,TouchMode.ReducedInertia})
        {
            await using var h=new Harness(TouchMode.SmoothBrake);
            await h.Gui.StartAsync();
            Actual(h,TouchMode.SmoothBrake);
            h.Store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
            Check(await h.Gui.Settings.SaveSmoothBrakeAsync(Custom),"custom");
            for(int i=0;i<3;i++)
            {
                foreach(var mode in new[]{start,start==TouchMode.SteadyFollow?TouchMode.ReducedInertia:TouchMode.SteadyFollow,
                    TouchMode.SmoothBrake})
                {
                    Check(await h.Gui.Settings.SelectTouchModeAsync(mode),"switch");
                    var s=h.R.CaptureSnapshot();
                    if(mode==TouchMode.SmoothBrake)
                        Check(s.NativeOutputCadence=="500 Hz" && s.ActiveMotionTauMs==12,"M kept");
                    else
                    {
                        Actual(h,mode);
                        Check(s.ActiveSmooth==null,"M must not leak");
                    }
                }
            }
            Check(await h.Gui.Settings.SelectTouchModeAsync(start),"persist");
            await h.R.StopAsync();
            var saved=SettingsFileStore.Load(h.Files.PathName);
            Check(saved.Warning==null && saved.Settings.TouchMode==start && saved.Settings.SmoothBrake==Custom,"reload");
            var store=new RuntimeSettingsStore(saved.Settings);
            var cold=new ReceiverRuntime(store,TextWriter.Null,MouseBackend.VirtualHid,new(System.Net.IPAddress.Loopback,0),
                ()=>new LibVirtualHidMouseOutput(new VirtualHidTests.FakeNative()),motionMode:MotionMode.M_R1,
                useProductMotionSettings:true,gamepadFactory:()=>new FakePad());
            try
            {
                await cold.StartAsync();
                var s=cold.CaptureSnapshot();
                Check(s.ActiveTouchMode==start && s.NativeOutputCadence=="250 Hz" && s.ActiveSmooth==null,"cold");
                store.Publish(store.Current with {TouchMode=TouchMode.SmoothBrake});
                s=cold.CaptureSnapshot();
                Check(s.NativeOutputCadence=="250 Hz" && s.ActiveMotionTauMs==12,"cold M clock reset");
            }
            finally { await cold.StopAsync(); }
        }
    }
}
