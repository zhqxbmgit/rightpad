using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Core;
using Rightpad.Face.Manager;
using Rightpad.Face.Stream;
using static Rightpad.Face.Manager.ObservationCase;

namespace Rightpad.Face.Preview.Tests;

internal static partial class Program
{
    private static readonly ExampleLimits ObserveLimits = new(Ms(1000),Ms(20000),Ms(1500),Ms(1800),Ms(2200));
    private static readonly WorkerManager observer = new();
    private static PreviewStamp? previousRun;

    private static int ObservationTests()
    {
        foreach (var scenario in Enum.GetValues<ObservationCase>())
        {
            Test(scenario.ToString(), () => Exercise(scenario));
            if (scenario == Model && passed == 0) break;
        }
        Console.WriteLine($"{passed}/{total} passed");
        return total == Enum.GetValues<ObservationCase>().Length && passed == total ? 0 : 1;
    }

    private static void Isolated(WorkerRun r)
    {
        Check(r.ObservationIsolated && r.Simulation == null && r.ReadChange(1) == null,
            "simulation or contribution in observation mode");
    }

    private static void RejectControls(WorkerRun r, PreviewStamp stamp)
    {
        var v = stamp.Frame.Version;
        var old = new StreamSession(Limits,Ms(500),Plan);
        Check(old.Ready(old.Version,default), "old run");
        old.AdvanceTo(Ms(1));
        Check(old.Capture(new(old.Version,1,old.Now)), "old capture");
        var job = old.StartLatest()!;
        old.Complete(job,old.Now,old.Now,new(1,1,1,true,FaceSignals.Natural));
        Check(old.Candidate != null && !stamp.CanConfirm && !r.Confirm(v,old.Candidate) &&
            !r.PressPreview(stamp) && !r.ConfirmPreview(stamp) && !r.ChangePlan(v,Plan) &&
            !r.SetPaused(v,false) && !r.SetPaused(v,true) && !r.SetCalibration(v,true) &&
            !r.ReleaseAll(v) && !r.ResetCapture(1), "control escaped observation isolation");
        if (previousRun is { } prior)
            Check(!r.Showing(prior) && !r.Present(prior) && !r.ConfirmPreview(prior) &&
                !r.ChangePlan(prior.Frame.Version,Plan), "old run crossed restart");
        previousRun = stamp;
        Isolated(r);
    }

    private static ObservationReading Inspect(PreviewStamp stamp, bool constructed)
    {
        var a = stamp.Reading ?? throw new InvalidDataException("no attached result");
        Check(a.Frame == stamp.Frame && a.Center == stamp.Anchor && !stamp.CanConfirm &&
            a.Frame.Taken <= a.Completed && a.Completed <= a.Received && a.Received <= a.Evaluated,
            "different frame or timestamp");
        var caption = PreviewSurface.Caption(a);
        if (!constructed)
        {
            Check(a.Source == EvidenceSource.Model && a.Sight == Sight.Absent && a.Center == null &&
                a.Signals == default && a.Eyes == SignalQuality.NoFace && a.Brows == SignalQuality.NoFace &&
                a.Jaw == SignalQuality.NoFace && caption.Contains("未检测到人脸"), "model source");
        }
        else Check(a.Source == EvidenceSource.Constructed && a.Sight == Sight.Visible &&
            a.Center?.X == .375 && caption.Contains("构造信号") && caption.Contains("下巴右"), "constructed label");
        return a;
    }

    private static void RenderModel(WorkerRun r)
    {
        using var view = new PreviewSurface(r);
        foreach (bool mirror in new[] {false,true})
        {
            Check(view.Configure(new(Mirror:mirror)), "orientation");
            byte[] pixels = [];
            Until(() =>
            {
                pixels = Paint(view,320,240);
                return view.Painted is { Frame.Number: var n } && n % 2 == 0;
            });
            var stamp = view.Painted!;
            Inspect(stamp,false);
            int offset = 4*(320*155+(mirror ? 59 : 260));
            Check(pixels[offset] == 240 && pixels[offset+1] == 80 && pixels[offset+2] == 0 &&
                !view.BeginConfirmation() && !view.EndConfirmation(), "model preview orientation or click");
            RejectControls(r,stamp);
        }
        Check(view.Configure(new(Enabled:false)) && view.Painted == null, "off");
        var n = r.State.Results;
        long count = r.Preview!.Value.Requests;
        Until(() => r.State.Results >= n+12);
        Check(r.Preview?.Requests == count && r.Reading?.Sight == Sight.Absent, "hidden work");
        Check(view.Configure(new()) && WaitPaint(view).Length > 0, "reopen");
        long prior = r.State.Results;
        Thread.Sleep(450);
        Check(view.Painted == null && r.State.Results > prior+4, "UI stall");
        WaitPaint(view);
        // Aggregate only the distinct readings actually sampled here. No
        // frame IDs, raw values, thumbnails or landmark traces go to disk.
        var ages = new List<double>();
        long seen = 0;
        Until(() =>
        {
            if (r.Reading is { } a && a.Frame.Number > seen)
            {
                seen = a.Frame.Number;
                ages.Add((a.Evaluated-a.Frame.Taken).TotalMilliseconds);
            }
            return r.State.Results >= 170;
        },9000);
        Check(ages.Count > 30,"insufficient latency observations");
        ages.Sort();
        Console.WriteLine($"  observe sampled={ages.Count} capture-to-manager p95={ages[(int)Math.Ceiling(.95*ages.Count)-1]:F3}ms");
        Check(r.State.Active && r.Preview?.Replaced > 0 && r.Reading != null,"unexpected sample cap");
        RenderContinuously(r,view);
    }

    private static void RenderContinuously(WorkerRun r, PreviewSurface view)
    {
        // Exercise the normal coalesced dispatcher subscription as well as the
        // earlier deliberately blocked UI. Keep only counters and one bitmap.
        var bitmap = new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
        using var cancel = new CancellationTokenSource();
        var loop = new DispatcherFrame();
        var timeout = new DispatcherTimer { Interval = Ms(5000) };
        var before = r.Preview!.Value;
        var n = r.State.Results;
        long last = 0, drawn = 0;
        var clock = Stopwatch.StartNew();
        var follow = view.Follow(cancel.Token,() =>
        {
            view.UpdateLayout();
            bitmap.Render(view);
            if (view.Painted is { } stamp && stamp.Frame.Number != last)
            {
                Check(stamp.Frame.Number > last, "backwards picture");
                Inspect(stamp,false);
                Isolated(r);
                last = stamp.Frame.Number;
                drawn++;
            }
            if (clock.Elapsed >= Ms(3000)) loop.Continue = false;
        });
        timeout.Tick += (_,_) => loop.Continue = false;
        timeout.Start();
        try { Dispatcher.PushFrame(loop); }
        finally { timeout.Stop(); cancel.Cancel(); }
        follow.WaitAsync(Ms(1000)).GetAwaiter().GetResult();
        var seconds = clock.Elapsed.TotalSeconds;
        var after = r.Preview!.Value;
        Console.WriteLine($"  observe WPF seconds={seconds:F3} results={r.State.Results-n} " +
            $"received={after.Received-before.Received} drawn={drawn} fps={drawn/seconds:F2}");
        Check(drawn >= 45 && drawn <= seconds*30+2 && after.Presented-before.Presented == drawn &&
            r.State.Results-n >= 45 && after.Fault == PreviewFault.None,"continuous observation failed");
    }

    private static void RenderConstructed(WorkerRun r)
    {
        using var view = new PreviewSurface(r);
        Check(view.Configure(new(Mirror:true)), "mirror");
        int covered = 0;
        long last = 0;
        Until(() =>
        {
            Paint(view);
            if (view.Painted is not { } stamp || stamp.Frame.Number == last) return false;
            var a = Inspect(stamp,true);
            Check(stamp.Frame.Number > last && view.Original(new(380,180))?.X == .375, "mirror/sequence");
            if (last == 0) RejectControls(r,stamp);
            last = stamp.Frame.Number;
            int stage = (int)((last-1)/5%11);
            var s = a.Signals;
            Check(stage switch
            {
                0 or 10 => s == FaceSignals.Natural,
                1 => s.LeftEye == 95 && s.RightEye == 0,
                2 => s.LeftEye == 0 && s.RightEye == 95,
                3 => s.Brows == 90,
                4 => s.JawLeft == 95 && s.JawRight == 0,
                5 => s.JawLeft == 0 && s.JawRight == 95,
                6 => s.Brows == 90 && a.Jaw == SignalQuality.Unreliable && s.JawLeft == null,
                7 => s.Brows == 90 && a.Eyes == SignalQuality.Missing && s.LeftEye == null,
                8 => s.Brows == 90 && a.Jaw == SignalQuality.Conflict && s.JawRight == null,
                9 => s.LeftEye == 95 && a.Brows == SignalQuality.Missing && s.Brows == null,
                _ => false
            }, "evidence does not match captured frame stage " + stage);
            covered |= 1 << stage;
            Check(!view.BeginConfirmation() && !view.EndConfirmation(), "constructed confirmation");
            Isolated(r);
            return covered == 2047;
        },7000);
        Console.WriteLine("  observe five strong signals, rest, missing, masked and conflicting evidence verified");
    }

    private static void Exercise(ObservationCase scenario)
    {
        var work = Directory.CreateDirectory(Path.Combine(evidence,scenario.ToString())).FullName;
        var timer = Stopwatch.StartNew();
        var r = observer.StartObservation(folder,scenario,work,ObserveLimits,Ms(scenario == SlowClose ? 600 : 16000));
        double readyMs = 0, stopMs = 0;
        bool fault = scenario is WrongCapability or WrongBody or WrongProof or WrongTime or InvalidModel or Stall or Abort;
        WorkerExit exit;
        try
        {
            Until(() => r.State.Ready || !r.State.Active,22000);
            readyMs = timer.Elapsed.TotalMilliseconds;
            Isolated(r);
            if (scenario == Stall)
            {
                Until(() => r.State.Results == 4);
                Thread.Sleep(400);
                Check(r.State.Active && r.Reading == null && r.Preview?.Pending == false,
                    "stalled observation still visible");
            }
            if (fault)
                Until(() => !r.State.Active,6500);
            else
            {
                Check(r.State.Ready,"not ready " + r.State);
                switch (scenario)
                {
                    case Model: RenderModel(r); break;
                    case Constructed: RenderConstructed(r); break;
                    case WrongPicture:
                    case Stamp:
                        Until(() => r.Preview?.Fault == PreviewFault.Protocol);
                        var n = r.State.Results;
                        Until(() => r.State.Results >= n+8);
                        Check(r.Preview is { Received:0, Pending:false } && r.Reading != null,
                            "damaged preview admitted or worker stopped");
                        break;
                    case Miss:
                        Until(() => r.Preview?.Discarded >= 6);
                        Check(r.Preview is { Received:0, Fault:PreviewFault.None } && r.Reading != null,
                            "missing image substituted");
                        break;
                    case Slow:
                        Until(() => r.State.Results >= 25);
                        Check(r.Preview is { Discarded:>0, Fault:PreviewFault.None } &&
                            r.Preview.Value.Requests < r.State.Results,"slow picture interference");
                        break;
                    case Delayed:
                        Until(() => r.Preview is { Discarded:>0, Received:>0 });
                        Check(r.Preview?.Fault == PreviewFault.None, "overwritten source killed preview");
                        using (var view = new PreviewSurface(r))
                        {
                            WaitPaint(view);
                            Check(Inspect(view.Painted!,false).Frame.Number > 2,"replayed overwritten image");
                        }
                        break;
                    case StopBusy:
                        Until(() => r.State.Results >= 4);
                        Thread.Sleep(140);
                        Check(r.State.Results == 4,"no in-flight window");
                        break;
                    default:
                        Until(() => r.State.Results >= 12);
                        var bytes = new byte[PreviewStamp.Bytes];
                        PreviewStamp? stamp = null;
                        Until(() => (stamp = r.CopyPreview(bytes)) != null);
                        Check(r.Present(stamp!),"no picture");
                        Inspect(stamp!,false);
                        RejectControls(r,stamp!);
                        break;
                }
                Isolated(r);
                long stop = Stopwatch.GetTimestamp();
                r.Stop();
                stopMs = Stopwatch.GetElapsedTime(stop).TotalMilliseconds;
                Check(stopMs < 100 && !r.State.Active && r.Reading == null && r.Preview?.Pending == false,
                    "blocking stop or stale state");
                if (scenario is StopBusy or SlowClose)
                    Check(!r.Completion.IsCompleted,"no independent shutdown");
            }
        }
        finally
        {
            r.Stop();
            exit = r.Completion.WaitAsync(Ms(22000)).GetAwaiter().GetResult();
            var state = r.State;
            var preview = r.Preview!.Value;
            var summary = new { scenario = scenario.ToString(), readyMs, stopMs, totalMs=timer.Elapsed.TotalMilliseconds,
                exit, state, preview, isolated=r.ObservationIsolated };
            File.WriteAllText(Path.Combine(work,"manager.json"),
                JsonSerializer.Serialize(summary,new JsonSerializerOptions { WriteIndented=true }));
            Console.WriteLine($"  observe {scenario} results={state.Results} pictures={preview.Received} " +
                $"discarded={preview.Discarded} stop={stopMs:F3}ms isolated={r.ObservationIsolated} exit={exit.Fault}");
        }
        Isolated(r);
        Check(!r.State.Active && r.Reading == null && r.Preview?.Pending == false, "state survived stop");
        using var reclaimed = LocalWorker.Server(r.PictureName);
        if (fault)
        {
            Check(scenario switch
            {
                Stall => exit.Fault == ExampleFault.InferenceTimeout && r.State.Captures > 20 && r.State.Results == 4,
                InvalidModel => exit.Fault == ExampleFault.InvalidModel && r.State.Results == 0,
                Abort => exit.Code == 73 && exit.Fault is ExampleFault.WorkerExited or ExampleFault.ChannelLost,
                WrongCapability or WrongBody => exit.Fault == ExampleFault.IncompatibleProtocol && r.State.Results == 0,
                WrongTime => exit.Fault == ExampleFault.IncompatibleProtocol && r.State.Results == 4,
                _ => exit.Fault == ExampleFault.IncompatibleProtocol && r.State.Results == 3
            }, "wrong fault " + exit);
            return;
        }
        if (scenario == SlowClose)
            Check(exit is { Forced:true, Closing:true, Acknowledged:false, Fault:ExampleFault.None },"failed reclaim");
        else
            Check(exit is { Forced:false, Closing:true, Acknowledged:true, Code:0, Fault:ExampleFault.None },
                "unclean exit " + exit);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(work,"worker.json")));
        var w = doc.RootElement;
        long Count(string key) => w.GetProperty(key).GetInt64();
        Check(Count("pid") == r.Pid && Count("protocol") == 4 && Count("numFaces") == 1 &&
            Count("capability") == (scenario == Constructed ? 6 : 5) &&
            w.GetProperty("constructed").GetBoolean() == (scenario == Constructed) &&
            w.GetProperty("mode").GetString() == "VIDEO" && w.GetProperty("delegate").GetString() == "CPU" &&
            Count("maxSlots") <= 2 && Count("calls") == Count("empty") && Count("calls") == Count("pixelChecks") &&
            Count("calls") >= r.State.Results && Count("calls") <= r.State.Results+1, "unexpected model counters");
        if (scenario == StopBusy)
            Check(w.GetProperty("stopBusy").GetBoolean() && Count("calls") == 5 && r.State.Results == 4,"late admission");
    }
}
