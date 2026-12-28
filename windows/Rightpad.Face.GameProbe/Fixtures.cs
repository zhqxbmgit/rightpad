using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.GameProbe;

internal static partial class Fixtures
{
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Rect(int Left,int Top,int Right,int Bottom);

    [DllImport("ProbeFixture.dll",ExactSpelling=true)]
    private static extern unsafe int Replay(uint pid,uint sender,uint thread,ushort id,long ticks,
        byte* data,ushort size,uint defect,out Packet output);
    [DllImport("ProbeFixture.dll",ExactSpelling=true)]
    private static extern Cue RectangleCue(in Rect desktop,in Rect client,in Rect clip,uint flags);
    [DllImport("ProbeFixture.dll",ExactSpelling=true)]
    private static extern int CheckGuard(uint scenario,out uint stops);

    private static void Guards()
    {
        (string Name,int Status,uint Stops)[] plans=[
            ("closed",1,0),("ownerExit",2,1),("beforeAck",2,1),("foreign",3,0),
            ("differentOwner",3,0),("retry",2,2),("stopFailure",4,3),("queryFailure",4,0),
            ("heartbeat",2,1),("rollback",2,1),("falseAck",2,1),("deadline",2,1),("alreadyGone",2,0)
        ];
        for(int i=0;i<plans.Length;i++)
        {
            var (name,status,count)=plans[i];
            int observed=CheckGuard((uint)i,out uint stops);
            Need(observed==status && stops==count,"Guard "+name+" returned "+observed+" / "+stops);
            cases.Add("Guard-"+name,status switch
            {
                1=>"Released",2=>"Recovered",3=>"Foreign",4=>"Unconfirmed",_=>throw new InvalidDataException()
            });
        }
        Console.WriteLine("PASS virtual guard and transport, pre-ack crash, hard deadline, foreign token and bounded cleanup");
    }

    private static readonly Target Sample=new(77,44,450,2);
    private const long Second=1_000_000;
    private static readonly Receipt Clean=new(ReleaseProof.Released,true,true,false,false,false);
    private static readonly Dictionary<string,string> cases=[];
    private static int checks;

    private static void Need(bool pass,string message)
    {
        if (!pass) throw new InvalidDataException(message);
        ++checks;
    }

    private static void VerdictIs(string name,Fault actual,Fault expected)
    {
        Need(actual==expected,name+" expected "+expected+" received "+actual);
        cases.Add(name,actual.ToString());
    }

    private static unsafe int Decode(ushort id,long ticks,out Packet value,uint pid=44,uint thread=73,
        ulong chain=88,uint flags=0,uint result=0,int length=-1,uint defect=0,uint sync=1)
    {
        Span<byte> bytes=stackalloc byte[24];
        bytes.Clear();
        bool begin=id is 42 or 55;
        if (begin)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(bytes,chain);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes[8..],flags);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes[12..],sync);
        }
        else BinaryPrimitives.WriteUInt32LittleEndian(bytes,result);
        if (length<0) length=begin ? 24 : 4;
        if (length>24) throw new InvalidDataException("Fixture size");
        fixed(byte* ptr=bytes)
            return Replay(44,pid,thread,id,ticks,ptr,(ushort)length,defect,out value);
    }

    private static void Schema()
    {
        Need(Marshal.SizeOf<Packet>()==40,"ABI");
        Need(Decode(42,1,out var packet,chain:0xF0123456789ABCDF,flags:2,sync:4)==1 &&
             packet==new Packet(1,0xF0123456789ABCDF,73,42,2,4,0,0),"64-bit pointer layout");
        Need(Decode(43,9,out packet,result:0x887A0005)==1 && packet.Result==0x887A0005,"HRESULT");
        Need(Decode(42,1,out _,pid:99)==0 && Decode(43,1,out _,defect:1)==0 &&
            Decode(178,1,out _)==0 && Decode(179,1,out _)==0,"Foreign publisher, PID and journal");
        for (uint defect=2; defect<=6; defect++)
            Need(Decode(42,1,out _,defect:defect)==-1,"Unsupported header");
        foreach (ushort id in new ushort[] {42,43,55,56})
        {
            int size=id is 42 or 55 ? 24 : 4;
            for (int n=0;n<=24;n++)
                Need(Decode(id,1,out _,length:n)==(n==size ? 1 : -1),"Payload length");
        }
        Need(Decode(42,0,out _)==-1 && Decode(42,1,out _,chain:0)==-1 &&
            Decode(42,1,out _,thread:0)==-1 && Decode(42,1,out _,sync:5)==-1,"Invalid header");
        Console.WriteLine("PASS Windows SDK EVENT_RECORD, DXGI v0, PID/provider, flags, status and payload validation");
    }

    private static (Handoff Owner,Action<long> Set) Arm()
    {
        long now=901_000_000_000;
        var state=new Handoff(Sample,()=>now);
        state.Update(null,Cue.Unknown,true);
        for (int i=0;i<7;i++) { now+=50_000; state.Update(Sample,Cue.MenuCandidate,true); }
        for (int i=0;i<9;i++) { now+=50_000; state.Update(Sample,Cue.PlayCandidate,true); }
        Need(state.Started && state.Trial.Phase==Phase.Warming,"Menu to play");
        return (state,t=>now=t);
    }

    private static void Cues()
    {
        var desk=new Rect(-1920,0,2560,1440);
        var client=new Rect(20,60,1940,1140);
        var point=new Rect(980,620,981,621);
        Need(RectangleCue(desk,client,desk,1)==Cue.MenuCandidate,"Visible and free");
        Need(RectangleCue(desk,client,client,0)==Cue.PlayCandidate &&
            RectangleCue(desk,client,point,0)==Cue.PlayCandidate,"Captured cursor candidate");
        Need(RectangleCue(desk,client,desk,0)==Cue.Unknown &&
            RectangleCue(desk,client,point,1)==Cue.Unknown &&
            RectangleCue(desk,client,point,2)==Cue.Unknown &&
            RectangleCue(desk,desk,desk,0)==Cue.Unknown &&
            RectangleCue(desk,client,default,0)==Cue.Unknown,"Ambiguous cursor");
        foreach (Cue cue in Enum.GetValues<Cue>())
        {
            long us=10;
            var gate=new Handoff(Sample,()=>us);
            for(int i=0;i<=1800;i++) { gate.Update(Sample,cue,true); us+=100_000; }
            Need(!gate.Started && gate.Trial.Window==null,"Started without both distinct states");
            VerdictIs("Only"+cue,gate.Failure,Fault.Deadline);
        }
        long waiting=0;
        var idle=new Handoff(Sample,()=>waiting);
        for (;waiting<=Round.Handoff;waiting+=100_000) idle.Update(null,Cue.Unknown,true);
        VerdictIs("NeverEntered",idle.Failure,Fault.Deadline);
        foreach (string kind in new[]{"focus","replacement","session","menu","unknown","unreliable","stale","user","permission"})
        {
            var (h,set)=Arm();
            for(long us=h.Trial.Window!.Value.From-900_000;us<=h.Trial.Window.Value.From+500_000;us+=100_000)
            {
                set(us);
                h.Update(Sample,Cue.PlayCandidate,true);
            }
            Need(h.Trial.Phase==Phase.Measuring,"Interrupted in measurement");
            var target=kind switch
            {
                "replacement"=>Sample with {Created=451},"session"=>Sample with { Session=3 },
                "focus"=>(Target?)null,_=>Sample
            };
            if(kind=="stale") set(h.Trial.Window!.Value.From);
            if(kind=="user") h.Cancel(Fault.Cancelled);
            if(kind=="permission") h.Cancel(Fault.Permission);
            h.Update(target,kind=="menu" ? Cue.MenuCandidate : kind=="unknown" ? Cue.Unknown : Cue.PlayCandidate,
                kind!="unreliable");
            h.Update(Sample,Cue.PlayCandidate,true);
            Need(h.Trial.Ending && !h.Trial.Usable,"Restart");
            VerdictIs(kind,h.Failure,kind switch {
                "menu"=>Fault.Menu,"unknown"=>Fault.NoSignal,"stale"=>Fault.Clock,
                "unreliable"=>Fault.Control,"user"=>Fault.Cancelled,"permission"=>Fault.Permission,_=>Fault.Window });
        }
        Console.WriteLine("PASS distinct cue transition, no coordinate heuristic, cancellation, focus, stale evidence and process identity");
    }

    private static Verdict Window(string kind,long frequency=10_000_000)
    {
        var (owner,set)=Arm();
        var slice=owner.Trial.Window!.Value;
        var counter=new Counter(slice,frequency);
        long Tick(long t)=>(long)(((Int128)t*frequency+Second-1)/Second);
        void Send(ushort id,long us,ulong chain=88,uint flags=0,uint result=0,uint thread=73,
            uint sender=44,uint sync=1,int length=-1)
        {
            if (counter.Failure!=Fault.None) return;
            int code=Decode(id,Tick(us),out var p,sender,thread,chain,flags,result,length,0,sync);
            if (code<0) counter.Reject(Fault.Malformed);
            else if (code>0) counter.Accept(p);
        }
        ushort begin=kind=="overlay" ? (ushort)55 : (ushort)42, end=(ushort)(begin+1);
        // Firmware/OS delivery time is intentionally not the event clock.
        // Some pairs are delivered only after the simulated deadline.
        for(long us=slice.From-1_000_000;us<=slice.Until;us+=100_000)
        {
            set(us);
            owner.Update(Sample,Cue.PlayCandidate,true);
            if (owner.Trial.Ending) break;
        }
        Need(owner.Trial.Reason==End.Complete,"Timed window");
        if (kind!="leading") Send(begin,slice.From-7_000);
        Send(end,slice.From+100);
        Send(begin,slice.From+200,flags:1);
        Send(end,slice.From+220,result:1);
        for(int i=0;i<1000;i++)
        {
            long at=slice.From+500+i*10_000L;
            bool error=i==500;
            if (kind=="gap" && i<30 || kind=="empty") continue;
            Send(begin,at-20,sender:999);
            if (error && kind=="orphan") Send(end,at);
            Send(begin,error && kind=="backward" ? at-20_000 : at,
                chain:error && kind=="chain" ? 89UL : 88UL,
                flags:error && kind=="restart" ? 4u : 0,
                sync:error && kind=="sync" ? 2u : 1u,
                length:error && kind=="truncated" ? 19 : -1);
            if(error && kind=="overlap") Send(begin,at+1);
            if(kind=="unfinished" && i==999) break;
            Send(error && kind=="family" ? (ushort)56 : end,at+(i%2==0 ? 7_990 : 100),
                result:error && kind=="occluded" ? 0x087A0001u : 0,thread:error && kind=="thread" ? 99u : 73u);
        }
        var receipt=kind switch
        {
            "lost"=>Clean with { LostEvents=true }, "buffers"=>Clean with { LostBuffers=true },
            "callback"=>Clean with { ConsumerFailed=true }, "cleanup"=>Clean with { Proof=ReleaseProof.Unconfirmed },
            "join"=>Clean with { ReaderJoined=false }, "identity"=>Clean with { TargetUnchanged=false },
            _=>Clean
        };
        var result=counter.Finish(owner.Trial,receipt,owner.Failure);
        Need(counter.Empty && !counter.Accept(default),"Stale callback");
        if (kind is "regular" or "overlay" or "oddclock")
            Need(result.Submissions is { Intervals:999, Fps:100, LowOne:100, P99Ms:10,
                Basis:Timeline.Submitted, GeneratedFrames:0 } && result.TestCalls==1,"Known 100 Hz");
        else Need(result.Submissions==null,"Partial metric");
        return result;
    }

    private static object Run()
    {
        Schema();
        Guards();
        Cues();
        var valid=Window("regular");
        VerdictIs("regular",valid.Failure,Fault.None);
        VerdictIs("overlay",Window("overlay").Failure,Fault.None);
        VerdictIs("oddclock",Window("oddclock",19_200_007).Failure,Fault.None);
        foreach(string name in new[]{"chain","thread","overlap","leading","orphan","family","unfinished",
            "gap","empty","sync","backward","restart","truncated","occluded","lost","buffers","callback",
            "cleanup","join","identity"})
        {
            Fault expected=name switch {
                "chain"=>Fault.MultipleStreams,"sync"=>Fault.Changed,"backward"=>Fault.Clock,
                "restart" or "occluded"=>Fault.Rejected,"lost" or "buffers" or "callback"=>Fault.Loss,
                "cleanup" or "join"=>Fault.Release,"identity"=>Fault.Window,
                "gap" or "empty"=>Fault.Coverage,"truncated"=>Fault.Malformed,_=>Fault.Sequence
            };
            VerdictIs(name,Window(name).Failure,expected);
        }
        var pairs=Pairs();
        var processes=ProcessChecks();
        Console.WriteLine($"PASS synthetic DXGI pair and drain checks, {cases.Count} cases, {checks} assertions");
        return new { Origin="仅构造事件与窗口状态，未运行游戏或追踪", Cases=cases, Checks=checks, Paired=pairs, Guards=processes,
            Synthetic=valid.Submissions, ActualGame=(double?)null, LiveSource=false };
    }

    private static int Main(string[] args)
    {
        string here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if (!Regex.IsMatch(here,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-gameprobe-r[1-9][0-9]*\\candidate\\check\z"))
            return 64;
        if (args is ["--fixture-worker", "close" or "exit" or "silence"])
            return FixtureWorker(args[1]);
        if (args is not ["--fixtures-only"]) return 64;
        try
        {
            string root=Directory.GetParent(here)!.Parent!.FullName;
            var result=Run();
            using var output=new FileStream(Path.Combine(root,"evidence","game-only.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(output,result,new JsonSerializerOptions { WriteIndented=true,
                Converters={new JsonStringEnumConverter()} });
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
