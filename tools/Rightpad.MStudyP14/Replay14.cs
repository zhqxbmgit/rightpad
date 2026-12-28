using System.Reflection;

namespace Rightpad.Receiver.Tests.MStudy;

internal readonly record struct Admission14(long ArrivalUs, long StampUs, Contact Kind, long? MappedUs);
internal readonly record struct Frame14(long AtUs, long? CoreDueUs, bool CoreRan, bool MissedWake,
    Point2 T, Point2 X, Point2 P, Point2 I, Point2 Velocity, bool Glide, bool Released, bool Done);

// M0 and C use production code directly. B consumes the causal M8 position.
// No wall clock, socket, OS input or settings store participates.
internal static class Replay14
{
    private const long Epoch = 1_000_000;
    // As in the P2 harness, read the actual mapped boundary, never write it.
    private static readonly FieldInfo Mapped = typeof(ResampledMotion)
        .GetField("lastPointTime", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingFieldException(nameof(ResampledMotion), "lastPointTime");

    internal static Trace Play(IReadOnlyList<Input> inputs, FirSpec? fir = null,
        bool cinematic = false, Cz1Cadence cadence = Cz1Cadence.Hz250,
        IReadOnlySet<long>? missed = null, Action<Frame14>? observe = null,
        Action<Admission14>? admit = null, Action<int,int>? submit = null,
        Action<TouchPacket,long>? gesture = null)
    {
        if (inputs.Count == 0 || cinematic && fir != null) throw new ArgumentException("Bad replay");
        long end = 0;
        foreach (var e in inputs)
        {
            if (e.ArrivalUs < end || e.ArrivalUs > 600_000_000 || e.StampUs is < 0 or > long.MaxValue / 1000 ||
                e.Run == 0 || !float.IsFinite(e.X) || !float.IsFinite(e.Y) ||
                e.Gain is double g && !(g > 0 && g <= 30)) throw new ArgumentException("Invalid sample");
            end = e.ArrivalUs;
        }
        List<Output> events = [];
        List<long> completed = [];
        long now = Epoch;
        var sensitivity = new LiveSensitivity(15, 15);
        var filter = fir == null ? null : new Finite14(fir);
        var ledger = new CanonicalPositionQuantizer();
        Point2 sent = default;
        void Submit(int dx, int dy)
        {
            submit?.Invoke(dx,dy);
            sent += new Point2(dx,dy);
            events.Add(new(now - Epoch, dx, dy));
        }
        using var core = new ResampledMotion(filter == null ? Submit : static (_,_) => { },
            15, 15, () => now, Epoch, finiteCriticalMode:MotionMode.M_R1, liveSensitivity:sensitivity);
        if (cinematic)
        {
            core.RequestCz1(Replay.Reference);
            core.RequestCz1Cadence(cadence);
            core.RequestProfile(MotionProfile.Cinematic);
        }
        if (core.PeriodMs != (cinematic ? Cz1Cadences.PeriodMs(cadence) : 1) ||
            core.ReconstructionDelayMs != (cinematic ? 12 : 8))
            throw new InvalidDataException("Unexpected path");

        bool touching = false, busy = false;
        Point2 raw = default, earned = default, offset = default;
        uint session = 0, sequence = 0;
        ulong run = 0;
        int index = 0;
        bool Idle() => core.ActiveSessionId == null && core.Schedule.Deadline == null;
        void Clear()
        {
            touching = busy = false;
            sent = raw = earned = offset = default;
            ledger.Reset();
            filter?.Reset();
        }

        try
        {
            for (long t = inputs[0].ArrivalUs; t <= end + 5_000_000; t += 1000)
            {
                while (index < inputs.Count && inputs[index].ArrivalUs <= t)
                {
                    var e = inputs[index++];
                    now = Epoch + e.ArrivalUs;
                    if (e.Kind == Contact.Cancel || e.Run != run || touching && e.Kind == Contact.Down)
                    {
                        core.Reset();
                        Clear();
                        run = e.Run;
                        if (e.Kind == Contact.Cancel)
                        {
                            admit?.Invoke(new(e.ArrivalUs,e.StampUs,e.Kind,null));
                            continue;
                        }
                    }
                    if (e.Gain is double gain) sensitivity.Publish(gain,gain);
                    Point2 point = new(e.X,e.Y);
                    if (e.Kind == Contact.Down)
                    {
                        // C interrupts a glide. M can start another raw reconstruction
                        // while B is still draining; its origin is the previous T.
                        if (cinematic)
                        {
                            var carry = core.CinematicDynamics.CarryOver;
                            offset = new(carry.X,carry.Y);
                            sent = earned = default;
                        }
                        else if (Idle()) { offset += earned; earned = default; }
                        session++;
                        busy = touching = true;
                    }
                    else
                    {
                        if (!touching) throw new InvalidDataException("No active DOWN");
                        earned += (point - raw) * sensitivity.Current.X;
                        if (e.Kind == Contact.Up) touching = false;
                    }
                    raw = point;
                    var kind = e.Kind switch
                    {
                        Contact.Down => TouchEventType.Down,
                        Contact.Move => TouchEventType.Move,
                        Contact.Up => TouchEventType.Up,
                        _ => throw new InvalidDataException()
                    };
                    TouchPacket packet = new(new(2,kind,1,session,sequence++,run),
                        [new(checked((ulong)e.StampUs * 1000), e.X, e.Y)]);
                    core.Process(packet);
                    admit?.Invoke(new(e.ArrivalUs,e.StampUs,e.Kind,(long)Mapped.GetValue(core)! - Epoch));
                    gesture?.Invoke(packet,e.ArrivalUs);
                }

                now = Epoch + t;
                bool awake = missed?.Contains(t) != true;
                var (generation,due) = core.Schedule;
                bool ran = awake && due <= now;
                if (ran) core.Tick(now,generation);
                if (busy)
                {
                    bool released = !touching && Idle();
                    var (bx,by) = core.ReconstructedPosition;
                    var (px,py) = core.Position;
                    Point2 target = offset + earned;
                    // M clears its position on the final tick. C keeps the final
                    // servo position but no longer follows X once it glides.
                    Point2 x = released ? target : new Point2(bx,by) + (cinematic ? default : offset);
                    Point2 p = released ? target : new(px,py);
                    Point2 v = default;
                    bool done = released;
                    if (cinematic)
                    {
                        var c = core.CinematicDynamics;
                        p = new(c.Position.X,c.Position.Y);
                        v = new(c.Velocity.X,c.Velocity.Y);
                    }
                    else if (filter != null)
                    {
                        var step = filter.Step(t, awake ? x : null);
                        p = step.Position;
                        done &= step.Settled;
                        if (awake)
                        {
                            ledger.Submit(p.X,p.Y,Submit);
                            if (Math.Abs(p.X - sent.X) >= 1 || Math.Abs(p.Y - sent.Y) >= 1)
                                throw new InvalidDataException("Q0-C position error");
                        }
                    }
                    observe?.Invoke(new(t, due - Epoch, ran, !awake, target, x, p, sent, v,
                        cinematic && core.CinematicDynamics.Gliding, released, done && awake));
                    if (done && awake)
                    {
                        completed.Add(t);
                        Clear();
                    }
                }
                if (!busy && index == inputs.Count)
                {
                    if (core.BufferOverflows != 0) throw new InvalidDataException("Lost samples");
                    return new(events.ToArray(), completed.ToArray(), core.LateSamples,
                        core.MissedTicks, core.DuplicateTimestamps);
                }
            }
            throw new InvalidDataException("No finite completion");
        }
        catch
        {
            Clear();
            core.Reset();
            throw;
        }
    }
}

internal readonly record struct HeldFrame(long DueUs,long AtUs,Point2 T,Point2 X,ServoStep Step);

// A is a single-contact diagnostic, never a candidate release policy.
// D8 samples actual M reconstruction. D12 samples C before its release marker.
internal static class Probe14
{
    public static List<HeldFrame> Held(Input[] path, HeldSpec spec, IReadOnlySet<long>? missed = null)
    {
        if (path.Length < 2 || path[0].Kind != Contact.Down || path[^1].Kind != Contact.Up ||
            path.Skip(1).SkipLast(1).Any(e => e.Kind != Contact.Move) ||
            path.Any(e => e.Run != path[0].Run)) throw new ArgumentException("Single stroke required");
        var model = new Held14(spec);
        bool useC = spec.DelayMs == 12;
        if (useC && spec.StepMs == 1) throw new ArgumentException("C12 cannot sample at 1 ms");
        bool verify = useC && spec.TauMs == 20 && spec.CapAcceleration && spec.CapSpeed &&
            spec.QuietSteps == (spec.StepMs == 4 ? 0 : 2);
        long due = path[0].ArrivalUs + spec.DelayMs * 1000L, period = spec.StepMs * 1000L;
        long release = long.MaxValue;
        List<HeldFrame> frames = [];
        Replay14.Play(path, cinematic:useC, cadence:spec.StepMs == 2 ? Cz1Cadence.Hz500 : Cz1Cadence.Hz250,
            missed:missed, admit: e => { if (e.Kind == Contact.Up) release = e.MappedUs!.Value; },
            observe: f =>
            {
                if (f.AtUs >= release || f.AtUs < due || f.MissedWake) return;
                var step = model.Step(f.X);
                if (useC && (!f.CoreRan || f.CoreDueUs != due || f.Glide))
                    throw new InvalidDataException("C clock disagreement");
                if (verify && (f.P != step.P || f.Velocity != step.V))
                    throw new InvalidDataException($"C state disagreement at {f.AtUs} us");
                frames.Add(new(due,f.AtUs,f.T,f.X,step));
                due += ((f.AtUs - due) / period + 1) * period;
            });
        return frames;
    }

    public static Output[] Quantize(IEnumerable<HeldFrame> frames, long firstDueUs, int periodMs, bool canonical)
    {
        if (periodMs is not (1 or 2 or 4)) throw new ArgumentOutOfRangeException(nameof(periodMs));
        long due = firstDueUs, period = periodMs * 1000L;
        var ledger = new CanonicalPositionQuantizer();
        Point2 sent = default;
        List<Output> output = [];
        foreach (var f in frames)
        {
            if (f.AtUs < due) continue;
            due += ((f.AtUs - due) / period + 1) * period;
            var p = f.Step.P;
            void Emit(int x, int y)
            {
                if ((x,y) == (0,0)) return;
                sent += new Point2(x,y);
                output.Add(new(f.AtUs,x,y));
            }
            if (canonical) ledger.Submit(p.X,p.Y,Emit);
            else Emit(ZhqTrackpadDynamics.JavaRound(p.X - sent.X),ZhqTrackpadDynamics.JavaRound(p.Y - sent.Y));
        }
        return output.ToArray();
    }
}
