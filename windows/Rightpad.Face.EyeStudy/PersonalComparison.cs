namespace Rightpad.Face.EyeStudy;

internal enum StudyMethod
{
    Standard70, Geometry50, Geometry80, Joint80,
    Template, Linear, TemplateLocal, LinearLocal
}

// No prompt, event boundaries, intention, date or session identifier.
internal readonly record struct PersonalFrame(long Seq, long Us, long AgeUs, Gaps Left, Gaps Right,
    EyeScores Blink, EyeScores Squint)
{
    internal long ArrivalUs => checked(Us + AgeUs);
    // Capture ticks have finer resolution than the study's microsecond clock.
    internal bool CaptureGap { get; init; }
    internal Signals SignalsAt(long ms) =>
        new(new(ms, Left, Right), Blink.L, Blink.R, Squint.L, Squint.R);
}

internal readonly record struct StudyReading(string State, Side Vote = Side.None, bool Available = true,
    bool Terminal = false);

internal sealed record StudyTick(long Seq, long Us, long ArrivalUs, long? OnsetUs, bool Recovered,
    StudyReading[] Readings, PersonalFeatures? Features)
{
    internal StudyReading this[StudyMethod method] => Readings[(int)method];
    internal bool Common => Readings.All(x => x.Available);
}

// A single uninterrupted stream, including pauses between cues. Only the
// retrospective accounting code is allowed to divide it into labelled events.
internal sealed class PersonalComparison
{
    private readonly PersonalReference reference;
    private RightStudy standard;
    private readonly OnsetStudy geometry50 = new(CheckSource.Geometry, 50);
    private readonly OnsetStudy geometry80 = new(CheckSource.Geometry, 80);
    private readonly OnsetStudy? joint;
    private long previousSeq, previousUs = -1, previousArrival = -1, originUs;
    private long? onsetUs;
    private bool stopped, previousRest, ready;
    private PersonalWindow? window;

    internal PersonalComparison(PersonalReference reference)
    {
        this.reference = reference;
        standard = NewStandard();
        if (reference.Center != null) joint = new(CheckSource.RelativeJoint, 80, reference.Center);
    }

    private RightStudy NewStandard() => new(reference.Geometry, reference.Standard, RightPlan.Standard70);

    internal void Stop()
    {
        stopped = true;
        window = null;
        ready = false;
    }

    private static StudyReading Read(OnsetStudy? method, OnsetFrame frame)
    {
        if (method == null) return new("NoReference", Available: false, Terminal: true);
        var result = method.Step(frame);
        return new(result.Gate.ToString(), result.Candidate,
            result.Gate is not (OnsetGate.Interrupted or OnsetGate.Missing),
            result.Gate is OnsetGate.Interrupted or OnsetGate.Missing or OnsetGate.Expired
                or OnsetGate.Bilateral or OnsetGate.Reopening or OnsetGate.Reversal
                or OnsetGate.CatchUp or OnsetGate.Reported);
    }

    private StudyReading ReadStandard(Signals s, Pair p, bool interrupted)
    {
        if (!reference.StandardReady) return new("NoReference", Available: false, Terminal: true);
        if (interrupted)
        {
            standard = NewStandard();
            return new("Interrupted", Available: false, Terminal: true);
        }
        Side vote = standard.Step(s);
        var gate = standard.StandardGate;
        bool valid = p.Valid && s.BlinkValid &&
            gate is not (Gate.NoBaseline or Gate.NoReference or Gate.Gap or Gate.MissingSquint);
        return new(gate.ToString(), vote, valid, vote != Side.None ||
            gate is Gate.Missing or Gate.Gap or Gate.Conflict or Gate.NoBaseline or Gate.InvalidBlink
                or Gate.BothClosed or Gate.Reopening or Gate.Expired or Gate.Reversal);
    }

    internal StudyTick Step(PersonalFrame sample)
    {
        if (stopped) throw new InvalidOperationException("Study stopped");
        long us = sample.Us;
        if (sample.Seq <= previousSeq || us <= previousUs || sample.AgeUs < 0 ||
            sample.AgeUs > long.MaxValue - us || sample.ArrivalUs < previousArrival)
        {
            Stop();
            throw new InvalidDataException("Invalid capture or delivery order");
        }

        if (previousUs < 0) originUs = us;
        long ms = (us - originUs) / 1000;
        bool collision = previousUs >= 0 && (previousUs - originUs) / 1000 == ms;
        bool cut = sample.CaptureGap || sample.AgeUs > 100_000 || previousUs >= 0 &&
            (us - previousUs > 50_000 || sample.Seq != previousSeq + 1);
        previousUs = us;
        previousSeq = sample.Seq;
        previousArrival = sample.ArrivalUs;

        var s = sample.SignalsAt(ms);
        var p = reference.Geometry.Read(s.Frame, true);
        var frame = new OnsetFrame(sample.Seq, us, sample.AgeUs, p, sample.Blink, Squint: sample.Squint,
            CaptureGap: sample.CaptureGap);
        StudyReading[] readings =
        [
            ReadStandard(s, p, cut || collision),
            Read(geometry50, frame), Read(geometry80, frame), Read(joint, frame),
            default, default, default, default
        ];

        bool full = p.L.Status == Status.Full && p.R.Status == Status.Full;
        bool rest = !cut && full && p.Relaxed && s.BlinkValid && s.SquintValid;
        bool recovered = rest && previousRest;
        previousRest = rest;
        // Common direction-free timing marker only. Never starts any of the
        // original methods. Keep the original onset across a lost measurement.
        if (recovered) onsetUs = null;
        else if (!cut && p.Valid && p.Peak >= 35) onsetUs ??= us;

        string gate;
        PersonalFeatures? features = null;
        if (cut) gate = "Interrupted";
        else if (reference.Center == null) gate = "NoReference";
        else if (!full || !s.BlinkValid || !s.SquintValid) gate = "Missing";
        else if (rest) gate = recovered ? "Ready" : "Waiting";
        else if (!ready) gate = "Locked";
        else if (window == null && p.Peak < 35) gate = "Ready";
        else
        {
            window ??= new PersonalWindow(us);
            (gate, features) = window.Add(us, p, s, reference);
        }
        bool valid = gate is not ("Interrupted" or "NoReference" or "Missing");
        if (gate != "Pending")
        {
            ready = gate == "Ready";
            window = null;
        }

        StudyReading Score(bool template, bool local)
        {
            if (features is not { } x)
                return new(gate, Available: valid, Terminal: gate is not ("Ready" or "Waiting" or "Locked" or "Pending"));
            var vote = template ? x.Template(local) : x.Linear(local);
            if (vote == Side.Left && p.MaxDifference <= -6 || vote == Side.Right && p.MinDifference >= 6)
                return new("Conflict", Terminal: true);
            return new(vote == Side.None ? "Abstain" : "Reported", vote, Terminal: true);
        }
        readings[(int)StudyMethod.Template] = Score(true, false);
        readings[(int)StudyMethod.Linear] = Score(false, false);
        readings[(int)StudyMethod.TemplateLocal] = Score(true, true);
        readings[(int)StudyMethod.LinearLocal] = Score(false, true);
        return new(sample.Seq, us, sample.ArrivalUs, onsetUs, recovered, readings, features);
    }
}
