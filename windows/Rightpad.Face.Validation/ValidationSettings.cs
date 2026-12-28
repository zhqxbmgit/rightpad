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
    CaptureArea? Area = null, bool Mirror = false, bool Preview = true, int PreviewFps = 30,
    int? RecognitionLimit = null)
{
    internal static readonly TrialSettings Empty = new(ActionRule.Off, ActionRule.Off,
        ActionRule.Off, ActionRule.Off, ActionRule.Off, new(), new());

    internal FacePlan Plan => new(LeftEye, RightEye, Brows, JawLeft, JawRight) { Safety = Safety };
    internal TrialSettings WithRule(FaceAction action, ActionRule rule) => action switch
    {
        FaceAction.LeftEye => this with { LeftEye = rule },
        FaceAction.RightEye => this with { RightEye = rule },
        FaceAction.Brows => this with { Brows = rule },
        FaceAction.JawLeft => this with { JawLeft = rule },
        FaceAction.JawRight => this with { JawRight = rule },
        _ => throw new System.ArgumentOutOfRangeException(nameof(action))
    };

    // Reservations apply to all five settings. Only the simulation core permits
    // overlapping contributions for the defensive release tests.
    internal FaceAction? Owner(FaceBinding key, FaceAction except)
    {
        var plan = Plan;
        for (int i = 0; i < 5; i++)
            if ((FaceAction)i != except && plan[(FaceAction)i].Binding == key) return (FaceAction)i;
        return null;
    }

    private bool Duplicate()
    {
        var plan = Plan;
        for (int i = 0; i < 5; i++)
            if (plan[(FaceAction)i].Binding is { } key && Owner(key, (FaceAction)i) != null) return true;
        return false;
    }
    internal string? InvalidField =>
        LeftEye?.Valid != true ? nameof(LeftEye) :
        RightEye?.Valid != true ? nameof(RightEye) :
        Brows?.Valid != true ? nameof(Brows) :
        JawLeft?.Valid != true ? nameof(JawLeft) :
        JawRight?.Valid != true ? nameof(JawRight) :
        Duplicate() ? "DuplicateBinding" :
        Safety?.Valid != true ? nameof(Safety) :
        Capture?.Valid != true ? nameof(Capture) :
        Area?.Fits(Capture) == false ? nameof(Area) :
        RecognitionLimit is < 15 or > 120 ? nameof(RecognitionLimit) :
        PreviewFps is not (5 or 10 or 15 or 30 or 60) ? nameof(PreviewFps) : null;
}

// Values are summaries in the artificial 0..100 scale, never a sequence of observations.
internal sealed record CalibrationBasis(int Model, int Algorithm, CaptureRequest Capture, CaptureArea? Area = null);
internal sealed record ActionLevel(CalibrationBasis Basis, int Value);
internal enum CalibrationState { Missing, Compatible, Incompatible, Invalid, Overlap, Partial }

// Each point carries the conditions under which it was actually measured.
// A missing point is different from a measured value of zero.
internal sealed record NaturalLevels(ActionLevel? LeftEye = null, ActionLevel? RightEye = null,
    ActionLevel? Brows = null, ActionLevel? JawLeft = null, ActionLevel? JawRight = null)
{
    internal ActionLevel? this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new System.ArgumentOutOfRangeException(nameof(action))
    };

    internal CalibrationState State(FaceAction action, CalibrationBasis basis) =>
        this[action] is not { } level ? CalibrationState.Missing :
        level.Value is < 0 or >= 100 || level.Basis == null ? CalibrationState.Invalid :
        level.Basis == basis ? CalibrationState.Compatible : CalibrationState.Incompatible;

    internal NaturalLevels Over(NaturalLevels? previous) => new(LeftEye ?? previous?.LeftEye,
        RightEye ?? previous?.RightEye, Brows ?? previous?.Brows, JawLeft ?? previous?.JawLeft,
        JawRight ?? previous?.JawRight);
}

internal sealed record CalibrationSet(NaturalLevels? Natural = null, ActionLevel? LeftEye = null,
    ActionLevel? RightEye = null, ActionLevel? Brows = null, ActionLevel? JawLeft = null, ActionLevel? JawRight = null)
{
    internal ActionLevel? this[FaceAction action] => action switch
    {
        FaceAction.LeftEye => LeftEye, FaceAction.RightEye => RightEye, FaceAction.Brows => Brows,
        FaceAction.JawLeft => JawLeft, FaceAction.JawRight => JawRight,
        _ => throw new System.ArgumentOutOfRangeException(nameof(action))
    };

    internal CalibrationState NaturalState(CalibrationBasis basis)
    {
        if (Natural == null) return CalibrationState.Missing;
        var first = Natural.State(FaceAction.LeftEye, basis);
        for (int i = 1; i < 5; i++)
            if (Natural.State((FaceAction)i, basis) != first) return CalibrationState.Partial;
        return first;
    }

    internal CalibrationState State(FaceAction action, CalibrationBasis basis)
    {
        var point = this[action];
        if (point == null) return CalibrationState.Missing;
        if (point.Value is <= 0 or > 100 || point.Basis == null) return CalibrationState.Invalid;
        if (point.Basis != basis) return CalibrationState.Incompatible;
        if (Natural?.State(action, basis) == CalibrationState.Compatible && point.Value <= Natural[action]!.Value)
            return CalibrationState.Overlap;
        return CalibrationState.Compatible;
    }

    internal CalibrationSet CompatibleWith(CalibrationBasis basis)
    {
        ActionLevel? Use(FaceAction action) =>
            State(action, basis) == CalibrationState.Compatible ? this[action] : null;
        ActionLevel? Rest(FaceAction action) =>
            Natural?.State(action, basis) == CalibrationState.Compatible ? Natural[action] : null;
        var valid = new NaturalLevels(Rest(FaceAction.LeftEye), Rest(FaceAction.RightEye), Rest(FaceAction.Brows),
            Rest(FaceAction.JawLeft), Rest(FaceAction.JawRight));
        return new(valid == new NaturalLevels() ? null : valid, Use(FaceAction.LeftEye), Use(FaceAction.RightEye),
            Use(FaceAction.Brows), Use(FaceAction.JawLeft), Use(FaceAction.JawRight));
    }

    // For a filtered summary only. Without a personal endpoint the example
    // keeps its original endpoint. Never turn unavailable input into evidence.
    internal double Scale(FaceAction action, double value)
    {
        int rest = Natural?[action]?.Value ?? 0;
        int high = this[action]?.Value ?? 100;
        return System.Math.Clamp((value - rest) * 100 / (high - rest), 0, 100);
    }

    internal FaceSignals Scale(FaceSignals raw)
    {
        double? Level(FaceAction action) => raw[action] is double value ? Scale(action,value) : null;
        return new(Level(FaceAction.LeftEye), Level(FaceAction.RightEye), Level(FaceAction.Brows),
            Level(FaceAction.JawLeft), Level(FaceAction.JawRight));
    }

    internal CalibrationSet? Merge(CalibrationSet patch, CalibrationBasis basis)
    {
        if (patch == new CalibrationSet() || patch.Natural == new NaturalLevels()) return null;
        var result = new CalibrationSet(patch.Natural?.Over(Natural) ?? Natural, patch.LeftEye ?? LeftEye,
            patch.RightEye ?? RightEye, patch.Brows ?? Brows, patch.JawLeft ?? JawLeft, patch.JawRight ?? JawRight);
        foreach (var action in System.Enum.GetValues<FaceAction>())
        {
            if (patch.Natural?[action] != null && patch.Natural.State(action, basis) != CalibrationState.Compatible)
                return null;
            if (patch[action] != null && result.State(action, basis) != CalibrationState.Compatible) return null;
        }
        return result;
    }
}
