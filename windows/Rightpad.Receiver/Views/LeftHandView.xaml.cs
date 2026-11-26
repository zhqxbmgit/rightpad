namespace Rightpad.Receiver;

public partial class LeftHandView : System.Windows.Controls.UserControl
{
    public LeftHandView() => InitializeComponent();
    private void ConfigureRing(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model && !model.Settings.IsSaving)
            new ModeMenuSettingsWindow(model.Settings.LeftRing, leftHand: true)
                { Owner = System.Windows.Window.GetWindow(this) }.ShowDialog();
    }
}
