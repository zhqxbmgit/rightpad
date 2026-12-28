using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal enum PairState { Uncommanded, Unconfirmed, Interrupted, Crossing, Missing, Multiple, Outside, Candidate }
internal readonly record struct ChangeSpan(long Start,long Recovery,bool Broken);
internal readonly record struct Pair(long Start,long End,Side Prompt,PairState State,int Changes,
    long? UniqueOnset,Side? ConfirmedSide);

internal static class Pairing
{
    internal const string Rule="synthetic-p3a/1";
    // Require usable *measurements* before asking for an action. Never require
    // a detector to report, or require uninterrupted eye opening.
    internal static bool HasControl(IReadOnlyList<Observation> rows,long shown)
    {
        long covered=0,lastGood=0;
        Sample? previous=null;
        foreach(var (frame,view) in rows)
        {
            if (frame.Received>shown) break;
            if (frame.At<Clock.T(15000) || view.Reject(frame)!=null || frame.Received-frame.At>=Clock.T(100))
            {
                previous=null;
                continue;
            }
            if (previous!=null && frame.Seq==previous.Seq+1 && frame.At-previous.At<=Clock.T(50))
                covered+=frame.At-previous.At;
            lastGood=frame.At;
            previous=frame;
        }
        return covered>=Clock.T(1000) && shown-lastGood<Clock.T(100);
    }
    internal static void Validate(IReadOnlyList<Observation> rows,Notes notes,bool pending=false)
    {
        if (rows.Count is <1 or >4096 || notes.Cues.Length!=6 ||
            (!pending && notes.Answer is not (Review.Followed or Review.Uncertain)) ||
            notes.End<Clock.T(50000) || notes.End>Clock.T(55000) ||
            rows[0].Frame.At>Clock.T(50) || rows[^1].Frame.Received>notes.End ||
            notes.End-rows[^1].Frame.At>Clock.T(50))
            throw new InvalidDataException("Incomplete observation");
        foreach(var side in new[]{Side.None,Side.Left,Side.Right})
            if (notes.Cues.Count(c=>c.Task==side)!=2) throw new InvalidDataException("Display balance");
        if (notes.Cues[0].Shown<Clock.T(20000)) throw new InvalidDataException("Truncated control");
        for(int i=0;i<6;i++)
        {
            long length=(i<5?notes.Cues[i+1].Shown:notes.End)-notes.Cues[i].Shown;
            if (length<Clock.T(4800) || length>Clock.T(5200)) throw new InvalidDataException("Display timing");
        }
        Sample? last=null;
        foreach(var o in rows)
        {
            Samples.ValidateFrame(o.Frame,last);
            if (o.Scene.Track<=0 || o.Scene.Track!=rows[0].Scene.Track) throw new InvalidDataException("Track");
            last=o.Frame;
        }
        if (!HasControl(rows,notes.Cues[0].Shown)) throw new InvalidDataException("Unusable control");
    }

    // Direction-free constructed change marker. No classifier, display schedule,
    // user answer or per-session identifier. Not a real-eye decision threshold.
    internal static ChangeSpan[] Scan(IReadOnlyList<Observation> rows)
    {
        List<ChangeSpan> spans=[];
        int relaxed=0;
        long? onset=null,blocked=0;
        Observation? prior=null;
        foreach(var input in rows)
        {
            var (f,v)=input;
            bool gap=prior is {} last && (f.Seq!=last.Frame.Seq+1 ||
                f.At-last.Frame.At>Clock.T(50) || v.Track!=last.Scene.Track || v.Jump(last.Scene)!=null);
            bool bad=v.Reject(f)!=null || f.Received-f.At>=Clock.T(100);
            if (bad || gap)
            {
                blocked??=onset??(prior?.Frame.At+1??0);
                onset=null;
                relaxed=0;
            }
            prior=input;
            if (bad) continue;
            bool quiet=f.Left.Score<=30 && f.Right.Score<=30 && f.Left.BandPct>=18 && f.Right.BandPct>=18;
            bool change=f.Left.Score>=35 || f.Right.Score>=35 || f.Left.BandPct<=16 || f.Right.BandPct<=16;
            relaxed=quiet ? Math.Min(2,relaxed+1) : 0;
            if (relaxed==2)
            {
                if (blocked is {} b) spans.Add(new(b,f.At,true));
                else if (onset is {} start) spans.Add(new(start,f.At,false));
                blocked=onset=null;
            }
            else if (blocked==null && change) onset??=f.At;
        }
        if ((blocked??onset) is {} tail) spans.Add(new(tail,long.MaxValue,true));
        return spans.ToArray();
    }

    // Half-open display intervals. Only the retrospective join sees the cues.
    internal static Pair[] Match(ChangeSpan[] spans,Notes notes)
    {
        Pair Window(long from,long to,Side task)=>Join(spans,notes.Answer,from,to,task);
        List<Pair> result=[Window(Clock.T(3000),Clock.T(15000),Side.None),
            Window(Clock.T(15000),notes.Cues[0].Shown,Side.None)];
        for(int i=0;i<6;i++)
            result.Add(Window(notes.Cues[i].Shown,i==5?notes.End:notes.Cues[i+1].Shown,notes.Cues[i].Task));
        return result.ToArray();
    }

    internal static Pair Join(ChangeSpan[] spans,Review answer,long from,long to,Side task)
    {
            var overlap=spans.Where(s=>s.Start<to && s.Recovery>=from).ToArray();
            var starts=overlap.Where(s=>!s.Broken && s.Start>=from && s.Recovery<to).ToArray();
            long? only=starts.Length==1 ? starts[0].Start : null;
            var state=overlap.Any(s=>s.Broken) ? PairState.Interrupted :
                overlap.Any(s=>s.Start<from || s.Recovery>=to) ? PairState.Crossing :
                task==Side.None ? PairState.Uncommanded :
                answer!=Review.Followed ? PairState.Unconfirmed :
                starts.Length==0 ? PairState.Missing : starts.Length>1 ? PairState.Multiple :
                only-from<Clock.T(200) || only-from>Clock.T(2000) ? PairState.Outside : PairState.Candidate;
            return new(from,to,task,state,starts.Length,only,state==PairState.Candidate ? task : null);
    }
}
