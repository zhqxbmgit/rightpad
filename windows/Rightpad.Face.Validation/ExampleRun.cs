using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal enum ExampleStage { Ready, Natural, Closed, Holding, Relaxed, Finished, Aborted }

internal sealed class ExampleRun
{
    // All times are invented for this example. Rendering delays cannot change the input.
    private static readonly (int ReceivedMs, int CapturedMs, bool Closed)[] Samples =
    [
        (0, 0, false),
        (2000, 2000, true),
        (4000, 4000, true),
        (6000, 6000, false),
        // Newer timestamp than the release, but too old on arrival. Order alone cannot reject it.
        (8000, 6100, true)
    ];

    private static readonly TimeSpan Gap = TimeSpan.FromSeconds(5);
    private readonly ExampleSession session = new(new(TimeSpan.FromMilliseconds(500), Gap, Gap, Gap, Gap),
        FacePlan.Demo with { MaxSampleGap = Gap });
    private int next;

    public ExampleStage Stage { get; private set; }
    public bool Running => Stage is ExampleStage.Natural or ExampleStage.Closed or ExampleStage.Holding or ExampleStage.Relaxed;
    public bool? EyeClosed { get; private set; }
    public bool XboxAHeld => session.Status(FaceAction.LeftEye).ActiveBinding is { Kind: BindingKind.Xbox, Key: "A" };
    public int Presses { get; private set; }
    public int Releases { get; private set; }
    public bool RejectedExpired { get; private set; }
    public bool Passed => Stage == ExampleStage.Finished && RejectedExpired &&
                          Presses == 1 && Releases == 1 && !XboxAHeld && EyeClosed == false;

    public void Advance()
    {
        if (Stage is ExampleStage.Aborted or ExampleStage.Finished) return;
        if (next == 0)
        {
            // The invented target is confirmed one millisecond before the five displayed steps.
            var candidate = new ExampleFrame(session.Version, 1, TimeSpan.Zero);
            session.Heartbeat(session.Version, TimeSpan.Zero);
            session.Observe(new(candidate, TimeSpan.Zero, 1, 1, 1, false, default));
            if (!session.ConfirmExample(candidate)) throw new InvalidOperationException("Example target unavailable.");
        }
        var (received, captured, closed) = Samples[next++];
        // Show the same five steps, with an earlier synthetic onset for the two-eye check.
        if (next == 2)
        {
            session.AdvanceTo(TimeSpan.FromMilliseconds(captured + 1 - session.Plan.LeftProfile.ObserveMs));
            session.Observe(new(new(session.Version, 3, session.Now), session.Now, 1, 1, 1, true,
                FaceSignals.Natural with { LeftEye = 95, RightEye = 35 }));
        }
        session.AdvanceTo(TimeSpan.FromMilliseconds(received + 1));
        session.Heartbeat(session.Version, session.Now);
        var frame = new ExampleFrame(session.Version, next == 1 ? 2 : next + 2, TimeSpan.FromMilliseconds(captured + 1));
        var signals = closed ? FaceSignals.Natural with { LeftEye = 95, RightEye = 55 } : FaceSignals.Natural;
        var change = session.Observe(new(frame, frame.CapturedAt, 1, 1, 1, true, signals));
        if (change is not (HoldChange.Ignored or HoldChange.Expired)) EyeClosed = closed;
        if (change == HoldChange.Pressed) Presses++;
        if (change == HoldChange.Released) Releases++;

        if (next == Samples.Length)
        {
            RejectedExpired = change == HoldChange.Expired;
            if (session.End(session.Version) == HoldChange.Released) Releases++;
            Stage = ExampleStage.Finished;
            return;
        }
        Stage = change switch
        {
            HoldChange.Pressed => ExampleStage.Closed,
            HoldChange.Released => ExampleStage.Relaxed,
            _ => XboxAHeld ? ExampleStage.Holding : ExampleStage.Natural
        };
    }

    public void Abort()
    {
        if (session.End(session.Version) == HoldChange.Released) Releases++;
        EyeClosed = null;
        Stage = ExampleStage.Aborted;
    }
}
