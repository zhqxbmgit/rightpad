using Rightpad.Receiver;
using Buttons = Rightpad.Receiver.XboxGamepadButtons;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static void TrialRestrictions()
    {
        var plain = RuntimeSettings.Default;
        var bad = new[]
        {
            Single(Key("Left",BindingKind.Mouse,Tap)), Single(Key("B",BindingKind.Xbox,Tap)),
            Single(Key("LeftCtrl",mode:Tap)), Single(Key("Esc",mode:Tap)), Single(Key("J",mode:Hold)),
            Single(Key("J",mode:Toggle)),Single(Key("J",mode:Tap,width:26)),
            BlankTap with {Right=Key("Q",mode:Tap)}, BlankTap with {Left=null}
        };
        foreach (var choice in bad)
            Check(Refused(()=>_ = new FirstTap(choice,plain,Blank,()=>Blank)), "deny unapproved trial route");
        var taken = plain with {ModeControl = new(ModeBindingKind.Keyboard,"J")};
        Check(Refused(()=>_ = new FirstTap(BlankTap,taken,Blank,()=>Blank)), "reject phone conflict in trial");
        using (var b = new Bench(BlankTap))
        {
            b.Face.Stop(FaceStopReason.Operator);
            Check(Refused(() => { using var denied = new GuardedFace(b.Desk, Guid.NewGuid(), BlankTap,
                new(BlankTap, plain, Blank, ()=>Blank with { Process=78 }), ()=>b.Now); }), "refuse initial target change");
        }
        foreach (var (target,reason) in new (TrialTarget,FaceStopReason)[]
        {
            (Blank with {Foreground=false}, FaceStopReason.FocusLost),
            (Blank with {ModifiersClear=false}, FaceStopReason.FocusLost),
            (Blank with {OnDesktop=false}, FaceStopReason.DesktopLost),
            (Blank with {Process=43}, FaceStopReason.TargetClosed),
            (Blank with {Window=12}, FaceStopReason.TargetClosed),
            (Blank with {Created=973}, FaceStopReason.TargetClosed),
            (Blank with {Open=false}, FaceStopReason.TargetClosed)
        })
        {
            using var b = new Bench(BlankTap,trial:true);
            b.Press();
            Check(b.Desk.Key("J"), "admitted one letter");
            b.Target = target;
            b.Face.Check();
            b.Target = Blank;
            Check(b.Desk.Empty && b.Face.Reason == reason && !b.Frame() && b.Desk.Edges.Length == 2, "target loss");
        }
        using (var b = new Bench(BlankTap,trial:true))
        {
            b.Press();
            b.ThrowTarget = true;
            b.Face.Check();
            Check(b.Desk.Empty && b.Face.Reason == FaceStopReason.TargetClosed, "foreground observer error");
        }
        using (var b = new Bench(BlankTap,trial:true))
        {
            b.Now++;
            b.L = new(1,b.Now);
            Check(!b.Frame(0) && b.Desk.Empty,"no owner before a new empty frame");
        }
        using (var b = new Bench(BlankTap,trial:true))
        {
            b.Press();
            b.Now += 24_999;
            b.Face.Check();
            Check(b.Desk.Key("J"), "first tap in progress");
            b.Now++;
            b.Face.Check();
            Check(b.Desk.Empty && b.Face.Reason == FaceStopReason.SingleTapComplete &&
                !b.Frame() && b.Desk.Edges.Length == 2, "one tap only, independently ends");
        }
        using (var b = new Bench(BlankTap,trial:true))
        {
            b.Press();
            b.L = new(2,b.Now+1);
            Check(!b.Frame(1) && b.Desk.Empty && b.Desk.Edges.Length == 2, "block second tap even with fresh packet");
        }
        using (var b = new Bench(BlankTap,trial:true))
        {
            b.Advance(FirstTap.DurationUs-1);
            Check(b.Face.Reason == FaceStopReason.None, "before wall limit");
            b.Now++;
            b.Face.Check();
            Check(b.Face.Reason == FaceStopReason.TimeLimit && b.Desk.Empty && !b.Frame(), "absolute limit, no input needed");
        }
        foreach (bool preview in new[] { true, false })
        {
            using var b = new Bench(BlankTap,trial:true);
            var p = b.Next();
            var other = Single(Key("K",mode:Tap));
            var rewritten = p.State with { Arrival=0, Until=0, Armed=false, Revision=2,
                Routes=preview ? BlankTap : other, Preview=preview ? other : null };
            Check(!b.Face.Receive(p with {State=rewritten}) && b.Face.Reason == FaceStopReason.InvalidAction &&
                b.Desk.Empty, "remote changes cannot override local permission");
        }
        Passed("blank target, fresh rest, one conflict-free 25ms letter, focus, desktop, modifier, target identity and 20s limit");
    }

    private static void ReleaseFailures()
    {
        foreach (var choice in new[] {Key("Q"),Key("Right",BindingKind.Mouse),Key("A",BindingKind.Xbox)})
        foreach (bool before in new[] {true,false})
        foreach (bool down in new[] {true,false})
        {
            using var b = new Bench(Single(choice));
            b.Phones(true);
            var mouse = b.Desk.Buttons;
            mouse.Set(MouseButtonSource.Gesture,ModeMouseButton.Left,true);
            int generation = b.Mode.KeyboardGeneration;
            Check(b.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue),generation),"phone keyboard ready");
            if (down) Check(b.Frame(),"empty baseline");
            else b.Press();
            if (before) b.Desk.FailBefore(2); else b.Desk.FailNext(2);
            b.L = down ? new(1,b.Now+1) : default;
            Check(!b.Frame(1) && b.Face.Result == ReleaseResult.Quarantined && b.Face.Reason == FaceStopReason.OutputFault,
                "uncertain write, closed link " + choice);
            Check(b.Desk.Key("W") && b.Mode.KeyboardGeneration == generation && b.Desk.Mouse(ModeMouseButton.Left)
                && b.Desk.PadState.Buttons == (Buttons.X|Buttons.B), "no device reset");
            b.FinishPhones();
            mouse.Set(MouseButtonSource.Gesture,ModeMouseButton.Left,false);
            Check(b.Mode.SetMoveKeyboard(default,generation) && b.Desk.Empty, "all cleanup attempts accounted");
            Check(Refused(()=> { using var unsafeRetry = new GuardedFace(b.Desk,Guid.NewGuid(),b.Routes,artificial:()=>b.Now); }),
                "uncertainty latches even after scoped cleanup succeeds");
        }
        using (var b = new Bench(new(Key("Q"),Key("A",BindingKind.Xbox),30)))
        {
            b.Press(true);
            b.Desk.FailBefore(50);
            b.Face.Stop(FaceStopReason.Operator);
            Check(b.Face.Result == ReleaseResult.Unconfirmed && b.Desk.Key("Q") &&
                b.Desk.PadState.Buttons == Buttons.A, "persistent output failure is never reported clean");
            b.Desk.FailBefore(0);
            b.Desk.Move(14,-6);
            b.Phones(true);
            Check(b.Desk.PadState.Buttons == (Buttons.X|Buttons.B) && b.Desk.Dx == 14 && b.Desk.Dy == -6,
                "next healthy merged report excludes revoked face, relative motion intact");
            Check(b.Face.RetryPending() && !b.Desk.Key("Q") && b.Face.Result == ReleaseResult.Quarantined &&
                b.Desk.PadState.Buttons == (Buttons.X|Buttons.B) && !b.Frame(), "explicit cleanup after device recovery");
            b.FinishPhones();
            Check(b.Desk.Empty,"no unresolved fixture keys");
        }
        Passed("before/after faults on keyboard, mouse, shared Xbox state; bounded retry, quarantine and explicit unconfirmed release");
    }
}
