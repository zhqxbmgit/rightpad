using Rightpad.Face.Portable;

namespace Rightpad.Face.EyeActions;

internal sealed class OnsetModel : IDisposable
{
    private const string Purpose = "TCN 轻闭方案 B · onset · 第 1、2 轮训练 · 第 3 轮回归";
    private readonly CpuReplay.TcnStream stream;
    private VersionTag epoch;
    internal OnsetModel(LocalStore store)
    {
        stream = store.OpenTcnStream();
        try
        {
            var info = stream.Info;
            if (!stream.Empty || info.Family != Family.Tcn || info.Purpose != Purpose ||
                info.Parent == null || info.Parent == info.Id || info.TrainingSessions.Length != 1)
                throw new InvalidDataException("Expected current onset TCN");
        }
        catch { stream.Dispose(); throw; }
    }

    // One CPU stream. A result from a previous session or revision cannot enter a new cycle.
    internal void Observe(Session session, Ticket key, ReadOnlySpan<float> pair, bool reliable, long now)
    {
        var (v, barrier) = session.ForCapture();
        if (v.Version != epoch) { Reset(); epoch = v.Version; }
        if (v.Phase != Phase.Running || key.ArrivalUs <= barrier) return;
        if (!reliable || !key.Current(now) || !Contract.ValidImage(pair))
        {
            Reset();
            session.Submit(new(v.Version, key, 1, Sight.Unreliable, null));
            return;
        }
        var phase = v.Target == 0 ? Tcn.Phase.Uncertain : (Tcn.Phase)stream.Observe(pair, key.ArrivalUs).Phase;
        session.Submit(new(v.Version, key, 1, Sight.Visible, phase));
    }

    internal void Reset()
    {
        stream.Reset();
        if (!stream.Empty) throw new InvalidDataException("Temporal reset");
    }
    public void Dispose() => stream.Dispose();
}

// No capture source. A separate producer allows ordinary window switches and minimization.
// Pulses come exclusively from the UI. The existing session timer owns all safety deadlines.
internal sealed class Simulation(Session session, Func<long> clock, Func<bool> available) : IDisposable
{
    private readonly object gate = new();
    private OnsetModel? model;
    private CancellationTokenSource? stop;
    private Task? worker;
    private Intent pose;
    private VersionTag chosen;
    private long number, last, desktopCheck;
    internal bool Loaded => model != null;
    internal bool Active => worker != null;
#if DESK_CHECK
    private readonly float[] pair = new float[EyeCrop.Pair];
#endif
    internal void Load(LocalStore store)
    {
        if (Active || Loaded || session.Read().Phase != Phase.Paused) throw new InvalidOperationException();
        model = new OnsetModel(store);
    }

    internal void Set(Intent side, VersionTag shown)
    {
        lock (gate)
        {
            pose = side;
            chosen = shown;
        }
    }

    internal void Start(VersionTag version, bool manual)
    {
        if (Active || !available()) { session.Interrupt(Cause.Control); return; }
        if (!session.Resume(version)) return;
        last = desktopCheck = 0;
        if (manual) return;
        stop = new CancellationTokenSource();
        var cancel = stop.Token;
        worker = Task.Run(async () =>
        {
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
                while (await timer.WaitForNextTickAsync(cancel).ConfigureAwait(false))
                {
                    if (session.Read().Phase != Phase.Running) return;
                    Tick();
                }
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
            catch { session.Interrupt(Cause.Worker); }
        });
    }

    internal void Tick()
    {
        long now = clock();
        if (now >= desktopCheck)
        {
            if (!available()) { session.Interrupt(Cause.Control); return; }
            desktopCheck = now + 250_000;
        }
        var (view, barrier) = session.ForCapture();
        if (view.Phase != Phase.Running || now <= barrier || now <= last) return;
        last = now;
        long n = ++number;
        var key = new Ticket(1, n, now, n, (int)(n % 3));
        Intent side;
        lock (gate) side = chosen == view.Version ? pose : None;
#if DESK_CHECK
        // The generated network recognizes only this artificial encoding.
        // These arrays and their generator never enter the personal build.
        if (model != null)
        {
            try
            {
                for (int j = 0; j < pair.Length; j++) pair[j] = ((n + j) % 19 - 9) * .125f;
                pair[0] = side == Left ? 1 : -1;
                pair[EyeCrop.Size] = side == Right ? 1 : -1;
                model.Observe(session, key, pair, true, clock());
            }
            finally { Array.Clear(pair); }
            return;
        }
#endif
        // A button is a request to rehearse an action, never a personal prediction.
        Span<float> scores = stackalloc float[7];
        scores.Clear();
        scores[(int)(side == Left ? Tcn.Phase.Left : side == Right ? Tcn.Phase.Right : Tcn.Phase.Rest)] = 8;
        session.Submit(Frame.FromLogits(view.Version, key, 1, Sight.Visible, scores));
    }

    internal void Pause(Cause reason)
    {
        // Revoke before waiting for work. Only this session can own a simulated press.
        if (session.Read().Phase == Phase.Running) session.Interrupt(reason);
        Set(None, default);
        stop?.Cancel();
        worker?.GetAwaiter().GetResult();
        worker = null;
        stop?.Dispose();
        stop = null;
        model?.Reset();
    }

    public void Dispose()
    {
        try { Pause(Cause.Paused); }
        finally { model?.Dispose(); model = null; }
    }
}
