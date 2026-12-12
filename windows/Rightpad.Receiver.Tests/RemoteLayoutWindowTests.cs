using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class RemoteLayoutWindowTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases => [
        ("layout unconfirmed Try is reconciled before hide/close/minimize polling stops", () => Sta(LostTryLifecycle)),
        ("layout window reuses draft and stops hidden/minimized polling", () => Sta(Lifecycle)),
        ("layout window reopen observes trial deadline and phone conflict", () => Sta(Reconcile)),
        ("layout window Keep requires phone acknowledgement across reopen", () => Sta(Keep)),
        ("layout window freezes old drafts across Sender runs and refreshes explicitly", () => Sta(SenderChanged)),
        ("layout window acts only on the displayed trial", () => Sta(DisplayedTrial)),
        ("layout window finite viewport keeps controls and callouts in bounds", () => Sta(Layout))
    ];
    private static void LostTryLifecycle()
    {
        foreach (string transition in new[] { "hide", "close", "minimize", "unload" }) {
            using var f = new Fixture(true);
            Click(f.View,"LayoutXMinus"); Click(f.View,"Layout试用布局");
            var first = f.Sends.Last();
            Equal(RemoteLayoutProtocol.Try,first.Kind,"first Try intentionally lost");
            switch (transition) {
                case "hide": f.Window.Hide(); break;
                case "close": f.Window.Close(); break;
                case "minimize": f.Window.WindowState=WindowState.Minimized; break;
                default: f.View.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent)); break;
            }
            var query = f.Sends.Last();
            Equal(RemoteLayoutProtocol.Query,query.Kind,"inactive host first changes to reconciliation");
            Equal(first.Transaction,query.Transaction,"query retains unused token");
            Equal(first.Epoch,query.Epoch,"query retains base epoch");
            Equal(first.Revision,query.Revision,"query retains base revision");
            Equal(first.Geometry,query.Geometry,"query retains geometry");
            f.Now += 120 * Stopwatch.Frequency; // sole view timer is stopped for two minutes
            // Exercise the same host repeatedly; no timer/subscription or operation multiplication.
            for (int i=0;i<12;i++) {
                f.Window.Show(); f.Window.WindowState=WindowState.Normal; f.View.SetPollingActive(true);
                f.Window.Hide(); f.View.SetPollingActive(false);
            }
            Equal(1,f.Sends.Count(m=>m.Kind==RemoteLayoutProtocol.Try),"lifecycle never replays lost Try");
            Check(f.Client.Capture(f.Now).Uncertain,"no response is not proof of restoration");
            f.Window.Show(); f.View.SetPollingActive(true);
            f.Snapshot=f.Snapshot with {State=4,Transaction=first.Transaction,Next=first.Transaction+1,Serial=2}; f.Reply();
            f.View.SetPollingActive(false); f.View.SetPollingActive(true);
            Check(!f.Client.Capture(f.Now).Uncertain,"phone confirms sealing");
            // A new explicit click remains possible after the old transaction resolves.
            Click(f.View,"LayoutXMinus"); Click(f.View,"Layout试用布局");
            Equal(2,f.Sends.Count(m=>m.Kind==RemoteLayoutProtocol.Try),"new explicit Try admitted");
            Equal(first.Transaction+1,f.Sends.Last().Transaction,"new offered token");
        }
    }
    private static Task Sta(Action test)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => { try { test(); done.SetResult(); } catch(Exception e) { done.SetException(e); } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); return done.Task;
    }
    private static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(obj)!;
    private static IEnumerable<DependencyObject> Walk(DependencyObject obj)
    { yield return obj; for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++) foreach(var child in Walk(VisualTreeHelper.GetChild(obj,i))) yield return child; }
    private static void Click(RemoteLayoutView view, string id) => Walk(view).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)==id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private sealed class Fixture : IDisposable
    {
        public readonly List<LayoutMessage> Sends=[];
        public readonly RemoteLayoutClient Client;
        public readonly RemoteLayoutEditorWindow Window;
        public readonly RemoteLayoutView View;
        public readonly RemoteLayoutDraft Draft;
        public int Returns;
        public long Now = Stopwatch.Frequency;
        private readonly bool controlled;
        private long Time => controlled ? Now : Stopwatch.GetTimestamp();
        public LayoutMessage Snapshot = new(128,0,0,99,123,5,1,0,0,1,1,0,1200,2670,[
            new("xbox.b.slide","B",0,new(1045,506,155,2164)),
            new("rightpad.input.mode","Mode",0,new(509,772,264,1881)),new("settings","设置",1,new(1010,42,70,70)),new("power","电源",1,new(1120,42,70,70))]);
        public Fixture(bool controlled = false)
        {
            this.controlled = controlled;
            Client=new(()=>new(Snapshot.Run,Stopwatch.GetTimestamp(),true,"127.0.0.1"),(_,bytes)=>Sends.Add(RemoteLayoutProtocol.Decode(bytes)!));
            View=new(()=>Client,()=>Window!.ReturnToReceiver(),()=>Time);
            Window=new(View,()=>Returns++);
            Window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Rightpad.Receiver;component/Resources/GravityDockTheme.xaml",UriKind.Relative) });
            Check(Window.WindowState==WindowState.Maximized,"normal editor defaults maximized");
            // Off-screen native WPF host exercises Show/Hide/StateChanged without taking input focus.
            Window.WindowState=WindowState.Normal;Window.WindowStartupLocation=WindowStartupLocation.Manual;
            Window.Left=-10000;Window.Top=-10000;Window.ShowActivated=false;Window.ShowInTaskbar=false;
            Window.Show();Window.UpdateLayout();Draft=Field<RemoteLayoutDraft>(View,"draft");
            Reply();View.SetPollingActive(false);View.SetPollingActive(true);Window.UpdateLayout();
        }
        public void Reply()
        {
            if (controlled) Now++; // each received snapshot is observable even at a frozen test time
            Client.Accept(RemoteLayoutProtocol.Encode(Snapshot with {Request=Sends.Last().Request}),IPAddress.Loopback,Time);
        }
        public void Dispose() => Window.CloseForShutdown();
    }
    private static void Lifecycle()
    {
        using var f=new Fixture();var timer=Field<DispatcherTimer>(f.View,"timer");
        Click(f.View,"LayoutXMinus");Equal(1044,f.Draft.Selection!.Rect.X,"only draft changes");
        var draft=f.Draft;
        for(int i=0;i<12;i++) {
            f.Window.Close();Check(!f.Window.IsVisible&&!timer.IsEnabled,"close hides and stops sole timer");
            int before=f.Sends.Count;Pump(25);Equal(before,f.Sends.Count,"hidden view performs no work");
            f.Window.Show();f.Window.UpdateLayout();Check(timer.IsEnabled,"reopen resumes sole timer");
            Check(ReferenceEquals(draft,f.Draft),"same draft instance");Equal(1044,f.Draft.Selection!.Rect.X,"reopen retains unsent edit");
        }
        f.Window.WindowState=WindowState.Minimized;Check(!timer.IsEnabled,"minimized polling stops");
        f.Window.WindowState=WindowState.Normal;Check(timer.IsEnabled,"restore resumes");
        Click(f.View,"Layout返回 Receiver");Check(!f.Window.IsVisible&&!timer.IsEnabled,"return hides");
        Equal(13,f.Returns,"close and return callback once each");
        Check(f.Sends.All(m=>m.Kind==RemoteLayoutProtocol.Query),"all host lifecycle operations are read-only");
    }
    private static void Reconcile()
    {
        using var f=new Fixture();Click(f.View,"LayoutXMinus");Click(f.View,"Layout试用布局");
        Equal(RemoteLayoutProtocol.Try,f.Sends.Last().Kind,"only explicit Try sends mutation");
        var originalItems = f.Snapshot.Items;
        f.Snapshot=f.Snapshot with {State=2,Transaction=1,Next=2,Serial=2,Remaining=60000,
            Items=f.Draft.Items.Concat(originalItems.Where(i=>i.Flags==1)).ToArray()};f.Reply();
        f.Window.Hide();int before=f.Sends.Count;Pump(30);Equal(before,f.Sends.Count,"trial hidden polling stops");
        int remaining=f.Client.Capture(Stopwatch.GetTimestamp()).Remaining;
        f.Window.Show();f.Window.UpdateLayout();
        f.Snapshot=f.Snapshot with {Serial=3,Remaining=60000};f.Reply();
        Check(f.Client.Capture(Stopwatch.GetTimestamp()).Remaining<=remaining,"reopen does not extend observed deadline");
        f.Window.Hide();f.Snapshot=f.Snapshot with {State=4,Serial=4,Remaining=0,Items=originalItems};f.Window.Show();f.Reply();
        f.View.SetPollingActive(false);f.View.SetPollingActive(true);
        Equal(1045,f.Draft.Selection!.Rect.X,"phone restore observed after reopen");Check(!f.Draft.Dirty,"restore clears trial draft");
        // Same-epoch remote revision conflict must preserve, rather than silently replace, an unsent draft.
        f.Snapshot=f.Snapshot with {State=0,Serial=5};f.Reply();f.View.SetPollingActive(false);f.View.SetPollingActive(true);
        Click(f.View,"LayoutXMinus");f.Window.Hide();f.Window.Show();f.Snapshot=f.Snapshot with {Revision=6,Serial=6};f.Reply();
        f.View.SetPollingActive(false);f.View.SetPollingActive(true);
        Check(f.Draft.Conflict&&f.Draft.Dirty,"reopen fences conflicting phone revision");Equal(1044,f.Draft.Selection!.Rect.X,"conflicting draft retained");
        Check(f.Sends.Count(m=>m.Kind==RemoteLayoutProtocol.Try)==1&&f.Sends.All(m=>m.Kind is 1 or 2),"reopen/close never saves/reverts/replays trial");
    }
    private static void SenderChanged()
    {
        using var f = new Fixture(true);
        Click(f.View, "LayoutXMinus");
        f.Snapshot = f.Snapshot with { Run = 100 };
        f.Client.Poll(f.Now, true);
        f.Reply();
        f.View.SetPollingActive(false);
        f.View.SetPollingActive(true);
        var apply = Field<Button>(f.View, "tryButton");
        Check(!apply.IsEnabled && f.Draft.Conflict && f.Draft.Dirty, "no Try on foreign draft");
        Equal(1044, f.Draft.Selection!.Rect.X, "edit retained");
        Click(f.View, "Layout刷新手机现状");
        f.Snapshot = f.Snapshot with { Serial = 2 };
        f.Reply();
        f.View.SetPollingActive(false);
        f.View.SetPollingActive(true);
        Check(!f.Draft.Conflict && !f.Draft.Dirty && f.Draft.Basis!.Run == 100, "refresh binds new run");
        Check(f.Sends.All(m => m.Kind == RemoteLayoutProtocol.Query), "no automatic mutation");
        Click(f.View, "LayoutXMinus");
        Check(apply.IsEnabled, "fresh edit can be tried");
    }
    private static void DisplayedTrial()
    {
        foreach (var action in new[] { "Layout保留此布局", "Layout立即恢复原布局" })
        {
            using var f = new Fixture(true);
            f.Snapshot = f.Snapshot with { State = 2, Serial = 2, Transaction = 1, Next = 2, Remaining = 60000 };
            f.Client.Poll(f.Now, true);
            f.Reply();
            f.View.SetPollingActive(false);
            f.View.SetPollingActive(true);
            // The second snapshot arrives between the last render and the click.
            f.Snapshot = f.Snapshot with { Serial = 3, Transaction = 2, Next = 3 };
            f.Client.Poll(f.Now, true);
            f.Reply();
            Click(f.View, action);
            Check(f.Sends.All(m => m.Kind == RemoteLayoutProtocol.Query), "stale click sends nothing");
            Click(f.View, action);
            Equal(2UL, f.Sends.Last().Transaction, "fresh click uses the rendered transaction");
            Equal(action == "Layout保留此布局" ? RemoteLayoutProtocol.Keep : RemoteLayoutProtocol.Revert,
                f.Sends.Last().Kind, "fresh click sends the requested command");
        }
    }
    private static void Layout()
    {
        using var f=new Fixture();
        foreach(var size in new[]{new Size(800,560),new Size(1100,800),new Size(1920,1032)}) {
            f.Window.Width=size.Width;f.Window.Height=size.Height;f.Window.UpdateLayout();
            var bounds=new Rect(f.View.RenderSize);
            foreach(var button in Walk(f.View).OfType<Button>()) {
                var rect=button.TransformToAncestor(f.View).TransformBounds(new Rect(button.RenderSize));
                Check(bounds.Contains(rect),$"button {button.Content} within {size}: {rect}");Check(rect.Height>=42,"clickable height");
            }
            var canvas=Field<Canvas>(f.View,"preview");Check(canvas.Height>0,"visible complete preview");
            Check(Math.Abs(canvas.Width/canvas.Height-1200.0/2670)<1e-8,"true phone aspect");
            var phone=canvas.TransformToAncestor(f.View).TransformBounds(new Rect(canvas.RenderSize));Check(bounds.Contains(phone),"full phone fits");
            foreach(var label in canvas.Children.OfType<TextBlock>()) {
                var rect=label.TransformToAncestor(f.View).TransformBounds(new Rect(label.RenderSize));Check(bounds.Contains(rect),"external labels fit");
            }
            double height=canvas.Height;f.Window.UpdateLayout();Equal(height,canvas.Height,"layout converges without growth");
        }
        // Repeated reads/timer updates must not rebuild a stationary preview.
        var preview=Field<Canvas>(f.View,"preview");object tile=preview.Children[0];
        for(int i=0;i<10;i++){f.View.SetPollingActive(false);f.View.SetPollingActive(true);f.Window.UpdateLayout();}
        Check(ReferenceEquals(tile,preview.Children[0]),"unchanged viewport/snapshot reuses visual children");
    }
    private static void Keep()
    {
        using var f=new Fixture();Click(f.View,"LayoutXMinus");Click(f.View,"Layout试用布局");
        f.Snapshot=f.Snapshot with {State=2,Transaction=1,Next=2,Serial=2,Remaining=60000,
            Items=f.Draft.Items.Concat(f.Snapshot.Items.Where(i=>i.Flags==1)).ToArray()};f.Reply();
        f.View.SetPollingActive(false);f.View.SetPollingActive(true);
        var status=Field<TextBlock>(f.View,"status");
        Check(status.Text.Contains("试用中"),"Trial shown only after phone reply");
        Click(f.View,"Layout保留此布局");Equal(RemoteLayoutProtocol.Keep,f.Sends.Last().Kind,"explicit Keep uses existing client");
        Check(status.Text.Contains("正在保存")&&!status.Text.Contains("已保存"),"no speculative saved UI");
        f.Window.Close();f.Window.Show();
        f.Snapshot=f.Snapshot with {State=3,Revision=6,Serial=3,Remaining=0};f.Reply();
        f.View.SetPollingActive(false);f.View.SetPollingActive(true);
        Check(status.Text.Contains("已保存")&&!f.Draft.Dirty,"phone saved acknowledgement reconciles on reopen");
        f.Window.Close();f.Window.Show();f.Window.UpdateLayout();
        Check(f.Sends.All(m=>m.Kind is 1 or 2 or 3)&&f.Sends.Count(m=>m.Kind==2)==1,"closing never reverts committed layout or replays Try");
    }
    private static void Pump(int ms)
    {
        var frame=new DispatcherFrame();var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
    }
}
