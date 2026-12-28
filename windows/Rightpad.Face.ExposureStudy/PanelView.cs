using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.ExposureStudy;

// Only generated data can reach this view. No live source, capture control or save command.
internal sealed class PanelView
{
    private static SolidColorBrush ColorOf(uint v)=>new(Color.FromRgb((byte)(v>>16),(byte)(v>>8),(byte)v));
    private static readonly Brush Ink=ColorOf(0x0e1c28),Panel=ColorOf(0x172c3c),Alt=ColorOf(0x1c3446),
        Pale=ColorOf(0xd7e7f3),Mint=ColorOf(0x75e3c1),Sky=ColorOf(0x9bd6ff),Gold=ColorOf(0xffd494);
    private readonly Grid canvas=new(){Width=1120,Height=740,Background=Ink};
    private readonly StackPanel grid=new();
    private readonly TextBlock tip=Label("",20,Pale);
    private readonly Button[] tabs=new Button[4];
    private readonly Button toggle=Action("看缺测示例");
    private readonly List<TextBlock> cells=[];
    private readonly StudyRow[] full,missing;
    private bool gaps;
    private int page;
    internal Viewbox Surface {get;}=new(){Stretch=Stretch.Uniform};

    private static TextBlock Label(string text,double size,Brush color)=>new()
    {
        Text=text,FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI"),FontSize=size,
        Foreground=color,VerticalAlignment=VerticalAlignment.Center
    };
    private static Button Action(string text)=>new()
    {
        Content=text,Background=Alt,Foreground=Pale,FontSize=22,FontFamily=new FontFamily("Microsoft YaHei UI"),
        FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),
        Cursor=System.Windows.Input.Cursors.Hand
    };

    internal PanelView(StudyRow[] full,StudyRow[] missing,Action close)
    {
        this.full=full;
        this.missing=missing;
        Surface.Child=canvas;
        void Place(FrameworkElement e,int x,int y,int w,int h)
        {
            var host=new Grid { HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                Width=w,Height=h,Margin=new Thickness(x,y,0,0) };
            canvas.Children.Add(host);
            host.Children.Add(e);
        }
        var title=Label("曝光与帧率对照",32,Brushes.White);
        title.FontWeight=FontWeights.SemiBold;
        Place(title,32,14,300,52);
        Place(Label("4K   /   生成示例，未使用摄像头",21,Gold),338,16,400,50);
        Place(toggle,742,14,194,56);
        toggle.Click+=(_,_)=>{gaps=!gaps;Show();};
        var exit=Action("关闭");
        exit.Click+=(_,_)=>close();
        Place(exit,946,14,142,56);
        string[] labels=["逐帧曝光","控件读数","画面送达","双眼细节"];
        for (int i=0;i<4;i++)
        {
            int index=i;
            tabs[i]=Action(labels[i]);
            tabs[i].Click+=(_,_)=>{page=index;Show();};
            Place(tabs[i],32+266*i,86,258,60);
        }
        Place(grid,32,166,1056,484);
        tip.TextWrapping=TextWrapping.Wrap;
        Place(tip,34,653,1052,76);
        Show();
    }
    private static string N(double? value,string format="F1")=>value?.ToString(format)??"—";
    private static string Flag(bool? value)=>value switch {true=>"自动",false=>"手动",_=>"—"};
    private static string Both(double? l,double? r,string format="F1")=>N(l,format)+"  /  "+N(r,format);
    private static string Reading(RangeStats r,int total,string format)=>
        r.Count==0?"未提供":$"{N(r.Median,format)}    ({r.Count}/{total})";
    private static string Across(StudyRow r,Func<EyeStats,double?> select)=>
        r.Eyes.Left is {} l && r.Eyes.Right is {} q ? Both(select(l),select(q)):"测量不足";

    private void Line(string title,Func<StudyRow,string> field,bool head=false)
    {
        var bar=new Grid { Height=head?52:47, Background=grid.Children.Count%2==0?Panel:Alt };
        grid.Children.Add(bar);
        void Cell(string text,int index)
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(index==0?306:250)});
            var label=Label(text,head?23:20,head?Sky:index==0?Pale:
                text.Contains("不足")||text.Contains("未提供")?Gold:Brushes.White);
            if (index==0) label.Margin=new Thickness(18,0,0,0);
            else label.HorizontalAlignment=HorizontalAlignment.Center;
            if (head) label.FontWeight=FontWeights.SemiBold;
            Grid.SetColumn(label,index);
            bar.Children.Add(label);
            cells.Add(label);
        }
        Cell(title,0);
        int i=0;
        foreach (var row in gaps?missing:full) Cell(field(row),++i);
    }
    private void Show()
    {
        cells.Clear();
        grid.Children.Clear();
        for (int i=0;i<tabs.Length;i++)
        {
            tabs[i].Foreground=i==page?Ink:Pale;
            tabs[i].Background=i==page?Mint:Alt;
        }
        toggle.Content=gaps?"看完整示例":"看缺测示例";
        Line(gaps?"缺测示例":"完整示例",r=>$"{r.Rate.RequestedFps} 帧 / 秒",true);
        switch (page)
        {
            case 0:
                Line("曝光时间（毫秒）",r=>Reading(r.Exposure.TimeMs,r.Rate.FreshFrames,"F2"));
                Line("曝光波动 / 帧周期（毫秒）",r=>Both(r.Exposure.TimeMs.Swing,r.Rate.FrameMs,"F2"));
                Line("曝光占帧周期 / 超期帧数",r=>r.Exposure.TimeMs.Count==0?"—":
                    $"{N(100*r.Exposure.TimeMs.Median/r.Rate.FrameMs)}%  /  {r.Exposure.BeyondPeriod}");
                Line("ISO",r=>Reading(r.Exposure.Iso,r.Rate.FreshFrames,"F0"));
                Line("ISO 波动 / 6400 帧数",r=>r.Exposure.Iso.Count==0?"—":
                    Both(r.Exposure.Iso.Swing,r.Exposure.At6400,"F0"));
                Line("模拟增益 / 数字增益",r=>Both(r.Exposure.Analog.Median,r.Exposure.Digital.Median,"F2"));
                Line("画面采样亮度（0–255）",r=>N(r.Light.Median));
                Line("画面亮度波动",r=>N(r.Light.Swing));
                Line("相邻帧亮度变化 P95",r=>N(r.Steps.P95));
                tip.Text="括号为有效读数 / 新鲜帧。曝光和 ISO 取中位数，波动为 P95 减 P5。超期指曝光超过帧周期 0.1 毫秒以上。"+
                    "相邻差值只看同档变化，不能据此认定灯具频闪。";
                break;
            case 1:
                ControlLines();
                break;
            case 2:
                Line("协商帧率 / 格式",r=>$"{N(r.Rate.FormatHz,"F2")}  /  {r.Mode.Subtype}");
                Line("源时间戳 / 送达（帧/秒）",r=>Both(r.Rate.Source.Hz,r.Rate.Delivery.Hz,"F2"));
                Line("间隔中位数（毫秒）",r=>Both(r.Rate.Source.MedianMs,r.Rate.Delivery.MedianMs));
                Line("间隔 P95（毫秒）",r=>Both(r.Rate.Source.P95Ms,r.Rate.Delivery.P95Ms));
                Line("最长间隔（毫秒）",r=>Both(r.Rate.Source.MaxMs,r.Rate.Delivery.MaxMs));
                Line("间隔标准差（毫秒）",r=>Both(r.Rate.Source.JitterMs,r.Rate.Delivery.JitterMs,"F2"));
                Line("可疑长间隔（次）",r=>Both(r.Rate.Source.Gaps,r.Rate.Delivery.Gaps,"F0"));
                Line("缺少 / 重复时间戳（帧）",r=>Both(r.Rate.MissingSource,r.Rate.RepeatedSource,"F0"));
                Line("新鲜帧 / 总送达（帧）",r=>Both(r.Rate.FreshFrames,r.Rate.Frames,"F0"));
                tip.Text="间隔和长间隔均按源时间戳 / 程序送达排列。长间隔超过协商周期的 1.5 倍，原因未定。"+
                    "每档预热 1 秒，统计 4 秒。这里不包含模型耗时或输入延迟。";
                break;
            default:
                Line("亮度（左眼 / 右眼）",r=>Across(r,e=>e.Light.Median));
                Line("亮度差中位数",r=>!r.Eyes.Comparable?"测量不足":
                    (r.Eyes.Direction<0?"左暗":r.Eyes.Direction>0?"右暗":"无固定暗侧")+"  "+N(r.Eyes.Difference));
                Line("亮度波动",r=>Across(r,e=>e.Light.Swing));
                Line("对比度",r=>Across(r,e=>e.Contrast));
                Line("原图边缘强度",r=>Across(r,e=>e.Edge));
                Line("高频残差",r=>Across(r,e=>e.Residual));
                Line("近黑占比（%）",r=>Across(r,e=>e.Black));
                Line("近白占比（%）",r=>Across(r,e=>e.White));
                Line("有效对数 / 覆盖 / 最长间隔",r=>$"{r.Eyes.Count}  /  {r.Eyes.Coverage:F1}%  /  {r.Eyes.GapMs:F0} ms");
                tip.Text="眼区指标按左眼 / 右眼排列。只计同帧双眼，覆盖低于 70% 或不足 20 对时不比较。"+
                    "噪声和纹理都会影响边缘和残差。示例中的定位来自图案，不能推断本人识别效果。";
                break;
        }
    }
    private void ControlLines()
    {
        static ControlExposure Last(StudyRow row)=>row.Polls.LastOrDefault();
        Line("读取次数",r=>r.Polls.Length.ToString());
        Line("基础曝光模式",r=>Flag(Last(r).RawAuto));
        Line("基础曝光值（log₂ 秒）",r=>N(Last(r).RawLog2Seconds,"G4"));
        Line("扩展曝光模式",r=>Flag(Last(r).Auto));
        Line("曝光时间（毫秒）",r=>N(Last(r).ExposureMs,"F2"));
        Line("ISO 模式",r=>Flag(Last(r).IsoAuto));
        Line("ISO 读数",r=>N(Last(r).Iso,"F0"));
        Line("曝光补偿（EV）",r=>N(Last(r).Ev));
        Line("两种曝光模式是否一致",r=>Last(r) is {RawAuto:bool a,Auto:bool b}?a==b?"一致":"有差异":"未知");
        tip.Text="显示最后一次控件查询，每秒最多一次。横线表示没有读数。基础和扩展接口可能返回不同信息，"+
            "控件数值不代替每帧实际曝光和增益。";
    }

    internal static void Verify(StudyRow[] full,StudyRow[] missing,string folder)
    {
        bool closed=false;
        var view=new PanelView(full,missing,()=>closed=true);
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
        void Render(string name,int w,int h)
        {
            var surface=view.Surface;
            surface.Measure(new Size(w,h));surface.Arrange(new Rect(0,0,w,h));surface.UpdateLayout();
            Checks.Require(view.cells.Count==40 && view.cells.All(c=>c.DesiredSize.Width<=
                (Grid.GetColumn(c)==0?306:250) && c.ActualHeight>=20 && c.ActualHeight<=47),"geometry");
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(surface);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var file=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew);
            encoder.Save(file);
        }
        string[] names=["metadata","controls","rates","eyes","missing"];
        for (int i=0;i<4;i++)
        {
            Click(view.tabs[i]);
            Render(names[i],1120,740);
        }
        Click(view.toggle);
        Render(names[4],896,592);
        Checks.Require(view.cells.Count(c=>c.Text=="测量不足")==8,"missing pair display");
        Click(view.tabs[0]);
        Checks.Require(view.cells.Count(c=>c.Text=="未提供")==3,"missing metadata display");
        Click(view.toggle);
        Checks.Require(view.cells.All(c=>c.Text!="未提供"),"restore example");
        Click((Button)view.canvas.Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<Button>())
            .Single(b=>b.Content.ToString()=="关闭"));
        Checks.Require(closed,"close");
    }

    internal static void Demo(StudyRow[] full,StudyRow[] missing)
    {
        var w=new Window { Width=1140,Height=800,MinWidth=844,MinHeight=608,Background=Ink,
            Title="rightpad · 曝光与帧率对照（生成示例）",WindowStartupLocation=WindowStartupLocation.CenterScreen };
        w.Content=new PanelView(full,missing,w.Close).Surface;
        w.ShowDialog();
    }
}
