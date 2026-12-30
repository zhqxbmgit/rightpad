using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

// This is a private fault fixture with a fixed vocabulary. No path for HID
// reports, scan codes, saved mappings or arbitrary process IDs.
[Flags] internal enum Device { None=0, Keyboard=1, Mouse=2, Pad=4, All=7 }
internal enum Line { Ready, Done, Progress, Q, W, Left, Right, Pad, Move }
internal enum Op { Activate, Hang, Jam, Stop, IdleRight, IdleLeft, Touch, Move, LeftDown, RightDown,
    JamSilent, LostClick }
internal sealed record OutputStart(Guid Run,bool PhoneOnly,bool FacePad,Device Jam,
    bool Runtime = false, PhoneCheckpoint? Resume = null, BlankIdentity? Desktop = null);
internal sealed record Command(Guid Run,int Number,Op Op,long At,Device Available);
internal sealed record Change(Guid Run,long Serial,long At,Line Line,int Value=0,int Extra=0,long Until=0,
    PhoneCheckpoint? Checkpoint = null)
{
    internal bool FacialPress => Line switch
    {
        Line.Q or Line.Right => Value==1,
        Line.Pad => (Value & (int)Buttons.A)!=0,
        _ => false
    };
}
internal enum OutputLoss { None, Exit, Stalled, Invalid, Planned }

// Survives destruction of the output host, including its desk, phone sessions
// and internal guardian. The failed writer owns only its own contributions.
// A separate contributor is intentionally held to expose blanket resets.
internal sealed class ExternalDevices(Func<long>? clock=null)
{
    private readonly Func<long> readClock=clock ?? Report.Micros;
    private readonly object gate = new();
    private Guid run;
    private Guid trial;
    private readonly HashSet<Guid> runs = [];
    private bool phoneOnly;
    private static readonly Device[] lanes = [Device.Keyboard,Device.Mouse,Device.Pad];
    private readonly long[] confirmedAt = new long[8];
    private long serial, since, last;
    private Device pending, unavailable;
    private readonly Guid[] owner = new Guid[8];
    private XboxGamepadState pad;
    private readonly XboxGamepadState other = new(Buttons.Start,LeftTrigger:19);
    internal bool Q { get; private set; }
    internal bool W { get; private set; }
    internal bool Left { get; private set; }
    internal bool Right { get; private set; }
    internal int Dx { get; private set; }
    internal int Dy { get; private set; }
    internal int Clicks { get; private set; }
    internal int FaceDowns { get; private set; }
    internal long RemovedAt { get; private set; }
    internal Device HeldFaceAtLoss { get; private set; }
    internal bool HeldPhonesAtLoss { get; private set; }
    internal Change? FirstFace { get; private set; }
    internal Change? LastMotion { get; private set; }
    internal XboxGamepadState Pad => GamepadStateMerger.Merge(other,pad);
    internal bool Neutral => !Q && !W && !Left && !Right && Pad == other;
    internal Device Pending { get { lock(gate) return pending; } }
    internal Device Available { get { lock(gate) return Device.All & ~(unavailable|pending); } }

    internal Device AvailableAt(long sample)
    {
        lock (gate)
        {
            Device available=Available;
            foreach (var d in lanes) if (sample<=confirmedAt[(int)d]) available &= ~d;
            return available;
        }
    }

    internal void Start(Guid epoch,bool recovered)
    {
        lock (gate)
        {
            if (epoch==Guid.Empty || run!=Guid.Empty || !runs.Add(epoch)) throw new InvalidOperationException();
            run = epoch;
            phoneOnly=recovered;
            since = readClock();
            last = serial = 0;
        }
    }

    // Record risk in the parent BEFORE a child can enter the trial. The child
    // might disappear between the device write and its very first report.
    internal bool ReserveTrial(Guid epoch)
    {
        lock(gate)
        {
            if (epoch==Guid.Empty || epoch!=run || phoneOnly || trial!=Guid.Empty ||
                (Available & Device.Keyboard)==0) return false;
            trial=owner[(int)Device.Keyboard]=epoch;
            return true;
        }
    }

    // All application and recovery operations share the same last gate.
    // A write delayed past withdrawal cannot become valid on a replacement.
    internal bool Accept(Change c)
    {
        lock (gate)
        {
            long now = readClock();
            if (run==Guid.Empty || c.Run!=run || c.Serial!=serial+1 || c.At<since || c.At<last ||
                c.At>now || now-c.At>=Ticket.Deadline) return false;
            var device = c.Line switch
            {
                Line.Q or Line.W => Device.Keyboard,
                Line.Left or Line.Right or Line.Move => Device.Mouse,
                Line.Pad => Device.Pad,
                _ => Device.None
            };
            if ((device & (unavailable|pending))!=0 || c.At<=confirmedAt[(int)device]) return false;
            // Process boundaries must never give old face evidence a new life.
            if (c.FacialPress && (phoneOnly || c.Until<=now || c.Until-c.At>Ticket.Deadline)) return false;
            if (c.Line is Line.Q or Line.W or Line.Left or Line.Right &&
                (c.Value is not (0 or 1) || c.Extra!=0)) return false;
            bool down = c.Value!=0;
            switch (c.Line)
            {
                case Line.Ready or Line.Done or Line.Progress: break;
                case Line.Q when !phoneOnly:
                    Q=down;
                    if (Q) { FirstFace ??= c; FaceDowns++; }
                    break;
                case Line.W: W=down; break;
                case Line.Left:
                    if (Left && !down) Clicks++;
                    Left=down;
                    break;
                case Line.Right when !phoneOnly: Right=down; break;
                case Line.Pad:
                    var allowed = Buttons.B|Buttons.X|(phoneOnly ? 0 : Buttons.A);
                    if ((c.Value & ~(int)allowed)!=0 || c.Extra is not (0 or 107)) return false;
                    pad = new((Buttons)c.Value,RightTrigger:(byte)c.Extra);
                    break;
                case Line.Move when c.Value is >= -100 and <= 100 && c.Extra is >= -100 and <= 100:
                    Dx+=c.Value; Dy+=c.Extra; LastMotion=c;
                    break;
                default: return false;
            }
            if (device!=Device.None) owner[(int)device] = run;
            serial=c.Serial;
            last=c.At;
            return true;
        }
    }

    // Simulated device unavailability, including an ambiguous write for
    // which the process disappeared before receiving a completion.
    internal void SetUnavailable(Device device)
    {
        lock (gate)
        {
            Device returned=unavailable & ~device;
            unavailable=device;
            // An availability notification can only remove the stranded
            // contribution. It must not activate contacts or replay a write.
            foreach (var d in lanes)
                if ((returned & pending & d)!=0) Retry(owner[(int)d]);
        }
    }

    internal void Withdraw(Guid epoch)
    {
        lock (gate)
        {
            if (epoch==Guid.Empty || epoch!=run) return;
            run=Guid.Empty;
            HeldFaceAtLoss=(Q ? Device.Keyboard : 0)|(Right ? Device.Mouse : 0)|
                (pad.Buttons.HasFlag(Buttons.A) ? Device.Pad : 0);
            HeldPhonesAtLoss=W && Left && pad.Buttons.HasFlag(Buttons.B|Buttons.X) && pad.RightTrigger==107;
            RemovedAt=0;
            foreach (var d in lanes)
                if (owner[(int)d]==epoch) pending |= d;
            Retry(epoch);
        }
    }

    internal bool Retry(Guid epoch)
    {
        lock (gate)
        {
            if (epoch==Guid.Empty || epoch==run) return false;
            bool removed=false;
            foreach (var d in lanes)
            {
                if ((pending&d)==0 || owner[(int)d]!=epoch || (unavailable&d)!=0) continue;
                // Availability, process exit and recovered pointer control
                // are not proof of a missing letter UP. Keep this trial fenced.
                if (d==Device.Keyboard && trial==epoch) continue;
                if (d==Device.Keyboard) Q=W=false;
                if (d==Device.Mouse) Left=Right=false;
                if (d==Device.Pad) pad=default;
                owner[(int)d]=Guid.Empty;
                confirmedAt[(int)d]=readClock();
                pending &= ~d;
                removed=true;
            }
            if (removed && pending==Device.None) RemovedAt=readClock();
            return removed;
        }
    }
}
