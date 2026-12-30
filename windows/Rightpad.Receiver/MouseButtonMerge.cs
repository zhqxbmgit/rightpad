namespace Rightpad.Receiver;

internal enum MouseButtonSource
{
    Gesture, Mode, Left,
#if FACE_OUTPUT_CHECK
    Facial,
#endif
}

// Each source owns its own button contribution. The
// shared Virtual HID mouse receives the merged effective state. An edge is only
// submitted when that merged state changes, so one source releasing or being
// cancelled can never release a button another source still requires.
internal sealed class MouseButtonMerge(IMouseOutput output)
{
    private readonly object gate = new();
    private readonly int[] contributions = new int[Enum.GetValues<MouseButtonSource>().Length];
    private int device;        // buttons this router believes the device holds

#if FACE_OUTPUT_CHECK
    internal bool SetFace(ModeMouseButton button, bool down, Func<bool> current)
    {
        lock (gate)
        {
            if (down && !current()) return false;
            Set(MouseButtonSource.Facial, button, down);
            return true;
        }
    }
#endif

    public void Set(MouseButtonSource source, ModeMouseButton button, bool down)
    {
        lock (gate)
        {
            int bit = 1 << (int)button;
            if (!down) Release(source, button, bit);
            else Press(source, button, bit);
        }
    }

    private void Press(MouseButtonSource source, ModeMouseButton button, int bit)
    {
        if ((device & bit) != 0)
        {
            // Already held on the device (including an ambiguous earlier press):
            // record the contribution without creating a second press edge.
            Commit(source, bit, true);
            return;
        }
        // Pessimistic: an ambiguous submission must still be releasable.
        device |= bit;
        output.SetButton(button, true);
        Commit(source, bit, true);
    }

    private void Release(MouseButtonSource source, ModeMouseButton button, int bit)
    {
        Commit(source, bit, false);
        foreach (int mask in contributions)
            if ((mask & bit) != 0) return; // another source still requires it
        if ((device & bit) == 0) return;
        // A failed release keeps the device bit so Dispose or a retry releases it.
        output.SetButton(button, false);
        device &= ~bit;
    }

    private void Commit(MouseButtonSource source, int bit, bool down)
    {
        ref int mask = ref contributions[(int)source];
        mask = down ? mask | bit : mask & ~bit;
    }

    // Read-only diagnostics for tests and status; never drives output.
    internal int GestureMask { get { lock (gate) return contributions[(int)MouseButtonSource.Gesture]; } }
    internal int ModeMask { get { lock (gate) return contributions[(int)MouseButtonSource.Mode]; } }
    internal int DeviceMask { get { lock (gate) return device; } }
}
