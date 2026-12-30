using Rightpad.Face.EyeActions;
using Rightpad.Receiver;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    // Same downstream path as the supervised panel, from synthetic classified
    // phases through r20's gates, ownership and Outbox to the guarded receiver.
    private static void ActionPath()
    {
        foreach (bool trial in new[]{true,false})
        {
            long now = 1_000_000, capture = 0, seq = 0;
            long Ticks() => GuardedFace.PhoneTicks(now);
            using var desk = new SimulatedDesk(phoneClock:Ticks, reply:(_,_)=>{});
            desk.Mode.UpdatePresence(new(42,Ticks(),true,Phone.ToString()));
            var m = new ModeContact(42,desk.Mode.Generation,0,0,ModeContactPhase.Idle,1,Geometry:Geometry);
            desk.Mode.Process(m,Phone,Ticks());
            var id = Guid.NewGuid();
            var routes = trial ? BlankTap : Single(Key("W",mode:Toggle));
            using var receiver = new GuardedFace(desk,id,routes, trial ?
                new FirstTap(routes,RuntimeSettings.Default,Blank,()=>Blank) : null,()=>now);
            using var session = new Session(()=>now);
            session.EnableContinuity();
            var queue = new Outbox();
            session.Attach(queue);
            Check(session.Apply(session.Read().Version,One(routes.Left!)) &&
                session.Resume(session.Read().Version),"start constructed r20");
            void Flush()
            {
                while (queue.Take(out var state))
                {
                    var packet = new Packet(id, ++seq, state!);
                    if (!receiver.Receive(packet)) throw new InvalidDataException($"Guard rejected report {seq} {receiver.Reason}");
                }
            }
            void Feed(Step step,int count,Loss loss = Loss.None)
            {
                for (int i=0;i<count;i++)
                {
                    now += 16_000;
                    if (capture % 5 == 0) desk.Mode.Process(m,Phone,Ticks());
                    var ver = session.Read().Version;
                    session.Pulse(ver);
                    session.Present(new(ver,new(1,++capture,now,capture,0),1,Sight.Visible,step),
                        new(new(800,500),new(900,500)),loss,
                        new(new(770,510),new(930,510),new(850,545),new(850,450)));
                    Flush();
                }
            }
            Flush();
            Feed(Step.Rest,5);
            Feed(Step.Left,3);
            if (trial)
            {
                Check(desk.Key("J"),"one trial tap from original trigger");
                now += 25_000;
                receiver.Check();
                Check(desk.Empty && desk.Edges.Length == 2 && receiver.Reason == FaceStopReason.SingleTapComplete,
                    "trial stop belongs to receiver");
                continue;
            }
            Check(desk.Key("W"),"toggle admitted");
            Feed(Step.Rest,1,Loss.NoFace);
            Check(desk.Empty && receiver.Reason == FaceStopReason.None,"lost tracking does not require Mode");
            Feed(Step.Rest,18);
            Check(session.ContinuityReport().Automatic == 1 && desk.Empty,"stable rest, no replay");
            Feed(Step.Left,3);
            Check(desk.Key("W"),"new gesture only");
            var generation = desk.Mode.KeyboardGeneration;
            Check(desk.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue),generation),"phone shares W");
            session.Interrupt(Cause.Worker);
            Flush();
            Check(desk.Key("W") && desk.Mode.SetMoveKeyboard(default,generation) && desk.Empty,"worker exit keeps MOVE");
        }
        Passed("r20 actions through guarded receiver: tap, tracking loss, automatic recovery, no replay, shared MOVE");
    }
}
