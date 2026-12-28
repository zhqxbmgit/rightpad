using Rightpad.Receiver.Tests.MStudy;

namespace Rightpad.Receiver.Tests;

internal static partial class TrialSuite
{
    private static void CheckInertiaPresets()
    {
        var seen = new List<Output[]>();
        Input[] small = [new(0,0,Contact.Down,0,0),new(8000,8000,Contact.Move,1,0),
            new(16000,16000,Contact.Move,2,0),new(400000,400000,Contact.Up,2,0)];
        var fast = new List<Input> { new(0,0,Contact.Down,0,0) };
        for(int k=1;k<=20;k++) fast.Add(new(k*8000,k*8000,Contact.Move,k*4,k*2));
        fast.Add(new(760000,760000,Contact.Up,80,40));

        using var motion = new ResampledMotion((x,y)=>{},15,15,()=>1_000_000,1_000_000,
            finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(15,15));
        TrialEntry.Initialize(motion);
        foreach(var (index,tau,title,code) in new[]{(0,20,"原版","C-Z1"),(1,16,"轻度","Tau16"),
            (2,12,"中度","Tau12"),(3,8,"强力","Tau8")})
        {
            var group=(TrialGroup)index;
            Expect(DesktopTrial.Title(group)==title && DesktopTrial.Code(group)==code &&
                motion.TrySelectTrial(group) && motion.ActiveAlgorithm.TauMs==tau &&
                motion.ReconstructionDelayMs==12 && motion.PeriodMs==4,"panel and active motion");
            var dynamics=motion.CinematicDynamics;
            Expect(dynamics.Parameters==Replay.Reference && dynamics.EffectiveTauMs==tau &&
                (Replay.Reference with {TauMs=tau}).IsValid==(index==0),"daily settings range");
            // A 4-count step cannot invoke the acceleration or speed limits.
            dynamics.Down();
            dynamics.SetTarget(4,0);
            dynamics.Step();
            Expect(Math.Abs(dynamics.Position.X-4*Math.Pow(4d/tau,2))<1e-10 &&
                dynamics.Position.Y==0,"unexpected response for "+title);
            motion.Reset();
            var events=Compare(small,group);
            Expect(events.Sum(e=>e.X)==30 && events.All(e=>e.X>=0 && e.Y==0 && e.AtUs<400000) &&
                seen.All(old=>!old.SequenceEqual(events)),"distinct motion before lift "+title);
            seen.Add(events);
            var stop=Compare(fast.ToArray(),group);
            Expect(stop.Sum(e=>e.X)==1200 && stop.Sum(e=>e.Y)==600 && stop[^1].AtUs<760000,
                "held stop must settle "+title);
            Compare([..fast.Take(21),new(168000,168000,Contact.Move,73,33),
                new(176000,176000,Contact.Up,67,29)],group);
            Console.WriteLine($"PASS {title} {code} smoothing={tau} ms, reconstruction=12 ms, 250 Hz, signed reversal and held stop");
        }
        Expect(motion.TrySelectTrial(TrialGroup.C) && motion.CinematicDynamics.EffectiveTauMs==20 &&
            motion.ActiveAlgorithm.Algorithm.Contains("true glide"),"original after strong");
        Console.WriteLine("PASS four distinct responses, original C equivalence, unchanged settings validation");
    }
}
