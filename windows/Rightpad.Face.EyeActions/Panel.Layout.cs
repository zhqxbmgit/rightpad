using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using static Rightpad.Face.Validation.KeyDirectory;
using ShapePath=System.Windows.Shapes.Path;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private int font=24,line=64;
    private bool compact;
    private double cardHeight=144;

    private void Fit(Size size)
    {
        bool small=size.Width<1100 || size.Height<690;
        int nextFont=small?18:size.Width<1540 || size.Height<810?22:24;
        if(nextFont==font && small==compact) return;
        compact=small;
        font=nextFont;
        line=compact?56:font==22?60:64;
        cardHeight=compact?104:font==22?128:144;
        HeaderHeight.Height=new GridLength(compact?46:font==22?60:66);
        FooterHeight.Height=new GridLength(compact?64:font==22?92:108);
        Footer.Margin=compact?new Thickness(4,3,4,3):new Thickness(12);
        Mast.Margin=new Thickness(compact?10:22,5,compact?10:22,5);
        Overview.Margin=compact?new Thickness(10,4,10,4):new Thickness(28,14,24,14);
        HeadingHeight.Height=new GridLength(compact?48:font==22?76:88);
        Heading.FontSize=font*1.5;
        Summary.Margin=new Thickness(6,compact?8:16,6,0);
        TextElement.SetFontSize(Summary,font);
        FrameBox.Margin=compact?new Thickness(6):new Thickness(12,14,18,24);
        FrameBox.Padding=new Thickness(compact?3:6);
        Render();
    }

    private Brush ColorOf(string key)=>(Brush)FindResource(key);

    private TextBlock Text(string value,int size,string? color=null,bool strong=false)
    {
        var label=new TextBlock {
            Text=value, FontSize=size, VerticalAlignment=VerticalAlignment.Center,
            FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal
        };
        if(color!=null) label.Foreground=ColorOf(color);
        return label;
    }

    private static Viewbox Fitted(UIElement content, HorizontalAlignment align=HorizontalAlignment.Center)=>
        new() {Child=content,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=align,
            VerticalAlignment=VerticalAlignment.Center};

    // Star tracks let WPF assign the leftover pixel to a cell, not to a gutter.
    private static Grid Matrix(int columns,int rows,IEnumerable<UIElement> elements)
    {
        var panel=new Grid();
        for(int i=0;i<columns;i++) panel.ColumnDefinitions.Add(new());
        for(int i=0;i<rows;i++) panel.RowDefinitions.Add(new());
        foreach(var item in elements) {
            Grid.SetColumn(item,panel.Children.Count%columns);
            Grid.SetRow(item,panel.Children.Count/columns);
            panel.Children.Add(item);
        }
        return panel;
    }

    private static Grid Strip(params UIElement[] elements)=>Matrix(elements.Length,1,elements);

    private static Grid Line(params (UIElement Cell, double Weight)[] cells)
    {
        var row=new Grid();
        foreach(var (cell,weight) in cells) {
            Grid.SetColumn(cell,row.ColumnDefinitions.Count);
            row.ColumnDefinitions.Add(new() {Width=new GridLength(weight,GridUnitType.Star)});
            row.Children.Add(cell);
        }
        return row;
    }

    private void Row(UIElement item,double? height=null)
    {
        Grid.SetRow(item,Detail.RowDefinitions.Count);
        Detail.RowDefinitions.Add(new() {Height=height==null?new GridLength(1,GridUnitType.Star):new GridLength(height.Value)});
        Detail.Children.Add(item);
    }

    private Button Btn(string id,string title,Action execute,bool enabled=true,bool marked=false,
        string? access=null,int? size=null)
    {
        int stamp=generation;
        var b=new Button {
            IsEnabled=enabled,Tag=marked?"selected":null,
            Content=Fitted(Text(title,size??font,null,true))
        };
        AutomationProperties.SetName(b,access??title);
        b.Click+=(_,_)=>{
            if(!disposed && stamp==generation && b.IsEnabled) execute();
        };
        buttons.Add(id,b);
        return b;
    }

    private ShapePath Icon(string geometry,double width,Brush stroke)=>new() {
        Data=Geometry.Parse(geometry),Stretch=Stretch.Uniform,Width=width,Stroke=stroke,
        StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,VerticalAlignment=VerticalAlignment.Center
    };

    private Border CardFor(Intent side,Binding rule)
    {
        int i=side==Left?0:1;
        bool active=selected==side;
        bool edit=CanEdit && timing==null;
        var eye=Eye(side)+"闭合";
        var body=new Grid {Margin=new Thickness(compact?6:18,0,compact?6:18,0)};
        body.RowDefinitions.Add(new());
        body.RowDefinitions.Add(new());
        body.ColumnDefinitions.Add(new());
        body.ColumnDefinitions.Add(new() {Width=new GridLength(compact?92:156)});

        Button Flat(string id,string title,Action command,UIElement content,bool enabled,int row,int column)
        {
            var b=Btn(id,title,command,enabled);
            b.Tag="flat";
            b.Content=content;
            b.Opacity=enabled?1:.68;
            Grid.SetRow(b,row);
            Grid.SetColumn(b,column);
            body.Children.Add(b);
            return b;
        }

        var title=new StackPanel {Orientation=Orientation.Horizontal};
        var icon=Icon("M1,12 Q20,-9 39,12 Q20,33 1,12 Z M28,12 A8,8 0 1 1 12,12 A8,8 0 1 1 28,12 Z",
            compact?28:40,Foreground);
        icon.Margin=new Thickness(0,0,compact?8:16,0);
        title.Children.Add(icon);
        title.Children.Add(Text(eye,font+(compact?5:9),null,true));
        Flat("side"+i,"选择"+eye,()=>{selected=side;picker=false;Render();},
            Fitted(title,HorizontalAlignment.Left),edit,0,0);

        string caption=(rule.Key==null?"选择按键":Full(rule.Key))+"  ·  "+ModeName(rule.Mode);
        Flat("key"+i,eye+"，"+caption+"，选择按键",()=>OpenKeys(side),
            Fitted(Text(caption+"   ›",font+1),HorizontalAlignment.Left),edit,1,0);

        var thumb=new Border {
            CornerRadius=new CornerRadius(20),Width=compact?54:64,Height=compact?28:34,Padding=new Thickness(3),
            Background=ColorOf(rule.Enabled?"Mint":"Edge"),HorizontalAlignment=HorizontalAlignment.Right,
            Child=new System.Windows.Shapes.Ellipse {Fill=Brushes.White,Width=compact?22:28,
                HorizontalAlignment=rule.Enabled?HorizontalAlignment.Right:HorizontalAlignment.Left}
        };
        var toggle=Flat("enable"+i,eye+(rule.Enabled?"，已启用，点击停用":rule.Key==null?"，未绑定":"，已停用，点击启用"),
            ()=>{selected=side;Commit(rendered.Plan.Set(side,rule with {Enabled=!rule.Enabled}));},
            thumb,edit&&rule.Key!=null,0,1);
        toggle.HorizontalContentAlignment=HorizontalAlignment.Right;

        var status=new StackPanel {Orientation=Orientation.Horizontal};
        locks[i]=Icon("M4,11 L4,7 A6,6 0 0 1 16,7 L16,11 M1,11 H19 V23 H1 Z",font,ColorOf("Amber"));
        locks[i].Margin=new Thickness(0,0,10,0);
        status.Children.Add(locks[i]);
        labels[i]=Text("",font+2,null,true);
        status.Children.Add(labels[i]);
        var fit=Fitted(status,HorizontalAlignment.Right);
        fit.Margin=new Thickness(0,0,5,0);
        Grid.SetRow(fit,1);
        Grid.SetColumn(fit,1);
        body.Children.Add(fit);
        return cards[i]=new Border {
            Height=cardHeight,Margin=new Thickness(0,i==0?0:8,0,0),CornerRadius=new CornerRadius(9),
            Background=ColorOf(active?"Tint":"Slate"),BorderThickness=new Thickness(2),
            BorderBrush=ColorOf(active?"Amber":"Edge"),Child=body
        };
    }
}
