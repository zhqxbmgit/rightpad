using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static Dictionary<string,byte[]> ReadFrames(string evidence) =>
        File.ReadAllLines(Path.Combine(evidence,"phone-frames.txt"))
            .Select(line=>line.Split(' ')).ToDictionary(pair=>pair[0],pair=>Convert.FromHexString(pair[1]));

    private static async Task RuntimeChecks(string evidence)
    {
        var frames = ReadFrames(evidence);
        Check(frames["bHeld"].Length == 30 && frames["lHeld"].Length == 19 && frames["mIdle"].Length == 96 &&
            frames["mDown"].SequenceEqual(frames["mHeld"]), "Android encoder shapes and M renewal");
        var panel = new TrialReadback(Blank,"Q",_=>0).Panel(false);
        panel.Measure(new(520,258));
        panel.Arrange(new(0,0,520,258));
        panel.UpdateLayout();
        Check(panel.ActualHeight > 0 && panel.DesiredSize.Height <= 258 && !panel.IsVisible &&
            panel.Stop.ActualHeight >= 44 && !panel.Stop.Focusable,
            "blank target content only, no visible window or keyboard listener");
        var preview = new System.Windows.Media.Imaging.RenderTargetBitmap(520,258,96,96,
            System.Windows.Media.PixelFormats.Pbgra32);
        preview.Render(panel);
        var image = new System.Windows.Media.Imaging.PngBitmapEncoder();
        image.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(preview));
        using (var output = File.Create(Path.Combine(evidence,"blank-panel.png"))) image.Save(output);
        Check(Refused(()=>_ = new FirstTap(BlankTap,RuntimeSettings.Default,Blank,()=>Blank,
            limitUs:FirstTap.DurationUs+1)),"a rehearsal cannot extend the 20s ceiling");
        WindowChecks();
        await KeyboardChecks(frames);
        await PhoneRestart(frames);
        await RuntimeLoss(frames,true);
        await RuntimeLoss(frames,false);
        await RuntimeLoss(frames,false,silent:true);
        await RuntimeLoss(frames,true,loseClick:true);
        foreach (string scenario in new[] {"ready","lost-during-open","open-timeout","open-error","new-binding",
            "focus","missing-up","repeated","mode-cancel","down-return","up-return","phone-up","write-error",
            "up-fails","mode-hold","held-letter","modifier","modifier-during","key-still-down",
            "missing-down","no-receipt","up-status","down-status","phone-modifier","delayed-window"})
            await RuntimeTrial(frames,scenario);
        Passed("ReceiverRuntime + actual phone packet loop + guarded single-tap output and blank readback");
    }

    private static async Task Until(Func<bool> condition, string message)
    {
        using var limit = new CancellationTokenSource(2000);
        while (!condition() && !limit.IsCancellationRequested) await Task.Delay(2);
        Check(condition(),message);
    }

    private static async Task PhoneRestart(Dictionary<string,byte[]> frames)
    {
        // No usable device factory or transport can be selected by accident.
        var invalid = new ReceiverRuntime(new(),TextWriter.Null,MouseBackend.VirtualHid);
        bool refused = false;
        try { await invalid.StartAsync(); } catch (InvalidOperationException) { refused=true; }
        Check(refused && invalid.LocalEndpoint == null,"reject missing memory transport before startup");
        PhoneCheckpoint floor;
        ulong old;
        await using (var original = new MemoryReceiver(frames))
        {
            await original.Start();
            await original.Send("oldDown","oldMove","bDown","bHeld","lIdle","lDown","mDown");
            floor = original.Runtime.Checkpoint;
            old = original.Mode.Generation;
            Check(floor == new PhoneCheckpoint(42,2,1,7,1) && original.Mode.Acknowledged == 1 &&
                original.Pads.Last().Buttons == (Buttons.B|Buttons.X),"capture admitted serials, not held state");
        }
        await using var replacement = new MemoryReceiver(frames,floor);
        await replacement.Start();
        Check(replacement.Mode.PhonesOnly && replacement.Mode.Generation != old &&
            Refused(()=>_ = new SimulatedDesk(replacement.Mode)) &&
            !await replacement.Mode.PrepareTrialKeyboard(KeyMap.Get(BlankTap.Left!.Key),
                replacement.Settings.Current,CancellationToken.None) && replacement.Creates == 0,
            "phone-only replacement cannot prepare or arm face");
        await replacement.Packet("mDown",old);
        await replacement.Send("oldDown","oldMove","oldUp","bHeld","bHeldAgain","lIdle","lDown","lHeld","heartbeat");
        Check(replacement.Mode.Acknowledged == 0 && replacement.Dx == 0 && replacement.Clicks.IsEmpty &&
            replacement.Pads.All(s=>s == default),"no old contact, MOVE, B refresh, duplicate DOWN or generation");
        await PhoneControl(replacement);
        await replacement.Send("lReleased","lIdleAgain","lNew");
        Check(replacement.Pads.Last().Buttons == Buttons.X,"left input independent of missing B neutral");
        await replacement.Send("bUp","bUp","bHeldAgain","bNew");
        Check(replacement.Pads.Last().Buttons == (Buttons.X|Buttons.B) &&
            replacement.Pads.Count(p=>p.Buttons.HasFlag(Buttons.B))==1,"serial neutral then one new B");
        await replacement.Send("lEnd","bSafety");
        Check(replacement.Pads.Last()==default,"left release plus Android forced neutral");
        await using var idle = new MemoryReceiver(frames,new PhoneCheckpoint());
        await idle.Start();
        await idle.Send("heartbeat","bNew");
        Check(idle.Pads.All(s=>s == default),"no invented idle during Android silence");
        await idle.Send("bSafety","bNext");
        Check(idle.Pads.Last().Buttons == Buttons.Y,"explicit neutral restores B lane");
        idle.RejectPad=true;
        await idle.Send("lIdle","lDown");
        Check(!idle.Runtime.CaptureSnapshot().GamepadAvailable,"unavailable pad never confirmed by prior report");
        await PhoneControl(idle);
        Passed("Android contact, heartbeat, B held/idle/forced neutral, stale watermarks, fresh movement and click");
    }

    private static async Task PhoneControl(MemoryReceiver live)
    {
        await live.Send("mDown","mHeld","mUp","moveStart","move","moveEnd","tapDown","tapUp");
        await Until(()=>live.Clicks.Count >= 2, "ordinary click completed");
        Check(live.Mode.Acknowledged == 2 && live.Dx > 0 && live.Dy == 0 &&
            live.Clicks.SequenceEqual([true,false]) && live.Runtime.CaptureSnapshot().RuntimeState == ReceiverState.Running,
            "M, movement and single left click went through the receiver");
    }

    private static async Task RuntimeTrial(Dictionary<string,byte[]> frames,string scenario)
    {
        using var source = new LocalRole("receiver");
        using var guard = new LocalRole("guard");
        var settings = scenario == "mode-hold" ? RuntimeSettings.Default with {ModeControl=LeftMouse} :
            scenario=="phone-modifier" ? RuntimeSettings.Default with
            { LeftCustomEnabled=true, LeftCustomBinding=new(ModeBindingKind.Keyboard,"RightCtrl") } :
            scenario == "phone-up" ? RuntimeSettings.Default with
        {
            LeftCustomEnabled = true, LeftCustomBinding = new(ModeBindingKind.Keyboard,"W")
        } : RuntimeSettings.Default;
        await using var live = new MemoryReceiver(frames,initial:settings);
        await live.Start();
        using var resume = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Block()
        {
            entered.TrySetResult();
            if (!resume.Wait(4000)) throw new TimeoutException("fixture stall");
        }
        int forced=scenario=="held-letter" ? 'J' : 0;
        var witness = new TrialReadback(Blank,"J",vk=>vk==Volatile.Read(ref forced) ? short.MinValue : live.KeyState(vk));
        var trial = new FirstTap(BlankTap,settings,Blank,()=>Blank,window:witness);
        var adapter = new SimulatedDesk(live.Mode);
        await using var host = new ProtectedOutput(adapter,source,guard);
        int closed = 0, inTime = 0;
        live.Closed = ()=>Interlocked.Increment(ref closed);
        live.Open = () =>
        {
            if (scenario is "lost-during-open" or "open-timeout") Block();
            if (scenario=="open-error") throw new IOException("unavailable");
        };
        live.Before = (key,down) =>
        {
            if (key=="J" && down && trial.Due!=long.MaxValue && trial.Due>Report.Micros()) inTime++;
            if (key=="J" && !down && scenario=="up-fails" && !resume.IsSet)
                throw new IOException("UP unavailable");
        };
        live.Applied = (key,down) =>
        {
            if (key!="J") return;
            if (scenario is not ("no-receipt" or "delayed-window") && scenario!=(down ? "missing-down" : "missing-up"))
                MemoryReceiver.Receipt(witness,Blank.Window,key,down);
            if (down && scenario=="modifier-during") Volatile.Write(ref forced,0x5B);
            if (!down && scenario=="key-still-down") Volatile.Write(ref forced,'J');
            if (down && scenario=="focus") witness.Update(Blank with { Foreground = false });
            if (down && scenario=="repeated") MemoryReceiver.Receipt(witness,Blank.Window,key,true);
            if (down && scenario=="write-error") throw new IOException("applied but failed");
            if (down && scenario is "down-return" or "phone-up" || !down && scenario=="up-return") Block();
        };
        live.Status=(_,down)=>scenario==(down ? "down-status" : "up-status") ? 17 : 0;
        if (scenario=="phone-up") await live.Send("lIdle","lDown");
        try
        {
            var start = host.Start(BlankTap,trial);
            if (scenario is "lost-during-open" or "open-timeout")
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
                await PhoneControl(live);
                Check(live.Edges.IsEmpty && !start.IsCompleted,"no arming or phone stall during create");
                if (scenario=="lost-during-open")
                {
                    witness.Update(Blank with { Foreground=false });
                    witness.Update(Blank);
                    resume.Set();
                }
            }
            if (scenario is "lost-during-open" or "open-error" or "open-timeout" or "held-letter")
            {
                Check(!await start && live.Edges.IsEmpty && host.Fault == Trip.SetupRefused,"failed closed " + scenario);
                resume.Set();
                await live.Mode.TrialIdle.WaitAsync(TimeSpan.FromSeconds(2));
                Check(live.Edges.IsEmpty && (scenario!="open-timeout" || closed==1),"late create retired");
                Console.WriteLine("runtime " + scenario + " no press");
                return;
            }
            Check(await start && live.Creates == 1 && !live.Edges.Any(e=>e.Key=="J"),"prepared once "+scenario);
            Check(await host.Submit(Work.Rest),"new rest " + scenario);
            if (scenario is "modifier" or "phone-modifier")
            {
                if (scenario=="modifier") Volatile.Write(ref forced,0xA5);
                else await live.Send("lIdle","lDown");
                Check(!await host.Submit(Work.Hold) && !witness.Issued && live.Edges.All(e=>e.Key!="J"),
                    "modifier prevents submission "+scenario);
                Volatile.Write(ref forced,0);
                if (scenario=="phone-modifier")
                {
                    await live.Send("lUp","lReleased");
                    Check(live.Edges.SequenceEqual([("RightCtrl",true),("RightCtrl",false)]),
                        "phone retains its own modifier and releases it");
                }
                Check(!await host.Submit(Work.Hold),"no restart after modifier UP");
                return;
            }
            if (scenario=="mode-hold")
            {
                long at = Report.Micros(), renew = at, heartbeat = at;
                await live.Send("mDown");
                while (host.Face.Reason == FaceStopReason.None && Report.Micros()-at < 11_000_000)
                {
                    await Task.Delay(12);
                    long now = Report.Micros();
                    if (now-heartbeat>=500_000) { await live.Send("heartbeat"); heartbeat=now; }
                    if (now-renew>=100_000) { await live.Send("mHeld"); renew=now; }
                    if (!await host.Submit(Work.Rest)) break;
                }
                long elapsed = Report.Micros()-at;
                Check(host.Face.Reason==FaceStopReason.ModeHold && elapsed>=TenSeconds &&
                    live.Clicks.SequenceEqual([true]) && live.Edges.IsEmpty,
                    $"Mode stop preserves original phone hold {elapsed} {host.Face.Reason} {host.Fault}");
                await live.Send("mUp");
                Check(live.Clicks.SequenceEqual([true,false]) && !await host.Submit(Work.Hold),
                    "only the phone releases its own left button");
                Console.WriteLine($"runtime M held {elapsed} us to face stop, phone hold intact until M UP");
                return;
            }
            if (scenario is "mode-cancel" or "new-binding")
            {
                if (scenario=="mode-cancel") await live.Send("mCancel");
                else live.Settings.Publish(settings with {LeftCustomEnabled=true,
                    LeftCustomBinding=new(ModeBindingKind.Keyboard,"J")});
                Check(!await host.Submit(Work.Hold) && live.Edges.IsEmpty,"revoke after arm " + scenario);
                return;
            }
            var pressed = host.Submit(Work.Hold);
            if (scenario=="delayed-window")
            {
                Check(await host.Face.Completed.WaitAsync(TimeSpan.FromSeconds(2))==ReleaseResult.Released &&
                    !host.TapCommitted && host.Result==ReleaseResult.Unconfirmed && !pressed.IsCompleted,
                    "device returned, window has not yet acknowledged either edge");
                MemoryReceiver.Receipt(witness,Blank.Window,"J",true);
                MemoryReceiver.Receipt(witness,Blank.Window,"J",false);
                Check(await pressed && !live.Mode.KeyboardUnconfirmed,"delayed, ordered window messages within the original lease");
                Console.WriteLine("trial delayed-window device returned first, then two messages and key state confirmed before commit");
            }
            if (scenario is "modifier-during" or "key-still-down" or "missing-down" or "missing-up" or
                "no-receipt" or "up-status" or "down-status")
            {
                Check(!await pressed.WaitAsync(TimeSpan.FromSeconds(2)),"no false success "+scenario);
                await host.Face.Completed.WaitAsync(TimeSpan.FromSeconds(2));
                await Until(()=>live.Mode.TrialIdle.IsCompleted,"device return "+scenario);
                Check(host.Result==ReleaseResult.Unconfirmed && live.Mode.KeyboardUnconfirmed && !host.TapCommitted &&
                    !witness.Confirm(trial,host) && live.Edges.Count(e=>e==("J",true))==1 &&
                    live.Edges.Any(e=>e==("J",false)),"release quarantine "+scenario);
                Volatile.Write(ref forced,0);
                if (scenario=="missing-up") MemoryReceiver.Receipt(witness,Blank.Window,"J",false);
                Check(!await host.Submit(Work.Hold) && !witness.Confirm(trial,host) &&
                    !live.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue),live.Mode.KeyboardGeneration),
                    "late receipt, new keyboard press refused "+scenario);
                await PhoneControl(live);
                Console.WriteLine($"trial {scenario} guard={host.Fault} device={host.Face.Result} release={host.Result}, phone motion/click OK");
                return;
            }
            if (scenario=="up-fails")
            {
                Check(!await pressed && host.Face.Result==ReleaseResult.Unconfirmed && live.Mode.KeyboardUnconfirmed &&
                    live.Edges.SequenceEqual([("J",true)]),"unconfirmed UP stays quarantined");
                await PhoneControl(live);
                resume.Set();
                Check(host.Face.RetryPending() && host.Face.Result==ReleaseResult.Quarantined &&
                    live.Edges.SequenceEqual([("J",true),("J",false)]) && !witness.Confirm(trial,host) &&
                    !await host.Submit(Work.Hold),"scoped cleanup cannot rearm or validate the trial");
                Console.WriteLine("runtime persistent UP failure, phone control OK, cleanup-only retry after availability");
                return;
            }
            if (scenario is "down-return" or "up-return" or "phone-up")
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
                await Until(()=>host.Face.Reason != FaceStopReason.None,"independent tap cutoff");
                Check(host.Face.Result == ReleaseResult.Unconfirmed && !live.Mode.TrialIdle.IsCompleted,
                    "stuck submission cannot be classified as released");
                if (scenario == "phone-up")
                {
                    await live.Send("lUp","lReleased");
                    Check(live.Edges.SequenceEqual([("W",true),("J",true)]),"phone UP pending without second writer");
                }
                else
                {
                    await live.Send("bDown","lIdle","lDown");
                    Check(live.Pads.Last().Buttons == (Buttons.X|Buttons.B),"phone pad advances during " + scenario);
                    await live.Send("bUp","lUp");
                }
                await PhoneControl(live);
                var fault = await host.Revoked.WaitAsync(TimeSpan.FromSeconds(2));
                Check(host.Result==ReleaseResult.Unconfirmed && fault is Trip.WriteTimeout or Trip.LocalExpiry,
                    "independent guard did not confirm missing return " + fault);
                resume.Set();
                await pressed.WaitAsync(TimeSpan.FromSeconds(2));
                await Until(()=>host.Face.Result==ReleaseResult.Released,"device cleanup "+scenario);
                Check(host.Result==ReleaseResult.Unconfirmed && live.Mode.KeyboardUnconfirmed,
                    "late cleanup cannot grant a window receipt "+scenario);
                if (scenario=="phone-up")
                    Check(live.Edges.Count(e=>e==("W",false))==1 && live.Creates==1,"deferred phone UP once on shared device");
                Console.WriteLine($"runtime {scenario} fault={fault}, phone control while pending, cleanup after return");
            }
            else
            {
                await pressed.WaitAsync(TimeSpan.FromSeconds(2));
                await Until(()=>host.Face.Result is ReleaseResult.Released or ReleaseResult.Quarantined,
                    $"cleanup {scenario} {host.Face.Reason} {host.Face.Result}");
                if (scenario=="write-error")
                    Check(host.Face.Result == ReleaseResult.Quarantined,"ambiguous DOWN quarantined");
            }
            Check(witness.Confirm(trial,host)==(scenario is "ready" or "delayed-window"),"independent witness " + scenario);
            Check(inTime==1 && live.Edges.Where(e=>e.Key=="J").SequenceEqual([("J",true),("J",false)]) &&
                !await host.Submit(Work.Hold) && adapter.Empty && live.Creates==1,
                "pre-write timer, no shadow outputs, no replay, exactly one UP " + scenario);
        }
        finally { resume.Set(); }
    }
}
