using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Rightpad.Receiver;

// Browsing a group is independent of choosing an output. Only an explicit key
// (or the unbound/menu choice) changes the receiver's shared settings draft.
internal sealed class ModeActionPicker : Grid
{
    private const string Unbound = "未绑定";
    private const string Menu = "打开环形菜单";
    private readonly ComboBox groups = new();
    private readonly ComboBox keys = new();
    private readonly ILookup<string, ModeKey> catalog;
    private ModeGestureAction? displayed;
    private bool syncing;
    internal event Action<ModeGestureAction>? Chosen;
    internal bool UsesLeftRingNames { get; }

    internal ModeActionPicker(string label, bool mouse = false, bool menu = false, IEnumerable<ModeKey>? choices = null,
        bool useLeftRingNames = false)
    {
        UsesLeftRingNames = useLeftRingNames;
        keys.DisplayMemberPath = useLeftRingNames ? nameof(ModeKey.LeftRingName) : nameof(ModeKey.Name);
        catalog = (choices ?? ModeKeys.All).Where(k => mouse || k.Kind != ModeBindingKind.Mouse).ToLookup(GroupName);
        ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new() { Width = new(1.15, GridUnitType.Star) });
        groups.Margin = new(0, 0, 6, 0);
        groups.MinHeight = keys.MinHeight = 38;
        SetColumn(keys, 1);
        Children.Add(groups);
        Children.Add(keys);
        AutomationProperties.SetName(groups, label + " · 按键组");
        AutomationProperties.SetName(keys, label + " · 按键");
        groups.ItemsSource = new[] { Unbound }.Concat(menu ? [Menu] : Array.Empty<string>())
            .Concat(catalog.Select(group => group.Key)).ToArray();
        groups.SelectionChanged += (_, _) =>
        {
            if (syncing || groups.SelectedItem is not string group) return;
            ShowGroup(group);
            if (group is Unbound or Menu) Choose(new(Menu: group == Menu));
            else if (catalog[group].FirstOrDefault() is { IsModeSwitch: true } action) Choose(new(action.Kind, action.Id));
        };
        keys.SelectionChanged += (_, _) =>
        {
            if (!syncing && keys.SelectedItem is ModeKey key) Choose(new(key.Kind, key.Id));
        };
    }

    private string GroupName(ModeKey key) => UsesLeftRingNames && key.IsModeSwitch ? key.LeftRingName : key.PickerGroup;

    private void ShowGroup(string group)
    {
        keys.ItemsSource = catalog[group];
        bool isSwitch = catalog[group].FirstOrDefault()?.IsModeSwitch == true;
        keys.IsEnabled = catalog.Contains(group) && !isSwitch;
        keys.Visibility = isSwitch ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void ShowAction(ModeGestureAction action, bool reset = false)
    {
        if (!reset && displayed == action) return;
        displayed = action;
        syncing = true;
        try
        {
            var key = action.Selected;
            string group = action.Menu ? Menu : key is null ? Unbound : GroupName(key);
            groups.SelectedItem = group;
            ShowGroup(group);
            keys.SelectedItem = key;
        }
        finally { syncing = false; }
    }

    private void Choose(ModeGestureAction action)
    {
        displayed = action;
        Chosen?.Invoke(action);
    }
}
