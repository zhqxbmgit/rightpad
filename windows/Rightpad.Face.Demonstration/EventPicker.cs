using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

internal enum Issue
{
    None, Omitted, Interrupted, Still, Isolated, Together, Multiple, Opposite, Timing, Return
}

// The prompt supplies the search interval. Only a confirmed trial can turn a
// single supported source frame into a label. Its neighbour is evidence only.
internal readonly record struct Choice(Mark Mark, Issue Issue, int Neighbour = -1)
{
    internal static Choice Reject(Issue reason) => new(new(reason switch {
        Issue.Omitted => Disposition.Skipped, Issue.Interrupted => Disposition.Interrupted,
        Issue.Multiple => Disposition.Multiple, Issue.Opposite => Disposition.WrongSide,
        Issue.Timing or Issue.Return => Disposition.Unrecovered, _ => Disposition.Unclear }), reason);
}

internal static class EventPicker
{
    private readonly record struct Sample(Change Amount, Change Reach, double PatternDifference)
    {
        internal double Motion => Reach.Left+Reach.Right;
    }

    // Estimate the ordinary variation of each eye separately. A transient
    // blink during preparation need not set the noise level for the trial.
    private static double Floor(ReadOnlySpan<Sample> prep, bool left)
    {
        Span<double> amounts = stackalloc double[prep.Length];
        for (int i=0; i<prep.Length; i++)
            amounts[i] = left ? prep[i].Amount.Left : prep[i].Amount.Right;
        amounts.Sort();
        double median = amounts[amounts.Length/2];
        for (int i=0; i<amounts.Length; i++) amounts[i] = Math.Abs(amounts[i]-median);
        amounts.Sort();
        double limit = median + Math.Max(.04, 4 * amounts[amounts.Length/2]);
        amounts.Clear();
        return limit;
    }

    internal static Choice Locate(List<(Ticket Key, float[] Pair)> frames, bool[] gapBefore,
        int first, int back, Intent confirmed)
    {
        int n = frames.Count;
        if (first < 3 || back < first+3 || back > n-3) return Choice.Reject(Issue.Interrupted);
        using var images = new Appearance(n);
        var points = new Sample[n];
        try
        {
            images.Measure(frames,first);
            for (int i=0; i<n; i++)
            {
                var left = images.Read(i,0);
                var right = images.Read(i,1);
                points[i] = new(new(left.Amount,right.Amount),new(left.Reach,right.Reach),
                    Math.Abs(left.Pattern-right.Pattern));
            }
            var floor = new Change(Floor(points.AsSpan(0,first),true),Floor(points.AsSpan(0,first),false));
            bool Active(int i) => points[i].Amount.Left > floor.Left || points[i].Amount.Right > floor.Right;
            if (confirmed == Intent.None)
            {
                // A blink in a confirmed natural segment is a useful negative.
                // Never give the waiting or relaxation interval a cue label.
                int index = (first+back)/2;
                double best = 0;
                for (int i=first; i+1<back; i++)
                {
                    if (gapBefore[i+1] || !Active(i) || !Active(i+1)) continue;
                    double score = Math.Min(points[i].Motion, points[i+1].Motion);
                    if (score > best) { best = score; index = i; }
                }
                return new(new(Disposition.Included,index),Issue.None);
            }

            // Scan separate excursions, so an independent two-eye blink
            // cannot win by being the largest change or the last to return.
            Choice? single = null;
            Issue fallback = Issue.Still;
            Intent observed = Intent.None;
            for (int i=first; i<back;)
            {
                if (!Active(i)) { i++; continue; }
                int begin = i;
                double high = 0;
                while (i<back && Active(i))
                {
                    if (i > begin && !gapBefore[i])
                        high = Math.Max(high,Math.Min(points[i-1].Amount.Peak,points[i].Amount.Peak));
                    i++;
                }
                // A slowly settling crop can stay above the quiet floor
                // between two movements. Split on a local return, without
                // changing the sensitivity of any separate excursion.
                for (int k=begin; k<i;)
                {
                    if (points[k].Amount.Peak <= .28*high) { k++; continue; }
                    int start = k;
                    while (k<i && points[k].Amount.Peak > .28*high) k++;
                    var candidate = Examine(images,points,gapBefore,start,k-1,first,back,floor,out var direction);
                    if (candidate.Issue is Issue.Isolated or Issue.Together)
                    {
                        if (fallback != Issue.Together) fallback = candidate.Issue;
                        continue;
                    }
                    if (candidate.Issue == Issue.Multiple || single.HasValue) return Choice.Reject(Issue.Multiple);
                    single = candidate;
                    observed = direction;
                }
            }
            if (single == null && fallback == Issue.Still)
                for (int i=back; i<n-1; i++)
                    if (Active(i) && !gapBefore[i+1] && Active(i+1)) return Choice.Reject(Issue.Timing);
            if (single is not { } pick) return Choice.Reject(fallback);
            if (pick.Issue != Issue.None) return pick;
            // The intended side never participated in locating or ranking the
            // excursion. It is checked once, against the supported motion.
            return observed == confirmed ? pick : Choice.Reject(Issue.Opposite);
        }
        finally { Array.Clear(points); }
    }

    private static Choice Examine(Appearance images, Sample[] points, bool[] gapBefore,
        int begin, int end, int first, int back, Change floor, out Intent direction)
    {
        direction = Intent.None;
        int pair = -1;
        double best = 0;
        for (int i=begin; i<end; i++)
        {
            if (gapBefore[i+1]) continue;
            // Seek the most pronounced supported pose, not a fixed hold.
            double support = Math.Min(points[i].Motion,points[i+1].Motion);
            double variation = images.Between(i,i+1).Peak;
            double score = support / (1 + variation / Math.Max(points[i].Amount.Peak, points[i+1].Amount.Peak));
            if (score > best || score == best && pair >= 0 && Math.Abs(2*i+1-begin-end) < Math.Abs(2*pair+1-begin-end))
            {
                best = score;
                pair = i;
            }
        }
        if (pair < 0) return Choice.Reject(Issue.Isolated);
        int peak = points[pair].Motion >= points[pair+1].Motion ? pair : pair+1;
        int neighbour = 2*pair+1-peak;
        // Estimate direction from the connected core rather than vetoing
        // the label on a single frame. Similar simultaneous changes with a
        // similar end pose do not distinguish a blink from an intended act.
        double level = points[peak].Amount.Peak;
        int from = pair, to = pair+1;
        while (from>begin && !gapBefore[from] && images.Between(from-1,peak).Peak <= .30*level) from--;
        while (to<end && !gapBefore[to+1] && images.Between(to+1,peak).Peak <= .30*level) to++;
        double bias = 0, magnitude = 0, difference = 0;
        for (int i=from; i<=to; i++)
        {
            var point = points[i];
            if (point.Motion <= 0) return Choice.Reject(Issue.Isolated);
            double contrast = (point.Reach.Left-point.Reach.Right)/point.Motion;
            bias += contrast;
            magnitude += Math.Abs(contrast);
            difference += point.PatternDifference;
        }
        if (Math.Abs(bias) <= .5*magnitude) return Choice.Reject(Issue.Together);
        bias /= to-from+1;
        difference /= to-from+1;
        if (Math.Abs(bias) + difference < .12) return Choice.Reject(Issue.Together);
        direction = bias > 0 ? Intent.Left : Intent.Right;
        // The locator can still be settling well after the image has
        // returned. Require two real samples near rest relative to this
        // excursion, independently of any stronger blink elsewhere.
        bool Quiet(int i) => points[i].Amount.Peak <= .28*level ||
            points[i].Amount.Left <= floor.Left && points[i].Amount.Right <= floor.Right;
        // A hold may extend beyond the prompt. A new, stronger pose reached
        // only after it ends cannot promote the preceding transition.
        if (end == back-1)
            for (int i=back; i<points.Length && !Quiet(i); i++)
                if (points[i].Motion > points[peak].Motion && images.Between(i,peak).Peak > .30*level)
                    return Choice.Reject(Issue.Timing);
        bool returned = false;
        for (int i=pair+2; i<points.Length-1; i++)
            if (!gapBefore[i+1] && Quiet(i) && Quiet(i+1)) { returned = true; break; }
        if (begin == first) return Choice.Reject(Issue.Timing);
        if (!returned) return Choice.Reject(Issue.Return);

        // Distinguish a repeated visit to the pose from one rise and return.
        // Comparing images catches partial returns even when their distance
        // from the resting eye barely changes.
        bool reached = false, departed = false;
        for (int i=begin; i<=end; i++)
        {
            double distance = images.Between(i,peak).Peak;
            if (distance <= .30*level)
            {
                if (departed) return Choice.Reject(Issue.Multiple);
                reached = true;
            }
            if (reached && distance > .55*level) departed = true;
            if (i == end || gapBefore[i+1]) continue;
            double l = points[i].Reach.Left + points[i+1].Reach.Left;
            double r = points[i].Reach.Right + points[i+1].Reach.Right;
            if ((l-r)*bias<0 && Math.Abs(l-r) > .4*points[peak].Motion)
                return Choice.Reject(Issue.Multiple);
        }
        return new(new(Disposition.Included,peak),Issue.None,neighbour);
    }
}
