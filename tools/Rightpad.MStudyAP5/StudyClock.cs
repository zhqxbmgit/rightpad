namespace Rightpad.Receiver;

// The other half is derived from the pinned production source by prepare.py.
// No reflection or public settings entry is needed for this test-only clock.
internal sealed partial class StudyMotion5
{
    internal int StudyDelayMs { get; init; } = 12;
    internal long MappedUs => lastPointTime;
    internal (double X, double Y) Earned => (targetX, targetY);
}
