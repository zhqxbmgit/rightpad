using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// Artificial requests only. Coordinates are in the unmirrored source image.
internal sealed record CaptureRequest(int Device = 0, int Width = 640, int Height = 480, int Fps = 30)
{
    internal bool Valid => Device >= 0 && Width > 0 && Height > 0 && Fps > 0;
}

internal sealed record CaptureArea(int Left, int Top, int Right, int Bottom)
{
    internal bool Fits(CaptureRequest request) => Left >= 0 && Left < Right && Right <= request.Width &&
        Top >= 0 && Top < Bottom && Bottom <= request.Height;
}

// Deliberately exclude single-action scope, diagnostic limits and all session state.
internal sealed record TrialSettings(ActionRule LeftEye, ActionRule RightEye, ActionRule Brows,
    ActionRule JawLeft, ActionRule JawRight, FaceSafety Safety, CaptureRequest Capture,
    CaptureArea? Area = null, bool Mirror = false, bool Preview = true, int PreviewFps = 30)
{
    internal static readonly TrialSettings Empty = new(ActionRule.Off, ActionRule.Off,
        ActionRule.Off, ActionRule.Off, ActionRule.Off, new(), new());

    internal FacePlan Plan => new(LeftEye, RightEye, Brows, JawLeft, JawRight) { Safety = Safety };
    internal string? InvalidField =>
        LeftEye?.Valid != true ? nameof(LeftEye) :
        RightEye?.Valid != true ? nameof(RightEye) :
        Brows?.Valid != true ? nameof(Brows) :
        JawLeft?.Valid != true ? nameof(JawLeft) :
        JawRight?.Valid != true ? nameof(JawRight) :
        Safety?.Valid != true ? nameof(Safety) :
        Capture?.Valid != true ? nameof(Capture) :
        Area?.Fits(Capture) == false ? nameof(Area) :
        PreviewFps <= 0 ? nameof(PreviewFps) : null;
}

// Values are summaries in the artificial 0..100 scale, never a sequence of observations.
internal sealed record CalibrationBasis(int Model, int Algorithm, CaptureRequest Capture);
internal sealed record NaturalLevels(CalibrationBasis Basis, int LeftEye, int RightEye, int Brows,
    int JawLeft, int JawRight)
{
    internal int this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new System.ArgumentOutOfRangeException(nameof(action))
    };

    internal bool Valid => LeftEye is >= 0 and <= 100 && RightEye is >= 0 and <= 100 &&
        Brows is >= 0 and <= 100 && JawLeft is >= 0 and <= 100 && JawRight is >= 0 and <= 100;
}

internal sealed record ActionLevel(CalibrationBasis Basis, int Value);
internal enum CalibrationState { Missing, Compatible, Incompatible, Invalid, Overlap }

internal sealed record CalibrationSet(NaturalLevels? Natural = null, ActionLevel? LeftEye = null,
    ActionLevel? RightEye = null, ActionLevel? Brows = null, ActionLevel? JawLeft = null, ActionLevel? JawRight = null)
{
    internal ActionLevel? this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new System.ArgumentOutOfRangeException(nameof(action))
    };

    internal CalibrationState NaturalState(CalibrationBasis basis) =>
        Natural == null ? CalibrationState.Missing :
        !Natural.Valid ? CalibrationState.Invalid :
        Natural.Basis != basis ? CalibrationState.Incompatible : CalibrationState.Compatible;

    internal CalibrationState State(FaceAction action, CalibrationBasis basis)
    {
        var point = this[action];
        if (point == null) return CalibrationState.Missing;
        if (point.Value is <= 0 or > 100) return CalibrationState.Invalid;
        if (point.Basis != basis) return CalibrationState.Incompatible;
        if (NaturalState(basis) == CalibrationState.Compatible && point.Value <= Natural![action])
            return CalibrationState.Overlap;
        return CalibrationState.Compatible;
    }

    // Retain the original record for diagnosis and independent updates. Only the
    // filtered view is suitable for consumers of the current model's calibration.
    internal CalibrationSet CompatibleWith(CalibrationBasis basis)
    {
        ActionLevel? Use(FaceAction action) =>
            State(action, basis) == CalibrationState.Compatible ? this[action] : null;
        return new(NaturalState(basis) == CalibrationState.Compatible ? Natural : null,
            Use(FaceAction.LeftEye), Use(FaceAction.RightEye), Use(FaceAction.Brows),
            Use(FaceAction.JawLeft), Use(FaceAction.JawRight));
    }

    // Only validate the items being replaced. Updating natural can flag an older
    // action as overlapping, but never silently rewrites that action's reference.
    internal CalibrationSet? Merge(CalibrationSet patch, CalibrationBasis basis)
    {
        if (patch == new CalibrationSet() ||
            (patch.Natural != null && patch.NaturalState(basis) != CalibrationState.Compatible)) return null;
        var result = new CalibrationSet(patch.Natural ?? Natural, patch.LeftEye ?? LeftEye,
            patch.RightEye ?? RightEye, patch.Brows ?? Brows, patch.JawLeft ?? JawLeft, patch.JawRight ?? JawRight);
        foreach (var action in System.Enum.GetValues<FaceAction>())
            if (patch[action] != null && result.State(action, basis) != CalibrationState.Compatible) return null;
        return result;
    }
}
