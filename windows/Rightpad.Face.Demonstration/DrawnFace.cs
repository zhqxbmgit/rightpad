using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

// Fictional illustration from drawing primitives. The fixture has no image loader.
// The generic FaceLandmarker must actually locate its eyes; hints never go to Python.
internal static class DrawnFace
{
    internal static byte[] Create(string evidence, int state = 0)
    {
        var art = new DrawingVisual();
        using (var dc = art.RenderOpen())
        {
            static Color C(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
            static Brush B(string hex) => new SolidColorBrush(C(hex));
            static Brush Shade(string a, string b, double x = .5, double y = .5) =>
                new RadialGradientBrush(C(a), C(b)) { GradientOrigin = new(x, y) };
            void Disk(Brush fill, double x, double y, double rx, double ry) =>
                dc.DrawEllipse(fill, null, new(x, y), rx, ry);
            void Path(string data, Brush fill) => dc.DrawGeometry(fill, null, Geometry.Parse(data));
            void Line(string data, string color, double thick) => dc.DrawGeometry(null,
                new Pen(B(color), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                Geometry.Parse(data));
            dc.DrawRectangle(B("89AABC"), null, new(0, 0, 1920, 1080));
            dc.PushTransform(new TranslateTransform(960, 495));
            Disk(B("384968"), 0, 664, 550, 200);
            Disk(Shade("E7AF8D","A26352"), 0, 418, 139, 188);
            Disk(B("332531"), 0, -106, 320, 338);
            foreach (int side in new[] { -1, 1 })
                Disk(Shade("B86E56","EEB394"), side*292, 54, 49, 99);
            Path("M -302,-105 Q -275,-367 0,-358 Q 268,-352 304,-105 " +
                 "L 280,111 Q 259,281 97,370 Q 0,420 -97,370 Q -259,281 -280,111 Z",
                 Shade("FFE1BE","B87961",.43,.32));
            Path("M -303,36 C -372,-322 -164,-495 62,-440 Q 356,-411 303,25 " +
                 "Q 252,-219 147,-277 Q 46,-203 -138,-222 Q -256,-224 -303,36 Z", B("392832"));
            foreach (int sign in new[] { -1, 1 })
            {
                dc.PushTransform(new ScaleTransform(sign, 1));
                Disk(Shade("DD9479","00DF986C"), 176, 101, 100, 79);
                Disk(Shade("AE6F5A","00D78E67"), 124, -29, 145, 106);
                Path("M 41,-76 Q 140,-144 221,-82 Q 226,-74 209,-77 Q 135,-99 54,-57 Z", B("4B302C"));
                // Image-right (sign +1) is anatomical left. Partial narrowing
                // of the other eye is deliberate, including in the right cue.
                double open = state switch
                {
                    0 => 1, 1 => sign == 1 ? 0 : .6, 2 => sign == -1 ? 0 : .55, 3 => 0,
                    _ => throw new ArgumentOutOfRangeException(nameof(state))
                };
                double y = 42 - 110 * open;
                string lid = FormattableString.Invariant($"M 51,-1 Q 122,{y:F1} 202,-7");
                var contour = Geometry.Parse(lid + " Q 134,42 51,-1 Z");
                dc.DrawGeometry(B("FFF7E9"), null, contour);
                dc.PushClip(contour);
                Disk(Shade("986349","382A2B"), 126, -6, 28, 28);
                Disk(B("181722"), 126, -6, 15, 15);
                Disk(Brushes.White, 117, -15, 6, 6);
                dc.Pop();
                Line("M 55,0 Q 134,39 200,-7", "865243", 3);
                Line(lid, "432228", 7);
                Line(FormattableString.Invariant($"M 61,-23 Q 123,{y-7:F1} 193,-29"), "A26A56", 3);
                Path("M 29,-10 Q 29,59 59,111 Q 68,142 9,139 Z", Shade("AC6650","00EFB284"));
                Disk(Shade("713D34","CD8468"), 36, 126, 19, 10);
                dc.Pop();
            }
            Disk(Shade("FFDAA9","00F3AA83"), 0, 97, 46, 42);
            Path("M -108,202 Q -43,175 0,190 Q 43,175 108,202 Q 0,284 -108,202 Z", B("B75853"));
            Line("M -107,201 Q 0,222 107,201", "6D3233", 5);
            Line("M -47,227 Q 0,241 47,227", "EF9180", 5);
            Disk(Shade("F8BD9D","00F2B997"), 0, 301, 107, 51);
            dc.Pop();
        }
        var canvas = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
        canvas.Render(art);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new TransformedBitmap(canvas, new ScaleTransform(.5, .5))));
        using (var output = new FileStream(System.IO.Path.Combine(evidence, $"illustration-{state}.png"), FileMode.CreateNew))
            encoder.Save(output);
        byte[] pixels = new byte[FrameBridge.Reduced];
        canvas.CopyPixels(pixels, 1920 * 4, 0);
        var raw = new byte[EyeCrop.Bytes];
        var (sin, cos) = Math.SinCos(22 * Math.PI / 180);
        for (int y = 0, dest = 0; y < 2160; y++)
        for (int x = 0; x < 3840; x++, dest += 4)
        {
            double u = (x - 1919.5) / 2, v = (y - 1079.5) / 2;
            int px = (int)Math.Floor(960 + u * cos + v * sin);
            int py = (int)Math.Floor(540 + v * cos - u * sin);
            if ((uint)px < 1920 && (uint)py < 1080)
                pixels.AsSpan((py * 1920 + px) * 4, 4).CopyTo(raw.AsSpan(dest, 4));
            raw[dest + 3] = 255;
        }
        Array.Clear(pixels);
        return raw;
    }
}
