"""Offline fixture. Only the task's procedurally generated patterns are accepted."""
import hashlib
import json
import os
from pathlib import Path
import re
import sys
import time

import numpy as np
import onnx
import torch
from torch import nn
from torch.nn import functional as F

FORMAT = "rp-synthetic-v1"
PREPROCESS = "tail4k-bgra-upright1920-ccw22-v1|anatomical-LR|128x64|1.5w|gray601|zclip3"
CLASSES = "none,left,right|relaxed"
POLICY = "rest80-veto20-action75-margin55-rearm2-age100-v1"
META = dict(Format=FORMAT, Preprocess=PREPROCESS, Classes=CLASSES, Policy=POLICY)
SEED = 92743
DEVICE = torch.device("cuda:0")


def check(condition, reason):
    if not condition:
        raise RuntimeError(reason)


def write_json(path, value):
    with path.open("x", encoding="utf-8") as dest:
        json.dump(value, dest, indent=2, allow_nan=False)


def read_fixture(evidence):
    index = evidence / "patterns.json"
    file = evidence / "patterns.f32"
    check(index.stat().st_size < 200_000 and file.stat().st_size == 359 * 2 * 64 * 128 * 4, "fixture size")
    meta = json.loads(index.read_text(encoding="utf-8"))
    check(all(meta[k] == v for k, v in META.items()), "preprocessing or output contract")
    rows = meta["Rows"]
    check(len(rows) == 320 and meta["Probes"] == 39, "fixture count")
    for i, row in enumerate(rows):
        check((row["Event"], row["Session"], row["Scene"]) == (i, i // 20, i // 4), "event grouping")
        check(row["Split"] == ("train" if row["Session"] < 12 else "check"), "session leaked")
    x = np.fromfile(file, dtype="<f4").reshape(-1, 2, 64, 128)
    check(hashlib.sha256(x).hexdigest().upper() == meta["Sha256"], "pattern digest")
    check(np.isfinite(x).all() and np.abs(x).max() <= 3 and np.std(x, axis=(2, 3)).min() > .1, "image")
    train = [r["Event"] for r in rows if r["Split"] == "train"]
    test = [r["Event"] for r in rows if r["Split"] == "check"]
    seen = {hashlib.sha256(x[i]).digest() for i in train}
    check(not any(hashlib.sha256(x[i]).digest() in seen for i in test), "duplicate across sessions")
    return torch.from_numpy(x), rows, train, test, meta["Sha256"]


class BothEyes(nn.Module):
    def __init__(self):
        super().__init__()
        self.shared = nn.Sequential(
            nn.Conv2d(1, 8, 5, stride=2, padding=2), nn.ReLU(),
            nn.Conv2d(8, 12, 3, stride=2, padding=1), nn.ReLU(),
            nn.Conv2d(12, 16, 3, stride=2, padding=1), nn.ReLU(),
            nn.AvgPool2d(2), nn.Flatten(), nn.Linear(16 * 4 * 8, 32), nn.ReLU(),
        )
        self.head = nn.Sequential(nn.Linear(96, 24), nn.ReLU(), nn.Linear(24, 4))

    def forward(self, eyes):
        # One shared encoder. No prompt, timing, event ID, numeric control or file metadata.
        features = self.shared(eyes.reshape(-1, 1, 64, 128)).reshape(-1, 2, 32)
        left, right = features[:, 0], features[:, 1]
        return self.head(torch.cat((left, right, left - right), dim=1))


def fit(images, rows, train):
    model = BothEyes().to(DEVICE)
    x = images[train].to(DEVICE)
    y = torch.tensor([rows[i]["Label"] for i in train], device=DEVICE)
    rest = torch.tensor([rows[i]["Relaxed"] for i in train], dtype=torch.float32, device=DEVICE)
    check(all(t.device == DEVICE for t in [x, y, rest, *model.parameters()]), "not training on CUDA")
    optimizer = torch.optim.AdamW(model.parameters(), lr=.002, weight_decay=.005)
    before = [p.detach().clone() for p in model.parameters()]
    start, finish = torch.cuda.Event(enable_timing=True), torch.cuda.Event(enable_timing=True)
    start.record()
    steps = 0
    first = None
    for _ in range(18):
        for group in torch.randperm(len(train), device=DEVICE).split(30):
            optimizer.zero_grad(set_to_none=True)
            result = model(x[group])
            loss = F.cross_entropy(result[:, :3], y[group]) + .6 * F.binary_cross_entropy_with_logits(
                result[:, 3], rest[group])
            loss.backward()
            if steps == 0:
                check(result.is_cuda and loss.is_cuda and all(
                    p.grad is not None and p.grad.device == DEVICE for p in model.parameters()), "device mismatch")
                first = (loss.item(), model.shared[0].weight.grad.norm().item())
            optimizer.step()
            steps += 1
    finish.record()
    torch.cuda.synchronize()
    deltas = [(a - b.detach()).abs().amax().item() for a, b in zip(before, model.parameters())]
    check(first[1] > 0 and np.isfinite(deltas).all() and min(deltas) > 0 and loss.isfinite().item(), "no update")
    details = dict(Steps=steps, Parameters=sum(p.numel() for p in model.parameters()),
                   Device=str(x.device), Forward=str(result.device), Loss=str(loss.device),
                   ConvGradient=str(model.shared[0].weight.grad.device), FirstGradientNorm=first[1],
                   FirstBatchLoss=first[0], LastBatchLoss=loss.item(), UpdatesPerTensor=deltas,
                   TrainStreamMs=start.elapsed_time(finish))
    return model.eval(), details


def numeric_control(rows, train, test):
    """Multinomial logistic regression, L2 penalty. Missing measurements never filter CNN rows."""
    def features(ids):
        valid = [i for i in ids if rows[i]["Numeric"] is not None]
        diff = torch.tensor([[rows[i]["Numeric"][s] for s in ("Left", "Right")] for i in valid],
                            device=DEVICE)
        signed = diff[:, :1] - diff[:, 1:]
        return valid, torch.cat((diff, signed, signed.abs()), 1)

    fit_ids, x = features(train)
    mean, std = x.mean(0), x.std(0).clamp_min(1e-6)
    x = (x - mean) / std
    labels = torch.tensor([rows[i]["Label"] for i in fit_ids], device=DEVICE)
    target = F.one_hot(labels, 3).float()
    w = torch.zeros(4, 3, device=DEVICE)
    b = torch.zeros(3, device=DEVICE)
    for _ in range(450):
        error = ((x @ w + b).softmax(1) - target) / x.shape[0]
        w -= .25 * (x.T @ error + .003 * w)
        b -= .25 * error.sum(0)
    valid, z = features(test)
    predicted = (((z - mean) / std) @ w + b).argmax(1).tolist()
    return dict(Method="softmax-L2", Device=str(w.device), Train=len(fit_ids), TrainMissing=len(train)-len(fit_ids),
                Check=len(valid), CheckMissing=len(test)-len(valid),
                Matrix=confusion(rows, valid, predicted), AvailableIds=valid)


def confusion(rows, ids, predicted):
    result = [[0] * 3 for _ in range(3)]
    for i, pred in zip(ids, predicted, strict=True):
        result[rows[i]["Label"]][pred] += 1
    return result



def export(model, example, candidate, evidence):
    file = candidate / "synthetic.onnx"
    check(not file.exists(), "model exists")
    with torch.no_grad():
        program = torch.onnx.export(model, (example,), dynamo=True, opset_version=20,
                                    input_names=["eyes"], output_names=["logits"],
                                    external_data=False, verbose=False)
        program.save(file, external_data=False)
    graph = onnx.load(file, load_external_data=False)
    check(not any(t.external_data for t in graph.graph.initializer), "external weights")
    check(all(op.domain in ("", "ai.onnx") for op in graph.graph.node), "nonstandard operators")
    onnx.helper.set_model_props(graph, META)
    onnx.checker.check_model(graph, full_check=True)
    onnx.save(graph, file)
    digest = hashlib.sha256(file.read_bytes()).hexdigest().upper()
    write_json(candidate / "model.json", {**META, "Sha256": digest})

    # Deliberately incompatible fixtures, separate from the runnable candidate.
    # Valid ONNX files, so the C# contract checks have to reject them.
    for name, shape in (("wrong-shape", [1, 1, 64, 128]), ("wrong-version", [1, 2, 64, 128])):
        input_node = onnx.helper.make_tensor_value_info("eyes", onnx.TensorProto.FLOAT, shape)
        result = onnx.helper.make_tensor_value_info("logits", onnx.TensorProto.FLOAT, [1, 4])
        values = onnx.helper.make_tensor("constant", onnx.TensorProto.FLOAT, [1, 4], [0.] * 4)
        const = onnx.helper.make_node("Constant", [], ["logits"], value=values)
        bad = onnx.helper.make_model(onnx.helper.make_graph([const], name, [input_node], [result]),
                                     opset_imports=[onnx.helper.make_opsetid("", 20)], ir_version=10)
        onnx.helper.set_model_props(bad, META if name == "wrong-shape" else {**META, "Format": "obsolete"})
        onnx.checker.check_model(bad)
        onnx.save(bad, evidence / (name + ".onnx"))
    return digest


def decide(scores):
    n, l, r, relax = scores
    if n >= .80 and relax >= .80:
        return "Rest"
    if n >= .80 and relax <= .20:
        return "Veto"
    if relax <= .20:
        if l >= .75 and l - max(n, r) >= .55:
            return "Left"
        if r >= .75 and r - max(n, l) >= .55:
            return "Right"
    return "Reject"


def reference(model, images, rows, test, digest, patterns_hash, evidence):
    with torch.inference_mode():
        logits = model(images.to(DEVICE))
        check(logits.device == DEVICE and logits.isfinite().all().item(), "CUDA reference")
        values = torch.cat((logits[:, :3].softmax(1), logits[:, 3:].sigmoid()), dim=1).tolist()
    labels = [decide(row) for row in values]
    check(labels[test[0]:test[0] + 4] == ["Rest", "Left", "Right", "Veto"], "anchor labels")
    reject = labels.index("Reject", len(rows))
    # Frozen stream covers hold, reopening, blink, conflict, rejection and re-arming.
    codes = [0, 0, 2, 2, 2, 0, 0, 1, 1, 3, 1, 0, 0, 2, 1, 2, 0, 0, 3, 2, 0, 0, 1, -1, 1, 0, 0, 2, 0]
    indices = [test[0] + n if n >= 0 else reject for n in codes]
    lights = []
    previous = "None"
    for t, i in enumerate(indices):
        current = labels[i]
        fresh = t >= 2 and all(labels[j] == "Rest" for j in indices[t-2:t])
        previous = current if current in ("Left", "Right") and (fresh or current == previous) else "None"
        lights.append(previous)
    write_json(evidence / "reference.json", dict(Model=digest, Patterns=patterns_hash, Scores=values,
                                               Decisions=labels, Stream=indices, Lamps=lights))
    return dict(Train=len(rows)-len(test), Check=len(test),
                Matrix=confusion(rows, test, logits[test, :3].argmax(1).tolist()),
                Decisions={label: sum(labels[i] == label for i in test)
                           for label in ["Rest", "Left", "Right", "Veto", "Reject"]},
                ProbeRejections=labels[len(rows):].count("Reject"), LampFrames=len(lights))


def main():
    check(len(sys.argv) == 2 and re.fullmatch(r"[0-9]{8}-face-binocular-r[1-9][0-9]*", sys.argv[1]),
          "dedicated synthetic task required")
    root = Path(r"C:\rightpad-artifacts\test-results") / sys.argv[1]
    candidate, evidence = root / "candidate", root / "evidence"
    check(all(p.resolve(strict=True) == p for p in (root, candidate, evidence)), "redirected task")
    check(sys.prefix != sys.base_prefix and torch.__version__ == "2.14.1+cu130", "isolated CUDA PyTorch required")
    torch.set_num_threads(1)
    torch.set_num_interop_threads(1)
    check(torch.cuda.is_available() and "4080 SUPER" in torch.cuda.get_device_name(0), "RTX 4080 SUPER required")
    torch.manual_seed(SEED)
    check(os.environ.get("NVIDIA_TF32_OVERRIDE") == "0", "missing process-local precision setting")
    torch.backends.cudnn.benchmark = False
    torch.use_deterministic_algorithms(True)
    torch.cuda.reset_peak_memory_stats()
    versions = dict(Python=sys.version, NumPy=np.__version__, Torch=torch.__version__, Onnx=onnx.__version__,
                    CUDA=torch.version.cuda, CuDNN=torch.backends.cudnn.version(), GPU=torch.cuda.get_device_name(0))
    print(versions)
    before = time.perf_counter()
    images, rows, train, test, pattern_digest = read_fixture(evidence)
    model, stats = fit(images, rows, train)
    print("CUDA gradient and update", stats)
    digest = export(model, images[:1].to(DEVICE), candidate, evidence)
    cnn = reference(model, images, rows, test, digest, pattern_digest, evidence)
    control = numeric_control(rows, train, test)
    torch.cuda.synchronize()
    report = dict(Versions=versions, PID=os.getpid(), Seed=SEED, Hash=digest, Fit=stats, CNN=cnn,
                  Numeric=control, PeakAllocatedBytes=torch.cuda.max_memory_allocated(),
                  PeakReservedBytes=torch.cuda.max_memory_reserved(), DurationSec=time.perf_counter() - before)
    write_json(evidence / "training.json", report)
    print("PASS frozen synthetic ONNX", digest, cnn, "numeric control", control["Matrix"])


if __name__ == "__main__":
    main()
