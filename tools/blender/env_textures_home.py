"""Textures of the house and bus-station props: one 2K atlas (Home) and the glowing screen (TVStatic).

    python -I tools/blender/env_textures_home.py

Everything is drawn here from fixed seeds; the lettering uses the two OFL fonts of the kit (TPA-117, TPA-118).
Writes the atlas rectangles to .tmp/env-work/home.json, read by env_kit_build.py.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cv2
import numpy as np
from PIL import Image, ImageDraw

import env_textures as T
from env_textures import mix, noise, rgb, step

S = 2048
RECTS = {
    "mat": (0, 0, 640, 1024), "curtain": (640, 0, 512, 1024), "wood_v": (1152, 0, 512, 512), "wood_h": (1664, 0, 384, 512),
    "calendar": (1152, 512, 256, 384), "plaid": (1408, 512, 384, 384), "pillow": (1792, 512, 256, 256), "altar_cloth": (1152, 896, 256, 128),
    "shirt_stripe": (0, 1024, 384, 384), "shirt_check": (384, 1024, 384, 384), "blouse": (768, 1024, 384, 384), "jeans": (1152, 1024, 384, 384), "towel": (1536, 1024, 512, 384),
    "suitcase": (0, 1408, 384, 384), "backpack": (384, 1408, 384, 384), "timetable": (768, 1408, 768, 384), "ticket_sign": (1536, 1408, 512, 192), "ticket_notice": (1536, 1600, 512, 192),
    "mirror": (0, 1792, 256, 256), "card_notice": (256, 1792, 512, 256),
}


def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x, y


def crop(n, w, h):
    return n[:h, :w]


def flowers(w, h, bg, petals, leaf, count, r, seed):
    """Printed cotton: small five-petal flowers, drawn at twice the size and reduced."""
    rng = np.random.default_rng(seed)
    im = Image.new("RGB", (w * 2, h * 2), bg)
    d = ImageDraw.Draw(im)
    for i in range(count):
        x, y, q, a = rng.uniform(0, w * 2), rng.uniform(0, h * 2), r * 2 * rng.uniform(0.7, 1.2), rng.uniform(0, 6)
        for k in (0.4, 2.6):
            lx, ly = x + np.cos(a + k) * q * 1.6, y + np.sin(a + k) * q * 1.6
            d.ellipse([lx - q * 0.8, ly - q * 0.4, lx + q * 0.8, ly + q * 0.4], fill=leaf)
        for k in range(5):
            px, py = x + np.cos(a + k * 1.2566) * q * 0.7, y + np.sin(a + k * 1.2566) * q * 0.7
            d.ellipse([px - q * 0.55, py - q * 0.55, px + q * 0.55, py + q * 0.55], fill=petals[i % len(petals)])
        d.ellipse([x - q * 0.3, y - q * 0.3, x + q * 0.3, y + q * 0.3], fill="#c9a03a")
    return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255


def page(w, h, bg, draw):
    im = Image.new("RGB", (w, h), bg)
    draw(ImageDraw.Draw(im))
    return np.asarray(im, np.float32) / 255


def home():
    bc, ht = np.zeros((S, S, 3), np.float32) + 0.3, np.zeros((S, S), np.float32)
    sm, mt, dirt = np.full((S, S), 0.15, np.float32), np.zeros((S, S), np.float32), np.ones((S, S), np.float32)

    def put(name, c, height=0.0, smooth=0.12, metal=0.0, grime=1.0):
        x, y, w, h = RECTS[name]
        s = np.s_[y:y + h, x:x + w]
        bc[s], ht[s], sm[s], mt[s], dirt[s] = c, height, smooth, metal, grime

    def size(name):
        return RECTS[name][2:]

    # Reed sleeping mat: fine ribs across, warp threads along, red and green bands near the edges.
    w, h = size("mat"); x, y = grid(w, h)
    n = noise(2048, 301, 1.0, stretch=(24, 1), low=2)
    c = mix(np.broadcast_to(rgb("#b79c62"), (h, w, 3)), rgb("#8d7440"), crop(n, w, h))
    for a, b, col in ((0.05, 0.085, "#8c2f28"), (0.095, 0.11, "#2f6148"), (0.12, 0.14, "#8c2f28")):
        for u in (x / w, 1 - x / w):
            c = mix(c, rgb(col), (((u > a) & (u < b)) * 0.85).astype(np.float32))
    dx, dy = np.abs(((x / w * 5) % 1) - 0.5), np.abs(((y / h * 8) % 1) - 0.5)
    diamond = (np.abs(dx + dy - 0.3) < 0.05) & (x / w > 0.18) & (x / w < 0.82)
    c = mix(c, rgb("#8c2f28"), diamond.astype(np.float32) * 0.7)
    edge = ((x < 14) | (x > w - 14) | (y < 14) | (y > h - 14)).astype(np.float32)
    c = mix(c, rgb("#6d2a2a"), edge)
    put("mat", c * (0.86 + 0.14 * np.sin(y * 1.57))[..., None], np.sin(y * 1.57) * 0.5 + ((x % 40) < 3) * -0.8, 0.28)

    def cloth(name, c, seed, folds=10.0, smooth=0.1):
        w, h = size(name); x, y = grid(w, h)
        weave = ((x // 2 + y // 2) % 2)
        fold = crop(noise(2048, seed, 3.0, stretch=(1, 1), low=4), w, h)
        put(name, c * (0.82 + 0.3 * fold)[..., None] * (0.95 + 0.07 * weave)[..., None], fold * folds + weave * 0.5, smooth)

    w, h = size("curtain")
    c = flowers(w, h, "#7d8f86", ["#a8483f", "#c7b9a0", "#b0702f"], "#46604a", 150, 15, 310)
    x, y = grid(w, h)
    c = mix(c, rgb("#7a3a34"), ((y > h - 46) | (y < 20)).astype(np.float32) * 0.8)
    cloth("curtain", c, 311, 5)
    w, h = size("pillow"); cloth("pillow", flowers(w, h, "#a88f96", ["#8c3f52", "#c9bda8"], "#5e7258", 34, 11, 312), 313, 14)
    w, h = size("blouse"); cloth("blouse", flowers(w, h, "#5a3a5e", ["#b98a96", "#bda55c"], "#4c6a56", 130, 7, 314), 315, 14)

    def stripes(name, base, bands, seed, across=False):
        w, h = size(name); x, y = grid(w, h); c = np.broadcast_to(rgb(base), (h, w, 3))
        for col, period, start, width, axis, alpha in bands:
            c = mix(c, rgb(col), ((((x if axis == 0 else y) - start) % period < width) * alpha).astype(np.float32))
        cloth(name, c, seed, 14)
    stripes("shirt_stripe", "#a5a69b", [("#2f4663", 32, 0, 10, 0, .85), ("#7a2f2c", 32, 20, 3, 0, .8)], 320)
    stripes("shirt_check", "#8f7a56", [("#5a2622", 64, 0, 24, 0, .6), ("#5a2622", 64, 0, 24, 1, .6), ("#23303a", 64, 40, 5, 0, .8), ("#23303a", 64, 40, 5, 1, .8)], 321)
    stripes("towel", "#a9a08a", [("#8a3b35", 384, 24, 26, 1, .8), ("#8a3b35", 384, 334, 26, 1, .8), ("#3c6275", 384, 60, 10, 1, .8), ("#3c6275", 384, 316, 10, 1, .8)], 322)
    w, h = size("jeans"); x, y = grid(w, h)
    fade = crop(noise(2048, 323, 2.2, low=4), w, h)
    c = mix(np.broadcast_to(rgb("#26364b"), (h, w, 3)), rgb("#5a6c80"), step(0.4, 0.95, fade) * 0.8) * (0.9 + 0.12 * ((x + y) % 4 < 2))[..., None]
    c = mix(c, rgb("#9a7440"), (((np.abs(x - w * 0.5) < 2) | (y < 4)) * 0.6).astype(np.float32))
    cloth("jeans", c, 324, 12)

    # Woven plastic bag ("túi dứa"): red, blue and white plaid.
    w, h = size("plaid"); x, y = grid(w, h); c = np.broadcast_to(rgb("#b9b5a8"), (h, w, 3))
    for axis in (x, y):
        for a, b, col in ((0, 34, "#9c2d2b"), (44, 50, "#9c2d2b"), (62, 92, "#2b4d86")):
            c = mix(c, rgb(col), (((axis % 96) >= a) & ((axis % 96) < b)).astype(np.float32) * 0.55)
    crease = crop(noise(2048, 330, 2.4, low=5), w, h)
    put("plaid", c * (0.8 + 0.35 * crease)[..., None], crease * 22 + ((x // 3 + y // 3) % 2) * 0.6, 0.4)

    # Varnished furniture wood, grain along and across.
    def wood(name, seed, vertical):
        w, h = size(name)
        lines = noise(1024, seed, 1.3, stretch=(1, 18) if vertical else (18, 1), low=2)[:h, :w]
        fine = noise(1024, seed + 1, 0.8, stretch=(1, 40) if vertical else (40, 1), low=6)[:h, :w]
        worn = crop(noise(1024, seed + 2, 1.7, low=2), w, h)
        c = mix(np.broadcast_to(rgb("#5d3220"), (h, w, 3)), rgb("#2c170f"), step(0.25, 0.85, lines))
        c = mix(c, rgb("#8a5b38"), step(0.72, 0.9, worn) * 0.6) * (0.85 + 0.3 * fine)[..., None]
        put(name, c, lines * 1.5 + fine * 0.8, 0.52 - 0.3 * step(0.6, 0.9, worn))
    wood("wood_v", 340, True); wood("wood_h", 344, False)

    w, h = size("altar_cloth"); x, y = grid(w, h)
    c = np.broadcast_to(rgb("#7c1d18"), (h, w, 3))
    c = mix(c, rgb("#a8812f"), ((y > h - 16) | (np.abs(np.hypot((x % 64) - 32, y - 52) - 17) < 3) | (np.hypot((x % 64) - 32, y - 52) < 6)).astype(np.float32) * 0.9)
    cloth("altar_cloth", c, 350, 4, 0.3)

    def calendar(d):
        w, h = size("calendar")
        d.rectangle([0, 0, w, 120], fill="#6f8f9a"); d.ellipse([150, 24, 206, 80], fill="#d5b25a")
        d.polygon([(0, 120), (60, 60), (110, 104), (160, 70), (256, 120)], fill="#44685a"); d.rectangle([0, 104, w, 124], fill="#35566a")
        d.polygon([(40, 112), (92, 112), (84, 119), (48, 119)], fill="#5d3a24"); d.polygon([(66, 74), (66, 110), (90, 110)], fill="#b98a4a")
        d.rectangle([0, 124, w, 160], fill="#8d1f1b")
        T.text(d, (10, 124, w - 10, 160), "THÁNG MƯỜI HAI", "bold", "#efe6cf")
        T.text(d, (10, 168, w - 10, 312), "26", "bold", "#8d1f1b")
        T.text(d, (10, 314, w - 10, 348), "THỨ BẢY", "bold", "#24302c"); T.text(d, (10, 350, w - 10, 376), "MƯA LỚN CẢ NGÀY", "cond", "#24302c")
    put("calendar", page(*size("calendar"), "#d3cbb4", calendar), 0, 0.2)

    # Hard suitcase and backpack fronts.
    w, h = size("suitcase"); x, y = grid(w, h)
    rib = np.clip(np.cos(x / w * np.pi * 16) * 3, -1, 1) * ((y > 40) & (y < h - 40))
    scratch = step(0.8, 0.95, crop(noise(1024, 360, 0.9, stretch=(4, 1), low=4), w, h))
    put("suitcase", mix(np.broadcast_to(rgb("#5b2f33"), (h, w, 3)), rgb("#9a8077"), scratch * 0.6) * (0.9 + 0.1 * rib)[..., None], rib * 4, 0.45 - 0.2 * scratch)
    w, h = size("backpack"); x, y = grid(w, h)
    c = np.broadcast_to(rgb("#37453a"), (h, w, 3)); pocket = (np.abs(x - w / 2) < 120) & (y > 190) & (y < 350)
    c = mix(c, rgb("#2a352d"), pocket.astype(np.float32))
    zipper = ((np.abs(y - 200) < 5) & pocket) | (np.abs(y - 70) < 5) | ((np.abs(np.abs(x - w / 2) - 80) < 11) & (y < 190))
    c = mix(c, rgb("#17191a"), zipper.astype(np.float32))
    cloth("backpack", c, 362, 16)
    x0, y0, w, h = RECTS["backpack"]; ht[y0:y0 + h, x0:x0 + w] += pocket * 6.0 + zipper * 3.0

    def board(d):
        w, h = size("timetable")
        d.rectangle([6, 6, w - 7, h - 7], outline="#d8d4c4", width=4); T.text(d, (20, 10, w - 20, 84), "GIỜ XE CHẠY", "bold", "#e2c24c")
        rows = (("ĐÈO SƯƠNG", "17:30", "ĐÃ CHẠY"), ("CHỢ NỔI", "18:15", "HỦY"), ("RỪNG THÔNG", "19:00", "HỦY"), ("CẢNG CŨ", "20:45", "HỦY"), ("LÀNG MUỐI", "22:00", "CHỜ LỆNH"))
        for i, (a, b, s) in enumerate(rows):
            y = 90 + i * 56
            d.line([16, y, w - 16, y], fill="#7c8f9c", width=2)
            for (p, q), t, col in (((24, 330), a, "#e4e0d0"), ((340, 500), b, "#e4e0d0"), ((510, w - 20), s, "#e0705c" if s == "HỦY" else "#e2c24c")):
                T.text(d, (p, y + 6, q, y + 52), t, "cond", col)
    put("timetable", page(*size("timetable"), "#20384a", board), 0, 0.35)
    put("ticket_sign", page(*size("ticket_sign"), "#1f4a7c", lambda d: (d.rectangle([8, 8, 503, 183], outline="#e4dcc4", width=5), T.text(d, (20, 14, 492, 126), "BÁN VÉ", "bold", "#e4dcc4"),
                                                                    T.text(d, (20, 128, 492, 176), "XIN XẾP HÀNG", "cond", "#e2c24c"))), 0, 0.4)
    put("ticket_notice", page(*size("ticket_notice"), "#c9c2a8", lambda d: (T.text(d, (16, 12, 496, 110), "HẾT VÉ", "bold", "#8d1f1b"), T.text(d, (16, 112, 496, 178), "XE NGỪNG CHẠY DO MƯA LŨ", "cond", "#25221e"))), 0, 0.15)
    put("card_notice", page(*size("card_notice"), "#8f7149", lambda d: (T.text(d, (20, 20, 492, 130), "CÒN NGƯỜI", "bold", "#231d18"), T.text(d, (20, 132, 492, 236), "XIN CỨU", "bold", "#6e1712"))), 0, 0.12)
    w, h = size("mirror"); x, y = grid(w, h)
    spots = step(0.62, 0.9, crop(noise(1024, 370, 1.5, low=3), w, h)) * (0.4 + 0.6 * step(60, 128, np.maximum(np.abs(x - 128), np.abs(y - 128))))
    put("mirror", mix(np.broadcast_to(rgb("#b9c2c2"), (h, w, 3)), rgb("#4a4338"), spots), 0, 0.95 - 0.7 * spots, 1 - spots, 0.4)

    # Damp stains and dust over everything, independent of the panels.
    blot, streak, hi = noise(S, 380, 2.0, low=4), noise(S, 381, 1.5, stretch=(1, 7), low=4), noise(S, 382, 0.5)
    g = np.clip(0.55 * step(0.55, 0.95, blot) + 0.35 * step(0.6, 1, streak), 0, 0.7) * dirt
    bc = mix(bc, rgb("#352e25"), g) * (0.94 + 0.12 * hi[..., None])
    T.write_set("Home", bc, T.normal(cv2.GaussianBlur(ht, (0, 0), 0.7), 1.0), np.clip(sm - 0.3 * g + 0.05 * (hi - 0.5), 0.04, 0.96), mt, 1.0)
    with open(os.path.join(T.ROOT, ".tmp", "env-work", "home.json"), "w", encoding="utf-8") as f:
        json.dump({"size": S, "rects": RECTS}, f, indent=1)


def tv():
    """A tube television without a signal: snow, scan lines, one rolling bar."""
    N = 512
    rng = np.random.default_rng(390)
    snow = cv2.resize(rng.random((N // 2, N // 4), dtype=np.float32), (N, N), interpolation=cv2.INTER_NEAREST) ** 1.6
    x, y = grid(N, N)
    v = snow * (0.7 + 0.3 * (y % 4 < 2)) * (1 - 0.55 * np.exp(-((y - 340) / 46) ** 2)) + 0.25 * np.exp(-((y - 260) / 12) ** 2) * snow
    r = np.hypot((x - 256) / 256, (y - 256) / 256)
    v = v * step(1.35, 0.6, r)
    e = v[..., None] * rgb("#b4cce0")
    dust = noise(N, 391, 1.8)
    T.write_set("TVStatic", np.broadcast_to(rgb("#101416"), (N, N, 3)) * (0.8 + 0.5 * dust[..., None]), np.broadcast_to(np.array([.5, .5, 1], np.float32), (N, N, 3)), 0.88 - 0.35 * step(0.5, 1, dust))
    T.save("TVStatic", "E", e)


if __name__ == "__main__":
    home()
    tv()
