using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Rightpad.Receiver;

public partial class RingEditor : UserControl
{
    private int slot;
    private readonly ModeActionPicker picker = new("槽位绑定");
    private ModeSettingsViewModel? Model => DataContext as ModeSettingsViewModel;

    public RingEditor()
    {
        InitializeComponent();
        PickerHost.Content = picker;
        picker.Chosen += action => Model?.Slot(slot, action.Kind, action.Key);
        for (int index = 0; index < ModeMenuSlots.Directions.Length; index++)
        {
            var button = new Button { Content = ModeMenuSlots.Directions[index], Tag = index,
                MinWidth = 45, MinHeight = 36, Padding = new(7,3,7,3), Margin = new(0,0,4,4) };
            AutomationProperties.SetAutomationId(button, "MenuSlot_" + index);
            button.Click += (_, _) => { slot = (int)button.Tag; Refresh(true); };
            Slots.Children.Add(button);
        }
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ModeSettingsViewModel old) old.PropertyChanged -= DraftChanged;
            if (Model is { } current) current.PropertyChanged += DraftChanged;
            Refresh(true);
        };
    }

    private void DraftChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ModeSettingsViewModel.Draft)) return;
        if (Dispatcher.CheckAccess()) Refresh();
        else Dispatcher.InvokeAsync(() => Refresh());
    }

    private void Refresh(bool resetPicker = false)
    {
        if (Model is not { } model) return;
        var draft = model.Draft;
        var action = draft.Slots[slot];
        foreach (Button button in Slots.Children)
        {
            int index = (int)button.Tag;
            button.SetResourceReference(StyleProperty, index == slot ? (object)"PrimaryButton" : typeof(Button));
            var binding = draft.Slots[index];
            string direction = ModeMenuSlots.Directions[index];
            button.Content = binding.Kind == ModeBindingKind.Unbound ? direction : direction + " · " + binding.Name;
            AutomationProperties.SetName(button, direction + " · " + binding.Name);
        }
        picker.ShowAction(new(action.Kind, action.Key), resetPicker);
        SlotLabel.Text = ModeMenuSlots.Directions[slot] + "槽位 · " + action.Name;
        int size = draft.MenuSizePercent;
        Percent.Text = size + "%";
        Smaller.IsEnabled = size > ModeBinding.MinMenuSizePercent;
        Larger.IsEnabled = size < ModeBinding.MaxMenuSizePercent;
        Preview.State = new(MenuPlacement.Create(new(0,0,480,480),240,240,size), draft,240,240,slot,-1,0);
    }

    private void Decrease(object sender, RoutedEventArgs e) => Model?.StepMenuSize(-1);
    private void Increase(object sender, RoutedEventArgs e) => Model?.StepMenuSize(1);
}
