using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal readonly record struct RightStage(int Slot,long Elapsed,long Cue,bool Skip,bool Ready,
    bool Fresh,bool Flash,bool Done);

// Only counts and durations survive a block. No image, eye values, timestamps
// or prompt labels are needed in the result. The UI supplies the order last.
internal readonly record struct RightTotals(int Sole,int Early,int Multiple,int Left,int Natural,int Outside);
internal sealed record RightSummary(int RightWindows,int LeftWindows,int NaturalWindows,int Skipped,int Broken,
    int Incomplete,int AlertsOutsideComparison,long NaturalTime,long SeenTime,long LeadTime,long OriginalTime,
    RightTotals Lead,RightTotals Original);

// The clock is shared by the display and measurement callbacks under TailLink's
// lock. Which eye (if any) is requested is unknown to both live detectors.
internal sealed class RightCourse
{
    internal const int DurationMs=38000;
    internal static long Begin(int i)=>T(i==0?0:8000+(i-1)*7500);
    private sealed class Counts
    {
        internal int Total,Inside,Early;
        internal bool Crossed;
        internal void Add(Sample f,long? origin,long cue)
        {
            Total++;
            if(origin==null || origin>f.At) throw new InvalidDataException("Unknown onset");
            if(cue==0 || f.Received<cue || f.Received>=cue+T(2500)) return;
            if(origin<cue || f.At<cue)
            {
                // Retain this pulse in Total and Outside only. A late carry
                // cannot be evidence of a response to either instruction.
                Crossed=true;
                return;
            }
            Inside++;
            if(f.Received-origin<=T(180)) Early++;
        }
        internal bool Sole=>Inside==1 && !Crossed;
    }
    private sealed class Block
    {
        internal long Cue,Seen,LeadTime,OriginalTime,WindowSeen;
        internal bool Broken,Skip,Ready;
        internal readonly Counts Lead=new(),Original=new();
    }
    private readonly Block[] blocks=Enumerable.Range(0,5).Select(_=>new Block()).ToArray();
    private LiveRight? live=new(0);
    private int index,calm;
    private long quietSince,previous,flashUntil,receipt;
    private bool seen,lead,original;
    private void Move(long now)
    {
        if(now<receipt) throw new InvalidDataException("Right observation clock");
        receipt=now;
        while(index<5 && now>=Begin(index+1))
        {
            if(index!=0 && blocks[index].Cue==0) blocks[index].Skip=true;
            index++;
            live=index<5?new LiveRight(Begin(index)):null;
            calm=0;
            quietSince=previous=flashUntil=0;
            seen=lead=original=false;
        }
    }

    private static bool Geometry(Supplement x)=>x is {Width:not null,A:not null,B:not null,C:not null};
    internal void Add(TrialFrame row)
    {
        var f=row.Frame;
        Move(f.Received);
        // A measurement crossing a fixed block boundary cannot feed the next
        // reference, flash the indicator, or extend the previous deadline.
        if(index>=5 || f.At<Begin(index)) return;
        var block=blocks[index];
        if(row.Gap!=BreakReason.None)
        {
            block.Broken=true;
            live=null;
            calm=0;
            flashUntil=0;
            seen=false;
            return;
        }
        if(block.Broken || block.Skip) return;
        var status=live!.Step(row);
        block.Ready|=status.Ready;
        bool valid=status.Ready && PersonalTrial.Complete(f) && Geometry(row.Left) && Geometry(row.Right);
        if(!valid) flashUntil=0;
        if(valid && status.Relaxed)
        {
            if(calm++==0) quietSince=f.At;
        }
        else calm=0;
        long step=f.At-previous;
        if(valid && seen && step>0 && step<=T(65))
        {
            block.Seen+=step;
            if(lead && status.Available) block.LeadTime+=step;
            if(original && status.OriginalAvailable) block.OriginalTime+=step;
            if(block.Cue>0 && previous>=block.Cue && f.Received<block.Cue+T(2500))
                block.WindowSeen+=step;
        }
        previous=f.At;
        seen=valid;
        lead=status.Available;
        original=status.OriginalAvailable;
        if(status.Lead)
        {
            block.Lead.Add(f,status.Origin,block.Cue);
            flashUntil=f.Received+T(500);
        }
        if(status.Original) block.Original.Add(f,status.Origin,block.Cue);
    }

    internal RightStage Poll(long now)
    {
        Move(now);
        if(index==5) return new(index,now,0,false,false,false,false,true);
        var b=blocks[index];
        bool fresh=seen && now-previous<T(100);
        long age=now-Begin(index);
        if(index!=0 && b.Cue==0 && !b.Skip && !b.Broken && age>=T(3300))
        {
            if(age>=T(4500)) { b.Skip=true;live=null;flashUntil=0; }
            else if(fresh && calm>=4 && previous-quietSince>=T(120))
            {
                // A previous flash may still be visible after recovery. Clear
                // it at the cue, without letting any vote change the schedule.
                b.Cue=now;
                flashUntil=0;
            }
        }
        return new(index,now,b.Cue,b.Skip || b.Broken,b.Ready,fresh,
            !b.Skip && !b.Broken && fresh && now<flashUntil,false);
    }

    internal RightSummary Finish(Side[] order)
    {
        if(index!=5 || order.Length!=4 || order.Count(x=>x==Side.Right)!=2 ||
            order.Count(x=>x==Side.Left)!=1 || order.Count(x=>x==Side.None)!=1)
            throw new InvalidOperationException("Incomplete right observation");
        Side Group(int i)=>i==0?Side.None:order[i-1];
        long Width(int i)=>Begin(i+1)-Begin(i)-T(3000);
        bool Included(int i)
        {
            var b=blocks[i];
            if(b.Broken || b.Skip || !b.Ready) return false;
            return Group(i)==Side.None?b.Seen>=.7*Width(i):b.WindowSeen>=T(1750);
        }
        var used=Enumerable.Range(0,5).Where(Included).ToArray();
        var right=used.Where(i=>Group(i)==Side.Right).ToArray();
        var left=used.Where(i=>Group(i)==Side.Left).ToArray();
        var natural=used.Where(i=>Group(i)==Side.None).ToArray();
        RightTotals Totals(Func<Block,Counts> pick)
        {
            Counts At(int i)=>pick(blocks[i]);
            return new(right.Count(i=>At(i).Sole),right.Count(i=>At(i).Sole && At(i).Early==1),
                right.Count(i=>At(i).Inside>1),left.Sum(i=>At(i).Inside),natural.Sum(i=>At(i).Total),
                right.Concat(left).Sum(i=>At(i).Total-At(i).Inside));
        }
        int damaged=blocks.Count(b=>b.Broken);
        int skipped=blocks.Count(b=>!b.Broken && b.Skip);
        return new(right.Length,left.Length,natural.Length,skipped,damaged,
            5-used.Length-damaged-skipped,Enumerable.Range(0,5).Where(i=>!Included(i)).Sum(i=>blocks[i].Lead.Total),
            natural.Sum(Width),natural.Sum(i=>blocks[i].Seen),natural.Sum(i=>blocks[i].LeadTime),
            natural.Sum(i=>blocks[i].OriginalTime),Totals(b=>b.Lead),Totals(b=>b.Original));
    }
}
