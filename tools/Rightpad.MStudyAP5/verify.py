"""Independent single-contact oracle. No receiver code or study scores imported."""
from pathlib import Path
from collections import Counter
import gzip
import json
import math
import struct
import sys

from prepare import digest, local_sources, require, write

CLOCKS = [(12, 160000), (8, 160000), (12, 240000), (12, 320000)]


def point(v):
    return complex(v["X"], v["Y"])


def raw(v):
    # JSON encodes a Single using shortest round-trip digits.
    return complex(*struct.unpack("<ff", struct.pack("<ff", v["X"], v["Y"])))


def length(v):
    return math.sqrt(v.real * v.real + v.imag * v.imag)


def nearest(v):
    k = math.floor(v)
    return k + int(v - k >= 0.5)


def expected(label, data, run, clock, totals):
    delay, limit = clock
    delay *= 1000
    first = data["path"][0]
    base = first["ArrivalUs"]
    due = base + delay
    t = base
    late = skipped = duplicate = backwards = 0
    prev_stamp = first["StampUs"]
    prev_map = due
    fallback = False
    marker = None
    target = pos = speed = 0j
    integer = 0j
    reconstructed = []
    output = []
    pending = iter(data["path"])
    sample = next(pending)
    maps = []
    points = {}
    missed = set(data["missed"])
    worst = 0.
    while t <= data["path"][-1]["ArrivalUs"] + 5_000_000:
        # Inputs at the current wake are already visible. Save only actually
        # received timestamps. A late arrival cannot change an earlier result.
        while sample is not None and sample["ArrivalUs"] <= t:
            stamp, arrival = sample["StampUs"], sample["ArrivalUs"]
            if sample["Kind"] != 0:
                if stamp == prev_stamp:
                    duplicate += 1
                else:
                    if stamp < prev_stamp:
                        backwards += 1
                        fallback = True
                    mapped = base + delay + stamp - first["StampUs"]
                    if mapped > arrival + 1_000_000:
                        fallback = True
                    prev_map = max(prev_map, arrival + delay if fallback else mapped)
                    prev_stamp = stamp
                late += int(prev_map < arrival)
            target = (raw(sample) - raw(first)) * 15
            points[prev_map] = target
            maps.append(dict(ArrivalUs=arrival, StampUs=stamp, Kind=sample["Kind"], MappedUs=prev_map))
            if sample["Kind"] == 2:
                marker = prev_map
            sample = next(pending, None)
        if marker is not None and t >= marker:
            break
        if t < due or t in missed:
            t += 1000
            continue
        left = max(k for k in points if k <= t)
        right = min((k for k in points if k > t), default=None)
        aim = points[left]
        if right is not None:
            aim += (points[right] - aim) * ((t - left) / (right - left))
        totals["noRight" if right is None else "withRight"] += 1
        dist = aim - pos
        v0 = speed
        snap = length(dist) < .5 and length(v0) < 2
        request = 0j if snap else dist * 50 * 50 - v0 * 2 * 50
        cap_a = length(request) > limit
        clipped = request * (limit / length(request)) if cap_a else request
        speed = 0j if snap else speed + clipped * .004
        cap_v = length(speed) > 15000
        if cap_v:
            speed *= 15000 / length(speed)
        pos = aim if snap else pos + speed * .004
        diff = pos - integer
        dx, dy = nearest(diff.real), nearest(diff.imag)
        if dx or dy:
            output.append(dict(AtUs=t, X=dx, Y=dy))
            integer += complex(dx, dy)
        frame = run["Steps"][len(reconstructed)]
        mask = 4 * snap + 8 * cap_a + 16 * cap_v
        require((frame["Us"], frame["Due"], frame["Mask"]) == (t, due, mask), (label,t,"clock or limits"))
        require(integer == point(frame["I"]), (label,t,"integer"))
        for key, value in (("T",target), ("X",aim), ("P",pos), ("V",speed), ("Request",request),
                           ("Clipped",clipped), ("Effective",(speed - v0)*250)):
            err = abs(value - point(frame[key]))
            require(err <= 1e-7, (label,t,key,err))
            worst = max(err,worst)
        require(abs((target-aim)+(aim-pos)+(pos-integer)-(target-integer)) <= 1e-7, "decomposition")
        reconstructed.append((t, aim, pos, integer))
        dropped = (t - due) // 4000
        skipped += dropped
        due += (dropped + 1) * 4000
        t += 1000
    require(marker is not None and (marker,t,False)==(run["Marker"], run["ExitUs"],run["Completed"]),label)
    if label == "late-up":
        require(marker==16000+delay and t==51000 and reconstructed[-1][0]==48000,
                "UP cannot discard the already committed 48 ms tick")
    require(maps==run["Map"] and len(reconstructed)==len(run["Steps"]), (label,"mappings"))
    require(output == run["Events"] and (output[-1]["AtUs"] if output else None)==run["LastOutput"],label)
    require([late, skipped, duplicate, backwards]==[run[k] for k in ("Late","Missed","Duplicate","Backwards")],
            (label,"diagnostic counters"))
    if data["Settled"]:
        require(pos==target and speed==0 and abs(pos-integer)<=math.sqrt(.5)+1e-10,"endpoint")
    if label in ("zero","simultaneous-up"):
        require(not output, label)
    if label.startswith("ramp-"):
        require(all((point(v).conjugate()*target).real > 0 for v in output), "ramp rollback")
    if label == "quarter":
        require(any(ev["X"]<0 and ev["AtUs"]>=400000 for ev in output),label)
    if label == "sparse":
        require(any(ev["Y"]>0 and ev["AtUs"]>193000 for ev in output),label)
    if label == "vector-cap":
        steps = run["Steps"]
        require(any(f["Mask"] & 8 for f in steps) and any(f["Mask"] & 16 for f in steps),
                ("inactive clipping fixture", clock))
        require(max(abs(point(f["V"])) for f in steps) <= 15000 + 1e-7, "speed bound")
        require(any(abs(point(f["V"]) - complex(-12000,9000)) <= 1e-7 for f in steps),
                "two-axis vector direction at speed limit")
        require(integer == complex(-2400,1800), "clipped step did not pay the entire endpoint")
        totals["vectorCapPaths"] += 1
    totals.update(steps=len(reconstructed),events=len(output),late=late,skipped=skipped,duplicate=duplicate,
                  backwards=backwards,paths=1,settled=int(data["Settled"]))
    return worst, reconstructed


def verify(scope):
    e = scope / "evidence"
    pre = json.loads((e / "preflight.json").read_text())
    require(pre["sources"]==local_sources(), "Study sources changed")
    require(pre["copy"]==digest(scope/"study"/"StudyMotion5.cs"),"Generated source changed")
    for name, sha in pre["pinned"].items():
        require(digest(Path(name))==sha, name)
    summary = json.loads((e / "ap5.json").read_text())
    totals = Counter()
    labels = set()
    floating = 0.
    future = {}
    with gzip.open(e/"traces.jsonl.gz","rt",encoding="utf-8") as f:
        for line in f:
            data = json.loads(line)
            label = data["Label"]
            require(label not in labels,label)
            labels.add(label)
            require([(r["Clock"]["DelayMs"],r["Clock"]["Limit"]) for r in data["runs"]]==CLOCKS,label)
            for run, clock in zip(data["runs"],CLOCKS):
                err, track = expected(label,data,run,clock,totals)
                floating = max(floating,err)
                if label in ("absent-right","changed-future"):
                    future[clock,label] = track
    for c in CLOCKS:
        a,b = [future[c,k] for k in ("absent-right","changed-future")]
        require([r for r in a if r[0]<48000]==[r for r in b if r[0]<48000], "Future leakage")
        require([r for r in a if r[0]>=48000]!=[r for r in b if r[0]>=48000], "Future fixture inactive")
    require(len(labels)==summary["smoke"]["cases"]==45 and totals["vectorCapPaths"]==4,"probe count")
    for k in ("steps","paths","events","settled"):
        require(totals[k]==summary["smoke"][k],k)
    for k in ("late","skipped","duplicate","backwards","noRight","withRight"):
        require(totals[k]>0,k)
    hashes = {p.name:digest(p) for p in e.iterdir() if p.is_file() and p.name!="verified.json"}
    result = dict(totals=totals,maxError=floating,futurePairs=len(CLOCKS),sha256=hashes)
    dest = e/"verified.json"
    if dest.exists():
        require(json.loads(dest.read_text())==result,"Recheck manifest differs")
    else:
        write(dest,result)
    print("PASS A-P5 independent audit", dict(totals), "max error", floating)


if __name__=="__main__":
    verify(Path(sys.argv[1]).resolve())
