using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Camera;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Natural;

// Synthetic and explicit view entries share the same pipeline. Only a completed
// guide releases its timeline to the model, after acquisition has exited.
internal sealed class ReplayGuide(string runtime, string work, bool offline)
{
    private static readonly Cue[] Plan = new EyeStudy(true,true).Cues;
    private readonly long[] marks = new long[Plan.Length+1];
    private readonly DisplaySlot slot = new(360);
    private volatile int phase = -1;
    private volatile bool replaying;
    private volatile bool playing;
    private volatile int received;
    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidDataException(detail);
    }

    private static byte[][] Fixtures(string work)
    {
        var folder = Path.GetFullPath(Path.Combine(work, "../../../20261216-140346-790-face-t10-3m-r1/evidence"));
        byte[] Read(string suffix, string hash)
        {
            var bytes = File.ReadAllBytes(Path.Combine(folder,"eye_01_"+suffix+".png"));
            Require(Convert.ToHexString(SHA256.HashData(bytes)).Equals(hash,StringComparison.OrdinalIgnoreCase),"fixture");
            using var input = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = input;
            bitmap.DecodePixelWidth = 640;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            var image = new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
            var data = new byte[1920*1080*4];
            int offset = 4*((1080-image.PixelHeight)/2*1920+640);
            image.CopyPixels(Int32Rect.Empty,data,1920*4,offset);
            return data;
        }
        return [
            Read("eyes_open","c684b8a41d4ac7a98ef84e986007c51a4de53c23c3da91f215ea2025002d70e7"),
            Read("image_right_eye_closed","c7bf1e045a8bfdc8c7f50170ed48316218e969c56f6702ab3210a1b2df2042dc"),
            Read("image_left_eye_closed","0e2bcc7b516fc651928549f142fce091bf2d94d9c208f86d29960f187d26dd29"),
            Read("both_eyes_closed","8394de58ce621577b24156e775d078ca4cf48dd8cb0dc3a9dcca12530fb3b45a")];
    }

    private int Pattern(long at)
    {
        int p=phase;
        while (p>=0 && marks[p]>at) p--;
        if (p<0) return 0;
        double elapsed=Stopwatch.GetElapsedTime(marks[p],at).TotalSeconds;
        return p switch {
            1 or 2 when elapsed is >=.4 and <.65 => 3,
            4 or 8 when elapsed is >=.25 and <.7 => 1,
            6 or 10 when elapsed is >=.25 and <.7 => 2,
            _ => 0
        };
    }

    private async Task<string?> ProcessFrames(CancellationToken stop, bool badProof)
    {
        var synthetic = offline ? Fixtures(work) : null;
        string name = "rpguide-"+Guid.NewGuid().ToString("N");
        using var pipe = LocalWorker.Server(name);
        using var signal = new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\"+name,out bool created);
        Require(created,"stop signal");
        string home=Directory.GetParent(runtime)!.FullName;
        using var child = new OwnedChild(Path.Combine(runtime,"python.exe"),work,
            "-I","-B","-S",Path.Combine(home,"guide.py"),home,offline ? "offline" : "view",
            name,Environment.ProcessId.ToString());
        using var deadline=new CancellationTokenSource(20000);
        using var startup=stop.Register(deadline.Cancel);
        var token=deadline.Token;
        using var end=CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var notify=stop.Register(()=>signal.Set());
        var mailbox=new Frames(1080);
        var pixels=new byte[mailbox.Length];
        var preview=new byte[640*360*4];
        var request=new byte[24];
        var reply=new byte[113];
        var tag=new byte[4];
        bool ack=false, connected=false;
        Task? camera=null;
        int valid=0;
        long prior=0, first=0, posted=0;
        try
        {
            await pipe.WaitForConnectionAsync(token);
            Require(LocalWorker.Matches(pipe,child),"model peer");
            await pipe.ReadExactlyAsync(reply.AsMemory(0,24),token);
            Require(reply.AsSpan(0,4).SequenceEqual("RPG1"u8) &&
                BitConverter.ToInt32(reply,4)==(offline?1:2) &&
                BitConverter.ToInt64(reply,8)==Stopwatch.Frequency &&
                BitConverter.ToInt64(reply,16)==child.Pid,"guide handshake");
            startup.Dispose();
            stop.ThrowIfCancellationRequested();
            connected=true;
            Console.WriteLine($"GUIDE pid={child.Pid} offline={offline}");
            camera=Camera.Program.Capture(offline?"PatternGuideRate60":"Rate60",60,mailbox,end.Token,
                compare:true,currentFraming:true);
            deadline.CancelAfter(20000);
            long number=0;
            while (!stop.IsCancellationRequested && phase<Plan.Length)
            {
                token.ThrowIfCancellationRequested();
                if (camera.IsCompleted) { await camera; throw new InvalidDataException("capture ended"); }
                if (!mailbox.Copy(pixels,out long at)) { await Task.Delay(2,token); continue; }
                Require(at>prior && at<=Stopwatch.GetTimestamp(),"frame order");
                if (Stopwatch.GetElapsedTime(at).TotalMilliseconds>100) continue;
                if (synthetic!=null)
                {
                    Require(pixels[2]==255 && pixels[0]==0 && pixels[^4]==255 && pixels[^3]==128,"rotated pattern");
                    synthetic[Pattern(at)].CopyTo(pixels,0);
                }
                first=first==0?at:first;
                prior=at;
                BitConverter.TryWriteBytes(request.AsSpan(),++number);
                BitConverter.TryWriteBytes(request.AsSpan(8),at);
                BitConverter.TryWriteBytes(request.AsSpan(16),(long)pixels.Length);
                deadline.CancelAfter(3000);
                await pipe.WriteAsync(request,token);
                await pipe.WriteAsync(pixels,token);
                var proof=SHA256.HashData(pixels);
                await pipe.ReadExactlyAsync(reply,token);
                if (offline && badProof && number==6) proof[0]^=1;
                var reading=Reading.Decode(reply[..112],number,at,proof,out _);
                Require(reply[112]<=1 && (reply[112]==0 || reading.Found),"crop state");
                bool good=reply[112]==1 && Stopwatch.GetElapsedTime(at).TotalMilliseconds<=100;
                if (good) valid++;
                received=(int)number;
                if (!stop.IsCancellationRequested && (posted==0 || Stopwatch.GetElapsedTime(posted,at).TotalMilliseconds>=30))
                {
                    posted=at;
                    Session.SamplePreview(pixels,preview,1080);
                    slot.Post(preview,new Reading(at,good,[]));
                }
                deadline.CancelAfter(5000);
            }
            end.Cancel();
            await camera;
            mailbox.Close();
            slot.Clear();
            Array.Clear(pixels);
            Array.Clear(preview);
            replaying=true;
            Console.WriteLine($"GUIDE_CAPTURE stopped=true frames={number} usable={valid} spanMs={Stopwatch.GetElapsedTime(first,prior).TotalMilliseconds:F0}");
            bool analyze=!stop.IsCancellationRequested && phase==Plan.Length && valid>=3;
            var elapsed=Stopwatch.GetElapsedTime(first,prior).TotalSeconds;
            if(analyze && elapsed>=45)
            {
                Console.WriteLine(FormattableString.Invariant($"GUIDE_RATE usableHz={(valid-1)/elapsed:F2}"));
                if(offline) Require((valid-1)/elapsed>=55,"insufficient throughput");
            }
            Array.Clear(request);
            deadline.CancelAfter(6000);
            if (analyze) BitConverter.TryWriteBytes(request.AsSpan(16),marks.LongLength*8);
            await pipe.WriteAsync(request,token);
            if (analyze)
            {
                var timeline = new byte[marks.Length*8];
                Buffer.BlockCopy(marks,0,timeline,0,timeline.Length);
                await pipe.WriteAsync(timeline,token);
                await pipe.ReadExactlyAsync(tag,token);
                Require(tag.AsSpan().SequenceEqual("PLAY"u8),"replay start");
                playing=true;
                deadline.CancelAfter(45000);
            }
            using var interrupt=stop.Register(()=>deadline.CancelAfter(3000));
            await pipe.ReadExactlyAsync(tag,token);
            if (tag.AsSpan().SequenceEqual("STOP"u8))
            {
                ack=true;
                Require(stop.IsCancellationRequested,"unexpected stop");
                return null;
            }
            Require(analyze && tag.AsSpan().SequenceEqual("DONE"u8),"replay finish");
            await pipe.ReadExactlyAsync(tag,token);
            int length=BitConverter.ToInt32(tag);
            Require(length is >0 and <=65536,"summary size");
            var report=new byte[length];
            await pipe.ReadExactlyAsync(report,token);
            ack=true;
            Require(report.All(b=>b==10 || b is >=32 and <=126),"summary encoding");
            string text=Encoding.ASCII.GetString(report);
            Require(text.StartsWith($"GUIDE frames={number} ",StringComparison.Ordinal) &&
                text.Split('\n',StringSplitOptions.RemoveEmptyEntries).All(line=>
                    line.Split(' ')[0] is "GUIDE" or "BLOCK" or "REFERENCE" or "CHANGES" or "EVENT" or "PAIRED"),"summary");
            return stop.IsCancellationRequested ? null : text;
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested && !connected)
        { return null; }
        finally
        {
            end.Cancel();
            mailbox.Close();
            Array.Clear(pixels);
            Array.Clear(preview);
            slot.Clear();
            pipe.Dispose();
            try { if(camera!=null) await camera; }
            finally
            {
                var watch=Stopwatch.StartNew();
                if (ack)
                    while(!child.Exited && watch.ElapsedMilliseconds<2000) await Task.Delay(10);
                bool forced=!child.Exited;
                child.CloseJob();
                while (!child.Exited && watch.ElapsedMilliseconds<6000) await Task.Delay(10);
                Require(child.Exited,"model not released");
                Console.WriteLine($"GUIDE_EXIT pid={child.Pid} ack={ack} forced={forced} code={child.ExitCode} peakMiB={Camera.Program.PeakMiB(child):F1}");
                if(ack) Require(!forced && child.ExitCode==0,"unclean shutdown");
            }
        }
    }

    private static EyeWindow.Panel Panel()
    {
        var panel=new EyeWindow.Panel(true);
        panel.Step.Text="双眼观察    ·    不发按键";
        panel.Help.Text="按自己的左右各做两次，另一眼自然跟着眯就好。";
        panel.Readout.Text="眼区仅在内存中对比，结束后清除";
        return panel;
    }

    private static void After(EyeWindow.Panel panel,bool running)
    {
        panel.Step.Text=running ? "取景已结束" : "正在停止取景";
        panel.Main.Text=running ? "正在对比双眼读数" : "动作已完成";
        panel.Counter.Text="";
        panel.Help.Text=running ? "可以切换窗口或最小化。分析完成后自动关闭。":"不需要再做动作。";
        panel.Readout.Text=running ? "取消会清除本次眼区缓存":"正在清空预览…";
        panel.Stop.Content="取消";
    }

    private static void Layout()
    {
        Require(Plan.Length==12 && Plan.Sum(x=>x.Seconds)==50 &&
            Plan.Where(c=>c.Sample!=null).Select(c=>c.Sample).SequenceEqual(
                new[]{"natural","watch","left1","right1","left2","right2"}),"guide order");
        foreach(var size in new[]{new Size(600,416),new Size(800,530)})
        {
            var p=Panel();
            void Check()
            {
                p.Root.Measure(size); p.Root.Arrange(new Rect(size)); p.Root.UpdateLayout();
                var corner=p.Stop.TranslatePoint(new Point(p.Stop.ActualWidth,p.Stop.ActualHeight),p.Root);
                Require(p.Stop.ActualWidth>=150 && p.Stop.ActualHeight>=54 &&
                    corner.X<=size.Width && corner.Y<=size.Height && p.Main.ActualHeight>=40 &&
                    p.Root.Children[^1].RenderSize.Height>=55,"guide layout");
            }
            Check(); p.Loading(); Check();
            foreach(var cue in Plan) { p.Prompt(cue); Check(); }
            After(p,false); Check(); After(p,true); Check();
        }
        Console.WriteLine("PASS 50s cue order and offline layout");
    }

    private string? Guide(string scenario)
    {
        Require(offline ? scenario is "idle" or "stop" or "focus" or "minimized" or "fault" or "cancelReplay" or "closeReplay" or "full" :
            scenario=="view","entry");
        var panel=Panel();
        Window? window=null;
        if(!offline)
        {
            var area=SystemParameters.WorkArea;
            double w=Math.Min(842,area.Width-36), h=Math.Min(592,area.Height-44);
            window=new Window {
                Title="rightpad    ·    双眼观察", ShowActivated=false, Topmost=false,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=area.Right-w-18,Top=area.Top+18,
                Background=new SolidColorBrush(Color.FromRgb(14,24,39)),Width=w,Height=h,
                ResizeMode=ResizeMode.CanMinimize,Content=panel.Root
            };
        }
        var pixels=new byte[640*360*4];
        var rect=new Int32Rect(0,0,640,360);
        using var stop=new CancellationTokenSource();
        var loop=new DispatcherFrame();
        var timer=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(20)};
        Task<string?>? worker=null;
        long since=Stopwatch.GetTimestamp(), last=0, pair=0, tick=0;
        int drawn=0;
        bool closed=false, showingReplay=false, testedReplay=false;
        string reason="user";
        void Clear()
        {
            last=0; Array.Clear(pixels); slot.Clear();
            panel.Bitmap.WritePixels(rect,pixels,640*4,0);
        }
        void Finish(string why)
        {
            if(closed) return;
            closed=true; reason=why;
            timer.Stop();
            if(why!="worker") stop.Cancel();
            Clear();
            loop.Continue=false;
        }
        void End(string why)
        {
            if(closed) return;
            Finish(why);
            window?.Close();
        }
        void Backgrounded(string why)
        {
            // The UI has already committed to ending capture at the last mark.
            // Do not cancel the in-flight shutdown or the subsequent replay.
            if(worker!=null && phase<Plan.Length) End(why);
        }
        void CheckBackground(string stage)
        {
            Backgrounded("focus");
            Backgrounded("minimized");
            Require(!closed && !stop.IsCancellationRequested,"background stopped "+stage);
            Console.WriteLine("PASS focus and minimize preserve "+stage);
        }
        panel.Begin.Click+=(_,_)=>{
            if(worker!=null || closed) return;
            panel.Loading();
            since=Stopwatch.GetTimestamp();
            worker=Task.Run(()=>ProcessFrames(stop.Token,scenario=="fault"));
        };
        panel.Stop.Click+=(_,_)=>End("button");
        if(window!=null)
        {
            window.Closing+=(_,_)=>Finish("close");
            window.StateChanged+=(_,_)=>{if(window.WindowState==WindowState.Minimized) Backgrounded("minimized");};
            window.Deactivated+=(_,_)=>Backgrounded("focus");
        }
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        timer.Tick+=(_,_)=>{
            long now=Stopwatch.GetTimestamp();
            double elapsed=Stopwatch.GetElapsedTime(since,now).TotalSeconds;
            if(worker==null)
            {
                if(elapsed>=120) End("idle");
                return;
            }
            if(worker.IsCompleted) { End("worker"); return; }
            if(scenario is ("focus" or "minimized") && received>=6)
            { Backgrounded(scenario); return; }
            if(offline && playing && !testedReplay)
            {
                CheckBackground("replay");
                testedReplay=true;
                if(scenario=="closeReplay") { Finish("close"); return; }
            }
            if(scenario=="stop" && received>=6 || scenario=="cancelReplay" && playing)
            { Click(panel.Stop); return; }
            if(phase==Plan.Length)
            {
                if(replaying && !showingReplay) { showingReplay=true; After(panel,true); }
                if(elapsed>55) End("timeout");
                return;
            }
            if(phase>=0 && Stopwatch.GetElapsedTime(tick,now).TotalMilliseconds>500)
            { End("ui-delay"); return; }
            tick=now;
            var reading=slot.Take(pixels);
            if(reading!=null)
            {
                last=reading.At;
                panel.Bitmap.WritePixels(rect,pixels,640*4,0);
                drawn++;
                bool ok=reading.Found && Stopwatch.GetElapsedTime(last).TotalMilliseconds<=100;
                if(ok) pair=last;
                panel.Readout.Text=ok ? "双眼在画面内" : "等待稳定画面…";
            }
            else if(last!=0 && Stopwatch.GetElapsedTime(last).TotalMilliseconds>250)
            {
                Clear();
                panel.Readout.Text="等待画面…";
            }
            if(pair==0)
            {
                if(elapsed>=25) End("no-pair");
                return;
            }
            if(Stopwatch.GetElapsedTime(pair).TotalMilliseconds>=1500) { End("lost"); return; }
            double duration=phase<0 ? 0 : Plan[phase].Seconds*
                (scenario is "cancelReplay" or "closeReplay" ? .065 : 1);
            if(phase<0 || elapsed>=duration)
            {
                int next=phase+1;
                if(next==Plan.Length) { Clear(); After(panel,false); }
                else
                {
                    panel.Prompt(Plan[next]);
                    if(next==Plan.Length-1) panel.Help.Text="稍后自动关闭取景并对比读数。";
                }
                marks[next]=since=Stopwatch.GetTimestamp();
                phase=next;
                if(offline && next==Plan.Length) CheckBackground("capture shutdown");
            }
            else panel.Counter.Text=(int)Math.Ceiling(duration-elapsed)+" 秒";
        };
        string? summary;
        try
        {
            if(offline)
            {
                if(scenario=="idle") since-=121*Stopwatch.Frequency;
                else { Click(panel.Begin); Click(panel.Begin); }
            }
            else window!.Show();
            timer.Start();
            Dispatcher.PushFrame(loop);
        }
        finally
        {
            if(!closed) Finish("aborted");
            try { summary=worker?.GetAwaiter().GetResult(); }
            finally
            {
                Clear();
                Console.WriteLine($"GUIDE_END scenario={scenario} reason={reason} drawn={drawn} phase={phase} replay={playing}");
            }
        }
        if(stop.IsCancellationRequested) summary=null;
        if(offline)
        {
            if(scenario=="idle") Require(reason=="idle" && worker==null,"idle start");
            if(scenario is "focus" or "minimized")
                Require(reason==scenario && summary==null && !playing && phase<Plan.Length,"background during capture");
            if(scenario=="closeReplay") Require(reason=="close" && playing && summary==null,"close during replay");
            if(scenario is "stop" or "cancelReplay") Require(reason=="button" && summary==null &&
                playing==(scenario=="cancelReplay"),"stop test");
            if(scenario=="full") Require(summary!=null && drawn>=40 && playing && testedReplay &&
                phase==Plan.Length && reason=="worker","full guide");
        }
        return summary;
    }

    internal static int Run(string runtime,string work,bool offline)
    {
        if(!offline)
        {
            var summary=new ReplayGuide(runtime,work,false).Guide("view");
            if(summary!=null) Console.Write(summary);
            Console.WriteLine(summary!=null ? "PASS guide finished" : "STOP guide incomplete");
            return 0;
        }
        Reading.Test(); Layout();
        string? Test(string scenario)=>new ReplayGuide(runtime,work,true).Guide(scenario);
        Test("idle");
        Test("stop");
        Test("focus");
        Test("minimized");
        bool rejected=false;
        try { Test("fault"); }
        catch(InvalidDataException e) when(e.Message=="observation ticket") { rejected=true; }
        Require(rejected,"bad ticket accepted");
        Console.WriteLine("PASS rejected corrupt ticket");
        Test("cancelReplay");
        Test("closeReplay");
        Console.WriteLine("PASS capture focus/minimize stop and explicit replay cancel/close");
        string result=Test("full")!;
        Console.Write(result);
        foreach(string key in new[]{"natural","watch","left1","right1","left2","right2"})
        {
            string[] lines=result.Split('\n');
            Require(lines.Any(line=>line.StartsWith("BLOCK "+key+" ",StringComparison.Ordinal)),"phase missing");
            Require(lines.Any(line=>line.StartsWith("PAIRED "+key+" ",StringComparison.Ordinal)),"paired missing");
            foreach(string model in new[]{"blink","blinkcnn","intel"})
            {
                var events=lines.Where(line=>line.StartsWith($"EVENT {model} {key} ",StringComparison.Ordinal)).ToArray();
                Require(events.Length==1 && events[0].Contains("end=back") &&
                    events[0].Contains("Lms=?")==key.StartsWith("right",StringComparison.Ordinal) &&
                    events[0].Contains("Rms=?")==key.StartsWith("left",StringComparison.Ordinal),"synthetic side or recovery");
            }
        }
        Console.WriteLine("PASS 18 changes and returns, four unilateral cues, six same-interval comparisons");
        Console.WriteLine("PASS offline");
        return 0;
    }
}
