using System.Diagnostics;

namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    private static readonly long maxLeftTapDuration = Stopwatch.Frequency * 300 / 1000;
    private readonly RingNavigation leftMenu;
    private readonly LeftRingCursor leftRingCursor;
    private readonly GestureProcessor leftMenuTap;
    private readonly Func<XboxGamepadState,bool>? leftGamepad;
    private readonly Action<ModeMouseButton,bool>? leftMouse;
    private LeftPurpose leftPurpose;
    private ModeMenuSlots? leftSlots;
    private LeftButtonBinding? leftBinding;
    private LeftMoveOutputMode leftMoveOutput;
    private LeftDoubleTapAction doubleTapAction;
    private readonly FnLayerSound? fnSound;
    private volatile bool fnActive;
    internal bool FnActive => fnActive;
    private int leftDoubleTapIntervalMs;
    private enum LeftOutputOwner { Button, Ring, Climb }
    private (ModeKey Key, LeftOutputOwner Owner)? leftHeld;
    private long? lastLeftTapUp;
    private (long Due, ModeKey Action)? delayedLeftSwitch;
    private (LeftPurpose Purpose, long StartedAt, bool IsSecondTap)? leftTapContact;
    internal Action<bool>? LeftMenuBoundary { get; set; }

    private void ConfigureLeft(RuntimeSettings current)
    {
        var binding = current.LeftPurpose == LeftPurpose.Custom ? current.LeftCustomBinding : null;
        bool entranceChanged = leftPurpose != current.LeftPurpose || binding != leftBinding || doubleTapAction != current.LeftDoubleTapAction;
        if (climbMode && (entranceChanged || leftSlots != current.LeftRing.Slots)) Reset(ResetReason.LeftBindingChanged);
        leftSlots = current.LeftRing.Slots;
        if (entranceChanged)
        {
            leftPurpose = current.LeftPurpose;
            leftBinding = binding;
            doubleTapAction = current.LeftDoubleTapAction;
            CancelLeftRing();
            ResetFnLayer();
        }
        if (leftDoubleTapIntervalMs != current.LeftDoubleTapIntervalMs ||
            leftPurpose == LeftPurpose.MOVE && leftMoveOutput != current.LeftMoveOutput)
            ClearLeftTaps();
        leftDoubleTapIntervalMs = current.LeftDoubleTapIntervalMs;
        leftMoveOutput = current.LeftMoveOutput;
    }

    // An ordinary button passes its first press through immediately. Its second
    // DOWN performs the selected double-tap action and consumes the rest of the contact.
    internal bool BeginLeftTap(LeftPurpose purpose, long now)
    {
        lock (gate) return BeginLeftTap(purpose, now, settings.Current);
    }

    private bool BeginLeftTap(LeftPurpose purpose, long now, RuntimeSettings configuration)
    {
        ConfigureLeft(configuration);
        if (stopped || (menu.Open && doubleTapAction == LeftDoubleTapAction.Ring) || purpose != leftPurpose) return false;
        FinishDelayedLeftSwitch(now);
        long maxGap = Stopwatch.Frequency * leftDoubleTapIntervalMs / 1000;
        bool isSecond = lastLeftTapUp is long up && now >= up && now - up <= maxGap;
        lastLeftTapUp = null;
        if (isSecond && purpose != LeftPurpose.MOVE)
        {
            delayedLeftSwitch = null;
            leftTapContact = null;
            return PerformLeftDoubleTap(configuration);
        }
        leftTapContact = (purpose, now, isSecond);
        return false;
    }

    internal bool BeginLeftButton(long now, out bool consumed)
    {
        lock (gate)
        {
            var configuration = settings.Current;
            consumed = false;
            if (stopped || configuration.LeftPurpose != LeftPurpose.Custom ||
                configuration.LeftCustomBinding.Selected is not { } key || leftHeld != null) return false;
            consumed = BeginLeftTap(LeftPurpose.Custom, now, configuration);
            if (key.IsModeSwitch) return true;
            return consumed || SetLeftOutput(key, LeftOutputOwner.Button, true);
        }
    }

    internal void FinishLeftTap(long now, bool qualifies)
    {
        lock (gate)
        {
            var configuration = settings.Current;
            ConfigureLeft(configuration);
            var contact = leftTapContact;
            leftTapContact = null;
            if (qualifies && contact is { Purpose: LeftPurpose.Custom } custom && leftBinding?.Selected is { IsModeSwitch: true } action &&
                !stopped && now >= custom.StartedAt)
            {
                if (now - custom.StartedAt > maxLeftTapDuration) ToggleLocalMode(action);
                else
                {
                    lastLeftTapUp = now;
                    delayedLeftSwitch = (now + Stopwatch.Frequency * leftDoubleTapIntervalMs / 1000, action);
                }
                return;
            }
            if (stopped || !qualifies || contact is not { } tap || configuration.LeftPurpose != tap.Purpose ||
                configuration.LeftDoubleTapIntervalMs != leftDoubleTapIntervalMs ||
                now < tap.StartedAt || now - tap.StartedAt > maxLeftTapDuration) return;
            // MOVE can qualify its second contact only after the final direction sample.
            if (tap.IsSecondTap) PerformLeftDoubleTap(configuration);
            else lastLeftTapUp = now;
        }
    }

    private void ClearLeftTaps()
    {
        delayedLeftSwitch = null;
        lastLeftTapUp = null;
        leftTapContact = null;
    }

    private void FinishDelayedLeftSwitch(long now)
    {
        if (delayedLeftSwitch is { } pending && now > pending.Due)
        {
            delayedLeftSwitch = null;
            ToggleLocalMode(pending.Action);
        }
    }

    private bool PerformLeftDoubleTap(RuntimeSettings configuration)
    {
        if (doubleTapAction == LeftDoubleTapAction.Ring) return OpenLeftRing(configuration.LeftRing);
        if (!presence.Connected) return true;
        if (menu.Open)
        {
            CloseMenu();
            SetHeld(false);
        }
        // A latched normal Toggle has no future UP to release it after switching layers.
        if (!fnActive && !fnModePress && binding.Purpose == ModePurpose.SingleBinding && binding.Behavior == ModePressBehavior.Toggle)
            SetHeld(false);
        fnActive = !fnActive;
        fnSound?.Switched(fnActive);
        return true;
    }

    private void ResetFnLayer()
    {
        fnActive = false;
        fnSound?.Reset();
    }

    internal void LeftDisconnected()
    {
        lock (gate) {
            if (climbMode || climbing) Reset(ResetReason.LeftDisconnected);
            delayedLeftSwitch = null; EndDriving("left_disconnected"); ResetFnLayer();
        }
    }

    // Both hands acquire the menu under the same gate. Only the opening hand
    // confirms it; right Touch can still move the system cursor exactly once.
    internal bool ConfirmLeftRing(LeftPurpose purpose)
    {
        lock (gate)
        {
            ConfigureLeft(settings.Current);
            if (stopped || !leftMenu.Open || leftPurpose != purpose)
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
                if (key?.IsModeSwitch == true) ToggleLocalMode(key);
                else if (key is not null) SetLeftOutput(key, LeftOutputOwner.Ring, true);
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
        if (menu.Open || leftMenu.Open || leftHeld != null) return false;
        try
        {
            PauseSteeringForMenu();
            leftMenu.Show(configuration.MenuBinding);
            if (aimOwnsMotion || climbing) Reset(ResetReason.LeftRingEnter);
            freshTouch = true;
            LeftMenuBoundary?.Invoke(true);
            // Snapshot the source and any relative baseline after fencing old mouse output.
            leftRingCursor.BeginNavigation(configuration.NavigationMode);
            RenewMenuPresentation();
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
        lock (gate) ReleaseLeftOutput(LeftOutputOwner.Ring);
    }

    internal bool LeftButtonUp()
    {
        lock (gate)
        {
            // A Save can turn a held key into a switch. Always release the key
            // captured on DOWN before considering a switch with no device output.
            if (leftHeld is { Owner: LeftOutputOwner.Button }) return ReleaseLeftOutput(LeftOutputOwner.Button);
            return leftTapContact is { Purpose: LeftPurpose.Custom } && leftBinding?.Selected?.IsModeSwitch == true;
        }
    }

    private bool ReleaseLeftOutput(LeftOutputOwner owner) => leftHeld is { } held &&
        held.Owner == owner && SetLeftOutput(held.Key, owner, false);

    internal void CancelLeftRing()
    {
        lock (gate)
        {
            ClearLeftTaps();
            CloseLeftMenu();
            LeftRingUp();
        }
    }

    private bool SetLeftOutput(ModeKey key, LeftOutputOwner owner, bool down)
    {
        string source = owner switch { LeftOutputOwner.Ring => "left_ring", LeftOutputOwner.Climb => "left_climb", _ => "left_button" };
        try
        {
            switch (key.Kind)
            {
                case ModeBindingKind.Keyboard: SetKeyboard(key, down, KeyboardOwner.LeftButton); break;
                case ModeBindingKind.Gamepad:
                    if (leftGamepad?.Invoke(down ? key.Gamepad : default) != true) throw new IOException("左手手柄输出不可用");
                    break;
                case ModeBindingKind.Mouse when owner == LeftOutputOwner.Button && leftMouse != null:
                    leftMouse(key.Mouse, down);
                    break;
                default: throw new IOException("左手按键输出不可用");
            }
            leftHeld = down ? (key, owner) : null;
            log?.Invoke($"{source}_output: binding={key.Id} held={down}");
            return true;
        }
        catch (Exception e)
        {
            leftHeld = null;
            if (key.Kind == ModeBindingKind.Gamepad && down)
                try { leftGamepad?.Invoke(default); } catch { }
            if (key.Kind == ModeBindingKind.Mouse)
                try { leftMouse?.Invoke(key.Mouse, false); } catch { }
            log?.Invoke($"{source}_output_error: {e.Message}");
            return false;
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
        if (leftHeld is { Key.Kind: ModeBindingKind.Gamepad } held && !gamepadReady()) ReleaseLeftOutput(held.Owner);
    }

    private void LeftMenuFault(string message)
    {
        CloseLeftMenu();
        log?.Invoke($"left_ring_fault: {message}");
    }
}
