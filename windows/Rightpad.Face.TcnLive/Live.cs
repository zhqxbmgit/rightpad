using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Rightpad.Face.GameCheck;
using Rightpad.Face.TcnLibrary;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

internal sealed partial class FitWindow
{
    internal Trial Run => trial;
    internal void Bind(LiveSource input)
    {
        MainButton.Click+=(_,_)=>{
            if(trial.Page==Step.Lights)input.Confirm(0);
        };
        if(Host.Claimed)
        {
            Step? previous=null;
            tick.Tick+=(_,_)=>{
                if(trial.Page!=previous)
                {
                    previous=trial.Page;
                    Console.WriteLine("PANEL "+trial.Page);
                }
                if(trial.Page==Step.Done && trial.Saved.HasValue)
                    Note.Text="关闭后会重新加载刚保存的版本。只有点击交给助手才会交回本次汇总。";
            };
        }
    }
}

internal static class Live
{
    private static readonly string Here=AppContext.BaseDirectory;
    private static readonly string Root=Directory.GetParent(Path.TrimEndingDirectorySeparator(Here))!.Parent!.FullName;
    private static readonly string Evidence=Path.Combine(Root,"evidence");
    private static readonly Protection Control=new(false);
    private static int allowed=-1;
    private static volatile bool failed=false;
    internal static bool Authorized(bool lighting)
    {
        int wanted=lighting?1:0;
        return !failed && Interlocked.CompareExchange(ref allowed,-1,wanted)==wanted;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if(!Host.ValidPath())return 64;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
#if TCN_FIXTURE
        if(args is not ["--verify" or "--cold"])return 64;
        try
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Protection.Test();
            Checks.Verify(args[0]=="--cold");
            app.Shutdown();
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
#else
        if(!Path.Exists(Path.Combine(Here,"TinyVideo.exe")) || !Environment.UserInteractive ||
            !Console.IsOutputRedirected || !Desktop.Available())return 64;
        if(args is ["--control"])
        {
            try
            {
                Control.Poll(true);
                Thread.Sleep(1100);
                Control.Poll(true);
                Console.WriteLine("PASS control");
                return 0;
            }
            catch { return 66; }
        }
        bool train=args is ["--train"];
        string kind=train?"Train":"Lamps";
        if(!train && args is not ["--reload"] ||
            !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"",@"\A[A-Za-z0-9&_%.-]+\z") ||
            Environment.GetEnvironmentVariable("RIGHTPAD_TCNLIBRARY_ONCE")!="TCN_"+kind ||
            !File.Exists(Path.Combine(Evidence,kind+".role")) ||
            File.Exists(Path.Combine(Evidence,"claimed")))return 64;
        Guid expected=Guid.Empty;
        if(!train && (!Guid.TryParseExact(Environment.GetEnvironmentVariable("RIGHTPAD_EXPECTED_TCN"),"N",out expected)
            || expected==Guid.Empty))return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_EXPECTED_TCN",null);
        try
        {
            Control.Poll(true);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            using var session=train?LocalSession.Training(true):LocalSession.Current();
            var dispatcher=Dispatcher.CurrentDispatcher;
            using var monitor=new CancellationTokenSource();
            Action? abort=null;
            var guard=Task.Run(async ()=>{
                try
                {
                    while(!monitor.IsCancellationRequested)
                    {
                        await Task.Delay(250,monitor.Token);
                        if(!Desktop.Available())throw new IOException();
                        Control.Poll(true);
                    }
                }
                catch(OperationCanceledException)when(monitor.IsCancellationRequested){}
                catch
                {
                    failed=true;
                    Interlocked.Exchange(ref allowed,-1);
                    _=dispatcher.BeginInvoke(()=>abort?.Invoke(),DispatcherPriority.Send);
                }
            });
            Guid committed=Guid.Empty;
            string? summary=null;
            try
            {
                bool lamps=!train;
                if(train)
                {
                    using var lesson=new LessonWindow(session);
                    abort=lesson.Abort;
                    lesson.ContentRendered+=(_,_)=>Console.WriteLine("READY panel=idle");
                    Interlocked.Exchange(ref allowed,0);
                    lesson.ShowDialog();
                    Interlocked.Exchange(ref allowed,-1);
                    abort=null;
                    if(!lesson.Ended || !lesson.Clean || failed)throw new InvalidOperationException();
                    lamps=lesson.Page==Lesson.Ready;
                    if(lesson.SharedShort && session.Insufficient!=null)
                        summary="SHORT "+session.Insufficient;
                }
                if(lamps)
                {
                    if(failed || !Desktop.Available())throw new InvalidOperationException();
                    var input=new LiveSource(true);
                    if(session.Panel(input.Lights) is not FitWindow w ||
                        !train && w.Run.Current?.Id!=expected)throw new InvalidDataException("No matching version");
                    w.Bind(input);
                    abort=w.RequestClose;
                    w.ContentRendered+=(_,_)=>Console.WriteLine(train?"READY panel=trial":"READY panel=reloaded");
                    Interlocked.Exchange(ref allowed,1);
                    w.ShowDialog();
                    Interlocked.Exchange(ref allowed,-1);
                    abort=null;
                    if(!w.Ended || !w.Empty || !w.Run.Clean || failed)throw new InvalidOperationException();
                    if(w.Run.Saved is {} saved)committed=saved.Id;
                    if(session.Shared is {} result)
                        summary=$"COUNTS {result.Left},{result.Right},{result.Frames},{result.Losses},{result.Checked},{result.Matched}";
                }
            }
            finally
            {
                Interlocked.Exchange(ref allowed,-1);
                monitor.Cancel();
                guard.GetAwaiter().GetResult();
                session.Dispose();
                app.Shutdown();
            }
            if(failed)throw new InvalidOperationException();
            if(committed!=Guid.Empty)Console.WriteLine($"COMMIT {committed:N}");
            if(summary!=null)Console.WriteLine(summary);
            Console.WriteLine("CLOSED");
            return 0;
        }
        catch { Console.WriteLine("STOP panel");return 67; }
#endif
    }
}
