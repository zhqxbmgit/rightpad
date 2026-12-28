namespace Rightpad.Face.Binocular;

internal static partial class Checks
{
    private static void SegmentTests()
    {
        using var fixture = new Patterns();
        var scene = Scene.Make(97);
        using var right = new Example(fixture, scene, new(.63, .03));
        using var other = new Example(fixture, scene, new(.04, .78));
        using var blink = new Example(fixture, scene, Lids.Blink);
        int cases = 0;
        Mark Trial(Func<int, float[]> images, Intent cue = Intent.Right, bool told = true,
            bool confirmed = true, Action<Segment, int>? intervene = null, int drop = -1)
        {
            using var segment = new Segment(cue, 1);
            for (int i = 0; i < Example.Length; i++)
            {
                Ticket key = Example.Key(i);
                if (i == Example.CueFrame && told) segment.Cue(key.ArrivalUs);
                intervene?.Invoke(segment, i);
                if (i != drop) segment.Add(key, key.ArrivalUs + 1000, images(i));
            }
            Require(segment.Selected.IsEmpty, "No selection before confirmation");
            var mark = segment.Confirm(confirmed);
            Require(mark == segment.Confirm(!confirmed), "No relabelling after confirmation");
            if (mark.Result == Disposition.Included)
            {
                Require(segment.Selected.SequenceEqual(images(mark.Index)), "Selected frame");
                Require(segment.Comparison.HasValue, "Paired numeric control");
            }
            else Require(segment.Selected.IsEmpty && segment.Count == 0, "Exclude and erase");
            segment.Dispose();
            Require(segment.Count == 0 && segment.Selected.IsEmpty, "Segment disposal");
            cases++;
            return mark;
        }

        var rightMark = Trial(right.At);
        Require(rightMark.Result == Disposition.Included && rightMark.Index is >= 10 and <= 15,
            "No wait, onset or reopening label");
        Require(Trial(other.At, Intent.Left).Result == Disposition.Included, "Left plus following");
        Require(Trial(blink.At, Intent.None).Result == Disposition.Included, "Natural includes blink");
        Require(Trial(i => right.Open, Intent.None).Result == Disposition.Included, "Natural without blink");
        Require(Trial(i => right.Open).Result == Disposition.Unclear, "Cue alone");
        Require(Trial(other.At).Result == Disposition.WrongSide, "Opposite side");
        Require(Trial(blink.At).Result != Disposition.Included, "Bilateral cue");
        Require(Trial(right.At, confirmed: false).Result == Disposition.Unconfirmed, "Unconfirmed");
        Require(Trial(right.At, told: false).Result == Disposition.Interrupted, "No cue shown");
        Require(Trial(right.At, intervene: (s, i) => { if (i == 8) s.Skip(); }).Result ==
            Disposition.Skipped, "Skip");
        Require(Trial(right.At, intervene: (s, i) => { if (i == 13) s.Interrupt(); }).Result ==
            Disposition.Interrupted, "Lost landmarks");
        Require(Trial(right.At, drop: 10).Result == Disposition.Interrupted, "Gap");
        Require(Trial(i => i < 8 ? right.Open : right.Target).Result == Disposition.Unrecovered, "No return");
        Require(Trial(i => i == 12 ? right.Target : right.Open).Result == Disposition.Unclear, "Isolated spike");
        Require(Trial(i => i is 7 or 8 or 13 or 14 ? right.Target : right.Open).Result ==
            Disposition.Multiple, "Two excursions");
        Require(Trial(i => i == 12 ? right.Moving : right.At(i)).Result ==
            Disposition.Multiple, "Partial return and second change");
        Require(Trial(i => i == 2 ? right.Target : right.At(i)).Result == Disposition.Unclear, "Bad reference");
        Require(Trial(i => i is >= 4 and <= 10 ? right.Target : right.Open).Result !=
            Disposition.Included, "Started before reaction");
        Require(Trial(right.At, intervene: (s, i) => {
            if (i == 9) s.Add(Example.Key(9), Example.Key(9).ArrivalUs + 100_000, right.Open);
        }).Result == Disposition.Interrupted, "Stale");
        Require(Trial(right.At, intervene: (s, i) => {
            if (i == 9) s.Add(Example.Key(9, 2), Example.Key(9).ArrivalUs, right.Open);
        }).Result == Disposition.Interrupted, "Wrong run");
        Require(Trial(right.At, intervene: (s, i) => {
            if (i == 13) Example.Push(s, 12, right.Target);
        }).Result == Disposition.Interrupted, "Repeated source");
        Require(Trial(i => i == 12 ? new float[2] : right.At(i)).Result == Disposition.Interrupted, "Bad patch");
        Console.WriteLine($"PASS {cases} event cases: accurate crop pairing, skips, ambiguity and interrupted runs");
    }
}
