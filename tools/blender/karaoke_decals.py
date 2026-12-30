"""Stains of the karaoke house, painted by numbers: a trail somebody was dragged along, soot over a fire, spilt beer, hands on a wall.

    python -X utf8 -I tools/blender/karaoke_decals.py [out folder]

Colour with cover in alpha (T_Env_KrDecal*_BC.png), as the decal shader of the kit wants it. No source pictures.
"""
import os
import sys

import cv2
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from env_textures import mix, noise, rgb, step  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
TREE = os.path.abspath(os.path.join(HERE, "..", ".."))
GOC = TREE if os.path.isdir(os.path.join(TREE, ".tmp", "asset-staging")) else os.path.abspath(os.path.join(TREE, "..", "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(GOC, ".tmp", "asset-work", "stage", "karaoke", "tex")
BLOOD, DRY = rgb("#3A0B08"), rgb("#1E0605")


def grid(h, w):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x / w, y / h


def fit(n, h, w):
    return cv2.resize(n, (w, h), interpolation=cv2.INTER_CUBIC)


def rim(a, w=0.03):
    """Nothing may touch the edge of a projector: it would end in a straight line."""
    h, s = a.shape; u, v = grid(h, s); r = s / h
    return a * step(0, w, np.minimum(u, 1 - u)) * step(0, w * r, np.minimum(v, 1 - v))


def save(name, colour, alpha):
    a = np.dstack([np.clip(colour, 0, 1), np.clip(alpha, 0, 1)])[..., [2, 1, 0, 3]]
    cv2.imwrite(os.path.join(OUT, "T_Env_KrDecal%s_BC.png" % name), (a * 255 + 0.5).astype(np.uint8)); print("DECAL", name, a.shape[:2], "phủ %.0f %%" % (alpha.mean() * 100), flush=True)


def drag():
    """A pool at the foot, then a broad smear that runs dry on its way up the picture; heels draw two darker lines in it."""
    H, W = 2048, 512; u, v = grid(H, W); t = 1 - v                       # t 0 at the pool, 1 where it ends
    sway = 0.045 * np.sin(t * 7.0) + 0.02 * np.sin(t * 17 + 1)
    c = 0.5 + sway; width = 0.26 - 0.07 * t + 0.02 * np.sin(t * 11)
    d = np.abs(u - c) / width
    fine = fit(noise(1024, 5, 1.1, (1, 40)), H, W); broad = fit(noise(512, 6, 1.9, (1, 6)), H, W); spots = fit(noise(1024, 7, 1.6), H, W)
    dry = step(0.10, 1.0, t)
    smear = step(1.08, 0.72, d + 0.25 * (broad - 0.5)) * (1 - 0.35 * dry) * step(0.28 + 0.36 * dry, 0.62 + 0.30 * dry, fine * 0.7 + broad * 0.5)
    heels = sum(step(0.030, 0.012, np.abs(u - c - o - 0.012 * np.sin(t * 23 + o * 40))) for o in (-0.085, 0.10)) * step(0.32 + 0.4 * dry, 0.62 + 0.3 * dry, fine)
    blot = fit(noise(512, 8, 2.3), H, W); pr = np.hypot((u - 0.47) / 0.36, (v - 0.905) / 0.072) + 0.95 * (blot - 0.5) + 0.12 * (spots - 0.5)
    pool = step(1.02, 0.90, pr)
    drops = np.zeros((H, W), np.float32); rng = np.random.default_rng(12)
    for _ in range(70):
        x, y, r = rng.uniform(0.08, 0.92), rng.uniform(0.03, 0.97), rng.uniform(1.5, 7); cv2.ellipse(drops, (int(x * W), int(y * H)), (int(r), int(r * rng.uniform(1, 1.8))), 0, 0, 360, float(rng.uniform(0.6, 1)), -1, cv2.LINE_AA)
    a = np.clip(np.maximum.reduce([smear * 0.86, heels * 0.9, pool * 0.95, drops * 0.8 * (1 - 0.5 * t)]), 0, 1) * step(1.0, 0.86, t + 0.10 * (broad - 0.5))
    save("Drag", mix(BLOOD, DRY, np.clip(0.35 + 0.8 * pool * step(0.8, 0.2, pr) + 0.3 * (spots - 0.5), 0, 1)), rim(a, 0.05))


def soot():
    """Smoke that climbed a wall: a white-hot foot, a black throat, and a fan of grey above."""
    S = 1024; u, v = grid(S, S); t = 1 - v
    lift = noise(S, 21, 2.0, (1, 3)); fine = noise(S, 22, 1.4, (1, 2)); lick = noise(S, 23, 1.7, (1, 7))
    width = 0.12 + 0.30 * step(0.0, 0.95, t) + 0.10 * (lift - 0.5)
    body = step(1.15, 0.15, np.abs(u - 0.5 - 0.10 * (lift - 0.5)) / width)
    tongues = step(0.30, 0.75, lick) * step(0.9, 0.35, t)
    a = body * (0.55 + 0.45 * fine) * step(0.0, 0.10, t) * step(1.0, 0.55, t + 0.22 * (lift - 0.5)) + 0.35 * body * tongues
    ash = step(0.16, 0.03, t) * step(0.22, 0.02, np.abs(u - 0.5)) * step(0.35, 0.7, fine)
    save("Soot", mix(rgb("#0B0908"), rgb("#8E867C"), np.clip(ash, 0, 1) * 0.7), rim(np.clip(a, 0, 0.96), 0.08))


def spill():
    """Beer that ran and dried: thin inside, darker where the edge stood still, with a few arms and drops."""
    S = 1024; u, v = grid(S, S); warp = noise(S, 31, 2.4); small = noise(S, 32, 1.7); rng = np.random.default_rng(33)
    field = np.exp(-(((u - 0.46) / 0.21) ** 2 + ((v - 0.52) / 0.15) ** 2))
    for _ in range(11):
        a, r = rng.uniform(0, 6.283), rng.uniform(0.14, 0.33); s = rng.uniform(0.035, 0.09)
        field += 0.75 * np.exp(-(((u - 0.46 - np.cos(a) * r) / s) ** 2 + ((v - 0.52 - np.sin(a) * r * 0.8) / (s * 0.8)) ** 2))
    f = field + 0.55 * (warp - 0.5) + 0.12 * (small - 0.5); inside = step(0.36, 0.42, f); edge = step(0.34, 0.40, f) * step(0.62, 0.43, f)
    ring = sum(step(0.006, 0.002, np.abs(np.hypot(u - x, v - y) - 0.036)) * step(0.25, 0.6, small) for x, y in ((0.80, 0.24), (0.76, 0.31), (0.17, 0.78)))
    a = np.clip(inside * (0.30 + 0.18 * small) + edge * 0.42 + ring * 0.5, 0, 0.85)
    save("Spill", mix(rgb("#5A3A14"), rgb("#2A1808"), np.clip(edge + 0.4 * small, 0, 1)), rim(a, 0.05))


def hands():
    """Three hands on a wall; two of them slid down."""
    S = 1024; out = np.zeros((S, S), np.float32); rng = np.random.default_rng(41); grain = noise(S, 42, 1.3); drag_ = noise(S, 43, 1.2, (1, 60))
    def hand(cx, cy, size, turn, flip, slide):
        im = np.zeros((S, S), np.float32); k = size / 100.0; ca, sa = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        P = lambda x, y: (int(cx + (x * flip * ca - y * sa) * k), int(cy + (x * flip * sa + y * ca) * k))
        cv2.ellipse(im, P(0, 6), (int(27 * k), int(31 * k)), turn, 0, 360, 1.0, -1, cv2.LINE_AA); cv2.ellipse(im, P(3, 10), (int(12 * k), int(14 * k)), turn, 0, 360, 0.72, -1, cv2.LINE_AA)
        for x0, y0, x1, y1, w in ((-20, -22, -27, -58, 11), (-8, -28, -11, -72, 11), (6, -28, 7, -70, 11), (19, -21, 25, -56, 10), (26, 8, 50, -16, 12)):
            cv2.line(im, P(x0, y0), P(x1, y1), 1.0, max(1, int(w * k)), cv2.LINE_AA); cv2.circle(im, P(x1, y1), int(w * 0.62 * k), 1.0, -1, cv2.LINE_AA)
            cut = 0.42; cv2.line(im, P(x0 + (x1 - x0) * cut - 7, y0 + (y1 - y0) * cut), P(x0 + (x1 - x0) * cut + 7, y0 + (y1 - y0) * cut), 0.55, max(1, int(2.2 * k)), cv2.LINE_AA)
        im = cv2.GaussianBlur(im, (0, 0), 1.6 * k)
        if slide:
            n = int(slide); acc = im.copy(); kernel = np.zeros((2 * n + 1, 1), np.float32); kernel[n:, 0] = np.linspace(1, 0, n + 1) ** 1.3; kernel /= kernel.sum()
            tail = cv2.filter2D(im, -1, cv2.flip(kernel, 0), borderType=cv2.BORDER_CONSTANT); tail = np.clip(tail / (tail.max() + 1e-6), 0, 1) * step(0.25, 0.72, drag_); acc = np.maximum(acc, tail * 0.85); im = acc
        return im * float(rng.uniform(0.85, 1))
    for h in (hand(300, 250, 150, -14, 1, 300), hand(640, 330, 158, 9, -1, 420), hand(840, 170, 140, 22, 1, 0)):
        out = np.maximum(out, h)
    a = np.clip(out * step(0.10, 0.62, grain + 0.35 * out), 0, 0.93)
    save("Hands", mix(BLOOD, DRY, 0.25 + 0.5 * grain), rim(a, 0.03))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for paint in (drag, soot, spill, hands):
        paint()
