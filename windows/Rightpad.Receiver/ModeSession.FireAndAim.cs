using System.Buffers.Binary;
using System.Net;

namespace Rightpad.Receiver;

// The payload is an ordinary raw Touch frame. The outer identity keeps it out of Gesture
// and ties both the button edges and the coordinates to one synchronized Mode contact.
internal sealed record ModeAimPacket(ulong Generation, uint Transition, uint Contact, ulong Revision,
    ulong Geometry, TouchPacket Touch)
{
    internal const byte Type = 12;
    internal const int HeaderSize = 34;

    internal static bool TryDecode(ReadOnlySpan<byte> bytes, out ModeAimPacket? packet)
    {
        packet = null;
        if (bytes.Length < HeaderSize || bytes.Length > 65507 || bytes[0] != 2 || bytes[1] != Type ||
            !PacketDecoder.TryDecode(bytes[HeaderSize..], out var touch, out _) ||
            touch is null || touch.Header.EventType == TouchEventType.Heartbeat) return false;
        var value = new ModeAimPacket(BinaryPrimitives.ReadUInt64LittleEndian(bytes[2..]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[10..]), BinaryPrimitives.ReadUInt32LittleEndian(bytes[14..]),
            BinaryPrimitives.ReadUInt64LittleEndian(bytes[18..]), BinaryPrimitives.ReadUInt64LittleEndian(bytes[26..]), touch);
        if (value.Generation == 0 || value.Transition == 0 || value.Contact == 0 || value.Revision == 0 || value.Geometry == 0)
            return false;
        packet = value;
        return true;
    }
}

internal sealed partial class ModeSession
{
    private static readonly ModeKey aimButton = ModeKeys.All.Single(k => k.Kind == ModeBindingKind.Mouse && k.Mouse == ModeMouseButton.Left);
    private PacketHeader? lastAimEdge;
    private bool aimOwnsMotion;
    private bool FnAimContact => touching && fnModePress && UsesRawMode;
    internal Action? BeginAim { get; set; }
    internal Action<TouchPacket,long>? AimMovement { get; set; }
    internal Action? AbortAimMotion { get; set; }

    internal bool ProcessAim(ModeAimPacket packet, IPAddress source, long now, PacketStatistics order)
    {
        lock (gate)
        {
            TickLocked(now);
            var touch = packet.Touch;
            var header = touch.Header;
            if (stopped || !armed || error != null || !UsesRawMode ||
                !presence.IsConnectedSender(header.SenderRunId, source) ||
                !extended || packet.Generation != generation || packet.Revision != revision || geometry?.Identity != packet.Geometry) return false;
            if (header.EventType == TouchEventType.Move)
            {
                if (!touching || packet.Contact != contact || packet.Transition != ack ||
                    header.SessionId != lastAimEdge?.SessionId || !order.Observe(header).Accepted) return false;
                seen = geometryAt = now;
#if FACE_OUTPUT_CHECK
                faceStop?.Observe(seen, touching);
#endif
                if (climbing && TryExitClimb(touch)) return true;
                if (aimOwnsMotion) AimMovement?.Invoke(touch, now);
                if (error != null) { Reset(ResetReason.AimOutputError); Reply(now, true); return false; }
                return true;
            }
            // Retries and stationary-hold refreshes renew the lease without consuming raw input again.
            if (packet.Transition == ack && packet.Contact == contact && header == lastAimEdge)
            {
                seen = geometryAt = now;
                Reply(now, false);
                return false;
            }
            if (packet.Transition != ack + 1) { Reply(now, true); return false; }
            if (header.EventType == TouchEventType.Down)
            {
                if (touching || held || packet.Contact != contact + 1) return false;
                if (ActivePurpose == ModePurpose.Climb && !fnActive && DrivingOrPending)
                {
                    Reset(ResetReason.DrivingAimConflict);
                    Reply(now, true);
                    return false;
                }
                var p = touch.Samples[0];
                var r = geometry!.Mode;
                if ((leftMenu.Open || menu.Open) && !climbMode || p.X < r.X || p.X >= r.X+r.Width || p.Y < r.Y || p.Y >= r.Y+r.Height ||
                    !order.Observe(header).Accepted)
                {
                    Reset(ResetReason.AimDownFenced);
                    Reply(now, true);
                    return false;
                }
                // The phone keeps its saved wire format. FN can therefore act on the very
                // next DOWN, including an aim frame, without waiting for a config round-trip.
                closeContact = leftMenu.Open || menu.Open;
                fnModePress = !closeContact && fnActive;
                aimOwnsMotion = !closeContact && !fnModePress && ActivePurpose == ModePurpose.FireAndAim;
                if (menu.Open) CloseMenu();
                else if (fnModePress) SetHeld(true, fnShoulder);
                else if (!closeContact)
                {
                    BeginAim?.Invoke();
                    if (ActivePurpose == ModePurpose.Climb) BeginClimb(p);
                    else SetHeld(true, aimButton);
                }
                contact = packet.Contact;
                touching = true;
            }
            else
            {
                if (!touching || packet.Contact != contact || header.SessionId != lastAimEdge?.SessionId) return false;
                if (!order.Observe(header).Accepted) { Reset(ResetReason.AimUpSuperseded); Reply(now, true); return false; }
                touching = false;
                if (climbing)
                {
                    if (TryExitClimb(touch)) return true;
                    EndClimb();
                }
                else if (!closeContact && (!fnModePress || now >= releaseAt)) SetHeld(false);
                closeContact = false;
                if (generation != packet.Generation) return true;
            }
            if (error != null)
            {
                Reset(climbMode ? ResetReason.ClimbOutputError : ResetReason.AimOutputError);
                Reply(now, true);
                return false;
            }
            if (aimOwnsMotion) AimMovement?.Invoke(touch, now);
            lastAimEdge = header;
            ack = packet.Transition;
            seen = geometryAt = now;
            if (!fnModePress) freshTouch = true;
            Reply(now, true);
            return true;
        }
    }
}
