using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Rightpad.Receiver;

public partial class MotionParameterEditor : UserControl
{
    public MotionParameterEditor() => InitializeComponent();
    private NumericField? Field => (DataContext as SmoothBrakeField)?.Input;
    private void Decrease(object sender, RoutedEventArgs e) => Field?.Step(-1);
    private void Increase(object sender, RoutedEventArgs e) => Field?.Step(1);
    private void InputKeyDown(object sender, KeyEventArgs e)
    {
        if (Field is not { } field) return;
        if (e.Key == Key.Enter) { field.Normalize(); e.Handled = true; }
        else if (e.Key == Key.Escape) { field.Restore(); e.Handled = true; }
        else if (e.Key is Key.Up or Key.Down) { field.Step(e.Key == Key.Up ? 1 : -1); e.Handled = true; }
    }
    private void InputLostFocus(object sender, RoutedEventArgs e) => Field?.Normalize();
}
