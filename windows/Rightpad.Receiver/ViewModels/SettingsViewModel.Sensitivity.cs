namespace Rightpad.Receiver;

internal sealed partial class SettingsViewModel
{
    private bool split;
    private NumericField normalPair = null!, gamePair = null!;
    public NumericField GameX { get; private set; } = null!;
    public NumericField GameY { get; private set; } = null!;
    public NumericField NormalDisplay => split ? SensitivityX : normalPair;
    public NumericField GameDisplay => split ? GameX : gamePair;
    public bool SplitAxes => split;
    public string SplitAction => split ? "合并显示" : "分开调横纵";
    private bool AxesEqual => draftSettings.SensitivityX == draftSettings.SensitivityY &&
        draftSettings.GameSensitivityX == draftSettings.GameSensitivityY;
    public bool CanChangeAxes => CanEditSettings && (!split || AxesEqual) && NormalDisplay.IsCompleteValid &&
        GameDisplay.IsCompleteValid && SensitivityY.IsCompleteValid && GameY.IsCompleteValid;
    public bool AutoSwitchSensitivity
    {
        get => draftSettings.AutoSwitchSensitivity;
        set
        {
            if (!CanEditSettings || value == AutoSwitchSensitivity) return;
            UpdateDraft(draftSettings with { AutoSwitchSensitivity = value });
            Changed(nameof(AutoSwitchSensitivity));
        }
    }
    private static string Pair(double x, double y) => x == y ? $"{x:0.0##}" : $"横 {x:0.0##} 纵 {y:0.0##}";
    public string SavedSensitivity => $"已保存  普通 {Pair(committedSettings.SensitivityX, committedSettings.SensitivityY)}" +
        $"　视角 {Pair(committedSettings.GameSensitivityX, committedSettings.GameSensitivityY)}" +
        (committedSettings.AutoSwitchSensitivity ? "　自动切换已开" : "　自动切换已关");

    private void InitializeSensitivity()
    {
        split = !AxesEqual;
        NumericField Field(string label, double initial, Action<double> change) =>
            new(label, "", initial, RuntimeSettings.SensitivityRange, .5, "F1", false, change, Recalculate, 1);
        GameX = Field("横向灵敏度", draftSettings.GameSensitivityX, v => UpdateDraft(draftSettings with { GameSensitivityX = v }));
        GameY = Field("纵向灵敏度", draftSettings.GameSensitivityY, v => UpdateDraft(draftSettings with { GameSensitivityY = v }));
        normalPair = Field("普通鼠标灵敏度", draftSettings.SensitivityX, v =>
        {
            SensitivityX.SyncValue(v);
            SensitivityY.SyncValue(v);
            UpdateDraft(draftSettings with { SensitivityX = v, SensitivityY = v });
        });
        gamePair = Field("游戏视角灵敏度", draftSettings.GameSensitivityX, v =>
        {
            GameX.SyncValue(v);
            GameY.SyncValue(v);
            UpdateDraft(draftSettings with { GameSensitivityX = v, GameSensitivityY = v });
        });
    }
    public void ToggleAxes()
    {
        if (CanChangeAxes) SetSplit(!split);
    }
    private void SetSplit(bool separate)
    {
        split = separate;
        if (!split)
        {
            normalPair.SyncValue(draftSettings.SensitivityX);
            gamePair.SyncValue(draftSettings.GameSensitivityX);
        }
        Changed(nameof(SplitAxes));
        Changed(nameof(SplitAction));
        Changed(nameof(NormalDisplay));
        Changed(nameof(GameDisplay));
        Changed(nameof(CanChangeAxes));
    }
    public void CopyHorizontal(bool game)
    {
        if (!split || !CanEditSettings || !(game ? GameX : SensitivityX).IsCompleteValid) return;
        if (game)
        {
            GameY.SyncValue(draftSettings.GameSensitivityX);
            UpdateDraft(draftSettings with { GameSensitivityY = draftSettings.GameSensitivityX });
        }
        else
        {
            SensitivityY.SyncValue(draftSettings.SensitivityX);
            UpdateDraft(draftSettings with { SensitivityY = draftSettings.SensitivityX });
        }
    }
}
