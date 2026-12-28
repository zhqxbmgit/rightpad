"""Independent P16 audit of the archived observations. No product or P15 modules imported."""
from pathlib import Path
from collections import Counter, defaultdict
from hashlib import sha256
import gzip
import json
import os
import sys
import re

import numpy as np

M, C, Z, B = "M0", "C-Z1", "Z-16", "B2-20-80"
CORE = (M, C, Z, B)
HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
ROOT = Path(sys.argv[1])
OUT = ROOT/sys.argv[2]/"evidence"
PROBE = ROOT/sys.argv[3]/"evidence"
SET = {"t1":"s1", "t2":"d1", "t3":"c1"}
ANCHORS = {
    "t1":"8C3869D2A9C955820347D7705F8E0C7BFE6936629799FF7765785C354FBAC19A",
    "t2":"4C8CC4759BD066D29F6CE488FA4A0B12F09495D812AAA19C739500A20208B6A9",
    "t3":"D3A541A1E5188E9A10AD877F608FCD69FA2D337BA8C8DC75BC9E4DA08AD852F2"
}
FRAME = np.dtype([("us","<i8"), ("due","<i8"), ("flags","<u2"),
                  ("T","<f8",2),("X","<f8",2),("P","<f8",2),("I","<f8",2),("V","<f8",2)])
LABELS = dict(hold="burst speed angle phase",brake="burst speed angle phase",
              lift="burst speed angle phase",skew="burst speed angle phase",
              corridors="burst speed route mode hz amplitude",corners="type setting angle",
              clicks="speed angle gap",plain="speed angle gap",interruptions="speed angle gap",
              corrections="speed angle size normal rest lift",tasks="key burst")


def check(ok, text):
    if not ok:
        raise ValueError(str(text))


def ev(name):
    return ROOT/("20261224-m-study-p15-"+name)/"evidence"


def sha(file):
    with file.open("rb") as f:
        return __import__("hashlib").file_digest(f,"sha256").hexdigest().upper()


def load(file):
    return json.loads(file.read_bytes())


def rows(file):
    with file.open(encoding="utf-8-sig") as f:
        yield from map(json.loads,f)


def write(file, data):
    with (OUT/file).open("x",encoding="utf8") as f:
        json.dump(data, f, ensure_ascii=False, allow_nan=False, indent=2,
                  default=lambda v:v.item())


def trust():
    lock = REPO/"docs/M_MODE_P15_FREEZE.json"
    check(sha(lock)=="8FEF9035C071160CE2C2D05507C5739753B919062FF889CB74F3D787149B9DF2","freeze")
    cfg = load(lock)
    check(cfg["Gain"]==15 and cfg["Candidates"]==[B],"selection")
    for section,stage,file in [("Synthetic","s1","p15"),("Development","d1","p15"),
            ("Ranking","d1","ranking"),("SyntheticSummary","s1","summary"),
            ("DevelopmentSummary","d1","summary"),("Exclusions","s1","excluded")]:
        check(sha(ev(stage)/(file+".json"))==cfg[section],section)
    for tag,original in SET.items():
        d = ev(tag)
        check(sha(d/"capture.json")==ANCHORS[tag],"capture "+tag)
        for record in load(d/"capture.json"):
            check(sha(Path(record["Path"]))==record["Hash"],record["Path"])
        check(sha(d/"p15.json")==sha(ev(original)/"p15.json"),"manifest "+tag)
        m = load(d/"p15.json")
        check(m["evaluation"]==cfg["Evaluation"] and len(m["sources"])==49,tag)
        for name,h in m["sources"].items():
            check(sha(REPO/name)==h,name)
        for name,h in m["files"].items():
            check(sha(d/name)==h==sha(ev(original)/name),name)
        if tag=="t3":
            check(m["lockHash"]==sha(lock) and {r["Id"] for r in m["methods"]}==set(CORE),"held out")
    check(sha(PROBE/"p14.json")=="FEDB416F50F031A2E1E5D329F73F5A7A3D1A56D3680A06664F2451DC668C3A4F",
          "P14 independent rerun")
    check(sha(PROBE/"p14-timeline.jsonl")==load(PROBE/"p14.json")["timelines"]["sha256"],"P14 clock")
    print("PASS provenance, freeze, P14 safety replay, P15 input and capture hashes",flush=True)


def archives():
    # Rebuild the contact coordinates from the original P1 files (not P15 observed rows).
    source = (REPO/"windows/Rightpad.Receiver.Tests/MStudy/PersonalReplay.cs").read_text(encoding="utf-8-sig")
    expected = re.findall(r'new\((\d),"([0-9a-f-]+)",(\d+),(\d+),(\d+),"([0-9A-F]{64})"\)',source)
    check(len(expected)==6,"P1 inventory")
    result = {}
    for n,folder,nt,nc,ns,h in expected:
        files = sorted((Path(os.environ["LOCALAPPDATA"])/"rightpad/FingerStudy-Targets"/folder).glob("*.json"))
        check(len(files)==int(nt) and sha256("".join(map(sha,files)).encode()).hexdigest().upper()==h,folder)
        samples,contacts = 0,0
        for j,file in enumerate(files,1):
            raw = load(file)
            check(raw["Number"]==j and raw["Source"]=="Xiaomi14-cursor-v1",file)
            sample = raw["Touches"]
            start = sample[0]["TimeUs"]
            samples+=len(sample)
            contacts+=sum(i["Action"]=="Down" for i in sample)
            result[f"{n}-{j:02}"] = np.array([(v["TimeUs"]-start,("Down","Move","Up").index(v["Action"]),
                np.float32(v["X"]*.01),np.float32(v["Y"]*.01)) for v in sample])
        check((contacts,samples)==(int(nc),int(ns)),n)
    return result


def table(tag):
    data = {}
    for name in (list(LABELS)[:-1] if tag=="t1" else ["tasks"]):
        file = ("timing" if name in ("hold","lift","skew","brake") else
                "clicks" if name=="plain" else name)
        data[name] = [r for r in rows(ev(SET[tag])/(file+".jsonl")) if name!="lift" or r["lift"] is not None]
    return data


def stream(tag, binary=False):
    tables = table(tag)
    counts = Counter()
    index = 0
    with gzip.open(ev(tag)/"recordings.jsonl.gz") as f:
        frames = gzip.open(ev(tag)/"frames.bin.gz") if binary else None
        try:
            for line in f:
                rec=json.loads(line)
                name=rec["name"]
                row=tables[name][counts[name]]
                counts[name]+=1
                check(rec["first"]==index and rec["row"]==counts[name] and rec["Id"]==row["Id"],(tag,name,index))
                index+=rec["count"]
                if binary:
                    buf=frames.read(FRAME.itemsize*rec["count"])
                    check(len(buf)==FRAME.itemsize*rec["count"],"truncated")
                if rec["Id"] in CORE:
                    yield rec,row,(np.frombuffer(buf,FRAME) if binary else None)
            check(counts==load(ev(tag)/"counts.json")["Serial"] and counts=={n:len(v) for n,v in tables.items()},tag)
            if binary:
                check(not frames.read(1),tag)
        finally:
            if binary:
                frames.close()


def xy(records):
    return np.array([(a["X"],a["Y"]) for a in records],dtype=np.float32).astype(float)


def output(rec):
    return np.array([(e["AtUs"],e["X"],e["Y"]) for e in rec["trace"]["Events"]],dtype=np.int64).reshape(-1,3)


def weights(tau,spacing,width):
    r=spacing/tau
    # Eliminate the velocity state, normalize the unit impulse at finite length.
    p,q=0.,r*r
    seq=[]
    for j in range(0,width+1,spacing):
        seq.append(q)
        p,q=q,(2-2*r-r*r)*q-(1-2*r)*p
    check(min(seq)>0, "kernel positivity")
    taps=np.zeros(width+1)
    taps[::spacing]=np.array(seq)/sum(seq)
    return taps


def frame_audit():
    originals=archives()
    kernels={B:weights(20,4,80),Z:weights(16,1,64)}
    total=Counter()
    worst=defaultdict(float)
    markers=[]
    detail={v:[] for v in CORE}
    for tag in SET:
        matched={}
        for rec,row,f in stream(tag,True):
            name,v=rec["name"],rec["Id"]
            loc=(tag,name,rec["row"],v)
            total["traces"]+=1
            total[v]+=len(f)
            key=(name,)+tuple(row[k] for k in LABELS[name].split())
            inp=rec["input"]
            signature=sha256(json.dumps(inp,separators=(",",":")).encode()).digest()
            base,seen=matched.setdefault(key,(signature,set()))
            check(base==signature and v not in seen,loc)
            seen.add(v)
            a=np.array([(x["ArrivalUs"],x["StampUs"],x["Kind"]) for x in inp])
            packet=np.array([(x["ArrivalUs"],x["StampUs"],x["Kind"]) for x in rec["admitted"]])
            check(np.array_equal(a,packet) and all(x["Gain"] is None and x["Run"]==1 for x in inp),loc)
            arrivals,stamps,kinds=a.T
            burst=row.get("burst",0)*1000
            expected=stamps if burst==0 else -(-stamps//burst)*burst
            check(np.array_equal(arrivals,expected) and kinds[0]==0 and kinds[-1]==2,loc)
            points=xy(inp)
            if name=="tasks":
                check(np.array_equal(np.column_stack((stamps,kinds,points)),originals[row["key"]]),loc)
            flags,ts=f["flags"],f["us"]
            evts=output(rec)
            check(np.all(np.diff(ts)>0) and np.all(np.diff(evts[:,0])>0) and
                  np.all(np.any(evts[:,1:]!=0,axis=1)) and
                  np.array_equal(ts[(flags&16)!=0],rec["trace"]["CompletedUs"]),loc)
            total["events"]+=len(evts)
            # Recover relative movement from changes in the cumulative integer ledger.
            first=np.r_[True,(flags[:-1]&16)!=0]
            before=np.roll(f["I"],1,axis=0)
            before[first]=0
            if v==C:
                before[ts.searchsorted(arrivals[kinds==0])]=0
            emitted=f["I"]-before
            active=np.any(emitted!=0,axis=1)
            check(np.array_equal(ts[active],evts[:,0]) and np.array_equal(emitted[active],evts[:,1:]),("ledger",loc))
            missed=(flags&2)!=0
            check(not np.any(missed&active),loc)
            if (name=="corrections" and row["speed"]==40 and row["angle"]==45 and row["rest"]==300
                    and not row["normal"] and not row["lift"] and row["size"]==.25):
                for dt in (0,1,4,7,8,12,26,27,47,53,54,57,58,80,120):
                    i=ts.searchsorted(628000+dt*1000)
                    detail[v].append([dt,*[f[k][i,0] for k in ("T","X","P","I")],flags[i]])
            if v==C:
                if name=="hold" and row["burst"]==0:
                    limited=bool(np.any(flags & (64|128)))
                    check(limited==row["limited"],("limit",loc))
                    if row["speed"]<500:
                        check(not limited,("main cap",loc))
                        total["uncappedMain"]+=1
                    else:
                        total["cappedStress"]+=int(limited)
                if name=="corridors" and row["burst"]==0 and row["mode"] in ("normal","clean"):
                    check(not np.any(flags & (64|128)),("corridor cap",loc))
                gap=f["P"]-before
                step=np.floor(gap)
                step+=gap-step>=.5
                ran=(flags&1)!=0
                check(np.array_equal(step[ran],emitted[ran]),("round",loc))
                continue
            p=f["P"]
            # For integral I, truncate(P-I)+I equals floor(P) on a rise, ceil(P) on a fall.
            ledger=np.where(p>=before,np.floor(p),np.ceil(p))
            check(np.array_equal(ledger[~missed],f["I"][~missed]),("Q0-C",loc))
            worst["quantization"]=max(worst["quantization"],np.abs(p[~missed]-f["I"][~missed]).max())
            if v not in kernels:
                continue
            for idx in np.split(np.arange(len(f)),np.flatnonzero(first)[1:]):
                check(np.all(np.diff(ts[idx])==1000),("grid",loc))
                x=f["X"][idx].copy()
                if missed[idx].any():
                    for i in np.flatnonzero(missed[idx]):
                        x[i]=x[i-1] if i else 0.
                modeled=np.stack([np.convolve(component,kernels[v])[:len(x)] for component in x.T],axis=1)
                error=np.abs(modeled-p[idx]).max()
                worst[v+"-fir"]=max(worst[v+"-fir"],error)
                check(error<1e-8,("fir",loc,error))
            if v==B:
                # Compare accumulated scaled phone displacement separately for each completed chain.
                differences=points-np.roll(points,1,axis=0)
                differences[kinds==0]=0
                accum=np.cumsum(differences*15,axis=0)
                end=ts[(flags&16)!=0]
                limits=np.searchsorted(arrivals,end,side="right")-1
                target=np.diff(accum[limits],axis=0,prepend=np.zeros((1,2)))
                check(np.max(np.abs(target-f["T"][(flags&16)!=0]))<1e-7,("target",loc))
                err=np.max(np.abs(target-f["I"][(flags&16)!=0]))
                worst["endpoint"]=max(worst["endpoint"],err)
                check(err<1,("displacement",loc,err))
                total["bChains"]+=len(end)
                if name!="interruptions":
                    worst["endAfterArrivalUs"]=max(worst["endAfterArrivalUs"],max(end-arrivals[limits]))
            if name=="tasks" and v==B and row["burst"]==0 and row["key"] in ("3-03","4-04"):
                markers.append([row["key"],len(f),len(evts)])
        check(all(seen==set(CORE) for _,seen in matched.values()),"missing pair")
        total["pairedInputs"]+=len(matched)
        print("PASS",tag,"paired inputs",len(matched),"events",total["events"],flush=True)
    check(all(len(x)==15 for x in detail.values()) and len(markers)==2,"examples")
    write("frames.json",dict(counts=total,worst=worst,examples=markers,diagonal=detail))


if __name__=="__main__":
    trust()
    frame_audit()
    from measures import calculate
    calculate()
    from summary16 import summarize
    summarize()
