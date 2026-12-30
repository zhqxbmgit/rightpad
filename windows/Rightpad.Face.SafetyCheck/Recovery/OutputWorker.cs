using System.Diagnostics;
using static System.Buffers.Binary.BinaryPrimitives;
using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    // This apphost is the final writer under test. Its parent owns only
    // the independent watch and the external, memory-only device fixture.
    private static async Task<int> OutputWorker(Guid run,int parent)
    {
        using var limit = new CancellationTokenSource(15_000);
        var ct = limit.Token;
        using var pipe = LocalLink.Client(run);
        await LocalLink.Connect(pipe,parent,run,ct);
        var setup = await LocalLink.Read<OutputStart>(pipe,ct);
        if (run!=setup.Run || run==Guid.Empty) return 2;
        if (setup.Desktop!=null)
        {
            BlankIdentity.RequireDesktop();
            if (!setup.Runtime || setup.Desktop.Owner!=parent || !setup.PhoneOnly && !setup.Desktop.Admit()) return 2;
        }
        if (setup.Runtime) return await RuntimeWorker(pipe,setup,ct);
        using var desk = new SimulatedDesk(reply:(_,_)=>{});
        using var receiver = setup.PhoneOnly ? null : new LocalRole("receiver");
        using var guard = setup.PhoneOnly ? null : new LocalRole("guard");
        await using var host = setup.PhoneOnly ? null : new ProtectedOutput(desk,receiver!,guard!);
        if (host!=null && !await host.Start(setup.FacePad ? KeysAndPad : KeysAndMouse)) return 3;
        using var fresh = setup.PhoneOnly ? new FreshPhones(desk) : null;
        LivePhones? held = null;
        long serial=0;
        int expected=0;
        object output = new();
        using var never = new ManualResetEventSlim();
        void Send(Line line,int value=0,int extra=0)
        {
            lock (output)
            {
                var frame = new Change(run,++serial,Report.Micros(),line,value,extra,host?.Last?.State.Until ?? 0);
                LocalLink.Write(pipe,frame,ct).GetAwaiter().GetResult();
                // Lost return after the device has accepted a press.
                if ((setup.Jam==Device.Pad && line==Line.Pad && (value&(int)Buttons.A)!=0) ||
                    (setup.Jam==Device.Keyboard && line==Line.Q && value==1) ||
                    (setup.Jam==Device.Mouse && line==Line.Right && value==1)) never.Wait(ct);
            }
        }

        desk.AfterEdge = (id,down)=>Send(id switch
        {
            "Q"=>Line.Q, "W"=>Line.W, "Left"=>Line.Left, "Right"=>Line.Right, _=>throw new InvalidDataException()
        },down ? 1 : 0);
        desk.AfterPadWrite = _=>Send(Line.Pad,(int)desk.PadState.Buttons,desk.PadState.RightTrigger);
        desk.AfterMove = (x,y)=>Send(Line.Move,x,y);
        try
        {
            Send(Line.Ready,setup.PhoneOnly ? 1 : 0);
            while (true)
            {
                var next = LocalLink.Read<Command>(pipe,ct);
                while (!next.IsCompleted)
                {
                    if (await Task.WhenAny(next,Task.Delay(15,ct))==next) break;
                    // No timer thread can claim the application loop progressed.
                    Send(Line.Progress,expected);
                }
                var cmd = await next;
                if (cmd.Run!=run || cmd.Number!=++expected) return 4;
                if (cmd.Op==Op.Stop) { Send(Line.Done,expected); return 0; }
                bool ok=false;
                if (fresh!=null) ok=fresh.Process(cmd);
                else if (held==null && cmd.Op is Op.Activate or Op.Hang or Op.Jam)
                {
                    held = new LivePhones(desk);
                    ok = await host!.Submit(Work.Rest) && await host.Submit(Work.Hold);
                    if (ok && cmd.Op==Op.Hang)
                    {
                        // Stall the command loop and every output/ack path,
                        // including any late releases from the r7 monitor.
                        lock (output)
                        {
                            Send(Line.Done,expected);
                            never.Wait(ct);
                        }
                    }
                }
                Send(Line.Done,ok ? expected : -expected);
            }
        }
        finally
        {
            desk.AfterMove=null;
            desk.AfterEdge=null;
            desk.AfterPadWrite=null;
            held?.Dispose();
        }
    }

    // Reconnection deliberately starts with no remembered contacts or
    // gesture history. Each phone arms only its currently available paths
    // on a fresh neutral observation in this output run.
    private sealed class FreshPhones : IDisposable
    {
        private readonly SimulatedDesk desk;
        private readonly GamepadSessionProcessor right;
        private readonly LeftHandSession left;
        private Device leftReady,rightReady;
        private long leftAt,rightAt;
        private uint finger,ls,rs;
        private bool pressed,move;
        internal FreshPhones(SimulatedDesk desk)
        {
            this.desk=desk;
            right = new(s=>desk.Pad(GamepadSource.Right,s));
            left = new(()=>RuntimeSettings.Default,s=>desk.Pad(GamepadSource.Left,s),()=>default,cursor:desk);
            right.UpdatePresence(new(42,Stopwatch.GetTimestamp(),true,Phone.ToString()));
            leftAt=rightAt=Report.Micros();
        }

        private bool Left(byte phase)
        {
            byte[] packet = [2,LeftHandSession.Type,7,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,phase];
            WriteUInt32LittleEndian(packet.AsSpan(10),++ls);
            WriteUInt32LittleEndian(packet.AsSpan(14),finger);
            return left.Receive(packet,Phone,Stopwatch.GetTimestamp());
        }

        private bool Right(bool down) => right.Process(new(42,++rs,
            down ? new(Buttons.B,RightTrigger:107) : default),Phone,Stopwatch.GetTimestamp());

        internal bool Process(Command c)
        {
            long now=Report.Micros();
            bool isLeft=c.Op is Op.IdleLeft or Op.LeftDown or Op.Move;
            ref long at=ref (isLeft ? ref leftAt : ref rightAt);
            if (c.At<=at || c.At>now || now-c.At>=Ticket.Deadline) return false;
            at=c.At;
            leftReady &= c.Available;
            rightReady &= c.Available;
            switch (c.Op)
            {
                case Op.IdleLeft:
                    if (c.Available.HasFlag(Device.Pad) && !Left(pressed ? (byte)4 : (byte)0)) return false;
                    if (move && !desk.Mode.SetMoveKeyboard(default,desk.Mode.KeyboardGeneration)) return false;
                    pressed=move=false;
                    leftReady=c.Available;
                    return true;
                case Op.IdleRight:
                    if (c.Available.HasFlag(Device.Pad) && !Right(false)) return false;
                    rightReady=c.Available;
                    return true;
                case Op.LeftDown when leftReady.HasFlag(Device.Pad) && !pressed:
                    finger++;
                    return pressed=Left(1);
                case Op.RightDown when rightReady.HasFlag(Device.Pad):
                    return Right(true);
                case Op.Move when leftReady.HasFlag(Device.Keyboard):
                    return move=desk.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue),desk.Mode.KeyboardGeneration);
                case Op.Touch when rightReady.HasFlag(Device.Mouse):
                    PhoneTouch(desk);
                    return true;
                default: return false; // No face start on a recovered writer.
            }
        }
        public void Dispose() { right.Stop(); left.Retire(); }
    }
}
