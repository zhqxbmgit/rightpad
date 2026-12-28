"""One local session. All examples, exported weights and predictions use the pipe."""
import ctypes as c
import hashlib
import os
from pathlib import Path
import re
import struct
import sys

BASE = Path(r"C:\rightpad-artifacts\test-results\20261227-face-binocular-env-r1\venv\Lib\site-packages")
HERE = Path(__file__).resolve().parent
kernel = c.WinDLL("kernel32", use_last_error=True)
P, D = c.c_void_p, c.c_uint32
kernel.CreateFileW.restype = P
kernel.CreateFileW.argtypes = [c.c_wchar_p, D, D, P, D, D, P]


def require(ok):
    if not ok:
        raise ValueError("TCN training contract")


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
    sys.path.extend([str(BASE), str(HERE)])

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
    global model, alignment, selection
    import model
    import alignment
    import selection
    require(all(Path(m.__file__).resolve().parent == HERE for m in (model, alignment, selection)))
    # Load optimizer dependencies before any demonstration enters the process.
    torch.optim.AdamW([torch.nn.Parameter(torch.zeros(1,device=device))])
    model.META["Format"]="rp-tcn-memory-1"
    torch.manual_seed(86733)
    # None of the operations below requires a file. Apply before the first
    # byte of the training set is accepted. No checkpoints or debug dumps.
    def no_writes(event, args):
        if event == "open" and (args[2] & (os.O_WRONLY | os.O_RDWR | os.O_CREAT | os.O_TRUNC)):
            raise PermissionError("no output files")
        if event in ("os.mkdir", "os.remove", "os.rename", "os.link", "os.symlink"):
            raise PermissionError("no output files")

    sys.addaudithook(no_writes)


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
    send(struct.pack("<4sIQ", b"TCH1", 1 if offline else 2, os.getpid()))
    marker, n = fields("<4sI")
    require(marker == b"TSEQ" and 0 <= n <= 16)
    groups, rows, times, numbers, timestamps = [], [], [], [], []
    names = alignment.ORDER[0] + alignment.ORDER[1]
    for _ in range(n):
        key, count = fields("<II")
        require(key<16 and key not in numbers and 72<=count<=256)
        numbers.append(key)
        clip = torch.empty((count,2,64,128),device=device)
        ticks = []
        for k in range(count):
            t, = fields("<I")
            require(0 < t < 3600000 and 0<t-(ticks[-1] if k else 0)<100000)
            ticks.append(t)
            clip[k].copy_(image())
        lead = sum(t < 600000 for t in ticks)
        end = sum(t < 2900000 for t in ticks)
        require(3600000-ticks[-1]<100000 and 3<=lead<end<count-2)
        groups.append(clip)
        timestamps.append(ticks)
        times.append(torch.tensor([0]+[b-a for a,b in zip(ticks,ticks[1:])],device=device,dtype=torch.float))
        rows.append((names[key],alignment.changes(clip,lead),lead,end))
    require(fields("<4s")[0]==b"TEND")

    def wipe():
        for x in groups+times:
            x.zero_()
        for _,x,_,_ in rows:
            x.zero_()

    reason, counts, ids, targets = selection.select(rows, timestamps)
    mask = sum(1 << numbers[i] for i in ids)
    weak = sum(int((y==selection.Controls.negative).all()) for y in targets)
    require(weak in (0,counts[1]))
    send(struct.pack("<4s11I",b"SEL3",reason,mask,*counts,weak))
    if reason:
        wipe()
        torch.cuda.synchronize()
        send(b"DONE")
        return
    # Native arrival cadence. Only right-pad the shorter clips. Ignore the
    # padding in both training losses, never stretch frames across gaps.
    pad = torch.nn.utils.rnn.pad_sequence
    images = pad([groups[i] for i in ids],batch_first=True)
    delta = pad([times[i] for i in ids],batch_first=True)
    labels = pad(targets,batch_first=True,padding_value=-100).to(device)
    controls = selection.Controls() if weak else None
    spatial, temporal, _ = model.fit(images,labels,delta,device,small=True,controls=controls)
    torch.cuda.synchronize()
    for role,net in (("image",spatial),("time",temporal)):
        data = bytearray(model.export(net,role))
        try:
            require(1024<=len(data)<=512000)
            send(struct.pack("<4sI",b"GRPH",len(data)))
            send(hashlib.sha256(data).digest())
            send(data)
        finally:
            c.memset((c.c_ubyte*len(data)).from_buffer(data),0,len(data))

    # Return reference logits for complete training clips only. No held-out
    # image, cue or old B output is ever provided to this process.
    with torch.inference_mode():
        refs = []
        for k in ids:
            z = model.encode(spatial,groups[k].unsqueeze(0))
            logits = temporal(model.features(z[:,:,:24],times[k].unsqueeze(0)))
            refs.append(torch.cat((z,logits.transpose(1,2)),-1).squeeze(0))
        result = torch.cat(refs).contiguous()
        require(torch.isfinite(result).all() and result.shape[1]==35)
        values=result.cpu().numpy()
        raw=bytearray(memoryview(values).cast("B"))
        try:
            send(struct.pack("<4sII",b"REFS",mask,len(raw)))
            send(hashlib.sha256(raw).digest())
            send(raw)
        finally:
            values.fill(0)
            c.memset((c.c_ubyte*len(raw)).from_buffer(raw),0,len(raw))
            for x in refs+[result,images,delta,labels,z,logits]:
                x.zero_()
            for net in (spatial,temporal):
                for p in net.parameters():
                    p.zero_()
                    if p.grad is not None:
                        p.grad.zero_()
            wipe()
    torch.cuda.synchronize()
    send(b"DONE")


def main():
    _, name, parent, mode = sys.argv
    require(mode in ("pattern", "once") and re.fullmatch(r"rptcn-[0-9a-f]{32}", name))
    pipe = P(kernel.CreateFileW("\\\\.\\pipe\\" + name, 0xc0000000, 0, None, 3, 0x30000, None))
    require(pipe.value != P(-1).value)
    try:
        pid = D()
        require(kernel.GetNamedPipeServerProcessId(pipe, c.byref(pid)) and pid.value == int(parent))
        if mode == "pattern":
            require(Path.cwd().name == "generated-teach" and Path(__file__).parent.name == "check")
            import traceback
            with open("fixture-errors.txt", "a", encoding="utf-8") as diagnostics:
                try:
                    exchange(pipe, True)
                except Exception:
                    traceback.print_exc(file=diagnostics)
                    raise
        else:
            require(Path.cwd().name == "teach" and Path(__file__).parent.name == "once")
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
