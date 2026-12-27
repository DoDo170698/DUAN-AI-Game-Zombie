"""Water on the ground, four pools on one sheet, blended. Drawn here from noise; nothing comes from outside.
Still water that mirrors the street, a soft damp rim around it. Same cells as before, so every pool of every stage gets it.

python -X utf8 -I tex_puddle.py <out folder>
"""
import os, sys
import cv2
import numpy as np
from PIL import Image

P = 1024; H = P // 2; out = sys.argv[1]; rng = np.random.default_rng(5511)
def noise(n, cells): return cv2.resize(rng.random((cells + 3, cells + 3)).astype(np.float32), (n, n), interpolation=cv2.INTER_CUBIC)
def layers(n, first, steps=4, fall=.5):
    a = np.zeros((n, n), np.float32); k = 1.; s = 0.
    for i in range(steps): a += noise(n, first * 2 ** i) * k; s += k; k *= fall
    return a / s
def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
bc = np.zeros((P, P, 4), np.float32); nm = np.zeros((P, P, 3), np.float32); mos = np.zeros((P, P, 4), np.float32)
y, x = np.mgrid[0:H, 0:H].astype(np.float32) / H * 2 - 1
for i in range(4):
    # Two or three hollows that ran together, with arms where the ground is lower.
    wx, wy = x + (layers(H, 3) - .5) * .9, y + (layers(H, 3) - .5) * .9
    body = np.full((H, H), 9., np.float32); a = rng.random() * 6.28
    for k in range(3):
        d = (k - 1) * .36; r = (.56, .66, .5)[k] * (.88 + .24 * rng.random())
        body = np.minimum(body, np.hypot(wx - np.cos(a) * d - (rng.random() - .5) * .16, (wy - np.sin(a) * d - (rng.random() - .5) * .16) * (1.1 + .5 * rng.random())) / r)
    depth = 1 - body + (layers(H, 5, 5, .6) - .5) * .75
    inside = step(1., .86, np.maximum(abs(x), abs(y)))                 # nothing touches the edge of its cell
    depth = depth - (1 - inside) * 2
    deep = step(-.02, .2, depth)                                        # open water, its rim a few centimetres wide
    soft = cv2.GaussianBlur(step(-.16, .08, depth), (0, 0), 24)         # what the ground drew in around it
    damp = np.clip(soft * (.62 + .5 * layers(H, 9, 3)), 0, 1) * inside
    ripple = cv2.GaussianBlur(layers(H, 5, 2), (0, 0), 9); gy, gx = np.gradient(ripple * 9.); grain = layers(H, 90, 2); dy, dx = np.gradient(grain * 1.2)
    n = np.dstack((-(gx * .10 * deep + dx * (1 - deep)), gy * .10 * deep + dy * (1 - deep), np.ones_like(gx))); n /= np.linalg.norm(n, axis=2, keepdims=True)
    silt = layers(H, 7, 4); water = np.dstack([v * (.93 + .14 * silt) for v in (.465, .48, .505)]); wet = np.dstack([v * (.9 + .2 * grain) for v in (.205, .195, .185)])
    cy, cx = slice(i // 2 * H, i // 2 * H + H), slice(i % 2 * H, i % 2 * H + H); d3 = deep[..., None]
    bc[cy, cx, :3] = wet * (1 - d3) + water * d3; bc[cy, cx, 3] = np.maximum(damp * .4, deep * .93)
    nm[cy, cx] = n * .5 + .5
    mos[cy, cx, 0] = .86 * deep; mos[cy, cx, 1] = 1; mos[cy, cx, 2] = deep; mos[cy, cx, 3] = .5 + .15 * damp * (1 - deep) + (.97 - .5) * deep
os.makedirs(out, exist_ok=True)
for name, a in (("BC", bc), ("N", nm), ("MOS", mos)): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(out, "T_Env_Puddle_%s.png" % name))
print("water cover", (bc[..., 3] > .8).mean().round(3))
