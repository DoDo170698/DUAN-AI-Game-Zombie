"""python -I tools/art/meat_swatch.py [asset root]   Repaints the two meat cells of the swatch atlas (env_textures.py draws the rest).

Dark raw meat with fat in it instead of an even red, which the warm lamps of the market turned into bright orange.
"""
import sys

import cv2
import numpy as np

ROOT = (sys.argv[1] if len(sys.argv) > 1 else "Assets/GameZombie") + "/Art/Textures/Surfaces/T_Env_Swatch_"
C = 256
CELLS = {48: .66, 49: .30}      # place in SWATCHES: how much noise it takes to become fat
rng = np.random.default_rng(7)


def noise(wide, high):
    n = np.tile(rng.standard_normal((C, C)).astype(np.float32), (3, 3))
    n = cv2.GaussianBlur(n, (0, 0), sigmaX=wide, sigmaY=high)[C:2 * C, C:2 * C]
    return (n - n.min()) / (n.max() - n.min())


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def main():
    fibre, big, fat, fine = noise(14, 1.0), noise(26, 10), noise(20, 5), noise(1.2, 1.2)
    sinew = (1 - np.abs(noise(22, 4) * 2 - 1)) ** 22
    colour, normal, mask = (cv2.imread(ROOT + name + ".png", -1) for name in ("BC", "N", "MOS"))
    for cell, limit in CELLS.items():
        c = mix(np.broadcast_to(rgb("#38100f"), (C, C, 3)), rgb("#62211e"), np.clip(big * .75 + fibre * .45 - .1, 0, 1))
        c = mix(c, rgb("#8c4a42"), step(.55, .9, fibre) * .3)
        f = np.clip(step(limit, limit + .09, fat) + sinew * .75, 0, 1)
        c = mix(c, rgb("#a8978a"), f * (.75 + .25 * fine))
        h = cv2.GaussianBlur(fibre * .8 + f * 1.2 + fine * .3, (0, 0), .8)
        n = np.stack([(np.roll(h, 1, 1) - np.roll(h, -1, 1)) * .9, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .9, np.ones_like(h)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        row, column = divmod(cell, 8)
        place = np.s_[row * C:(row + 1) * C, column * C:(column + 1) * C]
        colour[place] = np.clip(c[..., ::-1], 0, 255)
        normal[place][..., :3] = n[..., ::-1] * 127.5 + 127.5
        mask[place][..., 3] = np.clip((.42 + .08 * (fine - .5) - .12 * f) * 255, 0, 255)
    for name, image in (("BC", colour), ("N", normal), ("MOS", mask)):
        cv2.imwrite(ROOT + name + ".png", image)


if __name__ == "__main__":
    main()
