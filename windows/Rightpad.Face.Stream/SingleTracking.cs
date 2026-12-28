using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Stream;

public sealed partial class StreamSession
{
    private readonly SignalProfile? profile;
    private Anchor? anchor;
    private int stable;
    public bool NeedsConfirmation { get; private set; }

    // Explicit opt-in to the synthetic single-person source. A new source requires a new run.
    public StreamSession(ExampleLimits limits, TimeSpan continuity, FacePlan plan, SignalProfile signals,
        bool requireReconfirmation = false)
        : this(limits, continuity, plan)
    {
        if (signals?.Basis.Valid != true) throw new ArgumentException("Invalid source", nameof(signals));
        profile = signals;
        // A capture change starts a new graph with no inherited target.
        Paused = NeedsConfirmation = requireReconfirmation;
        actions = new FaceEvaluator(plan);
    }

    private bool Eligible(Scene scene) => profile == null ? scene.Unique : scene.Location.HasValue;

    // No persistent template or asserted identity. These are fixture tolerances.
    private bool Near(Anchor current)
    {
        if (anchor is not { } prev || profile == null) return false;
        double dx = current.X - prev.X;
        double dy = (current.Y - prev.Y) * profile.Basis.Height / profile.Basis.Width;
        double limit = .45 * Math.Min(prev.Width, current.Width);
        return dx * dx + dy * dy <= limit * limit &&
            current.Width >= .75 * prev.Width && prev.Width >= .75 * current.Width;
    }

    private void TrackCandidate(Scene scene, TimeSpan taken)
    {
        if (!scene.Continuous || taken - lastSeen > Plan.MaxSampleGap)
        {
            Candidate = null;
            stable = 0;
        }
        anchor = scene.Location;
        if (stable < 3) stable++;
        if (stable == 3) Candidate ??= new Candidate();
    }

    public Admission CompleteSingle(Inference work, TimeSpan completed, TimeSpan received, SingleFace result)
    {
        if (profile == null || Running == null || work != Running) return Admission.Ignored;
        // Do not let stale, malformed or cross-version frames update the anchor.
        Scene scene;
        if (!result.Valid) scene = new(-1, 0, 0, false, default);
        else if (result.State == Sight.Visible && profile.Basis.Area.Contains(result.Center))
            scene = new Scene(null, 1, 1, Near(result.Center), profile.Convert(result.Data))
            {
                Location = result.Center
            };
        else scene = new(null, 0, 0, false, default, result.State == Sight.BriefCover);
        return Admit(work, completed, received, scene);
    }
}
