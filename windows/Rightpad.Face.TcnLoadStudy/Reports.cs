using Rightpad.Face.EyeActions;

namespace Rightpad.Face.LoadStudy;

// A press may straddle the warm-up boundary. Report measured starts separately
// and reconcile all owners over the full session, through final release.
internal sealed record ActionsByEye(int Lights,int Taps,int Holds,int Locks,int Unlocks,
    int Releases,int Missed,int Extra,int Protected,int Delayed,double LongestMs)
{
    internal static ActionsByEye Of(SideTotals t) => new(t.Lights,t.Taps,t.Holds,t.Locks,t.Unlocks,
        t.Released,t.Missed,t.Extra,t.Skipped,t.Delayed,t.Longest/1000d);
}

internal sealed record ActionReport(int MeasuredFrames,int LeftLights,int RightLights,int LeftTaps,
    int RightTaps,int Losses,int WarmFrames,ActionsByEye SessionLeft,ActionsByEye SessionRight,
    bool Matched,bool Cleared)
{
    internal static ActionReport From(OnsetStream stream)
    {
        var all = stream.Totals;
        var warm = stream.Warm ?? throw new InvalidDataException("No measurement");
        return new(all.Frames-warm.Frames,all.L.Lights-warm.L.Lights,all.R.Lights-warm.R.Lights,
            all.L.Taps-warm.L.Taps,all.R.Taps-warm.R.Taps,all.Lost-warm.Lost,warm.Frames,
            ActionsByEye.Of(all.L),ActionsByEye.Of(all.R),
            all.Complete && all.L.Missed+all.R.Missed+all.L.Extra+all.R.Extra==0,stream.Clean);
    }
}

internal sealed record Cost(double LogicalCores,double PrivatePeakMiB,double PrivateEndMiB,
    double WorkingSetPeakSumMiB,int HandlesPeak,double? DedicatedPeakMiB)
{
    internal static Cost Delta(ResourcesReport off,ResourcesReport on) =>
        new(on.AverageLogicalCores-off.AverageLogicalCores,on.PrivatePeakMiB-off.PrivatePeakMiB,
            on.PrivateEndMiB-off.PrivateEndMiB,on.WorkingSetPeakSumMiB-off.WorkingSetPeakSumMiB,
            on.HandlesPeak-off.HandlesPeak,on.DedicatedPeakMiB-off.DedicatedPeakMiB);
}

internal sealed record ProcessPoint(double AtSeconds,int HostHandles,int LocatorHandles,
    double HostPrivateMiB,double LocatorPrivateMiB)
{
    internal static ProcessPoint From(long start,Sample p) => new((p.At-start)/1e6,p.Host.Handles,
        p.Locator.Handles,p.Host.Private/1048576d,p.Locator.Private/1048576d);
}

internal sealed record SegmentReport(int StartSeconds,int Seconds,long Processed,long Fresh,long Stale,
    double EffectiveHz,double? FreshP95Ms);
internal sealed record LongReport(SegmentReport[] Periods,Flow Flow,ResourcesReport Resources,
    ActionReport Actions,string Review);

// Bounded counters and histograms only. No per-frame arrays or eye data retained.
// All six bins use the acquisition clock, including late results at a boundary.
internal sealed class Endurance
{
    internal const int Seconds = 30*60, Part = Seconds/6;
    private readonly Slice slice;
    private readonly Metrics stats;
    private readonly long[] processed = new long[6], stale = new long[6];
    private readonly Times[] ages = Enumerable.Range(0,6).Select(_=>new Times()).ToArray();

    internal Endurance(Slice window)
    {
        if (window.Duration != Seconds*1_000_000L || window.Mode != Mode.On)
            throw new ArgumentException("Duration");
        slice = window;
        stats = new(window);
    }

    internal void Record(Ticket key,long now,bool valid)
    {
        if (key.ArrivalUs < slice.From) return;
        stats.Taken(key);
        stats.Done(key,now,valid);
        if (now >= slice.Until) return;
        int index = (int)((key.ArrivalUs-slice.From)/(Part*1_000_000L));
        processed[index]++;
        if (!key.Current(now)) stale[index]++;
        else if (valid) ages[index].Add(now-key.ArrivalUs);
    }

    internal static string Review(SegmentReport[] parts,ResourcesReport data,Flow flow,ActionReport actions)
    {
        if (parts.Length!=6 || parts.Any(p=>p.Fresh<Part) || flow.MaxGapMs>=Round.NoFrame/1000 ||
            data.Samples!=Seconds+1 || Math.Abs(data.SpanSeconds-Seconds)>.2 ||
            data.Progress.Length!=30 || flow.Fresh!=actions.MeasuredFrames) return "Coverage";
        if (!actions.Cleared || !actions.Matched) return "Actions";
        if (data.SecondHalfDeltaMiB>=64 || data.HandlesEnd-data.HandlesStart>=100 ||
            parts[5].Processed<.8*parts[0].Processed || parts[5].Fresh<.8*parts[0].Fresh) return "Review";
        return "Complete";
    }

    internal LongReport Seal(Round owner,long scheduled,long published,long lastNumber,
        ResourcesReport data,OnsetStream source)
    {
        Require(owner.Usable && owner.Window == slice && source.Clean,"Incomplete duration or cleanup");
        var flow = stats.Seal(scheduled,published,lastNumber);
        var parts = Enumerable.Range(0,6).Select(i=>new SegmentReport(i*Part,Part,processed[i],
            ages[i].Count,stale[i],ages[i].Count/(double)Part,ages[i].Summary()?.P95Ms)).ToArray();
        Require(parts.Sum(p=>p.Processed)==flow.Processed && parts.Sum(p=>p.Fresh)==flow.Fresh &&
            parts.Sum(p=>p.Stale)==flow.Stale,"Period ledger");
        var actions = ActionReport.From(source);
        return new(parts,flow,data,actions,Review(parts,data,flow,actions));
    }
}
