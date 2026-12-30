"""Training-only adapter. Runtime r4 models and decision thresholds are unchanged."""
import os
import torch
import r4_alignment as original
from r4_alignment import changes, runs, ORDER


def supported(row, basis, floor):
    # Require complete pulses separated by quiet evidence. Never infer a
    # direction from its cue, or turn a near-simultaneous blink into a wink.
    name, x, lead, end = row
    score = x @ basis
    strength = score.max(1).values
    if max(strength[:lead].max(),strength[end:].max()) >= .45:
        return []
    peaks = []
    for a,b in runs(strength > .30,3):
        if a <= lead or b >= end:
            return []
        v = score[a:b]
        side = int(v.mean(0).argmax())
        other = 1-side
        peak = float(v[:,side].max())
        if (peak < max(.50,2*floor[side]) or
                float((v[:,side]-v[:,other]).mean()) < .32 or
                float(v[:,other].max()) >= .45):
            return []
        core = (v[:,side]>=peak*.80) & (v[:,side]-v[:,other]>=.32)
        if not runs(core,3):
            return []
        peaks.append((side,peak))
    return peaks if "".join("LR"[i] for i,_ in peaks)==name else []


def reference(rows, basis):
    # A single strong hold may be an outlier for short or alternating
    # gestures. Estimate each side separately, using recurrence in BOTH
    # passes. The original assignment still validates each entire sequence.
    controls = [x @ basis for name,x,_,_ in rows if name in ("rest","blink")]
    if len(controls)!=4 or tuple(r[0] for r in rows)!=ORDER[0]+ORDER[1]:
        return [1.,1.]
    floor = torch.cat(controls).max(0).values.tolist()
    votes = [[],[]]
    for i,row in enumerate(rows):
        if row[0] not in ("LL","RR","LR","RL"):
            continue
        for side,peak in supported(row,basis,floor):
            votes[side].append((i,peak))
    scales = [1.,1.]
    for side,items in enumerate(votes):
        if len({i for i,_ in items})<3 or len({i//8 for i,_ in items})<2:
            continue
        if not any(rows[i][0] in ("LR","RL") for i,_ in items):
            continue
        peaks = torch.tensor([v for _,v in items])
        middle = float(peaks.median())
        if .50<=middle<.80 and (peaks-middle).abs().median()<=.12:
            scales[side]=max(.55,middle)
    return scales


def anchors(rows):
    basis = original.anchors(rows)
    if basis is None or os.environ.get("RIGHTPAD_EASE_RECIPE")=="r4":
        return basis
    if os.environ.get("RIGHTPAD_EASE_RECIPE") not in ("paired","onset","quiet"):
        raise ValueError("training recipe")
    return basis / basis.new_tensor(reference(rows,basis))


def assign(name,x,lead,end,basis):
    y=original.assign(name,x,lead,end,basis)
    recipe=os.environ.get("RIGHTPAD_EASE_RECIPE")
    if name in ("rest","blink") or recipe not in ("onset","quiet"):
        return y
    score=x @ basis
    if y is None:
        return None
    if recipe=="quiet":
        # Scaling for short pulses should not stretch preparation across
        # normal pre-cue jitter. Supervise rest only at sustained quiet.
        noise=(score[:lead].quantile(.95,dim=0)*1.5).clamp(.12,.30)
        quiet=(score<=noise).all(1)
        for a,b in runs((y==6)&quiet,3):
            y[a:b]=0
    # Only extend an ALREADY accepted stable core into its own approach.
    # Never add a pulse, train on an ambiguous second eye, or change a
    # release, quiet or negative label. Keep the first movement at the edge.
    for side in (0,1):
        for a,b in runs(y==side+1,3):
            peak=score[a:b,side].max()
            start=a
            while start>max(lead+1,a-5) and y[start-1]==6 and y[start-2]==6:
                s=score[start-1,side]
                other=score[start-1,1-side]
                if s<max(.58,.60*peak) or s-other<.38 or other>.35:
                    break
                start-=1
            y[start:a]=side+1
    return y
