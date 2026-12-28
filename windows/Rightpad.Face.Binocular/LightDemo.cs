namespace Rightpad.Face.Binocular;

internal readonly record struct DemoFrame(Light Light, bool Notice, string Description, int Seconds);

// Real inference on program-generated pairs. The timer only revokes state. No queued
// frames and no inference under the cancellation lock. UI never reads model scores.
internal sealed class LightDemo : IDisposable
{
    internal const long Duration = 11_000_000;
    private readonly object gate = new();
    private readonly Lamps latch = new(1);
    private readonly LossNotice notice = new();
    private readonly CpuModel model;
    private readonly float[][] frames;
    private readonly Func<long> clock;
    private readonly System.Threading.Timer? guard;
    private long origin, last, sequence;
    private bool cancelled, disposed, completed;
    internal bool Released => disposed && model.Cleared && frames.All(f => f.AsSpan().IndexOfAnyExcept(0f) < 0);
    internal bool Cancelled { get { lock (gate) return cancelled; } }
    internal bool Completed { get { lock (gate) return completed; } }
    internal Light State { get { lock (gate) return latch.State; } }

    internal LightDemo(string directory, Func<long> clock, bool manual)
    {
        this.clock = clock;
        using (var fixture = new Patterns())
        {
            var scene = Scene.Make(431);
            frames = [fixture.Pair(scene, Lids.Open), fixture.Pair(scene, new(.06, .62)),
                      fixture.Pair(scene, new(.57, .04)), fixture.Pair(scene, Lids.Blink)];
        }
        try { model = CpuModel.Open(directory); }
        catch
        {
            foreach (var image in frames) Array.Clear(image);
            throw;
        }
        try
        {
            _ = model.Predict(frames[0]);
            origin = last = clock();
            if (!manual) guard = new(_ => Watchdog(), null, 20, 20);
        }
        catch { Dispose(); throw; }
    }

    internal void Watchdog()
    {
        lock (gate)
        {
            if (cancelled) return;
            long now = clock();
            if (!EndReached(now)) latch.At(now);
        }
    }

    private bool EndReached(long now)
    {
        if (cancelled) return true;
        bool current = now >= last && now - last < 500_000;
        if (current && now - origin < Duration) return false;
        completed = current;
        Cancel();
        return true;
    }

    internal DemoFrame? Tick()
    {
        long captured, elapsed, number;
        lock (gate)
        {
            if (cancelled) return null;
            captured = clock();
            elapsed = captured - origin;
            if (EndReached(captured)) return null;
            if (sequence > 0 && captured == last) return null;
            last = captured;
            number = ++sequence;
        }

        // The script selects pixels, never a lamp. A gap has no substitute image.
        var (image, description) = elapsed switch
        {
            < 1_200_000 => (0, "自然观看"),
            < 2_900_000 => (2, "轻闭右眼，左眼随之眯起"),
            < 3_900_000 => (0, "双眼放松"),
            < 4_250_000 => (3, "自然眨眼"),
            < 5_100_000 => (0, "双眼放松"),
            < 6_600_000 => (1, "轻闭左眼，右眼随之眯起"),
            < 7_650_000 => (-1, "演示信号中断"),
            < 8_600_000 => (0, "双眼重新放松"),
            < 10_000_000 => (2, "再次轻闭右眼"),
            _ => (0, "双眼放松")
        };
        Evidence evidence;
        try { evidence = image < 0 ? Evidence.Missing : model.Predict(frames[image]).Decide(); }
        catch { Cancel(); throw; }

        lock (gate)
        {
            if (cancelled) return null;
            long now = clock();
            if (EndReached(now)) return null;
            var light = latch.Receive(new(1, number, captured, number, (int)(number % 3)), now, evidence);
            return new(light, notice.Update(light, now), description, (int)Math.Ceiling((Duration - elapsed) / 1e6));
        }
    }

    internal void Cancel()
    {
        lock (gate)
        {
            latch.Stop();
            cancelled = true;
        }
    }

    // The UI thread owns Tick and Dispose. Watchdog may cancel during inference.
    public void Dispose()
    {
        if (disposed) return;
        Cancel();
        guard?.Dispose();
        foreach (var image in frames) Array.Clear(image);
        model.Dispose();
        disposed = true;
    }
}
