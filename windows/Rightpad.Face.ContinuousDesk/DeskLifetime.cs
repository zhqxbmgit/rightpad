using System;
using System.Diagnostics;
using System.Threading;

// Compiled into the desk, the isolated check and the dedicated camera bridge.
// An accompanied trial still has its short deadline. The ordinary program
// instead requires continued progress and remains subject to all stop signals.
internal static class DeskLifetime
{
    internal const long TrialUs = 300_000_000;
    internal static bool TrialEnded(bool supervised,long first,long now) =>
        supervised && first > 0 && now - first >= TrialUs;

    internal static int CaptureSeconds(bool supervised) => supervised ? 360 : 0;
    internal static bool WithinCapture(int seconds,double elapsed,double stream) =>
        seconds == 0 || (elapsed < seconds + 5.0 && stream < seconds);

    // The bridge is allowed to wait for a request only while its parent
    // is still consuming frames. Stop even if the pipe itself is blocked.
    internal sealed class Demand : IDisposable
    {
        private const long TimeoutMs = 15000;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer timer;
        private long last;
        private readonly Action expire;
        private readonly object gate = new object();
        private bool ended;
        internal Demand(Action expire)
        {
            this.expire = expire;
            timer = new Timer(_ => Check(clock.ElapsedMilliseconds), null, 1000, 1000);
        }
        internal void Requested() => Touch(clock.ElapsedMilliseconds);
        internal void Touch(long now)
        {
            lock(gate)
            {
                Check(now);
                if (!ended && now > last) last = now;
            }
        }
        internal void Check(long now)
        {
            lock(gate)
            {
                if (ended || now - last < TimeoutMs) return;
                ended = true;
                expire();
            }
        }
        public void Dispose()
        {
            lock(gate) ended = true;
            timer.Dispose();
        }
    }
}
