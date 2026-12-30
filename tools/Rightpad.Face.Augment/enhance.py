"""Training-only scene variations. No estimate is made from evaluation examples."""
import math
import os
import random
import torch
from torch.nn import functional as F


def scene(index, rng, recipe):
    # Each accepted clip gets the same set of strata. Perturb parameters
    # without consulting the prompt, frame number, score, or action labels.
    wide = recipe == "wide"
    strength = .47 if wide else .33
    axis = index % 4
    sign = 1 if axis % 2 else -1
    amplitude = sign * rng.uniform(.48, 1.) * strength
    small = rng.uniform(-.10, .10)
    dx, dy = (small, amplitude) if axis < 2 else (amplitude, small)
    band, center, spread = 0., rng.uniform(-4., 4.), rng.uniform(6., 13.)
    if 8 <= index < 12:
        # Diffuse reflection or a soft shadow. Only some affect both eyes.
        band = rng.uniform(.11, .32 if wide else .24) if sign > 0 else -rng.uniform(.22, .55 if wide else .41)
        dx, dy = dx*.25, dy*.25
    elif index >= 12:
        dx, dy = dx*.55, dy*.55
    tilt = zoom = x = y = 0.
    if recipe != "light" and index >= 4:
        radius = 1. if wide else .68
        tilt = rng.uniform(-7, 7)*radius
        zoom = rng.uniform(-.092, .092)*radius
        x, y = rng.uniform(-3, 3)*radius, rng.uniform(-3.6, 3.6)*radius
    values = []
    side = rng.randrange(2)
    for eye in (0, 1):
        a = math.radians(tilt)
        scale = 1 + zoom
        tx, ty = x, y
        if index >= 12 and recipe != "light":
            tx += rng.uniform(-.8, .8)
            ty += rng.uniform(-1.2, 1.2)
            scale += rng.uniform(-.035, .035)
        effect = 0. if index >= 10 and eye == side else band
        gain = rng.uniform(.82, 1.16)
        values.append((math.cos(a)/scale, math.sin(a)/scale, tx, ty, gain,
                       dx+rng.uniform(-.04, .04), dy+rng.uniform(-.04, .04),
                       effect, center, spread))
    return values


def maps(params, device):
    # Two inverse maps per clip, identical on every time step. Never change
    # sides. Interpolate raw gray before independent standardization.
    x = torch.arange(128, device=device).float() - 63.5
    y = torch.arange(64, device=device).float()[:, None] - 31.5
    p = torch.tensor(params, device=device)[:, :, :, None, None]
    c, s, tx, ty, gain, dx, dy, effect, center, width = p.unbind(2)
    u = (c*(x-tx)+s*(y-ty))/64
    v = (c*(y-ty)-s*(x-tx))/32
    grid = torch.stack((u, v), -1)
    shadow = effect*torch.exp(-.5*((y-center)/width).square())
    light = gain*(1+dx*x/63.5+dy*y/31.5)*(1-shadow.abs())
    return grid, light, 255*shadow.clamp_min(0)


@torch.no_grad()
def variants(original, gray, recipe):
    assert original.shape == gray.shape and original.shape[2:] == (2,64,128)
    count, length = gray.shape[:2]
    assert count <= 16 and length <= 256 and gray.is_cuda
    # Do not alter the r4 initialization or RNG used by its optimizer.
    rng = random.Random(41183)
    views = torch.empty((20, *original.shape), device=original.device)
    views[:4].copy_(original)
    for i in range(16):
        grid, light, bias = maps([scene(i, rng, recipe) for _ in range(count)], original.device)
        for j in range(count):
            block = gray[j]
            if recipe != "light" and i >= 4:
                block = F.grid_sample(block.flatten(0, 1).unsqueeze(1),
                                      grid[j].repeat(length, 1, 1, 1),
                                      padding_mode="border", align_corners=False).reshape_as(block)
            adjusted = (block*light[j]+bias[j]).clamp_(0, 255)
            var, mu = torch.var_mean(adjusted, dim=(-2, -1), correction=0, keepdim=True)
            z = (adjusted-mu)*torch.rsqrt(var.clamp_min(4))
            # No exposure-specific target suppression, and padding stays zero.
            valid = (gray[j].amax(dim=(-2,-1),keepdim=True)>0)
            views[i+4, j] = torch.where(valid, z.clamp_(-3,3), 0.)
    return views.flatten(0,1)


def fit(model, images, gray, labels, delta, device, controls):
    recipe = os.environ["RIGHTPAD_AUGMENT_RECIPE"]
    assert recipe in ("light","mixed","wide") and os.environ["RIGHTPAD_EASE_RECIPE"] == "onset"
    # The original normalized images, before any augmentation, are the
    # only inputs to onset selection and the final GPU/CPU comparison.
    var, mu = torch.var_mean(gray, dim=(-2,-1), correction=0, keepdim=True)
    ref = ((gray-mu)*torch.rsqrt(var.clamp_min(4))).clamp_(-3,3)
    assert (ref-images).abs().amax().item() < .0001
    ref.zero_()
    batch = variants(images, gray, recipe)
    try:
        n = batch.shape[0] // len(images)
        assert n == 20 and torch.equal(batch[:len(images)],images)
        assert not torch.equal(batch[-len(images):],images)
        # Native timestamps, labels and padding. The original fit function
        # still owns the network, losses, small shifts, optimizer and export.
        return model.fit(batch, labels.repeat(n,1), delta.repeat(n,1),
                         device, small=True, controls=controls)
    finally:
        batch.zero_()
        gray.zero_()
