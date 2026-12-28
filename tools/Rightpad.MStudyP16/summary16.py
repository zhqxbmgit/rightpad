"""Summaries derived only from independently recomputed data and the extra micro-motion probes."""
from audit import B,C,M,Z,CORE,PROBE,OUT,HERE,sha,check,write,rows,archives
from measures import stats,values
from statistics import median
import json


def micro():
    records=list(rows(PROBE/"micro.jsonl"))
    check(len(records)==13440 and len(list(rows(PROBE/"resets.jsonl")))==33,"probe coverage")
    indexed={(r["id"],r["size"],r["rest"],r["speed"],r["angle"],r["index"]):r for r in records}
    check(len(indexed)==len(records),"probe keys")
    match=0
    for (p,size,rest,speed,angle,i),r in indexed.items():
        if i==0 and rest==-1:
            src=values["corrections"][speed,angle,size,False,300,False,p]
            check(r["firstMs"]==src["first"] and abs(src["axisError"]-max(
                abs(r["pos"][k]-15*r["target"][k]) for k in ("X","Y")))<1e-8,"probe equivalence")
            match+=1
    def group(size,rest,kind):
        keys=[k[1:] for k in indexed if k[:3]==(B,size,rest)
              and (kind=="all" or (k[4]%90==0)==(kind=="axis"))]
        def describe(p):
            sub=[indexed[(p,)+k] for k in keys]
            return dict(lost=sum(r["firstMs"] is None for r in sub),
                        **{k:stats(r[k] for r in sub if r[k] is not None)
                           for k in ("maxI","maxP","firstMs","floatMs","halfMs")})
        result=dict(n=len(keys),data={p:describe(p) for p in CORE})
        if rest==-1:
            for p in (C,Z,M):
                d=[indexed[(B,)+k]["firstMs"]-indexed[(p,)+k]["firstMs"] for k in keys]
                result[p]=dict(diff=stats(d),late=sum(x>0 for x in d),atLeast50=sum(x>=50 for x in d),
                               worst=keys[d.index(max(d))])
        return result
    return dict(matched=match,tests={f"{size}/{rest}/{kind}":group(size,rest,kind)
         for size in (.25,.5,1,2.93) for rest in ([-1,0,40,80] if size==.25 else [-1])
         for kind in ("axis","diagonal","all")})


def timing():
    def side(burst,p):
        keys=[k[:-1] for k in values["hold"] if k[-1]==p and k[0]==burst and k[1]<500]
        check(len(keys)==96,"pace keys")
        def get(k,v,m):
            name,_,sub=m.partition(".")
            if sub:
                return values[name][k+(v,)][name][sub]
            return values["hold"][k+(v,)][name]
        def report(m):
            a=[get(k,p,m) for k in keys]
            diff=[x-get(k,C,m) for k,x in zip(keys,a)]
            return dict(absolute=stats(a),diff=stats(diff),maxAt=keys[diff.index(max(diff))],
                        later=sum(v>0 for v in diff),
                        slowestSpeed=max(median(x for k,x in zip(keys,diff) if k[1]==s) for s in (40,100,220)),
                        slowestHeading=max(median(x for k,x in zip(keys,diff) if k[2]==a) for a in range(0,360,45)))
        return {m:report(m) for m in ("First","Half","Follow","Turn","OldWay","Back",
            "hold.Distance","hold.t32","hold.Last","brake.Distance","lift.Distance","lift.Last")}
    return {burst:{p:side(burst,p) for p in CORE} for burst in (0,8,16)}


def space():
    records=values["corridors"]
    def frequency(p,hz):
        keys=[k[:-1] for k,r in records.items() if k[-1]==M and k[0]==0 and k[3]=="normal" and
              k[4]==hz and r["rms"]>=1]
        pct=[100*(1-records[k+(p,)]["rms"]/records[k+(M,)]["rms"]) for k in keys]
        return dict(reduction=stats(pct),worst=keys[pct.index(min(pct))],
            rateDiff=max(abs(records[k+(p,)]["rate"]/records[k+(C,)]["rate"]-1) for k in keys))
    def summarize(p):
        turns=values["corners"]
        return dict(freq={hz:frequency(p,hz) for hz in (5,10,15,20,30)},
            short={ms:stats(turns["short",ms,a,p]["peak"]/turns["short",ms,a,M]["peak"]
                            for a in range(0,360,45)) for ms in (8,16,40,80)},
            trim=stats(turns["trim",0,a,p]["peak"] for a in range(0,360,45)),
            lost=sum(not v["returning"] or v["second"]<=0 for k,v in turns.items() if k[-1]==p and "second" in v),
            fold=stats(v["closest"] for k,v in turns.items() if k[0]=="fold" and k[-1]==p))
    return {p:summarize(p) for p in CORE}


def click():
    def by(p,gap):
        keys=[k for k in values["clicks"] if k[-1]==p and k[2]==gap]
        check(len(keys)==24,"click keys")
        result={}
        for metric in ("length","inside","after","before","post","path","through"):
            src=values["clicks" if metric in ("length","inside","after") else "prepress"]
            a=[src[k][metric] for k in keys]
            result[metric]=dict(moving=sum(x>0 for x in a),**stats(a),worst=keys[a.index(max(a))])
        result["same"]=sum(values["plain"][k]["same"] for k in keys)
        return result
    return {p:{gap:by(p,gap) for gap in (8,32,64,160)} for p in CORE}


def history():
    def summarize(rounds,b):
        tasks=values["tasks"]
        def member(k):
            return k[1]==b and k[-1]==B and int(k[0][0]) in rounds
        keys=[k[0] for k,r in tasks.items() if member(k) and r["local"] is not None]
        def paired(p,metric):
            d=[tasks[k,b,B][metric]-tasks[k,b,p][metric] for k in keys]
            return dict(delta=stats(d),smaller=sum(x<0 for x in d),worst=keys[d.index(max(d))])
        strokes=values["strokes"]
        fast=[k[:-1] for k,v in strokes.items() if member(k) and v["wait"]<=16]
        altered=[]
        for k,v in strokes.items():
            if not member(k):
                continue
            m=strokes[k[:-1]+(M,)]
            check((v["dx"],v["dy"])==(m["dx"],m["dy"]),"B endpoint v M0")
            if any(v[x]!=m[x] for x in ("px","py","nx","ny")):
                altered.append(k)
        return dict(n=len(keys),changed=altered,
                    local={p:{m:paired(p,m) for m in ("local","early","later")} for p in (C,Z,M)},
                    fast={p:{m:stats(strokes[k+(p,)]["lift"][m] for k in fast)
                             for m in ("Distance","Last")} for p in CORE})
    gaps=[]
    for data in archives().values():
        gaps.extend((data[data[:,1]==0,0][1:]-data[data[:,1]==2,0][:-1])/1000)
    return dict(gapsMs=stats(gaps),atMost88=sum(g<=88 for g in gaps),
                cohorts={name:{b:summarize(group,b) for b in (0,8,16)}
                         for name,group in (("development",(1,2,5)),("confirm",(3,4,6)))},
                examples=[dict(task=k[0],contact=k[2],id=k[-1],**v) for k,v in values["strokes"].items()
                          if k[1]==0 and k[0] in ("1-06","2-06","5-02","5-06","5-08","3-03","4-04","4-01")])


def summarize():
    data=dict(time=timing(),space=space(),history=history(),click=click(),micro=micro())
    write("summary.json",data)
    with (OUT/"recomputed.jsonl").open("x",encoding="utf8") as stream:
        for name,group in values.items():
            for k,r in group.items():
                stream.write(json.dumps(dict(name=name,key=k,data=r),default=lambda v:v.item(),allow_nan=False)+"\n")
    sources={p.name:sha(p) for p in HERE.iterdir() if p.suffix in (".py",".cs",".ps1",".targets")}
    files={p.name:sha(p) for p in OUT.iterdir() if p.name in ("recomputed.jsonl","summary.json","frames.json","checks.json")}
    reference={file:sha(PROBE/file) for file in ("p14.json","p14-timeline.jsonl","micro.jsonl","resets.jsonl")}
    write("audit.json",dict(sources=sources,files=files,probe=reference))
    print("PASS P16 independent audit and diagnostic probes",flush=True)
