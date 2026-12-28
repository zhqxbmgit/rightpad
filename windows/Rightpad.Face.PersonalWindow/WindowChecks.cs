using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalWindow;

internal static class WindowChecks
{
    private static void Need(bool ok,string check)
    {
        if (!ok) throw new InvalidDataException("P3b: "+check);
    }

    private static void Layout(ObservationWindow w,double width=1120,double height=690)
    {
        w.Surface.Measure(new(width,height));
        w.Surface.Arrange(new Rect(0,0,width,height));
        w.Surface.UpdateLayout();
    }
    internal static void Click(ObservationWindow w,Button button)
    {
        Layout(w);
        Need(button.IsEnabled && button.Visibility==Visibility.Visible &&
            button.ActualHeight>=56 && button.ActualWidth>=98,"target "+button.Name);
        var point=button.TransformToAncestor(w.Board).Transform(new Point(button.ActualWidth/2,button.ActualHeight/2));
        // InputHitTest filters out everything without a visible presentation
        // source. Use the rendered visual tree here, never desktop input.
        var image=new RenderTargetBitmap(1120,690,96,96,PixelFormats.Pbgra32);
        image.Render(w.Surface);
        DependencyObject? hit=null;
        VisualTreeHelper.HitTest(w.Board,
            node=>node is UIElement element && (element.Visibility!=Visibility.Visible || !element.IsHitTestVisible)
                ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue,
            result=>{ hit=result.VisualHit;return HitTestResultBehavior.Stop; },new PointHitTestParameters(point));
        var first=hit?.GetType().Name;
        while(hit!=null && hit!=button) hit=VisualTreeHelper.GetParent(hit);
        Need(hit==button,$"hit test {button.Name} center {point} initial {first} size {button.RenderSize}");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
    }
    internal static void Capture(ObservationWindow w,string dir,string name,int width=1120,int height=690)
    {
        Layout(w,width,height);
        var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        target.Render(w.Surface);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using var output=new FileStream(Path.Combine(dir,name+".png"),FileMode.CreateNew);
        encoder.Save(output);
        Console.WriteLine("RENDER "+name);
    }
    private static void Start(ObservationWindow w,bool keep)
    {
        if (keep) Click(w,w.Compare);
        Click(w,w.Go);
        Need(w.State==PageState.Preview,"preview");
        Click(w,w.Go);
        Need(w.State==PageState.Running,"run");
    }
    private static void Complete(ObservationWindow w,int start=0)
    {
        for(int i=start+50;i<=50000;i+=50) w.Tick(i);
        Need(w.State==PageState.Review,"completed");
    }
    private static void Seed(PrivateArea area,string dir)
    {
        Need(area.TestPersonalBoundary().GetFileSystemInfos().Length==0,"separate empty personal leaf");
        var w=new ObservationWindow(area,true);
        try { Start(w,true); }
        catch { Capture(w,dir,"failure");throw; }
        Complete(w);
        Click(w,w.Followed);
        Click(w,w.Go);
        Need(w.State==PageState.Result && area.Sweep().Length==1,"first retained");
        Click(w,w.Go);
        Start(w,true);
        Complete(w);
        Click(w,w.Uncertain);
        area.Store.Fault=WriteFault.Interrupted;
        Click(w,w.Go);
        Need(w.State==PageState.Error && Directory.GetDirectories(area.PathText,"pending-*").Length==1,
            "leave exactly one interrupted bundle");
        w.Close();
        Console.WriteLine("PASS seed one published, one interrupted, separate protected leaf");
    }
    internal static void Run(string dir,bool seed)
    {
        string profile=Path.Combine(dir,"profile");
        if (seed)
        {
            Need(!Directory.EnumerateFileSystemEntries(dir).Any(),"fresh task");
            Directory.CreateDirectory(profile);
        }
        else
        {
            string store=Path.Combine(profile,"Rightpad.Face.Personal","Constructed-v1");
            Need(Directory.GetDirectories(store,"pending-*").Length==1 &&
                Directory.GetDirectories(store,"saved-*").Length==1,"restart evidence");
        }
        int day=42;
        using var area=PrivateArea.Isolated(profile,()=>day);
        if (seed) { Seed(area,dir);return; }
        var ids=area.Sweep();
        Need(ids.Length==1 && !Directory.GetDirectories(area.PathText,"pending-*").Any() &&
            area.Read(ids[0]).Input.Length==2500,"restart without promotion");
        Need(area.TestPersonalBoundary().GetFileSystemInfos().Length==0,"personal leaf untouched");
        Need(area.RefusesInheritedBoundary(),"refuse inherited boundary");
        bool refused=false;
        try { using var duplicate=PrivateArea.Isolated(profile,()=>day); }
        catch(IOException) { refused=true; }
        Need(refused,"exclusive lease");
        Console.WriteLine("PASS restart, private ACL, inherited permissions rejected, exclusive lease, separate leaves");

        var w=new ObservationWindow(area,true);
        void Tap(Button button) => Click(w,button);
        void Shot(string name) => Capture(w,dir,name);
        Shot("01-home");
        Tap(w.Compare);
        Shot("02-keep");
        Tap(w.Go);
        Shot("03-preview");
        Tap(w.Back);
        Start(w,false);
        w.Tick(100);
        w.LoseFocus();
        Need(w.State==PageState.Result && w.Stopped,"focus loss");
        Tap(w.Go);
        Start(w,true);
        w.Tick(161);
        Need(w.Stopped && w.State==PageState.Result,"clock stall");
        Tap(w.Go);
        Start(w,true);
        Tap(w.Go);
        w.Tick(50000);
        Need(w.Stopped && area.Sweep().Length==1,"stop and late frame");
        Tap(w.Go);
        Start(w,false);
        Complete(w);
        Tap(w.Followed);
        Need(w.State==PageState.Result && w.Stopped && area.Sweep().Length==1,"default memory only");
        Tap(w.Go);
        Start(w,true);
        for(int i=50;i<=21500;i+=50) w.Tick(i);
        Need(w.Cue.Text=="轻闭右眼","fixed cue");
        Shot("04-cue");
        Capture(w,dir,"05-small",820,525);
        Complete(w,21500);
        Shot("06-review");
        Tap(w.Uncertain);
        Need(area.Sweep().Length==1,"review is not save");
        Shot("07-choice");
        Tap(w.Go);
        Need(w.Stopped && area.Sweep().Length==2,"explicit save");
        var retained=area.Sweep().Single(id=>id!=ids[0]);
        Need(area.Read(retained).Pairs.All(p=>p.ConfirmedSide==null),"uncertain stays uncertain");
        Tap(w.Back);
        Shot("08-list");
        Tap((Button)w.Entries.Children[0]);
        Shot("09-detail");
        Tap(w.Go);
        Shot("10-delete");
        Tap(w.Go);
        Need(area.Sweep().Length==2,"cancel deletion");
        Tap(w.Go);
        Tap(w.Back);
        Need(area.Sweep().SequenceEqual(ids) && w.State==PageState.Library,"remove selected only");
        Tap(w.Back);
        Start(w,true);
        Complete(w);
        Tap(w.Followed);
        Tap(w.Back);
        Need(w.Stopped && area.Sweep().Length==1,"discard after review");
        Tap(w.Go);
        Start(w,true);
        w.Close();
        Need(w.Stopped && area.Sweep().Length==1,"close in observation");
        var another=new ObservationWindow(area,true);
        for(int i=0;i<4;i++)
        {
            Start(another,true);
            Complete(another);
            Click(another,another.Followed);
            Click(another,another.Go);
            Click(another,another.Go);
        }
        Click(another,another.Back);
        Need(another.Entries.Children.Count==4,"first four");
        Click(another,another.Go);
        Need(another.Entries.Children.Count==1,"next page");
        Click(another,another.Extra);
        Need(another.Entries.Children.Count==4,"previous page");
        another.Close();
        Console.WriteLine("PASS newest first, remove selected, five entries, two pages");
        day++;
        Need(area.Sweep().Length==0 && Directory.GetDirectories(area.PathText).Length==0,"expiry and cleanup");
        Console.WriteLine("PASS controls, two sizes, memory, stop, focus, clock, explicit retention, review, deletion and expiry");
        Console.WriteLine("PASS P3b synthetic window");
    }
}
