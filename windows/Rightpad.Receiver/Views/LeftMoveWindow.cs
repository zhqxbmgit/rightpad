using System.Windows;
using System.Windows.Media;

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
        public LeftMoveView? State { get; set; }
        protected override void OnRender(DrawingContext dc)
        {
            if (State is not { } s) return;
            var p = s.Placement;
            var a = p.Area;
            double sx = ActualWidth / a.Width, sy = ActualHeight / a.Height;
            double unit = LeftMoveArtwork.RadiusDip * a.Scale / LeftMoveArtwork.DesignRadius;
            dc.PushTransform(new MatrixTransform(unit * sx, 0, 0, unit * sy,
                (p.CenterX - a.X) * sx, (p.CenterY - a.Y) * sy));
            LeftMoveArtwork.Draw(dc, s);
            dc.Pop();
        }
    }
}
