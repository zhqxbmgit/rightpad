using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Natural;
using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.PersonalWindow;

// All rendered images use constructed values. Never call ForCurves from a fixture.
internal static class CurveChecks
{
    private static void Need(bool ok,string name)
    {
        if(!ok) throw new InvalidDataException("Curve test "+name);
    }
    private static PersonalTrial Example(bool followed)
    {
        Side[] order=[Side.Left,Side.Right,Side.None,Side.Left,Side.None,Side.Right];
        var labels=new Notes(followed?Review.Followed:Review.Uncertain,T(50000),
            order.Select((s,i)=>new Display(PersonalTrial.PromptAt(i+2),s)).ToArray());
        var frames=new List<TrialFrame>();
        for(int ms=10;ms<50000;ms+=20)
        {
            long t=T(ms);
            int slot=PersonalTrial.Slot(t);
            double dt=Ms(t-PersonalTrial.PromptAt(slot));
            int onset=slot==5?2120:420;
            double depth=Math.Clamp(Math.Min((dt-onset)/80,(onset+360-dt)/130),0,1);
            if(slot==6 && dt>1100) depth=Math.Clamp(Math.Min((dt-1230)/80,(1650-dt)/130),0,1);
            double l=depth*(slot is 2 or 5 or 6?1:.46),r=depth*(slot is 3 or 7?1:.46);
            EyeData Eye(double d,int offset)=>Fixtures.Eye(13+offset+d*62,20-9*d,7*d,
                mask:slot==3 && dt is >600 and <700?5:7);
            var left=Eye(l,0);
            if(slot==3 && dt is >500 and <550) left=left with {BandPct=null};
            var frame=new Sample(frames.Count+1,t,t+T(5),t+T(8),left,Eye(r,3));
            frames.Add(new(frame,new(20+l*30,100,8-11*l,10-10*l,7-l),
                new(18+r*29,100,8-10*r,10-9*r,8-7*r),BreakReason.None));
        }
        return PersonalTrial.Seal(true,frames.ToArray(),labels,followed?0:128);
    }

    internal static void Run(string dir)
    {
        if(Directory.EnumerateFileSystemEntries(dir).Any()) throw new IOException("Empty fixture directory required");
        ChangeChecks.Run();
        var sample=Example(true);
        var active=CurveRun.Read(sample);
        var left=active.Blocks[2];
        var right=active.Blocks[3];
        Need(left.Window.State==PairState.Candidate && active.Blocks[5].Window.State==PairState.Outside &&
            left.InWindow(0).Count()==1 && left.InWindow(2).Count()==1 &&
            left.Ticks[left.InWindow(0).Single()].A4.Report==Side.Left,"candidate, outside, pulse");
        Need(active.Blocks[6].InWindow(2).Count()==2 && right.Ticks[right.InWindow(0).Single()].A4.Report==Side.Right,
            "two pulses in control, right");
        int peak=left.Strongest(left.Post)!.Value;
        Need(left.Line(Signal.GapA,0).Raw[peak]<0 && left.Line(Signal.Band,0).Delta(peak)>8 &&
            left.Line(Signal.Upper,0).Delta(peak)>4 && left.Line(Signal.Lower,0).Delta(peak)>1.9 &&
            left.Ticks[left.InWindow(2).Single()].Delivered-left.Ticks[left.InWindow(2).Single()].At==T(8),
            "signed, narrowing, capture vs delivery");
        Need(right.Line(Signal.Center,0).Raw.Contains(null) && right.Line(Signal.Band,0).Raw.Contains(null) &&
            right.Covered(2)<right.Covered(0),"missing regions and pair time");
        var reversed=CurveRun.Read(sample with {Labels=sample.Labels with {Answer=Review.Uncertain,
            Cues=sample.Labels.Cues.Select(c=>c with {Task=c.Task==Side.None?Side.None:
                c.Task==Side.Left?Side.Right:Side.Left}).ToArray()}});
        Need(reversed.Result.Candidates==0 && active.Result.Trace.SequenceEqual(reversed.Result.Trace) &&
            active.Blocks.Zip(reversed.Blocks).All(p=>p.First.Strongest(p.First.Post)==p.Second.Strongest(p.Second.Post)),
            "labels cannot change trace or descriptor");
        Need(CurveReport.Summaries(active,true).Any(s=>s.Contains("EDGE")),"numeric summary");
        Need(active.Blocks.Zip(reversed.Blocks).All(p=>p.First.Reviewed.Scan.Spans.SequenceEqual(p.Second.Reviewed.Scan.Spans)
            && p.First.Reviewed.Scan.Evidence.SequenceEqual(p.Second.Reviewed.Scan.Evidence))
            && reversed.Blocks.All(b=>b.Reviewed.Status!=MatchStatus.Candidate)
            && left.Reviewed.Status==MatchStatus.Candidate && right.Reviewed.Status==MatchStatus.Interrupted
            && active.Blocks[6].Reviewed.Status==MatchStatus.Control && active.Blocks[6].Reviewed.Overlap.Length==2
            && active.Blocks[5].Reviewed.Status==MatchStatus.Outside
            && SegmentReview.Summary(active).Count()==9,"alternate pairing on identical traces");
        var noisy=sample with {Frames=sample.Frames.Select(r=>{
            var f=r.Frame;
            if(PersonalTrial.Slot(f.At)!=2 || f.Received>=PersonalTrial.Begin(2)+T(3000)) return r;
            var eye=f.Seq%2==0?Fixtures.Eye(10,25):Fixtures.Eye(80,5);
            return r with {Frame=f with {Left=eye,Right=eye}};
        }).ToArray()};
        var varied=CurveRun.Read(noisy);
        Need(left.Unreachable==0 && varied.Blocks[2].Unreachable==4 &&
            varied.Blocks[2].Window.State==PairState.Missing &&
            CurveReport.Summaries(active,true).Any(s=>s.Contains("PHASE litMs=")),
            "out-of-range reference is explained, never corrected");
        Console.WriteLine("PASS curves same clocks, labels isolated, missing, signed, control repeats");
        string home=Directory.CreateDirectory(Path.Combine(dir,"profile")).FullName;
        DateTime time=DateTime.UtcNow;
        var bounds=new DateTime[4];
        Guid a,b;
        using(var store=EyeVault.Isolated(home,()=>time))
        {
            bounds[0]=time.AddSeconds(-1);
            a=store.Save(Example(false));
            bounds[1]=DateTime.UtcNow;
            Thread.Sleep(30);
            bounds[2]=time=DateTime.UtcNow;
            b=store.Save(sample);
            bounds[3]=DateTime.UtcNow.AddSeconds(1);
        }
        var folder=Path.Combine(home,"Rightpad.Face.Personal","SampleFixture-v1");
        var path=Path.Combine(folder,a.ToString("N")+".rpe");
        var first=File.ReadAllBytes(path);
        var temp=Path.ChangeExtension(path,"tmp");
        File.WriteAllBytes(temp,[0]);
        CurvePage[] pages;
        using(var store=EyeVault.Isolated(home,()=>time,true))
        {
            pages=CurveStudy.Load(store,bounds);
            Need(pages.Length==2 && pages[0].Run.Result.Trace.SequenceEqual(active.Result.Trace) &&
                pages[1].Run.Blocks.Length==7 && pages[1].Run.Result.Candidates==0,"two protected fixtures");
            Need(store.InPeriod(bounds[0].AddMinutes(-2),bounds[0])==null,"outside selection");
            try { store.InPeriod(bounds[0],bounds[3]);throw new Exception("ambiguous selection"); }
            catch(InvalidDataException) { }
            try { store.Delete(a);throw new Exception("unexpected delete"); } catch(InvalidOperationException) { }
            try { store.Save(sample);throw new Exception("unexpected save"); } catch(InvalidOperationException) { }
            try { store.Sweep();throw new Exception("unexpected sweep"); } catch(InvalidOperationException) { }
            Render(pages,dir);
            time=time.AddDays(7);
            Need(CurveStudy.Load(store,bounds).Length==0 && File.Exists(temp) && first.SequenceEqual(File.ReadAllBytes(path)),
                "expired but untouched");
        }
        Need(pages.All(p=>p.Available),"lease released while retained");
        using(var store=EyeVault.Isolated(home,()=>time))
            Need(store.Sweep().Length==0,"synthetic cleanup");
        Need(pages.All(p=>!p.Available),"viewer notices deletion");
        Console.WriteLine("PASS curves DPAPI periods, no sweep, no mutation, expiry, separate fixtures");
        Console.WriteLine("PASS P3m synthetic curves only");
    }

    private static void Render(CurvePage[] pages,string dir)
    {
        var w=new CurveWindow(pages);
        void Shot(string name,int width=1280,int height=824)
        {
            w.Surface.Measure(new(width,height));
            w.Surface.Arrange(new Rect(0,0,width,height));
            w.Surface.UpdateLayout();
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(w.Surface);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var stream=new FileStream(Path.Combine(dir,name+".png"),FileMode.CreateNew);
            encoder.Save(stream);
        }
        void Click(Button b)
        {
            Need(b.IsEnabled && b.ActualHeight>=55 && b.ActualWidth>=100,"accessible target "+b.Name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
            w.Surface.UpdateLayout();
        }
        Shot("overview");
        Click((Button)w.Slots.Children[3]);
        w.SelectTime(572);
        Click((Button)w.Views.Children[1]);
        Shot("edges");
        Click(w.Zoom);
        Click((Button)w.Views.Children[2]);
        Shot("gaps",900,580);
        Click((Button)w.Sessions.Children[1]);
        Need(!w.Slots.Children[7].IsEnabled && w.Detail.Text.Contains("未确认"),"excluded block and uncertain");
        Shot("uncertain");
        Click((Button)w.Slots.Children[0]);
        Click((Button)w.Views.Children[0]);
        Shot("natural");
        w.Close();
        Console.WriteLine("PASS curves five constructed renders and navigation");
    }
}
