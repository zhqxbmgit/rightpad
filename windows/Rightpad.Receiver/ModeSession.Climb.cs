namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    private const int ClimbExitDp = 18;
    private bool climbMode, climbing;
    private TouchSample climbOrigin;
    private ModePurpose ActivePurpose => climbMode ? ModePurpose.Climb : binding.Purpose;
    private bool UsesRawMode => ActivePurpose is ModePurpose.FireAndAim or ModePurpose.Climb;
    internal bool ClimbActive { get { lock (gate) return climbMode; } }
    internal Action<bool>? ClimbLayerChanged { get; set; }

    private void ToggleLocalMode(ModeKey action)
    {
        if (action.Kind == ModeBindingKind.Driving) ToggleDriving();
        else if (action.Kind == ModeBindingKind.Climb) ToggleClimb();
    }

    private void ToggleClimb()
    {
        if (!climbMode && (stopped || !presence.Connected || !extended || geometry == null || !gamepadReady())) return;
        bool entering = !climbMode;
        Reset(ResetReason.ClimbSwitch);
        if (entering && error == null)
        {
            if (fnActive) ResetFnLayer();
            ClearLeftTaps();
            climbMode = true;
            revision++;
            ClimbLayerChanged?.Invoke(true);
            log?.Invoke("climb_mode: active");
        }
        if (error == null) fnSound?.Switched(climbMode, climb:true);
        Reply(clock(), true);
    }

    private void BeginClimb(TouchSample origin)
    {
        climbOrigin = origin;
        climbing = true;
        SetClimbX(short.MinValue);
    }

    // M moves immediately. A deliberate upward stroke exits even if only the
    // final UP survived. The new generation fences all remaining samples.
    private bool TryExitClimb(TouchPacket touch)
    {
        double threshold = geometry!.Density * ClimbExitDp;
        foreach (var sample in touch.Samples)
        {
            double up = climbOrigin.Y - sample.Y;
            if (up >= threshold && up > Math.Abs(sample.X - climbOrigin.X))
            {
                ToggleClimb();
                return true;
            }
        }
        return false;
    }

    internal bool BeginClimbJump(long now)
    {
        lock (gate)
        {
            // A second DOWN can arrive after the custom switch deadline but before the next Tick.
            FinishDelayedLeftSwitch(now);
            if (!climbMode) return false;
            // Preserve the optional, explicitly saved Samsung exit binding.
            if (binding.ClimbButton.Kind == ModeBindingKind.Climb) ToggleClimb();
            else if (binding.ClimbButton.Selected is { } key && leftHeld == null && !SetLeftOutput(key, LeftOutputOwner.Climb, true))
                Reset(ResetReason.ClimbButtonError);
            return true; // An unbound or failed press still belongs to this climb contact.
        }
    }

    internal void EndClimbJump()
    {
        lock (gate) ReleaseLeftOutput(LeftOutputOwner.Climb);
    }

    private void EndClimb()
    {
        if (!climbing) return;
        climbing = false;
        SetClimbX(0);
    }

    private void SetClimbX(short next)
    {
        try
        {
            if (!gamepad(new(LeftThumbX: next))) throw new IOException("Xbox 左移输出不可用");
        }
        catch (Exception e)
        {
            error = e.Message;
            try { gamepad(default); } catch { }
            log?.Invoke($"climb_output_error: {e.Message}");
        }
    }
}
