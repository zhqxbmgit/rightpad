namespace Rightpad.FingerStudy;

internal interface IReader
{
    double Now { get; }
    Task<TouchDevice> Prepare(CancellationToken token);
    Task CheckForeground(CancellationToken token);
    Task Stream(TouchDevice surface, Action<Touch> send, CancellationToken token);
}

internal enum Stage { Connecting, Rest, ReleaseFirst, Ready, Contact, Checking, Stopped }

// Single-threaded. The view serializes timer ticks and stamped input on its dispatcher.
internal sealed class Capture(Lesson lesson, bool repeat)
{
    public Lesson Lesson { get; private set; } = lesson;
    public Stage Stage { get; private set; } = Stage.Connecting;
    public Phase Phase => guide!.Phase;
    public bool EarlyLift { get; private set; }
    private Guide? guide;
    private Screen? screen;
    private double readyAfter;
    private bool extraContact;

    public void Begin(Screen surface, double now)
    {
        if (Stage != Stage.Connecting) return;
        screen = surface;
        Rest(now, false);
    }

    private void Rest(double now, bool retry)
    {
        Stage = extraContact ? Stage.ReleaseFirst : Stage.Rest;
        readyAfter = now + 1250;
        EarlyLift = retry;
        guide = new Guide(Lesson, screen!);
    }

    public bool Pulse(double now)
    {
        if (Stage == Stage.Rest && now >= readyAfter)
        {
            Stage = Stage.Ready;
            // Discard input already queued before the "ready" invitation.
            readyAfter = now;
            return true;
        }
        return Stage == Stage.Contact && guide!.Advance(now);
    }

    public Trial? Input(Touch p)
    {
        if (Stage is Stage.Checking or Stage.Rest or Stage.ReleaseFirst)
        {
            extraContact = p.Action != ActionKind.Up;
            if (Stage != Stage.Checking)
            {
                if (extraContact) Stage = Stage.ReleaseFirst;
                else if (Stage == Stage.ReleaseFirst) Rest(p.HostMs, false);
            }
            return null;
        }
        if (Stage == Stage.Ready)
        {
            if (p.Action == ActionKind.Up) return null;
            if (p.Action != ActionKind.Down || p.HostMs < readyAfter)
            {
                Stage = Stage.ReleaseFirst;
                return null;
            }
            Stage = Stage.Contact;
        }
        if (Stage != Stage.Contact) return null;
        var trial = guide!.Accept(p);
        if (trial != null) Stage = Stage.Checking;
        else if (p.Action == ActionKind.Up) Rest(p.HostMs, true);
        return trial;
    }

    public void Saved(double now, Lesson? next)
    {
        if (Stage != Stage.Checking) return;
        if (repeat || next is null) Stop();
        else
        {
            Lesson = next.Value;
            Rest(now, false);
        }
    }

    // A click can arrive before the finger's Up reaches the device reader.
    // Discard the whole contact, including its tail, before arming the next prompt.
    public bool CanSkip => !repeat && Plan.IsDirection(Lesson) &&
        Stage is Stage.Rest or Stage.ReleaseFirst or Stage.Ready or Stage.Contact;

    public void Skip(double now, Lesson? next)
    {
        if (!CanSkip) return;
        if (next == null) { Stop(); return; }
        extraContact = Stage is Stage.Contact or Stage.ReleaseFirst;
        Lesson = next.Value;
        Rest(now, false);
    }

    public void Stop()
    {
        Stage = Stage.Stopped;
        guide = null;
    }
}
