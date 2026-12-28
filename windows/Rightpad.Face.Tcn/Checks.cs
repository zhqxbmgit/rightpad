global using System.IO;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Binocular;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rightpad.Face.Tcn;

internal static partial class Checks
{
    internal static void Require(bool ok,string what)
    {
        if(!ok)throw new InvalidDataException(what);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        string here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if(args is not ["--verify"] || !Environment.Is64BitProcess ||
           !Regex.IsMatch(here,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-tcn-r[1-9][0-9]*\\candidate\\check\z") ||
           Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" || !Console.IsOutputRedirected)return 64;
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        string log=Path.GetFullPath(Path.Combine(here,@"..\..\evidence"));
        try
        {
            using var f=new Fixtures(here,log);
            Console.WriteLine($"PASS graph envelope, role and CPU contract, heldout={f.HeldOut}");
            RunRegression(f);
            using (var guided=new Fixtures(here,log,true))VerifySequences(guided,true);
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Panels(f,log);
            FlowChecks(f);
            VerifySequences(f);
            if(f.HeldOut)
            {
                using var another=new Fixtures(here,log,independent:true);
                VerifySequences(another,independent:true);
                Minute(f);
            }
            app.Shutdown();
            Console.WriteLine("PASS isolated causal fixtures");
            return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }

    private static void VerifySequences(Fixtures fixture,bool guided=false,bool independent=false)
    {
        var cpu=new Neural(fixture.Image,fixture.Time);
        Assessment baseline=new(),candidate=new();
        var pixels=new float[EyeCrop.Pair];
        var durations=new List<double>();
        var direction=new List<Phase>();
        int viaReturn=0,viaRest=0,earlyStart=0,resumed=0;
        int samples=0;
        foreach(var clip in fixture.Clips)
        {
            var comparison=new Comparison();
            var control=new Decision[clip.Frames.Length];
            var trial=new Decision[clip.Frames.Length];
            var states=new char[clip.Frames.Length];
            long at=1_000_000;
            var next=default(Prediction);
            for(int j=0;j<clip.Frames.Length;j++)
            {
                var d=clip.Frames[j];
                d.Expand(pixels);
                at+=d.Delay;
                long begin=Stopwatch.GetTimestamp();
                next=cpu.Forward(pixels,at,d.Check);
                var seen=comparison.Add(new(1,j+1,at,j,j%3),at,next);
                if(samples++>=60)durations.Add(Stopwatch.GetElapsedTime(begin).TotalMicroseconds);
                if(seen.Temporal.Start!=Intent.None && j<14 && clip.Frames.Length==60)earlyStart++;
                trial[j]=seen.Temporal;
                control[j]=seen.Control;
                states[j]="-LRXab~?"[(int)next.Phase];
                if(j%2==0)comparison.Present();
            }
            if(clip.Frames.Length==15)
            {
                direction.Add(next.Phase);
            }
            else
            {
                int prior=candidate.Missed+candidate.Errors+candidate.Unreleased;
                baseline.Score(control,clip.Targets);
                candidate.Score(trial,clip.Targets);
                if(candidate.Missed+candidate.Errors+candidate.Unreleased!=prior)
                {
                    string hits=string.Join(",",trial.Select((d,i)=>(d,i)).Where(t=>t.d.Start!=Intent.None)
                        .Select(t=>t.d.Start+"@"+t.i));
                    Console.WriteLine($"CHECK {clip.Kind} {new string(states)} {hits} expected "+
                        string.Join(",",clip.Targets.Select(e=>$"{e.Side}@{e.From}-{e.End}")));
                }
                viaReturn+=comparison.ByReturn;
                viaRest+=comparison.ByRest;
                resumed+=comparison.AfterWithheld;
                Require(comparison.Sequence.Close==0,"Too-close temporal double");
            }
            comparison.Stop();
            cpu.Reset();
            Require(cpu.Empty && comparison.Clear && comparison.Balanced,"Clip residue or imbalance");
        }
        Array.Clear(pixels);
        if(guided)
        {
            Console.WriteLine($"Guided pilot CPU agreement {samples} frames, maxAbs={cpu.LargestError:G6}");
            Console.WriteLine("Pilot single fixture "+baseline.Report());
            Console.WriteLine("Pilot TCN fixture "+candidate.Report()+$" byRest={viaRest} byReturn={viaReturn}");
            Console.WriteLine($"Guided pilot supports candidate={candidate.SupportsCandidate(baseline)}");
            Require(samples==1152 && candidate.Targets==10 && candidate.Controls==2 &&
                candidate.Matched+candidate.Missed==10 && candidate.Matched>=8 && candidate.Both.Sum()>=2 &&
                candidate.Errors==0 && candidate.Unreleased==0,"Guided rehearsal");
            return;
        }
        for(int i=80;i<fixture.Clips.Count;i+=2)
        {
            var a=fixture.Clips[i].Frames[^1];
            var b=fixture.Clips[i+1].Frames[^1];
            Require(a.Half.AsSpan().SequenceEqual(b.Half) && a.Check.AsSpan(0,28).SequenceEqual(b.Check.AsSpan(0,28)),
                "Direction pixels or single-frame output mismatch");
        }
        if(!independent)
        {
            Console.WriteLine("Direction "+string.Join(",",direction));
            Require(direction.SequenceEqual([Phase.Moving,Phase.ReleaseLeft,Phase.Moving,Phase.ReleaseRight]),
                "Direction from preceding frames");
        }
        durations.Sort();
        double P(double p)=>durations[(int)(durations.Count*p)];
        string stage=independent?"independent":"direction and";
        Console.WriteLine($"PASS {stage} CPU agreement {samples} frames, maxAbs={cpu.LargestError:G6}"+
            $", us median={P(.50):F1} p95={P(.95):F1} p99={P(.99):F1}");
        Console.WriteLine("Single fixture "+baseline.Report());
        Console.WriteLine("TCN fixture "+candidate.Report()+$" byRest={viaRest} byReturn={viaReturn} afterWithheld={resumed}");
        Console.WriteLine($"Fixture only, supports candidate={candidate.SupportsCandidate(baseline)}");
        Require(earlyStart>0 && candidate.Matched+candidate.Missed==candidate.Targets && candidate.Targets==120 &&
            candidate.Errors==0 && candidate.Unreleased==0 && candidate.Matched>=candidate.Targets*.85 &&
            candidate.Both.Zip(candidate.Pairs).All(k=>k.First>=k.Second*.65 && k.Second>0) && viaReturn>0,
            "Temporal held, reversal, safe release or event floor");
    }

    private static void Shot(FitWindow w,string file)
    {
        Require(!w.IsLoaded && PresentationSource.FromVisual(w.Board)==null,"Detached render only");
        var b=w.Board;
        b.Measure(new Size(1040,700));
        b.Arrange(new Rect(0,0,1040,700));
        b.UpdateLayout();
        Require(b.ActualWidth==1040 && b.ActualHeight==700 && w.ExitButton.ActualHeight>=80 &&
            w.MainButton.ActualWidth>=360 && w.MainButton.ActualHeight>=80 &&
            w.SecondButton.Visibility!=Visibility.Visible,"Original geometry");
        foreach(var label in new[]{w.Privacy,w.Tagline,w.Headline,w.Hint,w.Badge,w.Note,w.ActionText,w.Detail})
            if(label.IsVisible || label.ActualWidth>0)
                Require(label.TranslatePoint(new Point(label.ActualWidth,0),b).X<=1000,"Text overrun "+label.Text);
        var bitmap=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        bitmap.Render(b);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Open(file+".png",FileMode.CreateNew);
        encoder.Save(output);
    }

    private static void Panels(Fixtures f,string folder)
    {
        var cpu=new Neural(f.Image,f.Time);
        var pixels=new float[EyeCrop.Pair];
        long now=1_000_000,id=0;
        using var run=new Session(cpu,()=>now);
        var w=new FitWindow(run);
        void Feed(Drawing frame)
        {
            now+=frame.Delay>0?frame.Delay:22000;
            frame.Expand(pixels);
            id++;
            run.Feed(new(1,id,now,id,(int)(id%3)),pixels);
            w.Refresh();
        }
        void Save(string name)=>Shot(w,Path.Combine(folder,name));
        Save("01-open");
        w.Press();
        var clip=f.Clips.First(c=>c.Kind=="LR");
        foreach(var d in f.Clips[0].Frames.Take(14))Feed(d);
        Require(w.Shown.Stable && cpu.Empty,"No preview prediction");
        Save("02-preview");
        var old=w.Shown;
        w.Press();
        w.Press(old);
        Require(w.Shown.Stage==Stage.Lighting && w.Empty,"Confirmation clears preview");
        bool left=false,right=false;
        for(int i=0;i<clip.Frames.Length;i++)
        {
            Feed(clip.Frames[i]);
            if(i==3)Save("03-rest");
            if(!left && w.LeftTile.Lit){Save("04-left");left=true;}
            if(!right && w.RightTile.Lit){Save("05-right");right=true;}
        }
        Require(left && right && run.Same.Sequence.Total==2 && w.Shared==null,"TCN on the real tiles");
        var ending=w.Shown;
        w.Press();
        w.Press(ending);
        Require(w.Shown.Stage==Stage.Done && w.Shared==null && run.Empty && w.Empty,"No automatic sharing");
        now+=550_000;
        w.Refresh();
        Save("06-done");
        w.Press();
        Require(w.Ended && w.Shared!=null && GoodSummary(w.Shared) && run.Empty && w.Empty,"Explicit handoff");
        string safe=w.Shared!;
        foreach(var bad in new[]{safe+" extra",safe+"\n",safe.Replace("gaps=","images="),safe.Replace("single=","single=-"),
            safe.Replace("tcn=","tcn=0,"),safe.Replace("denied=","denied=0,"),safe.Split(" recovery=")[0]})
            Require(!GoodSummary(bad),"Malformed handoff");
        Array.Clear(pixels);
        Console.WriteLine("PASS original free lamps, detached preview, history cleared, opt-in handoff");
    }
    private static bool GoodSummary(string s)=>Regex.IsMatch(s,
        @"\ATCN1 ms=[0-9]{1,5} frames=[0-9]{1,5} gaps=[0-9]{1,5} single=[0-9]+(,[0-9]+){8}"+
        @" tcn=[0-9]+(,[0-9]+){8} recovery=[0-9]+,[0-9]+ denied=[0-9]+(,[0-9]+){7}\z");
}
