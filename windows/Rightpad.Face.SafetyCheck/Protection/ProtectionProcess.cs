using System.Diagnostics;
using System.Net;
using Rightpad.Face.Manager;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// Each worker is a separate test apphost with a single private pipe. It has
// no receiver runtime, phone socket, settings store or real output factory.
internal static class ProtectionProcess
{
    internal static async Task<int> Run(string role,Guid channel,int supervisor)
    {
        if (role is not ("receiver" or "guard") || channel == Guid.Empty) return 2;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var client = LocalLink.Client(channel);
        await LocalLink.Connect(client,supervisor,channel,limit.Token);
        return role == "guard" ? await Watch(client,limit.Token) : await Receive(client,limit.Token);
    }

    // This process neither issues writes nor waits for the output thread.
    // The OS process handle stays pinned even if the numeric PID is recycled.
    private static async Task<int> Watch(Stream client, CancellationToken stop)
    {
        var setup = await LocalLink.Read<WatchStart>(client,stop);
        if (setup.Target!=null) BlankIdentity.RequireDesktop();
        using var owner = Process.GetProcessById(setup.Receiver);
        using var itself = Process.GetCurrentProcess();
        _ = owner.SafeHandle;
        if (setup.Epoch == Guid.Empty || owner.Id == itself.Id || owner.HasExited ||
            owner.SessionId != itself.SessionId || owner.StartTime.ToUniversalTime().Ticks != setup.Created ||
            !string.Equals(owner.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase) ||
            setup.Target!=null && !setup.Target.Admit())
        {
            await LocalLink.Write(client,new Decision(setup.Epoch,0,Stage.Ready,0,Trip.SetupRefused),stop);
            return 3;
        }
        var policy = new WatchPolicy(setup.Epoch,Report.Micros(),setup.Trial);
        var gone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        owner.Exited += (_,_) => gone.TrySetResult();
        owner.EnableRaisingEvents = true;
        TaskCompletionSource? pending = null;
        using var alarm = new DeadlineWake(_ => Volatile.Read(ref pending)?.TrySetResult());
        await LocalLink.Write(client,new Decision(setup.Epoch,0,Stage.Ready,policy.Expires,Trip.None),stop);
        while (true)
        {
            using var read = CancellationTokenSource.CreateLinkedTokenSource(stop);
            var next = LocalLink.Read<Progress>(client,read.Token);
            while (!next.IsCompleted)
            {
                var tick = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Volatile.Write(ref pending,tick);
                long left = policy.Expires - Report.Micros();
                if (left > 0)
                {
                    alarm.Arm(TimeSpan.FromTicks(10*(setup.Target==null ? left : Math.Min(left,10_000))));
                    await Task.WhenAny(next,gone.Task,tick.Task);
                }
                var fault = setup.Target?.Current()==false ? Trip.TargetLost :
                    policy.Inspect(Report.Micros(),gone.Task.IsCompleted || owner.HasExited);
                if (fault == Trip.None) continue;
                await LocalLink.Write(client,new Decision(setup.Epoch,0,Stage.End,0,fault),stop);
                read.Cancel();
                try { await next; } catch (Exception ex) when (ex is OperationCanceledException or IOException) { }
                return 0;
            }
            var progress = await next;
            policy.Inspect(Report.Micros(),owner.HasExited);
            var decision = setup.Target?.Current()==false
                ? new Decision(setup.Epoch,0,Stage.End,0,Trip.TargetLost)
                : policy.Step(progress,Report.Micros());
            await LocalLink.Write(client,decision,stop);
            if (decision.Trip != Trip.None) return 0;
            if (setup.FreezeGuard && decision is { Number:3, Stage:Stage.Commit })
                await Task.Delay(Timeout.Infinite,stop);
        }
    }

    // Full receiver-side order, contacts and r3 face checks on a constructed
    // source. The disposable local desk is a shadow. The observed device state
    // and phone sessions live across this process's death in the output host.
    private static async Task<int> Receive(Stream client, CancellationToken stop)
    {
        var start = await LocalLink.Read<StartReceiver>(client,stop);
        if (start.Epoch == Guid.Empty || !start.Routes.Valid) return 2;
        using var mirror = new SimulatedDesk(reply:(_,_)=>{});
        var ip = IPAddress.Loopback;
        mirror.Mode.UpdatePresence(new(42,Stopwatch.GetTimestamp(),true,ip.ToString()));
        var idle = new ModeContact(42,mirror.Mode.Generation,0,0,ModeContactPhase.Idle);
        mirror.Mode.Process(idle,ip,GuardedFace.PhoneTicks(Report.Micros()));
        // Service timers on this loop so the freeze case halts all receiver
        // application work. The independent owners run their own real clocks.
        using var receiver = new GuardedFace(mirror,start.Epoch,start.Routes,artificial:Report.Micros);
        await LocalLink.Write(client,start.Epoch,stop);
        long sequence = 0;
        Held left = default, right = default;
        while (true)
        {
            var cmd = await LocalLink.Read<Request>(client,stop);
            if (cmd.Epoch != start.Epoch) return 4;
            if (cmd.Work == Work.End) return 0;
            if (cmd.Work == Work.Freeze)
            {
                await LocalLink.Write(client,start.Epoch,stop);
                // A bounded deadlock fixture. No further input, cleanup, ACKs
                // or timers from this role. Test owner closes its private job.
                using var never = new ManualResetEventSlim();
                never.Wait(stop);
                return 5;
            }
            if ((sequence == 0) != (cmd.Work == Work.Arm)) return 6;
            mirror.Mode.Process(idle,ip,Stopwatch.GetTimestamp());
            long now = Report.Micros();
            bool arm = cmd.Work == Work.Arm;
            if (cmd.Work == Work.Hold && left == default && right == default)
            {
                if (start.Routes.Left != null) left = new(1,now);
                if (start.Routes.Right != null) right = new(2,now);
            }
            if (cmd.Work is Work.Release or Work.Rest) left = right = default;
            var packet = new Packet(start.Epoch,++sequence,new(1,1,now,arm ? 0 : now,
                arm ? 0 : now+Ticket.Deadline,start.Routes,left,right,true));
            if (!receiver.Receive(packet)) return 7;
            await LocalLink.Write(client,packet,stop);
        }
    }
}
