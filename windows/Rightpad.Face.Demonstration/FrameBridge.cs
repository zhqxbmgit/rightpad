using System.Diagnostics;
using System.Runtime.InteropServices;
using Rightpad.Face.Binocular;
using Rightpad.Face.Camera;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.Natural;

namespace Rightpad.Face.Demonstration;

internal delegate void Observation(Ticket key, Location site, ReadOnlySpan<float> pair);

// Producer attaches provenance before publishing. The consumer holds exactly
// one slot through round-trip and crop. Intermediate publications are skipped.
internal sealed class FrameBridge : IDisposable
{
    internal const int Reduced = 1920 * 1080 * 4;
    private readonly byte[] reduced = new byte[Reduced];
    private readonly VideoRotation rotation = new(1920, 1080);
    private readonly float[] pair = new float[EyeCrop.Pair];
    private readonly object gate = new();
    private readonly (Ticket Key, long Ticks, bool Fresh, long Breaks)[] ring = new (Ticket, long, bool, long)[3];
    private StreamMode? format;
    private long lastPublished, lastTicks, sourceClock = -1, breaks, lastBreaks, previousStamp = -1;
    private bool disposed;
    internal UhdSlots Slots { get; }
    internal bool Empty => reduced.AsSpan().IndexOfAnyExcept((byte)0) < 0 &&
                           pair.AsSpan().IndexOfAnyExcept(0f) < 0;
    private readonly Guide? guide;
    internal FrameBridge(Guide? guide = null)
    {
        this.guide = guide;
        // This observer never requests the separate exposure measurements.
        Slots = new UhdSlots(telemetry: Register, trace: new JointTrace(_ => { }));
    }

    private void Register(int slot, long number, long at, long source, byte[] packet, byte[]? poll,
        ReadOnlySpan<byte> raw)
    {
        long us = Time.Us(at);
        var info = Readings.Unpack(new(60, number, us), packet);
        var mode = info.Mode;
        lock (gate)
        {
            if (disposed || slot is < 0 or > 2 || raw.Length != EyeCrop.Bytes || number != lastPublished + 1 ||
                at <= lastTicks || at > Stopwatch.GetTimestamp() || source != (info.SourceTicks ?? -1) ||
                source >= 0 && source < sourceClock || format.HasValue && format != mode ||
                mode.Width != 3840 || mode.Height != 2160 ||
                !Is60(mode.Numerator, mode.Denominator) || poll != null || info.Metadata != default)
                throw new InvalidDataException("Source or format");
            bool fresh = source >= 0 && source > sourceClock;
            if (!fresh) breaks++;
            if (source >= 0) sourceClock = source;
            format = mode;
            lastTicks = at;
            lastPublished = number;
            ring[slot] = (new(1, number, us, source, slot), at, fresh, breaks);
        }
    }

    private static bool Is60(uint n, uint d)
    {
        long nominal = 60L * d;
        return d > 0 && n <= int.MaxValue && d <= int.MaxValue &&
            (n == nominal || n * 1001L == nominal * 1000 || n * 1000L == nominal * 999);
    }

    internal Ticket Held(ReadOnlySpan<byte> raw, long at, out bool fresh)
    {
        long number = Slots.HeldNumber(at, raw);
        int slot = Slots.HeldSlot(number, at, raw);
        lock (gate)
        {
            var row = ring[slot];
            if (disposed || row.Key.Capture != number || row.Ticks != at || row.Key.Slot != slot)
                throw new InvalidDataException("Wrong source slot");
            fresh = row.Fresh && row.Breaks == lastBreaks;
            lastBreaks = row.Breaks;
            ring[slot] = default;
            return row.Key;
        }
    }

    // Same four-pixel reduction as TailResolution. Swap B and R in the same
    // pass so the worker can wrap SRGBA without unpacking 2M pixels in NumPy.
    internal static void Reduce(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        if (source.Length != EyeCrop.Bytes || destination.Length != Reduced)
            throw new InvalidDataException("Wrong resolution");
        var s = MemoryMarshal.Cast<byte, uint>(source);
        var d = MemoryMarshal.Cast<byte, uint>(destination);
        const uint m = 0xff00ff;
        for (int y = 0; y < 1080; y++)
        for (int i = y * 1920, end = i + 1920, p = y * 7680; i < end; i++, p += 2)
        {
            uint a = s[p], b = s[p+1], c = s[p+3840], e = s[p+3841];
            uint rb = ((a&m) + (b&m) + (c&m) + (e&m) + 0x20002) >> 2;
            uint g = ((a&0xff00) + (b&0xff00) + (c&0xff00) + (e&0xff00) + 0x200) >> 2;
            d[i] = 0xff000000 | System.Numerics.BitOperations.RotateRight(rb&m,16) | (g&0xff00);
        }
    }

    internal async Task<bool> Take(Locator locator, Observation receive, CancellationToken stop,
        Action? afterSendForFixture = null)
    {
        if (!Slots.Take(out var raw, out long at)) return false;
        try
        {
            var key = Held(raw.Span, at, out bool fresh);
            if (stop.IsCancellationRequested) return true;
            long stamp = key.ArrivalUs / 1000;
            if (!fresh || !key.Current(Time.Now) || stamp <= previousStamp)
            {
                receive(key, default, default);
                return true;
            }
            Reduce(raw.Span, reduced);
            var upright = rotation.Apply(reduced, EyeCrop.Angle);
            if (stop.IsCancellationRequested) return true;
            if (!key.Current(Time.Now))
            {
                receive(key, default, default);
                return true;
            }
            previousStamp = stamp;
            var pending = locator.Ask(key, at, upright);
            afterSendForFixture?.Invoke();
            Mesh mesh = await pending;
            if (stop.IsCancellationRequested) return true;
            int slot = Slots.HeldSlot(key.Capture, at, raw.Span);
            if (slot != key.Slot) throw new InvalidDataException("Wrong slot after location");
            var result = mesh.Eyes;
            bool valid = guide != null
                ? guide.Crop(new HeldFrame(key, raw.Span, false), mesh, pair, out result)
                : EyeCrop.TryPair(new HeldFrame(key, raw.Span, false), result, Time.Now, pair);
            valid &= key.Current(Time.Now);
            if (!stop.IsCancellationRequested) receive(key, result, valid ? pair : default);
            return true;
        }
        finally
        {
            Array.Clear(pair);
            rotation.Clear();
            Array.Clear(reduced);
            Slots.Release(at);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        rotation.Clear();
        Array.Clear(reduced);
        Array.Clear(pair);
        Array.Clear(ring);
        Slots.Dispose();
    }
}
