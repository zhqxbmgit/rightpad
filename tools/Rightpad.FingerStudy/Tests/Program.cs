using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Rightpad.FingerStudy.Tests;

internal static partial class Program
{
    private static readonly Screen Display = new(0, 119999, 0, 266999, 1200, 2670);
    private static int count;
    private static string output = null!;

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args[0] is "devices" or "-t") return ReaderFixture.Reply(args);
            output = args[0];
            TestDevice();
            TestStream();
            ReaderFixture.CheckBoundary(Check).GetAwaiter().GetResult();
            if (args.Length > 1) Historical(args[1]);
            TestGuide();
            TestAnalysis();
            TestDirections();
            TestTargets();
            TestStick();
            TestPersonalStick();
            TestV2A();
            TestExport();
            TestLayout();
            TestDispatcher();
            Console.WriteLine($"PASS {count} checks. Offline only. No ADB, live window, receiver or input output.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL " + ex);
            return 1;
        }
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine($"ok {++count} {name}");
    }

    private static void Reject(Action action, string name)
    {
        try { action(); }
        catch (InvalidDataException) { Check(true, name); return; }
        throw new Exception("Expected rejection: " + name);
    }

    private static void TestDevice()
    {
        const string phone = "test:5555 device product:houji model:23127PN0CC device:houji transport_id:12\n";
        const string other = "other device model:SM_test device:other transport_id:4\nx offline device:houji transport_id:1\n";
        Check(DeviceInfo.SelectTransport(other + phone) == 12, "online Xiaomi only, no guessed IP");
        Reject(() => DeviceInfo.SelectTransport(other), "offline and left phone ignored");
        Reject(() => DeviceInfo.SelectTransport(phone + phone), "ambiguous transports");
        const string resumed = "    topResumedActivity=ActivityRecord{cdef u0 com.rightpad.capture/.MainActivity t1202}";
        Check(DeviceInfo.IsForeground(resumed) && !DeviceInfo.IsForeground(resumed.Replace("topResumed", "last")) &&
            !DeviceInfo.IsForeground(resumed.Replace(".capture", ".capture.debug")), "foreground only");
        Check(!DeviceInfo.IsForeground(resumed.Replace(".capture", ".other") + "\n" + resumed.Replace("topResumed", "mResumed")),
            "unrelated top activity wins over stale resumed record");
        const string cap = "add device 3: /dev/input/event31\n  name: \"synaptics_tcm_touch\"\n  events:\n" +
            "    ABS (0003): ABS_MT_SLOT : value 0, min 0, max 9\n" +
            "                ABS_MT_POSITION_X    : value 0, min 0, max 119999, fuzz 0, flat 0, resolution 0\n" +
            "                ABS_MT_POSITION_Y    : value 0, min 0, max 266999, fuzz 0, flat 0, resolution 0\n" +
            "                ABS_MT_TRACKING_ID   : value 0, min 0, max 65535\n  input props:\n    INPUT_PROP_DIRECT\n";
        const string size = "Physical size: 1080x2400\r\nOverride size: 1200x2670\r\n";
        var surface = DeviceInfo.FindSurface(size, "add device 1: /dev/input/event7\n name: keys\n" + cap);
        Check(surface.Screen == Display && surface.Path == "/dev/input/event31", "dynamic surface, override size and axes");
        Reject(() => DeviceInfo.FindSurface(size, cap + cap), "multiple direct surfaces");
        Reject(() => DeviceInfo.FindSurface(size, cap.Replace("_POSITION_X", "_OTHER")), "missing axis");
        Reject(() => DeviceInfo.FindSurface("Physical size: 2400x1080", cap), "landscape dimensions");
    }

    private static void TestStream()
    {
        var d = new DeviceEvents();
        Touch? Line(string code, string value, int clock = 100000) =>
            d.Read($"[  4851.{clock}] EV_ABS    {code}    {value}", 0);
        Line("ABS_MT_TRACKING_ID", "00000009");
        Line("ABS_MT_POSITION_X", "00012345");
        Line("ABS_MT_POSITION_Y", "00027a11");
        Check(Line("SYN_REPORT", "0") is { TimeUs: 4851100000, Action: ActionKind.Down, X: 0x12345, Y: 0x27a11 }, "frame assembled once");
        Line("ABS_MT_POSITION_X", "00012346");
        Check(Line("SYN_REPORT", "0", 118511) is { Action: ActionKind.Move, X: 0x12346, Y: 0x27a11 }, "one-axis update retained");
        Line("ABS_MT_POSITION_Y", "00027a11");
        Check(Line("SYN_REPORT", "0", 118511) is { Action: ActionKind.Move }, "duplicate coordinate, same timestamp");
        Check(Line("SYN_REPORT", "0", 118512) == null, "no fabricated move for empty report");
        Line("ABS_MT_TRACKING_ID", "ffffffff");
        Check(Line("SYN_REPORT", "0", 120000) is { Action: ActionKind.Up }, "explicit release");
        Line("ABS_MT_TRACKING_ID", "00000010");
        Reject(() => Line("SYN_REPORT", "0", 130000), "no stale coordinates after lift");
        Reject(() => Line("SYN_DROPPED", "0"), "lost sync");
        Reject(() => Line("ABS_MT_SLOT", "00000001"), "second touch");
        Reject(() => Line("SYN_REPORT", "0", 110000), "backward time");
        Reject(() => d.Read("permission denied", 0), "permission error never parsed as motion");
    }

    private static void Historical(string file)
    {
        var parser = new DeviceEvents();
        var points = new List<Touch>();
        foreach (var line in File.ReadLines(file))
            if (parser.Read(line, 0) is { } p) points.Add(p);
        var down = points.Count(p => p.Action == ActionKind.Down);
        var up = points.Count(p => p.Action == ActionKind.Up);
        Console.WriteLine($"Existing fixture: {points.Count} reports, {down} downs, {up} ups.");
        Check(points.Count > 0 && down > 0 && (down == up || down == up + 1), "offline touch fixture");
        if (points[0].TimeUs != 1950626582140) return;
        Check(points.Count == 4480 && down == 51 && up == 50, "2026-11-24 counts including unfinished last contact");
        Check(points[0].X == 0x192fd && points[0].Y == 0x28a00 && points[^1].Action == ActionKind.Down,
            "2026-11-24 raw first coordinates and unfinished tail");
        var csv = Path.Combine(Path.GetDirectoryName(file)!, "sample-alignment.csv");
        if (!File.Exists(csv)) return;
        var lookup = points.ToLookup(p => p.TimeUs * 1000);
        var rows = File.ReadLines(csv).Skip(1).Where(s => s.Length > 0).Select(s => s.Split(',')).ToArray();
        Check(rows.Length == 1831 && rows.All(row => lookup[long.Parse(row[0])].Any(p => p.Action.ToString() == row[5])),
            "1831 archived Android timestamps and actions match the kernel stream");
        var start = lookup[long.Parse(rows[0][0])].Single();
        double Number(string text) => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        Check(rows.All(row =>
        {
            var p = lookup[long.Parse(row[0])].Single();
            return Math.Abs((p.X - start.X) * .1 - Number(row[3])) < 1e-8 &&
                   Math.Abs((p.Y - start.Y) * .1 - Number(row[4])) < 1e-8;
        }), "1831 historical offsets under the archive's 0.1 scale, no current device scale assumed");
    }

    private static Touch At(int t, ActionKind kind = ActionKind.Move, int x = 60000, int y = 130000) =>
        new(t * 1000L, x, y, kind, t);

    private static void TestGuide()
    {
        var run = new Capture(Lesson.Still, false);
        run.Begin(Display, 0);
        run.Input(At(100, ActionKind.Down));
        Check(!run.Pulse(1450) && run.Stage == Stage.ReleaseFirst, "early landing waits for a real release");
        run.Input(At(1500, ActionKind.Up));
        run.Pulse(2800);
        run.Input(At(2750, ActionKind.Down));
        Check(run.Stage == Stage.ReleaseFirst, "queued pre-invitation touch excluded");
        run.Input(At(2900, ActionKind.Up));
        Check(run.Pulse(4200) && run.Stage == Stage.Ready, "fresh origin after early landing");
        run = new Capture(Lesson.Still, false);
        run.Begin(Display, 0);
        run.Pulse(1500);
        run.Input(At(2000, ActionKind.Down));
        Check(run.Input(At(2600, ActionKind.Up)) == null && run.EarlyLift && run.Stage == Stage.Rest, "early lift retries same item");
        run.Pulse(4000);
        run.Input(At(4100, ActionKind.Down));
        run.Pulse(6600);
        Check(run.Phase == Phase.Lift && run.Stage == Stage.Contact, "hold with no MOVE remains in contact");
        var still = run.Input(At(7000, ActionKind.Up));
        Check(still?.Samples.Length == 2 && new Analysis(still).HoldReports == 0, "silence exported honestly");
        run.Saved(7000, Lesson.ShortRight);
        Check(run.Lesson == Lesson.ShortRight && run.Stage == Stage.Rest, "next after save only");
        run.Stop();
        run.Pulse(9999);
        run.Input(At(10000, ActionKind.Down));
        Check(run.Stage == Stage.Stopped, "queued events ignored after pause");
        var saving = new Capture(Lesson.Still, false);
        saving.Begin(Display, 0);
        saving.Pulse(1400);
        saving.Input(At(1500, ActionKind.Down));
        saving.Pulse(4000);
        saving.Input(At(4150, ActionKind.Up));
        saving.Input(At(4200, ActionKind.Down));
        saving.Saved(4250, Lesson.Right);
        Check(saving.Stage == Stage.ReleaseFirst && saving.Lesson == Lesson.Right, "landing during save never starts next item");

        foreach (var lesson in Enum.GetValues<Lesson>())
        {
            var guide = new Guide(lesson, Display);
            Trial? completed = null;
            foreach (var sample in Example.Make(lesson).Samples)
            {
                guide.Advance(sample.HostMs);
                completed = guide.Accept(sample);
            }
            Check(completed != null && completed.Cues == Example.Make(lesson).Cues, $"full cue sequence {lesson}");
        }
        var slow = new Guide(Lesson.Adjust, Display);
        slow.Accept(At(0, ActionKind.Down));
        slow.Advance(3200);
        slow.Advance(4800);
        Check(slow.Phase == Phase.Hold, "late UI tick cannot skip hold");
        slow.Advance(5500);
        Check(slow.Phase == Phase.Adjust, "explicit correction prompt");
        slow.Advance(7200);
        Check(slow.Accept(At(4000, ActionKind.Up) with { HostMs = 7300 }) == null, "batched early UP cannot satisfy cue");
    }

    private static void TestAnalysis()
    {
        Trial Right(params Touch[] middle) => new(Lesson.Right, Display, new(1700, null, 3900),
            [At(0, ActionKind.Down), .. middle, At(4200, ActionKind.Up, 119999, 1)]);
        var curve = new Analysis(Right(At(500, x: 61000), At(1500, x: 62000, y: 129600),
            At(4050, x: 71000, y: 110000)));
        Check(curve.Halfway?.Position == new Offset(10, 0) && curve.AtHold == new Offset(20, 4) &&
            curve.HoldChange == default, "curvature before hold, no drift, no release outliers");
        var early = new Analysis(Right(At(200, x: 60900), At(500, x: 61000, y: 129900), At(1100, x: 61000, y: 129600)));
        Check(early.NearEnd?.Ms == 200 && early.Halfway == null && early.AtHold.Y == 4 && early.HoldChange.Y == 0,
            "90 percent reached before cue, jump over halfway never presented as mid-stroke");
        var drift = new Analysis(Right(At(1561, x: 63000), At(2001, x: 63000, y: 129975),
            At(3621, x: 63000, y: 129700)));
        Check(drift.AtHold.Y == 0 && drift.HoldChange.Y == 3 && drift.HoldReports == 2, "pure hold drift");
        var jitter = new Analysis(Right(At(1600, x: 60100), At(2200, x: 60100, y: 129800),
            At(2500, x: 60100, y: 130100), At(3300, x: 60100)));
        Check(jitter.MaxExcursion == 2 && jitter.VerticalSpan == 3 && jitter.HoldChange.Length == 0, "jitter vs endpoint displacement");
        var fine = new Analysis(Example.Make(Lesson.Adjust));
        Check(fine.Adjustment?.Y > 6 && fine.HoldChange.Y < 4, "intentional correction not counted as drift");
        Check(new Analysis(Example.Make(Lesson.Left)).AtHold.X < 0 && new Analysis(Example.Make(Lesson.Diagonal)).AtHold.Y > 0,
            "left and up keep screen directions");
        var lag = new Analysis(Right(At(1400, x: 61000) with { HostMs = 1800 }));
        Check(lag.TimingVariationMs == 400 && lag.Caution.Contains("波动"), "delivery variation marked");
        Reject(() => Right(At(800, ActionKind.Up)).Validate(), "invalid contact sequence");
        Reject(() => Right(At(800, x: 120000)).Validate(), "out-of-range sample");
        Reject(() => Right(At(800), At(799)).Validate(), "time reversal in export");
    }

    private static void TestDirections()
    {
        Check(Plan.Basic.Length == 6 && Plan.Directions.Length == 8 &&
              Plan.Basic.Concat(Plan.Directions).Distinct().Count() == 14, "two independent plans");
        int[] expected = [0, 90, 45, 135, 180, 270, 225, 315];
        for (int i = 0; i < Plan.Directions.Length; i++)
        {
            var lesson = Plan.Directions[i];
            var a = new Analysis(Example.Make(lesson));
            Check(Plan.Number(lesson) == i + 1 && Plan.For(lesson).TargetDegrees == expected[i] &&
                  Analysis.AngularDistance(a.AtHold.Degrees, expected[i]) < 1 &&
                  a.Separation < 1 && a.FirstAt(10) != null && a.FirstAt(40) == null, $"screen axes {lesson}");
        }
        Check(Analysis.AngularDistance(359, 1) == 2 && Analysis.AngularDistance(0, 180) == 180,
            "angles wrap correctly at right");
        var vertical = new Trial(Lesson.North, Display, new(1700, null, 3900),
            [At(0, ActionKind.Down), At(400, y: 129400), At(800, y: 128800), At(4000, ActionKind.Up)]);
        var up = new Analysis(vertical);
        Check(up.AtHold == new Offset(0, 12) && up.Halfway?.Position.Y == 6 && up.Separation == 0 &&
            !up.Caution.Contains("水平"), "vertical stroke does not require horizontal motion");
        var zero = new Analysis(vertical with { Samples = [At(0, ActionKind.Down), At(4000, ActionKind.Up)] });
        Check(zero.Separation == null && zero.AtHold.Degrees == null && zero.FirstAt(2) == null,
            "no angle assigned to an unmoved contact");
        var different = new Analysis(vertical with { Lesson = Lesson.SouthEast });
        Check(different.Separation == 135 && different.AtHold == up.AtHold, "intent never replaces measured direction");

        var skip = new Capture(Lesson.NorthWest, false);
        skip.Begin(Display, 0);
        skip.Pulse(1500);
        skip.Input(At(1600, ActionKind.Down));
        skip.Skip(1700, Lesson.West);
        Check(skip.Stage == Stage.ReleaseFirst && !skip.Pulse(3200), "skip during contact waits for lift");
        Check(skip.Input(At(6000, ActionKind.Up)) == null && skip.Pulse(7300) &&
            skip.Lesson == Lesson.West, "skipped contact leaves no replay sample");
        skip.Skip(7500, null);
        Check(skip.Stage == Stage.Stopped, "skip final item ends capture");
        var store = new Records(Path.Combine(output, "plans"), true);
        var eight = store.Directions();
        var folder = eight.NewSession();
        string path = eight.Save(folder, vertical);
        Check(File.ReadAllText(Path.Combine(path, "说明.txt")).Contains("10 px") &&
              eight.Latest()!.Value.Trials.Single().Lesson == Lesson.North && store.Latest() == null,
              "direction records have their own folder and equal-distance observations");
        Reject(() => store.Save(store.NewSession(), vertical), "direction trial cannot be saved as basic");
        Reject(() => eight.Save(store.NewSession(), vertical), "wrong destination rejected");
    }

    private static void TestExport()
    {
        var records = new Records(Path.Combine(output, "synthetic-fixtures"), true);
        Check(records.Latest() == null, "no fake default history");
        string folder = records.NewSession();
        var t = Example.Make(Lesson.Right);
        var saved = records.Save(folder, t);
        var second = records.Save(folder, Example.Make(Lesson.Left));
        records.Save(folder, t);
        Directory.CreateDirectory(Path.Combine(folder, "test.partial"));
        var loaded = records.Latest()!.Value;
        Check(loaded.Trials.Length == 3 && loaded.Trials[0].Samples.SequenceEqual(t.Samples) &&
            loaded.Trials[0].Cues == t.Cues, "raw JSON round-trip, attempts preserved, partial ignored");
        var lines = File.ReadAllLines(Path.Combine(saved, "samples.csv"));
        Check(lines.Length == t.Samples.Length + 1 && lines[^1].Contains(",Up,") &&
            lines[^1].EndsWith(",Lift,0") && File.Exists(Path.Combine(second, "说明.txt")), "CSV includes UP, summary separate");
        Reject(() => records.Save(folder, t with { Samples = [t.Samples[0]] }), "incomplete contact never published");
        Reject(() => new Records(Path.Combine(output, "synthetic-fixtures")).Latest(), "synthetic data excluded from participant history");
    }

    private static void TestTargets()
    {
        TestPrecision();
        var goals = Enumerable.Range(0, 9).Select(i => TargetRun.Layout(i, 760, 350)).ToArray();
        Check(goals.All(g => g.X > g.Radius && g.X < 760-g.Radius && g.Y > g.Radius && g.Y < 350-g.Radius)
            && goals.Zip(goals.Skip(1), (a,b) => (Math.Sign(b.X-a.X), Math.Sign(b.Y-a.Y))).Distinct().Count() == 8,
            "eight different moves fit in the small window");
        foreach (var (w,h) in new[] { (700,300), (1860,842), (1120,650) })
        {
            var b = Enumerable.Range(0, 9).Select(i => TargetRun.Layout(i,w,h,TargetLayout.Equal)).ToArray();
            var v = b.Zip(b.Skip(1), (p,q) => (X:q.X-p.X, Y:q.Y-p.Y)).ToArray();
            Check(b.All(g => g.X > 28 && g.X < w-28 && g.Y > 28 && g.Y < h-28 && g.Radius == 28)
                && b.Skip(1).Distinct().Count() == 8 &&
                v.Select(d => (Math.Sign(d.X),Math.Sign(d.Y))).Distinct().Count()==8 &&
                v.All(d => Math.Abs(double.Hypot(d.X,d.Y) - Math.Min(w*.24,h*.36)) < 1e-6),
                $"alternate route has eight equal steps and distinct goals at {w}x{h}");
            var d = Enumerable.Range(0,9).Select(i => TargetRun.Layout(i,w,h,TargetLayout.Diagonal)).ToArray();
            Check(d.All(g => g.X > 28 && g.X < w-28 && g.Y > 28 && g.Y < h-28 && g.Radius == 28)
                && d.Distinct().Count() == 2 && d[0].X > d[1].X && d[0].Y > d[1].Y &&
                d.Zip(d.Skip(1), (p,q) => (p.X-q.X,p.Y-q.Y)).All(delta =>
                    Math.Abs(delta.Item1-delta.Item2) < 1e-6 &&
                    Math.Abs(double.Hypot(delta.Item1,delta.Item2)-Math.Min(w*.24,h*.36)) < 1e-6),
                $"four NW and four SE moves at the same distance at {w}x{h}");
        }
        var run = new TargetRun(Display, true);
        var goal = new Goal(100, 0, 10);
        run.Show(0, goal, new(0, 0, 0));
        bool Park(int t) => run.Poll(new(t, 100, 0));
        Check(!Park(100) && !Park(900) && !Park(1000) && !Park(1100) && !Park(1200) && !Park(1300) && Park(1350),
            "unscored start requires consecutive observations");
        run.Clear();
        run.Show(1, goal, new(2000, 0, 0));
        Check(!Park(2100) && run.MissingContact, "cursor alone cannot count a phone attempt");
        void Finger(int ms, ActionKind kind) => run.Receive(new(ms*1000L, 100, 200, kind, ms));
        Finger(2150, ActionKind.Down);
        Check(!Park(2200) && run.Down, "wait for lift, even if already in the circle");
        Finger(2300, ActionKind.Up);
        run.Poll(new(2310, 120, 0));
        Finger(2350, ActionKind.Down);
        Finger(2360, ActionKind.Move);
        Finger(2400, ActionKind.Up);
        Check(!Park(2410) && !Park(2510) && !Park(2610) && !Park(2710) && !Park(2810) && Park(2860),
            "dwell after final lift and re-entry");
        var record = run.Finish();
        Check(record.Contacts == 2 && record.Touches.Length == 5 && record.Entries == 2 &&
            record.TravelPx == 140 && record.DirectPx == 100 && record.FirstEntryMs == 100,
            "multi-stroke path, overshoot and correction preserved");
        var folder = Path.Combine(output, "target-fixture");
        record.Save(folder);
        string file = Path.Combine(folder,"01.json");
        Check(File.ReadAllText(file).Contains("synthetic-target-v1") && Directory.GetFiles(folder).Length == 1,
            "single atomic synthetic target record");
        run.Show(2,goal,new(3000,0,0));
        Finger(3100,ActionKind.Down);
        run.Clear();
        Finger(3200,ActionKind.Up);
        Check(!run.Down && !run.InCircle, "skip discards active stroke and accepts its tail");
        Reject(() => Finger(3250,ActionKind.Move), "cannot start a stroke with a move");
        var page = new TargetView();
        Draw(page,"target-home");
        page.Intro.Visibility = page.Info.Visibility = Visibility.Collapsed;
        page.Field.Visibility = page.Controls.Visibility = Visibility.Visible;
        page.Place(2);
        Draw(page,"target-live");
        Check(page.Spot.Visibility == Visibility.Visible &&
            page.Hint.Text.Contains("不用点击"), "offline target preview with no live window");
    }

    private static void Draw(FrameworkElement view, string name)
    {
        view.Measure(new Size(1120, 668));
        view.Arrange(new Rect(0, 0, 1120, 668));
        view.UpdateLayout();
        var image = new RenderTargetBitmap(1120, 668, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(Path.Combine(output, name + ".png"));
        png.Save(stream);
    }

    private static void TestLayout()
    {
        var view = new StudyView(new Records(Path.Combine(output, "no-live")), () => throw new Exception("unexpected reader"));
        Draw(view, "home");
        view.ShowExample();
        Draw(view, "example");
        Check(view.Badge.Text.Contains("模拟") && view.Repeat.Visibility == Visibility.Collapsed &&
            view.Folder.Visibility == Visibility.Collapsed, "example visibly isolated, no writer or reader");
        view.Select(Lesson.Still);
        Draw(view, "still");
        view.Select(Lesson.Adjust);
        Draw(view, "adjust-result");
        var run = new Capture(Lesson.Adjust, false);
        run.Begin(Display, 0);
        run.Pulse(1400);
        view.ShowGuide(run);
        Draw(view, "ready");
        run.Input(At(1700, ActionKind.Down));
        run.Pulse(3400);
        run.Pulse(5600);
        view.ShowGuide(run);
        Draw(view, "cue");
        Check(view.Arrow.Text == "↑" && view.Review.Visibility == Visibility.Collapsed &&
            view.Detail.Text.Contains("一点") && !Directory.Exists(Path.Combine(output, "no-live")),
            "guide does not expose trajectory or connect during preview");
        var directions = new StudyView(new Records(Path.Combine(output, "no-live")),
            () => throw new Exception("unexpected reader"), true);
        Draw(directions, "directions-home");
        directions.ShowExample();
        Draw(directions, "directions-example");
        Check(directions.ReviewList.Children.Count == 8 && directions.ReviewTitle.Text.Contains("左上"),
            "direction review includes all eight items");
        var diagonal = new Capture(Lesson.NorthWest, false);
        diagonal.Begin(Display, 0);
        diagonal.Pulse(1400);
        directions.ShowGuide(diagonal);
        Draw(directions, "directions-cue");
        Check(directions.SkipButton.Visibility == Visibility.Visible &&
            directions.Counter.Text.Contains("第 4 项") && directions.Arrow.Text == "↖", "difficult direction has visible skip");
    }

    private static void TestDispatcher()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        Exception? error = null;
        dispatcher.InvokeAsync(async () =>
        {
            try { await Integration(); }
            catch (Exception ex) { error = ex; }
            finally { frame.Continue = false; }
        });
        Dispatcher.PushFrame(frame);
        if (error != null) throw error;
    }

    private sealed class Fake : IReader
    {
        public double Now { get; set; }
        public volatile Action<Touch>? Send;
        public bool Closed;
        public bool InForeground = true;
        public readonly TaskCompletionSource Disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<TouchDevice> Prepare(CancellationToken token) =>
            Task.FromResult(new TouchDevice("/dev/input/event31", Display));
        public Task CheckForeground(CancellationToken token) => InForeground
            ? Task.CompletedTask : Task.FromException(new InvalidDataException("foreground lost"));
        public async Task Stream(TouchDevice surface, Action<Touch> send, CancellationToken token)
        {
            Send = send;
            try { await Disconnected.Task.WaitAsync(token); }
            finally { Closed = true; }
        }
    }

    private static async Task Until(Func<bool> done)
    {
        for (int i = 0; i < 200; ++i)
        {
            if (done()) return;
            await Task.Delay(10);
        }
        throw new TimeoutException("fake UI state");
    }

    private static async Task ExercisePlan(StudyView view, Fake input, Lesson[] lessons)
    {
        Task run = view.Run(lessons[0], false);
        await Until(() => input.Send != null);
        int time = 0;
        foreach (var lesson in lessons)
        {
            input.Now = time += 1500;
            await Until(() => view.LiveStatus.Text.Contains("自然落指"));
            if (view.Arrow.Text != Plan.For(lesson).Symbol) throw new Exception("incorrect arrow " + lesson);
            var trial = Example.Make(lesson);
            foreach (var sample in trial.Samples)
            {
                input.Now = time + sample.HostMs;
                if (sample.HostMs == trial.Cues.HoldMs && lesson != Lesson.Still)
                    await Until(() => view.Prompt.Text == "轻松保持");
                if (sample.HostMs == trial.Cues.AdjustMs)
                    await Until(() => view.Arrow.Text == "↑");
                if (sample.HostMs == trial.Cues.LiftMs)
                    await Until(() => view.Prompt.Text == "可以抬手了");
                input.Send!(sample with { HostMs = input.Now });
                if (sample.Action == ActionKind.Down) await Until(() => !view.LiveStatus.Text.Contains("自然落指"));
            }
            time = (int)input.Now;
            await Until(() => view.Prompt.Text == "先放松一下" || view.Review.Visibility == Visibility.Visible);
        }
        await run.WaitAsync(TimeSpan.FromSeconds(2));
    }

    private static void TestPrecision()
    {
        var start = new CursorPoint(0,1234,765);
        for (int i=0; i<3; i++)
        {
            var goals = Enumerable.Range(1+i*6,6).Select(n => TargetRun.DistanceGoal(n,start,TargetLayout.Precision)).ToArray();
            Check(goals.All(g => g.Radius==16 && Math.Abs(g.X-start.X-g.Y+start.Y)<1e-6 && !g.Contains(start)) &&
                goals.Select(g => (int)Math.Round((g.X-start.X)*Math.Sqrt(2))).Order()
                    .SequenceEqual(new[] {-200,-100,-50,50,100,200}), "balanced short-distance block " + i);
        }
        var run = new TargetRun(Display,true,TargetLayout.Precision);
        void Finger(int ms, ActionKind action) => run.Receive(new Touch(ms*1000,100,100,action,ms));
        bool Poll(int t, int x=100) => run.Poll(new CursorPoint(t,x,0));
        run.Show(1,new Goal(100,0,16),new CursorPoint(0,0,0));
        Finger(5,ActionKind.Down);
        for(int t=10;t<=310;t+=100) Poll(t);
        Poll(410,125);
        Check(!run.InsideDown && !run.CanLift, "exit restarts precision interval");
        for(int t=510;t<=810;t+=100) Poll(t);
        Poll(1100);
        Check(!run.CanLift, "sampling gap invalidates partial hold");
        for(int t=1200;t<=2200;t+=100) Poll(t);
        Finger(2201,ActionKind.Move);
        Check(!run.CanLift && !Poll(2300) && run.CanLift, "hold with stationary touch and move waits for release");
        Finger(2310,ActionKind.Up);
        for(int t=2320;t<=2820;t+=100) Poll(t);
        var saved = run.Finish();
        Check(saved.Holds!.Select(h=>h.Outcome).SequenceEqual(new[]{"exit","gap","complete"}) &&
            saved.Holds![2].EndHostMs-saved.Holds![2].StartHostMs==1000, "hold history and true window saved");
        run.Show(2,new Goal(100,0,16),new CursorPoint(3000,0,0));
        Finger(3005,ActionKind.Down);
        for(int t=3010;t<=3310;t+=100) Poll(t);
        Finger(3320,ActionKind.Up);
        for(int t=3330;t<=3830;t+=100) Poll(t);
        Check(run.Finish().Holds is [{ Outcome: "lift" }], "early lift counts only positioning, no stale hold");
    }

    private static async Task TargetIntegration(TargetLayout layout)
    {
        var total = TargetRun.Total(layout);
        if (layout == TargetLayout.Distance)
        {
            var cursor = new CursorPoint(0, 1781, 807);
            var goals = Enumerable.Range(1,total).Select(n => TargetRun.DistanceGoal(n,cursor)).ToArray();
            var distances = goals.Select(g => (int)Math.Round(double.Hypot(g.X-cursor.X,g.Y-cursor.Y))).ToArray();
            foreach (int side in new[] {0,1})
                Check(distances.Where((_,i) => i%2 == side).Order().SequenceEqual(new[] {50,100,200,400,600}) &&
                    goals.Where((_,i) => i%2 == side).All(g => g.Radius == 22 && !g.Contains(cursor) &&
                        Math.Abs((g.X-cursor.X)-(g.Y-cursor.Y)) < 1e-6 && (g.X > cursor.X) == (side==1)),
                    "five physical distances relative to actual cursor on diagonal " + side);
        }
        var (suffix, marker) = layout switch
        {
            TargetLayout.Precision => ("-precision","nw-se-precision-v1"),
            TargetLayout.Distance => ("-distance","nw-se-distance-v1"),
            TargetLayout.Equal => ("-b","equal-v1"),
            TargetLayout.Diagonal => ("-diagonal","nw-se-v1"),
            _ => ("","original-v1")
        };
        string root = Path.Combine(output, "target-run" + suffix);
        var fake = new Fake();
        Point pos = new(100, 100);
        var page = new TargetView(root, () => fake, () => pos, layout);
        Draw(page, "target-ready" + suffix);
        async Task Present()
        {
            fake.Now += 800;
            await page.Sample();
            Check(page.Spot.Visibility == Visibility.Visible, "target appeared after rest");
        }
        async Task TouchAt(ActionKind kind)
        {
            fake.Now += 10;
            fake.Send!(new((long)fake.Now * 1000, 100, 100, kind, fake.Now));
            await Dispatcher.Yield(DispatcherPriority.Background);
        }
        async Task Arrive(int i)
        {
            if (layout is TargetLayout.Distance or TargetLayout.Precision)
            {
                var spot = new Point(System.Windows.Controls.Canvas.GetLeft(page.Spot)+page.Spot.Width/2,
                    System.Windows.Controls.Canvas.GetTop(page.Spot)+page.Spot.Height/2);
                if (page.Spot.Width is 44 or 32)
                {
                    var expected = TargetRun.DistanceGoal(i,new CursorPoint(fake.Now,pos.X,pos.Y),layout);
                    Check(Math.Abs(expected.X-spot.X)<1e-6 && Math.Abs(expected.Y-spot.Y)<1e-6,
                        "rendered target uses actual starting point");
                }
                pos = spot + new Vector(3,-4);
                if (layout == TargetLayout.Precision && page.Spot.Width == 32)
                {
                    await TouchAt(ActionKind.Down);
                    for (int j=0; j<15; j++)
                    {
                        fake.Now += 95;
                        await page.Sample();
                    }
                    Check(page.Cue.Visibility==Visibility.Visible && page.CueText.Text=="可以抬手",
                        "precision cue visible when held");
                    await TouchAt(ActionKind.Up);
                }
            }
            else
            {
                var goal = TargetRun.Layout(i, page.Field.ActualWidth, page.Field.ActualHeight, layout);
                pos = new Point(goal.X, goal.Y);
            }
            for (int j = 0; j < 6; j++)
            {
                fake.Now += 95;
                await page.Sample();
            }
        }
        async Task<Task> Begin(int anchor)
        {
            if (layout is TargetLayout.Distance or TargetLayout.Precision)
            {
                page.Measure(new Size(1600,1250));
                page.Arrange(new Rect(0,0,1600,1250));
                page.UpdateLayout();
            }
            fake = new Fake();
            Task current = page.Run();
            await Until(() => fake.Send != null);
            await Present();
            await Arrive(anchor);
            await Present();
            return current;
        }
        var session = await Begin(0);
        await TouchAt(ActionKind.Down);
        await TouchAt(ActionKind.Up);
        await Arrive(1);
        await Present();
        await TouchAt(ActionKind.Down);
        page.Stop("失焦");
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(fake.Closed && Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).Length == 1,
            "focus loss during second target preserves only first, stops reader");
        session = await Begin(1);
        await TouchAt(ActionKind.Down);
        page.Skip.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        await TouchAt(ActionKind.Up);
        await Present();
        for (int i = 3; i <= total; i++)
        {
            if ((layout is TargetLayout.Distance or TargetLayout.Precision) && page.Spot.Width == 80)
            {
                Check(page.Status.Text.Contains("不计入结果"), "offscreen projection returns to unscored start");
                await Arrive(0);
                await Present();
            }
            await TouchAt(ActionKind.Down);
            await TouchAt(ActionKind.Up);
            await Arrive(i);
            if (i != total) await Present();
        }
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        var files = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories);
        Check(fake.Closed && files.Length == total-1 && !files.Any(f => f.EndsWith("02.json")) &&
            files.All(f => File.ReadAllText(f).Contains("synthetic-target-v1")) &&
            page.Detail.Text.Contains("跳过 1 项"), "resume, skip, remaining targets saved, stream closed");
        Check(files.All(f => File.ReadAllText(f).Contains(marker)),
            "route marker survives pause and resume");
        Draw(page, "target-finished" + suffix);
        session = await Begin(0);
        await TouchAt(ActionKind.Down);
        await TouchAt(ActionKind.Up);
        fake.InForeground = false;
        await Arrive(1);
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(fake.Closed && Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).Length == total-1,
            "target foreground mismatch before save discards attempt");
    }

    private static async Task Integration()
    {
        await StickIntegration();
        await PersonalIntegration();
        await PersonalIntegration(StickLayout.PersonalB);
        await PersonalIntegration(StickLayout.PersonalV2A);
        await PersonalIntegration(StickLayout.PersonalV2AOrderA);
        foreach (var layout in Enum.GetValues<TargetLayout>()) await TargetIntegration(layout);
        var store = new Records(Path.Combine(output, "fake-run"), true);
        var input = new Fake();
        var view = new StudyView(store, () => input, true);
        await ExercisePlan(view, input, Plan.Directions);
        Check(store.Directions().Latest()!.Value.Trials.Select(t => t.Lesson).SequenceEqual(Plan.Directions) &&
            store.Latest() == null && input.Closed && view.Resume.Visibility == Visibility.Collapsed,
            "eight-direction UI sequence, separate session, reader closed");
        input = new Fake();
        view.SwapPlan.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Check(view.PlanList.Children.Count == 6 && view.StartButton.Content.ToString() == "开始六项测量",
            "original plan remains available");
        await ExercisePlan(view, input, Plan.Basic);
        Check(store.Latest()!.Value.Trials.Length == 6 && input.Closed && view.Resume.Visibility == Visibility.Collapsed,
            "fake dispatcher full run, six saved, reader stopped");
        input = new Fake();
        Task run = view.Run(Lesson.Right, true);
        await Until(() => input.Send != null);
        input.Now = 1500;
        await Until(() => view.LiveStatus.Text.Contains("自然落指"));
        input.Send!(At(1600, ActionKind.Down));
        await Until(() => view.LiveStatus.Text.Contains("别抬手"));
        view.Stop("focus lost");
        input.Send!(At(8000, ActionKind.Up));
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && store.Latest()!.Value.Trials.Length == 6 && view.Badge.Text == "focus lost", "focus loss mid-contact, late UP ignored");
        input = new Fake();
        run = view.Run(Lesson.Right, true);
        await Until(() => input.Send != null);
        input.Disconnected.TrySetException(new IOException("小米断开"));
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && view.Badge.Text.Contains("断开") && store.Latest()!.Value.Trials.Length == 6, "disconnect does not overwrite results");
        input = new Fake { InForeground = false };
        run = view.Run(Lesson.Still, true);
        await Until(() => input.Send != null);
        input.Now = 1400;
        await Until(() => view.LiveStatus.Text.Contains("自然落指"));
        input.Send!(At(1500, ActionKind.Down));
        await Until(() => view.Prompt.Text == "轻松保持");
        input.Now = 4000;
        await Until(() => view.Prompt.Text == "可以抬手了");
        input.Send!(At(4100, ActionKind.Up));
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && store.Latest()!.Value.Trials.Length == 6 && view.Badge.Text == "foreground lost",
            "wrong Android foreground before save discards attempt");
        input = new Fake();
        run = view.Run(Lesson.Still, true);
        await Until(() => input.Send != null);
        input.Now = 1400;
        await Until(() => view.LiveStatus.Text.Contains("自然落指"));
        input.Send!(At(1500, ActionKind.Down));
        await Until(() => view.Prompt.Text == "轻松保持");
        input.Now = 4050;
        await Until(() => view.Prompt.Text == "可以抬手了");
        input.Send!(At(4200, ActionKind.Up));
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        var all = store.Latest()!.Value.Trials;
        Check(input.Closed && all.Length == 7 && all[0].Samples.Length > 2 && all[6].Samples.Length == 2 &&
            view.Earlier.IsEnabled && !view.Later.IsEnabled, "single retake appended, no forced continuation");
        view.Badge.Text = "离线模拟   ·   单项重测";
        Draw(view, "simulated-repeat");
    }
}
