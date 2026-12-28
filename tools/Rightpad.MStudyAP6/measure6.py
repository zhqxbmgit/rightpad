"""Reconstruct A-P6 metrics directly from the step ledger and integer events."""
from collections import Counter
from pathlib import Path
import gzip
import json
import math
import sys

import numpy as np
from preflight6 import digest, require, write, HERE

STEP = np.dtype([("us","<i4"),("due","<i4"),("mask","<i4"),("T","<f8",2),
                 ("X","<f8",2),("P","<f8",2),("I","<i4",2),("V","<f8",2)])
EPS = 1e-7


def xy(p):
    return np.array([p["X"],p["Y"]])


def norm(x):
    return np.hypot(x[...,0],x[...,1])


def first(m, t):
    s = np.flatnonzero(m)
    return t[s[0]] if len(s) else None


def peak(x):
    return np.max(x, initial=0.)


def dumps(x):
    return json.dumps(x, default=lambda v:v.item(), allow_nan=False, separators=(",",":"))


def over(t, r, u):
    v = r @ u
    d = np.diff(v)
    pos = np.flatnonzero(v>EPS)
    k = v.argmax()
    signs = np.sign(d[abs(d)>EPS])
    return dict(initial=v[0],final=v[-1],over=peak(v),atPeak=t[k],
                cross=t[pos[0]] if len(pos) else None,
                status="past" if v[0]>=-EPS else "cross" if len(pos) else "under",
                recover=v[k]-v[k:].min() if len(pos) else 0.,
                opposite=peak(-v[pos[0]:]) if len(pos) else 0.,
                flips=np.count_nonzero(np.diff(signs)),back=-d[d < -EPS].sum(),
                side=peak(abs(r @ [-u[1],u[0]])))


def ninety(t, lengths):
    # A few paths hit 90% exactly. Re-sum around the crossing with fsum.
    if not len(lengths):
        return None
    goal = .9*math.fsum(lengths)
    k = int(lengths.cumsum().searchsorted(goal))
    for j in range(max(0,k-1),min(k+2,len(lengths))):
        if math.fsum(lengths[:j+1]) >= goal-1e-10:
            return t[j]
    raise ValueError("T90")


def smooth(t, i, velocity, start, end):
    mask=(t[1:]>start)&(t[1:]<=end)
    steps=norm(np.diff(i,axis=0))[mask]
    times=t[1:][mask]-start
    changes=norm(np.diff(velocity,axis=0))[mask]
    select=steps>0
    length,when=steps[select],times[select]
    # Check a second large jump after an output gap, and after 90% completion.
    gaps=np.diff(when)
    index=ninety(when,length)
    return dict(largest=peak(length),dv=peak(changes),t90=index,
                last=when[-1] if len(when) else None, lastStep=length[-1] if len(length) else None,
                restart=peak(length[1:][gaps>4]),post90=peak(length[when>index]) if len(length) else 0)


def line(q, run, f, pts, arrivals, stamps):
    u=np.round([math.cos(q["axis"]*math.pi/4),math.sin(q["axis"]*math.pi/4)],12)
    mode=q["mode"]
    w=-u if mode=="reverse" else np.array([-u[1],u[0]]) if mode=="turn" else u
    k,j=q["pivot"],q["stop"]
    a,s=arrivals[j],stamps[j]
    pivot=arrivals[k]
    onset=40+q["phase"]
    speed=q["speed"]
    rate=speed*.015
    t=np.r_[0.,f["us"]*.001]
    p,i,v,x=[np.vstack(([0.,0.],f[name])) for name in ("P","I","V","X")]
    def ix(at):
        return t.searchsorted(at,"right")-1
    b=ix(a)
    rel=t[b:]-a
    rel[0]=0
    delta=pts[j]-i[ix(s)]
    tail=i[b:]-pts[j]
    lengths=norm(np.diff(tail,axis=0))
    outside=np.flatnonzero(np.max(abs(tail),axis=1)>1+1e-8)
    stable=0 if not len(outside) else rel[outside[-1]+1] if outside[-1]+1<len(rel) else None
    mapped=np.array(run["map"])*.001
    post=smooth(t,i,v,a,t[-1])
    post.update(dist=lengths.sum(),net=norm(i[-1]-i[b]),stable=stable,
                incl=norm(np.diff(i[ix(a-.001):],axis=0)).sum(),
                **{"rem"+str(ms):lengths[rel[1:]>ms].sum() for ms in (16,32,48)})
    out=dict(lag=delta@w,lagAtArrival=-tail[0]@w,between=norm(np.diff(i[ix(s):b+1],axis=0)).sum(),
             stamp=s,arrival=a,mapped=mapped[j],applied=first(t>=mapped[j],t),
             P=over(rel,p[b:]-pts[j],w),I=over(rel,tail,w),post=post,
             step=peak(norm(np.diff(i,axis=0))),wait=peak(f["us"]-f["due"])*.001,
             shift=run["Missed"],late=run["Late"])
    if mode=="up":
        out.update(release=first((f["mask"]&1)!=0,t[1:]),done=t[-1])
        return out
    require(stable is not None and np.array_equal(p[-1],pts[j]) and norm(v[-1])==0, "unsettled")
    if mode in ("reverse","turn"):
        turn=ix(pivot)
        z=i[turn:]-pts[k]
        dist=norm(z)
        n=dist.argmin()
        turn_at=first(np.diff(z@w)>EPS,t[turn+1:])
        out.update(cut=dist[n],cutAt=t[turn+n],past=peak(z@u-z[0]@u),old=peak(z@u),
                   second=(z[-1]-z[n])@w,turn=turn_at-pivot if turn_at is not None else None,
                   turnIdeal=turn_at-stamps[k] if turn_at is not None else None,
                   turnFromMove=turn_at-arrivals[k+1] if turn_at is not None else None)
    if mode!="hold":
        return out
    grid=np.arange(onset,onset+400)
    target=pts[arrivals.searchsorted(grid,"right")-1]
    idx=ix(grid)
    lag=(target-i[idx])@u
    progress=i@u
    end=onset+400
    # Do not silently drop unreached thresholds in the stress group.
    crosses=[first(progress>=ms*rate-1e-8,t-onset-ms) for ms in range(160,321,8)]
    prefix=t[1:]<=end
    late=np.count_nonzero(mapped[1:k+1]<arrivals[1:k+1])
    active=(t[1:]>=onset)&(t[1:]<end)
    when=t[1:][active]
    latest=arrivals.searchsorted(when,"right")-1
    missing=mapped[latest]<=when
    fallback=mapped[latest]<when
    require(np.max(abs(x[1:][active][missing]-pts[latest][missing]),initial=0)<EPS,"held known target")
    initial=first(np.diff(progress)>EPS,t[1:])
    half=first(progress>=rate*32-1e-8,t)
    require(initial is not None and half is not None,"no startup")
    out.update(targetRate=speed*15,speedOut=(progress[ix(end)]-progress[ix(end-200)])*5,
               meanLag=lag.mean(),peakLag=lag.max(),over100=np.sum(lag>100),
               first=initial-arrivals[2],half=half-arrivals[2],firstIdeal=initial-onset,halfIdeal=half-onset,
               follow=np.median(crosses) if None not in crosses else None,hits=sum(z is not None for z in crosses),
               prefixBack=peak(-np.diff(progress)[prefix]),start=smooth(t,i,v,onset,onset+120),
               prefixCap=np.count_nonzero((f["mask"][prefix]&24)!=0),
               noRight=np.sum(missing),fallback=np.sum(fallback),active=len(when),lateMove=late,
               lateFraction=late/k,missingFraction=np.mean(missing),fallbackFraction=np.mean(fallback))
    return out

def adjust(q, f, pts, stamps, micro):
    u,w=xy(q["u"]),xy(q["w"])
    base=q["pivot"]
    t=f["us"]*.001
    b=t.searchsorted(base,side="right" if micro else "left")-1
    rel=t[b:]-base-8
    p=f["P"][b:]
    i=f["I"][b:].astype(float)
    dp,di=(p-p[0])@w,(i-i[0])@w
    turn=pts[stamps.searchsorted(base)]
    goal=(pts[stamps.searchsorted(base+40)]-turn)@w
    proj=(i-turn)@w
    already=proj[0]>=goal-1e-8
    reach=first(proj>=goal-1e-8,rel)
    passed=not already and reach is not None
    return dict(floatMs=first(dp>EPS,rel),halfMs=first(dp>=q["size"]*7.5-1e-6,rel),
                firstMs=first(di>EPS,rel),firstStep=first(np.diff(di)>1e-8,rel[1:]),
                maxP=peak(dp),maxI=peak(di),before=proj[0],goal=goal,
                reach=reach if passed else None, oldWay=peak((i-i[0])@u),
                status="past" if already else "hit" if passed else "under",
                shortfall=max(0,goal-proj.max()) if not already and not passed else None,
                overshoot=max(0,proj.max()-goal) if passed else None,
                final=proj[-1]-goal,amplitude=proj.max()-proj.min(),
                visible=bool(peak(di)>EPS),effective=peak(proj-np.minimum.accumulate(proj)))


def other(suite, q, f):
    i=f["I"].astype(float)
    t=f["us"]*.001
    if suite=="shape":
        u,w=xy(q["u"]),xy(q["w"])
        dist=norm(i-u*q["outbound"]*15)
        j=dist.argmin()
        return dict(peak=peak(i@u),cut=dist[j],second=(i[-1]-i[j])@w,expected=q["inbound"]*15,
                    back=peak(np.diff(i,axis=0)@w),early=i[t<425][-1]@w,
                    end=i[-1]@w,lateStep=(i[-1]-i[t<=680][-1])@w)
    changes=np.any(np.diff(i,axis=0)!=0,axis=1)
    out=dict(n=np.sum(changes),last=t[1:][changes][-1] if changes.any() else None,
             pos=i[-1].tolist(),times=t[1:][changes].tolist() if suite=="edge" else None)
    if suite=="edge":
        out.update(levels=i[1:][changes,0].tolist(),late=np.sum(changes & (t[1:]>948)))
    elif q["type"] in ("multiple","resume"):
        at=np.arange(660,660+340*(6 if q["type"]=="multiple" else 1)+1,340)
        out["increments"]=(np.diff(i[t.searchsorted(at,side="right")-1,0])*q["sign"]).tolist()
    elif q["type"]=="sparseVertical":
        out["finalStep"]=(i[-1,1]-i[t<=840][-1,1])*q["sign"]
    return out


def controls(root):
    def rows(name):
        path=root/("20261224-m-study-"+name)
        with path.open(encoding="utf-8") as file:
            for row in file:
                yield json.loads(row)
    return (iter(v for v in rows("p15-t1/evidence/corridors.jsonl") if v["Id"] in ("M0","C-Z1")),
            iter(v for v in rows("p16-r3/evidence/micro.jsonl") if v["id"] in ("M0","C-Z1")))


def compare(old,q,results,kind):
    for _ in range(2):
        z=next(old)
        if kind=="route":
            name=z["Id"]
            require(all(z[k]==v for k,v in q.items()),("route fixtures",q))
            fields=list(results["C"]["score"])
        else:
            name=z["id"]
            require(all(z[k]==q[k] for k in ("speed","index","size","rest")) and
                    z["angle"]==q["axis"]*45,("micro fixtures",q))
            fields=["floatMs","halfMs","firstMs","maxP","maxI"]
        for field in fields:
            a=z[field]
            b=results["C" if name=="C-Z1" else "M0"]["score"][field]
            require(a==b or (a is not None and b is not None and abs(a-b)<EPS),
                    (kind,name,q,field,a,b))


def process(scope, dest):
    e=scope/"evidence"
    out=e/dest
    out.mkdir()
    for path,sha in json.loads((e/"study6.json").read_text()).items():
        require(digest(Path(path))==sha,path)
    write(out/"measure-source.json",{str(Path(__file__).resolve()):digest(Path(__file__)), "numpy":np.__version__})
    routes,micros=controls(scope.parent)
    count=Counter()
    cursor=0
    with gzip.open(e/"cases6.jsonl.gz","rt") as rows, gzip.open(e/"steps6.bin.gz","rb") as stream, \
         gzip.open(out/"metrics.jsonl.gz","xt",compresslevel=2) as writer:
        for key,row in enumerate(rows):
            case=json.loads(row)
            require(case["key"]==key,"key")
            suite,q=case["suite"],case["parameters"]
            count[suite]+=1
            path=case["input"]
            arr=np.array([p["ArrivalUs"] for p in path])*.001
            stamps=np.array([p["StampUs"] for p in path])*.001
            pts=np.array([[p["X"],p["Y"]] for p in path],dtype=np.float32).astype(float)*15
            release=len(case["runs"])==1
            common=min(r["ExitUs"] for r in case["runs"] if r["name"]!="M0")
            results={}
            for run in case["runs"]:
                name=run["name"]
                require(cursor==run["first"],"index")
                f=np.frombuffer(stream.read(STEP.itemsize*run["count"]),STEP)
                cursor+=len(f)
                require(len(f)==run["count"] and np.all(np.diff(f["us"])>0),"truncated")
                d=np.diff(f["I"],axis=0,prepend=[[0,0]])
                active=np.any(d!=0,axis=1)
                actual=np.column_stack((f["us"][active],d[active])).tolist()
                require(actual==[[e["AtUs"],e["X"],e["Y"]] for e in run["events"]],("ledger",key,name))
                count["events"]+=len(actual)
                count["paths"]+=1
                if not release:
                    f=f[f["us"]<common]
                if name!="M0":
                    require(np.isfinite(f["V"]).all() and np.max(abs(f["I"]-f["P"]))<=.5+EPS,"nonfinite")
                    # A delayed wake preserves the old phase. The next actual
                    # interval may be shorter than the fixed deadline period.
                    due,at=f["due"],f["us"]
                    require(np.all(at>=due) and np.array_equal(
                        due[1:],due[:-1]+4000*((at[:-1]-due[:-1])//4000+1)),("phase",key,name))
                caps=(f["mask"]&24)!=0
                if suite=="line":
                    score=line(q,run,f,pts,arr,stamps)
                elif suite=="route":
                    score=run["score"]
                elif suite in ("micro","adjust"):
                    score=adjust(q,f,pts,stamps,suite=="micro")
                else:
                    score=other(suite,q,f)
                results[name]=dict(score=score,cap=bool(caps.any()),
                    a=int(np.count_nonzero(f["mask"]&8)),v=int(np.count_nonzero(f["mask"]&16)),
                    capAt=first(caps,f["us"]*.001),until=common*.001,events=len(actual))
            if suite in ("route","micro"):
                compare(routes if suite=="route" else micros,q,results,suite)
            writer.write(dumps(dict(key=key,suite=suite,q=q,r=results))+"\n")
            if key%1000==0:
                print(key,suite,flush=True)
        require(not stream.read(1),"trailing frames")
    require(next(routes,None) is None and next(micros,None) is None,"controls")
    require(count["line"]==4096 and count["paths"]==39856 and cursor==13215352,"scope")
    write(out/"counts.json",dict(count,frames=cursor))
    print("PASS",count,cursor)


if __name__=="__main__":
    require(sys.argv[2].isalnum(),"new subtask tag")
    process(Path(sys.argv[1]).resolve(),sys.argv[2])
