using System.Windows;
using System.Windows.Automation;

namespace Rightpad.Receiver;

internal partial class ReceiverConfirmationDialog : Window
{
    internal ReceiverConfirmationDialog() => InitializeComponent();

    internal static ReceiverConfirmationDialog ForStop()
    {
        var dialog = new ReceiverConfirmationDialog();
        dialog.Heading.Text = "确定停止接收器？";
        dialog.Explanation.Text = "停止后，两部手机都会断开。需要在电脑上重新启动接收器才能恢复控制。";
        dialog.ConfirmButton.Content = "停止接收器";
        dialog.CancelButton.Content = "继续运行";
        AutomationProperties.SetAutomationId(dialog, "StopReceiverDialog");
        AutomationProperties.SetAutomationId(dialog.ConfirmButton, "ConfirmStopReceiver");
        AutomationProperties.SetAutomationId(dialog.CancelButton, "ContinueReceiver");
        return dialog;
    }

    private void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
