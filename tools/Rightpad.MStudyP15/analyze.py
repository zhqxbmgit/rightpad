"""P15 offline measurements. Retain P7 definitions for pairing, turns and necessary actions."""
import json
import sys
from collections import defaultdict
from hashlib import sha256
from math import ceil
from pathlib import Path
from statistics import median, mean

M, B, C = "M0", "Z-16", "C-Z1"
BASE = [M, B, C]
FREQ = (5, 10, 20, 30)


def check(ok, msg):
    if not ok:
        raise ValueError(msg)


def digest(path):
    return sha256(path.read_bytes()).hexdigest().upper()


def load(folder, stage):
    data = json.loads((folder / "p15.json").read_bytes())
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


TAIL = "Distance Net T90 Last MaxStep t16 t32 t48"
CLOCK = "First Ten Half Follow TurnFirst Turn Confirm OldWay Back cleanSide Side Wrong skewHalf firstIdeal halfIdeal turnIdeal"
BURSTS = (0, 8, 16)


def save(path, data):
    with path.open("x", encoding="utf8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2, allow_nan=False)
        f.write("\n")


def delta(gs, p, value):
    pairs = [(value(g[p])-value(g[C]), g[p]) for g in gs
             if value(g[p]) is not None and value(g[C]) is not None]
    if not pairs:
        return dict(n=0)
    result = stats(d for d, r in pairs)
    for key in ("speed", "angle"):
        if key in pairs[0][1]:
            result[key] = {v: median(d for d, r in pairs if r[key] == v)
                           for v in sorted({r[key] for d, r in pairs})}
    keys = "speed angle phase route mode hz amplitude type setting gap normal rest lift size key contact".split()
    worst = max(pairs, key=lambda x:x[0])[1]
    result["worst"] = {k:worst[k] for k in keys if k in worst and not isinstance(worst[k], dict)}
    return result


def pace(p, groups):
    regular = [g for g in groups if g[M]["speed"] != 500]
    main = [g for g in regular if not (g[p]["limited"] or g[C]["limited"])]
    check(main, "No uncapped main pair")
    full = main[0][p]["lift"] is not None
    names = CLOCK + (" errorHold errorBrake errorLift" if full else "")
    def cohort(gs):
        return fields([g[p] for g in gs], names)
    result = dict(main=cohort(main), capped=cohort([g for g in regular if g[p]["limited"] or g[C]["limited"]]),
                  stress=cohort([g for g in groups if g[M]["speed"] == 500]),
                  stressLimited=sum(g[p]["limited"] for g in groups if g[M]["speed"]==500),
                  bySpeed={s:cohort([g for g in main if g[M]["speed"]==s]) for s in (40,100,220)},
                  delta={k:delta(main,p,lambda r:r[k]) for k in CLOCK.split()},
                  limited={k:sum(g[p][k] for g in regular) for k in ("limited","limitBrake","limitSkew","limitLift")})
    for kind in (("hold","brake","lift") if full else ("hold","brake")):
        col = {"hold":"limited","brake":"limitBrake","lift":"limitLift"}[kind]
        ok = [g for g in regular if not (g[p][col] or g[C][col])]
        result[kind] = dict(**fields([g[p][kind] for g in ok],TAIL),
                            delta={k:delta(ok,p,lambda r:r[kind][k]) for k in TAIL.split()})
    return result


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


def geometry(p, groups, excluded):
    clean = [g[p] for g in groups if g[M]["mode"]=="clean"]
    norm = [g for g in groups if g[M]["mode"]=="normal"]
    main = [g for g in norm if g[M]["rms"]>=1 and g[M]["hz"] in FREQ]
    def rates(gs, key="rms"):
        return stats(100*(1-g[p][key]/g[M][key]) for g in gs if g[M][key]>=1)
    def group(col):
        return {k:rates([g for g in main if g[M][col]==k]) for k in sorted({g[M][col] for g in main})}
    def compare(gs):
        return dict(reduction=rates(gs), toC=delta(gs,p,lambda r:r["rms"]),
                    toZ=stats(g[p]["rms"]-g[B]["rms"] for g in gs),
                    absolute=fields([g[p] for g in gs],"rms paired p95 max bias exits back"))
    matched = []
    for g in main:
        diff = g[p]["rate"]/g[C]["rate"]-1
        why = (["speed"] if abs(diff)>.10 else []) + [
            v+"."+col for v in dict.fromkeys([p,C]) for col in ("limited","cleanLimited") if g[v][col]]
        if why:
            excluded.append(dict(**{k:g[p][k] for k in ("Id","speed","burst","route","amplitude","hz")},
                                 rateDiff=diff, reasons=why))
        else:
            matched.append(g)
    freq = {}
    for hz in (*FREQ,15):
        subset = [g for g in norm if g[M]["hz"]==hz]
        freq[hz] = dict(**compare([g for g in subset if g[M]["rms"]>=1]),
                        net=rates(subset,"paired"), matched=rates([g for g in matched if g[M]["hz"]==hz]))
        if hz == 15:
            del freq[hz]["matched"]
    worst = min(main, key=lambda g:1-g[p]["rms"]/g[M]["rms"])
    return dict(all=compare(main),matched=compare(matched),freq=freq,
                low=mean(freq[f]["reduction"]["mid"] for f in (5,10)),
                maxRateDiff=max(abs(g[p]["rate"]/g[C]["rate"]-1) for g in main),
                worst={k:worst[p][k] for k in ("route","speed","hz","amplitude","rms")},
                bySpeed=group("speed"),byRoute=group("route"),
                subCount=fields([g[p] for g in norm if g[M]["rms"]<1 and g[M]["hz"] in FREQ],"rms paired"),
                clean=fields(clean,"rms p95 max back"),
                straight=fields([r for r in clean if r["route"] in ("x","y","ne","se","oblique")],"back"),
                other={k:fields([g[p] for g in groups if g[M]["mode"]==k],"rms paired max")
                       for k in ("mixed","along","pulse")})


def extras(p, corners, corrections, clicks, interruptions):
    def correction(gs):
        items = [g[p] for g in gs]
        return dict(n=len(items),already=sum(r["already"] for r in items),
                    small=sum(r["shortfall"] is not None and r["shortfall"]<1 for r in items),
                    **fields(items,"before first reachMs shortfall overshoot oldWay final axisError crossError"),
                    delta={k:delta(gs,p,lambda r:r[k]) for k in ("first","oldWay","overshoot","axisError")})
    def click(gs):
        return dict(n=len(gs), changed=sum(not g[p]["same"] for g in gs),
                    moving=sum(g[p]["length"]>0 for g in gs), inside=sum(g[p]["inside"]>0 for g in gs),
                    after=sum(g[p]["after"]>0 for g in gs), **fields([g[p] for g in gs],"length error"),
                    delta=delta(gs,p,lambda r:r["length"]))
    return dict(corners=turns(p,corners),
                cut={k:delta([g for g in corners if g[M]["type"]==k],p,lambda r:r["closest"])
                     for k in ("fold","right","fine")},
                corrections={f"{axis}-{rest}-{finish}":correction([g for g in corrections if
                             (g[M]["normal"],g[M]["rest"],g[M]["lift"])==(axis=="normal",rest,finish=="up")])
                             for axis in ("reverse","normal") for rest in (0,300) for finish in ("up","hold")},
                clicks=click(clicks),gaps={gap:click([g for g in clicks if g[M]["gap"]==gap])
                                           for gap in (8,32,64,160)},
                interruptions=fields([g[p] for g in interruptions],"err Missed chains"))


def synthetic(folder, ids, complete):
    excluded = []
    def table(name, cols, paths, count):
        result = pairs(folder,name,cols,paths)
        check(len(result)==count, "Condition count " + name)
        return result
    times = table("timing","burst speed angle phase",ids,384)
    routes = table("corridors","burst speed route mode hz amplitude",ids,1368)
    corners = table("corners","type setting angle",complete,112)
    corrections = table("corrections","speed angle size normal rest lift",complete,768)
    clicks = table("clicks","speed angle gap",complete,96)
    gaps = table("interruptions","speed angle gap",complete,72)
    data = {}
    for burst in BURSTS:
        sub = [g for g in times if g[M]["burst"]==burst]
        ways = [g for g in routes if g[M]["burst"]==burst]
        data[burst] = {p:dict(timing=pace(p,sub),geometry=geometry(p,ways,excluded)) for p in ids}
    for p in complete:
        data[0][p].update(extras(p,corners,corrections,clicks,gaps))
    save(folder/"excluded.json",excluded)
    return data


def personal(folder, ids, count):
    tasks = pairs(folder,"tasks","key gain burst",ids)
    check(len(tasks)==3*count and len(list(rows(folder,"observed")))==count,"Task count")
    strokes = list(rows(folder,"strokes"))

    def summarize(p, burst):
        paired = [g for g in tasks if g[M]["burst"]==burst]
        local = [g for g in paired if g[p]["local"] is not None]
        def changes(ref, metric="local"):
            diffs = [g[p][metric]-g[ref][metric] for g in local]
            return dict(diff=stats(diffs),smaller=sum(d<0 for d in diffs),
                        worst=local[diffs.index(max(diffs))][M]["key"])
        sub = [r for r in strokes if r["Id"]==p and r["burst"]==burst]
        check(len(paired)==count and len(sub)==sum(g[p]["contacts"] for g in paired
              if g[p]["contacts"]==g[p]["chains"]), "Stroke accounting")
        original = {(r["key"],r["contact"]):r for r in strokes if r["Id"]==M and r["burst"]==burst}
        def changed(columns):
            return sum(any(r[k]!=original[r["key"],r["contact"]][k] for k in columns.split())
                       for r in sub if (r["key"],r["contact"]) in original)
        def lifts(items):
            moving = [r for r in items if r["lift"]["Distance"]>0]
            worst = max(moving,key=lambda r:r["lift"]["Distance"],default=None)
            return dict(n=len(items),moving=len(moving),clear=stats(r["untilClear"] for r in items),
                        all=fields([r["lift"] for r in items],TAIL),
                        active=fields([r["lift"] for r in moving],TAIL),
                        worst=None if not worst else [worst["key"],worst["contact"],worst["lift"]])
        return dict(local=stats(g[p]["local"] for g in local),windows=sum(g[p]["n"] for g in local),
                    align=paired[0][p]["align"],vsM=changes(M),vsZ=changes(B),vsC=changes(C),
                    shifts={k:{ref:changes(ref,k) for ref in BASE} for k in ("early","later")},
                    missing=[g[p]["key"] for g in paired if g[p]["local"] is None],
                    merged=[g[p]["key"] for g in paired if g[p]["chains"]!=g[p]["contacts"]],
                    changedEnd=changed("dx dy"),changedExtrema=changed("px py nx ny"),
                    taskLift=sum(g[p]["lastLift"]["Distance"]>0 for g in paired),
                    endpoints=fields(sub,"err maxStep"),
                    hold=fields([r["hold"] for r in sub],TAIL),lift=lifts(sub),
                    fast=lifts([r for r in sub if r["wait"]<=16]))
    return {burst:{p:summarize(p,burst) for p in ids} for burst in BURSTS}


def necessary(folder,p):
    data = [r for r in rows(folder,"strokes") if r["gain"]==15 and r["burst"]==0 and r["Id"]==p]
    fold = [r for r in data if r["key"] in ("1-06","2-06") and r["contact"]==1]
    fine = [r for r in data if r["key"]=="5-02"]
    short = [r for r in data if r["key"] in ("5-06","5-08")]
    return (len(fold)==2 and all(r["px"]>r["dx"] and r["ny"]<0<r["dy"] for r in fold)
            and len(fine)==1 and fine[0]["tailY"]>0
            and len(short)==3 and all(r["dx"] or r["dy"] for r in short))


def rank(main, folder, ids):
    def reasons(p):
        b = main[B]["geometry"]
        t = main[p]["timing"]
        c = main[p]["corners"]
        g = main[p]["geometry"]
        if t["main"]["Back"]["high"]>1e-8 or g["straight"]["back"]["high"]>1e-8:
            yield "backwards"
        if min(c["short"][d]["low"] for d in ("40","80"))<.5:
            yield "40/80"
        if c["trim"]["low"]<=0 or c["lost"]:
            yield "action"
        if not necessary(folder,p):
            yield "archive"
        for k in ("Half","Follow","Turn"):
            d = t["delta"][k]
            if d["mid"]>=-1 or d["p95"]>0 or max(*d["speed"].values(), *d["angle"].values())>0:
                yield k
        for hz in ("5","10"):
            if g["freq"][hz]["reduction"]["mid"] <= b["freq"][hz]["reduction"]["mid"]:
                yield hz+"Hz"
        for key in ("bySpeed","byRoute"):
            if any(v["mid"]<0 for v in g[key].values()):
                yield key
        if t["delta"]["OldWay"]["mid"]>=0:
            yield "old direction"
        if t["hold"]["delta"]["Distance"]["mid"]>=0:
            yield "stop"
    scores = {p:dict(low=main[p]["geometry"]["low"],stop=main[p]["timing"]["hold"]["t32"]["mid"],
                     fold=main[p]["corners"]["fold"]["closest"]["mid"], clicks=main[p]["clicks"]["moving"],
                     failed=list(reasons(p))) for p in ids if p not in BASE}
    order = sorted((p for p in scores if not scores[p]["failed"]),
                   key=lambda p:(-scores[p]["low"],scores[p]["stop"],scores[p]["fold"],p))
    selected = order[:1]
    if selected:
        top = scores[selected[0]]
        options = [p for p in order[1:] if scores[p]["stop"]<=.8*top["stop"]
                   and scores[p]["stop"]<top["stop"] and scores[p]["clicks"]<top["clicks"]]
        selected.extend(sorted(options,key=lambda p:scores[p]["stop"])[:1])
    return dict(scores=scores,order=order,selected=selected)


def main(root, task):
    folder = root/task/"evidence"
    stage = json.loads((folder/"p15.json").read_bytes())["stage"]
    data = load(folder, stage)
    check(data["gain"]==15 and data["sources"]["tools/Rightpad.MStudyP15/analyze.py"]==digest(Path(__file__)),
          "Analysis mismatch")
    ids = [v["Id"] for v in data["methods"]]
    complete = [v["Id"] for v in data["methods"] if v["Probe"] is None]
    if stage=="synthetic":
        result = synthetic(folder,ids,complete)
    else:
        check(stage in ("development","confirm") and ids==complete,"Unknown stage")
        result = personal(folder,ids,26 if stage=="development" else 34)
    save(folder/"summary.json",result)
    if stage=="development":
        synth = root/data["synthetic"]/"evidence"
        first = load(synth,"synthetic")
        check(first["evaluation"]==data["evaluation"], "Changed analysis")
        table = json.loads((synth/"summary.json").read_bytes())["0"]
        ranking = rank(table,folder,ids)
        save(folder/"ranking.json",ranking)
        print(json.dumps(ranking))
        save(folder/"freeze-proposal.json",dict(Evaluation=data["evaluation"],
             SyntheticTask=data["synthetic"],DevelopmentTask=task,Synthetic=digest(synth/"p15.json"),
             Development=digest(folder/"p15.json"),Ranking=digest(folder/"ranking.json"),
             Analysis=digest(Path(__file__)),Candidates=ranking["selected"],Gain=15,
             SyntheticSummary=digest(synth/"summary.json"),DevelopmentSummary=digest(folder/"summary.json"),
             Exclusions=digest(synth/"excluded.json"),Protocol=data["sources"]["docs/M_MODE_P15_PROTOCOL.md"],
             Parameters=data["methods"]))
    print("PASS",stage,task,len(ids),"paths")


if __name__ == "__main__":
    main(Path(sys.argv[1]),sys.argv[2])
