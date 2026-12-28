using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.UnpromptedStudy;

namespace Rightpad.Face.EyeStudy;

// Only the synthetic driver prints individual examples. The observer has no
// data sink, script labels, wall clock or knowledge of the input generator.
internal sealed class UnpromptedReport
{
    private int sessions, changes;
    internal UnpromptedReport()
    {
        Console.WriteLine("SESSION,Session,Frames,SpanUs,CommonFrames,CommonUs,HasCenter,NoBaseline,RawFrames,RawUs,Interruptions,Skips,Gaps,Stale," +
            "MissingScores,MissingPair,Partial,Conflicts,ConflictL,ConflictR,Changes,Armed,Recovered,CommonChanges," +
            "InterruptedChanges,ConflictChanges,BackgroundFrames,Windows,BackgroundOrders,BackgroundAbsP95," +
            "EarlyOrders,EarlyLeft,EarlyRight,EarlyAbsP95,Scores,ScoreLeft,ScoreRight,ScoreAbsP95," +
            "PairedOrders,SignReversals,ConflictAfterScore,FullyObservedScores");
        Console.WriteLine("CHANGE,Session,Index,StartUs,EndUs,Recovered,Ready,Common,CutUs,LossUs,ConflictUs,BilateralUs,RelaxedUs," +
            "EarlyCaptureUs,EarlyDeliveryUs,EarlyOrder,LocalGate,GateCaptureUs,ScoreCaptureUs,ScoreDeliveryUs,ScoreOrder," +
            string.Join(',', Methods));
        Console.WriteLine("METHOD,Session,Method,SpanUs,AvailableUs,AvailableFrames,Changes,ChangesWithVote,CommonChanges," +
            "CommonWithVote,Left,Right,Repeated,DeliveredBy80");
    }

    internal void Add(string session, UnpromptedStudy s, List<UnpromptedChange> items)
    {
        Require(items.Count == s.Changes && items.Count(x => x.Recovered) == s.Recovered &&
            items.Count(x => x.Common) == s.CommonChanges && items.Count(x => x.Order.HasValue) == s.Scored.Count &&
            items.Count(x => x.Prefix.Order.HasValue) == s.Early.Count && s.CommonUs <= s.RawUs &&
            s.RawUs <= s.SpanUs, "change accounting");
        sessions++;
        Console.WriteLine($"SESSION,{session},{s.Frames},{s.SpanUs},{s.CommonFrames},{s.CommonUs}," +
            $"{s.HasCenter},{s.NoBaseline},{s.RawFrames},{s.RawUs},{s.Interruptions}," +
            $"{s.Skips},{s.Gaps},{s.Stale},{s.MissingScores},{s.MissingPair},{s.Partial},{s.Conflicts},{s.ConflictLeft}," +
            $"{s.ConflictRight},{s.Changes},{s.Armed},{s.Recovered},{s.CommonChanges},{s.InterruptedChanges},{s.ConflictChanges}," +
            $"{s.BackgroundFrames},{s.BackgroundWindows},{s.Background.Count},{s.Background.P95:F3}," +
            $"{s.Early.Count},{s.Early.Left},{s.Early.Right},{s.Early.P95:F3}," +
            $"{s.Scored.Count},{s.Scored.Left},{s.Scored.Right},{s.Scored.P95:F3}," +
            $"{s.PairedOrders},{s.SignReversals},{s.ConflictAfterScore},{s.FullyObservedScores}");

        int index = 0;
        foreach (var x in items)
        {
            var p = x.Prefix;
            Require(x.End >= x.Start && (p.Order == null || p.Delivery <= x.Start+80_000 &&
                p.Capture >= x.Start+50_000 && p.Capture <= p.Delivery), "prefix timing");
            Require(x.Order == null || x.Scored >= x.Start+80_000 && x.Received >= x.Scored, "score timing");
            string Vote(StudyMethod m)
            {
                int n = x.Votes[(int)m];
                if (n == 0) return "";
                var first = x.First[(int)m];
                Require(first.Capture >= x.Start && first.Capture <= x.End && first.Arrival >= first.Capture,
                    "candidate timestamp");
                return $"{n}/{first.Side}/{first.Capture}/{first.Arrival}";
            }
            Console.WriteLine($"CHANGE,{session},{++index},{x.Start},{x.End},{x.Recovered},{x.Ready},{x.Common}," +
                $"{x.Cut},{x.Loss},{x.Conflict},{x.Bilateral},{x.Relaxed},{p.Capture},{p.Delivery},{p.Order:F9}," +
                $"{x.Gate},{x.StopUs},{x.Scored},{x.Received},{x.Order:F9},{string.Join(',', Methods.Select(Vote))}");
            changes++;
        }

        foreach (var m in Methods)
        {
            var tally = s.Counts[(int)m];
            Require(tally.Total == items.Sum(x => x.Votes[(int)m]) && tally.Total == tally.Changes+tally.Repeats &&
                tally.CommonChanges == items.Count(x => x.Common && x.Votes[(int)m] != 0) &&
                tally.AvailableUs >= s.CommonUs && tally.AvailableUs <= s.SpanUs, "candidate accounting");
            Console.WriteLine($"METHOD,{session},{m},{s.SpanUs},{tally.AvailableUs},{tally.Frames},{s.Changes}," +
                $"{tally.Changes},{s.CommonChanges},{tally.CommonChanges},{tally.Left},{tally.Right},{tally.Repeats},{tally.Delivered80}");
        }
    }

    internal void Finish()
    {
        Console.WriteLine($"SESSIONS {sessions}");
        Console.WriteLine($"CHANGES {changes}");
        Console.WriteLine($"METHODS {sessions*Methods.Length}");
    }
}
