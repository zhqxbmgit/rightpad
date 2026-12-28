using static Rightpad.Face.Natural.Clock;
using Row=Rightpad.Face.Natural.CandidateReview.Row;
using Window=Rightpad.Face.Natural.CandidateReview.View;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

// Pooled transitions only. The same block supplies both sides of every
// comparison, including when neither method reported anything.
internal static class SidePairs
{
    private struct Counts
    {
        private int kept,lost,added;
        internal void Add(bool before,bool after)
        {
            if(before && after) kept++;
            else if(before) lost++;
            else if(after) added++;
        }
        internal readonly string Changes=>$"{lost}/{added}";
        internal readonly string All=>$"{kept}/{Changes}";
    }

    private static string Active(Row[] rows,Side target,Candidate before,Candidate after)
    {
        Counts sole=default,wrong=default,multi=default,either=default;
        int origin=0,slower=0,earlyToLate=0;
        foreach(var row in rows.Where(r=>r.Block.Group==target))
        {
            long from=row.Block.Start,to=from+T(2500);
            var first=new Window(row,before,from,to);
            var second=new Window(row,after,from,to);
            var a=first.Inside;
            var b=second.Inside;
            bool oldSole=first.Sole,newSole=second.Sole;
            sole.Add(oldSole,newSole);
            // A second clean result can come from a different contraction.
            // Only compare arrival times for a shared, known origin.
            if(oldSole && newSole && a[0].Origin is {} at && b[0].Origin==at)
            {
                origin++;
                if(b[0].Delivered>a[0].Delivered) slower++;
                if(first.Early && !second.Early) earlyToLate++;
            }
            bool oldWrong=a.Any(p=>p.Side!=target),newWrong=b.Any(p=>p.Side!=target);
            wrong.Add(oldWrong,newWrong);
            multi.Add(a.Length>1,b.Length>1);
            // Mixed windows contribute to both categories but only once here.
            either.Add(oldWrong || a.Length>1,newWrong || b.Length>1);
        }
        return $"{target} soleKeep/Lost/New={sole.All} sameOrigin={origin} slower={slower} earlyToLate={earlyToLate} "+
            $"blocked/new wrong={wrong.Changes} multi={multi.Changes} either={either.Changes}";
    }

    private static string Natural(Row[] rows,Side side,Candidate before,Candidate after)
    {
        Counts counts=default;
        foreach(var row in rows)
        {
            long from=row.Block.Gate,to=row.Block.End;
            var first=new Window(row,before,from,to);
            var second=new Window(row,after,from,to);
            var unmatched=second.Inside.Where(p=>p.Side==side).Select(p=>p.Origin).ToList();
            // Consume each matching pulse once. No cross-block matching of
            // repeated clocks and no matching on an unknown origin.
            foreach(var pulse in first.Inside.Where(p=>p.Side==side))
                counts.Add(true,pulse.Origin.HasValue && unmatched.Remove(pulse.Origin));
            foreach(var _ in unmatched) counts.Add(false,true);
        }
        return counts.All;
    }

    internal static string[] Describe(Row[] active,Row[] quiet,Candidate before,Candidate after)
    {
        string prefix=$"paired {before}->{after} ";
        return [
            prefix+Active(active,Side.Left,before,after),
            prefix+Active(active,Side.Right,before,after),
            prefix+$"natural keep/lost/new Left={Natural(quiet,Side.Left,before,after)} "+
                $"Right={Natural(quiet,Side.Right,before,after)}"
        ];
    }
}
