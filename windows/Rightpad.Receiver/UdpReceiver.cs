using System.Diagnostics;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Rightpad.Receiver;

#if FACE_OUTPUT_CHECK
// Volatile, test supervisor-owned watermarks only. Never transfer held
// state, permissions, gestures, timers or configuration to a replacement.
internal sealed record PhoneCheckpoint(ulong? Right = null, uint? Touch = null, uint? Pad = null,
    ulong? Left = null, uint? LeftSerial = null, bool KeyboardUnconfirmed = false);
#endif

internal sealed record SenderPresence(ulong? RunId = null, long LastSeenAtTicks = 0,
    bool Connected = false, string? RemoteIp = null)
{
    public bool MatchesSender(ulong run, IPAddress source) => RunId == run && RemoteIp == source.ToString();
    public bool IsConnectedSender(ulong run, IPAddress source) => Connected && MatchesSender(run, source);
    public bool SameConnection(SenderPresence other) =>
        RunId == other.RunId && Connected == other.Connected && RemoteIp == other.RemoteIp;
}

internal sealed class UdpReceiver : IDisposable
{
    public const int Port = 50000;
    public static readonly TimeSpan InputTimeout = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan PresenceTimeout = TimeSpan.FromSeconds(2);

    private readonly UdpClient? socket;
#if FACE_OUTPUT_CHECK
    private PhoneCheckpoint? resume;
    internal PhoneCheckpoint Checkpoint => new(Presence.RunId, Statistics.LastSequence,
        gamepad?.LastSerial, leftHand?.Sender, leftHand?.LastSerial);
    internal void ResumePhones(PhoneCheckpoint checkpoint)
    {
        resume = checkpoint;
        gamepad!.ResumePhones(checkpoint);
        leftHand!.ResumePhones(checkpoint);
    }
#endif
    private readonly RawSampleLogger logger;
    private static readonly long PresenceTimeoutTicks = Ticks(PresenceTimeout);
    private readonly long inputTimeoutTicks;
    private readonly ITouchMotion? motion;
    private readonly MotionTrace? motionTrace;
    private readonly HitchTraceRecorder? hitchTrace;
    private readonly long runtimeRun;
    private readonly GestureProcessor? gesture;
    private readonly bool detailedLogging;
    private readonly RuntimeSettingsStore? settings;
    private readonly Action<string>? cancelButtons;
    private readonly TextWriter output;
    private readonly FlightRecorder? flightRecorder;
    private readonly GamepadSessionProcessor? gamepad;
    private readonly LeftHandSession? leftHand;
    public bool LeftHandConnected => leftHand?.Connected == true;
    public LeftMoveView? LeftMoveView => leftHand?.MoveView;
    public ModeSession? Mode { get; }
    private readonly ControlConfigChannel? controls;
    public RemoteLayoutClient? Layout { get; }
    private readonly HashSet<ulong> retiredRunIds = new();
    private SenderPresence presence = new();
    private int motionProfile;
    private uint? lastProfileSequence; // Sequential receive-loop ownership; independent serial domain.
    public MotionProfile CurrentMotionProfile => (MotionProfile)Volatile.Read(ref motionProfile);
    private long presenceTimeouts;
    private long? touchDeadline;
    private long clockOrigin;
    public SenderPresence Presence => Volatile.Read(ref presence);
    public (ulong Epoch, ulong Revision) ControlConfigVersion => controls?.CaptureVersion() ?? default;
    public long PresenceTimeouts => Interlocked.Read(ref presenceTimeouts);
    private long inputTimeouts, lastAcceptedAtTicks, lastAcceptedSampleAtTicks, lastHeartbeatAtTicks;
    private long lastTouchDatagramAtTicks, activeSession = -1;
    private IPAddress? lastRemoteIp;
    private readonly Action<IPAddress,byte[]>? cancelReply;
    private (uint Session,uint Sequence,IPAddress Source)? latestDown;

    public IPEndPoint LocalEndpoint { get; }
    public PacketStatistics Statistics { get; } = new();
    public long InputTimeouts => Interlocked.Read(ref inputTimeouts);
    public long LastAcceptedAtTicks => Interlocked.Read(ref lastAcceptedAtTicks);
    public long LastAcceptedSampleAtTicks => Interlocked.Read(ref lastAcceptedSampleAtTicks);
    public long LastHeartbeatAtTicks => Interlocked.Read(ref lastHeartbeatAtTicks);
    public long LastTouchDatagramAtTicks => Interlocked.Read(ref lastTouchDatagramAtTicks);
    public long ActiveTouchSessionId => Interlocked.Read(ref activeSession);
    public string? LastRemoteIp => Volatile.Read(ref lastRemoteIp)?.ToString();

    // Endpoint and timeout injection are for loopback tests, not user configuration.
    public UdpReceiver(IPEndPoint endpoint, TextWriter output, TimeSpan? timeout = null,
        ITouchMotion? motion = null, bool detailedLogging = true, GestureProcessor? gesture = null,
        RuntimeSettingsStore? settings = null, Action<string>? cancelButtons = null, FlightRecorder? flightRecorder = null,
        MotionTrace? motionTrace = null, GamepadSessionProcessor? gamepad = null,
        Action<IPAddress, byte[]>? controlSend = null, HitchTraceRecorder? hitchTrace = null, long runtimeRun = 0, ModeSession? mode = null,
        LeftHandSession? leftHand = null)
    {
        var inputTimeout = timeout ?? InputTimeout;
        if (inputTimeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        inputTimeoutTicks = Ticks(inputTimeout);
#if FACE_OUTPUT_CHECK
        if (endpoint.Port != 0 || !endpoint.Address.Equals(IPAddress.Loopback))
            throw new InvalidOperationException("Memory transport only");
        socket = null;
        LocalEndpoint = endpoint;
#else
        socket = new UdpClient(endpoint);
        LocalEndpoint = (IPEndPoint)socket.Client.LocalEndPoint!;
#endif
        this.motion = motion;
        cancelReply = controlSend;
        this.motionTrace = motionTrace;
        this.hitchTrace = hitchTrace;
        this.runtimeRun = runtimeRun;
        this.gesture = gesture;
        this.detailedLogging = detailedLogging;
        this.settings = settings;
        this.cancelButtons = cancelButtons;
        this.output = output;
        this.flightRecorder = flightRecorder;
        this.gamepad = gamepad;
        this.leftHand = leftHand;
        Mode = mode;
        if(Mode is not null) {
            Mode.MenuBoundary = open => {
                ClearInput(open ? "menu_enter" : "menu_exit");
                gamepad?.SetInputModal(open);
            };
            Mode.LeftMenuBoundary = open => ClearInput(open ? "left_ring_enter" : "left_ring_exit");
            Mode.DrivingBoundary = () => ClearInput("driving_switch");
            Mode.BeginAim = () => ResetGestures("mode_aim_down");
            Mode.ClimbLayerChanged = active => {
                if (active) leftHand?.ReleaseForClimb();
                gamepad?.SetClimbLayer(active);
            };
            Mode.AimMovement = (packet, now) => {
                hitchTrace?.Packet(packet, now, runtimeRun, HitchStatus.Accepted);
                RecordAcceptedTouch(now);
                ProcessMovement(packet, now, settings?.Current);
                Interlocked.Exchange(ref activeSession, motion?.ActiveSessionId is uint id ? id : -1);
            };
            Mode.AbortAimMotion = () => {
                motion?.Reset();
                Interlocked.Exchange(ref activeSession, -1);
            };
        }
        if (settings is not null && controlSend is not null) controls = new(settings, () => Presence, controlSend, output);
        if (controlSend is not null) {
            Layout = new(() => Presence, controlSend);
            Layout.ValidateModeLayout = rect => settings?.Current.ModeControl is {Purpose:ModePurpose.GestureBinding} b ?
                Mode?.Geometry is { } g ? g.Error(b.Gesture,rect) : "手机 Mode 输入坐标空间未同步，不能试用布局" : null;
        }
        logger = new RawSampleLogger(output, detailedLogging);
        flightRecorder?.Event("udp_bound", ("endpoint", LocalEndpoint.ToString()));
    }

    public Task RunAsync(CancellationToken cancellationToken) =>
        RunAsync(cancellationToken, (socket ?? throw new InvalidOperationException("Memory input required")).ReceiveAsync);

    internal async Task RunAsync(CancellationToken cancellationToken,
        Func<CancellationToken, ValueTask<UdpReceiveResult>> receiveAsync)
    {
        clockOrigin = Stopwatch.GetTimestamp();
        using var maintenanceCancellation = new CancellationTokenSource();
        var maintenance = gamepad?.MaintainAsync(maintenanceCancellation.Token) ?? Task.CompletedTask;
        Task<UdpReceiveResult>? pendingReceive = null;
        try
        {
            logger.Listening(LocalEndpoint);
            flightRecorder?.Event("presence_waiting");
            while (!cancellationToken.IsCancellationRequested)
            {
                long now = Stopwatch.GetTimestamp();
                CheckTimeouts(now);
                Mode?.Tick(now);
                long? deadline = Mode is null ? touchDeadline : Math.Min(touchDeadline ?? long.MaxValue, now + Stopwatch.Frequency / 100);
                var p = Presence;
                if (leftHand?.Deadline is long leftDeadline)
                    deadline = Math.Min(deadline ?? long.MaxValue, leftDeadline);
                if (p.Connected)
                {
                    long presenceDeadline = p.LastSeenAtTicks + PresenceTimeoutTicks;
                    deadline = Math.Min(deadline ?? long.MaxValue, presenceDeadline);
                }
                UdpReceiveResult received;
                try
                {
                    var receive = pendingReceive is null
                        ? receiveAsync(cancellationToken)
                        : new ValueTask<UdpReceiveResult>(pendingReceive);
                    if (deadline is long limit && !receive.IsCompleted)
                    {
                        // Let the deadline wake the loop without canceling or replacing the UDP receive.
                        pendingReceive ??= receive.AsTask();
                        var wait = TimeSpan.FromMilliseconds(Math.Max(1, (limit - now) * 1000.0 / Stopwatch.Frequency));
                        try { received = await pendingReceive.WaitAsync(wait).ConfigureAwait(false); }
                        catch (TimeoutException)
                        {
                            // If the receive itself faulted, the next pass observes its completed task directly.
                            continue;
                        }
                    }
                    else received = await receive.ConfigureAwait(false);
                    pendingReceive = null;
                }
                catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    bool stopping = cancellationToken.IsCancellationRequested;
                    RuntimeFailureDiagnostics.Report(flightRecorder, output, runtimeRun,
                        "touch_receive", e, stopping, stopping);
                    throw;
                }

                ProcessDatagram(received.Buffer, received.RemoteEndPoint, Stopwatch.GetTimestamp());
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Ctrl+C cancels a pending receive without requiring another datagram.
        }
        catch (Exception e)
        {
            // Preserve the loop failure before cleanup can throw a second exception.
            RuntimeFailureDiagnostics.Report(flightRecorder, output, runtimeRun,
                "touch_loop_before_cleanup", e, cancellationToken.IsCancellationRequested);
            throw;
        }
        finally
        {
            try
            {
                maintenanceCancellation.Cancel();
                await maintenance.ConfigureAwait(false);
            }
            finally
            {
                // Cancellation may complete on the motion failure thread. Leave it before joining that writer.
                await Task.Yield();
                try { Close("receiver_stop"); }
                finally
                {
                    if (pendingReceive is not null)
                        await ((Task)pendingReceive).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                }
            }
            logger.Stats(Statistics);
            logger.Summary(InputTimeouts, motion);
            output.WriteLine($"presence_stats: heartbeatPackets={Statistics.HeartbeatPackets} outdatedRunPackets={Statistics.OutdatedRunPackets} presenceTimeouts={PresenceTimeouts}");
            logger.Stopped();
        }
    }

    private double ElapsedMs(long now) => (now - clockOrigin) * 1000.0 / Stopwatch.Frequency;

    private void RecordTimeout(double elapsedMs)
    {
        // Silence is indistinguishable from a stationary held finger. Preserve all motion state.
        Interlocked.Increment(ref inputTimeouts);
        logger.Timeout(elapsedMs);
    }

    // These methods run only on the sequential input loop. Explicit time supports deterministic tests.
    internal void CheckTimeouts(long now)
    {
        leftHand?.CheckTimeout(now);
        if (touchDeadline is long deadline && now >= deadline)
        {
            touchDeadline = null;
            RecordTimeout(ElapsedMs(now));
        }
        var p = Presence;
        if (p.Connected && now - p.LastSeenAtTicks >= PresenceTimeoutTicks)
        {
            PublishPresence(p with { Connected = false });
            Interlocked.Increment(ref presenceTimeouts);
            flightRecorder?.Event("presence_timeout", ("senderRunId", $"{p.RunId:X16}"));
            ClearInput("presence_timeout");
            output.WriteLine($"presence: status=disconnected senderRunId={p.RunId:X16} timeouts={PresenceTimeouts}");
        }
    }

    internal void ProcessDatagram(byte[] bytes, IPEndPoint remote, long now)
    {
        byte type = bytes.Length >= 2 ? bytes[1] : (byte)0;
        bool v2 = bytes.Length >= 2 && bytes[0] == 2;
        var source = remote.Address;

        // Preserve the existing Mode entry point and UDP counter boundaries.
        if (v2 && type is ModeProtocol.Type or ModeGestureProtocol.Type)
        {
            bool valid = type == ModeProtocol.Type
                ? ModeProtocol.TryDecode(bytes, out var contact)
                : ModeGestureProtocol.TryDecode(bytes, out contact);
            if (valid) Mode?.Process(contact, source, now);
            else Statistics.RecordInvalid();
            return;
        }

        CheckTimeouts(now); // Invalid/old traffic must not postpone expiry at the recovery boundary.
        if (v2 && type == LeftHandSession.Type)
        {
            if (leftHand?.Receive(bytes, source, now) == false) Statistics.RecordInvalid();
            return;
        }
        if (v2 && type == DrivingContactProtocol.Type)
        {
            if (DrivingContactProtocol.Decode(bytes, out var report)) Mode?.ObserveDriving(report, source, now);
            else Statistics.RecordInvalid();
            return;
        }

        Statistics.RecordReceived();
        switch (type)
        {
            case ModeAimPacket.Type when v2:
                if (!ModeAimPacket.TryDecode(bytes, out var aim)) Statistics.RecordInvalid();
                else if (Mode?.ProcessAim(aim!, source, now, Statistics) == true)
                {
                    Interlocked.Exchange(ref lastTouchDatagramAtTicks, now);
                    RecordPresence(remote, now);
                }
                return;
            case TouchCancellationProtocol.Type when v2:
                ProcessCancellation(bytes, source);
                return;
            case PacketDecoder.MotionProfileType:
                ProcessMotionProfile(bytes, source);
                return;
            case ControlConfigProtocol.RequestType:
                if (ControlConfigProtocol.TryDecodeRequest(bytes, out var request)) controls?.Request(request, source, now);
                else Statistics.RecordInvalid();
                return;
            case PacketDecoder.GamepadType:
                if (PacketDecoder.TryDecodeGamepad(bytes, out var gamepadPacket, out var gamepadError))
                    gamepad?.Process(gamepadPacket, source, now, Mode?.FnActive == true);
                else
                {
                    Statistics.RecordInvalid();
                    logger.Invalid(ElapsedMs(now), remote, bytes.Length, gamepadError);
                }
                return;
        }
        if (RemoteLayoutProtocol.Matches(bytes))
        {
            Layout?.Accept(bytes, source, now);
            return;
        }

        if (!PacketDecoder.TryDecode(bytes, out var packet, out string error))
        {
            hitchTrace?.Write(new(HitchKind.Receive, now, RuntimeRun: runtimeRun, Status: HitchStatus.Invalid,
                Event: bytes.Length > 1 ? (TouchEventType)bytes[1] : 0,
                SenderRun: bytes.Length >= 10 ? BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(2)) : 0,
                SampleCount: bytes.Length >= 12 ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(10)) : 0,
                Session: bytes.Length >= 16 ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12)) : 0,
                Sequence: bytes.Length >= 20 ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16)) : 0));
            Statistics.RecordInvalid();
            logger.Invalid(ElapsedMs(now), remote, bytes.Length, error);
        }
        else ProcessValid(packet!, remote, now);
        if (detailedLogging) logger.Stats(Statistics);
    }

    private void ProcessCancellation(byte[] bytes, IPAddress source)
    {
        if (!TouchCancellationProtocol.TryDecode(bytes, out var cancel)) { Statistics.RecordInvalid(); return; }
        // The matching sender can retry a lost ACK even after expiry. Never renew presence here.
        if (!Presence.MatchesSender(cancel.Run, source)) return;
        // ACK an already superseded boundary without disturbing the newer contact.
        if (Statistics.LastSequence is not uint last || cancel.Sequence > last)
        {
            if (latestDown is { } d && (cancel.Down < d.Sequence ||
                (cancel.Down == d.Sequence && (cancel.Session != d.Session || !source.Equals(d.Source))))) return;
            Statistics.Fence(cancel.Sequence); // Fence even a DOWN arriving after its CANCEL.
            Mode?.CancelTouch();
            ClearInput("touch_cancel");
            touchDeadline = null;
            output.WriteLine($"touch_cancel: senderRunId={cancel.Run:X16} sessionId={cancel.Session} downSequence={cancel.Down} sequence={cancel.Sequence}");
        }
        cancelReply?.Invoke(source, TouchCancellationProtocol.Acknowledge(cancel));
    }

    private void ProcessMotionProfile(byte[] bytes, IPAddress source)
    {
        if (!PacketDecoder.TryDecodeMotionProfile(bytes, out var profile)) { Statistics.RecordInvalid(); return; }
        if (!Presence.IsConnectedSender(profile.SenderRunId, source)) return;
        if (lastProfileSequence is uint previous)
        {
            uint delta = unchecked(profile.Sequence - previous);
            if (delta == 0 || delta >= 0x80000000U) return;
        }
        // Legacy Android profile is validated telemetry, never an engine selection.
        lastProfileSequence = profile.Sequence;
        Volatile.Write(ref motionProfile, (int)profile.Profile);
        output.WriteLine($"android_motion_profile: senderRunId={profile.SenderRunId:X16} sequence={profile.Sequence} profile={profile.Profile} authority=receiver");
    }

    private void ProcessValid(TouchPacket packet, IPEndPoint remote, long now)
    {
        var h = packet.Header;
        if (h.EventType != TouchEventType.Heartbeat) Interlocked.Exchange(ref lastTouchDatagramAtTicks, now);
        var p = Presence;
        if (h.SenderRunId != p.RunId)
        {
            if (retiredRunIds.Contains(h.SenderRunId))
            { hitchTrace?.Packet(packet, now, runtimeRun, HitchStatus.RetiredRun); Statistics.RecordOutdatedRun(); return; }
            if (h.EventType is not (TouchEventType.Down or TouchEventType.Heartbeat))
            { hitchTrace?.Packet(packet, now, runtimeRun, HitchStatus.UnknownRun); return; }
            if (p.RunId is ulong old) retiredRunIds.Add(old);
            string runEvent = p.RunId is null ? "sender_run_established" : "sender_run_changed";
            flightRecorder?.Event(runEvent, ("previousSenderRunId", p.RunId is ulong oldRun ? $"{oldRun:X16}" : null),
                ("senderRunId", $"{h.SenderRunId:X16}"), ("trigger", h.EventType.ToString()));
            ClearInput("sender_run_change");
            Statistics.ResetSequence();
#if FACE_OUTPUT_CHECK
            if (resume?.Right == h.SenderRunId && resume.Touch is uint fence) Statistics.Fence(fence);
#endif
            latestDown=null;
            lastProfileSequence = null;
            Volatile.Write(ref motionProfile, (int)MotionProfile.Normal);
            touchDeadline = null;
            Interlocked.Exchange(ref lastAcceptedAtTicks, 0);
            PublishPresence(new(h.SenderRunId));
            output.WriteLine($"sender_run: senderRunId={h.SenderRunId:X16} trigger={h.EventType}");
        }
        if (h.EventType == TouchEventType.Heartbeat)
        {
            hitchTrace?.Packet(packet, now, runtimeRun, HitchStatus.Accepted);
            Statistics.RecordHeartbeat();
            Interlocked.Exchange(ref lastHeartbeatAtTicks, now);
            RecordPresence(remote, now);
            return;
        }
        var observation = Statistics.Observe(h);
        hitchTrace?.Packet(packet, now, runtimeRun, observation.Accepted ? HitchStatus.Accepted :
            observation.Delta == 0 ? HitchStatus.Duplicate : HitchStatus.Old);
        if (observation.Accepted)
        {
            if(h.EventType==TouchEventType.Down) latestDown=(h.SessionId,h.Sequence,remote.Address);
            RecordPresence(remote, now);
            RecordAcceptedTouch(now);
            var snapshot = settings?.Current;
            if (Mode is null)
            {
                ProcessMovement(packet, now, snapshot);
                ProcessGestures(packet, snapshot);
            }
            else
            {
                Mode.RouteTouch(packet, snapshot ?? RuntimeSettings.Default, (receiver: this, packet, now, snapshot),
                    static s => s.receiver.ProcessMovement(s.packet, s.now, s.snapshot),
                    static s => s.receiver.ProcessGestures(s.packet, s.snapshot));
            }
            Interlocked.Exchange(ref activeSession, motion?.ActiveSessionId is uint id ? id : -1);
        }
        logger.Packet(ElapsedMs(now), remote, packet, observation);
        if (observation.Accepted && h.EventType == TouchEventType.Down)
        {
            output.WriteLine($"touch_start: senderRunId={h.SenderRunId:X16} sequence={h.Sequence} sessionId={h.SessionId} timestampNs={packet.Samples[0].TimestampNs} doubleTapDeltaNs={gesture?.LastDoubleTapDeltaNs?.ToString() ?? "none"} dragging={gesture?.IsDragging ?? false} dragStarts={gesture?.DragStarts ?? 0}");
            flightRecorder?.Event("touch_session_established", ("senderRunId", $"{h.SenderRunId:X16}"), ("sessionId", h.SessionId));
        }
        if (observation.Accepted && h.EventType == TouchEventType.Up && motion is not null)
        {
            output.WriteLine($"touch_end: senderRunId={h.SenderRunId:X16} sequence={h.Sequence} outputEvents={motion.OutputEvents} totalDx={motion.TotalDx} totalDy={motion.TotalDy} clicksTriggered={gesture?.ClicksTriggered ?? 0} dragEnds={gesture?.DragEnds ?? 0} timestampNs={packet.Samples[0].TimestampNs}");
            flightRecorder?.Event("touch_session_reset", ("reason", "up"), ("sessionId", h.SessionId));
        }
    }

    private void PublishPresence(SenderPresence next)
    {
        var previous = Presence;
        Volatile.Write(ref presence, next);
        // A timestamp refresh alone does not change routing or input ownership.
        if (previous.SameConnection(next)) return;
        gamepad?.UpdatePresence(next);
        Mode?.UpdatePresence(next);
    }

    private void RecordPresence(IPEndPoint remote, long now)
    {
        var p = Presence;
        if (!remote.Address.Equals(lastRemoteIp)) Volatile.Write(ref lastRemoteIp, remote.Address);
        string ip = LastRemoteIp!;
        PublishPresence(new(p.RunId, now, true, ip));
        if (!p.Connected)
        {
            output.WriteLine($"presence: status=connected senderRunId={p.RunId:X16} remote={ip}");
            flightRecorder?.Event("presence_connected", ("senderRunId", $"{p.RunId:X16}"), ("remote", ip));
        }
    }

    private void RecordAcceptedTouch(long now)
    {
        touchDeadline = now + inputTimeoutTicks;
        Interlocked.Exchange(ref lastAcceptedAtTicks, now);
        Interlocked.Exchange(ref lastAcceptedSampleAtTicks, now);
    }

    private void ProcessMovement(TouchPacket packet, long now, RuntimeSettings? snapshot)
    {
        motionTrace?.Accepted(packet, now);
        motion?.ProcessAt(packet, now, snapshot);
    }

    private void ProcessGestures(TouchPacket packet, RuntimeSettings? snapshot)
    {
        if (snapshot is null) gesture?.Process(packet);
        else gesture?.Process(packet, snapshot.TapMaxDurationMs, snapshot.TapMovementThresholdPx,
            snapshot.ClickHoldMs, snapshot.DoubleTapIntervalMs);
    }

    private void ResetGestures(string reason)
    {
        if (gesture?.IsDragging == true) output.WriteLine($"gesture: drag_cleanup reason={reason}");
        gesture?.Reset();
        cancelButtons?.Invoke(reason);
    }

    private void ClearInput(string reason)
    {
        long session = ActiveTouchSessionId;
        motion?.Reset();
        ResetGestures(reason);
        Interlocked.Exchange(ref activeSession, -1);
        if (session >= 0) flightRecorder?.Event("touch_session_reset", ("reason", reason), ("sessionId", session));
    }
    private static long Ticks(TimeSpan time) => (long)(time.TotalSeconds * Stopwatch.Frequency);

    private readonly object closeGate = new();
    private bool closed;
    public void Dispose() => Close("dispose");

    private void Close(string reason)
    {
        lock (closeGate)
        {
            if (closed) return;
            closed = true;
            // The receive loop owns normal shutdown. Dispose also covers a failed start.
            // A failed release must not skip the remaining owners or leave the port bound.
            System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
            void Release(Action action)
            {
                try { action(); }
                catch (Exception e) { failure ??= System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e); }
            }
            if (gamepad is not null) Release(gamepad.Stop);
            if (leftHand is not null) Release(leftHand.Retire);
            if (Mode is not null) Release(Mode.Dispose);
            if (controls is not null) Release(controls.Dispose);
            Release(() => ClearInput(reason));
            if (socket != null) Release(socket.Dispose);
            failure?.Throw();
        }
    }
}
