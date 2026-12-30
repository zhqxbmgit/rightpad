using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;

namespace Rightpad.Receiver;

// Only the side-by-side phone validation build. The scheduled guard, not
// a command line or the face app, owns the single-use start and stop.
internal static class PhoneEntry
{
    internal const string Purpose = "face-phone-check-v1";
    internal const int LimitSeconds = 120;
    private sealed class NoStartup : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name, string command) => throw new InvalidOperationException();
        public void Delete(string name) => throw new InvalidOperationException();
    }

    internal static bool Allowed(JsonElement plan, string ticket, string root, string exe, int session)
    {
        if (!Guid.TryParseExact(ticket,"N",out _) || session <= 0 ||
            !Regex.IsMatch(root, @"\AC:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-session-r[1-9][0-9]*\z") ||
            !Regex.IsMatch(exe, @"\AC:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-phone-r[1-9][0-9]*\\candidate\\Release\\Rightpad\.Receiver\.exe\z"))
            return false;
        return plan.GetProperty("purpose").GetString()==Purpose &&
            plan.GetProperty("live").ValueKind==JsonValueKind.True &&
            plan.GetProperty("faceOutput").ValueKind==JsonValueKind.False &&
            plan.GetProperty("key").GetString()==ticket &&
            plan.GetProperty("session").GetInt32()==session &&
            plan.GetProperty("root").GetString()==root &&
            plan.GetProperty("testExe").GetString()==exe;
    }

    internal static bool Fresh(DateTime now, DateTime last) => now>=last && now-last<TimeSpan.FromSeconds(5);

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is not ["--dev-settings-path",var file] || !Path.IsPathFullyQualified(file) ||
            Path.GetFileName(file)!="trial-settings.json" || Path.GetDirectoryName(file) is not string root ||
            Environment.ProcessPath is not string exe || Path.GetFileName(exe)!="Rightpad.Receiver.exe" ||
            Environment.GetEnvironmentVariable("RIGHTPAD_MTRIAL_TICKET") is not string ticket ||
            !Guid.TryParseExact(ticket,"N",out _) || !Path.IsPathFullyQualified(root) ||
            Path.GetFullPath(file)!=file) return 2;
        string At(string name) => Path.Combine(root,name);
        JsonDocument Read(string name) => JsonDocument.Parse(File.ReadAllBytes(At(name+".json")));
        var clock=Stopwatch.StartNew();
        try
        {
            using var self=Process.GetCurrentProcess();
            using var doc=Read("plan");
            var plan=doc.RootElement;
            string Value(string name) => plan.GetProperty(name).GetString() ?? throw new InvalidDataException();
            if (!Allowed(plan,ticket,root,exe,self.SessionId)) return 3;
            using var start=Read("switch");
            using var guarding=Read("guarding");
            if (start.RootElement.GetProperty("data").GetInt32()!=plan.GetProperty("original").GetInt32() ||
                guarding.RootElement.GetProperty("data").ValueKind!=JsonValueKind.True ||
                !EventWaitHandle.TryOpenExisting(@"Local\rightpad.MTrial.Stop."+ticket,out var stop)) return 4;
            Process Peer(string role,JsonDocument marker)
            {
                using var record=Read(role+"-ready");
                var data=record.RootElement.GetProperty("data");
                var p=Process.GetProcessById(data.GetProperty("context").GetProperty("pid").GetInt32());
                if (p.Id!=marker.RootElement.GetProperty("owner").GetInt32() ||
                    p.StartTime.ToFileTimeUtc().ToString()!=data.GetProperty("birth").GetString() ||
                    p.SessionId!=self.SessionId || p.HasExited) throw new InvalidDataException();
                return p;
            }
            using var lease=stop;
            using var primary=Peer("Trial",start);
            using var reserve=Peer("Reserve",guarding);
            using var mutex=new Mutex(true,@"Local\rightpad.Receiver.Gui",out bool first);
            var desktop=new WindowsInputEnvironmentSnapshot.Reads();
            bool ReserveCurrent()
            {
                var last=File.GetLastWriteTimeUtc(At("reserve-heartbeat"));
                return Fresh(DateTime.UtcNow,last);
            }
            bool End() => stop.WaitOne(0) || primary.HasExited || reserve.HasExited ||
                clock.Elapsed.TotalSeconds>=LimitSeconds || File.Exists(At("stop")) ||
                File.Exists(At("recovering.json")) || File.Exists(At("restored.json")) ||
                !ReserveCurrent() ||
                desktop.ActiveConsoleSession()!=self.SessionId || desktop.InputDesktop()!="Default";
            if (!first || primary.Id==reserve.Id || End() ||
                !desktop.ProcessInfo((uint)self.Id).Integrity.StartsWith("Medium (",StringComparison.Ordinal)) return 5;
            // No repair or fallback to the user's default identity or settings.
            using var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
            if (Convert.ToHexString(SHA256.HashData(locked))!=Value("settingsHash") ||
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.ChangeExtension(exe,"dll"))))!=Value("testHash")) return 6;
            var bytes=File.ReadAllBytes(At("receiver-id.copy"));
            if (bytes.Length!=32 || Convert.ToHexString(SHA256.HashData(bytes))!=Value("identityHash")) return 6;
            var id=Convert.FromHexString(bytes);
            var loaded=SettingsFileStore.Load(file);
            if (loaded.Warning!=null || !loaded.Settings.IsProductValid || End()) return 7;
            var settings=new RuntimeSettingsStore(loaded.Settings);
            var disk=new SettingsFileStore(file);
            using var flight=new FlightRecorder(new RollingFlightRecordStorage(At("diagnostics")),
                captureEnvironment:()=>new(){["inputDesktopName"]=desktop.InputDesktop(),["inputDesktopReadSucceeded"]=true});
            var runtime=new ReceiverRuntime(settings,TextWriter.Null,MouseBackendDefaults.Production,
                identityFactory:()=>id, motionMode:Program.NormalGuiMotionMode,useProductMotionSettings:true,
                flightRecorder:flight,fnSoundFactory:()=>new FnLayerSound(_=>{}));
            flight.StartSnapshots(runtime.CaptureSnapshot,TimeSpan.FromMilliseconds(500));
            var app=new App();
            app.InitializeComponent();
            if (End()) return 8;
            var window=new MainWindow(runtime,new(settings,disk,null),new(new(new NoStartup(),exe)),disk,()=>{})
                { IsEnabled=false,ShowActivated=false,Title="手机控制核验 · 面部输出关闭" };
            window.Loaded+=(_,_)=>window.Hide();
            window.WatchPhones(At,End);
            return app.Run(window);
        }
        catch (Exception) { return 9; }
    }
}

internal sealed partial class ModeSession
{
    internal bool StopContactActive { get { lock (gate) return touching; } }

    // Observe the existing Mode stream without granting any keyboard capability.
    internal bool ObserveStopOnly(FaceStopSignal signal,long now)
    {
        lock (gate)
        {
            if (!TrialOnly || !PhonesOnly || stopped || !armed || !presence.Connected ||
                touching || held || faceStop!=null || error!=null || signal.Reason!=FaceStopReason.None ||
                now<seen || Stopwatch.GetElapsedTime(seen,now)>=Lease) return false;
            faceStop=signal;
            signal.Observe(seen,false);
            return true;
        }
    }
}

public partial class MainWindow
{
    internal void WatchPhones(Func<string,string> at,Func<bool> end)
    {
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(150)};
        var observation=new FaceStopSignal();
        var check=new Stopwatch();
        ModeSession? attached=null;
        timer.Tick+=async (_,_)=>{
            try
            {
                if (!end())
                {
                    File.WriteAllText(at("window-heartbeat"),"phones");
                    if (!File.Exists(at("go.json"))) return;
                    if (!check.IsRunning) check.Start();
                    if (check.Elapsed.TotalSeconds<30 && runtime.LeftHandConnected &&
                        runtime.ModeSession is {TrialOnly:true,PhonesOnly:true} mode)
                    {
                        if (attached==null)
                        {
                            if (!mode.ObserveStopOnly(observation,Stopwatch.GetTimestamp())) return;
                            attached=mode;
                            File.WriteAllText(at("mode-ready"),"observing");
                        }
                        if (attached==mode && observation.Ready(Stopwatch.GetTimestamp())) return;
                        if (attached==mode && observation.Reason==FaceStopReason.ModeHold)
                        {
                            if (!File.Exists(at("mode-hold"))) File.WriteAllText(at("mode-hold"),"10s");
                            // Keep the phone's original action until the physical UP.
                            if (mode.StopContactActive) return;
                        }
                    }
                }
            }
            catch (Exception) { /* Stop on loss of access to the shared task. */ }
            timer.Stop();
            attached?.ForgetFace(observation);
            observation.Dispose();
            if (!trayBehavior.IsExitRequested)
                await trayBehavior.ExitAsync(()=>true,StopForTrayExitAsync,settingsFile.FlushAsync,
                    DisposeTray,()=>Application.Current.Shutdown());
        };
        timer.Start();
    }
}
