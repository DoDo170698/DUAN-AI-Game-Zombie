"""The striped tarpaulin under what one finds ("bat dua": red, white, blue): own work, drawn from numbers only.

    python -X utf8 -I tools/tarp_texture.py

Writes T_Loot_Mat_{BC,N,MOS}.png (2048, 1.2 m, repeats) into Assets/GameZombie/Art/Weapons/Loot_Mat. MOS: R metal, G occlusion, A smoothness.
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Weapons", "Loot_Mat")
N, THREADS = 2048, 256


def soft(sizes, seed):
    """Spots of several sizes in pixels that repeat, about -1 to 1."""
    r = np.random.default_rng(seed)
    out = sum(ndimage.gaussian_filter(r.standard_normal((N, N)), s, mode="wrap") * s for s in sizes)
    return (out / np.abs(out).max()).astype(np.float32)


def main():
    v, u = np.mgrid[0:N, 0:N].astype(np.float32) / N
    # Broad and narrow stripes along u, as they come off the roll.
    red, white, blue = (np.array(c, np.float32) for c in ((.55, .045, .05), (.66, .67, .64), (.035, .11, .40)))
    order = [(red, .19), (white, .045), (red, .03), (white, .075), (blue, .19), (white, .045), (blue, .03), (white, .075), (red, .06), (white, .08), (blue, .10), (white, .08)]
    total = sum(w for _, w in order)
    color = np.zeros((N, N, 3), np.float32)
    edge = v + soft([90], 1) * .0012
    at = 0.0
    for c, w in order:
        width = w / total
        inside = np.clip((edge % 1 - at) * N / 2 + .5, 0, 1) * np.clip((at + width - edge % 1) * N / 2 + .5, 0, 1)
        color += inside[..., None] * c
        at += width
    # Flat plastic threads, over and under.
    tu, tv = u * THREADS, v * THREADS
    over = ((np.floor(tu) + np.floor(tv)) % 2).astype(np.float32)
    across, along = np.abs(tu % 1 - .5) * 2, np.abs(tv % 1 - .5) * 2
    thread = np.where(over > 0, 1 - along ** 4, 1 - across ** 4)
    gap = np.clip(np.maximum(across, along) - .86, 0, 1) / .14
    height = thread * (1 - gap * .8)
    folds = soft([6, 24], 2)
    creases = np.zeros((N, N), np.float32)
    for k in range(4):
        # Where it lay folded in the shop.
        d = np.abs(((u if k % 2 else v) + soft([140], 30 + k) * .004 - (.25 if k < 2 else .75)) * N)
        creases = np.maximum(creases, np.exp(-(d / 3.5) ** 2))
    dirt = np.clip(soft([12, 40, 150], 3) * 1.6 + .12, 0, 1) ** 1.3
    grit = np.clip(soft([1.2, 3], 4) * 3 - .9, 0, 1)
    fade = .86 + .14 * soft([60, 200], 5)
    color *= (fade * (.80 + .20 * height) * (1 - .22 * gap))[..., None]
    mud = np.array((.105, .085, .065), np.float32)
    k = np.clip(dirt * .62 + grit * .35 + creases * .18, 0, .85)[..., None]
    color = color * (1 - k) + mud * k
    color = color * (1 + creases * .10)[..., None]
    srgb = np.where(color <= .0031308, color * 12.92, 1.055 * np.clip(color, 1e-6, 1) ** (1 / 2.4) - .055)
    save(np.clip(srgb * 255 + .5, 0, 255).astype(np.uint8), "BC")

    relief = height * .55 + folds * 9 + creases * 3.5
    dx = (np.roll(relief, -1, 1) - np.roll(relief, 1, 1)) * .5
    dy = (np.roll(relief, -1, 0) - np.roll(relief, 1, 0)) * .5
    n = np.dstack([-dx, dy, np.ones_like(dx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    save(np.clip((n * .5 + .5) * 255 + .5, 0, 255).astype(np.uint8), "N")

    occlusion = np.clip(1 - gap * .35 - dirt * .1, 0, 1)
    smooth = np.clip(.46 + .06 * soft([30], 6) - dirt * .26 - grit * .1 - gap * .08, .08, .6)
    zero = np.zeros_like(smooth)
    save(np.clip(np.dstack([zero, occlusion, zero, smooth]) * 255 + .5, 0, 255).astype(np.uint8), "MOS")


def save(a, kind):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(a).save(os.path.join(OUT, f"T_Loot_Mat_{kind}.png"), compress_level=6)
    print("saved", kind, a.shape)


if __name__ == "__main__":
    main()
