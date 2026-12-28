using Rightpad.Face.Binocular;

namespace Rightpad.Face.Tcn;

// A prompt supervises an entire clip, never an assumed frame or a live action.
// Reserve check blocks before any selection and use a distinct ordering.
internal enum Cue { Watch, Blink, HoldLeft, HoldRight, LL, RR, LR, RL }
internal readonly record struct Prompt(int Group,int Pass,Cue Cue,bool Check)
{
    internal string Message=>Cue switch
    {
        Cue.Watch=>"自然看屏幕",Cue.Blink=>"像平时一样眨眼",
        Cue.HoldLeft=>"左眼轻闭，稍停再松开",Cue.HoldRight=>"右眼轻闭，稍停再松开",
        Cue.LL=>"左眼轻闭两次",Cue.RR=>"右眼轻闭两次",
        Cue.LR=>"先左眼，再右眼",Cue.RL=>"先右眼，再左眼",
        _=>throw new InvalidDataException("Cue")
    };
    internal const int LeadMs=600,ActionMs=2300,RestMs=700;
    internal const int SpanMs=LeadMs+ActionMs+RestMs;
    internal static Prompt[] Plan()
    {
        // Each complete sequence stays in one partition. No cue codes, ordinal,
        // split identifiers or step timing are sent to either network.
        Cue[][] rounds=[
            [Cue.Watch,Cue.HoldLeft,Cue.HoldRight,Cue.Blink,Cue.LL,Cue.RR,Cue.LR,Cue.RL],
            [Cue.RR,Cue.LR,Cue.Blink,Cue.HoldRight,Cue.RL,Cue.LL,Cue.HoldLeft,Cue.Watch],
            [Cue.Blink,Cue.RL,Cue.HoldLeft,Cue.RR,Cue.Watch,Cue.LR,Cue.HoldRight,Cue.LL]];
        return rounds.SelectMany((row,r)=>row.Select((q,i)=>new Prompt(8*r+i,r,q,r==2))).ToArray();
    }
}

internal sealed class GuideClip(Prompt cue,long begin) : IDisposable
{
    private const int Limit=256;
    private readonly List<(Ticket Key,float[] Image)> frames=[];
    private bool invalid,sealedClip;
    private Ticket last;
    private long seen;
    internal bool Empty=>frames.Count==0 && last==default;
    internal void Add(Ticket key,long now,ReadOnlySpan<float> image)
    {
        if(invalid || sealedClip)return;
        if(!key.Current(now) || key.Run!=1 || now<seen || key.ArrivalUs<=begin ||
           key.ArrivalUs>=begin+Prompt.SpanMs*1000L || frames.Count>=Limit ||
           key.ArrivalUs<=(last==default?begin:last.ArrivalUs) || key.Capture<=last.Capture ||
           last!=default && key.Source<=last.Source || key.ArrivalUs-(last==default?begin:last.ArrivalUs)>=Ticket.Deadline ||
           !Contract.ValidImage(image))
        {Dispose();return;}
        frames.Add((key,image.ToArray()));
        last=key;
        seen=now;
    }

    internal delegate void Consume(Prompt cue,long relativeUs,ReadOnlySpan<float> pair);
    internal bool Complete(long now,bool check,Consume accept)
    {
        if(invalid || sealedClip)return false;
        sealedClip=true;
        try
        {
            long end=begin+Prompt.SpanMs*1000L;
            if(now<end || now<seen || now-end>=Ticket.Deadline || last==default ||
               end-last.ArrivalUs>=Ticket.Deadline || frames.Count<72 || cue.Check!=check ||
               !Prompt.Plan().Contains(cue))return false;
            foreach(var row in frames)accept(cue,row.Key.ArrivalUs-begin,row.Image);
            return true;
        }
        finally{Dispose();}
    }
    public void Dispose()
    {
        foreach(var row in frames)Array.Clear(row.Image);
        frames.Clear();
        invalid=true;
        last=default;
    }
}
