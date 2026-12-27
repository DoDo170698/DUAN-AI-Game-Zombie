"""Draws the combat effect textures from noise: muzzle flash, smoke, blood, impact decals, streak.

Usage: python -I tools/vfx_textures.py
Writes Assets/GameZombie/Art/Vfx/T_Vfx_*.png. No input pictures; the result depends only on the seeds below.
Decals hold a multiplier in linear light, 0.5 = leave the surface as it is (see GZ_ImpactDecal.shader), and a mask in alpha.
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

OUT = Path(__file__).resolve().parent.parent / "Assets/GameZombie/Art/Vfx"


def noise(rng, size, cells, octaves=5, gain=.55):
    total, weight, out = 0., 1., np.zeros((size, size), np.float32)
    for o in range(octaves):
        n = min(size, cells * 2 ** o)
        grid = rng.random((n + 3, n + 3), dtype=np.float32)
        at = np.linspace(1, n + 1, size, endpoint=False)
        out += weight * ndimage.map_coordinates(grid, np.meshgrid(at, at, indexing="ij"), order=3, mode="nearest")
        total += weight
        weight *= gain
    out /= total
    return np.clip((out - .5) * 1.8 + .5, 0, 1)


def polar(size):
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    x, y = (x + .5) / size * 2 - 1, (y + .5) / size * 2 - 1
    return x, y, np.hypot(x, y), np.arctan2(y, x)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def save(name, image):
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(image, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / f"{name}.png", optimize=True)
    print(name, image.shape)


def grid(cells, columns):
    return np.concatenate([np.concatenate(cells[i:i + columns], 1) for i in range(0, len(cells), columns)], 0)


def flash_star(rng, size, spikes, thin, core, ragged):
    """Burning powder seen from behind the gun: a hot middle and thin tongues of different length around it."""
    x, y, r, a = polar(size)
    warp, fine = noise(rng, size, 4), noise(rng, size, 14, 4)
    heat = np.zeros_like(r)
    first = rng.uniform(-np.pi, np.pi)
    for i in range(spikes):
        at = first + (i + rng.uniform(-.28, .28)) * 2 * np.pi / spikes
        reach, width = rng.uniform(.55, .97) if i % 2 == 0 else rng.uniform(.38, .66), thin * rng.uniform(.75, 1.3)
        bent = np.angle(np.exp(1j * (a - at + (warp - .5) * .5)))
        along, across = r * np.cos(bent), r * np.sin(bent)
        t = np.clip(along / reach, 0, 1)
        body = np.exp(-(across / (width * (1 - t) ** .8 + .006)) ** 2) * (along > 0) * smooth(1, .15, t)
        heat = np.maximum(heat, body * (1 - ragged + 2 * ragged * fine))
    ball = np.exp(-(r * (1 + (warp - .5) * .7) / core) ** 2) * 1.5
    return fire((heat * .95 + ball) * smooth(.99, .8, r))


def flash_side(rng, size):
    # Runs from the muzzle on the left to the tip on the right.
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    y = y * 2 - 1
    n = noise(rng, size, 6)
    width = .30 * np.maximum(np.sin(np.clip(x * .92 + .08, 0, 1) * np.pi), 0) ** .8 * (.75 + .6 * n)
    heat = np.exp(-(np.abs(y + (n - .5) * .22) / np.maximum(width, .01)) ** 2) * smooth(1, .2, x + (n - .5) * .35) * smooth(0, .04, x) * 1.2
    return fire(heat * smooth(1, .8, np.abs(y)))


def fire(heat):
    """White and yellow where it is hot, orange at the rim, never red."""
    heat = np.clip(heat, 0, 1.4)
    rgb = np.stack([heat * 1.35, heat ** 1.45 * 1.06, heat ** 2.7 * .84], -1)
    return np.clip(rgb, 0, 1)


def puff(rng, size, hard):
    x, y, r, a = polar(size)
    n, fine = noise(rng, size, 4, 6, .6), noise(rng, size, 10, 5, .6)
    mask = smooth(1.05, .15, r + (n - .5) * 1.1) * smooth(1, .75, r)
    alpha = mask * smooth(hard, 1, .55 * n + .45 * fine + .45 * mask)
    # Lit from above, so that a puff has a body.
    light = .72 + .5 * ndimage.gaussian_filter(np.gradient(ndimage.gaussian_filter(alpha, size / 40), axis=0), size / 60) * size / 6 + .22 * fine
    return np.concatenate([np.repeat(np.clip(light, .35, 1)[..., None], 3, -1), alpha[..., None]], -1)


def blood_burst(rng, size):
    x, y, r, a = polar(size)
    n, fine = noise(rng, size, 5, 6, .62), noise(rng, size, 24, 4, .6)
    body = smooth(.62, .1, r + (n - .5) * 1.25)
    tongues = smooth(.35, .8, noise(rng, size, 9, 3)) * smooth(.95, .35, r + (n - .5) * .5)
    alpha = np.maximum(body, tongues * .85) * (.55 + .6 * fine)
    for _ in range(140):
        at, far, big = rng.uniform(-np.pi, np.pi), rng.uniform(.25, .92), rng.uniform(.006, .022)
        dx, dy = x - np.cos(at) * far, y - np.sin(at) * far
        along, across = dx * np.cos(at) + dy * np.sin(at), -dx * np.sin(at) + dy * np.cos(at)
        alpha = np.maximum(alpha, smooth(1.2, .6, np.hypot(along / (big * rng.uniform(1, 3)), across / big)))
    alpha *= smooth(1, .85, r)
    shade = .55 + .75 * n
    return np.concatenate([np.repeat(np.clip(shade, 0, 1)[..., None], 3, -1), np.clip(alpha, 0, 1)[..., None]], -1)


def blood_decal(rng, size, run):
    """run: 0 = splash straight on, 1 = drops thrown in one direction (to the right)."""
    x, y, r, a = polar(size)
    n = noise(rng, size, 6, 5)
    cx = -.35 * run
    blob = np.hypot((x - cx) / (1 + .5 * run), y) + (n - .5) * .55
    field = smooth(.42, .30, blob)
    for _ in range(int(120 + 60 * run)):
        at = rng.normal(0, .42) if run and rng.random() < .85 else rng.uniform(-np.pi, np.pi)
        far = rng.uniform(.2, .92) ** .8 * (1.25 if run else .9)
        big = rng.uniform(.006, .045) * (1.15 - .55 * min(far, 1))
        px, py = cx + np.cos(at) * far, np.sin(at) * far
        if max(abs(px), abs(py)) > .9: continue
        dx, dy, stretch = x - px, y - py, rng.uniform(1, 1 + 2.5 * far)
        along, across = dx * np.cos(at) + dy * np.sin(at), -dx * np.sin(at) + dy * np.cos(at)
        field = np.maximum(field, smooth(1.15, .8, np.hypot(along / (big * stretch), across / big)))
    field *= smooth(1, .93, np.maximum(np.abs(x), np.abs(y)))
    edge = np.clip(field - ndimage.gaussian_filter(field, size / 60), 0, 1)
    thick = np.clip(.55 + .6 * n + edge * .8, 0, 1)
    # Red passes a little light, green and blue almost none.
    rgb = np.stack([.5 * (.50 - .36 * thick), .5 * (.085 - .06 * thick), .5 * (.07 - .05 * thick)], -1)
    return np.concatenate([rgb, field[..., None]], -1)


def hole(rng, size, kind):
    x, y, r, a = polar(size)
    n, fine = noise(rng, size, 7, 5), noise(rng, size, 20, 4)
    out = np.full((size, size, 4), .5, np.float32)
    if kind == "concrete":
        jag = r + (n - .5) * .55
        crater, core = smooth(.62, .54, jag), smooth(.24, .15, r + (fine - .5) * .16)
        slope = np.clip(.5 + (y * .9 + (n - .5)) * 1.1, 0, 1)
        value = .5 + crater * (.10 + .26 * (slope - .4)) + .10 * crater * (fine - .5)
        dust = smooth(1, .45, r + (n - .5) * .5) * .07
        value = value * (1 - core) + .03 * core + dust * (1 - crater)
        mask = np.maximum(crater, np.maximum(core, dust / .07 * .9))
    elif kind == "metal":
        core, ring = smooth(.27, .22, r + (fine - .5) * .06), np.exp(-((r - .33) / .06) ** 2)
        scorch = smooth(.85, .3, r + (n - .5) * .3)
        value = .5 - .16 * scorch + ring * (.42 * smooth(-.6, .8, y / .4) + .05)
        value = value * (1 - core) + .012 * core
        mask = np.maximum(core, np.maximum(scorch * .9, ring))
    elif kind == "wood":
        grain = noise(rng, size, 5, 3)
        jag = np.hypot(x * 1.7, y * .75) + (ndimage.zoom(noise(rng, size, 26, 2)[:, :max(size // 12, 1)], (1, size / max(size // 12, 1)), order=1)[:size, :size] - .5) * .45
        split, core = smooth(.5, .40, jag), smooth(.2, .14, r + (fine - .5) * .1)
        value = .5 + split * (.22 + .2 * (grain - .5))
        value = value * (1 - core) + .03 * core
        mask = np.maximum(split, core)
    else:
        jag = r + (n - .5) * .7
        pit = smooth(.7, .2, jag)
        value = .5 - .30 * pit + .1 * (fine - .5) * pit
        mask = pit
    out[..., :3] = np.clip(value, 0, 1)[..., None]
    out[..., 3] = np.clip(mask, 0, 1) * smooth(1, .92, np.maximum(np.abs(x), np.abs(y)))
    return out


def main():
    rng = np.random.default_rng(6127)
    # Upper row: two flashes each for the pistol and the rifle. Lower row: two for the shotgun and two flames along the barrel.
    flashes = [flash_star(rng, 256, 5, .070, .24, .25) for _ in range(2)] + [flash_star(rng, 256, 7, .052, .19, .3) for _ in range(2)]
    flashes += [flash_star(rng, 256, 12, .080, .34, .45) for _ in range(2)] + [flash_side(rng, 256) for _ in range(2)]
    save("T_Vfx_Flash_BC", grid(flashes, 4))
    # The pictures below keep the random numbers they were first drawn with, whatever becomes of the flashes.
    rng = np.random.default_rng(6126)
    rng.bit_generator.advance(22980)
    save("T_Vfx_Smoke_BC", grid([puff(rng, 512, .42) for _ in range(4)], 2))
    save("T_Vfx_Blood_BC", grid([blood_burst(rng, 512) for _ in range(4)], 2))
    cells = [blood_decal(rng, 512, 0) for _ in range(4)] + [blood_decal(rng, 512, 1) for _ in range(4)]
    cells += [hole(rng, 512, kind) for kind in ("concrete", "concrete", "metal", "metal", "wood", "wood", "soft", "soft")]
    save("T_Vfx_Decals_MUL", grid(cells, 4))
    # A drop, a spark or a tracer: soft across, brighter towards the front.
    y, x = np.mgrid[0:64, 0:256].astype(np.float32)
    across, along = np.abs((y + .5) / 32 - 1), (x + .5) / 256
    alpha = np.exp(-(across / .42) ** 2) * smooth(1, .7, across) * smooth(0, .75, along) * smooth(1, .93, along)
    save("T_Vfx_Streak_BC", np.concatenate([np.ones((64, 256, 3), np.float32), alpha[..., None]], -1))


if __name__ == "__main__":
    main()
