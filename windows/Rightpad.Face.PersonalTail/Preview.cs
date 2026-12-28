using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Rightpad.Face.PersonalWindow;
using static Rightpad.Face.PersonalWindow.WindowChecks;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private enum End { Confirm, Stop, Focus, Watchdog }

    private static int Preview(bool synthetic,string folder)
    {
        string package=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        string task=Path.GetFullPath(Path.Combine(package,"..",".."));
        string evidence=Path.Combine(task,"evidence");
        if(package.StartsWith(@"\\",StringComparison.Ordinal) ||
            package!=Path.Combine(task,"candidate","personal-preview") ||
            folder!=Path.Combine(evidence,synthetic?"preview-pattern":"preview-once") ||
            !Directory.Exists(folder) || Directory.EnumerateFileSystemEntries(folder).Any() ||
            !File.Exists(Path.Combine(package,"TinyVideo.exe"))) return 64;
        if(synthetic)
        {
            foreach(var trial in Enum.GetValues<End>()) CheckPreview(folder,trial);
            Console.WriteLine("PASS P3e preview pattern only");
            return 0;
        }
        if(!Environment.UserInteractive || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !File.Exists(Path.Combine(evidence,"preview-ready.json"))) return 64;
        using var once=new FileStream(Path.Combine(folder,"used"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        var link=TailLink.Preview(false);
        var window=ShowOnce(link);
        if(!window.PreviewStarted)
        {
            Console.WriteLine("STOP preview not started");
            return 0;
        }
        Need(window.PreviewReleased && window.Stopped && window.Raster.Source==null &&
            window.CueCount==0 && link.Count==0 && link.StartTime==0,"preview release");
        Console.WriteLine(window.PreviewDraws>0?"PASS P3e preview released":"STOP preview before first frame");
        return 0;
    }

    private static ObservationWindow ShowOnce(TailLink link)
    {
        var window=new ObservationWindow(null,tail:link);
        var waiting=Stopwatch.StartNew();
        PageState? stoppedPage=null;
        var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(250) };
        window.ContentRendered+=(_,_)=>Console.WriteLine(link.RightOnly?"RIGHT waiting for click":
            link.CheckOnly?"CHECK waiting for click":"PREVIEW waiting for click");
        timer.Tick+=(_,_)=>
        {
            if(!window.PreviewStarted)
            {
                if(waiting.Elapsed.TotalMinutes>=5) window.Close();
            }
            else if(!window.Stopped) waiting.Restart();
            else if(link.RightOnly)
            {
                if(stoppedPage!=window.State)
                {
                    stoppedPage=window.State;
                    waiting.Restart();
                }
                if(waiting.Elapsed.TotalMinutes>=5) window.Close();
            }
            else if(link.Guided && window.State is PageState.Review or PageState.Choice)
            {
                if(waiting.Elapsed.TotalMinutes>=5) window.Close();
            }
            else if(waiting.Elapsed.TotalSeconds>=(link.Guided?30:5)) window.Close();
        };
        try
        {
            timer.Start();
            window.ShowDialog();
        }
        finally
        {
            timer.Stop();
            link.Stop();
            try { link.Completion.GetAwaiter().GetResult(); }
            finally { link.Clear(); }
        }
        return window;
    }

    private static void CheckPreview(string folder,End trial)
    {
        var link=TailLink.Preview(true);
        var w=new ObservationWindow(null,true,link);
        try
        {
            Need(w.State==PageState.Home && w.HomePanel.Visibility==Visibility.Collapsed &&
                w.MessagePanel.Visibility==Visibility.Visible && !w.PreviewStarted && w.Stopped,"no automatic start");
            if(trial==End.Confirm) Capture(w,folder,"home");
            Click(w,w.Go);
            var wait=Stopwatch.StartNew();
            while(w.PreviewDraws<5 && !link.Completion.IsCompleted && wait.ElapsedMilliseconds<8000)
            {
                Thread.Sleep(32);
                w.TailTick();
            }
            Need(w.PreviewDraws>=5 && w.State==PageState.Preview && w.Go.IsEnabled &&
                w.Raster.Source!=null && !link.Confirm(link.Now) && link.StartTime==0 && link.Count==0,"preview only");
            if(trial==End.Confirm)
            {
                var bytes=new byte[640*360*4];
                ((System.Windows.Media.Imaging.BitmapSource)w.Raster.Source!).CopyPixels(bytes,640*4,0);
                bool Pixel(int x,int y,byte b,byte g,byte r)
                {
                    int i=(y*640+x)*4;
                    return bytes[i]==b && bytes[i+1]==g && bytes[i+2]==r;
                }
                Need(Pixel(0,0,0,0,0) && Pixel(250,180,255,128,0) && Pixel(390,180,0,0,255) &&
                    Pixel(320,110,0,128,255) && Pixel(320,250,255,0,0),"preview rotation and sides");
                Array.Clear(bytes);
                Capture(w,folder,"preview");
                w.TailTick();
                Click(w,w.Go);
            }
            if(trial==End.Stop) Click(w,w.Back);
            if(trial==End.Focus) w.LoseFocus();
            if(trial==End.Watchdog)
            {
                // No UI heartbeats. The feed must release before the UI resumes.
                link.Completion.WaitAsync(TimeSpan.FromSeconds(9)).GetAwaiter().GetResult();
                w.TailTick();
            }
            Need(w.Raster.Source==null && !w.PreviewReleased,"image clear before acknowledgement");
            link.Completion.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            wait.Restart();
            while(!w.Stopped && wait.ElapsedMilliseconds<3000) { Drain();Thread.Sleep(5); }
            Need(w.PreviewReleased && w.Stopped && w.State==PageState.Result && w.CueCount==0 &&
                w.PreviewConfirmed==(trial==End.Confirm) && link.Count==0 && link.StartTime==0,"preview result");
            if(trial==End.Confirm) Capture(w,folder,"stopped");
            bool rejected=false;
            try { link.Start(); } catch(InvalidOperationException) { rejected=true; }
            Need(rejected,"disallow restart");
            Console.WriteLine($"PASS preview {trial} samples=0 cues=0 singleRun=True");
        }
        finally
        {
            link.Stop();
            link.Completion.GetAwaiter().GetResult();
            Drain();
            w.Close();
        }
    }
}
