"""Training-only paired appearance alignment, shared by rehearsal and in-memory training."""
import torch

ORDER = (("rest", "holdL", "holdR", "blink", "LL", "RR", "LR", "RL"),
         ("RR", "LR", "blink", "holdR", "RL", "LL", "holdL", "rest"),
         ("blink", "RL", "holdL", "RR", "rest", "LR", "holdR", "LL"))


def runs(mask, minimum=2):
    result = []
    begin = None
    for i, on in enumerate(mask.tolist()+[False]):
        if on and begin is None:
            begin = i
        if not on and begin is not None:
            if i-begin >= minimum:
                result.append((begin, i))
            begin = None
    return result


def changes(images, lead):
    # Use the clip's own pre-cue view for weak labels. No pooled image is
    # shared between the labelled and evaluation passes.
    # Only a small overview is needed for clip selection. Use deterministic
    # CPU median and 2x2 solve, without a CUDA median-with-indices kernel.
    pooled = torch.nn.functional.avg_pool2d(images, 4).flatten(1).cpu()
    return pooled-pooled[:lead].median(dim=0).values


def anchors(rows):
    # Learn two complete paired-appearance directions from long holds.
    directions = []
    for cue in ("holdL", "holdR"):
        choices = []
        for name, x, lead, end in rows:
            if name != cue:
                continue
            motion = x.square().mean(-1)
            quiet = motion[:lead].median()
            selected = motion[lead:end].topk(max(4, (end-lead)//10)).indices + lead
            if motion[selected].min() <= 2.5*quiet or motion[end:].median() >= motion[selected].min()*.6:
                continue
            choices.append(x[selected].mean(0))
        if not choices:
            return None
        directions.append(torch.stack(choices).mean(0))
    matrix = torch.stack(directions)
    # Suppress common gaze/registration changes learned from the lead-ins
    # and watch clips. Never use the evaluation pass to estimate this metric.
    nuisance = torch.cat([x if name=="rest" else x[:lead] for name,x,lead,_ in rows])
    covariance = nuisance.t() @ nuisance / len(nuisance)
    normalized = torch.linalg.solve(covariance + torch.eye(len(covariance))*.30, matrix.t())
    gram = matrix @ normalized
    if not torch.isfinite(gram).all() or torch.linalg.cond(gram) > 20:
        return None
    return normalized @ torch.linalg.inv(gram)


def assign(name, x, lead, end, basis):
    """Reject inconsistent demonstrations instead of filling missing actions."""
    with torch.no_grad():
        score = (x @ basis).cpu()
        magnitude = score.max(dim=1).values
        y = torch.zeros(len(x), dtype=torch.long)
        if magnitude[:lead].max()>.45 or magnitude[end:].max()>.45:
            return None
        if name=="rest":
            return y if magnitude.max()<.45 else None
        if name=="blink":
            spans = runs(magnitude>.36)
            if not spans:
                return None
            for a,b in spans:
                if score[a:b].max(0).values.min()<.52:
                    return None
                # The second side may arrive later. Do not use its future
                # appearance to label an earlier unilateral transition.
                both = torch.where(score[a:b].min(1).values>.30)[0]
                if len(both)<2:
                    return None
                first = a+int(both[0])
                y[a:first]=6
                y[first:b]=3
            return y
        expected = [1 if c=="L" else 2 for c in name if c in "LR"]
        spans = runs(magnitude>.52, 3)
        if len(spans)!=len(expected):
            return None
        for i, ((a,b), side) in enumerate(zip(spans, expected, strict=True)):
            selected = score[a:b].mean(0)
            if selected[side-1] - selected[2-side] < .32:
                return None
            top = magnitude[a:b].max()
            if top<.70:
                return None
            keep = torch.where(magnitude[a:b] >= top*.80)[0]
            if len(keep)<3:
                return None
            first, last = a+int(keep[0]), a+int(keep[-1])+1
            low = spans[i-1][1] if i else lead
            high = spans[i+1][0] if i+1<len(spans) else end
            left, right = a, b
            while left>low and magnitude[left-1]>.12:
                left -= 1
            while right<high and magnitude[right]>.12:
                right += 1
            if i:
                left = max(left, (low+a)//2)
            if i+1<len(spans):
                right = min(right, (high+b)//2)
            if last-first<3 or right<=last or first<=left:
                return None
            y[left:first]=6
            y[first:last]=side
            y[last:right]=side+3
        return y
