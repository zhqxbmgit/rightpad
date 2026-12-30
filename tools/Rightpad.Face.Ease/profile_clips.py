"""CPU diagnostics on the two teaching rounds only. One aggregate line per cue."""
import os
from pathlib import Path
import struct
import sys

here = Path(__file__).resolve().parent
base = Path(r"C:\rightpad-artifacts\test-results\20261227-face-binocular-env-r1\venv\Lib\site-packages")


def require(ok):
    if not ok:
        raise ValueError("offline overview")


def main():
    require(len(sys.argv) == 1 and sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode
            and sys.version_info[:3] == (3, 14, 6) and base.resolve(strict=True) == base
            and here.name in ("check", "once") and Path.cwd() == here.parent.parent/"scratch"
            and os.environ.get("CUDA_VISIBLE_DEVICES") == "-1")
    os.environ.update(OMP_NUM_THREADS="1", MKL_NUM_THREADS="1", OPENBLAS_NUM_THREADS="1")
    sys.path.extend([str(base),str(here)])

    def isolate(event,args):
        if event in ("os.system","subprocess.Popen","socket.connect","socket.bind"):
            raise PermissionError(event)
    sys.addaudithook(isolate)
    import torch
    import alignment
    require(Path(alignment.__file__).resolve().parent == here and torch.__version__ == "2.14.1+cu130")
    torch.set_num_threads(1)
    torch.set_num_interop_threads(1)

    def block(event,args):
        if event == "open" and args[2] & (os.O_WRONLY | os.O_RDWR | os.O_CREAT | os.O_TRUNC):
            raise PermissionError(event)
        if event in ("os.mkdir","os.remove","os.rename","os.link","os.symlink"):
            raise PermissionError(event)
    sys.addaudithook(block)
    source = sys.stdin.buffer
    rows, times = [], []
    for group, name in enumerate(alignment.ORDER[0]+alignment.ORDER[1]):
        g,n = struct.unpack("<ii",source.read(8))
        require(g == group and 72 <= n <= 256)
        t = struct.unpack(f"<{n}i",source.read(n*4))
        require(t[0]>0 and t[-1]<3600000 and all(0<b-a<100000 for a,b in zip((0,)+t,t+(3600000,))))
        lead,end = (sum(i<at for i in t) for at in (600000,2900000))
        pixels = bytearray(n*65536)
        require(source.readinto(pixels)==len(pixels))
        image = torch.frombuffer(pixels,dtype=torch.float32).view(n,2,64,128)
        require(image.abs().max()<=3)
        rows.append((name,alignment.changes(image,lead),lead,end))
        image.zero_()
        times.append(t)
    require(source.read(1)==b'')
    if here.name=="check":
        # Controlled short gestures with one weaker direction, then unreliable
        # controls, half coverage, reversed order and bilateral motion.
        fake=[]
        eye=torch.eye(2)
        for name in alignment.ORDER[0]+alignment.ORDER[1]:
            x=torch.zeros(100,2)
            if name in ("LL","RR","LR","RL"):
                for a,letter in zip((22,59),name):
                    j="LR".index(letter)
                    x[a-1:a+12,j]=.2
                    x[a:a+11,j]=[.95,.60][j]
            fake.append((name,x,12,85))
        scales=alignment.reference(fake,eye)
        require(scales[0]==1 and abs(scales[1]-.60)<.001)
        require(alignment.assign(*fake[5],eye) is None)
        require(alignment.assign(*fake[5],eye/torch.tensor(scales)) is not None)
        require(alignment.reference(fake[:8],eye)==[1,1])
        fake[3][1][20:32]=.7
        require(alignment.reference(fake,eye)==[1,1])
        require(not alignment.supported(("RL",*fake[6][1:]),eye,[0,0]))
        fake[6][1][:,1]=fake[6][1].max(1).values
        require(not alignment.supported(fake[6],eye,[0,0]))
        h=fake[2]
        h[1][20:41,1]=.25
        h[1][24:39,1]=.67
        h[1][28:39,1]=1.
        before=alignment.assign(*h,eye)
        os.environ["RIGHTPAD_EASE_RECIPE"]="onset"
        after=alignment.assign(*h,eye)
        require(before[24]==6 and after[24]==2 and (after[28:]==before[28:]).all())
        h[1][24:28,0]=.36
        require((alignment.assign(*h,eye)==before).all())
        os.environ["RIGHTPAD_EASE_RECIPE"]="quiet"
        h[1][:12,1]=.15
        h[1][15:20,1]=.20
        require((alignment.assign(*h,eye)[15:20]==0).all())
        os.environ["RIGHTPAD_EASE_RECIPE"]="paired"
    basis = alignment.original.anchors(rows)
    if basis is None:
        print("PROFILE no-paired-anchors")
        return
    calibrated=alignment.anchors(rows)
    for i, (name,x,lead,end) in enumerate(rows):
        score = x @ basis
        mag = score.max(1).values
        accepted = alignment.original.assign(name,x,lead,end,basis) is not None
        revised = alignment.assign(name,x,lead,end,calibrated) is not None
        strongest = score[lead:end].max(0).values
        spans = []
        for a,b in alignment.runs(mag>.30):
            if b<=lead or a>=end:
                continue
            peak = mag[a:b].max()
            k = int(score[a:b].mean(0).argmax())
            core = int((mag[a:b]>=peak*.8).sum())
            strong = int((mag[a:b]>.52).sum())
            means = score[a:b].mean(0)
            spans.append(f"{'LR'[k]}{(times[i][a]-600000)//1000}+{(times[i][b]-times[i][a])//1000}"
                         f"={peak:.2f}/{(means[k]-means[1-k]):.2f}/{strong}/{core}")
        print(f"PROFILE {i} {name} ok={int(accepted)}->{int(revised)} quiet={mag[:lead].max():.2f}/{mag[end:].max():.2f}"
              f" peaks={strongest[0]:.2f}/{strongest[1]:.2f} " + " ".join(spans[:6]))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        if here.name == "check":
            raise
        sys.exit(74)
