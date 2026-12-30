using System.Diagnostics;
using Rightpad.Face.Manager;
using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static void Pressure()
    {
        using var b = new Bench(Single(Key("A",BindingKind.Xbox)));
        b.Down();
        b.Advance(TenSeconds-1);
        using var entered = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        int once = 0;
        b.Desk.BeforeGate = source =>
        {
            if (source != GamepadSource.Facial || Interlocked.Exchange(ref once, 1) != 0) return;
            entered.Set();
            if (!resume.Wait(3000)) throw new TimeoutException();
        };
        b.Now++;
        b.L = new(1,b.Now);
        var delayed = b.Next();
        var submit = Task.Run(()=>b.Face.Receive(delayed));
        try
        {
            Check(entered.Wait(2000), "simulated pad write pending");
            b.Send(b.Contact);
            Check(b.Face.Reason == FaceStopReason.ModeHold && !submit.IsCompleted,
                "Mode signal did not wait for a pending face write");
            b.Desk.Move(12,-18);
            Check((b.Desk.Dx,b.Desk.Dy)==(12,-18), "motion independent of pending pad");
        }
        finally { resume.Set(); }
        Check(!submit.GetAwaiter().GetResult() && b.Desk.PadState == default && b.Desk.Empty &&
            b.Desk.PadHistory.All(report => report == default) && b.Face.Result == ReleaseResult.Released,
            "recheck stop inside pad lock");
        b.Up();
        b.Phones(true);
        b.FinishPhones();
        Check(b.Desk.Empty, "phone recovery after contested stop");
        Passed("simultaneous stop while the face sender waits for the pad gate; motion and later input preserved");
    }

    private static readonly Routes Continuous = Single(Key("Q"));

    private static async Task<int> SafetyPeer(string pipeName, Guid id, int parent, string scenario)
    {
        if (pipeName != LocalLink.Name(id) || scenario is not ("crash" or "partial" or "silent" or "mode")) return 2;
        using var limit = new CancellationTokenSource(20_000);
        using var pipe = LocalLink.Client(id);
        await LocalLink.Connect(pipe,parent,id,limit.Token);
        if (await LocalLink.Read<Routes>(pipe,limit.Token) != Continuous) return 3;
        long seq = 0;
        Held active = default;
        try
        {
            while (true)
            {
                long now = Report.Micros();
                if (seq == 2) active = new(1,now);
                var report = new Report(1,1,now,seq == 0 ? 0 : now,seq == 0 ? 0 : now+Ticket.Deadline,
                    Continuous,active,default,true);
                await LocalLink.Write(pipe,new Packet(id,++seq,report),limit.Token);
                var ack = await LocalLink.Read<LocalLink.Receipt>(pipe,limit.Token);
                if (ack != new LocalLink.Receipt(id,seq,LinkState.Ready)) return 4;
                if (seq == 3 && scenario == "partial")
                {
                    await pipe.WriteAsync(new byte[] { 20,0,0,0,1 },limit.Token);
                    return 0;
                }
                if (seq == 3 && scenario != "mode")
                {
                    await Task.Delay(7000,limit.Token);
                    return 5;
                }
                await Task.Delay(15,limit.Token);
            }
        }
        catch (IOException) when (scenario == "mode" && seq > 100) { return 0; }
    }

    private static void PhoneTouch(SimulatedDesk desk)
    {
        long initialX=desk.Dx;
        void Set(bool down) => desk.Buttons.Set(MouseButtonSource.Gesture,ModeMouseButton.Left,down);
        using var buttons = new LeftButtonController(()=>Set(true),()=>Set(false),_=>{},()=>{});
        var gesture = new GestureProcessor(buttons.Click,buttons.BeginDrag,buttons.EndDrag);
        var touch = new TouchSessionProcessor(desk.Move,1,1);
        void Input(TouchEventType type, uint id, ulong ms, int x)
        {
            var p = new TouchPacket(new(2,type,1,id,1,42),[new(ms*1_000_000,x,20)]);
            touch.Process(p);
            gesture.Process(p);
        }
        Input(TouchEventType.Down,1,1,1);
        Input(TouchEventType.Up,1,25,1);
        Check(gesture.ClicksTriggered == 1 && SpinWait.SpinUntil(()=>!desk.Mouse(ModeMouseButton.Left),500),
            "phone left click and timer");
        Input(TouchEventType.Down,2,100,5);
        Input(TouchEventType.Move,2,120,37);
        Check(gesture.IsDragging && desk.Mouse(ModeMouseButton.Left) && desk.Dx-initialX == 32, "phone double tap drag");
        Input(TouchEventType.Up,2,140,39);
        Check(!desk.Mouse(ModeMouseButton.Left) && desk.Dx-initialX == 34 && !gesture.IsDragging, "phone drag ends");
    }

    private static async Task GuardedPipe()
    {
        foreach (string scenario in new[] {"crash","partial","silent","mode"})
        {
            using var limit = new CancellationTokenSource(20_000);
            var id = Guid.NewGuid();
            string name = LocalLink.Name(id);
            using var server = LocalWorker.Server(name);
            using var child = new OwnedChild(Environment.ProcessPath!, Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                "--safety-peer",name,id.ToString("N"),Environment.ProcessId.ToString(),scenario);
            using var desk = new SimulatedDesk(reply:(_,_)=>{});
            await LocalLink.Accept(server,child,id,limit.Token);
            var mode = desk.Mode;
            mode.UpdatePresence(new(42,Stopwatch.GetTimestamp(),true,Phone.ToString()));
            var contact = new ModeContact(42,mode.Generation,0,0,ModeContactPhase.Idle,1,Geometry:Geometry);
            mode.Process(contact,Phone,Stopwatch.GetTimestamp());
            using var face = new GuardedFace(desk,id,Continuous);
            desk.Pad(GamepadSource.Left,new(Buttons.X));
            desk.Pad(GamepadSource.Right,new(Buttons.B));
            var serving = face.Serve(server,limit.Token);
            await LocalLink.Write(server,Continuous,limit.Token);
            while (!desk.Edges.Any(e=>e.Down))
            {
                if (child.Exited && desk.Edges.Length == 0) throw new InvalidOperationException("Peer exited before press");
                await Task.Delay(2,limit.Token);
            }
            if (scenario == "mode")
            {
                contact = contact with {Sequence=1, Contact=1, Phase=ModeContactPhase.Down};
                long started = Stopwatch.GetTimestamp();
                long seen = started;
                mode.Process(contact,Phone,started);
                while (face.Reason == FaceStopReason.None)
                {
                    await Task.Delay(95,limit.Token);
                    if (!desk.Key("Q")) throw new InvalidOperationException("unexpected stop before M hold");
                    seen = Stopwatch.GetTimestamp();
                    mode.Process(contact,Phone,seen);
                }
                await serving.WaitAsync(limit.Token);
                long elapsed = desk.Edges.Last(e=>e.Key=="Q" && !e.Down).Time -
                    (long)((Int128)started*1_000_000/Stopwatch.Frequency);
                Check(face.Reason == FaceStopReason.ModeHold && face.Result == ReleaseResult.Released &&
                    elapsed >= TenSeconds && !child.Exited, "stop live sender without face-side cooperation");
                Console.WriteLine($"Mode hold to Q up {elapsed} us, last renewal to Q up {elapsed-(long)Stopwatch.GetElapsedTime(started,seen).TotalMicroseconds} us");
                mode.Process(contact with {Sequence=2,Phase=ModeContactPhase.Up},Phone,Stopwatch.GetTimestamp());
            }
            else if (scenario == "silent")
            {
                while (desk.Key("Q")) await Task.Delay(2,limit.Token);
                Check(!child.Exited && face.Reason == FaceStopReason.None, "receiver lease independent of stalled client");
                child.CloseJob();
            }
            else if (scenario == "crash") child.CloseJob();
            await serving.WaitAsync(limit.Token);
            while (face.Result is ReleaseResult.Running or ReleaseResult.Stopping) await Task.Delay(1,limit.Token);
            server.Dispose();
            while (!child.Exited) await Task.Delay(2,limit.Token);
            if (scenario is "mode" or "partial") Check(child.ExitCode == 0, "clean peer exit");
            Check(face.Result == ReleaseResult.Released && !desk.Key("Q") &&
                desk.Edges.Count(e=>e.Key=="Q")==2 && desk.PadState.Buttons == (Buttons.X|Buttons.B),
                "fault contained to face " + scenario);
            if (scenario != "mode") Check(face.Reason == FaceStopReason.ConnectionLost, "pipe stop");
            PhoneTouch(desk);
            desk.Pad(GamepadSource.Left,default);
            desk.Pad(GamepadSource.Right,default);
            Check(desk.Empty,"phone actions end normally");
            Console.WriteLine($"paired {scenario} stop={face.Reason} release={face.Result} phone click/drag OK");
        }
        Passed("independent process termination, partial frame, silent producer, live ten-second Mode stop");
    }
}
