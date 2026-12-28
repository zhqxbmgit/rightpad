"""P8 re-ranking and sensitivity analysis on audited outputs. No P7 aggregation imports."""
import cmath
from statistics import mean, median, quantiles

from review import BASE, FIVE, FREEZE, HERE, Path, json, read, require, save, sha, sys, verify

M, B, C, A, Z = FIVE
FREQ = (5, 10, 20, 30)


def stats(seq):
    x = list(seq)
    return dict(n=len(x), minimum=min(x), median=median(x),
                p95=quantiles(x, n=20, method="inclusive")[-1], maximum=max(x))


def groups(out, table, columns):
    records = {}
    for row in read(out, table):
        key = tuple(row[j] for j in columns.split())
        group = records.setdefault(key, {})
        require(row["Id"] not in group, "duplicate pair")
        group[row["Id"]] = row
    return list(records.values())


def comparison(data, left, right, value):
    diff = [value(g[left])-value(g[right]) for g in data]
    return dict(**stats(diff), smaller=sum(d < -1e-8 for d in diff), larger=sum(d > 1e-8 for d in diff))


def split(data, key):
    return [[g for g in data if g[M][key] == val] for val in sorted({g[M][key] for g in data})]


def response(times, p):
    def summary(rows):
        metrics = {}
        for key in ("First", "Half", "Follow", "Turn", "OldWay", "Side"):
            value = lambda r: r[key]
            worst = max(median(g[p][key]-g[C][key] for g in s)
                        for field in ("angle", "speed") for s in split(rows, field))
            metrics[key] = dict(absolute=stats(g[p][key] for g in rows),
                                vsC=comparison(rows, p, C, value), worstGroup=worst,
                                vsMC=comparison(rows, p, A, value))
        metrics["backs"] = max(g[p]["Back"] for g in rows)
        metrics["slowerTurns"] = [[g[M][key] for key in ("speed", "angle", "phase")] + [g[p]["Turn"]-g[C]["Turn"]]
                                  for g in rows if g[p]["Turn"] > g[C]["Turn"]]
        metrics["finish"] = {k: tail_stats([g[p][k] for g in rows]) for k in ("hold", "brake", "lift")}
        return metrics
    return {b: summary([g for g in times if g[M]["burst"] == b and not g[C]["limited"] and g[M]["speed"] < 500])
            for b in ((0, 8, 16) if p in FIVE else (0,))}


def geometry(paths, p):
    clean = [g for g in paths if not g[M]["hz"]]
    main = [g for g in paths if g[M]["hz"] in FREQ and g[M]["rms"] >= 1]
    supplemental = [g for g in paths if g[M]["hz"] == 15 and g[M]["rms"] >= 1]
    require(len(main)==192 and len(supplemental)==48 and len(clean)==24, "pair selection")
    require(not any(g[C]["limited"] for g in main+clean), "capped route")
    rate = {k: max(abs(g[p][k]/g[C][k]-1) for g in clean) for k in ("rate","stepped")}
    require(max(rate.values()) <= .1, "speed mismatch")
    def measure(field):
        def reduce(group):
            return median(100*(1-g[p][field]/g[M][field]) for g in group)
        freq = {hz: reduce([g for g in main if g[M]["hz"] == hz]) for hz in FREQ}
        return dict(frequency=freq, extra15=reduce(supplemental), score=mean(freq.values()),
                    overall=reduce(main), low=reduce([g for g in main if g[M]["hz"]<=10]),
                    high=reduce([g for g in main if g[M]["hz"]>=20]),
                    weakest=min(reduce(part) for k in ("route","speed") for part in split(main,k)),
                    pairs={ref:comparison(main,p,ref,lambda r:r[field]) for ref in (A,B,C,"M-D")},
                    worseThanB=[[g[M][k] for k in ("speed","route","hz","amplitude")]
                                for g in main if g[p][field]-g[B][field]>1e-8])
    return dict(speed=rate, raw=measure("rms"), relativeToClean=measure("paired"))


def moves(rows, pens, p):
    def of(kind):
        return [g for g in rows if g[M]["type"] == kind]
    keep = {ms:min(g[p]["peak"]/g[M]["peak"] for g in of("short") if g[M]["setting"]==ms)
            for ms in (8,16,40,80)}
    ok = all(g[p]["returning"] and g[p]["second"] > 0 for k in ("right","fine","fold") for g in of(k))
    by_pen = {(g[M]["key"],g[M]["contact"]):g[p] for g in pens if p in g}
    ok &= all(g[p]["peak"]>0 for g in of("trim"))
    for key in ("1-06","2-06"):
        r = by_pen[key,1]
        ok &= r["px"]>r["dx"] and r["ny"]<0<r["dy"]
    ok &= by_pen["5-02",1]["tailY"]>0
    ok &= all(by_pen[k]["dx"]!=0 or by_pen[k]["dy"]!=0 for k in (("5-06",1),("5-08",1),("5-08",2)))
    return dict(retained=keep, necessary=ok, maxError=max(r["err"] for r in by_pen.values()),
                corner=stats(g[p]["closest"] for g in of("fold")))


def tail_stats(rows):
    return {k:dict(**stats(r[k] for r in rows), nonzero=sum(r[k]>0 for r in rows))
            for k in ("Distance","After16","After32","After48","After64","Last")}


def history(tasks, pens, p):
    def local(rounds):
        valid = [g for g in tasks if g[M]["key"][0] in rounds and g[p]["local"] is not None]
        columns = ("minus4","local","plus4")
        return {ref:dict(byOffset={k:comparison(valid,p,ref,lambda r:r[k]) for k in columns},
                         smallerAll=sum(all(g[p][k] < g[ref][k]-1e-8 for k in columns) for g in valid))
                for ref in (B,A,C)}
    def ink(strokes):
        return dict(lift=tail_stats([g[p]["lift"] for g in strokes]),
                    vsMC={k:comparison(strokes,p,A,lambda r:r["lift"][k])
                          for k in ("Distance","After16","After32","After48","Last")})
    quick = [g for g in pens if g[M]["wait"]<=16]
    return dict(dev=local("125"),held=local("346"),allPens=ink(pens),quick=ink(quick),
                quickHeld=ink([g for g in quick if g[M]["key"][0] in "346"]),
                changed=sum(any(g[p][k]!=g[M][k] for k in ("dx","dy")) for g in pens),
                changedExtrema=[[g[M]["key"],g[M]["contact"]] for g in pens
                                if any(g[p][k]!=g[M][k] for k in ("px","py","nx","ny"))])


def theoretical(p):
    # Small-signal steady state before final integer output. No C glide or caps.
    def transfer(f):
        s = complex(0, 2*cmath.pi*f/1000)
        if p==B:
            return sum(cmath.exp(-j*s) for j in range(25))/25
        if p==A:
            def integral(q):
                return (1-(1+60*q)*cmath.exp(-60*q))/(q*q)
            return integral(s+1/12)/integral(1/12)
        # Eliminate velocity from the one-ms semi-implicit update.
        a, b = 1/256, 1-2/16
        h=[a]
        for i in range(1,65):
            h.append((1-a+b)*h[-1]-(b*h[-2] if i>1 else 0))
        return sum(v*cmath.exp(-j*s) for j,v in enumerate(h))/sum(h)
    return {hz:100*(1-abs(transfer(hz))) for hz in FREQ}


def calculate(out):
    lock = json.loads(FREEZE.read_bytes())
    audit = json.loads((out/"audit.json").read_bytes())
    require(not audit["differences"] and audit["frozen"]==sha(FREEZE), "audit mismatch")
    for root, entries in [(out,audit["outputs"]),(HERE,audit["sources"])]:
        for name, h in entries.items():
            require(sha(root/name)==h, name)
    times = groups(out,"time8","burst speed angle phase")
    paths = groups(out,"spatial8","hz speed route amplitude")
    bends = groups(out,"turns8","type setting angle")
    tasks = groups(out,"history8","key")
    pens = groups(out,"pens8","key contact")
    require([len(t) for t in (times,paths,bends,tasks,pens)]==[384,384,112,60,99],"incomplete groups")
    require(all((g[M]["speed"]==500)==g[C]["limited"] for g in times),"timing limits")
    variants = [r for r in times[0] if r not in BASE]
    require(set(variants)==set(lock["OrderByFourFrequencyMean"]), "full field")
    measures = {}
    for p in BASE+variants:
        measures[p] = dict(timing=response(times,p), path=geometry(paths,p), moves=moves(bends,pens,p))
    def reason(p):
        v = measures[p]
        t = v["timing"][0]
        m = v["moves"]
        g = v["path"]["raw"]
        if t["backs"]>1e-8 or m["maxError"]>=1 or not m["necessary"]:
            yield "motion"
        if min(m["retained"][d] for d in (40,80)) < .5:
            yield "short"
        for key in ("Half","Follow","Turn"):
            d=t[key]["vsC"]
            if d["median"]>=-1 or d["p95"]>0 or t[key]["worstGroup"]>0:
                yield key
        if g["weakest"]<0 or any(g[k]<=measures[B]["path"]["raw"][k] for k in ("low","high")):
            yield "geometry"
    def follow(p):
        return measures[p]["timing"][0]["Follow"]["absolute"]["median"]
    def tie(p):
        return (measures[p]["timing"][0]["finish"]["hold"]["Distance"]["median"],
                measures[p]["moves"]["corner"]["median"])
    order = sorted(variants,key=lambda p:(-measures[p]["path"]["raw"]["score"],tie(p)))
    excluded = {p:why for p in order if (why:=list(reason(p)))}
    eligible = [p for p in order if p not in excluded]
    stable = eligible[0]
    quick = min((p for p in eligible if follow(stable)-follow(p)>=4),key=lambda p:(abs(follow(p)-30),tie(p)))
    require(order==lock["OrderByFourFrequencyMean"] and excluded=={"M-E":["Turn"]} and
            [stable,quick]==lock["Candidates"], "independent selection changed")
    details = {p:history(tasks,pens,p) for p in FIVE}
    require(all(details[p]["changed"]==0 for p in (quick,stable)), "endpoint risk")
    return dict(analysis=sha(Path(__file__)), audit=sha(out/"audit.json"), order=order,
                excluded=excluded, representatives=[stable,quick], measures=measures,
                archive=details, theory={p:theoretical(p) for p in (B,A,Z)})


if __name__ == "__main__":
    dest=Path(sys.argv[1])
    verify(dest.parents[1])
    data=calculate(dest)
    print(data["order"], data["excluded"], data["representatives"])
    save(dest/"decision.json",data)
