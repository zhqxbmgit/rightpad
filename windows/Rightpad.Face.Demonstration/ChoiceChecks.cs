using Rightpad.Face.Binocular;
using static Rightpad.Face.Demonstration.Checks;

namespace Rightpad.Face.Demonstration;

internal static class ChoiceChecks
{
    // The drawn poses have known sources. The fixture acts as a person who
    // can see the right picture. The application may not assume the first one.
    internal static void Run()
    {
        using var shapes = new Patterns();
        var copy = new float[EyeCrop.Pair];
        int count = 0, front = 0, adjusted = 0, denseFront = 0;
        foreach (int seed in new[] { 37, 71, 265, 603 })
        foreach (Intent side in new[] { Intent.Right, Intent.Left })
        {
            var scene = Scene.Make(seed);
            Lids At(double target, double fellow) => side == Intent.Left
                ? new(target, fellow) : new(fellow, target);
            var art = new[] { Lids.Open, Lids.Blink, At(.76,.90), At(.04,.22), At(.94,.25), At(.3,.6),
                At(.5,.5), At(.8,.8), At(.14,.72), At(.44,.83) }
                .Select(p => shapes.Pair(scene,p)).ToArray();
            Trial Series(Func<int,int> pose, int miss = -1, int interrupt = -1, int step = 45_000)
            {
                var row = new Trial(side, 1_000_000);
                for (int i = 1; i <= 90; i++)
                {
                    long now = 1_000_000 + i*step;
                    if (i == 20) row.Cue(now);
                    if (i == 65) row.Relax(now);
                    if (i == interrupt) row.Interrupt();
                    if (i == miss) { row.Missing(); continue; }
                    row.Add(new(1,i,now-1,i*7,i%3), now, art[pose(i)]);
                }
                row.End(1_005_000 + 90*step);
                Require(!row.Copy(0, copy) && !row.Choose(0), "No choices before release");
                row.Prepare();
                Require(row.Label == null && row.Selected.IsEmpty && row.Chosen < 0, "No default");
                return row;
            }
            foreach (int target in new[] { 2, 3, 5 })
            foreach (int length in new[] { 1, 7 })
            {
                int Pose(int i) => i switch
                {
                    18 or 19 or 66 or 67 => 4, // Outside the cue
                    24 or 25 or 26 or 55 or 56 => 1, // Two blinks
                    45 or 46 => target == 3 ? 2 : 3, // Another movement
                    _ => i >= 32 && i < 32+length ? target : 0
                };
                using var row = Series(Pose, 31);
                Require(row.Offers == 3 && row.Count == row.Offers && row.Exclusion == null,
                    $"Expected three distinct views seed={seed} side={side} target={target} length={length} count={row.Offers} excluded={row.Exclusion}");
                int choice = -1;
                for (int i = 0; i < row.Offers; i++)
                {
                    Require(row.Copy(i, copy) && !copy.SequenceEqual(art[4]) && !copy.SequenceEqual(art[0]),
                        "No preparation or relaxation");
                    if (copy.SequenceEqual(art[target])) choice = i;
                }
                Require(choice >= 0 && row.Choose((choice+1)%row.Offers) && row.Choose(choice) &&
                    row.Label == null && !row.Choose(99), "Revise before confirming");
                Require(row.Confirm(true) == new Mark(Disposition.Included, choice) &&
                    row.Label is { Support:null } selected && selected.Confirmed == side &&
                    selected.Source.Capture >= 32 && selected.Source.Capture < 32+length &&
                    selected.Source.Source == 7*selected.Source.Capture &&
                    row.Selected.SequenceEqual(art[target]) && !row.Copy(choice, copy),
                    "Only the chosen original pair, no stitched support");
                if (choice < CandidatePicker.PageSize) front++;
                if (choice != 0) adjusted++;
                count++;
            }
            // More distinct input poses than slots, with blink phases,
            // co-squint, opposite side and an isolated target near the end.
            using (var dense = Series(i => i switch
            {
                22 or 26 => 7, 23 or 25 => 6, 24 or 60 => 1, 30 => 2, 36 => 3,
                40 => 4, 46 => 5, 51 or 53 => 9, 52 => 8, _ => 0
            }))
            {
                int exact = -1;
                Require(dense.Offers == 6 && !dense.Choose(6), "Two pages maximum");
                for (int i = 0; i < dense.Offers; i++)
                    if (dense.Copy(i, copy) && copy.SequenceEqual(art[8])) exact = i;
                Require(exact >= 0 && dense.Choose(exact) && dense.Confirm(true).Result == Disposition.Included &&
                    dense.SelectedTicket?.Capture == 52, "Single intended frame among many alternatives");
                if (exact < CandidatePicker.PageSize) denseFront++;
            }
            using (var same = Series(i => i == 42 ? 2 : 0))
                Require(same.Offers == 1 && same.Confirm(true).Result == Disposition.Unconfirmed &&
                    same.Label == null && same.Count == 0, "Cannot auto-accept an isolated picture");
            using (var wrong = Series(i => i == 42 ? 4 : 0))
            {
                wrong.Skip();
                Require(wrong.Offers == 0 && !wrong.Choose(0) && wrong.Confirm(true).Result == Disposition.Skipped &&
                    wrong.Count == 0 && wrong.Label == null, "Exclude wrong direction");
            }
            using (var blink = Series(i => i == 42 ? 1 : 0))
                Require(blink.Choose(0) && blink.Confirm(false).Result == Disposition.Unconfirmed &&
                    blink.Count == 0 && blink.Label == null, "All excluded overrides a tap");
            using (var interrupted = Series(i => i == 42 ? 2 : 0, interrupt:50))
                Require(interrupted.Offers == 0 && interrupted.Exclusion == Disposition.Interrupted &&
                    interrupted.Count == 0, "No reuse after interruption");
            using (var expired = Series(i => i == 32 ? 2 : 0, miss:31, step:50_000))
                Require(expired.Offers == 0 && expired.Exclusion == Disposition.Interrupted &&
                    expired.Count == 0, "Missing frame spanning 100 ms invalidates the clip");
            using (var outside = Series(i => i is 19 or 20 || i > 65 ? 5 : 0))
                Require(outside.Offers == 0 && outside.Count == 0, "No cue exposure");
            foreach (var pixels in art) Array.Clear(pixels);
        }
        Array.Clear(copy);
        Require(count == 48 && adjusted > 0 && front == count, "Coverage");
        Console.WriteLine($"CHOICES drawn={count} firstPage={front} nonFirst={adjusted}");
        Console.WriteLine($"DENSE drawn=8 selected=8 firstPage={denseFront}");
        Console.WriteLine("PASS choice source, blink alternatives, short and repeated movement, no defaults");
    }
}
