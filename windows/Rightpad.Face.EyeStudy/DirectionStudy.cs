namespace Rightpad.Face.EyeStudy;

internal enum Method { ThreeOnly, WithPairs, Personal }
internal enum Side { None, Left, Right }
internal enum Phase { Unknown, Rest, Closing, Recovering }
internal readonly record struct Observation(Pair Pair, Phase Phase, Side Candidate);

// Synthetic study constants only. This does not execute or configure FaceEvaluator.
internal sealed class DirectionStudy
{
    private readonly Aperture left, right;
    private readonly Range[] natural = new Range[2];

    private struct Range
    {
        public int Cycles;
        public bool Seen;
        public double Min, Max;
        public void Include(double min, double max)
        {
            Seen = true;
            // Include zero too. Symmetric closure is never directional evidence.
            Min = Math.Min(Min, min);
            Max = Math.Max(Max, max);
        }
    }

    private sealed class Motion
    {
        private long last = -1;
        private bool armed, reopening;
        private double peakL, peakR;

        internal void PrimeRest() => armed = true;

        public Phase Advance(long ms, Pair pair)
        {
            if (ms <= last) { armed = false; throw new InvalidDataException("Capture order"); }
            bool gap = last >= 0 && ms - last > 50;
            last = ms;
            if (gap || !pair.Valid) armed = false;
            if (pair.Relaxed)
            {
                armed = true;
                reopening = false;
                peakL = peakR = 0;
                return Phase.Rest;
            }
            if (!armed) return Phase.Unknown;
            peakL = Math.Max(pair.L.Closure, peakL);
            peakR = Math.Max(pair.R.Closure, peakR);
            if (peakL - pair.L.Closure > 5 || peakR - pair.R.Closure > 5) reopening = true;
            return reopening ? Phase.Recovering : Phase.Closing;
        }
    }

    public DirectionStudy(IEnumerable<Frame> rest, IEnumerable<Frame> ordinary)
    {
        (left, right) = Aperture.Prepare(rest);
        foreach (var frame in Aperture.Ordered(ordinary)) Learn(frame);
        Freeze();
    }

    internal DirectionStudy(Aperture.Preparation rest)
    {
        left = rest.Build(0);
        right = rest.Build(1);
    }

    internal Pair Read(Frame f, bool partial) =>
        new(left.Read(f.Left, partial), right.Read(f.Right, partial));

    // Overlapping bands protect the 80% boundary. A long plateau cannot
    // replace several independent, fully observed rest-to-rest excursions.
    internal static bool InBand(int i, double peak) => i == 0 ? peak <= 83 : peak >= 77;
    internal const int MinimumCycles = 3;

    private readonly Motion referenceMotion = new();
    private readonly Range[] pending = new Range[2];
    private long previous = -1;
    private bool frozen;

    internal void Learn(Frame f)
    {
        if (frozen) throw new InvalidOperationException("Frozen reference");
        var pair = Read(f, false);
        Phase phase = referenceMotion.Advance(f.Ms, pair);
        if (previous >= 0 && f.Ms - previous > 50) Array.Clear(pending);
        previous = f.Ms;
        if (phase == Phase.Rest)
        {
            for (int i = 0; i < 2; ++i)
                if (pending[i].Seen)
                {
                    IncludeCycle(i, pending[i].Min, pending[i].Max);
                }
        }
        if (phase is Phase.Rest or Phase.Unknown) Array.Clear(pending);
        if (phase != Phase.Closing || pair.Peak < 60) return;
        for (int i = 0; i < 2; ++i)
            if (InBand(i, pair.Peak))
            {
                pending[i].Include(pair.MinDifference, pair.MaxDifference);
            }
    }

    internal void IncludeCycle(int band, double min, double max)
    {
        if (frozen) throw new InvalidOperationException("Frozen reference");
        natural[band].Include(min, max);
        natural[band].Cycles++;
    }

    internal void Freeze()
    {
        Array.Clear(pending);
        frozen = true;
    }

    public int Cycles(int band) => natural[band].Cycles;

    private Side Compare(Pair p, Method method, out Gate reason)
    {
        reason = Gate.Shallow;
        if (p.Peak < 60) return Side.None;
        reason = Gate.Natural;
        double lower = -12, upper = 12;
        if (method == Method.Personal)
        {
            lower = -6;
            upper = 6;
            for (int i = 0; i < 2; ++i)
            {
                if (!InBand(i, p.Peak)) continue;
                if (natural[i].Cycles < MinimumCycles) { reason = Gate.NoReference; return Side.None; }
                lower = Math.Min(lower, natural[i].Min - 5);
                upper = Math.Max(upper, natural[i].Max + 5);
            }
        }
        // Even the least favourable retained point combination must agree.
        if (p.MinDifference > upper) return Side.Left;
        if (p.MaxDifference < lower) return Side.Right;
        return Side.None;
    }

    public Trial Start(Method method, int waitMs = 70) =>
        frozen ? new(this, method, waitMs) : throw new InvalidOperationException("Learning");

    // Emits at most one observation per excursion. There is no held state
    // or output here. Unknown data cannot qualify as a return to rest.
    internal sealed class Trial(DirectionStudy study, Method method, int waitMs)
    {
        private readonly Motion motion = new();
        private Gate? blocked;
        private long last = -1;
        internal Gate Reason { get; private set; } = Gate.NoRest;
        private Side first;
        private long start;
        private int samples;

        internal void PrimeRest()
        {
            if (last >= 0) throw new InvalidOperationException("Trial already started");
            motion.PrimeRest();
        }

        public Observation Step(Frame f)
        {
            var pair = study.Read(f, method != Method.ThreeOnly);
            var phase = motion.Advance(f.Ms, pair);
            bool gap = last >= 0 && f.Ms - last > 50;
            last = f.Ms;
            if (phase == Phase.Rest)
            {
                blocked = null;
                first = Side.None;
                samples = 0;
                Reason = Gate.Rest;
                return new(pair, phase, Side.None);
            }
            if (!pair.Valid)
                blocked = (pair.L.Status, pair.R.Status) switch
                {
                    (Status.NoReference, _) or (_, Status.NoReference) => Gate.NoBaseline,
                    (Status.Disagreement, _) or (_, Status.Disagreement) => Gate.Conflict,
                    _ => Gate.Missing
                };
            else if (gap) blocked = Gate.Gap;
            else if (phase == Phase.Unknown) blocked ??= Gate.NoRest;
            else if (phase == Phase.Recovering) blocked ??= Gate.Reopening;
            else if (Math.Min(pair.L.Closure, pair.R.Closure) >= 90) blocked ??= Gate.BothClosed;

            if (blocked is Gate stop)
            {
                Reason = stop;
                return new(pair, phase, Side.None);
            }
            var side = study.Compare(pair, method, out var reason);
            Reason = reason;
            if (side == Side.None)
            {
                samples = 0;
                return new(pair, phase, Side.None);
            }
            if (first != Side.None && first != side)
            {
                blocked = Reason = Gate.Reversal;
                return new(pair, phase, Side.None);
            }
            first = side;
            if (samples++ == 0) start = f.Ms;
            Reason = Gate.Accumulating;
            if (samples < 3 || f.Ms - start < waitMs) return new(pair, phase, Side.None);
            blocked = Gate.AlreadyReported;
            Reason = side == Side.Left ? Gate.Left : Gate.Right;
            return new(pair, phase, side);
        }
    }
}
