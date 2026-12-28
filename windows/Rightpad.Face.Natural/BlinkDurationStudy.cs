using System.Diagnostics;
using System.Text;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal sealed partial class SimpleComparison
{
    // One confirmed direction, three deadlines. The first qualifying capture
    // starts all clocks, including the initial 12 ms direction check.
    private sealed class BlinkDurationStudy(Row[] rows)
    {
        private static readonly int[] DelayMs=[80,120,180];
        private readonly SensitiveBlink direction=new(L3,L3);
        private readonly Row immediate=new();
        private enum Stop { Released, Both, Reversed, Interrupted, End }
        private readonly int[,] filtered=new int[DelayMs.Length,Enum.GetValues<Stop>().Length];
        private readonly int[] releasedBefore=new int[DelayMs.Length];
        private long start,lastAt;
        private int side,next;
        private bool bilateral;

        internal bool Held(Row row,int vote,long now)=>row.Mask==vote &&
            (Int128)(now-lastAt)*10<=Stopwatch.Frequency;

        private bool Due(int i)=>(Int128)(lastAt-start)*1000>=(Int128)DelayMs[i]*Stopwatch.Frequency;

        private void CloseHold(Stop reason)
        {
            if(side==0) return;
            for(int i=next;i<rows.Length;i++)
            {
                filtered[i,(int)reason]++;
                if(reason==Stop.Released && !Due(i)) releasedBefore[i]++;
            }
            immediate.Close();
            foreach(var row in rows) row.Close();
            side=next=0;
        }

        internal void Observe(long us,long at,long received,bool valid,double l,double r)
        {
            var hit=direction.Step(us,valid,l,r,Side.None,null,at);
            if(!valid)
            {
                bilateral=false;
                CloseHold(Stop.Interrupted);
                return;
            }
            lastAt=at;
            if(!direction.InChange) bilateral=false;
            else if(Math.Min(l,r)>=90) bilateral=true;
            if(hit!=Side.None)
            {
                side=Vote(hit);
                start=direction.LeadStartedAt;
                immediate.Add(side,received,start);
            }
            if(side==0) return;
            if(bilateral) { CloseHold(Stop.Both); return; }

            var (openL,openR)=direction.RestingScores;
            double target=side==1?l:r;
            double rise=target-(side==1?openL:openR);
            double lead=rise-(side==1?r-openR:l-openL);
            // A release or reversal cancels all pending deadlines. The same
            // direction detector stays locked until its two-frame recovery.
            if(!direction.InChange || target<=33 || rise<=12) { CloseHold(Stop.Released); return; }
            if(lead<=-L3.Lead) { CloseHold(Stop.Reversed); return; }
            // Allow the other eye to follow. In the intermediate band keep
            // timing, but wait for fresh, still directional evidence to fire.
            if(target<L3.Peak || rise<L3.Rise || lead<1) return;
            while(next<rows.Length && Due(next))
                rows[next++].Add(side,received,start);
        }

        internal string Finish(int frames,int invalid,int resets)
        {
            CloseHold(Stop.End);
            direction.End();
            var output=new StringBuilder();
            output.AppendLine($"HOLD v=1 frames={frames} invalid={invalid} resets={resets}");
            output.AppendLine($"Immediate L={immediate.Left} R={immediate.Right} "+immediate.Delay.SummaryText("firstDeliveryMs"));
            for(int i=0;i<rows.Length;i++)
            {
                var row=rows[i];
                output.AppendLine($"B{i+1} ms={DelayMs[i]} L={row.Left} R={row.Right} "+
                    $"filteredL={immediate.Left-row.Left} filteredR={immediate.Right-row.Right} "+
                    $"both={row.Both} repeated={row.Repeats} "+row.Delay.SummaryText("firstDeliveryMs"));
                output.AppendLine($"B{i+1}_stops "+string.Join(" ",Enum.GetValues<Stop>().Select(s=>$"{s}={filtered[i,(int)s]}"))+
                    $" releasedBefore={releasedBefore[i]}");
            }
            return output.ToString();
        }
    }
}
