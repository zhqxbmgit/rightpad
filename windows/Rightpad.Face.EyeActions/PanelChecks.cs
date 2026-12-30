using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Rightpad.Face.EyeActions.Checks;
using static Rightpad.Face.Validation.KeyDirectory;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private Rect Bounds(FrameworkElement e)=>new(e.TranslatePoint(default,this),e.RenderSize);

    private void CheckLayout(int width,int height,string? path=null)
    {
        var size=new Size(width,height);
        Fit(size);
        Measure(size);
        Arrange(new Rect(size));
        UpdateLayout();
        Assert(PresentationSource.FromVisual(this)==null,"Must stay offscreen");
        var areas=new Dictionary<string,Rect>();
        foreach(var (id,b) in buttons) {
            var rect=Bounds(b);
            Assert(rect.Left>=0 && rect.Right<=width && rect.Top>=0 && rect.Bottom<=height &&
                rect.Width>=72 && rect.Height>=48 &&
                !string.IsNullOrWhiteSpace(AutomationProperties.GetName(b)),
                $"Button bounds or name {id} {rect} at {width}x{height}");
            if(b.IsEnabled) {
                var hit=VisualTreeHelper.HitTest(this,new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2));
                Assert(hit!=null && (hit.VisualHit==b || b.IsAncestorOf(hit.VisualHit)),
                    $"Control obscured {id} at {width}x{height}");
            }
            foreach(var (name,other) in areas)
                if(Rect.Intersect(rect,other) is { Width:>0,Height:>0 })
                    throw new InvalidOperationException($"Overlap {id} {name} at {width}x{height}");
            areas.Add(id,rect);
        }
        Assert(buttons["release"].IsEnabled && areas["release"].Top>=Bounds(Body).Bottom,"Fixed footer");
        Assert(Bounds(cards[1]).Top-Bounds(cards[0]).Bottom==8,"Action gap");
        if(picker && page==0 && group==BindingKind.Xbox) {
            var a=areas["bindA"];
            Assert(areas["bindB"].Left-a.Right==8 && areas["bindLB"].Top-a.Bottom==8 &&
                areas["bindL3"].Top-areas["bindLB"].Bottom==8 &&
                a.Top-areas["typeXbox"].Bottom==8 && areas["next"].Top-areas["bindBack"].Bottom==8 &&
                a.Left==areas["typeXbox"].Left && areas["bindY"].Right==areas["typeMouse"].Right,
                $"Picker spacing {width}x{height} A={a} B={areas["bindB"]} LB={areas["bindLB"]} L3={areas["bindL3"]} "+
                $"Y={areas["bindY"]} tabs={areas["typeXbox"]} {areas["typeMouse"]} bottom={areas["next"]} {areas["bindBack"]}");
        }
        if(path==null) return;
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(this);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=new FileStream(path,FileMode.CreateNew);
        png.Save(file);
    }

    // Exercise the same dispatcher tick and one-shot deadlines as the EXE without creating
    // any windows or sending system input. In this check there are no manual Step() calls.
    private static void CheckClock()
    {
        using var live=new Panel();
        void Click(string name) {
            var btn=live.buttons[name];
            Assert(btn.IsEnabled,"Live control "+name);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void WaitFor(Func<bool> ready) {
            var frame=new DispatcherFrame();
            long limit=Session.Micros()+2_000_000;
            var poll=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(15)};
            poll.Tick+=(_,_)=>{if(ready() || Session.Micros()>=limit) frame.Continue=false;};
            poll.Start();
            try {Dispatcher.PushFrame(frame);}
            finally {poll.Stop();}
            Assert(ready() && PresentationSource.FromVisual(live)==null,"Live dispatcher progression");
        }
        live.CheckLayout(1480,830);
        if(live.buttons.ContainsKey("sample")) Click("sample");
        Click("modeHold");
        var release=live.buttons["release"];
        Click("power");
        WaitFor(()=>live.number>=7 && live.session.Read().Target==1);
        Click("left");
        WaitFor(()=>live.labels[0].Text=="按住中" && live.session.Read().LeftOwner!=null);
        Click("key0");
        Click("next");
        Assert(live.buttons["release"]==release,"Always the same release control");
        Click("release");
        Assert(!live.session.Read().Any && live.picker && live.page==1 && live.labels[0].Text=="已松开",
            "Live release does not close or reset the picker");
        Click("stop");
        Assert(!live.loop.IsEnabled && !live.started && !live.session.Read().Any,"Live loop stopped");
        Console.WriteLine("PASS live dispatcher, no window, press, page, release, stop");
    }

    internal static void Check(string folder)
    {
        long time=1_000_000;
        using var panel=new Panel(()=>time);
        View State()=>panel.session.Read();
        Button Get(string id)=>panel.buttons[id];
        static void Fire(Button btn)=>btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Click(string id) {
            var btn=Get(id);
            Assert(btn.IsEnabled,"Disabled "+id);
            Fire(btn);
        }
        void Steps(int n)
        {
            for(int i=0;i<n;i++) {
                long next=time+30_000;
                // Artificial sessions have no timer thread. Deliver deadlines
                // between UI refreshes on the same clock as the fake frames.
                for(long due=State().Due;time<due && due<next;due=State().Due) {
                    time=due;
                    panel.session.Tick();
                }
                time=next;
                panel.Step();
            }
        }
        void Snap(string label,int w=1480,int h=830)=>panel.CheckLayout(w,h,Path.Combine(folder,label+".png"));
        void Ready() {
            Click("power");
            Steps(6);
            if(State().Confirmation!=null) {Click("confirm");Steps(3);}
            Assert(State().Target==1 && State().Phase==Phase.Running,"New session ready");
        }

#if TCN_ACTIONS
        Snap("13-ready");
        Assert(State().Plan==Plan.DefaultTaps && State().Phase==Phase.Paused && !State().Any &&
            panel.SourceLabel.Text=="TCN 构造数据" && panel.DeviceLabel.Text=="无摄像头","TCN simulation identity");
        Ready();
        Click("left");
        Steps(2);
        Assert(!State().Any && State().Light==None,"No early click");
        Steps(1);
        Assert(State().LeftOwner is {Mode:Tap,Key.Key:"A"} && State().Light==Left,"TCN start");
        Steps(5);
        Assert(!State().Any && State().Changes==2 && State().Light==Left &&
            panel.labels[0].Text=="已单击" && panel.Duration.Text=="保持 25 毫秒","Lamp outlasts pulse");
        Snap("14-lit");
        Click("rest");
        Steps(3);
        Click("right");
        Steps(4);
        Assert(State().Changes==4 && State().Last is {Key.Key:"B",Cause:Cause.TapEnd},"Default right click");
        Click("stop");
        Click("key0"); Click("clear");
        Click("key1"); Click("clear");
        Click("side0");
#endif
        Snap("01-empty");
        Assert(!Get("enable0").IsEnabled && !Get("power").IsEnabled && !State().Any,"Opt-in only");
        Click("key0");
        var oldKey=Get("bindA");
        foreach(var (w,h) in new[]{(780,510),(1000,630),(1120,680),(1280,710),(1480,830),(1672,941),(1920,1080)}) {
            var before=State();
            Click("typeXbox");
            panel.CheckLayout(w,h);
            var cards=panel.Bounds(panel.Cards);
            var footer=panel.Bounds(Get("release"));
            var seen=new HashSet<FaceBinding>();
            foreach(var category in new[]{BindingKind.Xbox,BindingKind.Keyboard,BindingKind.Mouse}) {
                Click("type"+category);
                if(category==BindingKind.Keyboard) {
                    panel.CheckLayout(w,h);
                    for(int i=0;i<Groups.Length;i++) {
                        Click("group"+i);
                        Assert(panel.page==i,"Keyboard shortcut to group");
                        Click("groups");
                    }
                    Click("group0");
                }
                for(int p=0;p<Count(category);p++) {
                    panel.CheckLayout(w,h);
                    Assert(panel.Bounds(panel.Cards)==cards && panel.Bounds(Get("release"))==footer,
                        "Paging cannot move safety controls");
                    var keys=panel.buttons.Values.Select(b=>b.CommandParameter).OfType<FaceBinding>().ToArray();
                    Assert(keys.SequenceEqual(Page(category,p)) && keys.All(seen.Add),"Catalog pages");
                    if(category==BindingKind.Mouse) break;
                    Assert(Get("prev").IsEnabled==(p!=0) && Get("next").IsEnabled==(p+1<Count(category)),
                        "Page boundaries");
                    if(Get("next").IsEnabled) Click("next");
                }
                while(panel.buttons.ContainsKey("prev") && Get("prev").IsEnabled) Click("prev");
            }
            Assert(seen.Count==145 && seen.SetEquals(FaceBinding.All) && State()==before,"All choices, no effects");
        }
        Console.WriteLine("PASS catalog 145 unique keys, 7 sizes, 8 DIP gaps and stable footer");
        Click("typeXbox");
        Click("next");
        Fire(oldKey);
        Assert(panel.picker && State().Plan==Plan.Empty,"Discard stale command");
        Click("bindDpadLeft");
        Assert(!panel.picker && State().Plan.LeftEye is {Key.Key:"DpadLeft",Enabled:false},"No automatic enable");
        Click("binding");
        Assert(panel.page==1 && (string)Get("bindDpadLeft").Tag=="selected","Reopen on selected Xbox page");
        Snap("04-directions");
        Click("back");
        Click("key1");
        Click("next");
        Assert(!Get("bindDpadLeft").IsEnabled && AutomationProperties.GetName(Get("bindDpadLeft")).Contains("左眼占用"),
            "Disabled binding still reserved");
        Fire(Get("bindDpadLeft"));
        Assert(State().Plan.RightEye.Key==null && panel.picker,"Cannot take other binding");
        Click("typeKeyboard");
        Snap("05-keyboard");
        Click("group10");
        Click("bindNumpadEnter");
        Click("key1");
        Assert(panel.page==10 && panel.group==BindingKind.Keyboard,"Reopen keyboard group");
        Click("typeMouse");
        Snap("06-mouse");
        Click("clear");
        Click("key0");
        Click("clear");
        Assert(State().Plan==Plan.Empty,"Unbind clears");
        Click("sample");
        Assert(State().Plan is {LeftEye:{Enabled:true,Mode:Tap},RightEye:{Enabled:true,Mode:Tap}} &&
            State().Phase==Phase.Paused,"Example-only shortcut");
        Click("side0");
        Click("modeHold");
        Click("side1");
        Click("modeToggle");
        Click("side0");
        var stale=Get("enable0");
        Ready();
        Fire(stale);
        Click("blink");
        Steps(10);
        Assert(State().Changes==0 && State().Phase==Phase.Running,"Blink rejected");
        Click("right");
        Steps(4);
        Click("rest");
        Steps(4);
        Assert(State().RightOwner is {Mode:Toggle},"Lock retained");
        Click("left");
        Steps(41);
        Assert(State().LeftOwner!=null,"Maintained");
        Snap("09-hold");
        Click("rest");
        Steps(3);
        Assert(State().RightOwner!=null && State().LeftOwner==null && panel.Duration.Text=="保持 1.2 秒",
            "Per-holder duration");
        Snap("02-editor");
        var beforePicker=State();
        Click("binding");
        Snap("03-picker",1672,941);
        var a=panel.Bounds(Get("bindA"));
        Console.WriteLine($"LAYOUT 1672x941 A={a} B={panel.Bounds(Get("bindB"))} LB={panel.Bounds(Get("bindLB"))}");
        Snap("11-compact",780,510);
        Assert(!Get("bindB").IsEnabled && panel.labels[1].Text=="已锁定","Visible lock and reservation");
        Click("next");
        Click("prev");
        Click("back");
        Click("key0");
        Click("bindA");
        Assert(beforePicker==State() && !panel.picker,"Browse, back and same key keep owner");
        Click("key1");
        Click("bindX");
        Assert(!State().Any && State().Phase==Phase.Paused && State().Last is {Key.Key:"B",Down:false}
            && State().Plan.RightEye is {Enabled:true,Key.Key:"X"},"Actual edit releases original before rebind");
        Click("modeTap");
        Click("limits");
        Click("by10");
        Click("fieldTapLength");
        Click("by1");
        if(panel.SupportsCover) {Click("fieldCover");Click("by-100");}
        else Assert(!panel.buttons.ContainsKey("fieldCover"),"No unverified cover");
        Click("fieldMouse");
        Click("by1");
        panel.CheckLayout(780,510);
        Snap("07-timing");
        Click("cancel");
        Assert(State().Plan.Safety==new FaceSafety() && State().Plan.RightEye is {DelayMs:0,TapMs:25},"Cancel changes");
        Click("limits");
        Click("by10");
        Click("fieldTapLength");
        Click("by1");
        Click("fieldMouse");
        Click("by1");
        Click("defaults");
        if(panel.SupportsCover) {Click("fieldCover");Click("by-100");}
        Click("release");
        Assert(panel.timing!=null && State().Phase==Phase.Paused,"Release during draft");
        Click("apply");
        Assert(State().Plan.RightEye is {Mode:Tap,DelayMs:10,TapMs:26} &&
            State().Plan.Safety==new FaceSafety(panel.SupportsCover?200:300,30),"Applied time and protection");
        Ready();
        Click("right");
        Steps(6);
        Assert(!State().Any && panel.labels[1].Text=="已单击" && panel.labels[0].Text=="已松开","Tap feedback");
        Snap("10-tap");
        Click("release");
        Assert(panel.labels[1].Text=="已松开","Clearing also retires old tap feedback");
        Click("rest");
        Steps(3);
        Click("left");
        Steps(3);
        Click("lost");
        Steps(4);
        Assert(!State().Any && State().Confirmation!=null,"Target lost");
        panel.CheckLayout(780,510);
        Snap("08-confirm");
        Click("confirm");
        Steps(3);
        Click("left");
        Steps(3);
        Click("key0");
        Click("release");
        Assert(!State().Any && panel.picker && State().Phase==Phase.Running,"Release from directory");
        Snap("12-release");
        Steps(4);
        Click("back");
        Click("left");
        Steps(3);
        Assert(State().Any,"Resumed");
        Click("binding");
        panel.Deactivate();
        Assert(State().Phase==Phase.Paused && !State().Any && panel.picker,"Focus while browsing");
        Click("back");
        Ready();
        Click("left");
        Steps(3);
        Click("enable0");
        Assert(!State().Any && !State().Plan.LeftEye.Enabled && State().Phase==Phase.Paused,"Disable releases");
        Click("enable0");
        Ready();
        Click("left");
        Steps(3);
        Click("power");
        Assert(!State().Any && State().Phase==Phase.Paused,"Pause releases");
        Ready();
        Click("left");
        Steps(3);
        var previous=panel.session;
        var oldPlan=State().Plan;
        Click("stop");
        Assert(previous.Read() is {Phase:Phase.Closed,Any:false} && State().Plan==oldPlan &&
            State().Version.Run!=previous.Read().Version.Run && !panel.started,"Close retires old session");
        Ready();
        Click("left");
        Steps(3);
        Click("exit");
        Assert(State() is {Phase:Phase.Closed,Any:false},"Exit releases");
        CheckClock();
        Console.WriteLine($"PASS split panel {(panel.SupportsCover?12:14)} renders, active holds, reservations, focus, releases and close");
    }
}
