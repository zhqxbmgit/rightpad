using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static async Task OutputRecoveryChecks()
    {
        Check(OutputRecovery.MayRestart(false,false,1,false) &&
            !OutputRecovery.MayRestart(true,false,100_000,false) &&
            !OutputRecovery.MayRestart(false,false,100_000,true),"respect planned exit and shutdown");
        Check(!OutputRecovery.MayRestart(false,true,59_999,false) &&
            OutputRecovery.MayRestart(false,true,60_000,false),"reuse daily restart cooldown");
        // Do not assume two adjacent calls to a microsecond clock are distinct.
        // Check both sides of the availability boundary explicitly.
        long now=1_000_000;
        var devices=new ExternalDevices(()=>now);
        Guid first=Guid.NewGuid(),second=Guid.NewGuid();
        devices.Start(first,false);
        var edge=new Change(first,1,now,Line.Q,1,Until:now+Ticket.Deadline);
        Check(!devices.Accept(edge with {Run=second}) && !devices.Accept(edge with {Serial=2}) &&
            !devices.Accept(edge with {At=now-Ticket.Deadline}) && !devices.Accept(edge with {Value=2}) &&
            devices.Neutral,"reject stale, out-of-order, malformed and foreign reports");
        Check(!devices.Accept(edge with {Until=now}) && !devices.Accept(edge with {Until=edge.Until+1}),
            "original evidence expiry survives the final writer boundary");
        Check(devices.Accept(edge) && !devices.Accept(edge) &&
            devices.Accept(new(first,2,++now,Line.Right,1,Until:edge.Until)),"observe old held keys once");
        devices.SetUnavailable(Device.Mouse|Device.Keyboard);
        devices.Withdraw(first);
        Check(devices.Pending==(Device.Mouse|Device.Keyboard) && devices.Q && devices.Right &&
            Refused(()=>devices.Start(first,false)),"device loss is not a release, no old epoch restart");
        devices.Start(second,true);
        var press=new Change(second,1,++now,Line.W,1);
        Check(!devices.Accept(edge with {Serial=3}) && !devices.Accept(press) &&
            !devices.Retry(first),"no takeover while competing old writes are unresolved");
        now++;
        devices.SetUnavailable(Device.Mouse);
        Check(devices.Pending==Device.Mouse && !devices.Q && devices.Right && !devices.Accept(press) &&
            !devices.Accept(press with {At=now}),"queued or same-microsecond press still fenced");
        Check(devices.Accept(press with {At=++now}),"independent keyboard recovery while mouse remains offline");
        devices.SetUnavailable(Device.None);
        Check(devices.Pending==Device.None && devices.W && !devices.Right && !devices.Retry(first),
            "late cleanup never resets a fresh holder");
        devices.Withdraw(first);
        long at=++now;
        Check(devices.W && !devices.Accept(new(second,2,at,Line.Q,1,Until:at+Ticket.Deadline)),
            "no face start through the phone-only writer");
        devices.Withdraw(second);
        Check(devices.Neutral && devices.Available==Device.All,"scoped releases, outside contributor preserved");
        Passed("generation fences, duplicate and stale writes, independent device failure and recovery policy");

        await WriterLoss(Op.Activate,Device.None);
        await WriterLoss(Op.Hang,Device.None);
        foreach (var device in new[] {Device.Keyboard,Device.Mouse,Device.Pad})
            await WriterLoss(Op.Jam,device);
        var planned = new ExternalDevices();
        await using var writer = new OutputRecovery(planned);
        await writer.Start();
        Check(await writer.Send(Op.Activate) && planned.Q && await writer.Send(Op.Stop),
            "planned stop while held");
        Check(await writer.Finished==null && writer.Exited && writer.Loss==OutputLoss.Planned && planned.Neutral,
            "planned exit disarms without restart");
        Passed("output host death, stopped loop, lost device returns, automatic recovery and planned exit");
    }

    private static async Task WriterLoss(Op action,Device blocked)
    {
        var d=new ExternalDevices();
        await using var initial=new OutputRecovery(d,blocked);
        await initial.Start();
        bool ack=await initial.Send(action);
        Check(ack==(blocked==Device.None),$"output submission {action}/{blocked}, ack={ack} loss={initial.Loss}");
        if (action==Op.Activate)
        {
            Check(d.Q && d.W && d.Left && d.Pad.Buttons.HasFlag(Buttons.A|Buttons.B|Buttons.X),
                "external state established before terminating writer");
            initial.CrashFixture();
        }
        var replacement=await initial.Finished.WaitAsync(TimeSpan.FromSeconds(5))
            ?? throw new InvalidOperationException($"No restart after {action}/{blocked}, {initial.Loss}");
        long source=d.FirstFace?.At ?? throw new InvalidOperationException("No press before loss");
        var expected=blocked switch
        {
            Device.Keyboard => Device.Keyboard,
            Device.Mouse => Device.Keyboard|Device.Mouse,
            _ => Device.Keyboard|Device.Pad
        };
        Check(d.HeldFaceAtLoss==expected && d.HeldPhonesAtLoss,
            $"held at actual loss {d.HeldFaceAtLoss} {d.HeldPhonesAtLoss} expected {expected}");
        Check(initial.Exited && !replacement.Exited && initial.Id!=replacement.Id &&
            initial.Pid!=replacement.Pid && replacement.ReadyAt>=initial.WithdrawnAt,
            "old writer retired before verified replacement");
        Check(action==Op.Activate ? initial.Loss==OutputLoss.Exit :
            initial.Loss==OutputLoss.Stalled && initial.StalledAlive,"exit versus live stalled owner");
        Check(d.Pending==blocked && d.Available==(Device.All & ~blocked) &&
            d.Q==(blocked==Device.Keyboard) && d.W==(blocked==Device.Keyboard) &&
            d.Left==(blocked==Device.Mouse) && d.Right==(blocked==Device.Mouse) &&
            d.Pad.Buttons.HasFlag(Buttons.A)==(blocked==Device.Pad),"release only confirmed devices");
        Check(!d.Accept(d.FirstFace!) && !await initial.Send(Op.Activate) &&
            !await replacement.Send(Op.Activate) && !await replacement.Send(Op.IdleRight,source) &&
            !await replacement.Send(Op.RightDown) && !await replacement.Send(Op.Move) &&
            !await replacement.Send(Op.Touch),"reject old frames, held contacts and automatic face restart");
        Check(await replacement.Send(Op.IdleRight) && !await replacement.Send(Op.LeftDown) &&
            !await replacement.Send(Op.Move),"right-hand idle never arms the left hand");
        Check(await replacement.Send(Op.Touch)==(blocked!=Device.Mouse),"mouse availability after writer replacement");
        Check(await replacement.Send(Op.IdleLeft) && !await replacement.Send(Op.LeftDown,source) &&
            await replacement.Send(Op.Move)==(blocked!=Device.Keyboard),"left-hand fresh evidence required");
        Check(await replacement.Send(Op.RightDown)==(blocked!=Device.Pad) &&
            await replacement.Send(Op.LeftDown)==(blocked!=Device.Pad),"healthy shared pad accepts both phones");
        if (blocked==Device.None)
        {
            Check(d.RemovedAt>=source && d.RemovedAt<=initial.WithdrawnAt,"external release verified before restart");
        }
        else
        {
            Check(d.RemovedAt==0 && !d.Retry(initial.Id) && d.Pending==blocked,
                "inaccessible device remains unconfirmed across restart");
            long queuedIdle=Report.Micros();
            d.SetUnavailable(Device.None);
            Check(d.Pending==Device.None && d.RemovedAt>=replacement.ReadyAt && !d.Retry(initial.Id),
                "availability automatically completes pending release");
            var probe=blocked switch {Device.Keyboard=>Op.Move, Device.Mouse=>Op.Touch, _=>Op.RightDown};
            var idle=blocked==Device.Keyboard ? Op.IdleLeft : Op.IdleRight;
            Check(await replacement.Send(idle,queuedIdle) && !await replacement.Send(probe),
                "a queued pre-recovery neutral cannot activate a recovered device");
            Check(await replacement.Send(Op.IdleLeft) && await replacement.Send(Op.IdleRight) && d.Neutral,
                "both contacts end, no replay of prior state");
            if (blocked==Device.Mouse) Check(await replacement.Send(Op.Touch),"new mouse control available");
            Check(await replacement.Send(Op.Move) && await replacement.Send(Op.RightDown) &&
                await replacement.Send(Op.LeftDown),"new actions after recovered device rejoin");
        }
        Check(d.FaceDowns==1 && !d.Q && !d.Right && d.W && d.Pad.Buttons==(Buttons.Start|Buttons.X|Buttons.B) &&
            d.Pad.RightTrigger==107 && d.Pad.LeftTrigger==19 && !d.Left &&
            d.Dx==34 && d.Dy==0 && d.Clicks==2,"two new phone actions, click, double tap drag and exact movement");
        d.Withdraw(initial.Id);
        Check(!d.Retry(initial.Id) && d.W && d.Pad.Buttons.HasFlag(Buttons.X|Buttons.B) &&
            !d.Accept(d.LastMotion!) && d.Dx==34,"old cleanup and duplicate relative motion rejected");
        Check(await replacement.Send(Op.Touch) && d.Dx==68 && d.Clicks==4 && !d.Left && d.W &&
            d.Pad.Buttons.HasFlag(Buttons.X|Buttons.B),"repeated click and drag with live phone bindings");
        Console.WriteLine($"writer {action}/{blocked} fault={initial.Loss} press to withdrawal {initial.WithdrawnAt-source} us, " +
            $"withdrawal to phone-only ready {replacement.ReadyAt-initial.WithdrawnAt} us, " +
            $"pending at restart={blocked}, click+drag and both phone sessions OK");
        if (action==Op.Activate)
        {
            replacement.CrashFixture();
            Check(await replacement.Finished==null && replacement.Loss==OutputLoss.Exit &&
                replacement.Exited && d.Neutral,"no repeated restart after immediate second death, all old holders clear");
        }
        else
        {
            Check(await replacement.Send(Op.IdleLeft) && await replacement.Send(Op.IdleRight) && d.Neutral &&
                await replacement.Send(Op.Stop) && await replacement.Finished==null && replacement.Exited,
                "replacement phone releases and planned shutdown");
        }
    }
}
