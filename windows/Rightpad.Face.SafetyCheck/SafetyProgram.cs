using System.Net;
using Rightpad.Receiver;
using static System.Buffers.Binary.BinaryPrimitives;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static class SafetyProgram
{
    [STAThread]
    private static int Main(string[] args)
    {
        try { return Program.RunSafety(args); }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }
}

internal static partial class Program
{
    internal static int RunSafety(string[] args)
    {
        // A staged guard drill is restricted to its one memory-only entry.
        if (new DirectoryInfo(AppContext.BaseDirectory).Name.Equals("candidate",StringComparison.OrdinalIgnoreCase))
            return TrialReceiver(args).GetAwaiter().GetResult();
        if (args is ["--trial-receiver",..]) return 2;
        if (args is ["--desktop-check",var task]) return DesktopCheck(task);
        if (args is ["--protection-role","output",var endpoint,var owner])
            return OutputWorker(Guid.ParseExact(endpoint,"N"),int.Parse(owner)).GetAwaiter().GetResult();
        if (args is ["--protection-role", var role, var channel, var supervisor])
            return ProtectionProcess.Run(role, Guid.ParseExact(channel,"N"), int.Parse(supervisor)).GetAwaiter().GetResult();
        if (args is ["--safety-peer", var name, var id, var parent, var scenario])
            return SafetyPeer(name,Guid.ParseExact(id,"N"),int.Parse(parent),scenario).GetAwaiter().GetResult();
        int previous = Main(args);
        if (previous != 0 || args is not ["--check", _]) return previous;
        int initial = checks;
        ModeHold();
        LostMode();
        TrialRestrictions();
        ActionPath();
        ReleaseFailures();
        Pressure();
        GuardedPipe().GetAwaiter().GetResult();
        Console.WriteLine($"PASS safety {checks-initial}, combined {checks}");
        int safety = checks;
        ProtectionChecks().GetAwaiter().GetResult();
        Console.WriteLine($"PASS independent protection {checks-safety}, combined {checks}");
        int protection = checks;
        OutputRecoveryChecks().GetAwaiter().GetResult();
        Console.WriteLine($"PASS output recovery {checks-protection}, combined {checks}");
        int earlier = checks;
        RuntimeChecks(args[1]).GetAwaiter().GetResult();
        Console.WriteLine($"PASS receiver runtime {checks-earlier}, combined {checks}");
        return 0;
    }

    private static readonly IPAddress Phone = IPAddress.Loopback;
    private static readonly ModeGeometry Geometry = new(1, 1080, 2200, 3, new(85,450,230,220), 0,0,1080,2200);
    private static readonly ModeBinding LeftMouse = new(ModeBindingKind.Mouse, "left");
    private static readonly Routes BlankTap = new(Key("J", mode:Tap), null, 30);
    private static Routes Single(Route key) => new(key, null, 30);
    private static readonly TrialTarget Blank = new(11, 42, 971, true, true, true, true);
    private const long TenSeconds = 10_000_000;

    private static byte[] ModeBytes(ModeContact c)
    {
        var g = c.Geometry;
        byte[] bytes = new byte[g == null ? 32 : 96];
        bytes[0] = 2;
        bytes[1] = g == null ? ModeProtocol.Type : ModeGestureProtocol.Type;
        WriteUInt64LittleEndian(bytes.AsSpan(2), c.Run);
        WriteUInt64LittleEndian(bytes.AsSpan(10), c.Generation);
        WriteUInt32LittleEndian(bytes.AsSpan(18), c.Sequence);
        WriteUInt32LittleEndian(bytes.AsSpan(22), c.Contact);
        bytes[26] = (byte)c.Phase;
        if (g != null)
        {
            bytes[27] = 2;
            bytes[28] = c.Selection;
            WriteUInt64LittleEndian(bytes.AsSpan(32), c.Revision);
            WriteUInt64LittleEndian(bytes.AsSpan(40), g.Identity);
            WriteInt32LittleEndian(bytes.AsSpan(48), g.Width);
            WriteInt32LittleEndian(bytes.AsSpan(52), g.Height);
            WriteSingleLittleEndian(bytes.AsSpan(56), g.Density);
            WriteInt32LittleEndian(bytes.AsSpan(60), g.Mode.X);
            WriteInt32LittleEndian(bytes.AsSpan(64), g.Mode.Y);
            WriteInt32LittleEndian(bytes.AsSpan(68), g.Mode.Width);
            WriteInt32LittleEndian(bytes.AsSpan(72), g.Mode.Height);
            WriteInt32LittleEndian(bytes.AsSpan(80), g.Left);
            WriteInt32LittleEndian(bytes.AsSpan(84), g.Top);
            WriteInt32LittleEndian(bytes.AsSpan(88), g.Right);
            WriteInt32LittleEndian(bytes.AsSpan(92), g.Bottom);
        }
        return bytes;
    }

    // Two real phone session processors, both using only local values. The
    // right Mode contact enters the ordinary decoder. No bound or open socket.
    private sealed class Bench : IDisposable
    {
        internal long Now = 5_000_000;
        internal long Ticks => GuardedFace.PhoneTicks(Now);
        internal readonly SimulatedDesk Desk;
        internal readonly GuardedFace Face;
        internal readonly Guid Id = Guid.NewGuid();
        internal readonly Routes Routes;
        internal ModeSession Mode => Desk.Mode;
        internal ModeContact Contact;
        internal TrialTarget Target = Blank;
        internal bool ThrowTarget;
        internal int Replies;
        private readonly GamepadSessionProcessor right;
        private readonly LeftHandSession left;
        private uint rightSerial, leftSerial;
        private long sequence;
        private readonly PacketStatistics order = new();
        internal Held L, R;
        internal int Revision = 1;

        internal Bench(Routes routes, ModeBinding? mode = null, bool trial = false, bool v1 = false)
        {
            Routes = routes;
            var settings = RuntimeSettings.Default with { ModeControl = mode ?? new() };
            Desk = new(settings, () => Ticks, (_,_) => Replies++);
            right = new(state => Desk.Pad(GamepadSource.Right,state), timestamp:() => Ticks);
            left = new(() => settings, state => Desk.Pad(GamepadSource.Left,state), () => default, cursor:Desk);
            var presence = new SenderPresence(42, Ticks, true, Phone.ToString());
            right.UpdatePresence(presence);
            Mode.UpdatePresence(presence);
            Contact = new(42, Mode.Generation, 0, 0, ModeContactPhase.Idle,
                v1 ? 0UL : 1UL, Geometry:v1 ? null : Geometry);
            Send(Contact);
            FirstTap? first = trial ? new(routes,settings,Blank,() => ThrowTarget ? throw new IOException() : Target) : null;
            Face = new(Desk, Id, routes, first, () => Now);
            Check(Face.Receive(new(Id,++sequence,new(1,Revision,Now,0,0,Routes,default,default,true))), "local start");
        }

        internal void Phones(bool begin = false)
        {
            byte[] bytes = [2, LeftHandSession.Type, 7,0,0,0,0,0,0,0, 0,0,0,0, 1,0,0,0, begin ? (byte)1 : (byte)2];
            WriteUInt32LittleEndian(bytes.AsSpan(10), ++leftSerial);
            Check(left.Receive(bytes, Phone, Ticks) &&
                right.Process(new(42,++rightSerial,new(Buttons.B)), Phone,Ticks), "active phone pair");
        }

        internal void FinishPhones()
        {
            byte[] up = [2, LeftHandSession.Type, 7,0,0,0,0,0,0,0, 0,0,0,0, 1,0,0,0, 4];
            WriteUInt32LittleEndian(up.AsSpan(10), ++leftSerial);
            Check(left.Receive(up, Phone,Ticks) && right.Process(new(42,++rightSerial,default),Phone,Ticks), "phone UPs");
            // A new Samsung press and another B action must be operable after a fault.
            up[14] = 2;
            up[18] = 1;
            WriteUInt32LittleEndian(up.AsSpan(10), ++leftSerial);
            Check(left.Receive(up, Phone,Ticks) &&
                right.Process(new(42,++rightSerial,new(Buttons.Y)),Phone,Ticks) &&
                Desk.PadState.Buttons == (Buttons.X|Buttons.Y), "phones independently reacquire");
            right.Stop();
            left.Retire();
        }

        internal void Send(ModeContact c, IPAddress? from = null)
        {
            var bytes = ModeBytes(c);
            bool ok = c.Geometry == null ? ModeProtocol.TryDecode(bytes, out var valid) :
                ModeGestureProtocol.TryDecode(bytes, out valid);
            if (!ok || valid != c) throw new InvalidDataException("Mode frame");
            Mode.Process(valid, from ?? Phone, Ticks);
        }

        internal void Down()
        {
            Contact = Contact with { Sequence = Contact.Sequence+1, Contact = Contact.Contact+1, Phase=ModeContactPhase.Down, Selection=0 };
            Send(Contact);
        }
        internal void Up(byte selection = 0)
        {
            Contact = Contact with { Sequence = Contact.Sequence+1, Phase=ModeContactPhase.Up, Selection=selection };
            Send(Contact);
        }

        internal void Aim(TouchEventType type, uint sequence)
        {
            var bytes = new byte[ModeAimPacket.HeaderSize+36];
            bytes[0] = 2; bytes[1] = ModeAimPacket.Type;
            WriteUInt64LittleEndian(bytes.AsSpan(2),Contact.Generation);
            WriteUInt32LittleEndian(bytes.AsSpan(10),type == TouchEventType.Up ? 2u : 1u);
            WriteUInt32LittleEndian(bytes.AsSpan(14),1);
            WriteUInt64LittleEndian(bytes.AsSpan(18), 1);
            WriteUInt64LittleEndian(bytes.AsSpan(26), 1);
            var touch = bytes.AsSpan(ModeAimPacket.HeaderSize);
            touch[0] = 2; touch[1] = (byte)type;
            WriteUInt64LittleEndian(touch[2..],42);
            WriteUInt16LittleEndian(touch[10..],1);
            WriteUInt32LittleEndian(touch[12..],7);
            WriteUInt32LittleEndian(touch[16..],sequence);
            WriteUInt64LittleEndian(touch[20..],sequence*1_000_000UL);
            WriteSingleLittleEndian(touch[28..],140+sequence%10);
            WriteSingleLittleEndian(touch[32..],515);
            if (!ModeAimPacket.TryDecode(bytes, out var packet)) throw new InvalidDataException("aim frame");
            Mode.ProcessAim(packet!,Phone,Ticks,order);
        }

        internal Packet Next() => new(Id,++sequence, new(1,Revision,Now,Now,Now+Ticket.Deadline,Routes,L,R,true));
        internal bool Frame(int advance = 16_000)
        {
            Now += advance;
            return Face.Receive(Next());
        }
        internal void Press(bool both = false)
        {
            Check(Frame(), "fresh empty report");
            Now += 16_000;
            L = new(1,Now);
            if (both) R = new(2,Now);
            Check(Frame(0),"face output");
        }

        internal void Advance(long duration, bool phones = false)
        {
            long end = Now + duration;
            while (Now < end)
            {
                Now = Math.Min(Now + 50_000, end);
                Send(Contact);
                if (phones) Phones();
                Face.Check();
                if (Face.Reason == FaceStopReason.None && !Frame(0)) throw new InvalidDataException("renew");
            }
        }
        public void Dispose() { Face.Dispose(); left.Retire(); right.Stop(); Desk.Dispose(); }
    }
}
