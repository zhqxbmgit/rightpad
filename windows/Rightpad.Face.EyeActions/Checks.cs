using System.Diagnostics;
using static Rightpad.Face.Binocular.Evidence;
using E=Rightpad.Face.Binocular.Evidence;
using static Rightpad.Face.EyeActions.Examples;

namespace Rightpad.Face.EyeActions;

internal static class Checks
{
    private static readonly FaceBinding A=new(BindingKind.Xbox,"A"), B=new(BindingKind.Keyboard,"Space"),
        ML=new(BindingKind.Mouse,"Left"), MR=new(BindingKind.Mouse,"Right");
    private static readonly Intent[] Both=[Intent.Left,Intent.Right];
    private static readonly TriggerMode[] Modes=[Hold,Tap,Toggle];
    private static Plan Pair(TriggerMode left=Hold,TriggerMode right=Hold)=>
        new(new(A,true,left),new(B,true,right),new());
    private static int checks;
    internal static void Assert(bool condition,string message)
    {
        if(!condition) throw new InvalidOperationException(message);
        checks++;
    }
    private static void Test(string name,Action test)
    {
        int before=checks;
        test();
        Console.WriteLine($"PASS {name} ({checks-before} checks)");
    }

    private sealed class Rig : IDisposable
    {
        internal long At=1_000_000, N;
        internal readonly Session S;
        internal View V=>S.Read();
        internal Rig(Plan? plan=null,bool ready=true)
        {
            S=new Session(()=>At);
            if(!S.Apply(V.Version,plan??Pair()) || !S.Resume(V.Version)) throw new Exception("Setup");
            if(ready) Frames(Rest,Rest,Rest,Rest,Rest);
        }
        internal Frame Feed(E e,long step=20_000,long age=0,long target=1,Sight sight=Sight.Visible)
        {
            At+=step;
            S.Pulse(V.Version);
            var f=FrameAt(V.Version,++N,At-age,e,target,sight);
            S.Submit(f);
            return f;
        }
        internal void Frames(params E[] items) { foreach(var e in items) Feed(e); }
        internal void Wait(long us) { At+=us; S.Tick(); }
        internal void Cover(long step=20_000,long age=0)=>Feed(Reject,step,age,sight:Sight.Covered);
        public void Dispose()=>S.Dispose();
    }

    private static void Catalog()
    {
        foreach(E input in new[]{Rest,Veto,E.Left,E.Right,Reject})
            Assert(Decisions.Decide(Score(input))==input,"Constructed class order "+input);
        Assert(FaceBinding.All.Count==145 && FaceBinding.All.Distinct().Count()==145 &&
            FaceBinding.All.Count(k=>k.Kind==BindingKind.Xbox)==17 &&
            FaceBinding.All.Count(k=>k.Kind==BindingKind.Mouse)==5,"Catalog size");
        Assert(Plan.Empty.Valid && !Plan.Empty.LeftEye.Enabled && !Plan.Empty.RightEye.Enabled &&
            Plan.Empty.LeftEye.Key==null && Plan.Empty.RightEye.Key==null,"Empty start");
        foreach(var invalid in new Binding[] { new(null,true),new(A,true,(TriggerMode)18),new(A,false,Hold,-1),
            new(A,true,Tap,1001),new(A,true,Tap,0,0),new(A,true,Tap,0,201),new(new(BindingKind.Keyboard,"Ctrl+K")),
            new(new(BindingKind.Xbox,"StickX")),new(new(BindingKind.Mouse,"WheelUp")),new(new(BindingKind.Keyboard,"Macro")) })
            Assert(!Plan.Empty.Set(Intent.Left,invalid).Valid,"Invalid binding");
        Assert(!new Plan(new(A),new(A,true),new()).Valid &&
            new Plan(new(A),new(new(BindingKind.Keyboard,"A"),true),new()).Valid,"Disabled reservations");
        foreach(var safety in new FaceSafety[]{new(-1),new(2001),new(0,0),new(0,121)})
            Assert(!(Plan.Empty with {Safety=safety}).Valid,"Safety range");
        foreach(var key in FaceBinding.All)
        foreach(var side in Both)
        foreach(var mode in Modes) {
            var plan=Plan.Empty.Set(side,new(key,true,mode));
            using var r=new Rig(plan);
            E action=side==Intent.Left?E.Left:E.Right;
            r.Feed(action);
            Assert(!r.V.Any,"First frame cannot fire");
            r.Feed(action);
            var owner=r.V.Owned(side);
            var merged=new SimulatedInputs().Read(r.S,key);
            bool trigger=key is {Kind:BindingKind.Xbox,Key:"LT" or "RT"};
            Assert(r.V.Changes==1 && owner is { } h && h.Key==key && h.Mode==mode &&
                h.Eye==side && h.Since==r.At && merged.Down && merged.FaceHolders==1 &&
                merged.TriggerPressure==(trigger?255:0),"Key identity");
            for(int i=0;i<8;i++) r.Feed(action);
            Assert(r.V.Changes==(mode==Tap?2:1) && r.V.Any==(mode!=Tap),"No repeat");
            r.Feed(Rest);
            Assert(r.V.Any==(mode==Toggle),"Immediate release");
            if(mode==Toggle) r.Frames(Rest,action,action);
            Assert(!r.V.Any && r.V.Changes==2 && r.V.Last is {Down:false} up && up.Key==key &&
                up.Holder==owner!.Value.Id && !new SimulatedInputs().Read(r.S,key).Down,"Matching up");
        }
    }

    private static void Admission()
    {
        using var r=new Rig(ready:false);
        r.Frames(Rest,Rest);
        Assert(r.V.Target==0,"Need three continuous");
        r.Feed(Rest,target:2);
        r.Frames(Rest,Rest,Rest);
        Assert(r.V.Target==1,"First automatic confirmation");
        r.Frames(E.Left,E.Left,Rest,E.Left,E.Left);
        Assert(!r.V.Any,"No pre-confirm or one-rest arm");
        r.Frames(Rest,Rest,E.Left,E.Left);
        Assert(r.V.Any,"First press");
        var original=r.V.Version;
        r.Feed(E.Right,target:2);
        Assert(!r.V.Any && r.V.Target==0 && r.V.NeedConfirmation,"Target change");
        r.Frames(Rest,Rest,Rest);
        Request old=r.V.Confirmation!.Value;
        r.Feed(Rest,target:3);
        r.Frames(Rest,Rest,Rest,E.Right,E.Right);
        Assert(!r.S.Confirm(old) && !r.V.Any,"Stale candidate cannot confirm another target");
        var expired=r.V.Confirmation!.Value;
        r.Wait(Ticket.Deadline);
        Assert(!r.S.Confirm(expired),"Expired confirmation");
        r.Frames(Rest,Rest,Rest);
        var fresh=r.V.Confirmation!.Value;
        Assert(r.S.Confirm(fresh) && !r.S.Confirm(fresh),"Single confirmation");
        r.Frames(E.Right,E.Right);
        Assert(!r.V.Any,"No inherited natural");
        r.Frames(Rest,Rest,E.Right,E.Right);
        var current=r.V;
        Assert(current.RightOwner!=null,"Works after explicit confirmation");
        r.S.Submit(FrameAt(original,10000,r.At,Missing));
        Assert(r.V==current,"Old callback ignored");
        r.S.Submit(FrameAt(current.Version,++r.N,r.At+1,Rest));
        Assert(!r.V.Any && r.V.Reason==Cause.InvalidFrame,"Future timestamp");
        using var other=new Rig();
        other.S.Submit(FrameAt(original,777,other.At+1,E.Right));
        Assert(other.V.Target==1 && other.V.Version.Run!=original.Run,"Different run");
    }

    private static void Blinks()
    {
        foreach(var mode in Modes)
        foreach(var first in new[]{E.Left,E.Right}) {
            E second=first==E.Left?E.Right:E.Left;
            E[][] inputs=[
                [Veto,Veto,second,second],[first,Veto,second,second],[first,Veto,first,first],
                [first,second,second],[first,Reject,second],[first,Reject,first],
                [first,Rest,second],[first,Veto,Rest,first,first],[Reject,Reject,Rest,Rest],
                [first,Missing,second,second],[first,Rest,Rest,Veto],[Veto,Reject,first,first]
            ];
            foreach(var items in inputs) {
                using var rig=new Rig(Pair(mode,mode));
                rig.Frames(items);
                Assert(rig.V.Changes==0,"Blink, loss, one-sided noise or reversal");
            }
            // A tentative side has not spent the prior relaxed state. The next
            // action still needs two fresh, consecutive results after the gap.
            foreach(var gap in new[]{Reject,Rest})
            foreach(var next in new[]{first,second}) {
                using var rig=new Rig(Pair(mode,mode));
                rig.Frames(first,gap,next);
                Assert(rig.V.Changes==0,"No joining across a gap");
                rig.Feed(next);
                Assert(rig.V.Changes==1 && rig.V.Last is {Down:true} hit &&
                    hit.Eye==(next==E.Left?Intent.Left:Intent.Right),"Fresh pair after uncertain onset");
                rig.Frames(Reject,next,next,Rest,next,next);
                Assert(rig.V.Changes<3 && rig.V.Light==None,"No repeat without two new rests");
            }
            using var r=new Rig(Pair(mode,mode));
            r.Frames(Reject,first,first,second,second,second);
            Assert(r.V.Any==(mode==Toggle) && r.V.Changes==(mode==Toggle?1:2),"No takeover");
            r.Frames(Veto,Rest,first,first);
            Assert(r.V.Changes==(mode==Toggle?1:2),"Rearm requires relaxation");
            r.Frames(Rest,Rest,second,second);
            Assert(r.V.Last?.Eye==(second==E.Left?Intent.Left:Intent.Right),"Rapid side switch after rest");
        }
        using var one=new Rig(Plan.Empty.Set(Intent.Left,new(A,true,Hold)));
        one.Frames(E.Right,E.Right,E.Left,E.Left);
        Assert(one.V.Changes==0,"Disabled eye cannot transfer");
        one.Frames(Rest,Rest,E.Left,E.Left,Reject);
        Assert(!one.V.Any && one.V.Last?.Cause==Cause.Conflict,"Reject cancels hold");
        one.Frames(Rest,Rest,E.Left,E.Left,Veto);
        Assert(!one.V.Any && one.V.Last?.Cause==Cause.Conflict,"Veto cancels hold");
        using var quiet=new Rig();
        for(int i=0;i<12;i++) quiet.Feed(Reject);
        quiet.Frames(E.Left,E.Left);
        Assert(!quiet.V.Any,"Long hesitation");
        using var pending=new Rig();
        pending.Feed(E.Left);
        for(int i=0;i<10;i++) pending.Feed(Reject);
        pending.Frames(E.Left,E.Left);
        Assert(pending.V.Changes==0,"A late undecided result cannot revive old relaxation");
    }

    private static void Timing()
    {
        var plan=Pair().Set(Intent.Left,new(A,true,Hold,60));
        using var r=new Rig(plan);
        r.Feed(E.Left);
        r.Feed(E.Left,70_000,40_000);
        Assert(!r.V.Any && r.V.Light==Intent.Left,"Not decision time");
        r.Wait(5_000);
        Assert(!r.V.Any,"No delayed auto fire");
        r.Feed(E.Left,5_000,20_000);
        Assert(r.V.Any,"Exact capture delay");
        r.Feed(Rest);
        Assert(!r.V.Any && r.V.Last?.At==r.At,"No release delay");
        using var interrupted=new Rig(plan);
        interrupted.Frames(E.Left,Reject,E.Left,E.Left,E.Left);
        Assert(!interrupted.V.Any && interrupted.V.Light==Intent.Left,"Restart output delay only");
        interrupted.Feed(E.Left);
        Assert(interrupted.V.Any && interrupted.V.Changes==1,"Delay counted from new onset");
        r.Frames(Rest,E.Left,E.Left,E.Left,Veto,E.Left,E.Left,E.Left,E.Left);
        Assert(r.V.Changes==2,"Veto during delay");
        using var slow=new Rig(Pair().Set(Intent.Left,new(A,true,Hold,1000)));
        for(int i=0;i<50;i++) slow.Feed(E.Left);
        Assert(!slow.V.Any,"One second delay before");
        slow.Feed(E.Left);
        Assert(slow.V.Any,"One second delay at");
        foreach(int ms in new[]{1,25,200}) {
            using var t=new Rig(Pair().Set(Intent.Left,new(A,true,Tap,0,ms)));
            t.Feed(E.Left);
            t.Feed(E.Left,30_000,10_000);
            long until=t.At+ms*1000L;
            Assert(t.V.LeftOwner?.TapUntil==until,"Pulse starts at admission");
            while(t.At+30_000<until) t.Feed(Rest,30_000);
            t.Wait(until-t.At-1);
            Assert(t.V.Any,"Never early");
            t.Wait(1);
            Assert(!t.V.Any && t.V.Last?.At==until && t.V.Last?.Cause==Cause.TapEnd,"Exact expiry");
        }
        using var held=new Rig(Pair().Set(Intent.Left,new(A,true,Tap,0,200)));
        held.Frames(E.Left,E.Left);
        long start=held.At;
        held.Frames(Rest,Rest,E.Left,E.Left,E.Left);
        Assert(held.V.LeftOwner?.TapUntil==start+200_000,"No renewal");
        for(int i=0;i<12;i++) held.Feed(E.Left);
        Assert(!held.V.Any && held.V.Changes==2,"No deferred pulse");
        held.Frames(Rest,Rest,E.Left,E.Left);
        Assert(held.V.Changes==3,"No cooldown");
        held.S.Interrupt(Cause.ReleasedAll);
        Assert(!held.V.Any,"Tap interrupted");
        using var cross=new Rig(Pair().Set(Intent.Left,new(A,true,Tap,0,100)));
        cross.Frames(E.Left,E.Left,Rest,Rest,Rest,E.Left,E.Left,E.Left);
        Assert(cross.V.Changes==2,"A tap started during prior pulse cannot be posted later");
    }
    private static void Cover()
    {
        foreach(var mode in Modes) {
            using var r=new Rig(Pair(mode,Toggle));
            r.Frames(E.Left,E.Left);
            var owner=r.V.LeftOwner;
            r.Cover();
            long until=r.At+300_000;
            Assert(r.V.CoverUntil==until,"Cover starts");
            r.Cover();
            if(mode==Tap) {
                Assert(!r.V.Any && r.V.Last?.Cause==Cause.TapEnd,"Tap ends under cover");
                continue;
            }
            Assert(r.V.CoverUntil==until,"Cannot extend");
            r.Frames(E.Left,E.Left);
            Assert(r.V.LeftOwner==owner && r.V.Changes==1 && r.V.CoverUntil==0,"Same hold recovery");
            r.Cover();
            r.Frames(E.Right,E.Right);
            Assert(r.V.RightOwner==null && r.V.Any==(mode==Toggle),"No transfer after cover");
            r.Frames(Rest,Rest,E.Right,E.Right);
            Assert(r.V.RightOwner!=null,"New action after cover");
        }
        using var release=new Rig();
        release.Frames(E.Left,E.Left);
        release.Cover();
        release.Feed(Rest);
        Assert(!release.V.Any && release.V.Last?.At==release.At,"First relaxed recovery");
        using var canceled=new Rig();
        canceled.Feed(E.Left);
        canceled.Cover();
        canceled.Frames(E.Left,E.Left,E.Left);
        Assert(canceled.V.Changes==0,"No carry-in");
        foreach(int ms in new[]{0,300,2000}) {
            using var r=new Rig(Pair(Toggle,Hold) with {Safety=new(ms,30)});
            r.Frames(E.Left,E.Left,Rest,Rest,E.Right,E.Right);
            r.Cover(30_000,10_000);
            long expected=r.At-10_000+1000L*ms;
            if(ms>0) {
                while(r.At+30_000<expected) r.Cover(30_000);
                r.Wait(expected-r.At-1);
                Assert(r.V.CoverUntil==expected && r.V.LeftOwner!=null && r.V.RightOwner!=null,"Capture deadline");
                r.Wait(1);
            }
            Assert(!r.V.Any && r.V.Reason==Cause.CoveredTooLong,"Release all on expiry");
            r.Frames(E.Left,E.Left);
            Assert(!r.V.Any,"No silent re-press");
        }
        using var gap=new Rig(Pair(Toggle,Toggle));
        gap.Frames(E.Left,E.Left);
        gap.Cover();
        gap.Wait(100_000);
        Assert(!gap.V.Any && gap.V.Reason==Cause.Expired,"Cover cannot mask stalled worker");
        using var switched=new Rig();
        switched.Frames(E.Right,E.Right);
        switched.Feed(Reject,target:9,sight:Sight.Covered);
        Assert(!switched.V.Any && switched.V.Target==0,"Untrusted cover");
    }

    private static void Mouse()
    {
        foreach(int seconds in new[]{1,30,120}) {
            var plan=new Plan(new(ML,true,Toggle),new(MR,true,Toggle),new(300,seconds));
            using var r=new Rig(plan);
            r.Frames(E.Left,E.Left);
            long limit=r.At+seconds*1_000_000L;
            r.Frames(Rest,Rest,E.Right,E.Right);
            Assert(r.V.LeftOwner?.MouseUntil==limit && r.V.RightOwner?.MouseUntil==limit+80_000,"Independent limits");
            while(r.At+35_000<limit) r.Feed(Rest,35_000);
            r.Wait(limit-r.At-1);
            Assert(r.V.Any,"Mouse not early");
            r.Wait(1);
            Assert(!r.V.Any && r.V.Reason==Cause.MouseTimeout && r.V.Changes==4,"First timeout clears both");
            r.Frames(E.Right,E.Right);
            Assert(!r.V.Any,"Requires new rest after timeout");
        }
        using var other=new Rig(new(new(ML,true,Hold),new(MR,true,Toggle),new(300,1)));
        other.Frames(E.Left,E.Left,Rest,Rest,E.Right,E.Right);
        for(int i=0;i<48;i++) other.Feed(Rest);
        Assert(other.V.RightOwner!=null,"Released left deadline gone");
        other.Frames(Rest,Rest);
        Assert(!other.V.Any && other.V.Reason==Cause.MouseTimeout,"Right own deadline");
        using var key=new Rig(new(new(A,true,Toggle),new(new(BindingKind.Mouse,"Middle"),true,Toggle),new(300,1)));
        key.Frames(E.Left,E.Left,Rest,Rest,E.Right,E.Right);
        for(int i=0;i<80;i++) key.Feed(Rest);
        Assert(key.V.LeftOwner!=null && key.V.RightOwner!=null,"No unintended cap");
    }

    private static void Changes()
    {
        using var r=new Rig();
        r.Frames(E.Left,E.Left);
        var held=r.V;
        var collision=held.Plan.Set(Intent.Left,new(B,true));
        Assert(!r.S.Apply(held.Version,collision) && r.V==held,"Conflict leaves original");
        Assert(r.S.Apply(held.Version,held.Plan) && r.V==held,"No-op retains owner");
        Assert(r.S.Apply(held.Version,held.Plan.Set(Intent.Left,new(MR,true))) &&
            !r.V.Any && r.V.Last?.Key==A && r.V.Last?.Version==held.Version &&
            r.V.Last?.Cause==Cause.Rebound,"Rebind releases original");
        Assert(!r.S.Apply(held.Version,held.Plan),"Outdated edit");
        r.Frames(Rest,Rest,Rest,E.Left,E.Left);
        Assert(!r.V.Any && r.S.Confirm(r.V.Confirmation!.Value),"Explicit reconfirmation");
        r.Frames(Rest,Rest,E.Left,E.Left);
        Assert(r.V.LeftOwner?.Key==MR,"New binding");
        var old=FrameAt(r.V.Version,++r.N,r.At,E.Left);
        r.S.Interrupt(Cause.ReleasedAll);
        r.S.Submit(old);
        r.Frames(E.Left,E.Left);
        Assert(!r.V.Any && r.V.Target==1,"Manual fence");
        r.Frames(Rest,Rest,E.Left);
        r.S.Interrupt(Cause.ReleasedAll);
        r.Frames(E.Left,E.Left);
        Assert(!r.V.Any,"Candidate canceled");
        r.S.Interrupt(Cause.Paused);
        var stopped=r.V.Version;
        r.S.Interrupt(Cause.ReleasedAll);
        Assert(r.V.Phase==Phase.Paused && !r.S.Resume(stopped) && r.S.Resume(r.V.Version),"Pause survives release");
        r.Frames(Rest,Rest,Rest,E.Left,E.Left);
        Assert(!r.V.Any && r.V.NeedConfirmation,"No automatic recovery after pause");
        r.S.Interrupt(Cause.FocusLost);
        Assert(r.V.Phase==Phase.Paused && r.V.Confirmation==null,"No stale confirmation");
    }

    private static void Safety()
    {
        foreach(var mode in Modes)
        foreach(var cause in new[]{Cause.FocusLost,Cause.Paused,Cause.TargetLost,Cause.ReleasedAll,Cause.Closed,
            Cause.Device,Cause.Worker,Cause.Channel,Cause.Control}) {
            using var r=new Rig(Pair(mode,mode));
            r.Frames(E.Left,E.Left);
            var before=r.V;
            var phones=new SimulatedInputs();
            phones.Set(ExamplePhone.Xiaomi,A,true);
            phones.Set(ExamplePhone.Samsung,A,true);
            Assert(phones.Read(r.S,A) is {FaceHolders:1,Xiaomi:true,Samsung:true,Down:true},"Three holders");
            if(cause==Cause.Closed) r.S.Dispose();
            else r.S.Interrupt(cause);
            Assert(!r.V.Any && r.V.Reason==cause && r.V.Changes==2 &&
                r.V.Last?.Holder==before.LeftOwner?.Id && r.V.Last?.Cause==cause,"Balanced safety release");
            Assert(phones.Read(r.S,A) is {FaceHolders:0,Xiaomi:true,Samsung:true,Down:true},"Keep phones");
            phones.Set(ExamplePhone.Xiaomi,A,false);
            Assert(phones.Read(r.S,A).Down,"Keep second phone");
            phones.Set(ExamplePhone.Samsung,A,false);
            Assert(!phones.Read(r.S,A).Down,"Only final release up");
            var late=FrameAt(before.Version,++r.N,r.At+1,E.Left);
            r.At+=1;
            r.S.Submit(late);
            r.S.Interrupt(Cause.ReleasedAll);
            r.Frames(E.Left,E.Left);
            Assert(r.V.Changes==2 && !r.V.Any,"Old results and repeated release");
            if(cause is Cause.Device or Cause.Worker or Cause.Channel or Cause.Control or Cause.Closed)
                Assert(!r.S.Resume(r.V.Version),"Cannot resume failed stream");
        }
        using var stalled=new Rig(Pair(Toggle,Hold));
        stalled.Frames(E.Left,E.Left,Rest,Rest,E.Right,E.Right);
        stalled.Wait(99_999);
        Assert(stalled.V.Any,"Fresh until expiry");
        stalled.Wait(1);
        Assert(stalled.V.Reason==Cause.Expired && !stalled.V.Any,"No further frames");
        for(int i=0;i<24;i++) {
            stalled.At+=100_000;
            stalled.S.Pulse(stalled.V.Version);
        }
        Assert(stalled.V.Phase==Phase.Faulted && stalled.V.Reason==Cause.NoProgress,"UI cannot fake progress");
        using var freeze=new Rig();
        freeze.Frames(E.Left,E.Left);
        freeze.Wait(500_000);
        Assert(freeze.V.Phase==Phase.Faulted && freeze.V.Reason==Cause.Heartbeat && !freeze.V.Any,"Fault priority");
        using var deadUI=new Rig();
        deadUI.Frames(E.Left,E.Left);
        for(int i=0;i<25;i++) {
            deadUI.At+=20_000;
            deadUI.S.Submit(FrameAt(deadUI.V.Version,++deadUI.N,deadUI.At,E.Left));
        }
        Assert(deadUI.V.Reason==Cause.Heartbeat && !deadUI.V.Any,"Frames cannot fake heartbeat");
        using var reverse=new Rig();
        reverse.Frames(E.Left,E.Left);
        reverse.Wait(-1);
        Assert(!reverse.V.Any && reverse.V.Reason==Cause.Clock,"Clock regression");
        using var same=new Rig(Pair(Tap));
        same.Frames(E.Left,E.Left);
        same.At+=25_000;
        same.S.Interrupt(Cause.Device);
        Assert(!same.V.Any && same.V.Last?.Cause==Cause.Device,"Fault at tap deadline");
    }

    private static void BadData()
    {
        Func<Frame,Frame>[] bad=[
            f=>f with {Key=f.Key with {Run=2}}, f=>f with {Key=f.Key with {Slot=3}},
            f=>f with {Key=f.Key with {Source=f.Key.Source-1}}, f=>f with {Key=f.Key with {Capture=1}},
            f=>f with {Key=f.Key with {ArrivalUs=f.Key.ArrivalUs-20_000}}, f=>f with {Key=f.Key with {ArrivalUs=0}},
            f=>f with {Key=f.Key with {ArrivalUs=f.Key.ArrivalUs+1}},
            f=>f with {Sight=Sight.Lost},f=>f with {Sight=Sight.Unreliable},f=>f with {Sight=Sight.Unknown},
            f=>f with {Target=0}, f=>f with {Target=999},
            f=>f with {Scores=default},f=>f with {Scores=f.Scores with {Left=double.NaN}},
            f=>f with {Scores=f.Scores with {Relax=double.PositiveInfinity}},
            f=>f with {Scores=f.Scores with {Right=1.1}},f=>f with {Scores=f.Scores with {None=.9}} ];
        foreach(var inject in bad) {
            using var r=new Rig(Pair(Toggle,Hold));
            r.Frames(E.Left,E.Left,Rest,Rest,E.Right,E.Right);
            var before=r.V;
            r.At+=20_000;
            r.S.Submit(inject(FrameAt(before.Version,++r.N,r.At,E.Right)));
            Assert(!r.V.Any && r.V.Changes==4 && r.V.Version!=before.Version && r.V.Target==0,"Invalid data");
        }
        using var age=new Rig();
        age.At+=110_000;
        var f=FrameAt(age.V.Version,++age.N,age.At-100_000,E.Left);
        age.S.Submit(f);
        Assert(!age.V.Any && age.V.Reason==Cause.Expired,"Late cannot extend old state");
        using var old=new Rig(ready:false);
        old.At+=101_000;
        old.S.Submit(FrameAt(old.V.Version,++old.N,old.At-100_000,Rest));
        Assert(old.V.Reason==Cause.InvalidFrame,"Overage initial result");
    }
    private static void Sweep()
    {
        // Compare the default clicks with the free-light path on each valid frame.
        // Separately check hold and rearming rules without consulting that latch.
        E[] choices=[Rest,Veto,Reject,E.Left,E.Right];
        for(int code=0;code<15625;code++) {
            using var test=new Rig();
            using var taps=new Rig(Plan.DefaultTaps);
            var lamps=new Signals();
            for(long i=4;i<=5;i++) {
                long at=taps.At-(5-i)*20_000;
                lamps.Receive(new(1,i,at,i,(int)(i%3)),at,Rest);
            }
            int index=code,rests=2;
            bool armed=true;
            E prior=Rest;
            for(int step=0;step<6;step++) {
                E e=choices[index%5];
                index/=5;
                long count=test.V.Changes;
                test.Feed(e);
                var frame=taps.Feed(e);
                int priorStarts=lamps.Starts;
                var expected=lamps.Receive(frame.Key,taps.At,e);
                var current=taps.V;
                Assert(current.Light==expected.Side && test.V.Light==expected.Side,
                    "Same visible side as the original trial");
                Assert((current.Changes+1)/2==lamps.Starts &&
                    (priorStarts==lamps.Starts || current.Last is {Down:true} hit &&
                        hit.Eye==expected.Side && hit.At==taps.At),"One default click per lamp start");
                View v=test.V;
                Assert(v.Changes<=count+1 && (v.LeftOwner==null || v.RightOwner==null),"No same-frame transfer");
                if(v.Changes>count && v.Last!.Value.Down) {
                    Assert(armed && e==prior && (e==E.Left && v.LeftOwner!=null ||
                        e==E.Right && v.RightOwner!=null),"Two confirmed frames, no re-trigger");
                    armed=false;
                }
                if(e==Veto || e is E.Left or E.Right && prior is E.Left or E.Right && prior!=e) armed=false;
                if(e==Rest) {
                    if(++rests>=2) armed=true;
                } else rests=0;
                if(v.Any) Assert(v.LeftOwner!=null?e==E.Left:e==E.Right,"Hold follows clear evidence");
                prior=e;
            }
        }
        Console.WriteLine("MATRIX 15625 six-frame sequences, 93750 free-light comparisons, default taps and hold");
    }

    private static void Soak()
    {
        using var sim=new Rig(Pair(Hold,Toggle));
        long start=sim.At;
        for(int n=0;n<45_000;n++) {
            sim.Frames(E.Left,E.Left,E.Left,E.Left,Rest,Rest,E.Right,E.Right,E.Right,Rest,Rest,
                Veto,E.Left,E.Right,Rest,Rest);
            if(n%2==1 && sim.V.Any) throw new Exception("Owner leaked");
        }
        Assert(sim.At-start==14_400_000_000L && sim.V.Changes==135_000 && !sim.V.Any &&
            sim.S.History(135_000-64)==null && sim.S.History(135_000-63)!=null,"Four hours and bounded history");
        for(long i=sim.V.Changes-63;i<=sim.V.Changes;i++)
            Assert(sim.S.History(i)?.Sequence==i,"Ring sequence");
        Console.WriteLine("VIRTUAL 4h, 720000 frames, 135000 contributions and releases");
    }

    private static void Independent()
    {
        // No dispatcher pump or polling of session time while waiting for the timer.
        foreach(int ms in new[]{1,25,200,0}) {
            using var s=new Session();
            long number=0,at=0;
            var plan=ms==0?Pair():Pair().Set(Intent.Left,new(A,true,Tap,0,ms));
            Assert(s.Apply(s.Read().Version,plan) && s.Resume(s.Read().Version),"Real clock start");
            void FeedLive(E state) {
                var version=s.Read().Version;
                s.Pulse(version);
                long stamp;
                do { stamp=Session.Micros(); } while(stamp<=at);
                at=stamp;
                s.Submit(FrameAt(version,++number,at,state));
            }
            Thread.Sleep(2);
            for(int i=0;i<5;i++) FeedLive(Rest);
            FeedLive(E.Left);
            FeedLive(E.Left);
            var down=s.History(1)??throw new Exception("Live press missing");
            long due=ms==0?at+Ticket.Deadline:down.At+1000L*ms;
            if(ms==200) {
                while(Session.Micros()<due-55_000) {
                    Thread.Sleep(15);
                    FeedLive(Rest);
                }
            }
            Thread.Sleep(ms==0?155:115);
            var up=s.History(2)??throw new Exception("Live release missing");
            Assert(!s.Read().Any && up.Holder==down.Holder && !up.Down &&
                up.Cause==(ms==0?Cause.Expired:Cause.TapEnd) && up.At>=due &&
                up.At-due<100_000,"Independent deadline");
            Console.WriteLine($"TIMER mode={up.Cause} ms={(ms==0?100:ms)} delayUs={up.At-due} precise={s.Precise}");
        }
    }

    private static void Race()
    {
        for(int i=0;i<100;i++) {
            var r=new Rig(Pair(Toggle,Tap));
            r.Frames(E.Left,E.Left,Rest,Rest,E.Right);
            r.At+=10_000;
            var old=r.V.Version;
            Frame late=FrameAt(old,++r.N,r.At,E.Right);
            Parallel.Invoke(
                ()=>r.S.Interrupt(Cause.ReleasedAll), ()=>r.S.Submit(late),
                ()=>r.S.Apply(old,Plan.Empty), ()=>r.S.Tick(), ()=>r.S.Dispose());
            Assert(!r.V.Any && r.V.Phase==Phase.Closed && r.V.Changes is 2 or 4,"Concurrent stop");
            for(long k=1;k<=r.V.Changes;k++) {
                var change=r.S.History(k)!.Value;
                if(!change.Down) continue;
                Assert(Enumerable.Range(1,(int)r.V.Changes).Select(n=>r.S.History(n)!.Value)
                    .Count(c=>!c.Down && c.Holder==change.Holder && c.Key==change.Key && c.Eye==change.Eye)==1,
                    "Concurrent exactly-once release");
            }
            r.Dispose();
        }
    }

    internal static void Run()
    {
        Test("145 keys x 2 sides x 3 modes",Catalog);
        Test("target and versions",Admission);
        Test("blink, conflict, rearm",Blinks);
        Test("delay, pulse, repeat",Timing);
        Test("cover, recovery and loss",Cover);
        Test("independent mouse limits",Mouse);
        Test("edit and manual release",Changes);
        Test("faults and three holders",Safety);
        Test("missing, replay and malformed",BadData);
        Test("exhaustive",Sweep);
        Test("long virtual clock",Soak);
        Test("stop vs submit races",Race);
        Test("wall clock without UI",Independent);
    }
}
