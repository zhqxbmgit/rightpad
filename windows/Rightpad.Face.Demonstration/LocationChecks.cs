using System.Diagnostics;
using Rightpad.Face.Binocular;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.Demonstration;

internal static class LocationChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    internal static void Publish(FrameBridge bridge, byte[] frame, long source, long? ticks = null)
    {
        long at = ticks ?? Stopwatch.GetTimestamp();
        long number = bridge.Slots.Published + 1;
        byte[] packet = Readings.Pack(new(60, number, Time.Us(at)),
            new FrameInfo(new(3840, 2160, 60, 1, "NV12"), source == -1 ? null : source, default));
        bridge.Slots.PublishFixture(frame, at, slot => bridge.Slots.Metadata(slot, number, at, source, packet, null));
    }

    internal static async Task Run(byte[][] drawing)
    {
        using var bridge = new FrameBridge();
        var blank = new byte[EyeCrop.Bytes];
        var reduced = new byte[FrameBridge.Reduced];
        foreach (int p in new[] {0,4,15360,15364})
        {
            blank[p]=27;
            blank[p+1]=133;
            blank[p+2]=198;
        }
        FrameBridge.Reduce(blank, reduced);
        Require(reduced[0]==198 && reduced[1]==133 && reduced[2]==27 && reduced[3]==255, "SRGBA order");
        Array.Clear(blank);
        Array.Clear(reduced);
        string work = Path.Combine(Entry.TaskPath, "scratch", "locator");
        Directory.CreateDirectory(work);
        await Locator.Run(Entry.Runtime, work, true, CancellationToken.None, async locator =>
        {
            long source = 0;
            int accepted = 0, located = 0;
            for (int i = 0; i < 18; i++)
            {
                bool face = i is >= 3 and < 15;
                Publish(bridge, face ? drawing[0] : blank, ++source);
                bool delivered = false;
                long begin = Stopwatch.GetTimestamp();
                Require(await bridge.Take(locator, (key, site, image) =>
                {
                    delivered = true;
                    bool complete = !image.IsEmpty;
                    if (!face && (i < 3 || i == 17)) Require(!complete, "Unexpected face in blank");
                    if (face && site.BothReliable) located++;
                    if (face && complete)
                    {
                        Require(Contract.ValidImage(image), "Invalid crop");
                        Require(site.Left.A.X > 960 && site.Right.B.X < 960 && key == site.Key, "Wrong direction");
                        accepted++;
                    }
                    Console.WriteLine($"PATTERN i={i} requested={face} found={site.SingleFace} sites={site.BothReliable} crop={complete} elapsed={Stopwatch.GetElapsedTime(begin).TotalMilliseconds:F1}");
                }, CancellationToken.None), "Missing publication");
                Require(delivered && bridge.Empty, "Delivery or cleanup");
            }
            Console.WriteLine($"PATTERN located={located} cropped={accepted}");
            Require(accepted > 0, "No positive generated face");
            foreach (var cue in new[] { Intent.None, Intent.Right, Intent.Left })
            {
                using var clip = new Trial(cue, 950_000);
                using var left = cue == Intent.Left ? null : new Trial(Intent.Left,950_000);
                using var right = cue == Intent.Right ? null : new Trial(Intent.Right,950_000);
                var trials = new[] {clip,left,right}.OfType<Trial>().ToArray();
                int usable = 0;
                for (int index = 0; index < 36; index++)
                {
                    int pose = index is >= 17 and <= 24 ? cue == Intent.None ? 3 : (int)cue : 0;
                    Publish(bridge, drawing[pose], ++source);
                    // Distinct real locator requests, deterministic cue clock for this unit check.
                    await bridge.Take(locator, (key, site, pair) =>
                    {
                        long now = 1_000_000 + index * 50_000;
                        if (!pair.IsEmpty) usable++;
                        foreach (var trial in trials)
                        {
                            if (index == 10) trial.Cue(now);
                            if (index == 26) trial.Relax(now);
                            trial.Add(key with { ArrivalUs = now }, now + 5000, pair);
                        }
                    }, CancellationToken.None);
                }
                clip.End(2_800_000);
                foreach (var counter in trials.Skip(1))
                {
                    counter.End(2_800_000);
                    var wrong = counter.Confirm(true);
                    Console.WriteLine($"COUNTER {cue} requested={counter.Intention} decision={wrong} issue={counter.Problem}");
                    Require(wrong.Result != Disposition.Included && counter.Label == null &&
                        counter.Problem == (cue == Intent.None ? Issue.Together : Issue.Opposite), "Prompt changed the detected action");
                }
                Require(clip.Selected.IsEmpty, "Premature selection");
                var result = clip.Confirm(true);
                Console.WriteLine($"DRAWN {cue} valid={usable} result={result} reason={clip.Problem}");
                Require(usable == 36 && result is { Result: Disposition.Included, Index: >= 17 and <= 24 }
                    && Contract.ValidImage(clip.Selected), "Mismatched drawn event");
            }
            foreach (var cue in new[] {Intent.Right,Intent.Left})
            {
                using var clip = new Trial(cue,950_000);
                for (int index=0; index<86; index++)
                {
                    int pose = index is >= 35 and <= 44 ? (int)cue :
                        index is >= 22 and <= 25 or >= 54 and <= 57 ? 3 : 0;
                    Publish(bridge,drawing[pose],++source);
                    await bridge.Take(locator,(key,site,pair) =>
                    {
                        long now = 1_000_000 + index*50_000;
                        if (index == 16) clip.Cue(now);
                        if (index == 62) clip.Relax(now);
                        clip.Add(key with {ArrivalUs = now}, now+5_000,pair);
                    }, CancellationToken.None);
                }
                clip.End(5_300_000);
                var result = clip.Confirm(true);
                Console.WriteLine($"MIXED {cue} result={result} reason={clip.Problem}");
                Require(result is {Result:Disposition.Included,Index:>=35 and <=44} &&
                    clip.Label?.Source == clip.SelectedTicket, "Blink before and after the drawn action");
            }
            long expected = bridge.Slots.Published + 1;
            Publish(bridge, drawing[0], ++source);
            bool held = false;
            await bridge.Take(locator, (key, site, pair) =>
            {
                held = key.Capture == expected && site.Key == key && !pair.IsEmpty;
            }, CancellationToken.None, () =>
            {
                Publish(bridge, blank, ++source);
                Publish(bridge, blank, ++source);
            });
            Require(held && bridge.Empty, "Held raster replaced");
            bool newest = false;
            await bridge.Take(locator, (key, site, pair) => newest = key.Capture == expected + 2 && pair.IsEmpty,
                CancellationToken.None);
            Require(newest && bridge.Empty, "Backlog");
            foreach (var repeated in new[] { source, -1L })
            {
                Publish(bridge, drawing[0], repeated);
                bool missing = false;
                await bridge.Take(locator, (_, site, pair) => missing = pair.IsEmpty && site == default, CancellationToken.None);
                Require(missing && bridge.Empty, "Missing or duplicate source");
            }
            using var cancel = new CancellationTokenSource();
            Publish(bridge, drawing[0], ++source);
            bool late = false;
            await bridge.Take(locator, (_, _, _) => late = true, cancel.Token, cancel.Cancel);
            Require(cancel.IsCancellationRequested && !late && bridge.Empty, "Late after cancel");
            Console.WriteLine("PASS held slot, latest-only, missing and repeated source, pending cancellation");
        });
    }
}
