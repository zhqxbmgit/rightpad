using Rightpad.Receiver.Tests.MStudy;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

namespace Rightpad.Receiver.Tests;

internal static partial class TrialSuite
{
    private static void CheckLightTau(string dir)
    {
        using var motion=new ResampledMotion((x,y)=>{},15,15,()=>1_000_000,1_000_000,
            finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(15,15));
        TrialEntry.Initialize(motion);
        int[] times=[20,16,12,8];
        Expect(Enum.GetValues<TrialGroup>().Length==4 && !motion.TrySelectTrial((TrialGroup)4),"end button");
        var histories=new List<Output[]>();
        foreach(var group in Enum.GetValues<TrialGroup>())
        {
            int tau=times[(int)group];
            var m=motion.CinematicDynamics;
            Expect(DesktopTrial.Title(group)==tau+" ms" && DesktopTrial.Code(group)=="Light"+tau &&
                motion.TrySelectTrial(group) && motion.ActiveAlgorithm.TauMs==tau &&
                motion.ReconstructionDelayMs==12 && motion.PeriodMs==4 && m.ActiveTau==tau &&
                m.Parameters==Replay.Reference && m.Brake==1.25 &&
                (m.Parameters with {TauMs=tau}).IsValid==(tau==20),"profile mapping "+tau);
            // Unsaturated first step detects a constant or swapped time value.
            m.Down();
            m.SetTarget(4,0);
            m.Step();
            Expect(Math.Abs(m.Position.X-4*Math.Pow(4d/tau,2))<1e-10 && m.Position.Y==0,"step response");
            motion.Reset();
            m.Down();
            m.SetTarget(1000,0);
            for(int i=1;i<=8;i++)m.Step();
            Expect(m.Velocity==(5120d,0d),"forward limit");
            // A 60-count gap saturates the nominal brake for every tau.
            // At 4320 counts/s the stopping distance limiter is still clear.
            m.SetTarget(m.Position.X+60,0);
            m.Step();
            Expect(Math.Abs(m.Velocity.X-4320)<1e-8 && m.Velocity.Y==0,"brake "+tau);
            motion.Reset();
            var events=Compare(Slide(3,0,600000),group);
            int position=events.Where(e=>e.AtUs<=152000).Sum(e=>e.X);
            Expect(histories.All(old=>old.Where(e=>e.AtUs<=152000).Sum(e=>e.X)<position),
                "pursuit ordering "+tau);
            histories.Add(events);
            Console.WriteLine($"PASS {tau} ms, brake 1.25, drive 5120 to 4320, x={position} at 152 ms");
        }
        Expect(motion.TrySelectTrial(TrialGroup.C) && motion.CinematicDynamics.ActiveTau==20 &&
            motion.CinematicDynamics.Brake==1.25 && !motion.ActiveAlgorithm.Algorithm.Contains("glide"),"back to light 20");
        var baseline=LoadPreviousReplay(dir);
        int checks=0, parity=0;
        foreach(var group in Enum.GetValues<TrialGroup>())
        foreach(var (dx,dy) in new[]{(1,0),(4,2),(6,0),(8,0),(12,6),(0,14),(24,3)})
        foreach(int sign in new[]{1,-1})
        foreach(int hold in new[]{4000,32000,64000,600000})
        foreach(bool skip in new[]{false,true})
        {
            var path=Slide(sign*dx,-sign*dy,hold);
            var missed=skip ? new HashSet<long>{76000,77000,78000,204000,205000,206000,207000,208000} : null;
            var events=Compare(path,group,missed);
            if(group==TrialGroup.C)
            {
                Expect(events.SequenceEqual(baseline(path,missed)),"r14 light drift");
                parity++;
            }
            int x=0,y=0;
            int endX=dx*24*15,endY=dy*24*15;
            foreach(var e in events)
            {
                // Check every emitted integer step, including the last movement
                // before UP and all the way through release, not just net distance.
                x+=sign*e.X;
                y-=sign*e.Y;
                Expect(sign*e.X>=0 && sign*e.Y<=0 && x<=endX && y<=endY,
                    $"cross or bounce {group} {dx}/{dy} {sign} hold {hold} at {e.AtUs}");
            }
            Expect(x==endX && y==endY && (hold<600000 || events[^1].AtUs<path[^1].ArrivalUs),
                $"missed stop {group} {dx}/{dy} {hold} skip={skip} at {events[^1].AtUs} expected {endX}/{endY} got {x}/{y}");
            checks++;
        }
        Expect(checks==448 && parity==112,"incomplete replay matrix");
        Console.WriteLine($"PASS r14 parity {parity} light-brake paths with identical times, dx and dy");
        Console.WriteLine($"PASS Brake path {checks} signed straight, diagonal, held-stop and lift histories: zero endpoint crossings or returns, correct totals");

        // Separate an intended fold-back from a second, unwanted reversal.
        int turns=0;
        foreach(var group in Enum.GetValues<TrialGroup>())
        foreach(int v in new[]{100,300,400,500,600,800})
        foreach(int phase in new[]{0,1000,2000,3000})
        foreach(int sign in new[]{1,-1})
        foreach(bool reverse in new[]{false,true})
        {
            var path=new List<Input>{new(0,0,Contact.Down,0,0)};
            for(int k=1;k<=(reverse?60:30);k++)
            {
                long at=8000*k+phase;
                path.Add(new(at,at,Contact.Move,sign*v*(k<=30?k:60-k)*.008f,0));
            }
            long up=path[^1].StampUs+600000;
            path.Add(new(up,up,Contact.Up,path[^1].X,0));
            var output=Compare(path.ToArray(),group);
            bool back=false;
            int x=0,peak=(int)Math.Round(v*.24*15);
            foreach(var e in output)
            {
                int delta=e.X*sign;
                x+=delta;
                back|=delta<0;
                Expect((!back || (reverse && delta<=0 && e.AtUs>240000+phase)) &&
                    x>=0 && x<=peak && e.Y==0,$"cross or rebound {group} {v} {phase} {reverse}");
            }
            Expect(back==reverse && x==(reverse?0:peak) && output[^1].AtUs<up,"stop or turn");
            turns++;
        }
        Expect(turns==384,"turn coverage");
        Console.WriteLine($"PASS four protected reversals and stops, {turns} signed paths, 4 phases, 100..800");
        foreach(var b in Enum.GetValues<TrialGroup>())
        {
            // A lift during the held-stop taper must not restart its countdown.
            var held=Compare(Slide(4,0,600000),b);
            var lift=Compare(Slide(4,0,64000),b);
            Expect(held.SequenceEqual(lift),"release restarted braking "+b);
            // Move again without lifting. The full original travel plus the
            // additional 75 counts must arrive, with no stale tail after it.
            var resume=Slide(4,0,600000).Take(25).ToList();
            resume.Add(new(256000,256000,Contact.Move,96,0));
            resume.Add(new(264000,264000,Contact.Move,101,0));
            resume.Add(new(764000,764000,Contact.Up,101,0));
            var continued=Compare(resume.ToArray(),b);
            Expect(continued.Sum(e=>e.X)==1515 && continued.All(e=>e.X>=0) &&
                continued[^1].AtUs<764000,"lost renewed motion "+b);
        }
        Console.WriteLine("PASS no tail restart on UP, continued contact can resume motion");
        Console.WriteLine("PASS reversal, restored light 20 and distinct ordered pursuit");
    }

    // Only the simulated-clock Compare method runs. Never start the old
    // receiver. Pin both r14 files and resolve the old enum by name, not index.
    private static Func<Input[],HashSet<long>?,Output[]> LoadPreviousReplay(string dir)
    {
        var bin=Path.GetFullPath(Path.Combine(dir,"..","..","..","builds","windows",
            "20261224-mtrial-r14","Rightpad.Receiver.Tests","bin","Release","net10.0-windows"));
        var context=new AssemblyLoadContext("r14-light-reference");
        Assembly Verified(string name,string hash)
        {
            byte[] bytes=File.ReadAllBytes(Path.Combine(bin,name));
            Expect(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))==hash,name);
            using var stream=new MemoryStream(bytes);
            return context.LoadFromStream(stream);
        }
        var receiver=Verified("Rightpad.Receiver.dll","742A7E0B3076D1005B9EE428756EA66EABE509C4F11215A8B8642CCC61FBEF2B");
        var tests=Verified("Rightpad.Receiver.Tests.dll","E27F6FC2F8700314E13DFF8C765E7200B1F260EDC67E360D5EA3BBC8AA39C5F6");
        var method=tests.GetType(typeof(TrialSuite).FullName!,true)!.GetMethod("Compare",BindingFlags.Static|BindingFlags.NonPublic)!;
        var args=method.GetParameters();
        Expect(args[1].ParameterType.Assembly==receiver,"r14 binding");
        var light=Enum.Parse(args[1].ParameterType,"A");
        return (path,missed)=>{
            var oldPath=JsonSerializer.Deserialize(JsonSerializer.Serialize(path),args[0].ParameterType);
            var trace=method.Invoke(null,[oldPath,light,missed])!;
            return JsonSerializer.Deserialize<Output[]>(JsonSerializer.Serialize(trace,trace.GetType()))!;
        };
    }

    private static Input[] Slide(int stepX,int stepY,int hold)
    {
        var path=new List<Input>{new(0,0,Contact.Down,0,0)};
        for(int i=1;i<=24;i++)
            path.Add(new(8000*i,8000*i,Contact.Move,stepX*i,stepY*i));
        long up=192000+hold;
        path.Add(new(up,up,Contact.Up,stepX*24,stepY*24));
        return path.ToArray();
    }
}
