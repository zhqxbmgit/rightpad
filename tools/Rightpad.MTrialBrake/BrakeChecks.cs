using Rightpad.Receiver.Tests.MStudy;

namespace Rightpad.Receiver.Tests;

internal static partial class TrialSuite
{
    private static void CheckBrakePresets()
    {
        using var motion=new ResampledMotion((x,y)=>{},15,15,()=>1_000_000,1_000_000,
            finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(15,15));
        TrialEntry.Initialize(motion);
        var profiles=new[]{(0,"原版","C-Z1",1d),(1,"轻刹","Brake125",1.25),
            (2,"中刹","Brake175",1.75),(3,"强刹","Brake240",2.4)};
        var histories=new List<Output[]>();
        foreach(var (index,title,code,brake) in profiles)
        {
            var group=(TrialGroup)index;
            var m=motion.CinematicDynamics;
            Expect(DesktopTrial.Title(group)==title && DesktopTrial.Code(group)==code &&
                motion.TrySelectTrial(group) && motion.ActiveAlgorithm.TauMs==20 &&
                motion.ReconstructionDelayMs==12 && motion.PeriodMs==4 &&
                m.Parameters==Replay.Reference && m.Brake==brake,"preset mismatch "+title);
            // Compare equal initial conditions: unchanged pursuit, then hard braking
            // with ample remaining distance so the endpoint guard cannot mask a swap.
            m.Down();
            m.SetTarget(1000,0);
            for(int i=1;i<=8;i++)
            {
                m.Step();
                Expect(m.Velocity==(640d*i,0d),"changed drive "+title);
            }
            m.SetTarget(m.Position.X+100,0);
            m.Step();
            Expect(Math.Abs(m.Velocity.X-(5120-640*brake))<1e-8 && m.Velocity.Y==0,
                "braking force "+title);
            Console.WriteLine($"PASS {title} {code}: Tau20 12ms 250Hz, same drive to 5120, braking step to {m.Velocity.X}");
            motion.Reset();

            var path=Slide(6,0,600000);
            var events=Compare(path,group);
            Expect(histories.All(prev=>!prev.SequenceEqual(events)),"indistinguishable output "+code);
            if(index>0)
            {
                // The difference must exist during the stationary hold, before UP.
                var early=events.Where(e=>e.AtUs<=244000).Sum(e=>e.X);
                var prior=histories[^1].Where(e=>e.AtUs<=244000).Sum(e=>e.X);
                Expect(early<prior,"wrong order at stop "+code);
            }
            histories.Add(events);
        }
        Expect(motion.TrySelectTrial(TrialGroup.C) && motion.CinematicDynamics.Brake==1 &&
            motion.ActiveAlgorithm.Algorithm.Contains("true glide"),"original after strong");

        int checks=0;
        foreach(var group in new[]{TrialGroup.A,TrialGroup.B,TrialGroup.D})
        foreach(var (dx,dy) in new[]{(1,0),(4,2),(6,0),(8,0),(12,6),(0,14),(24,3)})
        foreach(int sign in new[]{1,-1})
        foreach(int hold in new[]{4000,32000,64000,600000})
        foreach(bool skip in new[]{false,true})
        {
            var path=Slide(sign*dx,-sign*dy,hold);
            var events=Compare(path,group,skip ? new HashSet<long>{76000,77000,78000,204000,205000,206000,207000,208000} : null);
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
        Console.WriteLine($"PASS Brake path {checks} signed straight, diagonal, held-stop and lift histories: zero endpoint crossings or returns, correct totals");

        foreach(var group in Enum.GetValues<TrialGroup>())
        {
            var reversal=Slide(7,0,600000).Take(25).ToList();
            for(int i=1;i<=24;i++)
            {
                long t=(24+i)*8000;
                reversal.Add(new(t,t,Contact.Move,(24-i)*7,0));
            }
            reversal.Add(new(984000,984000,Contact.Up,0,0));
            var events=Compare(reversal.ToArray(),group);
            if(group==TrialGroup.C)continue;
            bool returning=false;
            int x=0;
            foreach(var e in events)
            {
                returning|=e.X<0;
                x+=e.X;
                Expect((!returning || e.X<=0) && x>=0 && x<=24*7*15 && e.Y==0,
                    "extra reversal "+group);
            }
            Expect(returning && x==0 && events[^1].AtUs<984000,"reverse did not settle");
        }
        foreach(var b in new[]{TrialGroup.A,TrialGroup.B,TrialGroup.D})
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
        Console.WriteLine("PASS reversal, restored reference and distinct ordered pre-lift brake output");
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
