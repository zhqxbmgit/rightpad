"""Read-only recheck or first write of A-P6 witness trajectories and evidence manifest."""
from collections import Counter, defaultdict
from decimal import Decimal, localcontext
from pathlib import Path
from statistics import median
import gzip
import json
import math
import struct
import sys

import numpy as np
from measure6 import STEP
from preflight6 import digest, require, HERE

OLD = np.dtype([("us","<i8"),("due","<i8"),("mask","<i4")] +
               [(k,"<f8",2) for k in ("T","X","P","I","V","Q","request","clipped","effective")])
THRESHOLD=1e-7


def same(a,b):
    require(a==b or (a is not None and b is not None and abs(a-b)<THRESHOLD),(a,b))


def vec(p):
    return complex(*struct.unpack("<ff",struct.pack("<ff",p["X"],p["Y"])))*15


def dot(z,u):
    return (z*u.conjugate()).real


def trajectory(row,run,stop):
    pos=0j
    states=[]
    for event in run["events"]:
        t=event["AtUs"]
        if t>=stop:
            break
        pos+=complex(event["X"],event["Y"])
        states.append((t,pos))
    return states


def check_pair(row,run,f,score,end):
    p=row["parameters"]
    path=row["input"]
    pivot,stop=path[p["pivot"]],path[p["stop"]]
    base=pivot["ArrivalUs"]
    at=stop["ArrivalUs"]
    u=complex(math.cos(p["axis"]*math.pi/4),math.sin(p["axis"]*math.pi/4))
    w=-u if p["mode"]=="reverse" else u*1j if p["mode"]=="turn" else u
    states=trajectory(row,run,end)
    pos=0j
    tail=[]
    for t,z in states:
        if t<=stop["StampUs"]:
            same_at=z
        if t>at:
            tail.append((t-at,int(abs(z.real-pos.real)**2+abs(z.imag-pos.imag)**2)))
        pos=z
    same(dot(vec(stop)-same_at,w),score["lag"])
    same(math.fsum(math.sqrt(n) for t,n in tail if t>48000),score["post"]["rem48"])
    if tail:
        with localcontext() as ctx:
            ctx.prec=38
            lengths={n:Decimal(n).sqrt() for _,n in tail}
            total=sum(lengths[n] for _,n in tail)
            done=Decimal(0)
            for t,n in tail:
                done+=lengths[n]
                if done*10>=9*total-Decimal("1e-26"):
                    same(t/1000,score["post"]["t90"])
                    break
    if p["mode"]=="hold":
        crossings=[]
        for step in range(160,321,8):
            goal=step*15*p["speed"]/1000
            hit=next((t for t,pos in states if dot(pos,u)>=goal-1e-8),None)
            if hit is not None:
                crossings.append(hit/1000-40-p["phase"]-step)
        same(median(crossings) if len(crossings)==21 else None,score["follow"])
    if p["mode"] not in ("turn","reverse"):
        return
    last=next(z for t,z in reversed(states) if t<=base)
    turn=[last]+[z for t,z in states if t>base]
    same(min(abs(z-vec(pivot)) for z in turn),score["cut"])
    same(max([0.]+[dot(z-vec(pivot),u) for z in turn]),score["old"])
    same(max(dot(z-last,u) for z in turn),score["past"])
    delay=None
    for t,z in states:
        if t>base:
            if dot(z-last,w)>THRESHOLD:
                delay=(t-base)/1000
                break
            last=z
    same(delay,score["turn"])
    after=[next(z for t,z in reversed(states) if t<=at)]+[z for t,z in states if t>at]
    levels=[dot(z-vec(stop),w) for z in after]
    high=max(levels)
    same(high-min(levels[levels.index(high):]) if high>THRESHOLD else 0.,score["I"]["recover"])
    start=int(f["us"].searchsorted(at,side="right"))-1
    peak=max(dot(complex(x,y)-vec(stop),w) for x,y in f["P"][start:])
    same(max(peak,0),score["P"]["over"])


def validate_steps(case,run,f):
    # Strictly increasing stamps in this synthetic grid. Reconstruct from
    # received bracketing points, never interpolate towards an unseen sample.
    p=case["input"]
    targets=np.array([[v["X"],v["Y"]] for v in p],np.float32).astype(float)*15
    arrival=np.array([v["ArrivalUs"] for v in p])
    stamps=np.array([v["StampUs"] for v in p])
    name=run["name"]
    at=f["us"]
    mapped=stamps+(8000 if name=="D" else 12000)
    require(np.array_equal(mapped,run["map"]),"mapping")
    latest=arrival.searchsorted(at,"right")-1
    left=np.minimum(latest,mapped.searchsorted(at,"right")-1)
    right=np.minimum(latest,left+1)
    frac=(at-mapped[left])/np.maximum(1,mapped[right]-mapped[left])
    aim=targets[left]+(targets[right]-targets[left])*frac[:,None]
    require(np.array_equal(f["T"],targets[latest]),"T")
    prev=np.vstack(([0.,0.],f["P"][:-1]))
    v0=np.vstack(([0.,0.],f["V"][:-1]))
    def lengths(a):
        return np.sqrt((a*a).sum(axis=1))
    err=aim-prev
    snap=(lengths(err)<.5)&(lengths(v0)<2)
    req=err*50*50-v0*2*50
    req[snap]=0
    limit={"C":160000,"D":160000,"U":320000,"B":240000}[name]
    cap=lengths(req)>limit
    req[cap]*=(limit/lengths(req[cap]))[:,None]
    v=v0+.004*req
    v[snap]=0
    vmax=lengths(v)>15000
    v[vmax]*=(15000/lengths(v[vmax]))[:,None]
    pos=prev+.004*v
    pos[snap]=aim[snap]
    require(np.array_equal(f["mask"],snap*4+cap*8+vmax*16),"caps")
    dev=max(np.max(abs(aim-f["X"])),np.max(abs(v-f["V"])),np.max(abs(pos-f["P"])))
    require(dev<THRESHOLD,("dynamics",dev))
    last_i=np.vstack(([0.,0.],f["I"][:-1]))
    change=pos-last_i
    lower=np.floor(change)
    require(np.array_equal(last_i+lower+(change-lower>=.5),f["I"]),"rounding")
    return float(dev)

def audit(scope,m,s):
    e=scope/"evidence"
    out=e/m/s
    old=scope.parent/"20261224-m-study-a-p3-r3/evidence"
    for file in (e/"study6.json",e/m/"measure-source.json",out/"screen-source.json"):
        for key,value in json.loads(file.read_text()).items():
            if key=="numpy":
                continue
            path=e/m/"metrics.jsonl.gz" if key=="metrics" else Path(key)
            require(digest(path)==value,path)
    stats=Counter()
    worst=0.
    rem=defaultdict(list)
    breaches=defaultdict(set)
    witnesses=[]
    with gzip.open(old/"steps.bin.gz") as before, gzip.open(old/"cases.jsonl.gz") as prev, \
         gzip.open(e/"steps6.bin.gz") as raw, gzip.open(e/"cases6.jsonl.gz") as cases, \
         gzip.open(e/m/"metrics.jsonl.gz") as scores:
        for key in range(4098):
            cas=json.loads(next(cases))
            mrow=json.loads(next(scores))
            ref=json.loads(next(prev))
            require(cas["key"]==key==mrow["key"] and cas["input"]==ref["input"],"archived inputs")
            p=cas["parameters"]
            end=min(r["ExitUs"] for r in cas["runs"])
            original={}
            for r in ref["runs"]:
                data=before.read(OLD.itemsize*r["count"])
                if r["name"]!="V":
                    original["C" if r["name"]=="C" else "U"]=np.frombuffer(data,OLD)
            for run in cas["runs"]:
                f=np.frombuffer(raw.read(run["count"]*STEP.itemsize),STEP)
                name=run["name"]
                if name in original:
                    g=original[name]
                    if p["mode"]!="up":
                        g=g[g["us"]<run["ExitUs"]]
                    require(all(np.array_equal(f[k],g[k]) for k in STEP.names),("prior",key,name))
                    stats["baselineSteps"]+=len(g)
                if p["mode"]=="up":
                    continue
                worst=max(worst,validate_steps(cas,run,f))
                stats["steps"]+=len(f)
                if cas["suite"]=="line":
                    check_pair(cas,run,f,mrow["r"][name]["score"],end)
                    stats["checks"]+=1
            if cas["suite"]!="line" or p["mode"]=="up":
                continue
            c,b,d=[mrow["r"][n]["score"] for n in ("C","B","D")]
            if p["speed"]==600 and p["mode"]=="hold" and p["stress"]=="base":
                rem[p["batch"]].append(b["post"]["rem48"]-c["post"]["rem48"])
            if p["mode"]=="reverse" and p["speed"]<=600 and b["cut"]-c["cut"]>.12*p["speed"]+1+THRESHOLD:
                breaches["B-cut"].add(key)
            if p["mode"] in ("reverse","turn"):
                for field,a0,a1 in [("P.over",c["P"]["over"],d["P"]["over"]),
                                    ("I.recover",c["I"]["recover"],d["I"]["recover"]),
                                    ("old",c["old"],d["old"])]:
                    if p["speed"]<=600 and a1-a0>1+THRESHOLD:
                        breaches["D-"+field].add(key)
            if p["speed"]==1600 and (d["P"]["over"]-c["P"]["over"]>THRESHOLD or
                                      d["I"]["recover"]-c["I"]["recover"]>THRESHOLD):
                stats["extremeIncreases"]+=1
                witnesses.append(cas)
                require(c["P"]["over"]>THRESHOLD and c["I"]["recover"]>THRESHOLD,"new pressure crossing")
            elif key in (3547,3583) or (p["speed"]==600 and not p["axis"] and not p["phase"]):
                witnesses.append(cas)
    gates=json.loads((out/"gates.json").read_text())
    for path,checks in gates["failures"].items():
        for gate in checks:
            if gate["check"]=="rem48":
                delta=median(rem[gate["group"][2]])
                same(delta,gate["observed"])
                require(delta>1+THRESHOLD,"48 ms")
            else:
                bucket=breaches[path+"-"+gate["check"]]
                for key in gate["keys"]:
                    bucket.remove(key)
    require(not any(breaches.values()) and not gates["eligibleBeforeReview"] and not gates["smallerStep"]
            and not gates["combination"] and stats["checks"]==12800,"gate contradiction")
    witness=out/"witness.jsonl.gz"
    if witness.exists():
        with gzip.open(witness) as f:
            require(witnesses==[json.loads(line) for line in f],"witness mismatch")
    else:
        with gzip.open(witness,"xt",encoding="utf8",compresslevel=3) as f:
            for cas in witnesses:
                f.write(json.dumps(cas,separators=(",",":"))+"\n")
    result=dict(stats=stats,worst=worst,medianRem48={str(k):median(v) for k,v in rem.items()},
                witnessKeys=[x["key"] for x in witnesses])
    manifest=out/"audit.json"
    files=[p for folder in (e,e/m,out,HERE) for p in folder.iterdir() if p.is_file() and p!=manifest]
    result["sha256"]={str(p):digest(p) for p in sorted(files)}
    if manifest.exists():
        require(json.loads(manifest.read_text())==result,"evidence changed")
    else:
        with manifest.open("x",encoding="utf8") as f:
            json.dump(result,f,indent=2,sort_keys=True)
    print("PASS",stats,"max error",worst,"48 ms",result["medianRem48"])


if __name__=="__main__":
    require(len(sys.argv)==4 and all(s.isalnum() for s in sys.argv[2:]),"tags")
    audit(Path(sys.argv[1]).resolve(),*sys.argv[2:])
