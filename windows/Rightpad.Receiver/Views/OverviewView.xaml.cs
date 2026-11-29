using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Receiver;

public partial class OverviewView : UserControl
{
    public OverviewView() => InitializeComponent();

    private void RefreshBatteries(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) model.UpdateBatteryView(refresh: true);
    }

    private void OpenPage(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model && sender is Button { Tag: ReceiverPage page })
            model.CurrentPage = page;
    }
}
