using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.Demonstration;
using System.Windows;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.TcnTrial;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal static class Controller
{
    internal static long Us(long ticks)=>Time.Us(ticks);
    internal static void Require(bool ok,string step)
    {
        if(!ok) throw new InvalidDataException(step);
    }
}

internal static class Desktop
{
    [DllImport("user32.dll")]
    private static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    private static extern bool GetUserObjectInformation(nint obj,int index,StringBuilder name,int bytes,out int used);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(nint desktop);
    internal static bool Available()
    {
        // DESKTOP_READOBJECTS, UOI_NAME. No switching, activation or input.
        var handle=OpenInputDesktop(0,false,1);
        if(handle==0) return false;
        try {
            var name=new StringBuilder(64);
            return GetUserObjectInformation(handle,2,name,128,out _) &&
                string.Equals(name.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseDesktop(handle); }
    }
}

// CurrentB checks both this gate and the process-wide one-shot claim.
internal static class Vision
{
    private static int state;
    internal static bool Granted=>Volatile.Read(ref state)==1;
    internal static PersonalModel Open()
    {
        if(!PairWindow.Claimed || Interlocked.CompareExchange(ref state,1,0)!=0)
            throw new InvalidOperationException("Single read only");
        return CurrentB.Read();
    }
    internal static void End()=>Interlocked.Exchange(ref state,2);
}

internal static class PairWindow
{
    private static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string Root=Directory.GetParent(Here)!.Parent!.FullName;
    internal const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    internal static bool Checking { get;private set; }
    internal static readonly string Scratch=Path.Combine(Root,"scratch");
    internal static bool Claimed { get; private set; }
    internal static bool Training;

    [STAThread]
    private static int Main(string[] args)
    {
        if(!Regex.IsMatch(Root,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-tcntrial-r[1-9][0-9]*\z") ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" || !Environment.Is64BitProcess) return 64;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        bool once=Here==Path.Combine(Root,"candidate","once");
        bool check=Here==Path.Combine(Root,"candidate","check");
        bool camera=File.Exists(Path.Combine(Here,"TinyVideo.exe"));
        string tail=Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"";
        string grant=Environment.GetEnvironmentVariable("RIGHTPAD_TCNTRIAL_ONCE")??"";
        string evidence=Path.Combine(Root,"evidence");
        if(check && !camera && grant.Length==0 && tail.Length==0 && args is ["--verify"]) {
            try {
                Require(!Claimed && !Vision.Granted,"Fixture only");
                Protection.Test();
                CurrentB.Test();
                Checking=true;
                var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                Checks.Verify(evidence);
                app.Shutdown();
                Require(!Claimed && !Vision.Granted,"Unexpected grant");
                Console.WriteLine("PASS isolated TCN trial");
                return 0;
            }
            catch(Exception failure) {Console.Error.WriteLine(failure);return 1;}
        }
        if(args is ["--control"] && check && !camera && grant.Length==0 && tail.Length==0) {
            try {
                if(!Desktop.Available()) return 66;
                var protection=new Protection(false);
                protection.Poll(true);
                Thread.Sleep(1100);
                protection.Poll(true);
                Console.WriteLine("PASS receiver read-only control guard");
                return 0;
            } catch {return 66;}
        }
        if(args is not ["--panel"] || !once || !camera || !Environment.UserInteractive ||
            !Console.IsOutputRedirected || grant!="TCN_TRIAL" || !Regex.IsMatch(tail,@"\A[A-Za-z0-9&_%.-]+\z") ||
            !Desktop.Available() || File.Exists(Path.Combine(Here,"drawings.bin"))) return 64;
        using var exclusive=new Mutex(false,@"Global\Rightpad.EyeModels.v1");
        try {if(!exclusive.WaitOne(0)) return 65;} catch(AbandonedMutexException) {}
        try {
            using(File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)) {}
            Claimed=true;
            var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
            using var run=new Trial();
            var window=new FitWindow(run);
            window.ContentRendered+=(_,_)=>Console.WriteLine("READY panel=idle");
            int code=app.Run(window);
            run.Dispose();
            if(code!=0 || !window.Ended || window.Failed || !window.Empty || !run.Empty ||
                Vision.Granted || Training)
                throw new InvalidOperationException("Run not cleared");
            if(window.Shared!=null) Console.WriteLine("STAGE complete");
            else Console.WriteLine("STOP cancelled");
            if(window.Shared!=null) Console.WriteLine(window.Shared);
            Console.WriteLine("CLOSED");
            return 0;
        }
        catch {Console.WriteLine("STOP panel");return 67;}
        finally {exclusive.ReleaseMutex();}
    }
}
