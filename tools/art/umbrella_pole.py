"""python -I tools/art/umbrella_pole.py [asset root] [out root]   Repaints the pole of the market umbrella (env_textures.py draws the rest).

Old cream paint, dirty and rusty, instead of clean white: people stand half a metre from it with a lamp in the hand.
Run it once on the texture env_textures.py wrote; a second run would darken it again, so it stops when the pole is dark already.
"""
import sys

import cv2
import numpy as np

SOURCE = sys.argv[1] if len(sys.argv) > 1 else "Assets/GameZombie"
OUT = sys.argv[2] if len(sys.argv) > 2 else SOURCE
FILE = "/Art/Textures/Surfaces/T_Env_Umbrella_BC.png"
# x from, x to, y from, y to in 1024: the long tube, the short tube with its hub.
PARTS = [(953, 1024, 0, 1024), (552, 598, 490, 998)]
rng = np.random.default_rng(143)


def noise(h, w, wide, high):
    n = cv2.GaussianBlur(np.tile(rng.standard_normal((h, w)).astype(np.float32), (3, 3)), (0, 0), sigmaX=wide, sigmaY=high)[h:2 * h, w:2 * w]
    return (n - n.min()) / (n.max() - n.min())


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def linear(c):
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def screen(c):
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def main():
    image = cv2.imread(SOURCE + FILE)
    if linear(image[:, 965:1010] / 255.).mean() < .3:
        sys.exit("the pole is dark already")
    for x0, x1, y0, y1 in PARTS:
        place = np.s_[y0:y1, x0:x1]
        old = linear(image[place][..., ::-1] / 255.)
        h, w = old.shape[:2]
        light = old @ np.array([.2126, .7152, .0722])
        paint = np.array([.32, .29, .215]) * np.clip(light / .5, .25, 1.15)[..., None]
        grime = .6 * noise(h, w, 2.5, 60) + .4 * noise(h, w, 7, 14)
        paint = paint * (1 - .6 * step(.4, .75, grime))[..., None]
        spots = .65 * noise(h, w, 6, 16) + .35 * noise(h, w, 1.6, 2.5)
        rust = np.array([.115, .045, .018]) * (.6 + .9 * noise(h, w, 1.5, 3))[..., None]
        paint += (rust - paint) * step(.6, .66, spots)[..., None]
        hit = (light > .015)[..., None]      # the black between the parts stays
        image[place] = np.where(hit, screen(np.clip(paint, 0, 1)) * 255, image[place][..., ::-1])[..., ::-1]
        print("part", x0, y0, "albedo %.2f -> %.2f, brightest twentieth %.2f" % (light[light > .015].mean(), paint[hit[..., 0]].mean(), np.percentile(paint[hit[..., 0]].mean(1), 95)))
    cv2.imwrite(OUT + FILE, image)


if __name__ == "__main__":
    main()
