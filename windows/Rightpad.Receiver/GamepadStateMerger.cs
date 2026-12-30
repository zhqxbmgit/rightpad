namespace Rightpad.Receiver;

internal enum GamepadSource
{
    Right, Left, LeftBinding, Mode, Driving,
#if FACE_OUTPUT_CHECK
    Facial,
#endif
}

// One instance per receiver run. The caller holds GamepadGate across update and HID submission.
internal sealed class GamepadStateMerger
{
    private XboxGamepadState right, left, leftBinding, mode;
    private short? drivingAxis;
#if FACE_OUTPUT_CHECK
    private XboxGamepadState facial;
#endif

    public XboxGamepadState Update(GamepadSource source, XboxGamepadState state, short? axis = null)
    {
        switch (source)
        {
            case GamepadSource.Right: right = state; break;
            case GamepadSource.Left: left = state; break;
            case GamepadSource.LeftBinding: leftBinding = state; break;
            case GamepadSource.Mode: mode = state; break;
            case GamepadSource.Driving: drivingAxis = axis; break;
#if FACE_OUTPUT_CHECK
            case GamepadSource.Facial:
                if (state.LeftThumbX != 0 || state.LeftThumbY != 0 || state.RightThumbX != 0 || state.RightThumbY != 0)
                    throw new ArgumentException("Face buttons cannot steer.");
                facial = state;
                break;
#endif
            default: throw new ArgumentOutOfRangeException(nameof(source));
        }

        // Priority is independent of arrival order. Zero holds the wheel centered,
        // while null relinquishes X and reveals the current underlying stick.
        var merged = Merge(Merge(Merge(right, left), leftBinding), mode);
#if FACE_OUTPUT_CHECK
        merged = Merge(merged, facial);
#endif
        return drivingAxis is short x ? merged with { LeftThumbX = x } : merged;
    }

    public void Clear()
    {
        right = left = leftBinding = mode = default;
#if FACE_OUTPUT_CHECK
        facial = default;
#endif
        drivingAxis = null;
    }

    // Each stick has its own owner. A higher-priority active vector overrides
    // both coordinates, so an older direction cannot skew a cardinal press.
    internal static XboxGamepadState Merge(XboxGamepadState a, XboxGamepadState b)
    {
        var left = b.LeftThumbX != 0 || b.LeftThumbY != 0 ? b : a;
        var right = b.RightThumbX != 0 || b.RightThumbY != 0 ? b : a;
        return new(a.Buttons | b.Buttons, Math.Max(a.LeftTrigger, b.LeftTrigger), Math.Max(a.RightTrigger, b.RightTrigger),
            left.LeftThumbX, left.LeftThumbY, right.RightThumbX, right.RightThumbY);
    }
}
