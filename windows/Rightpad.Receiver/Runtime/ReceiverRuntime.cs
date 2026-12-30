using System.IO;
using System.Diagnostics;
using System.Net;

namespace Rightpad.Receiver;

internal sealed record ActiveRuntimeSnapshot(RuntimeSettings Settings, MotionConfiguration Motion);
internal sealed record ReceiverRestartResult(bool Succeeded, bool Restored, string? Error);

internal sealed class ReceiverRuntime(RuntimeSettingsStore settings, TextWriter output, MouseBackend backend,
    IPEndPoint? endpoint = null, Func<IMouseOutput>? mouseFactory = null, bool rawMouse = true,
    FlightRecorder? flightRecorder = null,
    IPEndPoint? discoveryEndpoint = null, Func<byte[]>? identityFactory = null,
    MotionMode motionMode = MotionMode.RAW, MotionTrace? motionTrace = null,
    bool useProductMotionSettings = false, Func<IVirtualGamepad>? gamepadFactory = null,
    Func<TimeSpan, CancellationToken, Task>? gamepadStartupDelay = null,
    Func<long>? gamepadStartupTimestamp = null,
    Func<TimeSpan, CancellationToken, Task>? mouseStartupDelay = null,
    Func<long>? mouseStartupTimestamp = null, IModeMenuCursor? leftMoveCursor = null,
    Func<IModeKeyboard>? modeKeyboardFactory = null, int feedbackPort = HapticFeedbackCodec.Port,
    Func<FnLayerSound>? fnSoundFactory = null, Func<long,ViewFrame>? viewSample = null)
{
#if FACE_OUTPUT_CHECK
    // Offline receiver build only. The datagram loop, timing and all output
    // routing stay intact, including actual Mode and left-hand ownership.
    internal Func<CancellationToken, ValueTask<System.Net.Sockets.UdpReceiveResult>>? MemoryReceive { get; init; }
    internal PhoneCheckpoint? ResumePhones { get; init; }
    internal PhoneCheckpoint Checkpoint => current!.Receiver!.Checkpoint;
#endif
    internal static readonly TimeSpan MouseStartupRetryInterval = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan MouseStartupRetryWindow = TimeSpan.FromSeconds(120);
    internal const int MouseStartupMaxRecoveryAttempts = 60;
    internal static readonly TimeSpan GamepadStartupRetryInterval = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan GamepadStartupRetryWindow = TimeSpan.FromSeconds(120);
    internal const int GamepadStartupMaxRecoveryAttempts = 60;
    private readonly Func<TimeSpan, CancellationToken, Task> startupDelay = gamepadStartupDelay ?? Task.Delay;
    private readonly Func<long> startupTimestamp = gamepadStartupTimestamp ?? Stopwatch.GetTimestamp;
    private readonly Func<TimeSpan, CancellationToken, Task> mouseReadinessDelay = mouseStartupDelay ?? Task.Delay;
    private readonly Func<long> mouseReadinessTimestamp = mouseStartupTimestamp ?? Stopwatch.GetTimestamp;
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    public HitchTraceRecorder HitchTrace { get; } = new();
    internal PhoneBatteryLevels? PhoneBatteries
    {
        get
        {
            var run = Volatile.Read(ref current);
            return run is not null && (ReceiverState)Volatile.Read(ref run.State) == ReceiverState.Running ? run.Batteries : null;
        }
    }
    private Run? current;
    private long nextRunId;
    private int restarting;
    public SensitivitySnapshot ActiveSensitivity => settings.Sensitivity.Current;
    internal string SensitivityStatus => Volatile.Read(ref current)?.Motion is ResampledMotion motion
        ? motion.SensitivityStatus() : "接收器未运行";
    public ActiveRuntimeSnapshot? CaptureActiveRuntimeSnapshot()
    {
        var run = Volatile.Read(ref current);
        if (run is null || (ReceiverState)Volatile.Read(ref run.State) != ReceiverState.Running) return null;
        var sensitivity = settings.Sensitivity.Current;
        return new(settings.Current with
        {
            SensitivityX = sensitivity.X, SensitivityY = sensitivity.Y,
            SmoothingTauMs = run.MotionConfiguration.FiniteCriticalTauMs,
            SmoothingSupportMs = run.MotionConfiguration.FiniteCriticalSupportMs
        }, run.MotionConfiguration);
    }
    public MotionMode ActiveMotionMode => motionMode;
    public MotionConfiguration ActiveMotionConfiguration => Volatile.Read(ref current)?.MotionConfiguration ??
        ResolveMotionConfiguration(settings.Current);
    public bool UsesLocalTouchMode => useProductMotionSettings && motionMode == MotionMode.M_R1;
    public (SmoothBrakeConfiguration Selected, SmoothBrakeConfiguration Active, bool Pending)? CaptureSmoothBrakeState()
    {
        var run = Volatile.Read(ref current);
        return UsesLocalTouchMode && run is not null && (ReceiverState)Volatile.Read(ref run.State) == ReceiverState.Running &&
            Volatile.Read(ref run.Motion) is ResampledMotion motion ? motion.CaptureSmoothBrakeState() : null;
    }
    public (Cz1Parameters Selected, Cz1Parameters Active, bool Pending)? CaptureCz1State()
    {
        var run = Volatile.Read(ref current);
        return run is not null && (ReceiverState)Volatile.Read(ref run.State) == ReceiverState.Running &&
            Volatile.Read(ref run.Motion) is ResampledMotion motion ? motion.CaptureCz1State() : null;
    }
    public (Cz1Cadence Selected, Cz1Cadence Active, bool Pending)? CaptureCz1CadenceState()
    {
        var run = Volatile.Read(ref current);
        return run is not null && (ReceiverState)Volatile.Read(ref run.State) == ReceiverState.Running &&
            Volatile.Read(ref run.Motion) is ResampledMotion motion ? motion.CaptureCz1CadenceState() : null;
    }
    public IPEndPoint? LocalEndpoint => Volatile.Read(ref current)?.Receiver?.LocalEndpoint;
    public string ModeStatus => Volatile.Read(ref current)?.Receiver?.Mode?.Status ?? settings.Current.ModeControl.Summary + " · 已停止";
    internal ModeSession? ModeSession => Volatile.Read(ref current)?.Receiver?.Mode;
    public RemoteLayoutClient? Layout
    {
        get
        {
            var run = Volatile.Read(ref current);
            return run is not null && (ReceiverState)Volatile.Read(ref run.State) == ReceiverState.Running
                ? run.Receiver?.Layout : null;
        }
    }
    public Task Completion => Volatile.Read(ref current)?.Task ?? Task.CompletedTask;
    public IPEndPoint? DiscoveryEndpoint => Volatile.Read(ref current)?.Discovery?.LocalEndpoint;

    private sealed class Run(long id, RuntimeSettings initialSettings, MotionConfiguration motionConfiguration,
        bool allowMouseStartupRecovery)
    {
        public readonly long Id = id;
        public readonly RuntimeSettings InitialSettings = initialSettings;
        public readonly MotionConfiguration MotionConfiguration = motionConfiguration;
        public readonly bool AllowMouseStartupRecovery = allowMouseStartupRecovery;
        public MotionMode MotionMode => MotionConfiguration.Mode;
        public readonly CancellationTokenSource Cancellation = new();
        public readonly TaskCompletionSource<bool> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Task = Task.CompletedTask;
        public UdpReceiver? Receiver;
        public DiscoveryResponder? Discovery;
        public readonly PhoneBatteryLevels Batteries = new();
        public IMouseOutput? Mouse;
        public readonly object GamepadGate = new();
        public IVirtualGamepad? Gamepad;
        public readonly GamepadStateMerger GamepadStates = new();
        public GamepadSessionProcessor? GamepadSession;
        public bool GamepadClosed;
        public long PadStamp = -1, PadRevision;
        public XboxGamepadState LastMerged;
        public string? GamepadError;
        public long GamepadFailures;
        public bool GamepadCreating;
        public long GamepadStartupFailures, GamepadStartupStartedAt;
        public Task GamepadStartupRetry = Task.CompletedTask;
        public ITouchMotion? Motion;
        public int State = (int)ReceiverState.Starting;
        public string? Error;
        public SensitivitySnapshot? ReportedSensitivity;
    }

    // The session processor submits each accepted full state through the independent gamepad backend.
    public bool SetGamepadState(XboxGamepadState state)
        => SetMergedGamepadState(Volatile.Read(ref current), state, GamepadSource.Right);
    public bool LeftHandConnected => Volatile.Read(ref current)?.Receiver?.LeftHandConnected == true;
    public LeftMoveView? LeftMoveView => Volatile.Read(ref current)?.Receiver?.LeftMoveView;
    private bool SetMergedGamepadState(Run? run, XboxGamepadState state, GamepadSource source, short? drivingAxis = null)
    {
        if (run is null || Volatile.Read(ref current) != run) return false;
        lock (run.GamepadGate)
        {
            var runtimeState = (ReceiverState)Volatile.Read(ref run.State);
            if ((runtimeState != ReceiverState.Running && !(runtimeState == ReceiverState.Stopping && state == XboxGamepadState.Neutral))
                || run.Gamepad is null || run.GamepadClosed || run.GamepadError is not null) return false;
            var merged = run.GamepadStates.Update(source, state, drivingAxis);
            try
            {
                bool changed = merged != run.LastMerged;
                if (changed) Volatile.Write(ref run.PadStamp, -1);
                bool ok = run.Gamepad.SetState(merged);
#if FACE_OUTPUT_CHECK
                if (!ok) throw new IOException("手柄状态提交未确认");
#endif
                run.LastMerged = merged;
                if (changed) run.PadRevision++;
                Volatile.Write(ref run.PadStamp, ok && merged.Buttons == 0 ? run.PadRevision : -1);
                return ok;
            }
            catch (Exception e)
            {
                GamepadFailed(run, "set_state", e);
                CloseGamepad(run);
                return false;
            }
        }
    }

    private bool CanCreateGamepad(Run run) => Volatile.Read(ref current) == run &&
        !run.Cancellation.IsCancellationRequested &&
        (ReceiverState)Volatile.Read(ref run.State) is ReceiverState.Starting or ReceiverState.Running &&
        run.Gamepad is null && !run.GamepadClosed;

    // Returns true only for a failed factory create classified as startup readiness transient.
    private bool InitializeGamepad(Run run, int attempt = 0)
    {
        lock (run.GamepadGate)
        {
            if (!CanCreateGamepad(run) || run.GamepadCreating) return false;
            run.GamepadCreating = true;
        }
        IVirtualGamepad? candidate = null;
        try
        {
            // Native create stays outside the ownership gate: pending Xbox creation cannot block
            // snapshots/status or the Mouse/Touch path. Stop fences installation and joins this work.
            candidate = gamepadFactory is not null ? gamepadFactory() : new LibVirtualHidXboxGamepad(flightRecorder);
            if (candidate is null) throw new InvalidOperationException("Gamepad factory returned no backend.");
            if (candidate.Available) candidate.SetState(XboxGamepadState.Neutral);
            var created = candidate;
            bool Install()
            {
                lock (run.GamepadGate)
                {
                    if (!CanCreateGamepad(run)) return false;
                    run.Gamepad = created;
                    if (created.Available && created.LastError is null)
                    {
                        // Historical startup failures remain in flight events; current health and
                        // RPST must not stay red after recovery. Never remove runtime output failures.
                        run.GamepadFailures -= run.GamepadStartupFailures;
                        run.GamepadError = null;
                        Volatile.Write(ref run.PadStamp, ++run.PadRevision);
                    }
                    else if (created.LastError is { } error) run.GamepadError = error;
                    return true;
                }
            }
            bool recovered = attempt > 0 && created.Available && created.LastError is null;
            // Processor -> GamepadGate is also the ordinary submission lock order. Installation
            // and startup-latch release are atomic with respect to new state/Stop processing.
            bool installed = recovered && run.GamepadSession is { } session
                ? session.StartupBackendRecovered(Install) : Install();
            if (!installed) return false;
            candidate = null; // Ownership transferred to run; finally owns only rejected candidates.
            lock (run.GamepadGate)
            {
                output.WriteLine($"gamepad_backend: name={created.BackendName} device={created.DeviceIdentity} available={created.Available} error={created.LastError}");
                flightRecorder?.Event("gamepad_backend", ("runtimeRunId", run.Id), ("gamepadBackend", created.BackendName),
                    ("gamepadDeviceIdentity", created.DeviceIdentity), ("gamepadAvailable", created.Available), ("error", created.LastError));
                if (recovered) StartupEvent(run, "gamepad_startup_recovered", attempt, created.DeviceIdentity);
            }
            return false;
        }
        catch (Exception e)
        {
            bool transient = candidate is null && e is NativeVirtualHidGamepadException { IsStartupReadinessTransient: true };
            lock (run.GamepadGate)
            {
                if (transient)
                {
                    run.GamepadStartupFailures++;
                    run.GamepadFailures++;
                    run.GamepadError = e.Message;
                    output.WriteLine($"gamepad_unavailable: operation=create error={e.Message}");
                    flightRecorder?.Event("gamepad_unavailable", ("runtimeRunId", run.Id), ("operation", "create"), ("error", e.Message));
                }
                else { GamepadFailed(run, candidate is null ? "create" : "set_state", e); CloseGamepad(run); }
            }
            return transient;
        }
        finally
        {
            try { candidate?.Dispose(); }
            catch (Exception e) { lock (run.GamepadGate) GamepadFailed(run, "dispose", e); }
            finally { lock (run.GamepadGate) run.GamepadCreating = false; }
        }
    }

    private void StartupEvent(Run run, string name, int attempt, string? deviceIdentity = null)
    {
        double elapsed = Stopwatch.GetElapsedTime(run.GamepadStartupStartedAt, startupTimestamp()).TotalMilliseconds;
        output.WriteLine(FormattableString.Invariant($"{name}: runtimeRunId={run.Id} attempt={attempt} elapsedMs={elapsed:F3} error={run.GamepadError} device={deviceIdentity}"));
        flightRecorder?.Event(name, ("runtimeRunId", run.Id), ("attempt", attempt), ("elapsedMs", elapsed),
            ("error", run.GamepadError), ("deviceIdentity", deviceIdentity), ("startupFailures", run.GamepadStartupFailures));
    }

    private bool CanRecoverMouseStartup(Run run) => run.AllowMouseStartupRecovery &&
        backend == MouseBackend.VirtualHid;

    private async Task<IMouseOutput?> CreateMouseWithStartupRecoveryAsync(Run run)
    {
        IMouseOutput Create() => mouseFactory is not null
            ? mouseFactory()
            : MouseOutputFactory.Create(backend, flightRecorder, motionTrace, HitchTrace, run.Id);

        try
        {
            var created = Create();
            if (run.Cancellation.IsCancellationRequested) { created.Dispose(); return null; }
            return created;
        }
        catch (NativeVirtualHidMouseException e) when (CanRecoverMouseStartup(run) && e.IsStartupReadinessTransient)
        {
            long startedAt = mouseReadinessTimestamp();
            long failures = 1;
            int attempt = 0;
            var lastError = e;
            MouseStartupEvent(run, "mouse_startup_waiting", attempt, failures, startedAt, lastError.Message);

            // Let StartAsync return and release the lifecycle gate while the UI-visible startup
            // recovery waits. The run stays Starting, has no UDP listeners, and can be canceled.
            run.Started.TrySetResult(true);
            try
            {
                while (attempt < MouseStartupMaxRecoveryAttempts)
                {
                    var remaining = MouseStartupRetryWindow - Stopwatch.GetElapsedTime(startedAt, mouseReadinessTimestamp());
                    if (remaining <= TimeSpan.Zero) break;
                    await mouseReadinessDelay(remaining < MouseStartupRetryInterval ? remaining : MouseStartupRetryInterval,
                        run.Cancellation.Token).ConfigureAwait(false);
                    if (run.Cancellation.IsCancellationRequested) return null;
                    if (Stopwatch.GetElapsedTime(startedAt, mouseReadinessTimestamp()) >= MouseStartupRetryWindow) break;

                    MouseStartupEvent(run, "mouse_startup_retry", ++attempt, failures, startedAt, lastError.Message);
                    try
                    {
                        var recovered = Create();
                        if (run.Cancellation.IsCancellationRequested) { recovered.Dispose(); return null; }
                        MouseStartupEvent(run, "mouse_startup_recovered", attempt, failures, startedAt, null, recovered.DeviceIdentity);
                        return recovered;
                    }
                    catch (NativeVirtualHidMouseException retryError) when (retryError.IsStartupReadinessTransient)
                    {
                        lastError = retryError;
                        failures++;
                    }
                }

                MouseStartupEvent(run, "mouse_startup_retry_timeout", attempt, failures, startedAt, lastError.Message);
                throw lastError;
            }
            catch (OperationCanceledException) when (run.Cancellation.IsCancellationRequested) { return null; }
        }
    }

    private void MouseStartupEvent(Run run, string name, int attempt, long failures, long startedAt,
        string? error, string? deviceIdentity = null)
    {
        double elapsed = Stopwatch.GetElapsedTime(startedAt, mouseReadinessTimestamp()).TotalMilliseconds;
        output.WriteLine(FormattableString.Invariant(
            $"{name}: runtimeRunId={run.Id} attempt={attempt} elapsedMs={elapsed:F3} failures={failures} error={error} device={deviceIdentity}"));
        flightRecorder?.Event(name, ("runtimeRunId", run.Id), ("attempt", attempt), ("elapsedMs", elapsed),
            ("failures", failures), ("error", error), ("deviceIdentity", deviceIdentity));
    }

    private async Task RecoverStartupGamepadAsync(Run run)
    {
        int attempt = 0;
        try
        {
            while (attempt < GamepadStartupMaxRecoveryAttempts)
            {
                lock (run.GamepadGate) if (!CanCreateGamepad(run)) return;
                var remaining = GamepadStartupRetryWindow - Stopwatch.GetElapsedTime(run.GamepadStartupStartedAt, startupTimestamp());
                if (remaining <= TimeSpan.Zero) break;
                await startupDelay(remaining < GamepadStartupRetryInterval ? remaining : GamepadStartupRetryInterval,
                    run.Cancellation.Token).ConfigureAwait(false);
                lock (run.GamepadGate)
                {
                    if (!CanCreateGamepad(run)) return;
                    // A delayed wake skips expiry; it never starts a create after the fixed deadline.
                    if (Stopwatch.GetElapsedTime(run.GamepadStartupStartedAt, startupTimestamp()) >= GamepadStartupRetryWindow) break;
                    StartupEvent(run, "gamepad_startup_retry", ++attempt);
                }
                if (!InitializeGamepad(run, attempt)) return;
            }
            lock (run.GamepadGate) if (CanCreateGamepad(run)) StartupEvent(run, "gamepad_startup_retry_timeout", attempt);
        }
        catch (OperationCanceledException) when (run.Cancellation.IsCancellationRequested) { }
        catch (Exception e) { lock (run.GamepadGate) GamepadFailed(run, "startup_retry", e); }
    }
    private void GamepadFailed(Run run, string operation, Exception e)
    {
        run.GamepadFailures++;
        run.GamepadError = run.GamepadError is null ? e.Message : run.GamepadError + " | " + e.Message;
        output.WriteLine($"gamepad_unavailable: operation={operation} error={e.Message}");
        flightRecorder?.Event("gamepad_unavailable", ("runtimeRunId", run.Id), ("operation", operation), ("error", e.Message));
    }
    private void CloseGamepad(Run run)
    {
        lock (run.GamepadGate)
        {
            if (run.Gamepad is null || run.GamepadClosed) return;
            run.GamepadClosed = true;
            Volatile.Write(ref run.PadStamp, -1);
            run.GamepadStates.Clear();
            try { run.Gamepad.SetState(XboxGamepadState.Neutral); }
            catch (Exception e) { GamepadFailed(run, "neutralize", e); }
            try { run.Gamepad.Dispose(); }
            catch (Exception e) { GamepadFailed(run, "dispose", e); }
        }
    }

    public async Task StartAsync()
    {
#if FACE_OUTPUT_CHECK
        if (MemoryReceive == null || feedbackPort != 0 || endpoint is not { Port: 0 } || !endpoint.Address.Equals(IPAddress.Loopback) ||
            discoveryEndpoint != null || mouseFactory == null || modeKeyboardFactory == null ||
            gamepadFactory == null || leftMoveCursor == null || fnSoundFactory != null || viewSample != null)
            throw new InvalidOperationException("Offline receiver requires memory devices and transport.");
#endif
        await lifecycle.WaitAsync().ConfigureAwait(false);
        try { await StartLockedAsync().ConfigureAwait(false); }
        finally { lifecycle.Release(); }
    }

    private MotionConfiguration ResolveMotionConfiguration(RuntimeSettings snapshot) =>
        useProductMotionSettings && motionMode == MotionModes.ProductionMode
            ? MotionConfiguration.Product(snapshot)
            : motionMode == MotionMode.M_R1
                ? new(motionMode, snapshot.SmoothingTauMs, snapshot.SmoothingSupportMs)
                : MotionModes.FixedConfiguration(motionMode);

    public async Task StopAsync()
    {
        await lifecycle.WaitAsync().ConfigureAwait(false);
        try { await StopLockedAsync().ConfigureAwait(false); }
        finally { lifecycle.Release(); }
    }

    public async Task<ReceiverRestartResult> RestartAsync()
    {
        if (Interlocked.CompareExchange(ref restarting, 1, 0) != 0)
            return new(false, false, "Receiver restart is already in progress.");
        await lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var previous = CaptureActiveRuntimeSnapshot();
            if (previous is null) return new(false, false, "Receiver is not running. Use Start Receiver.");
            // Capture both target and recovery before stopping. Neither path publishes settings.
            var target = settings.Current;
            var errors = new List<string>();
            await StopLockedAsync().ConfigureAwait(false);
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                bool recovery = attempt == 3;
                try
                {
                    await StartLockedAsync(recovery ? previous.Settings : target,
                        recovery ? previous.Motion : ResolveMotionConfiguration(target), allowMouseStartupRecovery: false).ConfigureAwait(false);
                    var result = CaptureSnapshot();
                    if (result.RuntimeState == ReceiverState.Running)
                    {
                        if (!recovery) return new(true, false, null);
                        return new(false, true,
                            "Restart failed. Previous receiver configuration was restored. " + string.Join(" | ", errors));
                    }
                    errors.Add($"{(recovery ? "Recovery" : $"Target attempt {attempt}")}: {result.LastError}");
                }
                catch (Exception e) { errors.Add($"Attempt {attempt}: {e}"); }
                // Join failed initialization and release its socket/device before the next attempt.
                await StopLockedAsync().ConfigureAwait(false);
            }
            return new(false, false, "Receiver restart failed and automatic recovery failed. " + string.Join(" | ", errors));
        }
        catch (Exception e)
        {
            return new(false, false, "Receiver restart failed and automatic recovery failed. " + e);
        }
        finally { lifecycle.Release(); Volatile.Write(ref restarting, 0); }
    }

    private async Task StartLockedAsync(RuntimeSettings? snapshot = null, MotionConfiguration? configuration = null,
        bool allowMouseStartupRecovery = true)
    {
        var previous = current;
        if (previous is not null)
        {
            if (!previous.Task.IsCompleted) return;
            await previous.Task.ConfigureAwait(false);
            previous.Cancellation.Dispose();
        }
        RuntimeSettings initial = snapshot ?? settings.Current;
        var run = new Run(++nextRunId, initial, configuration ?? ResolveMotionConfiguration(initial), allowMouseStartupRecovery);
        Volatile.Write(ref current, run);
        run.Task = Task.Run(() => RunAsync(run));
        await run.Started.Task.ConfigureAwait(false);
        if ((ReceiverState)Volatile.Read(ref run.State) == ReceiverState.Error)
            await run.Task.ConfigureAwait(false);
    }

    private async Task StopLockedAsync()
    {
        var run = current;
        if (run is null) return;
        if (!run.Task.IsCompleted)
        {
            Volatile.Write(ref run.State, (int)ReceiverState.Stopping);
            run.Cancellation.Cancel();
            await run.Task.ConfigureAwait(false);
        }
        if (run.Error is null) Volatile.Write(ref run.State, (int)ReceiverState.Stopped);
    }

    private sealed class MotionSettingsSubscription(RuntimeSettingsStore store, ResampledMotion motion, bool localMode) : IDisposable
    {
        private readonly object gate = new();
        private bool disposed;

        public void Attach()
        {
            store.Cz1Published += ParametersChanged;
            store.Cz1CadencePublished += CadenceChanged;
            if (localMode)
            {
                store.Published += ProfileChanged;
                store.SmoothBrakePublished += ProfileChanged;
            }
            ParametersChanged();
            CadenceChanged();
            if (localMode) ProfileChanged();
        }

        private void ParametersChanged()
        {
            lock (gate) if (!disposed) motion.RequestCz1(store.RequestedCz1);
        }
        private void CadenceChanged()
        {
            lock (gate) if (!disposed) motion.RequestCz1Cadence(store.RequestedCz1Cadence);
        }
        private void ProfileChanged()
        {
            lock (gate)
            {
                if (disposed) return;
                var requested = store.RequestedMotion;
                motion.RequestSmoothBrake(requested.Smooth, requested.Profile);
            }
        }

        public void Dispose()
        {
            if (localMode)
            {
                store.Published -= ProfileChanged;
                store.SmoothBrakePublished -= ProfileChanged;
            }
            store.Cz1Published -= ParametersChanged;
            store.Cz1CadencePublished -= CadenceChanged;
            // Join callbacks in progress and fence delegates already captured by a publisher.
            lock (gate) disposed = true;
        }
    }

    private async Task RunAsync(Run run)
    {
        MotionMode motionMode = run.MotionMode;
        MotionConfiguration motionConfiguration = run.MotionConfiguration;
        IMouseOutput? mouse = null;
        LeftButtonController? buttons = null;
        ITouchMotion? motion = null;
        MotionClock? motionClock = null;
        CancellationTokenRegistration motionCancellation = default;
        MotionSettingsSubscription? motionSettings = null;
        WindowsViewObserver? observer = null;
        ViewFeed? viewFeed = null;
        GestureProcessor? gesture = null;
        HapticFeedbackSender? haptics = null;
        UdpReceiver? receiver = null;
        ModeSession? mode = null;
        try
        {
            var initialMotion = UsesLocalTouchMode ? settings.RequestedMotion :
                ((MotionProfile Profile, SmoothBrakeConfiguration Smooth)?)null;
            motionTrace?.BeginRuntimeRun(run.Id, motionConfiguration, initialMotion);
            var initial = run.InitialSettings;
            flightRecorder?.Event("runtime_start", ("runtimeRunId", run.Id));
            mouse = rawMouse ? await CreateMouseWithStartupRecoveryAsync(run).ConfigureAwait(false) : null;
            if (rawMouse && mouse is null && run.Cancellation.IsCancellationRequested) return;
            if (rawMouse && mouse is null) throw new InvalidOperationException("Mouse output factory returned no backend.");
            output.WriteLine($"mouse_backend: name={mouse?.BackendName ?? "None (diagnostics)"} device={mouse?.DeviceIdentity ?? "none"}");
            flightRecorder?.Event("mouse_backend", ("runtimeRunId", run.Id), ("mouseBackend", mouse?.BackendName), ("deviceIdentity", mouse?.DeviceIdentity));
            // Injected mouse tests never create real hardware unless they explicitly supply a gamepad factory.
            run.GamepadStartupStartedAt = startupTimestamp();
            bool recoverGamepad = rawMouse && (mouseFactory is null || gamepadFactory is not null) && InitializeGamepad(run);
            if (mouse is not null)
            {
                Action<int, int> nativeMove = mouse.Move;
                Action<int, int> move = motionTrace is null ? nativeMove : (x, y) => motionTrace.Move(nativeMove, x, y);
                bool canonical = MotionModes.UsesCanonicalQuantizer(motionMode);
                // Injected output tests may opt into observation only with their own synthetic reader.
                if (UsesLocalTouchMode && (mouseFactory == null || viewSample != null))
                    viewFeed = new(Stopwatch.Frequency);
                motion = motionMode switch
                {
                    MotionMode.RAW => new TouchSessionProcessor(move, initial.SensitivityX, initial.SensitivityY),
                    _ when canonical || motionMode is MotionMode.RESAMPLED_250HZ or
                        MotionMode.RESAMPLED_250HZ_BOXCAR_4MS or MotionMode.RESAMPLED_250HZ_BOXCAR_8MS =>
                        new ResampledMotion(move, initial.SensitivityX, initial.SensitivityY, trace: motionTrace,
                            boxcarWindowMs: MotionModes.BoxcarWindowMs(motionMode),
                            finiteCriticalMode: canonical ? motionMode : MotionMode.RESAMPLED_250HZ,
                            configuration: canonical ? motionConfiguration : null,
                            liveSensitivity: settings.Sensitivity, hitchTrace: HitchTrace, runtimeRun: run.Id, viewFeed: viewFeed,
                            initialMotion: initialMotion),
                    _ => throw new ArgumentOutOfRangeException(nameof(motionMode))
                };
                if (motion is ResampledMotion resampled)
                {
                    motionSettings = new(settings, resampled, UsesLocalTouchMode);
                    motionSettings.Attach();
                    motionCancellation = run.Cancellation.Token.Register(resampled.Reset);
                    motionClock = new(resampled, run.Cancellation.Cancel);
                }
            }
            var local = UsesLocalTouchMode ? (motion as ResampledMotion)?.CaptureProfileState() : null;
            bool longDelay = local is { Active: not MotionProfile.Normal };
            string name = longDelay ? local!.Value.Active.ToString() : motionMode.ToString();
            string quantizer = longDelay ? "Java-compatible" : MotionModes.QuantizerName(motionMode);
            int periodMs = local?.ActivePeriodMs ?? MotionModes.PeriodMs(motionMode);
            int delayMs = longDelay ? ResampledMotion.PlayoutDelayMs : MotionModes.ReconstructionDelayMs(motionMode);
            output.WriteLine($"motion_mode: name={name} quantizer={quantizer} periodMs={periodMs} playoutDelayMs={delayMs} boxcarWindowMs={MotionModes.BoxcarWindowMs(motionMode)} trace={(motionTrace is null ? "off" : "on")}");
            if (longDelay) output.WriteLine($"motion_algorithm: {local!.Value.Algorithm}");
            else if (motionConfiguration.IsDirectReconstruction) output.WriteLine($"motion_algorithm: {MotionModes.Mr1Algorithm}; Active Tau=N/A; Active Support=N/A");
            flightRecorder?.Event("motion_configuration", ("runtimeRunId", run.Id), ("mode", name), ("quantizer", quantizer), ("periodMs", periodMs));
            if (MotionModes.IsFiniteCritical(motionMode))
            {
                output.WriteLine(FormattableString.Invariant($"finite_critical: tauMs={motionConfiguration.FiniteCriticalTauMs} supportMs={motionConfiguration.FiniteCriticalSupportMs} normalization={motionConfiguration.KernelNormalization:R} quantizer=Q0C sensitivity=live-committed-per-sample"));
                output.WriteLine($"motion_lifecycle: up={(MotionModes.IsEarnedSettle(motionMode) ? "earned_settle contacts=continuous_until_settled" : "instant_flush contacts=independent")}");
            }
            Volatile.Write(ref run.Mouse, mouse);
            Volatile.Write(ref run.Motion, motion);
            if (mouse is not null) output.WriteLine($"mouse_buttons: backend={mouse.BackendName} support={mouse.ButtonSupport}");
            // One device, two independent button sources: ordinary Gesture and Mode.
            var buttonMerge = mouse is null ? null : new MouseButtonMerge(mouse);
            buttons = buttonMerge is null ? null : new(
                () => buttonMerge.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true),
                () => buttonMerge.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, false),
                output.WriteLine, run.Cancellation.Cancel, initial.ClickHoldMs);
            // Hold belongs to the request, which can occur after the packet's motion output.
#if FACE_OUTPUT_CHECK
            haptics = new(output, feedbackPort, static (_,_,_) => ValueTask.CompletedTask);
#else
            haptics = new(output, feedbackPort);
#endif
            Action<TouchPacket>? submitMouseClick = null;
            if (buttons is not null)
            {
                submitMouseClick = packet =>
                {
                    // Capture the accepted packet's route now, not the presence at timer execution.
                    var address = IPAddress.Parse(receiver!.Presence.RemoteIp!);
                    var h = packet.Header;
                    var feedback = new ClickFeedback(h.SenderRunId, h.SessionId, h.Sequence);
                    buttons.Click(settings.Current.ClickHoldMs, () => haptics!.TryEnqueue(address, feedback));
                };
                gesture = new((_, packet) => submitMouseClick(packet), initial,
                    () => { buttons.BeginDrag(); output.WriteLine("gesture: drag_start"); },
                    () => { buttons.EndDrag(); output.WriteLine("gesture: drag_end"); });
            }
            output.WriteLine(FormattableString.Invariant($"startup: runId={run.Id} mode={(rawMouse ? "raw_mouse" : "diagnostic")} sensitivityX={initial.SensitivityX} sensitivityY={initial.SensitivityY} timeoutAction=diagnostic_only"));
            if (gesture is not null)
                output.WriteLine(FormattableString.Invariant($"gesture: singleTap=enabled doubleTapDrag=enabled tapMaxDurationMs={initial.TapMaxDurationMs} tapMovementThresholdPx={initial.TapMovementThresholdPx} clickHoldMs={initial.ClickHoldMs} doubleTapIntervalMs={initial.DoubleTapIntervalMs}"));
            bool GamepadStartupPending()
            {
                lock (run.GamepadGate)
                    return !run.GamepadStartupRetry.IsCompleted && CanCreateGamepad(run);
            }
            if(motion is not null && (mouseFactory is null || modeKeyboardFactory is not null)) mode=new ModeSession(settings,
                state=>SetMergedGamepadState(run,state,GamepadSource.Mode),haptics.TryEnqueueConfig,modeKeyboardFactory,log:output.WriteLine,
                gamepadStartupPending: recoverGamepad ? GamepadStartupPending : null,
                gamepadReady:()=> {lock(run.GamepadGate) return run.Gamepad?.Available==true && !run.GamepadClosed && run.GamepadError is null;},
                menuCursor:leftMoveCursor,haptic:haptics.TryEnqueue,leftGamepad:state=>SetMergedGamepadState(run, state, GamepadSource.LeftBinding),
                mouse:buttonMerge is null ? null : (button,down)=>buttonMerge.Set(MouseButtonSource.Mode,button,down),
                leftMouse:buttonMerge is null ? null : (button,down)=>buttonMerge.Set(MouseButtonSource.Left,button,down),
                submitMouseClick:submitMouseClick,submittedDisplacement:motion.SubmittedDisplacement,fnSound:fnSoundFactory?.Invoke(),
                steeringAxis:x=>SetMergedGamepadState(run, default,GamepadSource.Driving,x))
#if FACE_OUTPUT_CHECK
                { TrialOnly = true, PhonesOnly = ResumePhones != null,
                    KeyboardUnconfirmed = ResumePhones?.KeyboardUnconfirmed == true }
#endif
                ;
            receiver = new UdpReceiver(endpoint ?? new(IPAddress.Any, UdpReceiver.Port), output,
                motion: motion, detailedLogging: !rawMouse, gesture: gesture, settings: settings,
                controlSend: haptics.TryEnqueueConfig,
                leftHand: motion is null ? null : new LeftHandSession(() => settings.Current,
                    state => SetMergedGamepadState(run, state, GamepadSource.Left), motion.SubmittedDisplacement, leftMoveCursor, output.WriteLine, mode),
                hitchTrace: HitchTrace, runtimeRun: run.Id, mode:mode,
                cancelButtons: buttons is null ? null : reason => buttons.CancelPendingAndRelease(reason), flightRecorder: flightRecorder, motionTrace: motionTrace,
                gamepad: run.GamepadSession = rawMouse ? new GamepadSessionProcessor(state => SetMergedGamepadState(run, state, GamepadSource.Right), message =>
                {
                    output.WriteLine(message);
                    flightRecorder?.Event(message.StartsWith("gamepad_lease_expired", StringComparison.Ordinal)
                        ? "gamepad_lease_expired" : "gamepad_transport", ("runtimeRunId", run.Id), ("detail", message));
                }) : null);
#if FACE_OUTPUT_CHECK
            if (ResumePhones != null) receiver.ResumePhones(ResumePhones);
#endif
            Volatile.Write(ref run.Receiver, receiver);
            haptics.SetStatusSource(() =>
            {
                if (Volatile.Read(ref current) != run) return null;
                var version = receiver.ControlConfigVersion;
                return StatusProtocol.Capture(CaptureSnapshot(), version.Epoch, version.Revision, Stopwatch.GetTimestamp());
            });
            // Explicit touch endpoints are test-only; opt into discovery there with its own endpoint.
            if (endpoint is null || discoveryEndpoint is not null)
            {
                byte[] id = identityFactory?.Invoke() ?? ReceiverIdentityStore.Load(ReceiverIdentityStore.DefaultPath, message =>
                {
                    output.WriteLine(message);
                    flightRecorder?.Event(message);
                });
                run.Discovery = new(discoveryEndpoint ?? new(IPAddress.Any, DiscoveryCodec.Port), id, output, flightRecorder,
                    motion is null ? null : () => settings.Current.LeftBeaconLabel, run.Batteries);
            }
            if (viewFeed != null) observer = new(settings, viewFeed, () => Volatile.Read(ref run.PadStamp), viewSample);
            Volatile.Write(ref run.State, (int)ReceiverState.Running);
            if (recoverGamepad) run.GamepadStartupRetry = Task.Run(() => RecoverStartupGamepadAsync(run));
            run.Started.TrySetResult(true);
#if FACE_OUTPUT_CHECK
            var touchTask = receiver.RunAsync(run.Cancellation.Token, MemoryReceive!);
#else
            var touchTask = receiver.RunAsync(run.Cancellation.Token);
#endif
            if (run.Discovery is null) await touchTask.ConfigureAwait(false);
            else
            {
                var discoveryTask = run.Discovery.RunAsync(run.Cancellation.Token, run.Id);
                var completed = await Task.WhenAny(touchTask, discoveryTask).ConfigureAwait(false);
                try
                {
                    flightRecorder?.Event("runtime_task_completed", ("runtimeRunId", run.Id),
                        ("firstObservedTask", ReferenceEquals(completed, touchTask) ? "touch" : "discovery"),
                        ("touchStatus", touchTask.Status.ToString()), ("discoveryStatus", discoveryTask.Status.ToString()),
                        ("cancellationRequestedBeforeShutdown", run.Cancellation.IsCancellationRequested));
                    foreach (var task in new[] { ("touch", touchTask), ("discovery", discoveryTask) })
                        if (task.Item2.Exception is { } failure)
                            RuntimeFailureDiagnostics.Report(flightRecorder, output, run.Id,
                                task.Item1 + "_task_before_shutdown", failure, run.Cancellation.IsCancellationRequested);
                }
                catch { /* Evidence must not block the existing cancellation path. */ }
                run.Cancellation.Cancel();
                await Task.WhenAll(touchTask, discoveryTask).ConfigureAwait(false);
            }
        }
        catch (Exception e)
        {
            RuntimeFailureDiagnostics.Report(flightRecorder, output, run.Id,
                "runtime", e, run.Cancellation.IsCancellationRequested);
            Volatile.Write(ref run.Error, e.Message);
            output.WriteLine($"receiver_error: {e.Message}");
            flightRecorder?.Event("runtime_error", ("runtimeRunId", run.Id), ("error", e.Message));
        }
        finally
        {
            run.Cancellation.Cancel();
            await run.GamepadStartupRetry.ConfigureAwait(false);
            // Join the motion writer before releasing buttons or disposing the shared native device.
            motionSettings?.Dispose();
            observer?.Dispose();
            motionCancellation.Dispose();
            motionClock?.Dispose();
            if (motionClock?.Failure is { } clockFailure)
            {
                RuntimeFailureDiagnostics.Report(flightRecorder, output, run.Id,
                    "motion_clock", clockFailure, run.Cancellation.IsCancellationRequested);
                Volatile.Write(ref run.Error, clockFailure.Message);
                output.WriteLine($"motion_clock_error: {clockFailure.Message}");
            }
            // The receiver owns Mode and the input reset once its constructor succeeds.
            try
            {
                if (receiver is not null) receiver.Dispose();
                else mode?.Dispose();
            }
            catch (Exception e)
            {
                Volatile.Write(ref run.Error, e.Message);
                RuntimeFailureDiagnostics.Report(flightRecorder, output, run.Id,
                    "input_cleanup", e, run.Cancellation.IsCancellationRequested);
            }
            (motion as IDisposable)?.Dispose();
            run.Discovery?.Dispose();
            buttons?.Dispose();
            if (buttons?.Failure is { } failure) Volatile.Write(ref run.Error, failure.Message);
            if (haptics is not null) await haptics.DisposeAsync().ConfigureAwait(false);
            CloseGamepad(run); // Independent cleanup must finish before disposing the mouse, including failed starts.
            try { mouse?.Dispose(); }
            catch (Exception e)
            {
                Volatile.Write(ref run.Error, e.Message);
                output.WriteLine($"mouse_cleanup_error: {e.Message}");
                flightRecorder?.Event("mouse_cleanup_error", ("runtimeRunId", run.Id), ("error", e.Message));
            }
            if (gesture is not null)
                output.WriteLine($"gesture_stats: tapCandidates={gesture.TapCandidates} confirmedMoves={gesture.ConfirmedMoves} clicksTriggered={gesture.ClicksTriggered} dragStarts={gesture.DragStarts} dragEnds={gesture.DragEnds}");
            if (mouse is not null)
            {
                var stats = mouse.Stats;
                output.WriteLine($"mouse_stats: backend={mouse.BackendName} successfulEvents={stats.MoveSuccesses} failedCalls={stats.MoveFailures}");
                output.WriteLine($"button_stats: leftDownSuccess={stats.LeftDownSuccesses} leftUpSuccess={stats.LeftUpSuccesses} leftButtonFailures={stats.ButtonFailures}");
            }
#if FACE_OUTPUT_CHECK
            // Do not recycle an output owner until a late return and its cleanup finish.
            if (mode != null) await mode.TrialIdle.ConfigureAwait(false);
#endif
            Volatile.Write(ref run.State, (int)(run.Error is null ? ReceiverState.Stopped : ReceiverState.Error));
            flightRecorder?.Event("runtime_stop", ("runtimeRunId", run.Id), ("error", Volatile.Read(ref run.Error)));
            run.Started.TrySetResult(false);
        }
    }

    public RuntimeStatsSnapshot CaptureSnapshot()
    {
        var run = Volatile.Read(ref current);
        string selectedName = rawMouse ? MouseOutputFactory.Name(backend) : "None (diagnostics)";
        if (run is null) return new(0, ReceiverState.Stopped, MouseBackend: selectedName,
            MotionModeName: UsesLocalTouchMode ? "—" : ActiveMotionMode.ToString(), SelectedTouchMode: settings.Current.TouchMode,
            NativeOutputCadence: "—", SelectedSmooth: UsesLocalTouchMode ? settings.RequestedMotion.Smooth : null,
            LocalTouchModeEnabled: UsesLocalTouchMode,
            SelectedCz1Cadence: settings.RequestedCz1Cadence, ActiveCz1Cadence: settings.RequestedCz1Cadence);
        var state = (ReceiverState)Volatile.Read(ref run.State);
        var live = settings.Sensitivity.Current;
        if (state == ReceiverState.Running && Interlocked.Exchange(ref run.ReportedSensitivity, live) != live)
        {
            output.WriteLine(FormattableString.Invariant($"live_sensitivity: runtimeRunId={run.Id} sensitivityX={live.X} sensitivityY={live.Y}"));
            flightRecorder?.Event("live_sensitivity", ("runtimeRunId", run.Id), ("x", live.X), ("y", live.Y));
        }
        var r = Volatile.Read(ref run.Receiver);
        if (r is null) return WithGamepad(run, new(run.Id, state, MouseBackend: Volatile.Read(ref run.Mouse)?.BackendName ?? selectedName,
            LastError: Volatile.Read(ref run.Error), MotionModeName: run.MotionMode.ToString()));
        var s = r.Statistics;
        var motion = Volatile.Read(ref run.Motion);
        var resampled = motion as ResampledMotion;
        var mouse = Volatile.Read(ref run.Mouse);
        var stats = mouse?.Stats ?? default;
        // Historical SendInput fields remain specific to that implementation.
        var sendInput = mouse is WindowsMouseOutput ? stats : default;
        return WithGamepad(run, new(run.Id, state, r.LastAcceptedAtTicks, s.ReceivedPackets, s.AcceptedPackets,
            s.AcceptedSamples, s.SequenceGapEstimate, s.OldPackets, s.DuplicatePackets,
            s.InvalidPackets, r.InputTimeouts, state == ReceiverState.Running ? r.ActiveTouchSessionId : -1,
            r.LastRemoteIp, mouse?.BackendName ?? selectedName, Volatile.Read(ref run.Error),
            r.Presence, s.HeartbeatPackets, s.OutdatedRunPackets, r.PresenceTimeouts,
            r.LastHeartbeatAtTicks, r.LastTouchDatagramAtTicks, r.LastAcceptedSampleAtTicks,
            motion?.OutputEvents ?? 0, motion?.LastOutputAtTicks ?? 0,
            sendInput.Successes, sendInput.Failures, sendInput.LastSuccessAtTicks, sendInput.LastFailureAtTicks,
            stats.RelativeDx, stats.RelativeDy, stats.AbsDx, stats.AbsDy,
            stats.Successes, stats.Failures, stats.LastSuccessAtTicks, stats.LastFailureAtTicks,
            run.MotionMode.ToString(), resampled?.TickCount ?? 0, resampled?.MissedTicks ?? 0,
            LeftHandConnected: r.LeftHandConnected));
    }

    private RuntimeStatsSnapshot WithGamepad(Run run, RuntimeStatsSnapshot snapshot)
    {
        lock (run.GamepadGate)
        {
            var gamepad = run.Gamepad;
            var stats = gamepad?.Stats ?? default;
            var activeMotion = Volatile.Read(ref run.Motion) as ResampledMotion;
            var kernel = activeMotion?.CaptureProfileState() ?? default;
            bool running = snapshot.RuntimeState == ReceiverState.Running && activeMotion is not null;
            var selected = UsesLocalTouchMode && running ? TouchModes.FromProfile(kernel.Selected) : settings.Current.TouchMode;
            TouchMode? active = UsesLocalTouchMode && running ? TouchModes.FromProfile(kernel.Active) : null;
            return snapshot with
            {
                MouseAvailable = snapshot.RuntimeState == ReceiverState.Running && Volatile.Read(ref run.Mouse) is not null,
                MotionProfile = kernel.Selected,
                AndroidMotionProfile = Volatile.Read(ref run.Receiver)?.CurrentMotionProfile ?? MotionProfile.Normal,
                SelectedTouchMode = selected,
                ActiveTouchMode = active,
                SelectedSmooth = UsesLocalTouchMode ? running ? kernel.SelectedSmooth : settings.RequestedMotion.Smooth : null,
                ActiveSmooth = active == TouchMode.SmoothBrake ? kernel.ActiveSmooth : null,
                PendingTouchMode = active is not null && active != selected ? selected : null,
                LocalTouchModeEnabled = UsesLocalTouchMode,
                NativeOutputCadence = running && kernel.ActivePeriodMs > 0 ? $"{1000 / kernel.ActivePeriodMs} Hz" : "—",
                ActiveMotionProfile = kernel.Active,
                ActiveMotionTauMs = kernel.TauMs,
                ActiveMotionSupportMs = kernel.SupportMs,
                ActiveMotionAlgorithm = kernel.Algorithm ?? "—",
                SelectedCz1Cadence = running ? kernel.SelectedCz1Cadence : settings.RequestedCz1Cadence,
                ActiveCz1Cadence = running ? kernel.ActiveCz1Cadence : settings.RequestedCz1Cadence,
                PendingCz1Cadence = running && kernel.SelectedCz1Cadence != kernel.ActiveCz1Cadence ? kernel.SelectedCz1Cadence : null,
                MotionModeName = UsesLocalTouchMode && !running ? "—" :
                    kernel.Active == MotionProfile.SmoothBrake ? kernel.Algorithm ?? "M — 平滑轻刹" :
                    kernel.Active.IsLake() ? kernel.Algorithm ?? LakeMotion.Description(kernel.Active) : kernel.Active == MotionProfile.Cinematic ? $"{kernel.Algorithm ?? "C-Z1"} · {Cz1Cadences.StepDescription(kernel.ActiveCz1Cadence)}" : run.MotionConfiguration.IsDirectReconstruction ? MotionModes.Mr1Algorithm : kernel.Algorithm?.StartsWith("M-F1", StringComparison.Ordinal) == true ? "M-F1 / Reconstruction 8 ms / " + snapshot.MotionModeName : snapshot.MotionModeName,
                GamepadBackend = gamepad?.BackendName ?? (run.GamepadError is null ? "Not created" : LibVirtualHidXboxGamepad.Backend),
                GamepadDeviceIdentity = gamepad?.DeviceIdentity,
                GamepadAvailable = snapshot.RuntimeState == ReceiverState.Running && !run.GamepadClosed && run.GamepadError is null && gamepad?.Available == true,
                GamepadSuccesses = stats.Successes, GamepadFailures = stats.Failures + run.GamepadFailures,
                LastGamepadError = run.GamepadError ?? gamepad?.LastError
            };
        }
    }
}
