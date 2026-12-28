"""Recompute P15 scores from integer events; split press motion from pre-press drift."""
from audit import (CORE,B,C,Z,M,SET,PROBE,OUT,REPO,HERE,LABELS,rows,ev,stream,sha,check,write,xy,output)
from collections import Counter,defaultdict
from functools import lru_cache
from math import hypot,sin,cos,pi,sqrt
from statistics import median
import json
import numpy as np

compared=Counter()
errors=defaultdict(float)
mismatch=Counter()
cases=[]
values=defaultdict(dict)
tailChecks=Counter()


def compare(name,row,got,where=""):
    for field,actual in got.items():
        expected=row[field]
        label=name+"."+field
        if isinstance(actual,dict):
            compare(label,expected,actual,where)
            continue
        compared[name]+=1
        if expected is None or actual is None:
            good=expected is actual
        else:
            d=abs(float(expected)-float(actual))
            errors[label]=max(errors[label],d)
            good=d<=1e-7
        if not good:
            mismatch[label]+=1
            if mismatch[label]<=3:
                cases.append([label,where,actual,expected])


def stats(data):
    a=list(data)
    if not a:
        return dict(n=0)
    low,mid,p95,high=np.percentile(a,[0,50,95,100])
    return dict(n=len(a),low=low,mid=mid,p95=p95,high=high)


def tail(e,start):
    part=e[e[:,0]>=start]
    ts=part[:,0]-start
    steps=np.hypot(*part[:,1:].T)
    # Reuse no fractional cursor coordinates in this measurement.
    length=sum(map(float,steps))
    t90=None
    if length:
        # At an exact 90% tie a compensated total and a naive running sum can disagree.
        # Cancel the common unit (1 or sqrt(2)) before crossing on these paths.
        a,b=np.abs(part[:,1:].T)
        if np.all(a==b) or np.all((a==0)|(b==0)):
            units=np.maximum(a,b).cumsum()
            step=np.searchsorted(10*units,9*units[-1])
            tailChecks["integer"]+=1
        else:
            from math import fsum
            total=fsum(steps)
            step=int(np.searchsorted(steps.cumsum(),.9*total))
            while step and 10*fsum(steps[:step])>=9*total:
                step-=1
            while 10*fsum(steps[:step+1])<9*total:
                step+=1
            tailChecks["mixed"]+=1
        t90=ts[step]/1000
        if step!=np.searchsorted(steps.cumsum(),.9*length):
            tailChecks["mixedSummationDifference"]+=1
    return dict(Distance=length,Net=hypot(*part[:,1:].sum(axis=0)),
        T90=t90,
        Last=ts[-1]/1000 if length else 0,MaxStep=max(steps,default=0),
        **{"t"+str(ms):steps[ts>1000*ms].sum() for ms in (16,32,48)})


def unit(angle):
    theta=pi*angle/180
    return np.array([cos(theta),sin(theta)])


def normal(u):
    return np.array([-u[1],u[0]])


def when(times,mask,zero):
    i=np.flatnonzero(mask)
    return (times[i[0]]-zero)/1000 if i.size else None


def timing(name,r,inp,e,pos):
    u=unit(r["angle"])
    pace=.015*r["speed"]
    t=e[:,0]
    a=inp[2]["ArrivalUs"]
    b=inp[52]["ArrivalUs"]
    movement=e[:,1:]@u
    d=pos@u
    if name in ("brake","lift"):
        return {name:tail(e,inp[-1 if name=="lift" else -2]["ArrivalUs"])}
    def cross(ms):
        return np.flatnonzero(d>=ms*pace-1e-8)[0]
    side=max(abs(pos[:cross(32)+1]@normal(u)))
    if name=="skew":
        return dict(Side=side,skewHalf=(t[cross(32)]-a)/1000)
    first=when(t,movement>1e-8,a)
    rev=(t>=b)&(movement< -1e-8)
    pair=rev[1:]&rev[:-1]
    k=t.searchsorted(b)
    follow=median(t[cross(ms)]/1000-ms for ms in range(160,321,40))-40-r["phase"]
    return dict(First=first,Ten=(t[cross(6.4)]-a)/1000,Half=(t[cross(32)]-a)/1000,
        Follow=follow,TurnFirst=when(t,rev,b),Turn=when(t[:-1],pair,b),Confirm=when(t[1:],pair,b),
        OldWay=max(0,np.max((pos[k:]-pos[k-1])@u)),
        Peak=d.max(),Back=-movement[(t<b)&(movement< -1e-8)].sum(),cleanSide=side,
        hold=tail(e,inp[-2]["ArrivalUs"]))


@lru_cache(None)
def station(route,s):
    if route in ("x","y","ne","se","oblique"):
        theta={"x":0,"y":pi/2,"ne":-pi/4,"se":pi/4,"oblique":.37}[route]
        return cos(theta)*s,sin(theta)*s,cos(theta),sin(theta)
    radius=(6 if route=="shallow" else 2)/pi
    turn=route=="S" and s>.5
    t=(1-s if turn else s)/radius
    x,y=radius*sin(t),2*radius*sin(.5*t)**2
    if turn:
        a,b,_,_=station("S",.5)
        x,y=2*a-x,2*b-y
    return x,y,cos(t),sin(t)


def geometry(r,e,clean):
    length=r["speed"]*12
    shape=r["route"]
    key=(r["Id"],r["burst"],shape,r["speed"])
    # Walk each submitted segment once, intersect as many successive normal planes as it crosses.
    data=e.tolist()
    j=0
    x=y=0
    back=0
    deviations=[]
    for idx in range(257):
        ax,ay,ux,uy=station(shape,.05+.9*idx/256)
        a,b=ax*length,ay*length
        while True:
            _,dx,dy=data[j]
            gain=ux*dx+uy*dy
            remain=ux*(a-x)+uy*(b-y)
            if gain>0 and remain<=gain+1e-8:
                check(remain>=-1e-7,"corridor order")
                q=min(1,max(0,remain/gain))
                deviations.append(ux*(y+dy*q-b)-uy*(x+dx*q-a))
                break
            back+=max(-gain,0)
            x+=dx
            y+=dy
            j+=1
    d=np.array(deviations)
    if r["mode"]=="clean":
        def pass_time(s):
            a,b,ux,uy=station(shape,s)
            t=x=y=0
            for end,dx,dy in data:
                q=dx*ux+dy*uy
                h=(length*a-x)*ux+(length*b-y)*uy
                if q>0 and h<=q+1e-8:
                    return t+(end-t)*min(1,max(0,h/q))
                x,y,t=x+dx,y+dy,end
            raise ValueError("short route")
        clean[key]=d,.6e6*length/(pass_time(.8)-pass_time(.2))
    ref,rate=clean[key]
    return dict(rms=np.linalg.norm(d)/sqrt(257),paired=np.linalg.norm(d-ref)/sqrt(257),
                p95=np.percentile(abs(d),95),max=max(abs(d)),bias=d.mean(),rate=rate,back=back)


def corner(r,e,pos):
    kind=r["type"]
    theta=r["angle"]/45*pi/4
    u=unit(r["angle"])
    w=-u if kind=="short" else u if kind=="trim" else normal(u)
    if kind=="fold":
        u=np.array([cos(theta-pi/6),sin(theta-pi/6)])
        w=np.array([cos(5*pi/6-.36+theta),sin(5*pi/6-.36+theta)])
    goal=(.5 if kind=="short" else .25 if kind=="trim" else r["setting"]*.16)*15
    dist=np.hypot(*(pos-u*goal).T)
    result=dict(peak=max(0,(pos@u).max(initial=0)),closest=min(goal,dist.min(initial=goal)))
    if kind in ("fine","right","fold"):
        result.update(second=(pos[-1]-pos[dist.argmin()])@w,returning=np.any(e[e[:,0]>=200000,1:]@w>.001))
    return result


def corrections(r,pts,e,pos):
    t=e[:,0]
    u=unit(r["angle"])
    w=normal(u) if r["normal"] else -u
    shift=(r["rest"]+320)*1000
    start=t.searchsorted(shift)
    z=np.vstack((pos[start-1],pos[start:]))
    pivot=pts[40]*15
    target=pts[-1]*15
    goal=(target-pivot)@w
    along=(z-pivot)@w
    hit=along>=goal-1e-8
    old=((z-z[0])@u).max()
    return dict(before=along[0],goal=goal,oldWay=old,already=hit[0],
                first=when(t,(t>=shift)&(e[:,1:]@w>1e-8),shift+8000),
                shortfall=goal-along.max() if not hit.any() else None,
                overshoot=max(0,along.max()-goal) if not hit[0] and hit.any() else None,
                axisError=max(abs(pos[-1]-target)),final=along[-1]-goal)


def clicks(r,inp,e,pos):
    down=inp[-2]["ArrivalUs"]
    press=inp[-1]["ArrivalUs"]
    release=press+25000
    check(press-down==48000 and down==320000+r["gap"]*1000,"clock")
    t=e[:,0]
    path=np.hypot(*e[:,1:].T)
    got=dict(length=path[(t>=press)&(t<release)].sum(),inside=path[(t>press)&(t<release)].sum(),
             after=path[t>=release].sum(),press=press,release=release)
    prior=pos[t<down][-1]
    at=pos[t<press][-1]
    return got, dict(before=np.linalg.norm(at-prior),post=np.linalg.norm(pos[-1]-at),
                     path=path[(t>=down)&(t<press)].sum(),through=path[t>=press].sum())


def personal(r,inp,e,pos,done,stroke_table):
    us=np.array([k["StampUs"] for k in inp])
    kinds=np.array([k["Kind"] for k in inp])
    pts=xy(inp)
    offset={M:8,Z:34,B:37,C:50}[r["Id"]]*1000
    windows=[]
    for j in np.flatnonzero(kinds==1):
        def side(sign):
            i=j+sign
            candidates=[]
            while 0<=i<len(us) and kinds[i]==1 and abs(us[i]-us[i-sign])<=12000:
                lag=abs(us[i]-us[j])
                if lag>18500:
                    break
                if lag>=13500:
                    candidates.append(i)
                i+=sign
            return min(candidates,key=lambda q:abs(abs(us[q]-us[j])-16000),default=None)
        l,h=side(-1),side(1)
        if l is None or h is None:
            continue
        v=pts[h]-pts[l]
        if hypot(*v)<1e-8 or not 0<=v@(pts[j]-pts[l])<=v@v:
            continue
        windows.append((l,j,h,(us[j]-us[l])/(us[h]-us[l]),normal(v)/hypot(*v)))
    line=np.vstack(([0,0],pos))
    def local(shift):
        q=line[np.searchsorted(e[:,0],us+offset+shift,side="right")]
        return (np.linalg.norm([(q[j]-q[l]-frac*(q[h]-q[l]))@n for l,j,h,frac,n in windows])/sqrt(len(windows))
                if len(windows)>=3 else None)
    check(len(done)==sum(kinds==0),"merged task")
    for number,(lo,hi,end) in enumerate(zip(np.flatnonzero(kinds==0),np.flatnonzero(kinds==2),done),1):
        source=stroke_table[r["key"],r["Id"],r["burst"],number]
        part=e[(e[:,0]>=inp[lo]["ArrivalUs"])&(e[:,0]<=end)]
        path=np.vstack(([0,0],part[:,1:].cumsum(axis=0)))
        last=hi
        while last>lo and np.all(pts[last]==pts[last-1]):
            last-=1
        out=dict(dx=path[-1,0],dy=path[-1,1],px=max(path[:,0]),py=max(path[:,1]),nx=min(path[:,0]),
                 ny=min(path[:,1]),err=max(abs(path[-1]-15*(pts[hi]-pts[lo]))),
                 wait=(us[hi]-us[last])/1000,lift=tail(part,inp[hi]["ArrivalUs"]),
                 hold=tail(part,inp[last]["ArrivalUs"]),untilClear=(end-inp[hi]["ArrivalUs"])/1000)
        compare("stroke",source,out,(r["key"],r["Id"],r["burst"],number))
        values["strokes"][r["key"],r["burst"],number,r["Id"]]=out
    return dict(n=len(windows),local=local(0),early=local(-4000),later=local(4000),align=offset/1000,
                dx=pos[-1,0],dy=pos[-1,1],events=len(e),lastLift=tail(e,inp[-1]["ArrivalUs"]))


def calculate():
    clean={}
    for tag,origin in SET.items():
        lookup={} if tag=="t1" else {(r["key"],r["Id"],r["burst"],r["contact"]):r
            for r in rows(ev(origin)/"strokes.jsonl")}
        for rec,r,_ in stream(tag):
            name,v=rec["name"],rec["Id"]
            inp=rec["input"]
            e=output(rec)
            pos=e[:,1:].cumsum(axis=0)
            key=tuple(r[k] for k in LABELS[name].split())+(v,)
            if name=="corridors":
                got=geometry(r,e,clean)
            elif name=="corners":
                got=corner(r,e,pos)
            elif name=="corrections":
                got=corrections(r,xy(inp),e,pos)
            elif name=="clicks":
                got,extra=clicks(r,inp,e,pos)
                values["prepress"][key]=extra
                prev=rec["trace"]["Events"]
            elif name=="plain":
                got=dict(same=prev==rec["trace"]["Events"])
            elif name=="interruptions":
                pts=xy(inp)
                got=dict(err=max(abs(pos[-1]-(pts[-3]+pts[-1]-pts[-2])*15)),chains=len(rec["trace"]["CompletedUs"]))
            elif name=="tasks":
                got=personal(r,inp,e,pos,rec["trace"]["CompletedUs"],lookup)
            else:
                got=timing(name,r,inp,e,pos)
            compare(name,r,got,key)
            values[name][key]=got
        print("RECALCULATED",tag,"comparisons",sum(compared.values()),"disagreements",mismatch,flush=True)
    write("checks.json",dict(fields=compared,errors=errors,disagreements=mismatch,cases=cases,tailChecks=tailChecks))
    check(not mismatch,"See checks.json")
