using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.JointStudy;

// One transient report or two generated examples. Hit areas scale with the surface.
internal sealed class Panel
{
    private static Brush BrushOf(uint rgb)=>new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    private static readonly Brush Ink=BrushOf(0x0b1824),Card=BrushOf(0x13293a),Alt=BrushOf(0x183145),
        Text=BrushOf(0xeff7fc),Soft=BrushOf(0xbcd1e1),Mint=BrushOf(0x68e1be),Sky=BrushOf(0x90d1ff),
        Gold=BrushOf(0xffcf88);
    private static readonly FontFamily Face=new("Microsoft YaHei UI, Segoe UI");
    private static readonly string[] Labels=["总览","双眼细节","缺测原因","连续性","曝光信息","帧与定位"];
    private readonly Viewbox surface=new(){Stretch=Stretch.Uniform};
    private readonly Canvas root=new(){Width=1160,Height=780,Background=Ink};
    private readonly Canvas body=new(){Width=1096,Height=580};
    private readonly Button[] tabs=new Button[Labels.Length];
    private readonly Button change,exit;
    private Report full,limited;
    private readonly bool observation;
    internal Viewbox Surface=>surface;
    internal void Clear()
    {
        full=limited=default;
        surface.Child=null;
        body.Children.Clear();
        root.Children.Clear();
    }
    private bool other;
    private int page;
    private Report Data=>other?limited:full;
    private EyeReport Eyes=>Data.Eyes;
    private static TextBlock Label(string text,int font,Brush brush,bool bold=false)=>new()
    {
        Text=text,FontFamily=Face,FontSize=font,Foreground=brush,VerticalAlignment=VerticalAlignment.Center,
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal
    };
    private static void Place(Canvas c,FrameworkElement element,int x,int y,int w,int h)
    {
        var host=new Grid {Width=w,Height=h};
        host.Children.Add(element);
        Canvas.SetLeft(host,x);Canvas.SetTop(host,y);
        c.Children.Add(host);
    }
    private static Button Control(string title,Action action)
    {
        var b=new Button {Content=title,Background=Alt,Foreground=Text,FontFamily=Face,
            FontSize=21,FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),
            Cursor=System.Windows.Input.Cursors.Hand};
        b.Click+=(_,_)=>action();
        return b;
    }
    internal Panel(Report report,Action close,bool generated=false):this(report,default,close,true,generated) {}
    internal Panel(Report full,Report limited,Action close,bool observation=false,bool generated=false)
    {
        this.full=full;this.limited=limited;
        this.observation=observation;
        surface.Child=root;
        Place(root,Label("曝光与双眼诊断",32,Text,true),32,12,300,58);
        Place(root,Label(observation && !generated?"4K 60    /    已结束，结果只在本窗口显示":"4K 60    /    生成示例，未使用摄像头",19,Gold),328,14,440,56);
        change=Control("",()=>{if(!observation){other=!other;Show();}});
        exit=Control("关闭",close);
        if(!observation) Place(root,change,726,14,236,56);
        Place(root,exit,974,14,154,56);
        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            tabs[i]=Control(Labels[i],()=>{page=index;Show();});
            Place(root,tabs[i],32+i*184,88,176,60);
        }
        Place(root,body,32,169,1096,580);
        Show();
    }

    private void Box(int x,int y,int w,int h,Brush bg,int radius=12)=>
        Place(body,new Border {Background=bg,CornerRadius=new CornerRadius(radius)},x,y,w,h);
    private void Write(string s,int x,int y,int w,int h,int size,Brush color,bool bold=false,bool center=false)
    {
        var label=Label(s,size,color,bold);
        label.TextAlignment=center?TextAlignment.Center:TextAlignment.Left;
        label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        if(label.DesiredSize.Width>w+.5 || label.DesiredSize.Height>h+.5)
        {
            if(!observation) throw new InvalidDataException("layout overflow "+s);
            // Keep unusual device readings inside their cell. Never include
            // a measurement in exception text from a live result tab.
            Place(body,new Viewbox { Child=label,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly },
                x,y,w,h);
            return;
        }
        Place(body,label,x,y,w,h);
    }
    private void Note(string a,string b)
    {
        Write(a,2,499,1090,36,20,Soft);
        Write(b,2,537,1090,36,20,Soft);
    }
    private static string N(double? x,int decimals=1)=>x?.ToString("F"+decimals)??"—";
    private static string Flag(bool? value)=>value switch {true=>"自动",false=>"手动",_=>"未提供"};
    private static string Metric(RangeStats r,int decimals)=>r.Count==0?"未提供":$"{N(r.Median,decimals)}   ({r.Count})";
    private static string Ratio(int n,int total)=>total>0?$"{n}   ({100d*n/total:F1}%)":"—";
    private void Table(string a,string b,string c,params (string Name,string A,string B)[] lines)
    {
        if(lines.Length>9) throw new InvalidDataException("row count");
        int h=480/(lines.Length+1);
        void Row(int index,string key,string left,string right)
        {
            bool header=index==0;
            int y=index*h;
            Box(0,y,1096,h,header?Alt:index%2==0?BrushOf(0x152e40):Card,0);
            Write(key,22,y,383,h,20,header?Sky:Soft,header);
            Write(left,411,y,326,h,21,header?Sky:Text,header,true);
            Write(right,747,y,338,h,21,header?Sky:Text,header,true);
        }
        Row(0,a,b,c);
        int n=0;
        foreach(var line in lines) Row(++n,line.Name,line.A,line.B);
    }

    private void Show()
    {
        change.Content=other?"看完整示例":"看缺测示例";
        for(int i=0;i<tabs.Length;i++)
        {
            tabs[i].Foreground=i==page?Ink:Text;
            tabs[i].Background=i==page?Mint:Alt;
        }
        body.Children.Clear();
        if(page<4 && !Eyes.Quality.Comparable) { Insufficient();return; }
        switch(page)
        {
            case 0: Overview();break;
            case 1: Detail();break;
            case 2: Causes();break;
            case 3: Continuity();break;
            case 4: ExposurePage();break;
            case 5: Timing();break;
        }
    }
    private void Tile(int index,string key,string value,Brush color)
    {
        int x=index*370;
        Box(x,0,356,123,Card);
        Write(key,x+22,11,318,36,20,Soft);
        Write(value,x+22,48,319,61,32,color,true);
    }
    private void Overview()
    {
        var q=Eyes.Quality;
        var p=Eyes.Signals.Pair;
        string direction=q.Direction switch { -1=>"左眼较暗",1=>"右眼较暗",_=>"无固定暗侧" };
        Tile(0,"双眼亮度差中位数",direction+"  "+N(q.Difference),Gold);
        Tile(1,"原方法双眼可测",$"{p.Band.Count} / {p.Count}",Sky);
        Tile(2,"方法 C 双眼可测",$"{p.C.Count} / {p.Count}",Mint);
        Box(0,143,1096,339,Card);
        Write("同一帧的双眼测量",24,152,470,48,24,Text,true);
        Write($"有效定位覆盖   {q.Coverage:F1}%",762,152,312,48,20,Soft,false,true);
        void Bar(int i,string title,int n,Brush color)
        {
            int y=215+63*i;
            Write(title,26,y,184,48,21,Text);
            Box(206,y+15,622,18,Ink,9);
            int width=(int)Math.Round(622d*n/p.Count);
            if(width>0) Box(206,y+15,width,18,color,9);
            Write(Ratio(n,p.Count),844,y,234,48,21,color,true,true);
        }
        Bar(0,"两种都可测",p.Both,Mint);
        Bar(1,"仅原方法",p.BandOnly,Sky);
        Bar(2,"仅方法 C",p.COnly,Gold);
        Bar(3,"两种都缺测",p.Neither,Soft);
        Note("先看两只眼睛都能量到多少次。每种方法各自计数，只有一只眼睛有读数时，双眼计为缺测。",
            (observation?"可测只表示有读数。":"这些数字来自生成图案，只表示有读数。")+"两种方法量的位置不同，不能直接拼接，也不能推算动作识别率。");
    }
    private void Insufficient()
    {
        var q=Eyes.Quality;
        var loss=Eyes.Loss;
        Tile(0,"有效双眼位置",$"{q.Count} / {loss.Requests}",Sky);
        Tile(1,"有效定位覆盖",N(q.Coverage)+"%",Gold);
        Tile(2,"最长定位间隔",N(q.GapMs/1000,2)+" 秒",Gold);
        Box(0,145,1096,335,Card);
        Write("测量不足，暂不比较两种方法",34,183,1020,64,30,Gold,true);
        Write("需要至少 20 对双眼位置，且连续有效时间覆盖达到 70%。",34,266,1020,49,23,Text);
        Write("可以查看「帧与定位」了解中断情况，或查看「曝光信息」中设备未提供的字段。",34,330,1020,49,22,Soft);
        if(observation) Note("本次双眼定位覆盖不足，无法可靠比较。空白字段不会用前一帧或控件数值代替。",
             "切换窗口或关闭即清空本次结果。");
        else Note("缺测示例模拟定位丢失和部分时间戳不可用。空白字段不会用前一帧或控件数值代替。",
             "切换到完整示例即可查看其他页面。");
    }

    private void Detail()
    {
        var q=Eyes.Quality;
        var a=q.Left!.Value;var b=q.Right!.Value;
        var l=Eyes.Signals.Left;var r=Eyes.Signals.Right;
        Table("有效定位中的读数","左眼","右眼",
            ("眼区亮度（0–255）",N(a.Light.Median),N(b.Light.Median)),
            ("明暗对比度",N(a.Contrast),N(b.Contrast)),
            ("边缘强度",N(a.Edge),N(b.Edge)),
            ("高频残差",N(a.Residual),N(b.Residual)),
            ("近黑 / 近白（%）",N(a.Black)+" / "+N(a.White),N(b.Black)+" / "+N(b.White)),
            ("两种都可测",Ratio(l.Both,l.Count),Ratio(r.Both,r.Count)),
            ("仅原方法",Ratio(l.BandOnly,l.Count),Ratio(r.BandOnly,r.Count)),
            ("仅方法 C",Ratio(l.COnly,l.Count),Ratio(r.COnly,r.Count)),
            ("两种都缺测",Ratio(l.Neither,l.Count),Ratio(r.Neither,r.Count)));
        Note("左右按模型侧别显示。前五项分别取中位数，亮度差按同一帧的两眼计算。高频残差也会受纹理影响。",
            "只要双眼定位有效、画面新鲜、测量区域完整，就会统计。原方法失测时仍保留这一帧。");
    }
    private void Causes()
    {
        var a=Eyes.Left;var b=Eyes.Right;
        string Count(int x)=>x.ToString();
        Table("原方法缺测时","左眼","右眼",
            ("缺测总数",Count(a.Total),Count(b.Total)),
            ("局部参考亮度不足",Count(a.LowReference),Count(b.LowReference)),
            ("可用的明暗差不足",Count(a.LowContrast),Count(b.LowContrast)),
            ("其余原因待分辨",Count(a.Other),Count(b.Other)),
            ("其中方法 C 可测",Count(a.AlsoMeasured),Count(b.AlsoMeasured)),
            ("眼区亮度 / 对比度",N(a.Light.Median)+" / "+N(a.Contrast.Median),N(b.Light.Median)+" / "+N(b.Contrast.Median)),
            ("逐帧曝光（毫秒）",Metric(a.Time,2),Metric(b.Time,2)),
            ("逐帧 ISO",Metric(a.Iso,0),Metric(b.Iso,0)),
            ("同帧有曝光和 ISO",Count(a.BothReported),Count(b.BothReported)));
        Note("先查原方法是否有至少四列达到亮度要求，再查其中能否找到四列达到明暗差要求。其余原因不猜测。",
            "后四项只看该眼原方法缺测的帧，括号为各项读数个数。曝光和 ISO 分别取中位数，不代表同一帧的组合。");
    }
    private void Continuity()
    {
        var s=Eyes.Signals;var p=s.Pair;var a=p.Band;var b=p.C;
        Table("同一方法连续测量","原方法","方法 C",
            ("左眼可测",Ratio(s.Left.Band.Count,p.Count),Ratio(s.Left.C.Count,p.Count)),
            ("右眼可测",Ratio(s.Right.Band.Count,p.Count),Ratio(s.Right.C.Count,p.Count)),
            ("双眼可测",Ratio(a.Count,p.Count),Ratio(b.Count,p.Count)),
            ("双眼连续至少四次的时点",a.Four.ToString(),b.Four.ToString()),
            ("双眼最长连续时间（秒）",N(a.LongestMs/1000,2),N(b.LongestMs/1000,2)),
            ("可比的相邻时点",a.Steps.ToString(),b.Steps.ToString()),
            ("相邻变化 P95 / 最大值",N(a.StepP95,2)+" / "+N(a.StepMax,2),N(b.StepP95,2)+" / "+N(b.StepMax,2)),
            ("仅 C 可测且原运动有共同两区","—",$"{s.COnlyTwoRegions} / {p.COnly}"));
        Note($"两种方法都可测时，差异中位数为 {N(p.DifferenceMedian,2)}，最大为 {N(p.DifferenceMax,2)}。差异与变化取两眼中较大的一侧，单位为眼宽百分点。",
            "缺测、断序或间隔超过 50 毫秒即重新计数。共同两区仅指当前帧，不能证明连续运动或动作方向。");
    }
    private void ExposurePage()
    {
        var m=Data.Frame;var c=m.Last;
        string gain=m.Analog.Count>0?N(m.Analog.Median,2)+" / "+N(m.Digital.Median,2):"未提供";
        Table("读数来源分开显示","逐帧中位数","末次控件查询",
            ("曝光时间（毫秒）",Metric(m.Time,2),N(c.ExposureMs,2)),
            ("ISO",Metric(m.Iso,0),N(c.Iso,0)),
            ("模拟 / 数字增益",gain,"—"),
            ("曝光模式（基础 / 扩展）","—",Flag(c.RawAuto)+" / "+Flag(c.Auto)),
            ("ISO 模式 / 曝光补偿 EV","—",Flag(c.IsoAuto)+" / "+N(c.Ev)),
            ("曝光与 ISO 同帧齐全 / 新鲜帧",$"{m.BothReported} / {Data.Rate.FreshFrames}","—"),
            ("曝光超过帧周期的帧数",m.Time.Count>0?m.OverPeriod.ToString():"未提供","—"),
            ("画面亮度 / 波动",N(Data.Light.Median)+" / "+N(Data.Light.Swing),"—"),
            ("控件查询次数","—",m.Polls.ToString()));
        Note("括号为有效帧数。控件读数可能与逐帧信息不同。未提供的字段不会推算，横线表示无对应读数。",
            "超期指比协商帧周期长 0.1 毫秒以上。亮度波动取画面采样的 P95 减 P5，无法单独判断灯光频闪。");
    }
    private void Timing()
    {
        var r=Data.Rate;var l=Eyes.Loss;
        Table("预热 1 秒，统计 15 秒","项目","本次读数",
            ("协商格式",Data.Mode.Subtype,N(r.FormatHz,2)+" 帧 / 秒"),
            ("画面速度（帧 / 秒）","源时间戳 / 送达",N(r.Source.Hz,2)+" / "+N(r.Delivery.Hz,2)),
            ("时间戳","缺失 / 重复",$"{r.MissingSource} / {r.RepeatedSource}"),
            ("画面送达","新鲜帧 / 总帧数",$"{r.FreshFrames} / {r.Frames}"),
            ("定位回包","有效 / 收到",$"{Eyes.Quality.Count} / {l.Requests}"),
            ("画面中断 / 定位跳号","次数",$"{Data.CaptureBreaks} / {l.Skipped}"),
            ("定位缺失","未找到脸 / 眼区不全",$"{l.Face} / {l.Site}"),
            ("定位被排除","源时间无效 / 过龄",$"{l.Source} / {l.Age}"),
            ("位置与重新定位","越界 / 位置异常 / 等待稳定",$"{l.Bounds} / {l.Movement} / {l.Recovering}"));
        Note("并非每一帧都安排定位。只有收到的定位回包进入分母，定位跳号按发生次数统计。",
            "同一回包只计一次排除原因。画面中断包含采集跳号、长间隔或源时间异常，不等于实际丢帧数。");
    }

    internal static void Demo(Report full,Report limited)
    {
        var window=new Window
        {
            Title="rightpad · 曝光与双眼诊断（生成示例）",Background=Ink,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Width=Math.Min(1180,SystemParameters.WorkArea.Width),
            Height=Math.Min(832,SystemParameters.WorkArea.Height)
        };
        window.Content=new Panel(full,limited,window.Close).surface;
        window.ShowDialog();
    }
    internal static void Verify(Report full,Report limited,string folder)
    {
        bool closed=false;
        var view=new Panel(full,limited,()=>closed=true);
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
        void Draw(string name,bool save)
        {
            int w=view.other?928:1160,h=view.other?624:780;
            var root=view.surface;
            root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
            var labels=view.body.Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<TextBlock>()).ToArray();
            bool Has(string match)=>labels.Any(t=>t.Text.Contains(match,StringComparison.Ordinal));
            if(labels.Length<8 || view.tabs.Any(b=>b.ActualHeight<50) ||
                view.other && view.page<4 && !Has("测量不足") ||
                view.page==4 && labels.Count(t=>t.Text=="未提供")!=(view.other?4:0) ||
                !view.other && view.page==0 && !Has("仅方法 C"))
                throw new InvalidDataException("unexpected panel "+name);
            if(!save) return;
            var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            image.Render(root);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var output=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew);
            encoder.Save(output);
        }
        string[] pages=["overview","eyes","methods","continuity","exposure","timing"];
        for(int n=0;n<2;n++)
        {
            for(int i=0;i<pages.Length;i++)
            {
                Click(view.tabs[i]);
                Draw(n==0?pages[i]:"limited",n==0 || i==0);
            }
            Click(view.change);
        }
        Click(view.tabs[0]);Draw("restore",false);
        Click(view.exit);
        if(!closed || view.other || view.page!=0) throw new InvalidDataException("UI controls");
    }
}
