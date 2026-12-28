// Standalone Windows launcher. No receiver handles, HID calls, hooks or global settings.
// A Windows job owns only the exact Godot child. Losing this guardian closes that job.
using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.ComponentModel;

static class Guardian
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Startup {
        public int size; public string reserved, desktop, title;
        public int x,y,w,h,cx,cy,fill,flags; public short show,cb;
        public IntPtr buffer,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Child {public IntPtr process, thread; public uint pid,tid;}
    [StructLayout(LayoutKind.Sequential)] struct Limits {
        public long processTime,jobTime; public uint flags;
        public UIntPtr min,max; public uint active; public UIntPtr affinity;
        public uint priority, scheduling;
        public ulong ro,wo,other,rb,wb,ob;
        public UIntPtr processMemory,jobMemory,peak,peakJob;
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr devmode,uint flags,uint access,IntPtr attributes);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attrs,string name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job,int cls,ref Limits limits,int length);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern bool CreateProcess(string exe,StringBuilder command, IntPtr p,IntPtr t,bool inherit,uint flags,IntPtr env,string cwd,ref Startup startup,out Child child);
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint ResumeThread(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr p,uint timeout);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr p,out uint status);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int MessageBox(IntPtr w,string text,string title,uint f);
    static string root;
    static void Log(string m) {File.AppendAllText(Path.Combine(root,"guardian.log"),DateTime.UtcNow.ToString("o")+" "+m+Environment.NewLine);}
    static void Check(bool ok) {if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());}
    static string Quote(string v) {return "\""+v+"\"";}
    static int Main(string[] args) {
        bool guided=args.Length==1 && args[0]=="--guided";
        bool calibrate=args.Length==1 && args[0]=="--calibrate";
        int tenths=0;
        bool follow=args.Length==2 && args[0]=="--follow-tenths" &&
            int.TryParse(args[1],out tenths) && tenths>=5 && tenths<=200;
        bool live=args.Length==0 || guided || calibrate || follow;
        string test=live?"live":args[0].Replace("--lab-","");
        bool endurance=test=="endurance";
        if(endurance) test="visual";
        if(!live && (args.Length!=1 || (test!="visual" && test!="smoke" && test!="stall"))) return 2;
        string token=Guid.NewGuid().ToString("N");
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        root=Path.GetFullPath(Path.Combine(dir,@"..\..",live ? "sessions" : "evidence",
            live ? DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+token.Substring(0,8) : test));
        try {
            if(Directory.Exists(root)) throw new IOException("Existing session directory.");
            Directory.CreateDirectory(root);
            if(endurance) File.WriteAllText(Path.Combine(root,"endurance"),"90");
            string engine=File.ReadAllText(Path.Combine(dir,"engine.txt")).Trim();
            if(!File.Exists(engine)) throw new FileNotFoundException("Godot executable missing.");
            if(guided) File.WriteAllText(Path.Combine(root,"safety"),"1");
            if(calibrate) File.WriteAllText(Path.Combine(root,"calibrate"),"1");
            if(follow) File.WriteAllText(Path.Combine(root,"follow-tenths"),tenths.ToString());
            int status=Run(dir,engine,test,token);
            if(!guided || status!=0 || !File.Exists(Path.Combine(root,"next"))) return status;
            // Only the explicit on-screen "exit and continue" starts a second
            // scene. No capture or click is carried across the process boundary.
            token=Guid.NewGuid().ToString("N");
            root=Path.Combine(root,"experience");
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root,"walkthrough"),"1");
            return Run(dir,engine,test,token);
        } catch(Exception e) {
            try {Log(e.ToString());} catch(IOException) {}
            if(live) MessageBox(IntPtr.Zero,"运镜实验室已停止。日常输入保持独立。\n"+e.Message,"rightpad",16);
            return 3;
        }
    }
    static int Run(string baseDir,string exe,string mode,string token) {
        string scene=Path.Combine(baseDir,"scene");
        string log=Path.Combine(root,"godot.log");
        // Per-child directories, no editor or user profile modifications.
        Directory.CreateDirectory(Path.Combine(root,"profile"));
        Environment.SetEnvironmentVariable("APPDATA",Path.Combine(root,"profile"));
        Environment.SetEnvironmentVariable("LOCALAPPDATA",Path.Combine(root,"profile"));
        var cmd=new StringBuilder(Quote(exe)+" --path "+Quote(scene)+" --audio-driver Dummy --log-file "+Quote(log));
        var startup=new Startup {size=Marshal.SizeOf(typeof(Startup))};
        IntPtr desktop=IntPtr.Zero,job=IntPtr.Zero;
        Child child=new Child();
        bool assigned=false;
        try {
            if(mode=="visual") {
                // Never switch desktops. A render check must not create a window on the input desktop.
                startup.desktop="RightpadLab_"+token;
                desktop=CreateDesktop(startup.desktop,IntPtr.Zero,IntPtr.Zero,0,0x000F01FF,IntPtr.Zero);
                Check(desktop!=IntPtr.Zero);
                startup.flags=1; startup.show=0;
                cmd.Append(" --resolution 1920x1080");
            } else if(mode!="live") cmd.Append(" --headless");
            cmd.Append(" -- "+mode+" "+Quote(root)+" "+token);
            job=CreateJobObject(IntPtr.Zero,null);
            Check(job!=IntPtr.Zero);
            var limits=new Limits {flags=0x2000}; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            Check(SetInformationJobObject(job,9,ref limits,Marshal.SizeOf(typeof(Limits))));
            Check(CreateProcess(exe,cmd,IntPtr.Zero,IntPtr.Zero,false,4|0x08000000,IntPtr.Zero,scene,ref startup,out child));
            Check(AssignProcessToJobObject(job,child.process));
            assigned=true;
            Log("mode="+mode+" isolated="+(mode!="live")+" child="+child.pid+" desktop="+startup.desktop+" QPC_Hz="+Stopwatch.Frequency);
            Check(ResumeThread(child.thread)!=0xffffffff);
            return Watch(child,mode,token);
        } finally {
            if(!assigned && child.process!=IntPtr.Zero) TerminateProcess(child.process,1);
            if(job!=IntPtr.Zero) CloseHandle(job);
            if(child.process!=IntPtr.Zero) {WaitForSingleObject(child.process,3000);CloseHandle(child.process);}
            if(child.thread!=IntPtr.Zero) CloseHandle(child.thread);
            if(desktop!=IntPtr.Zero) CloseDesktop(desktop);
        }
    }
    static int Watch(Child c,string mode,string token) {
        string ping=Path.Combine(root,"pulse"),pong=Path.Combine(root,"ack");
        var since=Stopwatch.StartNew();
        var total=Stopwatch.StartNew();
        string last="";
        bool armed=false;
        while(true) {
            uint state=WaitForSingleObject(c.process,80);
            if(state==0) {
                uint code;Check(GetExitCodeProcess(c.process,out code));
                Log("exit="+code+" guard_ready="+armed);
                if(code!=0 || !armed || mode=="stall" || (mode!="live" && !File.Exists(Path.Combine(root,"passed"))))
                    throw new IOException("Scene verification failed. "+root);
                return 0;
            }
            Check(state==258);
            try {
                if(File.Exists(ping)) {
                    string msg=File.ReadAllText(ping);
                    if(msg!=last && msg.StartsWith(token+" ") && msg.EndsWith("!")) {
                        File.WriteAllText(pong,msg);
                        if(last=="") Log("heartbeat qpc="+Stopwatch.GetTimestamp());
                        last=msg;since.Restart();
                        if(msg.Contains(" ready ")) armed=true;
                    }
                }
            } catch(IOException) { /* transient file sharing, retry within deadline */ }
            long timeout=armed?6000:60000;
            if(since.ElapsedMilliseconds>timeout || (mode!="live" && total.ElapsedMilliseconds>160000)) {
                Log("heartbeat timeout, closing this lab child only");
                Check(TerminateProcess(c.process,42));
                Check(WaitForSingleObject(c.process,5000)==0);
                Log("child stopped, ready="+armed);
                if(armed && mode=="stall")return 0;
                throw new TimeoutException("场景没有响应，已关闭本次实验窗口。");
            }
        }
    }
}
