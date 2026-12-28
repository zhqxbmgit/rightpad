using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal sealed partial record PersonalTrial
{
    internal const string SegmentMarker="opening-median-iqr/3;2x7+6x6;independent;redacted";
    // Fixed capture-time boundaries, independent of requested side, answer and detector output.
    internal static int Slot(long at)=>at<T(14000)?(at<T(7000)?0:1):2+(int)((at-T(14000))/T(6000));
    internal static long Begin(int i)=>T(i<2?i*7000:14000+(i-2)*6000);
    internal static long PromptAt(int i)=>Begin(i)+T(3300);

    // Same gate at display time and on reading a retained segment. A transient
    // missing band isn't a closure. It can't help build the reference.
    internal static bool Reference(IEnumerable<Sample> stream,int index,long? origin=null)
    {
        int count=0;
        long covered=0;
        Sample? prior=null;
        foreach(var f in stream)
        {
            if(f.Received>=(origin??Begin(index))+T(3000)) break;
            if(Complete(f))
            {
                count++;
                if(prior!=null && Complete(prior) && f.At-prior.At<=T(50)) covered+=f.At-prior.At;
            }
            prior=f;
        }
        return count>=20 && covered>=T(1000);
    }

    private bool Intact(TrialFrame[] block,int index,int skipped)
    {
        if(block.Length==0 || (skipped & (1<<index))!=0 ||
            block[0].Frame.At-Boundary(index)>T(65) || Boundary(index+1)-block[^1].Frame.At>T(100)) return false;
        long previous=Boundary(index);
        foreach(var row in block)
        {
            var f=row.Frame;
            if(row.Gap!=BreakReason.None || !Fresh(f) || f.Left.WidthPx==null || f.Right.WidthPx==null ||
                f.At-previous>T(65)) return false;
            previous=f.At;
        }
        var samples=block.Select(r=>r.Frame).ToArray();
        if(!Reference(samples,index,Boundary(index))) return false;
        return Bounds==null || index<2 ||
            AdaptivePace.Quiet(samples,Opening.Fit(samples,Boundary(index)),Labels.Cues[index-2].Shown);
    }

    // Erase every eye measurement from a rejected block, including the prefix
    // before the first loss. Keep timing and explicit absence reasons only.
    internal static PersonalTrial Seal(bool fixture,TrialFrame[] frames,Notes labels,int skipped,long[]? bounds=null)
    {
        if(bounds!=null) AdaptivePace.Verify(bounds,labels,skipped);
        var trial=new PersonalTrial(fixture,frames,labels,skipped){Bounds=bounds};
        foreach(var group in frames.GroupBy(x=>trial.Part(x.Frame.At)))
        {
            if(trial.Intact(group.ToArray(),group.Key,skipped)) continue;
            foreach(var r in group)
            {
                var f=r.Frame;
                frames[checked((int)f.Seq-1)]=new(f with {Left=Empty,Right=Empty},default,default,
                    r.Gap==BreakReason.None?BreakReason.Excluded:r.Gap);
            }
        }
        return trial;
    }

    private Analysis AnalyzeSegments()
    {
        if(Skipped is not int skipped || (skipped & ~252)!=0 || Frames[^1].Frame.At>=Boundary(8))
            throw new InvalidDataException("Segment schedule");
        Sample? prior=null;
        foreach(var row in Frames)
        {
            var f=row.Frame;
            Samples.ValidateFrame(f,prior);
            row.Left.Validate();
            row.Right.Validate();
            if(!Enum.IsDefined(row.Gap) || f.Seq!=(prior?.Seq??0)+1 || prior!=null && f.At-prior.At>T(250))
                throw new InvalidDataException("Segment continuity");
            prior=f;
        }
        List<Tick> trace=[];
        List<Pair> pairs=[];
        int kept=0;
        var parts=Frames.ToLookup(x=>Part(x.Frame.At));
        for(int i=0;i<8;i++)
        {
            var block=parts[i].ToArray();
            var display=i<2?new Display(PromptAt(i),Side.None):Labels.Cues[i-2];
            if(block.Length==0) throw new InvalidDataException("Absent segment");
            if(!Intact(block,i,skipped))
            {
                if(block.Any(r=>r.Gap==BreakReason.None || r.Left!=default || r.Right!=default ||
                    r.Frame.Left!=Empty || r.Frame.Right!=Empty)) throw new InvalidDataException("Unredacted segment");
                pairs.Add(new(display.Shown,Boundary(i+1),display.Task,PairState.Interrupted,0,null,null));
                continue;
            }
            var data=block.Select(r=>r.Frame).ToArray();
            trace.AddRange(Replay.Run(data));
            var changes=Scan(data,Boundary(i));
            pairs.Add(Pairing.Join(changes,Labels.Answer,display.Shown,Boundary(i+1),display.Task));
            kept|=1<<i;
        }
        return new(trace.ToArray(),pairs.ToArray(),kept);
    }
}
