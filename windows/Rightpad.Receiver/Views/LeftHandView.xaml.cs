namespace Rightpad.Receiver;

public partial class LeftHandView : System.Windows.Controls.UserControl
{
    public LeftHandView()
    {
        InitializeComponent();
        var picker = new ModeActionPicker("三星攀爬时输出", choices: ModeKeys.All.Where(k => ModeKeys.IsClimbKind(k.Kind)));
        ClimbPickerHost.Content = picker;
        picker.Chosen += action => (ClimbOptions.DataContext as ModeSettingsViewModel)?.SelectClimbButton(action.Kind, action.Key);
        ClimbPickerHost.DataContextChanged += (_, e) =>
        {
            if (e.NewValue is ModeMenuAction action) picker.ShowAction(new(action.Kind, action.Key));
        };
    }
}
