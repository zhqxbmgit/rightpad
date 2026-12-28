"""P7, stdlib only. Arguments: synthetic and development evidence dirs, optional confirm evidence.
Create ranking.json only in development; a confirmation writes only to the confirmation task.
"""
import json
import sys
from collections import defaultdict
from hashlib import sha256
from math import ceil
from pathlib import Path
from statistics import median, mean

M, B, C = "M0", "M5-L24", "C-Z1"
BASE = [M, B, C]
FREQ = (5, 10, 20, 30)


def check(ok, msg):
    if not ok:
        raise ValueError(msg)


def digest(path):
    return sha256(path.read_bytes()).hexdigest().upper()


def load(folder, stage):
    data = json.loads((folder / "p7.json").read_bytes())
    check(data["stage"] == stage, stage)
    for name, sha in data["files"].items():
        check(digest(folder / name) == sha, "Modified " + name)
    return data


def rows(folder, name):
    with (folder / (name + ".jsonl")).open(encoding="utf8") as f:
        yield from map(json.loads, f)


def pairs(folder, name, fields, ids):
    groups = defaultdict(dict)
    for row in rows(folder, name):
        key = tuple(row[k] for k in fields.split())
        check(row["Id"] not in groups[key], "Duplicate " + name)
        groups[key][row["Id"]] = row
    check(groups and all(set(g) == set(ids) for g in groups.values()), "Unpaired " + name)
    return list(groups.values())


def stats(it):
    a = sorted(it)
    if not a:
        return {"n": 0}
    i = (len(a)-1)*.95
    return dict(n=len(a), low=a[0], mid=median(a), p95=a[int(i)]+(a[ceil(i)]-a[int(i)])*(i-int(i)), high=a[-1])


def fields(data, names):
    return {k: stats(r[k] for r in data if r[k] is not None) for k in names.split()}


def pace(p, groups):
    ok = [g for g in groups if g[C]["speed"] < 500 and not g[C]["limited"]]
    aligned = [g[p] for g in ok]
    trips = {}
    for k in ("Half", "Follow", "Turn"):
        diff = [(g[p][k]-g[C][k], g[M]["speed"], g[M]["angle"]) for g in ok]
        def worst_group(index):
            return max(median(d[0] for d in diff if d[index] == v) for v in set(d[index] for d in diff))
        trips[k] = dict(**stats(d[0] for d in diff), worstSpeed=worst_group(1), worstAngle=worst_group(2))
    def summary(items):
        return fields(items, "First Ten Half Follow TurnFirst Turn Confirm OldWay Back cleanSide Side Wrong skewHalf errorLift errorHold errorBrake")
    def tails(items):
        return {k: fields([r[k] for r in items], "Distance Net T90 Last MaxStep") for k in ("hold","brake","lift")}
    return dict(main=summary(aligned), delta=trips, tails=tails(aligned),
                bySpeed={s:summary([r for r in aligned if r["speed"] == s]) for s in (40,100,220)},
                stress=summary([g[p] for g in groups if g[M]["speed"] == 500]),
                capped=summary([g[p] for g in groups if g[M]["speed"] < 500 and g[C]["limited"]]),
                skewLimited=sum(g[C]["limitSkew"] for g in ok),
                cleanSkew=summary([g[p] for g in ok if not g[C]["limitSkew"]]),
                noLift=sum(r["lift"]["Distance"] == 0 for r in aligned))


def turns(p, groups):
    def of(kind):
        return [g for g in groups if g[M]["type"] == kind]
    return dict(short={d: stats(g[p]["peak"]/g[M]["peak"] for g in of("short")
                                if g[M]["setting"] == d) for d in (8,16,40,80)},
                trim=stats(g[p]["peak"] for g in of("trim")),
                **{k:fields([g[p] for g in of(k)], "closest second earlyFine error")
                   for k in ("fold","right","fine")},
                lost=sum(not g[p]["returning"] or g[p]["second"] <= 0
                         for k in ("fold","right","fine") for g in of(k)))


def corridors(p, groups):
    norm = [g for g in groups if g[M]["mode"] == "normal"]
    main = [g for g in norm if g[M]["hz"] in FREQ and g[M]["rms"] >= 1]
    clean = [g[p] for g in groups if g[M]["mode"] == "clean"]
    def improvement(g):
        return 100*(1-g[p]["rms"]/g[M]["rms"])
    def rates(gs):
        return stats(improvement(g) for g in gs)
    same = [g for g in main if abs(g[p]["rate"]/g[C]["rate"]-1) <= .10]
    matched = [g for g in same if not (g[C]["limited"] or g[C]["cleanLimited"])]
    def compare(gs):
        return dict(reduction=rates(gs), toC=stats(g[p]["rms"]-g[C]["rms"] for g in gs),
                    toB=stats(g[p]["rms"]-g[B]["rms"] for g in gs),
                    abs=fields([g[p] for g in gs],"rms paired p95 max bias back"))
    def by(key):
        return {k:rates([g for g in main if g[M][key]==k]) for k in sorted(set(g[M][key] for g in main))}
    worst=min(main,key=improvement)
    freq={hz:compare([g for g in norm if g[M]["hz"]==hz and g[M]["rms"]>=1]) for hz in (*FREQ,15)}
    return dict(all=compare(main), matched=compare(matched), speedExcluded=len(main)-len(same),
                matchedCapped=compare([g for g in same if g[C]["limited"] or g[C]["cleanLimited"]]),
                rateDifference=stats(abs(g[p]["rate"]/g[C]["rate"]-1) for g in main),
                score=mean(freq[f]["reduction"]["mid"] for f in FREQ), freq=freq,
                low=rates([g for g in main if g[M]["hz"]<=10]), high=rates([g for g in main if g[M]["hz"]>=20]),
                worst={k:worst[p][k] for k in ("route","speed","hz","amplitude","rms")},
                bySpeed=by("speed"), byRoute=by("route"),
                subCount=fields([g[p] for g in norm if g[M]["rms"]<1],"rms paired"),
                clean=fields(clean,"rms p95 max back"),
                straight=fields([r for r in clean if r["route"] in ("x","y","ne","se","oblique")],"back"),
                other={k:fields([g[p] for g in groups if g[M]["mode"]==k],"rms paired max")
                       for k in ("mixed","along","pulse")})


def personal(folder, ids, count):
    tasks = pairs(folder,"tasks","key gain burst",ids)
    check(len(tasks)==4*count and len(list(rows(folder,"observed")))==count,"Task count")
    strokes = list(rows(folder,"strokes"))
    def summarize(p,gain,burst):
        paired = [g for g in tasks if g[M]["gain"]==gain and g[M]["burst"]==burst]
        local = [g for g in paired if g[p]["local"] is not None]
        def changes(ref):
            diffs = [g[p]["local"]-g[ref]["local"] for g in local]
            return dict(diff=stats(diffs),smaller=sum(d<0 for d in diffs),
                        worst=local[diffs.index(max(diffs))][M]["key"])
        sub = [r for r in strokes if r["Id"]==p and r["gain"]==gain and r["burst"]==burst]
        original = {(r["key"],r["contact"]):r for r in strokes
                    if r["Id"]==M and r["gain"]==gain and r["burst"]==burst}
        def changed(columns):
            return sum(any(r[k]!=original[r["key"],r["contact"]][k] for k in columns.split())
                       for r in sub if (r["key"],r["contact"]) in original)
        moving = [r for r in sub if r["lift"]["Distance"]>0]
        worst = max(moving,key=lambda r:r["lift"]["Distance"],default=None)
        return dict(local=stats(g[p]["local"] for g in local),windows=sum(g[p]["n"] for g in local),
                    align=paired[0][p]["align"],vsM=changes(M),vsB=changes(B),vsC=changes(C),
                    merged=sum(g[p]["chains"]!=g[p]["contacts"] for g in paired),
                    changedEnd=changed("dx dy"),changedExtrema=changed("px py nx ny"),
                    taskLift=sum(g[p]["lastLift"]["Distance"]>0 for g in paired),
                    endpoints=fields(sub,"err maxStep"), moving=len(moving),
                    hold=fields([r["hold"] for r in sub],"Distance T90 Last"),
                    lift=fields([r["lift"] for r in moving],"Distance T90 Last"),
                    worstLift=None if not worst else [worst["key"],worst["contact"],worst["lift"]])
    return {f"{gain}-{burst}":{p:summarize(p,gain,burst) for p in ids}
            for gain,burst in ((15,0),(15,8),(15,16),(18,0))}


def necessary(folder,p):
    data = [r for r in rows(folder,"strokes") if r["gain"]==15 and r["burst"]==0 and r["Id"]==p]
    fold = [r for r in data if r["key"] in ("1-06","2-06") and r["contact"]==1]
    fine = [r for r in data if r["key"]=="5-02"]
    short = [r for r in data if r["key"] in ("5-06","5-08")]
    return (len(fold)==2 and all(r["px"]>r["dx"] and r["ny"]<0<r["dy"] for r in fold)
            and len(fine)==1 and fine[0]["tailY"]>0
            and len(short)==3 and all(r["dx"] or r["dy"] for r in short))


def rank(data,folder):
    main = data["15-0"]
    def reasons(p):
        b = main[B]["geometry"]
        t = main[p]["timing"]
        c = main[p]["corners"]
        g = main[p]["geometry"]
        if t["main"]["Back"]["high"]>1e-8 or g["straight"]["back"]["high"]>1e-8:
            yield "backwards"
        if min(c["short"][d]["low"] for d in (40,80))<.5:
            yield "40/80"
        if c["trim"]["low"]<=0 or c["lost"] or not necessary(folder,p):
            yield "action"
        for k,d in t["delta"].items():
            if d["mid"]>=-1 or d["p95"]>0 or max(d["worstAngle"],d["worstSpeed"])>0:
                yield k
        if any(g[k]["mid"]<=b[k]["mid"] for k in ("low","high")):
            yield "band"
        if any(x["mid"]<0 for k in ("bySpeed","byRoute") for x in g[k].values()):
            yield "regression"
    def travel(p):
        return main[p]["timing"]["tails"]["hold"]["Distance"]["mid"]
    def follow(p):
        return main[p]["timing"]["main"]["Follow"]["mid"]
    def corner(p):
        return main[p]["corners"]["fold"]["closest"]["mid"]
    order=sorted((p for p in main if p not in BASE),
                 key=lambda p:(-main[p]["geometry"]["score"],travel(p),corner(p)))
    rejected={p:list(reasons(p)) for p in order}
    eligible=[p for p in order if not rejected[p]]
    selected=eligible[:1]
    if selected:
        faster=[p for p in eligible if follow(selected[0])-follow(p)>=4]
        if faster:
            selected.append(min(faster,key=lambda p:(abs(follow(p)-30),travel(p),corner(p))))
    return dict(order=order,rejected=rejected,selected=selected)


def analyze(s,d,ids):
    t=pairs(s,"timing","gain burst speed angle phase",ids)
    h=pairs(s,"corners","gain type setting angle",ids)
    r=pairs(s,"corridors","gain burst speed route mode hz amplitude",ids)
    check((len(t),len(h),len(r))==(512,224,1824),"Incomplete matrix")
    result={}
    for gain,burst in ((15,0),(15,8),(15,16),(18,0)):
        def group(items):
            return [g for g in items if g[M]["gain"]==gain and g[M].get("burst",0)==burst]
        timing,geometry,corners=group(t),group(r),group(h)
        result[f"{gain}-{burst}"]={p:dict(timing=pace(p,timing),geometry=corridors(p,geometry),
                                      corners=turns(p,corners) if corners else None) for p in ids}
    return dict(**rank(result,d),matrix=result,development=personal(d,ids,26))


def main():
    if len(sys.argv) not in (3,4):
        raise SystemExit("report.py <synthetic evidence> <development evidence> [<confirmation evidence>]")
    s,d,*extra=map(Path,sys.argv[1:])
    syn,dev=load(s,"synthetic"),load(d,"development")
    check(syn["evaluation"]==dev["evaluation"] and syn["cShiftMs"]==dev["cShiftMs"]
          and syn["methods"]==dev["methods"],"Method changed")
    ids=[v["Id"] for v in syn["methods"]]
    summary=analyze(s,d,ids)
    summary.update(evaluation=syn["evaluation"],Analysis=digest(Path(__file__)),
                   Synthetic=digest(s/"p7.json"),Development=digest(d/"p7.json"),CShiftMs=syn["cShiftMs"])
    ranking=d/"ranking.json"
    encoded=json.dumps(summary,sort_keys=True,ensure_ascii=True,allow_nan=False,indent=2).encode()
    if ranking.exists():
        check(ranking.read_bytes()==encoded,"Analysis does not reproduce")
    else:
        check(not extra,"No frozen report")
        with ranking.open("xb") as f:
            f.write(encoded)
    print("order",summary["order"],"exclusions",summary["rejected"],"selected",summary["selected"])
    print("ranking",digest(ranking))
    if extra:
        folder=extra[0]
        con=load(folder,"confirm")
        lock=con["frozen"]
        verify=[v["Id"] for v in con["methods"]]
        check(con["evaluation"]==syn["evaluation"] and lock["Candidates"]==summary["selected"]
              and set(verify)==set(BASE+summary["selected"]) and lock["Ranking"]==digest(ranking)
              and lock["Analysis"]==summary["Analysis"],"Lock mismatch")
        result=personal(folder,verify,34)
        data=json.dumps(result,indent=2,allow_nan=False,sort_keys=True).encode()
        out=folder/"confirmation.json"
        if out.exists():
            check(out.read_bytes()==data,"Confirmation does not reproduce")
        else:
            with out.open("xb") as f:
                f.write(data)
        print("confirm",digest(out))


if __name__=="__main__":
    main()
