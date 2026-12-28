using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Rightpad.Face.NightStudy;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightWatch;

// Only a deliberate result-page click can pass the fixed summary to the launcher.
internal sealed class ReportView
{
    private static Brush ColorOf(uint rgb)=>new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    private static readonly Brush Ink=ColorOf(0x091824),Card=ColorOf(0x122B3F),Raised=ColorOf(0x193850),
        Paper=ColorOf(0xEFF7FF),Muted=ColorOf(0xBCD0DD),Sky=ColorOf(0x90D2FF),
        Mint=ColorOf(0x76E6C3),Amber=ColorOf(0xFFCE86);
    private static readonly FontFamily Font=new("Microsoft YaHei UI, Segoe UI");
    private static readonly string[] pages=["自动分析","曝光与帧率","双眼画质","两种方法"];
    private readonly Viewbox surface=new() { Stretch=Stretch.Uniform };
    private readonly Canvas root=new() { Width=1160,Height=780,Background=Ink };
    private readonly Canvas content=new() { Width=1096,Height=600 };
    private readonly Button[] tabs=new Button[4];
    private readonly Button close,share;
    internal const string ShareLabel="把结论和数字交给助手";
    internal const string CloseLabel="关闭，不发送";
    private int page;
    private Results data;
    private bool cleared;
    internal Viewbox Surface=>surface;

    internal void Clear()
    {
        cleared=true;
        share.IsEnabled=false;
        data=default;
        surface.Child=null;
        content.Children.Clear();
        root.Children.Clear();
    }

    private static void Place(Canvas area,FrameworkElement element,int x,int y,int width,int height)
    {
        var host=new Grid {Width=width,Height=height};
        host.Children.Add(element);
        Canvas.SetLeft(host,x);Canvas.SetTop(host,y);
        area.Children.Add(host);
    }

    private static Button ButtonOf(string text,Action action)
    {
        var button=new Button { Content=text,Background=Raised,Foreground=Paper,FontFamily=Font,FontSize=22,
            FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand };
        button.Click+=(_,_)=>action();
        return button;
    }
    private static void Label(Canvas parent,string text,int x,int y,int w,int h,int size,Brush color,
        bool bold=false,bool center=false)
    {
        var block=new TextBlock {Text=text,FontFamily=Font,FontSize=size,Foreground=color,
            VerticalAlignment=VerticalAlignment.Center,TextAlignment=center?TextAlignment.Center:TextAlignment.Left,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
        block.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        if(block.DesiredSize.Width>w+.5 || block.DesiredSize.Height>h+.5)
            Place(parent,new Viewbox{Child=block,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly},x,y,w,h);
        else Place(parent,block,x,y,w,h);
    }
    private void Write(string text,int x,int y,int w,int h,int size,Brush color,bool bold=false,bool center=false)
        =>Label(content,text,x,y,w,h,size,color,bold,center);

    internal ReportView(Results result,Action leave,bool fixture,Action<Results>? submit=null)
    {
        data=result;
        surface.Child=root;
        TextElement.SetFontFamily(root,Font);
        Label(root,"夜间成像对照",32,11,240,61,32,Paper,true);
        Label(root,fixture?"构造示例   /   未使用摄像头":"仅提交三档结论和统计，不传图像",265,8,363,32,19,Amber);
        Label(root,"提交后可能留在当前聊天记录中",265,40,363,32,19,Muted);
        share=ButtonOf(ShareLabel,()=>{ if(!cleared && share!.IsEnabled) submit?.Invoke(data); });
        share.IsEnabled=submit!=null;
        share.Focusable=false;
        share.Background=Mint;
        share.Foreground=Ink;
        share.PreviewMouseDown+=(_,e)=>{if(e.ClickCount>1) e.Handled=true;};
        Place(root,share,633,14,292,58);
        close=ButtonOf(CloseLabel,leave);
        Place(root,close,938,14,190,58);
        for(int i=0;i<tabs.Length;i++)
        {
            int target=i;
            tabs[i]=ButtonOf(pages[i],()=>{page=target;Show();});
            Place(root,tabs[i],32+i*278,91,262,62);
        }
        Place(root,content,32,170,1096,600);
        Show();
    }

    private void Box(int x,int y,int w,int h,Brush color,int radius=10)=>
        Place(content,new Border {Background=color,CornerRadius=new CornerRadius(radius)},x,y,w,h);
    private static string N(double? v,int places=1)=>v?.ToString("F"+places)??"—";
    private static string Stat(RangeStats s,int p=1)=>s.Count==0?"未提供":N(s.Median,p);
    private static string Lr(StageResult s,Func<EyeStats,double?> get)=>
        s.Eyes is { Left:{} l,Right:{} r } ? N(get(l))+"  /  "+N(get(r)):"测量不足";
    private void Show()
    {
        if(cleared) return;
        for(int i=0;i<4;i++)
        {
            tabs[i].Background=i==page?Mint:Raised;
            tabs[i].Foreground=i==page?Ink:Paper;
        }
        content.Children.Clear();
        switch(page)
        {
            case 0:Overview();break;
            case 1:Exposure();break;
            case 2:Quality();break;
            case 3:Availability();break;
        }
    }

    private void Overview()
    {
        var note=Analysis.Explain(data);
        Write(note.Headline,0,0,1096,54,30,Paper,true);
        for(int i=0;i<3;i++)
        {
            int x=i*370;
            var s=data[i];
            Box(x,69,356,248,Card,14);
            Write($"4K  {s.Fps} 帧档",x+20,78,202,48,26,Mint,true);
            Write($"送达 {N(s.Rate.Delivery.Hz)}",x+217,78,125,48,19,Muted);
            Write(Analysis.Enough(s)?$"曝光 {Stat(s.Exposure.TimeMs,2)} ms   /   ISO {Stat(s.Exposure.Iso,0)}":
                $"同帧曝光与 ISO   {s.Limit.Paired} / {s.Rate.FreshFrames}",
                x+20,125,322,34,20,Paper,true);
            Write(s.Limit.Finding,x+20,161,325,34,19,Analysis.Enough(s)?Muted:Amber);
            if(s.Eyes is {Left:{} left,Right:{} right})
            {
                void Bar(int y,string side,double level,Brush brush)
                {
                    Write(side,x+20,y,59,37,19,Muted);
                    Box(x+82,y+12,170,13,Ink,5);
                    int width=(int)Math.Round(level/255*170);
                    if(width>0) Box(x+82,y+12,width,13,brush,5);
                    Write(N(level),x+264,y,80,37,20,brush,true,true);
                }
                Bar(209,"左眼",left.Light.Median!.Value,Amber);
                Bar(254,"右眼",right.Light.Median!.Value,Sky);
            }
            else
            {
                Write("双眼测量不足",x+20,209,314,37,21,Amber,true);
                Write($"有效覆盖 {s.Eyes.Coverage:F1}%",x+20,254,314,37,20,Muted);
            }
        }
        Box(0,335,1096,191,Card);
        void Finding(int index,string title,string text)
        {
            int y=340+index*60;
            Write(title,20,y,110,58,21,Mint,true);
            Write(text,140,y,938,58,20,Paper);
        }
        Finding(0,"曝光",note.Exposure);
        Finding(1,"眼区",note.Eyes);
        Finding(2,"可测性",note.Signals);
        Write("仅点右上方绿色按钮才提交曝光、帧率、双眼画质与可测统计。切换窗口或满 5 分钟会清空。",0,536,1096,44,19,Muted);
    }

    private void Table(string heading,string first,string second,params (string Label,Func<StageResult,string> Value)[] rows)
    {
        int h=486/(rows.Length+1);
        for(int n=0;n<=rows.Length;n++)
        {
            Box(0,n*h,1096,h,n==0?Raised:n%2==0?ColorOf(0x102537):Card,0);
            Write(n==0?heading:rows[n-1].Label,18,n*h,335,h,20,n==0?Mint:Muted,n==0);
            for(int i=0;i<3;i++)
            {
                var s=data[i];
                string text=n==0?$"4K  {s.Fps} 帧档":rows[n-1].Value(s);
                var color=n==0?Mint:text is "未提供" or "测量不足" or "冲突" or "更改"?Amber:Paper;
                Write(text,356+i*246,n*h,246,h,20,color,n==0,true);
            }
        }
        Write(first,0,496,1096,39,19,Muted);
        Write(second,0,538,1096,39,19,Muted);
    }

    private void Exposure()=>Table("逐帧数据与控件分开",
        "接近帧周期指曝光达到周期的 90% 至周期加 0.1 毫秒。高 ISO 采用 6400 作比较参考，不推断设备极限。",
        "快门和 ISO 分别取中位数。仅同帧齐全的读数用于联合计数。末次控件读数不能代替帧信息。",
        ("曝光时间 / 帧周期（毫秒）",s=>Stat(s.Exposure.TimeMs,2)+" / "+N(s.Rate.FrameMs,2)),
        ("逐帧 ISO",s=>Stat(s.Exposure.Iso,0)),
        ("曝光与 ISO 齐全 / 有效帧",s=>$"{s.Limit.Paired} / {s.Rate.FreshFrames}"),
        ("接近帧周期 / 其中高 ISO",s=>s.Exposure.TimeMs.Count==0?"未提供":$"{s.Limit.NearPeriod} / "+(s.Limit.Paired==0?"—":s.Limit.BothHigh.ToString())),
        ("曝光超过帧周期的帧数",s=>s.Exposure.TimeMs.Count==0?"未提供":s.Limit.OverPeriod.ToString()),
        ("曝光模式（控件）",s=>s.Limit.Mode),
        ("末次控件曝光（毫秒） / ISO",s=>N(s.LastControl.ExposureMs,2)+" / "+N(s.LastControl.Iso,0)),
        ("源时间 / 实际送达（帧/秒）",s=>N(s.Rate.Source.Hz)+" / "+N(s.Rate.Delivery.Hz)),
        ("缺失 / 重复源时间 / 送达长间隔",s=>$"{s.Rate.MissingSource} / {s.Rate.RepeatedSource} / {s.Rate.Delivery.Gaps}"));

    private void Quality()=>Table("眼区均按左眼 / 右眼排列",
        "双眼位置至少 20 对且连续有效覆盖达 70% 才显示比较。亮度差取同帧绝对差的中位数。",
        "边缘和高频残差会受噪声影响。全图波动取亮度的第 95 与第 5 百分位之差，无法单独判断灯光频闪。",
        ("全图亮度 / 波动",s=>Stat(s.Light)+" / "+N(s.Light.Swing)),
        ("有效双眼位置 / 覆盖",s=>$"{s.Eyes.Count} / {s.Eyes.Coverage:F1}%"),
        ("最长定位间隔（毫秒）",s=>N(s.Eyes.GapMs)),
        ("暗侧 / 同帧亮度差",s=>s.Eyes.Comparable?Analysis.Side(s.Eyes.Direction)+" / "+N(s.Eyes.Difference):"测量不足"),
        ("眼区亮度（0–255）",s=>Lr(s,x=>x.Light.Median)),
        ("对比度",s=>Lr(s,x=>x.Contrast)),
        ("边缘强度",s=>Lr(s,x=>x.Edge)),
        ("高频残差",s=>Lr(s,x=>x.Residual)),
        ("近黑比例（%）",s=>Lr(s,x=>x.Black)));

    private static string Counts(StageResult s,MethodRow m)=>s.Eyes.Comparable?
        $"{m.Both} / {s.Methods.Count}  ({100d*m.Both/s.Methods.Count:F1}%)":"测量不足";
    private static string Sides(StageResult s,MethodRow m)=>s.Eyes.Comparable?$"{m.Left} / {m.Right}":"测量不足";
    private static string SpanOf(StageResult s,MethodRow m)=>s.Eyes.Comparable?
        $"{m.Four} / {m.LongestMs/1000:F2} 秒":"测量不足";
    private void Availability()=>Table("相同画面和位置",
        "连续计数从同一方法第 4 对起算，失测或间隔超过 50 毫秒即中断。跨档优先看占比和时长。",
        "反光或条纹可能造成误读。两种方法分别统计，可测次数不能说明动作识别准确率。",
        ("原方法    双眼可测 / 有效位置",s=>Counts(s,s.Methods.Original)),
        ("方法 C    双眼可测 / 有效位置",s=>Counts(s,s.Methods.C)),
        ("原方法    左眼 / 右眼可测",s=>Sides(s,s.Methods.Original)),
        ("方法 C    左眼 / 右眼可测",s=>Sides(s,s.Methods.C)),
        ("原方法    连续计数 / 最长时长",s=>SpanOf(s,s.Methods.Original)),
        ("方法 C    连续计数 / 最长时长",s=>SpanOf(s,s.Methods.C)));


    // Only called in the isolated model checks with generated featureless bars.
    // Exercise every page offscreen. No rendering to disk or exception payloads.
    internal static void Verify(Results sample)
    {
        bool closed=false;
        var view=new ReportView(sample,()=>closed=true,true);
        static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
        try
        {
            for(int tab=0;tab<4;tab++)
            {
                Click(view.tabs[tab]);
                view.surface.Measure(new Size(1160,780));
                view.surface.Arrange(new Rect(0,0,1160,780));
                view.surface.UpdateLayout();
                var labels=view.content.Children.OfType<Grid>().SelectMany(g=>g.Children.Cast<UIElement>())
                    .Select(child=>child is Viewbox box?box.Child:child).OfType<TextBlock>();
                if(view.page!=tab || tab==0 && labels.Count(label=>label.Text=="双眼测量不足")!=3 ||
                    tab>=2 && !labels.Any(label=>label.Text=="测量不足"))
                    throw new InvalidDataException("incomplete generated report");
            }
            Click(view.close);
        }
        finally { view.Clear(); }
        if(!closed || view.data!=default || view.Surface.Child!=null || view.content.Children.Count!=0)
            throw new InvalidDataException("generated report retained");
    }
}
