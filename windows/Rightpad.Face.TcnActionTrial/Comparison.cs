namespace Rightpad.Face.EyeActions;

internal sealed partial class Actions
{
    internal long OnsetTime => since;
    internal bool WaitingForDelay => pending;
}

internal struct SideTotals
{
    internal int Lights, Instant, Delayed, Disabled, Overlap, Interrupted, Missed, Extra;
    internal int Taps, Holds, Locks, Unlocks, Released;
    internal long Longest;
    internal readonly int Presses => Taps + Holds + Locks;
    internal readonly int Applied => Presses + Unlocks;
    internal readonly int Skipped => Disabled + Overlap + Interrupted;
    internal readonly bool Complete => Presses == Released && Unlocks <= Locks &&
        Instant + Delayed + Missed + Skipped == Lights && Instant + Delayed + Extra == Applied;
    internal readonly string Pack() => string.Join(',', Lights, Instant, Delayed, Disabled, Overlap,
        Interrupted, Missed, Extra, Taps, Holds, Locks, Unlocks, Released, Longest / 1000);
}

internal readonly record struct Totals(SideTotals L, SideTotals R, int Frames, int Lost, int Pauses, bool Balanced)
{
    internal bool Complete => Balanced && Frames > 0 && L.Complete && R.Complete && L.Lights + R.Lights <= Frames;
    internal string Message => L.Missed + R.Missed + L.Extra + R.Extra != 0 ? "发现亮灯与动作差异，已分别统计" :
        L.Skipped + R.Skipped > 0 ? $"其余均对应，按设置或保护跳过 {L.Skipped + R.Skipped} 次" :
        L.Lights + R.Lights == 0 ? "本轮没有检测到有效亮灯" :
        L.Delayed + R.Delayed > 0 ? "亮灯与动作逐次对应，含设置的延时" : "亮灯与动作逐次在同一帧对应";
    internal string Report(long elapsed) => $"RESULT {elapsed / 1000},{Frames},{Lost},{Pauses} {L.Pack()} {R.Pack()}";
}

// Observe accepted changes under the session lock, including independent timer releases.
// In the unchanged Cycle a transition from dark to lit is exactly one Start.
// No second network or parallel classifier. A toggle unlock counts as an action,
// a timer release or emergency cleanup does not.
internal sealed partial class Session
{
    private readonly SideTotals[] totals = new SideTotals[2];
    private readonly long[] owners = new long[2], until = new long[2];
    private long seen, observedCapture;
    private int frames, lost, pauses;
    private Intent lamp, waiting;
    private VersionTag observedVersion;
    private bool balanced = true;

    internal (View State, long Barrier) ForCapture()
    {
        lock (sync) return (Read(), barrier);
    }

    internal Totals Summary()
    {
        lock (sync) return new(totals[0], totals[1], frames, lost, pauses,
            balanced && seen == actions.Count && owners[0] == 0 && owners[1] == 0 && waiting == None);
    }

    partial void ObserveTransition()
    {
        bool fence = version != observedVersion;
        if (fence)
        {
            observedVersion = version;
            if (reason is Cause.Expired or Cause.InvalidFrame or Cause.Missing or Cause.TargetLost) lost++;
            if (reason is Cause.FocusLost or Cause.Paused) pauses++;
            Array.Clear(until);
        }
        if (lastCapture != observedCapture)
        {
            observedCapture = lastCapture;
            if (!fence && phase == Phase.Running && target != 0) frames++;
        }

        var current = actions.Light;
        bool start = current != None && current != lamp;
        if (lamp != current && waiting != None)
        {
            totals[waiting == Left ? 0 : 1].Interrupted++;
            waiting = None;
        }
        lamp = current;
        if (start) totals[current == Left ? 0 : 1].Lights++;
        bool matched = false;
        while (seen < actions.Count)
        {
            if (actions.Recent(++seen) is not { } e) { balanced = false; continue; }
            int i = e.Eye == Left ? 0 : 1;
            ref var c = ref totals[i];
            if (e.Down)
            {
                balanced &= owners[i] == 0 && e.Key == plan[e.Eye].Key && e.Version == version;
                owners[i] = e.Holder;
                switch (plan[e.Eye].Mode)
                {
                    case Tap: c.Taps++; until[i] = e.At + plan[e.Eye].TapMs * 1000L; break;
                    case Hold: c.Holds++; break;
                    case Toggle: c.Locks++; break;
                }
            }
            else
            {
                balanced &= owners[i] == e.Holder && e.Holder > 0 && e.At >= e.Since;
                owners[i] = 0;
                c.Released++;
                c.Longest = Math.Max(c.Longest, e.At - e.Since);
                if (e.Cause != Cause.Unlock) continue;
                c.Unlocks++;
            }
            if (matched || current != e.Eye || !start && waiting != current) c.Extra++;
            else
            {
                matched = true;
                if (start) c.Instant++; else c.Delayed++;
                waiting = None;
            }
        }
        if (!start || matched) return;
        int index = current == Left ? 0 : 1;
        if (!plan[current].Enabled) totals[index].Disabled++;
        else if (actions.OnsetTime < until[index]) totals[index].Overlap++;
        else if (actions.WaitingForDelay && plan[current].DelayMs > 0) waiting = current;
        else totals[index].Missed++;
    }
}
