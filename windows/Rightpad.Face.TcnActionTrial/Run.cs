global using Guide = Rightpad.Face.PersonalFit.LiveSource;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Portable;
using Rightpad.Face.TcnLibrary;

// Supply only the callback and monotonic clock required by the existing r4 source.
// No lesson, sample sink, training loop, version manager or other recognizer.
namespace Rightpad.Face.TcnLibrary
{
    internal static class LocalSession
    {
        internal delegate void Deliver(long capture,long arrivalUs,long source,int slot,
            ReadOnlySpan<float> pair,bool reliable);
        internal static long NowUs() =>
#if TCN_FIXTURE
            Checks.Clock;
#else
            EyeActions.Session.Micros();
#endif
    }
}

namespace Rightpad.Face.EyeActions
{
    internal sealed class TrialRun : IDisposable
    {
        private const string Purpose = "TCN 轻闭方案 B · onset · 第 1、2 轮训练 · 第 3 轮回归";
        internal const long Duration = 300_000_000;
        private const long OpeningLimit = 25_000_000;
        private readonly CpuReplay.TcnStream cpu;
        private readonly LiveSource input = new(true);
        private readonly CancellationTokenSource stop = new();
        private readonly Session session;
        private Task? producer;
        private Timer? guard = null;
        private long opened, beat, first, stableSince, track = 1;
        private int stable;
        private VersionTag epoch;
        private string? failure;
        private bool disposed;
        internal long First => Interlocked.Read(ref first);
        internal bool Ending => stop.IsCancellationRequested;
        internal bool Finished => producer?.IsCompleted == true;
        internal bool Clean { get; private set; }
        internal string? Failure => Volatile.Read(ref failure);

        internal TrialRun(LocalStore store, Session session)
        {
            this.session = session;
            cpu = store.OpenTcnStream();
            try
            {
                var m = cpu.Info;
                if (!cpu.Empty || m.Family != Family.Tcn || m.Purpose != Purpose || !m.Parent.HasValue ||
                    m.Parent == m.Id || m.TrainingSessions.Length != 1)
                    throw new InvalidDataException("Expected the saved onset TCN");
            }
            catch { cpu.Dispose(); throw; }
        }

        internal void Start()
        {
            if (disposed || producer != null || Ending) throw new InvalidOperationException();
            opened = beat = LocalSession.NowUs();
#if !TCN_FIXTURE
            guard = new Timer(_ => Watch(), null, 50, 50);
#endif
            producer = Task.Run(Produce);
        }

        internal void Beat()
        {
            long t = LocalSession.NowUs();
            if (t - Interlocked.Read(ref beat) >= Session.Heartbeat) Fail("watch");
            else Interlocked.Exchange(ref beat, t);
        }

        internal void Watch()
        {
            if (Ending) return;
            long t = LocalSession.NowUs(), at = First;
            if (t - Interlocked.Read(ref beat) >= Session.Heartbeat || session.Read().Phase == Phase.Faulted)
                Fail("watch");
            else if (at == 0 && t - opened >= OpeningLimit) Fail("eyes");
            else if (at > 0 && t - at >= Duration) Stop();
        }

        internal void Fail(string cause)
        {
            Interlocked.CompareExchange(ref failure, cause, null);
            session.Interrupt(Cause.Worker);
            stop.Cancel();
        }

        internal void Stop()
        {
            if (session.Read().Phase == Phase.Running) session.Interrupt(Cause.Paused);
            stop.Cancel();
        }

        // Only this worker touches the temporal window. Old captures, work
        // crossing a fence and pre-start frames cannot prime the next gesture.
        private void Deliver(long number, long at, long source, int slot, ReadOnlySpan<float> pixels, bool reliable)
        {
            if (Ending) return;
            long now = LocalSession.NowUs();
            var key = new Ticket(1, number, at, source, slot);
            bool good = reliable && key.Current(now) && Contract.ValidImage(pixels);
            if (First == 0)
            {
                if (!good) { stable = 0; return; }
                if (stable++ == 0 || at - previous >= Ticket.Deadline) { stable = 1; stableSince = at; }
                previous = at;
                if (stable >= 3 && at - stableSince >= 250_000)
                {
                    if (!input.Confirm(0)) throw new InvalidDataException("Source confirmation");
                    Interlocked.Exchange(ref first, now);
                }
                return;
            }
            if (now - First >= Duration) { Stop(); return; }
            var (v, barrier) = session.ForCapture();
            if (v.Version != epoch)
            {
                cpu.Reset();
                epoch = v.Version;
            }
            if (v.Phase != Phase.Running || at > 0 && at <= barrier) return;
            if (!good)
            {
                cpu.Reset();
                session.Submit(new(epoch, key, ++track, Sight.Unreliable, null));
                return;
            }
            // Acquire the target without inferring or accumulating pre-confirmation history.
            // The placeholder is discarded by Session.Track and never reaches Cycle.
            var phase = v.Target == 0 ? Tcn.Phase.Uncertain : (Tcn.Phase)cpu.Observe(pixels, at).Phase;
            if (Ending) return;
            session.Submit(new(epoch, key, track, Sight.Visible, phase));
        }
        private long previous;

        private async Task Produce()
        {
            try
            {
                await input.Lights(Deliver, stop.Token);
                if (!Ending) Fail("stream");
            }
            catch (OperationCanceledException) when (Ending && First == 0) { }
            catch { Fail(Ending ? "release" : "stream"); }
            finally
            {
                Stop();
                try
                {
                    cpu.Reset();
                    Clean = input.Empty && cpu.Empty;
                    if (!Clean) Fail("release");
                }
                finally { cpu.Dispose(); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
            guard?.DisposeAsync().AsTask().GetAwaiter().GetResult();
            if (producer != null) producer.GetAwaiter().GetResult();
            else { cpu.Reset(); Clean = cpu.Empty; cpu.Dispose(); }
            stop.Dispose();
        }
    }
}
