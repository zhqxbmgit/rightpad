"""Three matched fits using the frozen CNN and its local CUDA isolation."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).parent))
import engine
sys.path.pop(0)
from engine import c, hashlib, os, re, struct, kernel, P, D, require, train, export

base_weighting = engine.weights_and_targets


def event_weights(x, y, groups):
    # Estimate the reference, label reliability and opposing examples from
    # one manual anchor per gesture plus the same full natural intervals
    # as A. Repeating an image must not give it extra peers or votes.
    torch = engine.torch
    is_anchor = torch.ones(len(y), device=x.device, dtype=torch.bool)
    is_anchor[1:] = (y[1:] == 0) | (groups[1:] != groups[:-1])
    ref, w, rest, reliability, rest_w = base_weighting(x[is_anchor], y[is_anchor], groups[is_anchor])
    idx = is_anchor.long().cumsum(0) - 1
    # The anchor receives at least half its event mass. The remaining
    # images share the other half. Natural samples retain the old weights.
    multiplicity = (idx[:, None] == idx[None, :]).sum(1)
    fraction = torch.where(multiplicity == 1, 1., torch.where(
        is_anchor, .5, .5 / (multiplicity-1).clamp_min(1)))
    weights = w[idx] * fraction
    for role in range(3):
        require(abs(weights[y == role].sum().item()-1.) < .0001)
    for g in groups[y != 0].unique():
        group = groups == g
        require(is_anchor[group].sum().item() == 1)
        require((weights[group].sum()-w[idx[group][0]]).abs().item() < .00001)
    return ref, weights, rest[idx], reliability[idx], rest_w[idx]


def exchange(pipe, offline):
    def send(data):
        written = D()
        buffer = (c.c_ubyte * len(data)).from_buffer(data) if isinstance(data, bytearray) else data
        require(kernel.WriteFile(pipe, buffer, len(data), c.byref(written), None)
                and written.value == len(data))

    def read(buf):
        target = (c.c_ubyte * len(buf)).from_buffer(buf)
        n, offset = D(), 0
        while offset != len(buf):
            require(kernel.ReadFile(pipe, c.byref(target, offset), len(buf)-offset, c.byref(n), None)
                    and n.value)
            offset += n.value

    def fields(fmt):
        data = bytearray(struct.calcsize(fmt))
        read(data)
        return struct.unpack(fmt, data)

    def image():
        buf = bytearray(65536)
        try:
            read(buf)
            a = np.frombuffer(buf, dtype="<f4").reshape(2, 64, 128)
            require(np.isfinite(a).all() and np.abs(a).max() <= 3 and np.ptp(a, axis=(1, 2)).min() >= .1)
            return torch.from_numpy(a).to(device)
        finally:
            c.memset((c.c_ubyte * len(buf)).from_buffer(buf), 0, len(buf))

    engine.load()
    np, torch, device = engine.np, engine.torch, engine.device
    send(struct.pack("<4sIQ", b"PFH1", 1 if offline else 2, os.getpid()))
    marker, n, kind = fields("<4sII")
    require(marker == b"PAIR" and 9 <= n <= 816 and kind in (0, 1, 2))
    frames, labels, groups, available = [], [], [], []
    seen = {}
    for _ in range(n):
        group, role, valid = fields("<III")
        require(group < 78 and role == (0, 2, 1, 1, 2, 0, 2, 1, 2, 1, 0, 1, 2)[group % 13] and valid in (0, 1))
        require(not groups or group >= groups[-1])
        if group not in seen:
            seen[group] = [role, 0]
        require(seen[group][0] == role)
        seen[group][1] += 1
        frames.append(image())
        groups.append(group)
        labels.append(role)
        available.append(valid != 0)
    require(all(3 <= count <= 48 if group == 0 else 1 <= count <= (5 if kind == 2 else 1) for group, count in seen.values()))
    require(1 <= sum(y == 0 for y, _ in seen.values()) <= 12 and
            all(3 <= sum(y == role for y, _ in seen.values()) <= 24 for role in (1, 2)))
    if kind == 2:
        engine.weights_and_targets = event_weights
    x = torch.stack(frames)
    frames.clear()
    model, baseline, reliability = train(x, torch.tensor(labels, device=device),
                                         torch.tensor(groups, device=device),
                                         torch.tensor(available, device=device))
    torch.cuda.synchronize()
    model_bytes = export(model)
    try:
        peak = (torch.cuda.max_memory_allocated() + 1048575) // 1048576 if offline else 0
        lowered = int((reliability < .5).sum().item()) if offline else 0
        send(struct.pack("<4sIIIIII", b"ONNX", len(model_bytes), engine.STEPS, 12,
                         int(baseline is not None), peak, lowered))
        send(hashlib.sha256(model_bytes).digest())
        send(model_bytes)
    finally:
        c.memset((c.c_ubyte * len(model_bytes)).from_buffer(model_bytes), 0, len(model_bytes))
    # Model and numeric control frozen. No test label is ever transmitted.
    marker, count = fields("<4sI")
    require(marker == b"TEST" and 5 <= count <= 300)
    with torch.inference_mode():
        hold = torch.stack([image() for _ in range(count)])
        both = torch.cat((x, hold), dim=0)
        logits = model(both)
        numeric = baseline(both) if baseline is not None else torch.zeros_like(logits[:, :3])
        weights = torch.zeros(n + count, 1, device=device)
        if offline:
            weights[:n, 0] = reliability
        result = torch.cat((logits, numeric, weights), dim=1)
        require(result.isfinite().all().item() and result.device == device)
        values = result.contiguous().cpu().numpy()
        try:
            send(hashlib.sha256(values).digest())
            send(bytearray(memoryview(values).cast("B")))
        finally:
            values.fill(0)
        for t in (x, hold, both, logits, numeric, result):
            t.zero_()
        for p in model.parameters():
            p.zero_()
    torch.cuda.synchronize()
    send(b"DONE")


def main():
    _, name, parent, mode = sys.argv
    require(mode in ("pattern", "once") and re.fullmatch(r"rpfit-[0-9a-f]{32}", name))
    pipe = P(kernel.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
    require(pipe.value != P(-1).value)
    try:
        pid = D()
        require(kernel.GetNamedPipeServerProcessId(pipe, c.byref(pid)) and pid.value == int(parent))
        if mode == "pattern":
            require(Path.cwd().name == "generated-fit" and Path(__file__).parent.name == "check")
            import traceback
            with open("fixture-errors.txt", "a", encoding="utf-8") as diagnostics:
                try:
                    exchange(pipe, True)
                except Exception:
                    traceback.print_exc(file=diagnostics)
                    raise
        else:
            require(Path.cwd().name == "fit" and Path(__file__).parent.name == "once")
            exchange(pipe, False)
    finally:
        kernel.CloseHandle(pipe)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        # Only a generated run may expose an error trace.
        if len(sys.argv) == 4 and sys.argv[3] == "pattern":
            import traceback
            traceback.print_exc()
        sys.exit(74)
