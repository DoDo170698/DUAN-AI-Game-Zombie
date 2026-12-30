"""Textures of the survivors' gear, painted over the raw maps of tools/blender/survivor_gear.py.

    python -X utf8 -I tools/art/survivor_paint.py Nurse [--out <folder with Survivor_*>] [--size 1024]

Writes T_Survivor_<Name>_Gear_{BC,N,MOS}.png and their .meta files. MOS: metallic, occlusion, 0, smoothness.
"""
import argparse
import hashlib
import os
import re
import sys

import numpy as np
from scipy.spatial import cKDTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _look  # noqa: E402
import _paintlib as p  # noqa: E402
from _paintlib import fbm, mix, srgb, step  # noqa: E402

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
WORK = os.path.join(ROOT, ".tmp", "asset-work", "gear")
MID = {n: i + 1 for i, n in enumerate((
    "canvas", "leather", "nylon", "webbing", "metal", "rubber", "rope", "plastic", "blanket", "reflective", "vest", "patch",
    "sack", "cotton", "mat", "thermos", "tool", "glass", "steel", "strap"))}
DUST, MUD, BLOOD = srgb(142, 122, 98), srgb(74, 60, 46), srgb(66, 10, 8)
GREEN = srgb(20, 112, 62)

STYLE = {
    "Nurse": dict(nylon=(150, 30, 24), trim=(196, 196, 190), webbing=(34, 34, 36), strap=(42, 40, 42), blanket=((104, 116, 128), (150, 60, 52)), bottle=(176, 200, 210),
                  cap=(32, 84, 160), pouch=(196, 74, 22), dirt=1.0, blood=.35),
    "Doctor": dict(leather=(104, 62, 34), webbing=(66, 46, 32), rubber=(30, 34, 40), dirt=.8, blood=.45),
    "Worker": dict(vest=(176, 196, 34), binding=(196, 92, 22), rope=(202, 178, 128), webbing=(38, 40, 44), dirt=1.2, blood=.12),
    "Vendor": dict(sack=((214, 212, 204), (28, 62, 138), (168, 26, 30)), webbing=(36, 60, 118), mat=((198, 172, 108), (150, 34, 58), (44, 104, 66)), pouch=(38, 34, 34), dirt=1.0, blood=.1),
    "Mechanic": dict(nylon=(38, 60, 94), trim=(170, 172, 168), webbing=(30, 31, 34), strap=(38, 40, 44), rubber=(27, 27, 28), rag=(168, 156, 136), dirt=1.2, blood=.1, oil=.9),
    "Guard": dict(canvas=(92, 92, 58), leather=(74, 50, 34), webbing=(76, 74, 50), strap=(84, 84, 54), blanket=((58, 66, 48), (48, 54, 40)), dirt=1.15, blood=.15),
    # tools/blender/zombie_carried.py: a school bag, a market sack, a shoulder bag and an apron, none of them clean
    "Carried": dict(nylon=(48, 62, 96), trim=(150, 146, 132), strap=(40, 42, 50), sack=((186, 182, 168), (30, 56, 116), (140, 30, 30)), webbing=(38, 52, 96), leather=(58, 50, 44), canvas=(66, 60, 50),
                    apron=(150, 146, 132), dirt=1.9, blood=1.1),
}


class Gear:
    def __init__(self, name):
        folder = os.path.join(WORK, name)
        m = np.load(os.path.join(folder, "maps.npz"))
        low = np.load(os.path.join(folder, "low.npz"))
        self.name, self.style, self.low = name, STYLE[name], low
        self.names = [str(n) for n in low["names"]]
        self.density = float(low["density"])
        size = int(low["size"])
        ids, _, _ = _look.raster(low["uv"].reshape(-1, 2) * size, np.zeros(low["uv"].shape[0] * 3), np.arange(low["uv"].shape[0] * 3).reshape(-1, 3), size, size)
        # texels of the atlas whose ray met the high mesh; the others are filled from their neighbours
        cover = (ids >= 0).reshape(size, size)
        cover &= np.abs(m["position"]).max(2) > 1e-6
        cover &= m["normal"].max(2) > .05
        s = self.s = p.Sheet(cover)
        for key, name_ in (("src", "colour"), ("surf", "surface"), ("n", "normal"), ("pos", "position"), ("shape_n", "shape"), ("st", "st"), ("ao", "ao")):
            setattr(s, key, s.flat(m[name_]).astype(np.float32))          # one map in memory at a time
        s.piece = low["piece"][ids[s.at]] + 1
        s.mid = np.round(s.surf[:, 2] * 32).astype(int)
        s.n = s.n * 2 - 1
        s.n /= np.maximum(np.linalg.norm(s.n, axis=1, keepdims=True), 1e-6)
        s.ao = np.clip(s.ao[:, 0], 0, 1)
        n = len(s)
        self.colour = np.full((n, 3), .2, np.float32)
        self.rough = np.full(n, .8, np.float32)
        self.metal = np.zeros(n, np.float32)
        self.height = np.zeros(n, np.float32)       # metres, turned into normals at the end
        self.wear = np.ones(n, np.float32)          # how much the edges rub off
        self.curve = p.curvature(s, s.n, 2.2)

    def of(self, *kinds):
        return np.isin(self.s.mid, [MID[k] for k in kinds])

    def named(self, *names):
        ids = [i + 1 for i, n in enumerate(self.names) if any(n == x or n.startswith(x + "-") or n == x + "1" for x in names)]
        return np.isin(self.s.piece, ids)

    def pos(self, k):
        return self.s.pos[k]

    # ---- one function per material; k is the mask of its texels
    def nylon(self, k, base, trim, shine=.62, slack=1.0):
        """slack: how much the cloth of the bag folds; 1 for a half empty backpack."""
        s, pos = self.s, self.pos(k)
        l = p.lum(s.src[k])
        c = srgb(*base) * (1 + .18 * (fbm(pos, 9, 4, 3) - .5))[:, None]
        grain = np.clip(l / max(np.median(l), 1e-3), .4, 1.9)
        c = c * (.72 + .28 * grain)[:, None]
        light = step(l, .16, .30)
        c = mix(c, srgb(*trim) * .8, light)
        weave = p.plain_weave(pos[:, 0] + pos[:, 1], pos[:, 2], .0024)
        crest = p.ridges(pos * np.array([1, 1, .62], np.float32), 10.5, 3, 7)
        c = mix(c, c * 1.32 + .003, step(crest, .62, .95) * .45 * slack)
        self.height[k] += (weave - .5) * .00012 + (fbm(pos, 26, 3, 8) - .5) * .0016 + ((crest - .4) * .0062 + (fbm(pos, 7, 3, 9) - .5) * .013) * slack
        self.colour[k], self.rough[k] = c, shine + .16 * fbm(pos, 30, 3, 5) - .1 * light

    def rucksack(self, k, base):
        """Heavy cotton canvas, washed and faded. st says which part a texel is on (tools/art/rucksack.py): hems and their seams follow it."""
        pos, st = self.pos(k), self.s.st[k]
        part = np.floor(st[:, 0] / 10 + .5)
        x, y = st[:, 0] - part * 10, st[:, 1]
        w = p.plain_weave(pos[:, 0] + pos[:, 1], pos[:, 2], .0022)
        c = srgb(*base) * (.80 + .22 * w + .34 * (fbm(pos, 6, 4, 2) - .5))[:, None]
        faded = step(fbm(pos, 3.4, 3, 71), .42, .70) * step(self.s.shape_n[k][:, 2], -.5, .6)
        c = mix(c, c * np.array([1.30, 1.22, 1.08], np.float32) + .008, faded * .7)
        c = mix(c, c * np.array([.62, .64, .60], np.float32), step(pos[:, 2], pos[:, 2].min() + .075, pos[:, 2].min() + .01) * .7)      # what stood in puddles
        hem = np.full(len(x), 1.0, np.float32)
        for q in (1, 2, 3):                                 # flap, pocket, flap of a pocket: distance to the sewn edge
            m = part == q
            if m.any():
                half = np.quantile(np.abs(x[m]), .998)
                d = half - np.abs(x[m])
                hem[m] = np.minimum(d, y[m]) if q != 2 else np.minimum(d, np.quantile(np.abs(y[m]), .998) - np.abs(y[m]))
        seam = np.exp(-((hem - .0095) / .0012) ** 2) + np.exp(-((hem - .0035) / .0010) ** 2) * .7
        dash = (np.floor((pos[:, 0] + pos[:, 1] + pos[:, 2]) / .0034) % 2 < 1) & ((np.abs(hem - .0095) < .0008) | (np.abs(hem - .0035) < .0007))
        c = mix(c, c * .62, np.clip(seam, 0, 1) * .8)
        c = mix(c, c * 2.0 + .02, dash.astype(np.float32) * .8)
        c = mix(c, c * 1.22 + .006, step(hem, .0032, .0012) * .8)           # the hem itself is rubbed pale
        self.colour[k] = c
        self.rough[k] = .93
        self.height[k] += w * .00022 - np.clip(seam, 0, 1) * .0009 + (p.ridges(pos, 46, 2, 72) - .4) * .0012

    def leather(self, k, base):
        pos = self.pos(k)
        cells = p.ridges(pos, 210, 2, 4)
        c = srgb(*base) * (1 + .5 * (fbm(pos, 11, 4, 9) - .5))[:, None]
        self.colour[k] = c * (1 - .22 * cells)[:, None]
        self.rough[k] = .50 + .22 * fbm(pos, 40, 3, 3)
        self.height[k] += -cells * .00018 + (fbm(pos, 34, 3, 12) - .5) * .0012

    def webbing(self, k, base, pitch=.0034):
        s, pos, st = self.s, self.pos(k), self.s.st[k]
        w = p.webbing(st[:, 0], st[:, 1], pitch)
        c = srgb(*base) * (1 + .3 * (fbm(pos, 14, 3, 4) - .5))[:, None] * (.78 + .28 * w)[:, None]
        self.colour[k], self.rough[k] = c, .84 - .06 * w
        self.height[k] += w * .00016

    def strap(self, k, base, half=.026):
        """Padded shoulder strap: soft foam, two seams along the edges."""
        s, pos, st = self.s, self.pos(k), self.s.st[k]
        u = np.abs(st[:, 0])
        seam = np.exp(-((u - half * .74) / .0016) ** 2)
        dash = (np.floor(st[:, 1] / .0045) % 2 < 1) & (np.abs(u - half * .74) < .0009)
        w = p.plain_weave(st[:, 0], st[:, 1], .0026)
        c = srgb(*base) * (1 + .3 * (fbm(pos, 12, 3, 4) - .5))[:, None] * (.80 + .35 * w)[:, None]
        c = mix(c, c * 2.6 + .02, dash.astype(np.float32) * .7)
        self.colour[k] = c * (1 - .35 * seam)[:, None]
        self.rough[k] = .88
        self.height[k] += w * .00014 - seam * .0011 + (fbm(pos, 40, 2, 7) - .5) * .0009

    def plastic(self, k, base=(26, 26, 28), shine=.42):
        pos = self.pos(k)
        self.colour[k] = srgb(*base) * (1 + .3 * (fbm(pos, 60, 3, 4) - .5))[:, None]
        self.rough[k] = shine + .18 * fbm(pos, 90, 3, 2)

    def steel(self, k, base=(176, 178, 180)):
        pos = self.pos(k)
        self.colour[k] = srgb(*base) * (.8 + .3 * fbm(pos, 120, 3, 4))[:, None]
        self.rough[k], self.metal[k] = .28 + .25 * fbm(pos, 200, 2, 5), 1

    def source(self, k, tint=(1, 1, 1), gain=1.0, rough=0.0):
        s = self.s
        self.colour[k] = p.to_linear(s.src[k]) * np.array(tint, np.float32) * gain
        self.rough[k] = np.clip(s.surf[k][:, 0] + rough, .15, 1)
        self.metal[k] = s.surf[k][:, 1]

    def blanket(self, k, base, stripe, half=.15):
        s, pos, st = self.s, self.pos(k), self.s.st[k]
        u = np.abs(st[:, 0])
        c = srgb(*base) * (1 + .30 * (fbm(pos, 16, 4, 4) - .5))[:, None]
        bar = step(np.abs(u - half * .80), .009, .007) + step(np.abs(u - half * .66), .0045, .003)
        c = mix(c, srgb(*stripe), np.clip(bar, 0, 1) * .85)
        fuzz = fbm(pos, 420, 2, 5)
        self.colour[k] = c * (.72 + .56 * fuzz)[:, None]
        self.rough[k] = .97
        self.height[k] += (fuzz - .5) * .0010 + (fbm(pos, 60, 3, 9) - .5) * .0016

    def patch(self, k, half, wide=.30, long=.78):
        """White cross on green, sewn on."""
        st, pos = self.s.st[k] / half, self.pos(k)
        a = np.abs(st)
        ragged = (fbm(pos, 300, 2, 3) - .5) * .05
        cross = np.maximum(step(a[:, 0], wide / 1.0 + ragged + .03, wide + ragged - .03) * step(a[:, 1], long + ragged + .03, long + ragged - .03),
                           step(a[:, 1], wide + ragged + .03, wide + ragged - .03) * step(a[:, 0], long + ragged + .03, long + ragged - .03))
        rim = step(np.maximum(a[:, 0], a[:, 1]), .89, .92)
        thread = p.plain_weave(self.s.st[k][:, 0], self.s.st[k][:, 1], .0016)
        c = mix(GREEN, srgb(222, 222, 212), cross)
        c = mix(c, srgb(202, 204, 196), rim * .9)
        self.colour[k] = c * (.82 + .28 * thread)[:, None]
        self.rough[k] = .82
        self.height[k] += thread * .0003 + cross * .0004 + rim * .0007

    def cotton(self, k, base=(214, 212, 202)):
        """Armband: white cloth, a green cross on the outer side."""
        s, pos, st = self.s, self.pos(k), self.s.st[k]
        c = np.repeat(srgb(*base)[None], k.sum(), 0)
        out = np.abs(pos[:, 0])
        v0 = np.median(st[out > np.quantile(out, .985)][:, 1])
        a, b = np.abs(st[:, 0]), np.abs(st[:, 1] - v0)
        cross = np.maximum(step(a, .0095, .0082) * step(b, .0265, .0252), step(b, .0095, .0082) * step(a, .0265, .0252))
        c = mix(c, GREEN, cross)
        w = p.plain_weave(st[:, 0], st[:, 1], .0022)
        self.colour[k] = c * (.80 + .26 * w)[:, None]
        self.rough[k] = .93
        self.height[k] += w * .0002 + (p.ridges(pos * np.array([1, 1, 3], np.float32), 16, 2, 7) - .4) * .0016

    def bottle(self, k, base, cap):
        st, pos = self.s.st[k], self.pos(k)
        top = step(st[:, 1], .225, .229)
        z = st[:, 1]
        water = step(z, .115, .112)
        c = mix(srgb(*base) * .62, srgb(*base) * np.array([.42, .55, .60], np.float32), water)
        c = mix(c, srgb(*cap), top)
        self.colour[k], self.rough[k] = c, mix(.16, .42, top) + .12 * fbm(pos, 80, 3, 3)
        self.height[k] += np.sin(st[:, 0] * 2 * np.pi / .012) * .0002 * top

    def rim(self, k, name):
        """Distance of texels k to the open edges of a piece, in metres."""
        low = self.low
        tri = low["tri"][low["piece"] == self.names.index(name)]
        _, inv = np.unique(np.round(low["co"] * 2e4).astype(np.int64), axis=0, return_inverse=True)
        t = inv.ravel()[tri]
        e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
        raw = np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]])
        _, first, count = np.unique(e, axis=0, return_index=True, return_counts=True)
        a, b = low["co"][raw[first[count == 1]]].transpose(1, 0, 2)
        pts = np.concatenate([a * (1 - x) + b * x for x in np.linspace(0, 1, 12)])
        return cKDTree(pts).query(self.pos(k))[0].astype(np.float32)

    def vest(self, k, base, binding):
        """Road worker's vest: polyester knit, silver tape around the belly and over both shoulders, a zip, bound edges."""
        pos = self.pos(k)
        x, y, z = pos.T
        z0, z1 = z.min(), z.max()
        knit = .5 + .5 * np.sin(x * 2 * np.pi / .0030) * np.sin(z * 2 * np.pi / .0042)
        worn = fbm(pos, 7, 4, 3)
        c = srgb(*base) * (.80 + .30 * worn + .10 * knit)[:, None]
        c = mix(c, c * np.array([1.05, .92, .80], np.float32), step(fbm(pos, 3, 4, 13), .45, .70))
        tape = np.maximum.reduce([step(np.abs(z - (z0 + h)), .0262, .0250) for h in (.095, .235)])
        up = step(np.abs(np.abs(x) - .130), .0262, .0250) * step(z, z0 + .235, z0 + .240)
        tape = np.maximum(tape, up)
        edge = np.maximum.reduce([np.exp(-((np.abs(z - (z0 + h)) - .0225) / .0008) ** 2) for h in (.095, .235)]) + np.exp(-((np.abs(np.abs(x) - .130) - .0225) / .0008) ** 2) * up
        bead = fbm(pos, 900, 1, 5)
        cracked = p.ridges(pos, 70, 3, 6)
        silver = srgb(188, 192, 192) * (.72 + .28 * bead + .16 * worn)[:, None] * (1 - .35 * step(cracked, .72, .9))[:, None]
        c = mix(c, silver, tape)
        c = c * (1 - .4 * np.clip(edge, 0, 1) * (np.sin((x + z + y) * 2 * np.pi / .005) > 0))[:, None]
        front = step(-self.s.shape_n[k][:, 1], .1, .4)
        zipper = step(np.abs(x), .0085, .0075) * front
        c = mix(c, srgb(30, 30, 32) * (.7 + .6 * (np.sin(z * 2 * np.pi / .003) > 0))[:, None], zipper)
        d = self.rim(k, "vest")
        bind = step(d, .021, .0195)
        c = mix(c, srgb(*binding) * (.75 + .4 * worn)[:, None], bind)
        self.colour[k] = c
        self.rough[k] = mix(mix(.86, .36, tape), .80, np.maximum(bind, zipper))
        folds = p.ridges(pos * np.array([1, 1, .55], np.float32), 15, 2, 7)
        self.height[k] += knit * .00012 + tape * .0006 + bind * .0009 + (folds - .4) * .0036 * (1 - .4 * tape) + (fbm(pos, 11, 3, 8) - .5) * .007

    def rope_(self, k, base):
        """Three-strand laid rope; the strands themselves are in the baked normals."""
        pos = self.pos(k)
        hair = fbm(pos, 520, 2, 5)
        self.colour[k] = srgb(*base) * (.62 + .45 * hair + .25 * (fbm(pos, 12, 3, 4) - .5))[:, None]
        self.rough[k] = .96
        self.height[k] += (hair - .5) * .0007

    def sack(self, k, base, blue, red):
        """Woven plastic market bag: white with blue and red bars both ways."""
        st, pos = self.s.st[k], self.pos(k)
        c = np.repeat(srgb(*base)[None], k.sum(), 0)
        for v, n in ((st[:, 0], .110), (st[:, 1], .100)):
            f = (v / n) % 1
            bar = lambda a, w: step(np.abs((f - a + .5) % 1 - .5) * n, w / 2 + .0006, w / 2 - .0006)
            c = mix(c, c * srgb(*blue) / srgb(*base), bar(.25, .021) * .92)
            c = mix(c, c * srgb(*blue) / srgb(*base), bar(.46, .004) * .85)
            c = mix(c, c * srgb(*red) / srgb(*base), bar(.70, .013) * .92)
        ribbon = p.plain_weave(st[:, 0], st[:, 1], .0026)
        c *= (.80 + .26 * ribbon + .16 * (fbm(pos, 9, 4, 4) - .5))[:, None]
        self.colour[k] = c
        self.rough[k] = .52 + .22 * fbm(pos, 35, 3, 6)
        folds = p.ridges(pos * np.array([1, 1, .6], np.float32), 13, 3, 7)
        self.height[k] += ribbon * .0002 + (folds - .4) * .0062 + (fbm(pos, 9, 3, 8) - .5) * .012

    def mat(self, k, base, red, green):
        """Rolled sedge mat: straws side by side, dyed bars near both ends."""
        st, pos = self.s.st[k], self.pos(k)
        straw = .5 + .5 * np.sin(st[:, 1] * 2 * np.pi / .0034)
        each = p.value3(np.c_[np.floor(st[:, 1] / .0034), st[:, 0] * 8, np.zeros(len(st))].astype(np.float32), 5)
        c = srgb(*base) * (.62 + .30 * straw + .40 * (each - .3))[:, None]
        u = np.abs(st[:, 0])
        for at, wide, dye in ((.185, .018, red), (.158, .006, green), (.092, .010, red), (.075, .004, green)):
            c = mix(c, srgb(*dye) * (.6 + .5 * straw)[:, None], step(np.abs(u - at), wide / 2 + .001, wide / 2 - .001) * (.55 + .4 * each))
        thread = np.exp(-(((st[:, 0] / .028) % 1 - .5) * .028 / .0010) ** 2)
        self.colour[k] = c * (1 - .35 * thread)[:, None]
        self.rough[k] = .74 + .1 * each
        self.height[k] += straw * .0007 - thread * .0006

    def rubber(self, k, base):
        """Inner tube of a motorbike: moulded lines, white bloom, patches of dirt."""
        st, pos = self.s.st[k], self.pos(k)
        line = np.exp(-(((st[:, 0] / .0195) % 1 - .5) * .0195 / .0007) ** 2)
        bloom = step(fbm(pos, 26, 4, 5), .46, .72)
        self.colour[k] = mix(srgb(*base) * (.8 + .5 * fbm(pos, 40, 3, 4))[:, None], srgb(112, 108, 102), bloom * .32)
        self.rough[k] = .56 + .28 * bloom
        self.height[k] += line * .0006 + (fbm(pos, 30, 2, 6) - .5) * .0008

    def rag(self, k, base):
        """Torn cotton, soaked with old oil."""
        st, pos = self.s.st[k], self.pos(k)
        w = p.plain_weave(pos[:, 0] + pos[:, 1], pos[:, 2], .0028)
        c = srgb(*base) * (.74 + .3 * w)[:, None]
        bar = step(np.abs(((pos[:, 0] * 1.0) / .030) % 1 - .5) * .030, .0022, .0014)
        c = mix(c, srgb(128, 30, 28), bar * .55)
        oil = step(fbm(pos, 18, 4, 6), .40, .62)
        self.colour[k] = mix(c, c * np.array([.16, .13, .10], np.float32), oil * .88)
        self.rough[k] = mix(.95, .58, oil)
        self.height[k] += w * .0002 + (p.ridges(pos * np.array([1, 1, .3], np.float32), 34, 2, 9) - .4) * .0022

    def apron(self, k, base):
        """Heavy cotton with a pocket, wiped with bloody hands for weeks before the outbreak and since."""
        st, pos = self.s.st[k], self.pos(k)
        w = p.twill(st[:, 0], st[:, 1], .0030)
        c = srgb(*base) * (.80 + .22 * w + .22 * (fbm(pos, 8, 4, 4) - .5))[:, None]
        stripe = step(np.abs((st[:, 0] / .030) % 1 - .5) * .030, .0030, .0022)
        c = mix(c, srgb(60, 74, 96), stripe * .55)
        d = np.maximum(np.abs(st[:, 0]) - .095, np.abs(st[:, 1] - .30) - .075)            # the pocket, a sewn-on rectangle
        seam = np.exp(-(d / .0012) ** 2)
        smear = step(fbm(pos * np.array([1, 1, .45], np.float32), 15, 4, 81) + .30 * np.exp(-((st[:, 1] - .24) / .12) ** 2), .60, .82)
        c = mix(c, BLOOD * 1.3, smear * .80)
        self.colour[k] = c * (1 - .45 * seam)[:, None]
        self.rough[k] = mix(.92, .62, smear)
        folds = p.ridges(pos * np.array([1, 1, .35], np.float32), 13, 3, 82)
        self.height[k] += w * .00016 - seam * .0010 + (d < 0) * .0006 + (folds - .4) * .0050

    # ---- the whole kit
    def weather(self):
        s, d = self.s, self.style.get("dirt", 1.0)
        pos, up = s.pos, s.shape_n[:, 2]
        soft = s.blur(s.ao, 6)
        # rubbed edges: paler, on cloth and leather alike
        edge = step(self.curve, .10, .55) * step(fbm(pos, 55, 3, 21), .38, .62) * self.wear
        self.colour = mix(self.colour, self.colour * 1.5 + .035, edge * .55)
        # grime sits where parts meet
        grime = step(soft, .80, .30) * (.55 + .9 * fbm(pos, 22, 4, 22)) * d
        self.colour = mix(self.colour, self.colour * .34 + MUD * .10, np.clip(grime, 0, 1) * .62)
        crease = step(-self.curve, .10, .60)
        self.colour = mix(self.colour, self.colour * .45, crease * .5)
        # dust from above, dirt from below
        big = fbm(pos, 4.5, 5, 23)
        dust = step(up, .15, .85) * step(big, .40, .66) * .30 + step(big, .50, .85) * .10
        dust *= .35 + .65 * step(p.lum(self.colour), .015, .10)      # a little of it already turns black things brown
        self.colour = mix(self.colour, DUST * (.6 + .8 * fbm(pos, 150, 2, 24))[:, None], np.clip(dust * d, 0, .45))
        self.rough = mix(self.rough, .95, np.clip(dust * d * 1.3, 0, .8))
        stain = step(fbm(pos + 3.1, 7, 5, 25), .60, .72)
        self.colour = mix(self.colour, self.colour * np.array([.50, .46, .42], np.float32), stain * .55 * d)
        blood = self.style.get("blood", 0)
        if blood:
            zone = step(fbm(pos + 7.7, 3.2, 3, 26), .52, .70)
            spots = np.maximum(p.drops(pos, 26, 31, (.05, .30), .30), p.drops(pos, 70, 41, (.05, .30), .35)) * zone
            self.colour = mix(self.colour, BLOOD * (.7 + .6 * fbm(pos, 90, 2, 27))[:, None], np.clip(spots * blood * 2, 0, .9))
            self.rough = mix(self.rough, .55, spots * blood)

    def save(self, stem, size):
        s = self.s
        s.height = self.height
        n = p.add_height(s.n, s.slope(self.height, self.density))
        ao = np.clip(s.ao, 0, 1)
        colour = self.colour * (.38 + .62 * ao ** .8)[:, None]
        p.save_set(stem, s, np.clip(colour, .0015, .9), n, self.metal, ao, np.clip(1 - self.rough, .02, .9), size)


def nurse(t):
    y = t.style
    t.nylon(t.named("pack"), y["nylon"], y["trim"])
    t.nylon(t.named("pouch") & t.of("nylon"), y["pouch"], (70, 72, 70), slack=.35)
    t.source(t.named("pouch") & t.of("metal"), gain=.7)
    t.blanket(t.named("blanket"), *y["blanket"], half=.165)
    t.webbing(t.of("webbing"), y["webbing"])
    t.strap(t.of("strap"), y["strap"])
    t.plastic(t.of("plastic"))
    t.patch(t.named("patch"), .046)
    t.patch(t.named("patch_small"), .020)
    t.cotton(t.of("cotton"))
    t.bottle(t.of("thermos"), y["bottle"], y["cap"])
    band(t, t.named("pack"), .47, .030)


def band(t, k, share, wide, colour=(186, 190, 188)):
    """A sewn-on silver band around a bag at `share` of its height."""
    pos = t.pos(k)
    z0, z1 = pos[:, 2].min(), pos[:, 2].max()
    d = np.abs(pos[:, 2] - (z0 + share * (z1 - z0)))
    on = step(d, wide / 2 + .0008, wide / 2 - .0008)
    weave = p.plain_weave(pos[:, 0] + pos[:, 1], pos[:, 2], .003)
    t.colour[k] = mix(t.colour[k], srgb(*colour) * (.8 + .25 * weave)[:, None] * (.75 + .4 * fbm(pos, 30, 4, 51))[:, None], on * .94)
    t.rough[k] = mix(t.rough[k], .34, on)
    t.height[k] += on * .0007


def guard(t):
    y = t.style
    t.rucksack(t.of("canvas") & t.named("pack"), y["canvas"])
    t.steel(t.of("steel"), (136, 130, 112))
    t.leather(t.of("leather"), y["leather"])
    t.strap(t.of("strap"), y["strap"])
    t.webbing(t.of("webbing"), y["webbing"])
    t.plastic(t.of("plastic") & ~t.named("canteen"))
    t.source(t.named("canteen"), tint=(.80, .84, .62), gain=.62, rough=.18)
    t.metal[t.named("canteen")] *= .2
    t.blanket(t.named("poncho"), *y["blanket"], half=.20)
    t.rough[t.named("poncho")] = .62


def doctor(t):
    y = t.style
    k = t.named("bag")
    t.leather(k, y["leather"])
    src, surf = p.lum(t.s.src[k]), t.s.surf[k]
    iron = step(surf[:, 1], .55, .75)                    # buckles and rings of the source
    thread = step(src, .45, .65) * (1 - iron)
    black = step(p.lum(t.s.src[k]), .13, .15) * step(src, .30, .24) * (1 - iron)      # zips and clips of the source
    t.colour[k] = mix(t.colour[k], srgb(46, 34, 28), black * .7)
    t.colour[k] = mix(t.colour[k], srgb(196, 170, 128), thread * .8)
    t.colour[k] = mix(t.colour[k], srgb(150, 140, 118), iron)
    t.metal[k], t.rough[k] = iron, mix(t.rough[k], .38, iron)
    t.webbing(t.of("webbing"), y["webbing"])
    t.plastic(t.of("rubber"), y["rubber"], .36)
    t.steel(t.of("steel"))
    t.wear[t.of("rubber", "steel")] = .15


def radio(t):
    """The downloaded radio with its own colours, a little less black."""
    k = t.named("radio")
    t.source(k, gain=1.25, rough=.08)
    t.colour[k] += .006


def worker(t):
    y = t.style
    t.vest(t.of("vest"), y["vest"], y["binding"])
    t.rope_(t.of("rope"), y["rope"])
    t.webbing(t.of("webbing"), y["webbing"])
    k = t.named("crowbar")                                  # black forged steel, bright only where it is rubbed
    t.source(k, tint=(.80, .92, 1.10), gain=.34, rough=.10)
    radio(t)


def vendor(t):
    y = t.style
    t.sack(t.of("sack"), *y["sack"])
    t.webbing(t.of("webbing"), y["webbing"])
    t.mat(t.of("mat"), *y["mat"])
    t.rope_(t.of("rope"), (150, 44, 40))
    k = t.named("thermos")                                 # faded turquoise, the cup and the handle stay grey
    t.source(k, gain=.85, rough=.05)
    grey = p.lum(t.colour[k])
    t.colour[k] = mix(t.colour[k], srgb(66, 142, 134) * (.35 + .65 * np.clip(grey / max(np.median(grey), 1e-3), .2, 1.6))[:, None], step(grey, .05, .12) * .92)
    t.nylon(t.named("pouch") & t.of("nylon"), y["pouch"], (120, 118, 112), shine=.5, slack=.35)
    t.plastic(t.of("plastic"))


def mechanic(t):
    y = t.style
    t.nylon(t.named("pack") & t.of("nylon"), y["nylon"], y["trim"])
    t.plastic(t.of("plastic") & ~t.named("headlamp"))
    t.webbing(t.of("webbing"), y["webbing"])
    t.strap(t.of("strap"), y["strap"])
    t.rubber(t.of("rubber") & ~t.named("headlamp"), y["rubber"])
    wrench(t, t.named("wrench"))
    k = t.named("headlamp") & ~t.of("webbing")
    t.source(k, gain=1.3, rough=.06)
    t.colour[k] += .008
    t.colour[t.of("glass")], t.rough[t.of("glass")] = srgb(214, 218, 210), .08
    t.rag(t.of("cotton"), y["rag"])
    band(t, t.named("pack"), .30, .022)


def wrench(t, k):
    """Grey jaws, a handle with red enamel that is chipped down to the steel."""
    t.source(k, gain=.80, rough=.06)
    pos = t.pos(k)
    z, own = pos[:, 2], p.lum(t.colour[k])
    red = step(z, z.max() - .128, z.max() - .134) * step(fbm(pos, 85, 4, 61) + .25 * np.clip(t.curve[k], 0, 1), .70, .60)
    t.colour[k] = mix(t.colour[k], srgb(158, 30, 20) * (.55 + .45 * np.clip(own / np.median(own), .3, 1.6))[:, None], red)
    t.metal[k], t.rough[k] = t.metal[k] * (1 - red), mix(t.rough[k], .40, red)
    t.wear[k] = .3


def carried(t):
    y = t.style
    t.nylon(t.named("pack"), y["nylon"], y["trim"])
    t.strap(t.of("strap"), y["strap"], half=.018)
    t.sack(t.of("sack"), *y["sack"])
    t.webbing(t.of("webbing"), y["webbing"])
    t.leather(t.named("bag"), y["leather"])
    t.webbing(t.of("canvas"), y["canvas"])
    t.apron(t.named("apron"), y["apron"])


PAINT = {"Carried": carried, "Worker": worker, "Nurse": nurse, "Doctor": doctor, "Guard": guard, "Vendor": vendor, "Mechanic": mechanic}


def meta(path, kind):
    """The .meta of a texture the game does not have yet: settings of a body map, an own GUID that stays the same every time."""
    rel = "Art/Characters/" + ("Zombies/" if "Zombie_" in os.path.basename(path) else "Survivors/") + "/".join(path.replace("\\", "/").split("/")[-2:])
    survivors = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Survivors")
    if os.path.exists(os.path.join(ROOT, "Assets", "GameZombie", rel) + ".meta"):
        return
    with open(os.path.join(survivors, "Survivor_Mechanic", f"T_Survivor_Mechanic_{kind}.png.meta"), encoding="utf-8") as f:
        text = f.read()
    text = re.sub(r"(?m)^guid: .*$", "guid: " + hashlib.md5(("GameZombie/run/" + rel).encode()).hexdigest(), text)
    with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("name")
    a.add_argument("--out", default=os.path.join(ROOT, ".tmp", "v07", "people", "out", "Assets", "GameZombie", "Art", "Characters", "Survivors"))
    a.add_argument("--size", type=int, default=1024)
    a = a.parse_args()
    t = Gear(a.name)
    PAINT[a.name](t)
    t.weather()
    folder, stem = os.path.join(a.out, f"Survivor_{a.name}"), f"T_Survivor_{a.name}_Gear"
    if a.name == "Carried":
        folder, stem = os.path.join(os.path.dirname(os.path.abspath(a.out)), "Zombies", "Headwear"), "T_Zombie_Carried"
    os.makedirs(folder, exist_ok=True)
    t.save(os.path.join(folder, stem), a.size)
    for kind in ("BC", "N", "MOS"):
        meta(os.path.join(folder, f"{stem}_{kind}.png"), kind)
    print("PAINT OK", a.name, len(t.s), "texels", round(t.density), "px/m, peak", p.peak(), "MB")


if __name__ == "__main__":
    main()
