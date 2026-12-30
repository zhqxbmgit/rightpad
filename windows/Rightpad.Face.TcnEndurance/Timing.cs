using Rightpad.Face.Demonstration;
using Rightpad.Face.EyeActions;

namespace Rightpad.Face.LoadStudy;

// Intervals on the same performance counter. The previous frame's age and
// the next frame's source interval overlap. Never add them together.
internal readonly record struct WorkTime(long Arrival,long Published,long Taken,long Start,
    long Reduced,long Rotated,long LocateStart,long LocateEnd,long Reply,long Cropped,
    long Done,long Predict,long Gc)
{
    internal long Age => Done-Arrival;
    internal void Measure(Times[] counts)
    {
        ReadOnlySpan<long> values=[Published-Arrival,Taken-Published,Start-Taken,
            Reduced-Start,Rotated-Reduced,LocateStart-Rotated,LocateEnd-LocateStart,
            Reply-LocateEnd,Cropped-Reply,Predict,Done-Cropped-Predict,Age];
        for(int i=0;i<values.Length;i++) counts[i].Add(values[i]);
    }
    internal string Pack()=>string.Join(',',Published-Arrival,Taken-Published,Start-Taken,
        Reduced-Start,Rotated-Reduced,LocateStart-Rotated,LocateEnd-LocateStart,Reply-LocateEnd,
        Cropped-Reply,Predict,Done-Cropped-Predict);
}

internal readonly record struct DeadlinePair(WorkTime Before,WorkTime Next,Cause Cause)
{
    internal long Span=>Next.Done-Before.Arrival;
    internal string Pack()=>$"reason={Cause} span={Span} source={Next.Arrival-Before.Arrival} "+
        $"age={Next.Age} between={Next.Taken-Before.Done} gc={Next.Gc-Before.Gc} "+
        $"prev={Before.Pack()} next={Next.Pack()}";
}

// A partial measurement can never pass as a full result. Durations
// only, no frame identifiers, locations, images or absolute times.
internal sealed record Cutoff(string Kind,long Elapsed,long Valid,long Gap)
{
    internal string Summary(DeadlinePair? edge)
    {
        var why=edge?.Cause switch {
            Cause.Expired=>"Expired", Cause.Missing or Cause.TargetLost=>"Target",
            Cause.InvalidFrame=>"Invalid", _=>"Unknown" };
        string details=edge is { } x
            ? $" source={x.Next.Arrival-x.Before.Arrival} prev={x.Before.Pack()} next={x.Next.Pack()}"
            : "";
        return $"INTERRUPTED kind={Kind} ms={Elapsed/1000} valid={Valid} gapUs={Gap} lastLoss={why}"+details;
    }
}

internal sealed class Timing
{
    private WorkTime prior;
    private bool armed;
    internal DeadlinePair? LastLoss {get;private set;}
    private readonly Times[] costs=Enumerable.Range(0,15).Select(_=>new Times()).ToArray();
    private DeadlinePair worst;
    private int near;
    private void MeasurePair(DeadlinePair pair)
    {
        if(pair.Span>=85_000) near++;
        if(pair.Span>worst.Span) worst=pair;
        costs[12].Add(pair.Next.Taken-pair.Before.Done);
        costs[13].Add(pair.Next.Arrival-pair.Before.Arrival);
        costs[14].Add(pair.Span);
    }
    // Only accepted frames in the actual measurement window contribute to
    // these counters. Failed handoffs have a separate, bounded time record.
    private long from=long.MaxValue;
    private bool measuredBefore;
    internal void Begin(Slice range)=>Volatile.Write(ref from,range.From);
    internal string Summary()
    {
        static long Us(double? ms)=>(long)Math.Round((ms??0)*1000);
        static string Pack(Times t)=>t.Summary() is { } d
            ? $"{Us(d.MeanMs)},{Us(d.P95Ms)},{Us(d.P99Ms)},{Us(d.MaxMs)}" : "0,0,0,0";
        string peak=costs[14].Count==0 ? "none" :
            $"{worst.Next.Arrival-worst.Before.Arrival},{worst.Before.Pack()},{worst.Next.Pack()}";
        return $" timings={costs[0].Count},{costs[14].Count},{near}/"+string.Join('/',costs.Select(Pack))+
            $" peak={peak}";
    }
#if TCN_GAME_FIXTURE
    private int losses;
    private readonly List<DeadlinePair> examples=[];
    internal void Print()
    {
        Console.WriteLine($"DEADLINES losses={losses} near85={near} unit=us");
        Console.WriteLine("ORDER publish,queue,dispatch,reduce,rotate,locateIn,detect,locateOut,crop,predict,submit");
        foreach(var example in examples) Console.WriteLine("EDGE "+example.Pack());
        if(worst.Span>0) Console.WriteLine("WORST "+worst.Pack());
        string[] keys=["publish","queue","dispatch","reduce","rotate","locateIn","detect","locateOut",
            "crop","predict","submit","age","between","source","span"];
        for(int i=0;i<keys.Length;i++)
            if(costs[i].Summary() is { } d)
                Console.WriteLine($"COST {keys[i]} n={d.N} mean={d.MeanMs:F3} med={d.MedianMs:F3} p95={d.P95Ms:F3} p99={d.P99Ms:F3} max={d.MaxMs:F3} ms");
    }
#endif

    // Single consumer. No images, positions, absolute timestamps or network
    // predictions leave the process. One adjacent pair survives an interruption.
    internal void Record(WorkTime sample,bool accepted,View view)
    {
        if(armed)
        {
            var pair=new DeadlinePair(prior,sample,view.NeedConfirmation ? view.Reason : Cause.None);
            if(view.NeedConfirmation) LastLoss=pair;
#if TCN_GAME_FIXTURE
            if(view.NeedConfirmation) losses++;
            if((view.NeedConfirmation || pair.Span>=85_000 && examples.Count<8) && examples.Count<48)
                examples.Add(pair);
#endif
        }
        bool measured=accepted && sample.Arrival>=Volatile.Read(ref from);
        if(measured)
        {
            sample.Measure(costs);
            if(measuredBefore && armed) MeasurePair(new(prior,sample,Cause.None));
        }
        measuredBefore=measured;
        armed=(accepted || view.Target!=0) && !view.NeedConfirmation;
        prior=sample;
    }
}
