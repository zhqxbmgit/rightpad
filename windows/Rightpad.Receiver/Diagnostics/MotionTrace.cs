using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Rightpad.Receiver;

internal enum MotionEventKind
{
    Sample, Enqueue, Tick, Position, Logical, ManagedBegin, ManagedEnd, NativeBegin, NativeEnd,
    UpFlush, Fence, Reset, StarvationStart, StarvationEnd, DuplicateTimestamp, BackwardTimestamp, LateSample, BufferOverflow,
    BoxcarPosition, BoxcarUpPending, KernelPosition, KernelUpPending, KernelIntegration, KernelHistoryError,
    SettleStart, SettleComplete, SettleContinue, SensitivityChanged,
    ReconstructionRelease, ReconstructionComplete, ReconstructionContinue
}

internal readonly record struct MotionTraceEvent(MotionEventKind Kind, long Qpc, long ReferenceQpc,
    ulong Run, uint Session, uint Sequence, ulong AndroidNs, double X, double Y, double A, double B, long Count);

// Optional experiment instrumentation. No file I/O or formatting on the input/ticker paths.
// Freeze stops recording first, then exports on its own low-frequency timer callback.
internal sealed class MotionTrace : IDisposable
{
    private readonly object gate = new();
    private readonly MotionTraceEvent[] events;
    private readonly string directory;
    private readonly System.Threading.Timer requests;
    private MotionConfiguration configuration;
    private MotionProfile activeProfile;
    private Cz1Parameters activeCz1 = Cz1Parameters.Default;
    private Cz1Cadence activeCz1Cadence = Cz1Cadences.Default;
    private SmoothBrakeConfiguration activeSmooth = SmoothBrakeConfiguration.Default;
    private readonly List<(long Qpc, MotionProfile Profile, Cz1Parameters Cz1, Cz1Cadence Cadence, SmoothBrakeConfiguration Smooth)> profileSegments = [];
    private long runtimeRunId;
    private long start, allocationStart;
    private TimeSpan cpuStart;
    private readonly int[] gcStart = new int[3];
    private int head, length;
    private long overwritten;
    private bool frozen;
    private Task? export;

    public MotionTrace(string directory, MotionMode mode, int capacity = 262144)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        this.directory = directory; configuration = MotionModes.FixedConfiguration(mode);
        Directory.CreateDirectory(directory);
        events = new MotionTraceEvent[capacity];
        ResetAccounting();
        profileSegments.Add((start, MotionProfile.Normal, Cz1Parameters.Default, Cz1Cadences.Default, activeSmooth));
        requests = new(_ => { if (File.Exists(Path.Combine(directory, "freeze.request"))) Freeze(); }, null, 1000, 1000);
    }

    // A trace export is one Runtime run. Switching cadence starts a fresh segment so
    // events from different fixed configurations can never share ambiguous metadata.
    public void BeginRuntimeRun(long id, MotionConfiguration activeConfiguration,
        (MotionProfile Profile, SmoothBrakeConfiguration Smooth)? initialMotion = null)
    {
        lock (gate)
        {
            if (frozen) return;
            runtimeRunId = id;
            configuration = activeConfiguration;
            activeProfile = initialMotion?.Profile ?? MotionProfile.Normal;
            profileSegments.Clear();
            head = length = 0;
            overwritten = 0;
            ResetAccounting();
            activeCz1 = Cz1Parameters.Default;
            activeCz1Cadence = Cz1Cadences.Default;
            activeSmooth = initialMotion?.Smooth ?? SmoothBrakeConfiguration.Default;
            profileSegments.Add((start, activeProfile, activeCz1, activeCz1Cadence, activeSmooth));
        }
    }

    public void Profile(MotionProfile profile, Cz1Parameters? parameters = null, Cz1Cadence cadence = Cz1Cadences.Default,
        SmoothBrakeConfiguration? smooth = null)
    {
        lock (gate)
        {
            var next = parameters ?? Cz1Parameters.Default;
            smooth ??= SmoothBrakeConfiguration.Default;
            if (frozen || (activeProfile == profile &&
                (profile != MotionProfile.Cinematic || (activeCz1 == next && activeCz1Cadence == cadence)) &&
                (profile != MotionProfile.SmoothBrake || activeSmooth == smooth))) return;
            activeSmooth = smooth;
            activeProfile = profile;
            activeCz1 = next;
            activeCz1Cadence = cadence;
            profileSegments.Add((Stopwatch.GetTimestamp(), profile, next, cadence, smooth));
        }
    }

    private void ResetAccounting()
    {
        start = Stopwatch.GetTimestamp();
        allocationStart = GC.GetTotalAllocatedBytes();
        using var process = Process.GetCurrentProcess();
        cpuStart = process.TotalProcessorTime;
        gcStart[0] = GC.CollectionCount(0);
        gcStart[1] = GC.CollectionCount(1);
        gcStart[2] = GC.CollectionCount(2);
    }
    private static string CAlgorithm(Cz1Parameters p, Cz1Cadence cadence) => FormattableString.Invariant(
        $"zhq-derived servo / Amax {p.MaxAcceleration:G} / Vmax {p.MaxVelocity:G} / {Cz1Cadences.StepDescription(cadence)} / true glide");

    public void Write(MotionEventKind kind, long at = 0, long reference = 0, ulong run = 0,
        uint session = 0, uint sequence = 0, ulong android = 0, double x = 0, double y = 0,
        double a = 0, double b = 0, long count = 0)
    {
        if (Volatile.Read(ref frozen)) return;
        var item = new MotionTraceEvent(kind, at == 0 ? Stopwatch.GetTimestamp() : at, reference,
            run, session, sequence, android, x, y, a, b, count);
        lock (gate)
        {
            if (frozen) return;
            events[(head + length) % events.Length] = item;
            if (length == events.Length) { head = (head + 1) % events.Length; overwritten++; }
            else length++;
        }
    }

    public void Accepted(TouchPacket packet, long receivedAt)
    {
        foreach (var s in packet.Samples)
            Write(MotionEventKind.Sample, receivedAt, run: packet.Header.SenderRunId,
                session: packet.Header.SessionId, sequence: packet.Header.Sequence, android: s.TimestampNs,
                x: s.X, y: s.Y, count: (long)packet.Header.EventType);
    }

    public void Move(Action<int, int> output, int x, int y)
    {
        Write(MotionEventKind.ManagedBegin, x: x, y: y);
        try { output(x, y); }
        finally { Write(MotionEventKind.ManagedEnd, x: x, y: y); }
    }

    public void Freeze()
    {
        lock (gate)
        {
            if (frozen) return;
            frozen = true;
            long end = Stopwatch.GetTimestamp(), allocated = GC.GetTotalAllocatedBytes() - allocationStart;
            using var process = Process.GetCurrentProcess();
            double cpuMs = (process.TotalProcessorTime - cpuStart).TotalMilliseconds;
            int[] collections = [GC.CollectionCount(0) - gcStart[0], GC.CollectionCount(1) - gcStart[1], GC.CollectionCount(2) - gcStart[2]];
            MotionConfiguration exportedConfiguration = configuration;
            MotionMode exportedMode = exportedConfiguration.Mode;
            long exportedRuntimeRunId = runtimeRunId, exportedStart = start;
            var profile = activeProfile;
            bool cinematic = activeProfile == MotionProfile.Cinematic;
            bool smooth = activeProfile == MotionProfile.SmoothBrake;
            var exportedCz1 = activeCz1;
            bool mr1 = exportedConfiguration.IsDirectReconstruction;
            bool mf1 = exportedConfiguration.IsFiniteCritical && exportedConfiguration.IsEarnedSettle && exportedConfiguration.PeriodMs == 1;
            var segments = profileSegments.Select(p => new
            {
                p.Qpc, Profile = p.Profile.ToString(),
                Algorithm = p.Profile == MotionProfile.SmoothBrake ? p.Smooth.Description :
                    p.Profile.IsLake() ? LakeMotion.Description(p.Profile) : p.Profile == MotionProfile.Cinematic ? CAlgorithm(p.Cz1, p.Cadence) : mr1 ? MotionModes.Mr1Algorithm : mf1 ? "M-F1 / " + exportedMode : exportedMode.ToString(),
                Cz1 = p.Profile == MotionProfile.Cinematic ? p.Cz1 : null,
                Cz1Cadence = p.Profile == MotionProfile.Cinematic ? Cz1Cadences.Label(p.Cadence) : null,
                SmoothBrake = p.Profile == MotionProfile.SmoothBrake ? p.Smooth.Parameters : null,
                PeriodMs = p.Profile == MotionProfile.SmoothBrake ? p.Smooth.PeriodMs :
                    p.Profile.IsLake() ? LakeMotion.PeriodMs : p.Profile == MotionProfile.Cinematic ? Cz1Cadences.PeriodMs(p.Cadence) : exportedConfiguration.PeriodMs,
                CadenceHz = p.Profile == MotionProfile.SmoothBrake ? 1000 / p.Smooth.PeriodMs :
                    p.Profile.IsLake() ? 250 : p.Profile == MotionProfile.Cinematic ? Cz1Cadences.Hz(p.Cadence) : 1000 / Math.Max(1, exportedConfiguration.PeriodMs),
                PlayoutDelayMs = p.Profile != MotionProfile.Normal ? 12 : MotionModes.ReconstructionDelayMs(exportedMode),
                Quantizer = p.Profile != MotionProfile.Normal ? "Java-compatible rounding" : MotionModes.QuantizerName(exportedMode)
            }).ToArray();
            // The initial segment is always present. The last one describes the active profile.
            var active = segments[^1];
            export = Task.Run(() =>
            {
                using var writer = new StreamWriter(Path.Combine(directory, "motion.csv"));
                writer.WriteLine("kind,qpc,referenceQpc,run,session,sequence,androidNs,x,y,a,b,count");
                for (int i = 0; i < length; i++)
                {
                    var e = events[(head + i) % events.Length];
                    writer.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{e.Kind},{e.Qpc},{e.ReferenceQpc},{e.Run},{e.Session},{e.Sequence},{e.AndroidNs},{e.X:R},{e.Y:R},{e.A:R},{e.B:R},{e.Count}"));
                }
                File.WriteAllText(Path.Combine(directory, "metadata.json"), JsonSerializer.Serialize(new
                {
                    Mode = smooth || profile.IsLake() ? active.Algorithm : cinematic ? "C-Z1" : mr1 ? "M-R1" : mf1 ? "M-F1 / " + exportedMode : exportedMode.ToString(), RuntimeRunId = exportedRuntimeRunId,
                    Frequency = Stopwatch.Frequency, StartQpc = exportedStart, EndQpc = end,
                    ActiveProfile = profile.Code(), ProfileSegments = segments,
                    active.Algorithm, active.Cz1, active.Cz1Cadence, active.SmoothBrake, active.Quantizer,
                    Events = length, Overwritten = overwritten, AllocatedBytes = allocated, ProcessCpuMs = cpuMs,
                    active.PeriodMs, active.CadenceHz, active.PlayoutDelayMs,
                    BoxcarWindowMs = MotionModes.BoxcarWindowMs(exportedMode), Pid = Environment.ProcessId,
                    GcCollections = collections, LogicalProcessors = Environment.ProcessorCount,
                    TauMs = smooth ? active.SmoothBrake!.TauMs : profile.IsLake() ? null : cinematic ? exportedCz1.TauMs : mr1 ? (double?)null : exportedConfiguration.FiniteCriticalTauMs,
                    SupportMs = smooth ? 0 : profile.IsLake() ? LakeMotion.SupportMs : cinematic ? 0 : mr1 ? (int?)null : exportedConfiguration.FiniteCriticalSupportMs,
                    KernelNormalization = smooth || cinematic || profile.IsLake() ? 0 : exportedConfiguration.KernelNormalization,
                    Scope = "Managed and native-call boundaries; no VHF submit or hardware timestamp. CPU/allocation are whole-process including instrumentation."
                }, new JsonSerializerOptions { WriteIndented = true }));
            });
        }
    }

    public void Dispose()
    {
        requests.Dispose(); Freeze();
        Task? pending; lock (gate) pending = export;
        pending?.GetAwaiter().GetResult();
    }
}
