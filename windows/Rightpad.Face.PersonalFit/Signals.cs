using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

internal static class Decisions
{
    // Frozen with the onnx model. Confidence in "none" alone never arms
    // a new action: a typical natural appearance must also be present.
    internal static Evidence Decide(Scores s)
    {
        if (!(s.None is >= 0 and <= 1 && s.Left is >= 0 and <= 1 && s.Right is >= 0 and <= 1 &&
              s.Relax is >= 0 and <= 1 && Math.Abs(s.None+s.Left+s.Right-1) <= 1e-5))
            throw new InvalidDataException("Prediction");
        if (s.None >= .75 && s.Relax >= .75) return Evidence.Rest;
        if (s.None >= .65 && s.Relax <= .30) return Evidence.Veto;
        if (s.Relax > .32) return Evidence.Reject;
        if (s.Left >= .70 && s.Left - Math.Max(s.Right,s.None) >= .46) return Evidence.Left;
        if (s.Right >= .70 && s.Right - Math.Max(s.Left,s.None) >= .46) return Evidence.Right;
        return Evidence.Reject;
    }

    internal static Intent Top(Scores s) => s.Left > Math.Max(s.None,s.Right) ? Intent.Left :
        s.Right > Math.Max(s.None,s.Left) ? Intent.Right : Intent.None;
}

internal sealed class Signals
{
    private readonly LossNotice notice = new();
    private Ticket previous;
    private long latest, lastRest, highSource = -1, highArrival, highCapture;
    private int rests;
    private Intent pending;
    private bool stopped;
    internal Light State { get; private set; }
    internal bool Notice => notice.Shown;
    internal int Starts { get; private set; }

    private Light Publish(Intent side, long now, bool missing = false)
    {
        State = new(side, missing);
        notice.Update(State, now);
        return State;
    }

    private Light Reset(long now, bool missing)
    {
        rests = 0;
        lastRest = 0;
        pending = Intent.None;
        return Publish(Intent.None, now, missing);
    }

    internal Light Poll(long now)
    {
        if (stopped) return State;
        if (now < latest) return Stop();
        latest = now;
        if (previous != default && !previous.Current(now)) return Reset(now, true);
        notice.Update(State, now);
        return State;
    }

    internal Light Receive(Ticket key, long now, Evidence next)
    {
        Poll(now);
        if (stopped) return State;
        bool valid = key.Run == 1 && key.Capture > highCapture && key.Source > highSource &&
            key.ArrivalUs > highArrival && key.Current(now);
        highSource = Math.Max(highSource, key.Source);
        highCapture = Math.Max(highCapture, key.Capture);
        if (key.ArrivalUs <= now) highArrival = Math.Max(highArrival, key.ArrivalUs);
        if (!valid) return Reset(now, true);
        previous = key;
        if (next == Evidence.Rest)
        {
            rests = Math.Min(2,rests+1);
            lastRest = key.ArrivalUs;
            pending = Intent.None;
            return Publish(Intent.None,now);
        }
        if (next is Evidence.Missing or Evidence.Veto) return Reset(now,next == Evidence.Missing);
        if (next == Evidence.Reject)
        {
            // A short undecided transition can precede an action. It can
            // neither extend an active light nor bridge a loss/veto.
            if (State.Side != Intent.None || rests < 2 || key.ArrivalUs-lastRest > 200_000)
                return Reset(now,false);
            pending = Intent.None;
            return Publish(Intent.None,now);
        }
        Intent side = next switch
        {
            Evidence.Left => Intent.Left,
            Evidence.Right => Intent.Right,
            _ => throw new InvalidDataException("Signal")
        };
        if (State.Side == side) return State;
        if (State.Side != Intent.None || rests < 2 || pending != Intent.None && pending != side)
            return Reset(now, false);
        if (pending == Intent.None)
        {
            if (key.ArrivalUs-lastRest > 250_000) return Reset(now,false);
            pending = side;
            return Publish(Intent.None,now);
        }
        rests = 0;
        pending = Intent.None;
        Starts++;
        return Publish(side,now);
    }

    internal Light Stop()
    {
        stopped = true;
        previous = default;
        return Reset(latest, false);
    }
}
