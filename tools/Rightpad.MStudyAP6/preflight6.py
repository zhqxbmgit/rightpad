"""Pin the prior synthetic controls before building a fresh research scope."""
from pathlib import Path
import json
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "Rightpad.MStudyAP5"))
from prepare import digest, require, prepare, write
from verify import verify


def check(scope):
    old = scope.parent / "20261224-m-study-a-p5-r3"
    files = {
        old / "evidence/verified.json": "76014248D46F9E8B8DC468FD55FBAE0BB3A9F36554C430F66A31336F3BA38C00",
        scope.parent / "20261224-m-study-p15-t1/evidence/corridors.jsonl":
            "6C7FE0517676DA0D0CBF869F4C8522EC94D9255F85EE1233FE6342D8DE94975A",
        scope.parent / "20261224-m-study-p16-r3/evidence/micro.jsonl":
            "EE936A6450D46BDB99B47C0276CF3617BD5D65FAEC10E70771229187CDD0901D",
    }
    for file, sha in files.items():
        require(digest(file) == sha, file)
    verify(old)
    prepare(scope)
    e = scope / "evidence"
    require((e / "preflight.json").read_bytes() == (old / "evidence/preflight.json").read_bytes(),
            "A-P5 baseline must be byte-identical")
    files.update({p: digest(p) for p in HERE.iterdir() if p.suffix in (".cs", ".targets", ".ps1", ".py")})
    write(e / "study6.json", {str(p): sha for p, sha in files.items()})


if __name__ == "__main__":
    check(Path(sys.argv[1]).resolve())
