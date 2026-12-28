using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using static Rightpad.Face.Validation.KeyDirectory;

namespace Rightpad.Face.EyeActions;

// Shared presentation only. Each project links exactly one source and keeps its own session.
internal sealed partial class Panel : UserControl, IDisposable
{
    private readonly Func<long> clock;
    private Session session;
    private readonly DispatcherTimer loop=new() {Interval=TimeSpan.FromMilliseconds(30)};
    private readonly Dictionary<string,Button> buttons=[];
    private readonly TextBlock[] labels=new TextBlock[2];
    private readonly System.Windows.Shapes.Path[] locks=new System.Windows.Shapes.Path[2];
    private readonly Border[] cards=new Border[2];
    private View rendered;
    private Intent selected=Left;
    private int generation;
    private bool disposed;
    private Action? closeWindow;
    private TextBlock noticeText=null!;
    private bool retryEdit;

    private void BuildPanel()
    {
        InitializeComponent();
        // These controls stay mounted even if a new target arrives mid-click.
        PowerButton.Click+=(_,_)=>{if(!disposed && PowerButton.IsEnabled) Power();};
        ReleaseButton.Click+=(_,_)=>{if(!disposed) Release();};
        StopButton.Click+=(_,_)=>{if(!disposed && StopButton.IsEnabled) Stop();};
        ExitButton.Click+=(_,_)=>{if(!disposed) Exit();};
        loop.Tick+=(_,_)=>Step();
        SizeChanged+=(_,e)=>Fit(e.NewSize);
        Render();
    }

    private Window CreateWindow(string title)
    {
        var w=new Window {
            Title=title,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Content=this, Background=Background, UseLayoutRounding=true
        };
        void FitWindow()
        {
            var area=SystemParameters.WorkArea;
            w.MinWidth=Math.Min(1480,area.Width);
            w.MinHeight=Math.Min(870,area.Height);
            if(w.WindowState!=WindowState.Normal) return;
            w.Width=Math.Min(area.Width,double.IsNaN(w.Width)?1480:Math.Max(w.Width,w.MinWidth));
            w.Height=Math.Min(area.Height,double.IsNaN(w.Height)?870:Math.Max(w.Height,w.MinHeight));
        }
        FitWindow();
        closeWindow=w.Close;
        w.DpiChanged+=(_,_)=>FitWindow();
        w.Deactivated+=(_,_)=>Deactivate();
        return w;
    }

    private static string Eye(Intent side)=>side==Left?"左眼":"右眼";
    private static string ModeName(TriggerMode mode)=>mode switch {Hold=>"按住",Tap=>"单击",_=>"切换"};

    private void Render()
    {
        if(disposed) return;
        generation++;
        buttons.Clear();
        Cards.Children.Clear();
        Notice.Children.Clear();
        Detail.Children.Clear();
        Detail.RowDefinitions.Clear();
        rendered=session.Read();
        if(rendered.Phase==Phase.Faulted) {
            picker=false;
            timing=null;
            OnFault();
        }
        Cards.Children.Add(CardFor(Left,rendered.Plan.LeftEye));
        Cards.Children.Add(CardFor(Right,rendered.Plan.RightEye));
        if(rendered.Confirmation is { } request) {
            var confirm=Btn("confirm",ConfirmLabel,()=>{
                ResetPose();
                session.Confirm(request);
                Render();
            },marked:true);
            confirm.Height=line;
            Notice.Children.Add(confirm);
        }
        noticeText=Text("",Math.Max(16,font-3),"Muted");
        noticeText.TextWrapping=TextWrapping.Wrap;
        Notice.Children.Add(noticeText);

        if(!ResultPanel()) {
            if(picker) Picker(rendered.Plan);
            else Editor(rendered);
        }

        bool running=rendered.Phase==Phase.Running;
        bool canStart=rendered.Phase==Phase.Paused && timing==null &&
            (rendered.Plan.LeftEye.Enabled || rendered.Plan.RightEye.Enabled);
        TextElement.SetFontSize(Footer,font+3);
        ConfigureFooter(running,canStart);
        buttons.Add("power",PowerButton);
        buttons.Add("release",ReleaseButton);
        buttons.Add("stop",StopButton);
        buttons.Add("exit",ExitButton);
        foreach(Button b in Footer.Children) AutomationProperties.SetName(b,(string)b.Content);
        Display(rendered);
    }

    private void Release()
    {
        session.Interrupt(Cause.ReleasedAll);
        ResetPose();
        Render();
    }

    private void Commit(Plan next)
    {
        // Browsing, cancelling and selecting the same key never touch the session.
        var v=session.Read();
        retryEdit=false;
        if(next!=v.Plan) {
            if(next.Valid && v.Version==rendered.Version) {
                Pause(Cause.Paused);
                retryEdit=!session.Apply(session.Read().Version,next);
            } else retryEdit=true;
            if(retryEdit) {Render();return;}
        }
        picker=false;
        timing=null;
        Render();
    }

    private void Display(View v)
    {
        SourceStatus(v);
        for(int i=0;i<2;i++) {
            var side=i==0?Left:Right;
            var owner=v.Owned(side);
            bool tap=v.Last is {Down:false,Cause:Cause.TapEnd} hit && hit.Eye==side &&
                hit.Version==v.Version && clock()-hit.At<650_000;
            string state=owner?.Mode switch {
                Hold=>"按住中", Toggle=>"已锁定", Tap=>"单击中", _ when tap=>"已单击",
                _ when !v.Plan[side].Enabled=>"未启用", _=>"已松开"
            };
            if(labels[i].Text==state) continue;
            labels[i].Text=state;
            labels[i].Foreground=ColorOf(owner!=null?"Amber":v.Plan[side].Enabled?"Mint":"Muted");
            locks[i].Visibility=owner?.Mode==Toggle?Visibility.Visible:Visibility.Collapsed;
        }
        if(v.Last is not { } last) {
            RecentKey.Text="暂无动作";
            RecentState.Text=Duration.Text="";
        } else {
            if(last!=lastShown) {
                RecentKey.Text=Eye(last.Eye)+"闭合    "+Full(last.Key);
                RecentState.Text=last.Down?labels[last.Eye==Left?0:1].Text:
                    last.Cause==Cause.TapEnd?"已单击 · 已松开":"已松开";
                RecentState.Foreground=ColorOf(last.Down?"Amber":"Mint");
            }
            if(last.Down || last!=lastShown) {
                long us=Math.Max(0,(last.Down?clock():last.At)-last.Since);
                Duration.Text=us<100_000?$"保持 {us/1000} 毫秒":$"保持 {us/1_000_000.0:0.#} 秒";
            }
        }
        lastShown=v.Last;
    }
    private Change? lastShown;

    public void Dispose()
    {
        if(disposed) return;
        disposed=true;
        loop.Stop();
        session.Dispose();
    }
}
