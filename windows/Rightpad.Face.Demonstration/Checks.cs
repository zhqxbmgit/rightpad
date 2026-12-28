using System.Diagnostics;
using Rightpad.Face.Binocular;
using Rightpad.Face.Natural;

namespace Rightpad.Face.Demonstration;

internal sealed class Fixture : IDisposable
{
    internal long Now = 10_000_000;
    internal readonly float[][] Art;
    internal const int Blink = 3;
    internal long Sent;
    internal Fixture(int seed = 42)
    {
        using var shapes = new Patterns();
        Scene scene = Scene.Make(seed) with { Mirror = false };
        Art = new[] { Lids.Open, new Lids(0, .6), new Lids(.55, 0), Lids.Blink,
            new Lids(.85, .75), new Lids(.75, .4), new Lids(.6, .13), new Lids(.7, .7) }
            .Select(lids => shapes.Pair(scene, lids)).ToArray();
    }
    internal static Location Site(Ticket key, double shift = 0) => new(key, -22, false, true, true,
        new(new(1050 + shift, 540), new(1120 + shift, 540)), new(new(880 + shift, 540), new(950 + shift, 540)));
    internal Ticket Key(long age = 5_000)
    {
        long n = ++Sent;
        return new(1, n, Now-age, n * 100, (int)(n % 3));
    }
    internal static int Pose(View view)
    {
        long elapsed = view.Now - view.Began;
        return view.Page != Page.Cue || elapsed < 500_000 ? 0 : view.Intention switch
        {
            Intent.None => elapsed < 670_000 ? Blink : 0,
            _ => elapsed < 1_100_000 ? (int)view.Intention : 0
        };
    }
    internal void Frame(Guide guide, int? pose = null)
    {
        Now += 50_000;
        var key = Key();
        guide.Receive(key, Site(key), Art[pose ?? Pose(guide.Snapshot)]);
    }
    internal View Step(Guide guide)
    {
        Frame(guide);
        return guide.Pulse();
    }
    internal View Ready(Guide guide)
    {
        for (int i = 0; i < 8; i++) Step(guide);
        var v = guide.Snapshot;
        Checks.Require(v.CanStart && guide.Buffered == 0, "Preview readiness");
        return v;
    }
    internal void DisposeImages()
    {
        foreach (var image in Art) Array.Clear(image);
    }
    public void Dispose() => DisposeImages();
}

internal static class Checks
{
    internal static int Count { get; private set; }
    internal static void Require(bool ok, string message)
    {
        Count++;
        if (!ok) throw new InvalidDataException(message);
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException) { Count++; return; }
        throw new InvalidDataException("Accepted invalid transport");
    }

    private static void Events(Fixture f)
    {
        void Check(string name, Intent intent, Func<int,int> sequence, bool include = false,
            bool agree = true, int interrupt = -1, bool skip = false)
        {
            using var clip = new Trial(intent, f.Now);
            for (int i = 1; i <= 90; i++)
            {
                f.Now += 50_000;
                if (i == 20) clip.Cue(f.Now);
                if (i == 65) clip.Relax(f.Now);
                var key = f.Key();
                if (i == interrupt) clip.Interrupt();
                clip.Add(key, f.Now, f.Art[sequence(i)]);
            }
            if (skip) clip.Skip();
            clip.End(f.Now);
            Require(clip.Selected.IsEmpty && clip.SelectedTicket == null && clip.Label == null, name+" premature");
            Mark result = clip.Confirm(agree);
            Console.WriteLine($"EVENT {name} {result.Result} index={result.Index}");
            Require(clip.Confirm(!agree) == result, name+" mutated");
            Require((result.Result == Disposition.Included) == include, name);
            if (include)
            {
                Require(clip.SelectedTicket != null && Contract.ValidImage(clip.Selected), name+" pair");
                Require(clip.Label is { } label && label.Source == clip.SelectedTicket &&
                    label.Confirmed == intent && clip.Selected.SequenceEqual(f.Art[sequence(result.Index+1)]),
                    name+" label must name the original source");
                if (intent != Intent.None)
                {
                    Require(sequence(result.Index + 1) == (int)intent, name+" transition");
                    Require(clip.Label?.Support is { } near &&
                        Math.Abs(near.Capture - clip.SelectedTicket!.Value.Capture) == 1, name+" support");
                }
                else Require(clip.Label?.Support == null, name+" no blink time label");
            }
            else Require(clip.Count == 0 && clip.Selected.IsEmpty && clip.Label == null, name+" retained");
            clip.Dispose();
            Require(clip.Count == 0 && clip.Selected.IsEmpty && clip.Label == null, name+" uncleared");
        }
        static int Right(int i) => i is >= 34 and <= 43 ? 2 : 0;
        Check("natural", Intent.None, _ => 0, true);
        Check("ordinary-blink", Intent.None, i => 34 <= i && i <= 37 ? 3 : 0, true);
        Check("follow-right", Intent.Right, Right, true);
        Check("follow-left", Intent.Left, i => Right(i)/2, true);
        Check("gradual-right", Intent.Right, i => i switch
            { 31 or 46 => 4, 32 or 45 => 5, 33 or 44 => 6, _ => Right(i) }, true);
        Check("missing", Intent.Right, _ => 0);
        Check("brief-glitch", Intent.Right, i => i == 40 ? 2 : 0);
        Check("other-side", Intent.Left, Right);
        Check("blink-is-not-right", Intent.Right, i => Right(i) > 0 ? 3 : 0);
        Check("blink-is-not-left", Intent.Left, i => Right(i) > 0 ? 3 : 0);
        Check("early", Intent.Right, i => i is >= 18 and <= 39 ? 2 : 0);
        Check("at-cue", Intent.Right, i => i is >= 21 and <= 38 ? 2 : 0);
        Check("late", Intent.Right, i => i is >= 71 and <= 78 ? 2 : 0);
        Check("held-at-end", Intent.Right, i => i > 30 ? 2 : 0);
        Check("multiple", Intent.Right, i => i is >= 50 and <= 56 ? 2 : Right(i));
        Check("partial-return", Intent.Right, i => i is 38 or 39 ? 5 : Right(i));
        Check("crossover", Intent.Right, i => i is >= 44 and <= 51 ? 1 : Right(i));
        Check("interrupted", Intent.Right, Right, interrupt: 40);
        Check("gap-after", Intent.Right, Right, interrupt: 85);
        Check("unconfirmed", Intent.Right, Right, agree: false);
        Check("skipped", Intent.Right, Right, skip: true);
        Check("natural-unconfirmed", Intent.None, _ => 0, agree: false);
        Check("natural-skipped", Intent.None, _ => 0, skip: true);
        Check("switch-at-peak", Intent.Right, i => i switch { 36 => 2, 37 => 1, _ => 0 });
        Check("switch-back", Intent.Left, i => i switch { 36 => 2, 37 => 1, _ => 0 });
        Check("return-one-sample", Intent.Right, i => i is >= 34 and <= 89 ? 2 : 0);
        Check("held-through-relax", Intent.Right, i => i is >= 40 and <= 75 ? 2 : 0, true);
        Check("held-before-prompt", Intent.Left, i => i <= 37 ? 1 : 0);
        Check("during-release-only", Intent.Right, i => i is >= 65 and <= 71 ? 2 : 0);
        Check("peak-after-cue", Intent.Right, i => i switch
            { 63 or 64 => 4, 65 => 5, >= 66 and <= 72 => 2, _ => 0 });
        Check("incomplete-at-cue", Intent.Right, i => i is 64 or 65 ? 5 : i is >= 66 and <= 72 ? 2 : 0);
        Check("near-prompt", Intent.Right, i => i is 22 or 23 ? 2 : 0, true);
        Check("one-of-each", Intent.Left, i => i is >= 49 and <= 53 ? 1 : Right(i));
        Check("single-blink-joined", Intent.Right, i => i is 37 or 38 or 39 ? 3 : Right(i));
        Check("natural-only-late", Intent.None, i => i is >= 68 and <= 73 ? 3 : 0, true);
        for (int kind = 0; kind < 8; kind++)
        {
            using var clip = new Trial(Intent.None, f.Now);
            f.Now += 30_000;
            var old = f.Key();
            clip.Add(old, f.Now, f.Art[0]);
            f.Now += kind == 5 ? 100_000 : 30_000;
            var key = f.Key();
            clip.Add(kind switch { 0 => key with { Capture = old.Capture }, 1 => key with { Source = old.Source },
                2 => key with { ArrivalUs = old.ArrivalUs }, 3 => key with { Run = 2 },
                4 => key with { ArrivalUs = f.Now + 1 }, 6 => key with { Slot = 4 }, _ => key },
                f.Now, kind == 7 ? [] : f.Art[0]);
            Require(clip.Count == 0 && clip.Exclusion == Disposition.Interrupted, "Event source "+kind);
        }
    }

    private static void Variations()
    {
        int trials = 0, matched = 0, missed = 0, unexpected = 0;
        using var shapes = new Patterns();
        foreach (int seed in new[] { 2, 4, 6, 8, 12, 24, 48, 60, 98, 182, 412, 612 })
        {
            var scene = Scene.Make(seed);
            var rest = shapes.Pair(scene, Lids.Open);
            foreach (var (pose, side) in new[] { (Lids.Blink, Intent.None),
                (new Lids(.55,0), Intent.Right), (new Lids(0,.55), Intent.Left),
                (new Lids(.35,0), Intent.Right), (new Lids(0,.35), Intent.Left) })
            {
                var active = shapes.Pair(scene, pose);
                foreach (var asked in new[] { Intent.Right, Intent.Left })
                {
                    using var clip = new Trial(asked, 1_000_000);
                    for (int i = 1; i <= 36; i++)
                    {
                        long now = 1_000_000 + i*50_000;
                        if (i == 9) clip.Cue(now);
                        if (i == 26) clip.Relax(now);
                        clip.Add(new(1,i,now-1,i,i%3), now, i is >= 15 and <= 21 ? active : rest);
                    }
                    clip.End(2_810_000);
                    Mark selected = clip.Confirm(true);
                    trials++;
                    if (selected.Result == Disposition.Included)
                    {
                        if (side != asked || selected.Index is < 14 or > 20) unexpected++;
                        else matched++;
                    }
                    else if (side == asked) missed++;
                }
                Array.Clear(active);
            }
            Array.Clear(rest);
        }
        Console.WriteLine($"VARIED synthetic cases={trials} matched={matched} ambiguous={missed} unexpected={unexpected}");
        Require(unexpected == 0 && matched > 0 && matched + missed == 48 && trials == 120, "Varied paired inputs");
    }

    private static void Gaps(Fixture f)
    {
        using (var start = new Guide(() => f.Now))
        {
            Require(start.Begin(), "In-flight preview");
            var v = f.Ready(start);
            f.Now += 45_000;
            var pending = f.Key();
            f.Now += 10_000;
            Require(start.ConfirmPreview(v.Candidate), "Click during location");
            f.Now += 20_000;
            start.Receive(pending, Fixture.Site(pending), f.Art[0]);
            Require(start.Buffered == 0, "Preview is not a label");
            Require(f.Step(start).Running && start.Buffered == 1, "Fresh first post-confirmation sample");
        }
        using var g = new Guide(() => f.Now);
        Require(g.Begin(), "Gap trial");
        var ready = f.Ready(g);
        void Miss()
        {
            f.Now += 22_000;
            var key = f.Key();
            int count = g.Buffered;
            g.Receive(key, Fixture.Site(key), []);
            Require(g.Buffered == count && !g.Snapshot.CanStart, "No synthetic evidence");
        }
        Miss();
        Require(!g.ConfirmPreview(ready.Candidate), "Gap invalidates consent");
        var recovered = f.Step(g);
        Require(recovered.CanStart && recovered.Candidate != ready.Candidate &&
            g.ConfirmPreview(recovered.Candidate), "Recover with current preview");
        int affected = 0;
        for (int step = 0; step < 570 && g.Snapshot.Running; step++)
        {
            var view = g.Snapshot;
            if (view.Page == Page.Cue && view.Now-view.Began >= 550_000 && (affected & (1<<view.Index)) == 0)
            {
                Miss();
                affected |= 1<<view.Index;
            }
            f.Step(g);
        }
        Require(affected == 63 && g.Snapshot is {Page:Page.Releasing,Omit:0}, "Six short gaps");
        g.Released(true);
        ChooseDrawings(f, g);
        Require(g.Confirm(true) && g.FixtureMatched == 6 && g.Clear, "Confirm after six gaps");
        // Two isolated samples separated by a missing crop are not neighbours.
        using var isolated = new Trial(Intent.Right, f.Now);
        for (int i = 1; i <= 60; i++)
        {
            f.Now += 30_000;
            if (i == 12) isolated.Cue(f.Now);
            if (i == 48) isolated.Relax(f.Now);
            if (i == 30) isolated.Missing();
            else isolated.Add(f.Key(),f.Now,f.Art[i is 29 or 31 ? 2 : 0]);
        }
        isolated.End(f.Now);
        Require(isolated.Confirm(true).Result == Disposition.Unclear &&
            isolated.SelectedTicket == null, "No pairing across missing neighbour");
        Console.WriteLine("PASS preview and cue gaps bounded by last good ticket");
    }

    private static void ChooseDrawings(Fixture f, Guide book, bool omitRight = false)
    {
        var pixels = new float[EyeCrop.Pair];
        for (int i = 0; i <= 4; i++)
        {
            var before = book.Snapshot;
            f.Now += 280_000;
            book.Pulse();
            f.Now += 280_000;
            var v = book.Pulse();
            if (i == 4)
            {
                Require(v.Page == Page.Review && !book.CopyOption(before.Candidate, 0, pixels) &&
                    pixels.All(x => x == 0), "Review after four choices");
                return;
            }
            Require(v.Page == Page.Pick && !v.Capturing && v.Offers == 1 && v.Chosen == -1 &&
                !book.Confirm(true) && !book.Decide(v.Candidate, 1), "Never choose by default");
            Require(book.CopyOption(v.Candidate, 0, pixels) && pixels.SequenceEqual(f.Art[(int)v.Intention]),
                "Exact original shown");
            Require(book.Decide(v.Candidate, omitRight && v.Intention == Intent.Right ? null : 0) &&
                !book.CopyOption(v.Candidate, 0, pixels) && !book.Decide(v.Candidate, 0), "Choice once");
        }
    }

    private static void Workflow(Fixture f)
    {
        Guide Fresh()
        {
            var book = new Guide(() => f.Now);
            Require(!book.ConfirmPreview(0) && book.Begin() && !book.Begin(), "Start once");
            return book;
        }
        using (var g = Fresh())
        {
            f.Step(g); f.Step(g);
            Require(!g.Pulse().CanStart, "Two frames");
            var v = f.Ready(g);
            f.Now += 100_000;
            Require(!g.ConfirmPreview(v.Candidate), "Stale preview");
            var second = f.Ready(g);
            Require(second.Candidate != v.Candidate && !g.ConfirmPreview(v.Candidate), "Old press");
            f.Now += 8_000;
            var k = f.Key();
            f.Now += 8_000;
            Require(g.ConfirmPreview(second.Candidate), "Start");
            g.Receive(k, Fixture.Site(k), f.Art[1]);
            Require(g.Buffered == 0, "Pre-confirmation image");
            f.Step(g);
            Require(g.Buffered == 1 && !g.ConfirmPreview(second.Candidate), "Initial image");
            g.Pause(0);
            Require(g.Snapshot is { Page:Page.Preview, Reason:Reason.Rest } && g.Buffered == 0, "Rest");
            Require(g.ConfirmPreview(f.Ready(g).Candidate), "Confirm again");
            f.Step(g);
            g.Skip(0);
            g.Skip(0);
            Require(g.Snapshot is { Index:1, Omit:1 }, "Double skip");
            f.Step(g);
            f.Now += 40_000;
            var key = f.Key();
            g.Receive(key, Fixture.Site(key, 330), f.Art[1]);
            Require(g.Snapshot is { Page:Page.Preview, Index:2, Omit:3, Reason:Reason.Lost }, "Jump");
            Require(g.ConfirmPreview(f.Ready(g).Candidate), "Lost restart");
            f.Step(g);
            f.Now += 100_000;
            Require(!g.Guard() && g.Snapshot is { Page:Page.Preview, Index:3, Omit:7 }, "Silent gap");
            g.Stop();
            f.Step(g);
            Require(g.Clear && !g.Begin() && g.Snapshot.Page == Page.Stopped, "Late frame");
        }
        for (int issue = 0; issue < 10; issue++)
        {
            using var g = Fresh();
            var ready = f.Ready(g);
            Require(g.ConfirmPreview(ready.Candidate), "Preview confirmed");
            f.Step(g);
            f.Now += 40_000;
            var key = f.Key();
            key = issue switch { 4 => key with { Source = key.Source - 100 },
                5 => key with { Capture = key.Capture - 1 }, 6 => key with { Run = 2 },
                7 => key with { ArrivalUs = f.Now + 1 }, _ => key };
            var site = Fixture.Site(key);
            site = issue switch { 0 => site with { SingleFace = false }, 1 => site with { BothReliable = false },
                2 => site with { MirroredPreview = true }, 3 => site with { Angle = 22 },
                8 => site with { Key = key with { Slot = 5 } }, _ => site };
            g.Receive(key, site, issue == 9 ? [] : f.Art[0]);
            if (issue == 9)
            {
                Require(g.Snapshot is { Page:Page.Settle, Index:0 } && g.Buffered == 1, "Do not copy missing frame");
                f.Now += 40_000;
                var another = f.Key();
                g.Receive(another, Fixture.Site(another), []);
                f.Now += 15_000;
                g.Guard();
            }
            Require(g.Snapshot is { Page:Page.Preview, Index:1, Candidate:0 } && g.Buffered == 0, "Track "+issue);
            if (issue == 9) Require(g.Snapshot.Interruption == "双眼定位不稳", "Crop loss notice");
        }
        for (int test = 0; test < 5; test++)
        {
            using var g = Fresh();
            g.ConfirmPreview(f.Ready(g).Candidate);
            for (int i = 0; i < 560 && g.Snapshot.Running; i++) f.Step(g);
            Require(g.Snapshot.Page == Page.Releasing && g.Buffered > 0 && g.Guard() && !g.Confirm(true), "Release barrier");
            g.Released(test != 2);
            if (test == 2) { Require(g.Clear && g.Snapshot.Page == Page.Fault, "Release failure"); continue; }
            ChooseDrawings(f, g, test == 1);
            Require(g.Snapshot.Page == Page.Review, "Review");
            if (test == 3) { g.Stop(); Require(g.Clear && !g.Confirm(true), "Stop at review"); continue; }
            Require(g.Confirm(test != 4) && !g.Confirm(true), "Confirm once");
            Require(g.Snapshot.Included == (test == 4 ? 0 : test == 1 ? 3 : 7) && g.Clear, "Clean results");
        }
        using (var g = Fresh())
        {
            g.ConfirmPreview(f.Ready(g).Candidate);
            f.Step(g);
            f.Now += Guide.HeartbeatUs;
            Require(g.Guard() && g.Clear && g.Snapshot.Page == Page.Stopped, "Stalled UI");
        }
        using (var g = Fresh())
        {
            for (int i = 0; i < 600; i++) { f.Now += 100_000; g.Pulse(); }
            Require(g.Clear && g.Snapshot.Page == Page.Stopped, "Preview timeout");
        }
    }

    private static void Budget(Fixture fixture)
    {
        // Exercise the six full buffers, including disposal inside the
        // confirmation lock. The source is still just the generated tile.
        using var book = new Guide(() => fixture.Now);
        Checks.Require(book.Begin() && book.ConfirmPreview(fixture.Ready(book).Candidate), "Full buffer start");
        for (int i=0; i<Guide.Total; i++)
        {
            long start = fixture.Now;
            for (int j=1; j<=300; j++)
            {
                fixture.Now = start + 15_065L*j;
                var key = fixture.Key();
                book.Receive(key,Fixture.Site(key),fixture.Art[Fixture.Pose(book.Snapshot)]);
                book.Pulse();
            }
        }
        Checks.Require(book.Buffered == 1800 && book.Snapshot.Page == Page.Releasing, "Capacity");
        long startPrepare = Stopwatch.GetTimestamp();
        book.Released(true);
        double prepareMs = Stopwatch.GetElapsedTime(startPrepare).TotalMilliseconds;
        Require(prepareMs*1000 < Guide.HeartbeatUs && book.Buffered == 604, "Shortlist budget");
        ChooseDrawings(fixture, book);
        long begin = Stopwatch.GetTimestamp();
        bool ok = book.Confirm(true);
        var ms = Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        Console.WriteLine($"BOUNDED input=1800 matches={book.FixtureMatched} prepareMs={prepareMs:F1} confirmMs={ms:F1} cleared={book.Clear}");
        Require(ok && book.FixtureMatched == 6 && book.Clear && ms*1000 < Guide.HeartbeatUs, "Confirmation budget");
    }

    private static void Transport()
    {
        UhdSlots.Check();
        long ticks = Stopwatch.GetTimestamp();
        var key = new Ticket(1, 2, Time.Us(ticks), 42, 0);
        byte[] header = new byte[40], sample = new byte[224], digest = new byte[32];
        Locator.Header(header, 1, key, ticks);
        header.CopyTo(sample, 0);
        BitConverter.TryWriteBytes(sample.AsSpan(40), ticks + 1);
        BitConverter.TryWriteBytes(sample.AsSpan(48), ticks + 2);
        BitConverter.TryWriteBytes(sample.AsSpan(56), 2);
        double[] points = [1050, 540, 1120, 540, 880, 540, 950, 540];
        Buffer.BlockCopy(points, 0, sample, 64, 64);
        Require(Locator.Decode(key, header, sample, digest, ticks+2) == new Mesh(Fixture.Site(key), null), "Corners");
        foreach (var offset in new[] { 0, 8, 16, 24, 32, 36, 60, 128, 159, 191, 192, 223 })
        {
            sample[offset]++;
            Reject(() => Locator.Decode(key, header, sample, digest, ticks+2));
            sample[offset]--;
        }
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, -1d, 0d, 1200d, 1920d })
        {
            BitConverter.TryWriteBytes(sample.AsSpan(64), invalid);
            Reject(() => Locator.Decode(key, header, sample, digest, ticks+2));
        }
        Buffer.BlockCopy(points, 0, sample, 64, 64);
        Reject(() => Locator.Decode(key, header, sample, digest, ticks+1));
        Reject(() => Locator.Decode(key with { Source = 1 }, header, sample, digest, ticks+2));
        Reject(() => Locator.Decode(key, header, sample[..223], digest, ticks+2));
        sample[60] = 1;
        double[] support = [800,520,1200,520,1000,535,1000,290];
        Buffer.BlockCopy(support, 0, sample, 128, 64);
        Require(Locator.Decode(key, header, sample, digest, ticks+2).Support ==
            new Supports(new(800,520),new(1200,520),new(1000,535),new(1000,290)), "Support order");
        foreach (int offset in new[] {128,144,160,176})
        {
            BitConverter.TryWriteBytes(sample.AsSpan(offset), double.NaN);
            Reject(() => Locator.Decode(key, header, sample, digest, ticks+2));
            Buffer.BlockCopy(support, 0, sample, 128, 64);
        }
        sample[56] = 0;
        Reject(() => Locator.Decode(key, header, sample, digest, ticks+2));
        Reject(() => Locator.Header(header, 0, key, ticks));
        Reject(() => Locator.Header(header, 1, key with { Slot = -1 }, ticks));
    }

    internal static void Run()
    {
        Receipt.Test();
        ReleaseLog.Test();
        using var f = new Fixture();
        Transport();
        Events(f);
        Variations();
        PairingChecks.Run();
        ChoiceChecks.Run();
        Gaps(f);
        Workflow(f);
        Budget(f);
        Console.WriteLine($"PASS generated contract checks={Count}");
    }
}
