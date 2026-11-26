using System.Diagnostics;

namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    private static readonly long maxLeftTapDuration = Stopwatch.Frequency * 300 / 1000;
    private readonly RingNavigation leftMenu;
    private readonly LeftRingCursor leftRingCursor;
    private readonly GestureProcessor leftMenuTap;
    private readonly Func<XboxGamepadState,bool>? leftGamepad;
    private LeftPurpose leftPurpose;
    private int leftDoubleTapIntervalMs;
    private ModeKey? leftRingHeld;
    private long? lastLeftTapUp;
    private (LeftPurpose Purpose, long StartedAt, bool IsSecondTap)? leftTapContact;
    internal Action<bool>? LeftMenuBoundary { get; set; }

    // A face button passes its first press through immediately. Its second
    // DOWN opens the Ring and takes ownership of the rest of that contact.
    internal bool BeginLeftTap(LeftPurpose purpose, long now)
    {
        lock (gate)
        {
            var configuration = settings.Current;
            if (stopped || menu.Open || purpose != leftPurpose || configuration.LeftPurpose != purpose ||
                configuration.LeftDoubleTapIntervalMs != leftDoubleTapIntervalMs) return false;
            long maxGap = Stopwatch.Frequency * leftDoubleTapIntervalMs / 1000;
            bool isSecond = lastLeftTapUp is long up && now >= up && now - up <= maxGap;
            lastLeftTapUp = null;
            if (isSecond && purpose != LeftPurpose.MOVE)
            {
                leftTapContact = null;
                return OpenLeftRing(configuration.LeftRing);
            }
            leftTapContact = (purpose, now, isSecond);
            return false;
        }
    }

    internal void FinishLeftTap(long now, bool qualifies)
    {
        lock (gate)
        {
            var contact = leftTapContact;
            leftTapContact = null;
            var configuration = settings.Current;
            if (stopped || !qualifies || contact is not { } tap || configuration.LeftPurpose != tap.Purpose ||
                configuration.LeftDoubleTapIntervalMs != leftDoubleTapIntervalMs ||
                now < tap.StartedAt || now - tap.StartedAt > maxLeftTapDuration) return;
            // MOVE can qualify its second contact only after the final direction sample.
            if (tap.IsSecondTap) OpenLeftRing(configuration.LeftRing);
            else lastLeftTapUp = now;
        }
    }

    private void ClearLeftTaps()
    {
        lastLeftTapUp = null;
        leftTapContact = null;
    }

    // Both hands acquire the menu under the same gate. Only the opening hand
    // confirms it; right Touch can still move the system cursor exactly once.
    internal bool ConfirmLeftRing(LeftPurpose purpose)
    {
        lock (gate)
        {
            if (stopped || !leftMenu.Open || settings.Current.LeftPurpose != purpose || leftPurpose != purpose)
                return false;
            try
            {
                if (clock() >= presentationUntil)
                {
                    LeftMenuFault("菜单显示未响应");
                    return true;
                }
                // Sample again at confirmation, even if WPF has not drawn this position yet.
                leftMenu.Refresh();
                var selection = leftMenu.Snapshot!;
                var key = selection.Hovered < 0 ? null : selection.Configuration.Slots[selection.Hovered].Selected;
                CloseLeftMenu();
                if (key is not null) SetLeftRingOutput(key, true);
            }
            catch (Exception e)
            {
                LeftMenuFault(e.Message);
            }
            return true;
        }
    }

    private bool OpenLeftRing(LeftRingSettings configuration)
    {
        if (menu.Open || leftMenu.Open || leftRingHeld is not null) return false;
        try
        {
            leftMenu.Show(configuration.MenuBinding);
            freshTouch = true;
            LeftMenuBoundary?.Invoke(true);
            // Snapshot the source and any relative baseline after fencing old mouse output.
            leftRingCursor.BeginNavigation(configuration.NavigationMode);
            presentationUntil = clock() + 2 * Stopwatch.Frequency;
            log?.Invoke("left_ring_open");
            return true;
        }
        catch (Exception e)
        {
            LeftMenuFault(e.Message);
            return false;
        }
    }

    internal void LeftRingUp()
    {
        lock (gate)
        {
            if (leftRingHeld is { } key) SetLeftRingOutput(key, false);
        }
    }

    internal void CancelLeftRing()
    {
        lock (gate)
        {
            ClearLeftTaps();
            CloseLeftMenu();
            LeftRingUp();
        }
    }

    private void SetLeftRingOutput(ModeKey key, bool down)
    {
        try
        {
            if (key.Kind == ModeBindingKind.Keyboard) SetKeyboard(key, down, outputKey);
            else if (key.Kind != ModeBindingKind.Gamepad || leftGamepad?.Invoke(down ? key.Gamepad : default) != true)
                throw new IOException("左手菜单手柄输出不可用");
            leftRingHeld = down ? key : null;
            log?.Invoke($"left_ring_output: binding={key.Id} held={down}");
        }
        catch (Exception e)
        {
            leftRingHeld = null;
            if (key.Kind == ModeBindingKind.Gamepad && down)
                try { leftGamepad?.Invoke(default); } catch { }
            log?.Invoke($"left_ring_output_error: {e.Message}");
        }
    }

    // A shared HID key changes state only at the first press or last release.
    // The native device accepts distinct simultaneous keys on this same handle.
    private void SetKeyboard(ModeKey key, bool down, ModeKey? otherHand)
    {
        if (otherHand == key) return;
        try
        {
            keyboard ??= keyboardFactory();
            keyboard.Set(key, down);
        }
        catch
        {
            if (otherHand is { Kind: ModeBindingKind.Keyboard })
            {
                try { keyboard?.Set(otherHand, false); } catch { }
                if (otherHand == outputKey) { held = false; outputKey = null; error = "键盘输出中断"; menuEnvironmentFault = false; }
                if (otherHand == leftRingHeld) leftRingHeld = null;
            }
            // A failed native press or release may already have reached the device.
            try { keyboard?.Set(key, false); } catch { }
            try { keyboard?.Dispose(); } catch (Exception e) { log?.Invoke($"mode_keyboard_cleanup_error: {e.Message}"); }
            keyboard = null;
            throw;
        }
    }

    private void CloseLeftMenu()
    {
        if (!leftMenu.Open) return;
        leftMenu.Close();
        leftMenuTap.Reset();
        freshTouch = true;
        LeftMenuBoundary?.Invoke(false);
        log?.Invoke("left_ring_close");
    }

    private void MaintainLeftRing(long now)
    {
        if (leftMenu.Open && now >= presentationUntil) LeftMenuFault("菜单显示未响应");
        if (leftMenu.Open)
        {
            try { leftMenu.Refresh(); }
            catch (Exception e) { LeftMenuFault(e.Message); }
        }
        if (leftRingHeld is { Kind: ModeBindingKind.Gamepad } key && !gamepadReady()) SetLeftRingOutput(key, false);
    }

    private void LeftMenuFault(string message)
    {
        CloseLeftMenu();
        log?.Invoke($"left_ring_fault: {message}");
    }
}
