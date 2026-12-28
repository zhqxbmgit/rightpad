using Rightpad.Face.Binocular;
using static Rightpad.Face.Binocular.Intent;

namespace Rightpad.Face.Tcn;

internal enum Phase { Rest, Left, Right, Block, ReleaseLeft, ReleaseRight, Moving, Uncertain }

internal static class Classifier
{
    internal static Phase Read(ReadOnlySpan<float> logits)
    {
        if(logits.Length!=7) throw new InvalidDataException("Phases");
        int top=0;
        for(int i=0;i<7;i++)
        {
            if(!float.IsFinite(logits[i]))throw new InvalidDataException("Phase output");
            if(logits[i]>logits[top])top=i;
        }
        double sum=0;
        foreach(float x in logits)sum+=Math.Exp(x-logits[top]);
        // An ambiguous first movement must never count as an onset. Only
        // explicit bilateral evidence cancels the entire prepared cycle.
        if(top==3 && 1/sum>=.50)return Phase.Block;
        if(Math.Exp(logits[3]-logits[top])/sum>=.22)return Phase.Uncertain;
        double min=top is 1 or 2 ? .70 : .58;
        return 1/sum>=min?(Phase)top:Phase.Uncertain;
    }
}

internal enum Reason { Waiting, Ambiguous, Veto, Conflict, Timeout, Hold, Close, Gap }

internal readonly record struct Decision(Intent Light,Intent Start=None);

// Only the phase head can supply motion evidence. The output here is an
// in-memory lamp. No timer, previous cue or reference prediction can fire it.
internal sealed class Cycle
{
    private Intent latched,candidate,lit,releaseSide,previous;
    private int rests,release,consecutive;
    private bool armed,returning,approach,hadRest,withheld;
    private int freshMotion;
    private long readyAt,previousAt,last;
    private Reason locked;
    internal int[] Denied {get;}=new int[8];
    internal int ByReturn {get;private set;}
    internal int AfterWithheld {get;private set;}
    internal int ByRest {get;private set;}
    internal bool Idle=>lit==None && candidate==None && latched==None && !armed &&
        last==0 && previous==None && !returning && release==0 && rests==0 && !hadRest && !withheld;

    private void Drop(Reason why)
    {
        locked=why;
        armed=returning=approach=withheld=false;
        freshMotion=0;
        readyAt=0;
        rests=release=consecutive=0;
        candidate=lit=latched=releaseSide=None;
    }
    internal void Break()
    {
        Drop(Reason.Gap);
        hadRest=false;
        previous=None;
        last=previousAt=0;
    }

    internal Decision Receive(long at,Phase phase)
    {
        if(at<=last) {Break();return default;}
        if(last!=0 && at-last>=Ticket.Deadline)Break();
        last=at;
        if(phase==Phase.Block) {Drop(Reason.Veto);return default;}
        if(phase==Phase.Rest)
        {
            freshMotion=0;
            lit=candidate=None;
            consecutive=release=0;
            if(++rests>=2)
            {
                latched=releaseSide=None;
                armed=hadRest=true;
                returning=approach=withheld=false;
                readyAt=at;
            }
            return default;
        }
        rests=0;
        if(phase is Phase.ReleaseLeft or Phase.ReleaseRight)
        {
            lit=candidate=None;
            consecutive=0;
            var side=phase==Phase.ReleaseLeft?Left:Right;
            if(latched!=side)
            {
                Drop(Reason.Conflict);
                return default;
            }
            releaseSide=side;
            freshMotion=0;
            if(++release>=(withheld?3:2))
            {
                returning=true;
                readyAt=at;
                approach=false;
            }
            return default;
        }
        release=0;
        if((armed||returning) && at-readyAt>420_000)Drop(Reason.Timeout);
        if(phase is Phase.Moving or Phase.Uncertain)
        {
            // A weak patch cuts the onset. A return only becomes actionable
            // after a NEW approach. Resuming a sustained hold never suffices.
            lit=candidate=None;
            consecutive=0;
            if(!returning)releaseSide=None;
            if(phase==Phase.Moving && returning && releaseSide==latched)
                approach=++freshMotion>=(withheld?2:1);
            else freshMotion=0;
            return default;
        }
        if(phase is not (Phase.Left or Phase.Right)) {Drop(Reason.Ambiguous);return default;}
        var sideNow=phase==Phase.Left?Left:Right;
        if(lit==sideNow)
        {
            previousAt=at;
            return new(lit);
        }
        if(lit!=None || candidate!=None && candidate!=sideNow)Drop(Reason.Conflict);
        if(candidate==None)
        {
            candidate=sideNow;
            consecutive=0;
            if(returning && !approach) return UnconfirmedReturn();
        }
        // A single strong frame during an offset blink is insufficient.
        if(++consecutive!=3)return default;
        if(!armed && !(returning && approach))
        {
            Denied[(int)locked]++;
            if(locked==Reason.Veto && hadRest && latched==None)
            {
                // Never replay the vetoed closure. Observe its side only so a
                // later complete release can delimit a separate new action.
                // Require three releases plus two fresh approach frames.
                latched=sideNow;
                withheld=true;
            }
            else if(latched==sideNow)
            {
                returning=approach=false;
                previousAt=at;
            }
            else Drop(Reason.Conflict);
            return default;
        }
        // Never defer a blocked action until a timer expires.
        if(previous==sideNow && at-previousAt<=120_000)
        {
            Denied[(int)Reason.Close]++;
            Drop(Reason.Close);
            return default;
        }
        if(returning)
        {
            ByReturn++;
            if(withheld)AfterWithheld++;
        }
        else ByRest++;
        Drop(Reason.Hold);
        latched=previous=lit=sideNow;
        previousAt=at;
        return new(lit,lit);
    }

    private Decision UnconfirmedReturn()
    {
        // Resuming the old side without a new approach invalidates its
        // partial recovery, even if the resumed pulse only lasts one frame.
        returning=false;
        releaseSide=None;
        consecutive=1;
        return default;
    }
}
