using Rightpad.Face.EyeActions;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static void Recovery()
    {
        foreach (bool review in new[] { false, true })
        {
            using var r = new Run(One(Key("K", mode:Toggle)));
            r.Press();
            Check(r.Desk.Key("K"), "held before loss");
            r.Feed(Tcn.Phase.Rest, fault:Loss.NoFace);
            Check(r.Desk.Empty, "release on first missing target");
            if (review)
            {
                r.Feed(Tcn.Phase.Left, shift:.22);
                Check(r.Session.Reviewing, "soft recheck reached");
            }
            r.Feed(Tcn.Phase.Left, 3);
            Check(r.Desk.Empty && r.Session.Read().Target == 0, "non-neutral frames cannot recover");
            r.Rest(18);
            Check(r.Session.ContinuityReport().Automatic == 1 && r.Session.Read().Target == 1 &&
                r.Session.Times().Reviewed == (review ? 1 : 0), "recovered only after stable rest");
            Check(r.Desk.Empty && r.Desk.Edges.Length == 2, "no replay on automatic recovery");
            r.Press();
            Check(r.Desk.Key("K") && r.Desk.Edges.Length == 3, "new gesture required after recovery");
            r.Feed(Tcn.Phase.Rest, fault:Loss.Jump);
            r.Rest(20);
            Check(r.Session.Read().Confirmation.HasValue && r.Desk.Empty, "hard jump still requires confirmation");
        }
        Passed("r20 automatic recovery, position review and hard manual veto");
    }

    private static void Faults()
    {
        foreach (var route in new[] { Key("Tab"), Key("X2",BindingKind.Mouse), Key("LB",BindingKind.Xbox) })
        {
            using var desk = new SimulatedDesk();
            var id = Guid.NewGuid();
            long now = 1_000_000;
            int remainingReads = int.MaxValue;
            using var end = new FaceEndpoint(desk, id, () => --remainingReads >= 0 ? now : now + Ticket.Deadline);
            var fence = new Report(1,1,now,0,0,new(route,null,30),default,default,true);
            Check(end.Receive(new(id,1,fence)), "fresh epoch");
            now++;
            remainingReads = 1; // expiration between packet validation and acquisition of the output gate
            var delayed = fence with { At=now, Arrival=now, Until=now+Ticket.Deadline, Left=new(1,now) };
            Check(!end.Receive(new(id,2,delayed)) && desk.Empty && desk.Edges.Length == 0,
                "do not press a stale command after contention");
        }
        foreach (var reason in new[]{Cause.Paused, Cause.FocusLost, Cause.ReleasedAll, Cause.TargetLost, Cause.Device,
            Cause.Worker, Cause.Channel, Cause.Control, Cause.Closed})
        {
            using var r = new Run(One(Key("LeftCtrl", mode:Toggle)));
            r.Press();
            if (reason == Cause.Closed) r.Session.Dispose(); else r.Session.Interrupt(reason);
            r.Flush();
            Check(r.Desk.Empty && r.Desk.Edges.Length == 2, "release " + reason);
        }
        using (var r = new Run(One(Key("W"))))
        {
            r.Press();
            long seq = r.Sequence;
            r.Now += 99_999;
            r.Session.Pulse(r.Session.Read().Version);
            r.Flush();
            r.End.Tick();
            Check(r.Sequence == seq && r.Desk.Key("W"), "heartbeat does not renew");
            r.Now++;
            r.End.Tick();
            Check(r.Desk.Empty && r.End.State == LinkState.Expired, "source stalled, receiver expired");
            Check(!r.End.Receive(r.Last! with { Sequence = ++r.Sequence }), "expired epoch fenced");
            r.Session.Tick();
            r.Flush();
            Check(r.Desk.Empty, "expired action not restored");
        }
        using (var r = new Run(One(Key("Space"))))
        {
            r.Press();
            r.Desk.Buttons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
            var old = r.Last!;
            r.End.Dispose();
            Check(!r.Desk.Key("Space") && r.Desk.Mouse(ModeMouseButton.Left), "disconnect isolates desktop control");
            using var next = new FaceEndpoint(r.Desk, Guid.NewGuid(), () => r.Now);
            Check(!next.Receive(old) && !r.End.Receive(old) && next.State == LinkState.Waiting, "retired connection");
        }
        foreach (string fault in new[] { "duplicate", "gap", "run", "clock", "late", "future", "owner", "key", "lease" })
        {
            using var r = new Run(One(Key("E")));
            r.Press();
            var m = r.Last!;
            var s = m.State;
            var bad = m with { Sequence = m.Sequence + 1 };
            switch (fault)
            {
                case "duplicate": bad = m; break;
                case "gap": bad = bad with { Sequence = m.Sequence + 2 }; break;
                case "run": bad = bad with { State = s with { Run = s.Run + 1 } }; break;
                case "clock": r.Now--; break;
                case "late": bad = bad with { State = s with { Until = r.Now } }; break;
                case "future": bad = bad with { State = s with { At = r.Now + 1 } }; break;
                case "owner": bad = bad with { State = s with { Left = new(0,42) } }; break;
                case "key": bad = bad with { State = s with { Routes = new(Key("LSUp", BindingKind.Xbox), null, 30) } }; break;
                case "lease": bad = bad with { State = s with { Until = s.Until + 1 } }; break;
            }
            Check(!r.End.Receive(bad) && r.Desk.Empty && r.End.State == LinkState.Rejected, "reject " + fault);
        }
        foreach (var key in new[]{Key("Q"), Key("Right", BindingKind.Mouse), Key("L3", BindingKind.Xbox)})
        foreach (bool failDown in new[]{true,false})
        {
            using var r = new Run(One(key));
            int gen = r.Desk.Mode.KeyboardGeneration;
            Check(r.Desk.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue), gen), "phone W before failure");
            r.Desk.Buttons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
            r.Desk.Pad(GamepadSource.Right, new(XboxGamepadButtons.B));
            if (!failDown) r.Press();
            r.Desk.FailNext();
            try { if (failDown) r.Press(); else r.Rest(); }
            catch (InvalidOperationException) when (r.End.State == LinkState.OutputUnknown) { }
            Check(r.Desk.Key("W") && r.Desk.Mouse(ModeMouseButton.Left) &&
                r.Desk.PadState == new XboxGamepadState(XboxGamepadButtons.B) &&
                r.Desk.Mode.SetMoveKeyboard(default, gen), "failure preserves all phone sources");
            r.Desk.Buttons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, false);
            r.Desk.Pad(GamepadSource.Right, default);
            Check(r.End.State == LinkState.OutputUnknown && r.Desk.Empty, "uncertain write, scoped cleanup " + key);
            r.End.Dispose();
            bool blocked = false;
            try { using var unsafeRetry = new FaceEndpoint(r.Desk, Guid.NewGuid()); }
            catch (InvalidOperationException) { blocked = true; }
            Check(blocked, "unconfirmed output blocks rearming");
        }
        using (var r = new Run(One(Key("Q"))))
        {
            r.Press();
            r.Desk.FailNext();
            r.End.Dispose();
            Check(r.Desk.Empty && r.End.State == LinkState.OutputUnknown, "uncertain release at disconnect");
        }
        using (var r = new Run(One(Key("Q"))))
        {
            r.Session.Interrupt(Cause.Paused);
            r.Flush();
            Check(r.Session.PreviewBindings(r.Session.Read().Version, One(Key("A", BindingKind.Xbox))),
                "preview while paused");
            r.Flush();
            Check(r.End.Preview?.Left?.Key.Key == "A" && r.End.Current?.Left?.Key.Key == "Q" && r.Desk.Empty,
                "draft cannot arm");
            var paused = r.Last!;
            r.Now++;
            var fake = paused.State with { At=r.Now, Until=r.Now+100_000, Arrival=r.Now, Armed=true, Preview=null,
                Left=new(77,r.Now) };
            Check(!r.End.Receive(new(r.Id,++r.Sequence,fake)) && r.Desk.Empty, "must see separate start and lock");
        }
        using (var r = new Run(new(Rule(Key("Right", BindingKind.Mouse, Toggle)), new(), new(MouseSeconds:1))))
        {
            r.Press();
            var start = r.Now;
            r.Rest(62);
            Check(r.Desk.Mouse(ModeMouseButton.Right), "toggle while evidence is renewed");
            r.Now = start + 1_000_000;
            r.End.Tick();
            Check(r.Desk.Empty && r.End.State == LinkState.Expired, "mouse cap independent of heartbeat");
        }
        using (var r = new Run(One(Key("E"))))
        {
            r.Press();
            var q = new Outbox();
            var m = r.Last!.State;
            for (int i = 0; i < 33; i++) q.Offer(m);
            bool failed = false;
            try { q.Take(out _); } catch (InvalidDataException) { failed = true; }
            Check(failed, "queue bounded fail closed");
            var q2 = new Outbox();
            q2.Offer(m);
            q2.Offer(m with { Arrival = 0, Until = 0, Left = default, Revision = m.Revision + 1 });
            Check(q2.Take(out var first) && first!.Barrier && !q2.Take(out _), "cancel supersedes unsent press");
        }
        Passed("fences, queue pressure, click protection, clock, fault injection and cancellation");
    }
}
