using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static async Task BlockedDevice(string scenario,ProtectedOutput host,SimulatedDesk desk,LivePhones phones,
        LocalRole receiver)
    {
        bool up = scenario=="pad-up";
        if (up) Check(await host.Submit(Work.Hold) && desk.Key("Q") && desk.PadState.Buttons.HasFlag(Buttons.A),
            "established pad hold before jam on UP");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        int once = 0;
        void Stall()
        {
            if (Interlocked.Exchange(ref once,1)!=0) return;
            entered.TrySetResult();
            if (!resume.Wait(3000)) throw new TimeoutException("jam not lifted");
        }
        void PadStall(GamepadSource source) { if (source==GamepadSource.Facial) Stall(); }
        bool pad = scenario is "late-down" or "pad-return" or "pad-up" or "exit-during-pad";
        if (scenario is "pad-return" or "exit-during-pad") desk.AfterPadWrite = PadStall;
        else if (pad) desk.BeforeGate = PadStall;
        else desk.AfterEdge = (key,down) =>
        {
            if (down && key==(scenario=="key-return" ? "Q" : "Right")) Stall();
        };

        var submit = Task.Run(()=>host.Submit(up ? Work.Release : Work.Hold));
        Task? queued = null;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Check(!submit.IsCompleted,"reached simulated " + scenario);
            if (scenario=="exit-during-pad") receiver.TerminateFixture();
            var fault = await host.Revoked.WaitAsync(TimeSpan.FromSeconds(2));
            var expected = scenario=="exit-during-pad" ? Trip.ReceiverExit : Trip.WriteTimeout;
            Check(fault==expected && host.Result==ReleaseResult.Unconfirmed && !submit.IsCompleted &&
                !desk.ReserveDesk(Guid.NewGuid()),
                $"cannot claim release on a stalled {scenario}, got {fault} {host.Result}");
            bool OtherReleased() => scenario=="key-return" ? !desk.Mouse(ModeMouseButton.Right) : !desk.Key("Q");
            using var limit = new CancellationTokenSource(1000);
            while (!OtherReleased() && !limit.IsCancellationRequested) await Task.Delay(2);
            Check(OtherReleased(),"other face device released without waiting " + scenario);
            Check(desk.Key("W") && desk.Mouse(ModeMouseButton.Left),"phone owners survive jam");
            if (pad)
            {
                // No read of PadState under the stuck gate. The callback is
                // inside it, so its last recorded report is stable until resume.
                Check(desk.PadHistory.Last().Buttons.HasFlag(Buttons.A)==(scenario!="late-down"),
                    "distinguish late DOWN from already-applied write");
                phones.RightSubmitting = new(TaskCreationOptions.RunContinuationsAsynchronously);
                queued = Task.Factory.StartNew(phones.Change,CancellationToken.None,
                    TaskCreationOptions.LongRunning,TaskScheduler.Default);
                await phones.RightSubmitting.Task.WaitAsync(TimeSpan.FromSeconds(1));
                phones.ClickAndDrag();
                Check(!queued.IsCompleted,"same-device write waits during jam");
            }
            else
            {
                phones.Change();
                phones.Intact();
                Check(scenario=="key-return" ? desk.Key("Q") : desk.Mouse(ModeMouseButton.Right),
                    "device change externally observable despite missing return");
            }
            while (Report.Micros() <= host.Last!.State.Until) await Task.Delay(2);
            Check(!submit.IsCompleted && host.Result==ReleaseResult.Unconfirmed,
                "source expiry is not proof of device release");
            Console.WriteLine($"blocked {scenario} last source to revoke {host.RevokedAt-host.Last.State.Arrival} us, pending=Unconfirmed");
        }
        finally { resume.Set(); }
        Check(!await submit.WaitAsync(TimeSpan.FromSeconds(2)),"late completion cannot restore authority");
        if (queued!=null) await queued.WaitAsync(TimeSpan.FromSeconds(2));
        await WaitRelease(host,scenario);
        Check(!desk.Key("Q") && !desk.Mouse(ModeMouseButton.Right) && !desk.PadState.Buttons.HasFlag(Buttons.A),
            "released after device returns");
        if (pad)
        {
            Check(desk.PadHistory.All(s=>!s.Buttons.HasFlag(Buttons.Y) || !s.Buttons.HasFlag(Buttons.A)),
                "queued phone input never reasserts a revoked gamepad button");
            Check(desk.PadHistory.Count(s=>s.Buttons.HasFlag(Buttons.A))==(scenario=="late-down"?0:1),
                "no late or duplicate pad DOWN");
        }
    }
}
