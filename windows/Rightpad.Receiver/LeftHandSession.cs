using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;

namespace Rightpad.Receiver;

// Owned by the UDP receive loop. Runtime disposal joins that loop before disposal.
internal sealed class LeftHandSession(Func<RuntimeSettings> settings, Func<XboxGamepadState, bool> submit,
    Func<(long X, long Y)> submittedDisplacement, IModeMenuCursor? cursor = null, Action<string>? log = null,
    ModeSession? menus = null)
{
    public const byte Type = 11;
    private enum Phase : byte { Idle, Down, Held, End, Up }
    private enum ContactOwner { None, Face, Move, Ring, Custom, DoubleTap, ClimbJump }
    private readonly LeftMove move = new(cursor ?? new WindowsModeMenuCursor(), submittedDisplacement, submit, menus, log);
    public LeftMoveView? MoveView => move.View;
    private readonly HashSet<ulong> retired = [];
    private ulong? run;
    private IPAddress? address;
    private uint sequence, contact;
    private ContactOwner owner;
    private bool contactKnown;
    private long lastSeen;
#if FACE_OUTPUT_CHECK
    private PhoneCheckpoint? resume;
    private bool needIdle;
    internal ulong? Sender => run;
    internal uint? LastSerial => run.HasValue ? sequence : null;
    internal void ResumePhones(PhoneCheckpoint checkpoint) => resume = checkpoint;
#endif
    public bool Connected => Volatile.Read(ref address) != null;
    private long LeaseDeadline => lastSeen + (long)(Stopwatch.Frequency *
        (owner != ContactOwner.None ? GamepadSessionProcessor.Lease : UdpReceiver.PresenceTimeout).TotalSeconds);
    public long? Deadline => address == null ? null : Math.Min(LeaseDeadline, move.NextSample ?? long.MaxValue);

    public bool Receive(ReadOnlySpan<byte> bytes, IPAddress source, long now)
    {
        if (bytes.Length != 19 || bytes[0] != 2 || bytes[1] != Type || bytes[18] > (byte)Phase.Up) return false;
        var phase = (Phase)bytes[18];
        ulong incoming = BinaryPrimitives.ReadUInt64LittleEndian(bytes[2..]);
        uint serial = BinaryPrimitives.ReadUInt32LittleEndian(bytes[10..]);
        uint finger = BinaryPrimitives.ReadUInt32LittleEndian(bytes[14..]);
        if (retired.Contains(incoming))
        {
            if (phase == Phase.Down) log?.Invoke($"left_down_retired: run={incoming:X16} contact={finger}");
            return true;
        }
        if (incoming != run)
        {
#if FACE_OUTPUT_CHECK
            if (resume != null)
            {
                if (incoming == resume.Left && resume.LeftSerial is uint floor &&
                    unchecked((int)(serial - floor)) <= 0) return true;
                needIdle = true;
            }
#endif
            if (phase == Phase.End) { retired.Add(incoming); return true; }
            if (phase is Phase.Held or Phase.Up) return true;
            Retire();
            run = incoming;
        }
        else if ((address != null && !source.Equals(address)) || unchecked((int)(serial - sequence)) <= 0)
            return true;

        int contactDelta = unchecked((int)(finger - contact));
        if (contactKnown && phase != Phase.End && (contactDelta < 0 || phase == Phase.Down && contactDelta == 0))
            return true;
        sequence = serial;
        Volatile.Write(ref address, source);
        lastSeen = now;
#if FACE_OUTPUT_CHECK
        if (needIdle)
        {
            // LeftHandSender emits IDLE after UP and periodically when idle.
            // Consume late DOWN/HELD without ever opening a MOVE or a tap.
            if (phase == Phase.End) { Retire(); return true; }
            contact = finger;
            contactKnown = true;
            if (phase is Phase.Idle or Phase.Up) needIdle = false;
            return true;
        }
#endif
        var current = settings();
        if (move.RequiresRelease(current)) Release();
        switch (phase)
        {
            case Phase.Idle:
                if (owner != ContactOwner.None || finger != contact) Release();
                break;
            case Phase.Up:
                if (finger != contact) Release();
                else FinishContact(now);
                break;
            case Phase.Down:
                var purpose = current.LeftPurpose;
                if (owner != ContactOwner.None) Release();
                else if (contactKnown && contactDelta > 1) menus?.CancelLeftRing();
                owner = AdmitDown(current, now);
                log?.Invoke($"left_down: run={incoming:X16} contact={finger} purpose={purpose} admitted={owner != ContactOwner.None} anchor={move.View?.Placement.CenterX},{move.View?.Placement.CenterY}");
                break;
            case Phase.Held:
                if (finger != contact) Release();
                break;
            case Phase.End: Retire(); return true;
        }
        contact = finger;
        contactKnown = true;
        return true;
    }

    public void CheckTimeout(long now)
    {
        if (address == null) return;
        if (now >= LeaseDeadline)
        {
            Release();
            if (Stopwatch.GetElapsedTime(lastSeen, now) >= UdpReceiver.PresenceTimeout)
            {
                menus?.LeftDisconnected();
                Volatile.Write(ref address, null); // Keep serial watermark across silence.
            }
        }
        else if (move.RequiresRelease(settings())) Release();
        else if (move.NextSample is long next && now >= next && !move.Sample(now)) Release();
    }

    private ContactOwner AdmitDown(RuntimeSettings current, long now)
    {
        var purpose = current.LeftPurpose;
        // While the left Ring is open, its confirmation owns this entire contact.
        if (menus?.ConfirmLeftRing(purpose) == true) return ContactOwner.Ring;
        if (menus?.BeginClimbJump(now) == true) return ContactOwner.ClimbJump;
        if (purpose == LeftPurpose.MOVE)
        {
            if (move.Begin(now, current.LeftMoveOutput, current.LeftMoveSource, current.LeftMoveAppearance))
            {
                menus?.BeginLeftTap(purpose, now);
                return ContactOwner.Move;
            }
        }
        else if (purpose == LeftPurpose.Custom)
        {
            if (menus != null && menus.BeginLeftButton(now, out bool consumed))
                return consumed ? ContactOwner.DoubleTap : ContactOwner.Custom;
        }
        else if (RuntimeSettings.IsFaceButton((XboxGamepadButtons)purpose))
        {
            if (menus?.BeginLeftTap(purpose, now) == true) return ContactOwner.DoubleTap;
            if (submit(new((XboxGamepadButtons)purpose))) return ContactOwner.Face;
        }
        menus?.CancelLeftRing();
        return ContactOwner.None;
    }

    private void FinishContact(long now)
    {
        var finished = owner;
        owner = ContactOwner.None;
        switch (finished)
        {
            case ContactOwner.ClimbJump:
                menus?.EndClimbJump();
                break;
            case ContactOwner.Face:
                bool released = submit(default);
                menus?.FinishLeftTap(now, released);
                break;
            case ContactOwner.Custom:
                if (menus != null) menus.FinishLeftTap(now, menus.LeftButtonUp());
                break;
            case ContactOwner.Move when move.View != null:
                bool stayedNeutral = move.Finish(now);
                menus?.FinishLeftTap(now, stayedNeutral);
                break;
            case ContactOwner.Ring:
                menus?.LeftRingUp();
                break;
        }
    }

    internal void ReleaseForClimb() => Release();

    private void Release()
    {
        menus?.CancelLeftRing();
        if (owner == ContactOwner.ClimbJump) menus?.EndClimbJump();
        else if (move.Active) move.Clear();
        else if (owner == ContactOwner.Face) submit(default);
        else if (owner == ContactOwner.Custom) menus?.LeftButtonUp();
        owner = ContactOwner.None;
    }

    public void Retire()
    {
        Release();
        if (run.HasValue)
        {
            menus?.LeftDisconnected();
            retired.Add(run.Value);
        }
        run = null;
        contact = 0;
        contactKnown = false;
        Volatile.Write(ref address, null);
    }
}
