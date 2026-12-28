using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.ExposurePair;


internal sealed partial class Panel
{
    private static Brush Rgb(uint n)=>new SolidColorBrush(Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n));
    private static readonly Brush Ink=Rgb(0x091824),Card=Rgb(0x122B3F),Raised=Rgb(0x1B3B53),
        Text=Rgb(0xF3F9FF),Muted=Rgb(0xB6CDDB),Sky=Rgb(0x93D4FF),Mint=Rgb(0x79E6BC),Amber=Rgb(0xFFD189);
    private static readonly FontFamily Font=new("Microsoft YaHei UI, Segoe UI");
    private const int Width=1180,Height=780;
    private readonly Canvas root=new(){Width=Width,Height=Height,Background=Ink};
    private readonly Viewbox surface=new(){Stretch=Stretch.Uniform};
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

    private readonly List<WriteableBitmap> images=[];
    private readonly Action<Scene> load;
    private readonly Action<bool> leave;
    private Selection page;
    private Scene scene;
    private Comparison? pair;
    private Handoff? handoff;
    private enum Selection { Pictures, Numbers }
    private Panel(Action<Scene> load,Action<bool> leave)
    {
        this.load=load;this.leave=leave;
        surface.Child=root;
        Home();
    }

    private void ButtonAt(string title,int x,int y,int w,Action action,bool primary=false)
    {
        var button=MakeButton(title,action);
        if(primary) { button.Foreground=Ink;button.Background=Mint; }
        Place(button,x,y,w,62);
    }

    private void Clear()
    {
        foreach(var image in images)
            image.WritePixels(new Int32Rect(0,0,Detail.Width,Detail.Height),
                new byte[Detail.Width*Detail.Height*4],Detail.Width*4,0);
        images.Clear();
        root.Children.Clear();
    }

    private void Head(string title)
    {
        Label(title,32,12,420,68,31,Text,true);
        Label("离线演示    ·    无摄像头",889,16,256,56,20,Amber,true,true);
    }

    private void Home()
    {
        Clear();Head("夜间曝光对照");
        Box(32,100,1116,445,Card);
        Label("开和关，哪一档更看得清眼睑？",76,129,1020,80,40,Text,true);
        Label("保持 4K60 和同一机位。两档各预热 1 秒、统计 4 秒。",78,216,1020,50,25,Mint,true);
        string[] steps=["1     先测原来的设置，再切换一次自动曝光。","2     核对原设置已经恢复，再显示两眼的放大图和分侧读数。",
            "3     可以看明细，也可以直接关闭。无需记数字或截图。"];
        for(int i=0;i<3;i++) Label(steps[i],80,292+66*i,1010,58,23,Text);
        Label("仅使用程序生成的图案和虚拟设置。演示不会改相机、发送数据或保存图像。",42,562,1100,70,22,Amber);
        ButtonAt("开始模拟对照",32,667,764,()=>load(Scene.Lift),true);
        ButtonAt("关闭",810,667,338,()=>leave(false));
    }

    private void Discard()
    {
        Clear();handoff?.Dispose();handoff=null;pair=null;
    }
    private void Running()
    {
        Discard();Head("正在模拟对照");
        Label("两档使用相同的 4K60 构造图案和计时",48,252,1084,88,34,Text,true,true);
        Label("自动与手动都完成后，先检查虚拟设置是否已恢复。",48,357,1084,64,24,Mint,false,true);
        ButtonAt("停止并丢弃",320,602,540,()=>leave(false));
    }
    private void Ready(Comparison data,Scene choice)
    {
        Discard();
        scene=choice;pair=data;page=Selection.Pictures;
        handoff=new(data,Environment.TickCount64);
        Draw();
    }
    private void Draw()
    {
        Clear();
        var data=pair!;
        bool pictures=page==Selection.Pictures;
        Head("夜间曝光对照");
        Label($"示例 {(int)scene+1} / 5     ·     4K60     ·     虚拟设置已恢复",380,16,490,56,20,Sky,true,true);
        if(pictures) Pictures(data); else Numbers(data);
        Label("模拟提交仅含模式顺序、帧率、曝光参数、两眼画质和可测次数。图片不提交，关闭即丢弃。",36,618,1110,55,20,Muted);
        ButtonAt(pictures?"分侧明细":"放大对照",32,685,218,()=>
        {
            page=pictures?Selection.Numbers:Selection.Pictures;Draw();
        });
        ButtonAt("下个示例",264,685,204,()=>load((Scene)(((int)scene+1)%5)));
        ButtonAt("关闭，不发送",482,685,268,()=>leave(false));
        ButtonAt("模拟交给助手并关闭",764,685,384,()=>leave(true),true);
    }

    private void Crop(byte[]? data,int x,int y)
    {
        if(data==null)
        {
            Box(x+12,y+6,336,168,Ink);
            Label("无可用画面",x,y,360,180,22,Muted,false,true);return;
        }
        var bitmap=new WriteableBitmap(Detail.Width,Detail.Height,96,96,PixelFormats.Bgra32,null);
        bitmap.WritePixels(new Int32Rect(0,0,Detail.Width,Detail.Height),data,Detail.Width*4,0);
        images.Add(bitmap);
        var image=new Image{Source=bitmap,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
        Place(image,x+12,y+6,336,168);
    }

    private void Pictures(Comparison data)
    {
        Label("同倍率放大   ·   不补亮",44,80,310,50,20,Muted);
        Label("左眼",367,80,360,50,23,Text,true,true);
        Label("右眼",758,80,360,50,23,Text,true,true);
        void Strip(Result r,int y,Brush color)
        {
            var q=r.Quality;
            Box(32,y,1116,206,Card);Box(32,y+12,5,182,color,2);
            Label(r.Profile.Auto?"自动曝光   开":"自动曝光   关",60,y+12,298,52,29,color,true);
            string level=q.Comparable?$"左  {q.Left!.Value.Light.Median:0.0}     右  {q.Right!.Value.Light.Median:0.0}":"眼位覆盖不足";
            Label("亮度中位数",60,y+73,288,36,19,Muted);
            Label(level,60,y+110,302,43,22,Text,true);
            Label($"眼位覆盖    {q.Coverage:0.0}%",60,y+156,300,36,18,Muted);
            Crop(r.Image?.Left,367,y+13);Crop(r.Image?.Right,758,y+13);
        }
        Strip(data.Auto,134,Mint);Strip(data.Manual,352,Sky);
        string tip=!data.Suitable?"眼位不足，不能比较两档。缺失一栏不按零次计算。":
            data.Auto.Image==null || data.Manual.Image==null?"缺少同期画面，请勿根据亮度判断清晰度。":
            "观察暗侧边界和亮侧反光。中段单帧不能证明动作清晰，图案不代表真人效果。";
        Label(tip,36,569,1110,48,22,data.Suitable?Text:Amber,true);
    }

    private void Numbers(Comparison data)
    {
        var a=data.Auto;var m=data.Manual;
        int row=0;
        void Line(string name,string[] values,bool highlight=false)
        {
            int y=90+row*39;
            Box(32,y,1116,39,row++%2==0?Raised:Card,0);
            Label(name,53,y,311,39,19,highlight?Sky:Text,highlight);
            for(int i=0;i<4;i++) Label(values[i],365+i*192,y,192,39,20,i<2?Mint:Sky,highlight,true);
        }
        Line("开关和眼别",["开  ·  左","开  ·  右","关  ·  左","关  ·  右"],true);
        void Eyes(string title,Func<Result,bool,string> field)
        {
            string Value(Result r,bool left)=>r.Quality.Comparable?field(r,left):"不足";
            Line(title,[Value(a,true),Value(a,false),Value(m,true),Value(m,false)]);
        }
        void Measure(string title,Func<ExposureStudy.EyeStats,double?> f)=>
            Eyes(title,(r,l)=>f((l?r.Quality.Left:r.Quality.Right)!.Value)?.ToString("0.0")??"—");
        Measure("亮度中位数",s=>s.Light.Median);
        Measure("亮度波动   P95 − P5",s=>s.Light.Swing);
        Measure("对比度",s=>s.Contrast);
        Measure("边缘强度",s=>s.Edge);
        Measure("高频残差",s=>s.Residual);
        Measure("接近全黑   %",s=>s.Black);
        Measure("接近全白   %",s=>s.White);
        Eyes("原暗带   有值 / 合格",(r,l)=>$"{(l?r.Paths.Left:r.Paths.Right).Band.Count} / {r.Quality.Count}");
        Eyes("方法 C   有值 / 合格",(r,l)=>$"{(l?r.Paths.Left:r.Paths.Right).C.Count} / {r.Quality.Count}");
        string Both(Result r)=>r.Quality.Comparable?$"原暗带 {r.Paths.Pair.Band.Count} 次    C {r.Paths.Pair.C.Count} 次":"不足";
        string Exposure(Result r)=>$"快门 {r.Data.Frame.Time.Median?.ToString("0.## ms")??"缺"}    ISO {r.Data.Frame.Iso.Median?.ToString("0")??"缺"}";
        Label($"双眼同时有值       开    {Both(a)}            关    {Both(m)}",40,484,1098,44,21,Text,true);
        Label($"逐帧中位数           开    {Exposure(a)}            关    {Exposure(m)}",40,528,1098,44,20,Text);
        Label($"模拟手动设定   {m.Profile.ShutterTicks/10000d:0.##} 毫秒   ISO {m.Profile.Iso}        有值不等于位置准确，边缘强度也受噪声影响。",40,574,1100,42,20,Amber);
    }
}
