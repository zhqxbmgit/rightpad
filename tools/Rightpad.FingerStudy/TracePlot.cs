using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Rightpad.FingerStudy;

public sealed class TracePlot : FrameworkElement
{
    private static readonly Brush Blue = Ink(0x83C7FF), Orange = Ink(0xFFC67D), Green = Ink(0x7FE6C8);
    private static readonly Brush Label = Ink(0xB2C3CF), Grid = Ink(0x394C5A), Base = Ink(0x101D27);
    private static readonly Typeface Font = new("Microsoft YaHei UI");
    private Analysis? data;

    private static SolidColorBrush Ink(int rgb)
    {
        var result = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        result.Freeze();
        return result;
    }

    internal void Show(Analysis? value)
    {
        data = value;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (data is not { } a || ActualWidth < 160 || ActualHeight < 140) return;
        double w = ActualWidth, h = ActualHeight, split = w * .55;
        var dots = a.Points;
        double minX = dots.Min(p => p.Position.X), maxX = dots.Max(p => p.Position.X);
        double minY = dots.Min(p => p.Position.Y), maxY = dots.Max(p => p.Position.Y);
        var axes = new Pen(Grid, 1);
        var pens = new[] { new Pen(Blue, 2.2), new Pen(Orange, 2.2), new Pen(Green, 2.2) };
        void Text(string s, double x, double y, Brush color, double size = 14, bool right = false)
        {
            var text = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font,
                size, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point(right ? x - text.Width : x, y));
        }

        dc.DrawRoundedRectangle(Base, null, new Rect(0, 0, split - 6, h), 12, 12);
        dc.DrawRoundedRectangle(Base, null, new Rect(split + 6, 0, w - split - 6, h), 12, 12);
        Text("手指轨迹   ·   等比例", 15, 10, Brushes.White, 16);
        Text("○ 落指   ● 末点", split - 21, 12, Label, right: true);
        Text("上下位移随时间的变化", split + 21, 10, Brushes.White, 16);

        // Preserve portrait directions and the same scale on both spatial axes.
        var area = new Rect(26, 58, split - 57, h - 106);
        double scale = Math.Min(area.Width / Math.Max(1, maxX - minX), area.Height / Math.Max(1, maxY - minY));
        Point Map(Offset p) => new(area.Left + area.Width * .5 + (p.X - (minX + maxX) * .5) * scale,
                                   area.Top + area.Height * .5 - (p.Y - (minY + maxY) * .5) * scale);
        Point zero = Map(default);
        dc.DrawLine(axes, new(15, zero.Y), new(split - 21, zero.Y));
        dc.DrawLine(axes, new(zero.X, 44), new(zero.X, h - 37));
        for (int i = 1; i < dots.Length; i++)
            dc.DrawLine(pens[(int)dots[i].Phase], Map(dots[i - 1].Position), Map(dots[i].Position));
        dc.DrawEllipse(null, new Pen(Brushes.White, 2), zero, 7, 7);
        dc.DrawEllipse(Brushes.White, null, Map(dots[^1].Position), 3.5, 3.5);
        double unit = Math.Pow(10, Math.Floor(Math.Log10(98 / scale)));
        if (unit * scale < 20) unit *= 5;
        else if (unit * scale < 40) unit *= 2;
        dc.DrawLine(new Pen(Label, 2), new(17, h - 18), new(17 + unit * scale, h - 18));
        Text($"{unit:0.##} px", 27 + unit * scale, h - 29, Label);
        Text("右为正  /  上为正", split - 21, h - 29, Label, right: true);

        double top = Math.Max(.5, maxY * 1.08), bottom = Math.Min(-.5, minY * 1.08);
        double left = split + 24, right = w - 18;
        double X(double t) => left + t / a.Trial.Cues.LiftMs * (right - left);
        double Y(double y) => 62 + (top - y) / (top - bottom) * (h - 112);
        dc.DrawRectangle(Ink(0x2F3436), null, new Rect(X(a.StartMs), Y(top), X(a.EndMs) - X(a.StartMs), Y(bottom) - Y(top)));
        Text($"上  +{top:0.0} px", left, 38, Label);
        Text($"下  {bottom:0.0} px", left, h - 40, Label);
        Text($"{a.Trial.Cues.LiftMs / 1000:0.0} 秒", right, h - 40, Label, right: true);
        dc.DrawLine(axes, new(left, Y(0)), new(right, Y(0)));
        dc.DrawLine(axes, new(left, Y(top)), new(left, Y(bottom)));

        // The time plot holds the last known value across silence. Split at
        // cue boundaries even if no new position arrived at that instant.
        var cues = a.Trial.Cues;
        double[] marks = [0, cues.HoldMs, cues.AdjustMs ?? cues.LiftMs, cues.LiftMs];
        int index = 0;
        double lastY = 0;
        for (int phase = 0; phase < 3; phase++)
        {
            if (marks[phase] == marks[phase + 1]) continue;
            double time = marks[phase];
            var pen = pens[phase];
            dc.DrawLine(axes, new(X(time), Y(top)), new(X(time), Y(bottom)));
            while (index < dots.Length && dots[index].Ms < marks[phase + 1])
            {
                var p = dots[index++];
                dc.DrawLine(pen, new(X(time), Y(lastY)), new(X(p.Ms), Y(lastY)));
                dc.DrawLine(pen, new(X(p.Ms), Y(lastY)), new(X(p.Ms), Y(p.Position.Y)));
                time = p.Ms;
                lastY = p.Position.Y;
            }
            dc.DrawLine(pen, new(X(time), Y(lastY)), new(X(marks[phase + 1]), Y(lastY)));
        }
    }
}
