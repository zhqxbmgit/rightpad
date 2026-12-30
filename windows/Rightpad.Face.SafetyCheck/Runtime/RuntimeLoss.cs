using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    internal static readonly string[] RuntimeFrames =
    [
        "heartbeat","mIdle","mDown","mHeld","mUp","oldDown","oldMove","oldUp","moveStart",
        "move","moveEnd","tapDown","tapUp","bDown","bHeld","bHeldAgain","bUp","bNew","bSafety",
        "lIdle","lDown","lHeld","lReleased","lNew","lEnd"
    ];

    // Run the actual receiver loop inside the r9 owned output job. Only
    // constructed datagrams cross this test pipe, never a path or device.
    private static async Task<int> RuntimeWorker(Stream pipe,OutputStart setup,CancellationToken ct)
    {
        if (setup.PhoneOnly != (setup.Resume != null)) return 8;
        Dictionary<string,byte[]> frames = [];
        foreach (string key in RuntimeFrames) frames.Add(key,await LocalLink.Read<byte[]>(pipe,ct));
        using var source = setup.PhoneOnly ? null : new LocalRole("receiver");
        using var guard = setup.PhoneOnly ? null : new LocalRole("guard");
        await using var live = new MemoryReceiver(frames,setup.Resume,
            RuntimeSettings.Default with {SensitivityX=1,SensitivityY=1,ModeControl=new(ModeBindingKind.Keyboard,"W")});
        await live.Start();
        await using var host = setup.PhoneOnly ? null : new ProtectedOutput(new(live.Mode),source!,guard!);
        if (host != null)
        {
            var routes = Single(Key("Q",mode:Tap));
            var target=setup.Desktop?.Target ?? Blank;
            var readback=new TrialReadback(target,"Q",live.KeyState);
            if (!await host.Start(routes,new FirstTap(routes,live.Settings.Current,target,()=>target,
                setup.Desktop,window:readback))) return 9;
            await live.Send("oldDown","oldMove","bDown","bHeld","lIdle","lDown");
        }
        long serial = 0;
        object output = new();
        void Send(Line line,int value=0,int extra=0)
        {
            lock (output)
            {
                var edge = new Change(setup.Run,++serial,Report.Micros(),line,value,extra,host?.Last?.State.Until??0,
                    line==Line.Ready ? live.Runtime.Checkpoint : null);
                LocalLink.Write(pipe,edge,ct).GetAwaiter().GetResult();
            }
        }
        using var blocked = new ManualResetEventSlim();
        bool silent=false,loseClick=false;
        live.Applied = (key,down) =>
        {
            if (key!="Q" || setup.PhoneOnly) throw new InvalidDataException();
            if (!silent) Send(Line.Q,down ? 1 : 0);
            if (down) blocked.Wait(ct); // Affected device, no return or release acknowledgement.
        };
        if (setup.PhoneOnly)
        {
            live.Motion = (x,y)=>Send(Line.Move,x,y);
            live.Click = down=>{ if (down || !loseClick) Send(Line.Left,down ? 1 : 0); };
            live.ReportPad = p=>Send(Line.Pad,(int)p.Buttons);
        }
        Send(Line.Ready,setup.PhoneOnly ? 1 : 0);
        for (int n=1;;n++)
        {
            var cmd = await LocalLink.Read<Command>(pipe,ct);
            if (cmd.Run!=setup.Run || cmd.Number!=n || cmd.At>Report.Micros() || Report.Micros()-cmd.At>=Ticket.Deadline)
                return 10;
            if (cmd.Op==Op.Stop) { Send(Line.Done,n); return 0; }
            bool ok=false;
            if (host!=null && cmd.Op is Op.Jam or Op.JamSilent)
            {
                silent=cmd.Op==Op.JamSilent;
                ok = await host.Submit(Work.Rest) && await host.Submit(Work.Hold);
            }
            else if (setup.PhoneOnly && cmd.Op is Op.Touch or Op.LostClick && cmd.Available.HasFlag(Device.Mouse|Device.Pad))
            {
                loseClick=cmd.Op==Op.LostClick;
                await live.Send("oldDown","oldMove","oldUp","bHeldAgain","lIdle","lDown","lHeld");
                if (live.Dx != 0 || !live.Clicks.IsEmpty || live.Pads.Any(p=>p!=default)) return 11;
                await PhoneControl(live);
                await live.Send("lReleased","lNew","bUp","bNew");
                ok = live.Pads.Last().Buttons == (Buttons.B|Buttons.X) && live.Creates==0 &&
                    live.Mode.PhonesOnly && live.Mode.KeyboardUnconfirmed;
                await live.Send("lEnd","bSafety");
            }
            Send(Line.Done,ok ? n : -n);
        }
    }

    private static async Task RuntimeLoss(Dictionary<string,byte[]> android,bool crash,BlankIdentity? desktop=null,
        bool silent=false,bool loseClick=false)
    {
        var d = new ExternalDevices();
        await using var owner = new OutputRecovery(d,Device.Keyboard,android:android,desktop:desktop);
        await owner.Start();
        var press = owner.Send(silent ? Op.JamSilent : Op.Jam);
        if (!silent) await owner.Applied.WaitAsync(TimeSpan.FromSeconds(2));
        if (crash) owner.CrashFixture();
        Check(!await press,"unreturned trial is not committed");
        var next = await owner.Finished.WaitAsync(TimeSpan.FromSeconds(5))
            ?? throw new InvalidOperationException("No phone recovery");
        Check(owner.Exited && owner.Pid!=next.Pid && owner.Id!=next.Id &&
            owner.Loss==(crash ? OutputLoss.Exit : OutputLoss.Stalled) && next.ReadyAt>=owner.WithdrawnAt &&
            d.Pending==Device.Keyboard && !next.ControlVerified &&
            (silent ? !d.Q && d.FirstFace==null && !owner.Applied.IsCompleted : d.Q && !d.Accept(d.FirstFace!)),
            "withdraw before replacement, uncertain key retained even without a receipt");
        if (loseClick)
        {
            Check(!await next.Send(Op.LostClick) && await next.Finished==null && next.Exited && next.NeedsRollback &&
                !next.ControlVerified && d.Pending==Device.Keyboard,"missing mouse UP requires rollback, no restart loop");
            Console.WriteLine("runtime replacement missing click UP, control unverified, rollback requested (memory only)");
            return;
        }
        Check(!await next.Send(Op.Activate) && await next.Send(Op.Touch) && next.ControlVerified &&
            d.Clicks==1 && d.Dx==45 && d.Dy==0 && d.FaceDowns==(silent ? 0 : 1) &&
            d.Q==!silent && d.Pending==Device.Keyboard && d.Pad.Buttons==Buttons.Start,
            "both phone sessions recovered, no keyboard takeover or hidden rearm");
        Check(await next.Send(Op.Stop) && await next.Finished==null && next.Exited && d.Pending==Device.Keyboard,
            "owner exit is not a release receipt");
        Console.WriteLine($"runtime writer {owner.Loss} silent={silent} old commands denied, replacement motion/click/M/B/left OK, release=Unconfirmed" +
            (desktop==null ? "" : $" desktop=Default, restart ready after {next.ReadyAt-owner.WithdrawnAt} us"));
        d.SetUnavailable(Device.None);
        Check(!d.Retry(owner.Id) && d.Pending==Device.Keyboard && d.Q==!silent &&
            !d.Available.HasFlag(Device.Keyboard),"device availability alone cannot settle the trial");
    }
}
