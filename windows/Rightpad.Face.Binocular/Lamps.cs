namespace Rightpad.Face.Binocular;

internal readonly record struct Light(Intent Side, bool Missing = false);

// One serial consumer per run. A stale result cannot re-arm the latch.
// No contribution to any operating-system or game input.
internal sealed class Lamps(long run)
{
    private Ticket last;
    private long clock;
    private long capture, arrival, source = -1;
    private int rests;
    private bool stopped;
    internal Light State { get; private set; }
    internal int Starts { get; private set; }

    private Light Cancel(bool missing)
    {
        rests = 0;
        return State = new(Intent.None, missing);
    }

    internal Light At(long now)
    {
        if (stopped) return State;
        if (now < clock) return Stop();
        clock = now;
        if (last.Capture != 0 && !last.Current(now)) return Cancel(true);
        return State;
    }

    internal Light Receive(Ticket key, long now, Evidence next)
    {
        At(now);
        if (stopped || key.Run != run) return State;
        bool fresh = key.Capture > capture && key.ArrivalUs > arrival && key.Source > source;
        capture = Math.Max(capture, key.Capture);
        source = Math.Max(source, key.Source);
        if (key.ArrivalUs <= now) arrival = Math.Max(arrival, key.ArrivalUs);
        if (!fresh || !key.Current(now))
            return Cancel(true);
        last = key;
        if (next == Evidence.Rest)
        {
            rests = Math.Min(rests + 1, 2);
            return State = new(Intent.None);
        }
        if (next is not (Evidence.Left or Evidence.Right)) return Cancel(next == Evidence.Missing);
        Intent side = next == Evidence.Left ? Intent.Left : Intent.Right;
        if (State.Side == side) return State;
        if (State.Side != Intent.None || rests < 2) return Cancel(false);
        rests = 0;
        Starts++;
        return State = new(side);
    }

    internal Light Stop()
    {
        stopped = true;
        return Cancel(false);
    }
}

internal sealed class LossNotice
{
    private bool missing;
    private long since;
    internal bool Shown { get; private set; }

    // Entirely downstream of the lamps. A short loss never rearranges the page.
    internal bool Update(Light light, long now)
    {
        if (missing != light.Missing) { missing = light.Missing; since = now; }
        if (missing && now - since >= 500_000) Shown = true;
        if (!missing && (light.Side != Intent.None || now - since >= 250_000)) Shown = false;
        return Shown;
    }
}
