using Rightpad.Face.Binocular;
using Rightpad.Face.PersonalFit;

namespace Rightpad.Face.Tcn;

internal readonly record struct FrameResult(Decision Control,Decision Temporal);
internal enum Link { LL, RR, LR, RL }
internal sealed class LampTotals
{
    internal int Left,Right,ShownLeft,ShownRight,Close;
    internal readonly int[] Follow=new int[4];
    private Intent prior,current;
    private long tail;
    private bool shown;
    internal int Total=>Left+Right;
    internal void Break(){prior=current=Intent.None;tail=0;shown=false;}
    internal void Add(long t,Decision next)
    {
        current=next.Light;
        if(next.Start!=Intent.None)
        {
            if(next.Start!=current)throw new InvalidDataException("Unlit event");
            if(current==Intent.Left) Left++;else Right++;
            if(prior!=Intent.None && t-tail<=600_000)
            {
                Follow[(int)Kind(prior,current)]++;
                if(prior==current && t-tail<=120_000)Close++;
            }
            shown=false;
            prior=current;
        }
        if(current!=Intent.None)tail=t;
    }
    internal void Present()
    {
        if(shown || current==Intent.None)return;
        if(current==Intent.Left)ShownLeft++;else ShownRight++;
        shown=true;
    }
    internal bool Valid=>ShownLeft<=Left && ShownRight<=Right &&
        Follow.Sum()<=Math.Max(Total-1,0) && Close<=Follow[0]+Follow[1];
    internal string Values()=>string.Join(",",new[]{Left,Right,ShownLeft,ShownRight,Close}.Concat(Follow));
    internal static Link Kind(Intent a,Intent b)=>a==b?(a==Intent.Left?Link.LL:Link.RR):
        a==Intent.Left?Link.LR:Link.RL;
}

internal sealed class Comparison
{
    private readonly Signals original=new();
    private readonly Cycle temporal=new();
    internal readonly LampTotals Frame=new(),Sequence=new();
    internal int Frames,Losses;
    internal int ByReturn=>temporal.ByReturn;
    internal int AfterWithheld=>temporal.AfterWithheld;
    internal int ByRest=>temporal.ByRest;
    internal bool Clear=>original.State.Side==Intent.None && temporal.Idle;
    internal bool Balanced=>Frames>0 && Frame.Valid && Sequence.Valid && Frame.Total==original.Starts &&
        ByReturn+ByRest==Sequence.Total && AfterWithheld<=ByReturn;
    internal void Break(long now)
    {
        original.Receive(default,now,Evidence.Missing);
        Frame.Break();
        Sequence.Break();
        temporal.Break();
        Losses++;
    }
    internal FrameResult Add(Ticket key,long now,Prediction next)
    {
        int count=original.Starts;
        var v=original.Receive(key,now,Decisions.Decide(next.Baseline));
        if(v.Missing)throw new InvalidDataException("Order mismatch");
        Decision control=new(v.Side,count==original.Starts?Intent.None:v.Side);
        var trial=temporal.Receive(key.ArrivalUs,next.Phase);
        Frame.Add(key.ArrivalUs,control);
        Sequence.Add(key.ArrivalUs,trial);
        Frames++;
        return new(control,trial);
    }
    internal void Present(){Frame.Present();Sequence.Present();}
    internal void Stop()
    {
        original.Stop();
        temporal.Break();
        Frame.Break();
        Sequence.Break();
    }
    internal string Summary(long duration)
    {
        if(!Clear || !Balanced || duration is <=0 or >60_000_000)throw new InvalidOperationException("Not sealed");
        return $"TCN1 ms={duration/1000} frames={Frames} gaps={Losses} single={Frame.Values()}"+
            $" tcn={Sequence.Values()} recovery={ByRest},{ByReturn} denied={string.Join(",",temporal.Denied)}";
    }
}

// Only a labelled fixture or an independent guided check can score event matches.
// Natural free lighting has no target count and cannot call this an accuracy.
internal readonly record struct Target(Intent Side,int From,int End,int Released);
internal sealed class Assessment
{
    internal int Targets,Matched,Missed,Extra,Wrong,Duplicate,Unreleased,Controls,ActiveClips;
    internal readonly int[] Pairs=new int[4],Both=new int[4];
    internal int Errors=>Extra+Wrong+Duplicate;
    internal void Score(ReadOnlySpan<Decision> observed,ReadOnlySpan<Target> expected)
    {
        if(expected.IsEmpty)Controls++;else ActiveClips++;
        Targets+=expected.Length;
        int at=0;
        bool previous=false;
        for(int i=0;i<expected.Length;i++)
        {
            var e=expected[i];
            if(e.Side==Intent.None || e.From<at || e.From>=e.End || e.End>=e.Released ||
               e.Released>observed.Length)throw new InvalidDataException("Event bounds");
            for(;at<e.From;at++)if(observed[at].Start!=Intent.None)Extra++;
            bool matched=false,released=false;
            for(;at<e.Released;at++)
            {
                if(at>=e.End && observed[at].Light==Intent.None)released=true;
                var hit=observed[at].Start;
                if(hit==Intent.None)continue;
                if(hit!=e.Side)Wrong++;
                else if(matched)Duplicate++;
                else if(at>=e.End)Extra++;
                else {Matched++;matched=true;}
            }
            if(!matched)Missed++;
            if(matched && !released)Unreleased++;
            if(i>0)
            {
                int k=(int)LampTotals.Kind(expected[i-1].Side,e.Side);
                Pairs[k]++;
                if(previous && matched)Both[k]++;
            }
            previous=matched;
        }
        for(;at<observed.Length;at++)if(observed[at].Start!=Intent.None)Extra++;
    }
    internal string Report()=>$"hits={Matched}/{Targets} missed={Missed} unexpected={Extra} wrong={Wrong}"+
        $" duplicate={Duplicate} unreleased={Unreleased} paired={string.Join(",",Both)}/{string.Join(",",Pairs)}";
    internal bool SupportsCandidate(Assessment baseline)=>Targets>0 && Targets==baseline.Targets &&
        Controls>=2 && Controls==baseline.Controls && ActiveClips==baseline.ActiveClips &&
        Errors==0 && Unreleased==0 && Matched>baseline.Matched &&
        Pairs.SequenceEqual(baseline.Pairs) && Pairs.All(k=>k>0) &&
        Both.Zip(baseline.Both).All(p=>p.First>=p.Second);
}
