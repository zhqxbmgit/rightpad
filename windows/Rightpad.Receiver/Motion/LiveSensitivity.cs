namespace Rightpad.Receiver;

internal sealed record SensitivitySnapshot(double X, double Y);

// A new activation identity prevents reusing a view after a quick off/on.
internal sealed record SensitivitySettings(SensitivitySnapshot Normal, SensitivitySnapshot Game, object? Activation);

// A sample reads one committed group. The output clock never consults this source.
internal sealed class LiveSensitivity(double x, double y)
{
    private SensitivitySettings current = new(new(x, y), new(30,30), null);
    public SensitivitySettings Settings => Volatile.Read(ref current);
    public SensitivitySnapshot Current => Settings.Normal;
    public void Publish(double x, double y) => Volatile.Write(ref current, Settings with { Normal = new(x,y) });
    public void Publish(RuntimeSettings value) => Volatile.Write(ref current,
        new(new(value.SensitivityX, value.SensitivityY), new(value.GameSensitivityX, value.GameSensitivityY),
            value.AutoSwitchSensitivity ? Settings.Activation ?? new object() : null));
}
