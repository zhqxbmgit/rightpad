global using System.IO;
global using Guide = Rightpad.Face.PersonalFit.LiveSource;
using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

// Exactly 24 disjoint prompt windows. Nothing from a later prompt can
// contribute to the preceding clip. Rejected clips are erased as a unit.
internal sealed class Recorder(long begin) : IDisposable
{
    internal const long Span=Prompt.SpanMs*1000L, Duration=24*Span;
    internal static readonly Prompt[] Plan=Prompt.Plan();
    private readonly GuideClip[] clips=Plan.Select(q=>new GuideClip(q,begin+q.Group*Span)).ToArray();
    private readonly long start=begin;
    private readonly long[] observed=new long[24];
    private bool closed;
    internal bool Empty=>closed && clips.All(c=>c.Empty);
    internal void Add(Ticket key,long now,ReadOnlySpan<float> x)
    {
        if(closed || key.ArrivalUs<=start || key.ArrivalUs>=start+Duration)return;
        int g=(int)((key.ArrivalUs-start)/Span);
        if(key.ArrivalUs==start+g*Span)return;
        observed[g]=now;
        clips[g].Add(key,now,x);
    }
    internal Examples Seal()
    {
        if(closed)throw new InvalidOperationException();
        var result=new Examples();
        try
        {
            foreach(var q in Plan)
            {
                long end=start+(q.Group+1)*Span;
                clips[q.Group].Complete(Math.Max(end,observed[q.Group]),q.Check,result.Add);
            }
            return result;
        }
        catch{result.Dispose();throw;}
        finally{Dispose();}
    }
    public void Dispose()
    {
        foreach(var clip in clips)clip.Dispose();
        closed=true;
    }
}

internal sealed class Examples : IDisposable
{
    internal sealed record Sample(long Time,float[] Pair);
    internal readonly List<Sample>[] Groups=Enumerable.Range(0,24).Select(_=>new List<Sample>()).ToArray();
    internal bool Empty=>Groups.All(x=>x.Count==0);
    internal int FitCount=>Groups.Take(16).Count(x=>x.Count>0);
    internal int CheckCount=>Groups.Skip(16).Count(x=>x.Count>0);
    internal void Add(Prompt q,long time,ReadOnlySpan<float> pixels)
    {
        if(q!=Recorder.Plan[q.Group] || q.Check!=(q.Group>=16) || !Contract.ValidImage(pixels))
            throw new InvalidDataException("Partition");
        Groups[q.Group].Add(new(time,pixels.ToArray()));
    }
    public void Dispose()
    {
        foreach(var group in Groups)
        {
            foreach(var row in group)Array.Clear(row.Pair);
            group.Clear();
        }
    }
}
