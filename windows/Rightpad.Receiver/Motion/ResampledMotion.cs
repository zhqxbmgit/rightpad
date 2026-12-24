using System.Diagnostics;

namespace Rightpad.Receiver;

internal sealed class ResampledMotion : ITouchMotion, IDisposable
{
    public const int PlayoutDelayMs = 12, MExperimentPlayoutDelayMs = 8, Capacity = 4096;
    private readonly int productionPeriodMs;
    private LakeMotion? lake;
    private System.Numerics.Vector2 previousLake;
    private bool IsLake => profileEnabled && activeProfile.IsLake();
    private SmoothBrakeDynamics smooth = new(SmoothBrakeConfiguration.Default);
    private SmoothBrakeConfiguration requestedSmooth = SmoothBrakeConfiguration.Default;

    internal (SmoothBrakeConfiguration Selected, SmoothBrakeConfiguration Active, bool Pending) CaptureSmoothBrakeState()
    {
        lock (gate) return (requestedSmooth, smooth.Configuration, requestedSmooth != smooth.Configuration);
    }

    internal void RequestSmoothBrake(SmoothBrakeConfiguration configuration, MotionProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        configuration.Validate();
        lock (gate)
        {
            if (disposed) return;
            requestedSmooth = configuration;
            if (profile.HasValue) requestedProfile = profile.Value;
            if (session is null) ApplyRequestedProfile();
        }
    }

    private bool IsSmooth => profileEnabled && activeProfile == MotionProfile.SmoothBrake;
    internal (double X, double Y) SmoothCarry { get { lock (gate) return smooth.Carry; } }
    private bool UsesLongDelay => IsC || IsLake || IsSmooth;
    private int ActivePeriodMsLocked => IsLake ? LakeMotion.PeriodMs : IsSmooth ? smooth.PeriodMs :
        IsC ? cinematic.PeriodMs : productionPeriodMs;
    public int PeriodMs { get { lock (gate) return ActivePeriodMsLocked; } }
    private bool IsC => profileEnabled && activeProfile == MotionProfile.Cinematic;
    private readonly ZhqTrackpadDynamics cinematic = new();
    private Cz1Parameters requestedCz1 = Cz1Parameters.Default;
    private Cz1Cadence requestedCz1Cadence = Cz1Cadences.Default;
    internal (Cz1Parameters Selected, Cz1Parameters Active, bool Pending) CaptureCz1State()
    {
        lock (gate) return (requestedCz1, cinematic.Parameters, requestedCz1 != cinematic.Parameters);
    }
    internal (Cz1Cadence Selected, Cz1Cadence Active, bool Pending) CaptureCz1CadenceState()
    {
        lock (gate) return (requestedCz1Cadence, cinematic.Cadence, requestedCz1Cadence != cinematic.Cadence);
    }
    internal void RequestCz1(Cz1Parameters parameters)
    {
        parameters.Validate();
        lock (gate)
        {
            if (disposed) return;
            requestedCz1 = parameters;
            ApplyRequestedCz1();
        }
    }
    internal void RequestCz1Cadence(Cz1Cadence cadence)
    {
        Cz1Cadences.Validate(cadence);
        lock (gate)
        {
            if (disposed) return;
            requestedCz1Cadence = cadence;
            ApplyRequestedCz1();
        }
    }
    private void ApplyRequestedCz1()
    {
        // Same gate as Enqueue, Tick, native submit, Reset and Dispose. Interrupting
        // DOWN in release/glide remains part of the busy chain and keeps its snapshot.
        if (session is null)
        {
            cinematic.Configure(requestedCz1, requestedCz1Cadence);
            if (IsC) trace?.Profile(activeProfile, cinematic.Parameters, cinematic.Cadence);
            RecordHitchMotionConfigLocked();
        }
    }
    private HitchMotionKind ActiveHitchMotionLocked => IsLake
        ? (activeProfile == MotionProfile.ReducedInertia ? HitchMotionKind.ReducedInertia : HitchMotionKind.SteadyFollow)
        : IsSmooth ? HitchMotionKind.SmoothBrake
        : IsC
        ? (cinematic.Cadence == Cz1Cadence.Hz500 ? HitchMotionKind.Cz1_500Hz : HitchMotionKind.Cz1_250Hz)
        : directReconstruction
            ? HitchMotionKind.Mr1
            : finiteCritical is not null && profileEnabled
                ? HitchMotionKind.Mf1
                : HitchMotionKind.Other;
    private void RecordHitchMotionConfigLocked()
    {
        if (hitchTrace is null) return;
        ushort periodMs = (ushort)ActivePeriodMsLocked;
        ushort cadenceHz = (ushort)(1000 / Math.Max(1, (int)periodMs));
        hitchTrace.RecordMotionConfig(runtimeRun, ActiveHitchMotionLocked, periodMs, cadenceHz);
    }
    private long? releaseMarker;
    internal ZhqTrackpadDynamics CinematicDynamics => cinematic;
    internal long? ReleaseMarker => releaseMarker;
    private readonly object gate = new();
    private readonly Action<int, int> output;
    private readonly Func<long> now;
    private readonly long frequency, period;
    private long delay;
    public int ReconstructionDelayMs { get { lock (gate) return profileEnabled && !UsesLongDelay ? MExperimentPlayoutDelayMs : PlayoutDelayMs; } }
    private readonly double sensitivityX, sensitivityY;
    private readonly LiveSensitivity? liveSensitivity;
    private readonly ViewFeed? viewFeed;
    private object? contactPermit;

    internal string SensitivityStatus()
    {
        static string Pair(SensitivitySnapshot p) => p.X == p.Y ? $"{p.X:G}" : $"横 {p.X:G}  纵 {p.Y:G}";
        lock (gate)
        {
            if (liveSensitivity == null) return "未启用实时灵敏度";
            var s = liveSensitivity.Settings;
            bool held = session != null && !settling;
            var d = viewFeed?.Fresh(s, now(), !held);
            bool next = d?.Permit != null && (!held || viewFeed!.Fresh(s, now(), true)?.Permit != null);
            bool game = held ? contactPermit != null && d?.Permit == contactPermit : next;
            var label = game ? $"游戏视角 {Pair(s.Game)}" : $"普通鼠标 {Pair(s.Normal)}";
            if (s.Activation != null && (d == null || d.Fault)) return $"识别暂不可用，使用普通鼠标 {Pair(s.Normal)}";
            return (held ? "当前 · " : "下次落指 · ") + label +
                (held && !game && next ? $"　下次落指 · 游戏视角 {Pair(s.Game)}" : "");
        }
    }
    private SensitivitySnapshot? lastSensitivity;
    private readonly MotionTrace? trace;
    private readonly HitchTraceRecorder? hitchTrace;
    private readonly long runtimeRun;
    private readonly CausalBoxcar? boxcar;
    private readonly CausalFiniteCritical? finiteCritical;
    private readonly bool profileEnabled;
    private readonly bool waitsForPlayout, directReconstruction, keepsCausalHistory;
    private MotionProfile requestedProfile, activeProfile;
    public MotionProfile ActiveMotionProfile { get { lock (gate) return activeProfile; } }
    // One lock observes the local request and the actual algorithm at the same boundary.
    public (MotionProfile Selected, MotionProfile Active, double TauMs, int SupportMs, string Algorithm,
        Cz1Cadence SelectedCz1Cadence, Cz1Cadence ActiveCz1Cadence, int ActivePeriodMs,
        SmoothBrakeConfiguration SelectedSmooth, SmoothBrakeConfiguration ActiveSmooth) CaptureProfileState()
    {
        lock (gate)
        {
            var algorithm = ActiveAlgorithmLocked();
            return (requestedProfile, algorithm.Profile, algorithm.TauMs, algorithm.SupportMs, algorithm.Algorithm,
                requestedCz1Cadence, cinematic.Cadence, ActivePeriodMsLocked, requestedSmooth, smooth.Configuration);
        }
    }
    public string NativeOutputCadence => $"{1000 / PeriodMs} Hz";
    public (MotionProfile Profile, double TauMs, int SupportMs, string Algorithm) ActiveAlgorithm
    {
        get { lock (gate) return ActiveAlgorithmLocked(); }
    }
    private (MotionProfile Profile, double TauMs, int SupportMs, string Algorithm) ActiveAlgorithmLocked() =>
        IsLake ? (activeProfile, 0, LakeMotion.SupportMs, LakeMotion.Description(activeProfile)) :
        IsSmooth ? (activeProfile, smooth.Configuration.Parameters.TauMs, 0, smooth.Configuration.Description) :
        IsC
            ? (activeProfile, cinematic.Parameters.TauMs, 0, FormattableString.Invariant(
                $"C-Z1 · Reconstruction 12 ms · zhq-derived servo · Amax {cinematic.Parameters.MaxAcceleration:G} · Vmax {cinematic.Parameters.MaxVelocity:G} · Tau {cinematic.Parameters.TauMs:G} ms · damping {cinematic.Parameters.DampingRatio:G} · Glide {cinematic.Parameters.GlideDeceleration:G} · Java-compatible rounding · true glide"))
            : (activeProfile, KernelTauMs, KernelSupportMs,
                directReconstruction ? MotionModes.Mr1Algorithm : finiteCritical is not null ? (profileEnabled ? "M-F1 · Finite-Critical · Reconstruction 8 ms · Q0-C · 1 ms / 1000 Hz · Earned-Settle" : "Finite-Critical") : "—");

    public void RequestProfile(MotionProfile profile)
    {
        lock (gate)
        {
            requestedProfile = profile;
            if (session is null) ApplyRequestedProfile();
        }
    }

    private void ApplyRequestedProfile()
    {
        // A busy chain keeps its timing and parameters through the last release tick.
        var next = profileEnabled ? requestedProfile : MotionProfile.Normal;
        if (next != activeProfile) { cinematic.Reset(); smooth.Reset(); releaseMarker = null; }
        if (requestedSmooth != smooth.Configuration)
            smooth = new(requestedSmooth, smooth.Carry);
        activeProfile = next;
        // Only this idle boundary selects delay; Requested never retimes a busy chain.
        delay = checked(frequency * ReconstructionDelayMs) / 1000;
        ApplyRequestedCz1();
        trace?.Profile(activeProfile, cinematic.Parameters, cinematic.Cadence, smooth.Configuration);
        RecordHitchMotionConfigLocked();
    }
    private bool HasPositionFilter => !UsesLongDelay && !directReconstruction && (boxcar is not null || finiteCritical is not null);
    private bool MaintainsCausalHistory => !UsesLongDelay && keepsCausalHistory;
    private long SupportTicks => boxcar?.WindowTicks ?? finiteCritical!.SupportTicks;
    private long integratedAt;
    private double baseX, baseY, integratedX, integratedY;
    private readonly RawMotionProcessor quantizer = new(); // Already scaled Q: unit gain, original residual owner.
    private readonly CanonicalPositionQuantizer? canonicalQuantizer;
    private readonly record struct Point(long Time, double X, double Y);
    private readonly Point[] points = new Point[Capacity];
    private int head, count;
    private uint? session;
    private ulong run, androidOrigin, lastAndroid;
    private long origin, cadenceOrigin, generation, nextDeadline, lastPointTime, starvationAt;
    private bool fallback, disposed, settling;
    private double rawX, rawY, targetX, targetY, playedX, playedY;
    private long processed, ignored, outputEvents, lastOutput, totalX, totalY;
    public Action? Changed { get; set; }
    public long DuplicateTimestamps { get; private set; }
    public long NonMonotonicTimestamps { get; private set; }
    public long LateSamples { get; private set; }
    public long MissedTicks { get; private set; }
    public long TickCount { get; private set; }
    public long Starvations { get; private set; }
    public long StarvationTicks { get; private set; }
    public long UpFlushCount { get; private set; }
    public long BufferOverflows { get; private set; }
    public double LifecycleAbortDiscardedDistance { get; private set; }
    public uint? ActiveSessionId { get { lock (gate) return settling ? null : session; } }
    public long ProcessedMotionSamples => Interlocked.Read(ref processed);
    public long IgnoredSessionPackets => Interlocked.Read(ref ignored);
    public long OutputEvents => Interlocked.Read(ref outputEvents);
    public long LastOutputAtTicks => Interlocked.Read(ref lastOutput);
    public long TotalDx => Interlocked.Read(ref totalX);
    public long TotalDy => Interlocked.Read(ref totalY);
    public (long X, long Y) SubmittedDisplacement() { lock (gate) return (totalX, totalY); }
    public (long Generation, long? Deadline) Schedule { get { lock (gate) return (generation, nextDeadline == 0 ? null : nextDeadline); } }
    public (double X, double Y) Pending { get { lock (gate) return (targetX - playedX, targetY - playedY); } }
    public (double X, double Y) Position { get { lock (gate) return (playedX, playedY); } }
    internal (double X, double Y) ReconstructedPosition { get { lock (gate) return (baseX, baseY); } }
    public (double X, double Y) BasePending { get { lock (gate) return (targetX - baseX, targetY - baseY); } }
    public (double X, double Y) BoxcarPending { get { lock (gate) return (baseX - playedX, baseY - playedY); } }
    public int BoxcarWindowMs => boxcar?.WindowMs ?? 0;
    public (double X, double Y) KernelPending { get { lock (gate) return (baseX - playedX, baseY - playedY); } }
    public int KernelTauMs => directReconstruction ? 0 : finiteCritical?.TauMs ?? 0;
    public int KernelSupportMs => directReconstruction ? 0 : finiteCritical?.SupportMs ?? 0;
    public int KernelSegmentsIntegrated => finiteCritical?.LastIntegratedSegments ?? 0;

    public ResampledMotion(Action<int, int> output, double sensitivityX = 1, double sensitivityY = 1,
        Func<long>? monotonicNow = null, long? clockFrequency = null, MotionTrace? trace = null, int boxcarWindowMs = 0,
        MotionMode finiteCriticalMode = MotionMode.RESAMPLED_250HZ, MotionConfiguration? configuration = null,
        LiveSensitivity? liveSensitivity = null, HitchTraceRecorder? hitchTrace = null, long runtimeRun = 0,
        ViewFeed? viewFeed = null, (MotionProfile Profile, SmoothBrakeConfiguration Smooth)? initialMotion = null)
    {
        this.output = output; now = monotonicNow ?? Stopwatch.GetTimestamp;
        frequency = clockFrequency ?? Stopwatch.Frequency;
        MotionConfiguration activeConfiguration = configuration ?? MotionModes.FixedConfiguration(finiteCriticalMode);
        if (activeConfiguration.Mode != finiteCriticalMode) throw new ArgumentException("Motion configuration mode does not match.", nameof(configuration));
        productionPeriodMs = activeConfiguration.PeriodMs;
        if (productionPeriodMs == 0 || frequency < 1000 || frequency % (1000 / productionPeriodMs) != 0)
            throw new ArgumentOutOfRangeException(nameof(clockFrequency));
        if (activeConfiguration.SupportsProfiles && (frequency % 250 != 0 || frequency % 500 != 0))
            throw new ArgumentOutOfRangeException(nameof(clockFrequency));
        _ = new RawMotionProcessor(sensitivityX, sensitivityY);
        this.sensitivityX = sensitivityX; this.sensitivityY = sensitivityY; this.trace = trace;
        this.liveSensitivity = liveSensitivity;
        this.viewFeed = viewFeed;
        this.hitchTrace = hitchTrace;
        this.runtimeRun = runtimeRun;
        waitsForPlayout = activeConfiguration.WaitsForPlayout;
        directReconstruction = activeConfiguration.IsDirectReconstruction;
        profileEnabled = activeConfiguration.SupportsProfiles;
        // Seed local mode before the first trace record. The subscription
        // still rereads the store after attaching to cover concurrent changes.
        if (profileEnabled && initialMotion is { } initial)
        {
            requestedProfile = activeProfile = initial.Profile;
            requestedSmooth = initial.Smooth;
            if (smooth.Configuration != requestedSmooth) smooth = new(requestedSmooth);
        }
        keepsCausalHistory = activeConfiguration.KeepsCausalHistory || boxcarWindowMs != 0;
        period = frequency / (1000 / productionPeriodMs);
        // Playout is a fixed duration, independent of the selected output cadence.
        delay = checked(frequency * ReconstructionDelayMs) / 1000;
        boxcar = boxcarWindowMs == 0 ? null : new CausalBoxcar(boxcarWindowMs, frequency);
        if (activeConfiguration.IsFiniteCritical || directReconstruction)
        {
            if (boxcar is not null) throw new ArgumentException("Position filters cannot be combined.");
            finiteCritical = new CausalFiniteCritical(activeConfiguration.FiniteCriticalTauMs,
                activeConfiguration.FiniteCriticalSupportMs, frequency);
        }
        if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new();
        RecordHitchMotionConfigLocked();
    }

    public void Process(TouchPacket packet) => Process(packet, sensitivityX, sensitivityY);
    public void Process(TouchPacket packet, double sx, double sy) => Enqueue(packet, now(), sx, sy);
    public void ProcessAt(TouchPacket packet, long receivedAt, RuntimeSettings? settings) =>
        Enqueue(packet, receivedAt, settings?.SensitivityX ?? sensitivityX, settings?.SensitivityY ?? sensitivityY);

    private void Enqueue(TouchPacket packet, long receivedAt, double sx, double sy)
    {
        // Standalone fixed experiments retain their startup gain. Runtime input
        // overrides it from the live pair below, before accumulating each sample.
        if (finiteCritical is not null) { sx = sensitivityX; sy = sensitivityY; }
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var h = packet.Header;
            if (h.EventType == TouchEventType.Down)
            {
                contactPermit = liveSensitivity?.Settings is { Activation: not null } cfg
                    ? viewFeed?.Fresh(cfg, receivedAt, true)?.Permit : null;
                if (UsesLongDelay && (session is null || (!IsSmooth && run == h.SenderRunId)))
                {
                    BeginCContact(packet, receivedAt);
                    return;
                }
                if (waitsForPlayout && settling && run == h.SenderRunId)
                {
                    try
                    {
                        // Continue the same earned ledger and realized history. DOWN itself
                        // creates no displacement, emits nothing and keeps the clock phase.
                        if (MaintainsCausalHistory) AdvanceHistory(receivedAt);
                        EndStarvation(receivedAt);
                        session = h.SessionId; settling = false; fallback = false;
                        if (IsSmooth) releaseMarker = null;
                        var first = packet.Samples[0];
                        androidOrigin = lastAndroid = first.TimestampNs; origin = receivedAt;
                        rawX = first.X; rawY = first.Y;
                        lastPointTime = Math.Max(lastPointTime, origin + delay);
                        Append(new(lastPointTime, targetX, targetY));
                        trace?.Write(directReconstruction ? MotionEventKind.ReconstructionContinue : MotionEventKind.SettleContinue, receivedAt, run: run, session: h.SessionId,
                            x: targetX, y: targetY, a: playedX, b: playedY, count: generation);
                        Changed?.Invoke();
                        return;
                    }
                    catch { Clear(now(), aborted: true); throw; }
                }
                Clear(receivedAt, aborted: true);
                if (UsesLongDelay) { BeginCContact(packet, receivedAt); return; }
                session = h.SessionId; run = h.SenderRunId;
                var s = packet.Samples[0]; androidOrigin = lastAndroid = s.TimestampNs;
                origin = cadenceOrigin = receivedAt; lastPointTime = origin + delay;
                rawX = s.X; rawY = s.Y; Append(new(lastPointTime, 0, 0));
                return;
            }
            // The UP endpoint is frozen. A late MOVE/UP cannot add to a released contact.
            if (settling) { ignored++; return; }
            if (session != h.SessionId || run != h.SenderRunId)
            {
                if (session is not null) Clear(receivedAt, aborted: true);
                ignored++; return;
            }
            try
            {
                EndStarvation(receivedAt);
                if (MaintainsCausalHistory) AdvanceHistory(receivedAt);
                foreach (var s in packet.Samples)
                {
                    if (liveSensitivity is not null)
                    {
                        var cfg = liveSensitivity.Settings;
                        if (contactPermit != null && viewFeed?.StillValid(cfg, now, contactPermit) != true)
                            contactPermit = null;
                        var sensitivity = contactPermit == null ? cfg.Normal : cfg.Game;
                        sx = sensitivity.X; sy = sensitivity.Y;
                        if (lastSensitivity != sensitivity)
                        {
                            trace?.Write(MotionEventKind.SensitivityChanged, now(), run: run,
                                session: h.SessionId, sequence: h.Sequence, android: s.TimestampNs,
                                x: sx, y: sy, a: lastSensitivity?.X ?? sensitivityX,
                                b: lastSensitivity?.Y ?? sensitivityY);
                            lastSensitivity = sensitivity;
                        }
                    }
                    if (IsSmooth && (rawX != s.X || rawY != s.Y)) smooth.Resume();
                    targetX += ((double)s.X - rawX) * sx; targetY += ((double)s.Y - rawY) * sy;
                    rawX = s.X; rawY = s.Y; processed++;
                    if (!double.IsFinite(targetX) || !double.IsFinite(targetY)) throw new OverflowException("Motion target is not finite.");
                    long playTime = MapTime(s.TimestampNs, receivedAt);
                    if (playTime < receivedAt) { LateSamples++; trace?.Write(MotionEventKind.LateSample, receivedAt, playTime, run, h.SessionId); }
                    Append(new(playTime, targetX, targetY));
                    trace?.Write(MotionEventKind.Enqueue, now(), playTime, run, h.SessionId, h.Sequence, s.TimestampNs,
                        targetX, targetY, count: count);
                }
                if (h.EventType == TouchEventType.Up)
                {
                    if (UsesLongDelay)
                    {
                        settling = true; releaseMarker = lastPointTime;
                        if (IsSmooth) smooth.Lift(lastPointTime);
                        ArmClock(receivedAt); Changed?.Invoke(); return;
                    }
                    if (waitsForPlayout)
                    {
                        settling = true;
                        trace?.Write(directReconstruction ? MotionEventKind.ReconstructionRelease : MotionEventKind.SettleStart, receivedAt, lastPointTime, run, h.SessionId,
                            x: targetX, y: targetY, a: targetX - playedX, b: targetY - playedY, count: generation);
                        ArmClock(receivedAt);
                        Changed?.Invoke();
                        return;
                    }
                    // This local motion lock covers the final write too. Gesture runs only after return.
                    generation++; nextDeadline = 0;
                    UpFlushCount++;
                    trace?.Write(MotionEventKind.UpFlush, now(), run: run, session: h.SessionId,
                        x: targetX - playedX, y: targetY - playedY,
                        a: targetX - baseX, b: targetY - baseY, count: generation);
                    if (boxcar is not null)
                        trace?.Write(MotionEventKind.BoxcarUpPending, now(), run: run, session: h.SessionId,
                            x: baseX - playedX, y: baseY - playedY, count: generation);
                    if (finiteCritical is not null)
                        trace?.Write(MotionEventKind.KernelUpPending, now(), run: run, session: h.SessionId,
                            x: baseX - playedX, y: baseY - playedY, count: generation);
                    Emit(targetX, targetY, now());
                    trace?.Write(MotionEventKind.Fence, now(), run: run, session: h.SessionId, count: generation);
                    Clear(now(), aborted: false);
                }
                else if (nextDeadline == 0)
                {
                    ArmClock(receivedAt);
                }
                Changed?.Invoke();
            }
            catch { Clear(now(), aborted: true); throw; }
        }
    }

    private long MapTime(ulong timestamp, long receivedAt)
    {
        if (timestamp == lastAndroid)
        {
            DuplicateTimestamps++;
            trace?.Write(MotionEventKind.DuplicateTimestamp, receivedAt, run: run, session: session!.Value);
            return lastPointTime;
        }
        if (timestamp < lastAndroid)
        {
            NonMonotonicTimestamps++; fallback = true;
            trace?.Write(MotionEventKind.BackwardTimestamp, receivedAt, run: run, session: session!.Value);
        }
        lastAndroid = timestamp;
        // An abnormal segment stays in arrival-order fallback until the next DOWN; no anchor chasing.
        // One second is a fixed malformed-timeline bound, not an adaptive delay or a motion cap.
        double offset = timestamp >= androidOrigin ? (timestamp - androidOrigin) * (frequency / 1e9) : -1;
        double mapped = origin + (double)delay + offset;
        if (offset < 0 || mapped > receivedAt + (double)frequency || mapped > long.MaxValue) fallback = true;
        long time = fallback ? receivedAt + delay : (long)Math.Round(mapped);
        lastPointTime = Math.Max(lastPointTime, time);
        return lastPointTime;
    }

    private Point At(int i) => points[(head + i) % Capacity];

    private void AdvanceHistory(long at)
    {
        // Admit packets only after recording the trajectory that was actually known before them.
        // A packet waiting on the motion gate cannot retroactively rewrite this history.
        if (at <= integratedAt) return;
        long cursor = Math.Max(integratedAt, at - SupportTicks);
        boxcar?.Trim(at - SupportTicks); finiteCritical?.Trim(at - SupportTicks);
        while (cursor < at)
        {
            while (count > 1 && At(1).Time <= cursor) { head = (head + 1) % Capacity; count--; }
            Point p = At(0);
            long end = at;
            double x0, y0, x1, y1;
            if (cursor < p.Time)
            {
                end = Math.Min(at, p.Time);
                x0 = x1 = integratedX; y0 = y1 = integratedY;
            }
            else if (count == 1) { x0 = x1 = p.X; y0 = y1 = p.Y; }
            else
            {
                var right = At(1); end = Math.Min(at, right.Time);
                double f0 = (cursor - p.Time) / (double)(right.Time - p.Time);
                double f1 = (end - p.Time) / (double)(right.Time - p.Time);
                x0 = p.X + (right.X - p.X) * f0; y0 = p.Y + (right.Y - p.Y) * f0;
                x1 = p.X + (right.X - p.X) * f1; y1 = p.Y + (right.Y - p.Y) * f1;
            }
            boxcar?.Add(cursor, end, x0, y0, x1, y1);
            if (finiteCritical is not null)
            {
                try { finiteCritical.Add(cursor, end, x0, y0, x1, y1); }
                catch
                {
                    trace?.Write(MotionEventKind.KernelHistoryError, at, run: run, session: session ?? 0,
                        count: finiteCritical.SegmentCount);
                    throw;
                }
            }
            cursor = end; integratedX = x1; integratedY = y1;
        }
        integratedAt = at;
    }

    private void ArmClock(long receivedAt)
    {
        if (nextDeadline != 0) return;
        long period = UsesLongDelay ? frequency * ActivePeriodMsLocked / 1000 : this.period;
        long baseTime = cadenceOrigin + delay;
        nextDeadline = receivedAt < baseTime ? baseTime : baseTime + ((receivedAt - baseTime) / period + 1) * period;
    }
    private void Append(Point point)
    {
        if (count > 0 && At(count - 1).Time == point.Time) { points[(head + count - 1) % Capacity] = point; return; }
        if (count == Capacity)
        {
            // Preserve the endpoint ledger under bounded overload; explicitly expose lost intermediate path.
            BufferOverflows++; trace?.Write(MotionEventKind.BufferOverflow, now(), count: BufferOverflows);
            head = (head + 1) % Capacity; count--;
        }
        points[(head + count++) % Capacity] = point;
    }

    public void Tick(long actualWake, long expectedGeneration)
    {
        lock (gate)
        {
            if (disposed || session is null || generation != expectedGeneration || nextDeadline == 0) return;
            try
            {
                if (actualWake < nextDeadline) return;
                // A wake sampled before another gate owner ran must not rewind F's causal history.
                if (MaintainsCausalHistory) actualWake = Math.Max(actualWake, integratedAt);
                long period = UsesLongDelay ? frequency * ActivePeriodMsLocked / 1000 : this.period;
                long deadline = nextDeadline, missed = (actualWake - deadline) / period;
                MissedTicks += missed; TickCount++;
                nextDeadline = deadline + (missed + 1) * period;
                ushort activePeriodMs = (ushort)ActivePeriodMsLocked;
                ushort activeCadenceHz = (ushort)(1000 / Math.Max(1, (int)activePeriodMs));
                hitchTrace?.Write(new(HitchKind.Tick, Stopwatch.GetTimestamp(), RuntimeRun: runtimeRun,
                    SenderRun: run, Session: session.Value, QueueDepth: count, Deadline: deadline,
                    Generation: generation, Missed: missed, Motion: ActiveHitchMotionLocked,
                    PeriodMs: activePeriodMs, CadenceHz: activeCadenceHz));
                trace?.Write(MotionEventKind.Tick, actualWake, deadline, run, session.Value, a: count,
                    b: (lastPointTime - actualWake) * 1000.0 / frequency, count: missed);
                if (lake is not null)
                {
                    // The reference is a 4 ms discrete filter. Advance each scheduled step
                    // once, bounded to the trial's 250 ms maximum catch-up window.
                    if (missed > 62) { Clear(actualWake, aborted: true); return; }
                    for (long i = 0; i <= missed && lake is not null; i++)
                    {
                        nextDeadline = deadline + (i + 1) * period;
                        TickLake(deadline + i * period);
                    }
                    return;
                }
                long kernelStarted = HasPositionFilter && finiteCritical is not null && trace is not null ? Stopwatch.GetTimestamp() : 0;
                if (MaintainsCausalHistory) AdvanceHistory(actualWake);
                while (count > 1 && At(1).Time <= actualWake) { head = (head + 1) % Capacity; count--; }
                Point p = At(0);
                double x = p.X, y = p.Y;
                if (actualWake < p.Time) { x = MaintainsCausalHistory ? integratedX : playedX; y = MaintainsCausalHistory ? integratedY : playedY; }
                else if (count > 1)
                {
                    var right = At(1);
                    double f = (actualWake - p.Time) / (double)(right.Time - p.Time);
                    x += (right.X - x) * f; y += (right.Y - y) * f;
                }
                trace?.Write(MotionEventKind.Position, actualWake, lastPointTime, run, session.Value,
                    x: x, y: y, a: targetX - x, b: targetY - y, count: generation);
                baseX = x; baseY = y;
                if (IsSmooth) { TickSmooth(x, y, actualWake); return; }
                if (IsC) { TickC(x, y, actualWake); return; }
                if (boxcar is not null)
                {
                    (x, y) = boxcar.Average(actualWake, x, y);
                    trace?.Write(MotionEventKind.BoxcarPosition, actualWake, lastPointTime, run, session.Value,
                        x: x, y: y, a: baseX - x, b: baseY - y, count: generation);
                }
                // M-R1 keeps Add/Trim and its capacity faults, but never evaluates convolution.
                if (!directReconstruction && finiteCritical is not null)
                {
                    (x, y) = finiteCritical.Position(actualWake, x, y);
                    if (trace is not null)
                    {
                        long finished = Stopwatch.GetTimestamp();
                        trace.Write(MotionEventKind.KernelPosition, actualWake, lastPointTime, run, session.Value,
                            x: x, y: y, a: baseX - x, b: baseY - y, count: generation);
                        trace.Write(MotionEventKind.KernelIntegration, finished, kernelStarted, run, session.Value,
                            count: finiteCritical.LastIntegratedSegments);
                    }
                }
                Emit(x, y, actualWake);
                if (count == 1 && actualWake >= p.Time)
                {
                    // No future segment: hold the known endpoint and park, never invent velocity.
                    // A jump exactly at this boundary has not occupied any integration time yet.
                    if (!HasPositionFilter || (integratedX == baseX && integratedY == baseY &&
                        (boxcar?.IsSettled(actualWake) ?? finiteCritical!.IsSettled(actualWake))))
                    {
                        nextDeadline = 0;
                        if (settling)
                        {
                            trace?.Write(directReconstruction ? MotionEventKind.ReconstructionComplete : MotionEventKind.SettleComplete, actualWake, run: run, session: session.Value,
                                x: targetX, y: targetY, count: generation);
                            Clear(actualWake, aborted: false);
                            return;
                        }
                    }
                    if (starvationAt == 0)
                    {
                        starvationAt = actualWake; Starvations++;
                        trace?.Write(MotionEventKind.StarvationStart, actualWake, run: run, session: session.Value);
                    }
                }
            }
            catch { Clear(now(), aborted: true); throw; }
        }
    }

    private void BeginCContact(TouchPacket packet, long at)
    {
        // Interrupting release/glide deliberately keeps only the last natural
        // carry snapshot. Do not snapshot the interrupted fractional position.
        EndStarvation(at);
        generation++; head = count = 0; releaseMarker = null;
        fallback = settling = false;
        session = packet.Header.SessionId; run = packet.Header.SenderRunId;
        var sample = packet.Samples[0];
        androidOrigin = lastAndroid = sample.TimestampNs;
        origin = cadenceOrigin = at; lastPointTime = at + delay;
        rawX = sample.X; rawY = sample.Y;
        if (IsLake)
        {
            lake = new LakeMotion(activeProfile);
            previousLake = default;
            cinematic.Reset();
        }
        else if (IsSmooth) smooth.Reset(keepCarry: true);
        else cinematic.Down();
        var initial = IsSmooth ? smooth.Position : cinematic.Position;
        targetX = playedX = baseX = initial.X;
        targetY = playedY = baseY = initial.Y;
        integratedX = targetX; integratedY = targetY; integratedAt = at;
        quantizer.Reset(); canonicalQuantizer?.Reset();
        boxcar?.Reset(at); finiteCritical?.Reset(at);
        Append(new(lastPointTime, targetX, targetY));
        nextDeadline = lastPointTime;
        Changed?.Invoke();
    }

    private void TickLake(long at)
    {
        while (count > 1 && At(1).Time <= at) { head = (head + 1) % Capacity; count--; }
        var left = At(0);
        System.Numerics.Vector2 current = new((float)left.X, (float)left.Y);
        if (count > 1 && left.Time < at)
        {
            var right = At(1);
            float f = (float)((double)(at - left.Time) / (right.Time - left.Time));
            current += (new System.Numerics.Vector2((float)right.X, (float)right.Y) - current) * f;
        }
        bool held = releaseMarker is not long up || at < up;
        var delta = lake!.Step(current - previousLake, held);
        previousLake = current;
        baseX = current.X;
        baseY = current.Y;
        trace?.Write(MotionEventKind.Position, at, lastPointTime, run, session!.Value,
            x: baseX, y: baseY, a: targetX - baseX, b: targetY - baseY, count: generation);
        if (delta.X != 0 || delta.Y != 0)
        {
            output(delta.X, delta.Y);
            outputEvents++; lastOutput = now(); totalX += delta.X; totalY += delta.Y;
            playedX += delta.X; playedY += delta.Y;
        }
        hitchTrace?.Write(new(HitchKind.Output, Stopwatch.GetTimestamp(), RuntimeRun: runtimeRun,
            SenderRun: run, Session: session!.Value, Dx: delta.X, Dy: delta.Y,
            QueueDepth: count, Deadline: nextDeadline, Generation: generation,
            Motion: ActiveHitchMotionLocked, PeriodMs: LakeMotion.PeriodMs, CadenceHz: 250));
        trace?.Write(MotionEventKind.Logical, at, run: run, session: session!.Value,
            x: delta.X, y: delta.Y, a: lake.Residual.X, b: lake.Residual.Y, count: generation);
        if (!held && nextDeadline > releaseMarker!.Value + frequency * LakeMotion.SupportMs / 1000)
            Clear(at, aborted: false);
    }

    private void TickSmooth(double x, double y, long at)
    {
        bool finished = smooth.Step(at, x, y, targetX, targetY);
        var delta = smooth.Delta();
        if (delta.X != 0 || delta.Y != 0)
        {
            output(delta.X, delta.Y);
            smooth.Commit(delta.X, delta.Y);
            outputEvents++; lastOutput = now(); totalX += delta.X; totalY += delta.Y;
        }
        (playedX, playedY) = smooth.Position;
        hitchTrace?.Write(new(HitchKind.Output, Stopwatch.GetTimestamp(), RuntimeRun: runtimeRun,
            SenderRun: run, Session: session!.Value, Dx: delta.X, Dy: delta.Y,
            QueueDepth: count, Deadline: nextDeadline, Generation: generation,
            Motion: ActiveHitchMotionLocked, PeriodMs: (ushort)smooth.PeriodMs,
            CadenceHz: (ushort)(1000 / smooth.PeriodMs)));
        trace?.Write(MotionEventKind.Logical, at, run: run, session: session!.Value,
            x: delta.X, y: delta.Y, a: smooth.Residual.X, b: smooth.Residual.Y, count: generation);
        if (finished && settling && releaseMarker is long up && at >= up)
        {
            smooth.SaveCarry();
            Clear(at, aborted: false, preserveSmooth: true);
        }
    }

    private void TickC(double x, double y, long at)
    {
        if (releaseMarker is long marker && at >= marker && !cinematic.Gliding)
            cinematic.Release();
        if (!cinematic.Gliding) cinematic.SetTarget(x, y);
        bool shouldStop = cinematic.Step();
        var delta = cinematic.IntegerDelta();
        if (delta.X != 0 || delta.Y != 0)
        {
            output(delta.X, delta.Y);
            cinematic.Commit(delta.X, delta.Y);
            outputEvents++; lastOutput = now(); totalX += delta.X; totalY += delta.Y;
        }
        playedX = cinematic.Position.X; playedY = cinematic.Position.Y;
        hitchTrace?.Write(new(HitchKind.Output, Stopwatch.GetTimestamp(), RuntimeRun: runtimeRun,
            SenderRun: run, Session: session!.Value, Dx: delta.X, Dy: delta.Y,
            QueueDepth: count, Deadline: nextDeadline, Generation: generation,
            Motion: ActiveHitchMotionLocked, PeriodMs: (ushort)cinematic.PeriodMs,
            CadenceHz: (ushort)cinematic.CadenceHz));
        trace?.Write(MotionEventKind.Logical, at, run: run, session: session!.Value,
            x: delta.X, y: delta.Y, a: playedX - cinematic.LastSent.X,
            b: playedY - cinematic.LastSent.Y, count: generation);
        if (shouldStop)
        {
            cinematic.SaveNaturalCarry();
            Clear(at, aborted: false, preserveC: true);
        }
    }

    private void Emit(double x, double y, long at)
    {
        var delta = canonicalQuantizer is null
            ? quantizer.Process(x - playedX, y - playedY)
            : canonicalQuantizer.Submit(x, y, output);
        playedX = x; playedY = y;
        ushort activePeriodMs = (ushort)ActivePeriodMsLocked;
        ushort activeCadenceHz = (ushort)(1000 / Math.Max(1, (int)activePeriodMs));
        hitchTrace?.Write(new(HitchKind.Output, Stopwatch.GetTimestamp(), RuntimeRun: runtimeRun,
            SenderRun: run, Session: session!.Value, Dx: delta.X, Dy: delta.Y,
            QueueDepth: count, Deadline: nextDeadline, Generation: generation,
            Motion: ActiveHitchMotionLocked, PeriodMs: activePeriodMs, CadenceHz: activeCadenceHz));
        trace?.Write(MotionEventKind.Logical, at, run: run, session: session!.Value,
            x: delta.X, y: delta.Y,
            a: canonicalQuantizer is null ? quantizer.ResidualX : x - canonicalQuantizer.EmittedX,
            b: canonicalQuantizer is null ? quantizer.ResidualY : y - canonicalQuantizer.EmittedY, count: generation);
        if (delta.X == 0 && delta.Y == 0) return;
        if (canonicalQuantizer is null) output(delta.X, delta.Y);
        outputEvents++; lastOutput = now(); totalX += delta.X; totalY += delta.Y;
    }

    private void EndStarvation(long at)
    {
        if (starvationAt == 0) return;
        long duration = Math.Max(0, at - starvationAt); StarvationTicks += duration;
        trace?.Write(MotionEventKind.StarvationEnd, at, starvationAt, run, session ?? 0, count: duration);
        starvationAt = 0;
    }

    private void Clear(long at, bool aborted, bool preserveC = false, bool preserveSmooth = false)
    {
        EndStarvation(at);
        lake = null;
        if (!preserveC) cinematic.Reset();
        if (IsSmooth) smooth.Reset(keepCarry: preserveSmooth);
        releaseMarker = null;
        double distance = Math.Sqrt(Math.Pow(targetX - playedX, 2) + Math.Pow(targetY - playedY, 2));
        if (aborted) LifecycleAbortDiscardedDistance += distance;
        trace?.Write(MotionEventKind.Reset, at, run: run, session: session ?? 0, x: aborted ? distance : 0, count: generation);
        generation++; session = null; head = count = 0; nextDeadline = 0; fallback = settling = false;
        rawX = rawY = targetX = targetY = playedX = playedY = 0; quantizer.Reset();
        canonicalQuantizer?.Reset();
        baseX = baseY = integratedX = integratedY = 0; integratedAt = at; boxcar?.Reset(at); finiteCritical?.Reset(at);
        ApplyRequestedProfile();
        Changed?.Invoke();
    }
    public void Reset() { lock (gate) Clear(now(), aborted: true); }
    public void Dispose() { lock (gate) { if (disposed) return; Clear(now(), aborted: true); disposed = true; } }
}
