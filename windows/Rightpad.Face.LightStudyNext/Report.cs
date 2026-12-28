using static Rightpad.Face.LightStudyNext.Program;

namespace Rightpad.Face.LightStudyNext;

// A "four" is an endpoint, not four new independent trials. A good run requires
// BOTH measurements to be within 2 pp at EVERY point, including the first.
internal sealed class Report : IDisposable
{
    private const string Header = "group,scene,path,n,left,right,eyeValid,eyeMissing,eyeWrong,mae,maxError,pairs,missing,pairWrong," +
        "four,goodFour,possibleFour,spanMs,validMs,goodMs,longestMs,runs,breaks,windows,withWindow,extraBand,extraBandWin," +
        "extraC,lostC,extraCWrong,staticLinks,jumps,maxStep,maxRange,falseLead,firstCross,observed,delayMs," +
        "staticFour,goodBreaks,goodLongestMs,gainGoodC,lostGoodC,gainGoodBand,gainGoodBandWin,lostGoodBand," +
        "newWrongC,newWrongBand,newJumpC,newJumpBand,newFalseLeadC,newFalseLeadBand";
    private readonly StreamWriter cases, summary, frames;
    private readonly Dictionary<(string,Test), Stats> totals = new();

    internal Report(string label)
    {
        cases = Csv(label + "-cases", Header);
        summary = Csv(label + "-summary", Header);
        frames = Csv(label + "-frames", "group,scene,index,seq,captureUs,receiptUs,truthL,truthR,originalWindow," +
            string.Join(",", All.Select(t => $"{t}L,{t}R")));
    }

    public void Record(string group, string name, bool still, Sample[] samples)
    {
        foreach (var s in samples)
        {
            frames.Write($"{group},{name},{s.Index},{s.Seq},{s.Capture},{s.Receipt},{F(s.Truth.L)},{F(s.Truth.R)},{(s.OriginalWindow ? 1 : 0)}");
            foreach (var v in s.Values) frames.Write($",{F(v.L)},{F(v.R)}");
            frames.WriteLine();
        }
        foreach (var test in All)
        {
            var scene = new Stats();
            scene.Add(test, still, samples);
            scene.Print(cases, group, name, test, true);
            if (!totals.TryGetValue((group,test), out var sum)) totals[(group,test)] = sum = new();
            sum.Add(test, still, samples);
        }
    }

    public void Dispose()
    {
        foreach (var (key, value) in totals) value.Print(summary, key.Item1, "ALL", key.Item2, false);
        summary.Dispose();
        cases.Dispose();
        frames.Dispose();
    }

    private sealed class Stats
    {
        private int n, left, right, errors, measured, pairs, wrong, four, goodFour, possibleFour, runs, breaks,
            windows, withWindow, extraBand, extraBandWin, extraC, lostC, extraCWrong, links, jumps, falseLead;
        private long span, validTime, goodTime, longest;
        private int staticFour, goodBreaks, gainGoodC, lostGoodC, gainGoodBand, gainGoodBandWin, lostGoodBand,
            newWrongC, newWrongBand, newJumpC, newJumpBand, newFalseLeadC, newFalseLeadBand;
        private long goodLongest;
        private double sum, maxError, maxStep, maxRange;
        private int cross = -1, observed = -1;
        private double? lag;

        private static bool Wrong(Sample s, Test t, int side) => s.Get(t).At(side) is {} v &&
            (s.Truth.At(side) is not {} truth || Math.Abs(v - truth) > 2);

        private static bool GoodFour(Sample[] a, int i, Test t)
        {
            for (int j = i-3; j <= i; j++)
                if (!a[j].Get(t).Both || Wrong(a[j],t,0) || Wrong(a[j],t,1)) return false;
            return true;
        }

        private static bool Jumps(Sample[] a, int i, Test t, int side) =>
            a[i-1].Get(t).At(side) is {} prev && a[i].Get(t).At(side) is {} now && Math.Abs(prev-now) > 1;

        private static bool Lead(Sample[] a, int i, Test t)
        {
            for (int j = i-3; j <= i; j++) if (!a[j].Get(t).Both) return false;
            var p = a[i-3].Get(t);
            var q = a[i].Get(t);
            return Math.Abs(((p.L-q.L)-(p.R-q.R))!.Value) > 1;
        }

        internal void Add(Test t, bool still, Sample[] a)
        {
            int run = 0, good = 0, possible = 0;
            long segmentStart = 0, goodStart = 0;
            double[] low = new double[2], high = new double[2];
            span += a[^1].Capture - a[0].Capture;
            for (int i = 0; i < a.Length; i++)
            {
                var s = a[i];
                Pair value = s.Get(t);
                bool adjacent = i > 0 && s.Follows(a[i-1]);
                bool bad = false;
                n++;
                if (value.L != null) left++;
                if (value.R != null) right++;
                for (int side = 0; side < 2; side++)
                {
                    if (value.At(side) is not {} v) continue;
                    Check(v is > 0 and <= 40, "invalid value");
                    if (s.Truth.At(side) is {} truth)
                    {
                        double err = Math.Abs(v - truth);
                        measured++;
                        sum += err;
                        maxError = Math.Max(err, maxError);
                        if (err > 2) { errors++; bad = true; }
                    }
                    else { errors++; bad = true; }
                    if (Wrong(s,t,side))
                    {
                        if (!Wrong(s,Test.C,side)) newWrongC++;
                        if (!Wrong(s,Test.Band,side)) newWrongBand++;
                    }
                    if (!still || !s.Truth.Both) continue;
                    if (adjacent && a[i-1].Get(t).At(side) is {} old)
                    {
                        links++;
                        double delta = Math.Abs(v - old);
                        if (delta > 1)
                        {
                            jumps++;
                            if (!Jumps(a,i,Test.C,side)) newJumpC++;
                            if (!Jumps(a,i,Test.Band,side)) newJumpBand++;
                        }
                        maxStep = Math.Max(maxStep, delta);
                        low[side] = Math.Min(v, low[side]);
                        high[side] = Math.Max(v, high[side]);
                        maxRange = Math.Max(maxRange, high[side] - low[side]);
                    }
                    else low[side] = high[side] = v;
                }
                bool ok = value.Both && !bad;
                if (run > 0 && (!value.Both || !adjacent)) breaks++;
                if (good > 0 && (!ok || !adjacent)) goodBreaks++;
                if (!adjacent) run = good = possible = 0;
                if (++possible >= 4)
                {
                    possibleFour++;
                    bool ready = ok && good >= 3;
                    bool c = GoodFour(a,i,Test.C), band = GoodFour(a,i,Test.Band);
                    if (ready && !c) gainGoodC++;
                    if (!ready && c) lostGoodC++;
                    if (ready && !band)
                    {
                        gainGoodBand++;
                        if (s.OriginalWindow) gainGoodBandWin++;
                    }
                    if (!ready && band) lostGoodBand++;
                }
                if (s.OriginalWindow) windows++;
                if (s.Get(Test.C).Both && !value.Both) lostC++;
                if (!value.Both) { run = good = 0; continue; }

                if (!s.Get(Test.Band).Both)
                {
                    extraBand++;
                    if (s.OriginalWindow) extraBandWin++;
                }
                if (!s.Get(Test.C).Both)
                {
                    extraC++;
                    if (bad) extraCWrong++;
                }
                pairs++;
                if (s.OriginalWindow) withWindow++;
                if (bad) wrong++;
                if (++run == 1) { runs++; segmentStart = s.Capture; }
                else validTime += s.Capture - a[i-1].Capture;
                longest = Math.Max(longest, s.Capture - segmentStart);
                good = ok ? good + 1 : 0;
                if (good == 1) goodStart = s.Capture;
                if (good > 1)
                {
                    goodTime += s.Capture - a[i-1].Capture;
                    goodLongest = Math.Max(goodLongest, s.Capture - goodStart);
                }
                if (good >= 4) goodFour++;
                if (run >= 4)
                {
                    four++;
                    if (still && s.Truth.Both)
                    {
                        staticFour++;
                        if (Lead(a,i,t))
                        {
                            falseLead++;
                            if (!Lead(a,i,Test.C)) newFalseLeadC++;
                            if (!Lead(a,i,Test.Band)) newFalseLeadBand++;
                        }
                    }
                }
            }
            // First side reaching the target. Select solely from geometry,
            // then use the same side for all measurements. No gap bridging.
            if (!a[0].Truth.Both || still) return;
            for (int i = 1; i < a.Length; i++)
            {
                double l = (a[0].Truth.L - a[i].Truth.L)!.Value;
                double r = (a[0].Truth.R - a[i].Truth.R)!.Value;
                if (Math.Max(l,r) < 4) continue;
                cross = i;
                int side = l >= r ? 0 : 1;
                for (int j = 1; j < a.Length && a[j].Follows(a[j-1]) &&
                    a[j-1].Get(t).Both && a[j].Get(t).Both; j++)
                {
                    if (a[0].Get(t).At(side) - a[j].Get(t).At(side) < 4) continue;
                    observed = j;
                    lag = (a[j].Capture - a[i].Capture) / 1000d;
                    break;
                }
                break;
            }
        }

        internal void Print(StreamWriter output, string group, string name, Test t, bool single)
        {
            output.WriteLine($"{group},{name},{t},{n},{left},{right},{left+right},{2*n-left-right},{errors}," +
                $"{F(measured == 0 ? null : sum/measured)},{F(measured == 0 ? null : maxError)}," +
                $"{pairs},{n-pairs},{wrong},{four},{goodFour},{possibleFour},{F(span/1000d)},{F(validTime/1000d)}," +
                $"{F(goodTime/1000d)},{F(longest/1000d)},{runs},{breaks},{windows},{withWindow},{extraBand},{extraBandWin}," +
                $"{extraC},{lostC},{extraCWrong},{links},{jumps},{F(links > 0 ? maxStep : null)},{F(links > 0 ? maxRange : null)}," +
                $"{falseLead},{F(single && cross >= 0 ? cross : null)},{F(single && observed >= 0 ? observed : null)},{F(single ? lag : null)}," +
                $"{staticFour},{goodBreaks},{F(goodLongest/1000d)},{gainGoodC},{lostGoodC},{gainGoodBand},{gainGoodBandWin},{lostGoodBand}," +
                $"{newWrongC},{newWrongBand},{newJumpC},{newJumpBand},{newFalseLeadC},{newFalseLeadBand}");
        }
    }
}
