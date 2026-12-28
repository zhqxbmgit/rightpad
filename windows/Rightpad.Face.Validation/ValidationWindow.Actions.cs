using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private static string[] Names => TrialChange.Actions;
    private FaceAction selected;
    private bool joint, compact, expanded;
    private FaceAction? Only => joint ? null : selected;
    private string ActionTitleText => Names[(int)selected];
    internal TrialSettings Trial => workspace.Draft;
    private ActionRule Rule => Trial.Plan[selected];
    private ActionRule SavedRule => workspace.Saved.Plan[selected];
    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    private static void Mark(Button button, bool on) => button.Tag = on ? "selected" : null;

    private static void MarkChoice(Button button, bool on)
    {
        Mark(button, on);
        const string check = "✓  ";
        var text = (string)button.Content;
        if (text.StartsWith(check, StringComparison.Ordinal)) text = text[check.Length..];
        button.Content = on ? check + text : text;
        AutomationProperties.SetName(button, on ? text + "，已选中" : text);
    }

    private void SelectAction(FaceAction action)
    {
        bool directory = detailPage == DirectoryPage;
        if (action != selected)
        {
            if (!joint && !workspace.SetScope(action)) return;
            selected = action;
        }
        SelectPage(ActionsTab);
        if (directory) DirectoryPage();
        Refresh();
    }

    private void ToggleAction(FaceAction action)
    {
        var rule = Trial.Plan[action];
        if (rule.Binding != null && workspace.Edit(Trial.WithRule(action, rule with { Enabled = !rule.Enabled })))
        {
            CloseDetail();
            Updated();
        }
    }

    private void ScopeClicked(object sender, RoutedEventArgs e)
    {
        bool next = sender == Joint;
        if (joint == next || !workspace.SetScope(next ? null : selected)) return;
        joint = next;
        Updated();
    }

    private void ModeClicked(object sender, RoutedEventArgs e) =>
        ChangeRule(Rule with { Mode = sender == ToggleButton ? TriggerMode.Toggle :
            sender == TapButton ? TriggerMode.Tap : TriggerMode.Hold });

    private void SensitivityClicked(object sender, RoutedEventArgs e) =>
        ChangeRule(sender == ResetSensitivity ? Rule with { Trigger = SavedRule.Trigger, Release = SavedRule.Release }
                                            : Rule.AdjustSensitivity(sender == Easier));

    private void ChangeRule(ActionRule next)
    {
        if (workspace.Edit(Trial.WithRule(selected, next))) Updated();
    }

    private void Updated()
    {
        RefreshEditor();
        Refresh();
    }

    private void DiscardClicked(object sender, RoutedEventArgs e)
    {
        DiscardTrial();
    }

    private void HighlightPart(FaceAction part)
    {
        Brush Part(bool current) => (Brush)FindResource(current ? "Amber" : "Muted");
        EyeOpen.Stroke = EyeClosed.Stroke = Part(part == FaceAction.LeftEye);
        OtherOpen.Stroke = OtherClosed.Stroke = Part(part == FaceAction.RightEye);
        BrowShape.Stroke = Part(part == FaceAction.Brows);
        JawShape.Stroke = Part(part is FaceAction.JawLeft or FaceAction.JawRight);
        for (int i = 0; i < rows.Length; i++) rows[i].Highlight((FaceAction)i == part);
    }

    private void RefreshEditor()
    {
        if (playback != null && playback.Interval != ExampleInterval) playback.Interval = ExampleInterval;
        var rule = Rule;
        var saved = SavedRule;
        HighlightPart(calibration == CalibrationStep.None ? selected : subject ?? selected);
        MarkChoice(Single, !joint);
        MarkChoice(Joint, joint);
        MarkChoice(HoldButton, rule.Mode == TriggerMode.Hold);
        MarkChoice(ToggleButton, rule.Mode == TriggerMode.Toggle);
        MarkChoice(TapButton, rule.Mode == TriggerMode.Tap);
        ActionName.Text = ActionTitleText;
        ActionInfo.Text = rule.Enabled ? "已启用" : "未启用";
        BindingLabel.Text = compact ? ActionTitleText : "模拟绑定";
        bool changed = rule.Binding != saved.Binding;
        var label = rule.Binding == null ? "选择按键" : KeyDirectory.Full(rule.Binding);
        BindingValue.Text = (changed ? "试用  " : "") + label + "  ›";
        AutomationProperties.SetName(BindingButton, ActionTitleText + "模拟绑定，" + BindingValue.Text.TrimEnd('›',' '));
        if (changed) ActionInfo.Text = "已保存  " + KeyDirectory.Full(saved.Binding);
        BindingValue.Foreground = (Brush)FindResource(changed ? "Amber" : "Muted");
        Thresholds.Text = $"触发 {rule.Trigger}%    释放 {rule.Release}%";
        if (Surface.ActualWidth >= 1260 && rule.Trigger == saved.Trigger && rule.Release == saved.Release)
            Thresholds.Text += $"     触发延时 {rule.DelayMs} 毫秒";
        Easier.IsEnabled = rule.Release > 0;
        Harder.IsEnabled = rule.Trigger < 100;
        ResetSensitivity.IsEnabled = rule.Trigger != saved.Trigger || rule.Release != saved.Release;
        if (ResetSensitivity.IsEnabled)
            Thresholds.Text += $"    已保存 {saved.Trigger}% / {saved.Release}%";
        RefreshSaveBar();
    }
}
