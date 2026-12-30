namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    // Diagnostics keep their existing names. Only the explicit policy controls which
    // modes survive. The active contact and its output always end, even during a takeover.
    private sealed record ResetReason(string LogName, bool KeepDriving = false, bool KeepClimbMode = false)
    {
        public static readonly ResetReason AimDownFenced = new("aim_down_fenced");
        public static readonly ResetReason AimOutputError = new("aim_output_error");
        public static readonly ResetReason AimUpSuperseded = new("aim_up_superseded");
        public static readonly ResetReason BindingChanged = new("binding_changed");
        public static readonly ResetReason Cancel = new("cancel");
        public static readonly ResetReason ClimbButtonError = new("climb_button_error");
        public static readonly ResetReason ClimbOutputError = new("climb_output_error");
        public static readonly ResetReason ClimbUnavailable = new("climb_unavailable");
        public static readonly ResetReason DrivingSwitch = new("driving_switch");
        public static readonly ResetReason GamepadUnavailable = new("gamepad_unavailable");
        public static readonly ResetReason GestureNotSynchronized = new("gesture_not_synchronized");
        public static readonly ResetReason GestureSnapshotMismatch = new("gesture_snapshot_mismatch");
        public static readonly ResetReason LayoutChanged = new("layout_changed");
        public static readonly ResetReason LeaseExpired = new("lease_expired");
        public static readonly ResetReason LeftBindingChanged = new("left_binding_changed");
        public static readonly ResetReason LeftDisconnected = new("left_disconnected");
        public static readonly ResetReason MenuCursorError = new("menu_cursor_error");
        public static readonly ResetReason MenuDisplayError = new("menu_display_error");
        public static readonly ResetReason MenuNavigationError = new("menu_navigation_error");
        public static readonly ResetReason MenuOutputError = new("menu_output_error");
        public static readonly ResetReason MenuPresentationTimeout = new("menu_presentation_timeout");
        public static readonly ResetReason MenuReleaseError = new("menu_release_error");
        public static readonly ResetReason OutputError = new("output_error");
        public static readonly ResetReason PresenceChange = new("presence_change");
        public static readonly ResetReason Stop = new("stop");
        public static readonly ResetReason TouchCancel = new("touch_cancel");

        // Keep the mode itself only at these transitions. Two distinct policies
        // intentionally share the historical touch_supersedes_aim diagnostic.
        public static readonly ResetReason ClimbSwitch = new("climb_switch");
        public static readonly ResetReason DrivingAimConflict = new("touch_supersedes_aim", KeepDriving: true);
        public static readonly ResetReason LeftRingEnter = new("left_ring_enter", KeepDriving: true, KeepClimbMode: true);
        public static readonly ResetReason OrdinaryTouchTakeover = new("touch_supersedes_aim", KeepDriving: true, KeepClimbMode: true);
    }

    private void Reset(ResetReason reason)
    {
#if FACE_OUTPUT_CHECK
        // Losing the independent stop control revokes this trial as well.
        faceStop?.Stop(FaceStopReason.ModeUnavailable);
#endif
        EndClimb();
        if (climbMode && !reason.KeepClimbMode)
        {
            climbMode = false;
            revision++;
            ReleaseLeftOutput(LeftOutputOwner.Climb);
            ClearLeftTaps();
            ClimbLayerChanged?.Invoke(false);
            log?.Invoke("climb_mode: inactive reason=" + reason.LogName);
        }
        if (!reason.KeepDriving) EndDriving(reason.LogName);
        CloseMenu();
        SetHeld(false);
        if (aimOwnsMotion) AbortAimMotion?.Invoke();
        aimOwnsMotion = false;
        lastAimEdge = null;
        touching = held = armed = false;
        ack = contact = 0;
        last = default;
        releaseAt = replyAt = 0;
        contactBinding = null;
        contactRevision = 0;
        gesturePulse = closeContact = fnModePress = false;
        generation = (ulong)Interlocked.Increment(ref generationSource);
        log?.Invoke($"mode_reset: reason={reason.LogName} generation={generation}");
    }
}
