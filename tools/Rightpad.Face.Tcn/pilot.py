"""Rehearse training with whole-clip prompts rather than oracle frame labels.

All appearance comparisons live on the offline training side. No aperture
measurement, control score, inferred timestamp or prompt is an inference input.
"""
import torch
import model
import patterns

from alignment import ORDER, assign, anchors, changes


def generate(device, seed):
    """Match the 600 ms / 2300 ms / 700 ms blocks at a constructed 40 Hz."""
    series, targets, seeds = [], [], []
    for n, name in enumerate(sum(ORDER, ())):
        s = seed + 239*n
        frames, _, events, _ = patterns.trajectory(s, name, 40, False)
        # Vary response time independently of class and sample index.
        delay = 24+(s % 17)
        series.append([(0., 0.)]*delay + frames + [(0., 0.)]*(144-delay-len(frames)))
        targets.append([(side, a+delay, b+delay, c+delay) for side, a, b, c in events])
        seeds.append(s)
    drawings = torch.cat([patterns.render(torch, device, series[i:i+4], seeds[i:i+4], [2.]*4)
                          for i in range(0, 24, 4)])
    return drawings, targets


def label(cues, images, lead=24, end=116):
    if len(cues)!=len(images) or len(images)==0 or end<=lead or end>=images.shape[1]:
        return None
    rows = [(name,changes(clip, lead),lead,end) for name,clip in zip(cues,images,strict=True)]
    basis = anchors(rows)
    if basis is None:
        return None
    ids, targets = [], []
    for k, row in enumerate(rows):
        y = assign(*row,basis)
        if y is not None:
            ids.append(k)
            targets.append(y)
    if set(cues[i] for i in ids)!=set(ORDER[0]):
        return None
    return ids, torch.stack(targets).to(images.device)


def rehearse(device, final):
    torch.manual_seed(86733)
    samples, truth = generate(device, 560029 if final else 440041)
    cues = ORDER[0]+ORDER[1]
    # Only the two teaching passes go into the alignment and training code.
    images = model.expand(samples[:16])
    selection = label(cues, images)
    if not selection:
        raise RuntimeError("Incomplete weak supervision")
    ids, labels = selection
    assert len(ids)>=8 and labels.shape==(len(ids),144)
    assert label(cues, torch.zeros_like(images)) is None
    damaged = list(cues)
    for i, name in enumerate(damaged):
        if name=="LR":
            damaged[i]="RL"
    assert label(tuple(damaged), images) is None
    # If a double cue has only one event, it must not silently become two.
    missing = images.clone()
    missing[4] = images[1]
    reduced = label(cues, missing)
    assert reduced and 4 not in reduced[0]
    delta = torch.full((len(ids),144),25000.,device=device)
    delta[:,0]=0
    eye, time, report = model.fit(samples[ids],labels,delta,device,small=True)
    assert max(ids)<16
    print("PASS guided training from prompt and pixels only", len(ids), "of 16 training clips, 8 withheld",flush=True)
    return eye,time,samples[16:],truth[16:],dict(report,accepted=len(ids),held=8)
