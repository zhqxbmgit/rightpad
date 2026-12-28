using System.Diagnostics;
using Counts=Rightpad.Face.Natural.SimpleComparison.Counts;

namespace Rightpad.Face.Natural;

// The original left study already contains both historical rows, including
// their independent resting levels and recovery. V5 remains in TailPixels.
internal sealed partial class TailTrio
{
    private readonly SimpleComparison old=new(ScoreStudy.Left);
    private readonly object gate=new();
    private long origin,previous,sequence,started,latestScore=-1;
    private long leftAt=-1,rightAt=-1;
    private int frames,usable,paired;
    private Counts a4,l3,v5;
    private bool ready;

    // Group reports for description only. One report per method at most,
    // anchored to the first frame (no chaining or delay to the live display).
    private const int WindowMs=200;
    private long start;
    private int methods,sides,allLeft,allRight,oldOnly,v5Only,other,split;
    private void Flush()
    {
        if(methods==0) return;
        if(sides==3) split++;
        else if(methods==7) { if(sides==1) allLeft++; else allRight++; }
        else if(methods==3) oldOnly++;
        else if(methods==4) v5Only++;
        else other++;
        methods=sides=0;
    }
    private static int Change(Counts before,Counts after)=>after.L>before.L ? 1 : after.R>before.R ? 2 : 0;

    internal void Add(long number,Reading r,long now,TailLamps.State current)
    {
        lock(gate)
        {
            if(r.At<=previous || now<r.At || number<=sequence) throw new InvalidDataException("trio ticket");
            if(origin==0) origin=r.At;
            bool gap=previous!=0 && (number!=sequence+1 || (Int128)(r.At-previous)*20>Stopwatch.Frequency);
            if(started==0 && Stopwatch.GetElapsedTime(origin,r.At).TotalMilliseconds>=TailLamps.PrepareMs)
            {
                started=r.At;
                old.Reset(previous); // Only the displayed counters, never the learned resting levels.
            }
            previous=r.At;
            sequence=number;
            // The regular RFJ1 route decodes percent, the direct viewer expects fractions.
            double l=r.Found ? r.Values[0]/100 : -1, b=r.Found ? r.Values[1]/100 : -1;
            old.Observe(new(r.At,r.Found,[l,b]),now,gap);
            if(started==0) return;
            frames++;
            ready=current.Ready;
            if(current.Fresh && ready) paired++;
            bool valid=!gap && l is >=0 and <=1 && b is >=0 and <=1 && (Int128)(now-r.At)*10<=Stopwatch.Frequency;
            latestScore=valid ? r.At : -1;
            if(valid) usable++;
            var rows=old.Snapshot(now);
            var next=new Counts(current.Left,current.Right,false,false);
            int a=Change(a4,rows[0]),c=Change(l3,rows[3]),v=Change(v5,next);
            a4=rows[0]; l3=rows[3]; v5=next;
            if(v==1) leftAt=now;
            if(v==2) rightAt=now;
            int mask=(a==0?0:1)|(c==0?0:2)|(v==0?0:4);
            if(!valid || (methods&mask)!=0 || methods!=0 && Stopwatch.GetElapsedTime(start,r.At).TotalMilliseconds>WindowMs)
                Flush();
            if(mask==0) return;
            if(methods==0) start=r.At;
            methods|=mask;
            sides|=a|c|v;
        }
    }

    internal readonly record struct State(bool Started,bool Fresh,bool Ready,Counts[] Rows);
    internal State Read(long now)
    {
        lock(gate)
        {
            if(started==0) return new(false,false,false,new Counts[3]);
            var rows=old.Snapshot(now);
            bool Lit(long at)=>at>=0 && Stopwatch.GetElapsedTime(at,now).TotalMilliseconds<1200;
            return new(true,latestScore>=0 && Stopwatch.GetElapsedTime(latestScore,now).TotalMilliseconds<=100,
                ready,[rows[0],rows[3],v5 with { LitL=Lit(leftAt),LitR=Lit(rightAt) }]);
        }
    }

    internal string Result
    {
        get
        {
            lock(gate) return $"亮灯次数　　　 左眼　 /　 右眼\n原版 A4　　　 {a4.L}　 /　 {a4.R}\n左 L3 ＋ 右 A4　　 {l3.L}　 /　 {l3.R}\n第五版　　　 "+
                (ready ? $"{v5.L}　 /　 {v5.R}" : "未准备好");
        }
    }
    internal string Report()
    {
        lock(gate)
        {
            Flush();
            return string.Join(Environment.NewLine,
                $"TRIO frames={frames} scoreUsable={usable} v5Usable={paired} v5Ready={ready}",
                $"ROW A4 left={a4.L} right={a4.R}",$"ROW L3 left={l3.L} right={l3.R}",$"ROW V5 left={v5.L} right={v5.R}",
                $"GROUP ms={WindowMs} allLeft={allLeft} allRight={allRight} bothOldOnly={oldOnly} v5Only={v5Only} other={other} split={split}");
        }
    }
}
