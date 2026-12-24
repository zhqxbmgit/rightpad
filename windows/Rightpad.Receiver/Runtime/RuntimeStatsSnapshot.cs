namespace Rightpad.Receiver;

internal enum ReceiverState { Stopped, Starting, Running, Stopping, Error }

// Independent atomic observations for display, not a transaction or an input decision.
internal sealed record RuntimeStatsSnapshot(long RunId, ReceiverState RuntimeState,
    long LastAcceptedAtTicks = 0, long ReceivedPackets = 0, long AcceptedPackets = 0,
    long AcceptedSamples = 0, long GapCount = 0, long OldCount = 0, long DuplicateCount = 0,
    long InvalidCount = 0, long InputTimeoutCount = 0, long ActiveTouchSessionId = -1,
    string? LastRemoteIp = null, string MouseBackend = "Not selected", string? LastError = null,
    SenderPresence? Presence = null, long HeartbeatPackets = 0, long OutdatedRunPackets = 0,
    long PresenceTimeouts = 0, long LastHeartbeatAtTicks = 0, long LastTouchDatagramAtTicks = 0,
    long LastAcceptedSampleAtTicks = 0, long MotionOutputEvents = 0, long LastMotionOutputAtTicks = 0,
    long SendInputSuccesses = 0, long SendInputFailures = 0,
    long LastSuccessfulSendInputAtTicks = 0, long LastFailedSendInputAtTicks = 0,
    long IntendedRelativeDxTotal = 0, long IntendedRelativeDyTotal = 0,
    long IntendedAbsDxTotal = 0, long IntendedAbsDyTotal = 0,
    long MouseOutputSuccesses = 0, long MouseOutputFailures = 0,
    long LastSuccessfulMouseOutputAtTicks = 0, long LastFailedMouseOutputAtTicks = 0,
    string MotionModeName = "RAW", long MotionClockTicks = 0, long MissedMotionClockTicks = 0,
    string GamepadBackend = "Not created", string? GamepadDeviceIdentity = null, bool GamepadAvailable = false,
    long GamepadSuccesses = 0, long GamepadFailures = 0, string? LastGamepadError = null,
    bool MouseAvailable = false, MotionProfile MotionProfile = MotionProfile.Normal,
    MotionProfile ActiveMotionProfile = MotionProfile.Normal,
    double ActiveMotionTauMs = 0, int ActiveMotionSupportMs = 0,
    string ActiveMotionAlgorithm = "—", string NativeOutputCadence = "1000 Hz",
    TouchMode SelectedTouchMode = TouchMode.SmoothBrake, TouchMode? PendingTouchMode = null,
    TouchMode? ActiveTouchMode = null, bool LocalTouchModeEnabled = false,
    MotionProfile AndroidMotionProfile = MotionProfile.Normal,
    Cz1Cadence SelectedCz1Cadence = Cz1Cadence.Hz250,
    Cz1Cadence ActiveCz1Cadence = Cz1Cadence.Hz250,
    Cz1Cadence? PendingCz1Cadence = null, bool LeftHandConnected = false,
    SmoothBrakeConfiguration? SelectedSmooth = null, SmoothBrakeConfiguration? ActiveSmooth = null);
