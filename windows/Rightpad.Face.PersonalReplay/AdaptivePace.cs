using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// P3o. Only the clock and available measurements enter the scheduler. The UI
// looks up the next instruction after this decision, even for a neutral cue.
internal enum PaceStep { Watching,Present,Skip,Relax,Done }
internal readonly record struct PaceTick(int Slot,PaceStep Step,long Cue,long Elapsed);

internal sealed class AdaptivePace
{
    internal const int LimitMs=68000;
    internal const int Earliest=3300,Deadline=5100,MinSlot=6300,LatestEnd=8840,Post=3000;
    internal const string Marker="stable-then-cue/1;2x7+6variable;independent;redacted";
    private readonly List<long> edges=[0,T(7000),T(14000)];
    private long cue;
    private bool skipped,fitted;
    private Opening? reference;
    internal long[] Completed()=>edges.Count==9?edges.ToArray():throw new InvalidDataException("Schedule incomplete");
    internal int Slot(long at)
    {
        for(int i=edges.Count-1;i>=0;i--) if(at>=edges[i]) return i;
        throw new InvalidDataException("Negative clock");
    }

    // Only samples already delivered, on both capture and replay. Freeze the
    // reference from the first three seconds, never update it during an action.
    internal static bool Quiet(Sample[] block,Opening? rest,long at)
    {
        if(rest==null) return false;
        int count=0;
        long newest=0,prev=0;
        for(int i=block.Length-1;i>=0;i--)
        {
            var f=block[i];
            if(f.Received>at) continue;
            if(count==0)
            {
                if(f.At>at || at-f.At>=T(100)) return false;
                newest=f.At;
            }
            if(!PersonalTrial.Complete(f) || count!=0 && prev-f.At>T(65) ||
                Math.Max(rest.Left.Size(f.Left).Any,rest.Right.Size(f.Right).Any)>.65) return false;
            prev=f.At;
            if(++count>=4 && newest-f.At>=T(120)) return true;
        }
        return false;
    }

    internal PaceTick Poll(long now,bool damaged,Func<long,Sample[]> samples)
    {
        int slot=Slot(now);
        if(slot<2) return new(slot,PaceStep.Watching,0,now);
        if(slot!=edges.Count-1 || slot>7 || now> T(LimitMs)) throw new InvalidDataException("Observation timing");
        long begin=edges[slot],age=now-begin;
        bool Ready()
        {
            if(damaged) return false;
            var data=samples(begin);
            if(!fitted)
            {
                fitted=true;
                if(PersonalTrial.Reference(data,slot,begin)) reference=Opening.Fit(data,begin);
            }
            return Quiet(data,reference,now);
        }
        if(cue==0 && age>=T(Earliest))
        {
            if(age>=T(Deadline))
            {
                skipped=true;
                cue=now;
                return new(slot,PaceStep.Skip,cue,now);
            }
            if(Ready())
            {
                cue=now;
                return new(slot,PaceStep.Present,cue,now);
            }
        }
        if(cue!=0 && age>=T(MinSlot) && (skipped || now-cue>=T(Post)) &&
            (skipped || damaged || age>=T(LatestEnd) || Ready()))
        {
            // Transition at this tick. In-flight measurements still belong to
            // their capture interval. The observation bridge holds its lock.
            edges.Add(now);
            cue=0;
            reference=null;
            fitted=skipped=false;
            return new(slot+1,slot==7?PaceStep.Done:PaceStep.Watching,0,now);
        }
        return new(slot,cue==0?PaceStep.Watching:PaceStep.Relax,cue,now);
    }

    internal static void Verify(long[] edges,Notes notes,int skipped)
    {
        if(edges.Length!=9 || edges[0]!=0 || edges[1]!=T(7000) || edges[2]!=T(14000) ||
            edges[8]!=notes.End || notes.End>T(LimitMs)) throw new InvalidDataException("Adaptive bounds");
        for(int i=2;i<8;i++)
        {
            long lag=notes.Cues[i-2].Shown-edges[i],length=edges[i+1]-edges[i];
            bool missing=(skipped&(1<<i))!=0;
            if(length<T(MinSlot) || length>T(9000) ||
                (missing ? lag<T(Deadline) || lag>T(Deadline+160) || length>T(MinSlot+160) :
                    lag<T(Earliest) || lag>=T(Deadline) || length-lag<T(Post)))
                throw new InvalidDataException("Adaptive interval");
        }
    }
}
