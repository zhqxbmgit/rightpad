using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rightpad.Face.Natural;
using Side=Rightpad.Face.EyeStudy.Side;
using Shape=Rightpad.Face.Natural.Shape;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.PersonalWindow;

internal partial class CurveWindow : Window
{
    private readonly CurvePage[] pages;
    private readonly DispatcherTimer expiry=new(){Interval=TimeSpan.FromSeconds(1)};
    private CurvePage page=null!;
    private EyeCurves block=null!;
    private int view,selected;
    private bool full;
    private static readonly (Signal Signal,string Name,string Unit)[][] Channels=[
        [(Signal.Score,"闭合分数","高 · 更闭合"),(Signal.Band,"暗带厚度","低 · 更窄"),
         (Signal.Center,"中央收窄","相对参考"),(Signal.Motion,"短时运动","正收窄 负回睁")],
        [(Signal.Upper,"中央上缘","向下为正"),(Signal.Lower,"中央下缘","向上为正"),
         (Signal.Inner,"内侧收窄","相对参考"),(Signal.Outer,"外侧收窄","相对参考")],
        [(Signal.Squint,"眯眼分数","模型估计"),(Signal.GapA,"间距 A","有符号投影"),
         (Signal.GapB,"间距 B","中央投影"),(Signal.GapC,"间距 C","有符号投影")]];
    private const double X0=202,X1=1000;
    private double From=>full?block.Relative(block.Begin):-1000;
    private double To=>block.Relative(block.Window.End);
    private double X(double ms)=>X0+(ms-From)*(X1-X0)/(To-From);
    private static readonly Brush LeftInk=Ink(105,226,253),RightInk=Ink(255,191,96),TextInk=Ink(234,243,250),
        Muted=Ink(170,194,211),GridInk=Ink(43,65,82),HintInk=Ink(135,223,190);
    private static Brush Ink(byte r,byte g,byte b)
    {
        var brush=new SolidColorBrush(Color.FromRgb(r,g,b));brush.Freeze();return brush;
    }

    internal CurveWindow(CurvePage[] pages)
    {
        InitializeComponent();
        this.pages=pages;
        Width=Math.Min(Width,SystemParameters.WorkArea.Width);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        foreach(var p in pages)
        {
            string label=p.Run.Answer==Review.Followed?"已确认":"未确认";
            Add(Sessions,$"{p.Created.ToLocalTime():MM/dd HH:mm}   {label}",248,()=>SelectPage(p));
        }
        string[] modes=["闭合与运动","局部边缘","模型间距"];
        for(int i=0;i<modes.Length;i++)
        {
            int n=i;
            Add(Views,modes[i],148,()=>{view=n;Draw();});
        }
        SelectPage(pages[0]);
        expiry.Tick+=(_,_)=>{ if(pages.Any(p=>!p.Available)) Close(); };
        Loaded+=(_,_)=>expiry.Start();
        Closed+=(_,_)=>expiry.Stop();
    }

    private static void Add(Panel panel,object label,double width,Action? click)
    {
        var button=new Button{Content=label,Width=width,IsEnabled=click!=null};
        if(click!=null) button.Click+=(_,_)=>click();
        panel.Children.Add(button);
    }
    private static void Highlight(Panel panel,int active)
    {
        for(int i=0;i<panel.Children.Count;i++) ((Button)panel.Children[i]).Tag=active==i?"active":null;
    }
    private void SelectPage(CurvePage p)
    {
        page=p;
        Highlight(Sessions,Array.IndexOf(pages,p));
        Slots.Children.Clear();
        for(int i=0;i<8;i++)
        {
            var b=p.Run.Blocks.FirstOrDefault(x=>x.Slot==i);
            string name=b==null?"已排除":b.Window.Prompt==Side.None?"自然观看":SideName(b.Window.Prompt)+"眼提示";
            Add(Slots,new TextBlock{Text=$"第 {i+1} 段\n{name}",FontSize=20,TextAlignment=TextAlignment.Center},
                double.NaN,b==null?null:()=>SelectBlock(b));
        }
        SelectBlock(p.Run.Blocks.FirstOrDefault(b=>b.Window.Prompt!=Side.None)??p.Run.Blocks[0]);
    }
    private void SelectBlock(EyeCurves b)
    {
        block=b;
        Highlight(Slots,b.Slot);
        selected=b.Strongest(b.Post)??b.Post.First();
        Draw();
    }
    private void ExitClick(object sender,RoutedEventArgs e)=>Close();
    private void ZoomClick(object sender,RoutedEventArgs e)
    {
        full=!full;
        if(AtSelected<From) selected=block.Post.First();
        Draw();
    }
    private double AtSelected=>block.At(selected);
    private void PickTime(object sender,MouseButtonEventArgs e)=>SelectTime(e.GetPosition(Graph).X);
    internal void SelectTime(double x)
    {
        if(x<X0 || x>X1) return;
        selected=Enumerable.Range(0,block.Ticks.Length).Where(i=>block.At(i)>=From).MinBy(i=>Math.Abs(X(block.At(i))-x));
        Draw();
    }
    private static string SideName(Side s)=>s==Side.Left?"左":"右";
    private void Label(string name,double x,double y,double size,Brush ink,bool strong=false)
    {
        var text=new TextBlock { Text=name,FontSize=size,Foreground=ink,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal };
        Canvas.SetLeft(text,x);Canvas.SetTop(text,y);Graph.Children.Add(text);
    }
    private void Stroke(double a,double b,double c,double d,Brush ink,double width=1,bool dashed=false)
    {
        var line=new Line {X1=a,Y1=b,X2=c,Y2=d,Stroke=ink,StrokeThickness=width};
        if(dashed) line.StrokeDashArray=new DoubleCollection([3,2]);
        Graph.Children.Add(line);
    }
    private void Plot(Signal signal,string title,string unit,int row)
    {
        double top=55+row*87,bottom=top+67;
        bool delta=signal is Signal.Inner or Signal.Center or Signal.Outer or Signal.Upper or Signal.Lower;
        double? Y(int e,int i)=>delta?block.Line(signal,e).Delta(i):block.Line(signal,e).Raw[i];
        var visible=Enumerable.Range(0,block.Ticks.Length).Where(i=>block.At(i)>=From).ToArray();
        var values=visible.SelectMany(i=>new[]{Y(0,i),Y(1,i)}).OfType<double>().ToArray();
        double lo=Math.Min(0,Math.Floor(values.DefaultIfEmpty().Min())),hi=Math.Max(1,Math.Ceiling(values.DefaultIfEmpty().Max()));
        if(signal is Signal.Score or Signal.Squint) hi=100;
        if(signal==Signal.Band) hi=Math.Max(20,hi);
        if(delta || signal==Signal.Motion)
        {
            hi=Math.Max(5,Math.Max(hi,-lo));
            lo=-hi;
        }
        double Pos(double value)=>bottom-(value-lo)/(hi-lo)*(bottom-top);
        Label(title,20,top+3,21,TextInk,true);
        Label(unit,20,top+35,16,Muted);
        foreach(double v in new[]{hi,lo})
        {
            Stroke(X0,Pos(v),X1,Pos(v),GridInk);
            Label(v.ToString("0"),154,Pos(v)-11,15,Muted);
        }
        if(lo<0) Stroke(X0,Pos(0),X1,Pos(0),Muted,1,true);
        for(int eye=0;eye<2;eye++)
        {
            var ink=eye==0?LeftInk:RightInk;
            var geometry=new StreamGeometry();
            using(var g=geometry.Open())
            {
                bool connected=false;
                int previous=-1;
                foreach(int i in visible)
                {
                    if(Y(eye,i) is not {} v) { connected=false;continue; }
                    var point=new Point(X(block.At(i)),Pos(v));
                    if(!connected || block.Ticks[i].At-block.Ticks[previous].At>T(50))
                        g.BeginFigure(point,false,false);
                    else g.LineTo(point,true,true);
                    connected=true;
                    previous=i;
                }
            }
            geometry.Freeze();
            var path=new System.Windows.Shapes.Path{Data=geometry,Stroke=ink,StrokeThickness=2.6};
            if(eye==1) path.StrokeDashArray=new DoubleCollection([3.5,1.5]);
            Graph.Children.Add(path);
            var value=Y(eye,selected);
            Label(value?.ToString("0.0")??"缺",1020+eye*91,top+16,23,ink,true);
            if(value.HasValue)
            {
                var dot=new Ellipse{Width=10,Height=10,Fill=ink,Stroke=Brushes.Black,StrokeThickness=1};
                Canvas.SetLeft(dot,X(AtSelected)-5);Canvas.SetTop(dot,Pos(value.Value)-5);Graph.Children.Add(dot);
            }
        }
    }

    private void Draw()
    {
        var pair=block.Window;
        bool quiet=pair.Prompt==Side.None;
        bool uncertain=page.Run.Answer!=Review.Followed;
        Heading.Text=$"第 {block.Slot+1} 段   ·   "+(quiet?"自然观看":$"提示轻闭{SideName(pair.Prompt)}眼");
        string original=quiet?"自然对照":uncertain?"未确认":pair.State switch
        {
            PairState.Candidate=>"单段候选",
            PairState.Missing when block.Unreachable>0=>$"漏配（{block.Unreachable}/4 项超量程）",
            PairState.Missing=>"未找到变化",
            PairState.Outside=>"起点超时",
            PairState.Multiple=>"多段变化",
            _=>"跨界或未恢复"
        };
        Detail.Text=$"原配对   {original}      ·      新分段   {block.Reviewed.Caption}";
        Highlight(Views,view);
        Zoom.Content=full?"放大后半段":"查看整段";
        Graph.Children.Clear();
        Stroke(21,25,49,25,LeftInk,3);
        Label("左眼",57,11,19,LeftInk,true);
        Stroke(119,25,149,25,RightInk,3,true);
        Label("右眼",157,11,19,RightInk,true);
        Label("0 秒为"+(quiet?"对照起点":"提示时刻")+"   ·   紫条为完整变化，灰条需复核",230,11,17,Muted);
        Label($"当前 {AtSelected/1000:+0.000;-0.000;0.000} 秒",740,10,19,TextInk,true);
        Label("左眼",1020,10,19,LeftInk,true);Label("右眼",1111,10,19,RightInk,true);
        for(int s=(int)Math.Ceiling(From/1000);s*1000<To-80;s++)
        {
            double x=X(1000*s);
            Stroke(x,45,x,389,s==0?HintInk:GridInk,s==0?2:1,s==0);
            Label(s==0?"0 秒":s.ToString("+0;-0"),x-13,391,17,s==0?HintInk:Muted);
        }
        foreach(var m in block.Reviewed.Overlap)
        {
            double a=Math.Max(From,block.Relative(m.Start));
            double z=m.Settled==long.MaxValue?To:Math.Min(To,block.Relative(m.Settled));
            bool complete=m.Kind==Shape.Single && m.Start>=pair.Start && m.Settled<pair.End;
            if(a<z) Stroke(X(a),45,X(z),45,complete?Ink(190,151,255):Muted,6,!complete);
        }
        Stroke(X(AtSelected),47,X(AtSelected),389,Brushes.LightGray,1.5);
        for(int r=0;r<4;r++)
        {
            var (signal,name,unit)=Channels[view][r];
            Plot(signal,name,unit,r);
        }
        // Ticks on separate lanes at the actual report delivery times.
        for(int r=0;r<3;r++)
        {
            double y=130+87*r;
            Label(new[]{"A4","左 L3 右 A4","第五版"}[r]+" 报告",20,y-10,14,Muted);
            foreach(int i in block.Edges(r))
            {
                var tick=block.Ticks[i];
                double at=block.Relative(tick.Delivered);
                if(at<From || at>=To) continue;
                bool left=tick.Row(r).Report==Side.Left;
                double x=X(at);
                Stroke(x,y-5,x,y+6,left?LeftInk:RightInk,4);
                Stroke(x,y-4,x+(left?-7:7),y-4,left?LeftInk:RightInk,3);
            }
        }
        Label(view==2?"间距按各自眼宽的百分比表示，保留正负号。A、C 是模型点序，左右眼并非同侧区域。":
            "除分数外，单位为眼宽的百分比。上下缘来自图像亮暗变化，仅供观察。",20,416,16,Muted);
        string Reports(int row)
        {
            var ids=block.InWindow(row).ToArray();
            if(ids.Length==0) return block.Post.Any(i=>block.Ticks[i].Row(row).Probe.Available)?"无报告":"未就绪";
            string PulseAt(int i)=>$"{SideName(block.Ticks[i].Row(row).Report)} {block.Relative(block.Ticks[i].Delivered):F0}";
            return string.Join("、",ids.Take(2).Select(PulseAt))+(ids.Length>2?$" 等 {ids.Length} 次":"");
        }
        Pulse.Text=$"{(quiet?"对照":"提示")}后报告（毫秒）     A4   {Reports(0)}       左 L3 右 A4   {Reports(1)}       第五版   {Reports(2)}";
        Foot.Text=$"变化不等于意图   ·   曲线断线为缺测或间隔过长   ·   小旗为报告送达   ·   {page.Expires.ToLocalTime():MM/dd HH:mm} 到期";
    }
}
