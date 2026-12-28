"""Shared paired encoder and short causal temporal head. Inputs have no cue channel."""
import numpy as np
import onnx
import torch
from torch import nn
from torch.nn import functional as F

WINDOW = 15
WIDTH = 24
META = dict(Format="rp-tcn-fixture-1",
            Preprocess="tail4k-bgra-upright1920-ccw22-v1|anatomical-LR|128x64|1.5w|gray601|zclip3",
            States="rest,left,right,block,release-left,release-right,moving",
            Policy="causal15-1-2-4-dt-valid-v1")


class Image(nn.Module):
    def __init__(self):
        super().__init__()
        self.first = nn.Conv2d(1, 8, 5, 2, 2)
        self.second = nn.Conv2d(8, 12, 3, 2, 1)
        self.third = nn.Conv2d(12, 16, 3, 2, 1)
        self.eye = nn.Linear(512, 32)
        self.join = nn.Linear(96, WIDTH)
        self.frame = nn.Linear(WIDTH, 4)
        self.appearance = nn.Linear(WIDTH, 5)

    def views(self, images):
        x = images.reshape(-1, 1, 64, 128)
        for m in (self.first, self.second, self.third):
            x = F.relu(m(x))
        x = F.avg_pool2d(x, 2).flatten(1)
        return F.relu(self.eye(x)).reshape(-1, 2, 32)

    def combine(self, left, right):
        h = F.relu(self.join(torch.cat((left, right, left-right), 1)))
        return h, self.frame(h), self.appearance(h)

    def forward(self, images):
        x = self.views(images)
        return self.combine(x[:, 0], x[:, 1])


class Time(nn.Module):
    def __init__(self):
        super().__init__()
        self.near = nn.Conv1d(WIDTH+2, 40, 3, dilation=1)
        self.middle = nn.Conv1d(40, 40, 3, dilation=2)
        self.far = nn.Conv1d(40, 40, 3, dilation=4)
        self.phase = nn.Conv1d(40, 7, 1)

    def forward(self, x):
        # Input is padded ONLY on the left before the first observation.
        # 15 input frames -> 13 -> 9 -> 1. No batch norm or future padding.
        for m in (self.near, self.middle, self.far):
            x = F.relu(m(x))
        return self.phase(x)


def expand(x):
    if x.dtype == torch.float32 and x.shape[-2:] == (64, 128):
        return x
    return x.float().repeat_interleave(2, -1).repeat_interleave(2, -2) / 8192.


def features(h, delta):
    delta = (delta / 50000.).unsqueeze(-1)
    x = torch.cat((h, delta, torch.ones_like(delta)), 2)
    return F.pad(x.transpose(1, 2), (WINDOW-1, 0))


@torch.no_grad()
def encode(image, pixels):
    packed = []
    for sub in pixels.flatten(0, 1).split(128):
        h, frame, _ = image(expand(sub))
        packed.append(torch.cat((h, frame), 1))
    return torch.cat(packed).reshape(*pixels.shape[:2], WIDTH+4)


def fit(pixels, labels, delta, device, *, small=False, controls=None):
    image, temporal = Image().to(device), Time().to(device)
    assert pixels.is_cuda and labels.is_cuda and delta.is_cuda
    images = pixels.flatten(0, 1)
    y = labels.flatten()
    # The single-frame control sees no temporal information. The final linear
    # classifier is supervised at stable poses, never by the temporal model.
    stable = (y >= 0) & (y <= 3)
    eligible = torch.where(y >= 0)[0]
    target = torch.where((y == 1) | (y == 2), y, 0)
    group = torch.where(y >= 4, 4, y)
    if controls is not None:
        assert small and (y == controls.negative).any()
        controls.prepare(y)
    def learn(net, steps, lr, loss_for_step):
        before = [p.detach().clone() for p in net.parameters()]
        opt = torch.optim.AdamW(net.parameters(), lr=lr, weight_decay=.003)
        for step in range(steps):
            opt.zero_grad(set_to_none=True)
            score = loss_for_step()
            if step == 0:
                initial = score.item()
            score.backward()
            if step == 0:
                assert all(p.is_cuda and p.grad.is_cuda and torch.isfinite(p.grad).all()
                           for p in net.parameters())
            torch.nn.utils.clip_grad_norm_(net.parameters(), 4.)
            if step == int(steps*.8):
                opt.param_groups[0]['lr'] *= .25
            opt.step()
        change = [float((p.detach() - b).abs().amax()) for p, b in zip(net.parameters(), before, strict=True)]
        assert min(change) > 0 and score.isfinite() and score.item() < initial
        net.eval()
        return dict(steps=steps, initial=initial, final=score.item(), min_tensor_update=min(change),
                    parameters=sum(p.numel() for p in net.parameters()))
    def shift(x, offset):
        # Sample existing pixels with replicated borders. The two views stay
        # paired and anatomical left/right are never exchanged.
        grid = torch.eye(2, 3, device=device).expand(len(x), -1, -1).clone()
        grid[:, :, 2] = offset
        coords = F.affine_grid(grid, x.shape, align_corners=False)
        return F.grid_sample(x, coords, padding_mode="border", align_corners=False)
    def offsets(n):
        return (torch.rand(n,2,device=device)*2-1)*torch.tensor([.043,.065],device=device)
    def spatial():
        ids = eligible[torch.randint(len(eligible), (112,), device=device)]
        x = expand(images[ids])
        if small:
            x = shift(x, offsets(len(x))) + torch.randn_like(x)*.03
        # Slight shared contrast changes, never swap anatomical sides.
        x *= .90 + torch.rand(len(ids), 1, 1, 1, device=device)*.20
        _, scores, aux = image(x.clamp(-3, 3))
        loss = F.cross_entropy(scores[:, :3], target[ids], reduction="none")
        loss += .55 * F.binary_cross_entropy_with_logits(scores[:, 3], (y[ids] == 0).float(), reduction="none")
        if controls is not None:
            return controls.spatial(image, images, y, ids, scores, aux, group, stable, loss)
        return (loss*stable[ids]).mean() + .65*F.cross_entropy(aux, group[ids])
    image_report = learn(image, 350, .0023, spatial)
    for p in image.parameters():
        p.requires_grad_(False)
    h = encode(image, pixels)[:, :, :WIDTH]
    if small:
        # Augment after the split. A fixed displacement for an entire clip
        # avoids teaching the time head that crop jitter means a new action.
        hs = [h]
        with torch.no_grad():
            for _ in range(4):
                shifts = offsets(len(labels)).repeat_interleave(labels.shape[1], 0)
                parts = [image(shift(expand(p),s))[0] for p,s in
                         zip(images.split(128),shifts.split(128),strict=True)]
                hs.append(torch.cat(parts).reshape_as(h))
        h = torch.cat(hs)
        labels = labels.repeat(len(hs),1)
        delta = delta.repeat(len(hs),1)
    if controls is not None:
        h, labels, delta = controls.augment(image, images, h, labels, delta)
    packed = features(h, delta)
    weights = torch.tensor([.45, 1., 1., 1.4, 1.4, 1.4, .95], device=device)
    def sequence():
        ids = torch.randperm(len(labels), device=device)[:36]
        # Keep deterministic CUDA loss. Flatten after convolution so every
        # batch/time row stays paired with its own target.
        logits = temporal(packed[ids]).transpose(1, 2).reshape(-1, 7)
        if controls is not None:
            return controls.temporal(logits, labels[ids].reshape(-1), weights)
        return F.cross_entropy(logits, labels[ids].reshape(-1), weight=weights)
    temporal_report = learn(temporal, 520, .0025, sequence)
    return image, temporal, dict(image=image_report, tcn=temporal_report)


def export(net, kind):
    h, tp = onnx.helper, onnx.TensorProto.FLOAT
    nodes, weights = [], []
    def node(op, name, *inputs, **attrs):
        nodes.append(h.make_node(op, list(inputs), [name], **attrs))
        return name
    def const(name, data):
        weights.append(onnx.numpy_helper.from_array(data, name))
        return name
    def layer(name):
        return [const(name+"_"+k, t.detach().cpu().numpy()) for k, t in getattr(net, name).named_parameters()]

    if kind == "image":
        a, b = ("eyes", [1, 2, 64, 128]), ("feature", [1, WIDTH+4])
        x = node("Reshape", "flat_batch", "eyes", const("shape", np.array([2, 1, 64, 128], np.int64)))
        for name, padding in (("first", 2), ("second", 1), ("third", 1)):
            x = node("Conv", name, x, *layer(name), strides=[2, 2], pads=[padding]*4)
            x = node("Relu", name+"_active", x)
        x = node("AveragePool", "pool", x, kernel_shape=[2, 2], strides=[2, 2])
        x = node("Flatten", "flat", x, axis=1)
        x = node("Gemm", "eye", x, *layer("eye"), transB=1)
        x = node("Relu", "encoded", x)
        left = node("Gather", "left", x, const("L", np.array([0], np.int64)), axis=0)
        right = node("Gather", "right", x, const("R", np.array([1], np.int64)), axis=0)
        x = node("Concat", "paired", left, right, node("Sub", "signed", left, right), axis=1)
        x = node("Relu", "hidden", node("Gemm", "joint", x, *layer("join"), transB=1))
        y = node("Gemm", "frame", x, *layer("frame"), transB=1)
        node("Concat", "feature", x, y, axis=1)
    else:
        assert kind == "time"
        a, b = ("history", [1, WIDTH+2, WINDOW]), ("phase", [1, 7, 1])
        x = "history"
        for name, dilation in (("near", 1), ("middle", 2), ("far", 4)):
            x = node("Conv", name, x, *layer(name), dilations=[dilation], pads=[0, 0])
            x = node("Relu", name+"_active", x)
        node("Conv", "phase", x, *layer("phase"))
    g = h.make_graph(nodes, kind, [h.make_tensor_value_info(a[0], tp, a[1])],
                     [h.make_tensor_value_info(b[0], tp, b[1])], initializer=weights)
    package = h.make_model(g, opset_imports=[h.make_opsetid("", 20)], ir_version=10)
    h.set_model_props(package, dict(META, Role=kind))
    assert all(not t.external_data for t in g.initializer)
    onnx.checker.check_model(package, full_check=True)
    return package.SerializeToString()
