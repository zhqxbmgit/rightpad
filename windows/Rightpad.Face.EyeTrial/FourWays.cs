namespace Rightpad.Face.EyeActions;

// Only post-classification decisions. No model, image, output or prompt input.
internal enum Block { NoSide, Single, NotReady, OneRest, Veto, Slow, Conflict, Rearm }
internal readonly record struct Verdict(Intent Light,Intent Start,Block Why);

internal sealed class TrialRule(bool oneRest,bool allowGap)
{
    private int rests;
    private long lastRest,first;
    private Intent pending,lit;
    private bool bridged;
    private Block unarmed=Block.NotReady;
    private bool Ready=>rests>=(oneRest?1:2);

    private Verdict Clear(Block why)
    {
        rests=0;
        lastRest=first=0;
        pending=lit=None;
        bridged=false;
        unarmed=why;
        return new(None,None,why);
    }

    internal void Reset()=>Clear(Block.NotReady);

    // The session has already checked target, version, freshness and ordering.
    // A is audited against the unmodified Signals instance driving the tap.
    internal Verdict Next(long at,Evidence e)
    {
        if(e==Evidence.Rest) {
            rests=Math.Min(2,rests+1);
            lastRest=at;
            pending=lit=None;
            bridged=false;
            return default;
        }
        if(e==Evidence.Veto || e==Evidence.Missing) return Clear(Block.Veto);
        if(e==Evidence.Reject) {
            if(lit!=None) return Clear(Block.Rearm);
            if(!Ready) return Clear(rests==1?Block.OneRest:unarmed);
            if(at-lastRest>200_000) return Clear(Block.Slow);
            if(allowGap && pending!=None && !bridged && at-first<80_000) bridged=true;
            else {pending=None;bridged=false;}
            return default;
        }
        Intent side=e==Evidence.Left?Left:Right;
        if(lit==side) return new(side,None,Block.Rearm);
        if(lit!=None) return Clear(Block.Conflict);
        if(!Ready) return Clear(rests==1?Block.OneRest:unarmed);
        if(bridged && at-first>80_000) {pending=None;bridged=false;}
        if(pending!=None && pending!=side) return Clear(Block.Conflict);
        if(pending==None) {
            if(at-lastRest>250_000) return Clear(Block.Slow);
            pending=side;
            first=at;
            return new(None,None,Block.Single);
        }
        Clear(Block.Rearm);
        lit=side;
        return new(side,side,Block.Single);
    }
}

internal enum Cue { Rest, LeftEye, RightEye, Blink, Watch, Done }
internal readonly record struct GuideStep(Cue Cue,int Number,int Remaining);

// A run is a contiguous evidence segment, not an intended gesture. A prompted
// miss is counted separately, once, even when a gesture produces many runs.
internal sealed class WayTotals(string name,bool oneRest,bool allowGap)
{
    internal readonly string Name=name;
    private readonly TrialRule rule=new(oneRest,allowGap);
    internal readonly int[] Starts=new int[2],Hits=new int[2];
    internal readonly int[][] Denied=[new int[8],new int[8]],Miss=[new int[8],new int[8]];
    internal int Blink,Quiet,Wrong,Repeat;
    internal int Risk=>Blink+Quiet+Wrong+Repeat;
    internal int Success=>Hits[0]+Hits[1];
    private Intent run;
    private bool fired;
    private Block reason,miss;
    private int inTarget,other;

    private void FinishRun()
    {
        if(run!=None && !fired) Denied[run==Left?0:1][(int)reason]++;
        run=None;
        fired=false;
    }

    internal void Break()
    {
        FinishRun();
        rule.Reset();
        ClearCue();
    }

    internal void ClearCue() { inTarget=other=0;miss=Block.NoSide; }

    internal Verdict Sample(long at,Evidence evidence,Cue cue)
    {
        Intent side=evidence switch {Evidence.Left=>Left,Evidence.Right=>Right,_=>None};
        var result=rule.Next(at,evidence);
        if(side!=run) {
            FinishRun();
            run=side;
            reason=result.Why;
        }
        if(result.Start!=None) {
            fired=true;
            Starts[result.Start==Left?0:1]++;
        }
        // The cue is used exclusively below this point, after the decision.
        if(cue==Cue.Rest) {
            if(result.Start!=None) Quiet++;
        } else if(cue!=Cue.Done) {
            var wanted=cue switch {Cue.LeftEye=>Left,Cue.RightEye=>Right,_=>None};
            if(wanted!=None && side==wanted) {
                // Prefer an actual gate over an isolated tentative sample.
                if(fired && result.Start==None) miss=Block.Rearm;
                else if(miss==Block.NoSide || reason!=Block.Single) miss=reason;
            }
            if(result.Start!=None) {
                if(result.Start==wanted) inTarget++;
                else other++;
            }
        }
        return result;
    }

    internal void Commit(Cue cue)
    {
        if(cue==Cue.Blink) Blink+=other;
        else if(cue==Cue.Watch) Quiet+=other;
        else {
            int side=cue==Cue.LeftEye?0:1;
            Wrong+=other;
            if(inTarget>0) {Hits[side]++;Repeat+=inTarget-1;}
            else Miss[side][(int)miss]++;
        }
        ClearCue();
    }

    internal bool Valid(int[] cues,int[] runs)
    {
        for(int i=0;i<2;i++)
            if(Hits[i]+Miss[i].Sum()!=cues[i] || Starts[i]+Denied[i].Sum()!=runs[i]) return false;
        return Success+Risk<=Starts.Sum();
    }

    internal string Numbers()=>string.Join(",",new[]{Starts[0],Starts[1],Hits[0],Hits[1],Blink,Quiet,Wrong,Repeat}
        .Concat(Denied[0]).Concat(Denied[1]).Concat(Miss[0]).Concat(Miss[1]));
}

internal sealed class FourWays
{
    internal static readonly Cue[] Order=[Cue.Watch,Cue.LeftEye,Cue.RightEye,Cue.Blink,
        Cue.RightEye,Cue.LeftEye,Cue.Blink,Cue.LeftEye,Cue.RightEye,Cue.Watch,
        Cue.RightEye,Cue.LeftEye,Cue.Blink];
    internal const long Prepare=2_500_000, Respond=2_250_000, Relax=1_200_000;
    internal readonly WayTotals[] Ways=[new("A",false,false),new("B",true,false),
        new("C",false,true),new("D",true,true)];
    internal readonly int[] Completed=new int[4],Runs=new int[2];
    internal int Interrupted {get;private set;}
    internal int Different {get;private set;}
    internal int Pick {get;private set;}
    internal bool Finished {get;private set;}
    private Intent last;
    private int index,samples;
    private long began,restSince;
    private bool closing;
    private Cue displayed=Cue.Rest;
    private int Remaining(long now,long length,long from)=>(int)Math.Max(0,(length+from-now+999_999)/1_000_000);

    // UI owns the visible prompt clock. Never catch up by skipping a cue.
    internal GuideStep Advance(long now)
    {
        if(Finished || displayed==Cue.Done) return new(Cue.Done,index,0);
        if(closing) return new(Cue.Rest,index+1,Remaining(now,Relax,restSince));
        if(began==0) began=now;
        if(displayed==Cue.Rest) {
            long length=index==0 || restSince==0?Prepare:Relax;
            if(now-began<length) return new(Cue.Rest,index,Remaining(now,length,began));
            if(index==Order.Length) return new(displayed=Cue.Done,index,0);
            displayed=Order[index];
            began=now;
            restSince=0;
            samples=0;
        }
        if(now-began>=Respond) {
            // Retain the old label until the last in-flight frame is accounted for.
            restSince=now;
            closing=true;
            return new(Cue.Rest,index+1,Remaining(now,Relax,now));
        }
        return new(displayed,index+1,Remaining(now,Respond,began));
    }

    private void CompleteCue()
    {
        if(samples>=4) {
            Completed[(int)displayed-1]++;
            foreach(var way in Ways) way.Commit(displayed);
        } else {
            Interrupted++;
            foreach(var way in Ways) way.ClearCue();
        }
        index++;
        displayed=Cue.Rest;
        began=restSince;
        closing=false;
    }

    internal void Sample(Ticket key,Evidence e,Intent light,Intent press)
    {
        if(Finished || displayed==Cue.Done) return;
        if(closing && key.ArrivalUs>=restSince) CompleteCue();
        Cue mark=key.ArrivalUs>=began?displayed:Cue.Rest;
        if(mark!=Cue.Rest) samples++;
        Intent side=e switch {Evidence.Left=>Left,Evidence.Right=>Right,_=>None};
        if(side!=None && side!=last) Runs[side==Left?0:1]++;
        last=side;
        foreach(var way in Ways) {
            var v=way.Sample(key.ArrivalUs,e,mark);
            if(way==Ways[0] && (v.Light!=light || v.Start!=press)) Different++;
        }
    }

    internal void Break()
    {
        if(Finished || displayed==Cue.Done) return;
        if(displayed!=Cue.Rest) {Interrupted++;index++;}
        displayed=Cue.Rest;
        began=restSince=0;
        closing=false;
        last=None;
        foreach(var way in Ways) way.Break();
    }

    internal void Finish()
    {
        if(Finished) return;
        if(closing) CompleteCue();
        if(displayed is not (Cue.Rest or Cue.Done)) Interrupted++;
        foreach(var way in Ways) way.Break();
        Finished=true;
        Pick=Recommend(Ways,Completed,Interrupted,Different);
    }

    internal bool Valid=>Finished && Completed.Sum()+Interrupted<=Order.Length &&
        Ways.All(w=>w.Valid(Completed,Runs));

    // 0 means inconclusive. Never trade a blink, wrong side or extra activation
    // for a few more hits. Stable order favours A, then simpler single changes.
    internal static int Recommend(WayTotals[] ways,int[] complete,int interrupted,int different)
    {
        if(different!=0 || interrupted!=0 || !complete.SequenceEqual(new[]{4,4,3,2})) return 0;
        var baseline=ways[0];
        int pick=0,best=-1;
        for(int i=0;i<ways.Length;i++) {
            var w=ways[i];
            if(w.Risk!=0 || w.Hits.Min()<2 || w.Hits[0]<baseline.Hits[0] || w.Hits[1]<baseline.Hits[1]) continue;
            if(i!=0 && baseline.Risk==0 && w.Success<baseline.Success+2) continue;
            if(w.Success>best) {pick=i+1;best=w.Success;}
        }
        return pick;
    }

    internal string Text=>Different!=0?"基准检查有差异，暂不推荐":
        Completed.Sum()!=Order.Length?"提示有中断，仅报告已完成部分":
        Pick==0?"证据不足，暂不推荐切换":Pick==1?"建议保留 A":"建议优先体验 "+Ways[Pick-1].Name+"，本次未切换";
    internal string Totals()=>$" cues={string.Join(",",Completed)},{Interrupted},{Different},{Pick}"+
        string.Concat(Ways.Select(w=>" "+w.Name+"="+w.Numbers()));
}
