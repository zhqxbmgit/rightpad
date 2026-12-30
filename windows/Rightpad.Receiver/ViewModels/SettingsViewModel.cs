using System.Globalization;

namespace Rightpad.Receiver;

internal sealed class NumericField : ObservableModel
{
    private readonly SettingRange range;
    private readonly double step;
    private readonly bool integer;
    private readonly int? maximumDecimalPlaces;
    private readonly string format;
    private readonly Action<double> updateDraft;
    private readonly Action stateChanged;
    private double value, committedValue;
    private string text;
    private string error = "";
    private bool isCompleteValid = true;
    private bool isEnabled = true;
    public string Label { get; }
    public string Unit { get; }
    public string Error { get => error; private set => Set(ref error, value); }
    public bool IsCompleteValid { get => isCompleteValid; private set => Set(ref isCompleteValid, value); }
    public bool IsEnabled { get => isEnabled; private set => Set(ref isEnabled, value); }
    public bool IsDirty => IsCompleteValid ? value != committedValue :
        text.Trim() != committedValue.ToString(format, CultureInfo.InvariantCulture);
    public string Text
    {
        get => text;
        set
        {
            if (!IsEnabled) return;
            Set(ref text, value);
            string draft = value.Trim();
            if (draft.Length == 0 || draft is "-" or "." || draft.EndsWith('.'))
            {
                Error = "";
                IsCompleteValid = false;
                stateChanged();
                return;
            }
            if (!double.TryParse(draft, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out double number) ||
                !range.Contains(number) || (integer && number != Math.Truncate(number)) ||
                !HasValidDecimalPlaces(draft))
            {
                string precision = integer ? " (whole numbers)" : maximumDecimalPlaces is int places
                    ? $" (up to {places} decimal place{(places == 1 ? "" : "s")})" : "";
                Error = $"Enter {range.Min.ToString(CultureInfo.InvariantCulture)}–{range.Max.ToString(CultureInfo.InvariantCulture)}{precision}.";
                IsCompleteValid = false;
                stateChanged();
                return;
            }
            Error = "";
            IsCompleteValid = true;
            if (this.value != number)
            {
                this.value = number;
                updateDraft(number);
            }
            else stateChanged();
        }
    }

    public NumericField(string label, string unit, double value, SettingRange range,
        double step, string format, bool integer, Action<double> updateDraft, Action stateChanged,
        int? maximumDecimalPlaces = null)
    {
        Label = label; Unit = unit; this.value = committedValue = value; this.range = range;
        this.step = step; this.format = format; this.integer = integer;
        this.maximumDecimalPlaces = maximumDecimalPlaces;
        this.updateDraft = updateDraft; this.stateChanged = stateChanged;
        text = value.ToString(format, CultureInfo.InvariantCulture);
    }
    private bool HasValidDecimalPlaces(string draft)
    {
        if (maximumDecimalPlaces is not int places) return true;
        int decimalPoint = draft.IndexOf('.');
        return decimalPoint < 0 || draft.Length - decimalPoint - 1 <= places;
    }
    public void Step(int direction)
    {
        if (!IsEnabled) return;
        // A legacy fractional value remains exact until the user steps this field.
        double start = integer ? Math.Round(value) : value;
        Text = Math.Clamp(Math.Round(start + step * direction, 8), range.Min, range.Max)
            .ToString(format, CultureInfo.InvariantCulture);
    }
    public void Normalize()
    {
        if (IsEnabled && IsCompleteValid)
            Set(ref text, value.ToString(format, CultureInfo.InvariantCulture), nameof(Text));
    }
    public void Restore()
    {
        if (!IsEnabled) return;
        Error = "";
        IsCompleteValid = true;
        value = committedValue;
        Set(ref text, value.ToString(format, CultureInfo.InvariantCulture), nameof(Text));
        updateDraft(value);
    }
    public void SetEnabled(bool enabled) => IsEnabled = enabled;
    internal void SyncValue(double next)
    {
        value = next;
        IsCompleteValid = true;
        Error = "";
        Set(ref text, value.ToString(format, CultureInfo.InvariantCulture), nameof(Text));
    }
    public void SetCommitted(double committed) => committedValue = committed;
}

internal sealed partial class SettingsViewModel : ObservableModel
{
    private readonly RuntimeSettingsStore store;
    private readonly SettingsFileStore file;
    private readonly NumericField[] fields;
    private RuntimeSettings committedSettings;
    private RuntimeSettings draftSettings;
    private string? loadWarning;
    private string? layoutError;
    private bool hasUnsavedChanges;
    private bool canSave;
    private bool isSaving;
    private bool isRestarting;
    public RuntimeSettings CommittedSettings => committedSettings;
    public string Notice => (layoutError, file.SaveError) switch
    {
        ({ } layout, { } save) => $"{save} {layout}",
        (var layout, var save) => layout ?? save ?? loadWarning ?? ""
    };
    public bool HasUnsavedChanges { get => hasUnsavedChanges; private set => Set(ref hasUnsavedChanges, value); }
    public bool CanSave { get => canSave; private set => Set(ref canSave, value); }
    public bool IsSaving { get => isSaving; private set => Set(ref isSaving, value); }
    internal RuntimeSettings DraftSettings => draftSettings;
    public NumericField SensitivityX { get; }
    public NumericField SensitivityY { get; }
    public NumericField SmoothingTau { get; }
    public NumericField SmoothingSupport { get; }
    public NumericField TapMaxDuration { get; }
    public NumericField MovementThreshold { get; }
    public NumericField ClickHold { get; }
    public NumericField DoubleTapInterval { get; }
    public NumericField LeftDoubleTapInterval { get; }
    public NumericField DrivingDeadZone { get; }
    public NumericField DrivingFullTravel { get; }
    public DrivingOutput DrivingOutput
    {
        get => draftSettings.Driving.Output;
        set
        {
            if (!CanEditSettings || value == DrivingOutput || !Enum.IsDefined(value)) return;
            if (value == DrivingOutput.KeyboardAD && !DrivingFullTravel.IsCompleteValid)
                DrivingFullTravel.Text = draftSettings.Driving.FullTravelDp.ToString("0.#", CultureInfo.InvariantCulture);
            UpdateDraft(draftSettings with { Driving = draftSettings.Driving with { Output = value } });
            Changed(nameof(DrivingOutput));
        }
    }
    public string DrivingRangeError => draftSettings.Driving.HasTravelConflict ? "满舵距离须大于直行区半宽。" : "";
    public ControlSettingsViewModel BControl { get; }
    public Cz1SettingsViewModel Cz1 { get; }
    public SmoothBrakeSettingsViewModel SmoothBrake { get; }
    public ModeSettingsViewModel Mode { get; }
    public ModeSettingsViewModel LeftRing { get; }
    public bool CanEditSettings => !IsSaving && !isRestarting;
    public LeftPurpose[] LeftPurposes { get; } = Enum.GetValues<LeftPurpose>();
    // Older saved bindings still resolve against the full catalog.
    private static readonly ILookup<string, ModeKey> leftKeys = ModeKeys.LeftButtons
        .Where(key => key.Kind != ModeBindingKind.Keyboard || key.Group is not ("系统键" or "方向与导航" or "功能键"))
        .OrderBy(key => key.Kind)
        .ToLookup(key => key.PickerGroup);
    public string[] LeftKeyGroups { get; } = leftKeys.Select(group => group.Key).ToArray();
    private string leftKeyGroup;
    public string LeftKeyGroup
    {
        get => leftKeyGroup;
        set
        {
            if (!CanEditSettings || value == leftKeyGroup || !leftKeys.Contains(value)) return;
            leftKeyGroup = value;
            if (LeftPurpose == LeftPurpose.Custom && leftKeys[value].First() is { IsModeSwitch: true } action) LeftSelectedKey = action;
            Changed(nameof(LeftKeyGroup));
            Changed(nameof(LeftKeyChoiceVisible));
            Changed(nameof(LeftKeyChoices));
            Changed(nameof(LeftSelectedKey));
        }
    }
    public IEnumerable<ModeKey> LeftKeyChoices => leftKeys[leftKeyGroup];
    public bool LeftKeyChoiceVisible => leftKeys[leftKeyGroup].FirstOrDefault()?.IsModeSwitch != true;
    public ModeKey? LeftSelectedKey
    {
        get => draftSettings.LeftCustomBinding.Selected is { } key && key.PickerGroup == leftKeyGroup ? key : null;
        set
        {
            if (!CanEditSettings || LeftPurpose != LeftPurpose.Custom || value is null || !LeftKeyChoices.Contains(value)) return;
            UpdateDraft(draftSettings with { LeftCustomBinding = new(value.Kind, value.Id) });
            Changed(nameof(LeftSelectedKey));
            Changed(nameof(LeftDraftKeyName));
        }
    }
    public string LeftDraftKeyName => draftSettings.LeftCustomBinding.DisplayName;
    public LeftPurpose LeftPurpose
    {
        get => draftSettings.LeftPurpose;
        set
        {
            if (!CanEditSettings || value == LeftPurpose || !Enum.IsDefined(value)) return;
            UpdateDraft(value switch {
                LeftPurpose.MOVE => draftSettings with { LeftMoveEnabled = true },
                LeftPurpose.Custom => draftSettings with { LeftMoveEnabled = false, LeftCustomEnabled = true },
                _ => draftSettings with { LeftMoveEnabled = false, LeftCustomEnabled = false, LeftFaceButton = (XboxGamepadButtons)value }
            });
            if (value == LeftPurpose.Custom && draftSettings.LeftCustomBinding.Selected is { } selected)
                LeftKeyGroup = selected.PickerGroup;
            Changed(nameof(LeftPurpose));
        }
    }
    public LeftMoveOutputMode LeftMoveOutput
    {
        get => draftSettings.LeftMoveOutput;
        set
        {
            if (!CanEditSettings || value == LeftMoveOutput || !Enum.IsDefined(value)) return;
            UpdateDraft(draftSettings with { LeftMoveOutput = value });
            Changed(nameof(LeftMoveOutput));
        }
    }
    public LeftMoveDirectionSource LeftMoveSource
    {
        get => draftSettings.LeftMoveSource;
        set
        {
            if (!CanEditSettings || value == LeftMoveSource || !Enum.IsDefined(value)) return;
            UpdateDraft(draftSettings with { LeftMoveSource = value });
            Changed(nameof(LeftMoveSource));
        }
    }
    public LeftMoveAppearance LeftMoveAppearance
    {
        get => draftSettings.LeftMoveAppearance;
        set
        {
            if (!CanEditSettings || value == LeftMoveAppearance || !Enum.IsDefined(value)) return;
            UpdateDraft(draftSettings with { LeftMoveAppearance = value });
            Changed(nameof(LeftMoveAppearance));
        }
    }
    public LeftDoubleTapAction LeftDoubleTapAction
    {
        get => draftSettings.LeftDoubleTapAction;
        set
        {
            if (!CanEditSettings || value == LeftDoubleTapAction || !Enum.IsDefined(value)) return;
            UpdateDraft(draftSettings with { LeftDoubleTapAction = value });
            Changed(nameof(LeftDoubleTapAction));
        }
    }
    public LeftRingNavigationMode LeftRingNavigation
    {
        get => draftSettings.LeftRing.NavigationMode;
        set
        {
            if (!CanEditSettings || value == LeftRingNavigation || !Enum.IsDefined(value)) return;
            UpdateDraft(draftSettings with { LeftRing = draftSettings.LeftRing with { NavigationMode = value } });
            Changed(nameof(LeftRingNavigation));
        }
    }
    internal Func<ModeGeometry?> ModeGeometry { get; set; } = () => null;
    internal string? ValidateModeGeometry(ModeBinding binding) => binding.Purpose!=ModePurpose.GestureBinding ? null :
        ModeGeometry() is { } geometry ? geometry.Error(binding.Gesture) : "手机布局／输入坐标空间尚未同步，不能应用手势绑定";

    public SettingsViewModel(RuntimeSettingsStore store, SettingsFileStore file, string? warning = null)
    {
        this.store = store; this.file = file; loadWarning = warning;
        committedSettings = draftSettings = store.Current;
        string? savedGroup = draftSettings.LeftCustomBinding.Selected?.PickerGroup;
        leftKeyGroup = savedGroup != null && leftKeys.Contains(savedGroup) ? savedGroup : LeftKeyGroups[0];
        Mode = new(()=>draftSettings.ModeControl, value=>UpdateDraft(draftSettings with {ModeControl=value}));
        LeftRing = new(() => draftSettings.LeftRing.MenuBinding, value => UpdateDraft(draftSettings with {
            LeftRing = draftSettings.LeftRing with { Slots = value.Slots, MenuSizePercent = value.MenuSizePercent } }));
        SensitivityX = SensitivityField("横向灵敏度", draftSettings.SensitivityX, x => UpdateDraft(draftSettings with { SensitivityX = x }));
        SensitivityY = SensitivityField("纵向灵敏度", draftSettings.SensitivityY, y => UpdateDraft(draftSettings with { SensitivityY = y }));
        SmoothingTau = new("Smoothing Tau", "ms", draftSettings.SmoothingTauMs, RuntimeSettings.SmoothingTauRange, 1, "0", true,
            x => UpdateDraft(draftSettings with { SmoothingTauMs = (int)x }), Recalculate, 0);
        SmoothingSupport = new("Support", "ms", draftSettings.SmoothingSupportMs, RuntimeSettings.SmoothingSupportRange, 5, "0", true,
            x => UpdateDraft(draftSettings with { SmoothingSupportMs = (int)x }), Recalculate, 0);
        TapMaxDuration = new("点按最长时间", "ms", draftSettings.TapMaxDurationMs, RuntimeSettings.TapDurationRange, 10, "0", true,
            x => UpdateDraft(draftSettings with { TapMaxDurationMs = (int)x }), Recalculate);
        MovementThreshold = new("点按移动阈值", "px", draftSettings.TapMovementThresholdPx, RuntimeSettings.MovementThresholdRange, .5, "0.##", false,
            x => UpdateDraft(draftSettings with { TapMovementThresholdPx = x }), Recalculate);
        ClickHold = new("点击按住时间", "ms", draftSettings.ClickHoldMs, RuntimeSettings.ClickHoldRange, 1, "0", true,
            x => UpdateDraft(draftSettings with { ClickHoldMs = (int)x }), Recalculate);
        DoubleTapInterval = new("双击间隔", "ms", draftSettings.DoubleTapIntervalMs, RuntimeSettings.DoubleTapRange, 10, "0", true,
            x => UpdateDraft(draftSettings with { DoubleTapIntervalMs = (int)x }), Recalculate);
        LeftDoubleTapInterval = new("左手双击间隔", "ms", draftSettings.LeftDoubleTapIntervalMs,
            RuntimeSettings.DoubleTapRange, 10, "0", true,
            x => UpdateDraft(draftSettings with { LeftDoubleTapIntervalMs = (int)x }), Recalculate);
        BControl = new(() => draftSettings.Controls.B,
            value => UpdateDraft(draftSettings with { Controls = draftSettings.Controls with { B = value } }), Recalculate);
        DrivingDeadZone = new("直行区半宽", "dp", draftSettings.Driving.DeadZoneDp, DrivingSettings.DeadZoneRange, .5, "0.#", false,
            x => UpdateDraft(draftSettings with { Driving = draftSettings.Driving with { DeadZoneDp = x } }), Recalculate, 1);
        DrivingFullTravel = new("单侧满舵距离", "dp", draftSettings.Driving.FullTravelDp, DrivingSettings.FullTravelRange, .5, "0.#", false,
            x => UpdateDraft(draftSettings with { Driving = draftSettings.Driving with { FullTravelDp = x } }), Recalculate, 1);
        InitializeSensitivity();
        fields = [DrivingDeadZone, DrivingFullTravel, SensitivityX, SensitivityY, GameX, GameY, normalPair, gamePair, SmoothingTau, SmoothingSupport,
            TapMaxDuration, MovementThreshold, ClickHold, DoubleTapInterval, LeftDoubleTapInterval,
            .. BControl.Fields];
        SmoothBrake = new(store, this);
        Cz1 = new(store, file, () => !CanEditSettings, SetSaving, parameters =>
        {
            committedSettings = committedSettings with { Cz1 = parameters };
            draftSettings = draftSettings with { Cz1 = parameters };
            Changed(nameof(CommittedSettings));
            Recalculate();
        });
        Recalculate();
    }
    private void UpdateDraft(RuntimeSettings settings)
    {
        bool drivingChanged = settings.Driving != draftSettings.Driving;
        bool modeChanged = settings.ModeControl != draftSettings.ModeControl;
        draftSettings = settings;
#if FACE_OUTPUT_CHECK
        Changed(nameof(DraftSettings));
#endif
        if (!split && !AxesEqual) SetSplit(true);
        if (drivingChanged) Changed(nameof(DrivingRangeError));
        if (modeChanged && layoutError is not null)
        {
            layoutError = null;
            Changed(nameof(Notice));
        }
        Recalculate();
    }
    private void Recalculate()
    {
        Changed(nameof(CanChangeAxes));
        HasUnsavedChanges = draftSettings != committedSettings ||
            fields.Any(field => !field.IsCompleteValid && field.IsDirty);
        CanSave = CanEditSettings && HasUnsavedChanges && draftSettings.Driving.IsValid && fields.All(field => field.IsCompleteValid) &&
            (LeftPurpose != LeftPurpose.Custom || draftSettings.LeftCustomBinding.Selected != null);
    }
    private void SetSaving(bool saving)
    {
        IsSaving = saving;
        RefreshEditing();
        if (!saving) Changed(nameof(Notice));
    }
    public void SetRestarting(bool restarting)
    {
        isRestarting = restarting;
        RefreshEditing();
    }
    private void RefreshEditing()
    {
        Changed(nameof(CanEditSettings));
        foreach (var field in fields) field.SetEnabled(CanEditSettings);
        Cz1.Refresh();
        SmoothBrake.Refresh();
        Recalculate();
    }
    public async Task<bool> SaveAsync()
    {
        if (!CanSave) return false;
        RuntimeSettings snapshot = draftSettings with { Cz1 = store.Current.Cz1, SmoothBrake = store.Current.SmoothBrake };
        if (!snapshot.IsProductValid) return false;
        var committedMode=committedSettings.ModeControl;
        var rightSettings = snapshot with { Driving = committedSettings.Driving, LeftFaceButton = committedSettings.LeftFaceButton,
            LeftCustomEnabled = committedSettings.LeftCustomEnabled, LeftCustomBinding = committedSettings.LeftCustomBinding,
            LeftMoveEnabled = committedSettings.LeftMoveEnabled, LeftMoveOutput = committedSettings.LeftMoveOutput,
            LeftMoveSource = committedSettings.LeftMoveSource, LeftMoveAppearance = committedSettings.LeftMoveAppearance,
            LeftRing = committedSettings.LeftRing, LeftDoubleTapAction = committedSettings.LeftDoubleTapAction,
            LeftDoubleTapIntervalMs = committedSettings.LeftDoubleTapIntervalMs };
        bool checkGeometry = (rightSettings with {
            ModeControl = rightSettings.ModeControl with { MenuSizePercent = committedMode.MenuSizePercent,
                ClimbButton = committedMode.ClimbButton } }) != committedSettings;
        layoutError = checkGeometry ? ValidateModeGeometry(snapshot.ModeControl) : null;
        if (layoutError is not null)
        {
            Changed(nameof(Notice));
            return false;
        }
        SetSaving(true);
        try
        {
            if (!await file.SaveNowAsync(snapshot)) return false;
            if (checkGeometry && ValidateModeGeometry(snapshot.ModeControl) is { } changedGeometry)
            {
                bool restored = await file.SaveNowAsync(committedSettings);
                layoutError = changedGeometry + (restored ? "；保存期间几何改变，已保留原正式设置。" : "；磁盘恢复失败，行为未发布。");
                return false;
            }
            store.Publish(snapshot);
            committedSettings = snapshot;
            Changed(nameof(CommittedSettings));
            draftSettings = draftSettings with { Cz1 = snapshot.Cz1, SmoothBrake = snapshot.SmoothBrake };
            SensitivityX.SetCommitted(snapshot.SensitivityX);
            SensitivityY.SetCommitted(snapshot.SensitivityY);
            GameX.SetCommitted(snapshot.GameSensitivityX);
            GameY.SetCommitted(snapshot.GameSensitivityY);
            normalPair.SetCommitted(snapshot.SensitivityX);
            gamePair.SetCommitted(snapshot.GameSensitivityX);
            Changed(nameof(SavedSensitivity));
            SmoothingTau.SetCommitted(snapshot.SmoothingTauMs);
            SmoothingSupport.SetCommitted(snapshot.SmoothingSupportMs);
            TapMaxDuration.SetCommitted(snapshot.TapMaxDurationMs);
            MovementThreshold.SetCommitted(snapshot.TapMovementThresholdPx);
            ClickHold.SetCommitted(snapshot.ClickHoldMs);
            DoubleTapInterval.SetCommitted(snapshot.DoubleTapIntervalMs);
            LeftDoubleTapInterval.SetCommitted(snapshot.LeftDoubleTapIntervalMs);
            DrivingDeadZone.SetCommitted(snapshot.Driving.DeadZoneDp);
            DrivingFullTravel.SetCommitted(snapshot.Driving.FullTravelDp);
            BControl.SetCommitted(snapshot.Controls.B);
            Mode.Committed(snapshot.ModeControl);
            LeftRing.Committed(snapshot.LeftRing.MenuBinding);
            loadWarning = null;
            return true;
        }
        finally { SetSaving(false); }
    }
    public async Task<bool> SaveSmoothBrakeAsync(SmoothBrakeParameters parameters)
    {
        if (!CanEditSettings || !parameters.IsValid) return false;
        var snapshot = store.Current with { SmoothBrake = parameters };
        SetSaving(true);
        try
        {
            if (!await file.SaveNowAsync(snapshot)) return false;
            store.Publish(snapshot, commitSmoothBrake: true);
            committedSettings = snapshot;
            draftSettings = draftSettings with { SmoothBrake = parameters };
            loadWarning = null;
            Changed(nameof(CommittedSettings));
            return true;
        }
        finally { SetSaving(false); }
    }
    public async Task<bool> SelectTouchModeAsync(TouchMode mode)
    {
        if (!TouchModes.IsValid(mode) || !CanEditSettings) return false;
        if (store.Current.TouchMode == mode) return true;
        // Mode clicks commit only this field. Keep any other Settings draft unsaved.
        var snapshot = store.Current with { TouchMode = mode };
        SetSaving(true);
        try
        {
            if (!await file.SaveNowAsync(snapshot)) return false;
            store.Publish(snapshot);
            committedSettings = snapshot;
            draftSettings = draftSettings with { TouchMode = mode };
            loadWarning = null;
            Changed(nameof(CommittedSettings));
            return true;
        }
        finally { SetSaving(false); }
    }
}
