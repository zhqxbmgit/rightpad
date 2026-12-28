extern alias capture;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Controls;
using Rightpad.Face.Natural;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;
using static Rightpad.Face.PersonalWindow.WindowChecks;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static int SampleSession(bool synthetic,string work)
    {
        string package=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        string task=Path.GetFullPath(Path.Combine(package,"..",".."));
        string evidence=Path.Combine(task,"evidence");
        string runtime=Path.Combine(task,"candidate","natural","runtime");
        if(package.StartsWith(@"\\",StringComparison.Ordinal) ||
            package!=Path.Combine(task,"candidate","personal-preview") ||
            work!=Path.Combine(evidence,synthetic?"sample-pattern":"sample-once") ||
            !Directory.Exists(work) || Directory.EnumerateFileSystemEntries(work).Any() ||
            !File.Exists(Path.Combine(package,"TinyVideo.exe")) || !File.Exists(Path.Combine(runtime,"natural.py"))) return 64;
        if(synthetic)
        {
            OpeningChecks(work);
            SampleChecks(work);
            AdaptiveChecks(work);
            CheckPipeline(runtime,work,true);
            Console.WriteLine("PASS P3o pattern only");
            return 0;
        }
        if(!Environment.UserInteractive || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !File.Exists(Path.Combine(evidence,"sample-ready.json"))) return 64;
        using var once=new FileStream(Path.Combine(work,"used"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        var link=TailLink.GuidedSession(runtime,work,false);
        var window=ShowOnce(link);
        if(!window.PreviewStarted)
        {
            Console.WriteLine("STOP sample not started");
            return 0;
        }
        Need(window.PreviewReleased && window.Stopped && window.Raster.Source==null &&
            window.CueCount==0 && link.Count==0 && link.StartTime==0,"sample release");
        if(window.SavedSummary is {} result) Console.WriteLine("LOCAL "+result);
        Console.WriteLine("PASS P3o released retained="+(window.SavedSummary!=null)+" state="+window.State);
        return 0;
    }

    private static void OpeningChecks(string dir)
    {
        foreach(string mode in new[]{"deadline","silent","focus","cancel","just-in-time"})
        {
            long now=Stopwatch.GetTimestamp();
            var done=new TaskCompletionSource();
            N.PersonalIngress? feed=null;
            var link=TailLink.GuidedFixture((s,token)=>{feed=s;return done.Task;},()=>now);
            var w=new ObservationWindow(null,true,link);
            Click(w,w.Go);
            now=Stopwatch.GetTimestamp();
            feed!.Preview.Measuring(now,-22,new byte[1920*1080*4],new byte[640*360*4]);
            w.TailTick();
            Click(w,w.Go);
            long origin=now;
            Need(w.State==PageState.Running && link.StartTime==0,"wait after preview");
            if(mode is "deadline" or "just-in-time")
            {
                var l=new N.MeasuredEye(new(2300,1200,260),17,null,110,30,12);
                var r=new N.MeasuredEye(new(1500,900,240),16,null,120,28,14);
                // The seventh frame is captured at 140 ms and delivered at 240 ms.
                int[] times=[20,40,60,80,100,120,240,260,280,300,366,14939,14959,14979,
                    mode=="deadline"?15000:14999];
                for(int i=0;i<times.Length;i++)
                {
                    now=origin+Clock.T(times[i]);
                    long at=now-Clock.T(i==6?100:10);
                    var p=new N.PersonalReading(i+1,i+1,at,at,i==2?-1:15,25,
                        i is 3 or 5?l with {Band=null}:l,i is 4 or 5?r with {Band=null}:r,
                        default,Missing:i==0,NoSites:i==1);
                    bool accepted=link.RepeatMeasurement(p);
                    Need(accepted==(times[i]<15000) && link.Count==0 && link.ReadOpening()==null,
                        $"exclusive cutoff, no early statistics or rows ({mode}, frame {i+1})");
                    Need((link.StartTime!=0)==(times[i]==14999),"four consecutive despite long gap");
                    w.TailTick();
                }
                if(mode=="just-in-time")
                {
                    Need(!link.ExpireOpening(origin+Clock.T(15000)) && !link.Lost,"deadline race");
                    Click(w,w.Go);
                }
            }
            else
            {
                now=origin+Clock.T(8000);
                w.TailTick();
                Need(!w.Stopped && w.TimeText.Text.Contains("7 秒"),"past old five second limit");
                if(mode=="focus") w.LoseFocus();
                else if(mode=="cancel") Click(w,w.Go);
                else { now=origin+Clock.T(15000);w.TailTick(); }
            }
            done.SetResult();
            Drain();
            Need(w.Stopped && w.PreviewReleased && w.State==PageState.Result && link.Count==0 &&
                link.StartTime==0 && w.CueCount==0 && w.SavedSummary==null,"clean opening exit "+mode);
            if(mode=="deadline")
            {
                Need(w.OpeningResult==new OpeningSummary(false,15000,14,1,1,1,1,2,2,3,7,3),"all opening counters");
                Capture(w,dir,"opening-timeout");
            }
            else if(mode=="silent") Need(w.OpeningResult is { Ready:false,Total:0 },"silent timeout");
            else Need(w.OpeningResult==null,"no opening report on manual stop");
            w.Close();
            Console.WriteLine("PASS opening "+mode);
        }
    }

    private static void SampleChecks(string dir)
    {
        var time=DateTime.UtcNow;
        string home=Directory.CreateDirectory(Path.Combine(dir,"profile")).FullName;
        string leaf=Path.Combine(home,"Rightpad.Face.Personal","SampleFixture-v1");
        EyeVault Open()=>EyeVault.Isolated(home,()=>time);
        foreach(string mode in new[]{"once","decline","focus","interrupt","failed-exit","long-loss","unstable","moved","scale","cancel","empty","trailing","no-sites","keep"})
        {
            long now=Stopwatch.GetTimestamp();
            var done=new TaskCompletionSource();
            N.PersonalIngress? ing=null;
            var link=TailLink.GuidedFixture((s,token)=>{ ing=s;return done.Task; },()=>now);
            var w=new ObservationWindow(null,true,link,testVault:Open);
            Need(!w.PreviewStarted && ing==null && w.OnceMark.Text.Contains('✓'),"default once");
            if(mode=="once") Capture(w,dir,"home");
            else Click(w,w.Compare);
            if(mode=="keep") Capture(w,dir,"compare");
            Click(w,w.Go);
            now=Stopwatch.GetTimestamp();
            ing!.Preview.Measuring(now,-22,new byte[1920*1080*4],new byte[640*360*4]);
            w.TailTick();
            Click(w,w.Go);
            Need(link.Count==0 && w.State==PageState.Running && w.Raster.Source==null,"exclude preview");
            var edge=new N.TailMotion.Edges(-9,8);
            var profile=new N.TailMotion.Profile(edge,edge,default,3);
            var l=new N.MeasuredEye(new(2300,1200,260),17,profile,110,30,12);
            var r=new N.MeasuredEye(new(1500,900,240),16,profile,120,28,14);
            var joint=new N.JointReading(12,20,new(130,7,-1,9),new(120,5,double.NaN,7));
            long confirmed=now;
            for(int n=1;n<=8;n++)
            {
                now=confirmed+Clock.T(20*n+(mode=="once"?8000:0));
                var at=now-Clock.T(10);
                bool ok=n is 1 or 4 ? link.MissFixture(n,at) :
                    link.RepeatMeasurement(new(n,n*2,at,at+Clock.T(4),15,25,l,r,joint));
                Need(ok && link.Count==0 && (link.StartTime!=0)==(n==8),"bounded acquisition and reset");
                w.TailTick();
                if(mode=="keep" && n==4) Capture(w,dir,"opening");
            }
            for(int i=1;i<=2500;i++)
            {
                int ms=i*20;
                now=link.StartTime+Clock.T(ms);
                long at=now-Clock.T(10);
                bool change=ms>=14000 && (ms-14000)%6000 is >=3720 and <3940 || ms is >=30500 and <30700;
                var reading=new N.PersonalReading(i+8,(i+8)*2,at,now-Clock.T(5),change?68:16,change?55:20,
                    l,i==500?r with { Band=null }:r,joint);
                bool loss=mode switch
                {
                    "keep"=>i is 900 or 901 or 904,
                    "once"=>i is >=100 and <=180,
                    "long-loss"=>i is >=900 and <=1210,
                    "unstable"=>i is >=900 and <=967 && i%3==0,
                    "empty"=>true,
                    "trailing"=>i>=2400,
                    _=>false
                };
                if(mode=="no-sites" && i==900) reading=reading with { NoSites=true };
                if(mode=="moved" && i is >=900 and <=950) reading=reading with { L=l with { Site=new(2570,1200,260) } };
                if(mode=="scale" && i is >=900 and <=950) reading=reading with { R=r with { Site=new(1500,900,165) } };
                if(mode=="keep")
                {
                    // Just over the original limits despite a small change vs the preceding reading.
                    if(i is >=905 and <=908)
                        reading=reading with { L=l with { Site=new(i==908?2418:2417,1200,260) } };
                    if(i is >=909 and <=912)
                        reading=reading with { R=r with { Site=new(1500,900,i==912?179:180) } };
                    if(i==916) reading=reading with { L=l with { Band=null } };
                }
                bool accepted=loss?link.MissFixture(i+8,at):link.RepeatMeasurement(reading);
                Need(accepted,"sample input");
                if(mode=="keep" && i is >=900 and <=919)
                {
                    var row=link.LatestFixture;
                    Need(link.Interrupted && !link.Lost && link.LastGoodAt==link.StartTime+Clock.T(17970) &&
                        row.L==default && row.R==default && row.Frame.Left==PersonalTrial.Empty && row.Frame.Right==PersonalTrial.Empty &&
                        row.Gap==(loss?BreakReason.NoFace:BreakReason.Reacquiring) &&
                        Enumerable.Range(0,3).All(m=>row.Compared.Row(m).Reset &&
                            row.Compared.Row(m).Report==Rightpad.Face.EyeStudy.Side.None),"gap invalidates all rows");
                }
                if(mode=="keep" && i==920 || mode=="once" && i==184 || mode=="long-loss" && i==1214)
                    Need(!link.Interrupted && link.LastGoodAt==at && link.LatestFixture.Gap==BreakReason.None,"new segment");
                if(i==940 && mode is "moved" or "scale" or "unstable") Need(link.Interrupted,"frozen anchor");
                w.TailTick();
                if(i==940 && mode=="keep") Capture(w,dir,"skipped");
                if(i==1490 && mode=="keep") Capture(w,dir,"cue");
                if(mode=="long-loss" && i==1170) Need(w.StageTag.Text.Contains("跳过"),"withhold unavailable prompt");
                if(i==1350 && mode=="cancel") { Click(w,w.Go);break; }
                if(i==1350 && mode=="interrupt") { w.LoseFocus();break; }
            }
            Need(!w.Stopped && w.State!=PageState.Review,"wait for workers");
            if(mode=="failed-exit") done.SetException(new IOException("fixture exit"));
            else done.SetResult();
            Drain();
            Need(w.Stopped,"release");
            if(mode is "interrupt" or "failed-exit" or "cancel")
                Need(w.OpeningResult==null,"no release of aborted opening statistics");
            else Need(w.OpeningResult==new OpeningSummary(true,mode=="once"?8160:160,8,2,0,0,0,0,0,0,6,4),
                "only pre-timer receipts, fast and delayed readiness");
            if(mode is "interrupt" or "failed-exit" or "cancel" or "empty")
                Need(link.Count==0 && w.State is PageState.Result or PageState.Error,"drop incomplete");
            else
            {
                Need(w.State==PageState.Review && w.PreviewReleased && link.Count==0,"ready for review "+mode);
                int intact=mode switch { "long-loss"=>6,"decline" or "focus"=>8,_=>7 };
                Need(w.Message.Text.Contains($"{intact} / 8"),"segment count "+mode);
                if(mode=="keep") Capture(w,dir,"review");
                Click(w,mode=="decline"?w.Uncertain:w.Followed);
                Need(link.Count==0 && !Directory.Exists(leaf),"no early persistence");
                if(mode=="once") Need(w.State==PageState.Result,"no escalation");
                else
                {
                    Need(w.State==PageState.Choice,"separate consent");
                    if(mode=="keep") { Capture(w,dir,"choice");Click(w,w.Go);Capture(w,dir,"kept"); }
                    if(mode=="decline") { Need(w.Message.Text.Contains("不确定"),"uncertain");Click(w,w.Back); }
                    else if(mode=="focus") w.LoseFocus();
                    else if(mode!="keep") Click(w,w.Back);
                }
            }
            Need((w.SavedSummary!=null)==(mode=="keep") && (mode=="keep" || !Directory.Exists(leaf)),"storage boundary "+mode);
            w.Close();
            Console.WriteLine("PASS sample "+mode);
        }
        Guid id;
        using(var vault=Open())
        {
            id=vault.Sweep().Single();
            var saved=vault.Read(id);
            Need(saved.Header.Version==2 && saved.Header.Marker==PersonalTrial.SegmentMarker,"versioned replay");
            var trial=saved.Trial;
            var result=trial.Analyze();
            Need(result.Candidates==2 && result.Windows.Count(p=>p.State==PairState.Multiple)==1 &&
                result.Windows[2].State==PairState.Interrupted && result.Windows[2].ConfirmedSide==null &&
                trial.Missing==3 && trial.Recovering==17 &&
                trial.Frames[499].Frame.Right.BandPct==null && trial.Frames[0].Frame.Right.Regions?.Mask==3 &&
                trial.Frames[0].Left.B==-1 && trial.Frames[0].Right.B==null,"paired replay and absence");
            Need(result.Segments==7 && result.Trace.Length==2200 && trial.Frames.Skip(700).Take(300).All(r=>
                r.Frame.Left==PersonalTrial.Empty && r.Frame.Right==PersonalTrial.Empty && r.Left==default && r.Right==default),
                "no usable data anywhere inside damaged segment");
            Need(result.Trace.Where(t=>PersonalTrial.Slot(t.At)==3).SequenceEqual(
                Replay.Run(trial.Frames.Skip(1000).Take(300).Select(f=>f.Frame))),"fresh replay after discarded block");
            var unsafeRows=trial.Frames.ToArray();
            unsafeRows[750]=unsafeRows[750] with { Left=trial.Frames[0].Left };
            Reject(()=>(trial with {Frames=unsafeRows}).Analyze(),"partial redaction");
            Reject(()=>(trial with {Skipped=8}).Analyze(),"unredacted skipped segment");
            var unconfirmed=(trial with {Labels=trial.Labels with { Answer=Review.Uncertain }}).Analyze();
            Need(unconfirmed.Candidates==0 && result.Trace.SequenceEqual(unconfirmed.Trace),"answer isolation");
            Reject(()=>vault.Save(trial with {Fixture=false}),"wrong source");
            Reject(()=>(trial with {Frames=trial.Frames[..^50]}).Analyze(),"short data");
            var win=new ObservationWindow(null,true,library:vault);
            Capture(win,dir,"library");
            Click(win,(Button)win.Entries.Children[0]);
            Need(win.Message.Text.Contains("2 个可配对"),"detail");
            Capture(win,dir,"detail");
            Click(win,win.Go);
            Capture(win,dir,"delete");
            Click(win,win.Go);
            Need(win.State==PageState.Detail && vault.Sweep().Length==1,"cancel delete");
            Click(win,win.Go);
            Click(win,win.Back);
            Need(vault.Sweep().Length==0,"confirm delete");
            win.Close();
            id=vault.Save(trial);
            string bad=Path.Combine(leaf,vault.Save(trial).ToString("N")+".rpe");
            var bytes=File.ReadAllBytes(bad);
            Need(!System.Text.Encoding.UTF8.GetString(bytes).Contains("Squint"),"plaintext");
            bytes[bytes.Length/2]^=1;
            File.WriteAllBytes(bad,bytes);
            Guid badId=Guid.ParseExact(Path.GetFileNameWithoutExtension(bad),"N");
            try { vault.Read(badId);throw new InvalidOperationException("corruption"); }
            catch(CryptographicException) { }
            vault.Delete(badId);
            File.Copy(Path.Combine(leaf,id.ToString("N")+".rpe"),Path.Combine(leaf,Guid.NewGuid().ToString("N")+".tmp"));
            time=time.AddDays(7);
            Reject(()=>vault.Read(id),"expired");
        }
        using(var after=Open())
            Need(after.Sweep().Length==0 && Directory.GetFiles(leaf).Length==1,"expiry and pending cleanup");
        Console.WriteLine("PASS segmented independent replay, fixed sites, four pairs, withheld prompts, redaction, trailing loss");
        Console.WriteLine("PASS private replay DPAPI tamper expiry delete recovery");
    }
}
