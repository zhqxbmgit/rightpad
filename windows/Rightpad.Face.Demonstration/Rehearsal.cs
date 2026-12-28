using System.Diagnostics;
using System.Windows.Threading;
using static Rightpad.Face.Demonstration.Checks;

namespace Rightpad.Face.Demonstration;

// The only producer here publishes the four drawings. The window and
// independent guard use the actual clocks and the regular session controller.
internal static class Rehearsal
{
    internal static void Run(byte[][] drawings)
    {
        int count = Count;
        long produced = 0;
        bool released = false;
        var poses = new List<int> { -1 };
        async Task Generate(Guide g, FrameBridge bridge, CancellationToken stop)
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    int pose = Fixture.Pose(g.Snapshot);
                    poses.Add(pose);
                    LocationChecks.Publish(bridge, drawings[pose], ++produced);
                    await Task.Delay(12, stop);
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            finally { released = true; }
        }

        using var session = new Session((book, stop) => Session.Process(book, stop,
            (bridge, cancel) => Generate(book, bridge, cancel)));
        session.Book.FixtureProblem = Console.WriteLine;
        session.Book.FixtureSource = (intent,source) =>
        {
            Require(released && source > 0 && source < poses.Count, "Unknown generated source");
            int expected = intent == Binocular.Intent.None ? Fixture.Blink : (int)intent;
            Require(poses[(int)source] == expected, "Selected a wait, return or wrong movement");
        };
        int injected = 0, affected = 0;
        session.Book.FixtureGeometry = mesh =>
        {
            var v = session.Book.Snapshot;
            if (v.Page != Page.Cue || v.Now-v.Began is < 535_000 or >= 635_000) return mesh;
            Require(mesh.Support != null, "Missing support in the drawing");
            injected++;
            affected |= 1 << v.Index;
            return AlignmentChecks.Distort(mesh, v.Intention);
        };
        var w = new GuideWindow(session, true);
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
        var loop = new DispatcherFrame();
        long begin = 0, ended = 0, waiting = 0, total = Time.Now;
        int cues = 0, buffered = 0, selected = 0;
        Exception? fault = null;
        timer.Tick += (_, _) =>
        {
            try
            {
                Require(Time.Now - total < 65_000_000 && !w.IsVisible, "Time or desktop");
                w.Refresh();
                var v = w.Shown;
                if (session.Failure != null) throw new InvalidOperationException("Pipeline", session.Failure);
                if (v.Page == Page.Preview)
                {
                    Require(begin == 0, $"Lost during guided fixture at segment {v.Index}");
                    if (!v.CanStart) return;
                    if (waiting == 0)
                    {
                        WindowChecks.Save(w, "preview");
                        waiting = v.Now;
                        return;
                    }
                    if (v.Now - waiting < 450_000) return;
                    Require(session.Book.Buffered == 0 && !w.Empty, "Only preview");
                    w.TestClick(-2);
                    if (w.Shown.Running) begin = w.Shown.Began;
                }
                else if (v.Running)
                {
                    if (v.Page == Page.Cue) cues |= 1 << v.Index;
                    Require(w.Empty, "Preview live during cue");
                }
                else if (v.Page is Page.Releasing or Page.Pick or Page.Review)
                {
                    if (ended == 0)
                    {
                        ended = v.Now;
                        buffered = session.Book.Buffered;
                        if (v.Page == Page.Releasing) WindowChecks.Save(w, "releasing");
                    }
                    if (v.Page == Page.Releasing || v.Now-v.Began < 650_000) return;
                    Require(released && session.Completion.IsCompletedSuccessfully, "Premature review");
                    Require(v.Omit == 0 && cues == 63 && buffered > 54, "Missing guided trials");
                    Require(ended-begin >= 27_000_000 && ended-begin < 32_000_000, "Cue span");
                    if (v.Page == Page.Pick)
                    {
                        Require(v.Offers > 0 && v.Chosen < 0 && !w.Empty && !v.Capturing, "Inspect drawn pair");
                        selected |= 1 << v.Index;
                        WindowChecks.Save(w, "located-choice");
                        w.TestClick(0);
                        return;
                    }
                    Require(selected == 54 && w.FixtureWiped, "Four visual choices and clear");
                    Console.WriteLine("PASS four explicit drawn choices after release");
                    w.TestClick(-2);
                    Console.WriteLine($"SUPPORT forced={injected} recovered={session.Book.FixtureRecovered} total={session.Book.FixtureAssisted} affected={affected}");
                    Require(affected == 63 && injected >= 6 && injected == session.Book.FixtureRecovered, "Assisted frames");
                    Console.WriteLine("PASS injected geometry recovered across six prompts");
                    Require(session.Book.FixtureMatched == 6, "Not all six drawn segments were matched");
                    Console.WriteLine("PASS original source poses verified for all six labels");
                    Require(w.Shown is { Page:Page.Done, Included:7 } && session.Book.Clear && w.Empty, "Incomplete pair test");
                    w.TestClick(-1);
                    Require(w.Ended && !w.Failed && w.SharedResult==null, "Rehearsal close without sharing");
                    loop.Continue = false;
                }
                else throw new InvalidDataException("Unexpected rehearsal state "+v.Page);
            }
            catch (Exception e) { fault = e; loop.Continue = false; }
        };
        w.TestClick(-2);
        timer.Start();
        try { Dispatcher.PushFrame(loop); }
        finally { timer.Stop(); }
        if (fault != null) throw new InvalidDataException("Rehearsal stopped", fault);
        Console.WriteLine($"GUIDED durationMs={(ended-begin)/1000d:F1} published={produced} pairedFrames={buffered} matched=6 prompts=6 roles=3 previewCleared=True released=True retained=0");
        Stalled();
        FailurePaths(drawings[0]);
        Console.WriteLine($"PASS generated timed checks={Count-count} desktop=0");
    }

    private static void FailurePaths(byte[] face)
    {
        foreach (bool fault in new[] { false, true })
        {
            bool ended = false;
            int published = 0;
            async Task Source(FrameBridge bridge, CancellationToken stop)
            {
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        LocationChecks.Publish(bridge, face, ++published);
                        if (fault && published == 6) throw new IOException("Generated source ended");
                        await Task.Delay(16, stop);
                    }
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
                finally { ended = true; }
            }
            using var session = new Session((g, token) => Session.Process(g, token, Source));
            var w = new GuideWindow(session, true);
            w.TestClick(-2);
            var timer = Stopwatch.StartNew();
            while (!session.Completion.Wait(15) && timer.ElapsedMilliseconds < 25000)
            {
                w.Refresh();
                if (!fault && w.Shown.CanStart) w.LoseFocus();
            }
            w.Refresh();
            Require(ended && session.Completion.IsCompleted && session.Book.Clear && w.Empty, "Shutdown cleanup");
            Require(fault ? session.Failure is IOException && w.Shown.Page == Page.Fault && w.Failed :
                session.Failure == null && w.Ended && published >= 3, "Source failure or focus loss");
            if (fault)
            {
                WindowChecks.Save(w, "fault");
                w.TestClick(-1);
            }
            Console.WriteLine(fault ? "PASS injected source failure, locator released" : "PASS preview focus loss, locator released");
        }
    }

    private static void Stalled()
    {
        using var f = new Fixture();
        using var session = new Session((_, token) => Task.Delay(Timeout.Infinite, token));
        long began = Time.Now;
        Require(session.Start(), "Stall start");
        var book = session.Book;
        var ticket = new Binocular.Ticket(1, 1, Time.Now - 1, 100, 1);
        book.Receive(ticket, Fixture.Site(ticket), f.Art[0]);
        Require(!book.Clear, "Pending preview");
        Require(session.Completion.Wait(2500) && session.Failure == null &&
            book.Clear && book.Snapshot.Page == Page.Stopped, "Independent guard");
        Console.WriteLine($"GUARD stallMs={(Time.Now-began)/1000d:F1} retained=0");
    }
}
