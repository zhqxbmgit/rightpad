using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// These partial declarations exist only in the offline assembly. They read state,
// never start an episode, reset a reference or implement a second voting rule.
internal sealed partial class SensitiveBlink
{
    internal Probe InspectReplay(bool fresh, string? invalid)
    {
        var gate = !fresh ? invalid ?? "Unavailable" : !armed ? "WaitOpen" : !active ? "Ready" :
            opposite ? "ReverseLocked" : hit != Side.None ? "ReportedLock" : relaxed > 0 ? "Relaxing" :
            candidate != Side.None ? "DirectionSeen" : !strong ? "PeakOrRise" : !lead ? "NoLead" : "Unknown";
        return new(fresh && armed, active, active ? candidate : Side.None, gate, openL, openR);
    }
}

internal sealed partial class SimpleComparison
{
    internal Probe InspectReplay(int row, bool fresh, string? invalid) => methods![row].InspectReplay(fresh, invalid);
}

internal sealed partial class TailTrio
{
    internal Probe Original(int row, bool fresh, string? invalid) => old.InspectReplay(row, fresh, invalid);
}

internal sealed partial class TailLamps
{
    internal Probe InspectReplay(string? invalid)
    {
        bool inChange = primed && (eyeL.Since != 0 || eyeR.Since != 0);
        string state = !valid ? invalid ?? "Unavailable" : !ready ? "Reference" :
            lit != Side.None ? "Lit" : !inChange ? "Ready" : pending == Side.None ? "NoSupport" :
            lastVote != previous ? "NoNewVote" : votes < 3 ? "Votes" : Ms(leadSince,previous) < LeadMs ?
            "DirectionTime" : Ms(pending == Side.Left ? eyeL.Since : eyeR.Since,previous) < HoldMs ?
            "ClosureTime" : "Unknown";
        return new(valid && ready, inChange, pending, state, baseL, baseR, votes, assistedLeft+assistedRight);
    }
}

internal readonly record struct Probe(bool Available, bool Active, Side Direction, string State,
    double BaseL, double BaseR, int Votes = 0, int Assisted = 0);
internal readonly record struct Status(Probe Probe, int Left, int Right, Side Report, bool End,
    bool Reset, bool Rearmed);
internal sealed record Tick(long Seq, long At, long Delivered, bool Started, Status A4, Status L3, Status V5,
    TailMotion.Result? Motion)
{
    internal Status Row(int i) => i switch { 0 => A4, 1 => L3, 2 => V5, _ => throw new ArgumentOutOfRangeException() };
    internal bool Common => Started && A4.Probe.Available && L3.Probe.Available && V5.Probe.Available;
    internal bool Split => Started && (A4.Report != L3.Report || A4.Report != V5.Report);
    internal bool SignalSplit => Started && (A4.Probe.Direction != L3.Probe.Direction ||
        A4.Probe.Direction != V5.Probe.Direction || A4.Probe.Available != V5.Probe.Available ||
        A4.Reset != V5.Reset);
}

// Reserved contract only. No instance, weights or training path in P1.
internal interface IPersonalCandidate
{
    Side? Observe(Sample frame, TailMotion.Result? motion);
}

internal sealed class Replay
{
    private readonly TailLamps hybrid = new(true,true);
    private readonly TailTrio trio = new();
    private readonly TailMotion motion = new(allowPartial:true);
    private Tick? previous;
    internal TailLamps.Trace LampState=>hybrid.Inspect();

    internal Tick Step(Sample f)
    {
        var l = f.Left;
        var r = f.Right;
        bool scores = l.Score.HasValue && r.Score.HasValue;
        bool bands = l.BandPct.HasValue && r.BandPct.HasValue;
        bool paired = scores && bands;
        // TailPixels.Pair discards both sites when the primary pair is incomplete.
        var flow = motion.ObserveProfiles(paired ? l.Regions : null, paired ? r.Regions : null,
            Clock.Us(f.At), Clock.Us(f.Measured));
        var reading = new Reading(f.At, scores, [l.Score ?? -1, r.Score ?? -1]);
        hybrid.Add(f.At, reading.Values[0], reading.Values[1], l.BandPct, r.BandPct, f.Received, flow);
        // TailTrio alone converts percent to fractions and chooses the original rows 0 and 3.
        trio.Add(f.Seq, reading, f.Received, hybrid.Read(f.Received));
        var board = trio.Read(f.Received);

        long delta = previous == null ? 0 : f.At - previous.At;
        string? oldBreak = previous != null && f.Seq != previous.Seq + 1 ? "SequenceGap" :
            (Int128)delta * 20 > Stopwatch.Frequency ? "Gap50" :
            (Int128)(f.Received - f.At)*10 > Stopwatch.Frequency ? "Late" : !scores ? "NoScores" : null;
        string? missing = Clock.Ms(f.Received - f.At) >= 100 ? "Late" : !scores ? "NoScores" : !bands ? "NoBands" : null;
        bool resetV5 = Clock.Ms(delta) > 65 || missing != null;

        Status Inspect(int n, Probe p, bool cut)
        {
            if (!board.Started) return new(p with { Available=false, State="Warmup" },0,0,Side.None,false,cut,false);
            var before = previous?.Row(n) ?? default;
            var row = board.Rows[n];
            int dl = row.L - before.Left, dr = row.R - before.Right;
            if (dl < 0 || dr < 0 || dl+dr > 1) throw new InvalidDataException("Bad report edge");
            var pulse = dl == 1 ? Side.Left : dr == 1 ? Side.Right : Side.None;
            bool ended = before.Probe.Active && (!p.Active || cut);
            bool rearmed = p.Available && !p.Active && (before.Probe.Active || !before.Probe.Available || cut);
            return new(p,row.L,row.R,pulse,ended,cut,rearmed);
        }
        return previous = new(f.Seq, f.At, f.Received, board.Started,
            Inspect(0,trio.Original(0,board.Fresh,oldBreak),oldBreak != null),
            Inspect(1,trio.Original(3,board.Fresh,oldBreak),oldBreak != null),
            Inspect(2,hybrid.InspectReplay(missing),resetV5), flow);
    }

    // No names, cue times, truth, playback clock or future frames enter Step.
    internal static Tick[] Run(IEnumerable<Sample> stream)
    {
        var engine = new Replay();
        return stream.Select(engine.Step).ToArray();
    }
}
