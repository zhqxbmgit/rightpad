global using System.IO;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.GameCheck;

internal sealed partial class Controller(bool simulated) : IDisposable
{
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint id);
    private readonly string nonce=Guid.NewGuid().ToString("N");
    private NamedPipeServerStream? pipe;
    private StreamReader? input;
    private StreamWriter? output;
    private Process? helper;
    private bool ready,disposed;
    internal static long Us(long ticks)=>(long)((Int128)ticks*1_000_000/Stopwatch.Frequency);
    private static long Clock()=>Us(Stopwatch.GetTimestamp());
    internal static void Require(bool ok,string step)
    {
        if (!ok) throw new InvalidDataException(step);
    }
    private async Task<string> Next(int timeout=3000)
    {
        string? value=await input!.ReadLineAsync().WaitAsync(TimeSpan.FromMilliseconds(timeout));
        if (value==null || value.Length>96) throw new IOException("No acknowledgement");
        return value;
    }
    private void Send(string message) => output!.WriteLine(message);
    private static ProcessStartInfo Tool(string name,bool consent=false) => new(Path.Combine(AppContext.BaseDirectory,name+".exe"))
    {
        UseShellExecute=consent,Verb=consent ? "runas" : "",WindowStyle=ProcessWindowStyle.Hidden,
        WorkingDirectory=AppContext.BaseDirectory,CreateNoWindow=!consent
    };

    private static bool SameCalls(long[] observed,List<(long A,long B)> actual)
    {
        if (observed.Length!=120 || actual.Count!=120) return false;
        for(int i=0;i<120;i++)
        {
            if (actual[i].A<=0 || observed[i]<actual[i].A || observed[i]>actual[i].B ||
                i>0 && observed[i]<=observed[i-1]) return false;
        }
        return Us(observed[49]-observed[48])>=60_000;
    }

    private async Task<long[]> ReadFrames(long cutoff)
    {
        var header=(await Next(7000)).Split(' ');
        Require(header.Length==3 && header[0]=="DATA","No frame trace");
        int count=int.Parse(header[1]);
        long partial=long.Parse(header[2]);
        Require(count is >0 and <=32768 && (partial==0 || cutoff!=0 && Us(partial)>=cutoff),"Missing stop");
        var ticks=new long[count];
        for(int i=0;i<count;i++) {
            long t=long.Parse(await Next());
            Require(t>0 && (i==0 || t>ticks[i-1]),"Nonmonotonic trace");
            ticks[i]=t;
        }
        return ticks;
    }

    // Called for a real token only from the explicit consent button.
    internal async Task Prepare(Action<string> status)
    {
        Require(pipe==null && !disposed,"No restart");
        pipe=new("Rightpad.GameCheck."+nonce,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,65536,4096);
        var info=Tool(simulated?"FrameSimulation":"FrameAccess",!simulated);
        info.Arguments="--once "+nonce;
        helper=Process.Start(info) ?? throw new IOException("Cannot launch");
        var connected=pipe.WaitForConnectionAsync();
        if (await Task.WhenAny(connected,helper.WaitForExitAsync(),Task.Delay(8000))!=connected)
            throw new IOException("No helper");
        await connected;
        Require(GetNamedPipeClientProcessId(pipe.SafePipeHandle,out uint id) && id==helper.Id,"Wrong peer");
        input=new(pipe,Encoding.ASCII,false,65536,true);
        output=new(pipe,Encoding.ASCII,1024,true) {NewLine="\n",AutoFlush=true};
        status("正在验证独立停止保护");
        Require(await Next(7000)=="GUARD","Rescue failed");
        status("正在核对 120 次逐帧提交");
        var test=Tool("CheckFrames");
        test.ArgumentList.Add("--generate");
        test.RedirectStandardInput=test.RedirectStandardOutput=test.RedirectStandardError=true;
        using var producer=Process.Start(test) ?? throw new IOException("No generator");
        try
        {
            var lines=producer.StandardOutput;
            async Task<string> Read() => await lines.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(6))
                ?? throw new IOException("Generator stopped");
            Require(await Read()=="READY","No device");
            Send("TEST "+producer.Id);
            Require(await Next(6000)=="GO","No active trace");
            producer.StandardInput.WriteLine("step");
            var calls=new List<(long A,long B)>();
            Require(await Read()=="COUNT 120 "+Stopwatch.Frequency,"Counter mismatch");
            for(int i=0;i<120;i++)
            {
                var t=(await Read()).Split(' ');
                calls.Add((long.Parse(t[0]),long.Parse(t[1])));
            }
            Require(await Read()=="DONE","Incomplete generator");
            Send("DRAIN");
            long[] observed;
            if (simulated)
            {
                Require(await Next(6000)=="SIMULATED","Unexpected real data");
                observed=calls.Select(t=>t.A).ToArray();
                Require(!SameCalls(observed[1..],calls),"Missing event accepted");
                var wrong=(long[])observed.Clone();
                wrong[30]=calls[30].B+1;
                Require(!SameCalls(wrong,calls),"Foreign timestamp accepted");
            }
            else observed=await ReadFrames(0);
            Require(SameCalls(observed,calls),"Frame alignment failed");
            Array.Clear(observed);
            calls.Clear();
            producer.StandardInput.WriteLine("end");
            await producer.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));
            Require(producer.ExitCode==0,"Generator exit");
            Send("VERIFIED");
            Require(await Next()=="READY","Not released");
            ready=true;
        }
        finally
        {
            if (!producer.HasExited) {
                producer.StandardInput.Close();
                if (!producer.WaitForExit(1000)) { producer.Kill(); producer.WaitForExit(); }
            }
        }
    }

    internal bool Available => ready && !disposed && helper is { HasExited:false };
    private static Target Game()
    {
        var list=Process.GetProcessesByName("Cyberpunk2077");
        try
        {
            if (list.Length!=1) return default;
            var p=list[0];
            return new(p.MainWindowHandle.ToInt64(),p.Id,p.StartTime.ToUniversalTime().ToFileTimeUtc(),p.SessionId);
        }
        finally { foreach(var p in list) p.Dispose(); }
    }

    internal static Pacing? Calculate(Round owner,long[] ticks)
    {
        var slice=owner.Window!.Value;
        var samples=new GameFrames(slice,1);
        long seq=0;
        foreach(long t in ticks) {
            long us=Us(t);
            if (us<slice.From || us>=slice.Until) continue;
            if (!samples.Add(new(slice.Target,1,++seq,us))) return null;
        }
        return samples.Seal(owner);
    }
    internal bool SawTransition { get; private set; }
    internal string Stage { get; private set; }="select";
    private void Mark(string stage)
    {
        Stage=stage;
        if (!simulated) Console.WriteLine("STAGE "+stage);
    }
    private async Task<Target> Enter(Action<string> status,Action? safety=null)
    {
        Require(Available,"Not granted");
        Target target=simulated ? new Target(20,30,40,1) : Game();
        if (!target.Valid) { Mark("unavailable"); return default; }
        ready=false;
        Mark("select");
        Send($"GAME {target.Pid} {target.Window} {target.Created}");
        Require(await Next()=="ARMED","Not armed");
        Mark("armed");
        long until=Clock()+Round.Handoff;
        int previous=31;
        string old="";
        void Update(string message) { if (message!=old) status(old=message); }
        while(true)
        {
            await Task.Delay(40);
            safety?.Invoke();
            Send("P");
            string reply=await Next(2400);
            if (reply=="WAIT" && Stage=="armed")
            {
                long left=until-Clock();
                Require(left>0,"Entry timed out");
                Update($"请切回游戏　还剩 {(left+999999)/1000000} 秒");
                continue;
            }
            if (reply.StartsWith("PREP ",StringComparison.Ordinal) && int.TryParse(reply.AsSpan(5),out int n))
            {
                Require(n is >=1 and <=30 && n<=previous,"Invalid countdown");
                if (Stage=="armed") {
                    Require(n==30,"Missing first tick");
                    Mark("front");
                    until=Clock()+34_000_000;
                }
                Require(Clock()<until,"Countdown expired");
                Update($"已回到游戏　{n} 秒后自动开始");
                previous=n;
                continue;
            }
            Require(Stage=="front" && previous==1 && Clock()<until && reply is "START 0" or "START 1",
                "Missing start");
            SawTransition=reply=="START 1";
            break;
        }
        return target;
    }
#if !GAME_PAIR
    internal async Task<Pacing?> Play(Action<string> status)
    {
        var target=await Enter(status);
        if (!target.Valid) return null;
        string old="";
        void Update(string message) { if (message!=old) status(old=message); }
        // Reuse only the Off timer and frame coverage rules. Its active
        // state denotes a verified foreground window here, never gameplay.
        var session=new Round(target,1,Mode.Off,1_000_000,10_000_000,Clock);
        session.Observe(new(target,View:GameView.Playing));
        session.Ready();
        Require(session.Window.HasValue,"Unarmed");
        Mark("warm");
        var win=session.Window!.Value;
        Update("正在预热　1 秒后开始检查");
        while(!session.Ending)
        {
            await Task.Delay(40);
            Send("P");
            Require(await Next()=="ACTIVE","Missing pulse");
            session.Observe(new(target,View:GameView.Playing));
            if (session.Phase==Phase.Measuring) {
                if (Stage=="warm") Mark("recording");
                Update($"正在检查逐帧时间　还剩 {Math.Max(1,(win.Until-Clock()+999999)/1000000)} 秒");
            }
        }
        Require(session.Reason==End.Complete,"Interrupted");
        Mark("drain");
        Send("DRAIN");
        Update("检查已结束，正在核对追踪是否停止");
        long[] frames=await ReadFrames(win.Until);
        try {
            await Closed();
            Mark("released");
            session.Released(true);
            var result=Calculate(session,frames) ?? throw new InvalidDataException("Coverage");
            Mark("complete");
            return result;
        }
        finally { Array.Clear(frames); }
    }
#endif
    private async Task Closed()
    {
        await helper!.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Require(helper.ExitCode==0,"No clean release");
    }
    internal int ExitCode { get; private set; }=-1;
    public void Dispose()
    {
        if (disposed) return;
        disposed=true;
        pipe?.Dispose();
        if (helper!=null) {
            if (!helper.HasExited) helper.WaitForExit(5000);
            if (helper.HasExited) ExitCode=helper.ExitCode;
            helper.Dispose();
        }
    }
}
