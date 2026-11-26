using System.Windows;
using System.Windows.Media;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace Rightpad.Receiver;

internal sealed class LeftMoveWindow : CursorOverlayWindow
{
    private readonly StickVisual visual = new();
    public LeftMoveWindow() : base("rightpad · MOVE") { Content = visual; }
    public void Present(LeftMoveView state)
    {
        visual.State = state;
        visual.InvalidateVisual();
        ShowOn(state.Placement.Area);
    }

    internal sealed class StickVisual : FrameworkElement
    {
        private readonly Pen rim = new(Brushes.White, 2);
        private readonly SolidColorBrush disk = new(System.Windows.Media.Color.FromArgb(145, 22, 32, 41));
        public LeftMoveView? State { get; set; }
        protected override void OnRender(DrawingContext dc)
        {
            if (State is not { } s) return;
            var p = s.Placement;
            var a = p.Area;
            var center = new Point(p.CenterX - a.X, p.CenterY - a.Y);
            var offset = new Vector(s.OffsetX, s.OffsetY);
            double radius = 26 * a.Scale;
            if (offset.Length > radius) offset *= radius / offset.Length;
            dc.PushTransform(new ScaleTransform(ActualWidth / a.Width, ActualHeight / a.Height));
            dc.DrawEllipse(disk, rim, center, radius, radius);
            dc.DrawEllipse(Brushes.DeepSkyBlue, rim, center + offset, 6 * a.Scale, 6 * a.Scale);
            dc.Pop();
        }
    }
}
