namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    private bool climbMode, climbing;
    private ModePurpose ActivePurpose => climbMode ? ModePurpose.Climb : binding.Purpose;
    private bool UsesRawMode => ActivePurpose is ModePurpose.FireAndAim or ModePurpose.Climb;

    private enum ClimbTap { None, Exit, OpenRing }
    private ClimbTap climbTap;
    private bool climbTapCandidate;
    private ulong climbTapWindowNs;
    private TouchSample climbOrigin;
    private short climbX;
    internal Action? ClimbBoundary { get; set; }

    private void ToggleLocalMode(ModeKey action, ClimbTap entry = ClimbTap.None)
    {
        if (action.Kind == ModeBindingKind.Driving) ToggleDriving();
        else if (action.Kind == ModeBindingKind.Climb) ToggleClimb(entry);
    }

    private ClimbTap MReturnAction(ClimbTap entry)
    {
        if (entry == ClimbTap.Exit || binding is { Purpose: ModePurpose.SingleBinding, Kind: ModeBindingKind.Climb })
            return ClimbTap.Exit;
        bool hasRightRing = binding.Purpose == ModePurpose.ShortcutMenu ||
            binding.Purpose == ModePurpose.GestureBinding && binding.Gesture.Second.Menu;
        if (hasRightRing && Enumerable.Range(0,6).Any(i => binding.Slots[i].Kind == ModeBindingKind.Climb))
            return ClimbTap.OpenRing;
        // A gesture can finish using its DOWN snapshot after its old slot has been edited.
        if (entry == ClimbTap.OpenRing || binding.Purpose == ModePurpose.GestureBinding &&
            Enumerable.Range(0,3).Any(i => binding.Gesture[i].Kind == ModeBindingKind.Climb))
            return ClimbTap.Exit;
        return ClimbTap.None;
    }

    private void ToggleClimb(ClimbTap entry = ClimbTap.None)
    {
        if (!climbMode && (stopped || !presence.Connected || !extended || geometry == null || !gamepadReady())) return;
        Reset("climb_switch", keepClimbMode: true);
        climbMode = !climbMode && error == null;
        climbTap = climbMode ? MReturnAction(entry) : ClimbTap.None;
        revision++;
        freshTouch = true;
        log?.Invoke(climbMode ? "climb_mode: active" : "climb_mode: inactive");
        Reply(clock(), true);
    }

    private void BeginClimb(TouchSample origin)
    {
        ClimbBoundary?.Invoke();
        ClearLeftTaps();
        climbOrigin = origin;
        climbTapCandidate = climbMode && climbTap != ClimbTap.None;
        climbTapWindowNs = (ulong)settings.Current.TapMaxDurationMs * 1_000_000;
        climbing = true;
    }

    private void ObserveClimbTap(TouchPacket touch)
    {
        if (!climbTapCandidate) return;
        double limit = geometry!.Density * 3;
        foreach (var sample in touch.Samples)
        {
            if (Math.Abs(sample.X - climbOrigin.X) > limit || Math.Abs(sample.Y - climbOrigin.Y) > limit ||
                sample.TimestampNs < climbOrigin.TimestampNs || sample.TimestampNs - climbOrigin.TimestampNs > climbTapWindowNs)
            {
                climbTapCandidate = false;
                break;
            }
        }
    }

    private void UpdateClimb(TouchPacket touch)
    {
        ObserveClimbTap(touch);
        double dx = (double)touch.Samples[^1].X - climbOrigin.X;
        double deadZone = geometry!.Density * 3;
        SetClimbX(dx > deadZone ? short.MaxValue : dx < -deadZone ? short.MinValue : (short)0);
    }

    private void FinishClimbContact(TouchPacket touch)
    {
        ObserveClimbTap(touch);
        var tap = climbTapCandidate ? climbTap : ClimbTap.None;
        EndClimb();
        if (tap == ClimbTap.OpenRing) ToggleMenu();
        else if (tap == ClimbTap.Exit) ToggleClimb();
    }

    internal bool BeginClimbJump()
    {
        lock (gate)
        {
            if (!climbing) return false;
            climbTapCandidate = false;
            if (binding.ClimbButton.Kind == ModeBindingKind.Climb) ToggleClimb();
            else if (binding.ClimbButton.Selected is { } key && leftHeld == null && !SetLeftOutput(key, LeftOutputOwner.Climb, true))
                Reset("climb_button_error");
            return true; // An unbound or failed press still belongs to this climb contact.
        }
    }

    internal void EndClimbJump()
    {
        lock (gate)
        {
            ReleaseLeftOutput(LeftOutputOwner.Climb);
        }
    }

    private void EndClimb()
    {
        if (!climbing) return;
        climbing = false;
        climbTapCandidate = false;
        ReleaseLeftOutput(LeftOutputOwner.Climb);
        SetClimbX(0);
    }

    private void SetClimbX(short next)
    {
        if (next == climbX) return;
        climbX = next;
        try
        {
            if (!gamepad(new(LeftThumbX: next))) throw new IOException("Xbox 左右攀爬输出不可用");
        }
        catch (Exception e)
        {
            error = e.Message;
            climbX = 0;
            try { gamepad(default); } catch { }
            log?.Invoke("climb_output_error: " + error);
        }
    }
}
