using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

// One large left-click target. Both tiles come from a single paired crop.
internal sealed class ChoiceRow
{
    private readonly byte[] gray = new byte[EyeCrop.Size];
    private readonly WriteableBitmap[] tiles = new WriteableBitmap[2];
    private static readonly Int32Rect bounds = new(0, 0, EyeCrop.Width, EyeCrop.Height);
    private readonly TextBlock number = Caption(23);
    private readonly TextBlock action = Caption(24);
    internal Button Button { get; } = new() { Height = 124, Margin = new(0,0,0,6), Visibility = Visibility.Collapsed };
    internal bool Empty => Button.Visibility == Visibility.Collapsed && gray.AsSpan().IndexOfAnyExcept((byte)0) < 0;

    private static TextBlock Caption(int size) => new() { FontSize = size, FontWeight = FontWeights.SemiBold,
        VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };

    internal ChoiceRow(Brush accent)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        number.Width = 172;
        line.Children.Add(number);
        for (int side = 0; side < 2; side++)
        {
            tiles[side] = new(EyeCrop.Width, EyeCrop.Height, 96, 96, PixelFormats.Gray8, null);
            line.Children.Add(new Image { Width = 232, Height = 116, Margin = new(17,0,17,0), Source = tiles[side] });
        }
        action.Width = 216;
        action.Foreground = accent;
        line.Children.Add(action);
        Button.Content = line;
    }

    internal void Paint(int index, bool chosen, ReadOnlySpan<float> pair)
    {
        if (pair.Length != EyeCrop.Pair) throw new InvalidDataException("Unpaired view");
        number.Text = $"第 {index+1} 组";
        action.Text = chosen ? "保留这组" : "选这一组";
        AutomationProperties.SetName(Button, number.Text + "  " + action.Text);
        Button.Visibility = Visibility.Visible;
        for (int side = 0; side < 2; side++)
        {
            var eye = pair.Slice(side*EyeCrop.Size, EyeCrop.Size);
            for (int i = 0; i < gray.Length; i++)
                gray[i] = (byte)Math.Clamp(158 + eye[i]*48, 0, 255);
            tiles[side].WritePixels(bounds, gray, EyeCrop.Width, 0);
        }
        Array.Clear(gray);
    }

    internal void Clear()
    {
        if (Empty) return;
        Array.Clear(gray);
        foreach (var tile in tiles) tile.WritePixels(bounds, gray, EyeCrop.Width, 0);
        Button.Visibility = Visibility.Collapsed;
    }

    internal bool FixtureWiped()
    {
        if (Entry.Claimed) throw new InvalidOperationException("Generated only");
        var check = new byte[EyeCrop.Size];
        try
        {
            foreach (var tile in tiles)
            {
                tile.CopyPixels(check, EyeCrop.Width, 0);
                if (check.AsSpan().IndexOfAnyExcept((byte)0) >= 0) return false;
            }
            return Empty;
        }
        finally { Array.Clear(check); }
    }
}
