using System;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static readonly FaceBinding MouseL = new(BindingKind.Mouse,"Left"), MouseR = new(BindingKind.Mouse,"Right");
    private static Features WinkL => Rest with { BlinkLeft = .95, BlinkRight = .52 };
    private static Features WinkR => Rest with { BlinkRight = .95, BlinkLeft = .4 };
    private static Features JawR => Rest with { JawRight = .95, JawOffset = -.2 };
    private static ActionRule Key(string key, TriggerMode mode = Hold) => new(true,new(BindingKind.Xbox,key),mode);
    private static FacePlan All(TriggerMode mode = Hold) =>
        new(Key("LT",mode),Key("RT",mode),Key("A",mode),Key("X",mode),Key("Y",mode));

    private static StreamSession Begin(FacePlan plan)
    {
        var s = Single(plan);
        LockOn(s);
        Sample(s,4,Rest);
        return s;
    }

    private static void Sample(StreamSession s, int at, Features features) =>
        Check(Send(s,at,Visible with { Data = features }) == Admission.Applied);

    private static void Compare(FaceAction part, TriggerMode mode)
    {
        var plan = All(mode);
        var s = Single(plan);
        LockOn(s);
        var t = new ExampleSession(Limits, plan);
        Check(t.Heartbeat(t.Version,t.Now));
        var first = new ExampleFrame(t.Version,1,t.Now);
        t.Observe(new(first,t.Now,1,1,1,true,FaceSignals.Natural));
        Check(t.ConfirmExample(first));
        var move = new[] { WinkL,WinkR,Brow,Jaw,JawR }[(int)part];
        void Pair(int at, Features data)
        {
            Sample(s,at,data);
            t.AdvanceTo(Ms(at));
            t.Observe(new(new(t.Version,at,t.Now),t.Now,1,1,1,true,Profile.Convert(data)));
            Check(s.Held == t.IsHeld && t.LossUntil == s.LossUntil);
            foreach (var a in Enum.GetValues<FaceAction>()) Check(s.Status(a) == t.Status(a));
        }
        Pair(4,Rest);
        Pair(10,move);
        Pair(70,move);
        Check(s.Changes >= 1 && s.ReadChange(1) is { Down: true } one && one.Action == part);
        Pair(74,Rest);
        Pair(100,Rest);
        Check(s.Held == (mode == Toggle));
        Pair(110,move);
        Pair(170,move);
        Pair(180,Rest);
        Pair(200,Rest);
        Check(!s.Held && s.Changes == (mode == Toggle ? 2 : 4));
    }

    private static void ActionTests()
    {
        foreach (var a in Enum.GetValues<FaceAction>())
            foreach (var m in Enum.GetValues<TriggerMode>())
                Run($"example vs stream {a} {m}", () => Compare(a,m));
        Run("blink, staggered reopening and disabled companion", () =>
        {
            var s = Begin(FacePlan.Demo);
            Sample(s,10,WinkL);
            Sample(s,40,WinkL with { BlinkRight = .9 });
            Sample(s,80,WinkL);
            Sample(s,150,WinkL);
            Check(!s.Held && s.Changes == 0);
            Sample(s,160,Rest);
            Sample(s,170,WinkL);
            Sample(s,230,WinkL);
            Check(s.Held);
            Sample(s,240,WinkL with { BlinkRight = .9 });
            Check(!s.Held && s.ReadChange(2)?.Reason == StopReason.Classification);
        });
        Run("unavailable jaw never blocks a reliable brow", () =>
        {
            var s = Single(All());
            LockOn(s);
            Sample(s,5,Rest with { JawVisible = false });
            Sample(s,10,Brow with { JawVisible = false });
            Check(s.Status(Brows).Contributing && s.LossUntil == null);
        });
        Run("delay uses capture time and final threshold, release inclusive", () =>
        {
            var s = Begin(All() with { Brows = Key("A") with { DelayMs = 100 } });
            Sample(s,10,Brow);
            var job = Start(s,30);
            s.AdvanceTo(Ms(115));
            Check(s.CompleteSingle(job,Ms(100),Ms(110),Visible with { Data = Brow }) == Admission.Applied && !s.Held);
            Sample(s,120,Brow with { InnerUp = .6 });
            Check(!s.Held);
            Sample(s,130,Brow with { InnerUp = .7 });
            Check(s.Held);
            Sample(s,140,Brow with { InnerUp = .55 });
            Check(!s.Held);
        });
        Run("conflict once, no transfer, retained toggle", () =>
        {
            var s = Begin(All() with { JawRight = Key("Y", Toggle) });
            Sample(s,10,JawR);
            Sample(s,20,Rest);
            foreach (int at in new[] {30,40})
                Sample(s,at,Brow with { JawLeft = .85, JawOffset = .1 });
            Sample(s,50,Brow);
            Check(s.Conflicts == 1 && s.Changes == 1 && s.Status(JawRight).Contributing);
        });
        Run("no bridging sample gap or confirmation-time motion", () =>
        {
            var s = Single(All());
            LockOn(s);
            Sample(s,4,Brow);
            Check(!s.Held);
            Sample(s,10,Rest);
            Sample(s,20,WinkL);
            Sample(s,121,WinkL);
            Check(!s.Held && s.Changes == 0);
        });
    }
}
