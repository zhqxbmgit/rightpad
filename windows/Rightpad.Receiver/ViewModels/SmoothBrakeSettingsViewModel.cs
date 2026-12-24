using System.Globalization;

namespace Rightpad.Receiver;

internal sealed class SmoothBrakeField : ObservableModel
{
    private readonly Func<SmoothBrakeParameters,double> read;
    public NumericField Input { get; }
    public string Range { get; }
    public string Saved { get; private set; } = "";
    public string Active { get; private set; } = "—";
    public string Recommended => Format(read(SmoothBrakeParameters.Default));
    private static string Format(double value) => value.ToString("G", CultureInfo.InvariantCulture);

    public SmoothBrakeField(string label, string unit, SettingRange range, double step,
        SmoothBrakeParameters initial, Func<SmoothBrakeParameters,double> read,
        Action<double> edit, Action changed)
    {
        this.read = read;
        Range = $"{Format(range.Min)}～{Format(range.Max)} {unit}".TrimEnd();
        Input = new(label, unit, read(initial), range, step, "G", false, edit, changed);
    }

    public void Refresh(bool enabled, SmoothBrakeParameters saved, SmoothBrakeParameters? active)
    {
        Input.SetEnabled(enabled);
        string current = active == null ? "—" : Format(read(active));
        if (Active != current) { Active = current; Changed(nameof(Active)); }
        string permanent = Format(read(saved));
        if (Saved == permanent) return;
        Input.SetCommitted(read(saved));
        Saved = permanent;
        Changed(nameof(Saved));
    }
}

internal sealed class SmoothBrakeSettingsViewModel : ObservableModel
{
    private readonly RuntimeSettingsStore store;
    private readonly SettingsViewModel settings;
    private SmoothBrakeParameters draft;
    private SmoothBrakeConfiguration? active;
    private bool local = true;
    private string notice = "";
    public IReadOnlyList<SmoothBrakeField> MainFields { get; }
    public IReadOnlyList<SmoothBrakeField> Thresholds { get; }
    public IReadOnlyList<SmoothBrakeField> Fields { get; }
    public string Notice { get => notice; private set => Set(ref notice,value); }
    public bool Visible => local && store.Current.TouchMode == TouchMode.SmoothBrake;
    public bool CanEdit => Visible && settings.CanEditSettings;
    private SmoothBrakeConfiguration Selected => store.RequestedMotion.Smooth;
    private SmoothBrakeField? Invalid => Fields.FirstOrDefault(f => !f.Input.IsCompleteValid);
    public bool CanApply => CanEdit && Invalid == null && draft.IsValid && draft != Selected.Parameters;
    public bool CanSave => CanEdit && Invalid == null && draft.IsValid &&
        (draft != store.Current.SmoothBrake || draft != Selected.Parameters);
    public bool Selected250 => Selected.Cadence == Cz1Cadence.Hz250;
    public bool Selected500 => Selected.Cadence == Cz1Cadence.Hz500;
    public bool HasDraft => Invalid != null || draft != store.Current.SmoothBrake || Selected.Parameters != store.Current.SmoothBrake;
    public string RateHint => active != null && active.Cadence != Selected.Cadence
        ? $"当前 {Cz1Cadences.Label(active.Cadence)}，等待切换至 {Cz1Cadences.Label(Selected.Cadence)}。"
        : "频率仅本次运行有效，重开默认 250 Hz。";
    public string Status
    {
        get
        {
            if (Invalid is { } f) return $"请检查{f.Input.Label}，有效范围为 {f.Range}";
            if (draft != Selected.Parameters) return "草稿尚未应用";
            bool temporary = Selected.Parameters != store.Current.SmoothBrake;
            if (active == null) return temporary ? "下次启用 M 时临时应用草稿" : "下次启用 M 时使用已保存值";
            if (active.Parameters != Selected.Parameters)
                return temporary ? "等待当前动作结束后临时应用草稿" : "已保存，等待当前动作结束后生效";
            if (temporary) return "已临时应用，退出程序后恢复已保存值";
            return "草稿与已保存值一致";
        }
    }

    public SmoothBrakeSettingsViewModel(RuntimeSettingsStore store, SettingsViewModel settings)
    {
        this.store = store;
        this.settings = settings;
        draft = store.Current.SmoothBrake;
        SmoothBrakeField Field(string name, string unit, SettingRange range, double step,
            Func<SmoothBrakeParameters,double> read, Func<SmoothBrakeParameters,double,SmoothBrakeParameters> edit) =>
            new(name, unit, range, step, draft, read, v => { draft = edit(draft,v); Edited(); }, Edited);
        MainFields = [
            Field("最大加速度","计数/秒²",SmoothBrakeParameters.AccelerationRange,10000,
                p=>p.MaxAcceleration,(p,v)=>p with {MaxAcceleration=v}),
            Field("最大速度","计数/秒",SmoothBrakeParameters.VelocityRange,500,
                p=>p.MaxVelocity,(p,v)=>p with {MaxVelocity=v}),
            Field("平滑时间","ms",SmoothBrakeParameters.TauRange,1,
                p=>p.TauMs,(p,v)=>p with {TauMs=v}),
            Field("阻尼比","",SmoothBrakeParameters.DampingRange,.05,
                p=>p.DampingRatio,(p,v)=>p with {DampingRatio=v}),
            Field("制动力度","",SmoothBrakeParameters.BrakeRange,.05,
                p=>p.Brake,(p,v)=>p with {Brake=v})
        ];
        Thresholds = [
            Field("位置停止阈值","计数",SmoothBrakeParameters.PositionRange,.01,
                p=>p.PositionThreshold,(p,v)=>p with {PositionThreshold=v}),
            Field("速度停止阈值","计数/秒",SmoothBrakeParameters.StopVelocityRange,.1,
                p=>p.VelocityThreshold,(p,v)=>p with {VelocityThreshold=v})
        ];
        Fields = [..MainFields, ..Thresholds];
        Refresh();
    }

    private void Edited()
    {
        Notice = "";
        Changed(nameof(HasDraft));
        Changed(nameof(Status));
        Changed(nameof(CanApply));
        Changed(nameof(CanSave));
    }

    private SmoothBrakeConfiguration? observed;
    public void Observe(RuntimeStatsSnapshot snapshot)
    {
        if (local == snapshot.LocalTouchModeEnabled && active == snapshot.ActiveSmooth && observed == snapshot.SelectedSmooth) return;
        local = snapshot.LocalTouchModeEnabled;
        active = snapshot.ActiveSmooth;
        observed = snapshot.SelectedSmooth;
        Refresh();
    }

    public void Refresh()
    {
        foreach (var field in Fields) field.Refresh(CanEdit, store.Current.SmoothBrake, active?.Parameters);
        Changed(nameof(Visible)); Changed(nameof(CanEdit));
        Changed(nameof(RateHint)); Changed(nameof(HasDraft));
        Changed(nameof(Selected250)); Changed(nameof(Selected500));
        Changed(nameof(Status)); Changed(nameof(CanSave)); Changed(nameof(CanApply));
    }

    public void SelectCadence(Cz1Cadence cadence)
    {
        if (!CanEdit) return;
        store.RequestSmoothBrakeCadence(cadence);
        Refresh();
    }

    public void Restore()
    {
        if (!CanEdit) return;
        foreach (var field in Fields) field.Input.Text = field.Recommended;
        Notice = "已将推荐值填入草稿。点击临时应用或保存后生效。";
    }

    public void Apply()
    {
        if (!CanApply) return;
        store.ApplySmoothBrake(draft);
        Notice = "";
        Refresh();
    }

    public async Task SaveAsync()
    {
        if (!CanSave) return;
        Notice = await settings.SaveSmoothBrakeAsync(draft)
            ? "已保存 M 的七项参数。" : "保存失败，原有设置和临时应用值已保留。";
        Refresh();
    }
}
