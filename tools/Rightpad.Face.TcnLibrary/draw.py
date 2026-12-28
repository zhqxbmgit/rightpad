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
        re.fullmatch(r"C:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-tcnlibrary-r[1-9][0-9]*\\scratch",str(cwd))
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
torch.set_num_threads(1)
torch.set_num_interop_threads(1)
assert "4080 SUPER" in torch.cuda.get_device_name(0)


pictures,_=pilot.generate(torch.device("cuda:0"),560029)
assert pictures.shape==(24,144,2,32,64)
# Damage BOTH training blink prompts without changing any withheld clip.
# One blink has unrelated unilateral motion. The second contains no event.
pictures[3,97:101] = pictures[1,60]
pictures[10] = pictures[0,0].clone()
with (dest/"drawings.bin").open("xb") as out:
    out.write(pictures.cpu().numpy().tobytes())
print("PASS 24 procedural clips")
