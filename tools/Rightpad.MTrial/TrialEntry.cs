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
            SensitivityX = 18, SensitivityY = 18, TouchMode = TouchMode.M_R1, AutoSwitchSensitivity = false
        });
    }

    internal static bool Ready(RuntimeStatsSnapshot s, RuntimeSettingsStore settings) =>
        s is { RuntimeState: ReceiverState.Running, MouseAvailable: true, MouseOutputFailures: 0,
            GamepadAvailable: true, GamepadFailures: 0, Presence.Connected: true, LastError: null,
            ActiveTouchMode: TouchMode.M_R1, PendingTouchMode: null, SelectedTouchMode: TouchMode.M_R1,
            NativeOutputCadence: "1000 Hz" } &&
        settings.Sensitivity.Settings is { Activation: null, Normal.X: 18, Normal.Y: 18 };

    // Neither double-clicking this task's EXE nor starting the copied recovery
    // apphost can start a receiver. The scheduler has to own an active lease.
    [STAThread]
    public static int Main(string[] args)
    {
        if (string.Equals(Path.GetFileName(Environment.ProcessPath), DailyReceiverRecovery.WatcherName,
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
            if (!p.GetProperty("live").GetBoolean() || p.GetProperty("key").GetString() != ticket ||
                !string.Equals(Environment.ProcessPath,p.GetProperty("testExe").GetString(),StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(At("switch.json")) || !File.Exists(At("guarding.json")) ||
                !EventWaitHandle.TryOpenExisting(@"Local\rightpad.MTrial.Stop." + ticket, out var stop)) return 3;
            using (stop)
            using (var mutex = new Mutex(true, @"Local\rightpad.Receiver.Gui", out bool first))
            {
                if (!first) return 4;
                var elapsed = Stopwatch.StartNew();
                bool desktop = p.TryGetProperty("freeDesktop",out var free) && free.GetBoolean();
                bool End() => stop.WaitOne(0) || File.Exists(At("stop")) || File.Exists(At("recovering.json")) ||
                    elapsed.Elapsed.TotalMinutes >= (desktop ? 15 : 10) ||
                    DateTime.UtcNow - File.GetLastWriteTimeUtc(At("reserve-heartbeat")) > TimeSpan.FromSeconds(6);
                if (End()) return 5;
                var settings = ReadSettings(file);
                var desktopReads=new WindowsInputEnvironmentSnapshot.Reads();
                Dictionary<string,object?> DesktopOnly() => new()
                {
                    ["inputDesktopName"]=desktopReads.InputDesktop(),["inputDesktopReadSucceeded"]=true
                };
                using var flight = new FlightRecorder(new RollingFlightRecordStorage(At("diagnostics")),
                    captureEnvironment: desktop ? DesktopOnly : new WindowsInputEnvironmentSnapshot().Capture);
                ResampledMotion? active = null;
                Attach = m => Volatile.Write(ref active, m);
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
                    if (desktop) elapsed.Restart();
                    using Forms.Form window = desktop
                        ? new DesktopTrial(root, runtime, settings, motion, End, elapsed)
                        : new TrialWindow(root, runtime, settings, motion, End, elapsed);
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
