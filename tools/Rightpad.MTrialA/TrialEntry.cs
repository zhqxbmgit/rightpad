using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Forms = System.Windows.Forms;

namespace Rightpad.Receiver;

internal static class TrialEntry
{
    internal static Action<ResampledMotion>? Attach;
    internal static RuntimeSettingsStore ReadSettings(string file)
    {
        if (!File.Exists(file)) throw new FileNotFoundException();
        var loaded = SettingsFileStore.Load(file);
        if (!string.IsNullOrEmpty(loaded.Warning)) throw new InvalidDataException(loaded.Warning);
        return new(loaded.Settings with
        {
            SensitivityX = 15, SensitivityY = 15, TouchMode = TouchMode.C_Z1, AutoSwitchSensitivity = false
        });
    }

    internal static void Initialize(ResampledMotion m)
    {
        m.RequestCz1(ResampledMotion.ReferenceC);
        m.RequestCz1Cadence(Cz1Cadence.Hz250);
        if(!m.TrySelectTrial(TrialGroup.C)) throw new InvalidOperationException("Initial trial path unavailable");
    }

    internal static bool Ready(RuntimeStatsSnapshot s,RuntimeSettingsStore settings,TrialGroup group=TrialGroup.C)
    {
        bool reference=group==TrialGroup.C;
        var mode=TouchMode.C_Z1;
        if(s is not {RuntimeState:ReceiverState.Running,MouseAvailable:true,MouseOutputFailures:0,
            GamepadAvailable:true,GamepadFailures:0,Presence.Connected:true,LastError:null,PendingTouchMode:null,
            PendingCz1Cadence:null,ActiveCz1Cadence:Cz1Cadence.Hz250} ||
           s.ActiveTouchMode!=mode || s.SelectedTouchMode!=mode ||
           settings.Sensitivity.Settings is not {Activation:null,Normal.X:15,Normal.Y:15} ||
           settings.RequestedCz1!=ResampledMotion.ReferenceC) return false;
        return s.NativeOutputCadence=="250 Hz" && s.ActiveMotionTauMs==20 &&
            (reference ? s.MotionModeName.StartsWith("C-Z1 · Reconstruction 12 ms") &&
                s.MotionModeName.Contains("Amax 160000") && s.MotionModeName.Contains("true glide")
                : s.MotionModeName==ResampledMotion.TrialDescription(group)+" · 4 ms / 250 Hz nominal");
    }

    // Neither double-clicking this task's EXE nor starting the copied recovery
    // apphost can start a receiver. The scheduler has to own an active lease.
    [STAThread]
    public static int Main(string[] args)
    {
        // Preserve the sibling watcher's own entry point, including when
        // testing a simulated daily process. It never owns the trial lease.
        if (string.Equals(Path.GetFileName(Environment.ProcessPath),DailyReceiverRecovery.WatcherName,
                StringComparison.OrdinalIgnoreCase))
            return DailyReceiverRecovery.RunWatcher(args);
        if (args is not ["--dev-settings-path", var file] ||
            Environment.GetEnvironmentVariable("RIGHTPAD_MTRIAL_TICKET") is not string ticket ||
            !Guid.TryParseExact(ticket, "N", out _) || Path.GetFileName(file) != "trial-settings.json" ||
            Path.GetDirectoryName(file) is not string root || !Path.IsPathFullyQualified(root)) return 2;
        string At(string name) => Path.Combine(root, name);
        try
        {
            using var plan = JsonDocument.Parse(File.ReadAllText(At("plan.json")));
            var p = plan.RootElement;
            if (p.GetProperty("round").GetInt32()!=10 || !p.GetProperty("freeDesktop").GetBoolean() ||
                !p.GetProperty("live").GetBoolean() || p.GetProperty("key").GetString() != ticket ||
                !string.Equals(Environment.ProcessPath,p.GetProperty("testExe").GetString(),StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(At("switch.json")) || !File.Exists(At("guarding.json")) ||
                !EventWaitHandle.TryOpenExisting(@"Local\rightpad.MTrial.Stop." + ticket, out var stop)) return 3;
            using (stop)
            using (var mutex = new Mutex(true, @"Local\rightpad.Receiver.Gui", out bool first))
            {
                if (!first) return 4;
                var elapsed = Stopwatch.StartNew();
                bool End() => stop.WaitOne(0) || File.Exists(At("stop")) || File.Exists(At("recovering.json")) ||
                    elapsed.Elapsed.TotalMinutes >= 15 ||
                    DateTime.UtcNow - File.GetLastWriteTimeUtc(At("reserve-heartbeat")) > TimeSpan.FromSeconds(6);
                if (End()) return 5;
                var settings = ReadSettings(file);
                var desktopReads=new WindowsInputEnvironmentSnapshot.Reads();
                Dictionary<string,object?> DesktopOnly() => new()
                {
                    ["inputDesktopName"]=desktopReads.InputDesktop(),["inputDesktopReadSucceeded"]=true
                };
                using var flight = new FlightRecorder(new RollingFlightRecordStorage(At("diagnostics")),
                    captureEnvironment: DesktopOnly);
                ResampledMotion? active = null;
                Attach = m => { Initialize(m); Volatile.Write(ref active,m); };
                var runtime = new ReceiverRuntime(settings, TextWriter.Null, MouseBackendDefaults.Production,
                    motionMode: MotionMode.M_R1, useProductMotionSettings: true, flightRecorder: flight);
                flight.StartSnapshots(runtime.CaptureSnapshot, TimeSpan.FromMilliseconds(500));
                try
                {
                    runtime.StartAsync().GetAwaiter().GetResult();
                    bool connected = false;
                    while (!File.Exists(At("go.json")))
                    {
                        var s = runtime.CaptureSnapshot();
                        if (End() || elapsed.Elapsed.TotalSeconds > 75 || s.RuntimeState == ReceiverState.Error ||
                            (connected && !Ready(s, settings))) return 6;
                        connected |= Ready(s, settings);
                        Thread.Sleep(75);
                    }
                    if (End() || !Ready(runtime.CaptureSnapshot(), settings) ||
                        Volatile.Read(ref active) is not { } motion) return 7;
                    Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException);
                    using var window=new DesktopTrial(root,runtime,settings,motion,End,elapsed);
                    Forms.Application.Run(window);
                    return 0;
                }
                finally
                {
                    runtime.StopAsync().GetAwaiter().GetResult();
                    Attach = null;
                    mutex.ReleaseMutex();
                }
            }
        }
        catch (Exception ex)
        {
            File.WriteAllText(At("candidate-error.txt"), ex.ToString());
            return 8;
        }
    }
}
