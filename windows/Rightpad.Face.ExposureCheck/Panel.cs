using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.ExposureCheck;

// A viewer for the built-in examples. No start, capture or submission action.
internal sealed class Panel
{
    private static Brush Rgb(uint n)=>new SolidColorBrush(Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n));
    private static readonly Brush Ink=Rgb(0x091824),Card=Rgb(0x122B3F),Raised=Rgb(0x1B3B53),
        Text=Rgb(0xF3F9FF),Muted=Rgb(0xB6CDDB),Sky=Rgb(0x93D4FF),Mint=Rgb(0x79E6BC),Amber=Rgb(0xFFD189);
    private static readonly FontFamily Font=new("Microsoft YaHei UI, Segoe UI");
    private const int Width=1100,Height=740;
    private readonly Canvas root=new(){Width=Width,Height=Height,Background=Ink};
    private readonly Viewbox surface=new(){Stretch=Stretch.Uniform};
    private readonly Report[] data;
    private readonly Button toggle,next,close;
    private int index;
    private bool details;

    private Panel(Report[] data,Action leave)
    {
        this.data=data;
        surface.Child=root;
        toggle=MakeButton("诊断明细",()=>{details=!details;Show();});
        next=MakeButton("下个示例",()=>{index=(index+1)%data.Length;details=false;Show();});
        close=MakeButton("关闭",leave);
        Show();
    }

    private static Button MakeButton(string label,Action action)
    {
        var button=new Button{Content=label,Background=Raised,Foreground=Text,BorderThickness=new Thickness(0),
            FontFamily=Font,FontSize=22,FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand};
        button.Click+=(_,_)=>action();
        return button;
    }
    private void Place(FrameworkElement element,int x,int y,int w,int h)
    {
        element.Width=w;element.Height=h;
        Canvas.SetLeft(element,x);Canvas.SetTop(element,y);root.Children.Add(element);
    }
    private void Box(int x,int y,int w,int h,Brush fill,int radius=12)=>
        Place(new Border{Background=fill,CornerRadius=new CornerRadius(radius)},x,y,w,h);
    private void Label(string text,int x,int y,int w,int h,int size,Brush color,bool bold=false,bool center=false)
    {
        var block=new TextBlock{Text=text,Foreground=color,FontSize=size,FontFamily=Font,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            TextAlignment=center?TextAlignment.Center:TextAlignment.Left};
        block.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        if(block.DesiredSize.Width>w+.5 || block.DesiredSize.Height>h+.5)
            throw new InvalidDataException("text overflow "+text);
        Place(block,x,y+(int)((h-block.DesiredSize.Height)/2),w,(int)Math.Ceiling(block.DesiredSize.Height));
    }

    private static string State(Mode mode)=>mode switch
    {
        Mode.On=>"开", Mode.Off=>"关", Mode.Changed=>"发生切换", Mode.Conflict=>"读数冲突", _=>"未知"
    };
    private static Brush Tint(Mode mode)=>mode switch { Mode.On=>Mint, Mode.Off=>Sky,_=>Amber };
    private void Show()
    {
        root.Children.Clear();
        Label("自动曝光检查",30,14,220,60,30,Text,true);
        Label($"离线示例  {index+1} / {data.Length}    ·    未使用摄像头",254,14,355,60,20,Amber,true);
        toggle.Content=details?"返回总览":"诊断明细";
        Place(toggle,614,14,154,60);
        Place(next,780,14,154,60);
        Place(close,946,14,124,60);
        var r=data[index];
        if(details) Details(r);else Overview(r);
        string source=r.Path.Kind==StreamKind.VideoRecord?"录像流":"预览流";
        var mode=r.Path.Source;
        Label($"构造输入    ·    {source}    4K    {mode.Numerator}/{mode.Denominator} 帧/秒    ·    {mode.Subtype}  →  {r.Path.Delivered}",
            34,681,706,44,18,Muted);
        Label("只演示读数，不更改相机设置",742,681,332,44,18,Muted,false,true);
    }

    private void Row(int row,string title,string[] cells,bool header=false,Mode[]? modes=null)
    {
        int height=details?36:47;
        int y=(details?163:300)+row*height;
        if(row%2==0) Box(30,y,1040,height,Raised,0);
        bool highlight=modes!=null;
        Brush color=header?Sky:Text;
        Label(title,54,y,424,height,details?19:21,color,header||highlight);
        for(int i=0;i<3;i++)
            Label(cells[i],485+i*191,y,191,height,details?19:21,modes==null?color:Tint(modes[i]),header||highlight,true);
    }

    private void Overview(Report r)
    {
        var mode=r.Observed;
        Box(30,96,1040,180,Card);
        Box(30,108,6,156,Tint(mode.State),3);
        Label("模拟结果   ·   15 秒",60,113,400,36,20,Muted);
        Label("自动曝光   "+State(mode.State),58,146,444,65,42,Tint(mode.State),true);
        Label($"读到开关状态   {mode.Known} / {mode.Polls} 次",60,215,400,40,21,Text);
        Box(480,120,1,132,Raised,0);
        Label("逐帧信息",512,113,520,36,20,Muted);
        int pairs=r.Early.Valid.Paired+r.Late.Valid.Paired;
        Label($"同帧有曝光和 ISO    {pairs} / {r.Early.Fresh+r.Late.Fresh}",510,152,540,54,27,Text,true);
        string note=mode.State switch
        {
            Mode.Unknown=>"没有开关读数，不能用快门或 ISO 猜测。",
            Mode.Conflict=>"两个控件的报告不一致，无法确认开关。",
            Mode.Changed=>"同一控件先后报过开和关，分段结果见下方。",
            _ when mode.Known<mode.Polls=>"仅表示读到的状态，部分查询没有返回结果。",
            _=>"开关由曝光控件报告，和逐帧读数分开。"
        };
        Label(note,512,215,541,40,20,Muted);
        var all=r.Parts;
        Box(30,300,1040,282,Card);
        Row(0,"同一条流的三个时段",["预热 1 秒","前 4 秒","后 11 秒"],true);
        var modes=all.Select(p=>p.Controls.State).ToArray();
        Row(1,"自动曝光",modes.Select(State).ToArray(),modes:modes);
        Row(2,"时间有效的帧数",all.Select(p=>p.Fresh.ToString()).ToArray());
        Row(3,"有曝光时间",all.Select(p=>p.Valid.Time.ToString()).ToArray());
        Row(4,"有 ISO",all.Select(p=>p.Valid.Iso.ToString()).ToArray());
        Row(5,"同一帧两项齐全",all.Select(p=>p.Valid.Paired.ToString()).ToArray());
        Label(r.Finding,36,593,1030,44,22,Sky,true);
        Label("上方结论不含预热。示例只检查开关和读数，无法比较开关前后的眼部画质。",36,638,1030,36,19,Muted);
    }

    private static string Pair(Totals t)=>$"{t.Time} / {t.Iso}";
    private static string Both(Segment p,FieldState key)=>$"{p.Time[key]} / {p.Iso[key]}";
    private void Details(Report r)
    {
        Label("诊断明细",32,91,200,56,28,Text,true);
        Label("前两行显示开、关次数。字段统计包含时间无效的帧，最后一行只计有效帧。",226,91,842,56,19,Muted);
        Box(30,163,1040,504,Card);
        Row(0,"分段计数",["预热 1 秒","前 4 秒","后 11 秒"],true);
        int row=0;
        void Add(string title,Func<Segment,string> value)=>Row(++row,title,r.Parts.Select(value).ToArray());
        Add("基础控件    开 / 关",p=>$"{p.Controls.Basic.On} / {p.Controls.Basic.Off}");
        Add("扩展控件    开 / 关",p=>$"{p.Controls.Extended.On} / {p.Controls.Extended.Off}");
        Add("控件冲突 / 跨段未计",p=>$"{p.Controls.Disagreements} / {p.Crossing}");
        Add("送达 / 缺时间 / 重复时间",p=>$"{p.Received} / {p.Unstamped} / {p.Repeated}");
        Add("帧属性    为空 / 读取异常",p=>$"{p.Root[CaptureState.NoProperties]} / {p.Root[CaptureState.PropertiesError]}");
        Add("子表    缺失 / 异常 / 类型不符",p=>$"{p.Root[CaptureState.Missing]} / {p.Root[CaptureState.Error]} / {p.Root[CaptureState.WrongType]}");
        Add("字段缺失    曝光 / ISO",p=>Both(p,FieldState.Missing));
        Add("读取异常    曝光 / ISO",p=>Both(p,FieldState.Error));
        Add("类型不符    曝光 / ISO",p=>Both(p,FieldState.WrongType));
        Add("数值无效    曝光 / ISO",p=>Both(p,FieldState.Invalid));
        Add("封包前有值    曝光 / ISO",p=>Pair(p.Before));
        Add("接收后有值    曝光 / ISO",p=>Pair(p.After));
        Add("有效帧有值    曝光 / ISO",p=>Pair(p.Valid));
    }

    internal static void Demo(Report[] reports)
    {
        var win=new Window{Title="自动曝光检查 · 仅构造演示",Background=Ink,
            Width=Math.Min(Width+20,SystemParameters.WorkArea.Width),Height=Math.Min(Height+52,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        win.Content=new Panel(reports,win.Close).surface;
        win.ShowDialog();
    }

    internal static void Verify(Report[] reports,string folder)
    {
        bool done=false;
        var view=new Panel(reports,()=>done=true);
        static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
        for(int i=0;i<reports.Length;i++)
        {
            for(int page=0;page<2;page++)
            {
                foreach(int width in new[]{Width,880})
                {
                    int height=width*Height/Width;
                    view.surface.Measure(new Size(width,height));
                    view.surface.Arrange(new Rect(0,0,width,height));
                    view.surface.UpdateLayout();
                    var labels=view.root.Children.OfType<TextBlock>().Select(t=>t.Text).ToArray();
                    Checks.Require(i==view.index && view.details==(page==1) &&
                        labels.Any(s=>s.Contains("未使用摄像头")) && view.next.ActualHeight==60 &&
                        (page==0?labels.Contains("自动曝光   "+State(reports[i].Observed.State)) &&
                            labels.Contains(reports[i].Finding):labels.Contains("接收后有值    曝光 / ISO")),"display");
                    if(width!=Width || (page==1 ? i!=7 : i is not (0 or 1 or 2 or 4 or 6))) continue;
                    var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                    image.Render(view.surface);
                    var encoder=new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(image));
                    string name=page==1?"detail":((Example)i).ToString();
                    using var file=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew);
                    encoder.Save(file);
                }
                Click(view.toggle);
            }
            Click(view.toggle);
            Click(view.next);
        }
        Click(view.close);
        Checks.Require(done && view.index==0 && !view.details,"close and reset");
        Console.WriteLine("PASS 32 offscreen states, six views, navigation, reset, close");
    }
}
