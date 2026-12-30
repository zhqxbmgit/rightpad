using Rightpad.Face.Manager;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal enum LinkState { Waiting, Ready, Expired, Rejected, Closed, OutputUnknown }

// Each endpoint belongs to one receiver run and one connection. Only the
// fixture can construct its three outputs. No pipe IO or UI callback under gate.
internal sealed class FaceEndpoint : IDisposable
{
    private readonly object gate = new();
    private readonly SimulatedDesk desk;
    private readonly Func<long> clock;
    private readonly DeadlineWake? alarm;
    private readonly int keyboardGeneration;
    private readonly Guid connection;
    private readonly Active?[] active = new Active?[2];
    private sealed record Active(ModeKey Key, long Id, long End);
    private long run, revision, sequence, lastAt, arrival, until, highest, lastClock;
    private bool disposed;
    private volatile bool retiring;
    private LinkState state;
    private Routes? routes;
    private Report? last;
    private bool armed;
    private long submitted;
    internal LinkState State { get { lock (gate) return state; } }
    internal long Submitted { get { lock (gate) return submitted; } }
    internal Routes? Current { get { lock (gate) return state is LinkState.Ready or LinkState.Expired ? routes : null; } }
    internal Routes? Preview { get { lock (gate) return state == LinkState.Ready ? last?.Preview : null; } }

    internal FaceEndpoint(SimulatedDesk desk, Guid connection, Func<long>? artificial = null)
    {
        this.desk = desk;
        this.connection = connection != Guid.Empty ? connection : throw new ArgumentException(nameof(connection));
        keyboardGeneration = desk.Mode.KeyboardGeneration;
        desk.Acquire();
        clock = artificial ?? Report.Micros;
        if (artificial == null) alarm = new DeadlineWake(_ => Tick());
    }

    private bool Terminal => state is LinkState.Closed or LinkState.Rejected or LinkState.OutputUnknown;
    private bool CurrentTime()
    {
        long now = clock();
        return !retiring && state == LinkState.Ready && now >= lastClock && now < until &&
            !active.Any(x => x != null && now >= x.End);
    }

    private void Write(ModeKey key, bool down)
    {
        bool ok = key.Kind switch
        {
            ModeBindingKind.Keyboard => desk.Mode.SetFaceKeyboard(key, down, keyboardGeneration, CurrentTime),
            ModeBindingKind.Mouse => desk.Buttons.SetFace(key.Mouse, down, CurrentTime),
            _ => throw new InvalidDataException()
        };
        if (!ok) throw new IOException("Unavailable or expired output");
        if (down) submitted = clock();
    }

    private void Pad()
    {
        var combined = XboxGamepadState.Neutral;
        foreach (var x in active)
            if (x?.Key.Kind == ModeBindingKind.Gamepad)
                combined = GamepadStateMerger.Merge(combined, x.Key.Gamepad);
        desk.Pad(GamepadSource.Facial, combined, guard: combined == default ? null : CurrentTime);
        if (combined != default) submitted = clock();
    }

    // Pessimistic ownership also covers a write that took effect before throwing.
    // Only retry removal of this source. Never clear global contributors.
    private bool Stop(LinkState reason, bool uncertainPad = false)
    {
        if (state != LinkState.OutputUnknown) state = reason;
        until = 0;
        foreach (var x in active)
        {
            if (x == null) continue;
            if (x.Key.Kind == ModeBindingKind.Gamepad) { uncertainPad = true; continue; }
            try { Write(x.Key, false); }
            catch
            {
                state = LinkState.OutputUnknown;
                if (reason != LinkState.OutputUnknown)
                    try { Write(x.Key, false); } catch { /* Latched. No further retry. */ }
            }
        }
        Array.Clear(active);
        if (uncertainPad)
        {
            try { Pad(); }
            catch
            {
                state = LinkState.OutputUnknown;
                if (reason != LinkState.OutputUnknown)
                    try { Pad(); } catch { /* Latched. */ }
            }
        }
        return false;
    }

    private void Schedule()
    {
        if (alarm == null || until == 0 || Terminal) return;
        long deadline = until;
        foreach (var x in active) if (x != null) deadline = Math.Min(deadline, x.End);
        alarm.Arm(TimeSpan.FromTicks(10 * Math.Max(1, deadline - clock())));
    }

    private bool Settle(long now)
    {
        if (now <= 0 || now < lastClock || now > long.MaxValue - 121_000_000)
            return Stop(LinkState.Rejected);
        lastClock = now;
        if (until == 0) return true;
        if (now >= until) return Stop(LinkState.Expired);
        bool pad = false;
        for (int i = 0; i < 2; i++)
        {
            if (active[i] is not {} x || now < x.End) continue;
            if (routes![i]!.Mode != TriggerMode.Tap) return Stop(LinkState.Expired);
            if (x.Key.Kind == ModeBindingKind.Gamepad) pad = true;
            else Write(x.Key, false);
            active[i] = null;
        }
        if (pad) { padDirty = true; Pad(); padDirty = false; }
        return true;
    }

    internal void Tick()
    {
        lock (gate)
        {
            if (Terminal) return;
            try { Settle(clock()); Schedule(); }
            catch { Stop(LinkState.OutputUnknown, padDirty); }
        }
    }

    private bool padDirty;
    private bool ValidOwners(Report next, long now)
    {
        long high = highest;
        for (int i = 0; i < 2; i++)
        {
            var h = next[i];
            if (h == default) continue;
            if (routes![i] == null || h.Id <= 0 || h.Since <= 0 || h.Since > next.At ||
                h.Id == next[1-i].Id) return false;
            if (last?[i] == h) continue;
            if (h.Id <= highest || h.Since < next.Arrival || now - h.Since >= Ticket.Deadline ||
                next.Arrival <= arrival || active[i] != null) return false;
            high = Math.Max(high, h.Id);
        }
        highest = high;
        return true;
    }

    private void Apply(Report next)
    {
        // End old holds before starting new ones. The sender's TapEnd is
        // informational. Tap timing belongs solely to the receiving clock.
        for (int i = 0; i < 2; i++)
        {
            if (active[i] is not {} x || next[i].Id == x.Id || routes![i]!.Mode == TriggerMode.Tap) continue;
            if (x.Key.Kind == ModeBindingKind.Gamepad) padDirty = true;
            else Write(x.Key, false);
            active[i] = null;
        }
        for (int i = 0; i < 2; i++)
        {
            var h = next[i];
            if (h.Id == 0 || last?[i] == h) continue; // never replay an elapsed tap on renewal
            var key = KeyMap.Get(routes![i]!.Key);
            long end = key.Kind == ModeBindingKind.Mouse && key.Mouse is ModeMouseButton.Left or ModeMouseButton.Right
                ? h.Since + routes.MouseSeconds * 1_000_000L : long.MaxValue;
            active[i] = new(key, h.Id, end);
            if (key.Kind == ModeBindingKind.Gamepad) padDirty = true;
            else Write(key, true);
        }
        if (padDirty) { Pad(); padDirty = false; }
        for (int i = 0; i < 2; i++)
            if (active[i] is {} x && routes![i] is { Mode: TriggerMode.Tap } rule &&
                last?[i] != next[i] && next[i].Id == x.Id)
                active[i] = x with { End = Math.Min(x.End, submitted + 1000L * rule.TapMs) };
    }

    internal bool Receive(Packet packet)
    {
        lock (gate)
        {
            if (Terminal || retiring) return false;
            // A retired pipe cannot revoke ownership on a new connection.
            if (packet.Connection != connection) return false;
            try
            {
                long now = clock();
                Settle(now);
                if (Terminal) return false;
                var r = packet.State;
                if (packet.Sequence != ++sequence || r == null || r.Run <= 0 || run != 0 && r.Run != run ||
                    r.Revision <= 0 || r.Revision < revision || r.At < lastAt || r.At <= 0 || r.At > now ||
                    r.Routes?.Valid != true || r.Preview != null && (!r.Barrier || r.Armed || !r.Preview.Valid))
                    return Stop(LinkState.Rejected);
                lastAt = r.At;
                if (r.Barrier)
                {
                    if (r.Left != default || r.Right != default || r.Until != 0 ||
                        r.Revision == revision && (armed || r.Armed || r.Routes != routes))
                        return Stop(LinkState.Rejected);
                    Stop(LinkState.Ready);
                    if (Terminal) return false;
                    run = r.Run;
                    revision = r.Revision;
                    routes = r.Routes;
                    armed = r.Armed;
                    arrival = r.At;
                    last = r;
                    return true;
                }
                if (state == LinkState.Expired && r.Revision == revision) return false;
                if (state != LinkState.Ready || !armed || !r.Armed || r.Revision != revision || r.Routes != routes ||
                    r.Arrival <= 0 || r.Arrival > r.At || r.Arrival < arrival ||
                    r.Until <= now || r.Until - r.Arrival > Ticket.Deadline ||
                    (r.Arrival == arrival && (r.Until > until || last!.Barrier)) ||
                    !ValidOwners(r, now)) return Stop(LinkState.Rejected);
                until = r.Until;
                arrival = r.Arrival;
                Apply(r);
                last = r;
                if (!Settle(clock())) return false;
                Schedule();
                return true;
            }
            catch { return Stop(LinkState.OutputUnknown, padDirty); }
        }
    }

    public void Dispose()
    {
        // A press waiting for a shared device gate must see retirement before
        // the disposer can enter this endpoint's own serialized section.
        retiring = true;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            if (!Terminal) Stop(LinkState.Closed);
            alarm?.Dispose();
            desk.Retire(state == LinkState.OutputUnknown);
        }
    }
}
