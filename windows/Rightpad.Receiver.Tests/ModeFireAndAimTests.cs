using System.Buffers.Binary;
using System.Net;

namespace Rightpad.Receiver.Tests;

internal static partial class ModeGestureTests
{
    private static byte[] Aim(ulong generation, uint transition, uint contact, uint session, uint sequence,
        TouchEventType type, params TouchSample[] samples)
    {
        var raw = PacketDecoderTests.Encode(type, session, sequence, samples);
        BinaryPrimitives.WriteUInt64LittleEndian(raw.AsSpan(2), 7);
        var bytes = new byte[34 + raw.Length];
        bytes[0] = 2;
        bytes[1] = 12;
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(2), generation);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(10), transition);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(14), contact);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(18), 1);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(26), G().Identity);
        raw.CopyTo(bytes, 34);
        return bytes;
    }

    private static void FnAimOwnership()
    {
        using var h = new Harness(new() { Purpose = ModePurpose.FireAndAim });
        h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
        var order = new PacketStatistics();
        var routed = new List<TouchEventType>();
        h.Session.AimMovement = (touch, _) => routed.Add(touch.Header.EventType);
        bool Send(uint transition, uint contact, uint serial, TouchEventType type)
        {
            var bytes = Aim(h.Gen, transition, contact, contact, serial, type, new TouchSample(serial * 1_000_000UL, 850, 800));
            Check(ModeAimPacket.TryDecode(bytes,out var aim), "valid physical aim frame");
            return h.Session.ProcessAim(aim!,IPAddress.Loopback,h.Now,order);
        }
        Check(Send(1,1,1,TouchEventType.Down), "ordinary shot begins");
        var purpose = h.Store.Current.LeftPurpose;
        h.Session.BeginLeftTap(purpose,h.Now); h.Session.FinishLeftTap(h.Now,true);
        Check(h.Session.BeginLeftTap(purpose,h.Now) && h.Session.FnActive, "entered FN during the shot");
        Check(Send(1,1,2,TouchEventType.Move) && Send(2,1,3,TouchEventType.Up), "the original shot finishes normally");
        Check(h.Mouse.Calls.SequenceEqual(new[] { (ModeMouseButton.Left,true),(ModeMouseButton.Left,false) }) &&
            routed.SequenceEqual(new[] { TouchEventType.Down,TouchEventType.Move,TouchEventType.Up }), "shot retained its original owner");
        Check(Send(3,2,4,TouchEventType.Down) && Send(3,2,5,TouchEventType.Move), "next M uses FN");
        h.Session.CancelTouch();
        Check(h.Pad.SequenceEqual(new[] { new XboxGamepadState(XboxGamepadButtons.LeftShoulder),default }) && h.Session.FnActive,
            "a raw cancellation releases LB without changing layers");
        Check(!Send(3,2,4,TouchEventType.Down) && !Send(4,2,6,TouchEventType.Up) && routed.Count == 3 && h.Mouse.Calls.Count == 2,
            "stale aim frames do not replay or generate mouse input");
    }

    private static void FireAndAimRoute()
    {
        using var h = new Harness(new ModeBinding(ModeBindingKind.Keyboard, "A", ModePressBehavior.Toggle) { Purpose = ModePurpose.FireAndAim });
        h.Store.Publish(h.Store.Current with { SensitivityX = 2, SensitivityY = 3 });
        var motion = new TouchSessionProcessor((_,_) => { });
        int clicks = 0, drags = 0;
        var gesture = new GestureProcessor(() => clicks++, () => drags++, () => { });
        using var receiver = new UdpReceiver(new(IPAddress.Loopback, 0), TextWriter.Null, motion: motion,
            gesture: gesture, settings: h.Store, mode: h.Session, controlSend: (_,_) => { });
        var remote = new IPEndPoint(IPAddress.Loopback, 1234);
        void Send(byte[] bytes) => receiver.ProcessDatagram(bytes, remote, h.Now);
        Send(PresenceTests.Heartbeat(7));
        h.Arm();
        // Ordinary drag starts outside M and crosses it. A subsequent ordinary tap arms double-tap.
        void Pad(TouchEventType type, uint sequence, float x)
        {
            var raw = PacketDecoderTests.Encode(type, 1, sequence, new TouchSample(sequence * 1_000_000UL, x, 800));
            BinaryPrimitives.WriteUInt64LittleEndian(raw.AsSpan(2), 7);
            Send(raw);
        }
        Pad(TouchEventType.Down, 0, 550); Pad(TouchEventType.Move, 1, 650); Pad(TouchEventType.Up, 2, 650);
        Pad(TouchEventType.Down, 3, 550); Pad(TouchEventType.Up, 4, 550);
        Check(h.Mouse.Calls.Count == 0 && clicks == 1 && gesture.DoubleTapArmed, "ordinary pad admission");

        var down = Aim(h.Gen, 1, 1, 2, 5, TouchEventType.Down, new TouchSample(5_000_000, 850, 800));
        var move = Aim(h.Gen, 1, 1, 2, 6, TouchEventType.Move, new(6_000_000, 860, 790), new(7_000_000, 870, 795));
        var up = Aim(h.Gen, 2, 1, 2, 7, TouchEventType.Up, new TouchSample(8_000_000, 905, 789));
        Send(up); Send(down); Send(down);
        long dx = motion.TotalDx, dy = motion.TotalDy, count = motion.ProcessedMotionSamples;
        Check(h.Session.Held && !gesture.DoubleTapArmed && h.Mouse.Calls.SequenceEqual(new[] { (ModeMouseButton.Left,true) }),
            "DOWN presses immediately and disarms the ordinary double tap");
        Send(Aim(h.Gen, 1, 1, 9, 90, TouchEventType.Move, new TouchSample(1, 300, 50)));
        Send(move); Send(move);
        h.Advance(500); Send(down); h.Advance(500);
        Check(h.Session.Held, "stationary refresh preserves the shot");
        Send(up); Send(up); Send(down);
        Check(!h.Session.Held && h.Mouse.Calls.Count == 2 && h.Mouse.Calls.Last() == (ModeMouseButton.Left,false) &&
            h.Keyboard.Calls.Count == 0 && h.Confirmations == 0 && clicks == 1 && drags == 0, "one release with no gesture or other binding");
        Check((motion.TotalDx-dx,motion.TotalDy-dy,motion.ProcessedMotionSamples-count) == (110,-33,3),
            "both historical movements and the final displacement use the committed X/Y sensitivity exactly once");

        Send(Aim(h.Gen, 3, 2, 3, 8, TouchEventType.Down, new TouchSample(9_000_000, 850, 800)));
        Send(Aim(h.Gen, 4, 2, 3, 9, TouchEventType.Up, new TouchSample(10_000_000, 850, 800)));
        Check(h.Mouse.Calls.Count == 4 && !h.Session.Held && !gesture.DoubleTapArmed, "next point shot needs no dwell or double tap");
        Pad(TouchEventType.Down, 10, 500); Pad(TouchEventType.Up, 11, 500);
        Check(clicks == 2 && drags == 0 && h.Mouse.Calls.Count == 4, "next ordinary tap is one normal click");

        Send(Aim(h.Gen, 5, 3, 4, 12, TouchEventType.Down, new TouchSample(12_000_000, 850, 800)));
        Pad(TouchEventType.Down, 13, 500);
        Send(Aim(h.Gen, 6, 3, 4, 14, TouchEventType.Up, new TouchSample(14_000_000, 905, 789)));
        Pad(TouchEventType.Up, 15, 500);
        Check(!h.Session.Held && h.Session.Generation != h.Gen && clicks == 3 && h.Mouse.Calls.Count == 6,
            "fresh ordinary DOWN recovers a lost aim UP and fences its late retry");
        h.Arm();
        Send(Aim(h.Gen, 1, 1, 5, 16, TouchEventType.Down, new TouchSample(16_000_000, 850, 800)));
        for (uint i=1; i<=6; i++)
        {
            h.Advance(400);
            Send(Aim(h.Gen, 1, 1, 5, 16+i, TouchEventType.Move, new TouchSample(16_000_000+i*400_000_000UL, 850+i, 800)));
            Check(h.Session.Held && receiver.Presence.LastSeenAtTicks == h.Now && receiver.LastTouchDatagramAtTicks == h.Now,
                "live aiming samples sustain both established presence and the shot when periodic refresh packets are lost");
        }
        h.Advance(601);
        Check(!h.Session.Held, "complete input loss expires the held mouse button");
    }

    private static void FireAndAimFences()
    {
        foreach (string fence in new[] { "cancel", "layout", "purpose", "disconnect", "run", "lease", "stop" })
        {
            using var h = new Harness(Config() with { Purpose = ModePurpose.FireAndAim });
            var order = new PacketStatistics();
            int movements = 0, resets = 0;
            h.Session.AimMovement = (_,_) => movements++;
            h.Session.AbortAimMotion = () => resets++;
            var bytes = Aim(h.Gen, 1, 1, 4, 10, TouchEventType.Down, new TouchSample(1, 600, 772));
            Check(ModeAimPacket.TryDecode(bytes, out var p) && p != null, "type12 decodes");
            var packet = p!;
            void Deliver(ModeAimPacket value) => h.Session.ProcessAim(value, IPAddress.Loopback, h.Now, order);
            Check(!PacketDecoder.TryDecode(bytes,out _,out _) && !ModeGestureProtocol.TryDecode(bytes,out _) &&
                !ModeAimPacket.TryDecode(bytes.AsSpan(0,bytes.Length-1),out _) && !ModeAimPacket.TryDecode([..bytes,0],out _),
                "new frame is distinct and length checked");
            byte[] heartbeat = [..bytes[..34], ..PresenceTests.Heartbeat(7)];
            Check(!ModeAimPacket.TryDecode(heartbeat,out _), "heartbeat cannot become a shot");
            h.Down(); h.Up(1);
            h.Session.ProcessAim(packet, IPAddress.Parse("127.0.0.2"), h.Now, order);
            Deliver(packet with { Revision = 2 }); Deliver(packet with { Geometry = 2 }); Deliver(packet with { Generation = h.Gen+1 });
            Check(!h.Session.Held && order.LastSequence == null, "old Mode types and unsynchronized input cannot fire");
            h.MouseMerge.Set(MouseButtonSource.Left, ModeMouseButton.Left, true);
            Deliver(packet);
            Check(h.Session.Held && movements == 1, "top left corner admits");
            switch (fence)
            {
                case "cancel": h.Packet(new(7,h.Gen,8,1,ModeContactPhase.Cancel,1,0,G())); break;
                case "layout": h.Packet(new(7,h.Gen,0,0,ModeContactPhase.Idle,1,0,G(2))); break;
                case "purpose": h.Save(Config()); break;
                case "disconnect": h.Session.UpdatePresence(new(7,h.Now,false,"127.0.0.1")); break;
                case "run": h.Session.UpdatePresence(new(8,h.Now,true,"127.0.0.1")); break;
                case "lease": h.Advance(600); break;
                case "stop": h.Session.Dispose(); break;
            }
            Deliver(packet);
            Check(!h.Session.Held && resets == 1 && movements == 1 && h.Mouse.Calls.Count == 1, fence + " clears only the shooting owner");
            h.MouseMerge.Set(MouseButtonSource.Left, ModeMouseButton.Left, false);
            Check(h.Mouse.Calls.Last() == (ModeMouseButton.Left,false), fence + " preserves the other held source");
        }
        using var bounds = new Harness(Config() with { Purpose = ModePurpose.FireAndAim });
        var outside = Aim(bounds.Gen, 1, 1, 1, 0, TouchEventType.Down, new TouchSample(0,864,800));
        Check(ModeAimPacket.TryDecode(outside, out var candidate), "valid raw frame");
        bounds.Session.ProcessAim(candidate!,IPAddress.Loopback,bounds.Now,new());
        Check(!bounds.Session.Held && bounds.Session.Generation != bounds.Gen, "far edge is outside the original M");
    }
}
