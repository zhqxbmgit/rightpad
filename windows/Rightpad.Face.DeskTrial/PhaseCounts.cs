namespace Rightpad.Face.EyeActions;

// One increment per prediction that actually reached the existing action
// cycle. No image, score, per-frame trace or reconstruction of user gestures.
internal sealed partial class Actions
{
    private readonly int[] phases = new int[8];
    private readonly int[] maximum = new int[3];
    private int length;
    private Tcn.Phase priorPhase;
    private long priorArrival;
    private VersionTag priorVersion;

    private void CountPhase(VersionTag version, Ticket key, Tcn.Phase phase)
    {
#if DESK_CHECK
        Panel.PathCheck?.Decided.Add(phase);
#endif
        phases[(int)phase]++;
        length = priorVersion == version && priorPhase == phase &&
            key.ArrivalUs - priorArrival < Ticket.Deadline ? length + 1 : 1;
        if (phase is Tcn.Phase.Rest or Tcn.Phase.Left or Tcn.Phase.Right)
            maximum[(int)phase] = Math.Max(maximum[(int)phase],length);
        priorVersion = version;
        priorPhase = phase;
        priorArrival = key.ArrivalUs;
    }

    internal PhaseCounts ReadCounts() => new([..phases],[..maximum],[..cycle.Denied],cycle.ByRest,cycle.ByReturn);
}

internal sealed partial class Session
{
    internal PhaseCounts Counts()
    {
        lock (sync) return actions.ReadCounts();
    }
}

internal sealed record PhaseCounts(int[] Frames, int[] Longest, int[] Denied, int ByRest, int ByReturn)
{
    internal bool Matches(Totals total) => Frames.Sum() == total.Frames &&
        ByRest + ByReturn == total.L.Lights + total.R.Lights;
    internal string Report() => string.Join(',', Frames.Concat(Longest).Concat(Denied).Append(ByRest).Append(ByReturn));
    internal string NoLight => (Frames[1] + Frames[2], Denied.Sum(), Longest[0]) switch
    {
        (0,_,_) => "有有效画面，模型未判出单眼闭合。",
        (_,>0,_) => "模型判出单眼闭合，触发保护未放行。",
        (_,_,<2) => "模型收到闭合信号，尚未确认放松。",
        _ => "出现过单眼闭合信号，未形成有效亮灯。"
    };
}
