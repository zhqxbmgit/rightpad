"""Fixed A-P4 screens. Every group uses the difference of paired measurements."""
from collections import Counter, defaultdict
from pathlib import Path
from statistics import median
import gzip
import json
import math
import sys

from preflight6 import digest, require, write

EPS = 1e-7


def qtile(values, fraction):
    b=sorted(values)
    if not b:
        return None
    x=(len(b)-1)*fraction
    return b[int(x)]+(b[math.ceil(x)]-b[int(x)])*(x-int(x))


def field(r, name):
    for k in name.split("."):
        r=r[k]
    return r


def splits(rows, func):
    groups=defaultdict(list)
    for x in rows:
        groups[func(x)].append(x)
    return groups


def heading(x):
    return "axial" if x["q"]["axis"]%2==0 else "diagonal"


def compare(g, path, metric):
    a,b=[],[]
    changes=[]
    for x in g:
        r=x["r"]
        c=field(r["C"]["score"],metric)
        v=field(r[path]["score"],metric)
        if c is not None:
            a.append(c)
        if v is not None:
            b.append(v)
        if c is not None and v is not None:
            changes.append((v-c,x["key"]))
    def dist(vals):
        return [min(vals),median(vals),qtile(vals,.95),max(vals)] if vals else None
    delta=[v for v,k in changes]
    return dict(C=dist(a),study=dist(b),delta=dist(delta),
                missing=[len(g)-len(a),len(g)-len(b),len(g)-len(delta)],
                extrema=[min(changes)[1],max(changes)[1]] if delta else None,
                signs=[sum(d< -EPS for d in delta),sum(abs(d)<=EPS for d in delta),sum(d>EPS for d in delta)])


def summarize(file, label, g, name, metrics, stratify=True):
    def limits(x):
        return "".join(str(int(x["r"][w]["cap"])) for w in ("C",name))
    def one(level, group):
        row=dict(group=label,scope=level,path=name,n=len(group),caps=Counter(map(limits,group)),
                 columns={m:compare(group,name,m) for m in metrics})
        file.write(json.dumps(row,separators=(",",":"),allow_nan=False)+"\n")
    one("all",g)
    if stratify:
        for cap,part in splits(g,limits).items():
            if len(part)<len(g):
                one(cap,part)


def test_lines(cases,path,log,table):
    lines=[x for x in cases if x["suite"]=="line" and path in x["r"]]
    require(len(lines)==3200,"line scope")
    for label,g in splits(lines,lambda x:tuple(x["q"][k] for k in ("mode","speed","batch","stress"))).items():
        mode,s,b,stress=label
        require(len(g)==(32 if stress=="base" else 8),"phase coverage")
        turn=mode in ("reverse","turn")
        straight=mode in ("hold","brake")
        fields=("lag lagAtArrival between step wait shift late post.dist post.net post.t90 post.last post.lastStep "
                "post.rem16 post.rem32 post.rem48 post.stable post.largest post.dv post.restart post.post90 "
                "P.over P.recover P.cross P.opposite P.back I.over I.recover I.cross I.opposite I.flips I.back").split()
        if mode=="hold":
            fields+=("targetRate speedOut meanLag peakLag over100 follow hits first half firstIdeal halfIdeal "
                     "start.largest start.dv start.t90 start.last start.lastStep noRight fallback lateMove "
                     "lateFraction missingFraction fallbackFraction").split()
        if turn:
            fields+="old cut past second turn turnIdeal turnFromMove".split()
        summarize(table,label,g,path,fields)
        if turn:
            for h,part in splits(g,heading).items():
                summarize(table,(*label,h),part,path,["cut","old","turn","past","second"])
        if s==1600 or path=="U":
            continue
        def series(name,k):
            return [field(x["r"][name]["score"],k) for x in g]
        def d(k):
            return [a-b for a,b in zip(series(path,k),series("C",k))]
        def check(what,limit,values):
            bad=[x["key"] for x,v in zip(g,values) if v>limit+EPS]
            if bad:
                log.append(dict(check=what,group=label,limit=limit,worst=max(values),keys=bad))
        def test(what,v,limit):
            if v>limit+EPS:
                log.append(dict(check=what,group=label,limit=limit,observed=v))
        def step(k):
            check(k,1,[a-1.1*c for a,c in zip(series(path,k),series("C",k))])
        if stress=="base":
            step("post.largest")
        if mode=="hold":
            require(all(n==21 for n in series("C","hits")+series(path,"hits")),"missing follow")
            check("prefixBack",0,series(path,"prefixBack"))
            if stress=="base":
                rates=[abs(a/c-1) for a,c in zip(series(path,"speedOut"),series("C","speedOut"))]
                check("rateMax",.05 if b else .03,rates)
                if not b:
                    test("rateMedian",median(rates),.01)
                step("start.largest")
        if straight and stress=="base":
            for k in ("P.over","P.recover","I.back"):
                check("new "+k,0,[v if c<=EPS else 0 for v,c in zip(series(path,k),series("C",k))])
            check("I.over",1,series(path,"I.over"))
            test("rem48",median(d("post.rem48")),1)
            test("stable",median(d("post.stable")),4)
            test("stable95",qtile(d("post.stable"),.95),8)
        if turn:
            require(all(v is not None for v in series("C","turn")+series(path,"turn")),"missing turn")
            check("cut",.12*s+1,d("cut"))
            for key in ("old","P.over","I.recover"):
                check(key,1,d(key))
            check("new flips",0,[v if v>=2 and c<2 else 0 for v,c in zip(series(path,"I.flips"),series("C","I.flips"))])
        if b or stress!="base":
            if straight:
                test("batch lag",median(d("lag")),.06*s+1)
                check("batch lag max",.12*s+1,d("lag"))
            if turn:
                test("batch turn",median(d("turn")),4)
                check("batch turn max",8,d("turn"))
        if mode=="hold" and not b and stress=="base" and s in (300,400,600):
            if path=="D" and s!=600:
                test("D lag",median(d("lag")),-.045*s)
                test("D lag95",qtile(d("lag"),.95),1)
                test("D follow",median(d("follow")),-2)
                if median(d("post.rem32"))>=0:
                    log.append(dict(check="D rem32",group=label))
            else:
                test("lag guard",median(d("lag")),1)
                if path=="B":
                    test("B follow",median(d("follow")),4)
        if path=="D" and s<=220 and not b and stress=="base":
            if mode in ("hold","reverse"):
                require(not any(x["r"]["C"]["cap"] for x in g),"low-speed cap")
                for k in (["turn"] if mode=="reverse" else ["first","half"]):
                    test("D "+k,median(d(k)),4)
        if mode=="brake" and path=="D" and s in (300,400,600) and not b:
            test("D deceleration remainder",median(d("post.dist")),1)
        if path=="B" and turn:
            if mode=="reverse" and not b and s in (300,400,600):
                test("B turn",median(d("turn")),{300:4,400:-4,600:-8}[s])
                if s!=300:
                    test("B turn95",qtile(d("turn"),.95),0)
                    if median(d("past"))>=0:
                        log.append(dict(check="B old-way progress",group=label))
            if s==600:
                for k in (["P.over","I.recover"] if mode=="reverse" else ["old"]):
                    before=max(series("C",k))
                    if before>EPS:
                        test("B half "+k,max(series(path,k)),before*.5)

def test_routes(cases,path,log,table):
    routes=[x for x in cases if x["suite"]=="route"]
    require(len(routes)==1368,"route scope")
    reasons=Counter()
    for x in routes:
        r=x["r"]
        c,v,m=[r[z]["score"] for z in ("C",path,"M0")]
        flags=[z+"_"+k for z in ("C",path) for k in ("limited","cleanLimited") if r[z]["score"][k]]
        if abs(v["rate"]/c["rate"]-1)>.1:
            flags.append("rate")
        x["eligible"]=not flags
        reasons.update(flags or ["kept"])
        q=x["q"]
        if q["mode"]=="clean" and q["route"] not in ("arc","S") and v["max"]-c["max"]>1+EPS:
            log.append(dict(check="clean sway",key=x["key"]))
        for score in (v,c):
            for k in ("rms","paired"):
                score[k+"Drop"]=100*(1-score[k]/m[k]) if m[k]>=1 else None
                score[k+"Small"]=score[k] if m[k]<1 else None
    require(reasons["kept"]>0,"empty speed match")
    info={}
    for speed_band in (0,40,100,220):
        chosen=[x for x in routes if not speed_band or x["q"]["speed"]==speed_band]
        for label,g in splits(chosen,lambda x:tuple(x["q"][k] for k in ("burst","mode","hz"))).items():
            b,mode,hz=label
            same=[x for x in g if x["eligible"]]
            for title,part in (("all",g),("matched",same)):
                if not part:
                    continue
                summarize(table,("route",speed_band,*label,title),part,path,
                          "rms rmsDrop rmsSmall paired pairedDrop pairedSmall p95 max bias back rate".split())
            if mode!="normal" or hz not in (5,10):
                continue
            require(len(same)>0,"missing paired low-frequency results")
            for metric in ("rmsDrop","rmsSmall","pairedDrop","pairedSmall"):
                result=compare(same,path,metric)
                info[f"{speed_band}-{b}-{hz}-{metric}"]=result
                if metric.startswith("paired"):
                    continue
                require(result["delta"] is not None,"expected both small and ordinary groups")
                m=result["delta"][1]
                if (metric=="rmsDrop" and m<(-4 if speed_band else -2)-EPS) or (metric=="rmsSmall" and m>.5+EPS):
                    log.append(dict(check=metric,group=label,speed=speed_band,value=m))
    return dict(exclusions=reasons,low=info)


def test_precision(cases,path,log,table):
    tiny=[x for x in cases if x["suite"]=="micro"]
    count=0
    for label,g in splits(tiny,lambda x:(x["q"]["size"],x["q"]["rest"])).items():
        require(len(g)==480,"micro grid")
        for h,part in [("both",g),*splits(g,heading).items()]:
            summarize(table,("micro",*label,h),part,path,["firstMs","halfMs","floatMs","maxP","maxI"])
        def value(x,name):
            return x["r"][name]["score"]["firstMs"]
        lost=[x["key"] for x in g if value(x,"C") is not None and value(x,path) is None]
        if lost:
            log.append(dict(check="invisible",keys=lost))
        if label[1]==-1:
            count+=len(g)
            cmp=compare(g,path,"firstMs")
            if cmp["missing"][2] or cmp["delta"][1]>4+EPS or cmp["delta"][2]>8+EPS:
                log.append(dict(check="firstMs",group=label))
    require(count==1920 and len(tiny)==3360,"translated grid")
    for suite,by,fields in [
        ("shape",("type","setting"),"peak cut second back early end lateStep"),
        ("adjust",("normal","rest","size"),"firstStep firstMs halfMs floatMs effective shortfall overshoot oldWay")]:
        part=[x for x in cases if x["suite"]==suite and path in x["r"]]
        for label,g in splits(part,lambda x:tuple(x["q"][k] for k in by)).items():
            summarize(table,(suite,*label),g,path,fields.split())
            for x in g:
                q=x["q"]
                r=x["r"]
                c,v=r["C"]["score"],r[path]["score"]
                if suite=="shape":
                    bad=(v["peak"]<=EPS or (q["type"]=="short" and q["setting"]>=40 and
                         v["peak"]<.5*r["M0"]["score"]["peak"]-EPS) or
                         (q["type"] in ("right","fold","fine") and v["second"]<=EPS) or
                         (q["type"]=="fine" and v["lateStep"]<=EPS))
                else:
                    bad=c["firstStep"] is not None and v["firstStep"] is None
                if bad:
                    log.append(dict(check=suite,key=x["key"]))
    for x in cases:
        if x["suite"] not in ("extra","edge"):
            continue
        c,v=x["r"]["C"]["score"],x["r"][path]["score"]
        if x["suite"]=="edge":
            require(v["levels"]==c["levels"] and not v["late"],"fixed or dither")
        else:
            require(c["pos"]==v["pos"] and c.get("increments")==v.get("increments") and
                    (x["q"]["type"]!="zero" or not v["n"]) and v.get("finalStep",1)>0,"extra")


def screen(e, dest):
    dest.mkdir()
    src=json.loads((e/"measure-source.json").read_text())
    for key,value in src.items():
        if key!="numpy":
            require(digest(Path(key))==value,"metrics changed")
    with gzip.open(e/"metrics.jsonl.gz") as handle:
        cases=[json.loads(line) for line in handle]
    require(len(cases)==9714,"count")
    failures={}
    with gzip.open(dest/"paired.jsonl.gz","xt",compresslevel=3) as table:
        for path in ("U","D","B"):
            log=[]
            test_lines(cases,path,log,table)
            route=test_routes(cases,path,log,table)
            test_precision(cases,path,log,table)
            write(dest/(path+"-low.json"),route)
            if path=="U":
                continue
            failures[path]=log
            print(path,Counter(d["check"] for d in log),route["exclusions"])
    write(dest/"gates.json",dict(failures=failures,
        smallerStep=set(f["check"] for f in failures["B"])=={"cut"},
        combination=not any(failures.values()),
        eligibleBeforeReview=[p for p,v in failures.items() if not v]))
    write(dest/"screen-source.json",{str(Path(__file__).resolve()):digest(Path(__file__)),
        "metrics":digest(e/"metrics.jsonl.gz")})


if __name__=="__main__":
    require(all(tag.isalnum() for tag in sys.argv[2:]),"new tags")
    e=Path(sys.argv[1]).resolve()/"evidence"/sys.argv[2]
    screen(e,e/sys.argv[3])
