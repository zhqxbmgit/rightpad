"""Teaching only. No camera, evaluation clips, models or runtime decisions."""
import torch
from torch.nn import functional as F
import alignment

# The protocol indexes Cue, not the order in which the prompts appear.
CUES = ("rest", "blink", "holdL", "holdR", "LL", "RR", "LR", "RL")


def local_templates(rows, labels):
    # Learn each side from its OWN accepted holds. A paired hold includes
    # changes in the other eye which a simultaneous blink need not reproduce.
    pair = []
    for side, name in enumerate(("holdL", "holdR")):
        views = [x[y == side+1].chunk(2, dim=1)[side].mean(0)
                 for (cue, x, _, _), y in zip(rows, labels, strict=True)
                 if name == cue and y is not None and (y == side+1).any()]
        if not views:
            return None
        pair.append(torch.stack(views).mean(0))
    template = torch.stack(pair)
    if not torch.isfinite(template).all() or template.square().mean(1).min() < 1.e-6:
        return None
    return template


def bilateral(x, lead, end, ticks, template):
    """Find supported negative pulses even in a partially ambiguous blink cue."""
    if template is None:
        return None
    eyes = x.reshape(len(x), 2, -1)
    signals = (eyes*template).sum(2) / template.square().sum(1)
    # Estimate this clip's quiet level before the prompt. Ignore unrelated
    # parts of the clip, never assign them to the open or action classes.
    center = signals[:lead].median(0).values
    signals = signals-center
    jitter = signals[:lead].abs().quantile(.9, dim=0)
    low = torch.maximum(1.5*jitter, torch.full_like(jitter, .18))
    high = torch.maximum(2.5*jitter, torch.full_like(jitter, .36))
    match = torch.nn.functional.cosine_similarity(eyes, template.unsqueeze(0), dim=2)
    moving = (signals > low) & (match > .15)
    evidence = (signals > high) & (match > .25)
    quiet = (signals.abs() < low).all(1)
    y = torch.full((len(x),), -100, dtype=torch.long)
    found = False
    for a, b in alignment.runs(moving.any(1)):
        if a < lead or b > end or not quiet[a-1] or not quiet[b]:
            continue
        if not 30_000 <= ticks[b]-ticks[a] <= 450_000:
            continue
        # A single spike, a lone wink and a sequence of disjoint changes
        # are not negative training evidence. Offset onsets are expected.
        window = evidence[a:b]
        if window.sum(0).min() < 2 or not window.all(1).any():
            continue
        starts = window.int().argmax(0).tolist()
        if abs(ticks[a+starts[0]]-ticks[a+starts[1]]) > 100_000:
            continue
        first = a+int(torch.where(window.all(1))[0][0])
        y[a:first] = 6
        y[first:b] = 3
        found = True
    return y if found else None


def select(rows, timestamps):
    basis = alignment.anchors(rows) if rows else None
    if basis is None:
        return 1, [0]*len(CUES), [], []
    labels = [alignment.assign(*row, basis) for row in rows]
    template = local_templates(rows, labels)
    for i, ((name, x, lead, end), ticks) in enumerate(zip(rows, timestamps, strict=True)):
        if name == "blink" and labels[i] is None:
            labels[i] = bilateral(x, lead, end, ticks, template)
    # Not detecting a precise event is different from not receiving a complete
    # non-command cue. Never infer which frame was a blink from the cue alone.
    if not any(y is not None for (name, *_), y in zip(rows, labels, strict=True) if name=="blink"):
        for i, (name, x, _, _) in enumerate(rows):
            if name == "blink" and all((v[1:] != v[:-1]).any() for v in x.chunk(2, dim=1)):
                labels[i] = torch.full((len(x),), Controls.negative, dtype=torch.long)
    ids = [i for i, y in enumerate(labels) if y is not None]
    targets = [labels[i] for i in ids]
    accepted = {name: sum(rows[i][0] == name for i in ids) for name in CUES}
    states = set(torch.cat(targets).unique().tolist()) if targets else set()
    states.discard(-100)
    if not (accepted["rest"] and accepted["blink"] and accepted["holdL"]):
        reason = 2
    elif not accepted["holdR"]:
        reason = 3
    elif not (accepted["LL"] or accepted["RR"]) or not (accepted["LR"] or accepted["RL"]):
        reason = 4
    elif len(ids) < 8 or states not in (set(range(7)), {0,1,2,4,5,6,Controls.negative}):
        reason = 5
    else:
        reason = 0
    return reason, [accepted[name] for name in CUES], ids, targets


class Controls:
    """Optional partial-label objective for complete, unaligned control cues.

    7 denotes a set of allowed targets in training only. No eighth logit.
    Reference clips, artificial veto features and check clips stay disjoint.
    """
    negative = 7

    def prepare(self, y):
        self.sources = [torch.where(y == i)[0] for i in range(3)]
        assert all(len(ix) for ix in self.sources) and not (y == 3).any()

    @staticmethod
    def partial(logits, moving):
        # Never assume a frame of a negative cue to be closed, open or
        # approaching. Both action classes and releases are disallowed.
        allowed = torch.stack([logits[:, i] for i in (0, 3, moving)], dim=1)
        return torch.logsumexp(logits, 1)-torch.logsumexp(allowed, 1)

    @torch.no_grad()
    def examples(self, image, images, n, neutral=False):
        def take(state):
            source = self.sources[state]
            return source[torch.randint(len(source), (n,), device=images.device)]
        # Only the learned per-eye vectors are combined. No artificial eye
        # image. The encoder is never fitted to a composite as if observed.
        keys = torch.cat([take(1),take(2)] + ([take(0)] if neutral else []))
        v = image.views(images[keys])
        return v[:n,0], v[n:2*n,1], v[2*n:]

    def spatial(self, image, images, y, ids, scores, aux, group, stable, loss):
        weak = y[ids] == self.negative
        # Strong frames retain their exact loss. The single-frame head only
        # learns "no action" for weak frames, not a fabricated neutral flag.
        control = F.cross_entropy(scores[:, :3], torch.zeros_like(ids), reduction="none")
        frame = torch.where(weak, control, loss*stable[ids])
        group_loss = torch.where(weak, self.partial(aux, 4),
                                 F.cross_entropy(aux, group[ids], reduction="none"))
        left, right, _ = self.examples(image, images, 8)
        veto = image.combine(left, right)[2]
        return frame.mean() + .65*group_loss.mean() + .05*F.cross_entropy(veto, torch.full_like(ids[:8], 3))

    @torch.no_grad()
    def augment(self, image, images, h, labels, delta):
        # Additional feature sequences provide explicit veto supervision
        # even if no precise blink was located. Use only actual selected
        # training features. Never use them as neutral/positive examples.
        n, width = 12, h.shape[1]
        left, right, rest = self.examples(image, images, n, True)
        steps = torch.arange(width, device=h.device)[None,:]
        cases = torch.arange(n, device=h.device)[:,None]
        offset = cases%3-1
        def envelope(t):
            return torch.minimum(t-6, 11+cases//3-t).clamp(0, 2).float()*.5
        a, b = envelope(steps), envelope(steps-offset)
        def blend(side, closed, amount):
            return torch.lerp(rest[:,None,side], closed[:,None], amount[:,:,None])
        extra = image.combine(blend(0,left,a).flatten(0,1), blend(1,right,b).flatten(0,1))[0]
        targets = torch.full((n,width), -100, dtype=torch.long, device=h.device)
        targets[(a>=.5) & (b>=.5)] = 3
        # Partial-label rows after the pulse carry no loss. First 16
        # intervals of an accepted clip are always real and unpadded.
        return (torch.cat([h,extra.reshape(n,width,-1)]),
                torch.cat([labels,targets]), torch.cat([delta,delta[:n]]))

    def temporal(self, logits, y, weights):
        weak = y == self.negative
        known = y.masked_fill(weak, -100)
        loss = F.cross_entropy(logits, known, weight=weights, reduction="sum")
        loss = loss + .75*(self.partial(logits, 6)*weak).sum()
        norm = (weights[known.clamp_min(0)]*(known>=0)).sum() + .75*weak.sum()
        return loss/norm.clamp_min(1.)
