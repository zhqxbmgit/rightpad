"""Two tiny deterministic CPU graphs per role. No device, training or user data."""
import os
from pathlib import Path
import re
import sys

if not (sys.flags.isolated and sys.flags.no_site and sys.dont_write_bytecode
        and len(sys.argv) == 1 and os.environ.get("CUDA_VISIBLE_DEVICES") == "-1"
        and re.fullmatch(r"C:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\\scratch", str(Path.cwd()))
        and Path.cwd().resolve() == Path.cwd()):
    raise SystemExit(64)
sys.path.append(r"C:\rightpad-artifacts\test-results\20261227-face-binocular-env-r1\venv\Lib\site-packages")

def offline(event, args):
    if event in ("os.system", "subprocess.Popen", "socket.connect", "socket.bind"):
        raise PermissionError(event)

sys.addaudithook(offline)
import numpy as np
from onnx import helper as h, TensorProto as tp, numpy_helper, checker

out = Path.cwd() / "graphs"
out.mkdir()
prep = "tail4k-bgra-upright1920-ccw22-v1|anatomical-LR|128x64|1.5w|gray601|zclip3"
for variant in (1, 2):
    for role in ("legacy", "image", "time"):
        frames = role == "time"
        inp, dims = ("history", [1,26,15]) if frames else ("eyes", [1,2,64,128])
        output, shape = {"legacy": ("logits", [1,4]), "image": ("feature", [1,28]),
                         "time": ("phase", [1,7,1])}[role]
        nodes, params = [], []
        def param(name, arr):
            params.append(numpy_helper.from_array(np.asarray(arr), name))
            return name
        def node(op, inputs, name, **options):
            nodes.append(h.make_node(op, inputs, [name], **options))
        # The two marked locations carry the synthetic left / right cue.
        # In the temporal graph the final TWO instants contribute to the result.
        if frames:
            node("Flatten", [inp], "x")
            w = np.zeros((390,7),np.float32)
            b = np.zeros(7,np.float32)
            for i in range(3):
                w[15*i+14,i] = .75 if variant == 1 else .875
                w[15*i+13,i] = .25 if variant == 1 else .125
        else:
            node("Flatten", [inp], "flat")
            node("Gather", ["flat", param("indices",np.array([0,8192],np.int64))], "x", axis=1)
            w = np.zeros((2,shape[1]),np.float32)
            b = np.zeros(shape[1],np.float32)
            gain = 7.0 + variant
            # (-1,-1) rest, (+1,-1) left, (-1,+1) right.
            for offset in ([0,24] if role=="image" else [0]):
                w[:,offset:offset+4] = np.array([[-.5,1,0,-1],[-.5,0,1,-1]],np.float32)*gain
                b[offset+3] = -gain
        node("Gemm", ["x",param("W",w),param("bias",b)], "y" if frames else output)
        if frames:
            node("Reshape", ["y",param("dims",np.array(shape,np.int64))],output)
        graph = h.make_graph(nodes,"generated-"+role,
            [h.make_tensor_value_info(inp,tp.FLOAT,dims)],
            [h.make_tensor_value_info(output,tp.FLOAT,shape)],params)
        model = h.make_model(graph,ir_version=9,opset_imports=[h.make_opsetid("",17)])
        model.doc_string = "Generated-only verification input. " * 34
        props = (dict(Format="rp-fit-1",Preprocess=prep,Classes="none,left,right|typical-natural",
                      Policy="paired-cpu-v1") if role=="legacy" else
                 dict(Format="rp-tcn-memory-1",Preprocess=prep,States="rest,left,right,block,release-left,release-right,moving",
                      Policy="causal15-1-2-4-dt-valid-v1",Role=role))
        h.set_model_props(model,props)
        checker.check_model(model)
        data = model.SerializeToString()
        assert 1024 <= len(data) <= 256000
        with (out / f"{role}{variant}.onnx").open("xb") as f:
            f.write(data)
for role in ("legacy", "image", "time"):
    assert (out / f"{role}1.onnx").read_bytes() != (out / f"{role}2.onnx").read_bytes()
print("PASS six generated ONNX graphs, both variants distinct for each role")
