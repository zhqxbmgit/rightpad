using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using Rightpad.Receiver;

internal record Output(long AtUs,int X,int Y);

internal static class Program
{
    static void Check(bool ok,string error) { if(!ok)throw new InvalidDataException(error); }
    static string Hash(string p)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)));

    static void Sources(string repo,string dir)
    {
        using var pe=new PEReader(File.OpenRead(Path.Combine(dir,"Rightpad.Receiver.dll")));
        var id=pe.ReadCodeViewDebugDirectoryData(pe.ReadDebugDirectory().Single(d=>d.Type==DebugDirectoryEntryType.CodeView)).Guid;
        using var pdb=MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(Path.Combine(dir,"Rightpad.Receiver.pdb")));
        var reader=pdb.GetMetadataReader();
        Check(new Guid(reader.DebugMetadataHeader!.Id.AsSpan(0,16))==id,"PDB mismatch");
        foreach(string src in new[]{"LakeMotion.cs","LakeWeights.cs","ResampledMotion.cs","ZhqTrackpadDynamics.cs"})
        {
            var doc=reader.Documents.Select(h=>reader.GetDocument(h)).Single(d=>Path.GetFileName(reader.GetString(d.Name))==src);
            string sha=Convert.ToHexString(reader.GetBlobBytes(doc.Hash));
            string source=Path.Combine(repo,"windows","Rightpad.Receiver","Motion",src);
            bool same=Hash(source)==sha;
            Console.WriteLine($"{src} {sha} matches-workspace={same}");
        }
    }

    static void Layer(string input,string file)
    {
        using var bin=new BinaryReader(File.OpenRead(input));
        using var w=new StreamWriter(file);
        w.WriteLine("contact,step,03x,03y,03rx,03ry,01x,01y,01rx,01ry");
        int n=0,contact=0,diff=0;
        LakeMotion a=null!,b=null!;
        while(bin.BaseStream.Position<bin.BaseStream.Length)
        {
            if(bin.ReadBoolean()){
                contact++;a=new(MotionProfile.ReducedInertia);b=new(MotionProfile.SteadyFollow);
            }
            Vector2 v=new(bin.ReadSingle(),bin.ReadSingle()); bool held=bin.ReadBoolean();
            var x=a.Step(v,held);var y=b.Step(v,held);
            Check(x==(bin.ReadInt32(),bin.ReadInt32()) && y==(bin.ReadInt32(),bin.ReadInt32()),$"reference step {n}");
            if(x!=y)diff++;
            w.WriteLine($"{contact},{++n},{y.X},{y.Y},{b.Residual.X:R},{b.Residual.Y:R},{x.X},{x.Y},{a.Residual.X:R},{a.Residual.Y:R}");
        }
        Check(n==43410 && contact==63 && diff==26131,"wrong original reference");
        Console.WriteLine($"PASS lake steps={n} contacts={contact} different={diff}");
    }

    // Only the archived test method runs in the second load context. No application entry point.
    static Func<Scenario,Output[]> Oracle(string dir,int gain)
    {
        var ctx=new AssemblyLoadContext("baseline");
        var rx=ctx.LoadFromAssemblyPath(Path.Combine(dir,"Rightpad.Receiver.dll"));
        var tests=ctx.LoadFromAssemblyPath(Path.Combine(dir,"Rightpad.Receiver.Tests.dll"));
#if CANDIDATE
        Check(rx.ManifestModule.ModuleVersionId!=typeof(ResampledMotion).Module.ModuleVersionId,"candidate must differ from trial");
#else
        Check(rx.ManifestModule.ModuleVersionId==typeof(ResampledMotion).Module.ModuleVersionId,"wrong oracle");
#endif
        var method=tests.GetType("Rightpad.Receiver.Tests.TrialSuite",true)!
            .GetMethod(gain==10?"AtGain":"Compare",BindingFlags.NonPublic|BindingFlags.Static)!;
        var pars=method.GetParameters();
        Check(pars[1].ParameterType.Assembly==rx,"oracle binding");
        var group=Enum.Parse(pars[1].ParameterType,"A");
        return c=>{
            var path=JsonSerializer.Deserialize(JsonSerializer.Serialize(c.Path),pars[0].ParameterType);
            object?[] args=gain==10?[path,group,null,10]:[path,group,null];
            var trace=method.Invoke(null,args)!;
            return JsonSerializer.Deserialize<Output[]>(JsonSerializer.Serialize(trace,trace.GetType()))!;
        };
    }

    static void Configure(ResampledMotion m,string mode)
    {
        if(mode=="M")
        {
#if CANDIDATE
            m.RequestProfile(MotionProfile.SmoothBrake);
            Check(m.ActiveMotionProfile==MotionProfile.SmoothBrake && m.ActiveAlgorithm.TauMs==16 &&
                m.ActiveAlgorithm.Algorithm=="M — 平滑轻刹 · 16 ms · 1.25 · 250 Hz","candidate profile");
#else
            var a=typeof(ResampledMotion).Assembly;
            var flags=BindingFlags.NonPublic;
            a.GetType("Rightpad.Receiver.TrialEntry",true)!.GetMethod("Initialize",flags|BindingFlags.Static)!.Invoke(null,[m]);
            var select=typeof(ResampledMotion).GetMethod("TrySelectTrial",flags|BindingFlags.Instance)!;
            object arm=Enum.Parse(select.GetParameters()[0].ParameterType,"A");
            Check((bool)select.Invoke(m,[arm])! && m.ActiveAlgorithm.TauMs==16 &&
                m.ActiveAlgorithm.Algorithm=="Brake 1.25x Tau16 earned","Light16");
#endif
        }
        else m.RequestProfile(mode=="03"?MotionProfile.SteadyFollow:MotionProfile.ReducedInertia);
        Check(m.PeriodMs==4 && m.ReconstructionDelayMs==12,"timing");
    }

    const long Origin=1_000_000, Span=60_000_000;
    static void Replay(string dir,string input,string folder,string mode,int gain,string? archived=null)
    {
        bool fast=mode=="M500";
        var oracle=mode=="M"?Oracle(archived??dir,gain):null;
        var cases=File.ReadLines(input).Select(s=>JsonSerializer.Deserialize<Scenario>(s)!)
            .Where(c=>fast ? c.SwitchUs<0 && c.Name is not ("cancel" or "run") : mode!="M"||c.SwitchUs<0).ToArray();
        Check(cases.Select(c=>c.Name).Distinct().Count()==cases.Length,"duplicate case");
        var prefix=Path.Combine(folder,$"{mode}-{gain}");
        var scratch=Path.Combine(folder,"diagnostics");
        using var results=new StreamWriter(prefix+".csv");
        results.WriteLine("case,us,event,session,profile,dx,dy,carryX,carryY,missed");
        int outputs=0,checks=0,misses=0;
        var expected=new List<(string Name,int X,int Y)>();
        using(var trace=new MotionTrace(scratch,MotionMode.M_R1,fast?800000:400000))
        for(int i=0;i<cases.Length;i++)
        {
            var c=cases[i];
            long start=Origin+i*Span,now=start;
            var emitted=new List<Output>();
            uint seq=0,sid=0;
            using var m=new ResampledMotion((x,y)=>{emitted.Add(new(now-start,x,y));expected.Add((c.Name,x,y));},
                gain,gain,()=>now,1_000_000,trace,finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(gain,gain));
            Configure(m,fast?"M":mode);
#if CANDIDATE && !LEGACY_F2
            if(fast) m.RequestSmoothBrake(new(SmoothBrakeParameters.Default,Cz1Cadence.Hz500));
#endif
            string Profile()=>mode=="M" || fast ? mode : m.ActiveMotionProfile.Code();
            void Mark(string ev,int dx=0,int dy=0){
#if CANDIDATE
                var carry=mode=="M" || fast ? m.SmoothCarry:m.CinematicDynamics.CarryOver;
#else
                var carry=m.CinematicDynamics.CarryOver;
#endif
                results.WriteLine($"{c.Name},{now-start},{ev},{sid},{Profile()},{dx},{dy},{carry.X:R},{carry.Y:R},{m.MissedTicks}");
            }
            int next=0;
            bool switched=false;
            long last=c.Path[^1].ArrivalUs,completed=-1;
            Check(last<Span-2000000,"trajectory too long");
            for(long t=0;t<=last+1_000_000;t+=1000)
            {
                while(next<c.Path.Length && c.Path[next].ArrivalUs<=t)
                {
                    var q=c.Path[next++];now=start+q.ArrivalUs;
                    if(q.Kind==3){m.Reset();Mark("cancel");continue;}
                    if(q.Kind==0)sid++;
                    m.Process(new(new(2,(TouchEventType)(1+q.Kind),1,sid,seq++,q.Run),
                        [new((ulong)q.StampUs*1000,q.X,q.Y)]));
                    if(q.Kind!=1)Mark(q.Kind==0?"down":"up");
                }
                now=start+t;
                if(t==c.SwitchUs)
                {
                    m.RequestProfile(mode=="03"?MotionProfile.ReducedInertia:MotionProfile.SteadyFollow);
                    Check(Profile()==mode,"early switch");Mark("pending");
                }
                var (generation,deadline)=m.Schedule;
                if(deadline<=now && !c.Skips.Contains(t))
                {
                    int from=emitted.Count;
                    m.Tick(now,generation);
                    if(fast) Check(emitted.Count-from<=1,"late burst "+c.Name);
                    for(int j=from;j<emitted.Count;j++)Mark("out",emitted[j].X,emitted[j].Y);
                    if(m.Schedule.Deadline==null)Mark("idle");
                    if(c.SwitchUs>=0 && !switched && Profile()!=mode)
                    {
                        Check(t>c.SwitchUs && sid==1 && m.Schedule.Deadline==null,"wrong switch boundary");
                        switched=true;Mark("applied");
                    }
                }
                if(next==c.Path.Length && m.Schedule.Deadline==null){completed=t;break;}
            }
            Check(completed>=last && m.ActiveSessionId==null && m.BufferOverflows==0 &&
                m.OutputEvents==emitted.Count && m.SubmittedDisplacement()==(emitted.Sum(v=>v.X),emitted.Sum(v=>v.Y)) &&
                (c.SwitchUs>=0)==switched && m.PeriodMs==(fast?2:4),"unfinished "+c.Name);
#if CANDIDATE
            if(fast || mode=="M" && c.Name is not ("cancel" or "run"))
            {
                // Independent endpoint ledger. A new DOWN rebases the finger,
                // with no contribution from the gap between two contacts.
                double x=0,y=0;
                for(int j=1;j<c.Path.Length;j++)
                {
                    var q=c.Path[j]; var prev=c.Path[j-1];
                    if(q.Kind==0) continue;
                    x+=((double)q.X-prev.X)*gain;
                    y+=((double)q.Y-prev.Y)*gain;
                }
                var sum=m.SubmittedDisplacement();
                Check(sum==(Math.Floor(x+.5),Math.Floor(y+.5)) &&
                    m.SmoothCarry==(x-sum.X,y-sum.Y),"earned endpoint "+c.Name);
            }
#endif
            if(c.Name=="scale" && mode=="M")Check(m.SubmittedDisplacement()==(11*gain,-7*gain),"scale");
            if(c.Name=="late")Check(m.MissedTicks>0,"late wake");
            if(c.Name.StartsWith("mi-") && oracle!=null){
                Check(oracle(c).SequenceEqual(emitted),"archived trial mismatch "+c.Name);
                checks++;
            }
            Mark("done");outputs+=emitted.Count;misses+=(int)m.MissedTicks;
        }
        // Normalize only simulation-clock events. CPU, wall clock and process IDs are deliberately excluded.
        using var meta=JsonDocument.Parse(File.ReadAllText(Path.Combine(scratch,"metadata.json")));
        Check(meta.RootElement.GetProperty("Overwritten").GetInt32()==0,"trace overflow");
        if(fast) Check(meta.RootElement.GetProperty("CadenceHz").GetInt32()==500 &&
            meta.RootElement.GetProperty("PeriodMs").GetInt32()==2 &&
            meta.RootElement.GetProperty("SmoothBrake").GetProperty("Brake").GetDouble()==1.25 &&
            meta.RootElement.GetProperty("TauMs").GetDouble()==16 && cases.Length==131,"500 Hz metadata and coverage");
        using var steps=new StreamWriter(prefix+"-steps.csv");
        steps.WriteLine("case,us,kind,run,session,x,y,a,b");
        int count=0,seen=0;
        foreach(var row in File.ReadLines(Path.Combine(scratch,"motion.csv")))
        {
            var f=row.Split(',');
            if(f[0] is not ("Logical" or "Reset" or "Position"))continue;
            var at=long.Parse(f[1])-Origin;
            string name=cases[at/Span].Name;
            steps.WriteLine($"{name},{at%Span},{f[0]},{f[3]},{f[4]},{f[7]},{f[8]},{f[9]},{f[10]}");
            if(f[0]!="Logical")continue;
            count++;
            int x=int.Parse(f[7]),y=int.Parse(f[8]);
            if(x!=0||y!=0)Check(expected[seen++]==(name,x,y),"trace/output mismatch "+name);
        }
        Check(seen==outputs && outputs>0 && checks==(mode=="M"?120:0),"output coverage");
        Console.WriteLine($"PASS {mode} gain={gain} cases={cases.Length} steps={count} outputs={outputs} missed={misses} oracle={checks}");
    }

    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args is ["prepare",var archive,var output]){Cases.Create(archive,output);return;}
        var (dir,input,folder)=(args[0],args[1],args[2]);
        Directory.CreateDirectory(folder);
        Check(Hash(typeof(ResampledMotion).Assembly.Location)==Hash(Path.Combine(dir,"Rightpad.Receiver.dll")),"assembly");
        Sources(args[3],dir);
        Layer(Path.Combine(input,"reference.bin"),Path.Combine(folder,"layer.csv"));
#if CANDIDATE
        Candidate.Compare(args[4],args[5],folder,input,dir,Replay);
#else
        foreach(string spec in args.Skip(4)){
            var p=spec.Split('-');
            Replay(dir,Path.Combine(input,"cases.jsonl"),folder,p[0],int.Parse(p[1]));
        }
#endif
    }
}
