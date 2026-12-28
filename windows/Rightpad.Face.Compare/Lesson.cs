using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

internal static class Lesson
{
    private static readonly Intent[] Order = [Intent.None,Intent.Right,Intent.Left,Intent.Left,Intent.Right,
        Intent.None,Intent.Right,Intent.Left,Intent.Right,Intent.Left,Intent.None,Intent.Left,Intent.Right];
    internal static int Count => Order.Length;
    internal static Intent At(int i) => Order[i];
    internal const long Settle=950_000, Cue=2_300_000, Relax=500_000;
}

// Only one unfinished gesture is ever kept. End the cue before analysing
// it, and never bridge a gap, duplicate exposure or a return to rest.
internal sealed class Clip : IDisposable
{
    private readonly List<(Ticket Key,float[] Pair)> frames=[];
    private readonly List<long> delivery=[];
    private readonly bool[] gaps=new bool[480];
    private bool missed, sealedClip;
    private int[] options=[];
    private int automatic, first, back;
    internal int Offers => options.Length;
    internal int Size => frames.Count;
    internal bool Continuous => !gaps.Contains(true) && !missed;
    internal IReadOnlyList<(Ticket Key,float[] Pair)> Frames => frames;
    internal long Delivered(int i) => delivery[i];
    internal long Cue { get; private set; }
    internal long Rest { get; private set; }
    internal long Second { get; private set; }
    internal long End { get; private set; }
    internal void Prompt(long t)
    {
        if (Cue==0) Cue=t;
        else if(Rest>Cue && t>Rest && Second==0) Second=t;
        else throw new InvalidOperationException("Cue sequence");
    }
    internal void Release(long t)
    {
        if(Rest==0 && Cue>0 && t>Cue) Rest=t;
        else if(Second>0 && t>Second && End==0) End=t;
        else throw new InvalidOperationException("Recovery sequence");
    }
    internal void Missing() => missed=true;
    internal bool Add(Ticket key,long now,ReadOnlySpan<float> pixels)
    {
        if (sealedClip || frames.Count==gaps.Length || key.Run!=1 || !key.Current(now) ||
            !Contract.ValidImage(pixels)) return false;
        if (frames.Count>0)
        {
            var prior=frames[^1].Key;
            if(key.Capture<=prior.Capture || key.Source<=prior.Source || key.ArrivalUs<=prior.ArrivalUs ||
                now<delivery[^1] || !prior.Current(key.ArrivalUs)) return false;
        }
        gaps[frames.Count]=missed;
        missed=false;
        frames.Add((key,pixels.ToArray()));
        delivery.Add(now);
        return true;
    }

    internal bool Seal(Intent side,bool validation=false)
    {
        if(sealedClip || Cue<=0 || Rest<=Cue) return false;
        sealedClip=true;
        first=frames.FindIndex(f=>f.Key.ArrivalUs>=Cue);
        back=frames.FindIndex(f=>f.Key.ArrivalUs>=Rest);
        if(first<3 || back-first<3 || Size-back<3) return false;
        if(validation) return Continuous && (Second==0 || End>Second && frames.Count(x=>x.Key.ArrivalUs>=End)>=3);
        if(side==Intent.None) return true;
        options=CandidatePicker.Rank(frames,gaps,first,back,side);
        if(options.Length==0) return false;
        // Automated control follows the original motion ranking. It sees the
        // cue, never the actual user pick or any network predictions.
        automatic=options[0];
        return true;
    }

    internal bool Copy(int which,Span<float> output)
    {
        output.Clear();
        if((uint)which>=options.Length) return false;
        frames[options[which]].Pair.CopyTo(output);
        return true;
    }

    private List<int> Support(int chosen,Intent side)
    {
        List<int> ids=[chosen];
        using var desc=new Appearance(frames.Count);
        desc.Measure(frames,first);
        int eye=side==Intent.Left ? 0 : 1;
        double anchor=desc.Read(chosen,eye).Amount;
        if (anchor<.015) return ids;
        // No inferred label for an uncorroborated frame. Bound the span,
        // change relative to the manual pair and the motion in either eye.
        for (int step=-1;step<=1;step+=2)
        {
            for (int j=1;j<=2;j++)
            {
                int i=chosen+j*step;
                if(i<first || i>=back || gaps[Math.Max(i,i-step)] ||
                    Math.Abs(frames[i].Key.ArrivalUs-frames[chosen].Key.ArrivalUs)>100_000 ||
                    Math.Abs(frames[i].Key.ArrivalUs-frames[i-step].Key.ArrivalUs)>55_000 ||
                    desc.Between(chosen,i).Peak>anchor*.35 ||
                    desc.Read(i,eye).Amount<anchor*.72) break;
                ids.Add(i);
            }
        }
        return ids;
    }

    internal Selection Select(int round,int segment,int option)
    {
        if (!sealedClip || first<3 || back-first<3 || Size-back<3) throw new InvalidOperationException("Not ready");
        Intent side=Lesson.At(segment);
        List<int> ids;
        int autoIndex=0;
        if(side==Intent.None)
        {
            int n=Math.Min(TrainingSet.NaturalLimit,back-first);
            ids=Enumerable.Range(0,n).Select(j=>first+j*(back-first-1)/(n-1)).ToList();
        }
        else
        {
            if ((uint)option>=options.Length) throw new InvalidOperationException("No manual selection");
            ids=Support(options[option],side);
            autoIndex=ids.IndexOf(automatic);
        }
        int nSupport=ids.Count;
        if(autoIndex<0) { autoIndex=ids.Count; ids.Add(automatic); }
        return new(round,segment,autoIndex,nSupport,ids.Select(i=>(frames[i].Key,frames[i].Pair.ToArray())).ToArray());
    }

    internal (long? Start,long? Back) Estimate(int side)
    {
        // For relative response timing only. No cue timestamp is counted
        // as observed onset. Multiple separated movements are ambiguous.
        using var desc=new Appearance(Size);
        desc.Measure(frames,first);
        var motion=Enumerable.Range(0,Size).Select(i=>desc.Read(i,side).Amount).ToArray();
        double noise=motion.Take(first).Order().ElementAt(first/2);
        double peak=motion[first..back].Max();
        if(peak<noise*2+.02) return default;
        double threshold=noise+.45*(peak-noise);
        var changed=Enumerable.Range(first,Size-first).Where(i=>motion[i]>=threshold).ToArray();
        if(changed.Length<2 || changed[^1]>=Size-2 || changed[^1]-changed[0]+1!=changed.Length) return default;
        return (frames[changed[0]].Key.ArrivalUs,frames[changed[^1]+1].Key.ArrivalUs);
    }

    public void Dispose()
    {
        foreach(var f in frames) Array.Clear(f.Pair);
        frames.Clear(); delivery.Clear(); options=[]; Array.Clear(gaps);
        sealedClip=true;
    }
}
