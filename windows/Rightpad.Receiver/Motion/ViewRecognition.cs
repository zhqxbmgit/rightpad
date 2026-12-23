namespace Rightpad.Receiver;

internal readonly record struct ViewRect(int Left, int Top, int Right, int Bottom)
{
    public bool Valid => Right > Left && Bottom > Top;
    public bool Contains(ViewRect r) => Left <= r.Left && Top <= r.Top && Right >= r.Right && Bottom >= r.Bottom;
}

internal enum PointerArea { Unknown, Free, Client, Full }
internal readonly record struct ViewWindow(nint Handle, uint Process, uint Thread, ViewRect Client, ViewRect Desktop)
{
    public PointerArea Area(ViewRect clip)
    {
        if (!Client.Valid || !Desktop.Valid || !Desktop.Contains(Client)) return PointerArea.Unknown;
        if (clip == Desktop) return Client == Desktop ? PointerArea.Full : PointerArea.Free;
        return clip == Client ? PointerArea.Client : PointerArea.Unknown;
    }
}

// Mouse bits: 1 = only left, other buttons disqualify a return click.
// PadStamp is negative when a quiet interval can't be proven.
internal readonly record struct ViewFrame(long Start, long End, ViewWindow Window, PointerArea Area,
    bool Visible, int Mouse, long PadStamp);

internal sealed record ViewDecision(object Activation, long Start, long End, object? Permit, bool Fault);

// Single writer, one instance per activation. A permit is never reused once revoked,
// even if an entire menu round trip happens between two real displacement samples.
internal sealed class ViewRecognition(object activation, long frequency)
{
    private ViewFrame? last;
    private long? shown, released, settling;
    private bool pressed;
    private object? permit;
    private long Ms(int ms) => frequency * ms / 1000;
    private void Reset()
    {
        last = null;
        shown = released = settling = null;
        pressed = false;
        permit = null;
    }

    public ViewDecision Observe(ViewFrame f, bool fault = false)
    {
        if (fault || f.Window.Handle == 0 || f.Area == PointerArea.Unknown ||
            f.End < f.Start || f.End - f.Start > Ms(16))
        {
            Reset();
            return new(activation, f.Start, f.End, null, fault || f.Window.Handle != 0);
        }
        if (last is { } old && (old.Window != f.Window || f.Start < old.End || f.End - old.End > Ms(32) ||
            (permit != null && f.End - old.Start > Ms(32))))
            Reset();

        var z = last;
        bool gap = z is { } prev && f.End - prev.End > Ms(16);
        if (gap && z is { } before)
        {
            bool quiet = before.Mouse == 0 && f.Mouse == 0 && before.PadStamp >= 0 && f.PadStamp == before.PadStamp;
            if (!(quiet && before.Visible && f.Visible && shown is long start && before.End - start >= Ms(500)))
                shown = null;
            pressed = false;
            released = settling = null;
            if (!quiet) permit = null;
        }

        if (f.Visible || f.Area == PointerArea.Free)
        {
            permit = null;
            settling = null;
        }
        if (f.Visible && f.Area == PointerArea.Full)
        {
            shown ??= f.End;
            if (f.Mouse == 1 && z is { Visible:true, Mouse:0 })
            {
                pressed = f.End - shown >= Ms(500);
                released = null;
            }
            else if (f.Mouse == 0 && pressed)
            {
                released = z is { Visible:true, Mouse:1 } ? f.End : null;
                pressed = false;
            }
            else if (f.Mouse > 1)
            {
                pressed = false;
                released = null;
            }
        }
        else
        {
            bool click = f.Area == PointerArea.Full && z is { Visible:true } && released is long up &&
                f.End > up && f.End - up <= Ms(250);
            bool lockAgain = f.Area == PointerArea.Client && z is { Area:PointerArea.Free };
            if (!gap && !f.Visible && f.Mouse == 0 && (click || lockAgain)) settling = f.End;
            shown = released = null;
            pressed = false;
        }
        if (f.Mouse != 0) settling = null;
        if (settling is long since && f.End - since >= Ms(200)) permit ??= new object();
        last = f;
        return new(activation, f.Start, f.End, permit, false);
    }
}

// A reader never blocks on native observations. Only DOWN can acquire a permit.
internal sealed class ViewFeed(long frequency)
{
    private ViewDecision? latest;
    public void Publish(ViewDecision? value) => Volatile.Write(ref latest, value);
    public bool StillValid(SensitivitySettings settings, Func<long> now, object permit)
    {
        var d = Volatile.Read(ref latest);
        if (d == null || d.Activation != settings.Activation || d.Permit != permit || d.Fault) return false;
        long at = now();
        return d.End <= at && at - d.Start <= frequency * 32 / 1000;
    }
    public ViewDecision? Fresh(SensitivitySettings settings, long at, bool newContact)
    {
        var d = Volatile.Read(ref latest);
        return d != null && d.Activation == settings.Activation && d.End <= at &&
            at - d.Start <= frequency * (newContact ? 16 : 32) / 1000 ? d : null;
    }
}
