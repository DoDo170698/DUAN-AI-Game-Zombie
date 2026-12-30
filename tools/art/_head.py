"""Hair of the survivors' body textures (survivor_cloth.py)."""
import numpy as np

import _paintlib as p
from _paintlib import fbm, mix, step


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def strands(q, pole, middle):
    """Combed hair at the points q, -1..1: every strand keeps its place around the axis from the middle of the skull to `pole`,
    where the crown or the bun is. Second value: 0 at the pole, where strands would be finer than the texels."""
    axis = unit(pole - middle)
    v = q - middle
    along = v @ axis
    side = v - along[:, None] * axis
    r = np.linalg.norm(side, axis=1)
    round_ = side / np.maximum(r, 1e-4)[:, None] + .045 * (fbm(q, 30, 2, 81)[:, None] - .5)
    far = np.arctan2(r, along)[:, None]                         # 0 at the pole
    n = lambda k, drift, seed: p.value3(np.c_[round_ * k + far * drift], seed)
    a = .45 * n(26, 1.5, 82) + .60 * n(64, 3.0, 83) + .45 * n(115, 5.0, 84)
    return np.clip((a / 1.5 - .5) * 3.2, -1, 1).astype(np.float32), step(r, .010, .030)


def hair(b, colour, normal, rough, painted, mid):
    """Hair takes the light strand by strand and stays dull: at a smoothness of .30 and more it mirrored the sky as a grey cap
    (hair_gloss.py). painted: hair in the picture of the face, 0..1; hair cards are islands of their own."""
    s = b.s
    cards = b.of("hair").astype(np.float32)
    every = np.maximum(cards, painted)
    light = p.lum(s.bc)
    photo = np.clip(light / np.maximum(s.blur(light, 4.0), 1.5e-3), .35, 2.2) - 1
    comb = np.zeros(len(s), np.float32)
    k = np.flatnonzero(painted > .02)
    bun = b.name == "Nurse"
    much = {"Nurse": .38, "Doctor": .22}.get(b.name, .55)       # his short hair is well photographed: a strong comb crosses it
    if len(k) and b.name != "Vendor":                           # her head is under a hat
        q = s.pos[k]
        z = q[:, 2].max()
        middle = np.array([0, (q[:, 1].min() + q[:, 1].max()) / 2, z - .10], np.float32)
        pole = s.pos[cards > 0].mean(0) if bun else np.array([.006, middle[1] + .040, z], np.float32)
        a, fade = strands(q, pole, middle)
        comb[k] = a * fade
    colour = mix(colour, colour * (1 + (.30 * photo * (cards + (1 - cards) * .5)) + much * comb)[:, None], every)
    rough = mix(rough, np.clip(.925 - .07 * photo - .045 * comb + .05 * (mid - .5), .84, .97), every)
    slope, _, _ = b.relief(((photo * cards * .00007 + comb * .00036 * much) * every).astype(np.float32), b.what["head"] + b.what.get("hair", []), soft=.6)
    normal = np.where(every[:, None] > .5, p.add_height(normal, slope, 1.0), normal)
    return colour, normal, rough
