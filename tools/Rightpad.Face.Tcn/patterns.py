"""Generated eye pairs only. Intent and phase are kept OUT of network input."""
import random

# Labels are known from the construction, never measured from the images.
REST, LEFT, RIGHT, BLOCK, BACK_L, BACK_R, MOVING = range(7)
LENGTH = 60
CASES = ("rest", "blink", "holdL", "holdR", "LL", "RR", "LR", "RL",
         "LRL", "RLR", "LLR", "RRL")
STRESS = ("look", "offsetBlink", "longL", "longR", "slowL", "slowR", "mixedLL", "mixedRR")


def trajectory(seed, name, rate, training):
    """One entire cue, with variable onset, dwell, recovery and gaze."""
    rng = random.Random(seed)
    values, labels, events = [], [], []
    def emit(l, r, phase, n=1):
        for _ in range(n):
            values.append((l, r))
            labels.append(phase)

    def single(side, amount, phase, n=1):
        other = cross * amount
        emit(amount if side == LEFT else other, amount if side == RIGHT else other, phase, n)

    emit(0., 0., REST, rng.randint(5, 13))
    if name in ("blink", "offsetBlink"):
        for _ in range(2):
            curve = [0., .28, .62, .90, 1., .87, .62, .28, 0.]
            offset = rng.choice([-1, 0, 1]) if name == "blink" else rng.choice([-2, 2])
            for i in range(1, len(curve)+abs(offset)):
                a = curve[min(len(curve)-1, max(0, i+min(0, offset)))]
                b = curve[min(len(curve)-1, max(0, i-max(0, offset)))]
                # With an offset blink the initial single moving side is
                # indistinguishable from the start of an intentional closure.
                # Do not teach the causal model to see a future second eye.
                emit(a, b, MOVING if i <= abs(offset) else BLOCK)
            emit(0., 0., REST, rng.randint(3, 14))
    elif name not in ("rest", "look"):
        sequence = [LEFT if s == "L" else RIGHT for s in name if s in "LR"]
        cross = rng.uniform(.01, .18)
        strength = rng.uniform(.79, 1.) if training else rng.uniform(.82, .99)
        for index, side in enumerate(sequence):
            slow = name.startswith("slow")
            approach = rng.randint(6, 9) if slow else rng.randint(2, 4)
            recovery = rng.randint(3, 5)
            dwell = rng.randint(4, 7)
            if name.startswith("hold"):
                dwell = rng.randint(18, 28)
            elif name.startswith("long"):
                dwell = 33
            wobble = rng.randint(6, 11) if training else 9
            start = len(labels)
            for i in range(approach):
                single(side, strength * (.19 + .54*i/(approach-1)), MOVING)
            for i in range(dwell):
                # Mild wobble throughout a held closure. No new intent.
                v = strength * (1 + rng.uniform(-.027, .027))
                if name.startswith("long") and i in (wobble, wobble+8, wobble+9):
                    v *= rng.uniform(.67, .86) if training else .74
                single(side, min(1., v), side)
            stop = len(labels)
            for i in range(recovery):
                single(side, strength * (.73 - .54*i/(recovery-1)), side+3)
            events.append((side, start, stop, len(labels)))
            if index < len(sequence)-1:
                # No guaranteed fully open frame between actions.
                pause = rng.choice([0, 0, 1, 3, 6]) if training else 0
                if name.startswith("mixed"):
                    pause = rng.randint(4, 9)
                emit(0., 0., REST, pause)
    if len(values) > LENGTH-2:
        return trajectory(seed+1637, name, rate, training)
    emit(0., 0., REST, LENGTH-len(values))
    intervals = [0]+[round(1e6/rate * rng.uniform(.87, 1.13)) for _ in range(LENGTH-1)]
    return values, labels, events, intervals


def render(torch, device, series, seeds, looks):
    """Draw skin, lids, sclera and iris at half resolution, then normalize per eye."""
    count, time = len(seeds), len(series[0])
    assert len(set(seeds)) == count
    amount = torch.tensor(series, device=device).reshape(count, time, 2, 1, 1)
    generator = torch.Generator(device=device).manual_seed(seeds[0])
    def noise(shape):
        return torch.rand(*shape, generator=generator, device=device) * 2 - 1
    def once():
        return noise((count, 1, 2, 1, 1))
    phase = torch.arange(time, device=device).reshape(1, time, 1, 1, 1) * .15
    slope = .095 * once()
    x = torch.arange(64, device=device).float() - 31.5
    x = x - 1.45 * once() - .26 * noise((count, time, 2, 1, 1))
    y = torch.arange(32, device=device).float()[:, None] - 15.5
    y = y - 1.05 * once() - slope*x - .21 * noise((count, time, 2, 1, 1))
    shape = (1 - (x / (21.5 + 1.5 * once()))**2).clamp(0, 1)
    half = (5.95 + 1.05 * once()) * (1 - amount) * shape
    mid = 1.6 * amount + .8*(1 - shape)
    edge = (y - mid).abs() - half
    amp = torch.tensor(looks, device=device).reshape(count, 1, 1, 1, 1)
    look = phase + 3 * once()
    iris = (x - (amp * look.sin() + 2.1*once()))**2 + (y - 1.4 * look.cos())**2
    base = (153 + 15*once()) + .5*y + x*once()*.28
    eye = 214 - 138*torch.sigmoid((32-iris)*.7) - 46*torch.sigmoid(10-iris)
    blend = torch.sigmoid(-4*edge) * (shape > 0)
    line = (edge/.83).square().neg().exp() * (shape > 0)
    grey = base*(1-blend)+eye*blend - (76 + once()*8)*line
    grey += noise(grey.shape)*5
    grey = (grey-grey.mean((-1,-2), keepdim=True))/grey.std((-1,-2), correction=0, keepdim=True)
    return (grey.clamp(-3, 3)*8192).round().short()


def build(torch, device, root, repeats, cases, training):
    batch = []
    for i in range(repeats):
        for j, name in enumerate(cases):
            seed = root + i*997 + j*67
            rate = random.Random(seed).choice([28, 35, 41, 45, 50, 60]) if training else (30, 45, 60, 39)[i % 4]
            values, phases, events, dt = trajectory(seed, name, rate, training)
            batch.append((seed, name, values, phases, events, dt))
    parts = []
    for k in range(0, len(batch), 12):
        rows = batch[k:k+12]
        parts.append(render(torch, device, [r[2] for r in rows], [r[0] for r in rows],
                            [8. if r[1] == 'look' else 3. for r in rows]))
    return torch.cat(parts), batch


def direction_pair(torch, device):
    # Exactly equal image at t=14, with a different immediate past, for each side.
    batch = []
    for side in (LEFT, RIGHT):
        zero = [0.]*10
        for ramp in (zero+[0., 0., .12, .28, .50], zero+[.99, .99, .89, .73, .50]):
            batch.append([(x, x*.1) if side == LEFT else (x*.1, x) for x in ramp])
    imgs = render(torch, device, batch, [9701, 9702, 9703, 9704], [1.]*4)
    # Use exactly the same drawn eye geometry for entering and leaving.
    for i in (0, 2):
        matched = [batch[i] + batch[i+1]]
        dup = render(torch, device, matched, [17881+i], [0.])[0]
        imgs[i], imgs[i+1] = dup[:15], dup[15:]
        imgs[i+1, -1] = imgs[i, -1]
    return imgs
