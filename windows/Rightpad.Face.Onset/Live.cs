using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using Rightpad.Face.Binocular;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Portable;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

internal static class Live
{
    private static int grant;
    internal static bool Authorized(bool lighting)=>Host.Claimed && lighting && Interlocked.Exchange(ref grant,0)==1;

    private static Trial Rebuild(CancellationToken token)
    {
        var store=LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
        var lesson=store.Inspect(store.Sessions().Single(),false,token);
        if(lesson.CapturedUtc<new DateTime(2026,12,29,3,20,28,DateTimeKind.Utc) ||
           lesson.CapturedUtc>new DateTime(2026,12,29,3,22,06,DateTimeKind.Utc))
            throw new InvalidDataException("Wrong lesson");
        using var set=new Examples();
        var pair=new float[EyeCrop.Pair];
        try
        {
            for(int k=0;k<16;k++)
            {
                token.ThrowIfCancellationRequested();
                var q=Recorder.Plan[k];
                var c=lesson.Clips[k];
                if(q.Check || q.Group!=k || q.Pass>1 || c.Group!=k || c.Cue!=q.Cue.ToString() ||
                    c is not {Split:Partition.Train,Excluded:Omission.None,Encoding:Pixels.AlignedGrayFloat})
                    throw new InvalidDataException("Wrong group");
                var frames=store.LoadClip(lesson.Id,k,Partition.Train,token);
                try
                {
                    foreach(var frame in frames)
                    {
                        token.ThrowIfCancellationRequested();
                        frame.ToNetwork(pair);
                        set.Add(q,frame.RelativeUs,pair);
                    }
                }
                finally {foreach(var frame in frames)frame.Dispose();}
            }
        }
        finally {Array.Clear(pair);}
        if(!lesson.Clips.Take(16).SequenceEqual(store.Inspect(lesson.Id,false,token).Clips.Take(16)))
            throw new InvalidDataException("Source changed");
        return Onset.Fit(set,token);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        var tail=Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"";
        if(args is not ["--onset"] || !Environment.UserInteractive || !Environment.Is64BitProcess ||
            !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
            Environment.GetEnvironmentVariable("RIGHTPAD_ONSET_ONCE")!="MemoryLamps" ||
            !Regex.IsMatch(tail,@"\A[A-Za-z0-9&_%.-]+\z") ||
            !Regex.IsMatch(Host.Here,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-onset-r[1-9][0-9]*\\candidate\\once\z"))
            return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_ONSET_ONCE",null);
        Environment.SetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE",null);
        string step="preflight";
        try
        {
            var ev=Path.Combine(Host.TaskFolder,"evidence");
            foreach(var folder in new[]{Host.Here,Host.Scratch,ev})
                for(var d=new DirectoryInfo(folder);d!=null;d=d.Parent)
                    if(!d.Exists || d.Attributes.HasFlag(FileAttributes.ReparsePoint))return 64;
            if(!File.Exists(Path.Combine(Host.Here,"TinyVideo.exe")) ||
               !File.Exists(Path.Combine(Host.Here,"locator.py")) || !Desktop.Available())return 64;
            var control=new Protection(false);
            control.Poll(true);
            Thread.Sleep(1050);
            control.Poll(true);
            using var single=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
            try{if(!single.WaitOne(0))return 64;}catch(AbandonedMutexException){}
            try
            {
                using(File.Open(Path.Combine(ev,"claimed"),FileMode.CreateNew)){}
                Host.Claimed=true;
                step="fit";
                Console.WriteLine("PREPARE onset");
                var result=Run(control,tail,ref step);
                if(result is {} s)Console.WriteLine($"LIGHTS {s.Left},{s.Right},{s.Frames},{s.Losses}");
                Console.WriteLine("CLOSED");
                return 0;
            }
            finally {Host.Claimed=false;single.ReleaseMutex();}
        }
        catch(Exception e){Console.Error.WriteLine($"STOP {step} {e.GetType().Name}");return 67;}
    }

    private static Report? Run(Protection control,string tail,ref string step)
    {
        RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        using var stop=new CancellationTokenSource();
        using var lost=new CancellationTokenSource();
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
            catch{Interlocked.Exchange(ref grant,0);lost.Cancel();}
        });
        Report? shared=null;
        try
        {
            using var trial=Rebuild(lost.Token);
            lost.Token.ThrowIfCancellationRequested();
            Console.WriteLine("VERIFIED CPU");
            step="panel";
            Environment.SetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE",tail);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try
            {
                var input=new LiveSource(true);
                var page=FitWindow.OpenOnset(trial,input);
                using var abort=lost.Token.Register(()=>page.Dispatcher.BeginInvoke(
                    new Action(page.RequestClose),System.Windows.Threading.DispatcherPriority.Send));
                page.ContentRendered+=(_,_)=>Console.WriteLine("READY onset");
                Interlocked.Exchange(ref grant,1);
                lost.Token.ThrowIfCancellationRequested();
                page.ShowDialog();
                if(!page.Ended || !page.Empty || !trial.Clean ||
                    page.Shared!=null && !input.Empty)throw new InvalidOperationException("Cleanup");
                shared=page.Shared;
            }
            finally {Interlocked.Exchange(ref grant,0);app.Shutdown();}
        }
        finally
        {
            stop.Cancel();
            monitor.GetAwaiter().GetResult();
        }
        lost.Token.ThrowIfCancellationRequested();
        return shared;
    }
}
