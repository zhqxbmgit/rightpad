using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using static Rightpad.Face.Demonstration.Checks;

namespace Rightpad.Face.Demonstration;

internal static class WindowChecks
{
    private static readonly HashSet<string> saved = [];
    internal static void Save(GuideWindow window, string name)
    {
        if (Entry.Claimed || window.IsLoaded || !Entry.Here.EndsWith(@"\candidate\check", StringComparison.Ordinal))
            throw new InvalidOperationException("Offline display required");
        if (!saved.Add(name)) return;
        var board = window.Board;
        board.Measure(new Size(board.Width, board.Height));
        board.Arrange(new Rect(0, 0, board.Width, board.Height));
        board.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)board.Width, (int)board.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(board);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new FileStream(Path.Combine(Entry.Evidence, name+".png"), FileMode.CreateNew);
        png.Save(stream);
    }

    internal static void Run()
    {
        using var f = new Fixture();
        int checks = Count;
        int starts = 0;
        Task Hold(Guide g, CancellationToken stop)
        {
            Interlocked.Increment(ref starts);
            return Task.Delay(Timeout.Infinite, stop);
        }
        void Test(int path)
        {
            using var session = new Session(Hold, () => f.Now);
            var w = new GuideWindow(session, true);
            var g = session.Book;
            Require(!w.IsVisible && w.Empty && w.Shown.Page == Page.Welcome, "Detached");
            Save(w, "welcome");
            w.TestClick(-2);
            Require(w.Shown.Page == Page.Preview, "Preview");
            w.TestClick(-2);
            Require(w.Shown.Page == Page.Preview && w.Empty, "Disabled early start");
            Save(w, "search");
            void Send()
            {
                var v = g.Snapshot;
                int? pose = path == 6 && v.Intention == Intent.Right ? 0 : null;
                if (path == 0 && v.Page == Page.Cue && v.Index is 1 or 2)
                {
                    long elapsed = v.Now-v.Began;
                    if (elapsed is >= 1_200_000 and < 2_100_000)
                        pose = 3 + (int)((elapsed-1_200_000)/180_000);
                    if (elapsed is >= 100_000 and < 300_000)
                        pose = (int)(v.Index == 1 ? Intent.Left : Intent.Right);
                }
                if (path == 7 && v.Page == Page.Cue && v.Intention != Intent.None)
                {
                    long dt = v.Now-v.Began;
                    bool center = dt is >= 500_000 and < 1_100_000;
                    pose = v.Index switch
                    {
                        1 => center ? Fixture.Blink : 0,
                        2 => center ? (int)Intent.Right : 0,
                        4 => center || dt is >= 1_400_000 and < 1_750_000 ? (int)Intent.Left : 0,
                        5 => 0,
                        _ => throw new InvalidDataException("Unknown cue")
                    };
                }
                f.Frame(g,pose);
                w.Refresh();
            }
            void Preview()
            {
                for (int i=0; i<8; i++) Send();
                Require(w.Shown.CanStart && !w.Empty && g.Buffered == 0, "Preview only");
            }
            Preview();
            var first = w.Shown;
            f.Now += 25_000;
            var weak = f.Key();
            g.Receive(weak, Fixture.Site(weak), []);
            w.Refresh();
            Require(w.Empty && !w.Shown.CanStart && !w.Searching && g.Buffered == 0, "Brief miss kept layout only");
            Save(w, "waiting");
            Send();
            Require(w.Shown.CanStart && !w.Empty && w.Shown.Candidate != first.Candidate, "Prompt return");
            w.TestClick(-2,first);
            Require(w.Shown.Page == Page.Preview, "Old press after brief miss");
            View seen = w.Shown;
            f.Now += 120_000; w.Refresh();
            Require(w.Empty && !w.Shown.CanStart && !w.Searching, "Old preview cleared");
            f.Now += 350_000; w.Refresh();
            Require(w.Empty && !w.Shown.CanStart && w.Searching, "Sustained loss shows search");
            Preview();
            w.TestClick(-2, seen);
            Require(w.Shown.Page == Page.Preview, "Stale down rejected");
            w.TestClick(-2);
            Require(w.Empty && w.Shown.Running, "Clear preview at confirm");
            for (int i=0; i<6; i++) Send();
            if (path is >= 2 and <= 5)
            {
                if (path == 2) w.LoseFocus();
                if (path == 3) w.RequestClose();
                if (path == 4) w.TestClick(-1);
                if (path == 5) { f.Now += Guide.HeartbeatUs; session.Protect(); }
                session.Completion.Wait(3000);
                w.Refresh();
                Require(g.Clear && w.Empty && session.Completion.IsCompletedSuccessfully &&
                    session.Failure == null && (w.Ended || path == 5), "Window stopped");
                if (path == 5) { Save(w, "stopped"); w.TestClick(-1); }
                return;
            }
            w.TestClick(-3);
            Require(w.Shown.Reason == Reason.Rest && g.Buffered == 0, "Rest");
            Preview(); Save(w, "rest");
            w.TestClick(-2);
            if (path == 1)
            {
                Send(); f.Now += 50_000;
                var bad = f.Key();
                g.Receive(bad, new Location(bad,-22,false,false,false,default,default), []);
                w.Refresh();
                Require(w.Shown.Reason == Reason.Lost && w.Shown.Index == 1, "Needs recheck");
                Preview(); Save(w, "lost");
                Require(w.Shown.Interruption == "人脸定位中断", "Persistent reason after loss");
                w.TestClick(-2);
                Require(w.Shown.Interruption.Length == 0, "Clear reason on confirmation");
            }
            var prior = w.Shown;
            w.TestClick(-2);
            Require(w.Shown.Index == prior.Index, "No accidental second click");
            for (int i=0; i<10; i++) Send();
            w.TestClick(-2);
            w.TestClick(-2, prior);
            Require(w.Shown.Index == prior.Index + 1, "Single skip");
            for (int i = 0; i < 500 && w.Shown.Running; i++)
            {
                Send();
                if (w.Shown.Page == Page.Cue)
                {
                    Save(w, w.Shown.Intention switch
                        { Intent.None => "natural", Intent.Left => "left", _ => "right" });
                }
                if (w.Shown.Page == Page.Relax) Save(w, "relax");
                if (w.Shown.Page == Page.Settle) Save(w, "settle");
            }
            Require(session.Completion.Wait(3000) && session.Failure == null, "Detached clean");
            w.Refresh();
            Require(w.Shown.Page == Page.Pick && !w.Empty && !w.Shown.Capturing, "Pick only after release");
            Require(g.VisibleResult() == null && w.SharedResult == null, "No pre-confirmation data");
            void Wait()
            {
                f.Now += 300_000; w.Refresh();
                f.Now += 300_000; w.Refresh();
            }
            if (path >= 8)
            {
                if (path == 8) w.LoseFocus();
                else if (path == 9) w.TestClick(-1);
                else if (path == 10) { f.Now += Guide.HeartbeatUs; session.Protect(); w.Refresh(); }
                else for (int i = 0; i < 500 && w.Shown.Page == Page.Pick; i++)
                    { f.Now += 300_000; w.Refresh(); }
                Require(g.Clear && w.FixtureWiped && g.Snapshot.Page == Page.Stopped &&
                    g.VisibleResult() == null && w.SharedResult == null, "Abandon choice without any label");
                return;
            }
            int visits = 0;
            while (w.Shown.Page == Page.Pick)
            {
                var pending = w.Shown;
                Require(++visits <= 4 && pending.Chosen < 0 && pending.Offers is >= 1 and <= 6, "Pending");
                w.TestClick(0);
                w.TestClick(-2);
                Wait();
                w.TestClick(0, pending);
                Require(w.Shown.Candidate == pending.Candidate && w.SharedResult == null, "No click through");
                if (path == 0 && pending.Index is 1 or 2)
                {
                    Save(w, pending.Index == 1 ? "choose-right" : "choose-left");
                    var firstPage = w.Shown;
                    Require(firstPage.Offers > 3, "Diverse candidates");
                    w.TestClick(-3);
                    Wait();
                    Require(w.Shown.Offset == 3 && w.Shown.Candidate != firstPage.Candidate, "Alternate page");
                    Save(w, "more");
                    w.TestClick(0, firstPage);
                    Require(w.Shown.Index == firstPage.Index && w.Shown.Offset == 3, "Stale group ignored");
                }
                w.TestClick(path == 7 || (path != 0 && pending.Index == 2) ? -2 : 0);
            }
            Require(w.Shown.Page == Page.Review && w.FixtureWiped, "Wipe before review");
            w.TestClick(-2);
            Require(w.Shown.Page == Page.Review, "No accidental confirmation");
            Wait();
            if (path == 0)
            {
                var original = w.Shown;
                w.TestClick(1);
                Wait();
                Require(w.Shown is { Page:Page.Pick, Offset:3, Chosen:3 }, "Return to own choice");
                w.TestClick(-3); Wait();
                var pixels = new float[EyeCrop.Pair];
                Require(g.CopyOption(w.Shown.Candidate, 0, pixels) && pixels.SequenceEqual(f.Art[(int)Intent.Right]),
                    "Right light closure offered before distracting blink");
                Array.Clear(pixels);
                w.TestClick(0); Wait();
                Require(w.Shown.Page == Page.Review && g.ReviewText(1).Contains("第 1 组"), "Re-select");
                w.TestClick(-2, original);
                Require(w.Shown.Page == Page.Review, "Stale review cannot confirm edits");
                w.TestClick(2); Wait();
                w.TestClick(-2); Wait();
            }
            if (path == 1)
            {
                w.TestClick(3);
                Require((w.Shown.Omit & 8) != 0 && g.ReviewText(3) == "已排除", "Exclude natural viewing");
            }
            Save(w, "review");
            Require((w.Shown.Omit & 4) == 4 && w.FixtureWiped, "Clicked exclusion");
            var confirm = w.Shown;
            w.TestClick(path == 1 ? -3 : -2);
            Require(w.Shown.Page == Page.Done && w.Shown.Included == (path == 0 ? 7 : path == 6 ? 3 : path == 7 ? 1 : 0) &&
                g.Clear && w.Empty, "End screen");
            if (path == 6) Require(g.Detail(Intent.Right).Contains("第 6 段") && g.Detail(Intent.Left) == "", "No motion");
            if (path == 7)
            {
                Require(g.Detail(Intent.Left) == "第 3 段　已排除\n第 5 段　已排除" &&
                    g.Detail(Intent.Right) == "第 2 段　已排除\n第 6 段　未找到明显变化" &&
                    g.Detail(Intent.None) == "", "Reasons for each attempt");
                Console.WriteLine("PASS separate attempt reasons with no retained images");
            }
            w.TestClick(-2);
            Require(!w.Ended && w.SharedResult == null, "No accidental second press");
            f.Now += 550_000;
            w.Refresh();
            w.TestClick(-2,confirm);
            Require(!w.Ended && w.SharedResult == null, "No stale click");
            Save(w, path == 0 ? "done" : path == 6 ? "unclear" : path == 7 ? "reasons" : "excluded");
            string? expected = path switch
            {
                0 => "RESULT LEFT=Paired RIGHT=Paired NATURAL=Paired",
                6 => "RESULT LEFT=Paired RIGHT=Excluded:Still,Still NATURAL=Paired",
                7 => "RESULT LEFT=Excluded:Omitted,Omitted RIGHT=Excluded:Omitted,Still NATURAL=Paired",
                _ => null
            };
            Require(g.VisibleResult() == expected, "Visible result only");
            w.TestClick(path is 0 or 7 ? -2 : -1); w.Refresh();
            Require(w.Ended && !w.Failed && g.Detail(Intent.Right) == "" && g.VisibleResult()==null &&
                w.SharedResult == (path is 0 or 7 ? expected : null), "Close and optional result");
        }
        for (int i = 0; i < 12; i++) Test(i);
        Require(starts >= 2, "Source life");
        Console.WriteLine("PASS visual review, paging, reselection, stale press, abandonment and bitmap wipe");
        Console.WriteLine("PASS optional visible result only, after release and wipe");
        Console.WriteLine($"PASS detached UI checks={Count-checks} screens={saved.Count} desktop=0");
    }
}
