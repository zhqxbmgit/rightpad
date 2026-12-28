using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace Rightpad.Receiver;

// Only the isolated build includes this entry. No motion or output substitutions.
internal static class F6Entry
{
    internal sealed class NoStartup : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name,string command) => throw new InvalidOperationException();
        public void Delete(string name) => throw new InvalidOperationException();
    }
    internal static bool Allowed(JsonElement plan,string ticket,string? exe) =>
        plan.GetProperty("round").GetInt32()==19 && plan.GetProperty("live").GetBoolean()
        && plan.GetProperty("freeDesktop").GetBoolean() && plan.GetProperty("key").GetString()==ticket
        && string.Equals(exe,plan.GetProperty("testExe").GetString(),StringComparison.OrdinalIgnoreCase);

    [STAThread]
    public static int Main(string[] args)
    {
        if(string.Equals(Path.GetFileName(Environment.ProcessPath),DailyReceiverRecovery.WatcherName,
            StringComparison.OrdinalIgnoreCase)) return DailyReceiverRecovery.RunWatcher(args);
        if(args is not ["--dev-settings-path",var file] || !Path.IsPathFullyQualified(file) ||
            Path.GetFileName(file)!="trial-settings.json" || Path.GetDirectoryName(file) is not string root ||
            Environment.GetEnvironmentVariable("RIGHTPAD_MTRIAL_TICKET") is not string ticket ||
            !Guid.TryParseExact(ticket,"N",out _)) return 2;
        string At(string name)=>Path.Combine(root,name);
        try
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(At("plan.json")));
            if(!Allowed(doc.RootElement,ticket,Environment.ProcessPath) || !File.Exists(At("switch.json")) ||
                !File.Exists(At("guarding.json")) || !EventWaitHandle.TryOpenExisting(
                    @"Local\rightpad.MTrial.Stop."+ticket,out var stop)) return 3;
            using(stop)
            using(var mutex=new Mutex(true,@"Local\rightpad.Receiver.Gui",out bool first))
            {
                bool End()=>stop.WaitOne(0) || File.Exists(At("stop")) || File.Exists(At("recovering.json"))
                    || DateTime.UtcNow-File.GetLastWriteTimeUtc(At("reserve-heartbeat"))>TimeSpan.FromSeconds(6);
                if(!first || End() || !File.Exists(file)) return 4;
                var loaded=SettingsFileStore.Load(file);
                if(loaded.Warning!=null || loaded.Settings is not {TouchMode:TouchMode.SmoothBrake,
                    SensitivityX:10,SensitivityY:10,AutoSwitchSensitivity:false} ||
                    loaded.Settings.SmoothBrake!=SmoothBrakeParameters.Default) return 5;
                var settings=new RuntimeSettingsStore(loaded.Settings);
                var disk=new SettingsFileStore(file);
                var desktop=new WindowsInputEnvironmentSnapshot.Reads();
                using var flight=new FlightRecorder(new RollingFlightRecordStorage(At("diagnostics")),
                    captureEnvironment:()=>new(){["inputDesktopName"]=desktop.InputDesktop(),["inputDesktopReadSucceeded"]=true});
                var runtime=new ReceiverRuntime(settings,TextWriter.Null,MouseBackendDefaults.Production,
                    motionMode:Program.NormalGuiMotionMode,useProductMotionSettings:true,
                    flightRecorder:flight,fnSoundFactory:()=>new FnLayerSound(_=>{}));
                flight.StartSnapshots(runtime.CaptureSnapshot,TimeSpan.FromMilliseconds(500));
                var app=new App();
                app.InitializeComponent();
                var main=new MainWindow(runtime,new(settings,disk,loaded.Warning),
                    new(new(new NoStartup(),Environment.ProcessPath!)),disk,()=>{});
                main.Title="临时体验 · "+main.Title;
                main.WatchF6(At,End);
                return app.Run(main);
            }
        }
        catch(Exception ex)
        {
            try { File.WriteAllText(At("trial-error.txt"),ex.ToString()); } catch(IOException) {}
            return 6;
        }
    }
}

public partial class MainWindow
{
    internal static int Remaining(long ms)=>Math.Max(0,900-(int)(ms/1000));

    internal static (Window Panel,TextBlock Label,Button Finish) F6Panel()
    {
        var area=SystemParameters.WorkArea;
        var title=new TextBlock {Foreground=Brushes.White,FontSize=16,FontWeight=FontWeights.Bold,
            HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,9,0,8)};
        var finish=new Button {Content=new TextBlock {Text="结束并恢复日常版",Foreground=Brushes.Black,FontSize=16},
            FontSize=16,Height=48,Margin=new Thickness(8,0,8,8),BorderThickness=new Thickness(0),
            Background=new SolidColorBrush(Color.FromRgb(255,181,75)),Foreground=Brushes.Black,
            FontWeight=FontWeights.Bold,Style=null};
        var body=new StackPanel {Background=new SolidColorBrush(Color.FromRgb(17,35,48))};
        body.Children.Add(title);
        body.Children.Add(finish);
        var panel=new Window {WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,
            Topmost=true,ShowInTaskbar=false,Width=210,Height=98,Left=area.Right-226,Top=area.Top+64,
            Content=body,Title="临时体验",Background=body.Background};
        title.MouseLeftButtonDown+=(_,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)panel.DragMove();};
        return (panel,title,finish);
    }

    internal void WatchF6(Func<string,string> at,Func<bool> end)
    {
        var wait=Stopwatch.StartNew();
        var run=new Stopwatch();
        var tick=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(350)};
        var (panel,label,finish)=F6Panel();
        IsEnabled=false;
        bool done=false;
        finish.Click+=(_,_)=>done=true;
        panel.Closed+=(_,_)=>done=true;
        tick.Tick+=async (_,_)=>{
            try
            {
                if(!done && !end() && (run.IsRunning || wait.Elapsed.TotalSeconds<75))
                {
                    File.WriteAllText(at("window-heartbeat"),"alive");
                    if(!run.IsRunning)
                    {
                        if(!File.Exists(at("go.json"))) return;
                        run.Start();
                        IsEnabled=true;
                        panel.Show();
                        Activate();
                    }
                    int left=Remaining(run.ElapsedMilliseconds);
                    label.Text=$"临时体验   {left/60:00}:{left%60:00}";
                    if(left>0) return;
                }
            }
            catch(Exception) { /* Exit even if the heartbeat can no longer be written. */ }
            tick.Stop();
            if(trayBehavior.IsExitRequested) return;
            await trayBehavior.ExitAsync(()=>true,StopForTrayExitAsync,settingsFile.FlushAsync,
                DisposeTray,()=>Application.Current.Shutdown());
        };
        tick.Start();
    }
}
