using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

// A passive counter, called under the existing FitRun gate AFTER Signals.
// No subscription, event log, pixel data, score history, output or settings.
internal sealed class LampStats
{
    internal enum Block { Initial, Rearm, OneRest, Timeout, Veto, Conflict, Gap, Other }
    internal readonly int[] Classes=new int[5], Unclear=new int[5], Lit=new int[2], Seen=new int[2];
    internal readonly int[] Runs=new int[2], Strong=new int[2];
    internal readonly int[][] Blocked=[new int[8],new int[8]];
    // Adjacent multi-frame runs within 600 ms. Rows LL, RR, LR, RL.
    // Columns: 0/1/2+ intervening rests, both fired, close double after rest.
    internal readonly int[][] Quick=[new int[5],new int[5],new int[5],new int[5]];
    private Ticket last;
    private long elapsed,lastRest,lastStrong,runStart,runEnd;
    private int starts,shown,missedFrames,expired,breaks,nearRest;
    private int rests,between,runLength,previous=-1,active=-1;
    private bool wasLit,previousHit,hit,sealedTotals,inconsistent;
    private Block barrier,runBlock;
    internal Block Context=>runBlock;
    internal int Left=>Lit[0];
    internal int Right=>Lit[1];
    internal bool Valid {get;private set;}

    private void EndRun()
    {
        if(active<0) return;
        if(runLength>=2)
        {
            Strong[active]++;
            if(!hit) Blocked[active][(int)runBlock]++;
            long dt=runStart-lastStrong;
            if(previous>=0 && dt<=600_000)
            {
                int k=previous==active?active:previous==0?2:3;
                var row=Quick[k];
                row[between]++;
                if(previousHit && hit)
                {
                    row[3]++;
                    if(previous==active && dt<=120_000) row[4]++;
                }
            }
            previous=active;
            previousHit=hit;
            lastStrong=runEnd;
            between=0;
        }
        else if(hit) inconsistent=true;
        active=-1;
        runLength=0;
        hit=false;
    }

    private void Boundary()
    {
        EndRun();
        last=default;
        previous=-1;
        between=rests=0;
        wasLit=false;
        barrier=Block.Gap;
    }

    internal void Lost(bool overAge)
    {
        if(sealedTotals) return;
        missedFrames++;
        if(overAge) expired++;
        Boundary();
    }

    internal void Observe(Ticket key,long now,Scores score,Evidence e,Light light,int total)
    {
        if(sealedTotals) return;
        if(!key.Current(now) || light.Missing) { Lost(!key.Current(now));return; }
        if(last!=default && !last.Current(now)) { breaks++;Boundary(); }
        last=key;
        long at=key.ArrivalUs;
        int side=e==Evidence.Left?0:e==Evidence.Right?1:-1;
        if(active!=side) EndRun();
        if(side<0)
        {
            if(e==Evidence.Rest)
            {
                Classes[0]++;
                lastRest=at;
                rests=Math.Min(2,rests+1);
                between=Math.Min(2,between+1);
            }
            else if(e==Evidence.Veto)
            {
                Classes[2]++;
                rests=0;
                barrier=Block.Veto;
            }
            else
            {
                Classes[1]++;
                // Which part of the original two-part natural criterion is absent?
                int bin=score.None>=.75?0:score.Relax>=.75?1:
                    Decisions.Top(score) switch {Intent.Left=>3,Intent.Right=>4,_=>2};
                Unclear[bin]++;
                if(score.None>=.55 && score.Relax>=.55) nearRest++;
                if(wasLit || rests<2 || at-lastRest>200_000)
                {
                    barrier=wasLit?Block.Rearm:rests==1?Block.OneRest:rests>=2?Block.Timeout:barrier;
                    rests=0;
                }
            }
        }
        else
        {
            Classes[3+side]++;
            if(active<0)
            {
                // Tag what was missing on entry. Inherited resets label a
                // state, not a fresh error or another voluntary gesture.
                bool reversal=wasLit || rests>=2 && previousSide>=0 && previousSide!=side;
                runBlock=reversal?Block.Conflict:rests==0?barrier:rests==1?Block.OneRest:
                    at-lastRest>250_000?Block.Timeout:Block.Other;
                if(runBlock!=Block.Other) { barrier=runBlock;rests=0; }
                active=side;
                Runs[side]++;
                runStart=at;
            }
            runLength++;
            runEnd=at;
            if(total!=starts)
            {
                if(total!=starts+1 || hit || light.Side!=(side==0?Intent.Left:Intent.Right)) inconsistent=true;
                Lit[side]++;
                hit=true;
                starts=total;
                rests=0;
                barrier=Block.Rearm;
            }
        }
        previousSide=side;
        wasLit=light.Side!=Intent.None;
    }
    private int previousSide=-1;

    // A UI refresh observing a lamp does not prove the person noticed it.
    internal void Presented(Intent side)
    {
        if(sealedTotals || side==Intent.None || starts==shown) return;
        Seen[side==Intent.Left?0:1]++;
        shown=starts;
    }

    internal void Seal(long us,int originalStarts)
    {
        if(sealedTotals) return;
        Boundary();
        sealedTotals=true;
        elapsed=us;
        Valid=!inconsistent && elapsed>0 && Classes.Sum()>0 && Classes[1]==Unclear.Sum() &&
            originalStarts==starts && starts==Left+Right && expired<=missedFrames;
        for(int i=0;i<2;i++)
            Valid &= Seen[i]<=Lit[i] && Lit[i]+Blocked[i].Sum()==Strong[i] && Strong[i]<=Runs[i];
        foreach(var row in Quick) Valid &= row[4]<=row[3] && row[3]<=row[0]+row[1]+row[2];
    }

    internal string Result()
    {
        if(!Valid) throw new InvalidOperationException("Unsealed lamp statistics");
        return $"RESULT lampMs={elapsed/1000} starts={Left},{Right} seen={Seen[0]},{Seen[1]}"+
            $" losses={missedFrames},{expired},{breaks} classes={string.Join(",",Classes)}"+
            $" unclear={string.Join(",",Unclear)},{nearRest} runs={Runs[0]},{Runs[1]} pairs={Strong[0]},{Strong[1]}"+
            $" blocked={string.Join(",",Blocked.SelectMany(a=>a))} quick={string.Join(",",Quick.SelectMany(a=>a))}";
    }
}
