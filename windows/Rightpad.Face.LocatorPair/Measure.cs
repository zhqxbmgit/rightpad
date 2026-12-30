using System.Text.Json;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LocatorPair;

// Cues mark what was displayed. No scores, blink detector or success labels.
internal sealed class Schedule
{
    internal static readonly int[] DurationMs=[10000,3500,1500,3500,1500,3500,1500,3500,1500];
    internal static readonly string[] Cue=["自然眨眼","左眼","放松","右眼","放松","左眼","放松","右眼","放松"];
    private readonly long[] start=new long[DurationMs.Length+1];
    internal int Index {get;private set;}=-1;
    internal const int Total=30000;

    // Measured at the UI transition. An old exposure completing during the
    // next cue still belongs to its actual acquisition interval.
    internal void Advance(long now)
    {
        lock(start)
        {
            if(Index<0 || Index<DurationMs.Length && now-start[Index]>=DurationMs[Index]*1000L)
                start[++Index]=now;
        }
    }
    internal int At(long stamp)
    {
        lock(start)
        {
            for(int i=Index;i>=0;i--)
                if(stamp>=start[i])return i==DurationMs.Length?-1:i;
            return -1;
        }
    }
    internal int Remaining(long now)=>Index<0?0:Index>=DurationMs.Length?0:
        Math.Max(0,DurationMs[Index]-(int)((now-start[Index])/1000));
    internal int Elapsed(long now)=>Index<0?0:Index>=DurationMs.Length?Total:
        DurationMs.Take(Index+1).Sum()-Remaining(now);
}

internal sealed class Mode
{
    private int ok,empty,two,bad,jump,outages;
    private long firstMissing,longest,lastUs,work;
    private Location? prior;
    internal int Good=>ok;
    internal int Missing=>empty;
    internal int Gaps=>outages;
    internal int Multiple=>two;
    private static bool Displaced(Location x,Location y)
    {
        static double D(Pixel a,Pixel b)=>double.Hypot(a.X-b.X,a.Y-b.Y);
        double a=D(x.Right.A,x.Left.B),b=D(y.Right.A,y.Left.B),unit=Math.Min(a,b);
        return unit<40 || unit<.85*Math.Max(a,b) ||
            Math.Max(D(x.Right.A,y.Right.A),D(x.Left.B,y.Left.B))>.20*unit;
    }
    internal void Add(Located value)
    {
        long now=value.Eyes.Key.ArrivalUs;
        if(now<=lastUs || value.Us<0)throw new InvalidDataException("order");
        lastUs=now;
        work+=value.Us;
        if(value.Eyes.BothReliable)
        {
            ok++;
            if(prior is {} p && now-p.Key.ArrivalUs<Ticket.Deadline && Displaced(value.Eyes,p))jump++;
            prior=value.Eyes;
            if(firstMissing!=0)longest=Math.Max(longest,now-firstMissing);
            firstMissing=0;
        }
        else
        {
            if(value.Count==0)empty++;
            else if(value.Count==2)two++;
            else bad++;
            if(firstMissing==0){firstMissing=now;outages++;}
            prior=null;
        }
    }
    internal void Clear()=>prior=null;
    internal int Count=>ok+empty+two+bad;
    internal object Stats()=>new {ok,empty,two,bad,outages,jump,
        maxGapMs=Math.Max(longest,firstMissing==0?0:lastUs-firstMissing)/1000,
        meanUs=work/Math.Max(1,Count)};
}

internal sealed class Block
{
    internal readonly Mode One=new(),Two=new();
    internal int N=>One.Count;
    private int both,only1,only2,neither,emptyBoth,late,intervals;
    private long first,last,maxInterval;
    internal void Add(Both value,bool delayed)
    {
        var a=value.Single;var b=value.Double;
        if(a.Eyes.Key!=b.Eyes.Key || a.Count>1 || b.Count>2)throw new InvalidDataException("pair");
        long time=a.Eyes.Key.ArrivalUs;
        if(last==0)first=time;
        else
        {
            maxInterval=Math.Max(maxInterval,time-last);
            if(time-last>=Ticket.Deadline)intervals++;
        }
        last=time;
        if(delayed)late++;
        One.Add(a); Two.Add(b);
        if(a.Eyes.BothReliable && b.Eyes.BothReliable)both++;
        else if(a.Eyes.BothReliable)only1++;
        else if(b.Eyes.BothReliable)only2++;
        else neither++;
        if(a.Count==0 && b.Count==0)emptyBoth++;
    }
    internal object Stats(int id)
    {
        if(One.Count!=Two.Count || both+only1+only2+neither!=N || both+only1!=One.Good ||
            both+only2!=Two.Good || emptyBoth>neither || One.Multiple!=0)
            throw new InvalidDataException("totals");
        return new {id,n=N,both,only1,only2,neither,emptyBoth,late,intervals,
            spanMs=(last-first)/1000,maxIntervalMs=maxInterval/1000,one=One.Stats(),two=Two.Stats()};
    }
    internal string Compare()
    {
        if(N==0)return "没有可比较的画面";
        if(One.Good==0 && Two.Good==0)return "两种设置都没有有效定位";
        if(only1==only2)return only1==0?"两种设置的有效帧完全一致":"两种设置的有效帧数相同";
        return (only1>only2?"单人":"双人")+"设置多定位到 "+Math.Abs(only1-only2)+" 帧";
    }
}

internal sealed class Measure
{
    internal readonly Block All=new();
    internal readonly Block[] Parts=Schedule.Cue.Select(_=>new Block()).ToArray();
    internal int Skipped,SourceGaps,Before,Background;
    internal void Add(int cue,Both result,bool delayed)
    {
        if(cue<0){Before++;return;}
        All.Add(result,delayed);
        Parts[cue].Add(result,delayed);
    }
    internal void Clear()
    {
        foreach(var b in Parts.Append(All)){b.One.Clear();b.Two.Clear();}
    }
    internal string Report(string end)
    {
        if(All.N!=Parts.Sum(x=>x.N))throw new InvalidDataException("cue sum");
        return JsonSerializer.Serialize(new {end,skipped=Skipped,sourceGaps=SourceGaps,warmup=Before,
            backgroundMs=Background,total=All.Stats(-1),parts=Parts.Select((x,i)=>x.Stats(i)).ToArray()});
    }
}
