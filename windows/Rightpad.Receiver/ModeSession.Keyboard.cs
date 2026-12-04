namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    [Flags]
    private enum KeyboardOwner { None = 0, Right = 1, LeftButton = 2, Move = 4, Driving = 8 }

    private readonly Dictionary<ModeKey, KeyboardOwner> keyboardOwners = [];
    private int keyboardGeneration;
    internal int KeyboardGeneration => Volatile.Read(ref keyboardGeneration);

    private static readonly ModeKey[] movementKeys = ModeKeys.All
        .Where(key => key.Kind == ModeBindingKind.Keyboard && key.Id is "W" or "A" or "S" or "D").ToArray();
    private static readonly double octantBoundarySlope = Math.Tan(Math.PI / 8);

    // The HUD and HID report use the same eight sectors, including points on their boundaries.
    internal static (int X, int Y) MoveKeyboardDirection(XboxGamepadState direction)
    {
        int x = direction.LeftThumbX, y = direction.LeftThumbY;
        return (Math.Abs(x) >= Math.Abs(y) * octantBoundarySlope ? Math.Sign(x) : 0,
                Math.Abs(y) >= Math.Abs(x) * octantBoundarySlope ? Math.Sign(y) : 0);
    }

    internal bool SetMoveKeyboard(XboxGamepadState direction, int generation)
    {
        lock (gate)
        {
            if (stopped || generation != keyboardGeneration) return false;
            var (x, y) = MoveKeyboardDirection(direction);
            // Eight sectors of 45 degrees. In stick coordinates, positive Y is forward.
            string? horizontal = x < 0 ? "A" : x > 0 ? "D" : null;
            string? vertical = y > 0 ? "W" : y < 0 ? "S" : null;
            try
            {
                // Release obsolete directions before pressing their opposites. Shared keys stay down.
                foreach (var key in movementKeys)
                    if (key.Id != vertical && key.Id != horizontal) SetKeyboard(key, false, KeyboardOwner.Move);
                foreach (var key in movementKeys)
                    if (key.Id == vertical || key.Id == horizontal) SetKeyboard(key, true, KeyboardOwner.Move);
                return true;
            }
            catch (Exception e)
            {
                log?.Invoke($"left_move_keyboard_error: {e.Message}");
                return false;
            }
        }
    }

    // All keyboard owners share the same physical HID keys and device handle.
    private void SetKeyboard(ModeKey key, bool down, KeyboardOwner owner)
    {
        var previous = keyboardOwners.GetValueOrDefault(key);
        var next = down ? previous | owner : previous & ~owner;
        if (previous == next) return;
        // Track a press before submission. A failure can occur after the device received it.
        if (next != KeyboardOwner.None) keyboardOwners[key] = next;
        if (previous == KeyboardOwner.None || next == KeyboardOwner.None)
        {
            try
            {
                keyboard ??= keyboardFactory();
                keyboard.Set(key, down);
            }
            catch
            {
                if (outputKey?.Kind == ModeBindingKind.Keyboard)
                {
                    held = false;
                    outputKey = null;
                    error = "键盘输出中断";
                    menuEnvironmentFault = false;
                }
                if (leftHeld is { Key.Kind: ModeBindingKind.Keyboard }) leftHeld = null;
                CloseKeyboard();
                throw;
            }
        }
        if (!down && next == KeyboardOwner.None) keyboardOwners.Remove(key);
        if (owner == KeyboardOwner.Move) log?.Invoke($"left_move_key: binding={key.Id} held={down}");
    }

    private void CloseKeyboard()
    {
        foreach (var key in keyboardOwners.Keys)
        {
            try { keyboard?.Set(key, false); } catch { /* Device disposal also releases held keys. */ }
        }
        keyboardOwners.Clear();
        Interlocked.Increment(ref keyboardGeneration);
        try { keyboard?.Dispose(); }
        catch (Exception e) { log?.Invoke($"mode_keyboard_cleanup_error: {e.Message}"); }
        keyboard = null;
    }
}
