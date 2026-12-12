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

    private static void SyncSwitch(Harness h, ModePurpose wirePurpose)
    {
        var reply = h.Replies.Last(b => b.Length == ModeGestureProtocol.ReplySize);
        Check(reply[29] == (byte)wirePurpose && reply[28] == 0 && h.Gen != h.Session.Generation, "new unarmed M wire generation");
        h.Revision = BinaryPrimitives.ReadUInt64LittleEndian(reply.AsSpan(40));
        h.Arm();
        Check(h.Replies.Last()[28] == 1 && h.Session.Acknowledged == 0, "fresh Android geometry/idle rearms M");
    }

    private static ModeAimPacket RawM(Harness h, uint edge, uint contact, uint sequence, TouchEventType type, params TouchSample[] samples)
    {
        var bytes = Aim(h.Gen, edge, contact, contact, sequence, type, samples);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(18), h.Revision);
        Check(ModeAimPacket.TryDecode(bytes, out var packet), "valid raw M frame");
        return packet!;
    }

    private static void BindClimbSlot(Harness h)
    {
        h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.Ring,
            LeftRing = new() { Slots = new() { Top = new(ModeBindingKind.Climb,"toggle") } } });
    }

    private static void ChooseLeftClimbSlot(Harness h)
    {
        var left = h.Store.Current.LeftPurpose;
        h.Session.BeginLeftTap(left,h.Now); h.Session.FinishLeftTap(h.Now,true);
        Check(h.Session.BeginLeftTap(left,h.Now), "Samsung double tap opens its Ring");
        h.Cursor.Position = h.Session.MenuSnapshot!.Placement.SlotCenter(0);
        Check(h.Session.ConfirmLeftRing(left) && !h.Session.MenuOpen, "Samsung confirms its own slot");
    }

    private static void ClimbLeftRing()
    {
        foreach (var saved in new[] { new ModeBinding(ModeBindingKind.Gamepad,"X"), new() { Purpose = ModePurpose.FireAndAim },
            new() { Purpose = ModePurpose.ShortcutMenu }, Config() })
        {
            using var h = new Harness(saved);
            BindClimbSlot(h);
            var order = new PacketStatistics();
            ChooseLeftClimbSlot(h); SyncSwitch(h,ModePurpose.FireAndAim);
            var oldDown = RawM(h,1,1,1,TouchEventType.Down,new TouchSample(1,850,800));
            Check(h.Session.ProcessAim(oldDown,IPAddress.Loopback,h.Now,order), "M owns climbing");
            var move = RawM(h,1,1,2,TouchEventType.Move,new TouchSample(2,875,820));
            h.Session.ProcessAim(move,IPAddress.Loopback,h.Now,order);
            Check(h.Pad.Last().LeftThumbX == short.MinValue, "M remains left across horizontal movement");
            h.Session.ProcessAim(RawM(h,2,1,3,TouchEventType.Up,new TouchSample(3,875,820)),IPAddress.Loopback,h.Now,order);
            int mouseEdges = 0;
            h.Session.RouteTouch(Touch(TouchEventType.Down,4),h.Store.Current,()=>{},()=>mouseEdges++);
            h.Session.RouteTouch(Touch(TouchEventType.Up,5),h.Store.Current,()=>{},()=>mouseEdges++);
            Check(mouseEdges == 2 && h.Pad.Last() == default, "ordinary touchpad works between climbing contacts");
            h.Session.ProcessAim(RawM(h,3,2,6,TouchEventType.Down,new TouchSample(6,850,800)),IPAddress.Loopback,h.Now,order);
            h.Session.ProcessAim(RawM(h,4,2,7,TouchEventType.Up,new TouchSample(7,850,746)),IPAddress.Loopback,h.Now,order);
            SyncSwitch(h,saved.Purpose);
            Check(!h.Session.ProcessAim(oldDown,IPAddress.Loopback,h.Now,order), "old raw contact fenced after exit");
            if (saved.Purpose == ModePurpose.FireAndAim)
            {
                h.Session.ProcessAim(RawM(h,1,1,8,TouchEventType.Down,new TouchSample(6,850,800)),IPAddress.Loopback,h.Now,order);
                h.Session.ProcessAim(RawM(h,2,1,9,TouchEventType.Up,new TouchSample(7,850,800)),IPAddress.Loopback,h.Now,order);
                Check(h.Mouse.Calls.SequenceEqual(new[]{(ModeMouseButton.Left,true),(ModeMouseButton.Left,false)}), "shooting restored");
            }
            else if (saved.Purpose == ModePurpose.ShortcutMenu)
            {
                h.Down(); h.Up(0);
                Check(h.Session.MenuOpen && h.Session.MenuSnapshot!.Configuration == saved, "ordinary right Ring and slots restored");
            }
            else if (saved.Purpose == ModePurpose.GestureBinding)
            {
                h.Down(); h.Up(1); h.Advance(30);
                Check(h.Keyboard.Calls.SequenceEqual(new[]{("A",true),("A",false)}), "original fixed-region pulse restored");
            }
            else
            {
                h.Down(); h.Advance(30); h.Up(0);
                Check(h.Pad.TakeLast(2).SequenceEqual(new[]{new XboxGamepadState(XboxGamepadButtons.X),default}), "single X restored");
            }
        }
    }

    private static void ClimbInterrupted()
    {
        using var h = new Harness(new(ModeBindingKind.Gamepad, "X"));
        BindClimbSlot(h);
        ChooseLeftClimbSlot(h);
        SyncSwitch(h, ModePurpose.FireAndAim);
        var finger = new RawFinger(h);
        finger.Send(TouchEventType.Down, new TouchSample(1, 850, 800));
        finger.Send(TouchEventType.Move, new TouchSample(2, 875, 800));
        Check(h.Pad.Last().LeftThumbX == short.MinValue && h.Session.BeginClimbJump(h.Now), "climb axis and jump held");
        int moves = 0, gestures = 0;
        h.Session.RouteTouch(Touch(TouchEventType.Down, 3), h.Store.Current, () => moves++, () => gestures++);
        Check(h.Pad.Last() == default && moves == 1 && gestures == 1, "old axis released, new touch routed once");
        h.Advance(1);
        SyncSwitch(h, ModePurpose.FireAndAim);
        Check(h.Store.Current.ModeControl.Purpose == ModePurpose.SingleBinding, "saved M binding untouched");
        Check(h.LeftPad.Last().Buttons == XboxGamepadButtons.A, "touch takeover preserves independent jump");
        h.Session.EndClimbJump();
    }

    private static void ClimbBindings()
    {
        var action = new ModeMenuAction(ModeBindingKind.Climb,"toggle");
        var slots = new ModeMenuSlots { Bottom = action };
        Check(action.IsValid && new LeftRingSettings { Slots = slots }.IsValid &&
            new ModeBinding { Slots = slots, ClimbButton = action }.IsValid, "both Rings and the Samsung override accept the existing saved switch ID");
        Check(new LeftButtonBinding(action.Kind,action.Key).IsValid && new ModeBinding(action.Kind,action.Key).IsValid &&
            new ModeGestureAction(action.Kind,action.Key).IsValid && !(action with {Key="invalid"}).IsValid,
            "single M, fixed regions and Samsung custom use the same validated catalog entry");
        using var h = new Harness(new() { Purpose = ModePurpose.ShortcutMenu });
        BindClimbSlot(h); ChooseLeftClimbSlot(h); SyncSwitch(h,ModePurpose.FireAndAim);
        var order = new PacketStatistics();
        h.Session.ProcessAim(RawM(h,1,1,1,TouchEventType.Down,new TouchSample(1,850,800)),IPAddress.Loopback,h.Now,order);
        h.Session.ProcessAim(RawM(h,2,1,2,TouchEventType.Up,new TouchSample(2,850,800)),IPAddress.Loopback,h.Now,order);
        Check(!h.Session.MenuOpen && h.Pad.SequenceEqual(new[]{new XboxGamepadState(LeftThumbX:short.MinValue),default}) &&
            h.Session.Generation == h.Gen, "stationary M presses left immediately and releases without opening menu");
        h.Session.LeftDisconnected(); h.Session.Tick(h.Now); SyncSwitch(h,ModePurpose.ShortcutMenu);
        h.Down(); h.Up(0);
        Check(h.Session.MenuOpen, "left disconnect at rest also restores the ordinary M menu");
    }

    private sealed class RawFinger(Harness h)
    {
        internal readonly PacketStatistics Order = new();
        private ulong generation;
        private uint edge, contact, sequence;

        internal ModeAimPacket Send(TouchEventType type, params TouchSample[] samples)
        {
            if (h.Gen != generation) { generation = h.Gen; edge = contact = 0; }
            if (type == TouchEventType.Down) contact++;
            if (type != TouchEventType.Move) edge++;
            var frame = RawM(h,edge,contact,++sequence,type,samples);
            Check(h.Session.ProcessAim(frame,IPAddress.Loopback,h.Now,Order), $"raw M {type} accepted");
            return frame;
        }

        internal void Exit()
        {
            Send(TouchEventType.Down,new TouchSample(1,850,800));
            Send(TouchEventType.Up,new TouchSample(60_000_001,850,746));
        }

        internal void Tap()
        {
            Send(TouchEventType.Down,new TouchSample(1,850,800));
            Send(TouchEventType.Up,new TouchSample(60_000_001,852,801));
        }
    }

    private static void ClimbDirectM()
    {
        var action = new ModeGestureAction(ModeBindingKind.Climb,"toggle");
        foreach (byte region in new byte[] { 0,1,2,3 })
        {
            var saved = region == 0 ? new ModeBinding(action.Kind,action.Key,ModePressBehavior.Toggle) :
                new ModeBinding { Purpose = ModePurpose.GestureBinding, Gesture = new() { Origin = action, First = action, Second = action } };
            using var h = new Harness(saved);
            h.Down();
            Check(h.Gen == h.Session.Generation && h.Pad.Count == 0, "wait for UP without device output");
            var oldUp = h.Up(region);
            SyncSwitch(h,ModePurpose.FireAndAim); h.Packet(oldUp);
            var finger = new RawFinger(h);
            finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
            finger.Send(TouchEventType.Move,new TouchSample(2,810,900),new TouchSample(3,850,800));
            finger.Send(TouchEventType.Up,new TouchSample(4,850,800));
            finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
            finger.Send(TouchEventType.Up,new TouchSample(2,850,825));
            finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
            finger.Send(TouchEventType.Up,new TouchSample(500_000_001,850,800));
            finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
            Check(h.Session.BeginClimbJump(h.Now), "Samsung contact admitted at neutral M");
            h.Session.EndClimbJump();
            finger.Send(TouchEventType.Up,new TouchSample(2,850,800));
            Check(h.Gen == h.Session.Generation && !h.Session.MenuOpen, "sliding back, vertical drift, a hold or a jump cannot exit climbing");
            finger.Tap();
            Check(h.Session.ClimbActive && h.Pad.Last() == default, "tap no longer toggles the layer");
            finger.Exit(); SyncSwitch(h,saved.Purpose);
            Check(h.Store.Current.ModeControl == saved && h.Mouse.Calls.Count == 0 && h.Keyboard.Calls.Count == 0, "M upward swipe restores saved purpose without mouse or key output");
        }
    }

    private static void ClimbRightRing()
    {
        foreach (var purpose in new[] { ModePurpose.ShortcutMenu,ModePurpose.GestureBinding })
        {
            var saved = new ModeBinding { Purpose = purpose,
                Gesture = new() { Origin = new(ModeBindingKind.Climb,"toggle"), Second = new(Menu:true) },
                Slots = new() { LowerRight = new(ModeBindingKind.Climb,"toggle") } };
            using var h = new Harness(saved);
            var finger = new RawFinger(h);
            uint sequence = 0;
            void Choose()
            {
                h.Cursor.Position = h.Session.MenuSnapshot!.Placement.SlotCenter(2);
                h.Session.RouteTouch(Touch(TouchEventType.Down,++sequence),h.Store.Current,()=>{},()=>throw new Exception("click leak"));
                h.Session.RouteTouch(Touch(TouchEventType.Up,++sequence),h.Store.Current,()=>{},()=>throw new Exception("click leak"));
                Check(!h.Session.MenuOpen, "right slot closes once");
            }
            h.Down(); h.Up(3); Choose(); SyncSwitch(h,ModePurpose.FireAndAim);
            finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
            finger.Send(TouchEventType.Move,new TouchSample(2,875,840));
            finger.Send(TouchEventType.Up,new TouchSample(3,850,800));
            Check(h.Pad.TakeLast(2).SequenceEqual(new[]{new XboxGamepadState(LeftThumbX:short.MinValue),default}) &&
                !h.Session.MenuOpen, "a real climb and return centers without opening its Ring");
            finger.Tap();
            Check(!h.Session.MenuOpen && h.Gen == h.Session.Generation, "M belongs to the layer, not its entry Ring");
            finger.Exit(); SyncSwitch(h,purpose);
            if (purpose == ModePurpose.GestureBinding)
            {
                h.Down(); h.Up(1); SyncSwitch(h,ModePurpose.FireAndAim);
                finger.Exit(); SyncSwitch(h,purpose); // A direct region and a Ring slot can coexist.
            }
            Check(h.Mouse.Calls.Count == 0 && h.Confirmations == 0 && h.Store.Current.ModeControl == saved, "switching did not emit a click or rewrite the Ring");
        }
    }

    private static void ClimbSamsungSwitch()
    {
        var action = new ModeMenuAction(ModeBindingKind.Climb,"toggle");
        using var h = new Harness(new(ModeBindingKind.Gamepad,"X") { ClimbButton = action });
        h.Store.Publish(h.Store.Current with { LeftCustomEnabled = true, LeftCustomBinding = new(action.Kind,action.Key),
            LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
        void Tap()
        {
            Check(h.Session.BeginLeftButton(h.Now,out bool consumed), "custom contact admitted");
            if (!consumed) h.Session.FinishLeftTap(h.Now,h.Session.LeftButtonUp());
        }
        int delay = h.Store.Current.LeftDoubleTapIntervalMs + 1;
        Tap(); h.Advance(20); Tap(); h.Advance(delay);
        Check(h.Session.FnActive && h.Session.Generation == h.Gen, "double tap switches only FN");
        Tap(); h.Advance(delay); SyncSwitch(h,ModePurpose.FireAndAim);
        var finger = new RawFinger(h);
        finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
        Check(!h.Session.FnActive && h.Pad.Last().LeftThumbX == short.MinValue, "climb replaces FN");
        var move = finger.Send(TouchEventType.Move,new TouchSample(2,800,850));
        Check(h.Pad.Last().LeftThumbX == short.MinValue && h.Session.BeginClimbJump(h.Now), "Samsung override can exit during held movement");
        SyncSwitch(h,ModePurpose.SingleBinding); h.Session.EndClimbJump();
        Check(h.Pad.Last() == default && h.LeftPad.Count == 0 &&
            !h.Session.ProcessAim(move,IPAddress.Loopback,h.Now,finger.Order), "old M and Samsung contacts stay released");
        h.Down(); h.Advance(30); h.Up(0);
        Check(h.Pad.TakeLast(2).SequenceEqual(new[]{new XboxGamepadState(XboxGamepadButtons.X),default}), "ordinary M restored");
    }

    private static void ClimbContact()
    {
        using var h = new Harness(new());
        BindClimbSlot(h); ChooseLeftClimbSlot(h); SyncSwitch(h,ModePurpose.FireAndAim);
        ulong contactRevision = h.Revision;
        var order = new PacketStatistics();
        int motion = 0;
        h.Session.AimMovement = (_,_) => motion++;
        uint sequence = 0;
        bool Send(TouchEventType type, float x, float y)
        {
            uint edge = type == TouchEventType.Up ? 2u : 1u;
            var bytes = Aim(h.Gen, edge, 1, 1, ++sequence, type, new TouchSample(sequence, x, y));
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(18), contactRevision);
            Check(ModeAimPacket.TryDecode(bytes, out var aim), "valid physical M packet");
            return h.Session.ProcessAim(aim!, IPAddress.Loopback, h.Now, order);
        }
        Check(h.Replies.Last()[29] == 3 && Send(TouchEventType.Down, 850, 800), "existing Android raw M route");
        Check(h.Pad.Single() == new XboxGamepadState(LeftThumbX:short.MinValue), "DOWN moves left immediately");
        Send(TouchEventType.Move, 850, 747);
        Send(TouchEventType.Move, 700, 720);
        Send(TouchEventType.Move, 850, 1600);
        Check(h.Pad.Count == 1 && h.Session.ClimbActive, "subthreshold, predominantly horizontal and downward moves stay left");
        Check(h.Session.BeginClimbJump(h.Now) && GamepadStateMerger.Merge(h.Pad.Last(), h.LeftPad.Last()) ==
            new XboxGamepadState(XboxGamepadButtons.A, LeftThumbX:short.MinValue), "default jump while holding left");
        var left = h.Pad.Last();
        void Remap(ModeBindingKind kind, string key) =>
            h.Save(h.Store.Current.ModeControl with { ClimbButton = new(kind, key) });
        Remap(ModeBindingKind.Keyboard, "Space");
        Check(h.Session.Generation == h.Gen && h.Keyboard.Calls.Count == 0 && h.LeftPad.Count == 1, "Save does not retarget a held button");
        h.Session.EndClimbJump();
        Check(h.LeftPad.Last() == default && h.Pad.Last() == left, "releasing Samsung preserves left");
        Check(h.Session.BeginClimbJump(h.Now) && h.Keyboard.Calls.SequenceEqual(new[] { ("Space",true) }), "next Samsung DOWN takes the saved keyboard key");
        Remap(ModeBindingKind.Gamepad, "X");
        h.Session.EndClimbJump();
        Check(h.Keyboard.Calls.Last() == ("Space",false), "UP releases the actual key pressed before Save");
        Check(h.Session.BeginClimbJump(h.Now) && h.LeftPad.Last().Buttons == XboxGamepadButtons.X, "custom Xbox X");
        Send(TouchEventType.Move, 841, 1450);
        Check(h.Pad.Last() == left && h.LeftPad.Last().Buttons == XboxGamepadButtons.X, "M movement preserves Samsung X");
        h.Session.EndClimbJump();
        Remap(ModeBindingKind.Unbound, "");
        int reports = h.LeftPad.Count;
        Check(h.Session.BeginClimbJump(h.Now) && h.LeftPad.Count == reports && h.Keyboard.Calls.Count == 2, "unbound consumes the contact silently");
        h.Session.EndClimbJump();
        Remap(ModeBindingKind.Gamepad, "RT");
        Send(TouchEventType.Move, 830, 1250);
        Check(h.Session.BeginClimbJump(h.Now) && h.LeftPad.Last().RightTrigger == 255, "trigger binding");
        Check(Send(TouchEventType.Up, 830, 1250) && h.Pad.Last() == default && h.LeftPad.Last().RightTrigger == 255, "M lift releases direction only");
        h.Session.EndClimbJump();
        Check(h.LeftPad.Last() == default && h.Session.BeginClimbJump(h.Now), "Samsung works with M up");
        h.Session.EndClimbJump();
        Check(motion == 0 && h.Mouse.Calls.Count == 0, "M sent no camera or mouse clicks");
    }

    private static void ClimbIndependent()
    {
        using var h = new Harness(new(ModeBindingKind.Climb,"toggle"));
        h.Store.Publish(h.Store.Current with { LeftDoubleTapAction = LeftDoubleTapAction.FnLayer, LeftMoveEnabled = true });
        var left = new LeftHandSession(() => h.Store.Current, _ => true, () => default, h.Cursor, menus:h.Session);
        using var receiver = new UdpReceiver(new(IPAddress.Loopback,0), TextWriter.Null, mode:h.Session, leftHand:left);
        uint serial = 0;
        void Send(uint contact, byte phase) =>
            left.Receive(GamepadSessionTests.Left(8,++serial,contact,phase),IPAddress.Loopback,h.Now);
        Send(1,1);
        Check(left.MoveView != null, "ordinary MOVE started");
        h.Down(); h.Up(0); SyncSwitch(h,ModePurpose.FireAndAim);
        Send(1,2); Send(1,4);
        Check(left.MoveView == null && h.LeftPad.Count == 0, "already-held MOVE cannot become jump");
        Send(2,1); Send(2,4); Send(3,1); Send(3,4); Send(4,1);
        var a = new XboxGamepadState(XboxGamepadButtons.A);
        Check(h.LeftPad.SequenceEqual(new[]{a, default, a, default, a}) && !h.Session.FnActive &&
            left.MoveView == null, "three independent jumps without MOVE or FN");
        var finger = new RawFinger(h);
        finger.Tap();
        Check(h.LeftPad.Last() == a, "jump survives M press and release");
        finger.Send(TouchEventType.Down,new TouchSample(1,850,800));
        var exit = finger.Send(TouchEventType.Move,new TouchSample(2,850,746),new TouchSample(3,850,800));
        Check(!h.Session.ClimbActive && h.LeftPad.Last() == default && h.Pad.Last() == default, "exit releases both sources");
        SyncSwitch(h,ModePurpose.SingleBinding);
        Check(!h.Session.ProcessAim(exit,IPAddress.Loopback,h.Now,finger.Order), "old swipe cannot re-enter");
        Send(4,2); Send(4,4);
        Check(left.MoveView == null && !h.Session.FnActive, "old jump cannot become MOVE");
        Send(5,1); Check(left.MoveView != null, "fresh MOVE restored");
        Send(5,4); Send(6,1); Send(6,4);
        Check(h.Session.FnActive, "double tap restored on fresh pair");
    }

    private static void ClimbDelayed()
    {
        using var h = new Harness(new());
        h.Store.Publish(h.Store.Current with { LeftCustomEnabled = true, LeftMoveEnabled = false,
            LeftCustomBinding = new(ModeBindingKind.Climb,"toggle"), LeftDoubleTapAction = LeftDoubleTapAction.FnLayer });
        var left = new LeftHandSession(() => h.Store.Current, _ => true, () => default, h.Cursor, menus:h.Session);
        using var receiver = new UdpReceiver(new(IPAddress.Loopback,0), TextWriter.Null, mode:h.Session, leftHand:left);
        left.Receive(GamepadSessionTests.Left(8,1,1,1),IPAddress.Loopback,h.Now);
        left.Receive(GamepadSessionTests.Left(8,2,1,4),IPAddress.Loopback,h.Now);
        h.Now += (h.Store.Current.LeftDoubleTapIntervalMs + 1) * System.Diagnostics.Stopwatch.Frequency / 1000;
        left.Receive(GamepadSessionTests.Left(8,3,2,1),IPAddress.Loopback,h.Now);
        Check(h.Session.ClimbActive && h.LeftPad.Single().Buttons == XboxGamepadButtons.A, "DOWN after delay jumps");
        left.Receive(GamepadSessionTests.Left(8,4,2,4),IPAddress.Loopback,h.Now);
        Check(h.LeftPad.Last() == default && h.Session.ClimbActive, "UP releases jump only");
    }

    private static void ClimbDuringDrag()
    {
        using var h = new Harness(new());
        h.Store.Publish(h.Store.Current with { LeftCustomEnabled = true, LeftMoveEnabled = false,
            LeftCustomBinding = new(ModeBindingKind.Climb,"toggle") });
        int starts = 0, ends = 0;
        var gesture = new GestureProcessor(() => { }, () => starts++, () => ends++);
        var left = new LeftHandSession(() => h.Store.Current, _ => true, () => default, h.Cursor, menus:h.Session);
        using var receiver = new UdpReceiver(new(IPAddress.Loopback,0), TextWriter.Null, mode:h.Session,
            leftHand:left, gesture:gesture, settings:h.Store);
        var remote = new IPEndPoint(IPAddress.Loopback,1234);
        void Send(byte[] bytes) => receiver.ProcessDatagram(bytes,remote,h.Now);
        Send(PresenceTests.Heartbeat(7));
        h.Arm();
        Send(PresenceTests.Touch(7, TouchEventType.Down, 1, time:1));
        Send(PresenceTests.Touch(7, TouchEventType.Up, 2, time:2));
        Send(PresenceTests.Touch(7, TouchEventType.Down, 3, time:3));
        Send(GamepadSessionTests.Left(8,1,1,1));
        Send(GamepadSessionTests.Left(8,2,1,4));
        h.Advance(h.Store.Current.LeftDoubleTapIntervalMs + 1);
        Check(h.Session.ClimbActive && gesture.IsDragging && starts == 1 && ends == 0, "switch retains pad ownership");
        Send(PresenceTests.Touch(7, TouchEventType.Up, 4, time:500_000_000));
        Check(!gesture.IsDragging && ends == 1, "ordinary UP released the original drag once");
    }

    private static void ClimbKeyboardRelease()
    {
        foreach (string boundary in new[] { "M up", "left disconnect", "right disconnect", "lease", "purpose", "stop" })
        {
            using var h = new Harness(new() { ClimbButton = new(ModeBindingKind.Keyboard, "Space") });
            BindClimbSlot(h); ChooseLeftClimbSlot(h); SyncSwitch(h,ModePurpose.FireAndAim);
            var order = new PacketStatistics();
            void Send(TouchEventType type, uint edge)
            {
                var bytes = Aim(h.Gen, edge, 1, 1, edge, type, new TouchSample(edge, 850, 800));
                BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(18), h.Revision);
                Check(ModeAimPacket.TryDecode(bytes, out var packet) &&
                    h.Session.ProcessAim(packet!, IPAddress.Loopback, h.Now, order), "valid M contact");
            }
            Send(TouchEventType.Down, 1);
            Check(h.Session.BeginClimbJump(h.Now), "Samsung owns the new contact");
            switch (boundary)
            {
                case "M up":
                    Send(TouchEventType.Up, 2);
                    Check(h.Keyboard.Calls.SequenceEqual(new[] { ("Space",true) }), "M release leaves Space down");
                    h.Session.EndClimbJump();
                    Check(h.Keyboard.Calls.Last() == ("Space",false) && h.Session.ClimbActive, "only Samsung lift releases Space");
                    continue;
                case "left disconnect": h.Session.LeftDisconnected(); break;
                case "right disconnect": h.Session.UpdatePresence(new(7,h.Now,false,"127.0.0.1")); break;
                case "lease": h.Advance(601); break;
                case "purpose": h.Save(new() { Purpose = ModePurpose.ShortcutMenu }); break;
                case "stop": h.Session.Dispose(); break;
            }
            Check(h.Keyboard.Calls.Last() == ("Space",false), "layer loss releases held jump before finger UP");
            h.Session.EndClimbJump();
            Check(h.Keyboard.Calls.SequenceEqual(new[] { ("Space",true), ("Space",false) }) && !h.Session.BeginClimbJump(h.Now), boundary);
        }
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
