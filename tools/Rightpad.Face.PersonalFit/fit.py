"""One local session. All examples, exported weights and predictions use the pipe."""
import ctypes as c
import hashlib
import os
from pathlib import Path
import re
import struct
import sys

BASE = Path(r"C:\rightpad-artifacts\test-results\20261227-face-binocular-env-r1\venv\Lib\site-packages")
META = dict(Format="rp-fit-1",
            Preprocess="tail4k-bgra-upright1920-ccw22-v1|anatomical-LR|128x64|1.5w|gray601|zclip3",
            Classes="none,left,right|typical-natural", Policy="paired-cpu-v1")
STEPS = 150
kernel = c.WinDLL("kernel32", use_last_error=True)
P, D = c.c_void_p, c.c_uint32
kernel.CreateFileW.restype = P
kernel.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]


def require(ok):
    if not ok:
        raise ValueError("fit contract")


def load():
    global np, onnx, torch, nn, F, device
    require(sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode
            and sys.version_info[:3] == (3, 14, 6) and c.sizeof(P) == 8
            and BASE.resolve(strict=True) == BASE)
    work = str(Path.cwd())
    os.environ.update(TEMP=work, TMP=work, XDG_CACHE_HOME=work, TORCH_HOME=work,
                      TORCHINDUCTOR_CACHE_DIR=work, CUDA_CACHE_DISABLE="1",
                      CUDA_VISIBLE_DEVICES="0", NVIDIA_TF32_OVERRIDE="0",
                      CUBLAS_WORKSPACE_CONFIG=":4096:8", OMP_NUM_THREADS="1",
                      MKL_NUM_THREADS="1", OPENBLAS_NUM_THREADS="1")
    sys.path.append(str(BASE))

    def isolate(event, args):
        if event in ("os.system", "subprocess.Popen", "socket.connect", "socket.bind"):
            raise PermissionError(event)

    sys.addaudithook(isolate)
    import numpy as np
    import onnx
    import torch
    from torch import nn
    from torch.nn import functional as F
    require(torch.__version__ == "2.14.1+cu130" and np.__version__ == "2.5.5"
            and onnx.__version__ == "1.24.0" and all(
                Path(m.__file__).resolve().is_relative_to(BASE) for m in (torch, np, onnx)))
    torch.set_num_threads(1)
    torch.set_num_interop_threads(1)
    device = torch.device("cuda:0")
    require(torch.cuda.is_available() and torch.cuda.device_count() == 1 and
            "4080 SUPER" in torch.cuda.get_device_name(0))
    torch.backends.cudnn.benchmark = False
    torch.use_deterministic_algorithms(True)
    torch.manual_seed(62149)
    torch.cuda.reset_peak_memory_stats()
    # None of the operations below requires a file. Apply before the first
    # byte of the training set is accepted. No checkpoints or debug dumps.
    def no_writes(event, args):
        if event == "open" and (args[2] & (os.O_WRONLY | os.O_RDWR | os.O_CREAT | os.O_TRUNC)):
            raise PermissionError("no output files")
        if event in ("os.mkdir", "os.remove", "os.rename", "os.link", "os.symlink"):
            raise PermissionError("no output files")

    sys.addaudithook(no_writes)


def network():
    class Paired(nn.Module):
        def __init__(self):
            super().__init__()
            self.first = nn.Conv2d(1, 8, 5, 2, 2)
            self.second = nn.Conv2d(8, 12, 3, 2, 1)
            self.third = nn.Conv2d(12, 16, 3, 2, 1)
            self.eye = nn.Linear(512, 32)
            self.join = nn.Linear(96, 24)
            self.head = nn.Linear(24, 4)

        def forward(self, images):
            x = images.reshape(-1, 1, 64, 128)
            x = F.relu(self.first(x))
            x = F.relu(self.second(x))
            x = F.relu(self.third(x))
            x = F.avg_pool2d(x, 2).flatten(1)
            x = F.relu(self.eye(x)).reshape(-1, 2, 32)
            left, right = x[:, 0], x[:, 1]
            return self.head(F.relu(self.join(torch.cat((left, right, left-right), dim=1))))

    return Paired().to(device)


def export(model):
    # Fixed, standard ONNX ops only. A single in-memory protobuf, independent
    # of the training framework's file-based exporter and tracing caches.
    h, tp = onnx.helper, onnx.TensorProto.FLOAT
    nodes, weights = [], []

    def node(op, name, *inputs, **attrs):
        nodes.append(h.make_node(op, inputs, [name], **attrs))
        return name

    def const(name, data):
        weights.append(onnx.numpy_helper.from_array(data, name))
        return name

    def layer(name):
        m = getattr(model, name)
        return [const(name+"_"+k, t.detach().cpu().numpy()) for k, t in m.named_parameters()]

    x = node("Reshape", "flat_batch", "eyes", const("input_shape", np.array([2, 1, 64, 128], np.int64)))
    for name, padding in (("first", 2), ("second", 1), ("third", 1)):
        x = node("Conv", name, x, *layer(name), strides=[2, 2], pads=[padding]*4)
        x = node("Relu", name+"_active", x)
    x = node("AveragePool", "pool", x, kernel_shape=[2, 2], strides=[2, 2])
    x = node("Flatten", "flat", x, axis=1)
    x = node("Gemm", "eye", x, *layer("eye"), transB=1)
    x = node("Relu", "encoded", x)
    left = node("Gather", "left", x, const("first_eye", np.array([0], np.int64)), axis=0)
    right = node("Gather", "right", x, const("second_eye", np.array([1], np.int64)), axis=0)
    delta = node("Sub", "signed", left, right)
    both = node("Concat", "paired", left, right, delta, axis=1)
    x = node("Gemm", "joint", both, *layer("join"), transB=1)
    x = node("Relu", "hidden", x)
    node("Gemm", "logits", x, *layer("head"), transB=1)
    g = h.make_graph(nodes, "local-pair", [h.make_tensor_value_info("eyes", tp, [1, 2, 64, 128])],
                     [h.make_tensor_value_info("logits", tp, [1, 4])], initializer=weights)
    package = h.make_model(g, opset_imports=[h.make_opsetid("", 20)], ir_version=10)
    h.set_model_props(package, META)
    require(all(not t.external_data for t in g.initializer))
    onnx.checker.check_model(package, full_check=True)
    return bytearray(package.SerializeToString())


def overview(x):
    return F.avg_pool2d(x[:, :, 8:56, 12:116], 4)


def features(x, ref):
    change = (overview(x)-ref).abs().mean((2, 3))
    signed = change[:, :1] - change[:, 1:]
    return torch.cat((change, signed, signed.abs()), 1)


def middle(x, axis):
    # Only the lower middle value is needed, never a tied median index.
    return x.sort(dim=axis).values.select(axis, (x.shape[axis]-1)//2)


def weights_and_targets(x, y, groups):
    # Estimate a typical natural pose from training controls only. It is
    # a weak re-arm target, never an assertion that a frame is a blink.
    pooled = overview(x)
    natural = (y == 0)
    ref = middle(pooled[natural], 0)
    change = (pooled-ref).abs().mean((1, 2, 3))
    base = change[natural].median()
    spread = (change[natural]-base).abs().median()
    usual = base + 1.5*spread
    amplitude = (change[~natural].median()-usual).clamp_min(.02)
    far = ((change-usual)/amplitude).clamp(0, 1)
    relax = torch.where(natural, (1.3 - 1.65*far).clamp(.02, .98), .02)
    # Compare against other events, never against a copy of the sample
    # itself. Only reduce influence. Do not change any class or discard a
    # member because the other eye follows, or impose an aperture cutoff.
    pairwise = torch.cdist(pooled.flatten(1), pooled.flatten(1), p=1) / pooled[0].numel()
    reliability = torch.ones(len(x), device=device)
    for side in (1, 2):
        ids = torch.where(y == side)[0]
        peers = pairwise[ids][:, ids].sort(1).values[:, 1:]
        within = middle(peers, 1)
        other = pairwise[ids][:, y == 3-side].sort(1).values[:, :2].mean(1)
        # Blinks can be a small minority of the natural examples. Compare
        # with two close controls too, so a genuine blink need not resemble
        # the median resting pose for its contradictory label to lose weight.
        neutral = pairwise[ids][:, natural].sort(1).values[:, :2].mean(1)
        rival = torch.minimum(other, neutral)
        # Joint agreement and a robust within-class scale, including a
        # nonzero floor for genuine but unusual weak actions.
        reference = torch.minimum(within.median()*1.45 + .01, rival + .01)
        reliability[ids] = (reference / (within + .01)).pow(4).clamp(.04, 1)
    # Equal class budgets. Balance natural events, keep infrequent changes.
    weights = torch.zeros_like(reliability)
    rest_weight = torch.ones_like(reliability)
    for group in groups[natural].unique():
        mask = (groups == group)
        varied = 1 + 4 * far[mask]
        weights[mask] = varied / varied.sum()
        # Sampling for the three-way classifier deliberately favours rare
        # changes. Do not let that sampling bias the weak re-arm target
        # against ordinary gazes. Trust intermediate targets less.
        confidence = .2 + .8*(2*relax[mask]-1).abs()
        rest_weight[mask] = confidence * varied.mean() / varied
    for side in (1, 2):
        weights[y == side] = reliability[y == side]
    for side in (0, 1, 2):
        weights[y == side] /= weights[y == side].sum()
    return ref, weights, relax, reliability, rest_weight


def augment(images):
    # Small changes of crop, contrast and texture. Never swap sides.
    n = images.shape[0]
    def rand(*shape):
        return torch.rand(shape, device=device) * 2 - 1
    scale = 1 + rand(2*n) * .035
    a = torch.zeros(2*n, 2, 3, device=device)
    a[:, 0, 0] = a[:, 1, 1] = scale
    a[:, 0, 2] = rand(2*n) * .046
    a[:, 1, 2] = rand(2*n) * .066
    pair = images.reshape(-1, 1, 64, 128)
    grid = F.affine_grid(a, pair.shape, align_corners=False)
    crop = F.grid_sample(pair, grid, padding_mode="border", align_corners=False)
    view = crop * (1 + rand(2*n, 1, 1, 1) * .12) + rand(2*n, 1, 1, 1)*.04
    view += torch.randn_like(view)*.035
    return view.clamp(-3, 3).reshape_as(images)


def control(x, y, available, weights, ref):
    # Independent multinomial L2 numeric control on the same groups.
    z = features(x[available], ref)
    labels = y[available]
    if labels.unique().numel() != 3:
        return None
    w = weights[available].clone()
    for side in (0, 1, 2):
        w[labels == side] /= w[labels == side].sum()
    w /= w.sum()
    mean = (z * w[:, None]).sum(0)
    std = (((z-mean).square() * w[:, None]).sum(0)).sqrt().clamp_min(1e-5)
    z = (z-mean)/std
    hot = F.one_hot(labels, 3).float()
    beta = torch.zeros(4, 3, device=device)
    b = torch.zeros(3, device=device)
    for _ in range(300):
        error = ((z @ beta + b).softmax(1) - hot) * w[:, None]
        beta -= .25*(z.T @ error + .003*beta)
        b -= .25*error.sum(0)
    return lambda u: ((features(u, ref)-mean)/std) @ beta + b


def train(x, y, groups, available):
    ref, weights, relax, reliability, rest_weight = weights_and_targets(x, y, groups)
    baseline = control(x, y, available, weights, ref)
    model = network()
    params = list(model.parameters())
    before = [p.detach().clone() for p in params]
    require(all(t.device == device for t in [x, y, groups, weights, *params]))
    # Small-batch AdamW without schedulers, graph capture or checkpoints.
    m = [torch.zeros_like(p) for p in params]
    v = [torch.zeros_like(p) for p in params]
    # Reduce how often a disputed example is sampled. Also bound its
    # individual gradient so even a late draw cannot reverse a class.
    strength = reliability.sqrt()
    order = torch.multinomial(weights, STEPS * 32, replacement=True).view(STEPS, 32)
    for step, ids in enumerate(order, start=1):
        model.zero_grad(set_to_none=True)
        view = augment(x[ids])
        scores = model(view)
        error = F.cross_entropy(scores[:, :3], y[ids], label_smoothing=.035, reduction="none")
        auxiliary = F.binary_cross_entropy_with_logits(scores[:, 3], relax[ids], reduction="none")
        error += .55 * rest_weight[ids] * auxiliary
        scale = strength[ids]
        if step > 50:
            # Bound the influence of disputed choices only. No pseudo-labels.
            agreement = scores[:, :3].detach().softmax(1).gather(1, y[ids, None]).flatten()
            scale = scale * torch.where(reliability[ids] < .5, agreement.sqrt().clamp_min(.10), 1.)
        loss = (error * scale).mean()
        loss.backward()
        if step == 1:
            require(scores.device == device and loss.device == device and
                    all(p.grad is not None and p.grad.device == device for p in params)
                    and model.first.weight.grad.norm().item() > 0)
        with torch.no_grad():
            lr = .0018 if step <= 120 else .0006
            for p, avg, sq in zip(params, m, v, strict=True):
                avg.mul_(.9).add_(p.grad, alpha=.1)
                sq.mul_(.999).addcmul_(p.grad, p.grad, value=.001)
                denom = (sq / (1-.999**step)).sqrt().add_(1e-8)
                p.mul_(1-lr*.006).addcdiv_(avg, denom, value=-lr/(1-.9**step))
    require(loss.isfinite().item() and all((a-b.detach()).abs().max().item() > 0
            and b.isfinite().all().item() for a, b in zip(before, params, strict=True)))
    return model.eval(), baseline, reliability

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

    load()
    send(struct.pack("<4sIQ", b"PFH1", 1 if offline else 2, os.getpid()))
    marker, n = fields("<4sI")
    require(marker == b"PAIR" and 9 <= n <= 104)
    frames, labels, groups, available = [], [], [], []
    seen = {}
    for _ in range(n):
        group, role, valid = fields("<III")
        require(group < 13 and role <= 2 and valid in (0, 1))
        if group not in seen:
            seen[group] = [role, 0]
        require(seen[group][0] == role)
        seen[group][1] += 1
        frames.append(image())
        groups.append(group)
        labels.append(role)
        available.append(valid != 0)
    require(all(3 <= count <= 48 if group == 0 else count == 1 for group, count in seen.values()))
    require(1 <= sum(y == 0 for y, _ in seen.values()) <= 2 and
            all(3 <= labels.count(role) <= 4 for role in (1, 2)))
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
        send(struct.pack("<4sIIIIII", b"ONNX", len(model_bytes), STEPS, 12,
                         int(baseline is not None), peak, lowered))
        send(hashlib.sha256(model_bytes).digest())
        send(model_bytes)
    finally:
        c.memset((c.c_ubyte * len(model_bytes)).from_buffer(model_bytes), 0, len(model_bytes))
    # Model and numeric control frozen. No test label is ever transmitted.
    marker, count = fields("<4sI")
    require(marker == b"TEST" and 5 <= count <= 50)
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
