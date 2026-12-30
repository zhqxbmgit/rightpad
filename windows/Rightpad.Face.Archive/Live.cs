using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Portable;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

internal static class Host
{
    internal static bool Claimed {get;set;}
    internal static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    internal static readonly string TaskFolder=Directory.GetParent(Here)!.Parent!.FullName;
    internal static string Scratch=>Path.Combine(TaskFolder,"scratch");
}

internal static class Live
{
    private static int grant;
    private static volatile bool failed;
    internal static bool Authorized(bool lighting)=>Host.Claimed && !failed &&
        Interlocked.Exchange(ref grant,0)==(lighting?2:1);

    [STAThread]
    private static int Main(string[] args)
    {
        bool onset=args is ["--onset-lamps"];
        bool lights=onset || args is ["--lamps"];
        if(!lights && args is not ["--lesson"] || !Environment.UserInteractive || !Environment.Is64BitProcess ||
            !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
            Environment.GetEnvironmentVariable("RIGHTPAD_LESSON_ONCE")!=(onset?"OnsetLampsOnly":lights?"LampsOnly":"ArchiveOnly") ||
            !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"",
                @"\A[A-Za-z0-9&_%.-]+\z") ||
            !Regex.IsMatch(Host.Here,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-archive-r[1-9][0-9]*\\candidate\\once\z"))
            return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_LESSON_ONCE",null);
        try
        {
            var evidence=Path.Combine(Host.TaskFolder,"evidence");
            foreach(var folder in new[]{Host.Here,Host.Scratch,evidence})
                for(var d=new DirectoryInfo(folder);d!=null;d=d.Parent)
                    if(!d.Exists || d.Attributes.HasFlag(FileAttributes.ReparsePoint))return 64;
            if(!File.Exists(Path.Combine(Host.Here,"TinyVideo.exe")) ||
                !File.Exists(Path.Combine(Host.Here,"locator.py")) || !Desktop.Available())return 64;
            string path=@"C:\rightpad-personal\face";
            if(Environment.GetEnvironmentVariable("RIGHTPAD_PICK_PORTABLE")=="1")
            {
                if(!lights || onset)return 64;
                var dialog=new Microsoft.Win32.OpenFolderDialog{Title="选择只读试灯的个人资料目录",Multiselect=false};
                if(dialog.ShowDialog()!=true){Console.WriteLine("CANCEL folder");return 0;}
                path=dialog.FolderName;
            }
            var store=LocalStore.Open(path,@"C:\rightpad",@"C:\rightpad-artifacts");
            if(!Directory.Exists(Path.Combine(store.Root,"models","tcn")))return 64;
            var control=new Protection(false);
            control.Poll(true);
            Thread.Sleep(1050);
            control.Poll(true);
            using var single=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
            try{if(!single.WaitOne(0))return 64;}catch(AbandonedMutexException){}
            try
            {
                using(File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)){}
                Host.Claimed=true;
                return Run(control,store,lights,onset);
            }
            finally{ Host.Claimed=false;single.ReleaseMutex(); }
        }
        catch{ Console.Error.WriteLine("STOP lesson");return 67; }
    }

    private static int Run(Protection control,LocalStore store,bool lights,bool onset)
    {
        RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        string? shared=null;
        try
        {
            using var session=lights?null:new CaptureScope(store);
            using var lesson=session==null?null:new LessonWindow(session);
            using var trial=lights?new Trial(store,onset):null;
            var lamps=trial==null?null:FitWindow.OpenPortable(trial,new LiveSource(true));
            Window page=lights?lamps!:lesson!;
            Action abort=lights?lamps!.RequestClose:lesson!.Abort;
            using var stop=new CancellationTokenSource();
            var monitor=Task.Run(async ()=>{
                try
                {
                    while(!stop.IsCancellationRequested)
                    {
                        await Task.Delay(250,stop.Token);
                        if(!Desktop.Available())throw new IOException();
                        control.Poll(true);
                    }
                }
                catch(OperationCanceledException)when(stop.IsCancellationRequested){}
                catch
                {
                    failed=true;
                    Interlocked.Exchange(ref grant,0);
                    _=page.Dispatcher.BeginInvoke(abort,System.Windows.Threading.DispatcherPriority.Send);
                }
            });
            page.ContentRendered+=(_,_)=>Console.WriteLine(lights?"READY lamps":"READY lesson");
            try
            {
                Interlocked.Exchange(ref grant,lights?2:1);
                page.ShowDialog();
            }
            finally
            {
                Interlocked.Exchange(ref grant,0);
                stop.Cancel();monitor.GetAwaiter().GetResult();
            }
            if(failed)throw new InvalidOperationException();
            if(lights)
            {
                if(!lamps!.Ended || !lamps.Empty || !trial!.Clean)throw new InvalidOperationException();
                if(lamps.Shared is {} s)shared=$"LIGHTS {s.Left},{s.Right},{s.Frames},{s.Losses}";
            }
            else
            {
                if(!lesson!.Ended || !lesson.Clean)throw new InvalidOperationException();
                if(lesson.Shared && session!.Saved)
                    shared=$"SAVED {session.FitCount},{session.CheckCount},{(session.Assessed?1:0)}";
                else if(lesson.SharedShort)shared="SHORT";
            }
        }
        finally{app.Shutdown();}
        if(shared!=null)Console.WriteLine(shared);
        Console.WriteLine("CLOSED");
        return 0;
    }
}
