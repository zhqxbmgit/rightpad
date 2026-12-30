using System.Diagnostics;
using Rightpad.Receiver;
using static System.Buffers.Binary.BinaryPrimitives;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static readonly Routes KeysAndMouse = new(Key("Q"),Key("Right",BindingKind.Mouse),30);
    private static readonly Routes PadAndTrigger = new(Key("A",BindingKind.Xbox),Key("RT",BindingKind.Xbox),30);
    private static readonly Routes KeysAndPad = new(Key("Q"),Key("A",BindingKind.Xbox),30);

    private static void PolicyChecks()
    {
        const long now = 1_000_000;
        var id = Guid.NewGuid();
        var reserve = new Progress(id,2,Stage.Reserve,now,now+Ticket.Deadline);
        var commit = reserve with {Stage=Stage.Commit};
        var ping = reserve with {Stage=Stage.Ping};
        var watcher = new WatchPolicy(id,now);
        Check(watcher.Step(reserve,now).Expires == now+60_000 &&
            watcher.Step(ping,now+59_999).Expires == now+60_000 &&
            watcher.Step(commit,now+60_000).Trip == Trip.WriteTimeout &&
            watcher.Inspect(now+60_100,true) == Trip.WriteTimeout,"no last-moment renewal or fault replacement");
        watcher = new(id,now);
        Check(watcher.Step(reserve,now).Trip == Trip.None && watcher.Step(commit,now+500).Expires == now+80_000 &&
            watcher.Step(ping,now+79_999).Trip == Trip.None &&
            watcher.Step(ping,now+80_000).Trip == Trip.ReceiverStalled,"an idle heartbeat does not renew");
        foreach (var invalid in new[] {commit,reserve with {Epoch=Guid.NewGuid()},reserve with {Number=1},
            reserve with {Number=3},reserve with {Arrival=now+1},reserve with {Until=now},
            reserve with {Until=reserve.Until+1},reserve with {Stage=(Stage)99}})
            Check(new WatchPolicy(id,now).Step(invalid,now).Trip == Trip.InvalidProgress,"invalid grant input");
        foreach (var invalid in new[] {reserve,commit with {Arrival=now+1},commit with {Until=reserve.Until+1},
            commit with {Epoch=Guid.NewGuid()},commit with {Number=3},reserve with {Stage=Stage.End}})
        {
            watcher = new(id,now);
            watcher.Step(reserve,now);
            Check(watcher.Step(invalid,now+100).Trip == Trip.InvalidProgress,"cannot replace pending write");
        }
        watcher = new(id,now);
        watcher.Step(reserve,now);
        watcher.Step(commit,now+5);
        Check(watcher.Step(reserve with {Number=3},now+10).Trip == Trip.InvalidProgress,"same source evidence reused");
        Check(new WatchPolicy(id,now).Inspect(now-1,false) == Trip.InvalidProgress &&
            new WatchPolicy(id,now).Inspect(now,true) == Trip.ReceiverExit,"clock rollback and process death");
        watcher = new(id,now);
        var shortLease = reserve with {Until=now+5_000};
        Check(watcher.Step(shortLease,now).Expires == shortLease.Until &&
            watcher.Step(shortLease with {Stage=Stage.Commit},now+10).Expires == shortLease.Until &&
            watcher.Inspect(shortLease.Until,false) == Trip.ReceiverStalled,"never extend short source lease");
        Passed("observer order, evidence, clock, write and progress deadlines, late ACK and replay refusal");
    }

    // Synthetic contacts, real phone session decoders, no socket or device.
    private sealed class LivePhones : IDisposable
    {
        private readonly SimulatedDesk desk;
        private readonly GamepadSessionProcessor right;
        private readonly LeftHandSession left;
        private readonly int gen;
        private uint rs, ls;
        private Buttons button = Buttons.B;
        private int start;
        internal TaskCompletionSource? RightSubmitting;
        internal LivePhones(SimulatedDesk desk)
        {
            this.desk=desk;
            gen=desk.Mode.KeyboardGeneration;
            right = new(state=>
            {
                RightSubmitting?.TrySetResult();
                return desk.Pad(GamepadSource.Right,state);
            });
            left = new(()=>RuntimeSettings.Default,state=>desk.Pad(GamepadSource.Left,state),()=>default,cursor:desk);
            right.UpdatePresence(new(42,Stopwatch.GetTimestamp(),true,Phone.ToString()));
            Check(Left(1) && Right(button),"phones active before arm");
            Check(desk.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue),gen),"MOVE held");
            desk.Buttons.Set(MouseButtonSource.Gesture,ModeMouseButton.Left,true);
            start = desk.PadHistory.Count;
            Intact();
        }

        private bool Left(byte phase, byte contact = 1)
        {
            byte[] data = [2,LeftHandSession.Type,7,0,0,0,0,0,0,0,0,0,0,0,contact,0,0,0,phase];
            WriteUInt32LittleEndian(data.AsSpan(10),++ls);
            return left.Receive(data,Phone,Stopwatch.GetTimestamp());
        }

        private bool Right(Buttons value) => right.Process(new(42,++rs,
            value == 0 ? default : new(value,RightTrigger:107)),Phone,Stopwatch.GetTimestamp());

        internal void Change()
        {
            button = button == Buttons.B ? Buttons.Y : Buttons.B;
            Check(Left(2) && Right(button),"phone refresh and new right action");
        }

        internal void Intact()
        {
            Check(desk.PadState == new XboxGamepadState(Buttons.X|button,RightTrigger:107) &&
                desk.Key("W") && desk.Mouse(ModeMouseButton.Left) && desk.Mode.KeyboardGeneration == gen &&
                !desk.Edges.Any(e=>!e.Down && e.Key is "W" or "Left"),"phone owners and trigger strength intact");
            Check(desk.PadHistory.Skip(start).All(p=>p.Buttons.HasFlag(Buttons.X) &&
                (p.Buttons & (Buttons.Y|Buttons.B)) != 0 && p.RightTrigger >= 107),"no intervening global neutral");
        }

        internal void ClickAndDrag()
        {
            desk.Buttons.Set(MouseButtonSource.Gesture,ModeMouseButton.Left,false);
            PhoneTouch(desk);
        }

        internal void Finish()
        {
            Check(Left(4) && Right(0) && desk.PadState == default,"both phones release");
            Check(Left(1,2) && Right(Buttons.Y) && desk.PadState.Buttons == (Buttons.X|Buttons.Y),
                "independent new contacts after fault");
            Check(Left(4,2) && Right(0) && desk.Mode.SetMoveKeyboard(default,gen) && desk.Empty,
                "final simulated outputs all clear");
        }

        public void Dispose() { right.Stop(); left.Retire(); }
    }

    private static async Task ProtectionChecks()
    {
        PolicyChecks();
        foreach (string scenario in new[] {"identity","exit","freeze","guard-exit","guard-freeze","tap",
            "late-down","pad-return","pad-up","key-return","mouse-return","exit-during-pad"})
        {
            using var receiver = new LocalRole("receiver");
            using var guard = new LocalRole("guard");
            using var desk = new SimulatedDesk(reply:(_,_)=>{});
            await using var host = new ProtectedOutput(desk,receiver,guard);
            Check(receiver.Child.Pid != guard.Child.Pid && receiver.Child.Pid != Environment.ProcessId &&
                guard.Child.Pid != Environment.ProcessId,"three distinct owners");
            var routes = scenario switch
            {
                "freeze" or "guard-freeze" => PadAndTrigger,
                "late-down" or "pad-return" or "pad-up" or "exit-during-pad" => KeysAndPad,
                "tap" => BlankTap,
                "key-return" => new(KeysAndMouse.Right,KeysAndMouse.Left,30),
                _ => KeysAndMouse
            };
            FirstTap? tap = scenario == "tap" ? new(routes,RuntimeSettings.Default,Blank,()=>Blank) : null;
            bool started = await host.Start(routes,tap,scenario=="identity",scenario=="guard-freeze");
            if (scenario == "identity")
            {
                Check(!started && host.Fault == Trip.SetupRefused && host.Last == null && desk.Empty,
                    "incorrect creation time refused before arming");
                Passed("receiver creation identity mismatch, no writes");
                continue;
            }
            Check(started,"verified receiver and independent guard before arm");
            using var phones = new LivePhones(desk);
            Check(await host.Submit(Work.Rest),"empty baseline " + scenario + " " + host.Fault);
            if (scenario is "late-down" or "pad-return" or "pad-up" or "key-return" or "mouse-return" or "exit-during-pad")
                await BlockedDevice(scenario,host,desk,phones,receiver);
            else
                await ProcessFault(scenario,host,desk,phones,receiver,guard);
            await WaitRelease(host,scenario);
            Check(!desk.Key("Q") && !desk.Key("J") && !desk.Mouse(ModeMouseButton.Right),
                "no lingering key or right button");
            Check(!await host.Submit(Work.Hold) && !host.Face.Receive(host.Last!),
                "no implicit re-enable, no stale receiver replay");
            if (desk.Dx == 0)
            {
                phones.Intact();
                phones.Change();
                phones.Intact();
                phones.ClickAndDrag();
            }
            else
            {
                Check(desk.Key("W") && desk.Dx==34 && desk.PadState == new XboxGamepadState(Buttons.X|Buttons.Y,RightTrigger:107),
                    "latest phone owners after blocked pad");
            }
            phones.Finish();
            Console.WriteLine($"protected {scenario} fault={host.Fault} release={host.Result} phones=OK end=empty");
        }
        await NewEpoch();
        Passed("independent processes, device stalls, sticky stop, scoped cleanup and surviving phone input");
    }

    private static async Task NewEpoch()
    {
        using var desk = new SimulatedDesk(reply:(_,_)=>{});
        Packet old;
        using (var receiver = new LocalRole("receiver"))
        using (var guard = new LocalRole("guard"))
        await using (var host = new ProtectedOutput(desk,receiver,guard))
        {
            Check(await host.Start(Continuous) && await host.Submit(Work.Rest) &&
                await host.Submit(Work.Hold) && desk.Key("Q"),"first session down");
            old = host.Last!;
            receiver.TerminateFixture();
            Check(await host.Revoked.WaitAsync(TimeSpan.FromSeconds(2))==Trip.ReceiverExit,"first run ended");
            await WaitRelease(host,"first run");
            Check(desk.Empty && !desk.ReserveDesk(Guid.NewGuid()) &&
                Refused(()=> { using var duplicate = new FaceEndpoint(desk,old.Connection); }) &&
                Refused(()=> { using var premature = new FaceEndpoint(desk,Guid.NewGuid()); }),
                "no second endpoint before previous protection is completely retired");
        }
        using (var receiver = new LocalRole("receiver"))
        using (var guard = new LocalRole("guard"))
        await using (var host = new ProtectedOutput(desk,receiver,guard))
        {
            Check(await host.Start(Continuous) && await host.Submit(Work.Rest) && !desk.Key("Q") &&
                await host.Submit(Work.Hold) && desk.Key("Q"),"explicit fresh session");
            Check(host.Last!.Connection != old.Connection && !host.Face.Receive(old) && desk.Key("Q") &&
                host.Face.Reason == FaceStopReason.None && await host.Submit(Work.Release) && desk.Empty,
                "foreign connection cannot release or claim new owners");
        }
        Check(desk.Edges.Count(e=>e.Key=="Q")==4 && desk.Empty,"two independent press/release pairs");
        Passed("explicit new start only after all old device work, replay rejected on reused desk");
    }

    private static async Task WaitRelease(ProtectedOutput host,string name)
    {
        using var limit = new CancellationTokenSource(2000);
        while (host.Result != ReleaseResult.Released && !limit.IsCancellationRequested) await Task.Delay(2);
        Check(host.Result == ReleaseResult.Released,$"release {name} {host.Fault} {host.Face.Reason} {host.Result}");
    }

    private static async Task ProcessFault(string scenario, ProtectedOutput host, SimulatedDesk desk,
        LivePhones phones, LocalRole receiver, LocalRole guard)
    {
        long padRemoved = 0;
        if (scenario is "freeze" or "guard-freeze")
            desk.AfterPadWrite = source =>
            {
                if (source==GamepadSource.Facial && !desk.PadState.Buttons.HasFlag(Buttons.A))
                    Interlocked.CompareExchange(ref padRemoved,Report.Micros(),0);
            };
        Check(await host.Submit(Work.Hold),"down " + scenario + " " + host.Fault);
        if (scenario == "tap")
        {
            await host.FreezeReceiver();
            await WaitRelease(host,scenario);
            var edges = desk.Edges.Where(e=>e.Key=="J").ToArray();
            Check(edges.Length==2 && edges[0].Down && !edges[1].Down &&
                host.Face.Reason==FaceStopReason.SingleTapComplete && !receiver.Child.Exited,
                "target single tap ends on device clock while receiver frozen");
            Console.WriteLine($"single tap {edges[1].Time-edges[0].Time} us, one pair");
            return;
        }
        if (scenario is "freeze" or "guard-freeze")
        {
            Check(desk.PadState == new XboxGamepadState(Buttons.B|Buttons.X|Buttons.A,RightTrigger:255),
                "one shared pad before freeze");
            await host.FreezeReceiver();
            phones.Change();
            Check(desk.PadState == new XboxGamepadState(Buttons.Y|Buttons.X|Buttons.A,RightTrigger:255),
                "new phone action while receiver frozen");
        }
        else
        {
            Check(desk.Key("Q") && desk.Mouse(ModeMouseButton.Right),"held across process death");
            if (scenario == "exit") receiver.TerminateFixture();
            else guard.TerminateFixture();
        }
        var expected = scenario switch
        {
            "exit" => Trip.ReceiverExit,
            "freeze" => Trip.ReceiverStalled,
            "guard-exit" => Trip.GuardLost,
            _ => Trip.LocalExpiry
        };
        var observed = await host.Revoked.WaitAsync(TimeSpan.FromSeconds(2));
        Check(observed==expected && receiver.Child.Exited==(scenario=="exit") &&
            (scenario!="guard-freeze" || !guard.Child.Exited),$"{scenario} expected {expected}, got {observed}");
        await WaitRelease(host,scenario);
        long source = host.Last!.State.Arrival;
        long removed = scenario is "freeze" or "guard-freeze" ? Volatile.Read(ref padRemoved) :
            desk.Edges.Where(e=>!e.Down && e.Key is "Q" or "Right").Max(e=>e.Time);
        Check(removed >= source && removed <= Report.Micros(),"device removal observed " + scenario);
        Console.WriteLine($"{scenario} last source to revoke {host.RevokedAt-source} us, last source to memory release {removed-source} us");
        if (scenario is "exit" or "guard-exit")
            Check(desk.Edges.Count(e=>e.Key=="Q")==2 && desk.Edges.Count(e=>e.Key=="Right")==2,
                "single scoped release, no duplicate key transitions");
    }
}
