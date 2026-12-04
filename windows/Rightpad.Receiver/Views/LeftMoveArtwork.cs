using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace Rightpad.Receiver;

// The three approved Canvas drawings use a common 42-unit design grid.
// The overlay scales that grid uniformly to the daily 26 DIP ring.
internal static class LeftMoveArtwork
{
    internal const double RadiusDip = 26;
    internal const double DesignRadius = 42;
    private const double PointerScale = 2.5;
    private const double Degree = Math.PI / 180;
    private const double SectorHalfSpan = (45 - 5.5) * Degree / 2;
    private static readonly Color Orange = Color.FromRgb(255, 115, 0);
    private static readonly Color Hot = Color.FromRgb(255, 224, 138);
    private static readonly Color Cone = Color.FromRgb(255, 130, 22);
    private static readonly SolidColorBrush pointerFill = Ink(Orange);
    private static readonly Pen diamondBorder = Stroke(26, 15, 7, .95, 2.2);
    private static readonly Pen triangleBorder = Stroke(12, 16, 22, .94, 2);
    private static readonly Pen bladeBorder = Stroke(10, 14, 22, .94, 2.2);
    private static readonly Pen smokyAccent = Stroke(Orange, .96, 3.5, true);
    private static readonly Pen smokyCrest = Stroke(Hot, .90, 1.35, true);
    private static readonly Pen echoBorder = Stroke(10, 15, 22, .78, 3.2, true);
    private static readonly Pen echoLight = Stroke(128, 228, 255, .90, 1.5, true);
    private static readonly Pen sectorBorder = Stroke(10, 16, 24, .92, 8.6);
    private static readonly DrawingGroup smokyRing = Record(DrawSmokyRing);
    private static readonly DrawingGroup helmRing = Record(DrawHelmRing);
    private static readonly DrawingGroup unlitSector = Record(dc =>
    {
        Arc(dc, sectorBorder, 38.9, -SectorHalfSpan, SectorHalfSpan);
        Arc(dc, Stroke(34, 49, 62, .58, 6.2), 38.9, -SectorHalfSpan, SectorHalfSpan);
        Arc(dc, Stroke(190, 208, 222, .55, .75), 41.2, -SectorHalfSpan + .02, SectorHalfSpan - .02);
    });
    private static readonly RotateTransform[] sectorRotations = Enumerable.Range(0, 8)
        .Select(i => Frozen(new RotateTransform(i * 45))).ToArray();
    private static readonly DrawingGroup compassRing = Record(dc =>
    {
        foreach (var rotation in sectorRotations)
        {
            dc.PushTransform(rotation);
            dc.DrawDrawing(unlitSector);
            dc.Pop();
        }
    });

    public static void Draw(DrawingContext dc, LeftMoveView state)
    {
        double x = state.OffsetX, y = state.OffsetY;
        double distance = Math.Sqrt(x * x + y * y);
        var style = state.Contact.Appearance;
        if (distance <= LeftMoveView.NeutralDistance)
        {
            dc.DrawDrawing(style switch {
                LeftMoveAppearance.SectorCompass => compassRing,
                LeftMoveAppearance.AuroraHelm => helmRing,
                _ => smokyRing
            });
            return;
        }

        bool wasd = state.Contact.OutputMode == LeftMoveOutputMode.KeyboardWasd;
        double magnitude = Math.Min(1, distance / (RadiusDip * state.Placement.Area.Scale));
        if (wasd)
        {
            var direction = ModeSession.MoveKeyboardDirection(LeftMove.StickDirection(x, y, distance));
            x = direction.X;
            y = -direction.Y;
            magnitude = 1;
        }
        double angle = Math.Atan2(y, x);
        var rotation = Frozen(new RotateTransform(angle / Degree));
        switch (style)
        {
            case LeftMoveAppearance.SectorCompass:
                DrawCompass(dc, angle, magnitude, wasd);
                dc.PushTransform(rotation);
                double baseRadius = DesignRadius + 1.6 + 1.5 * magnitude;
                Polygon(dc, triangleBorder, pointerFill,
                    [new(baseRadius + 6.8 * PointerScale, 0), new(baseRadius, 4.4 * PointerScale), new(baseRadius, -4.4 * PointerScale)]);
                dc.Pop();
                break;
            case LeftMoveAppearance.AuroraHelm:
                dc.DrawDrawing(helmRing);
                dc.PushTransform(rotation);
                DrawHelmBlade(dc, magnitude);
                dc.Pop();
                break;
            default:
                dc.PushTransform(rotation);
                DrawCone(dc, magnitude);
                dc.Pop();
                dc.DrawDrawing(smokyRing);
                dc.PushTransform(rotation);
                DrawDiamond(dc, magnitude);
                dc.Pop();
                break;
        }
    }

    private static void DrawSmokyRing(DrawingContext dc)
    {
        Circle(dc, Stroke(24, 38, 50, .52, 5.4), 39.3);
        Circle(dc, Stroke(12, 19, 28, .90, 1.9), 42);
        Circle(dc, Stroke(188, 206, 220, .68, .85), 41.1);
        Circle(dc, Stroke(12, 19, 28, .78, 1.4), 36.6);
        Circle(dc, Stroke(188, 206, 220, .48, .75), 37.3);
        Arc(dc, Stroke(235, 246, 255, .62, 1.2, true), 39.9, 1.09 * Math.PI, 1.38 * Math.PI);
        var tick = Stroke(215, 228, 238, .68, .95, true);
        for (int i = 0; i < 4; i++)
            dc.DrawLine(tick, Polar(37.5, i * Math.PI / 2), Polar(40.7, i * Math.PI / 2));
        Dot(dc, 2.3, 10, 15, 22, .82);
        Dot(dc, 1.3, 225, 236, 246, .88);
    }

    private static void DrawCone(DrawingContext dc, double magnitude)
    {
        double radius = 36.6 * (.32 + .68 * magnitude);
        const double half = .50;
        var cone = new StreamGeometry();
        using (var path = cone.Open())
        {
            path.BeginFigure(new(), true, true);
            path.LineTo(Polar(radius, -half), true, false);
            ArcTo(path, radius, half);
        }
        var fill = Gradient(0, radius, Alpha(Cone, .06), Alpha(Cone, .44 * (.55 + .45 * magnitude)));
        dc.DrawGeometry(fill, null, Frozen(cone));
        var edge = Stroke(Hot, .45 * magnitude, .85);
        dc.DrawLine(edge, new(), Polar(radius, -half));
        dc.DrawLine(edge, new(), Polar(radius, half));
    }

    private static void DrawDiamond(DrawingContext dc, double magnitude)
    {
        double half = .34 + .20 * magnitude;
        Arc(dc, smokyAccent, 39.3, -half, half);
        Arc(dc, smokyCrest, 39.3, -half * .65, half * .65);
        double back = DesignRadius - (3.8 - 1.4 * magnitude);
        double middle = back + 5.2 * PointerScale;
        Polygon(dc, diamondBorder, pointerFill,
            [new(middle + 6.4 * PointerScale, 0), new(middle, 4 * PointerScale), new(back, 0), new(middle, -4 * PointerScale)]);
    }

    private static void DrawCompass(DrawingContext dc, double angle, double magnitude, bool wasd)
    {
        for (int i = 0; i < sectorRotations.Length; i++)
        {
            double offset = i * Math.PI / 4 - angle;
            double difference = Math.Abs(Math.Atan2(Math.Sin(offset), Math.Cos(offset)));
            double weight = wasd ? (difference < .25 ? 1 : 0)
                : Math.Pow(Math.Max(0, 1 - difference / (Math.PI * .34)), 1.35) * (.45 + .55 * magnitude);
            dc.PushTransform(sectorRotations[i]);
            if (weight <= .05) dc.DrawDrawing(unlitSector);
            else
            {
                Arc(dc, sectorBorder, 38.9, -SectorHalfSpan, SectorHalfSpan);
                var color = Color.FromRgb(Mix(34, Orange.R, weight), Mix(49, Orange.G, weight), Mix(62, Orange.B, weight));
                Arc(dc, Stroke(color, .65 + .35 * weight, 6.2), 38.9, -SectorHalfSpan, SectorHalfSpan);
                Arc(dc, Stroke(Hot, .85 * weight, 1.45), 40.7, -SectorHalfSpan + .04, SectorHalfSpan - .04);
            }
            dc.Pop();
        }
    }

    private static void DrawHelmRing(DrawingContext dc)
    {
        Circle(dc, Stroke(10, 16, 24, .78, 3.2), DesignRadius);
        Circle(dc, Stroke(208, 226, 242, .65, 1.25), DesignRadius);
        Dot(dc, 2.3, 10, 15, 22, .80);
        Dot(dc, 1.3, 232, 245, 255, .88);
    }

    private static void DrawHelmBlade(DrawingContext dc, double magnitude)
    {
        double wing = DesignRadius + 2 + 3.2 * magnitude;
        double span = (28 + 12 * magnitude) * Degree;
        double peakHeight = (4.2 + 2.2 * magnitude) * PointerScale;
        const int steps = 28;
        var points = new Point[2 * (steps + 1)];
        for (int i = 0; i <= steps; i++)
        {
            double t = -1 + 2d * i / steps, u = Math.Abs(t);
            double thickness = Math.Pow(Math.Max(0, 1 - u * u), .65);
            double peak = Math.Pow(Math.Max(0, 1 - u / (PointerScale / 4.2)), 1.5) * peakHeight;
            points[i] = Polar(wing + 2.8 * thickness + peak, t * span);
            points[points.Length - 1 - i] = Polar(wing - 2.1 * thickness, t * span);
        }
        Polygon(dc, bladeBorder, Gradient(wing - 9, wing + 10, Orange, Hot), points);
        double echo = DesignRadius - (9.5 - 4.2 * magnitude);
        double half = (16 + 10 * magnitude) * Degree;
        Arc(dc, echoBorder, echo, -half, half);
        Arc(dc, echoLight, echo, -half, half);
    }

    private static LinearGradientBrush Gradient(double from, double to, Color start, Color end) =>
        Frozen(new LinearGradientBrush(start, end, new Point(from, 0), new Point(to, 0)) {
            MappingMode = BrushMappingMode.Absolute, ColorInterpolationMode = ColorInterpolationMode.SRgbLinearInterpolation
        });

    private static void Polygon(DrawingContext dc, Pen outline, Brush fill, Point[] points)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(points[0], true, true);
            for (int i = 1; i < points.Length; i++) path.LineTo(points[i], true, false);
        }
        shape.Freeze();
        // Canvas paints the fill over the inner half of the outline.
        dc.DrawGeometry(null, outline, shape);
        dc.DrawGeometry(fill, null, shape);
    }

    private static void Arc(DrawingContext dc, Pen pen, double radius, double start, double end)
    {
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(Polar(radius, start), false, false);
            ArcTo(path, radius, end);
        }
        dc.DrawGeometry(null, pen, Frozen(geometry));
    }

    private static void ArcTo(StreamGeometryContext path, double radius, double end) =>
        path.ArcTo(Polar(radius, end), new(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
    private static Point Polar(double r, double angle) => new(r * Math.Cos(angle), r * Math.Sin(angle));
    private static void Circle(DrawingContext dc, Pen pen, double r) => dc.DrawEllipse(null, pen, new(), r, r);
    private static void Dot(DrawingContext dc, double r, byte red, byte green, byte blue, double a) =>
        dc.DrawEllipse(Ink(Alpha(Color.FromRgb(red, green, blue), a)), null, new(), r, r);
    private static byte Mix(byte from, byte to, double weight) => (byte)Math.Floor(from + (to - from) * weight + .5);
    private static Color Alpha(Color color, double opacity) => Color.FromArgb(Mix(0, 255, opacity), color.R, color.G, color.B);
    private static SolidColorBrush Ink(Color color) => Frozen(new SolidColorBrush(color));
    private static Pen Stroke(byte r, byte g, byte b, double a, double width, bool round = false) =>
        Stroke(Color.FromRgb(r, g, b), a, width, round);
    private static Pen Stroke(Color color, double a, double width, bool round = false)
    {
        var cap = round ? PenLineCap.Round : PenLineCap.Flat;
        return Frozen(new Pen(Ink(Alpha(color, a)), width) { StartLineCap = cap, EndLineCap = cap, LineJoin = PenLineJoin.Round });
    }
    private static DrawingGroup Record(Action<DrawingContext> draw)
    {
        var group = new DrawingGroup();
        using (var context = group.Open()) draw(context);
        return Frozen(group);
    }
    private static T Frozen<T>(T value) where T : Freezable { value.Freeze(); return value; }
}
