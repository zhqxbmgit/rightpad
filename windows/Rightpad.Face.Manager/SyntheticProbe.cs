using System.Diagnostics;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Manager;

// This capability never grants target confirmation or produces face signals.
public enum SyntheticCase
{
    Image, Video, Video60, Pressure, InvalidModel, WrongPixels, WrongProof, WrongTime, Stall, Abort, StopBusy, Recovery
}

internal readonly record struct Sample(long Number, double CaptureMs, double OutboundMs, double PrepareMs,
    double InferenceMs, double ReturnMs, double TotalMs);

public sealed class SyntheticProbe
{
    private int used;
    private Packet pending, current;
    private long dispatched, expectedVideo, entered, started;
    private readonly List<Sample> samples = [];

    internal SyntheticCase Case { get; }
    internal ObservationCase? Observation { get; }
    internal string Work { get; }
    internal long Capability => Observation switch
    {
        ObservationCase.Constructed => 6,
        null => Case == SyntheticCase.Image ? 2 : 3,
        _ => 5
    };
    internal IReadOnlyList<Sample> Samples => samples;
    internal int Limit => Case switch
    {
        SyntheticCase.Image or SyntheticCase.Video => 160,
        SyntheticCase.Video60 => 610,
        SyntheticCase.Pressure => 32,
        SyntheticCase.Recovery => 30,
        _ => 64
    };

    public SyntheticProbe(SyntheticCase scenario, string work)
    {
        if (!Enum.IsDefined(scenario) || !Path.IsPathFullyQualified(work) || !Directory.Exists(work))
            throw new ArgumentException("Invalid synthetic test case");
        Case = scenario;
        Work = work;
    }

    internal SyntheticProbe(ObservationCase scenario, string work)
        : this(SyntheticCase.Video,work)
    {
        if (!Enum.IsDefined(scenario)) throw new ArgumentOutOfRangeException(nameof(scenario));
        Observation = scenario;
    }

    internal void Bind()
    {
        if (Interlocked.Exchange(ref used, 1) != 0) throw new InvalidOperationException("Probe already used");
    }

    internal void Offer(Packet frame) => pending = frame;

    internal void Dispatch(Inference job, long taken, long at)
    {
        if (current != default || pending.Sequence != job.Frame.Number || pending.At != taken ||
            pending.Generation != job.Frame.Version.Capture)
            throw new InvalidDataException("Synthetic frame not retained");
        current = pending;
        pending = default;
        dispatched = at;
        expectedVideo = Case == SyntheticCase.Image ? -1 : job.VideoMilliseconds;
        entered = started = 0;
    }

    internal void Verify(Packet p)
    {
        if (current == default || p.Sequence != current.Sequence || p.Generation != current.Generation)
            throw new InvalidDataException("Unsolicited frame proof");
        if (p.Kind == Kind.Timing && entered == 0 && p.At >= dispatched && p.Value == expectedVideo)
            entered = p.At;
        else if (p.Kind == Kind.Proof && entered != 0 && started == 0 && p.At >= entered && p.Value == current.Value)
            started = p.At;
        else throw new InvalidDataException("Frame time or pixel checksum mismatch");
    }

    internal void ValidateCompletion(Packet p)
    {
        if (started == 0 || p.At < started || p.Value != current.At || p.Sequence != current.Sequence ||
            p.Generation != current.Generation) throw new InvalidDataException("Incomplete model response");
    }

    internal void Record(Packet p, long received, TimeSpan now, StreamClock clock)
    {
        if (Observation != null)
        {
            // Continuous observation never accumulates per-frame history.
            current = default;
            return;
        }
        if (!clock.TryElapsed(current.At, clock.Frequency, out var taken) || samples.Count >= Limit)
            throw new InvalidDataException("Synthetic timing overflow");
        static double Ms(long a, long b) => Stopwatch.GetElapsedTime(a, b).TotalMilliseconds;
        samples.Add(new(p.Sequence, taken.TotalMilliseconds, Ms(dispatched, entered), Ms(entered, started),
            Ms(started, p.At), Ms(p.At, received), (now - taken).TotalMilliseconds));
        current = default;
    }
}
