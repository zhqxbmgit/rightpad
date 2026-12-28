using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Rightpad.Face.Binocular;

// The label and tile never move. Light state has shape, text and colour cues.
internal sealed class EyeTile : Border
{
    private static readonly Brush Card = Paint(20, 44, 64), Rim = Paint(40, 70, 92),
        Muted = Paint(179, 205, 223), Ink = Paint(8, 37, 42), Mint = Paint(102, 226, 191);
    private readonly TextBlock caption = new()
    {
        FontSize = 32, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly Grid lamp = new() { Width = 122, Height = 122 };
    private readonly Ellipse shell = new() { StrokeThickness = 4 },
        bulb = new() { Width = 80, Height = 80, StrokeThickness = 4 };
    private readonly Image sample = new() { Width = 268, Height = 134 };
    private readonly byte[] gray = new byte[EyeCrop.Size];
    private readonly WriteableBitmap bitmap = new(EyeCrop.Width, EyeCrop.Height, 96, 96, PixelFormats.Gray8, null);
    private static readonly Int32Rect Bounds = new(0, 0, EyeCrop.Width, EyeCrop.Height);
    private bool showing, lit;
    private string title = "";
    internal bool Clear => !showing && !lit && gray.AsSpan().IndexOfAnyExcept((byte)0) < 0;
    internal bool Lit => lit;

    private static Brush Paint(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public EyeTile()
    {
        CornerRadius = new(22);
        BorderThickness = new(2);
        var host = new Grid { Margin = new Thickness(0, 23, 0, 18) };
        host.RowDefinitions.Add(new() { Height = new(144) });
        host.RowDefinitions.Add(new());
        lamp.Children.Add(shell);
        lamp.Children.Add(bulb);
        host.Children.Add(lamp);
        host.Children.Add(sample);
        Grid.SetRow(caption, 1);
        host.Children.Add(caption);
        sample.Source = bitmap;
        Child = host;
    }

    internal void Display(string side, bool on, ReadOnlySpan<float> crop = default)
    {
        if (showing && crop.IsEmpty)
        {
            Array.Clear(gray);
            bitmap.WritePixels(Bounds, gray, EyeCrop.Width, 0);
        }
        if (title == side && lit == on && !showing && crop.IsEmpty) return;
        title = side;
        showing = !crop.IsEmpty;
        lit = on;
        if (showing)
        {
            for (int i = 0; i < gray.Length; i++)
                gray[i] = (byte)Math.Clamp(158 + crop[i] * 48, 0, 255);
            bitmap.WritePixels(Bounds, gray, EyeCrop.Width, 0);
        }
        lamp.Visibility = showing ? Visibility.Collapsed : Visibility.Visible;
        sample.Visibility = showing ? Visibility.Visible : Visibility.Collapsed;
        Background = on ? Mint : Card;
        BorderBrush = on ? Mint : Rim;
        shell.Stroke = on ? Ink : Rim;
        bulb.Stroke = on ? Ink : Muted;
        bulb.Fill = on ? Ink : Brushes.Transparent;
        caption.Text = side + (on ? "   亮" : "");
        caption.Foreground = on ? Ink : Muted;
        AutomationProperties.SetName(this, caption.Text);
    }
}
