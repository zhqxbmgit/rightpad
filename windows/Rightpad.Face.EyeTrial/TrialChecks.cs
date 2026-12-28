using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Demonstration;
using Rightpad.Face.GameCheck;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private void Click(string id)
    {
        Require(buttons[id].IsEnabled,"Disabled "+id);
        buttons[id].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private void Shot(string? name,int width=1480,int height=830)
    {
        Require(!PairWindow.Claimed && fixture!=null && PresentationSource.FromVisual(this)==null,"No real rendering");
        Size size=new(width,height);
        Fit(size);
        Measure(size);
        Arrange(new Rect(size));
        UpdateLayout();
        Require(!buttons.ContainsKey("left") && !buttons.ContainsKey("sample") && buttons["release"].IsEnabled,
            "No artificial input");
        var bounds=new List<Rect>();
        foreach(var (id,b) in buttons) {
            Rect rect=new(b.TranslatePoint(default,this),b.RenderSize);
            Require(rect.Width>=72 && rect.Height>=48 && rect.Left>=0 && rect.Right<=width &&
                rect.Top>=0 && rect.Bottom<=height && AutomationProperties.GetName(b).Length>0,
                $"Control {id} {rect}");
            Require(bounds.All(other=>Rect.Intersect(other,rect) is not {Width:>0,Height:>0}),"Overlap "+id);
            bounds.Add(rect);
        }
        if(name==null) return;
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(this);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=new FileStream(name+".png",FileMode.CreateNew);
        encoder.Save(file);
    }

    private static void WaitFor(Func<bool> done,int seconds)
    {
        long deadline=Session.Micros()+seconds*1_000_000L;
        var frame=new DispatcherFrame();
        var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        poll.Tick+=(_,_)=>{if(done() || Session.Micros()>deadline) frame.Continue=false;};
        poll.Start();
        try {Dispatcher.PushFrame(frame);}
        finally {poll.Stop();}
        Require(done(),"Progress timeout");
    }

    private static void Drawing(byte[] art,bool stall)
    {
        using var panel=new Panel(art);
        try {
            panel.Shot(null);
            panel.Click("power");
            WaitFor(()=>panel.state==State.Done || panel.rendered.Target!=0,35);
            Require(panel.live!=null && panel.state==State.Active && panel.first!=0,"Drawing recognition "+panel.fault);
            if(stall) {
                Thread.Sleep(850);
            } else {
                panel.Click("key0");
                panel.Click("next");
                panel.Click("release");
                Require(panel.page==1 && panel.picker && !panel.session.Read().Any,"Release from picker");
                panel.Click("back");
                panel.Deactivate();
                Require(panel.session.Read().Phase==Phase.Paused,"Focus guard");
                long pause=Session.Micros();
                WaitFor(()=>Session.Micros()-pause>250_000,2);
                panel.Click("power");
                WaitFor(()=>panel.buttons.ContainsKey("confirm") || panel.state==State.Done,5);
                Require(panel.buttons.ContainsKey("confirm"),"Confirmation UI "+panel.fault);
                panel.Click("confirm");
                Require(panel.session.Read().Target!=0,"Target accepted");
                panel.Click("stop");
            }
            WaitFor(()=>panel.state==State.Done,15);
            Require(!panel.loop.IsEnabled && panel.live==null && !panel.session.Read().Any && !panel.PowerButton.IsEnabled &&
                (stall?panel.fault=="watch" && !panel.buttons.ContainsKey("share"):panel.Reportable),
                "Drawing shutdown "+panel.fault);
            if(!stall) panel.Click("share");
            Require(!panel.shared && !Vision.Granted,"Fixture cannot submit");
            Console.WriteLine(stall?"PASS independent watchdog":"PASS drawing CPU, pause, confirm, cancel");
        }
        finally {panel.live?.Dispose();}
    }

    // The actual panel's untouched defaults, including accounting for a whole
    // pulse between two UI updates. Use no camera or classified personal data.
    private static void CheckDefaultTaps()
    {
        foreach(int step in new[]{16_667,20_000,25_000,33_333,40_000,50_000}) {
            long now=1_000_000,n=0;
            using var p=new Panel([],()=>now);
            var s=p.session;
            Require(p.rendered.Plan is {
                LeftEye:{Enabled:true,Key.Kind:BindingKind.Xbox,Key.Key:"A",Mode:Tap,DelayMs:0,TapMs:25},
                RightEye:{Enabled:true,Key.Kind:BindingKind.Xbox,Key.Key:"B",Mode:Tap,DelayMs:0,TapMs:25}
            } && s.Resume(s.Read().Version),"Default taps");
            p.state=State.Active;
            p.first=now;
            var lamps=new Signals();
            void Feed(string stream) {
                foreach(char e in stream) {
                    now+=step;
                    var key=new Ticket(1,++n,now,n,(int)(n%3));
                    Scores scores=e switch {
                        'N'=>new(.97,.01,.02,.98),'L'=>new(.04,.93,.03,.01),
                        'R'=>new(.03,.03,.94,.03),'?'=>new(.44,.28,.28,.40),
                        'X'=>new(.94,.03,.03,.01),_=>throw new InvalidDataException()
                    };
                    var version=s.Read().Version;
                    s.Pulse(version);
                    s.Submit(new(version,key,1,Sight.Visible,scores));
                    if(n<=3) continue; // Initial target acquisition
                    var expected=lamps.Receive(key,now,Decisions.Decide(scores));
                    var actual=s.Read();
                    Require(actual.Target==1 && actual.Light==expected.Side &&
                        (actual.Changes+1)/2==lamps.Starts,"Free-light agreement");
                }
                p.Render();
            }
            Feed("NNNNNNL?L");
            Require(p.downs==0,"No premature left tap");
            Feed("LLLLLLLNN");
            Require(p.downs==1 && p.presses[0]==1 && p.ups==1 &&
                s.History(1) is {Down:true,Eye:Left,Key.Key:"A"},"Left natural tap");
            Feed("R?R");
            Require(p.downs==1,"No premature right tap");
            Feed("RRRRRRRNN");
            Require(p.downs==2 && p.presses[1]==1 && p.ups==2 &&
                s.History(3) is {Down:true,Eye:Right,Key.Key:"B"},"Right natural tap");
            Feed("LXLLNNRXRRNNLRRNNRLLNN");
            Require(p.downs==2 && p.ups==2,"Veto and direct reversal");
            Feed("L?LLNNLLNNR?RRNNRRNN");
            Require(p.downs==6 && p.ups==6 && p.presses[0]==3 && p.presses[1]==3 &&
                !s.Read().Any && !Vision.Granted,"Consecutive relaxed taps");
            Require(s.Comparison is {LeftStarts:3,RightStarts:3,Matched:6,Blocked:0,OtherStarts:0,
                ActionOnly:0,Losses:0,Changed:false},"Simultaneous default comparison");
        }
        Console.WriteLine("PASS free-light default taps, both sides, 6 frame intervals, veto and rearm");
    }

    private static void CheckComparison(string folder)
    {
        foreach(bool expire in new[]{false,true}) {
            long now=1_000_000,n=0;
            using var p=new Panel([],()=>now);
            var s=p.session;
            p.state=State.Active;
            p.first=now;
            Require(s.Resume(s.Read().Version),"Comparison start");
            void Feed(string stream) {
                foreach(char c in stream) {
                    now+=25_000;
                    var v=s.Read();
                    s.Pulse(v.Version);
                    Scores scores=c switch {
                        'N'=>new(.97,.01,.02,.98),'L'=>new(.04,.93,.03,.01),
                        'R'=>new(.03,.03,.94,.03),'!'=>default,_=>throw new InvalidDataException()
                    };
                    s.Submit(new(v.Version,new(1,++n,now,n,(int)(n%3)),c=='!'?0:1,
                        c=='!'?Sight.Unreliable:Sight.Visible,scores));
                }
                p.Render();
            }
            Feed("NNNNNNLLNN");
            if(expire) {now+=Ticket.Deadline;s.Tick();}
            else Feed("!");
            Require(s.Read().Target==0 && !s.Read().Any,"Gap releases");
            Feed("NNNNNRR");
            Require(s.Read().Confirmation!=null && p.downs==1 &&
                s.Comparison is {LeftStarts:1,RightStarts:1,Matched:1,Blocked:1,Losses:1},
                "Only the old lamp starts during confirmation");
            p.Click("confirm");
            Feed("RR");
            Require(p.downs==1 && !s.Read().Any,"No replay after confirmation");
            Feed("NNRRNNLN");
            p.Deactivate();
            now+=1_187_000;
            p.Stop();
            var a=s.Comparison;
            now+=3_000_000; // Waiting for clean child exit is not user pause time.
            p.End();
            Require(p.Reportable && !p.shared && p.downs==2 && p.ups==2 && s.Comparison==a &&
                a is {LeftStarts:1,RightStarts:2,Matched:2,Blocked:1,OtherStarts:0,ActionOnly:0,
                    Losses:1,SearchUs:150_000,ConfirmUs:100_000,PausedUs:1_187_000,Frames:24,
                    LeftRuns:2,RightRuns:2,LeftPairs:1,RightPairs:2,Changed:false} &&
                a.Expiries==(expire?1:0) && a.ReadyUs+a.SearchUs+a.ConfirmUs+a.PausedUs==p.elapsed,
                "Distinct times, two matched presses and one withheld lamp");
            if(!expire) {
                Require(p.ResultLine()=="RESULT seconds=1 left=1 right=1 longestMs=25,25 releases=2"+
                    " lamps=1,2 matches=2 gated=1 other=0,0 losses=1,0 ms=450,150,100,1187"+
                    " frames=24 runs=2,2 pairs=1,2 changed=0","Comparison schema");
                p.Shot(null,780,510);
                p.Shot(Path.Combine(folder,"06-result"));
            }
            p.Click("share");
            Require(!p.shared && !Vision.Granted,"No automatic or simulated disclosure");
        }
        Console.WriteLine("PASS same-frame comparison, gap and expiry, confirmation, no replay, stop, private totals");
    }

    internal static void Verify(string folder)
    {
        Require(!PairWindow.Claimed && !Vision.Granted && Camera.Program.TailCaptureLimit==360,"Offline gate");
        GuideChecks(folder);
        FreeChecks(folder);
        CheckDefaultTaps();
        CheckComparison(folder);
        long now=1_000_000,n=0;
        using(var p=new Panel([],()=>now)) {
            void Snap(string id) {p.Shot(null,780,510);p.Shot(Path.Combine(folder,id));}
            Snap("01-ready");
            Require(p.buttons["power"].IsEnabled && !p.StopButton.IsEnabled,"Idle");
            p.Click("key0");
            Require(!p.buttons["bindB"].IsEnabled,"Reservation");
            p.Click("back");
            p.Click("limits");
            Require(!p.buttons.ContainsKey("fieldCover"),"No unsupported cover");
            p.Click("cancel");
            // Keep explicit coverage for the two optional non-tap modes.
            p.Click("modeHold");
            p.Click("side1");
            p.Click("modeToggle");
            p.Click("side0");
            p.state=State.Active;
            p.first=now;
            var s=p.session;
            Require(s.Resume(s.Read().Version),"Start");
            void Feed(Evidence value,int repeat) {
                for(int i=0;i<repeat;i++) {
                    now+=25_000;
                    var v=s.Read();
                    s.Pulse(v.Version);
                    Scores score=value switch {
                        Evidence.Rest=>new(.97,.01,.02,.98),
                        Evidence.Left=>new(.04,.93,.03,.01),
                        Evidence.Right=>new(.03,.03,.94,.03),
                        _=>new(.94,.03,.03,.01)
                    };
                    s.Submit(new(v.Version,new(1,++n,now,n,(int)(n%3)),1,
                        value==Evidence.Missing?Sight.Lost:Sight.Visible,score));
                }
                p.Render();
            }
            Feed(Evidence.Rest,6);
            Feed(Evidence.Left,1);Feed(Evidence.Veto,2);Feed(Evidence.Right,2);
            Require(!s.Read().Any && s.Read().Changes==0,"Blink rejected");
            Feed(Evidence.Rest,3);
            Feed(Evidence.Right,5);Feed(Evidence.Rest,3);
            Feed(Evidence.Left,50);
            Require(s.Read() is {LeftOwner.Mode:Hold,RightOwner.Mode:Toggle},"Hold and lock");
            Snap("02-hold");
            Feed(Evidence.Rest,3);
            p.Click("binding");
            Snap("03-picker");
            p.Click("back");
            Feed(Evidence.Missing,1);
            Require(!s.Read().Any,"Lost");
            Feed(Evidence.Rest,4);
            Snap("04-confirm");
            var stale=p.buttons["confirm"];
            Feed(Evidence.Missing,1);
            Feed(Evidence.Rest,4);
            stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(s.Read() is {Target:0,Confirmation:not null},"Expired confirmation was consumed");
            p.Click("confirm");
            Feed(Evidence.Rest,3);
            Feed(Evidence.Left,2);
            p.Click("release");
            Feed(Evidence.Left,5);
            Require(!s.Read().Any,"No replay");
            p.Click("modeTap");
            Require(s.Read().Phase==Phase.Paused,"Mode changes release");
            p.Click("limits");
            p.Click("fieldTapLength");
            Snap("05-timing");
            p.Click("cancel");
            Require(s.Resume(s.Read().Version),"Resume");
            Feed(Evidence.Rest,5);
            p.Click("confirm");
            Feed(Evidence.Rest,3);Feed(Evidence.Left,4);
            p.Stop();
            p.End();
            Require(p.Reportable && p.presses[0]==3 && p.presses[1]==1 && p.ups==4 &&
                p.longest[0]==1_225_000 && !p.shared && p.ResultLine().Contains(" releases=4 lamps=") &&
                s.Comparison.Changed,"Aggregate result");
            p.Shot(null);
            Require(!p.buttons["power"].IsEnabled,"No restart");
        }
        var drawing=DrawnFace.Create(PairWindow.Scratch);
        try {Drawing(drawing,false); Drawing(drawing,true); FreeDrawing(drawing);}
        finally {Array.Clear(drawing);}
        Console.WriteLine("PASS live handoff, two actions, summary gate, twelve renders");
    }
}
