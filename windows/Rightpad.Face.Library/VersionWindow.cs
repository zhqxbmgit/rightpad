using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rightpad.Face.PersonalFit;

// Management is intentionally a separate launch without a camera instance,
// inference loop, or training grant. Every mutation has a distinct second page.
internal sealed class VersionWindow : Window
{
    private readonly Vault? vault;
    private readonly Func<long> clock;
    private readonly StackPanel content = new() { Margin = new Thickness(44,36,44,0) };
    private static readonly Brush Mint = new SolidColorBrush(Color.FromRgb(102,226,191));
    private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(189,209,223));
    private readonly List<Button> buttons = [];
    private Button? pressed;
    private long began;
    private int offset;
    private const int PageSize = 4;
    internal Grid Board { get; } = new() { Width=1040, Height=700,
        Background = new SolidColorBrush(Color.FromRgb(11,25,38)) };

    internal VersionWindow(Vault? store, Func<long>? test = null)
    {
        if (Host.Claimed && (test != null || store != null && Host.Mode != Use.Manage))
            throw new InvalidOperationException();
        vault = store;
        clock = test ?? (() => Environment.TickCount64);
        Title = "rightpad · 双眼辅助 · 本机模型";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        Width = Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height = Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Background = Board.Background;
        Board.Children.Add(content);
        Content = new Viewbox { Child = Board };
        Deactivated += (_,_) => { pressed=null; if (IsVisible) Close(); };
        if (store == null) Unavailable("请先保存模型，或在版本管理里选用可用的旧版。");
        else Refresh();
    }

    private static TextBlock Line(string text,int size,Brush? ink=null) => new()
    {
        Text=text, FontSize=size, Foreground=ink ?? Brushes.White, VerticalAlignment=VerticalAlignment.Center,
        FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,14)
    };

    private void Start(string title,string note)
    {
        began = clock();
        pressed = null;
        buttons.Clear();
        content.Children.Clear();
        content.Children.Add(Line((Host.Claimed ? "" : "构造示例   ·   ")+"双眼辅助   /   本机模型",22,Mint));
        content.Children.Add(Line(title,36));
        content.Children.Add(Line(note,22,Blue));
    }

    private Button ButtonFor(string label, int width, Action execute, Brush? color=null)
    {
        var button = new Button { Content=label, Width=width, Height=64, Margin=new Thickness(0,0,14,0),
            Background=color ?? Blue, BorderThickness=new Thickness(0), Foreground=Brushes.Black,
            FontSize=22, FontWeight=FontWeights.SemiBold, Focusable=false };
        buttons.Add(button);
        button.PreviewMouseLeftButtonDown += (_,_) => Press(button);
        button.Click += (_,_) =>
        {
            bool accept = pressed == button && buttons.Contains(button) && (IsActive || !Host.Claimed);
            pressed = null;
            if (accept) execute();
        };
        return button;
    }

    private void Press(Button button) => pressed = clock()-began >= 500 ? button : null;

    private static StackPanel Row(int height) => new() { Height=height, Orientation=Orientation.Horizontal };
    private void Unavailable(string reason)
    {
        Start("未启用模型",reason);
        content.Children.Add(Line("摄像头未启动，现有文件保持不变。",24,Blue));
        content.Children.Add(ButtonFor("关闭",240,Close));
    }

    private void Refresh(string notice="")
    {
        try
        {
            var list = vault!.List();
            if (offset >= list.Length) offset=Math.Max(0,offset-PageSize);
            string current = list.SingleOrDefault(e=>e.Current) is {Current:true} chosen ?
                "当前版    "+chosen.Caption : "尚未启用任何版本";
            Start(current,notice.Length != 0 ? notice : "这里只管理本机模型，不打开摄像头。切换或删除前会再次确认。");
            var panel = new StackPanel { Height=360 };
            content.Children.Add(panel);
            if (list.Length==0) panel.Children.Add(Line("还没有保存的模型",28,Blue));
            foreach (var e in list.Skip(offset).Take(PageSize))
            {
                var row = Row(88);
                var label = Line((e.Current ? "当前   " : "保留   ")+e.Caption,22,e.Current ? Mint : Brushes.White);
                label.Width=504;
                label.Margin=new Thickness(0);
                row.Children.Add(label);
                if (!e.Current) row.Children.Add(ButtonFor("使用这版",205,()=>Confirm(e,false),Mint));
                else row.Children.Add(new Border{ Width=219 });
                row.Children.Add(ButtonFor("删除",196,()=>Confirm(e,true)));
                panel.Children.Add(row);
            }
            content.Children.Add(Line($"共 {list.Length} 版    ·    当前 Windows 用户加密保存，直到你删除",20,Blue));
            var nav = Row(82);
            nav.Children.Add(ButtonFor("关闭",220,Close));
            if (offset>0) nav.Children.Add(ButtonFor("上一页",220,()=>{offset-=PageSize;Refresh();}));
            if (offset+PageSize<list.Length) nav.Children.Add(ButtonFor("下一页",220,()=>{offset+=PageSize;Refresh();}));
            content.Children.Add(nav);
        }
        catch { Unavailable("无法核对版本目录，已停止操作。"); }
    }

    private void Confirm(Vault.Version target,bool delete)
    {
        Start(delete ? "确认删除这个版本吗" : "将这个版本设为当前版吗",
            delete ? "删除后不能撤销。其他版本继续保留。" : "先用 CPU 核对模型。通过后才会切换，之前的版本仍保留。");
        var area = new StackPanel { Height=320, Margin=new Thickness(0,48,0,0) };
        area.Children.Add(Line(target.Caption,33,Mint));
        area.Children.Add(Line(delete && target.Current ? "删除当前版后，试灯将停用，直到你再次选用或保存模型。" :
            delete ? "删除这个保留版不会更改当前版。" : "下次单独试灯时使用这版，不会自动打开摄像头。",23,Blue));
        content.Children.Add(area);
        var row = Row(82);
        row.Children.Add(ButtonFor("取消，返回",325,()=>Refresh()));
        row.Children.Add(ButtonFor(delete ? "确认删除这版" : "确认使用这版",360,()=>
        {
            try
            {
                if (delete) vault!.Delete(target.Id);
                else vault!.Choose(target.Id);
            }
            catch { Refresh("操作失败，未切换版本。请检查文件或试试其他版本。"); return; }
            Refresh(delete ? "已删除所选版本。" : "已切换。下次试灯将加载所选版本。");
        },delete ? Brushes.LightSalmon : Mint));
        content.Children.Add(row);
    }

    internal void TestClick(string label, bool stale=false)
    {
        if (Host.Claimed || IsLoaded) throw new InvalidOperationException();
        var button = buttons.First(b=>(string)b.Content==label);
        if (!stale) Press(button);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
