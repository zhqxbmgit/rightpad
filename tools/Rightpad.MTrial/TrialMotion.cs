using Rightpad.Receiver.TrialMath;

namespace Rightpad.Receiver;

// Compiled only into the isolated P4 task. A uses original M8 + Q0-C.
// For B the very same M8 reconstruction feeds the frozen P3 stage, with
// one output ledger, one clock, and no second mouse or rescaling.
internal sealed partial class ResampledMotion
{
    private readonly FilterStage trialStage = new(Kernel.Candidates.Single(k => k.Id == "M5-L24"));
    private long trialDue, trialContacts;
    private bool trialB;
    private double fingerDistance;
    private Point2 trialOffset, trialEndpoint;

    internal (bool B, bool Idle, long Contacts, double Travel) TrialState
    {
        get { lock (gate) return (trialB, session is null && nextDeadline == 0 && trialDue == 0, trialContacts, fingerDistance); }
    }

    internal bool TrySelectTrial(bool b)
    {
        lock (gate)
        {
            if (disposed || !directReconstruction || UsesLongDelay || !TrialState.Idle ||
                ActivePeriodMsLocked != 1 || activeProfile != MotionProfile.Normal ||
                requestedProfile != MotionProfile.Normal) return false;
            ClearTrial();
            trialB = b;
            return true;
        }
    }

    public (long Generation, long? Deadline) Schedule
    {
        get { lock (gate) return trialDue == 0 ? CoreSchedule : (generation, trialDue); }
    }

    private void ClearTrial()
    {
        trialDue = 0;
        trialEndpoint = trialOffset = default;
        trialStage.Clear();
    }

    private void Enqueue(TouchPacket packet, long receivedAt, double sx, double sy)
    {
        lock (gate)
        {
            var h = packet.Header;
            bool down = h.EventType == TouchEventType.Down;
            bool accepted = !settling && session == h.SessionId && run == h.SenderRunId;
            if (down) trialContacts++;
            else if (accepted)
            {
                double x = rawX, y = rawY;
                foreach (var sample in packet.Samples)
                {
                    double dx = sample.X - x, dy = sample.Y - y;
                    fingerDistance += Math.Sqrt(dx * dx + dy * dy);
                    x = sample.X; y = sample.Y;
                }
            }
            if (!trialB) { EnqueueCore(packet, receivedAt, sx, sy); return; }
            try
            {
                if (down)
                {
                    if (run != h.SenderRunId || (session != null && !settling)) ClearTrial();
                    if (session == null) trialOffset = trialEndpoint;
                }
                else if (!accepted && !settling && session != null) ClearTrial();

                EnqueueCore(packet, receivedAt, sx, sy);
                if (down || accepted) trialEndpoint = trialOffset + new Point2(targetX, targetY);
                if (down)
                {
                    trialStage.Begin(lastPointTime, trialEndpoint);
                    if (trialDue == 0) trialDue = lastPointTime;
                    Changed?.Invoke();
                }
            }
            catch { ClearTrial(); throw; }
        }
    }

    public void Tick(long actualWake, long expectedGeneration)
    {
        lock (gate)
        {
            if (!trialB) { TickCore(actualWake, expectedGeneration); return; }
            if (disposed || generation != expectedGeneration || trialDue == 0 || actualWake < trialDue) return;
            try
            {
                // Missed opportunities hold the last observed position. Never inject a burst.
                long skipped = (actualWake - trialDue) / period;
                trialDue += skipped * period;
                for (long i = Math.Min(25, skipped); i > 0; --i)
                    trialStage.Step(trialDue - i * period, default, session == null, false, SubmitTrial);
                trialDue += period;
                TickCore(actualWake, expectedGeneration);
                bool released = session == null;
                var position = released ? trialEndpoint : trialOffset + new Point2(playedX, playedY);
                if (trialStage.Step(actualWake, position, released, true, SubmitTrial)) ClearTrial();
            }
            catch
            {
                ClearTrial();
                Clear(now(), aborted: true);
                throw;
            }
        }
    }

    private void SubmitTrial(int x, int y)
    {
        output(x, y);
        outputEvents++; lastOutput = now(); totalX += x; totalY += y;
    }
}
