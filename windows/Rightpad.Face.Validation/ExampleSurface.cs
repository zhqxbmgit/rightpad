using System;
using System.Windows;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// WPF draws only these vectors. The surface never receives a bitmap or device handle.
internal sealed class ExampleSurface : FrameworkElement
{
    private static SolidColorBrush ColorOf(byte r, byte g, byte b) => new(Color.FromRgb(r,g,b));
    private static readonly Brush Back = ColorOf(6,14,22), Panel = ColorOf(10,25,36), Fill = ColorOf(21,47,64);
    private static readonly Pen GridLine = new(ColorOf(23,46,62),1), Mesh = new(ColorOf(85,123,147),1.2),
        Outline = new(ColorOf(151,185,202),1.6), Light = new(ColorOf(203,228,241),2.4),
        Accent = new(ColorOf(255,181,72),3);
    private CaptureRequest source = new();
    private CaptureArea? box;
    private Point? corner;
    private bool mirror, seen, second;
    private FaceSignals pose;
    internal FrameMap Mapping => new(source,RenderSize,mirror);
    internal bool HasImage => seen;
    internal FaceSignals Pose => pose;

    internal void Present(CaptureRequest request, bool flipped, bool visible, FaceSignals signals,
        CaptureArea? area, Point? mark, bool extra)
    {
        if (source == request && flipped == mirror && visible == seen && pose == signals &&
            box == area && corner == mark && extra == second) return;
        source = request;
        mirror = flipped;
        seen = visible;
        pose = visible ? signals : default;
        box = area;
        corner = mark;
        second = extra;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Back,null,new Rect(RenderSize));
        if (!seen || RenderSize.Width < 1 || RenderSize.Height < 1) return;
        var map = Mapping;
        var bounds = map.Image;
        dc.PushClip(new RectangleGeometry(bounds));
        dc.DrawRectangle(Panel,GridLine,bounds);
        double step = bounds.Height / 14;
        for (double x = bounds.Left; x < bounds.Right; x += step)
            dc.DrawLine(GridLine,new(x,bounds.Top),new(x,bounds.Bottom));
        for (double y = bounds.Top; y < bounds.Bottom; y += step)
            dc.DrawLine(GridLine,new(bounds.Left,y),new(bounds.Right,y));
        DrawFace(dc, map.Display(new(source.Width * .5,source.Height * .5)), bounds.Height * .0039, pose);
        if (second) DrawFace(dc,map.Display(new(source.Width * .09,source.Height * .5)), bounds.Height * .0015,default);
        if (box is { } b)
        {
            var rect = new Rect(map.Display(new(b.Left,b.Top)), map.Display(new(b.Right,b.Bottom)));
            dc.DrawRectangle(null, Accent, rect);
            foreach (var point in new[] { rect.TopLeft, rect.TopRight, rect.BottomLeft, rect.BottomRight })
                dc.DrawEllipse(Accent.Brush,null,point,5,5);
        }
        if (corner is { } p)
        {
            var c = map.Display(p);
            dc.DrawLine(Accent,new(c.X-15,c.Y),new(c.X+15,c.Y));
            dc.DrawLine(Accent,new(c.X,c.Y-15),new(c.X,c.Y+15));
        }
        dc.Pop();
    }

    private void DrawFace(DrawingContext dc, Point center, double scale, FaceSignals signals)
    {
        Point P(double x, double y) => new(center.X + (mirror ? -x : x) * scale, center.Y + y * scale);
        double shift = ((signals.JawLeft ?? 0) - (signals.JawRight ?? 0)) * .14;
        Point[] points = [P(0,-87), P(32,-79), P(54,-57), P(66,-27), P(68,-3), P(62,29),
            P(47+shift,57), P(22+shift,80), P(shift,87), P(-22+shift,80), P(-47+shift,57),
            P(-62,29), P(-68,-3), P(-66,-27), P(-54,-57), P(-32,-79)];
        var skin = new StreamGeometry();
        using (var path = skin.Open())
        {
            path.BeginFigure(points[0],true,true);
            for (int i=1; i<points.Length; i++) path.LineTo(points[i],true,false);
        }
        dc.DrawGeometry(Fill,Outline,skin);
        for (int i=0; i<points.Length; i++)
        {
            var p = points[i];
            double side = i <= 8 ? 1 : -1;
            dc.DrawLine(Mesh,p, P(side * (Math.Abs(i-8)>4 ? 15 : 12), Math.Abs(i-8)>4 ? -26 : 24));
            dc.DrawEllipse(Outline.Brush,null,p,2,2);
        }
        void Side(int s, double strength)
        {
            Point A(double x, double y) => P(s*x,y);
            dc.DrawLine(Mesh,A(32,-79),A(50,-27));
            dc.DrawLine(Mesh,A(50,-27),A(12,24));
            dc.DrawLine(Mesh,A(15,-26),P(0,-87));
            dc.DrawLine(Mesh,A(15,-26),P(0,15));
            dc.DrawLine(Mesh,A(12,24),P(shift,67));
            double h = 6 * (1 - strength/100);
            dc.DrawEllipse(null,Light,A(30,-5),13*scale,h*scale);
            if (h > 2) dc.DrawEllipse(Light.Brush,null,A(30,-5),h*.72*scale,h*.72*scale);
            double y = -23 - (signals.Brows ?? 0) * .13;
            dc.DrawLine(Light,A(13,y),A(32,y-6));
            dc.DrawLine(Light,A(32,y-6),A(50,y));
            dc.DrawLine(Outline,P(0,9),A(6,20));
            dc.DrawLine(Outline,A(6,20),P(0,22));
        }
        Side(1, signals.LeftEye ?? 0);
        Side(-1, signals.RightEye ?? 0);
        dc.DrawEllipse(null,Outline,P(shift,47),22*scale,4*scale);
        dc.DrawLine(Outline,P(shift-8,67),P(shift+8,67));
    }
}
