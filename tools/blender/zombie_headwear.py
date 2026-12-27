"""Headwear for the zombie bodies: motorbike half helmet (three paints), torn leaf hat, bucket hat, cloth mask.

    python -I tools/blender/zombie_headwear_textures.py .tmp/asset-staging/processed/zombies/_headwear
    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/zombie_headwear.py -- build [item filter]
    ... -- preview          four bodies wearing every item

Every item is fitted to every body: one FBX per pair with that body's own skeleton and rest pose, both LODs, all weight
on the head bone. Work space: Blender Z up, the face looks along -Y, metres.
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _lodlib as lib  # noqa: E402
import zombie_lod_build as body_build  # noqa: E402
from zombie_headwear_textures import CELLS, SIZE, STEP  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ZOMBIES = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "zombies")
OUT = os.path.join(ZOMBIES, "_headwear")
SHOTS = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "previews", "headwear")
UNITY = "Assets/GameZombie/Art/Characters/Zombies/Headwear"
BODIES = ["Female_Adult_01", "Female_Adult_05", "Male_Adult_01", "Male_Adult_05"]
ITEMS = ["Helmet_Red", "Helmet_Blue", "Helmet_Black", "NonLa", "BucketHat", "Mask"]
HIT_RADIUS = 0.16                      # 04-game-design.md, headHitRadius
TRIS = (500, 160)


def cell(name, u, v, k=0):
    """u right, v up, both 0..1, to atlas UV."""
    x, y, w, h = CELLS[name]
    return (x + k * STEP + 2 + (w - 4) * u) / SIZE, 1 - (y + h - 2 - (h - 4) * v) / SIZE


def polar(name, f, a, k=0):
    """f 0 centre..1 edge, a angle from the front, clockwise seen from above."""
    return cell(name, .5 + .48 * f * math.sin(a), .5 + .48 * f * math.cos(a), k)


class Mesh:
    def __init__(self):
        self.v, self.f, self.uv = [], [], []

    def grid(self, rows, uv, closed=False, both=0.0, flip=False):
        """rows of points; uv(row, column) -> UV. Front side: row direction x column direction. both: gap to a back side."""
        m, n = len(rows), len(rows[0])
        base = len(self.v)
        self.v += [Vector(p) for r in rows for p in r]
        quads = []
        for j in range(m - 1):
            for i in range(n if closed else n - 1):
                k = (i + 1) % n
                q = [(j, i, i), (j + 1, i, i), (j + 1, k, i + 1), (j, k, i + 1)]
                co = [self.v[base + a * n + b] for a, b, _ in q]
                q = [x for x, p, prev in zip(q, co, co[-1:] + co[:-1]) if (p - prev).length > 1e-6]
                if len(q) >= 3:
                    quads.append(q[::-1] if flip else q)
        for q in quads:
            self.f.append([base + a * n + b for a, b, _ in q]); self.uv.append([uv(a, c) for a, _, c in q])
        if both:
            normal = [Vector() for _ in range(m * n)]
            for q in quads:
                co = [self.v[base + a * n + b] for a, b, _ in q]
                e = (co[1] - co[0]).cross(co[-1] - co[0])
                for a, b, _ in q:
                    normal[a * n + b] += e
            second = len(self.v)
            self.v += [self.v[base + i] - (normal[i].normalized() * both if normal[i].length > 0 else Vector()) for i in range(m * n)]
            for q in quads:
                self.f.append([second + a * n + b for a, b, _ in q][::-1]); self.uv.append([uv(a, c) for a, _, c in q][::-1])

    def box(self, m, size, name):
        x, y, z = (s / 2 for s in size)
        p = [m @ Vector((sx * x, sy * y, sz * z)) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
        b = len(self.v); self.v += p
        for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            self.f.append([b + i for i in q]); self.uv.append([cell(name, *c) for c in ((0, 0), (1, 0), (1, 1), (0, 1))])

    @property
    def tris(self):
        return sum(len(f) - 2 for f in self.f)


class Head:
    """Measured from LOD0 of the exported body: skin and solid hair, loose hair cards, landmarks."""

    def __init__(self, name):
        self.name = name
        folder = os.path.join(ZOMBIES, name)
        self.report = lib.load_report(os.path.join(folder, f"MS_{name}.json"))
        self.bone = self.report["head"]["boneName"]
        obs = lib.import_model(os.path.join(folder, f"MS_{name}.fbx"))
        bpy.context.view_layer.update()
        self.arm = next(o for o in obs if o.type == "ARMATURE")
        self.meshes = sorted((o for o in obs if o.type == "MESH"), key=lambda o: o.name)
        me, m = self.meshes[0].data, self.meshes[0].matrix_world
        self.co = [m @ v.co for v in me.vertices]
        img = bpy.data.images.load(os.path.join(folder, f"T_{name}_Mask.png"))
        w, h = img.size
        px = np.empty(w * h * img.channels, np.float32); img.pixels.foreach_get(px); px = px.reshape(h, w, img.channels)
        uv = me.uv_layers[0].data
        kinds = {0: [], 1: [], 2: []}
        for p in me.polygons:
            c = np.mean([uv[i].uv for i in p.loop_indices], axis=0)
            kinds[int(np.argmax(px[min(h - 1, int(c[1] % 1 * h)), min(w - 1, int(c[0] % 1 * w)), :3]))].append(tuple(p.vertices))
        bpy.data.images.remove(img)
        self.skin = BVHTree.FromPolygons(self.co, kinds[0])
        self.all = BVHTree.FromPolygons(self.co, kinds[0] + kinds[2])
        self.solid = [self.co[i] for i in {i for f in kinds[0] for i in f}]
        self.cards = [self.co[i] for i in {i for f in kinds[2] for i in f}]
        mid = lambda faces: [sum((self.co[i] for i in f), Vector()) / len(f) for f in faces]
        self.probe = {"skin": self.solid + mid(kinds[0]), "hair": self.cards + mid(kinds[2])}
        top = max(p.z for p in self.solid)
        front = lambda z: (lambda r: r[0].y if r[0] else 9)(self.skin.ray_cast(Vector((0, -1, z)), Vector((0, 1, 0)), 1.2))
        zs = np.arange(top - .29, top - .07, .002); ys = np.array([front(z) for z in zs])
        nose = int(np.argmin(np.where((zs > top - .20) & (zs < top - .09), ys, 9)))
        self.nose = Vector((0, ys[nose], zs[nose]))
        low = nose                                  # chin: going down, the profile falls back by more than 2.5 cm
        while low > 0 and ys[low - 1] < self.nose.y + .055:
            low -= 1
        self.chin = Vector((0, ys[low], zs[low]))
        self.H = top - self.chin.z
        self.top = top
        back = lambda z: self.skin.ray_cast(Vector((0, 1, z)), Vector((0, -1, 0)), 1.2)[0].y
        self.back = back(self.chin.z + .62 * self.H)
        self.c = Vector((0, (front(self.chin.z + .62 * self.H) + self.back) / 2, self.chin.z + .56 * self.H))
        self.front = front
        print(f"HEAD {name} top {top:.3f} nose {self.nose.z:.3f}/{self.nose.y:.3f} chin {self.chin.z:.3f}/{self.chin.y:.3f} H {self.H:.3f} "
              f"back {self.back:.3f} centre {self.c.y:.3f},{self.c.z:.3f} bone {self.report['head']['boneHeight']}")

    def at(self, f):
        return self.chin.z + f * self.H

    def frame(self, f_front, f_back):
        """Plane through a height on the forehead and one at the back of the head; matrix with X side, Y forward, Z up."""
        a, b = Vector((0, self.front(self.at(f_front)), self.at(f_front))), Vector((0, self.back, self.at(f_back)))
        ahead = (a - b).normalized(); up = Vector((1, 0, 0)).cross(ahead); side = ahead.cross(up)
        up = -up if up.z < 0 else up
        side = ahead.cross(up)
        o = (a + b) / 2
        return Matrix(((side.x, ahead.x, up.x, o.x), (side.y, ahead.y, up.y, o.y), (side.z, ahead.z, up.z, o.z), (0, 0, 0, 1)))


def fit_dome(head, m, power, skin_gap, hair_poke, tail):
    """Smallest superellipsoid above the plane z = 0 of m that holds the skull and all but hair_poke of the loose hair."""
    inv = m.inverted()
    near = lambda p: p.z > 0 and abs(p.x) < .15 and -tail < p.y < .15
    skin = [p for p in (inv @ q for q in head.solid) if near(p)]
    hair = [p for p in (inv @ q for q in head.cards) if near(p)]
    low = [p for p in skin if p.z < .05]
    a, y0, y1 = max(abs(p.x) for p in low), min(p.y for p in low), max(p.y for p in low)
    b, cy, c = (y1 - y0) / 2, (y0 + y1) / 2, max(p.z for p in skin)

    def value(p):
        return ((abs(p.x) / a) ** power + (abs(p.y - cy) / b) ** power + (abs(p.z) / c) ** power) ** (1 / power)
    k = 1.0
    for pts, gap in ((skin, skin_gap), (hair, -hair_poke)):
        for p in pts:
            r = math.sqrt(p.x ** 2 + (p.y - cy) ** 2 + p.z ** 2)
            k = max(k, value(p) * (r + gap) / r)
    return a * k, b * k, c * k, cy


def dome_point(d, e, t, power, grow=0.0):
    """e: elevation 0..pi/2, t: angle from the front towards +X."""
    a, b, c, cy = d
    x, y, z = math.cos(e) * math.sin(t), math.cos(e) * math.cos(t), math.sin(e)
    r = 1 / ((abs(x) / (a + grow)) ** power + (abs(y) / (b + grow)) ** power + (abs(z) / (c + grow)) ** power) ** (1 / power)
    return Vector((x * r, y * r + cy, z * r))


def ribbon(mesh, points, across, width, both=.0015, name="strap", length=1.0):
    rows = [[p - across * width / 2, p + across * width / 2] for p in points]
    n = len(rows) - 1
    mesh.grid(rows, lambda r, k: cell(name, length * r / n, .1 + .8 * k), both=both)


def outside(head, p, gap, tree=None):
    """Moves p sideways (X) until it lies outside the head."""
    s = 1 if p.x > 0 else -1
    hit = (tree or head.skin).ray_cast(Vector((s * .4, p.y, p.z)), Vector((-s, 0, 0)), .4)[0]
    return Vector((s * max(abs(p.x), abs(hit.x) + gap), p.y, p.z)) if hit and abs(hit.x) < .13 else p


# --- items ------------------------------------------------------------------------------------

def helmet(head, lod, k):
    ponytail = head.name == "Female_Adult_01"
    m = head.frame(.70, .80) if ponytail else head.frame(.70, .52)
    d = fit_dome(head, m, 2.35, .004, .006, .125)
    thick, seg = .011, (24, 14)[lod]
    levels = ((0, .20, .42, .66, .86, 1), (0, .42, .78, 1))[lod]
    rng = random.Random(5)
    dents = [(math.radians(a), math.radians(e), s, deep) for a, e, s, deep in ((128, 34, .34, .010), (-48, 50, .26, .008), (-150, 22, .30, .009))]

    def shell(e, t):
        p = dome_point(d, e, t, 2.35, thick)
        for a, el, s, deep in dents:
            q = math.acos(max(-1, min(1, math.sin(e) * math.sin(el) + math.cos(e) * math.cos(el) * math.cos(t - a))))
            p -= (p - Vector((0, d[3], 0))).normalized() * deep * max(0, 1 - q / s) ** .7 if q < s else Vector()
        return m @ p
    mesh = Mesh()
    ts = [2 * math.pi * i / seg for i in range(seg)]
    mesh.grid([[shell(e * math.pi / 2, t) if e < 1 else shell(math.pi / 2, 0) for t in ts] for e in levels],
              lambda r, i: polar("helmet", 1 - levels[r] * .97, 2 * math.pi * i / seg, k), closed=True)
    # Rolled rubber edge, then the lining going up inside.
    lip = [[m @ (dome_point(d, 0, t, 2.35, g) + Vector((0, 0, z))) for t in ts] for g, z in (((thick, 0), (thick + .003, -.006), (-.001, -.005)) if lod == 0 else ((thick, 0), (0, -.003)))]
    mesh.grid(lip, lambda r, i: cell("trim", abs(i % 8 - 4) / 4, r / (len(lip) - 1)), closed=True, flip=True)
    if lod == 0:
        mesh.grid([[m @ (dome_point(d, 0, t, 2.35, -.001) + Vector((0, 0, -.005))) for t in ts[::2]], [m @ dome_point(d, .38, t, 2.35, -.002) for t in ts[::2]]],
                  lambda r, i: cell("foam", i / 12, r), closed=True, flip=True)
    # Short peak over the brow.
    n, span = (8, 3)[lod], math.radians(56)
    peak = lambda g, z: [m @ (dome_point(d, 0, -span + 2 * span * i / n, 2.35, thick + g * (1 - abs(2 * i / n - 1) ** 2.4)) + Vector((0, 0, z - g * .28))) for i in range(n + 1)]
    mesh.grid([peak(0, .012), peak(.034, .013)], lambda r, i: cell("visor", i / n, r, k), both=.004)
    # Straps: the left one hangs with its buckle, the right one was torn short.
    if True:
        for s, drop, steps in ((1, .155, (6, 2)[lod]), (-1, .075, (4, 1)[lod])):
            line = [m @ dome_point(d, .02, -s * math.radians(q), 2.35, -.002) for q in range(40, 130, 3)]
            e0 = min(line, key=lambda p: abs(p.y - head.nose.y - .084))      # just in front of the ear
            pts = []
            for i in range(steps + 1):
                t = i / steps
                p = Vector((e0.x * (1 - .10 * t), e0.y - .012 * math.sin(3 * t) * s, e0.z - drop * t))
                pts.append(outside(head, p, .006, head.skin))
            for i in range(1, len(pts)):              # hang straight down past the jaw, never swing back in at once
                pts[i].x = s * max(abs(pts[i].x), abs(pts[i - 1].x) - .008)
            ribbon(mesh, pts, Vector((0, -s, 0)), .017, .002, length=.6)
            if s > 0 and lod == 0:
                mesh.box(Matrix.Translation(pts[-1]) @ Matrix.Rotation(.2, 4, "X"), (.008, .026, .034), "buckle")
    return mesh, dict(rim=.003, solid=True)


def leaf_hat(head, lod, k):
    ponytail = head.name == "Female_Adult_01"
    radius, tall = .190, .135
    m = head.frame(.72, .84) if ponytail else head.frame(.72, .74)
    inv = m.inverted()
    base_y = .006
    need = 0
    for pts, gap in ((head.solid, .003), (head.cards, -.007)):
        for q in pts:
            p = inv @ q; out = math.hypot(p.x, p.y - base_y)
            if p.z > -.01 and out < radius * .82:
                need = max(need, p.z + gap - tall * (1 - out / radius))
    seg = (24, 12)[lod]
    fs = ((.02, .36, .70, 1), (.02, 1))[lod]
    rng = random.Random(11)
    # The rim: two bites torn out, the rest frayed and sagging; the same at both LODs because it depends on the angle.
    def rim(t):
        deg = math.degrees(t) % 360
        cut = 1 - .24 * max(0, 1 - abs(deg - 40) / 24) - .34 * max(0, 1 - abs(deg - 215) / 30)
        return cut * (1 + .012 * math.sin(deg * .23) + .01 * math.sin(deg * .61))
    def at(f, t, drop):
        r = f * (1 + (rim(t) - 1) * max(0, (f - .36) / .64))
        sag = .016 * max(0, math.cos(t - math.radians(250))) * f ** 3 + .010 * (1 - rim(t)) * f * 4
        return m @ Vector((radius * r * math.sin(t), base_y + radius * r * math.cos(t), need + tall * (1 - r) + .005 * math.sin(math.pi * r) - sag - drop))
    ts = [2 * math.pi * i / seg for i in range(seg)]
    mesh = Mesh()
    for name, drop, flip in (("leaf", 0, True), ("leaf_in", .003, False)):
        if lod and name == "leaf_in":
            fs = (.30, 1)
        mesh.grid([[at(f, t, drop if f < 1 else drop) for t in ts] for f in fs], lambda r, i: polar(name, fs[r] * (1 + (rim(2 * math.pi * i / seg) - 1) * max(0, (fs[r] - .36) / .64)), 2 * math.pi * i / seg), closed=True, flip=flip)
    # Loose ribbon on one side.
    p0 = at(.62, math.radians(95), .004)
    steps = (6, 2)[lod]
    pts = [outside(head, Vector((p0.x + .006 * math.sin(4 * i / steps), p0.y - .01 * i / steps, p0.z - .20 * i / steps)), .008) for i in range(steps + 1)]
    ribbon(mesh, pts, Vector((0, -1 if p0.x > 0 else 1, 0)), .014, .0015)
    return mesh, dict(brim=True, solid=False)


def bucket_hat(head, lod, k):
    ponytail = head.name == "Female_Adult_01"
    m = head.frame(.75, .97) if ponytail else head.frame(.73, .60)
    d = fit_dome(head, m, 2.9, (.007, .011)[lod], (.001, -.004)[lod], .125)
    seg = (22, 13)[lod]
    levels = ((0, .24, .46, .72, 1), (0, .36, .68, 1))[lod]
    ts = [2 * math.pi * i / seg for i in range(seg)]
    crease = lambda e, t: .004 * math.sin(3 * t + 1) * math.cos(e) + .007 * math.sin(2 * t) * math.sin(e) ** 4
    crown = lambda e, t: m @ (dome_point(d, e, t, 2.9, .004 + max(0, crease(e, t))) - Vector((0, 0, .006 * (e > 1.5))))
    mesh = Mesh()
    mesh.grid([[crown(e * math.pi / 2, t if e < 1 else 0) for t in ts] for e in levels], lambda r, i: polar("bucket", 1 - levels[r] * .97, 2 * math.pi * i / seg), closed=True)
    wave = lambda t: .010 * math.sin(3 * t + .6) + .006 * math.sin(5 * t)
    brim = lambda g: [m @ (dome_point(d, 0, t, 2.9, .004 + g) + Vector((0, 0, -g * .75 + wave(t) * g / .045))) for t in ts]
    rows = [brim(0), brim(.022), brim(.044)] if lod == 0 else [brim(0), brim(.044)]
    mesh.grid(rows, lambda r, i: cell("canvas", i / seg, 1 - r / (len(rows) - 1)), closed=True, both=.003)
    return mesh, dict(solid=False)


def mask(head, lod, k):
    """Slipped under the lower lip; the right loop still holds, the left one has torn and hangs."""
    c = Vector((0, head.chin.y + .058, head.chin.z + .040))
    nu, nv = ((12, 6), (8, 3))[lod]
    span = math.radians(64)
    def ray(a, e):
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        hit = head.skin.ray_cast(c + d * .35, -d, .35)[0]
        return d, (hit - c).length if hit else .06
    # Fine table first: from the middle outwards the cloth may only step out slowly, so hair beside the jaw does not lift it.
    A, E = 33, 15
    top, low = math.radians(2), math.radians({"Male_Adult_05": -52, "Male_Adult_01": -58}.get(head.name, -66))     # thicker necks
    r = np.zeros((E, A))
    for j in range(E):
        e = top + (low - top) * j / (E - 1)
        for i in range(A):
            r[j, i] = min(ray(-span + 2 * span * i / (A - 1), e)[1], .105)
        for i in range(A // 2 + 1, A):
            r[j, i] = min(r[j, i], r[j, i - 1] + .004)
        for i in range(A // 2 - 1, -1, -1):
            r[j, i] = min(r[j, i], r[j, i + 1] + .004)
    for j in range(E // 2, E):                      # the neck must not pull the lower edge in
        r[j] = np.minimum(np.maximum(r[j], r[j - 1] - .003), r[j - 1] + .004)
    smooth = r.copy()
    for _ in range(3):
        p = np.pad(smooth, 1, mode="edge"); smooth = np.maximum(r, (p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:] + 2 * smooth) / 6)
    def at(u, v, lift=(.005, .012)[lod]):
        a = -span + 2 * span * u
        e = top + (low - top) * v
        x, y = u * (A - 1), v * (E - 1); i, j = min(A - 2, int(x)), min(E - 2, int(y)); fx, fy = x - i, y - j
        q = (smooth[j, i] * (1 - fx) + smooth[j, i + 1] * fx) * (1 - fy) + (smooth[j + 1, i] * (1 - fx) + smooth[j + 1, i + 1] * fx) * fy
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        loose = max(0, u - .62) / .38                 # +X is the zombie's left: this corner has come away
        q += lift + .003 * math.sin(v * 9 + u * 5) + .016 * loose ** 2 + .005 * v * math.sin(u * 3.14)
        return c + d * q + Vector((0, 0, -.022 * loose ** 1.6))
    mesh = Mesh()
    mesh.grid([[at(i / nu, j / nv) for i in range(nu + 1)] for j in range(nv + 1)], lambda q, i: cell("mask", i / nu, 1 - q / nv), both=.0025)
    # Right loop: two strands to the ear.
    ear = Vector((-.09, head.nose.y + .105, head.nose.z + .012))
    for v in (.06, .72):
        steps = (5, 1)[lod]
        a = at(0, v); pts = []
        for i in range(steps + 1):
            t = i / steps; p = a.lerp(ear, t); q = outside(head, Vector((-abs(p.x), p.y, p.z)), .003)
            pts.append(q if abs(q.x) < .105 else p)
        ribbon(mesh, pts, Vector((0, .25, 1)).normalized(), .006, .0012)
    # Left loop: hangs from the upper corner.
    a, steps = at(1, .05), (6, 2)[lod]
    pts = [a + Vector((.006 * math.sin(i / steps * 5), .012 * math.sin(i / steps * 3), -.10 * i / steps)) for i in range(steps + 1)]
    ribbon(mesh, pts, Vector((0, -1, 0)), .006, .0012)
    return mesh, dict(solid=False)


BUILD = {"Helmet_Red": (helmet, 0), "Helmet_Blue": (helmet, 1), "Helmet_Black": (helmet, 2), "NonLa": (leaf_hat, 0), "BucketHat": (bucket_hat, 0), "Mask": (mask, 0)}


# --- output -----------------------------------------------------------------------------------

def to_object(head, mesh, name):
    """Into the armature's own space (Y up), as the bodies are stored."""
    inv = head.arm.matrix_world.inverted()
    me = bpy.data.meshes.new(name)
    me.from_pydata([inv @ v for v in mesh.v], [], mesh.f)
    layer = me.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", [c for q in mesh.uv for p in q for c in p])
    me.materials.append(bpy.data.materials.get("M_Zombie_Headwear") or bpy.data.materials.new("M_Zombie_Headwear"))
    me.validate(); me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    body_build.triangulate(ob)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(50))
    ob.vertex_groups.new(name=head.bone).add(range(len(me.vertices)), 1.0, "REPLACE")
    return ob


def poke(head, mesh):
    """How far skin and loose hair come out through the item, along rays from the middle of the head (metres)."""
    tree = BVHTree.FromPolygons(mesh.v, mesh.f)
    out = {}
    for key, pts in head.probe.items():
        worst, spot = 0.0, None
        for p in pts:
            d = p - head.c; r = d.length
            if r < .03:
                continue
            d /= r; far, start = None, head.c.copy()
            for _ in range(8):                        # outermost sheet of the item on this ray
                hit = tree.ray_cast(start, d, .5)[0]
                if not hit:
                    break
                far = (hit - head.c).length; start = hit + d * 1e-4
            if far and 0 < r - far < .05 and r - far > worst:
                worst = r - far
                spot = tuple(round(x, 3) for x in p)
        out[key] = round(worst * 1000, 1)
        if worst > .006:
            print("POKE", key, spot, out[key])
    return out


def bones_of(arm):
    return {b.name: (b.parent.name if b.parent else "", b.matrix_local.copy()) for b in arm.data.bones}


def build(wanted):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "headwear.json")
    old = json.load(open(path, encoding="utf-8"))["pieces"] if wanted and os.path.exists(path) else {}
    pieces, errors = {}, []
    for body in BODIES:
        lib.reset_scene()
        head = Head(body)
        for item in ITEMS:
            key = f"{item}_{body}"
            if wanted and not any(w.lower() in item.lower() for w in wanted):
                if key in old:
                    pieces[key] = old[key]
                continue
            fn, k = BUILD[item]
            base = f"MS_Headwear_{key}"
            made = [fn(head, lod, k) for lod in (0, 1)]
            info = made[0][1]
            obs = [to_object(head, mesh, f"{base}_LOD{i}") for i, (mesh, _) in enumerate(made)]
            tris = [lib.triangle_count(o.data) for o in obs]
            pts = made[0][0].v
            hit = Vector((0, head.c.y, 1.64))
            shell = [p for p in pts if p.z > head.nose.z] if item != "Mask" else pts
            far = max((p - head.c).length for p in shell)
            before = bones_of(head.arm)
            world = head.arm.matrix_world.copy(); parent = head.arm.matrix_world
            head.arm.matrix_world = Matrix.Identity(4)
            for o in obs:
                o.modifiers.new("Armature", "ARMATURE").object = head.arm
            bpy.context.view_layer.update()
            file = os.path.join(OUT, f"{base}.fbx")
            body_build.export_fbx(file, [head.arm] + obs)
            head.arm.matrix_world = world
            for o in obs:
                bpy.data.objects.remove(o)
            # Read back: same bones, same rest pose, one weight, no bad faces, same place.
            new = lib.import_model(file); bpy.context.view_layer.update()
            arm = next(o for o in new if o.type == "ARMATURE"); ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name)
            after = bones_of(arm)
            drift = max(max(abs(a - b) for r1, r2 in zip(before[n][1], after[n][1]) for a, b in zip(r1, r2)) for n in before) if before.keys() == after.keys() else 9
            moved = max((ms[0].matrix_world @ v.co - head.c).length for v in ms[0].data.vertices) - max((p - head.c).length for p in pts)
            groups = {ms[0].vertex_groups[g.group].name for o in ms for v in o.data.vertices for g in v.groups if g.weight > 0}
            light = min(sum(g.weight for g in v.groups) for o in ms for v in o.data.vertices)
            p, p1 = poke(head, made[0][0]), poke(head, made[1][0])
            bad = [t for ok, t in ((before.keys() == after.keys() and all(before[n][0] == after[n][0] for n in before), "xương khác thân"), (drift < 1e-4, f"tư thế nghỉ lệch {drift:.5f}"), (abs(moved) < 1e-3, f"lưới lệch {moved:.4f}"),
                                   (groups == {head.bone} and light > .999, f"trọng số {groups} {light}"), (tris[0] <= TRIS[0] and tris[1] <= TRIS[1], f"tam giác {tris}"),
                                   (len(ms) == 2, "thiếu LOD"), (max(p.values()) <= 6 and max(p1.values()) <= 10, f"xuyên {p} {p1} mm"), (not info.get("rim") or far <= HIT_RADIUS + .04, f"bán kính {far:.3f}")) if not ok]
            errors += [f"{key}: {b}" for b in bad]
            pieces[key] = dict(file=f"{base}.fbx", unityPath=f"{UNITY}/{base}.fbx", item=item.split("_")[0], variant=item, body=body, headBone=head.bone, triangles=tris, lodMeshes=[f"{base}_LOD0", f"{base}_LOD1"],
                               maxRadius=round(far, 4), headCenter=[round(-head.c.x, 4) + 0.0, round(head.c.z, 4), round(-head.c.y, 4)], pokeThroughMm=dict(lod0=p, lod1=p1), brimBeyondHitZone=bool(info.get("brim")))
            print("ITEM", key, tris, f"radius {far:.3f}", "poke", p, p1, "drift", f"{drift:.1e}", bad or "OK", flush=True)
            for o in new:
                bpy.data.objects.remove(o)
    data = dict(schema=1, units="mét, Unity: Y lên, mặt trước +Z", headHitRadius=HIT_RADIUS, limit="đồ cứng (Helmet): maxRadius quanh tâm sọ (headCenter, tư thế nghỉ) không quá headHitRadius + 0,04 m; Mask đo cả quai lủng lẳng",
                material="M_Zombie_Headwear", textures={k: f"T_Zombie_Headwear_{k}.png" for k in ("BC", "N", "MOS")}, channels="BC sRGB; N OpenGL +Y; MOS tuyến tính: R kim loại, G AO, B 0, A độ nhẵn",
                helmetUvOffset={"Helmet_Red": 0, "Helmet_Blue": round(STEP / SIZE, 6), "Helmet_Black": round(2 * STEP / SIZE, 6)}, errors=errors, pieces=pieces)
    lib.save_report(path, data)
    print("HEADWEAR", len(pieces), "LỖI" if errors else "ĐẠT", *errors, sep="\n  ")
    if errors:
        raise SystemExit(1)


def preview():
    import zombie_headwear_look as look
    look.run(BODIES, ITEMS, ZOMBIES, OUT, SHOTS)


if __name__ == "__main__":
    args = lib.script_args()
    build(args[1:]) if args[0] == "build" else preview()
