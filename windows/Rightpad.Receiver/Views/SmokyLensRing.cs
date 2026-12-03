using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace Rightpad.Receiver;

// The 226-unit disk is centered on the opening anchor. The six glass panes
// share one light source, while the lamp follows the selected direction.
internal sealed class SmokyLensRing
{
    private const double DesignDiameter = 226;
    private const double LabelScale = .78;
    private static readonly Geometry Pane = RoundedSector(55, 108, .503, 6);
    private static readonly Geometry InnerArc = Arc(57.5, -.42, .42);
    private static readonly Geometry OuterGlint = Arc(106.2, -.39, -.10);
    private static readonly Geometry Diamond = Geometry.Parse("M0,-61 L5,-55 0,-47 -5,-55 Z");
    private static readonly Brush Smoke = Gradient(new(-92, -102), new(77, 113),
        (0, "#AE384E5D"), (.40, "#AD1D303D"), (.72, "#B51C2D38"), (1, "#BB182833"));
    private static readonly Brush Polish = Gradient(new(-128, -112), new(100, 109),
        (0, "#00FFFFFF"), (.22, "#00FFFFFF"), (.29, "#0CEFFDFF"), (.305, "#05E7FAFF"), (.40, "#00FFFFFF"), (1, "#00FFFFFF"));
    // The Blender bake includes the luminous glass, its housing and the light touching its edges.
    // Its transparent margin is registered to the same twelve-o'clock arc as the geometry.
    private static readonly Rect NeonBounds = new(-72, -132, 144, 72);
    private static readonly BitmapSource Neon = BitmapFrame.Create(
        new Uri("pack://application:,,,/Rightpad.Receiver;component/Resources/LeftRingNeon.png"),
        BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    private static readonly Brush Orange = Solid("#FF7300");
    private static readonly Brush Ink = Solid("#EFF2F3");
    private static readonly Brush MutedInk = Solid("#ADBDC7");
    private static readonly Pen Outline = Stroke("#0E1721", 2.8);
    private static readonly Pen Rim = Stroke("#A1ADBDC7", .9);
    private static readonly Pen InnerRim = Stroke("#54ADBDC7", 1.15);
    private static readonly Pen Glint = Stroke("#BDEFF2F3", 1.5);
    private static readonly Pen LetterEdge = Stroke("#A6232E37", .78);
    private static readonly Pen DiamondEdge = Stroke("#271808", 1.7);
    private static readonly FontFamily Family = new("Segoe UI Variable Display, Microsoft YaHei UI, Segoe UI");
    private static readonly Typeface NormalFace = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface ActiveFace = new(Family, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Drawing[,] Sectors = BuildSectors();

    // Each visual retains the normal and selected lettering for its current bindings and DPI.
    private readonly Drawing?[,] labels = new Drawing?[6, 2];
    private ModeMenuSlots? labelSlots;
    private double labelDpi;

    public void Draw(DrawingContext dc, ModeMenuSnapshot state, double pixelsPerDip)
    {
        var slots = state.Configuration.Slots;
        if (slots != labelSlots || pixelsPerDip != labelDpi)
        {
            Array.Clear(labels);
            labelSlots = slots;
            labelDpi = pixelsPerDip;
        }
        var placement = state.Placement;
        double scale = placement.Diameter / DesignDiameter;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, placement.CenterX, placement.CenterY));
        int selected = state.Pressed >= 0 ? state.Pressed : state.Hovered;
        for (int i = 0; i < 6; i++)
            if (i != selected) dc.DrawDrawing(Sectors[i, 0]);
        // Paint the selected rim above the neighbouring panes in every direction.
        if ((uint)selected < 6) dc.DrawDrawing(Sectors[selected, 1]);
        for (int i = 0; i < 6; i++)
        {
            int active = i == selected ? 1 : 0;
            var label = labels[i, active] ??= BuildLabel(slots[i], i, active != 0, pixelsPerDip);
            dc.DrawDrawing(label);
        }
        dc.Pop();
    }

    private static Drawing BuildLabel(ModeMenuAction action, int slot, bool active, double pixelsPerDip)
    {
        double width = slot is 0 or 3 ? 65 : 50;
        string name = action.Selected?.LeftRingName ?? "—";
        double nominal = name == "Space" ? 17 : active ? 24 : 20;
        FormattedText Shape(string value) => new(value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            active ? ActiveFace : NormalFace, nominal, action.Kind == ModeBindingKind.Unbound ? MutedInk : Ink, pixelsPerDip);
        var text = Shape(name);
        double FitWidth() => nominal * Math.Min(1, (width - 1) / text.WidthIncludingTrailingWhitespace);
        double size = FitWidth();
        if (size < 14)
        {
            // Keep the stick action 按下 together and single Latin keys on one line.
            int split = name.EndsWith("按下", StringComparison.Ordinal) ? name.Length - 2 : name.IndexOf(' ');
            if (split > 0)
            {
                text = Shape(name[..split] + "\n" + name[split..].TrimStart());
                size = Math.Min(14.5, FitWidth());
            }
        }
        // Scale after fitting so width-limited keys get the same reduction as short keys.
        size *= LabelScale;
        text.SetFontSize(size);
        text.LineHeight = 1.2 * size;
        text.MaxTextWidth = width;
        text.TextAlignment = TextAlignment.Center;
        var center = Polar(80, slot * Math.PI / 3);
        var origin = new Point(center.X - width / 2, center.Y + .6 - text.Height / 2);
        var label = new DrawingGroup();
        using (var dc = label.Open())
        {
            dc.DrawGeometry(null, LetterEdge, text.BuildGeometry(origin));
            dc.DrawText(text, origin);
        }
        label.Freeze();
        return label;
    }

    private static Drawing[,] BuildSectors()
    {
        var sectors = new Drawing[6, 2];
        for (int i = 0; i < 6; i++)
        {
            var rotation = new RotateTransform(i * 60);
            var pane = Pane.Clone();
            pane.Transform = rotation;
            for (int active = 0; active < 2; active++)
            {
                var sector = new DrawingGroup();
                using (var dc = sector.Open())
                {
                    dc.DrawGeometry(null, Outline, pane);
                    dc.DrawGeometry(Smoke, null, pane);
                    dc.DrawGeometry(Polish, null, pane);
                    dc.DrawGeometry(null, Rim, pane);
                    dc.PushTransform(rotation);
                    dc.DrawGeometry(null, InnerRim, InnerArc);
                    if (active != 0)
                    {
                        dc.DrawImage(Neon, NeonBounds);
                        dc.DrawGeometry(Orange, DiamondEdge, Diamond);
                    }
                    else dc.DrawGeometry(null, Glint, OuterGlint);
                    dc.Pop();
                }
                RenderOptions.SetBitmapScalingMode(sector, BitmapScalingMode.HighQuality);
                sector.Freeze();
                sectors[i, active] = sector;
            }
        }
        return sectors;
    }

    // Angles are clockwise from twelve o'clock, as in MenuPlacement.Select.
    private static Point Polar(double radius, double angle) => new(radius * Math.Sin(angle), -radius * Math.Cos(angle));

    private static Geometry RoundedSector(double inner, double outer, double halfAngle, double corner)
    {
        double outerEnd = halfAngle - corner / outer, innerEnd = halfAngle - corner / inner;
        var path = new StreamGeometry();
        using var g = path.Open();
        g.BeginFigure(Polar(outer, -outerEnd), true, true);
        g.ArcTo(Polar(outer, outerEnd), new(outer, outer), 0, false, SweepDirection.Clockwise, true, false);
        g.QuadraticBezierTo(Polar(outer, halfAngle), Polar(outer - corner, halfAngle), true, false);
        g.LineTo(Polar(inner + corner, halfAngle), true, false);
        g.QuadraticBezierTo(Polar(inner, halfAngle), Polar(inner, innerEnd), true, false);
        g.ArcTo(Polar(inner, -innerEnd), new(inner, inner), 0, false, SweepDirection.Counterclockwise, true, false);
        g.QuadraticBezierTo(Polar(inner, -halfAngle), Polar(inner + corner, -halfAngle), true, false);
        g.LineTo(Polar(outer - corner, -halfAngle), true, false);
        g.QuadraticBezierTo(Polar(outer, -halfAngle), Polar(outer, -outerEnd), true, false);
        return path;
    }

    private static Geometry Arc(double radius, double from, double to)
    {
        var path = new StreamGeometry();
        using var g = path.Open();
        g.BeginFigure(Polar(radius, from), false, false);
        g.ArcTo(Polar(radius, to), new(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
        return path;
    }

    private static SolidColorBrush Solid(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static Pen Stroke(string hex, double width)
    {
        var pen = new Pen(Solid(hex), width)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    private static LinearGradientBrush Gradient(Point start, Point end, params (double Offset, string Hex)[] stops)
    {
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = start, EndPoint = end };
        foreach (var (offset, hex) in stops) brush.GradientStops.Add(new((Color)ColorConverter.ConvertFromString(hex), offset));
        return brush;
    }
}
