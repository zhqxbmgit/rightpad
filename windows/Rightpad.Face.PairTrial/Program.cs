using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Rightpad.Face.PairWatch;

// This assembly has its own permanent, cross-revision control-only claim.
// It cannot start the observer or read, replace or consume its ticket.
internal static class SingleUse
{
    internal static string? Lease;
    internal const string Marker=@"C:\rightpad-artifacts\test-results\20261227-face-pairtrial-used";
    internal static bool GuardClaim()
    {
        if(Lease==null || File.Exists(Marker)) return false;
        using var stream=new FileStream(Marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(System.Text.Encoding.ASCII.GetBytes(Lease));
        stream.Flush(true);
        return true;
    }
}


internal enum NightPhase { Preview, Warmup, Timing, Switching, Releasing, Complete, Cancelled }
internal readonly record struct Progress(NightPhase Phase,int Leg,long Origin);

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if(args is ["--scheduled",var lease,var mode]) return Independent.Run(lease,mode);
            if(args is ["--fixture"])
            {
                ForegroundChecks.Run();
                Independent.Exercise();
                using var guard=new Independent("Fixture");
                var transfer=new FocusTransfer();
                transfer.Simulate(guard.Manual,CancellationToken.None,false);
                transfer.Simulate(()=>guard.Finish(),CancellationToken.None,true);
                Console.WriteLine("PASS two virtual handoffs with independent task");
                return 0;
            }
            if(args is not (["--inspect"] or ["--focus-only"] or ["--trial"]) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE"))) return 64;
            if(args[0]=="--inspect")
            {
                using var probe=new Independent("Inspect");
                probe.Finish();
                Console.WriteLine("PASS automatic face EV=0 ISO=100..6400 preview=off");
                return 0;
            }
            bool live=args[0]=="--trial";
            if(live && (File.Exists(SingleUse.Marker) ||
                Environment.GetEnvironmentVariable("RIGHTPAD_EXPOSURE_REQUEST")!="r10-control-only")) return 64;
            // Complete the independent host startup before displaying the
            // viewer. From its first activation all focus rules remain strict.
            using var owner=new Independent(live?"Observe":"Inspect");
            var window=new TrialWindow(live,owner);
            window.ShowDialog();
            return window.Code;
        }
        catch(Exception ex)
        {
            Console.WriteLine("INCOMPLETE "+ex.GetType().Name);
            return 70;
        }
    }
}

internal sealed class TrialWindow : Window
{
    private readonly FocusTransfer transfer=new();
    private readonly CancellationTokenSource stop=new();
    private readonly bool live;
    private readonly Independent guard;
    private volatile NightPhase phase=NightPhase.Preview;
    private bool finished,began;
    internal int Code { get; private set; }=70;

    internal TrialWindow(bool live,Independent guard)
    {
        this.live=live;
        this.guard=guard;
        Title="rightpad · 曝光保护验证";
        Width=528;Height=190;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        ResizeMode=ResizeMode.CanMinimize;
        Background=new SolidColorBrush(Color.FromRgb(9,24,36));
        var panel=new StackPanel { VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24) };
        panel.Children.Add(new TextBlock {
            Text=live?"正在验证曝光切换与恢复":"正在核对窗口切换，不改曝光",
            FontSize=25,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White });
        panel.Children.Add(new TextBlock {Text="无视频取景。寻影大师会短暂出现，无需操作。",
            Margin=new Thickness(0,14,0,0),FontSize=17,Foreground=Brushes.LightBlue});
        Content=panel;
        Closing+=(_,e)=>{if(!finished){e.Cancel=true;stop.Cancel();}};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized) stop.Cancel();};
        Deactivated+=(_,_)=>
        {
            if(began && !finished && !transfer.Expected(new(phase,2,0),WindowState==WindowState.Minimized))
            {
                Console.WriteLine("INTERRUPTED unexpected focus "+phase);
                stop.Cancel();
            }
        };
        ContentRendered+=Begin;
    }

    private async void Begin(object? sender,EventArgs args)
    {
        if(began) return;
        began=true;
        try
        {
            Activate();
            var handle=new WindowInteropHelper(this).Handle;
            transfer.Bind(handle,()=>
            {
                var check=Dispatcher.InvokeAsync(()=>IsActive && WindowState!=WindowState.Minimized);
                return check.Task.Wait(1200) && check.Task.Result;
            });
            for(int i=0;i<100 && !IsActive;i++) await Task.Delay(100);
            if(!IsActive || !transfer.ViewerInFront) throw new InvalidOperationException("Foreground");
            await Task.Run(Check);
            Code=0;
        }
        catch(Exception ex)
        {
            Console.WriteLine($"INCOMPLETE {phase} {ex.GetType().Name}");
        }
        finally { finished=true;Close();stop.Dispose(); }
    }

    private void Check()
    {
        stop.Token.ThrowIfCancellationRequested();
        transfer.Pin();
        var probe=new Center();
        bool minimized=Desktop.IsIconic(probe.Handle);
        if(!probe.ReadAuto() || !transfer.ViewerInFront) throw new InvalidDataException();
        guard.Check();
        Console.WriteLine($"ARMED auto face EV=0 ISO=100..6400 preview=off minimized={minimized}");
        bool manual=false;
        try
        {
            phase=NightPhase.Switching;
            transfer.Exchange(()=>
            {
                if(!probe.ReadAuto()) throw new InvalidDataException();
                stop.Token.ThrowIfCancellationRequested();
                if(live)
                {
                    guard.Manual();
                    manual=true;
                    Console.WriteLine("MANUAL shutter=1/60 ISO=6400 preview=off");
                }
            },stop.Token);
            if(Desktop.IsIconic(probe.Handle)!=minimized || !transfer.ViewerInFront) throw new InvalidDataException();
            Console.WriteLine("PASS first focus and window state returned");
            stop.Token.ThrowIfCancellationRequested();
        }
        finally
        {
            phase=NightPhase.Releasing;
            // If the viewer vanishes, the independent task still owns recovery.
            if(transfer.ViewerInFront && (manual || !live))
                transfer.Exchange(()=>guard.Finish(),CancellationToken.None);
            else guard.Finish();
        }
        if(!transfer.ViewerInFront || Desktop.IsIconic(probe.Handle)!=minimized ||
            !probe.ReadAuto() || !probe.ReadAuto()) throw new InvalidDataException();
        stop.Token.ThrowIfCancellationRequested();
        Console.WriteLine("PASS second focus and window state returned");
        Console.WriteLine("CONFIRMED auto face EV=0 ISO=100..6400 preview=off guardExit=0");
    }
}
