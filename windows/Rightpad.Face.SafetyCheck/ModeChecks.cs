using System.Net;
using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static bool Refused(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    private static void ModeHold()
    {
        foreach (bool legacy in new[] { true, false })
        {
            // Hold the very same left button from the eyes and M. It cannot be
            // used to click a stop button. Mode still reports a physical contact.
            var routes = new Routes(Key("Left",BindingKind.Mouse,Toggle), Key("A",BindingKind.Xbox), 30);
            using var b = new Bench(routes,LeftMouse,v1:legacy);
            b.Press(true);
            b.Phones(true);
            b.Down();
            var first = b.Contact;
            b.Advance(9_999_999, true);
            Check(b.Face.Reason == FaceStopReason.None && b.Desk.Edges.Length == 1 && b.Mode.Held,
                "9,999,999us is below the hold threshold");
            b.Up();
            b.Send(first); // late DOWN after a real UP
            b.Advance(250_000,true);
            b.Down();
            b.Advance(9_999_999,true);
            Check(b.Face.Reason == FaceStopReason.None && b.Desk.PadState.Buttons == (Buttons.X|Buttons.A|Buttons.B),
                "separate contacts never add up");
            b.Advance(1,true);
            Check(b.Face.Reason == FaceStopReason.ModeHold && b.Face.Result == ReleaseResult.Released &&
                b.Mode.Held && b.Desk.Mouse(ModeMouseButton.Left) && b.Desk.Edges.Length == 1 &&
                b.Desk.PadState.Buttons == (Buttons.X|Buttons.B), "revoke face, keep M left and both phones");
            Check(Refused(() => { using var next = new GuardedFace(b.Desk,Guid.NewGuid(),routes,artificial:()=>b.Now); }),
                "a held control cannot rearm");
            b.Advance(200_000,true);
            b.Up();
            Check(b.Desk.Edges.Length == 2 && !b.Desk.Mouse(ModeMouseButton.Left) &&
                b.Mode.Acknowledged == 4 && b.Replies > 0, "normal M release and ACK");
            var late = b.Next();
            Check(!b.Face.Receive(late) && b.Face.Reason == FaceStopReason.ModeHold, "no resume by face traffic");
            b.FinishPhones();
            Check(b.Desk.Empty, "all simulated controls released");
            using var next = new GuardedFace(b.Desk,Guid.NewGuid(),routes,artificial:()=>b.Now);
            Check(!next.Receive(late) && next.Reason == FaceStopReason.None && b.Desk.Empty, "new start rejects previous pipe");
        }
        using (var b = new Bench(Single(Key("Q")),new(ModeBindingKind.Keyboard,"W", ModePressBehavior.Toggle)))
        {
            b.Press();
            b.Down();
            b.Advance(50_000);
            b.Up();
            b.Advance(12_000_000);
            Check(b.Mode.Held && b.Desk.Key("Q") && b.Face.Reason == FaceStopReason.None,
                "logical toggle and idle time are not a held finger");
            b.Down();
            b.Advance(TenSeconds-50_000);
            b.Now += 50_000;
            b.Up();
            b.Face.Check();
            Check(b.Face.Reason == FaceStopReason.ModeHold && b.Desk.Empty, "valid UP exactly at threshold");
        }
        using (var b = new Bench(Single(Key("Q")), new() {Purpose=ModePurpose.GestureBinding,
            Gesture = new() {Origin=new(ModeBindingKind.Keyboard,"E")}}))
        {
            b.Press();
            b.Down();
            b.Advance(TenSeconds);
            Check(b.Face.Reason == FaceStopReason.ModeHold && b.Desk.Empty, "fixed region awaiting selection");
            b.Up(1);
            Check(b.Desk.Key("E"), "original fixed region commit");
            b.Now += 26_000;
            b.Mode.Tick(b.Ticks);
            Check(b.Desk.Empty, "fixed region pulse complete");
        }
        foreach (bool moving in new[] {true,false})
        {
            using var b = new Bench(Single(Key("Q")),new() {Purpose=ModePurpose.FireAndAim});
            b.Press();
            int samples = 0;
            b.Mode.AimMovement = (_,_) => samples++;
            b.Aim(TouchEventType.Down,1);
            for (uint i=1; i<=200; i++)
            {
                b.Now += 50_000;
                if (moving) b.Aim(TouchEventType.Move,i+1); else b.Aim(TouchEventType.Down,1);
                b.Face.Check();
                if (i < 200 && !b.Frame(0)) throw new InvalidOperationException("early aim veto");
            }
            Check(b.Face.Reason == FaceStopReason.ModeHold && !b.Desk.Key("Q") &&
                b.Desk.Mouse(ModeMouseButton.Left) && samples == (moving ? 201 : 1), "type 12 fire and aim safe");
            b.Aim(TouchEventType.Up,moving ? 202u : 2u);
            Check(b.Desk.Empty && samples == (moving ? 202 : 2), "normal aim UP");
        }
        Passed("Mode v1/v2, physical 10s boundary, split holds, shared left button, toggle, regions and aim");
    }

    private static void LostMode()
    {
        using (var b = new Bench(Single(Key("Q"))))
        {
            b.Press();
            var fake = b.Contact with { Phase=ModeContactPhase.Down, Contact=1, Sequence=1 };
            for (int i=0;i<211;i++)
            {
                b.Now += 50_000;
                b.Send(fake, IPAddress.Parse("127.0.0.2"));
                b.Send(fake with { Run=41 });
                b.Send(fake with { Generation=b.Mode.Generation-1 });
                b.Send(fake with { Sequence=2 });
                b.Send(b.Contact);
                if (!b.Frame(0)) throw new InvalidDataException("false emergency");
            }
            Check(b.Mode.Acknowledged == 0 && b.Face.Reason == FaceStopReason.None && b.Desk.Key("Q"),
                "invalid sender, generation, gap and idle do not count");
        }
        foreach (string cause in new[] {"cancel","run","disconnect","lease","suspended input","layout"})
        {
            using var b = new Bench(Single(Key("Space",mode:Toggle)));
            b.Press();
            b.Down();
            b.Advance(TenSeconds - 100_000);
            switch (cause)
            {
                case "cancel": b.Send(b.Contact with {Phase=ModeContactPhase.Cancel, Sequence=2}); break;
                case "run": b.Mode.UpdatePresence(new(49,b.Ticks,true,Phone.ToString())); break;
                case "disconnect": b.Mode.UpdatePresence(new(42,b.Ticks,false,Phone.ToString())); break;
                case "layout": b.Send(b.Contact with {Geometry=Geometry with {Identity=2}}); break;
                case "lease": b.Now += 600_000; b.Mode.Tick(b.Ticks); break;
                case "suspended input":
                    for (int i=0;i<11;i++) Check(b.Frame(50_000), "fresh face / silent Mode");
                    b.Now += 50_000;
                    break;
            }
            b.Face.Check();
            Check(b.Face.Reason == FaceStopReason.ModeUnavailable && b.Desk.Empty &&
                !b.Frame() && b.Face.Result == ReleaseResult.Released, "fail closed on Mode loss " + cause);
        }
        Passed("no false hold from old contacts, wrong sources, unsynced sequence, toggles or idle; safety loss stops separately");
    }
}
