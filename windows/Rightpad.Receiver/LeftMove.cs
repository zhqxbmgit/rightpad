using System.Diagnostics;

namespace Rightpad.Receiver;

internal sealed class LeftMoveContact(MenuPlacement placement)
{
    public MenuPlacement Placement { get; } = placement;
    public volatile bool PresentationFailed;
}

internal sealed record LeftMoveView(LeftMoveContact Contact, double OffsetX, double OffsetY)
{
    public MenuPlacement Placement => Contact.Placement;
}

// The receive loop owns the gesture and the left-hand contribution. WPF reads only the view.
internal sealed class LeftMove(IModeMenuCursor cursor, Func<(long X, long Y)> submittedDisplacement,
    Func<XboxGamepadState, bool> submitStick, ModeSession? keyboard, Action<string>? log = null)
{
    private static readonly long sampleInterval = Stopwatch.Frequency / 60;
    private LeftMoveView? view;
    private LeftMoveContact? contact;
    private (long X, long Y) origin;
    private XboxGamepadState lastDirection, output;
    private LeftMoveOutputMode outputMode;
    private int keyboardGeneration;
    public LeftMoveView? View => Volatile.Read(ref view);
    public long? NextSample { get; private set; }
    public bool Active => view != null || output != default;
    private bool PresentationFailed => contact?.PresentationFailed == true;

    public bool RequiresRelease(RuntimeSettings settings) => Active &&
        (PresentationFailed || settings.LeftPurpose != LeftPurpose.MOVE || settings.LeftMoveOutput != outputMode ||
        outputMode == LeftMoveOutputMode.KeyboardWasd && keyboardGeneration != keyboard?.KeyboardGeneration);

    public bool Begin(long now, LeftMoveOutputMode mode)
    {
        if (mode == LeftMoveOutputMode.KeyboardWasd && keyboard == null) return false;
        int generation = keyboard?.KeyboardGeneration ?? 0;
        // A settings-thread keyboard release can fail between the receive-loop check and this DOWN.
        // Closing that device released the previous lock, even if this contact selects the same direction.
        if (outputMode == LeftMoveOutputMode.KeyboardWasd && generation != keyboardGeneration) output = default;
        outputMode = mode;
        keyboardGeneration = generation;
        try
        {
            var placement = cursor.Capture(100);
            origin = submittedDisplacement();
            lastDirection = default;
            contact = new(placement);
            Volatile.Write(ref view, new(contact, 0, 0));
            NextSample = now + sampleInterval;
            return true;
        }
        catch (IOException e) { log?.Invoke($"left_move_capture_failed: {e.Message}"); Clear(); return false; }
    }

    public bool Sample(long now)
    {
        if (view is not { } previous) return false;
        if (PresentationFailed) { Clear(); return false; }
        // Keep the overlay's display validity check even when the game pins the cursor.
        try { cursor.Read(previous.Placement); }
        catch (IOException e) { log?.Invoke($"left_move_read_failed: {e.Message}"); Clear(); return false; }
        var position = submittedDisplacement();
        double x = position.X - origin.X, y = position.Y - origin.Y;
        double distance = Math.Sqrt(x * x + y * y);
        if (x != previous.OffsetX || y != previous.OffsetY)
            Volatile.Write(ref view, new(previous.Contact, x, y));
        NextSample = now + sampleInterval;
        if (distance <= 2)
            return lastDirection == default || Set(default);
        lastDirection = new(LeftThumbX: Axis(x / distance), LeftThumbY: Axis(-y / distance));
        return Set(lastDirection);
    }

    // Only a valid release that never selected a direction can be a tap.
    public bool Finish(long now)
    {
        if (!Sample(now)) return false;
        var direction = lastDirection;
        bool submitted = Set(direction);
        CloseView();
        return submitted && direction == default;
    }

    public void Clear()
    {
        CloseView();
        contact = null;
        lastDirection = default;
        Set(default);
    }

    private void CloseView()
    {
        Volatile.Write(ref view, null);
        NextSample = null;
    }

    private bool Set(XboxGamepadState next)
    {
        if (output == next) return true;
        bool submitted = outputMode == LeftMoveOutputMode.KeyboardWasd
            ? keyboard!.SetMoveKeyboard(next, keyboardGeneration) : submitStick(next);
        if (submitted) { output = next; return true; }
        CloseView();
        lastDirection = output = default; // The runtime closes a failed output device.
        return false;
    }

    private static short Axis(double value) => (short)Math.Round(value * (value < 0 ? 32768 : 32767));
}
