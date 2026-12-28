namespace Rightpad.Face.EyeStudy;

// All values are percentages except signed pixel gaps and capture time.
// A missing pair stays missing. Each observation is one synthetic capture.
internal readonly record struct Signals(Frame Frame, double BlinkL, double BlinkR, double SquintL, double SquintR)
{
    internal bool BlinkValid => BlinkL is >=0 and <=100 && BlinkR is >=0 and <=100;
    internal bool SquintValid => SquintL is >=0 and <=100 && SquintR is >=0 and <=100;
    internal double Blink => BlinkL - BlinkR;
    internal double Squint => SquintL - SquintR;
}

internal enum Variant { Gap, BlinkGuard, SquintAssist, RightLead }
internal enum Gate
{
    Rest, NoRest, Gap, Missing, Conflict, NoBaseline, InvalidBlink,
    Shallow, NoReference, BothClosed, Reopening, Expired, Reversal,
    Natural, BlinkOverlap, MissingSquint, SquintOverlap, NoLead, Accumulating,
    WeakAverage, Left, Right, AlreadyReported
}

internal readonly record struct Decision(Gate Reason, Side Candidate=Side.None);

// Separate reference segment. Never update these envelopes while evaluating.
// Learn counts complete three-point excursions. Only the parallel observer
// may supplement them with separately checked early measurements.
internal sealed class EarlyStudy
{
    private readonly DirectionStudy geometry;
    private readonly Envelope[] bands = [new(), new()];
    internal sealed class Envelope
    {
        internal int Cycles;
        internal double MinGap=100, MaxGap=-100, MinBlink=100, MaxBlink=-100, MaxSquint=-100;

        internal void Include(Pair p, Signals s)
        {
            MinGap=Math.Min(MinGap,p.MinDifference);
            MaxGap=Math.Max(MaxGap,p.MaxDifference);
            MinBlink=Math.Min(MinBlink,s.Blink);
            MaxBlink=Math.Max(MaxBlink,s.Blink);
            MaxSquint=Math.Max(MaxSquint,s.Squint);
        }

        internal void Merge(Envelope x)
        {
            if (x.MinGap>x.MaxGap) return;
            Cycles++;
            MinGap=Math.Min(MinGap,x.MinGap);
            MaxGap=Math.Max(MaxGap,x.MaxGap);
            MinBlink=Math.Min(MinBlink,x.MinBlink);
            MaxBlink=Math.Max(MaxBlink,x.MaxBlink);
            MaxSquint=Math.Max(MaxSquint,x.MaxSquint);
        }
    }

    internal void IncludeCycle(int band,Envelope cycle)
    {
        if(frozen) throw new InvalidOperationException("Reference already frozen");
        bands[band].Merge(cycle);
    }
    internal int Support(int i) => bands[i].Cycles;

    private readonly Envelope[] pending=[new(),new()];
    private bool armed,falling,frozen;
    private double peakL,peakR;
    private long last=-1;

    internal EarlyStudy(DirectionStudy geometry) => this.geometry=geometry;

    internal EarlyStudy(DirectionStudy geometry,IEnumerable<Signals> reference) : this(geometry)
    {
        foreach(var sample in reference) Learn(sample);
        Freeze();
    }

    // Streaming counterpart of the synthetic calibration. No frame buffer.
    internal void Learn(Signals s)
    {
        if(frozen) throw new InvalidOperationException("Reference already frozen");
        var f=s.Frame;
        if (f.Ms<=last) throw new InvalidDataException("reference capture order");
        var p=geometry.Read(f,false);
        bool invalid=!p.Valid || !s.BlinkValid || !s.SquintValid;
        if (invalid || (last>=0 && f.Ms-last>50)) armed=false;
        last=f.Ms;
        if (invalid) return;
        if (p.Relaxed)
        {
            for (int i=0;i<2;i++)
            {
                if (armed) bands[i].Merge(pending[i]);
                if (pending[i].MinGap<=pending[i].MaxGap) pending[i]=new();
            }
            armed=true;
            peakL=peakR=0;
            falling=false;
            return;
        }
        if (!armed) return;
        peakL=Math.Max(peakL,p.L.Closure);
        peakR=Math.Max(peakR,p.R.Closure);
        if (peakL-p.L.Closure>5 || peakR-p.R.Closure>5) falling=true;
        if (falling || p.Peak<60) return;
        for (int i=0;i<2;i++)
            if (DirectionStudy.InBand(i,p.Peak)) pending[i].Include(p,s);
    }

    internal void Freeze() => frozen=true;

    private readonly record struct Evidence(Side Side,double Margin,Gate Reason);

    private Evidence Compare(Pair p,Signals s,Variant method)
    {
        // For a sample in both bands use the wider envelope, not the more
        // favourable of the two. Positive margins point outside ordinary motion.
        double right=-6,left=6,weakLeft=-5,blinkL=-100,blinkR=100,squintL=-100;
        for (int i=0;i<2;i++)
        {
            if (!DirectionStudy.InBand(i,p.Peak)) continue;
            var band=bands[i];
            if (band.Cycles<DirectionStudy.MinimumCycles) return new(Side.None,0,Gate.NoReference);
            right=Math.Min(right,band.MinGap-5);
            left=Math.Max(left,band.MaxGap+5);
            weakLeft=Math.Max(weakLeft,band.MaxGap+3);
            blinkL=Math.Max(blinkL,band.MaxBlink);
            blinkR=Math.Min(blinkR,band.MinBlink);
            squintL=Math.Max(squintL,band.MaxSquint);
        }
        // A strong geometric lead is judged at the least favourable pair
        // of retained sites. Require a compatible blink score in guarded runs.
        if (p.MaxDifference<right || p.MinDifference>left)
        {
            bool l=p.MinDifference>left;
            if (method!=Variant.Gap && (l ? s.Blink<blinkL-2 : s.Blink>blinkR+2))
                return new(Side.None,0,Gate.BlinkOverlap);
            return l ? new(Side.Left,p.MinDifference-left,Gate.Accumulating)
                     : new(Side.Right,right-p.MaxDifference,Gate.Accumulating);
        }

        // Research hypothesis: a naturally higher right reading can conceal
        // a left closure. Squint alone must never grant a direction.
        if (method!=Variant.SquintAssist || p.L.Low<65 || p.MinDifference<=weakLeft)
            return new(Side.None,0,Gate.Natural);
        if (s.Blink<=blinkL+2) return new(Side.None,0,Gate.BlinkOverlap);
        if (!s.SquintValid) return new(Side.None,0,Gate.MissingSquint);
        if (s.Squint<=squintL+3) return new(Side.None,0,Gate.SquintOverlap);
        return new(Side.Left,Math.Min(p.MinDifference-weakLeft,s.Squint-squintL-3),Gate.Accumulating);
    }

    internal Trial Start(Variant method,int wait=70) =>
        frozen ? new(this,method,wait) : throw new InvalidOperationException("Reference incomplete");

    // Fixed memory. All timers use capture time, not frame count or future peaks.
    internal sealed class Trial
    {
        private readonly EarlyStudy study;
        private readonly Variant method;
        private readonly int wait;
        private long last=-1,onset=-1,start=-1;
        private long rightOn=-1,leftOn=-1;
        private double highL,highR,area,previous;
        private int samples;
        private Gate? locked=Gate.NoRest;
        private Side first;
        internal Side EvidenceSide=>first;
        internal long LongestMs { get; private set; }
        internal int[] Counts { get; } = new int[Enum.GetValues<Gate>().Length];
        internal Quality LastLeft { get; private set; }
        internal Quality LastRight { get; private set; }
        internal int RightThirdNegative { get; private set; }
        internal int RightThirdRecovered { get; private set; }

        internal Trial(EarlyStudy study,Variant method,int wait)
        {
            if (wait is <1 or >180) throw new ArgumentOutOfRangeException(nameof(wait));
            this.study=study;
            this.method=method;
            this.wait=wait;
        }

        internal void PrimeRest()
        {
            if(last>=0) throw new InvalidOperationException("Trial already started");
            locked=null;
        }

        private Decision Result(Gate reason,Side side=Side.None)
        {
            Counts[(int)reason]++;
            return new(reason,side);
        }

        private Decision Block(Gate reason)
        {
            locked=reason;
            return Result(reason);
        }

        private void ClearRun()
        {
            start=-1;
            samples=0;
            area=0;
        }

        internal Decision Step(Signals s)
        {
            var f=s.Frame;
            if (f.Ms<=last)
            {
                locked=Gate.Gap;
                throw new InvalidDataException("early capture order");
            }
            long step=last<0 ? 0 : f.Ms-last;
            last=f.Ms;
            Pair p=study.geometry.Read(f,true);
            LastLeft=p.L.Quality;
            LastRight=p.R.Quality;
            if ((LastRight.Negative & 4)!=0)
            {
                RightThirdNegative++;
                if (p.Valid) RightThirdRecovered++;
            }
            if (!p.Valid)
            {
                if (p.L.Status==Status.NoReference || p.R.Status==Status.NoReference)
                    return Block(Gate.NoBaseline);
                if (p.L.Status==Status.Disagreement || p.R.Status==Status.Disagreement)
                    return Block(Gate.Conflict);
                return Block(Gate.Missing);
            }
            if (!s.BlinkValid) return Block(Gate.InvalidBlink);
            if (p.Relaxed)
            {
                locked=null;
                first=Side.None;
                highL=highR=0;
                onset=rightOn=leftOn=-1;
                ClearRun();
                return Result(Gate.Rest);
            }
            if (step>50) return Block(Gate.Gap);
            if (locked is Gate reason) return Result(reason);
            if (Math.Min(p.L.Closure,p.R.Closure)>=90) return Block(Gate.BothClosed);
            highL=Math.Max(highL,p.L.Closure);
            highR=Math.Max(highR,p.R.Closure);
            // Conservative ordering: latest plausible right crossing versus
            // earliest plausible left. Never extrapolate across missing data.
            if (rightOn<0 && p.R.Low>=35) rightOn=f.Ms;
            if (leftOn<0 && p.L.High>=35) leftOn=f.Ms;
            if (highL-p.L.Closure>5 || highR-p.R.Closure>5) return Block(Gate.Reopening);
            if (p.Peak<60) { ClearRun(); return Result(Gate.Shallow); }
            if (onset<0) onset=f.Ms;
            if (f.Ms-onset>180) return Block(Gate.Expired);

            Evidence evidence=study.Compare(p,s,method);
            if (method==Variant.RightLead && evidence.Side==Side.Right &&
                (rightOn<0 || (leftOn<0 ? f.Ms : leftOn)-rightOn<30))
                evidence=new(Side.None,0,Gate.NoLead);
            if (evidence.Side==Side.None)
            {
                ClearRun();
                return Result(evidence.Reason);
            }
            if (first!=Side.None && first!=evidence.Side) return Block(Gate.Reversal);
            first=evidence.Side;
            if (start<0) start=f.Ms;
            else area+=step*(previous+evidence.Margin)*.5;
            previous=evidence.Margin;
            long span=f.Ms-start;
            LongestMs=Math.Max(LongestMs,span);
            if (++samples<3 || span<wait) return Result(Gate.Accumulating);
            if (area/span<2) return Result(Gate.WeakAverage);
            locked=Gate.AlreadyReported;
            return Result(first==Side.Left ? Gate.Left : Gate.Right,first);
        }
    }
}
