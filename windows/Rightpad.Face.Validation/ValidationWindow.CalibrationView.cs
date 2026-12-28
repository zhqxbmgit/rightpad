using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private void DrawCalibration() => DrawCalibrationPage(false);

    private void DrawCalibrationPage(bool progressOnly)
    {
        if (closed || review != ReviewKind.None) return;
        bool small = Surface.ActualHeight < 640;
        var samples = example?.Samples;
        bool natural = subject == null;
        string title = SubjectName + "校准";
        string badge = calibration switch
        {
            CalibrationStep.Inspect => "已保存的示例数据",
            CalibrationStep.Confirm => "等待确认",
            CalibrationStep.Sampling => "自动采样",
            CalibrationStep.Writing => "正在保存",
            CalibrationStep.Failed => "保存失败",
            CalibrationStep.Saved => "已保存",
            CalibrationStep.Invalid => "未保存",
            CalibrationStep.Details => "详细数据",
            _ => natural ? $"有效部位 {samples!.Count} / 5" : "3 / 3 次有效采样"
        };
        if (!progressOnly)
        {
            Layout(DrawCalibration, Auto, Star, Auto, Auto);
            RefreshSaveBar();
            var heading = Caption(title, true);
            heading.HorizontalAlignment = HorizontalAlignment.Left;
            heading.FontSize = small ? 19 : FontSize + 3;
            heading.Margin = new Thickness(10, small ? 3 : 14, 0, small ? 4 : 14);
            Put(0, Line((heading, 1.4), (Caption(badge), 1)));
        }
        string note = "模拟保持暂停，手动恢复后需先放松。";
        var back = Command("CancelCalibration","取消", LeaveCalibration);
        UIElement controls = back;
        var content = new UniformGrid { Columns = 1 };
        void Message(string text, bool accent = false)
        {
            var line = Caption(text, accent);
            line.FontSize = accent ? small ? 23 : FontSize + 6 : small ? 17 : FontSize;
            content.Children.Add(line);
        }

        switch (calibration)
        {
            case CalibrationStep.Confirm:
                Message("请先确认示例目标", true);
                Message("校准将自动播放虚构信号。你无需做表情。");
                confirmTarget = Command("ConfirmTarget", "确认示例目标", ConfirmForCalibration, displayed.HasValue, true);
                confirmTarget.PreviewMouseLeftButtonDown += LatchCandidate;
                controls = Line((confirmTarget, 2), (back, 1));
                note = "开始采样后暂停模拟并松开全部模拟键。";
                break;
            case CalibrationStep.Inspect:
                NaturalTable(content, false, true);
                note = "仅使用当前条件下有效的自然基准。";
                back.Content = "返回校准首页";
                break;
            case CalibrationStep.Sampling:
                if (natural)
                {
                    NaturalTable(content, true, false);
                    note = "自动判断稳定性。已采集的部位会保留。";
                }
                else
                {
                    Message($"已完成 {samples!.Count} / 3 次", true);
                    var progress = new UniformGrid { Rows = 1 };
                    for (int i = 1; i <= 3; i++)
                    {
                        var text = Caption(i <= samples.Count ? $"✓  第 {i} 次" : $"第 {i} 次", i <= samples.Count);
                        progress.Children.Add(new Border { Background = (Brush)FindResource(
                            i <= samples.Count ? "Tint" : "BackgroundRow"), Margin = new Thickness(4),
                            CornerRadius = new CornerRadius(6), Child = text });
                    }
                    content.Children.Add(progress);
                    Message(samples.Repeating ? $"本次信号不足，保留 {samples.Count} 次，正在自动补采。" : "示例会自动完成动作和放松。");
                    note = "只计有效采样。无需做表情或配合倒计时。";
                }
                back.Content = "取消校准";
                break;
            case CalibrationStep.Result:
                if (natural)
                {
                    NaturalTable(content, false, false);
                    note = samples!.Count == 5 ? "只保存本次自然基准，保留各动作幅度。" :
                        "部分成功。只保存有效部位，其余保持原样。";
                }
                else
                {
                    Message("校准成功，等待保存", true);
                    Message($"示例中可区分自然状态与{SubjectName}。");
                    content.Children.Add(Command("SampleDetails","查看详细数据  ›", () =>
                    {
                        calibration = CalibrationStep.Details;
                        DrawCalibration();
                    }));
                    note = "只更新本项校准，灵敏度不变。保存后仍暂停。";
                }
                controls = Line((Command("AcceptCalibration", natural ? "保存有效结果" : "确认并保存本项",
                        SaveCalibration, true, true), 1.6),
                    (Command("Resample",natural ? "重新采集" : "重新采样", StartSampling), 1.2), (back, 1));
                break;
            case CalibrationStep.Details:
                SampleTable(content, samples!);
                note = "只保存舒适幅度，不保存逐次明细，不改变阈值。";
                controls = Command("BackToResult","返回简明结果", BackToCalibrationResult);
                break;
            case CalibrationStep.Writing:
                Message("正在保存本项校准", true);
                note = "普通设置不随校准保存。";
                back.Content = "取消校准";
                break;
            case CalibrationStep.Failed:
                Message("校准结果未保存", true);
                Message(calibrationError + "，原有校准已保留。");
                Message("本次结果仍在，无需重新采样。");
                controls = Line((Command("RetryCalibration","重试保存", SaveCalibration,
                    workspace.LoadProblem == null, true), 1.5),
                    (Command("BackToResult","返回", BackToCalibrationResult), 1), (back, 1));
                break;
            case CalibrationStep.Invalid:
                Message("本次校准未完成", true);
                Message(calibrationError!);
                note = "本次数据不会写入已保存的校准。";
                back.Content = "返回校准首页";
                break;
            case CalibrationStep.Saved:
                Message(SubjectName + "校准已保存", true);
                Message("仅本次验证进程有效。绑定和灵敏度保持不变。");
                Message("可继续校准其他项目，或手动恢复模拟。");
                back.Content = "返回校准首页";
                break;
        }
        if (progressOnly)
        {
            // Keep the same cancel button under the pointer during automatic updates.
            for (int i = DetailArea.Children.Count - 1; i >= 0; i--)
                if (Grid.GetRow(DetailArea.Children[i]) == 1) DetailArea.Children.RemoveAt(i);
            Put(1, content);
            return;
        }
        Put(1, content);
        var hint = Caption(note);
        hint.FontSize = small ? 16 : 18;
        hint.Margin = new Thickness(4, small ? 3 : 12, 4, small ? 3 : 12);
        hint.Foreground = (Brush)FindResource("Muted");
        Put(2, hint);
        Put(3, controls);
    }

    private void BackToCalibrationResult()
    {
        calibration = CalibrationStep.Result;
        DrawCalibration();
    }

    private void NaturalTable(Panel panel, bool collecting, bool inspect)
    {
        var saved = workspace.Confirmed.Natural;
        for (int i = 0; i < 5; i++)
        {
            var part = (FaceAction)i;
            var previous = saved?[part];
            var value = example?.Samples.Rest(part);
            var state = saved?.State(part, workspace.Basis) ?? CalibrationState.Missing;
            string old = previous == null ? "无原值" : StateLabel(state);
            string status = inspect ? old : value.HasValue ? "信号稳定" : collecting ? "继续观察" : "数据不足";
            string result = inspect ? previous == null ? "—" : $"{previous.Value}%" :
                value.HasValue ? collecting ? "已采集" : $"更新为 {value}%" :
                collecting ? "等待稳定信号" : previous == null ? "仍无数据" : "保留原值";
            var line = Line((Caption(Names[i]), 1), (Caption(status), 1), (Caption(result, value.HasValue), 1.15));
            panel.Children.Add(new Border { Background = i % 2 == 0 ? (Brush)FindResource("BackgroundRow") : null,
                CornerRadius = new CornerRadius(4), Child = line });
        }
    }

    private void SampleTable(Panel panel, CalibrationSamples samples)
    {
        string[] labels = ["自然状态", "第一次", "第二次", "第三次"];
        panel.Children.Add(Line((Caption("校准前信号"), 1), (Caption(SubjectName, true), 1),
            (Caption(Names[(int)samples.Companion] + "伴随"), 1.25)));
        for (int i = 0; i < 4; i++)
        {
            var values = samples.Readings[i];
            string Percent(FaceAction part) => values[part] is double n ? $"{n:0}%" : "—";
            panel.Children.Add(Line((Caption(labels[i]), 1), (Caption(Percent(subject!.Value), true), 1),
                (Caption(Percent(samples.Companion)), 1.25)));
        }
        panel.Children.Add(Caption($"三次相差 {samples.Spread} 个百分点。舒适幅度 {samples.Comfort}% 对应个人强度 100%。", true));
    }
}
