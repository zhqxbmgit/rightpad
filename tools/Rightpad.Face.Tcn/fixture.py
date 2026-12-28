"""Offline-only training; accepts no file, stream, sample or checkpoint argument."""
import hashlib
import json
import os
from pathlib import Path
import re
import struct
import sys
import time

ROOT = Path(r"C:\rightpad-artifacts\test-results")
BASE = ROOT / r"20261227-face-binocular-env-r1\venv\Lib\site-packages"
SOURCE = Path(r"C:\rightpad\tools\Rightpad.Face.Tcn")
WORK = Path.cwd()
DEST = WORK.parent / "candidate" / "check"
LOG = WORK.parent / "evidence"
if not (sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode and __debug__
        and sys.version_info[:3] == (3, 14, 6) and sys.argv[1:] in (["--development"], ["--heldout"])
        and Path(__file__).resolve() == SOURCE / "fixture.py"
        and WORK.name == "scratch" and WORK.parent.parent == ROOT
        and re.fullmatch(r"20261228-face-tcn-r[1-9][0-9]*", WORK.parent.name)
        and all(p.resolve(strict=True) == p for p in (WORK, DEST, LOG, BASE, SOURCE))):
    raise SystemExit(64)


def isolate(event, args):
    if event in ("os.system", "subprocess.Popen", "socket.connect", "socket.bind"):
        raise PermissionError(event)
    if event == "open" and isinstance(args[0], (str, bytes)):
        p = Path(os.fsdecode(args[0])).absolute()
        if args[2] & (os.O_WRONLY | os.O_RDWR | os.O_CREAT | os.O_TRUNC):
            if not (p.is_relative_to(WORK) or p.parent in (LOG, DEST) or p.name == "nul"):
                raise PermissionError("training directory")
        elif p.suffix.lower() in (".onnx", ".npy", ".npz", ".pt", ".ckpt", ".pth", ".safetensors"):
            raise PermissionError("no external model or sample")


sys.addaudithook(isolate)
os.environ.update(TEMP=str(WORK), TMP=str(WORK), XDG_CACHE_HOME=str(WORK), TORCH_HOME=str(WORK),
                  TORCHINDUCTOR_CACHE_DIR=str(WORK), CUDA_CACHE_DISABLE="1",
                  CUDA_VISIBLE_DEVICES="0", NVIDIA_TF32_OVERRIDE="0", CUBLAS_WORKSPACE_CONFIG=":4096:8",
                  OMP_NUM_THREADS="1", MKL_NUM_THREADS="1", OPENBLAS_NUM_THREADS="1")
sys.path.extend([str(BASE), str(SOURCE)])
import numpy as np
import torch
import onnx
import patterns as pattern
import model
import pilot
assert torch.__version__ == "2.14.1+cu130" and np.__version__ == "2.5.5" and onnx.__version__ == "1.24.0"
assert all(Path(m.__file__).resolve().is_relative_to(BASE) for m in (torch, onnx, np))
assert all(Path(m.__file__).resolve().parent == SOURCE for m in (pattern, model, pilot))
torch.set_num_threads(1)
torch.set_num_interop_threads(1)
assert torch.cuda.is_available() and torch.cuda.device_count() == 1 and "4080 SUPER" in torch.cuda.get_device_name(0)
torch.backends.cudnn.benchmark = False
torch.use_deterministic_algorithms(True)
torch.manual_seed(143)
device = torch.device("cuda:0")


def digest(data):
    return hashlib.sha256(data).hexdigest().upper()


def write(where, raw):
    with where.open("xb") as stream:
        stream.write(raw)
    return digest(raw)


def times(rows):
    return torch.tensor([r[5] for r in rows], device=device, dtype=torch.float)


def codebook(tensor):
    return {digest(x.numpy().tobytes()) for x in tensor.cpu()}


@torch.no_grad()
def predict(images, dt, eye, tcn):
    visible = model.encode(eye, images)
    series = model.features(visible[:, :, :24], dt)
    out = tcn(series)
    # A full-clip check against truncated prefixes, and explicit sliding windows.
    for j in (0, 1, 4, 8, 14, images.shape[1]-1):
        short = tcn(series[:, :, :j+15])[:, :, -1]
        window = tcn(series[:, :, j:j+15])[:, :, 0]
        assert (out[:, :, j] - short).abs().max() < .0003
        assert (out[:, :, j] - window).abs().max() < .0003
    return torch.cat((visible, out.transpose(1, 2)), -1).contiguous().cpu().numpy()


def record(stream, title, pixels, reference, intervals, events):
    name = title.encode("ascii")
    stream.write(struct.pack("<16sII", name, len(pixels), len(events)))
    for e in events:
        stream.write(struct.pack("<iiii", *e))
    for pic, t, ref in zip(pixels.cpu().numpy(), intervals, reference, strict=True):
        stream.write(struct.pack("<I", t))
        stream.write(pic.astype("<i2", copy=False).tobytes())
        stream.write(ref.astype("<f4", copy=False).tobytes())


start = time.monotonic()
# Asymmetric blinking and transient weakening during a hold are important
# negative examples. Reserve separate sessions for both, never exact frames.
inputs, train = pattern.build(torch, device, 1301, 16, pattern.CASES + pattern.STRESS, True)
labels = torch.tensor([r[3] for r in train], device=device, dtype=torch.long)
assert set(labels.unique().tolist()) == set(range(7))
print("TRAIN procedural paired sequences only", tuple(inputs.shape), flush=True)
eye, tcn, report = model.fit(inputs, labels, times(train), device)
train_hashes = codebook(inputs)
del inputs
report.update(device=torch.cuda.get_device_name(0), trainClips=len(train), trainingSeconds=time.monotonic()-start)
assert len(train_hashes) == len(train)
print("PASS paired CNN and dilated TCN cuda gradients and updates", report, flush=True)
for kind, net in (("image", eye), ("time", tcn)):
    raw = model.export(net, kind)
    report[kind+"Digest"] = write(DEST / (kind+".onnx"), raw)

final = sys.argv[1] == "--heldout"
samples, rows = pattern.build(torch, device, 372191 if final else 106021, 4,
                             pattern.CASES + pattern.STRESS, False)
assert set(r[0] for r in train).isdisjoint(r[0] for r in rows)
assert train_hashes.isdisjoint(codebook(samples))
values = predict(samples, times(rows), eye, tcn)
direction = pattern.direction_pair(torch, device)
dt = torch.full((4, 15), 22000., device=device)
dt[:, 0] = 0
contrast = predict(direction, dt, eye, tcn)
decisions = contrast[:, -1, -7:].argmax(1).tolist()
assert all(torch.equal(direction[i, -1], direction[i+1, -1]) for i in (0, 2))
print("DIRECTION equal last image, entering / leaving", decisions, flush=True)
print("PASS prefix equivalence, disjoint whole clips, sliding windows", flush=True)
checks = DEST / "drawings.bin"
with checks.open("xb") as stream:
    stream.write(struct.pack("<8sI", b"RPTCN01!", len(rows)+4))
    for pixels, ref, row in zip(samples, values, rows, strict=True):
        record(stream, row[1], pixels, ref, row[5], row[4])
    for i, title in enumerate(("enterL", "exitL", "enterR", "exitR")):
        record(stream, title, direction[i], contrast[i], [0]+[22000]*14, [])
report.update(holdout=final, checkClips=len(rows), direction=decisions,
              drawingsDigest=digest(checks.read_bytes()), peakMiB=torch.cuda.max_memory_allocated()//1048576)
if final:
    # Never use either validation set for training. This independent draw
    # tests the release logic after the initial check became a regression.
    extra, independent = pattern.build(torch,device,805741,4,pattern.CASES+pattern.STRESS,False)
    assert (train_hashes | codebook(samples)).isdisjoint(codebook(extra))
    frozen = predict(extra,times(independent),eye,tcn)
    more = DEST / "blinddrawings.bin"
    with more.open("xb") as stream:
        stream.write(struct.pack("<8sI", b"RPTCN01!",len(independent)))
        for pixels,ref,row in zip(extra,frozen,independent,strict=True):
            record(stream,row[1],pixels,ref,row[5],row[4])
    report["blinddrawingsDigest"] = digest(more.read_bytes())
second, sequence, guided, oracle, pilot_report = pilot.rehearse(device, final)
report["pilot"] = pilot_report
for kind, net in (("image", second), ("time", sequence)):
    report["guide"+kind+"Digest"] = write(DEST / ("guide"+kind+".onnx"), model.export(net, kind))
delta = torch.full((8,144),25000.,device=device)
delta[:,0]=0
guided_ref = predict(guided, delta, second, sequence)
examples = DEST / "guidedrawings.bin"
with examples.open("xb") as stream:
    stream.write(struct.pack("<8sI", b"RPTCN01!",8))
    for title,pixels,ref,events in zip(pilot.ORDER[2],guided,guided_ref,oracle,strict=True):
        record(stream,title,pixels,ref,[0]+[25000]*143,events)
report["guidedrawingsDigest"] = digest(examples.read_bytes())
report["peakMiB"] = torch.cuda.max_memory_allocated()//1048576
write(LOG/"learning.json", json.dumps(report, allow_nan=False, indent=2).encode())
print("PASS frozen fixture only, ONNX encoder and causal phase graphs", flush=True)
