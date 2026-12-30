using Rightpad.Face.EyeActions;
using Rightpad.Face.Portable;
using ActionPhase = Rightpad.Face.EyeActions.Phase;
#if TCN_ENDURANCE
using StreamRound = Rightpad.Face.LoadStudy.BackgroundClock;
#else
using StreamRound = Rightpad.Face.LoadStudy.Round;
#endif

namespace Rightpad.Face.LoadStudy;

// Exactly one caller owns Observe and disposal. The guard never waits for native inference.
// A round can be interrupted from another thread while even the first inference is in flight.
internal sealed partial class OnsetStream : IDisposable
{
    private const string Purpose = "TCN 轻闭方案 B · onset · 第 1、2 轮训练 · 第 3 轮回归";
    private readonly CpuReplay.TcnStream cpu;
    private readonly object gate = new();
    private readonly Session session;
    private readonly StreamRound round;
    private readonly Func<long> clock;
    private VersionTag epoch;
    private bool stopped, disposed;
    private long first, previous;
    private int stable;
    private int received, usable, inferred, fenced;
    private long lastCapture, highestAge, highestGap;
    private Cause? interruption;
    internal string Status => $"end={round.Reason} received={received} good={usable} acquired={acquired} " +
        $"inferred={inferred} accepted={Totals.Frames} lost={Totals.Lost} interrupt={interruption} " +
        $"fenced={fenced} ageMaxUs={highestAge} gapMaxUs={highestGap} clean={Clean} balanced={Totals.Balanced}";
    // The next slot may already be waiting when the target is confirmed.
    // It cannot pass Session.Submit. Drop it before spending time on rotation
    // and IPC, leaving the first post-confirmation capture a full opportunity.
    internal bool AfterBarrier(Ticket key) => key.ArrivalUs > session.ForCapture().Barrier;
    internal bool Acquiring => acquired && State is {Target:0, NeedConfirmation:false};
    private bool acquired;
    private Totals? warm;
    internal bool Clean { get; private set; }
    internal View State => session.Read();
    internal Totals Totals => session.Summary();
    internal Totals? Warm => warm;

    internal static void Validate(CpuReplay.TcnStream stream)
    {
        var m = stream.Info;
        if (!stream.Empty || m.Family != Family.Tcn || m.Purpose != Purpose || !m.Parent.HasValue ||
            m.Parent == m.Id || m.TrainingSessions.Length != 1)
            throw new InvalidDataException("Expected the onset TCN");
    }

#if GAME_PAIR
    // Interrupt(Paused) clears the target and asks for confirmation on a
    // future resume. Only a request that existed BEFORE that fence is a loss.
    private bool confirmBeforeStop;
    internal bool ConfirmationRequired
    {
        get { lock (gate) return stopped ? confirmBeforeStop : State.NeedConfirmation; }
    }
    internal Totals? AtCutoff { get; private set; }

    // Validate the only stream before opening the device. Arm the unchanged
    // action deadlines on the first capture, excluding device startup time.
#if TCN_GAME_FIXTURE
    internal OnsetStream(StreamRound owner, Plan plan, CpuReplay.TcnStream prepared, Func<long>? manual = null)
    {
#else
    internal OnsetStream(StreamRound owner, Plan plan, CpuReplay.TcnStream prepared)
    {
        Func<long>? manual = null;
#endif
        round = owner;
        clock = manual ?? Session.Micros;
        cpu = prepared;
#else
    internal OnsetStream(Round owner, Plan plan, Func<long>? manual = null)
    {
        round = owner;
        clock = manual ?? Session.Micros;
        // Verification library has no personal store. No caller-controlled input path.
        cpu = LocalStore.Generated(Path.Combine(Host.Scratch,"copies","onset")).OpenTcnStream();
#endif
        try
        {
            Validate(cpu);
            session = manual == null ? new() : new(manual);
            if (!session.Apply(State.Version,plan) || !session.Resume(State.Version))
            {
                session.Dispose();
                throw new InvalidDataException("Action session");
            }
        }
        catch { cpu.Dispose(); throw; }
    }

    private bool Running()
    {
        if (stopped) return false;
        if (State.Phase != ActionPhase.Running) round.Fault();
        if (!round.Ending) return true;
#if GAME_PAIR
        confirmBeforeStop = State.NeedConfirmation;
#endif
        stopped = true;
        interruption = State.Reason;
        session.Interrupt(round.Reason is End.Target or End.Menu or End.Hidden ?
            Cause.FocusLost : Cause.Paused);
        return false;
    }

    internal void Guard(Safety? observed = null)
    {
        lock (gate)
        {
            if (disposed) return;
            if (observed is Safety sample) round.Observe(sample);
            else round.Watch();
            if (Running())
            {
                if (observed.HasValue) session.Pulse(State.Version);
                else session.Tick();
                Running();
            }
        }
    }

    internal void Stop()
    {
        lock (gate) { if (!disposed) { round.Stop(); Running(); } }
    }

    // Measurement counts a frame only if the real action session accepted the
    // prediction, not when the pipe replied, a target was acquiring or a timer fired.
    internal (bool Accepted,long At,long? PredictUs) Observe(Ticket key,ReadOnlySpan<float> pixels,bool reliable)
    {
        var (v,barrier) = session.ForCapture();
        if (epoch != v.Version) { cpu.Reset(); epoch = v.Version; }
        bool good = reliable && key.Current(clock()) && Contract.ValidImage(pixels);
        received++;
        if (good) usable++;
        if (key.ArrivalUs <= barrier) fenced++;
        highestAge = Math.Max(highestAge,clock()-key.ArrivalUs);
        if (lastCapture != 0) highestGap = Math.Max(highestGap,key.ArrivalUs-lastCapture);
        lastCapture = key.ArrivalUs;
        bool eligible = key.ArrivalUs > barrier && v.Phase == ActionPhase.Running && !round.Ending;
        if (!acquired)
        {
            if (!good || !eligible) stable = 0;
            else
            {
                if (stable == 0 || key.ArrivalUs - previous >= Ticket.Deadline)
                {
                    stable = 0;
                    first = key.ArrivalUs;
                }
                previous = key.ArrivalUs;
                acquired = ++stable >= 3 && previous - first >= 250_000;
            }
            eligible = false;
        }
        Tcn.Phase? phase = null;
        long? predict = null;
        if (eligible && !good) cpu.Reset();
        if (eligible && good)
        {
            if (v.Target == 0) phase = Tcn.Phase.Uncertain;
            else
            {
                long started = clock();
                phase = (Tcn.Phase)cpu.Observe(pixels,key.ArrivalUs).Phase;
                inferred++;
                predict = clock()-started;
            }
        }
        lock (gate)
        {
            round.Watch();
            bool accepted = false;
            var before = Totals;
            if (Running() && eligible)
            {
                if (warm == null && round.Window is Slice window && key.ArrivalUs >= window.From) warm = before;
                session.Submit(new(epoch,key,1,good ? Sight.Visible : Sight.Unreliable,phase));
                accepted = predict.HasValue && Totals.Frames == before.Frames+1 && Running();
            }
#if TCN_ENDURANCE
            round.TrackTarget(State.NeedConfirmation);
            ApplyUserConfirmation(key,good);
#endif
            var result = round.FinishFrame(key,accepted ? Evidence.Reject : Evidence.Missing);
#if GAME_PAIR
            // A submit can finish inside the session just as FinishFrame crosses
            // Until. Keep the release audit global, but exclude this last result
            // from both the window's age histogram and its action counters.
            if (!result.Count && round.Reason == End.Complete && round.Window is Slice win &&
                result.Now >= win.Until && Totals.Frames == before.Frames+1)
                AtCutoff = before;
#endif
            return (Running() && accepted && key.Current(result.Now),result.Now,predict);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            if (!round.Ending) round.Fault();
            Running();
            session.Dispose();
        }
        try
        {
            cpu.Reset();
            Clean = cpu.Empty && !State.Any && State.Light == None && Totals.Balanced;
        }
        finally { cpu.Dispose(); }
    }
}
