using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace Rightpad.Face.PersonalFit;

internal enum Use { Memory,Train }
internal static class Host
{
    internal static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    internal static readonly string Folder=Directory.GetParent(Here)!.Parent!.FullName;
    internal static string Scratch=>Path.Combine(Folder,"scratch");
    internal static string EvidencePath=>Path.Combine(Folder,"evidence");
    internal static bool Claimed {get;set;}
    // The original trainer returns a sealed pair in memory after CPU parity.
    // No source or writer for the protected versions is linked here.
    internal static Use Mode=>Use.Train;
    internal static void Require(bool ok)
    {
        if(!ok)throw new InvalidDataException("Keep contract");
    }
}
internal static class Live
{
    [STAThread]
    private static int Main(string[] args)
    {
        if(!Environment.Is64BitProcess || Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !Regex.IsMatch(Here,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\\candidate\\(once|check)\z"))
            return 64;
        string stage="start";
        try
        {
            foreach(string p in new[]{Here,EvidencePath,Scratch})
                for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)
                    if(!d.Exists || d.Attributes.HasFlag(FileAttributes.ReparsePoint))return 64;
            RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
#if KEEP_CHECK
            if(args is not ["--verify" or "--check-cold"] || !Here.EndsWith(@"\check") ||
                Environment.GetEnvironmentVariable("RIGHTPAD_KEEP_ONCE") is {Length:>0})return 64;
            stage="generated";
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try {Checks.Run(args[0]=="--check-cold");}
            finally {app.Shutdown();}
#else
            bool cold=args is ["--reload"];
            if(!cold && args is not ["--confirm"] || !Here.EndsWith(@"\once") ||
                !Environment.UserInteractive || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
                Environment.GetEnvironmentVariable("RIGHTPAD_KEEP_ONCE")!=args[0])return 64;
            Environment.SetEnvironmentVariable("RIGHTPAD_KEEP_ONCE",null);
            using var single=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
            try {if(!single.WaitOne(0))return 64;}catch(AbandonedMutexException){}
            try
            {
                string marker=Path.Combine(EvidencePath,"claimed");
                var store=LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
                if(cold)
                {
                    stage="reload";
                    if(!File.Exists(marker) || !Console.IsInputRedirected)return 64;
                    var proof=Console.ReadLine()??"";
                    Require(Regex.IsMatch(proof,@"\A[A-F0-9]{64}\z"));
                    Candidate.Reload(store,proof);
                    Console.WriteLine("PASS cold selection parent CPU");
                    return 0;
                }
                using(File.Open(marker,FileMode.CreateNew)){}
                Claimed=true;
                stage="rebuild";
                var item=Candidate.Prepare(store);
                stage="card";
                using(item)
                {
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    try
                    {
                        var panel=new FitWindow(item);
                        panel.ContentRendered+=(_,_)=>Console.WriteLine("READY save");
                        panel.ShowDialog();
                        Require(panel.Ended);
                        if(panel.Failed)
                        {
                            stage=item.Saved.HasValue?"saved":"save";
                            throw new IOException();
                        }
                    }
                    finally {app.Shutdown();}
                }
                Require(item.Cleared);
                if(item.Enabled)Console.WriteLine("ACTIVE "+item.Receipt);
                else Console.WriteLine(item.Saved.HasValue?"SAVED only":"NO save");
                Console.WriteLine("CLOSED");
            }
            finally{Claimed=false;single.ReleaseMutex();}
#endif
            return 0;
        }
        catch(Exception e)
        {
#if KEEP_CHECK
            Console.Error.WriteLine(stage+" "+e);
#else
            Console.Error.WriteLine("STOP "+stage+" "+e.GetType().Name);
#endif
            return 67;
        }
    }
}
