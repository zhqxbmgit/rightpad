using static Rightpad.Receiver.Tests.MStudy.Replay5;

namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseAP5
{
    private static object Lifecycle()
    {
        int n=0;
        foreach(var clock in Clock5.Matrix)
        foreach(string reason in new[]{"reset","sender","replace","fault","pending-up"})
        {
            long now=Epoch;
            uint seq=0;
            bool fail=reason=="fault",caught=false;
            List<Output> events=[];
            using var engine=Create(clock,()=>now,(dx,dy)=>{
                if(fail)throw new IOException("Synthetic submission failure");
                events.Add(new(now-Epoch,dx,dy));
            });
            void Send(Input packet,uint session=1)
            {
                now=Epoch+packet.ArrivalUs;
                engine.Process(Packet(packet,seq++,session));
            }
            void Wake(int ms)
            {
                now=Epoch+ms*1000L;
                engine.Tick(now,engine.Schedule.Generation);
            }
            Send(At(0,kind:Contact.Down));
            long stale=engine.Schedule.Generation;
            Send(At(8,20,12));
            for(int t=8;t<=24;t+=4)
            {
                try { Wake(t); }
                catch(IOException ex) when(fail && ex.Message=="Synthetic submission failure")
                {
                    caught=true;
                    break;
                }
            }
            Require(fail==caught && (fail?events.Count==0:events.Count>0),"Fault injection");
            fail=false;
            if(reason=="pending-up")
            {
                Send(At(25,24,17,kind:Contact.Up));
                Require(engine.ReleaseMarker!=null,"Missing pending UP");
            }
            if(reason=="reset")engine.Reset();
            if(reason is "fault" or "reset")
                Require(engine.Schedule.Deadline==null && engine.ActiveSessionId==null &&
                    engine.CinematicDynamics.Velocity==default && engine.Pending==default && engine.ReleaseMarker==null,
                    "Uncleared aborted state");
            ulong run=reason=="sender"?2UL:1UL;
            var down=At(28,623,780,kind:Contact.Down) with {Run=run};
            var move=At(36,623,779.75) with {Run=run};
            var up=At(500,623,779.75,kind:Contact.Up) with {Run=run};
            int skip=events.Count;
            Send(down,2);
            var schedule=engine.Schedule;
            Require(schedule.Generation!=stale && schedule.Deadline==now+clock.DelayMs*1000 &&
                engine.ReleaseMarker==null && engine.Earned==default && engine.CinematicDynamics.Velocity==default &&
                engine.ReconstructionDelayMs==clock.DelayMs && engine.CinematicDynamics.Parameters==clock.Parameters,
                "Cross-chain clock or ledger leak");
            Send(move,2);
            engine.Tick(schedule.Deadline!.Value,stale);
            Require(engine.Schedule==schedule && events.Count==skip,"Stale generation advanced");
            for(int t=36;t<500;t++) Wake(t);
            Send(up,2);
            for(int t=500;t<500+clock.DelayMs;t++)Wake(t);
            var isolated=Play([down,move,up],clock);
            Require(isolated.Events.Length>0 && events.Skip(skip).SequenceEqual(isolated.Events) &&
                engine.CinematicDynamics.Position==(0d,-3.75) && engine.CinematicDynamics.Velocity==default,
                "Stale motion after "+reason);
            n++;
        }
        foreach(var bad in new[]{new Clock5(8,240000),new Clock5(12,200000),new Clock5(10,160000)})
        {
            try { using var rejected=Create(bad,()=>Epoch,(_,_)=>{}); }
            catch(ArgumentOutOfRangeException){ continue; }
            throw new InvalidDataException("Unexpected study branch");
        }
        int blocked=0;
        foreach(var c in new[]{Clock5.Short,Clock5.Brake})
        {
            try { Play([At(0,kind:Contact.Down),At(8,kind:Contact.Up)],c,complete:true); }
            catch(ArgumentException){blocked++;}
        }
        Require(blocked==2,"Release isolation");
        Console.WriteLine($"PASS {n} lifecycle checks, 3 excluded settings and {blocked} release guards");
        return new {probes=n,excluded=3,blocked};
    }
}
