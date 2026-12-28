using static Rightpad.Face.EyeStudy.Checks;

namespace Rightpad.Face.EyeStudy;

// Labels, prompts and grouping enter only after the continuous run is finished.
internal sealed record PersonalResult(StudySession Session, StudyEvent Event, StudyMethod Method,
    StudyTick[] Ticks)
{
    internal StudyTick[] Votes { get; } = Ticks.Where(t => t[Method].Vote != Side.None).ToArray();
    internal bool Common => Ticks.All(t => t.Common);
    internal int Valid => Ticks.Count(t => t[Method].Available);
    internal long? Onset => Ticks.FirstOrDefault(t => t.OnsetUs != null)?.OnsetUs;
    internal StudyTick? Recovery => Onset is long start ? Ticks.FirstOrDefault(t => t.Us > start && t.Recovered) : null;
    private StudyTick? Terminal => Ticks.FirstOrDefault(t => t[Method].Terminal);
    internal StudyTick? Decision => Votes.FirstOrDefault() ??
        (Terminal is { OnsetUs: not null } t && t[Method].State is not ("NoBaseline" or "NoReference") ? t : null);
    // An invalid sample can end the attempt. Its timestamp explains that
    // decision but it cannot extend the usable evidence.
    internal StudyTick? Evidence => Decision is { } d
        ? Ticks.LastOrDefault(t => t.Us >= d.OnsetUs && t.Us <= d.Us && t[Method].Available) : null;
    internal Side Vote => Votes.Length == 0 ? Side.None : Votes[0][Method].Vote;
    internal bool Hit => Outcome == "Hit";
    internal string Outcome => Event.Intent == Side.None
        ? Vote != Side.None ? "False" : Valid < Ticks.Length ? "Unavailable" : "Quiet"
        : Vote != Side.None ? Vote != Event.Intent ? "Wrong" : Votes.Length > 1 ? "Repeated" : "Hit"
        : Valid < Ticks.Length ? "Unavailable" : Onset == null ? "Missed" : "Refused";

    internal string Reason => (Decision ?? Terminal) is { } d ? d[Method].State
        : Onset == null ? "NoOnset" : Ticks.LastOrDefault(t => t.OnsetUs != null &&
            t[Method].State is not ("Waiting" or "Rest" or "Locked"))?[Method].State ?? "Locked";

    internal static string Budgets(long? value) => value switch
    {
        < 0 => throw new InvalidDataException("A preparation failure cannot have an action latency"),
        null => "", <= 50_000 => "within50", <= 80_000 => "within80", <= 100_000 => "within100", _ => "over100"
    };

    internal const string Header = "Day,Session,Event,Cue,Intent,Method,Outcome,Vote,Reason,Votes,Valid,Common,Frames," +
        "OnsetUs,DecisionUs,CheckedSeq,CheckedUs,AgeUs,LatestSeq,LatestUs,EvidenceDelayUs,DeliveryDelayUs,EvidenceBudget,DeliveryBudget," +
        "RecoveredUs,LastSeenUs,OtherVotes_side_seq_capture_delivery";

    internal string Csv()
    {
        StudyTick? d = Decision;
        var last = Evidence;
        long? evidence = last?.Us - d?.OnsetUs, delivery = d?.ArrivalUs - d?.OnsetUs;
        var extra = Votes.Skip(1).Select(t => $"{t[Method].Vote}/{t.Seq}/{t.Us}/{t.ArrivalUs}");
        return $"{Session.Day},{Session.Id},{Event.Name},{Event.Cue ?? Event.Intent},{Event.Intent},{Method}," +
            $"{Outcome},{Vote},{Reason},{Votes.Length},{Valid},{Ticks.Count(t => t.Common)},{Ticks.Length}," +
            $"{d?.OnsetUs ?? Onset},{d?.ArrivalUs},{d?.Seq},{d?.Us},{d?.ArrivalUs - d?.Us},{last?.Seq},{last?.Us},{evidence},{delivery}," +
            $"{Budgets(evidence)},{Budgets(delivery)},{Recovery?.Us},{Ticks[^1].Us},{string.Join('|', extra)}";
    }
}

internal static class PersonalReport
{
    internal static StudyTick[] Run(PersonalFrame[] frames, PersonalReference reference)
    {
        var comparison = new PersonalComparison(reference);
        var ticks = new StudyTick[frames.Length];
        for (int i = 0; i < frames.Length; i++) ticks[i] = comparison.Step(frames[i]);
        comparison.Stop();
        return ticks;
    }

    internal static PersonalResult[] Evaluate(StudySession session)
    {
        var frames = session.Stream();
        var ticks = Run(frames, new PersonalReference(session.Cycles, session.Rest));
        List<PersonalResult> results = [];
        int offset = 0;
        foreach (var e in session.Events)
        {
            var segment = ticks[offset..(offset + e.Points.Length)];
            foreach (var method in Enum.GetValues<StudyMethod>())
            {
                var row = new PersonalResult(session, e, method, segment);
                foreach (var t in row.Votes)
                    Require(t[method].Available && t.OnsetUs <= t.Us && t.Us <= t.ArrivalUs, "candidate timing");
                results.Add(row);
            }
            offset += segment.Length;
        }
        Require(offset == ticks.Length, "account for the entire session");
        return results.ToArray();
    }

    private static void Timeline(PersonalResult[] rows)
    {
        var methods = Enum.GetValues<StudyMethod>();
        Console.WriteLine("FRAME,Session,Event,Seq,CaptureUs,ArrivalUs,OnsetUs,ElapsedUs,CaptureBudget,DeliveryBudget," +
            "Common,Recovered,Gap,Blink,Squint,Inner,Outer," + string.Join(',', methods));
        int count = 0;
        foreach (var row in rows.Where(r => r.Method == StudyMethod.Standard70))
        foreach (var t in row.Ticks)
        {
            long? elapsed = t.Us - t.OnsetUs;
            string features = t.Features is { } f ? $"{f.Gap:F6},{f.Blink:F6},{f.Squint:F6},{f.Inner:F6},{f.Outer:F6}" : ",,,,";
            string State(StudyMethod m) => $"{t[m].State}/{t[m].Vote}/{(t[m].Available ? 1 : 0)}";
            Console.WriteLine($"FRAME,{row.Session.Id},{row.Event.Name},{t.Seq},{t.Us},{t.ArrivalUs},{t.OnsetUs},{elapsed}," +
                $"{PersonalResult.Budgets(elapsed)},{PersonalResult.Budgets(t.ArrivalUs - t.OnsetUs)}," +
                $"{t.Common},{t.Recovered},{features},{string.Join(',', methods.Select(State))}");
            count++;
        }
        Console.WriteLine($"FRAMES {count}");
    }

    internal static void Print(PersonalResult[] rows)
    {
        Timeline(rows);
        Console.WriteLine($"EVENT,{PersonalResult.Header}");
        foreach (var row in rows)
        {
            string csv = row.Csv();
            Require(csv.Count(c => c == ',') == PersonalResult.Header.Count(c => c == ','), "event columns");
            Console.WriteLine($"EVENT,{csv}");
        }
        Console.WriteLine($"ROWS {rows.Length}");
        foreach (bool common in new[] { false, true })
        {
            var scope = common ? "common" : "all";
            foreach (var group in rows.Where(r => !common || r.Common).GroupBy(r => r.Method))
            {
                int Count(string outcome) => group.Count(r => r.Outcome == outcome);
                int n = group.Count();
                int total = new[] { "Hit", "Repeated", "Wrong", "False", "Quiet", "Unavailable", "Missed", "Refused" }.Sum(Count);
                Require(total == n, "one result per event per method");
                int lost = group.Count(r => r.Outcome == "Unavailable" && r.Event.Intent != Side.None);
                int repeats = group.Sum(r => Math.Max(0, r.Votes.Length - 1));
                int late = group.Count(r => r.Hit && r.Decision!.Us - r.Decision.OnsetUs > 80_000);
                int slow = group.Count(r => r.Hit && r.Decision!.ArrivalUs - r.Decision.OnsetUs > 80_000);
                Console.WriteLine($"SUMMARY {scope} {group.Key} events={n} valid={group.Sum(r => r.Valid)}/{group.Sum(r => r.Ticks.Length)} " +
                    $"hit={Count("Hit")} left={group.Count(r => r.Hit && r.Vote == Side.Left)} right={group.Count(r => r.Hit && r.Vote == Side.Right)} " +
                    $"wrong={Count("Wrong")} repeated={Count("Repeated")} extra={repeats} refused={Count("Refused")} missed={Count("Missed")} " +
                    $"unavailableActive={lost} unavailableIdle={Count("Unavailable")-lost} false={Count("False")} quiet={Count("Quiet")} " +
                    $"hitEvidenceOver80={late} hitDeliveryOver80={slow}");
            }
            foreach (var (baseline, local) in new[] { (StudyMethod.Template, StudyMethod.TemplateLocal),
                         (StudyMethod.Linear, StudyMethod.LinearLocal), (StudyMethod.Geometry80, StudyMethod.LinearLocal),
                         (StudyMethod.Joint80, StudyMethod.LinearLocal), (StudyMethod.Standard70, StudyMethod.LinearLocal) })
            {
                var pairs = rows.Where(r => (!common || r.Common) && (r.Method == baseline || r.Method == local))
                    .GroupBy(r => (r.Session.Id, r.Event.Name))
                    .Select(g => (A: g.Single(r => r.Method == baseline), B: g.Single(r => r.Method == local))).ToArray();
                Console.WriteLine($"CHANGE {scope} {baseline}->{local} added={pairs.Count(x => !x.A.Hit && x.B.Hit)} " +
                    $"lost={pairs.Count(x => x.A.Hit && !x.B.Hit)} newFalse={pairs.Count(x => x.A.Outcome != "False" && x.B.Outcome == "False")}");
            }
        }
    }
}
