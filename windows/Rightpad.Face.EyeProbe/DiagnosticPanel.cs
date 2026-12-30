using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.Portable;

namespace Rightpad.Face.EyeActions;

internal sealed partial class DiagnosticPanel : UserControl, IDisposable
{
    private readonly Session session = new();
    private readonly Func<LocalStore> store;
    private readonly Func<bool> desktop;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private Recognition? run;
    private Window? window;
    private readonly TextBlock state, prompt, detail, count, lamps, step;
    private readonly Button main, exit;
    private readonly Border[] rails = new Border[ProbeTrace.Cues.Length];
    private readonly Brush mint = Paint("#78EDBE"), amber = Paint("#FFBB56"),
        white = Paint("#F2F7FA"), muted = Paint("#AEC3D0"), slate = Paint("#253E50");
    private int stage = -1;
    private long since, waitSince;
    private bool waiting, finished, leaving, disposed;
    private Request? request;
    private string? summary;
    internal string? Shared { get; private set; }
    private static Brush Paint(string rgb)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(rgb)!;
        brush.Freeze();
        return brush;
    }

    internal DiagnosticPanel(Func<LocalStore> store,Func<bool> desktop)
    {
        this.store=store;
        this.desktop=desktop;
        if (!session.Apply(session.Read().Version,Plan.DefaultTaps)) throw new InvalidOperationException();
        Background = Paint("#081620");
        Foreground = white;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        var page = new Grid { Margin = new Thickness(26,14,26,22) };
        Content = page;
        foreach (int size in new[]{60,0,54,78})
            page.RowDefinitions.Add(new RowDefinition { Height = size==0 ? new GridLength(1,GridUnitType.Star) : new GridLength(size) });
        void Add(UIElement node,int line) { Grid.SetRow(node,line); page.Children.Add(node); }
        TextBlock Label(string title, int size, Brush ink, bool bold = false) => new() {
            Text=title,FontSize=size,Foreground=ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,4,0,4)
        };
        var header = new Grid();
        var name = Label("rightpad    /    双眼识别诊断",24,white,true);
        name.HorizontalAlignment = HorizontalAlignment.Left;
        state=Label("摄像头未开",19,muted);
        state.HorizontalAlignment = HorizontalAlignment.Right;
        header.Children.Add(name); header.Children.Add(state); Add(header,0);

        var card = new Border { CornerRadius=new CornerRadius(14),Background=Paint("#112534"),
            BorderBrush=Paint("#2B4657"),BorderThickness=new Thickness(1),Padding=new Thickness(22,12,22,12) };
        var stack = new StackPanel { VerticalAlignment=VerticalAlignment.Center,Width=808 };
        card.Child = new Viewbox { StretchDirection=StretchDirection.DownOnly,Child=stack };
        step=Label("TCN 轻闭方案 B    ·    CPU    ·    仅诊断",20,mint,true);
        prompt=Label("跟着提示自然轻闭",62,white,true);
        prompt.Margin = new Thickness(0,16,0,12);
        detail=Label("左右眼各两次，轻闭一下就睁开。保持平时的力度。",24,white);
        count=Label("约 22 秒，结束后自动关闭摄像头",20,muted);
        var strip=new Grid { Height=10,Width=692,Margin=new Thickness(0,20,0,12) };
        for (int i=0;i<rails.Length;i++)
        {
            strip.ColumnDefinitions.Add(new ColumnDefinition());
            var b=rails[i]=new Border { Background=slate,Margin=new Thickness(3,0,3,0),CornerRadius=new CornerRadius(5) };
            Grid.SetColumn(b,i); strip.Children.Add(b);
        }
        foreach(var x in new UIElement[]{step,prompt,detail,strip,count}) stack.Children.Add(x);
        Add(card,1);
        lamps=Label("不留图    ·    不训练    ·    不发送按键    ·    交回时只分享统计",18,muted);
        Add(new Viewbox { StretchDirection=StretchDirection.DownOnly,Child=lamps },2);
        var footer=new Grid();
        footer.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(2,GridUnitType.Star)});
        footer.ColumnDefinitions.Add(new ColumnDefinition());
        Button Make(string label, bool primary, Action click)
        {
            var b=new Button { Content=label,FontSize=24,FontWeight=FontWeights.SemiBold,
                Foreground=primary?Background:white,Background=primary?mint:slate,BorderThickness=new Thickness(0),
                Margin=new Thickness(primary?0:6,6,primary?6:0,0),Padding=new Thickness(6) };
            b.Click+=(_,_)=>{ if(!disposed && b.IsEnabled)click(); };
            Grid.SetColumn(b,primary?0:1); footer.Children.Add(b); return b;
        }
        main=Make("开始诊断",true,Primary);
        exit=Make("仅退出",false,Leave);
        Add(footer,3);
        timer.Tick+=(_,_)=>Step();
    }

    internal void Show()
    {
        var area=SystemParameters.WorkArea;
        window=new Window {
            Content=this, Title="rightpad · 双眼识别诊断 · 不发送按键", Background=Background,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Width=Math.Min(1040,area.Width),Height=Math.Min(630,area.Height),
            MinWidth=Math.Min(760,area.Width),MinHeight=Math.Min(485,area.Height),
            UseLayoutRounding=true
        };
        window.ContentRendered+=Ready;
        window.Closing+=(_,e)=>{ if(run!=null) { e.Cancel=true; Leave(); } };
        window.ShowDialog();
        void Ready(object? sender,EventArgs e) { window.ContentRendered-=Ready; Console.WriteLine("READY probe"); }
    }

    private void Primary()
    {
        if(summary!=null) { Shared=summary; Leave(); return; }
        if(run == null && !finished)
        {
            state.Text="正在准备";
            step.Text="即将开始";
            prompt.Text="自然看屏幕";
            detail.Text="请保持平时的坐姿，等待第一条提示。";
            count.Text="正在只读加载模型和启动摄像头";
            run=new Recognition(session,store,desktop);
            main.Content="提前结束";
            timer.Start();
        }
        else if (run!=null && request is Request selected) run.Confirm(selected);
        else run?.Close();
    }

    private void Leave()
    {
        leaving=true;
        if (run!=null) {run.Close();return;}
        window?.Close();
    }

    private void Cue(int i,long now)
    {
        if(run == null)return;
        stage=i;
        int side=ProbeTrace.Cues[i];
        step.Text=$"第 {i+1} / {rails.Length} 步    ·    "+(side == 0 ? "放松" : "轻闭一次");
        prompt.Text=side switch { 1=>"左眼轻闭一下",2=>"右眼轻闭一下", _=>"双眼自然睁开" };
        prompt.Foreground=side == 0 ? white : amber;
        detail.Text=side==0 ? "自然看着屏幕，可以正常眨眼。" : "轻闭，稍停就睁开。另一只眼自然放松。";
        for(int j=0;j<rails.Length;j++) rails[j].Background=j<i ? mint : j==i ? amber : slate;
        since=now;
        run.Probe.Show(i,now);
    }

    private void Step()
    {
        if (run==null || disposed) return;
        run.Pulse();
        var v=session.Read();
        if (v.Phase==Phase.Running) session.Pulse(v.Version);
        if(run.Done) { End(); return; }
        if(run.Closing)
        {
            state.Text="正在关闭";
            prompt.Text="已停止取景请求";
            detail.Text="正在等待摄像头和定位程序退出。";
            count.Text="";
            exit.IsEnabled=main.IsEnabled=false;
            return;
        }
        if(run.First==0) return;
        long now=Session.Micros();
        var t=session.Summary();
        if (v.Target==0 || v.NeedConfirmation)
        {
            if(!waiting) { waitSince=now; run.Probe.Show(-1,now); }
            waiting=true;
            request=v.Confirmation;
            state.Text="摄像头已开";
            prompt.Text="请自然看屏幕";
            detail.Text=v.NeedConfirmation ? "已松开模拟动作。目标稳定后，请点击确认。" : "正在确认双眼位置。";
            count.Text="";
            main.Content=request != null ? "确认当前目标" : "提前结束";
            if(now-waitSince>15_000_000)run.Close("wait");
            return;
        }
        if(stage<0 && t.Frames<16)return;
        state.Text="●  诊断中    ·    CPU";
        state.Foreground=mint;
        main.Content="提前结束";
        request=null;
        if (waiting || stage<0)
        {
            waiting=false;
            Cue(Math.Max(stage,0),now);
        }
        long remaining=ProbeTrace.Duration(stage)-(now-since);
        if(remaining<=0)
        {
            if(stage+1==rails.Length) { finished=true; run.Close(); return; }
            Cue(stage+1,now);
            remaining=ProbeTrace.Duration(stage);
        }
        count.Text=$"下一步还有 {(remaining+999_999)/1_000_000} 秒";
        lamps.Text=$"左眼亮灯  {t.L.Lights}      ·      右眼亮灯  {t.R.Lights}      ·      不留图，不发送按键";
    }

    private void End()
    {
        timer.Stop();
        var worker=run!;
        worker.Dispose();
        run=null;
        if(leaving) { worker.Probe.Clear(); Leave(); return; }
        var t=session.Summary();
        bool ok=finished && worker.Problem==null;
        bool clean=worker.Problem!="release";
        try
        {
            if(clean && worker.First>0)
                summary=worker.Probe.Summarize(session,ok,worker.Confirmations);
        }
        finally { worker.Probe.Clear(); }
        finished=true;
        state.Text=clean ? "摄像头已关闭" : "退出核对未通过";
        state.Foreground=clean ? mint : amber;
        prompt.Text=ok ? "诊断完成" : "诊断已停止";
        prompt.Foreground=white;
        step.Text=ok ? "统计已准备好" : "本次没有完成全部步骤";
        if (ok) foreach (var b in rails) b.Background=mint;
        detail.Text=worker.Problem switch {
            "model"=>"当前轻闭方案 B 加载失败，未切换模型。",
            "camera" or "locator"=>"摄像头或定位程序未能正常工作。",
            "eyes"=>"双眼无法稳定定位或识别中断。",
            "release"=>"关闭核对未通过，本轮不交回。",
            "wait"=>"等待确认超时，已停止。",
            not null=>"识别中断，已清空动作。",
            _=>$"有效判定 {t.Frames} 帧     左眼亮灯 {t.L.Lights} 次     右眼亮灯 {t.R.Lights} 次"
        };
        count.Text=summary != null ? "即使没有亮灯，也可以交回诊断统计。" : "请关闭窗口。";
        lamps.Text="只交回汇总数字。仅退出会丢弃统计。";
        exit.IsEnabled=true;
        main.Content="交给助手并关闭";
        main.IsEnabled=summary!=null;
    }

    public void Dispose()
    {
        disposed=true; timer.Stop();
        run?.Dispose(); run?.Probe.Clear();
        session.Dispose();
    }
}
