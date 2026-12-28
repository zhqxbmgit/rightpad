using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace Rightpad.Face.PairWatch;

// On-demand only. A separate, limited interactive task owns the OBSBOT
// switch; no dependency on the lifetime of the terminal's Windows job.
internal sealed class Independent : IDisposable
{
    private const string Script=@"C:\rightpad\tools\Invoke-PairWatchGuard.ps1";
    private const string Prefix="Rightpad PairWatch ";
    private static readonly string Library=typeof(Independent).Assembly.Location;
    private readonly NamedPipeServerStream channel;
    private readonly string mode,id=Guid.NewGuid().ToString("N");
    private readonly dynamic folder;
    private readonly dynamic registration;
    private readonly StreamReader reader;
    private readonly StreamWriter writer;
    private readonly Process peer;
    private bool done,ready;

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeClientProcessId(SafeHandle pipe,out uint pid);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool GetExitCodeProcess(SafeHandle process,out uint code);

    private static dynamic Scheduler()
    {
        dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true)!)!;
        service.Connect();
        return service;
    }
    private static void Clean(dynamic root,string name)
    {
        try
        {
            dynamic task=root.GetTask(name);
            if(task.Definition.RegistrationInfo.Description==name && task.Definition.Triggers.Count==0 &&
                task.Definition.Actions.Count==1 && task.Definition.Actions.Item(1).Arguments.Contains(Script))
                root.DeleteTask(name,0);
        }
        catch(COMException ex) when(ex.HResult==unchecked((int)0x80070002)) {}
        catch(FileNotFoundException) {}
    }

    internal Independent(string mode)
    {
        this.mode=mode;
        var revision=Regex.Match(Library,@"\\("+SingleUse.Series+@"-r[1-9][0-9]*)\\");
        if(!revision.Success || mode is not ("Fixture" or "Observe" or "Inspect")) throw new IOException();
        string task=revision.Groups[1].Value;
        string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Library)));
        using var identity=WindowsIdentity.GetCurrent();
        dynamic scheduler=Scheduler();
        folder=scheduler.GetFolder(@"\");
        dynamic spec=scheduler.NewTask(0);
        spec.RegistrationInfo.Description=Prefix+id;
        spec.Principal.UserId=identity.Name;
        spec.Principal.LogonType=3;
        spec.Principal.RunLevel=0;
        spec.Settings.ExecutionTimeLimit=$"PT{WatchTiming.TaskMinutes}M";
        spec.Settings.AllowDemandStart=true;
        spec.Settings.DisallowStartIfOnBatteries=false;
        spec.Settings.StopIfGoingOnBatteries=false;
        spec.Settings.MultipleInstances=2;
        spec.Settings.Hidden=true;
        dynamic action=spec.Actions.Create(0);
        const string host=@"C:\Program Files\WindowsApps\OpenAI.CodexPrimaryRuntime.v26-1123-915-0_26.1123.915.0_x64__3k8sg7r9htsxt\dependencies\native\powershell\pwsh.exe";
        if(!File.Exists(host)) throw new FileNotFoundException("Expected local PowerShell 7");
        action.Path=host;
        action.Arguments=$"-NoProfile -NonInteractive -WindowStyle Hidden -File \"{Script}\" -Task {task} -Lease {id} -Mode {mode} -Digest {hash}";
        action.WorkingDirectory=Path.GetDirectoryName(Script)!;
        channel=new("RightpadPair-"+id,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        bool installed=false;
        try
        {
            registration=folder.RegisterTaskDefinition(Prefix+id,spec,2,identity.Name,null,3);
            installed=true;
            registration.Run(null);
            var opening=channel.WaitForConnectionAsync();
            for(int i=0; i<80 && !opening.Wait(200);i++)
                if(i>=5 && registration.State!=4 && registration.State!=2)
                    throw new IOException($"Scheduled host terminated before connection ({registration.LastTaskResult})");
            if(!opening.IsCompletedSuccessfully) throw new TimeoutException("Scheduled host not connected");
            if(!GetNamedPipeClientProcessId(channel.SafePipeHandle,out uint pid)) throw new IOException();
            peer=Process.GetProcessById(checked((int)pid));
            // Pin the scheduled process while it is still connected. The task
            // owns process creation, so Process.ExitCode is not available.
            _=peer.SafeHandle;
            if(peer.SessionId!=Process.GetCurrentProcess().SessionId || peer.MainModule?.FileName!=Environment.ProcessPath)
                throw new IOException("Guard identity");
            reader=new(channel,Encoding.UTF8,false,1024,true);
            writer=new(channel,new UTF8Encoding(false),1024,true){AutoFlush=true};
            Send(mode=="Fixture"?"fixture":Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"","ARMED");
        }
        catch
        {
            channel.Dispose();
            if(installed) Clean(folder,Prefix+id);
            throw;
        }
    }

    internal void Check()
    {
        if(done || !channel.IsConnected || peer.HasExited) throw new IOException("Disconnected");
    }

    private void Send(string message,string expected)
    {
        Check();writer.WriteLine(message);
        if(reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(18)).GetAwaiter().GetResult()!=expected)
            throw new IOException("Guard did not confirm "+expected);
    }
    internal void BeginPreview()
    {
        if(mode=="Inspect" || ready) throw new InvalidOperationException();
        Send("PREVIEW","READY");
        ready=true;
    }
    internal void Manual()
    {
        if(!ready) throw new InvalidOperationException();
        Send("SWITCH","MANUAL");
    }
    internal void Finish(bool disconnect=false)
    {
        if(done) return;
        try
        {
            if(disconnect)
            {
                if(mode!="Fixture") throw new InvalidOperationException();
            }
            else Send("RELEASE","RESTORED");
        }
        finally
        {
            done=true;channel.Dispose();
            try
            {
                if(!peer.WaitForExit(23000) || !GetExitCodeProcess(peer.SafeHandle,out uint exit))
                    throw new IOException("Unverified protection exit");
                if(exit!=(disconnect?69:0)) throw new IOException($"Unexpected protection exit {exit}");
            }
            finally { peer.Dispose();Clean(folder,Prefix+id); }
        }
    }
    public void Dispose()=>Finish();

    internal static int Run(string id,string mode)
    {
        if(!Regex.IsMatch(id,@"\A[0-9a-f]{32}\z") || mode is not ("Fixture" or "Observe" or "Inspect"))
            return 64;
        dynamic folder=Scheduler().GetFolder(@"\");
        try
        {
            dynamic task=folder.GetTask(Prefix+id);
            if(task.Definition.RegistrationInfo.Description!=Prefix+id || task.Definition.Principal.RunLevel!=0 ||
                task.Definition.Principal.LogonType!=3 || task.Definition.Triggers.Count!=0 || task.State!=4)
                return 74;
            using var pipe=new NamedPipeClientStream(".","RightpadPair-"+id,PipeDirection.InOut,PipeOptions.Asynchronous);
            pipe.Connect(6000);
            using var input=new StreamReader(pipe,Encoding.UTF8,false,1024,true);
            var output=new StreamWriter(pipe,new UTF8Encoding(false),1024,true){AutoFlush=true};
            string? target=input.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            if(mode=="Fixture" && target!="fixture") return 64;
            if(mode!="Fixture") Environment.SetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE",target);
            var previousIn=Console.In;
            var previousOut=Console.Out;
            Console.SetIn(input);Console.SetOut(output);
            try { return Sentinel.Serve(mode=="Fixture",mode=="Inspect",staged:mode!="Inspect"); }
            finally
            {
                Console.SetIn(previousIn);Console.SetOut(previousOut);
                // A vanished viewer cannot receive a final flush. Restoration
                // has already been independently checked by Serve.
                try { output.Dispose(); } catch(IOException) when(!pipe.IsConnected) {}
            }
        }
        finally { Clean(folder,Prefix+id); }
    }

    internal static void Exercise()
    {
        using(var home=new Independent("Fixture"))
        {
            try { home.Manual();throw new InvalidDataException("Manual before preview"); }
            catch(InvalidOperationException) {}
            home.Finish();
        }
        Console.WriteLine("PASS scheduled home close without preview or switch");
        foreach(bool drop in new[]{false,true})
        {
            using var helper=new Independent("Fixture");
            helper.BeginPreview();
            try { helper.BeginPreview();throw new InvalidDataException("Duplicate preview"); }
            catch(InvalidOperationException) {}
            helper.Manual();
            helper.Finish(drop);
            Console.WriteLine(drop?"PASS scheduled virtual recovery on disconnect":"PASS scheduled virtual recovery on release");
        }
    }
}
