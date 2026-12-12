namespace Rightpad.Receiver;

internal sealed class ControlSettingsViewModel
{
    public NumericField Up { get; }
    public NumericField Down { get; }
    public NumericField TapHold { get; }
    public NumericField LongPress { get; }
    public NumericField[] Fields { get; }
    public ControlSettingsViewModel(Func<SlideControlSettings> draft, Action<SlideControlSettings> update, Action changed)
    {
        NumericField Threshold(string label, double value, Action<double> setter) =>
            new(label, "dp", value, SlideControlSettings.ThresholdRange, .1, "F1", false, setter, changed, 1);
        NumericField Timing(string label, int value, bool tap, Action<double> setter) =>
            new(label, "ms", value, tap ? SlideControlSettings.TapHoldRange : SlideControlSettings.LongPressRange,
                tap ? 1 : 10, "0", true, setter, changed, 0);
        var b = draft();
        Up = Threshold("上滑阈值", b.SlideUpThresholdDp, v => update(draft() with { SlideUpThresholdDp = v }));
        Down = Threshold("下滑阈值", b.SlideDownThresholdDp, v => update(draft() with { SlideDownThresholdDp = v }));
        TapHold = Timing("点按保持", b.TapHoldMs, true, v => update(draft() with { TapHoldMs = (int)v }));
        LongPress = Timing("长按时间", b.LongPressMs, false, v => update(draft() with { LongPressMs = (int)v }));
        Fields = [Up, Down, TapHold, LongPress];
    }
    public void SetCommitted(SlideControlSettings settings)
    {
        Up.SetCommitted(settings.SlideUpThresholdDp);
        Down.SetCommitted(settings.SlideDownThresholdDp);
        TapHold.SetCommitted(settings.TapHoldMs);
        LongPress.SetCommitted(settings.LongPressMs);
    }
}
