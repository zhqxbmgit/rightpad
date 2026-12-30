using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace Rightpad.Face.PersonalFit;

// Reuse the same large left-click card. The button cannot carry a press
// across save, verification and selection. No automatic acceptance.
internal sealed partial class FitWindow : Window
{
    private readonly Candidate item;
    private readonly CancellationTokenSource cancel=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(60)};
    private readonly Stopwatch age=Stopwatch.StartNew();
    private int pressed=-1;
    private bool closing;
    private Task? worker;
    internal int Page {get;private set;}
    internal bool Ended {get;private set;}
    internal bool Failed {get;private set;}
    internal FitWindow(Candidate candidate)
    {
        item=candidate;
        InitializeComponent();
        Title="rightpad · TCN 轻闭方案 B";
        Width=Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height=Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Tagline.Text=(Claimed?"":"构造示例  ·  ")+"TCN 轻闭方案 B";
        Privacy.Text="仅保存在本机   ·   不取景   ·   不发键";
        Instructions.Visibility=Visibility.Collapsed;
        Prompt.Visibility=Visibility.Visible;
        MainButton.PreviewMouseLeftButtonDown+=(_,_)=>Press();
        Deactivated+=(_,_)=>Stop();
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Stop();};
        Closing+=(_,e)=>{if(!Ended){e.Cancel=true;Stop();}};
        timer.Tick+=(_,_)=>Refresh();
        if(Claimed)Loaded+=(_,_)=>timer.Start();
        Display(0);
    }
    private void Display(int page)
    {
        Page=page;pressed=-1;
        age.Restart();
        MainButton.IsEnabled=false;
        MainButton.Visibility=page is 0 or 2?Visibility.Visible:Visibility.Collapsed;
        Badge.Text=page<2?"1 / 2":"2 / 2";
        Lead.Text="TCN 轻闭方案 B";
        Headline.Text=page switch{
            0=>"要另存这次的模型吗？",1=>"正在保存并核对",2=>"要将新版设为当前 TCN 吗？",_=>"正在启用新版"};
        Hint.Text=page switch{
            0=>"已使用之前的示范完成训练，CPU 和动作重放核对通过。",
            1=>"正在重新加载新版，逐帧核对识别和亮灯结果。",
            2=>"新版已独立保存，重新加载后的识别结果与保存前一致。",
            _=>"完成后自动关闭，再由新进程核对当前版本。"};
        ActionText.Text=page switch{0=>"另存为新版",1=>"正在核对",2=>"使用新版",_=>"正在启用"};
        Detail.Text=page<2?@"保存到  C:\rightpad-personal\face":"新版   "+item.Created+"      原版   "+item.Previous;
        Note.Text=page<2?"原 TCN 和旧 B 均保留。另存成功后，再由你确认是否启用。":
            "只切换本机资料目录中的 TCN。原版可回退，旧 B 不变。";
        ExitButton.Content=page switch{0=>"不保存，关闭",2=>"暂不启用",_=>"停止"};
        MainButton.Content=page==0?"确认另存新版":"确认启用新版";
    }
    private void Press()=>pressed=MainButton.IsEnabled && !closing?Page:-1;
    private void Primary(object sender,RoutedEventArgs e)
    {
        int expected=pressed;
        pressed=-1;
        if(Ended || closing || worker!=null || expected!=Page || !MainButton.IsEnabled ||
            (Claimed && (!IsActive || age.Elapsed.TotalMilliseconds<600 || age.Elapsed.TotalMinutes>=5)))return;
        if(Page is not (0 or 2))return;
        Display(Page+1);
        worker=Task.Run(()=>{
            if(expected==0)item.Save(cancel.Token);
            else item.Enable(cancel.Token);
        });
    }
    private void Secondary(object sender,RoutedEventArgs e){}
    private void Leave(object sender,RoutedEventArgs e)=>Stop();
    private void Stop()
    {
        if(Ended || closing)return;
        closing=true;
        pressed=-1;
        cancel.Cancel();
        Refresh();
    }
    private void Refresh()
    {
        if(Ended)return;
        if(worker!=null)
        {
            if(!worker.IsCompleted)return;
            if(worker.IsFaulted || worker.IsCanceled)
            {
                _=worker.Exception;
                Failed=!closing;
                closing=true;
            }
            worker=null;
            if(Page==3)closing=true;
            if(!closing)
            {
                Display(2);
                if(Claimed)Console.WriteLine("READY enable");
            }
        }
        if(age.Elapsed.TotalMinutes>=5)closing=true;
        if(!closing)
        {
            MainButton.IsEnabled=Page is 0 or 2 && age.Elapsed.TotalMilliseconds>=600;
            return;
        }
        Ended=true;
        timer.Stop();
        cancel.Dispose();
        if(Claimed)Dispatcher.BeginInvoke(new Action(Close));
    }
#if KEEP_CHECK
    internal void TestClick(bool fresh=true)
    {
        Require(!Claimed && !IsLoaded);
        if(fresh)Press();
        MainButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    }
    internal void Pump()=>Refresh();
    internal void CancelPage()=>Stop();
#endif
}
