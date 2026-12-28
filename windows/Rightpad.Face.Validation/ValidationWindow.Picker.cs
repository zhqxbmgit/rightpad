using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private BindingKind category;
    private int pageNumber;
    private Action? detailPage;
    private static GridLength Auto => GridLength.Auto;
    private static GridLength Star => new(1, GridUnitType.Star);

    private void PlaceDetail()
    {
        SizeDetail();
        System.Windows.Documents.TextElement.SetFontSize(Detail, Surface.ActualHeight < 590 ? 17 : FontSize);
        if (detailPage != null) detailPage();
    }

    private void SizeDetail()
    {
        bool full = expanded && region == null && !PracticePanel;
        bool inset = PracticePanel && !expanded;
        Detail.Margin = inset ? new Thickness(0,Tabs.Height+7,0,Play.Height+5) : new Thickness(0);
        if (PracticePanel) RightPane.IsEnabled = inset;
        // The inset leaves tabs and save controls exposed, but covers the editor.
        CheckHome.IsEnabled = Editor.IsEnabled = CalibrationHome.IsEnabled = CameraHome.IsEnabled = PerformanceHome.IsEnabled = !inset;
        Grid.SetColumn(Detail, full ? 0 : 2);
        Grid.SetColumnSpan(Detail, full ? 3 : 1);
    }

    private void CloseDetail()
    {
        ClearNotice();
        LeftPane.IsEnabled = RightPane.IsEnabled = true;
        CheckHome.IsEnabled = Editor.IsEnabled = CalibrationHome.IsEnabled = CameraHome.IsEnabled = PerformanceHome.IsEnabled = true;
        review = ReviewKind.None;
        detailPage = null;
        displayedOutcome = null;
        Mark(MoreExamples,false);
        Mark(CompactMore,false);
        Mark(Why,false);
        Detail.Visibility = Visibility.Collapsed;
        DetailArea.Children.Clear();
        Mark(PreviewTab, true);
        Mark(StrengthTab, false);
        Mark(FaultTab, false);
    }

    private void Layout(Action render, params GridLength[] heights)
    {
        detailPage = render;
        SizeDetail();
        Detail.Visibility = Visibility.Visible;
        DetailArea.Children.Clear();
        DetailArea.RowDefinitions.Clear();
        foreach (var height in heights) DetailArea.RowDefinitions.Add(new RowDefinition { Height = height });
    }

    private void Put(int row, UIElement element)
    {
        Grid.SetRow(element, row);
        DetailArea.Children.Add(element);
    }

    private TextBlock Caption(string text, bool accent = false) => new()
    {
        Text = text, Margin = new Thickness(6, 0, 6, 0), TextWrapping = TextWrapping.Wrap,
        Foreground = accent ? (Brush)FindResource("Amber") : Foreground,
        FontWeight = accent ? FontWeights.Bold : FontWeights.Normal, TextAlignment = TextAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    private Button Command(string name, string text, Action execute, bool enabled = true, bool marked = false)
    {
        var button = new Button
        {
            Name = name, Content = text, IsEnabled = enabled, Margin = new Thickness(4),
            MinHeight = Surface.ActualHeight < 590 ? 40 : 52
        };
        Mark(button, marked);
        button.Click += (_, _) =>
        {
            if (button.IsEnabled && button.IsVisible && !closed) execute();
        };
        return button;
    }

    private static Grid Line(params (UIElement Cell, double Weight)[] cells)
    {
        var line = new Grid();
        foreach (var (cell, weight) in cells)
        {
            Grid.SetColumn(cell, line.ColumnDefinitions.Count);
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(weight, GridUnitType.Star) });
            line.Children.Add(cell);
        }
        return line;
    }

    private void Header(string title, Action? back = null) =>
        Put(0, Line((Command("Back", "‹  返回", back ?? CloseDetail), 1), (Caption(title, true), 4)));

    private void BindingClicked(object sender, RoutedEventArgs e)
    {
        category = Rule.Binding?.Kind ?? BindingKind.Xbox;
        pageNumber = 0;
        if (Rule.Binding is { } current)
            for (int page = 0; page < KeyDirectory.Count(category); page++)
                if (Array.IndexOf(KeyDirectory.Page(category, page), current) >= 0) pageNumber = page;
        Picker();
    }

    private void OpenCategory(BindingKind kind)
    {
        category = kind;
        pageNumber = kind == BindingKind.Keyboard ? -1 : 0;
        Picker();
    }

    private void Picker()
    {
        Layout(Picker, Auto, Auto, Star, Auto);
        Put(0, Line((Command("Back", "‹ 返回", CloseDetail), 1),
            (Caption(ActionTitleText + " · 当前 " + KeyDirectory.Full(Rule.Binding)), 4),
            (Command("Unbind", "解除绑定", () => ChooseKey(null), Rule.Binding != null), 1.42)));
        Button Tab(string id, string name, BindingKind kind) =>
            Command(id, name, () => OpenCategory(kind), true, category == kind);
        Put(1, Line((Tab("Pad", "手柄", BindingKind.Xbox), 1),
                    (Tab("Keyboard", "键盘", BindingKind.Keyboard), 1),
                    (Tab("Mouse", "鼠标", BindingKind.Mouse), 1)));
        if (pageNumber < 0)
        {
            var groups = new UniformGrid { Columns = 3, Rows = 4 };
            for (int i = 0; i < KeyDirectory.Groups.Length; i++)
            {
                int page = i;
                groups.Children.Add(Command("Group" + i, KeyDirectory.Groups[i], () => { pageNumber = page; Picker(); }));
            }
            Put(2, groups);
            return;
        }

        var entries = KeyDirectory.Page(category, pageNumber);
        var grid = new UniformGrid { Columns = entries.Length <= 6 ? 3 : 4, Rows = entries.Length <= 6 ? 2 : 3 };
        foreach (var key in entries)
        {
            bool current = key == Rule.Binding;
            var button = Command("Key", (current ? "✓  " : "") + KeyDirectory.Label(key), () => ChooseKey(key), true, current);
            button.Margin = Surface.ActualHeight < 590 ? new Thickness(8,6,8,6) : new Thickness(10,8,10,8);
            button.MaxHeight = 116;
            button.MaxWidth = 238;
            button.CommandParameter = key;
            if (Trial.Owner(key, selected) is { } owner)
            {
                var labels = new StackPanel();
                labels.Children.Add(Caption(KeyDirectory.Label(key)));
                string state = Trial.Plan[owner].Enabled ? " 在用" : " · 未启用";
                var reserved = Caption(Names[(int)owner] + state);
                reserved.FontSize = Surface.ActualHeight < 590 ? 14 : 16;
                reserved.Foreground = (Brush)FindResource("Muted");
                labels.Children.Add(reserved);
                button.Content = labels;
            }
            grid.Children.Add(button);
        }
        Put(2, grid);
        if (category == BindingKind.Mouse)
        {
            Put(3, Caption("只选择模拟鼠标键，不会发送真实点击。"));
            return;
        }
        int count = KeyDirectory.Count(category);
        var position = $"{pageNumber + 1} / {count}";
        UIElement center = category == BindingKind.Keyboard ?
            Command("Groups", KeyDirectory.Groups[pageNumber] + "  " + position, () => OpenCategory(category)) :
            Caption("第 " + position + " 页");
        Put(3, Line((Command("Prev", "上一页", () => { pageNumber--; Picker(); }, pageNumber > 0), 1),
            (center, 2.3), (Command("Next", "下一页", () => { pageNumber++; Picker(); }, pageNumber + 1 < count), 1)));
    }

    private void ChooseKey(FaceBinding? key)
    {
        if (key is { } binding && Trial.Owner(binding, selected) is { } owner)
        {
            void Conflict()
            {
                Layout(Conflict, Auto, Star, Star, Star, Auto);
                Header(ActionTitleText + " · 重复绑定", Picker);
                string other = Names[(int)owner];
                Put(1, Caption(KeyDirectory.Full(binding) + " 已绑定给“" + other + "”", true));
                Put(2, Caption(ActionTitleText + "　" + KeyDirectory.Full(Rule.Binding) + "　原绑定保留"));
                Put(3, Caption(other + "　" + KeyDirectory.Full(binding) +
                    (Trial.Plan[owner].Enabled ? "　已启用" : "　当前未启用")));
                Put(4, Line((Command("Keep", "保留原绑定", CloseDetail), 1),
                    (Command("Retry", "重新选择", Picker, marked: true), 1)));
            }
            Conflict();
            return;
        }
        if (!workspace.Bind(selected, key)) return;
        CloseDetail();
        Updated();
    }
}
