#if !DESK_CHECK
#error Detached tests have no device or personal path.
#endif
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.EyeActions;

internal static class ProbeFixture
{
    private static byte[][] pictures = [];
    internal static byte[] Frame(int i) => pictures[i<0 ? 0 : ProbeTrace.Cues[i]];
    internal static int Run()
    {
        pictures=Enumerable.Range(0,3).Select(i=>DrawnFace.Create(Program.Scratch,i)).ToArray();
        try { DiagnosticPanel.Verify(); return 0; }
        finally { foreach (var data in pictures) Array.Clear(data); }
    }
}

internal sealed partial class DiagnosticPanel
{
    private static void Expect(bool ok, string text)
    {
        if (!ok) throw new InvalidDataException(text);
    }

    private void Shot(string name, int w=1010,int h=582)
    {
        var size=new Size(w,h);
        Measure(size); Arrange(new Rect(size)); UpdateLayout();
        Expect(PresentationSource.FromVisual(this)==null,"Only detached surfaces");
        foreach(var b in new[]{main,exit})
        {
            var r=new Rect(b.TranslatePoint(default,this),b.RenderSize);
            Expect(r.Width>=175 && r.Height>=54 && r.X>=0 && r.Y>=0 && r.Bottom<=h && r.Right<=w,"Click size");
            if (!b.IsEnabled) continue;
            var hit=VisualTreeHelper.HitTest(this,new Point(r.X+r.Width/2,r.Y+r.Height/2));
            Expect(hit!=null && (hit.VisualHit==b || b.IsAncestorOf(hit.VisualHit)),"Hit target");
        }
        var data=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        data.Render(this);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(data));
        using var stream=File.Open(Path.Combine(Program.Root,"evidence",name+".png"),FileMode.CreateNew);
        png.Save(stream);
    }

    private void Wait(Func<bool> until,int seconds)
    {
        var frame=new DispatcherFrame();
        long end=Session.Micros()+seconds*1_000_000L;
        var check=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(24) };
        check.Tick+=(_,_)=>{ if (until() || run==null || Session.Micros()>=end) frame.Continue=false; };
        check.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { check.Stop(); }
        Expect(until(),"Timeout "+detail.Text+" "+stage+" "+run?.Problem+" "+session.Read().Reason);
    }

    internal static void Verify()
    {
        using(var p=new DiagnosticPanel(Program.Store,()=>true))
        {
            p.Shot("01-start");
            p.main.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            p.Wait(()=>p.stage==1,30);
            p.Shot("02-left",746,445);
            p.Wait(()=>p.stage==3,9);
            p.Shot("03-right");
            p.Wait(()=>p.run==null,25);
            p.Shot("04-result");
            Expect(p.summary!=null && p.Shared==null && p.session.Summary().Complete &&
                p.session.Read() is {Phase:Phase.Closed,Any:false},"Held until handoff");
            p.main.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(p.Shared==p.summary && p.Shared!=null,"Explicit handoff");
            var json=JsonDocument.Parse(p.Shared!);
            var d=json.RootElement;
            Console.WriteLine("REPORT "+p.Shared);
            Expect(d.GetProperty("complete").GetBoolean() && d.GetProperty("inferred").GetInt32()>300 &&
                d.GetProperty("lost").GetInt32()==0,"Complete run");
            foreach (var eye in d.GetProperty("optics").EnumerateArray())
                Expect(eye.GetProperty("corr").GetDouble()>.80 && eye.GetProperty("marks").GetInt32()>300 &&
                       eye.GetProperty("outside").GetInt32()==0,"Matched locator and crops");
            var segments=d.GetProperty("stages");
            foreach(var b in segments.EnumerateArray())
                Expect(b.GetProperty("n").GetInt32()>25,"All cues");
            foreach (int i in new[]{1,3,5,7})
            {
                int target=ProbeTrace.Cues[i]-1;
                var a=segments[i].GetProperty("eyes")[target];
                var prev=segments[i-1].GetProperty("eyes")[target];
                Expect(a.GetProperty("move")[1].GetDouble() > prev.GetProperty("move")[1].GetDouble(),
                    "Changed unilateral illustration");
            }
            Console.WriteLine("PASS full path, 9 visible cues, four unilateral changes, raw input verification, balanced release and handoff");
        }

        using(var p=new DiagnosticPanel(Program.Store,()=>true))
        {
            p.Primary();
            p.Wait(()=>p.stage==0,25);
            p.session.Interrupt(Cause.TargetLost);
            p.Wait(()=>p.request!=null,4);
            p.Shot("05-confirm",746,445);
            int baseline=p.session.Summary().Frames;
            p.Primary();
            p.Wait(()=>p.session.Summary().Frames>baseline+10,5);
            p.Primary();
            p.Wait(()=>p.run==null,10);
            using var partialReport=JsonDocument.Parse(p.summary!);
            Expect(!partialReport.RootElement.GetProperty("complete").GetBoolean() &&
                partialReport.RootElement.GetProperty("confirms").GetInt32()==1 && p.Shared==null,"Partial handoff");
            p.Leave();
            Expect(p.Shared==null,"Discard");
            Console.WriteLine("PASS loss, manual fresh confirmation, partial stop, discard");
        }
        using(var p=new DiagnosticPanel(Program.Store,()=>true))
        {
            p.Primary();
            p.Wait(()=>p.stage==0,24);
            p.Leave();
            p.Wait(()=>p.run==null,10);
            Expect(p.Shared==null && p.summary==null && !p.session.Read().Any,"Exit");
            Console.WriteLine("PASS active exit without report");
        }
        using(var p=new DiagnosticPanel(()=>Rightpad.Face.Portable.LocalStore.Generated(
            Path.Combine(Program.Scratch,"copies","only")),()=>true))
        {
            p.Primary();
            p.Wait(()=>p.run==null,8);
            Expect(p.summary==null && !p.main.IsEnabled && p.detail.Text.Contains("加载失败"),"Wrong model");
            Console.WriteLine("PASS refused previous model, no automatic fallback");
        }
    }
}
