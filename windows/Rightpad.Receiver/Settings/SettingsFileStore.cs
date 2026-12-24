using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Rightpad.Receiver;

internal sealed class SettingsFileStore(string path)
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "rightpad", "settings.json");
    public static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);
    private const string SaveFailure = "Settings save failed. Changes were not applied.";
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions SettingsOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // Persist positional values, not computed validation properties.
        IgnoreReadOnlyProperties = true
    };
    private static readonly JsonSerializerOptions FileOptions = new() { WriteIndented = true };
    private readonly object gate = new();
    private readonly SemaphoreSlim writer = new(1, 1);
    private CancellationTokenSource? delayCancellation;
    private RuntimeSettings? latest;
    private long revision, savedRevision;
    private bool closing;
    private string? saveError;
    public string? SaveError => Volatile.Read(ref saveError);

    public static (RuntimeSettings Settings, string? Warning) Load(string path)
    {
        if (!File.Exists(path)) return (RuntimeSettings.Default, null);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return (RuntimeSettings.Default, "Settings could not be read. Defaults are active.");
            var root = document.RootElement;
            bool fallback = false;
            double ReadNumber(JsonElement parent, string name, double defaultValue, SettingRange range,
                bool integer = false, bool optional = false)
            {
                if (parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var item))
                {
                    if (item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out double value) &&
                        range.Contains(value) && (!integer || value == Math.Truncate(value))) return value;
                }
                else if (optional) return defaultValue;
                fallback = true;
                return defaultValue;
            }
            int ReadMs(string name, int defaultValue, SettingRange range, bool optional = false) =>
                (int)ReadNumber(root, name, defaultValue, range, integer: true, optional: optional);
            var defaults = RuntimeSettings.Default;
            bool auto = false;
            if (root.TryGetProperty("autoSwitchSensitivity", out var enabled))
            {
                if (enabled.ValueKind == JsonValueKind.True) auto = true;
                else if (enabled.ValueKind != JsonValueKind.False) fallback = true;
            }
            double normalX = ReadNumber(root, "sensitivityX", defaults.SensitivityX, RuntimeSettings.SensitivityRange);
            double normalY = ReadNumber(root, "sensitivityY", defaults.SensitivityY, RuntimeSettings.SensitivityRange);
            double gameX = ReadNumber(root, "gameSensitivityX", defaults.GameSensitivityX, RuntimeSettings.SensitivityRange, optional: !auto);
            double gameY = ReadNumber(root, "gameSensitivityY", defaults.GameSensitivityY, RuntimeSettings.SensitivityRange, optional: !auto);
            bool invalidSensitivity = fallback;
            var settings = defaults with
            {
                SensitivityX = normalX, SensitivityY = normalY,
                GameSensitivityX = gameX, GameSensitivityY = gameY,
                AutoSwitchSensitivity = auto && !invalidSensitivity,
                TapMaxDurationMs = ReadMs("tapMaxDurationMs", defaults.TapMaxDurationMs, RuntimeSettings.TapDurationRange),
                TapMovementThresholdPx = ReadNumber(root, "tapMovementThresholdPx", defaults.TapMovementThresholdPx, RuntimeSettings.MovementThresholdRange),
                ClickHoldMs = ReadMs("clickHoldMs", defaults.ClickHoldMs, RuntimeSettings.ClickHoldRange),
                DoubleTapIntervalMs = ReadMs("doubleTapIntervalMs", defaults.DoubleTapIntervalMs, RuntimeSettings.DoubleTapRange, optional: true),
                LeftDoubleTapIntervalMs = ReadMs("leftMoveDoubleTapIntervalMs", defaults.LeftDoubleTapIntervalMs, RuntimeSettings.DoubleTapRange, optional: true),
                SmoothingTauMs = ReadMs("smoothingTauMs", defaults.SmoothingTauMs, RuntimeSettings.SmoothingTauRange, optional: true),
                SmoothingSupportMs = ReadMs("smoothingSupportMs", defaults.SmoothingSupportMs, RuntimeSettings.SmoothingSupportRange, optional: true)
            };
            var controls = defaults.Controls;
            if (root.TryGetProperty("controls", out var controlsJson))
            {
                foreach (var definition in ControlDefinitions.All)
                {
                    var control = definition.Get(defaults.Controls);
                    JsonElement record = default;
                    if (controlsJson.ValueKind != JsonValueKind.Object || !controlsJson.TryGetProperty(definition.JsonKey, out record)
                        || record.ValueKind != JsonValueKind.Object) { fallback = true; continue; }
                    double Threshold(string key, double defaultValue)
                    {
                        if (record.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.Number &&
                            item.TryGetDouble(out var number) && SlideControlSettings.ValidThreshold(number)) return number;
                        fallback = true;
                        return defaultValue;
                    }
                    int Timing(string key, int defaultValue, SettingRange range) =>
                        (int)ReadNumber(record, key, defaultValue, range, integer: true);
                    IControlSettings loaded = control switch {
                        SlideControlSettings s => new SlideControlSettings(
                            Threshold("slideUpThresholdDp", s.SlideUpThresholdDp),
                            Threshold("slideDownThresholdDp", s.SlideDownThresholdDp),
                            Timing("tapHoldMs", s.TapHoldMs, SlideControlSettings.TapHoldRange),
                            Timing("longPressMs", s.LongPressMs, SlideControlSettings.LongPressRange)),
                        SlideControlLRSettings s => new SlideControlLRSettings(
                            Threshold("slideLeftThresholdDp", s.SlideLeftThresholdDp),
                            Threshold("slideRightThresholdDp", s.SlideRightThresholdDp),
                            Threshold("slideUpThresholdDp", s.SlideUpThresholdDp),
                            Timing("tapHoldMs", s.TapHoldMs, SlideControlSettings.TapHoldRange),
                            Timing("longPressMs", s.LongPressMs, SlideControlSettings.LongPressRange)),
                        _ => throw new InvalidOperationException("Unknown control settings")
                    };
                    controls = definition.Set(controls, loaded);
                }
            }
            var touchMode = defaults.TouchMode;
            bool hasMode = root.TryGetProperty("touchMode", out var modeJson);
            string? code = modeJson.ValueKind == JsonValueKind.String ? modeJson.GetString() : null;
            bool legacy = code is nameof(TouchMode.M_R1) or nameof(TouchMode.C_Z1);
            bool invalidMode = false;
            if (hasMode && !legacy)
            {
                if (Enum.TryParse<TouchMode>(code, out var parsedMode) &&
                    TouchModes.IsValid(parsedMode) && code == parsedMode.ToString())
                    touchMode = parsedMode;
                else invalidMode = true;
            }
            // A legacy M/C file starts at the recommendation, even after a downgrade
            // left a newer parameter block behind. Lake selections keep their M preset.
            var smooth = defaults.SmoothBrake;
            var invalidFields = new List<string>();
            if (hasMode && !legacy && (root.TryGetProperty("smoothBrake", out var block) ||
                code == nameof(TouchMode.SmoothBrake)))
            {
                double Field(string name, string label, double defaultValue, SettingRange range)
                {
                    if (block.ValueKind == JsonValueKind.Object && block.TryGetProperty(name, out var item) &&
                        item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out double value) &&
                        range.Contains(value)) return value;
                    invalidFields.Add(label);
                    return defaultValue;
                }
                smooth = new(
                    Field("maxAcceleration", "最大加速度", smooth.MaxAcceleration, SmoothBrakeParameters.AccelerationRange),
                    Field("maxVelocity", "最大速度", smooth.MaxVelocity, SmoothBrakeParameters.VelocityRange),
                    Field("tauMs", "平滑时间", smooth.TauMs, SmoothBrakeParameters.TauRange),
                    Field("dampingRatio", "阻尼比", smooth.DampingRatio, SmoothBrakeParameters.DampingRange),
                    Field("brake", "制动力度", smooth.Brake, SmoothBrakeParameters.BrakeRange),
                    Field("positionThreshold", "位置停止阈值", smooth.PositionThreshold, SmoothBrakeParameters.PositionRange),
                    Field("velocityThreshold", "速度停止阈值", smooth.VelocityThreshold, SmoothBrakeParameters.StopVelocityRange));
            }
            var cz1 = defaults.Cz1;
            bool cz1Fallback = false;
            if (root.TryGetProperty("cz1", out var c))
            {
                double CField(string name, double defaultValue, SettingRange range)
                {
                    if (c.ValueKind == JsonValueKind.Object && c.TryGetProperty(name, out var item) &&
                        item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out var number) &&
                        range.Contains(number)) return number;
                    cz1Fallback = true;
                    return defaultValue;
                }
                cz1 = new(CField("maxAcceleration", cz1.MaxAcceleration, Cz1Parameters.AccelerationRange),
                    CField("maxVelocity", cz1.MaxVelocity, Cz1Parameters.VelocityRange),
                    CField("tauMs", cz1.TauMs, Cz1Parameters.TauRange),
                    CField("dampingRatio", cz1.DampingRatio, Cz1Parameters.DampingRange),
                    CField("glideDeceleration", cz1.GlideDeceleration, Cz1Parameters.GlideRange),
                    CField("positionThreshold", cz1.PositionThreshold, Cz1Parameters.PositionRange),
                    CField("velocityThreshold", cz1.VelocityThreshold, Cz1Parameters.StopVelocityRange));
            }
            var modeControl = defaults.ModeControl;
            if (root.TryGetProperty("driving", out var driving))
            {
                try
                {
                    var loaded = driving.Deserialize<DrivingSettings>(ReadOptions);
                    if (loaded?.IsValid == true) settings = settings with { Driving = loaded };
                    else fallback = true;
                }
                catch (JsonException) { fallback = true; }
            }
            bool ReadFlag(string name, bool defaultValue)
            {
                if (!root.TryGetProperty(name, out var item)) return defaultValue;
                if (item.ValueKind is JsonValueKind.True or JsonValueKind.False) return item.GetBoolean();
                fallback = true;
                return defaultValue;
            }
            T ReadEnum<T>(string name, T defaultValue) where T : struct, Enum
            {
                if (!root.TryGetProperty(name, out var item)) return defaultValue;
                if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out int number) &&
                    Enum.IsDefined(typeof(T), number)) return (T)Enum.ToObject(typeof(T), number);
                fallback = true;
                return defaultValue;
            }
            settings = settings with
            {
                LeftMoveEnabled = ReadFlag("leftMoveEnabled", defaults.LeftMoveEnabled),
                LeftCustomEnabled = ReadFlag("leftCustomEnabled", defaults.LeftCustomEnabled),
                LeftMoveOutput = ReadEnum("leftMoveOutput", defaults.LeftMoveOutput),
                LeftMoveSource = ReadEnum("leftMoveSource", defaults.LeftMoveSource),
                LeftMoveAppearance = ReadEnum("leftMoveAppearance", defaults.LeftMoveAppearance),
                LeftDoubleTapAction = ReadEnum("leftDoubleTapAction", defaults.LeftDoubleTapAction)
            };
            if (root.TryGetProperty("leftFaceButton", out var left))
            {
                if (left.ValueKind == JsonValueKind.Number && left.TryGetUInt16(out var value) &&
                    RuntimeSettings.IsFaceButton((XboxGamepadButtons)value))
                    settings = settings with { LeftFaceButton = (XboxGamepadButtons)value };
                else fallback = true;
            }
            if (root.TryGetProperty("leftCustomBinding", out var customBinding))
            {
                try
                {
                    var loaded = customBinding.Deserialize<LeftButtonBinding>(ReadOptions);
                    if (loaded?.IsValid == true) settings = settings with { LeftCustomBinding = loaded };
                    else fallback = true;
                }
                catch (JsonException) { fallback = true; }
            }
            if (settings.LeftCustomEnabled && settings.LeftCustomBinding.Selected == null) fallback = true;
            if (root.TryGetProperty("leftRing", out var ring))
            {
                try
                {
                    var loaded = ring.Deserialize<LeftRingSettings>(ReadOptions);
                    if (loaded?.IsValid == true) settings = settings with { LeftRing = loaded };
                    else fallback = true;
                }
                catch (JsonException) { fallback = true; }
            }
            if(root.TryGetProperty("modeControl",out var mc)) {
                try {
                    var loaded = mc.Deserialize<ModeBinding>(ReadOptions);
                    // The old dedicated climb purpose kept the original single binding and Ring slots.
                    if(loaded?.IsValid==true) modeControl=loaded.Purpose == ModePurpose.Climb
                        ? loaded with { Purpose = ModePurpose.SingleBinding } : loaded;
                    else fallback=true;
                } catch(JsonException) { fallback=true; }
            }
            settings = settings with {
                Controls = controls, TouchMode = touchMode, SmoothBrake = smooth, Cz1 = cz1, ModeControl = modeControl
            };
            string? warning = fallback ? "Some settings were invalid or missing. Defaults were used for those fields." : null;
            if (invalidMode) warning = "无法识别触控模式，已选择 M — 平滑轻刹。" + warning;
            if (invalidFields.Count > 0) warning = $"平滑轻刹的{string.Join("、", invalidFields)}无效或缺失，已使用对应推荐值。" + warning;
            if (cz1Fallback) warning = (warning is null ? "" : warning + " ") + "C-Z1 settings were invalid or incomplete; invalid fields use production defaults.";
            if (invalidSensitivity && (auto || root.TryGetProperty("autoSwitchSensitivity", out _)))
                warning = "灵敏度设置不完整或无效，已关闭自动切换。请核对后保存。" + warning;
            return (settings, warning);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return (RuntimeSettings.Default, "Settings could not be read. Defaults are active.");
        }
    }

    private void CancelDelayLocked()
    {
        delayCancellation?.Cancel();
        delayCancellation?.Dispose();
        delayCancellation = null;
    }

    public void Schedule(RuntimeSettings settings)
    {
        if (!settings.IsProductValid) throw new ArgumentOutOfRangeException(nameof(settings));
        lock (gate)
        {
            if (closing) return;
            latest = settings;
            revision++;
            CancelDelayLocked();
            delayCancellation = new();
            _ = SaveAfterDelayAsync(delayCancellation.Token);
        }
    }

    private async Task SaveAfterDelayAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(SaveDelay, token).ConfigureAwait(false);
            await WriteLatestAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
    }

    public async Task<bool> SaveNowAsync(RuntimeSettings settings)
    {
        if (!settings.IsProductValid) throw new ArgumentOutOfRangeException(nameof(settings));
        long immediateRevision;
        lock (gate)
        {
            if (closing)
            {
                Volatile.Write(ref saveError, SaveFailure);
                return false;
            }
            latest = settings;
            revision++;
            immediateRevision = revision;
            CancelDelayLocked();
        }
        bool saved = await WriteLatestAsync().ConfigureAwait(false);
        if (!saved)
        {
            lock (gate)
            {
                // A failed explicit Save remains a UI draft. Exit Flush must not retry it.
                if (revision == immediateRevision)
                {
                    latest = null;
                    savedRevision = immediateRevision;
                }
            }
        }
        return saved;
    }

    private async Task<bool> WriteLatestAsync()
    {
        await writer.WaitAsync().ConfigureAwait(false);
        try
        {
            RuntimeSettings? value;
            long writingRevision;
            lock (gate)
            {
                value = latest;
                writingRevision = revision;
                if (value is null || writingRevision == savedRevision) return true;
            }
            // File operations run off the UI thread, including directory creation and replacement.
            await Task.Run(async () =>
            {
                string target = Path.GetFullPath(path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                string temporary = target + ".tmp";
                try
                {
                    var known = JsonSerializer.SerializeToNode(value, SettingsOptions)!.AsObject();
                    // Preserve unknown settings recursively, only on an explicit Save.
                    // Loading never rewrites the file. Malformed JSON is diagnosed by Load.
                    JsonObject merged = new();
                    if (File.Exists(target))
                    {
                        try { merged = JsonNode.Parse(await File.ReadAllTextAsync(target).ConfigureAwait(false)) as JsonObject ?? new(); }
                        catch (JsonException) { }
                    }
                    // Keep an exact rollback file on the first upgrade only. A
                    // restored legacy file gets its own backup on re-upgrade.
                    bool migrating = File.Exists(target) && (merged["smoothBrake"] is not JsonObject ||
                        merged["touchMode"] is not JsonValue mode || !mode.TryGetValue<string>(out var code) ||
                        code is not (nameof(TouchMode.SmoothBrake) or nameof(TouchMode.SteadyFollow) or nameof(TouchMode.ReducedInertia)));
                    Merge(merged, known);
                    // Remove retired fields on Save while retaining unrelated extensions.
                    merged.Remove("motionCadenceHz");
                    if (merged["leftRing"] is JsonObject leftRing) leftRing.Remove("enabled");
                    string json = merged.ToJsonString(FileOptions);
                    await File.WriteAllTextAsync(temporary, json).ConfigureAwait(false);
                    if (migrating) File.Copy(target, target + $".before-smooth-brake-{Guid.NewGuid():N}.bak");
                    File.Move(temporary, target, overwrite: true);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }).ConfigureAwait(false);
            lock (gate) savedRevision = writingRevision;
            Volatile.Write(ref saveError, null);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Volatile.Write(ref saveError, SaveFailure);
            return false;
        }
        finally { writer.Release(); }
    }

    private static void Merge(JsonObject target, JsonObject known)
    {
        foreach (var field in known)
        {
            if (field.Value is JsonObject child && target[field.Key] is JsonObject existing) Merge(existing, child);
            else target[field.Key] = field.Value?.DeepClone();
        }
    }

    public async Task FlushAsync()
    {
        lock (gate)
        {
            closing = true;
            CancelDelayLocked();
        }
        await WriteLatestAsync().ConfigureAwait(false);
    }
}
