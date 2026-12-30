using Rightpad.Face.Output;

namespace Rightpad.Face.EyeActions;

// The fixture runs after the r20 timing hook. It also runs for direct Fail,
// timer failure, manual release and Dispose, which may skip normal observers.
// Capture only the two admitted owners. No history, lamp, image or device I/O.
internal sealed partial class Session
{
    private Outbox? output;
    private Report? previous;
    private Routes? preview;

    // Only the paused editor can announce a draft. A fresh fence discards it.
    internal bool PreviewBindings(VersionTag expected, Plan? draft)
    {
        lock (sync)
        {
            if (phase != Phase.Paused || output == null || expected != version || draft?.Valid == false) return false;
            Settle();
            if (phase != Phase.Paused) return false;
            preview = draft == null ? null : new(Route.From(draft.LeftEye), Route.From(draft.RightEye), draft.Safety.MouseSeconds);
            ExportOwners();
            return true;
        }
    }

    internal void Attach(Outbox destination)
    {
        lock (sync)
        {
            if (phase != Phase.Paused || output != null || actions.LeftOwner != null || actions.RightOwner != null)
                throw new InvalidOperationException("Attach before recognition");
            output = destination;
        }
    }

    private void ExportOwners()
    {
        if (output == null) return;
        bool armedForOutput = phase == Phase.Running && target != 0;
        if (phase != Phase.Paused || previous?.Revision != version.Revision) preview = null;
        bool live = armedForOutput && lastArrival > barrier && fresh > now && previous?.Revision == version.Revision;
        var report = new Report(version.Run, version.Revision, now,
            live ? lastArrival : 0, live ? Math.Min(fresh, Math.Min(beat, progress)) : 0,
            new(Route.From(plan.LeftEye), Route.From(plan.RightEye), plan.Safety.MouseSeconds),
            Held.From(actions.LeftOwner), Held.From(actions.RightOwner), armedForOutput, preview);
        // Pulse, UI and timer callbacks must not extend evidence.
        if (previous is { } old && old with { At = now, Until = report.Until } == report &&
            old.Until <= report.Until) return;
        previous = report;
        output.Offer(report);
    }
}
