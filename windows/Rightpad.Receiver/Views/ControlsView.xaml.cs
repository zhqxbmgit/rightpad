using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Receiver;

public partial class ControlsView : UserControl
{
    private readonly ModeActionPicker singlePicker = new("Mode 输出", mouse: true);
    private ModeSettingsViewModel? Model => (DataContext as MainViewModel)?.Settings.Mode;

    public ControlsView()
    {
        InitializeComponent();
        SinglePickerHost.Content = singlePicker;
        singlePicker.Chosen += action => Model?.Select(action.Kind, action.Key);
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel old) old.Settings.Mode.PropertyChanged -= DraftChanged;
            if (e.NewValue is MainViewModel current)
            {
                current.Settings.Mode.PropertyChanged += DraftChanged;
                GestureHost.Content = new ModeGestureEditor(current.Settings.Mode, current.Settings.ModeGeometry);
            }
            else GestureHost.Content = null;
            Refresh();
        };
    }

    private void DraftChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ModeSettingsViewModel.Draft)) return;
        if (Dispatcher.CheckAccess()) Refresh();
        else Dispatcher.InvokeAsync(() => Refresh());
    }

    private void Refresh()
    {
        if (Model?.Draft is not { } draft) return;
        foreach (var button in new[] { SinglePurpose, MenuPurpose, GesturePurpose, FireAndAimPurpose, MomentaryButton, ToggleButton })
            button.SetResourceReference(StyleProperty, Equals(button.Tag, draft.Purpose) || Equals(button.Tag, draft.Behavior) ? (object)"PrimaryButton" : typeof(Button));
        bool single = draft.Purpose == ModePurpose.SingleBinding;
        Grid.SetColumn(ModeCard, single ? 2 : 0);
        Grid.SetColumnSpan(ModeCard, single ? 1 : 3);
        Grid.SetRow(Touchpad, single ? 0 : 1);
        Grid.SetColumnSpan(Touchpad, single ? 1 : 3);
        Touchpad.Margin = single ? new Thickness(0) : new Thickness(0,10,0,0);
        SingleSettings.Visibility = single ? Visibility.Visible : Visibility.Collapsed;
        FireAndAimHelp.Visibility = draft.Purpose == ModePurpose.FireAndAim ? Visibility.Visible : Visibility.Collapsed;
        GestureHost.Visibility = draft.Purpose == ModePurpose.GestureBinding ? Visibility.Visible : Visibility.Collapsed;
        MenuEditor.Visibility = draft.Purpose == ModePurpose.ShortcutMenu || draft.Purpose == ModePurpose.GestureBinding && draft.Gesture.Second.Menu ? Visibility.Visible : Visibility.Collapsed;
        singlePicker.ShowAction(new(draft.Kind, draft.Key));
        SingleBehaviors.Visibility = draft.Selected?.IsModeSwitch == true ? Visibility.Collapsed : Visibility.Visible;
        if (GestureHost.Visibility == Visibility.Visible) (GestureHost.Content as ModeGestureEditor)?.Refresh();
    }

    private void SelectPurpose(object sender, RoutedEventArgs e) => Model?.Purpose((ModePurpose)((Button)sender).Tag);
    private void SelectBehavior(object sender, RoutedEventArgs e) => Model?.Behavior((ModePressBehavior)((Button)sender).Tag);
}
