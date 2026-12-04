using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rightpad.Receiver;

internal enum LeftPurpose { A = 1, B = 2, X = 4, Y = 8, MOVE = 16, Custom = 32 }
internal enum LeftMoveOutputMode { XboxLeftStick = 0, KeyboardWasd = 1 }
internal enum LeftMoveDirectionSource { RelativeMotion = 0, SystemCursor = 1 }
internal enum LeftMoveAppearance { SmokyCone = 13, SectorCompass = 16, AuroraHelm = 17 }
internal enum LeftDoubleTapAction { Ring = 0, FnLayer = 1 }
internal enum LeftRingNavigationMode { SystemCursor = 0, RelativeMotion = 1 }
internal enum DrivingOutput { XboxLeftStickX, KeyboardAD }

internal sealed record DrivingSettings(DrivingOutput Output = DrivingOutput.XboxLeftStickX, double DeadZoneDp = 3, double FullTravelDp = 25)
{
    internal bool IsValid => Enum.IsDefined(Output) && RuntimeSettings.InRange(DeadZoneDp, 0, 50) &&
        RuntimeSettings.InRange(FullTravelDp, 1, 100) && (Output == DrivingOutput.KeyboardAD || DeadZoneDp < FullTravelDp);
}

internal sealed record LeftButtonBinding(ModeBindingKind Kind = ModeBindingKind.Unbound, string Key = "")
{
    internal ModeKey? Selected => ModeKeys.LeftButtons.FirstOrDefault(k => k.Kind == Kind && k.Id == Key);
    internal bool IsValid => Kind == ModeBindingKind.Unbound ? Key == "" : Selected != null;
    public string DisplayName => Selected is not { } key ? "未选择按键" : Kind switch {
        ModeBindingKind.Keyboard => "键盘 · " + key.Name,
        ModeBindingKind.Gamepad => "Xbox 360 · " + key.Name,
        _ => key.Name
    };
}

internal sealed record LeftRingSettings
{
    public ModeMenuSlots Slots { get; init; } = new();
    [JsonConverter(typeof(ModeMenuSizeConverter))]
    public int MenuSizePercent { get; init; } = ModeBinding.MaxMenuSizePercent;
    [JsonConverter(typeof(LeftRingNavigationModeConverter))]
    public LeftRingNavigationMode NavigationMode { get; init; } = LeftRingNavigationMode.SystemCursor;
    internal bool IsValid => Slots?.IsValid == true && ModeBinding.ValidMenuSize(MenuSizePercent) && Enum.IsDefined(NavigationMode);
    internal ModeBinding MenuBinding => new() { Purpose = ModePurpose.ShortcutMenu, Slots = Slots, MenuSizePercent = MenuSizePercent };
}

internal sealed class LeftRingNavigationModeConverter : JsonConverter<LeftRingNavigationMode>
{
    public override LeftRingNavigationMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int value) &&
            Enum.IsDefined((LeftRingNavigationMode)value))
            return (LeftRingNavigationMode)value;
        reader.Skip();
        return LeftRingNavigationMode.SystemCursor;
    }

    public override void Write(Utf8JsonWriter writer, LeftRingNavigationMode value, JsonSerializerOptions options) =>
        writer.WriteNumberValue((int)value);
}

internal sealed record RuntimeSettings(double SensitivityX, double SensitivityY,
    int TapMaxDurationMs, double TapMovementThresholdPx, int ClickHoldMs,
    int DoubleTapIntervalMs = RuntimeSettings.DefaultDoubleTapIntervalMs,
    int SmoothingTauMs = RuntimeSettings.DefaultSmoothingTauMs,
    int SmoothingSupportMs = RuntimeSettings.DefaultSmoothingSupportMs)
{
    public TouchMode TouchMode { get; init; } = TouchMode.M_R1;
    public Cz1Parameters Cz1 { get; init; } = Cz1Parameters.Default;
    public VirtualControlsSettings Controls { get; init; } = VirtualControlsSettings.Default;
    public ModeBinding ModeControl { get; init; } = new();
    public DrivingSettings Driving { get; init; } = new();
    public XboxGamepadButtons LeftFaceButton { get; init; } = XboxGamepadButtons.X;
    public bool LeftMoveEnabled { get; init; }
    public LeftMoveOutputMode LeftMoveOutput { get; init; } = LeftMoveOutputMode.XboxLeftStick;
    public LeftMoveDirectionSource LeftMoveSource { get; init; } = LeftMoveDirectionSource.RelativeMotion;
    public LeftMoveAppearance LeftMoveAppearance { get; init; } = LeftMoveAppearance.SmokyCone;
    public bool LeftCustomEnabled { get; init; }
    public LeftButtonBinding LeftCustomBinding { get; init; } = new();
    [JsonPropertyName("leftMoveDoubleTapIntervalMs")]
    public int LeftDoubleTapIntervalMs { get; init; } = DefaultLeftDoubleTapIntervalMs;
    public LeftDoubleTapAction LeftDoubleTapAction { get; init; } = LeftDoubleTapAction.Ring;
    public LeftRingSettings LeftRing { get; init; } = new();
    public LeftPurpose LeftPurpose => LeftMoveEnabled ? LeftPurpose.MOVE :
        LeftCustomEnabled ? LeftPurpose.Custom : (LeftPurpose)LeftFaceButton;
    public string LeftPurposeName => LeftPurpose switch
    {
        LeftPurpose.Custom => LeftCustomBinding.DisplayName,
        LeftPurpose.MOVE => LeftMoveOutput == LeftMoveOutputMode.KeyboardWasd ? "MOVE · 键盘 WASD" : "MOVE · Xbox 360 左摇杆",
        _ => "Xbox 360 · " + LeftFaceButton
    };
    internal string LeftBeaconLabel => LeftPurpose is LeftPurpose.MOVE or LeftPurpose.Custom
        ? LeftPurposeName : "当前按键 " + LeftFaceButton;
    private bool ValidLeftHand => IsFaceButton(LeftFaceButton) && Enum.IsDefined(LeftMoveOutput) && Enum.IsDefined(LeftMoveSource) &&
        Enum.IsDefined(LeftMoveAppearance) && LeftCustomBinding?.IsValid == true && LeftRing?.IsValid == true && Enum.IsDefined(LeftDoubleTapAction) &&
        LeftDoubleTapIntervalMs is >= MinLeftDoubleTapIntervalMs and <= MaxLeftDoubleTapIntervalMs;
    internal static bool IsFaceButton(XboxGamepadButtons button) =>
        button is XboxGamepadButtons.A or XboxGamepadButtons.B or XboxGamepadButtons.X or XboxGamepadButtons.Y;
    public const int DefaultDoubleTapIntervalMs = 130;
    public const int DefaultLeftDoubleTapIntervalMs = 150;
    public const int MinLeftDoubleTapIntervalMs = 50;
    public const int MaxLeftDoubleTapIntervalMs = 1000;
    public const int DefaultSmoothingTauMs = 24;
    public const int DefaultSmoothingSupportMs = 120;
    public static RuntimeSettings Default { get; } = new(7, 7, 300, 8, 25);

    public static bool InRange(double value, double min, double max) =>
        double.IsFinite(value) && value >= min && value <= max;

    public bool IsProductValid => ValidLeftHand && Driving?.IsValid == true && InRange(SensitivityX, .1, 30) && InRange(SensitivityY, .1, 30) &&
        InRange(TapMaxDurationMs, 50, 1500) && InRange(TapMovementThresholdPx, .5, 100) &&
        InRange(ClickHoldMs, 1, 200) && InRange(DoubleTapIntervalMs, 50, 1000) &&
        InRange(SmoothingTauMs, 8, 60) && InRange(SmoothingSupportMs, 40, 300) && Controls?.IsValid == true && ModeControl?.IsValid == true && TouchModes.IsValid(TouchMode) && Cz1?.IsValid == true;

    public void ValidateCore()
    {
        if (!ValidLeftHand || Driving?.IsValid != true || !double.IsFinite(SensitivityX) || SensitivityX <= 0 ||
            !double.IsFinite(SensitivityY) || SensitivityY <= 0 || TapMaxDurationMs <= 0 ||
            !double.IsFinite(TapMovementThresholdPx) || TapMovementThresholdPx <= 0 || ClickHoldMs <= 0 ||
            !InRange(DoubleTapIntervalMs, 50, 1000) || !InRange(SmoothingTauMs, 8, 60) ||
            !InRange(SmoothingSupportMs, 40, 300) || Controls?.IsValid != true || ModeControl?.IsValid != true || !TouchModes.IsValid(TouchMode) || Cz1?.IsValid != true)
            throw new ArgumentOutOfRangeException(nameof(RuntimeSettings));
    }
}
