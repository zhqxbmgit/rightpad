using Rightpad.Face.Binocular;
using static Rightpad.Face.Binocular.Intent;

namespace Rightpad.Face.PersonalFit;

// Trigger frames of all three lanes are always the second fresh, firm frame
// in a run. Gains and losses therefore compare the same side on the same run.
internal sealed class ComparisonLane
{
    internal readonly LampStats Counts=new();
    internal readonly int[] Added=new int[2],Lost=new int[2],Recovered=new int[8];
    internal int Starts=>Counts.Left+Counts.Right;
    internal int Consecutive=>Counts.Quick.Sum(q=>q[3]);
    internal int Close=>Counts.Quick.Sum(q=>q[4]);

    internal void Observe(Ticket key,long now,Scores s,Evidence e,Intent lamp,int total,
        LampStats baseline,bool oldStart)
    {
        bool start=total!=Starts;
        Counts.Observe(key,now,s,e,new(lamp),total);
        if(start==oldStart) return;
        int i=e==Evidence.Left?0:1;
        if(start)
        {
            Added[i]++;
            Recovered[(int)baseline.Context]++;
        }
        else Lost[i]++;
    }

    internal bool Check(long duration,LampStats baseline,int actual)
    {
        Counts.Seal(duration,actual);
        if(!Counts.Valid || Added.Sum()!=Recovered.Sum() ||
            !Counts.Strong.SequenceEqual(baseline.Strong)) return false;
        for(int i=0;i<2;i++) if(Counts.Lit[i]!=baseline.Lit[i]+Added[i]-Lost[i]) return false;
        return true;
    }

    // starts, refresh sightings, gains, losses, four types of paired hit,
    // close doubles and baseline gate associated with each gained start.
    internal string Totals()=>string.Join(",",Counts.Lit.Concat(Counts.Seen).Concat(Added).Concat(Lost)
        .Concat(Counts.Quick.Select(q=>q[3])).Append(Close).Concat(Recovered));
}

internal sealed class SameView
{
    internal readonly NaturalReference Reference=new();
    internal readonly ComparisonLane Adapt=new(), Full=new();
    internal readonly Recovery Motion=new();
    private Signals adjusted=new();
    private Ticket prior;
    private int samples,candidates,adapted,extraRest,completed;
    private bool finished;
    internal bool Valid { get; private set; }
    internal bool Empty=>Reference.Empty && prior==default && Motion.Light==None && adjusted.State.Side==None;

    internal void Confirm()
    {
        Reference.Freeze();
        samples=Reference.Frames;
        candidates=Reference.Candidates;
        adapted=Reference.Adapted?1:0;
        // The preview seeds neither a light nor an armed state.
    }

    internal void Lost(bool expired)
    {
        if(finished) return;
        prior=default;
        Motion.Break();
        // Reset the latch, never the count of starts already observed.
        completed+=adjusted.Starts;
        adjusted.Stop();
        adjusted=new();
        Adapt.Counts.Lost(expired);
        Full.Counts.Lost(expired);
    }

    internal void Observe(Ticket key,long now,Scores s,Evidence e,LampStats baseline,bool oldStart)
    {
        if(finished || !Reference.Frozen) return;
        if(prior!=default && !prior.Current(now)) Motion.Break();
        prior=key;
        bool near=Reference.Near(s,e);
        if(near) extraRest++;
        var lit=adjusted.Receive(key,now,near?Evidence.Rest:e);
        Motion.Next(key.ArrivalUs,s,e,near,Reference);
        Adapt.Observe(key,now,s,e,lit.Side,completed+adjusted.Starts,baseline,oldStart);
        Full.Observe(key,now,s,e,Motion.Light,Motion.Starts,baseline,oldStart);
    }

    internal Light Visible(Light source)=>source.Missing?new(None,true):new(Motion.Light);

    internal void Present(Light source)
    {
        if(finished || source.Missing) return;
        Adapt.Counts.Presented(adjusted.State.Side);
        Full.Counts.Presented(Motion.Light);
    }

    internal void Seal(long us,LampStats baseline)
    {
        if(finished) return;
        Valid=baseline.Valid && Adapt.Check(us,baseline,completed+adjusted.Starts) &&
            Full.Check(us,baseline,Motion.Starts) && Motion.Denied.Sum()+Motion.Starts==baseline.Strong.Sum();
        Clear();
    }

    internal void Clear()
    {
        finished=true;
        Reference.Clear();
        Motion.Break();
        adjusted.Stop();
        prior=default;
    }

    internal string Note(LampStats original)
    {
        if(adapted==0) return "本次自然睁眼参考不足，未放宽睁眼判定。";
        if(Full.Close>original.Quick.Sum(q=>q[4])) return "恢复版有额外的紧邻亮灯，请留意是否重复。";
        if(Full.Lost.Sum()>0) return "恢复版有原版亮起、这次未亮的片段。";
        if(Full.Added.Sum()==0) return "恢复版没有多亮，保留本次统计。";
        return "恢复版有额外亮灯，请按真实手感判断。";
    }

    internal string Totals()
    {
        if(!Valid) throw new InvalidOperationException("Unsealed comparison");
        return $" adapt={samples},{candidates},{adapted},{extraRest},{Motion.Returned},{Motion.Relative},{Motion.Extended}"+
            $" E={Adapt.Totals()} F={Full.Totals()} denied={string.Join(",",Motion.Denied)}";
    }
}
