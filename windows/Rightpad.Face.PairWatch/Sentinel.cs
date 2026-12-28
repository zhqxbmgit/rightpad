using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Rightpad.Face.PairWatch;

internal static class WatchTiming
{
    internal const int Home=300,Preview=60,Comparison=90;
    // PREVIEW starts a separate budget. Time on Home cannot shorten it.
    internal const int HomeGuard=Home+30,PreviewGuard=Preview+Comparison+15;
    // No more user decisions after confirmation. Keep the existing manual
    // failsafe for the second start (25 s), measurement (5 s) and release.
    internal const int ManualGuard=60,TaskMinutes=12;
}

// Separate settings owner. Its timer and EOF handling do not need the viewer
// dispatcher or capture worker. Never use a job-bound child for a real switch.
internal sealed partial class Sentinel(bool simulated) : IDisposable
{
    private Process? child;
    private Independent? owner;
    private bool armed,ended;
    private const string Token="RIGHTPAD_PAIR_LEASE";
    private static readonly string Library=typeof(Sentinel).Assembly.Location;

    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool IsProcessInJob(nint process,nint job,out bool member);

    internal void Arm()
    {
        if(child!=null || owner!=null || ended) throw new InvalidOperationException();
        if(!simulated) { owner=new Independent("Observe");armed=true;return; }
        var psi=new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        psi.ArgumentList.Add(Library);
        psi.ArgumentList.Add("--guard-test");
        string nonce=Guid.NewGuid().ToString("N");
        psi.Environment[Token]=nonce;
        child=Process.Start(psi)??throw new IOException();
        Command(nonce,"ARMED");
        armed=true;
    }
    private void Command(string value,string expected)
    {
        var p=child!;
        p.StandardInput.WriteLine(value);
        var line=p.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(16)).GetAwaiter().GetResult();
        if(line!=expected) throw new InvalidDataException("Guard acknowledgement");
    }
    internal void CheckAlive()
    {
        if(owner!=null) {owner.Check();return;}
        if(!armed || ended || child!.HasExited) throw new IOException("Protection offline");
    }
    internal void Manual()
    {
        CheckAlive();
        if(owner!=null) { owner.Manual();return; }
        Command("SWITCH","MANUAL");
    }
    internal void Restore()
    {
        if(ended) return;
        if(owner!=null) { ended=true;owner.Finish();return; }
        if(child==null) return;
        ended=true;
        try
        {
            if(armed) Command("RELEASE","RESTORED");
        }
        finally
        {
            try { child.StandardInput.Close(); } catch(IOException) {}
            if(!child.WaitForExit(18000) || child.ExitCode!=0 || child.StandardOutput.ReadToEnd().Length!=0)
                throw new IOException("Restoration unverified");
        }
    }
    public void Dispose()
    {
        try { Restore(); }
        finally { child?.Dispose(); }
    }

    private sealed class Fake : ICenter
    {
        internal bool Active=true;
        internal int Writes;
        public bool ReadAuto()=>Active;
        public void Change(bool auto) { if(auto!=Active) {Active=auto;Writes++;} }
    }

    private static bool WaitMode(ICenter target,bool auto)
    {
        for(int i=0;i<12;i++)
        {
            if(target.ReadAuto()==auto)
            {
                Thread.Sleep(70);
                if(target.ReadAuto()==auto) return true;
            }
            Thread.Sleep(100);
        }
        return false;
    }

    private static bool Recover(ICenter target)
    {
        for(int i=0;i<12;i++)
        {
            try
            {
                target.Change(true);
                if(WaitMode(target,true)) return true;
            }
            catch(Exception) { }
            Thread.Sleep(300);
        }
        return false;
    }

    private static string? Read(int seconds)
    {
        var line=Task.Run(()=>{try {return Console.ReadLine();} catch(IOException) {return null;}});
        return line.Wait(TimeSpan.FromSeconds(seconds))?line.Result:null;
    }
    internal static int Host()
    {
        string? token=Environment.GetEnvironmentVariable(Token);
        if(!Console.IsInputRedirected || !Console.IsOutputRedirected || token==null ||
           !Regex.IsMatch(token,@"\A[0-9a-f]{32}\z") || Read(8)!=token) return 64;
        return Serve(true,false,staged:true);
    }
    internal static int Serve(bool test,bool inspect,bool staged=false)
    {
        if(!test && !inspect && !SingleUse.GuardClaim()) return 64;
        ICenter target=test?new Fake():new Center();
        if(!WaitMode(target,true)) return 65;
        Console.WriteLine("ARMED");
        string? shortTest=test?Environment.GetEnvironmentVariable("PAIR_SHORT_TEST"):null;
        string? command=Read(staged?(shortTest=="home"?1:WatchTiming.HomeGuard):115);
        bool changed=false,restored=false;
        try
        {
            if(staged && command!="RELEASE" && command!=null)
            {
                if(inspect || command!="PREVIEW" || !WaitMode(target,true)) return 70;
                Console.WriteLine("READY");
                command=Read(shortTest=="preview"?1:WatchTiming.PreviewGuard);
            }
            if(command=="SWITCH" && !inspect)
            {
                if(!WaitMode(target,true)) return 66;
                changed=true;
                target.Change(false);
                if(!WaitMode(target,false)) return 67;
                Console.WriteLine("MANUAL");
                command=Read(shortTest=="manual"?1:WatchTiming.ManualGuard);
                if(command=="RELEASE" && !WaitMode(target,false)) return 68;
            }
        }
        finally
        {
            restored=changed?Recover(target):WaitMode(target,true);
            if(restored && (target is not Fake fake || fake.Writes==(changed?2:0)))
            {
                if(command!=null || !test || shortTest!=null)
                    Console.WriteLine("RESTORED");
            }
            else throw new IOException("Unconfirmed restoration");
        }
        return command=="RELEASE"?0:69;
    }

    internal static void Fixtures()
    {
        if(!IsProcessInJob(Process.GetCurrentProcess().Handle,0,out bool member)) throw new IOException();
        Console.WriteLine(member?"NOTE test host job-bound, use independent host for live protection":"PASS test host outside job");
        if(TimeSpan.FromMinutes(WatchTiming.TaskMinutes).TotalSeconds < WatchTiming.HomeGuard+WatchTiming.PreviewGuard+
            WatchTiming.ManualGuard+90) throw new InvalidDataException("Task cannot cover recovery");
        foreach(string stage in new[]{"home","preview","disconnect","manual"})
        {
            var saved=Environment.GetEnvironmentVariable("PAIR_SHORT_TEST");
            Environment.SetEnvironmentVariable("PAIR_SHORT_TEST",stage);
            using var s=new Sentinel(true);
            try
            {
                s.Arm();
                if(stage!="home") s.Command("PREVIEW","READY");
                if(stage is "disconnect" or "manual") s.Manual();
                s.ended=true;
                var proc=s.child!;
                if(stage=="disconnect") proc.StandardInput.Close();
                if(!proc.WaitForExit(6000) || proc.ExitCode!=69 || proc.StandardOutput.ReadToEnd().Trim()!="RESTORED")
                    throw new InvalidDataException("Orphaned guard");
                try { s.CheckAlive();throw new InvalidDataException("Accepted dead guard"); }
                catch(IOException) {}
            }
            finally { Environment.SetEnvironmentVariable("PAIR_SHORT_TEST",saved); }
        }
        Console.WriteLine("PASS simulated independent restore after EOF and home, preview and manual timeouts");
    }
}
