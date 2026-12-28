using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal sealed record Comparison(Observation Input, Status Original, ObservationResult Fixed,
    ObservationResult Adaptive)
{
    internal bool Ready(int method) => method==0 ? Original.Probe.Available : Row(method).Ready;
    internal Side Pulse(int method) => method==0 ? Original.Report : Row(method).Report;
    internal ObservationResult Row(int method) => method switch {
        1 => Fixed, 2 => Adaptive, _ => throw new ArgumentOutOfRangeException(nameof(method))
    };
    internal Sample F => Input.Frame;
}

internal static class ReferenceChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException("P2 assertion: "+message);
    }

    private static Comparison[] Compare(IEnumerable<Observation> stream)
    {
        var original=new Replay();
        var fixedStudy=new ReferenceStudy(false);
        var adaptive=new ReferenceStudy(true);
        return stream.Select(o => new Comparison(o,original.Step(o.Frame).V5,
            fixedStudy.Step(o),adaptive.Step(o))).ToArray();
    }

    private static void VerifyReplay(ReferenceCase[] cases, Dictionary<int,Comparison[]> all)
    {
        int cuts=0;
        foreach(var scene in cases.Reverse())
        {
            var data=scene.Input;
            var baseline=all[scene.Id];
            Check(baseline.SequenceEqual(Compare(data)),"reverse order");
            Check(baseline.Select(c=>c.Original).SequenceEqual(Replay.Run(data.Select(o=>o.Frame)).Select(t=>t.V5)),
                "pristine V5");
            var samples=Enumerable.Range(1,data.Length-1).Where(k=>k%353==0 ||
                baseline[k-1].Adaptive.Reason is "Prepared" or "Updated" ||
                baseline[k-1].Adaptive.Ready!=baseline[k].Adaptive.Ready ||
                baseline[k-1].Adaptive.Report!=Side.None);
            foreach(int k in samples)
            {
                Check(Compare(data.Take(k)).SequenceEqual(baseline.Take(k)),"prefix "+k);
                var changed=data.Take(k).Concat(data.Skip(k).Take(4).Select(o=>o with { Scene=o.Scene with { Track=0 } }));
                Check(Compare(changed).Take(k).SequenceEqual(baseline.Take(k)),"future "+k);
                cuts++;
            }
            double sl=0,sr=0,bl=0,br=0;
            foreach(var c in baseline)
            {
                var a=c.Adaptive;
                Check(c.Fixed.Reason!="Updated","fixed variation");
                foreach(var r in new[]{a,c.Fixed})
                {
                    Check(r.Ready==(r.After!=null) && (r.Ready || !r.Active && r.Report==Side.None),"off state");
                    Check(r.Before==r.After || !r.Ready || r.Reason is "Updated" or "Prepared" or "Resumed","hidden update");
                    Check(r.Reason is not ("Updated" or "Prepared" or "Resumed") || !r.Active && r.Report==Side.None,"action drift");
                }
                if(a.Reason!="Updated") continue;
                var old=a.Before!.Value;
                var now=a.After!.Value;
                Check(now.CloseTo(old,1,.25) && now.L<=old.L && now.R<=old.R &&
                    now.BandL>=old.BandL && now.BandR>=old.BandR,"step limit");
                sl+=old.L-now.L; sr+=old.R-now.R; bl+=now.BandL-old.BandL; br+=now.BandR-old.BandR;
            }
            Check(Math.Max(sl,sr)<=8 && Math.Max(bl,br)<=2,"session budget");
        }
        Console.WriteLine($"PASS replay invariance original V5, reversed sessions, {cuts} truncated and changed suffixes");
    }

    private static void CheckParts(Dictionary<string,Comparison[]> parts)
    {
        Comparison[] Part(string key) => parts[key];
        void Reports(string key, int method, params Side[] expected)
        {
            var got=Part(key).Select(t=>t.Pulse(method)).Where(s=>s!=Side.None).ToArray();
            Check(got.SequenceEqual(expected),$"{key} method {method} reports [{string.Join(",",got)}]");
        }
        void Recovery(string key,int method)
        {
            var part=Part(key);
            var resumed=part.FirstOrDefault(c=>c.Ready(method));
            Check(resumed!=null && Clock.Ms(resumed.F.At-part[0].F.At) is >=3000 and <=3200 &&
                part[^1].Ready(method),"continuous reprepare "+key+" "+method);
            Reports(key,method);
        }
        var interruptions=new (string Name,string Reason)[] {
            ("axis","Axis"),("scale","Scale"),("light","Light"),("position","Position"),
            ("dark","Exposure"),("glare","Exposure"),("uneven","Exposure"),("low-contrast","Detail"),
            ("blur","Detail"),("crop","Geometry"),("look-down","Gaze"),("lost","Lost"),
            ("skip","Sequence"),("gap","Gap"),("late","Late"),("no-band","Missing"),("no-score","Missing")
        };
        foreach(int m in new[]{1,2})
        {
            foreach(var (name,reason) in interruptions)
            {
                var part=Part(name);
                Check(part[3].Row(m).Active && part[4].Row(m).Reason==reason &&
                    part.Skip(4).All(c=>!c.Ready(m)),name+" cut "+m);
                Reports(name,m);
                Recovery("recover-"+name,m);
            }
            Check(Part("slow-shift").Any(c=>c.Row(m).Reason=="Axis") &&
                Part("slow-shift")[^1].Ready(m),"anchor detects accumulated movement");
            Check(Part("slight").All(c=>c.Ready(m) && c.F.Right.BandPct==20),"normalisation");
            Check(Part("switch")[4].Row(m).Reason=="NewTrack" &&
                Part("switch").Skip(4).All(c=>!c.Ready(m)),"target switch");
            Recovery("new-rest",m);
            Check(Part("new-rest")[^1].Row(m).After==new Rest(25,10,20,20),"fresh target");
            foreach(string key in new[]{"held-light","reported-hold"})
            {
                var part=Part(key);
                int cut=Array.FindIndex(part,c=>c.Row(m).Reason=="Light");
                Check(cut>0 && part.Take(cut).All(c=>c.Row(m).After==part[0].Row(m).Before) &&
                    part.Skip(cut).All(c=>!c.Ready(m)),"hold across light "+key);
            }
            Reports("held-light",m);
            Reports("reported-hold",m,Side.Right);
            Recovery("relax-light",m);
            Recovery("after-hold",m);
            Check(Part("subtle-light").All(c=>!c.Ready(m)) &&
                Part("subtle-light").Any(c=>c.Row(m).Reason=="SustainedNarrowing"),
                "correlated narrowing inside tolerance "+m);
            Recovery("after-subtle",m);
            Reports("again",m,Side.Right);
            Reports("after-moves",m,Side.Right);
            Check(Part("soft-held").All(c=>!c.Ready(m)) &&
                Part("soft-held")[^1].Row(m).Reason=="NotRelaxed","old guard veto only");
            Recovery("stable-after",m);
            foreach(string key in new[]{"closed-start","mismatch","noise","slope"})
                Check(Part(key).All(c=>!c.Ready(m)),"unstable start "+key);
            foreach(string key in new[]{"noise","slope"})
                Check(Part(key).Any(c=>c.Row(m).Reason=="Unstable"),"spread / half trend "+key);
            Check(Part("start-over")[^1].Ready(m),"rest after noise");
            foreach(string key in new[]{"gradual-close","recovery-motion","no-flow"})
                Check(Part(key).All(c=>c.Row(m).After==Part(key)[0].Row(m).Before),"freeze "+key);
            Reports("strong-only",m,Side.Right);
            Reports("long-interval",m,Side.Right);
            Reports("jitter-left",m,Side.Left);
            Reports("jitter-right",m,Side.Right);
            Reports("short",m);
            Check(Part("small-moves")[^1].Ready(m),"jitter preparation");
            // A stable but ambiguous cold start is deliberately admitted.
            // With no prior and no other evidence we cannot prove relaxation.
            Check(Part("cold-ambiguous")[^1].Ready(m),"cold ambiguity remains unresolved");
        }
        Console.WriteLine($"PASS continuity {interruptions.Length} breaks, track replacement, prolonged closures, cold-start ambiguity documented");
        Check(Part("fresh-quiet")[^1].Adaptive.After?.R==23,"resume updates");
        var end=Part("drift")[^1];
        Check(end.Original.Probe.BaseR==25 && end.Fixed.After?.R==25 && end.Adaptive.After?.R==17,
            $"matched drift {end.Original.Probe.BaseR} {end.Fixed.After?.R} {end.Adaptive.After?.R}");
        Check(Part("limit")[^1].Adaptive.After?.R==17 &&
            Part("band-budget")[^1].Adaptive.After?.BandR==22,"budget saturation");
        foreach(int m in new[]{0,1,2})
        {
            Reports("before-drift",m);
            Reports("sync",m);
            Reports("weaker",m);
            Reports("left-follow",m,Side.Left);
            Reports("right-follow",m,Side.Right);
            foreach(string key in new[]{"right-after","same-start","band-sensitive","band-impostor"})
                Reports(key,m,m==2 ? [Side.Right] : []);
        }
        foreach(var (key,twin,n) in new[]{("right-after","same-start",6),("band-sensitive","band-impostor",22)})
        {
            var a=Part(key);
            var b=Part(twin);
            for(int i=0;i<n;i++)
                Check(a[i].F.Left==b[i].F.Left && a[i].F.Right==b[i].F.Right &&
                    a[i].Input.Scene==b[i].Input.Scene && a[i].Adaptive==b[i].Adaptive,"indistinguishable "+key);
            Check(a[5].Adaptive.Report==Side.Right && Clock.Ms(a[5].F.At-a[0].F.At)==100,"shared report time");
        }
        Console.WriteLine("PASS adaptation per-step and total caps, 25 -> 17, shared onset and identical trajectory false reports retained");
    }

    private static void CheckMissing(Dictionary<string,Comparison[]> parts)
    {
        foreach(int m in new[]{1,2})
        {
            var strict=new ReferenceStudy(m==2,quickCheck:false);
            foreach(var c in parts["ready-idle"]) strict.Step(c.Input);
            var misses=parts["periodic-loss"];
            Check(misses.All(c=>!strict.Step(c.Input).Ready),"continuous unavailability with full resets");
            Check(parts["after-loss"].All(c=>!strict.Step(c.Input).Ready),"full resets miss next action");
            foreach(var group in misses.Chunk(50))
            {
                var first=group[0].Row(m);
                Check(first.Reason=="IsolatedBand" && first.Before!=null &&
                    group.Take(19).All(c=>!c.Ready(m)) && group[19].Row(m).Reason=="Resumed" &&
                    group.Skip(19).All(c=>c.Row(m).After==first.Before) &&
                    group.All(c=>c.Pulse(m)==Side.None),"isolated rest recheck");
            }
            Check(parts["after-loss"].Where(c=>c.Pulse(m)!=Side.None).Select(c=>c.Pulse(m))
                .SequenceEqual([Side.Right]),"new independent event");
            foreach(string key in new[]{"hold-on-return","two-missing","move-on-return","switch-on-return"})
            {
                var block=parts[key];
                Check(block[0].Row(m).Reason=="IsolatedBand" &&
                    block.All(c=>c.Pulse(m)==Side.None && c.Row(m).Reason!="Resumed") &&
                    block.Take(150).All(c=>!c.Ready(m)) &&
                    block[^1].Ready(m)==(key!="hold-on-return"),"abort quick path "+key);
            }
        }
        Console.WriteLine("PASS isolated idle band loss, 6 x 1s full reset 0 ms available, recheck 6 x 620 ms available, 4 aborts");
    }

    internal static void Run(string dir)
    {
        var cases=ReferenceFixtures.Make();
        Samples.Validate(cases.Select(s=>new Recording(s.Id,s.Input.Select(o=>o.Frame).ToArray())).ToArray());
        var all=cases.ToDictionary(s=>s.Id,s=>Compare(s.Input));
        VerifyReplay(cases,all);
        // Only now match fixed output to distinct, exhaustive annotation intervals.
        var labels=cases.SelectMany(s=>s.Labels).ToArray();
        var parts=labels.ToDictionary(l=>l.Name,l=>all[l.Session].Where(t=>t.F.Seq>=l.First && t.F.Seq<=l.Last).ToArray());
        foreach(var s in cases)
            Check(s.Labels.SelectMany(l=>parts[l.Name]).SequenceEqual(all[s.Id]),"complete disjoint accounting");
        CheckParts(parts);
        CheckMissing(parts);
        ReferenceReport.Write(dir,all,labels,parts);
        Console.WriteLine($"PASS {cases.Length} scenes, {cases.Sum(s=>s.Input.Length)} observations, {parts.Count} intervals");
        Console.WriteLine("PASS P2 constructed reference");
    }
}
