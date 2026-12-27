"""Upgrade cards, twenty-four one-ink illustrations and three papers (04-ui-spec.md section 1).

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\art\\cards_render.py
  python -I tools/art/cards.py [C01 ... paper sheet]

The Blender step poses the project's own models and writes flat passes (normal, id, depth) to
.tmp/art/cards/src. This step turns them into a silkscreen print: solid ink, paper cuts, coarse dots,
a wobbly hand-cut edge and small misses in the ink. Output goes to .tmp/art/cards; nothing is written to Assets.
All noise is seeded per picture, so a rerun gives identical files.
"""
import os
import sys
import zlib

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, ".tmp", "art", "cards")
SRC = os.path.join(OUT, "src")
FONTS = os.path.join(ROOT, "Assets", "GameZombie", "UI", "Fonts")
W, H, S = 1024, 768, 2                      # file size and working scale


# ---------------------------------------------------------------- helpers
def rng(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def noise(r, shape, cell):
    """Smooth noise, zero mean, unit deviation; cell = feature size in pixels of the array."""
    h, w = shape
    g = r.standard_normal((int(h / cell) + 4, int(w / cell) + 4)).astype(np.float32)
    big = cv2.resize(g, (int(g.shape[1] * cell), int(g.shape[0] * cell)), interpolation=cv2.INTER_CUBIC)
    big = big[int(cell):int(cell) + h, int(cell):int(cell) + w]
    return (big - big.mean()) / (big.std() + 1e-6)


def disc(px):
    n = max(1, int(round(px * S))) | 1
    return cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (n, n))


def grow(m, px):
    return cv2.dilate(m.astype(np.uint8), disc(2 * px)) > 0


def shrink(m, px):
    return cv2.erode(m.astype(np.uint8), disc(2 * px)) > 0


def soft(m, px):
    """Round a shape the way a stencil knife does."""
    return cv2.GaussianBlur(m.astype(np.float32), (0, 0), px * S) > .5


def drop_small(m, area):
    """Remove islands of m smaller than area (in file pixels)."""
    n, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), connectivity=4)
    keep = st[:, 4] >= area * S * S
    keep[0] = False
    return keep[lab]


def clean(ink, area=90):
    ink = drop_small(ink, area)
    return ~drop_small(~ink, area)


class Pass:
    """Passes of one render, scaled by k, optionally turned, moved by xy file pixels."""
    def __init__(self, name, span, k=1.0, xy=(0, 0), flip=False, rot=0.0):
        def rd(p, f):
            a = cv2.imread(os.path.join(SRC, f"{name}_{p}.png"), f)
            if flip:
                a = a[:, ::-1]
            m = np.float32([[k, 0, xy[0] * S], [0, k, xy[1] * S]])
            if rot:                                  # turn about the picture centre, then place
                q = cv2.getRotationMatrix2D((W * S / 2, H * S / 2), rot, k)
                q[:, 2] += np.array(xy) * S
                m = np.float32(q)
            return cv2.warpAffine(a, m, (W * S, H * S), flags=cv2.INTER_NEAREST)
        self.id = np.round(rd("i", cv2.IMREAD_GRAYSCALE) / 10.0).astype(int)
        n = rd("n", cv2.IMREAD_COLOR)[:, :, ::-1].astype(np.float32) / 127.5 - 1
        if flip:
            n[..., 0] *= -1
        if rot:
            c, z = np.cos(np.deg2rad(rot)), np.sin(np.deg2rad(rot))
            n[..., 0], n[..., 1] = n[..., 0] * c - n[..., 1] * z, n[..., 0] * z + n[..., 1] * c
        self.n = np.dstack([n[..., 0], n[..., 1], -n[..., 2]])       # x right, y up, z to the viewer
        self.d = rd("d", cv2.IMREAD_UNCHANGED).astype(np.float32) / 65535 * 2 * span
        self.d[self.id == 0] = 2 * span

    def lit(self, light, blur=2.0):
        v = np.array(light, np.float32)
        v /= np.linalg.norm(v)
        n = self.n * (self.id > 0)[..., None]
        return cv2.GaussianBlur(n @ v, (0, 0), blur * S)

    def folds(self, jump, width=0.0):
        """Lines where one thing passes in front of another (depth jump in metres), on the far side."""
        k = np.ones((3, 3), np.uint8)
        near = cv2.erode(self.d, k)
        e = (self.d - near > jump) & (self.id > 0)
        e = drop_small(e, 12)
        return grow(e, width / 2) if width else e

    def creases(self, dot=.55):
        """Lines where the surface turns sharply."""
        a = self.n
        e = np.zeros(self.id.shape, bool)
        for ax in (0, 1):
            e |= (a * np.roll(a, 2, ax)).sum(-1) < dot
        return e & shrink(self.id > 0, 1)


def dots(tone, pitch=15, lo=8, hi=12, angle=35):
    """Coarse halftone: tone 0..1 -> ink dots of 8 to 12 px; below 0.02 nothing is printed."""
    h, w = tone.shape
    y, x = np.mgrid[0:h, 0:w].astype(np.float32) / S
    a = np.deg2rad(angle)
    u, v = (x * np.cos(a) + y * np.sin(a)) / pitch, (-x * np.sin(a) + y * np.cos(a)) / pitch
    cu, cv = np.round(u) * pitch, np.round(v) * pitch
    cx, cy = cu * np.cos(a) - cv * np.sin(a), cu * np.sin(a) + cv * np.cos(a)
    ix, iy = np.clip(cx * S, 0, w - 1).astype(int), np.clip(cy * S, 0, h - 1).astype(int)
    t = tone[iy, ix]
    rad = (lo + (hi - lo) * np.clip(t, 0, 1)) / 2
    return ((x - cx) ** 2 + (y - cy) ** 2 < rad ** 2) & (t > .02)


def poly(points):
    im = Image.new("L", (W * S, H * S))
    ImageDraw.Draw(im).polygon([(x * S, y * S) for x, y in points], fill=255)
    return np.array(im) > 0


def stroke(a, b, wa, wb, bow=0.0):
    """Tapered brush mark from a to b, blunt at both ends."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    n = np.array([-d[1], d[0]]) / np.hypot(*d)
    t = np.linspace(0, 1, 24)
    mid = a + d * t[:, None] + n * (bow * np.sin(np.pi * t))[:, None]
    w = (wa + (wb - wa) * t)[:, None] / 2
    return poly([tuple(p) for p in np.vstack([mid + n * w, (mid - n * w)[::-1]])])


def printed(ink, name, miss=1.0, wobble=1.6):
    """Ink through a cheap screen: hand-cut wobble, ragged edge, pinholes and starved patches."""
    r = rng(name)
    sh = ink.shape
    y, x = np.mgrid[0:sh[0], 0:sh[1]].astype(np.float32)
    dx, dy = noise(r, sh, 70 * S) * wobble * S, noise(r, sh, 70 * S) * wobble * S
    f = cv2.remap(ink.astype(np.float32), x + dx, y + dy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    f = cv2.GaussianBlur(f, (0, 0), 1.5 * S)
    f = f + noise(r, sh, 3 * S) * .055 + noise(r, sh, 9 * S) * .035
    out = f > .5
    starve = np.clip(noise(r, sh, 150 * S) * .5 + noise(r, sh, 40 * S) * .3 + .1, 0, 1.4)
    pin = noise(r, sh, 2.6 * S) * .8 + noise(r, sh, 5 * S) * .6
    out &= ~(pin > 3.05 - .85 * starve * miss)
    spat = noise(r, sh, 3.2 * S) > 4.3
    return out | (spat & grow(ink, 30))


WOBBLE = {"D1": .8, "C13": .9}


def save_card(ink, name):
    a = cv2.resize(printed(ink, name, wobble=WOBBLE.get(name, 1.6)).astype(np.uint8) * 255, (W, H), interpolation=cv2.INTER_AREA)
    # a hair of anti-aliasing is all the grey there is
    a = np.clip((a.astype(np.float32) - 128) * 1.8 + 128, 0, 255).round().astype(np.uint8)
    Image.fromarray(a, "L").save(os.path.join(OUT, f"T_Card_{name}.png"), optimize=True)


# ---------------------------------------------------------------- pictures (True = ink)
def c01():
    p = Pass("C01", .3)
    face, wh, hand = p.id == 1, p.id == 2, p.id == 3
    # face: one black mass; the light only catches nose, lip and chin
    l = p.lit((.55, .80, .25), 3)
    ink = face & ~soft(face & (l > .86) & shrink(face, 9) & (np.arange(H * S)[:, None] > 92 * S), 3)
    x = np.arange(W * S)[None] / S
    ink &= ~dots(np.clip((215 - x) / 215, 0, 1) * shrink(face, 12), pitch=17, lo=5, hi=12)
    # hand
    lh = p.lit((.15, .90, .40), 3)
    ink |= hand & ~soft(hand & (lh > .80) & shrink(hand, 7), 2.5)
    ink &= ~(p.folds(.006, 9) & hand)
    # whistle: the only white thing in the picture
    ink &= ~grow(wh, 10) | (hand & ~grow(wh, 3))
    ink |= grow(wh, 2) & ~shrink(wh, 8) & ~hand
    for deg, r0, r1 in ((-72, 80, 230), (-56, 84, 285), (-40, 90, 270), (-25, 98, 300), (-11, 108, 270)):
        a = np.deg2rad(deg)
        c, u = np.array([505, 345]), np.array([np.cos(a), np.sin(a)])
        ink |= stroke(c + u * r0, c + u * r1, 9, 23)
    # listeners: a small crowd at the right edge, all turned to the whistle; the busts break up into dots
    y = np.arange(H * S)[:, None] / S
    for i, x0, k, xy in ((3, 760, 1.0, (800, 0)), (1, 84, 1.05, (884, 92)), (2, 438, 1.05, (806, 196))):
        q = Pass("C01head", .8, k=k, xy=(xy[0] - x0 * k, xy[1] - 285 * k))
        m = ((q.id == i) | (q.id == 9)) & (x > xy[0] - 12) & (y < 345)
        solid = m & (y < xy[1] + 128 * k)
        rest = m & dots(np.where(m, np.clip((xy[1] + 200 * k - y) / 90, 0, 1), 0))
        ink = ink & ~grow(solid, 8) | (solid | rest) & ~soft(q.id == 9, 1)
    return clean(ink)


def c07():
    p = Pass("C07", 1)
    ink = np.zeros(p.id.shape, bool)
    a, b = np.isin(p.id, (1, 3)), np.isin(p.id, (2, 4))
    gun = np.isin(p.id, (3, 4))
    for m, side in ((a, -.75), (b, .75)):
        l = p.lit((side, .62, .15), 1.6)
        ink |= m & ~soft(m & ~grow(gun, 1) & (l > .80) & shrink(m, 6), 1.6)
    ink |= grow(gun, 1.5)
    ink &= ~(p.folds(.05, 7) & ~gun)
    ink &= ~(grow(a, 8) & grow(b, 8) & ~gun)          # the white line between the backs
    h = Pass("C07hand", 1, k=.56, xy=(-262, 120))
    hm = h.id > 0
    ink = ink & ~grow(hm, 8) | (hm & ~soft(hm & (h.lit((-.3, .9, .2), 2) > .82) & shrink(hm, 4), 2))
    return clean(ink)


def d1():
    p = Pass("D1", .6)
    tray, kit, cross, bowl, stick = (p.id == i for i in (1, 2, 3, 4, 5))
    full = p.id > 0
    ink = full.copy()
    ink &= ~(shrink(full, 9) & ~shrink(full, 20))      # rim
    ink &= ~grow(stick, 1.5)
    ink &= ~grow(bowl, 1)
    inner = shrink(bowl, 12)
    ink |= shrink(bowl, 11) & ~shrink(bowl, 19)
    ink |= inner & ~np.roll(inner, (22 * S, 17 * S), (0, 1))       # shadow inside the wall
    ink &= ~grow(kit | cross, 1)
    ink |= cross
    side = kit & (p.n[..., 1] < -.5)
    ink |= side & dots(np.where(side, .7, 0))
    ink |= grow(p.creases(.75) & kit & ~side, 3) & kit & ~grow(cross, 8) & ~grow(~(kit | cross), 3)
    return clean(ink)


def block(name, x0, y0, x1, y1, rough=5):
    """A solid printed rectangle with a hand-cut edge."""
    r = rng("block " + name)
    y, x = np.mgrid[0:H * S, 0:W * S].astype(np.float32) / S
    v = lambda n: line_noise(r, n, {60 * S: rough * .6, 14 * S: rough * .25})
    return ((x > x0 + v(H * S)[:, None]) & (x < x1 + v(H * S)[:, None])
            & (y > y0 + v(W * S)[None]) & (y < y1 + v(W * S)[None]))


def c08():
    p = Pass("C08", .5)
    mag, rounds, a, b = (p.id == i for i in (1, 2, 3, 4))
    ink = block("C08", 150, 28, 874, 740)
    l = p.lit((-.45, .80, .35), 2.5)
    for h in (a, b):                                   # hands: paper planes, ink shadows, no outline
        body = soft(h & (l > .10), 2.5)
        ink = ink & ~h | (h & ~body)
        ink |= grow(p.folds(.008), 4.5) & h
    ink |= grow(mag | rounds, 10) & (a | b) & ~(mag | rounds)
    ink &= ~grow(rounds | mag, 1)
    ink |= p.creases(.55) & shrink(mag, 7)
    ink |= grow(rounds, 9) & mag
    ink |= grow(p.folds(.0004) & rounds, 3.5) & rounds
    return clean(ink)


def c12():
    z = Pass("C12big", 1, k=1.55, xy=(-312, -128))
    big, hel = z.id > 0, z.id == 2
    y = np.arange(H * S)[:, None] / S
    ink = big & (y < 470)
    ink |= big & dots(np.where(big, np.clip((650 - y) / 180, 0, 1), 0), pitch=15, lo=6, hi=13)
    l = z.lit((-.70, .62, .30), 3)
    ink &= ~soft(hel & (l > .87) & shrink(hel, 8), 3)
    ink &= ~(z.folds(.012, 9) & grow(hel, 12))
    ink &= ~soft(big & ~hel & (l > .90) & shrink(big, 9) & (y > 330) & (y < 460), 2.5)
    ink &= ~soft(z.id == 3, 1)
    p = Pass("C12", 1, k=.62, xy=(195, 285))
    m = p.id > 0
    lp = p.lit((.1, .9, .1), 2)
    ink = ink & ~grow(m, 11) | (m & ~soft(m & (lp > .80) & shrink(m, 5), 2) & ~p.folds(.05, 7))
    return clean(ink)


def c13():
    p = Pass("C13", .12)
    plate, core, screw, inkey, ring = (p.id == i for i in (1, 2, 3, 4, 5))
    keys = p.id >= 6
    full = plate | core | screw
    l = p.lit((-.50, .75, .40), 1.5)
    ink = plate | screw
    ink &= ~(shrink(p.id > 0, 9) & plate & ~shrink(p.id > 0, 19) & (l > .25))
    ink &= ~soft(plate & (l > .86), 2)
    ink &= ~grow(core, 9)
    ink |= core & ~shrink(core, 9)
    ink |= core & (p.n[..., 2] < .8) & (l < .55)
    ink &= ~grow(screw, 5)
    ink |= shrink(screw, 1)
    for m in (inkey, keys, ring):
        ink &= ~grow(m, 8)
    ink |= inkey & ~shrink(inkey, 7) | inkey & (p.creases(.6) | (p.lit((-.5, .75, .4), .5) < .30))
    for i in range(6, 9):
        k = p.id == i
        face = k & (p.n[..., 2] > .55) & (np.abs(p.n[..., 1]) < .6)
        ink |= k if i != 7 else k & ~shrink(face, 7)
    ink &= ~(p.folds(.0012, 7) & keys)
    ink |= ring
    for deg in (-6, 18, 42):
        a = np.deg2rad(-deg)
        c, u = np.array([570, 238]), np.array([np.cos(a), np.sin(a)])
        ink |= stroke(c + u * 212, c + u * 290, 12, 24)
    return clean(ink)


def c14():
    """Magazine cut open, drawn flat: an arc of radius R, u = across, v = along (0 = lips)."""
    R, cx, cy = 1250., 512 + 1250 - 62, 40.
    y, x = np.mgrid[0:H * S, 0:W * S].astype(np.float32) / S
    rad = np.hypot(x - cx, y - cy)
    u = R - rad                                       # + = left, the side the bullets point to
    v = np.arcsin(np.clip((y - cy) / np.maximum(rad, 1), -1, 1)) * R
    wall = lambda lo, hi, a, b: (u > lo) & (u < hi) & (v > a) & (v < b)
    ink = wall(-150, 150, 30, 640) & ~wall(-131, 131, 0, 620)
    ink |= wall(-166, 166, 628, 668)                  # floor plate
    ink &= ~wall(-150, 150, 640, 646)
    ink |= wall(-150, -104, 24, 42) | wall(104, 150, 24, 42)     # feed lips
    for i in range(5):
        c = 588 - i * 68
        t = u + 118                                   # 0 at the base, 236 at the tip
        half = np.interp(t, [0, 10, 11, 18, 19, 142, 164, 178, 200, 222, 236],
                         [26, 26, 19, 19, 26, 25, 16, 16, 14, 8, 0])
        dv = v - c - (t - 118) * .05
        one = (t > 0) & (t < 236) & (np.abs(dv) < half)
        one &= ~((np.abs(t - 172) < 4.5))             # gap between case and bullet
        ink |= one
    return clean(ink, 60)


def c15():
    p = Pass("C15", 1)
    ink = np.zeros(p.id.shape, bool)
    l = p.lit((-.55, .80, .20), 1.6)
    for i in (1, 2, 3, 4):
        m = p.id == i
        ink = ink & ~grow(m, 0) | m & ~soft(m & (l > .88) & shrink(m, 5), 1.6)
    for i in (1, 2, 3, 4):
        m = p.id == i
        ink &= ~(grow(m, 6) & (p.id != i) & (p.id > i))
    ink &= ~p.folds(.06, 6)
    h = Pass("C15hand", 1, k=.80, xy=(-240, 88))
    hm = h.id > 0
    ink = ink & ~grow(hm, 8) | (hm & ~soft(hm & (h.lit((-.4, .85, .3), 2) > .86) & shrink(hm, 5), 2))
    return clean(ink)


def grid():
    y, x = np.mgrid[0:H * S, 0:W * S].astype(np.float32) / S
    return x, y


def local(x, y, cx, cy, deg):
    """Coordinates of a shape centred at (cx, cy) and turned by deg (clockwise on the picture)."""
    a = np.deg2rad(deg)
    return (x - cx) * np.cos(a) + (y - cy) * np.sin(a), -(x - cx) * np.sin(a) + (y - cy) * np.cos(a)


def round_shape(u, v, k):
    """Side view of a rifle round flying to +u, centred; k = 1 is 236 px long."""
    t, v = u / k + 118, v / k
    half = np.interp(t, [0, 10, 11, 18, 19, 142, 164, 178, 200, 222, 236],
                     [26, 26, 19, 19, 26, 25, 16, 16, 14, 8, 0])
    return (t > 0) & (t < 236) & (np.abs(v) < half) & ~(np.abs(t - 172) < 4.5)


def c02():
    """A beamed pair of notes; the stems are rifle rounds, dead straight."""
    x, y = grid()
    ink = np.zeros(x.shape, bool)
    for cx, dy in ((452, 0), (726, -34)):
        u, v = local(x, y, cx - 62, 628 + dy, -20)
        ink |= (u / 108) ** 2 + (v / 74) ** 2 < 1
        ink &= ~(((u + 26) / 46) ** 2 + ((v + 20) / 15) ** 2 < 1)
        r = round_shape(*local(x, y, cx, 414 + dy, -90), 1.86)
        ink = ink & ~grow(r, 9) | r
        ink &= ~((np.abs(x - cx + 24) < 5) & (y > 372 + dy) & (y < 560 + dy))   # light down the case
    t = (x - 452) / 274
    top = 128 - 34 * t
    beam = (x > 398) & (x < 780) & (y > top) & (y < top + 72)
    ink = ink & ~grow(beam, 9) | beam
    for side in (-1, 1):                                           # the sound that keeps the time
        c = np.array([589 + side * 212, 372])
        for deg, a, b in ((-38, 50, 128), (0, 58, 158), (38, 50, 128)):
            k = np.deg2rad(deg)
            d = np.array([side * np.cos(k), np.sin(k)])
            e = c + np.array([-20 if side < 0 else 0, 0])
            ink |= stroke(e + d * a, e + d * b, 11, 25)
    return clean(ink)


def c03():
    """A pot lid thrown spinning, ringing as it goes."""
    x, y = grid()
    cx, cy, tilt = 566, 296, -24
    u, v = local(x, y, cx, cy, tilt)
    e = lambda a, b, du=0, dv=0: ((u - du) / a) ** 2 + ((v - dv) / b) ** 2 < 1
    lid = e(262, 118) | e(262, 118, 0, 16)
    ink = lid.copy()
    ink &= ~(e(250, 107) & ~e(238, 99))
    ink &= ~(e(150, 60, 0, -12) & ~e(141, 54, 0, -12))
    # light on the dome, in one sweep
    ink &= ~soft(e(222, 88, 0, -4) & ~e(222, 92, 26, 15) & (u < 40), 3)
    knob = e(46, 26, 0, -52) | (np.abs(u) < 20) & (v > -52) & (v < -14)
    ink &= ~grow(knob | e(34, 13, 0, -16), 8)
    ink |= knob | e(34, 13, 0, -16)
    ink &= ~(e(24, 8, -8, -60))
    # ringing: short blunt strokes beyond the leading edge; long trails behind
    for deg, r0, r1 in ((-74, 158, 246), (-50, 214, 300), (-28, 288, 372), (-6, 286, 368), (18, 262, 340)):
        a = np.deg2rad(deg)
        c, d = np.array([cx, cy]), np.array([np.cos(a), np.sin(a)])
        ink |= stroke(c + d * r0, c + d * r1, 10, 25)
    for k, (a, b, w, bow) in enumerate((((222, 560), (330, 452), 15, -14), ((286, 604), (420, 470), 18, -16), ((372, 618), (500, 482), 14, -12))):
        ink |= stroke(np.array(a), np.array(b), 3, w, bow)
    h = Pass("C07hand", 1, k=.92, xy=(-300, 318), rot=28)
    hm = h.id > 0
    ink = ink & ~grow(hm, 9) | hm & ~soft(hm & (h.lit((-.35, .85, .35), 2) > .84) & shrink(hm, 5), 2)
    return clean(ink)


def sole(x, y, cx, cy, deg, k, left):
    """Print of a bare foot, toes up: heel, outer edge, ball and five toes."""
    u, v = local(x, y, cx, cy, deg)
    u, v = (u if left else -u) / k, v / k                      # +u is the big toe's side
    q = lambda a, b, du, dv, t=0.0: (lambda s, w: (s / a) ** 2 + (w / b) ** 2 < 1)(*local(u, v, du, dv, t))
    m = q(37, 48, -4, 118) | q(27, 88, -20, 40, 5) | q(56, 44, 0, -50, 14)
    m = soft(m, 9 * k)
    for a, b, du, dv, t in ((21, 28, 36, -121, 6), (13.5, 18, 2, -132, 0), (12, 16, -23, -121, -8), (11, 14.5, -43, -104, -14), (9.5, 12.5, -58, -84, -20)):
        m |= q(a, b, du, dv, t)
    return m


def sandal(x, y, cx, cy, deg, k, left):
    u, v = local(x, y, cx, cy, deg)
    u, v = (u if left else -u) / k, v / k
    wide = np.interp(v, [-150, -132, -100, -50, 10, 70, 120, 142, 150], [0, 34, 53, 58, 48, 42, 40, 24, 0])
    s = soft(np.abs(u + 5 * np.cos(v / 60)) < wide, 9)
    ink = s & ~(shrink(s, 7) & ~shrink(s, 13))
    for a, b in (((8, -92), (-52, 6)), ((8, -92), (48, 6))):                   # the V strap
        a, b = np.array(a, float), np.array(b, float)
        d = b - a
        t = np.clip(((u - a[0]) * d[0] + (v - a[1]) * d[1]) / (d @ d), 0, 1)
        gap = np.hypot(u - a[0] - d[0] * t, v - a[1] - d[1] * t)
        ink = ink & ~(gap < 17) | (gap < 9)
    return ink


def c04():
    """Bare footprints leave a pair of rubber sandals behind."""
    x, y = grid()
    ink = sandal(x, y, 300, 566, -9, 1.0, True) | sandal(x, y, 432, 590, 7, 1.0, False)
    ink |= sole(x, y, 560, 300, 24, 1.02, False)
    ink |= sole(x, y, 772, 262, 30, 1.02, True)
    top = sole(x, y, 760, -14, 28, .98, False)
    ink |= top
    return clean(ink)


def c05():
    """A checked scarf tied over the muzzle; what comes out is a small dull puff."""
    x, y = grid()
    u, v = local(x, y, 512, 372, -13)
    r = lambda a, b, c, d: (u > a) & (u < b) & (v > c) & (v < d)
    # rifle, coming in from the lower left
    ink = r(-700, 90, -13, 13)                                # barrel
    ink |= r(-700, -210, -66, -40) | r(-236, -200, -70, 14)   # gas tube and block
    guard = r(-700, -300, -34, 62) & ~((u > -330) & (v > 48))
    ink &= ~grow(guard, 7)
    ink |= guard
    for i in range(4):
        ink &= ~(r(-420 - i * 74, -376 - i * 74, -8, 4))
    ink |= r(-700, -300, -72, -44)
    ink |= r(-128, -92, -40, 0) | r(-119, -101, -104, -30) | r(-138, -82, -46, -34)      # front sight
    # the bundle
    rr = rng("scarf")
    edge = np.interp(u, [-96, -70, -20, 40, 100, 150, 178], [30, 74, 98, 106, 98, 70, 30])
    wave = 7 * np.sin(u / 21) + 4 * np.sin(u / 9 + 1)
    cloth = (u > -92) & (u < 176) & (np.abs(v - 4) < edge + wave)
    cloth = soft(cloth, 4)
    ends = poly([(486, 440), (548, 430), (596, 660), (560, 640), (538, 676), (512, 640), (476, 664)])
    ends |= poly([(540, 436), (598, 410), (708, 600), (664, 596), (654, 634), (614, 602), (590, 626)])
    ink &= ~grow(cloth | ends, 9)
    # checks: bands across and along the wrap, bent by the folds
    bend = v + 14 * np.sin(u / 38) + 5 * noise(rr, x.shape, 60 * S)
    a = (np.mod(u + .32 * v + 6 * np.sin(v / 17), 46) < 23)
    b = (np.mod(bend, 46) < 23)
    check = a & b | (a ^ b) & (np.mod(u + v, 11) < 5.2)
    e1, e2 = local(x, y, 540, 540, 8)
    c = (np.mod(e1, 40) < 20)
    d = (np.mod(e2 + 6 * np.sin(e1 / 14), 40) < 20)
    check2 = c & d | (c ^ d) & (np.mod(e1 + e2, 11) < 5.2)
    ink |= cloth & check
    ink |= ends & check2 & ~cloth
    for q in (cloth, ends):
        ink |= q & ~shrink(q, 6)
    ink |= grow(ends, 0) & cloth & ~shrink(cloth, 6)
    # two turns of cord hold it, with the knot over the tails
    for at in (-54, 124):
        ink &= ~(cloth & (np.abs(u - at + .10 * v) < 17))
        ink |= grow(cloth, 5) & (np.abs(u - at + .10 * v) < 9)
    knot = (np.hypot((x - 546) / 40, (y - 442) / 27) < 1)
    ink &= ~grow(knot, 8)
    ink |= knot
    # a puff, small and round
    for dx, dy, q in ((252, -8, 30), (292, -26, 25), (296, 12, 23), (332, -8, 16)):
        ink |= np.hypot(u - dx, v - dy) < q
    ink &= ~(np.hypot(u - 262, v + 12) < 12)
    for dx, dy in ((376, -30), (384, 14), (416, -10)):
        ink |= np.hypot(u - dx, v - dy) < 7
    return clean(ink)


def c06():
    """Own hand over the mouth while the dead walk by behind."""
    x, y = grid()
    mx = 96
    p = Pass("C01", .3, xy=(mx, 0))
    face = (p.id == 1) | (x < mx + 2)
    ink = face & ~soft(face & (p.lit((.55, .80, .25), 3) > .86) & shrink(face, 9) & (y > 92) & (x > mx + 20), 3)
    ink &= ~dots(np.clip((mx + 120 - x) / 215, 0, 1) * shrink(face, 12), pitch=17, lo=5, hi=12)
    # they pass from left to right, backs to us
    for i, x0, k, xy in ((3, 760, 1.15, (560, -14)), (1, 84, 1.12, (800, 20))):
        q = Pass("C01head", .8, k=k, xy=(0, 0), flip=True)
        x1 = W - x0
        q = Pass("C01head", .8, k=k, xy=(xy[0] - (x1 - 170) * k, xy[1] - 285 * k), flip=True)
        m = (q.id == i) & (y < 400)
        solid = m & (y < xy[1] + 190 * k)
        rest = m & dots(np.where(m, np.clip((xy[1] + 300 * k - y) / 120, 0, 1), 0))
        ink = ink & ~grow(solid, 8) | (solid | rest)
    h = Pass("C15hand", 1, k=1.55, xy=(-108, 225), flip=True, rot=-34)
    hm = h.id > 0
    lit = soft(hm & (h.lit((.35, .80, .40), 2.5) > .84) & shrink(hm, 7), 2.5)
    ink = ink & ~grow(hm, 11) | hm & ~lit & ~(h.folds(.02, 8) & shrink(hm, 1))
    return clean(ink)


def d2():
    k, ox, oy = 1.2, -102, -108
    p = Pass("D2", 1, k=k, xy=(ox, oy))
    box = p.id == 1
    y, x = np.mgrid[0:H * S, 0:W * S].astype(np.float32) / S
    mx, my = lambda v: v * k + ox, lambda v: v * k + oy
    ink = box & ~shrink(box, 10) | grow(p.creases(.7), 2.5) & box
    lid = box & (y < my(322)) & shrink(box, 14)
    ink |= shrink(lid, 6)                              # inside of the lid: solid, one worn highlight
    ink &= ~(lid & (np.abs((x - 512) + (y - my(230)) * 1.3) < 9) & shrink(lid, 22))
    front = box & (y > my(540)) & (y < my(596)) & (x > mx(300)) & (x < mx(722))
    ink |= front & dots(np.where(front, .6, 0), pitch=17)
    x0, x1, y0, y1 = mx(291), mx(732), my(343), my(527)
    inside = (x > x0) & (x < x1) & (y > y0) & (y < y1)
    ink |= inside
    r = rng("rounds")                                  # loose rounds thrown in a heap, last one on top
    spots = [(cx + r.uniform(-9, 9), cy + r.uniform(-8, 8)) for cy in (y0 + 42, y0 + 104, y0 + 164)
             for cx in np.linspace(x0 + 52, x1 - 52, 7)]
    for j in r.permutation(len(spots)):
        a = r.uniform(0, 2 * np.pi)
        dx, dy = x - spots[j][0], y - spots[j][1]
        t, w = dx * np.cos(a) + dy * np.sin(a) + 47, np.abs(-dx * np.sin(a) + dy * np.cos(a))
        half = np.interp(t, [0, 6, 6.5, 12, 12.5, 58, 65, 70, 84, 95], [13, 13, 9, 9, 13, 13, 9, 9, 6, 0])
        shape = (t > 0) & (t < 95) & (w < half) & inside
        ink |= grow(shape, 7) & inside
        ink &= ~shape
        ink |= shape & (np.abs(t - 66) < 3.2)
    hands = (dict(k=.70, xy=(-268, -228), rot=-140), dict(k=.70, xy=(268, -228), rot=140, flip=True),
             dict(k=1.0, xy=(0, 330)))
    for h in hands:
        q = Pass("D2hand", .5, **h)
        m = q.id == 1
        lit = soft(m & (q.lit((-.4, .75, .45), 2.5) > .93) & shrink(m, 6), 2.5)
        ink = ink & ~grow(m, 10) | m & ~lit & ~(q.folds(.008, 8) & shrink(m, 1))
    return clean(ink, 40)


def d5():
    p = Pass("D5", 1, k=.76, xy=(132, 60))
    ink = block("D5", 60, 26, 964, 742, 6)
    door = poly([(322, 92), (702, 92), (702, 592), (322, 592)])
    floor = poly([(322, 592), (702, 592), (822, 775), (202, 775)])
    wall = ink.copy()
    ink &= ~(door | floor)
    fig = p.id > 0
    # shadow: the same two people laid on the floor towards us, stretched
    foot = 590
    yy, xx = np.mgrid[0:H * S, 0:W * S].astype(np.float32)
    dy = yy / S - foot
    sy = foot - dy * 1.15
    sx = 512 + (xx / S - 512) / np.maximum(1 + dy / 150 * .40, .5)
    sh = cv2.remap(fig.astype(np.uint8) * 255, sx.astype(np.float32) * S, sy.astype(np.float32) * S, cv2.INTER_NEAREST)
    ink |= (sh > 0) & (sy > 0) & wall & floor & (dy > 0)
    ink |= fig
    ink &= ~(p.folds(.05, 6) & fig)
    ink &= ~(grow(p.id == 1, 3) & grow(p.id == 2, 3) & fig)
    return clean(ink)


def spline(points, n=14):
    """Closed smooth outline through the points (Catmull-Rom)."""
    p = np.array(points, float)
    a, b, c, d = np.roll(p, 1, 0), p, np.roll(p, -1, 0), np.roll(p, -2, 0)
    t = np.linspace(0, 1, n, endpoint=False)[:, None, None]
    q = .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3)
    return poly([tuple(v) for v in q.transpose(1, 0, 2).reshape(-1, 2)])


def line(x, y, a, b, w):
    """Straight bar of width w with round ends."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / (d @ d), 0, 1)
    return np.hypot(x - a[0] - d[0] * t, y - a[1] - d[1] * t) < w / 2


def put(ink, m, gap=9):
    """Lay a black shape over the print, with a paper line round it."""
    return ink & ~grow(m, gap) | m


def hand_from(name, idx=1, light=(-.4, .8, .4), cut=.86, folds=.008, **k):
    q = Pass(name, k.pop("span", 1), **k)
    m = q.id == idx if idx else q.id > 0
    lit = soft(m & (q.lit(light, 2.5) > cut) & shrink(m, 6), 2.5)
    return m, m & ~lit & ~(q.folds(folds, 8) & shrink(m, 1))


def c09():
    """One bends right over the other, who stays paper-white underneath, and takes the claws on the back."""
    x, y = grid()
    p = Pass("C09", 1, k=.96, xy=(-18, 34))
    a, b = p.id == 1, p.id == 2
    a &= ~((x < 250) & (y > np.where(x < 214, 290, 262)))            # the far hand would dangle under the head
    l = p.lit((.10, .95, .15), 1.8)
    ink = a & ~soft(a & (l > .95) & shrink(a, 7), 1.8) & ~p.folds(.05, 7)
    # the sheltered one: no ink but a line against the paper, the hair and a few shadows
    ink &= ~b
    ink |= b & ~shrink(b, 10.5) & ~grow(a, 14)
    ink |= drop_small(soft(b & (p.lit((-.45, .75, .50), 3) < .05), 4), 700)
    ink |= grow(p.folds(.03), 4) & b
    ink |= b & (((x - 292) / 46) ** 2 + ((y - 218) / 34) ** 2 < 1)
    ink &= ~(a & grow(b, 8))
    # a big dead hand from the upper right; it drags three rakes across the back
    for p0, p1, w in (((524, 164), (466, 306), 24), ((566, 206), (504, 366), 27), ((606, 262), (546, 412), 24)):
        ink &= ~(stroke(np.array(p0), np.array(p1), w, 5, -12) & a)
    m, h = hand_from("C07hand", 0, (.1, .95, .2), .90, .03, k=1.0, xy=(262, -338), flip=True, rot=60)
    return clean(ink & ~grow(m, 9) | h)


def c10():
    """A honeycomb-coal stove boiling over; the flames leave a heart open in the middle."""
    x, y = grid()
    e = lambda a, b, cx, cy: ((x - cx) / a) ** 2 + ((y - cy) / b) ** 2 < 1
    ink = spline([(512, 508), (400, 502), (318, 440), (286, 350), (312, 262), (330, 196), (366, 250), (392, 214),
                  (402, 126), (448, 66), (462, 134), (498, 168), (536, 112), (584, 48), (590, 132), (628, 196),
                  (652, 170), (668, 122), (708, 214), (738, 330), (712, 432), (628, 500)])
    t = np.linspace(0, 2 * np.pi, 90)
    hx = 16 * np.sin(t) ** 3
    hy = 13 * np.cos(t) - 5 * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t)
    ink &= ~poly(list(zip(512 + hx * 8.6, 318 - hy * 8.6)))
    body = poly([(318, 470), (706, 470), (668, 704), (356, 704)]) | e(194, 50, 512, 470)
    ink = put(ink, body, 10)
    ink &= ~(e(176, 38, 512, 468) & ~e(165, 30, 512, 468))
    for i, (dx, dy, k) in enumerate(((-104, 0, 1), (-52, -11, 1), (0, -14, 1), (52, -11, 1), (104, 0, 1), (-54, 11, 1.1), (0, 13, 1.15), (54, 11, 1.1))):
        ink &= ~e(15 * k, 7.5 * k, 512 + dx, 468 + dy)
    for yy in (548, 672):
        ink &= ~((np.abs(y - yy - 9 * (1 - ((x - 512) / 190) ** 2)) < 5) & shrink(body, 2))
    door = (np.abs(x - 512) < 62) & (y > 582) & (y < 654)
    ink &= ~door
    ink |= shrink(door, 9)
    for sx in (-1, 1):                                             # wire handle, folded down
        a = np.array([512 + sx * 196, 520])
        ink |= line(x, y, a, a + (sx * 36, 30), 13) | line(x, y, a + (sx * 36, 30), a + (sx * 22, 128), 13)
    return clean(ink)


def c11():
    """Flat on the ground and still firing."""
    p = Pass("C11", 1, k=1.04, xy=(-28, 30))
    m, gun = p.id == 1, p.id == 3
    x, y = grid()
    l = p.lit((-.30, .90, .20), 1.8)
    low = np.nonzero(m.any(1))[0].max() / S - 11
    ink = m & ~soft(m & (l > .88) & shrink(m, 7), 1.8) & ~(p.folds(.04, 7) & ~gun)
    ink = drop_small(ink & ~grow(gun, 7), 1200) | grow(gun, 1.5)      # loose slivers of gear go
    ys, xs = np.nonzero(gun)
    j = xs.argmax()
    tip = np.array([xs[j], ys[j]]) / S
    ax = np.arctan2(-.42, 1)
    fwd, side = np.array([np.cos(ax), np.sin(ax)]), np.array([-np.sin(ax), np.cos(ax)])
    pts = [(-8, 9)]
    for i, (deg, far) in enumerate(((-98, 88), (-58, 150), (-27, 120), (0, 222), (27, 120), (58, 150), (98, 88))):
        for t, q in ((deg - 17, 58), (deg, far)):
            t = np.deg2rad(-t)
            pts.append((40 + q * np.cos(t), q * np.sin(t)))
    pts.append((-8, -9))
    ink = put(ink, poly([tuple(tip + fwd * (u + 6) + side * v) for u, v in pts]), 8)
    ink &= ~poly([tuple(tip + fwd * (u + 6) + side * v) for u, v in ((14, 0), (44, 25), (128, 0), (44, -25))])
    c0 = tip - fwd * 236                                            # cases thrown up out of the receiver
    for du, dv, deg in ((52, -66, -58), (34, -122, -104), (98, -128, 12)):
        c = c0 + fwd * du + side * dv
        u, v = local(x, y, c[0], c[1], deg)
        ink = put(ink, (np.abs(u) < 26) & (np.abs(v) < 10) & ~(np.abs(u + 15) < 3), 5)
    ground = (y > low - 4 + 4 * np.sin(x / 90)) & (y < low + 19 - np.abs(x - 512) * .02) & (x > 120) & (x < 900)
    ink = ink & (y < low + 1) | ground
    for cx, w in ((290, 92), (530, 132), (748, 66)):
        ink |= (np.abs(y - low - 38 - (cx % 3) * 7) < 6) & (np.abs(x - cx) < w)
    return clean(ink)


def c16():
    """A torch beam cut out of the night, a helmeted dead man held in it, palms up against the light."""
    x, y = grid()
    night = block("C16", 96, 26, 928, 742)
    tx, ty, tilt = 344, 470, -12                                    # lens centre and aim
    u, v = local(x, y, tx, ty, tilt)
    ink = night & ~((u > -2) & (np.abs(v) < 84 + np.clip(u, 0, None) * .47))
    p = Pass("C16", 1, k=.66, xy=(392, 152))
    m = p.id > 0
    l = p.lit((-.95, .25, .20), 2)
    fig = m & ~soft(m & (l > .93) & shrink(m, 7), 2) & ~p.folds(.06, 7)
    ink = ink & ~grow(m, 9) | fig
    # torch: paper body, bold ink details so that it still reads as one at 72 px
    half = np.interp(u, [-250, -240, -112, -52, -40, 2], [34, 42, 42, 72, 84, 84])
    torch = (u > -250) & (u < 2) & (np.abs(v) < half)
    ink &= ~torch
    ink |= shrink(torch, 9) & (u > -226) & (u < -124) & (np.mod(u + 226, 36) < 21)
    ink |= shrink(torch, 9) & (u > -34) & (u < -14)
    ink |= (np.abs(u + 82) < 22) & (np.abs(v + 4) < 11)
    return clean(ink)


def d3():
    """A shutter thrown half up, a row of dead legs already waiting under it."""
    x, y = grid()
    p = Pass("D3", 1, k=.84, xy=(82, 192))
    legs = p.id > 0
    v = y + (x - 512) * .055                                        # it goes up crooked, in a hurry
    open_ = (x > 226) & (x < 798)
    lit = soft(legs & (p.lit((-.45, .55, .55), 2) > .95) & shrink(legs, 8), 2)
    ink = legs & open_ & (v > 396) & ~lit & ~p.folds(.05, 7)
    slat = open_ & (v < 404) & (y > 90)
    ink = ink & ~grow(slat, 9) | slat
    ink &= ~(slat & (v > 120) & (v < 350) & (np.mod(v - 120, 42) < 10))
    ink &= ~(slat & (np.abs(v - 356) < 5))
    ink &= ~((np.abs(x - 512) < 34) & (np.abs(v - 382) < 8))         # one finger slot in the bottom rail
    ink = put(ink, (x > 192) & (x < 832) & (y > 60) & (y < 128), 9)
    for x0, x1 in ((192, 226), (798, 832)):
        post = (x > x0) & (x < x1) & (y > 60) & (y < 704)
        ink = ink & ~(grow(post, 8) & (v > 404)) | post
    ink |= (x > 150) & (x < 874) & (np.abs(y - 706) < 11)
    for sx, y0, y1, w in ((-344, 560, 398, 17), (-372, 500, 318, 21), (344, 520, 336, 17), (372, 458, 256, 21)):
        ink |= stroke(np.array([512. + sx, y0]), np.array([512. + sx, y1]), 4, w)            # air pulled up after it
    return clean(ink)


def d4():
    """Half a bomb casing hung up as the ward's gong, and the hammer that hits it."""
    x, y = grid()
    beam = (x > 170) & (x < 716) & (np.abs(y - 80 - (x - 440) * .02) < 21)
    ink = beam & ~((np.abs(y - 86 - 5 * np.sin(x / 40)) < 4) & (np.mod(x, 210) < 130))
    cx, cy, tilt = 414, 410, 10                                     # it swings away from the blow
    u, v = local(x, y, cx, cy, tilt)
    half = np.interp(v, [-206, -198, -176, -140, -90, -30, 40, 150, 226], [0, 34, 62, 92, 116, 128, 132, 132, 138])
    shell = (v > -206) & (v < 226) & (np.abs(u) < half)
    mouth = (u / 138) ** 2 + ((v - 226) / 40) ** 2 < 1
    lug = (np.hypot(u, v + 222) < 30) & ~(np.hypot(u, v + 224) < 14)
    for p0, p1 in (((438, 186), (398, 72)), ((452, 186), (472, 72))):
        ink = put(ink, line(x, y, p0, p1, 12), 6)
    ink = put(ink, shell | mouth, 9)
    ink |= lug
    ink &= ~((((u / 124) ** 2 + ((v - 226) / 29) ** 2) < 1) & ~(((u / 108) ** 2 + ((v - 231) / 19) ** 2) < 1))
    for c in (-92, 136):
        ink &= ~(shell & (np.abs(v - c - 16 * np.sqrt(np.clip(1 - (u / 140) ** 2, 0, 1))) < 5.5))
    ink &= ~(shell & (np.abs(u + 82 + v * .02) < 10) & (v > -34) & (v < 104))        # one long light
    # hammer: its face on the casing, the grip down to a fist at the right
    hu, hv = local(x, y, 636, 306, -24)
    grip = (np.abs(hu - 8) < np.interp(hv, [30, 420], [15, 20])) & (hv > 20) & (hv < 432)
    ink = put(ink, grip, 9)
    head = (hu > -78) & (hu < 84) & (np.abs(hv) < np.interp(hu, [-78, -46, -45, 20, 84], [46, 46, 38, 38, 30]))
    ink = put(ink, head, 9)
    ink &= ~((np.abs(hu + 45) < 4.5) & head)
    m, h = hand_from("Fist", 1, (.4, .8, .4), .90, span=.5, k=.58, xy=(388, 236), flip=True, rot=-23)
    ink = ink & ~grow(m, 9) | h
    for deg, r0, r1 in ((-112, 92, 184), (-84, 96, 204), (-57, 112, 208)):
        a = np.deg2rad(deg)
        c, d = np.array([590, 312]), np.array([np.cos(a), np.sin(a)])
        ink |= stroke(c + d * r0, c + d * r1, 10, 25)
    for deg in (160, 182, 204):
        a = np.deg2rad(deg)
        c, d = np.array([cx, 440]), np.array([np.cos(a), np.sin(a)])
        ink |= stroke(c + d * 172, c + d * 236, 10, 22)
    return clean(ink)


def d6():
    """The street-karaoke box hung on a fish hook by its own handle, dead hands reaching for it."""
    x, y = grid()
    hx, hy, hr = 512, 196, 74                                       # hook: bend centre and radius
    r = np.hypot(x - hx, y - hy)
    hook = (np.abs(r - hr) < 14) & (y > hy)
    hook |= (np.abs(x - hx - hr) < 14) & (y > 70) & (y < hy + 2)
    hook |= poly([(hx - hr + dx, hy + dy) for dx, dy in ((-14, 2), (-14, -58), (-4, -122), (10, -74), (46, -24), (14, -36), (14, 2))])
    ring = np.hypot(x - hx - hr, y - 58)
    eye = (ring < 29) & ~(ring < 13)
    cord = (np.abs(x - hx - hr - 2 * np.sin(y / 9)) < 6) & (y < 36)
    # the box swings a little on the hook
    u, v = local(x, y, hx, hy + 24, 5)
    rods = (np.abs(np.abs(u) - 104) < 7.5) & (v > 0) & (v < 110)
    bar = line(u, v, (-118, 0), (118, 0), 30)
    ink = rods | bar
    ink = put(ink, hook | eye | cord, 9)
    w, h0, h1, rad = 142, 96, 432, 26
    q = np.hypot(np.maximum(np.abs(u) - (w - rad), 0), np.maximum(np.abs(v - (h0 + h1) / 2) - ((h1 - h0) / 2 - rad), 0))
    box = q < rad
    for du in (-96, 96):
        ink = put(ink, np.hypot(u - du, v - h1 - 2) < 30, 0)
    ink = put(ink, box, 9)
    ink &= ~((q > rad - 21) & (q < rad - 12) & box)
    for dv, big in ((178, 46), (318, 94)):                          # tweeter and woofer
        t = np.hypot(u, v - dv)
        ink &= ~((t < big) & (t > big - 13))
        ink &= ~(t < big * .30)
    for du in (-92, 92):
        ink &= ~(np.hypot(u - du, v - 142) < 10)
        ink &= ~(np.hypot(u - du, v - 196) < 10)
    for side in (-1, 1):
        for deg, r0, r1 in ((-34, 208, 292), (-14, 196, 296), (6, 200, 284)):
            t = np.deg2rad(deg)
            c, d = np.array([hx - 16, 452]), np.array([side * np.cos(t), np.sin(t)])
            ink |= stroke(c + d * r0, c + d * r1, 11, 25)
    for k, xy, rot, fl in ((.74, (-292, 232), 58, False), (.74, (276, 232), -58, True)):
        m, h = hand_from("C07hand", 0, (-.3, .9, .2), .84, .03, k=k, xy=xy, rot=rot, flip=fl)
        ink = ink & ~grow(m, 9) | h
    return clean(ink)


def d7():
    """The regular's favour: an arm out of a door on the latch, holding a full bag."""
    x, y = grid()
    frame = (x > 128) & (x < 372) & (y > 34) & (y < 734)
    ink = frame.copy()
    leaf = (x > 148) & (x < 330) & (y > 56)
    ink &= ~(leaf & ~shrink(leaf & (y < 760), 9) & (y < 734))
    for y0, y1 in ((96, 330), (396, 690)):                          # louvres
        pane = (x > 180) & (x < 298) & (y > y0) & (y < y1)
        ink &= ~(pane & (np.mod(y - y0 + (x - 180) * .12, 34) < 13))
    ink &= ~(np.hypot(x - 312, y - 364) < 9)
    door, x = x, x - 52                                             # the bag hangs under the fist
    bag = spline([(560, 398), (520, 430), (446, 470), (416, 556), (430, 650), (490, 696), (590, 704), (690, 692),
                  (742, 636), (744, 540), (706, 464), (646, 428), (606, 398)])
    neck = poly([(546, 290), (612, 290), (622, 412), (544, 412)])
    ink |= np.roll(bag | neck, 52 * S, 1)
    for a, b in (((566, 420), (508, 500)), ((582, 424), (582, 478)), ((600, 420), (660, 494))):
        ink &= ~np.roll(stroke(np.array(a, float), np.array(b, float), 9, 3), 52 * S, 1)
    # what is inside shows through
    can = (np.abs(x - 500) < 38) & (np.abs(y - 602) < 58)
    ink &= ~can
    ink |= can & ((np.abs(y - 566) < 5) | (np.abs(y - 638) < 5))
    ink &= ~round_shape(*local(x, y, 586, 588, -84), .72)
    t = np.hypot(x - 668, y - 604)                                  # a roll of bandage, its end hanging loose
    roll = (t < 48) | (np.abs(x - 703) < 13) & (y > 604) & (y < 664)
    ink &= ~roll
    ink |= (np.abs(t - 31) < 4.5) | (t < 13)
    bag, x = None, door
    m, h = hand_from("Fist", 1, (-.4, .75, .45), .90, span=.5, k=.76, xy=(150, -84))
    m, h = m & (x > 344), h & (x > 344)
    ink = ink & ~grow(m, 9) | h
    return clean(ink)


def d8():
    """Turn the tap and rounds pour out."""
    x, y = grid()
    pipe = (x > 150) & (x < 440) & (np.abs(y - 204) < 34)
    body = (np.abs(x - 470) < 62) & (np.abs(y - 204) < 50)
    r = np.hypot(x - 540, y - 282)
    spout = (np.abs(r - 78) < 36) & (y < 282) & (x > 520) | (np.abs(x - 618) < 36) & (y > 280) & (y < 318)
    lip = (np.abs(x - 618) < 50) & (np.abs(y - 326) < 15)
    ink = pipe | body | spout
    ink = put(ink, (np.abs(x - 392) < 15) & (np.abs(y - 204) < 58), 7)
    ink = put(ink, (np.abs(x - 214) < 24) & (np.abs(y - 204) < 78), 7)
    ink |= (np.abs(x - 470) < 20) & (y > 94) & (y < 160)
    ink = put(ink, (np.abs(x - 470) < 40) & (np.abs(y - 140) < 13), 6)
    bar = line(x, y, (372, 82), (568, 70), 34)
    ink = put(ink, bar | (np.hypot(x - 568, y - 70) < 26) | (np.hypot(x - 372, y - 82) < 26), 7)
    ink &= ~((np.abs(y - 184) < 5) & (x > 250) & (x < 366))
    ink &= ~((np.abs(r - 96) < 5) & (y < 260) & (x > 556))
    k = .92                                                         # few and big, so they still read as rounds at 72 px
    heap = [(368, 692, 182), (796, 690, -2), (582, 694, 178), (478, 640, 167), (716, 640, 12), (604, 590, 190)]
    fall = [(622, 452, 87)]
    for cx, cy, deg in heap + fall:
        ink = put(ink, round_shape(*local(x, y, cx, cy, deg), k), 7)
    ink = put(ink, lip, 7)
    return clean(ink, 60)


# ---------------------------------------------------------------- papers
PW, PH = 720, 1080
INK = {"Common": "#1D2A3A", "Rare": "#3A0F22", "Unique": "#F2E6B8"}


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32)


def crumple(r, shape, n=26):
    """Flat facets meeting in soft creases, as paper that was balled up and smoothed; about -1..1."""
    h, w = shape
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    out = np.zeros(shape, np.float32)
    for _ in range(n):
        a, c = r.uniform(0, np.pi), r.uniform(-.1, 1.1, 2) * (w, h)
        d = (x - c[0]) * np.cos(a) + (y - c[1]) * np.sin(a) + noise(r, shape, 90) * 9
        reach = np.exp(-(((x - c[0]) * -np.sin(a) + (y - c[1]) * np.cos(a)) / r.uniform(120, 420)) ** 2)
        out += r.choice([-1, 1]) * np.sign(d) * np.exp(-np.abs(d) / r.uniform(14, 46)) * reach
    out = cv2.GaussianBlur(out, (0, 0), 2.2)
    return np.clip(out / (np.abs(out).max() * .6), -1, 1)


def line_noise(r, n, amps):
    """1-D ragged edge from several scales: {cell: amplitude}."""
    return sum(noise(r, (8, n), c)[4] * a for c, a in amps.items())


def grain(r, shape):
    g = noise(r, shape, 1.3) * .5 + noise(r, shape, 3) * .3
    fib = cv2.blur(r.standard_normal(shape).astype(np.float32), (17, 1)) * 2.4
    return g + fib


def limit(v, k=.04):
    """Keep brightness changes inside +-4 percent, so text stays readable (spec: 8 percent in all)."""
    return np.clip(v, -k, k)


def composite(base, a0, col, alpha):
    """Straight-alpha 'over': colour col with coverage alpha on top of base (RGB) with coverage a0."""
    a = alpha + a0 * (1 - alpha)
    out = (col * alpha[..., None] + base * (a0 * (1 - alpha))[..., None]) / np.maximum(a, 1e-4)[..., None]
    return out, a


def rect_mask(cx, cy, w, h, deg, zig=0):
    """Soft-edged turned rectangle and its own coordinates; zig = saw teeth on the short ends (px)."""
    y, x = np.mgrid[0:PH, 0:PW].astype(np.float32)
    a = np.deg2rad(deg)
    u, v = (x - cx) * np.cos(a) + (y - cy) * np.sin(a), -(x - cx) * np.sin(a) + (y - cy) * np.cos(a)
    end = w / 2 - (zig * np.abs(((v / (2.2 * zig)) % 1) - .5) * 2 if zig else 0)
    return np.clip(end - np.abs(u) + .5, 0, 1) * np.clip(h / 2 - np.abs(v) + .5, 0, 1), u, v


def save_paper(col, a, name):
    im = np.dstack([np.clip(col, 0, 255), np.clip(a, 0, 1) * 255]).round().astype(np.uint8)
    im[im[..., 3] == 0, :3] = im[im[..., 3] > 128, :3].mean(0).round()     # no dark fringe when filtered
    Image.fromarray(im, "RGBA").save(os.path.join(OUT, f"T_Card_Paper_{name}.png"), optimize=True)


def edges(r, inset, amps):
    """Coverage from four slightly uneven edges (left, right, top, bottom=None to skip)."""
    y, x = np.mgrid[0:PH, 0:PW].astype(np.float32)
    lf, rt = inset + line_noise(r, PH, amps)[:, None], PW - inset + line_noise(r, PH, amps)[:, None]
    tp = inset + line_noise(r, PW, amps)[None]
    return np.clip(x - lf, 0, 1) * np.clip(rt - x, 0, 1) * np.clip(y - tp, 0, 1), x, y


def paper_common():
    r = rng("paper common")
    sh = (PH, PW)
    a, x, y = edges(r, 9, {160: 1.0, 14: .35})
    body = 1048 + line_noise(r, PW, {170: 5, 40: 4, 11: 2.2, 3: 1.1})[None]
    core = body + np.clip(9 + line_noise(r, PW, {60: 4, 9: 2.5, 3: 1.2}), 2, 19)[None]
    a *= np.clip(core - y, 0, 1)
    c = crumple(r, sh)
    v = limit(c * .034 + grain(r, sh) * .010)
    rim = np.minimum.reduce([x - 9, PW - 9 - x, y - 9, body - y])
    v = v - .10 * np.exp(-np.clip(rim, 0, None) / 9) * (.6 + .4 * noise(r, sh, 60).clip(-1, 1))
    col = rgb("#D9CBA3") * (1 + v[..., None])
    torn = np.clip(y - body, 0, 1)[..., None]
    col = col * (1 - torn) + (rgb("#EFE6CC") * (1 + grain(r, sh)[..., None] * .03)) * torn
    # one strip of clear tape over the top right corner
    m, u, t = rect_mask(PW - 31, 31, 140, 44, 45, zig=3)
    shine = .10 * np.exp(-((t + 9) / 5) ** 2) + .05 * noise(r, sh, 22) * (np.abs(t) < 20)
    tape = rgb("#E9E2C4") * (1 + shine[..., None] + .02 * grain(r, sh)[..., None])
    edge = (np.abs(np.abs(t) - 22) < 1.2) * .25
    col, a = composite(col, a, tape, m * (.42 + edge + np.clip(shine, 0, 1)))
    save_paper(col, a, "Common")


def masking(r, col, a, cx, cy, w, h, deg):
    """A torn piece of paper masking tape: matt, faintly ribbed, slightly see-through."""
    sh = (PH, PW)
    y, x = np.mgrid[0:PH, 0:PW].astype(np.float32)
    k = np.deg2rad(deg)
    u, t = (x - cx) * np.cos(k) + (y - cy) * np.sin(k), -(x - cx) * np.sin(k) + (y - cy) * np.cos(k)
    idx = np.clip((t + 60).astype(int), 0, 119)
    e0, e1 = line_noise(r, 120, {16: 2.5, 4: 1.6}), line_noise(r, 120, {16: 2.5, 4: 1.6})
    m = np.clip(w / 2 + e0[idx] - u, 0, 1) * np.clip(w / 2 + e1[idx] + u, 0, 1) * np.clip(h / 2 - np.abs(t) + .5, 0, 1)
    rib = .022 * np.sin(u * 1.55 + noise(r, sh, 14) * 1.2) + .025 * grain(r, sh) + .03 * noise(r, sh, 30)
    c = rgb("#E6DBB9") * (1 + rib[..., None] - .10 * (np.abs(t) > h / 2 - 1.5)[..., None])
    return composite(col, a, c, m * .93)


def paper_rare():
    r = rng("paper rare")
    sh = (PH, PW)
    a, x, y = edges(r, 14, {200: .7, 12: .25})
    # tear-off tabs: nine blank strips, one already taken, a few bent
    top, end, n = 1024., 1066., 9
    left, right = 14., PW - 14.
    pitch = (right - left) / n
    i = np.clip(((x - left) / pitch).astype(int), 0, n - 1)
    drop = r.uniform(-5, 0, n)
    lean = r.uniform(-.05, .05, n)
    gone = 6
    body = y < top
    cx = left + (i + .5) * pitch + lean[i] * (y - top)
    tab = np.clip(pitch / 2 - 1.8 - np.abs(x - cx) + .5, 0, 1) * np.clip(end + drop[i] - y, 0, 1)
    stub = top + 7 + line_noise(r, PW, {14: 3, 4: 1.4})[None]
    tab = np.where(i == gone, np.clip(stub - y, 0, 1) * (np.abs(x - cx) < pitch / 2 - 1.8), tab)
    a = a * np.where(body, 1, tab)
    fold = .020 * np.tanh((y - PH * .5) / 3) * np.exp(-np.abs(y - PH * .5) / 46)     # once folded in half
    fold += .016 * np.tanh((x - PW * .5) / 3) * np.exp(-np.abs(x - PW * .5) / 40)
    v = limit(fold + grain(r, sh) * .009 + noise(r, sh, 200) * .008 + crumple(r, sh, 9) * .012)
    rim = np.minimum.reduce([x - 14, PW - 14 - x, y - 14])
    v = v - .07 * np.exp(-np.clip(rim, 0, None) / 7)
    v = v - np.where(body, 0, .05 * (1 + lean[i] * 12)) - .09 * np.exp(-np.abs(y - top) / 2.0) * (y > top - 6)
    col = rgb("#E3A08F") * (1 + v[..., None])
    for cx0, cy0, deg in ((31, 31, -45), (PW - 31, 31, 45), (28, 900, 0), (PW - 28, 900, 0)):
        w, h = (112, 40) if cy0 < 200 else (38, 40)
        dx = 0 if cy0 < 200 else (-6 if cx0 < 200 else 6)
        col, a = masking(r, col, a, cx0 + dx, cy0, w, h, deg + r.uniform(-4, 4))
    save_paper(col, a, "Rare")


def paper_unique():
    """Gloss-black vinyl decal: round corners, the top right one lifting, bubbles near the rim."""
    r = rng("paper unique")
    sh = (PH, PW)
    y, x = np.mgrid[0:PH, 0:PW].astype(np.float32)
    m0, rad = 10., 46.
    q = np.hypot(np.maximum(np.abs(x - PW / 2) - (PW / 2 - m0 - rad), 0),
                 np.maximum(np.abs(y - PH / 2) - (PH / 2 - m0 - rad), 0)) - rad
    a = np.clip(-q, 0, 1)
    v = noise(r, sh, 260) * .010 + noise(r, sh, 1.2) * .006
    add = np.zeros(sh, np.float32)
    # a wide soft reflection; kept far below what the text needs
    band = (x * .55 + y) / 1.14
    add += 3.0 * np.exp(-((band - 330) / 120) ** 2) + 2.0 * np.exp(-((band - 560) / 34) ** 2)
    add += 34 * np.exp(-((q + 3.2) / 1.5) ** 2) * (.45 + .55 * np.clip((PW - x + PH - y) / (PW + PH), 0, 1))
    # trapped air: small domes with a glint on the upper left and shade on the lower right
    for _ in range(26):
        side = r.integers(0, 4)
        t, d, s = r.uniform(.06, .94), r.uniform(12, 22), r.uniform(3.2, 7.0)
        bx, by = [(m0 + d, t * PH), (PW - m0 - d, t * PH), (t * PW, m0 + d), (t * PW, PH - m0 - d)][side]
        w = r.uniform(.8, 1.5)
        dx, dy = (x - bx) / s, (y - by) / (s * w)
        dd = np.hypot(dx, dy)
        dome = np.clip(1 - dd, 0, 1) ** .5
        add += dome * (-(dx + dy) * 26 + 5) + 62 * np.exp(-((dx + .38) ** 2 + (dy + .38) ** 2) / .035)
        add -= 7 * np.exp(-((dd - 1.12) / .13) ** 2)
    col = rgb("#16181A") * (1 + v[..., None]) + add[..., None] * np.array([1.0, .99, .95], np.float32)
    # lifted corner: cut along a slanted line, the flap folded back shows the pale adhesive side
    s = (PW - x + y) / np.sqrt(2)                      # distance from the top right corner along the diagonal
    along = (PW - x - y) / np.sqrt(2)
    fold = 46 + .0016 * along ** 2 * -1 + 1.2 * noise(r, sh, 40)
    a = np.where(s < fold, a * np.clip(s - fold + 1, 0, 1), a)
    ms = 2 * fold - s                                  # mirror the missing corner over the fold
    mx, my = PW - (ms * np.sqrt(2) + along * np.sqrt(2)) / 2, (ms * np.sqrt(2) - along * np.sqrt(2)) / 2
    qm = np.hypot(np.maximum(np.abs(mx - PW / 2) - (PW / 2 - m0 - rad), 0),
                  np.maximum(np.abs(my - PH / 2) - (PH / 2 - m0 - rad), 0)) - rad
    flap = np.clip(-qm, 0, 1) * np.clip(s - fold + 1, 0, 1)
    depth = np.clip((s - fold) / 26, 0, 1)
    shade = cv2.GaussianBlur(flap, (0, 0), 5) * (1 - flap)
    col = col * (1 - .55 * shade[..., None])
    back = rgb("#A9A494") * (.62 + .52 * np.sin(np.clip(depth, 0, 1) * 2.4) + .015 * noise(r, sh, 2))[..., None]
    col, a = composite(col, a, back, flap)
    save_paper(col, a, "Unique")


PAPERS = {"Common": paper_common, "Rare": paper_rare, "Unique": paper_unique}


# ---------------------------------------------------------------- check sheets
CARDS = {
    "C01": ("Giọng Vàng", "Ồn", "Common", "Thổi còi (T): zombie thường trong 25 m đuổi theo bạn 4 giây. Hồi 20 giây.",
            "Bạn thành mục tiêu thật."),
    "C02": ("Bắt Nhịp", "Ồn", "Rare", "Nói hoặc thổi còi: đồng đội trong 8 m bắn không nở tâm trong 3 giây.",
            "Tiếng của bạn vang xa gấp rưỡi."),
    "C03": ("Ném Vung", "Ồn", "Common", "Giữ F ném vung nồi 15 m, kêu leng keng 3 giây. Hồi 25 giây.",
            "Ném xong 1 giây không bắn được."),
    "C04": ("Chân Đất", "Im", "Common", "Đi và chạy không tiếng. Phát đầu vào zombie chưa thấy bạn: gấp đôi.",
            "Sóng loa đánh bạn đau gấp rưỡi."),
    "C05": ("Bịt Nòng", "Im", "Rare", "Tiếng súng của bạn chỉ còn vang 15 m.", "Đạn yếu đi từ nửa tầm cũ."),
    "C06": ("Nín Thở", "Im", "Common", "Ngồi yên 2 giây: zombie ngoài 4 m bỏ bạn.", "Không thổi còi được nữa."),
    "C07": ("Lưng Tựa Lưng", "Kề", "Common", "Có đồng đội sau lưng trong 2 m: chặn 1 đòn từ sau, mỗi 6 giây.",
            "Đứng một mình thì vô dụng."),
    "C08": ("Chuyền Băng", "Kề", "Common", "Nạp đạn cách đồng đội dưới 3 m: chỉ mất 60% thời gian.",
            "Người đó mất 5 viên dự trữ."),
    "C12": ("Cứ Để Tôi", "Liều", "Common", "Bạn hạ được zombie đặc biệt thì nó rơi nửa hộp đạn.",
            "Zombie đặc biệt luôn nhắm bạn."),
    "C13": ("Thợ Khóa", "Khéo", "Common", "Công tắc cổng và bộ đàm chỉ cần giữ 0,5 giây.",
            "Lúc bấm kêu to, vang 20 m."),
    "C14": ("Năm Viên Cuối", "Khéo", "Rare",
            "5 viên cuối băng: trúng thân tính như trúng đầu. Shotgun chỉ 2 viên cuối.", "Chỉ nạp được khi hết băng."),
    "C15": ("Đô-mi-nô", "Khéo", "Common", "Zombie bị đẩy sẽ xô khựng mọi con nó chạm phải.",
            "Đẩy hồi chậm hơn: 1,6 giây."),
    "D2": ("Góp Đạn", "Kề", "Common", "Nhặt hộp đạn: người nhặt được 50%, hai người gần nhất mỗi người 35%.",
           "Đi lẻ chỉ được một nửa."),
    "D5": ("Không Ai Ở Lại", "Liều", "Rare", "Có người gục: cứu chỉ 2,5 giây, cả đội nạp nhanh gấp rưỡi.",
           "Chỉ còn 25 giây để cứu."),
    "C09": ("Đỡ Hộ", "Kề", "Rare", "Nhận thay nửa sát thương cho người gần nhất trong 5 m. Mỗi lần đỡ hồi ngay đòn đẩy.",
            "Bạn mất máu thay."),
    "C10": ("Máu Nóng", "Liều", "Rare", "Dưới 30 máu: bắn trúng đầu không tốn viên đó.", "Không hồi được quá 60 máu."),
    "C11": ("Chưa Xong Đâu", "Liều", "Unique", "Gục vẫn dùng súng chính. Mỗi mạng thêm 1,5 giây chờ cứu.", "Cứu bạn mất 6 giây."),
    "C16": ("Đèn Soi", "Khéo", "Rare", "Soi đèn 1,5 giây vào zombie đặc biệt: chậm 40% trong 3 giây.",
            "Bật đèn thì bị thấy từ 40 m."),
    "D3": ("Mở Vội", "Khéo", "Common", "Cổng mở nhanh gấp đôi.", "Bầy ở cổng đông thêm 30%."),
    "D4": ("Kẻng Báo", "Ồn", "Rare", "Báo bầy trước 8 giây, kèm hướng.", "Bầy tới dày hơn."),
    "D6": ("Loa Mồi", "Ồn", "Rare", "Mỗi điểm giữ có một loa: bật lên hút zombie trong 35 m, 12 giây.", "Đợt sau đông thêm 20%."),
    "D7": ("Mối Quen", "Khéo", "Common", "Chặng sau có thêm 3 vật phẩm trong nhà khóa.", "Mỗi cửa mở gọi 4–6 zombie."),
    "D8": ("Xả Kho", "Liều", "Unique", "20 giây đầu mỗi điểm giữ, bắn không tốn đạn dự trữ.", "Bớt 2 hộp đạn mỗi chặng."),
    "D1": ("Chung Mâm", "Kề", "Common", "Ai dùng túi cứu thương cũng hồi 25 máu cho mọi người trong 4 m.",
           "Người dùng hồi 40, không phải 60."),
}


def font(name, px):
    return ImageFont.truetype(os.path.join(FONTS, name + ".ttf"), int(px))


def tint(name, ink, size):
    m = Image.open(os.path.join(OUT, f"T_Card_{name}.png")).resize(size, Image.LANCZOS)
    im = Image.new("RGBA", size, tuple(int(v) for v in rgb(ink)) + (255,))
    im.putalpha(m)
    return im


def mock(name, paper=None):
    """A whole card at twice the menu size: paper file + picture + live-text stand-in."""
    title, grp, rare, text, cost = CARDS[name]
    rare = paper or rare
    ink = INK[rare]
    sheet = Image.open(os.path.join(OUT, f"T_Card_Paper_{rare}.png")).convert("RGBA")
    face = tuple(int(v) for v in rgb({"Common": "#D9CBA3", "Rare": "#E3A08F", "Unique": "#16181A"}[rare]))
    top = Image.new("RGBA", sheet.size)
    d = ImageDraw.Draw(top)
    d.text((48, 66), grp, font=font("BarlowCondensed-SemiBold", 52), fill=ink, anchor="lm")
    n = {"Common": 1, "Rare": 2, "Unique": 3}[rare]
    word = {"Common": "THƯỜNG", "Rare": "HIẾM", "Unique": "ĐỘC"}[rare]
    x = 672
    for i in range(n):
        d.ellipse((x - 18 - i * 26, 58, x - 2 - i * 26, 74), fill=ink)
    d.text((x - 12 - n * 26, 66), word, font=font("BarlowCondensed-SemiBold", 40), fill=ink, anchor="rm")
    if rare == "Rare":
        o = tint(name, "#17405F", (624, 468))
        o.putalpha(o.getchannel("A").point(lambda v: int(v * .8)))
        top.alpha_composite(o, (56, 144))
    top.alpha_composite(tint(name, ink, (624, 468)), (48, 144))
    d.text((48, 676), title, font=font("BarlowCondensed-SemiBold", 88), fill=ink, anchor="lm")
    f, line, yy = font("BeVietnamPro-Regular", 42), "", 750
    for w in text.split() + [None]:
        if w is None or d.textlength((line + " " + w).strip(), font=f) > 624:
            d.text((48, yy), line, font=f, fill=ink)
            line, yy = "", yy + 54
        line = (line + " " + (w or "")).strip()
    d.rectangle((0, 936, 720, 1080), fill=ink)
    d.text((48, 1000), "GIÁ", font=font("BarlowCondensed-SemiBold", 56), fill=face, anchor="lm")
    d.text((138, 1002), cost, font=font("BeVietnamPro-Bold", 32), fill=face, anchor="lm")
    a = np.minimum(np.array(top.getchannel("A")), np.array(sheet.getchannel("A")))
    top.putalpha(Image.fromarray(a))
    sheet.alpha_composite(top)
    return sheet


def wall(w, h):
    r = rng("wall")
    v = noise(r, (h, w), 120) * 5 + noise(r, (h, w), 14) * 3 + noise(r, (h, w), 2) * 2
    return Image.fromarray(np.clip(rgb("#6F7568") + v[..., None], 0, 255).astype(np.uint8)).convert("RGBA")


def all_sheet(names):
    """Every picture together: large, then 72 px in both crops the HUD could use."""
    c, w, h = 6, 400, 300
    rows = -(-len(names) // c)
    s = Image.new("RGB", (c * (w + 16) + 16, rows * (h + 44) + 230), "#D9CBA3")
    d = ImageDraw.Draw(s)
    for i, n in enumerate(names):
        im = Image.new("RGBA", (W, H), "#D9CBA3")
        im.alpha_composite(tint(n, INK["Common"], (W, H)))
        x, y = 16 + i % c * (w + 16), 12 + i // c * (h + 44)
        s.paste(im.resize((w, h), Image.LANCZOS).convert("RGB"), (x, y))
        d.text((x, y + h + 18), f"{n}  {CARDS[n][0]}", font=font("BarlowCondensed-SemiBold", 28), fill=INK["Common"], anchor="lm")
        for j, box in enumerate(((128, 0, 896, 768), (192, 64, 832, 704))):
            s.paste(im.crop(box).resize((72, 72), Image.LANCZOS).convert("RGB"), (20 + i * 103, rows * (h + 44) + 30 + j * 96))
    s.save(os.path.join(OUT, "sheet_cards_24.png"))


def sheets(names):
    names = [n for n in names if n in CARDS]
    cols = 5
    rows = -(-len(names) // cols)
    s = wall(cols * 760 + 40, rows * 1130 + 40)
    for i, n in enumerate(names):
        s.alpha_composite(mock(n), (40 + i % cols * 760, 40 + i // cols * 1130))
    s = s.convert("RGB")
    s.save(os.path.join(OUT, "sheet_cards_2x.png"))
    s.resize((s.width // 2, s.height // 2), Image.LANCZOS).save(os.path.join(OUT, "sheet_cards_1x.png"))
    s = wall(3 * 760 + 40, 1170)
    for i, (n, q) in enumerate((("C13", "Common"), ("C14", "Rare"), ("C12", "Unique"))):
        s.alpha_composite(mock(n, q), (40 + i * 760, 40))
    s.convert("RGB").save(os.path.join(OUT, "sheet_papers.png"))
    # every picture at file size, on paper colour, and the 72 px thumbnail cropped the way the HUD does it
    g = Image.new("RGB", (2 * W + 20, -(-len(names) // 2) * (H + 20)), "#6F7568")
    t = Image.new("RGB", (len(names) * 92 + 20, 204), "#D9CBA3")
    for i, n in enumerate(names):
        im = Image.new("RGBA", (W, H), "#D9CBA3")
        im.alpha_composite(tint(n, INK["Common"], (W, H)))
        g.paste(im.convert("RGB"), (i % 2 * (W + 20), i // 2 * (H + 20)))
        sm = im.crop((128, 0, 896, 768)).resize((72, 72), Image.LANCZOS).convert("RGB")
        t.paste(sm, (20 + i * 92, 20))
        sm = im.crop((192, 64, 832, 704)).resize((72, 72), Image.LANCZOS).convert("RGB")
        t.paste(sm, (20 + i * 92, 112))
    g.save(os.path.join(OUT, "sheet_pictures.png"))
    t.save(os.path.join(OUT, "sheet_thumbs_72.png"))


PICTURES = {n: globals()[n.lower()] for n in ["C%02d" % i for i in range(1, 17)] + ["D%d" % i for i in range(1, 9)]}


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    want = sys.argv[1:] or list(PICTURES) + list(PAPERS) + ["sheet"]
    for n in want:
        if n in PICTURES:
            save_card(PICTURES[n](), n)
        if n in PAPERS:
            PAPERS[n]()
    if "sheet" in want:
        sheets(PICTURES)
    if "sheet" in want or "all" in want:
        all_sheet([n for n in PICTURES if os.path.exists(os.path.join(OUT, f"T_Card_{n}.png"))])
