using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// No Window, image, model, device, fixture file, wall-clock sleep or real process.
internal static class UnpromptedTests
{
    private static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidDataException("synthetic " + name);
    }

    private static long T(long us) => (long)((Int128)us*Stopwatch.Frequency/1_000_000);

    private static bool Send(UnpromptedSession session,long seq,long at,long delay=0,
        double level=0,double shift=0,bool face=true,bool zero=false,double scale=1,int corrupt=-1,
        Side active=Side.None)
    {
        byte[] r=new byte[112],j=new byte[JointReading.Bytes],proof=new byte[32];
        static void Put(byte[] b,int i,long value) => BitConverter.TryWriteBytes(b.AsSpan(i),value);
        static void D(byte[] b,int i,double value) => Put(b,i,BitConverter.DoubleToInt64Bits(value));
        Put(r,0,seq); Put(j,0,seq);
        Put(r,8,at); Put(j,8,at); Put(r,16,at); Put(r,24,at);
        r[32]=r[36]=(byte)(face ? 1 : 0);
        double Level(int eye)=>active==Side.None?level:((eye==0)==(active==Side.Left)?89:42);
        for (int i=0;i<5;i++) D(r,40+i*8,face && i<2 ? Level(i)/100 : -1);
        D(j,16,face ? Level(0)/100 : -1); D(j,24,face ? Level(1)/100 : -1);
        for (int eye=0;eye<2;eye++)
        {
            int k=32+eye*32;
            double w=eye==0 ? 50 : 100;
            D(j,k,face ? w : -4096);
            for (int i=0;i<3;i++)
            {
                double rest=zero && i==0 ? 0 : (i==1 ? .18 : .24)*scale;
                D(j,k+8*(i+1),face ? w*rest*(1-(Level(eye)+(1-i)*shift)/100) : -4096);
            }
        }
        var reading=Reading.Decode(r,seq,at,proof,out _);
        if (corrupt>=0) j[corrupt]^=1;
        return session.Record(reading,j,seq,at+delay);
    }

    private static void Feed(UnpromptedSession s,int cycles=3,int end=45000,double scale=1,long offset=0,
        bool broken=false,bool shallow=false,int direction=1)
    {
        long seq=0;
        for (int ms=0;ms<=end;ms+=20)
        {
            double level=0,shift=0;
            if (ms>=4000 && ms<4000+cycles*1000 || ms>=18000 && ms<22000)
                level=(ms%1000) switch { 0=>65,20=>shallow ? 70 : 85,40=>shallow ? 70 : 90,_=>0 };
            if (ms is >=16000 and <=16080)
            {
                level=40+8*((ms-16000)/20);
                shift=ms switch { 16020=>4,16060=>-4,_=>0 };
            }
            if (broken && ms==16040) seq++;
            long delay=broken && ms>=24000 ? T(ms==24000 ? 100001 : 100000) : 0;
            bool more=Send(s,++seq,offset+T(ms*1000L),delay,level,direction*shift,
                face:!broken || ms!=23000,scale:scale);
            Check(more==(ms<45000),"phase "+ms+" "+s.Phase);
        }
    }

    private static string Full(int cycles=3,double scale=1,long offset=0,bool broken=false,bool shallow=false,int direction=1)
    {
        using var s=new UnpromptedSession();
        Feed(s,cycles,scale:scale,offset:offset,broken:broken,shallow:shallow,direction:direction);
        Check(s.Phase==WatchPhase.Complete && s.Released,"released");
        Check(!Send(s,3000,T(47000000)),"late packet");
        var value=s.TakeSummary()!;
        Check(value!=null && s.TakeSummary()==null,"one-shot");
        return value!;
    }

    private static void References()
    {
        var summary=Full();
        Console.WriteLine("SYNTHETIC "+summary);
        Check(summary==Full(scale:.5,offset:T(123456)),"independent scale and origin");
        Check(summary.Contains("rest=142 cycles=3 standard=True center=True") &&
            summary.Contains("frames=1500 spanUs=29980000 rawUs=29980000") &&
            summary.Contains("changes=5 recovered=5") && summary.Contains("scores=1/"),"same-session calibration");
        foreach (int direction in new[]{1,0,-1})
        {
            var row=direction==1 ? summary : Full(direction:direction);
            foreach (string method in new[]{"LinearLocal","TemplateLocal","Linear","Template"})
            {
                var fields=row.Split(' ').Single(x=>x.StartsWith(method+"=")).Split('/');
                int side=method.EndsWith("Local") ? direction : 0;
                Check(fields[1]==(side>0 ? "1" : "0") && fields[2]==(side<0 ? "1" : "0"),"local order "+method);
            }
        }
        foreach (int cycles in new[]{0,2})
        {
            var few=Full(cycles);
            Check(few.Contains($"cycles={cycles} standard=False center=False") && few.Contains("rawUs=29980000 commonUs=0") &&
                few.Contains("Standard70=0/") && few.Contains("LinearLocal=0/") && few.Contains("scores=0/"),
                "no learning during measurement");
        }
        Check(Full(shallow:true).Contains("standard=False center=True"),"separate readiness");
        var cut=Full(broken:true);
        Check(cut.Contains("faceMissing=1 stale=1 gaps=1") && cut.Contains("staleEval=1 skippedEval=1 wideEval=0 interruptions=2") &&
            cut.Contains("scores=0/"),"no bridging loss, stale, skip");
        Console.WriteLine("PASS same-session geometry, disjoint 3+12+30 s, independent references, missing cycles, local order, immutable evaluation");
    }

    private static void Boundaries()
    {
        foreach (int count in new[]{44,45,46})
        {
            using var s=new UnpromptedSession();
            for (int i=0;i<150;i++)
                Send(s,i+1,T(i*20000),level:i>=8 && i<8+count ? 0 : 50,zero:count==46);
            Check(Send(s,151,T(3000000))==(count==45),"baseline count or zero site");
            Check(count==45 ? s.Phase==WatchPhase.Reference : s.Phase==WatchPhase.NoBaseline && s.Released,"baseline gate");
        }
        foreach (int ms in new[]{0,1000,4000,16020,45000})
        {
            using var s=new UnpromptedSession();
            if (ms>0) Feed(s,end:ms);
            s.Cancel();
            Check(s.Released && !Send(s,3000,T(47000000)) && s.TakeSummary()==null,"stop "+ms);
        }
        using (var s=new UnpromptedSession())
        {
            Send(s,1,0,face:false);
            Check(s.Phase==WatchPhase.Waiting,"no face");
            Send(s,2,T(20000));
            Check(Send(s,3,T(1519999),face:false) && !Send(s,4,T(1520000)) &&
                s.Phase==WatchPhase.Lost && s.Released,"lost target");
        }
        foreach (int fault in new[]{0,1,2,3,4})
        {
            using var s=new UnpromptedSession();
            Send(s,1,T(20000),T(30000));
            try
            {
                Send(s,fault==0 ? 1 : 2,T(fault==1 ? 20000 : 40000),fault==2 ? 0 : T(30000),
                    corrupt:fault switch { 3=>0,4=>8,_=>-1 });
                throw new Exception("accepted disorder");
            }
            catch (InvalidDataException) { Check(s.Released && s.Phase==WatchPhase.Failed,"order"); }
        }
        foreach (long extra in new[]{0L,1L})
        {
            using var s=new UnpromptedSession();
            Feed(s,end:15000);
            long seq=751, at=T(15050000)+extra;
            Send(s,++seq,at);
            for (int i=1;i<=1498;i++) Send(s,++seq,at+T(20000*i));
            Check(s.TakeSummary()!.Contains($"skippedEval=0 wideEval={extra} interruptions={extra} "),"50 ms plus one tick");
        }
        Console.WriteLine("PASS 44/45 baseline, zero site, stop by phase, 1500 ms loss, disorder, mismatched RFJ1, 50 ms + 1 tick, 100/100.001 ms");
    }

    private static void Lifecycle()
    {
        int starts=0,closes=0;
        var pending=new TaskCompletionSource();
        using (var run=new UnpromptedRun((s,token)=>{
            starts++;
            token.Register(()=>pending.TrySetCanceled(token));
            return pending.Task;
        }))
        {
            var panel=new UnpromptedWindow.Panel(run,()=>closes++);
            panel.Root.Measure(new Size(520,double.PositiveInfinity));
            panel.Root.Arrange(new Rect(0,0,520,panel.Root.DesiredSize.Height));
            Check(starts==0 && panel.Stop.ActualWidth>=200 && panel.Begin.ActualHeight>=60 &&
                panel.Stop.TranslatePoint(new Point(),panel.Root).X+panel.Stop.ActualWidth<=panel.Root.ActualWidth,"offscreen layout");
            panel.Begin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            run.Start(0);
            Check(starts==1 && !panel.Begin.IsEnabled && (string)panel.Stop.Content=="立即停止","single start");
            panel.Stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(closes==1 && run.Stopped && run.Drained && run.Join()==null && run.Session.Released,"button stop");
        }
        foreach (int mode in new[]{0,1,2})
        {
            using var run=new UnpromptedRun((_,token)=>Task.Delay(Timeout.Infinite,token));
            run.Start(0);
            if (mode==0) run.Tick(T(500001));
            else
            {
                if (mode==1) Send(run.Session,1,0);
                int limit=mode==1 ? 15 : 120;
                for (int i=1;i<=limit;i++) { Check(!run.Stopped,"early timeout"); run.Tick(T(i*100000)); }
            }
            Check(run.Stopped && run.Join()==null && run.Session.Released,"timeout");
        }
        foreach (int mode in new[]{0,1,2,3})
        {
            using var run=new UnpromptedRun((s,_)=>{
                if (mode!=3) Feed(s);
                return mode==2 ? Task.FromException(new IOException("synthetic")) : Task.CompletedTask;
            });
            run.Start(0);
            if (mode==1) run.Stop();
            try { Check((run.Join()!=null)==(mode==0) && mode!=2,"publication"); }
            catch (IOException) when (mode==2) { Check(run.Session.TakeSummary()==null,"worker failure"); }
        }
        Console.WriteLine("PASS offscreen controls, no auto-start, cancel in flight, idle/lost/UI timeouts, early exit, failed close, one-shot summary");
    }

    private static void Lights()
    {
        var lamps=new EyeLights();
        var board=new LightsWindow.Board(lamps);
        board.Root.Measure(new Size(550,double.PositiveInfinity));
        board.Root.Arrange(new Rect(0,0,550,board.Root.DesiredSize.Height));
        Check(board.Main.ActualWidth>=200 && board.Other.ActualHeight>=60 &&
            board.Left.Box.ActualWidth>=200 && board.Right.Box.ActualHeight>=90 &&
            board.FastLeft.Box.ActualHeight>=90 && board.Root.DesiredSize.Height<=635,"lights layout");
        using(var s=new UnpromptedSession(lights:lamps))
        {
            long seq=0;
            for(int ms=0;ms<=180000;ms+=20)
            {
                long at=T(ms*1000L);
                double level=ms>=4000 && ms<7000 ? (ms%1000) switch { 0=>65,20=>85,40=>90,_=>0 } : 0;
                Side active=ms switch { >=100 and <500=>Side.Left, >=1600 and <2000=>Side.Right,
                    >=16000 and <16800=>Side.Left, >=18000 and <18500=>Side.Right,
                    >=19000 and <19300=>Side.Right, >=175000 and <175500=>Side.Left, _=>Side.None };
                bool more=Send(s,++seq,at,level:level,active:active);
                Check(more==(ms<180000),"lights duration");
                if(ms==200)
                {
                    board.Refresh(at,true);
                    Check(lamps.Read(at)==(1,0,Side.Left) && board.FastLeft.State.Text=="已触发" &&
                        lamps.SnapshotAt(at).ScoreL==89 && lamps.SnapshotAt(at).ScoreR==42,"no preparatory wait");
                }
                if(ms==2100)
                {
                    Check(lamps.Read(at)==(1,1,Side.Right),"live while learning");
                    lamps.Reset(at);
                }
                if(ms==7000) Check(s.Phase==WatchPhase.Measuring,"automatic handoff");
                if(ms==15000) Check(s.Phase==WatchPhase.Measuring && lamps.Read(at)==(0,0,Side.None),"lights reference");
                if(ms==16700)
                {
                    board.Refresh(at,true);
                    Check(lamps.Read(at)==(1,0,Side.Left) && board.Left.State.Text=="已触发" &&
                        board.Right.Count.Text=="0","left single");
                    lamps.Reset(at);
                    lamps.Pulse(Side.Right,at-1,at+1);
                }
                if(ms==17900) Check(lamps.Read(at)==(0,0,Side.None) && lamps.SnapshotAt(at).FastL==0,"reset while closed");
                if(ms==19400) Check(lamps.Read(at)==(0,2,Side.Right),"right rearm");
                if(ms==21000) Check(lamps.Read(at)==(0,2,Side.None),"lights decay");
                if(ms==175500) Check(lamps.Read(at)==(1,2,Side.Left),"extended live");
            }
            Check(s.Released && s.TakeSummary()==null && s.Phase==WatchPhase.Complete,"lights no report");
            string stats=lamps.Report();
            Check(stats.Contains("oldPublished=6 oldApplied=2 fastPublished=6 fastApplied=2") &&
                stats.Contains("oldL=1 oldR=1 fastL=1 fastR=1") &&
                stats.Contains("oldL=2 oldR=2 fastL=2 fastR=2") && stats==lamps.Report(),"paired counters");
        }
        foreach(int cycles in new[]{0,3})
        {
            using var s=new UnpromptedSession(lights:new EyeLights());
            long seq=0;
            for(int ms=0;ms<=25000;ms+=20)
            {
                double level=ms>=16000 && ms<16000+1000*cycles ? (ms%1000) switch { 0=>65,20=>85,40=>90,_=>0 } : 0;
                if(!Send(s,++seq,T(ms*1000L),level:level)) break;
                if(ms==15000) Check(s.Phase==WatchPhase.Reference,"extra natural time");
            }
            Check(s.Phase==(cycles==0?WatchPhase.Reference:WatchPhase.Measuring),"late reference");
            Check(!Send(s,++seq,T(26700000),face:false) && s.Phase==WatchPhase.Lost,"lights loss");
            Check(s.Released && s.TakeSummary()==null,"lights release");
        }
        var direct=new ImmediateBlink();
        for(int ms=0;ms<3000;ms+=20)
        {
            var pair=ms switch {
                <100 or >=500 and <600 or >=1100 and <1200 or >=1600 and <1700 => (0,0),
                <200 => (85,80), <500 => (30,70), <640 => (88,40), <1100 => (35,88),
                <1600 => (85,85), _ => (81,40) };
            Check(direct.Step(ms*1000L,ms!=1740,pair.Item1,pair.Item2)==Side.None,"blink, reversal, gap");
        }
        CompareLights();
        Console.WriteLine("PASS immediate, automatic Standard70, 180 seconds");
        Console.WriteLine("PASS lights offline");
    }

    private static void CompareLights()
    {
        foreach(bool swap in new[]{false,true})
        {
            var quick=new SensitiveBlink();
            var original=new ImmediateBlink();
            long us=0;
            void Step(int l,int r,Side expected=Side.None,bool valid=true)
            {
                us+=20000;
                if(swap) (l,r)=(r,l);
                var old=original.Step(us,valid,l,r);
                Check(old==Side.None,"control must abstain");
                var result=quick.Step(us,valid,l,r,old,null);
                Check(result==(swap && expected==Side.Left ? Side.Right:expected),"sensitivity parity");
            }
            void Relax() { Step(20,20); Step(20,20); }
            Relax();
            Step(54,43); Step(55,44,Side.Left); Step(55,44); Relax();
            Step(70,68); Step(85,85); Step(70,66); Relax();
            Step(60,40); Step(40,60); Step(40,60); Relax();
            Step(55,43); Step(55,43,valid:false); Step(55,43); Step(55,43); Relax();
            Step(54,43); Relax();
            Step(35,35); Relax();
            quick.End();
            Check(quick.Count("changes")==6 && quick.Count("recovered")==5 &&
                quick.Count("sensitiveOnly")==1 && quick.Count("weak")==1 && quick.Count("similar")==1 &&
                quick.Count("reversed")==1 && quick.Count("interrupted")==1,"sensitive report");
        }
        var lights=new EyeLights();
        lights.Observe(0,1,1,true,false,false,10,10,Side.None,"Rest");
        lights.Observe(20000,2,2,true,false,false,60,45,Side.None,"Natural");
        lights.Observe(40000,3,3,true,false,false,60,45,Side.None,"BothClosed");
        lights.Observe(60000,4,4,false,false,true,-1,-1,Side.None,"Interrupted");
        Check(lights.SnapshotAt(4).ScoreL==-1 && lights.Report().Contains("old_BothClosed=1"),"diagnostics separation");
        Console.WriteLine("PASS paired lights offline");
    }

    internal static int Near()
    {
        OfficialScores.Test();
        Lights();
        foreach(int mode in new[]{0,1,2,3})
        {
            using var s=new UnpromptedSession(true);
            int left=0,right=0;
            long seq=0;
            for(int ms=0;ms<=50_000;ms+=20)
            {
                long at=T(ms*1000L);
                string cue=s.Instruction(at);
                bool l=cue=="轻闭左眼一次",r=cue=="轻闭右眼一次";
                if(ms>=20000 && ms%5000==0) { if(l) left++; if(r) right++; }
                bool blink=ms>=4000 && ms<7000 && mode!=2;
                double level=blink ? (ms%1000) switch { 0=>65,20=>85,40=>90,_=>0 } : 0;
                int local=ms%5000;
                bool act=local is >=500 and <800 || mode==1 && local is >=1400 and <1700;
                bool more=Send(s,++seq,at,active:act && (l || r)?(l?Side.Left:Side.Right):Side.None,level:level);
                if(mode==3 && ms==30_000) { s.Cancel(); break; }
                Check(more==(ms<50_000),"near duration");
            }
            var summary=s.TakeSummary();
            Check(s.Released && s.TakeSummary()==null,"near one-shot");
            if(mode==3) { Check(summary==null,"near cancel"); continue; }
            Check(left==2 && right==2 && summary!=null,"balanced guide");
            var rows=summary!.Split('\n');
            Check(rows.Count(x=>x.StartsWith("BLOCK "))==7 &&
                rows.Count(x=>x.StartsWith("Supported "))==7 &&
                rows.Count(x=>x.StartsWith("Geometry100 "))==7 &&
                rows.Count(x=>x.StartsWith("Joint50 ready="+(mode!=2)))==7 &&
                rows.Count(x=>x.StartsWith("Joint100 ready="+(mode!=2)))==7 &&
                rows.Count(x=>x.Contains(mode==1?"status=Multiple":"status=Unique"))==4 &&
                rows.Count(x=>x.StartsWith("FIRST "))==4,"near matching");
            Check(rows.Count(x=>x.StartsWith("Geometry80 first=Left"))==2 &&
                rows.Count(x=>x.StartsWith("Geometry80 first=Right"))==2,"side parity");
            if(mode==2) Check(summary.Contains("standard=False center=False"),"missing reference");
        }
        using var run=new UnpromptedRun((_,_)=>throw new InvalidOperationException("unexpected capture"),true);
        var panel=new UnpromptedWindow.Panel(run,()=>{});
        panel.Root.Measure(new Size(550,double.PositiveInfinity));
        panel.Root.Arrange(new Rect(0,0,550,panel.Root.DesiredSize.Height));
        Check(!run.Started && panel.Begin.ActualHeight>=60 && panel.Stop.Width>=200,"near idle");
        string? selected="none";
        var options=UnpromptedWindow.Confirmation(x=>selected=x);
        var buttons=options.Children.OfType<Button>().ToArray();
        foreach(var b in buttons) b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(buttons.Length==3 && selected==null,"discard");
        Optics.Test();
        Console.WriteLine("PASS near offline");
        return 0;
    }

    internal static int Run()
    {
        Reading.Test();
        byte[] data=new byte[JointReading.Bytes];
        double[] values=[.7,.2,50,10,12,-1,50,8,9,10];
        for (int i=0;i<values.Length;i++) BitConverter.TryWriteBytes(data.AsSpan(16+i*8),values[i]);
        JointReading.Fixture(data);
        PreparationTests.Run();
        BlinkReferenceTests.Run();
        RightComparisonTests.Run();
        StreamComparisonTests.Run();
        References();
        Boundaries();
        Lifecycle();
        Console.WriteLine("PASS integration offline");
        return 0;
    }
}
