"""Generate a detached procedural motion source for the check directory only."""
from pathlib import Path
import sys
import re
import os

cwd=Path.cwd()
dest=cwd.parent/"candidate"/"check"
source=Path(r"C:\rightpad\tools\Rightpad.Face.Tcn")
base=Path(r"C:\rightpad-artifacts\test-results\20261227-face-binocular-env-r1\venv\Lib\site-packages")
if not (sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode and len(sys.argv)==1 and
        re.fullmatch(r"C:\\rightpad-artifacts\\test-results\\20261228-face-tcntrial-r[1-9][0-9]*\\scratch",str(cwd))
        and dest.resolve(strict=True)==dest and source.resolve(strict=True)==source):
    raise SystemExit(64)
sys.path.extend([str(base),str(source),str(dest)])
os.environ.update(CUDA_VISIBLE_DEVICES="0",CUDA_CACHE_DISABLE="1",OMP_NUM_THREADS="1",
                  TORCH_HOME=str(cwd),XDG_CACHE_HOME=str(cwd),OPENBLAS_NUM_THREADS="1")
def block(event,args):
    if event in ("os.system","subprocess.Popen","socket.connect","socket.bind"):
        raise PermissionError(event)
sys.addaudithook(block)
import torch
import pilot
import alignment
import selection
import model
torch.set_num_threads(1)
torch.set_num_interop_threads(1)
assert "4080 SUPER" in torch.cuda.get_device_name(0)


def check_bilateral():
    template = torch.ones(2, 16)
    for hz in (24, 30, 40, 60):
        t = [(i+.5)*1.e6/hz for i in range(round(3.6*hz))]
        lead, end = sum(v < 600000 for v in t), sum(v < 2900000 for v in t)
        def try_pulse(left, right):
            pair = torch.zeros(len(t), 2, 16)
            for side, section in enumerate((left, right)):
                if section is not None:
                    pair[slice(*section), side] = .47
            return selection.bilateral(pair.flatten(1), lead, end, t, template)
        first = hz
        a, b = (first, first+3), (first+2, first+5)
        y = try_pulse(a, b)
        assert y is not None and y[first:first+5].tolist()==[6,6,3,3,3]
        assert set(y.tolist())=={-100,3,6}
        for l, r in ((None,None), (None,b), (a,None), (a,(first+3,first+6)),
                     ((first,first+1),(first,first+1)), ((4,8),(4,8)),
                     ((hz,hz*2),(hz,hz*2)), ((end-1,end+3),(end-1,end+3))):
            assert try_pulse(l, r) is None
    print("PASS short bilateral, 24/30/40/60 Hz, 32 invalid controls")


check_bilateral()
pictures,_=pilot.generate(torch.device("cuda:0"),560029)
assert pictures.shape==(24,144,2,32,64)
# Damage BOTH training blink prompts without changing any withheld clip.
# One blink has unrelated unilateral motion. The second contains no event.
pictures[3,97:101] = pictures[1,60]
pictures[10] = pictures[0,0].clone()
names = alignment.ORDER[0]+alignment.ORDER[1]
rows = [(name,alignment.changes(model.expand(clip),24),24,116)
        for name,clip in zip(names,pictures[:16],strict=True)]
ticks = [[12500+25000*k for k in range(144)] for _ in rows]
basis = alignment.anchors(rows)
assert all(alignment.assign(*rows[k], basis) is None for k in (3,10))
reason, counts, ids, targets = selection.select(rows, ticks)
assert reason==0 and counts[:4]==[2,1,2,2] and 3 in ids and 10 not in ids
rescued = targets[ids.index(3)]
assert (rescued[97:101]==-100).all() and (rescued==3).any()
assert selection.select([rows[10] if k==3 else row for k,row in enumerate(rows)], ticks)[0]==2
print("PASS rejected pair, partial negative recovered, blank still blocked")
with (dest/"drawings.bin").open("xb") as out:
    out.write(pictures.cpu().numpy().tobytes())
print("PASS 24 procedural clips")
