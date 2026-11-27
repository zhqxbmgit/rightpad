using System.Diagnostics;
using System.IO;

namespace Rightpad.Receiver;

internal sealed class LibVirtualHidMouseOutput : IMouseOutput
{
    // Button timer and receiving loop share one native mouse. Serialize state and disposal.
    private readonly object gate = new();
    private readonly IVirtualHidMouse native;
    private readonly FlightRecorder? recorder;
    private readonly HitchTraceRecorder? hitchTrace;
    private readonly long runtimeRun;
    private MouseOutputStats stats;
    private bool disposed;
    // Per-button device state, not a merged source state: every button that may
    // still be down after an ambiguous submission is released on Dispose.
    private int held;
    public string BackendName => "libvirtualhid";
    public string ButtonSupport => native.ButtonSupport;
    public string DeviceIdentity { get; }
    public MouseOutputStats Stats { get { lock (gate) return stats; } }

    public LibVirtualHidMouseOutput(FlightRecorder? recorder = null, MotionTrace? motionTrace = null,
        HitchTraceRecorder? hitchTrace = null, long runtimeRun = 0)
        : this(new NativeVirtualHidMouse(motionTrace), recorder, hitchTrace, runtimeRun) { }
    internal LibVirtualHidMouseOutput(IVirtualHidMouse native, FlightRecorder? recorder = null,
        HitchTraceRecorder? hitchTrace = null, long runtimeRun = 0)
    {
        this.native = native;
        this.recorder = recorder;
        this.hitchTrace = hitchTrace;
        this.runtimeRun = runtimeRun;
        DeviceIdentity = native.DeviceIdentity;
    }

    public void Move(int dx, int dy)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (dx == 0 && dy == 0) return;
            stats = stats with { RelativeDx = stats.RelativeDx + dx, RelativeDy = stats.RelativeDy + dy,
                AbsDx = stats.AbsDx + Math.Abs((long)dx), AbsDy = stats.AbsDy + Math.Abs((long)dy) };
            long submitAt = hitchTrace is null ? 0 : Stopwatch.GetTimestamp();
            bool success = false;
            try
            {
                try { native.Move(dx, dy); success = true; }
                finally
                {
                    hitchTrace?.Write(new(HitchKind.NativeSubmit, submitAt, End: Stopwatch.GetTimestamp(),
                        RuntimeRun: runtimeRun, Dx: dx, Dy: dy, Status: success ? HitchStatus.Success : HitchStatus.Failure));
                }
            }
            catch (Exception e) { stats = stats with { MoveFailures = stats.MoveFailures + 1 }; Failed("move", e); throw; }
            stats = stats with { MoveSuccesses = stats.MoveSuccesses + 1 };
            Succeeded();
        }
    }
    public void LeftDown() => Button(ModeMouseButton.Left, true);
    public void LeftUp() => Button(ModeMouseButton.Left, false);
    public void SetButton(ModeMouseButton button, bool down) => Button(button, down);
    private void Button(ModeMouseButton button, bool down)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            int bit = 1 << (int)button;
            if (down) held |= bit; // Ambiguous submission still requires a cleanup UP.
            try { native.SetButton(button, down); }
            catch (Exception e) { stats = stats with { ButtonFailures = stats.ButtonFailures + 1 }; Failed("button", e); throw; }
            if (!down) held &= ~bit; // A failed release keeps the bit so Dispose retries it.
            bool left = button == ModeMouseButton.Left;
            stats = (down, left) switch
            {
                (true, true) => stats with { LeftDownSuccesses = stats.LeftDownSuccesses + 1 },
                (false, true) => stats with { LeftUpSuccesses = stats.LeftUpSuccesses + 1 },
                _ => stats
            };
            Succeeded();
        }
    }
    private void Succeeded() => stats = stats with { Successes = stats.Successes + 1, LastSuccessAtTicks = Stopwatch.GetTimestamp() };
    private void Failed(string kind, Exception error)
    {
        stats = stats with { Failures = stats.Failures + 1, LastFailureAtTicks = Stopwatch.GetTimestamp() };
        recorder?.Event("mouse_output_failure", ("mouseBackend", BackendName), ("kind", kind), ("error", error.Message));
    }
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            Exception? failure = null;
            foreach (var button in Enum.GetValues<ModeMouseButton>())
            {
                if ((held & (1 << (int)button)) == 0) continue;
                try { SetButton(button, false); }
                catch (Exception e) { failure ??= e; }
            }
            try { native.Dispose(); } catch (Exception e) { Failed("destroy", e); failure ??= e; }
            finally { disposed = true; }
            if (failure is not null) throw new IOException("libvirtualhid cleanup failed: " + failure.Message, failure);
        }
    }
}

// Fake implementations never load the DLL or inject operating-system input.
internal interface IVirtualHidMouse : IDisposable
{
    string DeviceIdentity { get; }
    string ButtonSupport { get; }
    void Move(int dx, int dy);
    void SetButton(ModeMouseButton button, bool down);
}
