using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

// Known events in software-drawn sequences only. The oracle checks the
// original source number, not just whether the prompt got a green result.
internal static class PairingChecks
{
    private enum Pose { Rest, Light, Close, Follow, Almost, Partial, Blink, HalfBlink, Lead, Gaze }
    private readonly record struct Story(string Name, Func<int,Pose> PoseAt, bool Target = true,
        int First = 32, int Last = 40, bool Jitter = false);

    private static IEnumerable<Story> Stories()
    {
        static bool Core(int i) => i is >= 32 and <= 40;
        static Pose During(int i, Pose kind) => Core(i) ? kind : Pose.Rest;
        yield return new("light", i => During(i, Pose.Light));
        yield return new("follow", i => During(i, Pose.Follow));
        yield return new("quick", i => i is 34 or 35 ? Pose.Light : Pose.Rest, true, 34, 35);
        yield return new("gradual", i => i switch {
            26 or 27 or 45 or 46 => Pose.Light, 28 or 29 or 43 or 44 => Pose.Partial,
            30 or 31 or 41 or 42 => Pose.Almost, _ => During(i,Pose.Close) });
        yield return new("blink-in-prep", i => i is >= 13 and <= 15 ? Pose.Blink : During(i,Pose.Close));
        yield return new("blink-first", i => i is >= 24 and <= 27 ? Pose.Blink : During(i,Pose.Light));
        yield return new("blink-later", i => i is >= 52 and <= 55 ? Pose.Blink : During(i,Pose.Partial));
        yield return new("blink-in-relax", i => i is >= 70 and <= 74 ? Pose.Blink : During(i,Pose.Follow));
        yield return new("either-side", i => i is 23 or 24 or 54 or 55 ? Pose.Blink : During(i,Pose.Close));
        yield return new("shift", i => During(i,Pose.Partial), Jitter:true);
        yield return new("shift-blink", i => i is >= 51 and <= 53 ? Pose.Blink : During(i,Pose.Follow), Jitter:true);
        yield return new("one-spike", i => i == 45 ? Pose.Close : During(i,Pose.Light));
        yield return new("no-event", _ => Pose.Rest, false, Jitter:true);
        yield return new("both", i => During(i,Pose.Blink), false, Jitter:true);
        yield return new("both-partial", i => During(i,Pose.HalfBlink), false);
        yield return new("both-offset", i => i is 31 or 32 or 38 ? Pose.Lead :
            i is >= 33 and <= 37 ? Pose.Blink : Pose.Rest, false);
        yield return new("double", i => i is >= 49 and <= 54 ? Pose.Follow : During(i,Pose.Light), false);
        yield return new("blink-only", i => i is >= 24 and <= 27 or >= 52 and <= 55 ? Pose.Blink : Pose.Rest, false);
        yield return new("gaze", i => During(i,Pose.Gaze), false);
        yield return new("not-back", i => i >= 32 ? Pose.Light : Pose.Rest, false);
    }

    private static void Shift(float[] sample, float[] output, int index)
    {
        // Small crop wobble, not aligned with cue or label.
        for (int side = 0; side < 2; side++)
        {
            int dx = (index + side) % 3 - 1, dy = (index / 3 + side) % 3 - 1;
            int offset = side * EyeCrop.Size;
            for (int y = 0; y < EyeCrop.Height; y++)
            {
                int sy = Math.Clamp(y + dy, 0, EyeCrop.Height-1);
                for (int x = 0; x < EyeCrop.Width; x++)
                {
                    int sx = Math.Clamp(x + dx, 0, EyeCrop.Width-1);
                    output[offset+y*EyeCrop.Width+x] = sample[offset+sy*EyeCrop.Width+sx];
                }
            }
        }
    }

    // New, disjoint scenes. No repeated peak, regular sample count, or
    // fixed interval. One eye has persistently less contrast in its crop.
    private static void Tempo(Patterns shapes)
    {
        int accepted = 0, cases = 0, incorrect = 0;
        foreach (int seed in new[] { 13, 84, 319, 940 })
        foreach (var side in new[] { Intent.Right, Intent.Left, Intent.None })
        {
            var scene = Scene.Make(seed);
            Lids target = side switch
            {
                Intent.Left => new(.24,.57), Intent.Right => new(.57,.24), _ => Lids.Blink
            };
            var ramp = new[] {0, .23, .55, .81, 1.0}.Select(t=>shapes.Pair(scene,target.Approach(t))).ToArray();
            var output = new float[EyeCrop.Pair];
            foreach (int period in new[] { 17_000, 31_000, 52_000 })
            foreach (var asked in new[] { Intent.Left, Intent.Right })
            {
                using var trial = new Trial(asked,1_000_000);
                long now = 1_000_000;
                int center = 1_900_000 / period;
                for (int i=1; i<=4_500_000/period; i++)
                {
                    now += period + (i%5-2)*900;
                    if (i==950_000/period) trial.Cue(now);
                    if (i==3_250_000/period) trial.Relax(now);
                    var src = ramp[Math.Max(0,4-Math.Abs(i-center))];
                    float mix = (i*13 % 7)*.025f;
                    for (int p=0; p<output.Length; p++)
                    {
                        bool dim = (p<EyeCrop.Size) == scene.Mirror;
                        int next = p%EyeCrop.Width == EyeCrop.Width-1 ? p : p+1;
                        output[p] = (dim ? .74f : 1f) * (src[p] + (src[next]-src[p])*mix);
                    }
                    trial.Add(new(1,i,now-1000,2*i,i%3),now,output);
                }
                trial.End(now);
                Checks.Require(trial.Exclusion == null && trial.Count==4_500_000/period, "Tempo fixture invalid");
                var mark = trial.Confirm(true);
                cases++;
                if (mark.Result == Disposition.Included)
                {
                    if (asked != side || trial.Label?.Source.Capture != center) incorrect++;
                    else accepted++;
                }
                if (side==asked && mark.Index+1!=center || side!=asked && mark.Index>=0)
                    Console.WriteLine($"TEMPO seed={seed} act={side} ask={asked} step={period} offset={mark.Index+1-center} problem={trial.Problem}");
            }
            Array.Clear(output);
            foreach (var tile in ramp) Array.Clear(tile);
        }
        Console.WriteLine($"TEMPO cases={cases} exact={accepted} unexpected={incorrect}");
        Checks.Require(cases==72 && accepted==24 && incorrect==0, "Variable timing and contrast");
    }

    internal static void Run()
    {
        using var shapes = new Patterns();
        var stories = Stories().ToArray();
        int[] found = new int[stories.Length], wrong = new int[stories.Length];
        int events = 0, controls = 0;
        foreach (int seed in new[] { 17, 38, 91, 126, 303, 522 })
        foreach (var side in new[] { Intent.Left, Intent.Right })
        {
            var scene = Scene.Make(seed);
            Lids At(double primary, double follow) => side == Intent.Left
                ? new(primary,follow) : new(follow,primary);
            float[] Make(Pose pose) => pose == Pose.Gaze
                ? shapes.Pair(scene with { Gaze = scene.Gaze > 0 ? -.12 : .12 }, Lids.Open)
                : shapes.Pair(scene, pose switch {
                    Pose.Rest => Lids.Open, Pose.Light => At(.74,.91), Pose.Close => At(.02,.5),
                    Pose.Follow => At(.06,.20), Pose.Almost => At(.16,.53), Pose.Partial => At(.43,.71),
                    Pose.Blink => Lids.Blink, Pose.HalfBlink => new(.5,.5), Pose.Lead => At(.1,.75),
                    _ => throw new ArgumentOutOfRangeException(nameof(pose)) });
            var samples = Enum.GetValues<Pose>().Select(Make).ToArray();
            var moved = new float[EyeCrop.Pair];
            for (int s=0; s<stories.Length; s++)
            {
                var story = stories[s];
                foreach (var asked in story.Target ? new[] { side, side == Intent.Left ? Intent.Right : Intent.Left }
                                                    : new[] { side })
                {
                    bool accept = story.Target && side == asked;
                    if (accept) events++; else controls++;
                    using var clip = new Trial(asked, 1_000_000);
                    for (int i = 1; i <= 90; i++)
                    {
                        long now = 1_000_000 + i*50_000;
                        if (i == 20) clip.Cue(now);
                        if (i == 65) clip.Relax(now);
                        var sample = samples[(int)story.PoseAt(i)];
                        if (story.Jitter) Shift(sample, moved, i);
                        clip.Add(new(1,i,now-1,i,i%3), now, story.Jitter ? moved : sample);
                    }
                    clip.End(5_505_000);
                    Checks.Require(clip.Exclusion == null && clip.Count==90, "Story fixture invalid");
                    var decision = clip.Confirm(true);
                    if (accept && decision.Result != Disposition.Included)
                        Console.WriteLine($"MISS {story.Name} seed={seed} side={side} issue={clip.Problem}");
                    if (decision.Result == Disposition.Included)
                    {
                        var number = clip.SelectedTicket!.Value.Capture;
                        if (!accept || number < story.First || number > story.Last) wrong[s]++;
                        else found[s]++;
                    }
                }
            }
            Array.Clear(moved);
            foreach (var sample in samples) Array.Clear(sample);
        }
        for (int s=0; s<stories.Length; s++)
            Console.WriteLine($"STORY {stories[s].Name} matched={found[s]} expected={(stories[s].Target ? 12 : 0)} unexpected={wrong[s]}");
        Console.WriteLine($"STORIES events={events} matched={found.Sum()} controls={controls} unexpected={wrong.Sum()}");
        Checks.Require(found.Sum() == events && wrong.Sum() == 0, "Event selection or source frame");
        Tempo(shapes);
    }
}
