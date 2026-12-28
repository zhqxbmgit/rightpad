using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class SignalRow : UserControl
{
    public SignalRow() => InitializeComponent();

    internal void SetUp(string name, Action select, Action toggle)
    {
        Label.Text = name;
        AutomationProperties.SetName(Choose, "选择" + name);
        Choose.Click += (_, _) => select();
        Switch.Click += (_, _) => toggle();
    }

    internal void Highlight(bool selected)
    {
        Choose.Tag = selected ? "selected" : null;
        Fill.Background = (Brush)FindResource(selected ? "Amber" : "Muted");
    }

    private bool shortKey;

    internal void ArrangeReadout(bool tight, bool low, bool below, double size, double name, double history, double toggle)
    {
        FontSize = size;
        shortKey = tight || size <= 20;
        RowBox.Margin = new Thickness(0,tight ? 1 : 2,0,tight ? 1 : 2);
        Label.LineHeight = low ? size : size + 3;
        BoundKey.FontSize = tight ? 15 : size - 3;
        BoundKey.LineHeight = low ? BoundKey.FontSize : BoundKey.FontSize + 3;
        NameWidth.Width = new GridLength(name-6);
        HistoryWidth.Width = new GridLength(history-6);
        Switch.Width = toggle - (tight ? 4 : 8);
        Switch.Margin = new Thickness(tight ? 4 : 8,0,0,0);
        State.FontSize = tight ? 16 : size;
        Track.Height = below ? 3 : 10;
        Track.Margin = below ? new Thickness(2,0,4,2) : new Thickness(4,0,74,0);
        Track.VerticalAlignment = below ? VerticalAlignment.Bottom : VerticalAlignment.Center;
    }

    internal void Display(double? value, ActionRule rule, ActionStatus status, RowResult? result, bool old)
    {
        Level.ScaleX = (value ?? 0) / 100;
        Strength.Text = Advice.LiveLevel(value,rule);
        string key = shortKey ? KeyDirectory.RowLabel(rule.Binding) : KeyDirectory.Full(rule.Binding);
        if (BoundKey.Text != key)
        {
            BoundKey.Text = key;
            AutomationProperties.SetName(Choose, $"选择{Label.Text}，{KeyDirectory.Full(rule.Binding)}");
        }
        Verdict.Text = result == null ? "—" : old ? "原参数" : result.Fired ? "已触发" : "未触发";
        Verdict.Foreground = (Brush)FindResource(result == null || old ? "Muted" : result.Fired ? "Mint" : "Miss");
        Badge.Background = result == null ? null : (Brush)FindResource(old ? "Line" : result.Fired ? "PassFill" : "MissFill");
        Peak.Foreground = old ? Verdict.Foreground : Brushes.White;
        Peak.Text = result?.PeakLabel ?? "";
        var hint = $"当前 {Strength.Text}，{Verdict.Text} " +
            (old ? result!.Fired ? "已触发 " : "未触发 " : "") + Peak.Text;
        if (AutomationProperties.GetHelpText(Choose) != hint) AutomationProperties.SetHelpText(Choose,hint);
        Switch.IsEnabled = rule.Binding != null;
        Switch.Tag = rule.Enabled ? "selected" : null;
        string state = status.Contributing ? rule.Mode switch
        {
            TriggerMode.Toggle => "已锁定", TriggerMode.Tap => "单击中", _ => "按住中"
        } : rule.Binding == null ? "未绑定 · 关" : !rule.Enabled ? "○  已关闭" : "●  已启用";
        if (State.Text == state) return;
        State.Text = state;
        AutomationProperties.SetName(Switch, Label.Text + "开关，" + state.TrimStart('○','●',' '));
    }
}
