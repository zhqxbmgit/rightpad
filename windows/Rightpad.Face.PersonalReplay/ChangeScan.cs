using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// P3n, strictly an offline measurement sidecar. A movement is not an intent.
// No prompt, answer, algorithm vote, session identity or previous block here.
internal readonly record struct Movement(long Start,long Settled,Shape Kind)
{
    internal bool Overlaps(long from,long to)=>Start<to && Settled>=from;
    internal bool Contains(long at)=>at>=Start && at<Settled;
}
internal enum Shape { Single,Brief,Reclosed,Cut,Unsettled,Initial }
internal readonly record struct OpeningEye(double Score,double Band,double Rise,double Drop)
{
    internal bool Reachable=>Score+Rise<=100 && Band-Drop>0;
    internal (double Joint,double Any) Size(EyeData eye)
    {
        double s=(eye.Score!.Value-Score)/Rise,b=(Band-eye.BandPct!.Value)/Drop;
        return (Math.Min(s,b),Math.Max(s,b));
    }
}
internal sealed record Opening(OpeningEye Left,OpeningEye Right,int Count)
{
    // Only calm runs observed within the old three-second preparation interval.
    // Select both eyes together. A single wide frame must not set the reference.
    internal static Opening? Fit(Sample[] frames,long begin)
    {
        var calm=new HashSet<int>();
        int first=0;
        for(int i=0;i<frames.Length;i++)
        {
            var f=frames[i];
            if(f.Received>=begin+T(3000)) break;
            if(i>0 && (f.At-frames[i-1].At>T(65) || f.Seq!=frames[i-1].Seq+1)) first=i;
            if(!PersonalTrial.Complete(f) || f.Left.Score>=60 || f.Right.Score>=60 ||
                f.Left.BandPct<8 || f.Right.BandPct<8) { first=i+1;continue; }
            while(first<i && f.At-frames[first+1].At>=T(100)) first++;
            if(i-first<2 || f.At-frames[first].At<T(100)) continue;
            var run=frames[first..(i+1)];
            bool Steady(Func<Sample,double?> field,double limit)=>run.Max(field)-run.Min(field)<=limit;
            if(!Steady(x=>x.Left.Score,12) || !Steady(x=>x.Right.Score,12) ||
               !Steady(x=>x.Left.BandPct,3) || !Steady(x=>x.Right.BandPct,3)) continue;
            for(int n=first;n<=i;n++) calm.Add(n);
        }
        if(calm.Count<12 || calm.Where(i=>calm.Contains(i-1) && frames[i].At-frames[i-1].At<=T(65))
            .Sum(i=>frames[i].At-frames[i-1].At)<T(250)) return null;
        var open=calm.Select(i=>frames[i]).OrderBy(x=>Math.Max(x.Left.Score!.Value,x.Right.Score!.Value))
            .Take((calm.Count+1)/2).ToArray();
        OpeningEye Eye(Func<Sample,EyeData> pick)
        {
            var scores=PersonalTrial.Level.Fit(open.Select(x=>pick(x).Score!.Value),18);
            var bands=PersonalTrial.Level.Fit(open.Select(x=>pick(x).BandPct!.Value),3);
            return new(scores.Median,bands.Median,scores.Scale,bands.Scale);
        }
        var result=new Opening(Eye(f=>f.Left),Eye(f=>f.Right),open.Length);
        return result.Left.Reachable && result.Right.Reachable?result:null;
    }
}

// Independent evidence inside unrecovered spans. These runs never create pairs.
internal readonly record struct Narrowing(long First,long Last);
internal sealed record ChangeScan(Opening? Rest,Movement[] Spans,Narrowing[] Evidence)
{
    internal static ChangeScan Measure(Sample[] frames,long begin)
    {
        var rest=Opening.Fit(frames,begin);
        if(rest==null) return new(null,[],[]);
        var scan=new Tracker(rest,begin+T(3000));
        foreach(var f in frames)
            if(f.At>=begin+T(3000)) scan.Step(f);
        return scan.Finish();
    }

    // The first crossing is recorded as it happens. Only the description
    // (complete, repeated, brief or interrupted) can change on later frames.
    private sealed class Tracker(Opening rest,long gate)
    {
        private readonly List<Movement> closed=[];
        private readonly List<Narrowing> evidence=[];
        private long? start=gate,quiet,high;
        private Shape kind=Shape.Initial;
        private Sample? prior;
        private bool sustained;
        private double peak,valley;
        private int falling,rising;

        private void EndRun()
        {
            if(high is {} first && prior is {} last && last.At-first>=T(25))
                evidence.Add(new(first,last.At));
            high=null;
        }

        internal void Step(Sample f)
        {
            bool broken=prior is {} p && (f.At-p.At>T(65) || f.Seq!=p.Seq+1);
            long since=prior?.At+1??gate;
            if(broken || !PersonalTrial.Complete(f))
            {
                EndRun();
                start??=broken?since:f.At;
                kind=Shape.Cut;
                quiet=null;
                if(!PersonalTrial.Complete(f)) { prior=f;return; }
            }
            var a=rest.Left.Size(f.Left);
            var b=rest.Right.Size(f.Right);
            double joint=Math.Max(a.Joint,b.Joint);
            if(joint>=1) high??=f.At;
            else EndRun();
            prior=f;
            bool calm=Math.Max(a.Any,b.Any)<=.65;
            if(start==null)
            {
                if(joint<1) return;
                kind=Shape.Single;
                start=f.At;
                sustained=false;
                peak=valley=0;
                falling=rising=0;
            }
            if(kind is Shape.Single or Shape.Reclosed)
            {
                if(high is {} first && f.At-first>=T(25)) sustained=true;
                // Do not silently merge two pronounced contractions when a dip
                // lacks a full recovery. A single noisy frame cannot form a valley.
                if(falling>=2 && joint>=Math.Max(1,valley+.65))
                {
                    if(++rising>=2) kind=Shape.Reclosed;
                }
                else
                {
                    rising=0;
                    if(joint<=peak*.5)
                    {
                        valley=falling++==0?joint:Math.Min(valley,joint);
                    }
                    else if(falling<2) falling=0;
                }
                peak=Math.Max(peak,joint);
            }
            if(!calm) { quiet=null;return; }
            quiet??=f.At;
            if(f.At-quiet.Value<T(80)) return;
            closed.Add(new(start.Value,f.At,kind==Shape.Single && !sustained?Shape.Brief:kind));
            start=quiet=null;
        }

        internal ChangeScan Finish()
        {
            EndRun();
            if(start.HasValue) closed.Add(new(start.Value,long.MaxValue,
                kind==Shape.Single?Shape.Unsettled:kind));
            return new(rest,closed.ToArray(),evidence.ToArray());
        }
    }
}
