using System.Diagnostics;
using System.Globalization;

namespace Rightpad.Receiver;

internal sealed class RuntimeStatsViewModel : ObservableModel
{
    private readonly Queue<(long Time, long Samples, long Packets)> history = new();
    private long runId = -1;
    private string status = "Stopped", leftStatus = "Stopped", samplesHz = "—", packetsHz = "—", runtimeState = "Stopped";
    private string remoteIp = "—", endpoint = "Not listening", session = "None", lastAccepted = "Never";
    private string mouseBackend = "Not selected", error = "";
    private long gap, old, duplicate, invalid, timeouts;
    private string motionProfile = "M";
    public string MotionProfile { get => motionProfile; private set => Set(ref motionProfile, value); }
    private string activeMotionProfile = "M";
    public string ActiveMotionProfile { get => activeMotionProfile; private set => Set(ref activeMotionProfile, value); }
    private string activeMotionKernel = "—";
    public string ActiveMotionKernel { get => activeMotionKernel; private set => Set(ref activeMotionKernel, value); }
    private string motionAlgorithm = "—", activeTau = "—", activeSupport = "—", nativeCadence = "1000 Hz", activeCz1Cadence = "250 Hz (4 ms)";
    public string MotionAlgorithm { get => motionAlgorithm; private set => Set(ref motionAlgorithm, value); }
    public string ActiveTau { get => activeTau; private set => Set(ref activeTau, value); }
    public string ActiveSupport { get => activeSupport; private set => Set(ref activeSupport, value); }
    public string NativeOutputCadence { get => nativeCadence; private set => Set(ref nativeCadence, value); }
    public string ActiveCz1Cadence { get => activeCz1Cadence; private set => Set(ref activeCz1Cadence, value); }
    private string lastSeen = "Never";
    private long heartbeats, presenceTimeouts, outdatedRuns;
    public string LastSeen { get => lastSeen; private set => Set(ref lastSeen, value); }
    public long Heartbeats { get => heartbeats; private set => Set(ref heartbeats, value); }
    public long PresenceTimeouts { get => presenceTimeouts; private set => Set(ref presenceTimeouts, value); }
    public long OutdatedRuns { get => outdatedRuns; private set => Set(ref outdatedRuns, value); }
    public string Status
    {
        get => status;
        private set
        {
            if (status == value) return;
            Set(ref status, value);
            Changed(nameof(ConnectionLabel));
        }
    }
    public string LeftStatus
    {
        get => leftStatus;
        private set
        {
            if (leftStatus == value) return;
            Set(ref leftStatus, value);
            Changed(nameof(LeftConnectionLabel));
        }
    }
    public string ConnectionLabel => DescribeConnection(Status, "右手机");
    public string LeftConnectionLabel => DescribeConnection(LeftStatus, "左手机");
    private static string DescribeConnection(string state, string phone) => state switch
    {
        "Connected" => $"{phone}已连接", "Disconnected" => $"{phone}已断开", "Waiting for Android" => $"等待{phone}",
        "Starting…" => "接收器启动中", "Stopping…" => "接收器停止中", "Error" => "接收器异常",
        _ => "接收器已停止"
    };
    public string SamplesHz { get => samplesHz; private set => Set(ref samplesHz, value); }
    public string PacketsHz { get => packetsHz; private set => Set(ref packetsHz, value); }
    public string RuntimeState { get => runtimeState; private set => Set(ref runtimeState, value); }
    public string RemoteIp { get => remoteIp; private set => Set(ref remoteIp, value); }
    public string Endpoint { get => endpoint; private set => Set(ref endpoint, value); }
    public string Session { get => session; private set => Set(ref session, value); }
    public string LastAccepted { get => lastAccepted; private set => Set(ref lastAccepted, value); }
    public string MouseBackend { get => mouseBackend; private set => Set(ref mouseBackend, value); }
    private string gamepadBackend = "Not created", gamepadStatus = "Unavailable", gamepadDeviceIdentity = "—", gamepadError = "";
    private long gamepadSuccesses, gamepadFailures;
    public string GamepadBackend { get => gamepadBackend; private set => Set(ref gamepadBackend, value); }
    public string GamepadStatus { get => gamepadStatus; private set => Set(ref gamepadStatus, value); }
    public string GamepadDeviceIdentity { get => gamepadDeviceIdentity; private set => Set(ref gamepadDeviceIdentity, value); }
    public string GamepadError { get => gamepadError; private set => Set(ref gamepadError, value); }
    public long GamepadSuccesses { get => gamepadSuccesses; private set => Set(ref gamepadSuccesses, value); }
    public long GamepadFailures { get => gamepadFailures; private set => Set(ref gamepadFailures, value); }
    public string Error { get => error; private set => Set(ref error, value); }
    public long Gap { get => gap; private set => Set(ref gap, value); }
    public long Old { get => old; private set => Set(ref old, value); }
    public long Duplicate { get => duplicate; private set => Set(ref duplicate, value); }
    public long Invalid { get => invalid; private set => Set(ref invalid, value); }
    public long Timeouts { get => timeouts; private set => Set(ref timeouts, value); }

    public static string Activity(RuntimeStatsSnapshot s, long now) => s.RuntimeState switch
    {
        ReceiverState.Starting => "Starting…",
        ReceiverState.Stopping => "Stopping…",
        ReceiverState.Error => "Error",
        ReceiverState.Stopped => "Receiver Stopped",
        _ when s.Presence?.RunId is null => "Waiting for Android",
        _ when s.Presence.Connected && Stopwatch.GetElapsedTime(s.Presence.LastSeenAtTicks, now) < UdpReceiver.PresenceTimeout => "Connected",
        _ => "Disconnected"
    };

    private (Cz1Cadence Cadence, Cz1Cadence? Pending, string Algorithm, MotionProfile Profile, double Tau, int Support)? motion;
    private void RefreshMotion(RuntimeStatsSnapshot s)
    {
        var next = (s.ActiveCz1Cadence, s.PendingCz1Cadence, s.ActiveMotionAlgorithm, s.ActiveMotionProfile,
            s.ActiveMotionTauMs, s.ActiveMotionSupportMs);
        if (motion == next) return;
        motion = next;
        ActiveCz1Cadence = s.PendingCz1Cadence is { } pendingCadence
            ? $"{Cz1Cadences.Label(s.ActiveCz1Cadence)} ({Cz1Cadences.PeriodMs(s.ActiveCz1Cadence)} ms) → 待切 {Cz1Cadences.Label(pendingCadence)}"
            : $"{Cz1Cadences.Label(s.ActiveCz1Cadence)} ({Cz1Cadences.PeriodMs(s.ActiveCz1Cadence)} ms)";
        bool direct = s.ActiveMotionAlgorithm == MotionModes.Mr1Algorithm;
        MotionAlgorithm = s.ActiveMotionProfile.IsLake() || direct || s.ActiveMotionTauMs > 0 ? s.ActiveMotionAlgorithm : "—";
        ActiveTau = direct || s.ActiveMotionProfile.IsLake() ? "N/A" : s.ActiveMotionTauMs > 0 ? FormattableString.Invariant($"{s.ActiveMotionTauMs:G} ms") : "—";
        ActiveSupport = direct || s.ActiveMotionProfile is Rightpad.Receiver.MotionProfile.Cinematic or Rightpad.Receiver.MotionProfile.SmoothBrake ? "N/A" : s.ActiveMotionSupportMs > 0 ? $"{s.ActiveMotionSupportMs} ms" : "—";
        ActiveMotionKernel = s.ActiveMotionProfile.IsLake() || s.ActiveMotionProfile == Rightpad.Receiver.MotionProfile.SmoothBrake ? s.ActiveMotionAlgorithm : direct ? MotionModes.Mr1Algorithm : s.ActiveMotionTauMs == 0 ? "—" : s.ActiveMotionProfile == Rightpad.Receiver.MotionProfile.Cinematic
            ? (s.ActiveMotionAlgorithm.Contains("Hz nominal", StringComparison.Ordinal) ? s.ActiveMotionAlgorithm : s.ActiveMotionAlgorithm + " · " + Cz1Cadences.StepDescription(s.ActiveCz1Cadence))
            : $"{s.ActiveMotionAlgorithm} · Tau {s.ActiveMotionTauMs} ms · Support {s.ActiveMotionSupportMs} ms";
    }

    public void Refresh(RuntimeStatsSnapshot s, long now, bool diagnostics = true)
    {
        Status = Activity(s, now);
        LeftStatus = s.RuntimeState switch
        {
            ReceiverState.Running when s.LeftHandConnected => "Connected",
            ReceiverState.Running => "Waiting for Android",
            _ => Status
        };
        MotionProfile = s.LocalTouchModeEnabled ? TouchModes.Profile(s.SelectedTouchMode).Code() : s.MotionProfile.Code();
        ActiveMotionProfile = s.LocalTouchModeEnabled && s.ActiveTouchMode == null ? "—" : s.ActiveMotionProfile.Code();
        NativeOutputCadence = s.NativeOutputCadence;
        RefreshMotion(s);
        Error = s.LastError ?? "";
        RefreshRates(s, now, diagnostics);
        if (!diagnostics) return;

        RuntimeState = s.RuntimeState.ToString();
        RemoteIp = s.Presence?.RemoteIp ?? "—";
        LastSeen = s.Presence?.RunId is null ? "Never" :
            FormatAge(Math.Max(0, Stopwatch.GetElapsedTime(s.Presence.LastSeenAtTicks, now).TotalSeconds));
        Heartbeats = s.HeartbeatPackets;
        PresenceTimeouts = s.PresenceTimeouts;
        OutdatedRuns = s.OutdatedRunPackets;
        Endpoint = s.RuntimeState == ReceiverState.Running ? "0.0.0.0:50000" : "Not listening";
        Session = s.ActiveTouchSessionId < 0 ? "None" : $"Active · {s.ActiveTouchSessionId}";
        LastAccepted = s.LastAcceptedAtTicks == 0 ? "Never" :
            FormatAge(Math.Max(0, Stopwatch.GetElapsedTime(s.LastAcceptedAtTicks, now).TotalSeconds));
        MouseBackend = s.MouseBackend;
        GamepadBackend = s.GamepadBackend;
        GamepadStatus = s.GamepadAvailable ? "Available" : "Unavailable";
        GamepadDeviceIdentity = s.GamepadDeviceIdentity ?? "—";
        GamepadError = s.LastGamepadError ?? "";
        GamepadSuccesses = s.GamepadSuccesses;
        GamepadFailures = s.GamepadFailures;
        Gap = s.GapCount; Old = s.OldCount; Duplicate = s.DuplicateCount;
        Invalid = s.InvalidCount; Timeouts = s.InputTimeoutCount;
    }

    internal void ResetRates() => history.Clear();

    private void RefreshRates(RuntimeStatsSnapshot s, long now, bool diagnostics)
    {
        if (runId != s.RunId) { history.Clear(); runId = s.RunId; }
        if (s.RuntimeState != ReceiverState.Running)
        { history.Clear(); SamplesHz = PacketsHz = "—"; return; }
        while (history.Count > 1 && Stopwatch.GetElapsedTime(history.Peek().Time, now).TotalSeconds > 1)
            history.Dequeue();
        bool hasPrevious = history.TryPeek(out var previous);
        history.Enqueue((now, s.AcceptedSamples, s.ReceivedPackets));
        // Retain the real sampling window across pages, format rates only for diagnostics.
        if (!diagnostics) return;
        double samples = 0, packets = 0;
        if (hasPrevious && now > previous.Time)
        {
            double seconds = Stopwatch.GetElapsedTime(previous.Time, now).TotalSeconds;
            samples = Math.Max(0, s.AcceptedSamples - previous.Samples) / seconds;
            packets = Math.Max(0, s.ReceivedPackets - previous.Packets) / seconds;
        }
        SamplesHz = samples == 0 ? "0.0" : samples.ToString("F1", CultureInfo.InvariantCulture);
        PacketsHz = packets == 0 ? "0.0" : packets.ToString("F1", CultureInfo.InvariantCulture);
    }

    private static string FormatAge(double totalSeconds)
    {
        if (totalSeconds < 60)
            return $"{totalSeconds.ToString("F1", CultureInfo.InvariantCulture)} s ago";

        int totalWholeSeconds = (int)Math.Floor(totalSeconds);
        int minutes = totalWholeSeconds / 60;
        int seconds = totalWholeSeconds % 60;
        return seconds == 0 ? $"{minutes}m ago" : $"{minutes}m {seconds}s ago";
    }
}
