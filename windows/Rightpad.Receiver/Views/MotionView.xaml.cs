using System.Windows.Controls;
using System.Windows;
namespace Rightpad.Receiver;
public partial class MotionView : UserControl
{
    public MotionView() => InitializeComponent();
    private void ToggleAxes(object sender, RoutedEventArgs e) => (DataContext as MainViewModel)?.Settings.ToggleAxes();
    private void CopyNormal(object sender, RoutedEventArgs e) => (DataContext as MainViewModel)?.Settings.CopyHorizontal(false);
    private void CopyGame(object sender, RoutedEventArgs e) => (DataContext as MainViewModel)?.Settings.CopyHorizontal(true);
    private MainViewModel? Model => DataContext as MainViewModel;
    private void Select250(object sender, RoutedEventArgs e) => SelectRate(Cz1Cadence.Hz250);
    private void Select500(object sender, RoutedEventArgs e) => SelectRate(Cz1Cadence.Hz500);
    private void SelectRate(Cz1Cadence cadence)
    {
        Model?.Settings.SmoothBrake.SelectCadence(cadence);
        Model?.Refresh();
    }
    private void RestoreSmooth(object sender, RoutedEventArgs e) => Model?.Settings.SmoothBrake.Restore();
    private void ApplySmooth(object sender, RoutedEventArgs e)
    {
        Model?.Settings.SmoothBrake.Apply();
        Model?.Refresh();
    }
    private async void SaveSmooth(object sender, RoutedEventArgs e)
    {
        if (Model is not { } model) return;
        await model.Settings.SmoothBrake.SaveAsync();
        model.Refresh();
    }
    private async void SelectReducedInertia(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) await model.SelectTouchModeAsync(TouchMode.ReducedInertia);
    }
    private async void SelectSteadyFollow(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) await model.SelectTouchModeAsync(TouchMode.SteadyFollow);
    }
    private async void SelectSmoothBrake(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) await model.SelectTouchModeAsync(TouchMode.SmoothBrake);
    }
}
