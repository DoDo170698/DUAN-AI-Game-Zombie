"""The trip map, the route boards, the boss name plate and the light-ring lamps.

    python -I tools/art/run_ui.py [map overlays places route boss lamps sheet]
    python -I tools/art/run_ui.py install <.../Assets/GameZombie>      map and route files, with .meta

Everything is drawn by this script; the only outside material is the project's OFL fonts (TPA-117, 118, 119).
Map and route files go to .tmp/art/run-ui (with layout.json: where each piece sits on the map), the boss files to
.tmp/art/boss. The noise is seeded, so a rerun gives the same files.
"""
import hashlib
import json
import math
import os
import re
import shutil
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cards import crumple, grain, line_noise, noise, rgb, rng  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT, BOSS = ROOT / ".tmp/art/run-ui", ROOT / ".tmp/art/boss"
FONTS = ROOT / ".tmp/asset-staging/downloads/googlefonts"
TEXT, BOLD = FONTS / "bevietnampro/BeVietnamPro-Regular.ttf", FONTS / "bevietnampro/BeVietnamPro-Bold.ttf"
ANTON = FONTS / "anton/Anton-Regular.ttf"
BLUE, RED = "#22397F", "#A8231F"
S = 2                                           # drawing scale


# ---------------------------------------------------------------- pen
def skeleton(m):
    """Centre line of a shape (Zhang-Suen), so that a printed letter becomes a pen stroke."""
    a = np.pad(m.astype(np.uint8), 1)
    while True:
        removed = 0
        for step in (0, 1):
            n = [np.roll(a, s, (0, 1)) for s in ((1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1), (0, 1), (1, 1))]
            count = sum(q.astype(int) for q in n)
            turns = sum(((n[i] == 0) & (n[(i + 1) % 8] == 1)).astype(int) for i in range(8))
            p2, p4, p6, p8 = n[0], n[2], n[4], n[6]
            c = (p2 * p4 * p6 == 0) & (p4 * p6 * p8 == 0) if step == 0 else (p2 * p4 * p8 == 0) & (p2 * p6 * p8 == 0)
            gone = (a == 1) & (count >= 2) & (count <= 6) & (turns == 1) & c
            a[gone] = 0
            removed += int(gone.sum())
        if not removed:
            return a[1:-1, 1:-1] > 0


class Pen:
    """A sheet of ink coverage (0..1) that is drawn on in file pixels."""

    def __init__(self, w, h, seed, width=3.4, wobble=1.6):
        self.w, self.h, self.width, self.wobble = w, h, width, wobble
        self.m = np.zeros((h * S, w * S), np.uint8)
        self.r = rng("pen " + seed)

    def path(self, pts, closed=False):
        """A smooth hand line through the points."""
        p = np.array(pts, float)
        if closed:
            p = np.vstack([p, p[:1]])
        d = np.hypot(*np.diff(p, axis=0).T)
        t = np.r_[0, np.cumsum(d)]
        n = max(int(t[-1] / 5), 2)
        q = np.c_[np.interp(np.linspace(0, t[-1], n), t, p[:, 0]), np.interp(np.linspace(0, t[-1], n), t, p[:, 1])]
        k = max(int(n / 9) + 4, 4)
        for c in (0, 1):                        # a slow shake; the ends stay where they were put
            q[:, c] += np.interp(np.linspace(0, 1, n), np.linspace(0, 1, k), self.r.normal(0, self.wobble, k))
        return q

    def _put(self, q, w, value=255):
        cv2.polylines(self.m, [np.round(q * S * 16).astype(np.int32)], False, value, max(1, round(w * S)), cv2.LINE_AA, 4)

    def line(self, *pts, w=None, twice=False, closed=False):
        for _ in range(2 if twice else 1):
            self._put(self.path(pts, closed), w or self.width)

    def curve(self, *pts, w=None, twice=False, closed=False):
        self.line(*spline(pts, closed), w=w, twice=twice)

    def ring(self, cx, cy, rx, ry=None, w=None, turns=1.06, start=None, twice=False):
        a0 = self.r.uniform(0, 6) if start is None else start
        for _ in range(2 if twice else 1):
            a = a0 + np.linspace(0, 2 * np.pi * turns, 40)
            g = 1 + .05 * np.linspace(-1, 1, 40)
            self.line(*np.c_[cx + rx * g * np.cos(a), cy + (ry or rx) * g * np.sin(a)], w=w)

    def box(self, x0, y0, x1, y1, w=None, twice=False):
        o = 5
        for a, b in (((x0 - o, y0), (x1 + o, y0)), ((x1, y0 - o), (x1, y1 + o)), ((x1 + o, y1), (x0 - o, y1)), ((x0, y1 + o), (x0, y0 - o))):
            self.line(a, b, w=w, twice=twice)

    def fill(self, *pts):
        cv2.fillPoly(self.m, [np.round(self.path(pts, True) * S * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)

    def clear(self, *pts):
        cv2.fillPoly(self.m, [np.round(np.array(pts, float) * S * 16).astype(np.int32)], 0, cv2.LINE_AA, 4)

    def hatch(self, x0, y0, x1, y1, gap=9, lean=.6, w=None):
        """Slanted strokes inside a box."""
        dx = (y1 - y0) * lean
        x = x0 - dx
        while x < x1:
            a, b = np.array([x + dx, y0]), np.array([x, y1])
            t = [np.clip((v - a[0]) / (b[0] - a[0]), 0, 1) for v in (x1, x0)]
            if t[1] > t[0]:
                self.line(a + (b - a) * t[0], a + (b - a) * t[1], w=w or self.width * .7)
            x += gap * self.r.uniform(.8, 1.2)

    def write(self, s, x, y, size, w=None, slant=.12, turn=0., at="l"):
        """Hand printing: the skeleton of a plain letter, redrawn with the pen. y is the baseline."""
        k = 3.0                                 # letters are thinned at a fixed fine size
        f = ImageFont.truetype(str(TEXT), int(40 * k))
        wide = int(f.getlength(s) * 1.12 + 200)
        im = Image.new("L", (wide, int(100 * k)))
        d = ImageDraw.Draw(im)
        cx = 80.
        for c in s:
            j = self.r.normal(0, 1, 3)
            g = ImageFont.truetype(str(TEXT), int(40 * k * (1 + .035 * j[0])))
            d.text((cx, 62 * k + 2.2 * j[1]), c, 255, g, "ls")
            cx += f.getlength(c) * (1.03 + .02 * j[2])
        solid = np.array(im) > 128
        sk = skeleton(solid)
        n, lab, st, _ = cv2.connectedComponentsWithStats(solid.astype(np.uint8))
        spot = (st[:, 4] < 420) & (np.maximum(st[:, 2], st[:, 3]) < 26)            # dots would thin away to nothing
        spot[0] = False
        sk = (sk | spot[lab]).astype(np.uint8) * 255
        q = size / 40 * S / k
        pen = max(1, int(round((w or self.width) * S / q)))
        sk = cv2.dilate(sk, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (pen, pen)))
        yy, xx = np.mgrid[0:sk.shape[0], 0:sk.shape[1]].astype(np.float32)
        sk = cv2.remap(sk, xx + 3.5 * noise(self.r, sk.shape, 60), yy + 3.0 * noise(self.r, sk.shape, 75), cv2.INTER_LINEAR)
        off = {"l": 80, "m": (cx + 80) / 2, "r": cx}[at]
        c, z = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        m = np.array([[c, -z], [z, c]]) @ np.array([[1, -slant], [0, 1]]) * q
        t = np.array([x * S, y * S]) - m @ np.array([off, 62 * k])
        layer = cv2.warpAffine(sk, np.c_[m, t].astype(np.float32), (self.m.shape[1], self.m.shape[0]), flags=cv2.INTER_AREA)
        self.m = np.maximum(self.m, layer)

    def ink(self, skip=1.0):
        """Coverage at file size: the ball skips a little, and the pressure is uneven."""
        a = cv2.resize(self.m, (self.w, self.h), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
        sh = a.shape
        press = np.clip(.88 + .10 * noise(self.r, sh, 46) + .07 * noise(self.r, sh, 2.4), .45, 1)
        return a * (1 - skip * (1 - press))


def spline(pts, closed=False, n=14):
    """Catmull-Rom through the points."""
    p = [np.array(q, float) for q in pts]
    p = [p[-1]] + p + p[:2] if closed else [2 * p[0] - p[1]] + p + [2 * p[-1] - p[-2]]
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1:i + 3]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]


def over(col, ink, colour):
    """Ink soaks into the paper: multiply rather than cover."""
    c = rgb(colour) / 255
    return col * (1 - ink[..., None] * (1 - c * .92))


def save(path, col, a):
    im = np.dstack([np.clip(col, 0, 255), np.clip(a, 0, 1) * 255]).round().astype(np.uint8)
    if (im[..., 3] > 128).any():
        im[im[..., 3] == 0, :3] = im[im[..., 3] > 128, :3].mean(0).round()
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(im, "RGBA").save(path, optimize=True)


def flat(path, ink, colour):
    """One colour, the drawing in the alpha."""
    save(path, np.ones(ink.shape + (3,), np.float32) * rgb(colour), ink)


# ---------------------------------------------------------------- the map
MW, MH = 2048, 1024
SHOPS = [(590, 470), (1085, 470), (1580, 470)]
BUS, SKULL = (1830, 640), (1770, 388)
# Two places in every stage but the last, above the road and below it. What stands there is up to the seed of the run.
SPOTS = [((330, 300), (385, 800)), ((835, 300), (858, 800)), ((1330, 300), (1375, 800))]
PLACE = 360                                     # a place is a square of this size, for the interface to put on a spot
# the way, by stage; where it passes each stop
LEGS = {"1": [(104, 640), (190, 600), (300, 556), (420, 584), (510, 578), (590, 548)],
        "2": [(590, 548), (680, 584), (790, 596), (900, 556), (1000, 574), (1085, 548)],
        "3": [(1085, 548), (1170, 584), (1290, 560), (1400, 594), (1500, 582), (1580, 546)],
        "4": [(1580, 546), (1640, 600), (1660, 700), (1740, 764), (1840, 772), (1972, 768)]}


def paper():
    """The back of a sheet off a tear-off calendar: thin, once folded in four, the date showing through."""
    r = rng("map paper")
    sh = (MH, MW)
    y, x = np.mgrid[0:MH, 0:MW].astype(np.float32)
    soft = {180: 1.6, 20: .5}
    lf = 26 + line_noise(r, MH, {120: 5, 26: 4, 8: 2.4, 3: 1.2})[:, None]             # torn off the block here
    a = np.clip(x - lf, 0, 1) * np.clip(MW - 16 + line_noise(r, MH, soft)[:, None] - x, 0, 1)
    a *= np.clip(y - 16 - line_noise(r, MW, soft)[None], 0, 1) * np.clip(MH - 16 + line_noise(r, MW, soft)[None] - y, 0, 1)
    for cy in (MH * .36, MH * .64):                                                    # staple holes
        a *= np.clip(np.hypot((x - 62) / .8, y - cy) - 9, 0, 1)
    v = crumple(r, sh, 34) * .028 + grain(r, sh) * .010 + noise(r, sh, 320) * .012
    for d in (x - MW * .5, y - MH * .5):                                               # folds
        v += .040 * np.tanh(d / 3) * np.exp(-np.abs(d) / 60) - .05 * np.exp(-(d / 1.6) ** 2)
    rim = np.minimum.reduce([x - 26, MW - 16 - x, y - 16, MH - 16 - y])
    v -= .10 * np.exp(-np.clip(rim, 0, None) / 16)
    col = rgb("#DDD2B2") * (1 + v[..., None])
    # the printed side, turned and mirrored, very faint
    g = Image.new("L", (MH, MW))
    d = ImageDraw.Draw(g)
    d.rectangle([60, 110, MH - 60, 300], fill=150)
    d.text((MH / 2, 246), "THÁNG MƯỜI", 0, ImageFont.truetype(str(BOLD), 104), "ms")
    d.text((MH / 2, 1330), "26", 255, ImageFont.truetype(str(BOLD), 940), "ms")
    d.text((MH / 2, 1580), "THỨ HAI", 205, ImageFont.truetype(str(BOLD), 130), "ms")
    d.text((MH / 2, 1740), "Bán anh em xa, mua láng giềng gần", 190, ImageFont.truetype(str(TEXT), 50), "ms")
    ghost = cv2.GaussianBlur(np.array(g.transpose(Image.FLIP_LEFT_RIGHT).rotate(90, expand=True)), (0, 0), 3.5).astype(np.float32) / 255
    col = over(col, ghost * (.085 + .02 * noise(r, sh, 90)), "#B4281E")
    # a glass stood here; a little sweat and dirt from the pocket
    for cx, cy, q, k in ((1690, 210, 92, .20), (1684, 214, 95, .10)):
        dd = np.hypot(x - cx, y - cy)
        col = over(col, np.exp(-((dd - q) / 3.4) ** 2) * k * np.clip(.6 + .5 * noise(r, sh, 60), 0, 1.3), "#7A5326")
    col = over(col, np.clip(noise(r, sh, 170) - .9, 0, 1) * .16, "#7A6236")
    return col, a


def tube_house(p, x, y, w, h, floors, seed=0):
    p.clear((x, y - h), (x + w, y - h), (x + w, y), (x, y))
    p.box(x, y - h, x + w, y)
    step = h / floors
    for i in range(floors):
        t = y - h + i * step
        if i:
            p.line((x - 4, t), (x + w + 4, t))
        if i < floors - 1:
            p.box(x + w * .28, t + step * .28, x + w * .72, t + step * .74, w=2.4)
            if (i + seed) % 2:
                p.hatch(x + w * .28, t + step * .28, x + w * .72, t + step * .74, 7)
    p.box(x + w * .18, y - step * .72, x + w * .82, y, w=2.6)
    for i in range(1, 5):                                          # roller door
        p.line((x + w * .18, y - step * .72 * i / 5), (x + w * .82, y - step * .72 * i / 5), w=2)


def shop(p, cx, cy):
    """The grocery: a low house, a striped awning, a barred door. cy is the ground."""
    x0, x1 = cx - 62, cx + 62
    p.clear((x0 - 16, cy - 122), (x1 + 16, cy - 122), (x1 + 16, cy), (x0 - 16, cy))
    p.box(x0, cy - 92, x1, cy)
    p.line((x0 - 16, cy - 62), (x0 - 2, cy - 94), (x1 + 2, cy - 94), (x1 + 16, cy - 62), twice=True)
    for i in range(6):
        a, b = x0 - 16 + i * 26, x0 + 10 + i * 26
        p.curve((a, cy - 62), ((a + b) / 2, cy - 50), (b, cy - 62))
        if i % 2 == 0:
            u, v = np.interp([a, b], [x0 - 16, x1 + 16], [x0 - 2, x1 + 2])
            for t in (.1, .4, .7, 1.0):
                p.line((u + (v - u) * t, cy - 93), (a + (b - a) * t, cy - 60), w=2.2)
    p.box(cx - 34, cy - 44, cx + 34, cy, w=2.6)
    for i in range(1, 5):
        p.line((cx - 34, cy - 44 + i * 9), (cx + 34, cy - 44 + i * 9), w=2)
    p.box(cx - 46, cy - 124, cx + 46, cy - 97, w=2.6)
    p.write("tạp hóa", cx, cy - 104, 21, w=2.4, at="m")


def draw_map():
    col, a = paper()
    p = Pen(MW, MH, "map")
    # the road: two edges of one lane, with a dashed middle
    for k, leg in LEGS.items():
        mid = np.array(spline(leg))
        d = np.gradient(mid, axis=0)
        nrm = np.c_[-d[:, 1], d[:, 0]] / np.maximum(np.hypot(*d.T), 1e-6)[:, None]
        for side in (-15, 15):
            p.line(*(mid + nrm * side), w=2.8)
    ways = {"clear": [q for leg in LEGS.values() for q in spline(leg)]}
    for x, y in ways["clear"]:                                     # junctions: wipe the crossing edges
        cv2.circle(p.m, (round(x * S), round(y * S)), round(12.0 * S), 0, -1, cv2.LINE_AA)

    # Ben Xe: the bus
    x, y = BUS
    p.clear((x - 132, y - 70), (x + 132, y - 70), (x + 132, y + 60), (x - 132, y + 60))
    p.curve((x - 132, y + 50), (x - 134, y - 50), (x - 118, y - 72), (x + 104, y - 72), (x + 126, y - 46), (x + 134, y + 50), twice=True)
    p.line((x - 132, y + 50), (x + 134, y + 50), twice=True)
    for i in range(4):
        p.box(x - 118 + i * 46, y - 52, x - 80 + i * 46, y - 14, w=2.6)
    p.box(x + 74, y - 50, x + 120, y + 48, w=2.6), p.line((x + 97, y - 50), (x + 97, y + 48), w=2.2)
    p.line((x - 128, y + 6), (x + 70, y + 6), w=2.4)
    for u in (x - 80, x + 44):
        p.clear(*[(u + 27 * math.cos(t), y + 52 + 27 * math.sin(t)) for t in np.linspace(0, 6.28, 24)])
        p.ring(u, y + 52, 25, twice=True), p.ring(u, y + 52, 9)
    for x, y in SHOPS:
        shop(p, x, y + 52)

    p.write("Bến Xe", 1750, 524, 56, w=5.2, turn=-3)
    p.line((1748, 542), (1846, 536), (1920, 530), twice=True)
    p.write("mình ở đây nè", 46, 704, 24, turn=2)
    p.write("còn đạn", 548, 664, 25, turn=-4), p.curve((588, 634), (590, 622), (586, 612), w=2.4), p.line((579, 621), (586, 610), (596, 619), w=2.4)
    p.write("nhớ kéo cửa cuốn", 985, 668, 25, turn=2), p.curve((1080, 638), (1086, 626), (1084, 614), w=2.4), p.line((1076, 623), (1084, 612), (1093, 621), w=2.4)
    p.write("nghỉ lần chót", 1530, 984, 25, turn=-2), p.curve((1600, 950), (1592, 720), (1584, 620), w=2.4), p.line((1574, 632), (1584, 618), (1594, 630), w=2.4)
    p.write("5 giờ sáng xe chạy", 1700, 852, 31, w=3.8, turn=-2)
    p.write("trễ là ở lại", 1740, 896, 27, turn=-2)
    p.line((1700, 866), (1800, 861), (1964, 856))
    # a compass, a tally of the six, and somebody's attempt at a dog
    p.line((96, 226), (96, 126), twice=True), p.line((82, 146), (96, 122), (110, 146)), p.write("B", 96, 112, 26, at="m")
    p.write("đủ 6 đứa", 1110, 772, 25, w=3.2, turn=-2, at="m"), p.write("mới đi", 1110, 804, 25, w=3.2, turn=-2, at="m")
    for i in range(6):
        u = 1052 + i * 23
        p.ring(u, 836, 7), p.line((u, 844), (u, 866)), p.line((u - 8, 852), (u + 8, 850)), p.line((u - 7, 880), (u, 866), (u + 7, 880))
    x, y = 594, 850
    p.curve((x, y), (x + 4, y - 22), (x + 34, y - 24), (x + 74, y - 26), (x + 84, y - 4))
    p.curve((x, y - 6), (x - 22, y - 16), (x - 30, y - 36), (x - 12, y - 44), (x + 6, y - 24)), p.line((x - 16, y - 44), (x - 12, y - 58), (x - 4, y - 42))
    p.curve((x + 82, y - 24), (x + 98, y - 38), (x + 94, y - 48)), p.line((x - 20, y - 32), (x - 18, y - 30), w=5)
    for u in (4, 18, 66, 80):
        p.line((x + u, y - 6), (x + u + 2, y + 20))
    p.line((x + 2, y - 1), (x + 82, y - 5))
    p.write("chó hiền", x - 14, y + 54, 25)
    col = over(col, p.ink(), BLUE)
    # later, in another hand and with a red pen
    q = Pen(MW, MH, "map red", width=4.0)
    q.write("cái loa ở đây.", 1560, 226, 31, turn=4), q.write("ĐỪNG LA!", 1590, 272, 40, w=5.4, turn=4)
    q.curve((1782, 300), (1880, 330), (1908, 400), (1896, 462), w=4), q.line((1880, 440), (1895, 466), (1914, 444), w=4)
    q.write("cô Ba nói không ai mở cửa đâu", 1560, 92, 25, w=3, turn=1)
    col = over(col, q.ink(), RED)
    save(OUT / "T_Run_Map.png", col, a)


def bike(p, x, y, k):
    """A motorbike from its side, wheels on y."""
    for u in (-30, 32):
        p.ring(x + u * k, y - 15 * k, 15 * k, w=2.8), p.ring(x + u * k, y - 15 * k, 4 * k, w=2)
    p.line((x - 30 * k, y - 15 * k), (x - 10 * k, y - 22 * k), (x + 14 * k, y - 20 * k), (x + 26 * k, y - 52 * k), (x + 32 * k, y - 15 * k), w=2.8)
    p.line((x + 16 * k, y - 60 * k), (x + 26 * k, y - 52 * k), (x + 38 * k, y - 60 * k), w=2.8)
    p.curve((x - 42 * k, y - 40 * k), (x - 24 * k, y - 46 * k), (x + 2 * k, y - 38 * k), (x + 16 * k, y - 24 * k), w=2.8), p.line((x - 38 * k, y - 38 * k), (x - 12 * k, y - 22 * k), w=2.4)


def places():
    """The places a stage may lead through, each with its name and what somebody noted. Blue on nothing."""
    def begin(name):
        return Pen(PLACE, PLACE, "place " + name)
    def end(p, name):
        flat(OUT / f"T_Run_Place_{name}.png", p.ink(.7), BLUE)
    p = begin("P01")
    x, y = 180, 246
    tube_house(p, x - 128, y + 58, 74, 226, 4, 1)
    tube_house(p, x - 50, y + 50, 62, 176, 3)
    tube_house(p, x + 50, y + 40, 70, 214, 4)
    for i in range(3):
        p.curve((x + 10, y - 110 + 16 * i), (x + 30, y - 98 + 20 * i), (x + 52, y - 126 + 14 * i), w=2)
    p.line((x + 20, y + 50), (x + 38, y + 14), (x + 22, y - 16), (x + 40, y - 50), (x + 28, y - 78), w=2.2)
    p.write("Hẻm Gấp", x, 58, 48, w=4.6, turn=-3, at="m"), p.write("hẹp, đi hàng một", x, 344, 25, turn=-1, at="m")
    end(p, "P01")
    p = begin("P02")
    x, y = 180, 214
    for dx, dy, k in ((-104, 16, .92), (92, 6, .96), (-6, 48, 1.22)):
        cx, cy = x + dx, y + dy
        w, h = 74 * k, 46 * k
        dome = [(cx + w * math.cos(t), cy - 52 * k - h * math.sin(t)) for t in np.linspace(0, math.pi, 20)]
        p.clear(*dome, (cx - w * .7, cy + 24 * k), (cx + w * .7, cy + 24 * k))
        p.line(*dome, twice=k > 1)
        for i in range(4):
            u, v = cx - w + i * w / 2, cx - w + (i + 1) * w / 2
            p.curve((u, cy - 52 * k), ((u + v) / 2, cy - 42 * k), (v, cy - 52 * k), w=2.6)
            if i:
                p.curve((u, cy - 52 * k), ((u + cx) / 2 + (u - cx) * .08, cy - 80 * k), (cx, cy - 98 * k), w=2.2)
        p.line((cx, cy - 98 * k), (cx, cy - 110 * k)), p.line((cx, cy - 48 * k), (cx, cy - 12 * k))
        p.box(cx - w * .62, cy - 10 * k, cx + w * .62, cy + 20 * k, w=2.6)
        for i in range(5):
            p.ring(cx - w * .46 + i * w * .23, cy - 14 * k, 7.5 * k, w=2)
    p.write("Sân Chợ", x, 62, 48, w=4.6, turn=2, at="m"), p.write("đừng đụng nồi!", x, 332, 25, turn=1, at="m")
    end(p, "P02")
    p = begin("P04")
    x, y = 180, 206
    p.clear((x - 150, y - 62), (x + 150, y - 62), (x + 150, y + 74), (x - 150, y + 74))
    p.line((x - 158, y - 14), (x - 132, y - 62), (x + 132, y - 62), (x + 158, y - 14), (x - 158, y - 14), twice=True)
    p.hatch(x - 128, y - 58, x + 128, y - 18, 15, .35, w=2)
    p.line((x - 146, y - 14), (x - 146, y + 74), (x + 146, y + 74), (x + 146, y - 14))
    for i in range(5):
        u = x - 122 + i * 54
        p.box(u, y + 14, u + 30, y + 74, w=2.6)
        p.write(str(i + 1), u + 15, y + 8, 18, w=2.2, at="m")
        if i == 3:                                                 # one door is marked
            p.line((u + 3, y + 20), (u + 27, y + 68), w=4), p.line((u + 27, y + 20), (u + 3, y + 68), w=4)
    p.write("Xóm Trọ", x, 90, 48, w=4.6, turn=-1, at="m"), p.write("ngắn, mà nhiều cửa", x, 322, 25, turn=2, at="m")
    end(p, "P04")
    p = begin("P05")
    x, y = 164, 222
    p.line((x - 128, y + 72), (x - 128, y - 96), (x - 122, y - 112), (x - 84, y - 112), twice=True)
    p.line((x - 96, y - 112), (x - 104, y - 94), (x - 70, y - 94), (x - 80, y - 112))
    for i in range(3):
        p.line((x - 100 + i * 13, y - 84), (x - 108 + i * 20, y - 62), w=2)
    p.line((x - 84, y + 10), (x + 6, y + 10), (x - 6, y + 24), (x - 74, y + 24), (x - 84, y + 10), twice=True)
    p.line((x - 68, y + 26), (x - 76, y + 66)), p.line((x - 12, y + 26), (x - 2, y + 66))
    for u in (x - 108, x + 20):
        p.line((u, y + 40), (u + 30, y + 40), (u + 34, y + 70)), p.line((u, y + 40), (u - 4, y + 70))
    p.curve((x - 56, y + 2), (x - 48, y + 10), (x - 32, y + 10), (x - 24, y + 2)), p.line((x - 60, y + 2), (x - 20, y + 2))
    for i in range(3):
        p.curve((x - 50 + i * 11, y - 6), (x - 54 + i * 11, y - 15), (x - 46 + i * 11, y - 24), (x - 50 + i * 11, y - 34), w=2)
    p.box(x + 72, y - 24, x + 152, y + 44), p.line((x + 62, y - 78), (x + 162, y - 78), (x + 152, y - 58), (x + 72, y - 58), (x + 62, y - 78))
    p.line((x + 78, y - 58), (x + 78, y - 24)), p.line((x + 146, y - 58), (x + 146, y - 24))
    p.ring(x + 92, y + 56, 14), p.ring(x + 134, y + 56, 14), p.write("mì", x + 112, y + 20, 30, at="m")
    p.write("Phố Quán", x + 32, 70, 48, w=4.6, turn=-2, at="m"), p.write("rộng, trống trải", x + 16, 342, 25, turn=1, at="m")
    end(p, "P05")
    # Bai Giu Xe: a tin roof on posts, a full row under it, the board at the gate, a chain
    p = begin("P06")
    p.line((24, 150), (58, 100), (306, 100), (338, 150), (24, 150), twice=True), p.hatch(56, 104, 308, 146, 17, .35, w=2)
    for u in (36, 180, 326):
        p.line((u, 150), (u, 292), w=2.8)
    p.clear((110, 124), (250, 124), (250, 176), (110, 176)), p.box(110, 124, 250, 176), p.write("GIỮ XE", 180, 163, 30, w=3.2, at="m")
    for i in range(3):
        bike(p, 84 + i * 97, 286, .98)
    p.curve((36, 206), (108, 226), (180, 206), w=2.2), p.curve((180, 206), (252, 228), (326, 206), w=2.2)
    p.write("Bãi Giữ Xe", 180, 76, 48, w=4.6, turn=-2, at="m"), p.write("mất vé là mất xe", 180, 334, 25, turn=1, at="m")
    end(p, "P06")
    # Karaoke Ngo Nho: a lit sign over two doors with round panes, a microphone on its cord, notes getting out
    p = begin("P07")
    p.line((92, 292), (92, 170)), p.line((282, 292), (282, 170)), p.line((78, 292), (300, 292), twice=True)
    p.line((64, 170), (74, 108), (300, 100), (312, 164), (64, 170), twice=True)
    p.write("KARAOKE", 189, 151, 37, w=4.4, turn=-2, at="m")
    for u, v, du, dv in ((52, 112, -20, -10), (46, 140, -24, 0), (54, 168, -18, 10), (322, 104, 20, -12), (326, 132, 24, -2), (322, 160, 18, 10)):
        p.line((u, v), (u + du, v + dv), w=2.4)
    for u in (142, 189):
        p.box(u, 196, u + 45, 290, w=2.8), p.ring(u + 22, 226, 12, w=2.4), p.line((u + (38 if u < 180 else 8), 250), (u + (38 if u < 180 else 8), 266), w=3)
    p.hatch(101, 200, 132, 286, 11, .4, w=1.8)
    p.ring(262, 214, 13, w=2.4), p.ring(262, 252, 17, w=2.4), p.ring(262, 252, 5, w=2.2), p.box(242, 194, 282, 276, w=2.6)
    p.clear((36, 214), (74, 206), (88, 240), (50, 254))                                   # the microphone lies before the wall
    p.ring(58, 226, 19, twice=True), p.hatch(43, 212, 73, 240, 8, .8, w=1.6)
    p.line((68, 243), (92, 294), (102, 288), (78, 236)), p.curve((97, 292), (112, 318), (84, 330), (52, 316), (30, 326), w=2.4)
    for u, v in ((306, 214), (330, 246)):                                                  # two notes on their way out
        p.ring(u, v + 26, 8, 6, w=3), p.line((u + 8, v + 24), (u + 8, v - 8), (u + 20, v + 2), w=2.6)
    p.write("Karaoke Ngõ Nhỏ", 184, 70, 38, w=4.4, turn=-2, at="m"), p.write("hát nhỏ thôi!", 200, 334, 25, turn=1, at="m")
    end(p, "P07")
    p = begin("Unknown")                        # nobody knows yet
    p.ring(180, 180, 92, twice=True), p.write("?", 180, 232, 150, w=9, at="m")
    end(p, "Unknown")


def crop(p, name, colour, layout, pad=10):
    """Save only the drawn part and note where it belongs on the map."""
    ink = p.ink(.7)
    ys, xs = np.where(ink > .02)
    x0, x1 = max(xs.min() - pad, 0) // 4 * 4, min((xs.max() + pad) // 4 * 4 + 4, p.w)
    y0, y1 = max(ys.min() - pad, 0) // 4 * 4, min((ys.max() + pad) // 4 * 4 + 4, p.h)
    flat(OUT / f"{name}.png", ink[y0:y1, x0:x1], colour)
    layout[name] = [int(x0), int(y0), int(x1 - x0), int(y1 - y0)]


def overlays():
    layout = {}
    for k, leg in LEGS.items():                                    # the way taken: dashes in red pen, over the road
        p = Pen(MW, MH, "leg " + k, wobble=1.2)
        q = np.array(spline(leg))
        t = np.r_[0, np.cumsum(np.hypot(*np.diff(q, axis=0).T))]
        at = lambda s: np.array([np.interp(s, t, q[:, 0]), np.interp(s, t, q[:, 1])])
        s = 10.
        while s + 30 < t[-1]:
            p.line(*[at(s + i * 7) for i in range(5)], w=8.5)
            s += 48 + p.r.uniform(-3, 3)
        crop(p, f"T_Run_Path_{k.upper()}", RED, layout)

    p = Pen(256, 256, "here", width=9, wobble=2.0)                 # you are here: a fat arrow into a ring
    p.ring(128, 212, 74, 27, w=8, turns=1.7)
    p.line((104, 22), (106, 108), (72, 106), (128, 188), (184, 104), (150, 107), (150, 20), (104, 22), w=9, twice=True)
    for i in range(9):
        p.line((108, 34 + i * 15), (147, 24 + i * 15), w=5)
    flat(OUT / "T_Run_Here.png", p.ink(.6), RED)

    p = Pen(256, 256, "done", width=10, wobble=3.0)                # been there: struck out in one go
    p.curve((26, 44), (110, 116), (228, 216), w=13), p.curve((222, 34), (140, 122), (30, 226), w=13)
    p.curve((34, 60), (120, 132), (220, 226), w=7), p.curve((228, 46), (146, 132), (44, 224), w=7)
    flat(OUT / "T_Run_Done.png", p.ink(.6), RED)

    p = Pen(256, 256, "boss", width=6.5, wobble=1.4)               # the last stop: a skull shouting through a horn speaker
    p.curve((44, 122), (30, 78), (54, 34), (104, 22), (146, 44), (158, 88), (146, 122), (138, 132), (134, 160), (100, 168), (66, 162), (62, 134), closed=True, twice=True)
    for cx, cy, k in ((74, 92, 19), (120, 90, 21)):
        p.fill(*[(cx + k * math.cos(t), cy + k * 1.05 * math.sin(t)) for t in np.linspace(0, 6.28, 18)])
    p.fill((97, 112), (107, 128), (89, 129))
    for i in range(4):
        p.line((76 + i * 14, 142), (77 + i * 14, 164), w=4)
    p.line((66, 143), (134, 141), w=4)
    p.line((128, 176), (162, 186), (226, 142), (232, 244), (164, 214), (130, 220), (128, 176), twice=True)
    p.line((162, 186), (164, 214)), p.ring(228, 193, 12, 50, w=6)
    for a0, b0 in (((176, 126), (196, 92)), ((206, 112), (232, 70)), ((160, 116), (170, 88))):
        p.line(a0, b0, w=7)
    p.line((60, 178), (84, 238), w=7), p.line((112, 232), (44, 206), w=7)
    flat(OUT / "T_Run_Boss.png", p.ink(.5), RED)
    layout.update({f"shop_{i + 1}": v for i, v in enumerate(SHOPS)})
    layout.update({"spots": SPOTS, "place": PLACE, "spot_boss": SKULL})
    layout["map"] = [MW, MH]
    (OUT / "layout.json").write_text(json.dumps(layout, indent=1), encoding="utf-8")


# ---------------------------------------------------------------- route boards
def board():
    """A side torn off a carton: flutes along the ragged edge, tape at the top."""
    w, h = 1024, 768
    r = rng("board")
    sh = (h, w)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    amp = {150: 2.4, 30: 1.6, 7: .9}
    lf, rt = 22 + line_noise(r, h, amp)[:, None], w - 22 + line_noise(r, h, amp)[:, None]
    tp = 40 + line_noise(r, w, {200: 1.4, 9: .5})[None]
    skin = h - 52 + line_noise(r, w, {190: 9, 44: 7, 12: 4, 3: 1.6})[None]
    core = skin + np.clip(20 + line_noise(r, w, {60: 6, 12: 3.4}), 7, 34)[None]
    a = np.clip(x - lf, 0, 1) * np.clip(rt - x, 0, 1) * np.clip(y - tp, 0, 1) * np.clip(core - y, 0, 1)
    fib = cv2.blur(r.standard_normal(sh).astype(np.float32), (31, 1))
    v = fib * .22 + .016 * np.sin(x * 2 * math.pi / 15 + .5 * noise(r, sh, 160)) + .020 * noise(r, sh, 220) + .010 * noise(r, sh, 2)
    fold = y - 566 - 3 * noise(r, sh, 200)                         # the carton's own crease
    v += .055 * np.tanh(fold / 4) * np.exp(-np.abs(fold) / 26) - .10 * np.exp(-(fold / 2.4) ** 2)
    rim = np.minimum.reduce([x - 22, w - 22 - x, y - 40, skin - y])
    v -= .13 * np.exp(-np.clip(rim, 0, None) / 10)
    col = rgb("#B18C5B") * (1 + v[..., None])
    flute = rgb("#8E6B41") * (.86 + .30 * np.sin(x * 2 * math.pi / 15)[..., None] * .7 + .05 * grain(r, sh)[..., None])
    t = np.clip(y - skin, 0, 1)[..., None]
    col = col * (1 - t) + flute * t
    col = over(col, np.clip(noise(r, sh, 90) - 1.35, 0, 1) * .22, "#5B4022")
    for cx, deg in ((196, -5), (838, 4)):                          # packing tape
        k = math.radians(deg)
        u, q = (x - cx) * math.cos(k) + (y - 44) * math.sin(k), -(x - cx) * math.sin(k) + (y - 44) * math.cos(k)
        zig = 3.2 * np.abs(((u / 9) % 1) - .5) * 2
        m = np.clip(76 - np.abs(u) + .5, 0, 1) * np.clip(41 - zig - np.abs(q) + .5, 0, 1)
        gl = .10 * np.exp(-((u + 34) / 8) ** 2) + .07 * noise(r, sh, 26)
        tape = rgb("#CDB283") * (1 + gl[..., None])
        al = m * (.62 + .2 * np.clip(gl * 4, 0, 1))
        na = al + a * (1 - al)
        col = (tape * al[..., None] + col * (a * (1 - al))[..., None]) / np.maximum(na, 1e-4)[..., None]
        a = na
    save(OUT / "T_Route_Board.png", col, a)


def icon(name, draw):
    """Marker drawing, white with the shape in the alpha: the interface gives it its colour."""
    p = Pen(256, 256, name, width=11, wobble=1.5)
    draw(p)
    r = p.r
    ink = cv2.resize(p.m, (256, 256), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
    dry = cv2.blur(r.standard_normal((256, 256)).astype(np.float32), (13, 1))
    dry = cv2.warpAffine(dry, cv2.getRotationMatrix2D((128, 128), 28, 1.3), (256, 256), borderMode=cv2.BORDER_REFLECT)
    flat(OUT / f"{name}.png", ink * np.clip(1.0 - np.clip(dry * 1.6 - .42, 0, .45), .5, 1), "#FFFFFF")


def bust(p, cx, cy, k, solid):
    pts = [(cx + 30 * k * math.cos(t), cy + 34 * k * math.sin(t)) for t in np.linspace(0, 6.28, 20)]
    body = [(cx - 58 * k, cy + 104 * k), (cx - 50 * k, cy + 58 * k), (cx - 20 * k, cy + 40 * k), (cx + 20 * k, cy + 40 * k), (cx + 50 * k, cy + 58 * k), (cx + 58 * k, cy + 104 * k)]
    grow = 13
    p.clear(*[(cx + (30 * k + grow) * math.cos(t), cy + (34 * k + grow) * math.sin(t)) for t in np.linspace(0, 6.28, 20)])
    p.clear((cx - 58 * k - grow, cy + 110 * k), (cx - 50 * k - grow, cy + 50 * k), (cx, cy + 26 * k), (cx + 50 * k + grow, cy + 50 * k), (cx + 58 * k + grow, cy + 110 * k))
    if solid:
        p.fill(*pts), p.fill(*body)
    else:
        p.line(*pts, w=10), p.line(*body, w=10)


def familiar(p):
    """A straight road running home, and a tick."""
    p.line((22, 236), (102, 70), w=13), p.line((234, 236), (154, 70), w=13)
    for a, b in ((232, 196), (170, 142), (120, 98)):
        p.line((128, a), (128, b), w=12 if a > 200 else 9)
    p.fill((128, 14), (166, 42), (156, 42), (156, 66), (100, 66), (100, 42), (90, 42))


def crowded(p):
    for q in ((60, 70, .82, False), (196, 70, .82, False), (128, 58, .9, False), (76, 132, 1.0, True), (184, 132, 1.0, True)):
        bust(p, *q)


def quiet(p):
    """An ear, listening."""
    p.curve((88, 172), (62, 128), (62, 74), (98, 32), (150, 30), (184, 66), (184, 112), (160, 150), (150, 188), (132, 224), (100, 224), (88, 200), w=14)
    p.curve((98, 112), (94, 80), (116, 60), (144, 68), (152, 96), (134, 118), (120, 132), (130, 152), w=11)
    p.fill(*[(226 + 9 * math.cos(t), 196 + 9 * math.sin(t)) for t in np.linspace(0, 6.28, 12)])
    p.curve((200, 170), (192, 192), (198, 214), w=8), p.curve((22, 100), (14, 128), (22, 156), w=8), p.curve((42, 112), (36, 128), (42, 146), w=8)


def rainy(p):
    p.curve((58, 128), (24, 116), (30, 74), (66, 70), (84, 28), (138, 26), (158, 58), (206, 54), (230, 90), (204, 126), closed=True, w=13)
    for x, y, n in ((56, 150, 48), (92, 160, 62), (130, 148, 48), (166, 160, 62), (204, 148, 46)):
        p.line((x + 8, y), (x - 10, y + n), w=11)
    p.curve((36, 236), (78, 228), (120, 238), (170, 229), (220, 237), w=9)


def jammed(p):
    """Two vehicles nose to tail, and no way past."""
    p.curve((14, 96), (16, 54), (34, 40), (134, 40), (148, 60), (150, 112), w=12), p.line((14, 96), (14, 112), (150, 112), w=12)
    for x in (34, 74, 114):
        p.box(x - 10, 60, x + 14, 82, w=8)
    for x in (44, 120):
        p.clear(*[(x + 24 * math.cos(t), 116 + 24 * math.sin(t)) for t in np.linspace(0, 6.28, 20)]), p.ring(x, 116, 15, w=11)
    p.line((104, 206), (104, 166), (178, 166), (178, 150), (214, 150), (240, 180), (240, 206), (104, 206), w=12), p.line((192, 178), (226, 178), w=8)
    for x in (132, 212):
        p.clear(*[(x + 24 * math.cos(t), 212 + 24 * math.sin(t)) for t in np.linspace(0, 6.28, 20)]), p.ring(x, 212, 15, w=11)
    p.line((186, 60), (228, 102), w=14), p.line((228, 60), (186, 102), w=14), p.line((30, 170), (72, 212), w=14), p.line((72, 170), (30, 212), w=14)


def dark(p):
    """A street lamp that is out, and a moon to see by."""
    disc = lambda cx, cy, r: [(cx + r * math.cos(t), cy + r * math.sin(t)) for t in np.linspace(0, 6.28, 24)]
    p.fill(*disc(196, 62, 42)), p.clear(*disc(176, 50, 37))
    p.line((56, 232), (56, 104), w=16), p.line((26, 234), (90, 234), w=13)
    p.curve((56, 108), (58, 66), (82, 44), (112, 46), w=13)
    p.fill((104, 30), (152, 52), (142, 84), (92, 62))
    p.line((104, 118), (164, 178), w=15), p.line((164, 118), (104, 178), w=15)
    p.line((196, 150), (196, 176), w=9), p.line((183, 163), (209, 163), w=9)
    p.line((226, 208), (226, 226), w=8), p.line((217, 217), (235, 217), w=8)


def ammo(p):
    p.box(30, 126, 226, 226, w=12), p.line((30, 126), (52, 92), (204, 92), (226, 126), w=12)
    p.box(102, 146, 154, 176, w=9)
    for x in (76, 112, 148, 184):
        p.fill((x - 11, 78), (x - 11, 44), (x - 6, 26), (x, 14), (x + 6, 26), (x + 11, 44), (x + 11, 78))


def four_cards(p):
    for i, deg in enumerate((-24, -8, 8, 24)):
        k = math.radians(deg)
        f = lambda u, v: (128 + u * math.cos(k) - v * math.sin(k), 250 + u * math.sin(k) + v * math.cos(k))
        o = 9
        p.clear(f(-34 - o, -206 - o), f(34 + o, -206 - o), f(34 + o, -108 + o), f(-34 - o, -108 + o))
        p.line(f(-34, -206), f(34, -206), f(34, -108), f(-34, -108), f(-34, -206), w=10)
        if i == 3:
            p.fill(f(-20, -190), f(20, -190), f(20, -150), f(-20, -150)), p.line(f(-18, -130), f(18, -130), w=8)
    p.line((98, 222), (158, 222), w=12), p.line((128, 192), (128, 252), w=12)


def medkits(p):
    for x, y in ((88, 24), (18, 112)):
        o = 10
        p.clear((x - o, y + 6), (x + 150 + o, y + 6), (x + 150 + o, y + 122 + o), (x - o, y + 122 + o))
        p.box(x, y + 24, x + 150, y + 122, w=12), p.line((x + 50, y + 22), (x + 52, y + 2), (x + 98, y + 2), (x + 100, y + 22), w=11)
        p.line((x + 75, y + 46), (x + 75, y + 102), w=17), p.line((x + 47, y + 74), (x + 103, y + 74), w=17)


def softly(p):
    """A sound that dies away: tall wave, then hardly any."""
    pts = [(18 + i * 2.6, 112 - 78 * math.exp(-i / 26) * math.sin(i * .36)) for i in range(86)]
    p.line(*pts, w=12)
    p.line((128, 176), (128, 232), w=13), p.line((102, 208), (128, 236), (154, 208), w=13)


def rare_card(p):
    """One card better than the others: a star on it, and it shines."""
    k = math.radians(8)
    f = lambda u, v: (128 + u * math.cos(k) - v * math.sin(k), 140 + u * math.sin(k) + v * math.cos(k))
    p.line(f(-57, -84), f(57, -84), f(57, 88), f(-57, 88), f(-57, -84), w=13)
    star = [f((46 if i % 2 == 0 else 19) * math.sin(math.pi * i / 5), -(46 if i % 2 == 0 else 19) * math.cos(math.pi * i / 5) - 14) for i in range(10)]
    p.fill(*star), p.line(f(-32, 60), f(32, 60), w=10)
    for a, b in (((22, 76), (44, 92)), ((14, 136), (40, 136)), ((234, 76), (212, 90)), ((242, 142), (216, 142)), ((70, 10), (82, 28)), ((190, 12), (180, 30))):
        p.line(a, b, w=11)


ICONS = {"T_Route_Mark_Familiar": familiar, "T_Route_Mark_Crowded": crowded, "T_Route_Mark_Quiet": quiet, "T_Route_Mark_Rain": rainy, "T_Route_Mark_Jam": jammed,
         "T_Route_Reward_Ammo": ammo, "T_Route_Reward_Cards": four_cards, "T_Route_Reward_Medkits": medkits, "T_Route_Reward_Quiet": softly,
         "T_Route_Mark_Dark": dark, "T_Route_Reward_Rare": rare_card}


# ---------------------------------------------------------------- the boss
def boss():
    """BẦU SÔ in fairground bulbs, half of them dead. Read at 320 x 64."""
    w, h, k = 640, 128, 4
    im = Image.new("RGBA", (w * k, h * k))
    d = ImageDraw.Draw(im)
    z = lambda pts: [(x * k, y * k) for x, y in pts]
    def plate(o):
        return z([(46 + o, 9 + o), (594 - o, 9 + o), (631 - o * 1.3, 64), (594 - o, 119 - o), (46 + o, 119 - o), (9 + o * 1.3, 64)])
    d.polygon(plate(0), "#0C0A10"), d.polygon(plate(3), "#7E1730"), d.polygon(plate(19), "#150E18")
    f = ImageFont.truetype(str(ANTON), 68 * k)
    t = Image.new("L", (900 * k, h * k))
    q, x = ImageDraw.Draw(t), 0
    for c in "BẦU SÔ":
        q.text((x + 20 * k, 105 * k), c, 255, f, "ls")
        x += f.getlength(c) + 5 * k if c != " " else 26 * k
    t = t.crop((20 * k, 0, round(x + 16 * k), h * k))
    t = t.resize((round(min(t.width * 1.62, 440 * k)), h * k), Image.LANCZOS)
    pos = ((w * k - t.width) // 2 + 2 * k, 0)
    full = Image.new("L", im.size)
    full.paste(t, pos)
    m = np.array(full, np.float32) / 255
    el = lambda n: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (n * k | 1, n * k | 1))
    edge = cv2.dilate(m, el(7))
    drop = np.roll(edge, 3 * k, 0)
    arr = np.array(im, np.float32)
    y = np.linspace(0, 1, h * k)[:, None, None]
    face = rgb("#FFE9A6") * (1 - y) + rgb("#F2A91E") * y
    lay = lambda c, a: arr[..., :3].__setitem__(slice(None), arr[..., :3] * (1 - a[..., None]) + c * a[..., None])
    glow = cv2.GaussianBlur(edge, (0, 0), 7 * k)
    lay(rgb("#E3264F"), np.clip(glow * .55, 0, .6) * (arr[..., 3] > 0))
    # bulbs in the cart's own four colours; the dead ones are dark glass
    r = rng("bulbs")
    top = [(62 + i * 32.25, 14) for i in range(17)]
    ring = top + [(603, 41), (616, 64), (603, 87)] + [(a, 114) for a, _ in top[::-1]] + [(37, 87), (24, 64), (37, 41)]
    yy, xx = np.mgrid[0:h * k, 0:w * k].astype(np.float32) / k
    dead = set(r.choice(len(ring), 9, replace=False).tolist())
    for i, (bx, by) in enumerate(ring):
        c = rgb(("#FFD21F", "#FF2D6F", "#18D8FF", "#46FF5A")[i % 4])
        dd = np.hypot(xx - bx, yy - by)
        if i in dead:
            lay(rgb("#0A070B"), np.clip((6.8 - dd) * k, 0, 1)), lay(c * .22 + 14, np.clip((5 - dd) * k, 0, 1))
        else:
            lay(c, np.exp(-(dd / 7.5) ** 2) * .55 * (arr[..., 3] > 0))
            lay(rgb("#0A070B"), np.clip((6.8 - dd) * k, 0, 1)), lay(c, np.clip((5.8 - dd) * k, 0, 1)), lay(rgb("#FFFFFF"), np.clip((3 - dd) * k * .5, 0, 1) * .85)
    lay(rgb("#0A060A"), drop), lay(rgb("#A5142F"), edge), lay(face, m)
    arr = cv2.resize(arr, (w, h), interpolation=cv2.INTER_AREA)
    save(BOSS / "T_Boss_Name.png", arr[..., :3] * 255 / np.maximum(arr[..., 3:], 1), arr[..., 3] / 255)


def lamps():
    """Ready: an empty outline. Powered: solid, with rays. Burnt: a broken bulb struck through."""
    k = 8
    c = 64
    def shape(top, cut=False):
        a = [(c + 33 * math.cos(t), top + 34 + 33 * math.sin(t)) for t in np.linspace(math.radians(140), math.radians(400), 50)]
        if cut:                                                    # the crown is gone: a jagged rim
            a = [q for q in a if q[1] > top + 28]
            left, right = [q for q in a if q[0] < c], [q for q in a if q[0] >= c]
            jag = [(c - 18, top + 14), (c - 12, top + 34), (c - 1, top + 20), (c + 7, top + 40), (c + 17, top + 18), (c + 23, top + 32)]
            a = left + jag + right
        return a + [(c + 14, top + 72), (c - 14, top + 72)]
    def base(d, y, fill):
        for i in range(3):
            d.rounded_rectangle([(c - 14 + i * 1.5) * k, (y + i * 8) * k, (c + 14 - i * 1.5) * k, (y + 5.6 + i * 8) * k], 2 * k, fill)
    def out(name, layers):
        im = Image.new("RGBA", (128 * k, 128 * k))
        for fn in layers:
            fn(ImageDraw.Draw(im))
        m = np.array(im, np.float32)
        halo = cv2.dilate(m[..., 3], cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (6 * k | 1, 6 * k | 1))) / 255
        a = m[..., 3:] / 255                                       # a dark rim keeps it readable over any scene
        rgbm = m[..., :3] * a + rgb("#0E0D10") * (1 - a)
        al = np.maximum(halo * .82, a[..., 0])
        small = cv2.resize(np.dstack([rgbm * al[..., None], al * 255]), (128, 128), interpolation=cv2.INTER_AREA)
        save(BOSS / f"T_Circle_{name}.png", small[..., :3] * 255 / np.maximum(small[..., 3:], 1), small[..., 3] / 255)
    s = lambda pts: [(x * k, y * k) for x, y in pts]
    pale, gold, rust = "#D8DEE2", "#FFD23A", "#C06A4A"
    out("Ready", [lambda d: d.line(s(shape(12) + shape(12)[:2]), pale, 7 * k, "curve"), lambda d: base(d, 92, pale)])
    rays = [((c + 41 * math.cos(t), 59 + 41 * math.sin(t)), (c + 54 * math.cos(t), 59 + 54 * math.sin(t))) for t in np.radians([-180, -144, -108, -72, -36, 0, 30, 150])]
    small = [(c + (x - c) * .90, 59 + (y - 46) * .90) for x, y in shape(12)]
    out("Powered", [lambda d: d.polygon(s(small), gold), lambda d: base(d, 100, gold),
                    lambda d: [d.line(s(q), gold, 8 * k) for q in rays]])
    def broken(d):
        d.line(s(shape(12, True) + shape(12, True)[:2]), rust, 7 * k, "curve")
        base(d, 92, rust)
    out("Burnt", [broken, lambda d: d.line(s([(18, 108), (110, 16)]), (0, 0, 0, 0), 21 * k), lambda d: d.line(s([(18, 108), (110, 16)]), rust, 10 * k)])


# ---------------------------------------------------------------- check sheet
def paste(page, path, x, y, w, tint=None):
    im = Image.open(path)
    if tint:
        c = Image.new("RGBA", im.size, tint)
        c.putalpha(im.getchannel("A"))
        im = c
    im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
    page.alpha_composite(im, (x, y))


def sheet():
    page = Image.new("RGBA", (1640, 2580), "#4A5058")
    d = ImageDraw.Draw(page)
    f = ImageFont.truetype(str(BOLD), 24)
    title = lambda s, y: d.text((20, y), s, "#EDE6D2", f)
    title("Thẻ C02 - C06", 12)
    for i, (n, c, ink) in enumerate((("C02", "#E3A08F", "#3A0F22"), ("C03", "#D9CBA3", "#1D2A3A"), ("C04", "#D9CBA3", "#1D2A3A"), ("C05", "#E3A08F", "#3A0F22"), ("C06", "#D9CBA3", "#1D2A3A"))):
        q = Image.open(ROOT / f".tmp/art/cards/T_Card_{n}.png").resize((312, 234), Image.LANCZOS)
        d.rectangle([20 + i * 322, 48, 332 + i * 322, 282], c)
        page.paste(ink, (20 + i * 322, 48), q)
    title("Bản đồ: nền, và khi đã đi qua một chặng", 300)
    lay = json.loads((OUT / "layout.json").read_text(encoding="utf-8"))
    paste(page, OUT / "T_Run_Map.png", 20, 336, 1600)
    for x0, y0, wide in ((20, 336, 1600), (20, 1150, 780)):
        k = wide / MW
        paste(page, OUT / "T_Run_Map.png", x0, y0, wide)
        put = lambda n, at, w: paste(page, OUT / f"{n}.png", round(x0 + at[0] * k - w * k / 2), round(y0 + at[1] * k - w * k / 2), round(w * k))
        for n in ("T_Run_Path_1", "T_Run_Path_2"):
            x, y, w, _ = lay[n]
            paste(page, OUT / f"{n}.png", round(x0 + x * k), round(y0 + y * k), round(w * k))
        for at, n in zip([q for s in SPOTS for q in s], ("P05", "P06", "P04", "P01", "Unknown", "Unknown") if wide < 1000 else ("P01", "P05", "P07", "P06", "P01", "P02")):
            put("T_Run_Place_" + n, at, PLACE)
        for at in SPOTS[0]:
            put("T_Run_Done", at, 210)
        put("T_Run_Here", (SHOPS[0][0], 315), 170), put("T_Run_Boss", SKULL, 180)
    for i, n in enumerate(("Here", "Done", "Boss")):
        d.rectangle([830 + i * 266, 1150, 1086 + i * 266, 1406], "#DDD2B2")
        paste(page, OUT / f"T_Run_{n}.png", 830 + i * 266, 1150, 256)
    title("Bìa chọn đường (chữ mẫu do giao diện vẽ)", 1560)
    names = (("Đường Quen", "Familiar", "Ammo", "Thêm 1 hộp đạn"), ("Đông Người", "Crowded", "Cards", "Lần sau chọn 1 trong 4 lá"))
    for i, (t, m, r, note) in enumerate(names):
        x, y = 20 + i * 520, 1596
        paste(page, OUT / "T_Route_Board.png", x, y, 510)
        paste(page, OUT / f"T_Route_Mark_{m}.png", x + 40, y + 60, 130, "#2A211B")
        d.text((x + 190, y + 90), t, "#2A211B", ImageFont.truetype(str(BOLD), 40))
        paste(page, OUT / f"T_Route_Reward_{r}.png", x + 44, y + 205, 70, "#2A211B")
        d.text((x + 130, y + 224), note, "#2A211B", ImageFont.truetype(str(TEXT), 25))
    for i, n in enumerate(ICONS):
        d.rectangle([1070 + i % 4 * 138, 1596 + i // 4 * 138, 1200 + i % 4 * 138, 1726 + i // 4 * 138], "#B18C5B")
        paste(page, OUT / f"{n}.png", 1070 + i % 4 * 138, 1596 + i // 4 * 138, 130, "#2A211B")
    title("Biển tên trùm và đèn vòng: cỡ gốc, cỡ HUD 1080p, 720p", 2000)
    for x, c in ((20, "#14181C"), (830, "#8B8F86")):
        d.rectangle([x, 2036, x + 790, 2560], c)
        paste(page, BOSS / "T_Boss_Name.png", x + 20, 2050, 640), paste(page, BOSS / "T_Boss_Name.png", x + 20, 2200, 320), paste(page, BOSS / "T_Boss_Name.png", x + 370, 2206, 213)
        for i, n in enumerate(("Ready", "Powered", "Burnt")):
            paste(page, BOSS / f"T_Circle_{n}.png", x + 20 + i * 140, 2290, 128)
            paste(page, BOSS / f"T_Circle_{n}.png", x + 20 + i * 60, 2440, 40), paste(page, BOSS / f"T_Circle_{n}.png", x + 220 + i * 45, 2446, 27)
            g = Image.open(BOSS / f"T_Circle_{n}.png")
            g = Image.merge("LA", (g.convert("L"), g.getchannel("A"))).convert("RGBA").resize((40, 40), Image.LANCZOS)
            page.alpha_composite(g, (x + 400 + i * 60, 2440))
    page.convert("RGB").save(OUT / "sheet.jpg", quality=92)


def install(assets):
    """Copy the map and route files into <assets>/UI/Run with import settings; GUIDs stay the same on every run."""
    guid = lambda q: hashlib.md5(("GameZombie/run/" + q).encode()).hexdigest()
    base = (ROOT / "Assets/GameZombie/UI/Cards/T_Card_Paper_Common.png.meta").read_text(encoding="utf-8")
    dst = Path(assets) / "UI/Run"
    dst.mkdir(parents=True, exist_ok=True)
    put = lambda q, t: Path(q).write_text(t, encoding="utf-8", newline="\n")
    put(f"{dst}.meta", f"fileFormatVersion: 2\nguid: {guid('UI/Run')}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
                       "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    for f in sorted(OUT.glob("T_R*.png")):
        shutil.copyfile(f, dst / f.name)
        put(dst / f"{f.name}.meta", re.sub(r"(?m)^guid: .*$", "guid: " + guid("UI/Run/" + f.name), base))
        print(f.name, Image.open(f).size)


def route():
    board()
    for n, fn in ICONS.items():
        icon(n, fn)


STEPS = {"map": draw_map, "overlays": overlays, "places": places, "route": route, "boss": boss, "lamps": lamps, "sheet": sheet}

if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    if sys.argv[1:2] == ["install"]:
        install(sys.argv[2])
    else:
        for step in sys.argv[1:] or STEPS:
            STEPS[step]()
