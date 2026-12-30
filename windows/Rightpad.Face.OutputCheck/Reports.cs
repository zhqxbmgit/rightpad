using System.Diagnostics;
using Rightpad.Face.EyeActions;

namespace Rightpad.Face.Output;

internal sealed record Route(FaceBinding Key, TriggerMode Mode, int TapMs)
{
    internal bool Valid => Key.Valid && Enum.IsDefined(Mode) && TapMs is >= 1 and <= 200;
    internal static Route? From(Binding binding) =>
        binding is { Enabled:true, Key:{} key } ? new(key, binding.Mode, binding.TapMs) : null;
}

internal sealed record Routes(Route? Left, Route? Right, int MouseSeconds)
{
    internal bool Valid => MouseSeconds is >= 1 and <= 120 && Left?.Valid != false &&
        Right?.Valid != false && (Left == null || Left.Key != Right?.Key);
    internal Route? this[int eye] => eye == 0 ? Left : Right;
}

internal readonly record struct Held(long Id, long Since)
{
    internal static Held From(Owner? o) => o is {} h ? new(h.Id, h.Since) : default;
}

internal sealed record Report(long Run, long Revision, long At, long Arrival, long Until,
    Routes Routes, Held Left, Held Right, bool Armed, Routes? Preview = null)
{
    internal Held this[int eye] => eye == 0 ? Left : Right;
    internal bool Barrier => Arrival == 0;
    internal static long Micros() => (long)((Int128)Stopwatch.GetTimestamp() * 1_000_000 / Stopwatch.Frequency);
}

internal sealed record Packet(Guid Connection, long Sequence, Report State);

// One writer task drains a small FIFO. A fence invalidates unsent work.
// Never collapse a press into a later renewal. Overflow poisons the
// connection rather than dropping one of a down/up pair.
internal sealed class Outbox
{
    private readonly object gate = new();
    private readonly Queue<Report> pending = new();
    private readonly SemaphoreSlim ready = new(0, 1);
    private bool closed, overflow;

    internal void Offer(Report value)
    {
        lock (gate)
        {
            if (closed) return;
            if (value.Barrier) pending.Clear();
            if (pending.Count == 32)
            {
                overflow = closed = true;
                pending.Clear();
            }
            else pending.Enqueue(value);
            if (ready.CurrentCount == 0) ready.Release();
        }
    }

    internal void Complete()
    {
        lock (gate) { closed = true; if (ready.CurrentCount == 0) ready.Release(); }
    }

    internal bool Take(out Report? report)
    {
        lock (gate)
        {
            if (overflow) throw new InvalidDataException("Action queue overflow");
            return pending.TryDequeue(out report);
        }
    }

    internal async Task<Report?> ReadAsync(CancellationToken stop)
    {
        while (true)
        {
            lock (gate)
            {
                if (Take(out var result)) return result;
                if (closed) return null;
            }
            await ready.WaitAsync(stop).ConfigureAwait(false);
        }
    }
}
