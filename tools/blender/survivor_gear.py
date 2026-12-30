"""What each survivor carries: bags, straps, rolls, tools. Builds the meshes on the body, one UV atlas, and bakes the raw maps.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/survivor_gear.py -- Nurse [--shape] [--size 2048]

--shape stops before the bakes (quick look at the shapes). Out: .tmp/asset-work/gear/<Name>/low.npz and maps.npz.
Then: tools/art/survivor_paint.py (textures), tools/blender/survivor_pack.py (the FBX with body and gear).
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _gearlib as g  # noqa: E402
from _gearlib import MID, rot, unit  # noqa: E402

TEX = os.path.join(g.WORK, "tex")
SKETCHFAB = os.path.join(g.DOWNLOADS, "sketchfab")
POLYHAVEN = os.path.join(g.DOWNLOADS, "polyhaven")


def tex(slug, material):
    return os.path.join(TEX, slug, material)


class Kit:
    """Everything one survivor carries."""

    def __init__(self, body):
        self.body, self.pieces = body, []

    def add(self, name, low, weights, high=None, unwrap=None, dense=1.0, part=None):
        """weights: array per vertex of `low`. dense: share of texels against the other pieces."""
        if unwrap:
            g.unwrap(low, unwrap)
        if dense != 1:
            me = low.data
            uv = np.empty(len(me.loops) * 2, np.float32)
            me.uv_layers["UVMap"].data.foreach_get("uv", uv)
            me.uv_layers["UVMap"].data.foreach_set("uv", uv * dense)
        w = np.asarray(weights, float)
        if w.ndim == 1:
            w = np.repeat(w[None], len(low.data.vertices), 0)
        assert len(w) == len(low.data.vertices), name
        for o in {low, high or low}:
            if "part" not in o.data.attributes:
                o.data.attributes.new("part", "INT", "FACE").data.foreach_set("value", np.full(len(o.data.polygons), len(self.pieces) + 1, np.int32))
        self.pieces.append(dict(name=name, low=low, high=high or low, w=w))
        print("PIECE", name, "low", len(g.triangles(low.data)), "high", len(g.triangles((high or low).data)), flush=True)
        return low

    # ---- weights
    def spine(self, co, soft=.10):
        """A bag on the back: the top moves with the chest, the bottom a little with the waist."""
        b = self.body
        z1, z2 = b.bone("Spine1")[2], b.bone("Spine2")[2]
        k = np.clip((np.asarray(co)[:, 2] - (z1 - .04)) / (z2 - z1 + .04), 0, 1)
        k = k * k * (3 - 2 * k)
        a, c = b.bones_to(Spine1=1), b.bones_to(Spine2=1)
        k = 1 - (1 - k) * .75
        return a[None] * (1 - k[:, None]) + c[None] * k[:, None]

    def worn(self, co, drop=("Forearm", "Hand", "Finger", "Head", "Neck", "Socket", "Foot", "Toe")):
        return np.array([self.body.weights_at(p, drop) for p in co])

    def calm(self, o, w, share=.5, rounds=30):
        """For a vest: its arm holes follow the arm only by `share` (the collar bone takes the rest), and the weights are evened out over the
        cloth. Straight from the nearest clothes they jump from trunk to sleeve, and an edge of 2 cm grew to 30 when the arm came up."""
        w = np.array(w, float)
        for i, bone in enumerate(self.body.bones):
            if "UpperArm" in bone:
                c = self.body.bones.index(bone.replace("UpperArm", "Clavicle"))
                w[:, c] += w[:, i] * (1 - share)
                w[:, i] *= share
        _, weld = np.unique(np.round(g.coords(o.data) * 2e4).astype(np.int64), axis=0, return_inverse=True)
        t = weld.ravel()[g.triangles(o.data)]
        e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
        e = np.unique(e[e[:, 0] != e[:, 1]], axis=0)
        e = np.concatenate([e, e[:, ::-1]])
        even, count = np.zeros((weld.max() + 1, w.shape[1])), np.zeros(weld.max() + 1)
        even[weld.ravel()] = w
        np.add.at(count, e[:, 0], 1)
        for _ in range(rounds):
            near = np.zeros_like(even)
            np.add.at(near, e[:, 0], even[e[:, 1]])
            even = even * .5 + near * (.5 / np.maximum(count, 1))[:, None]
        return even[weld.ravel()]

    def fixed(self, at, drop=("Forearm", "Hand", "Finger", "Head", "Neck", "Socket", "Foot", "Toe")):
        return self.body.weights_at(at, drop)

    def strap(self, o, ends, rows, to=None):
        """Along the clothes; the parts of the line named in `ends` [(from, to, fade)] belong to the bag."""
        co = g.coords(o.data)
        t = (np.arange(len(co)) // (len(co) // rows)) / (rows - 1)
        k = np.zeros(len(co))
        for a, b, fade in ends:
            d = np.maximum(np.maximum(a - t, t - b), 0)
            k = np.maximum(k, np.clip(1 - d / max(fade, 1e-6), 0, 1))
        w = self.worn(co)
        # neighbours along the strap agree, or it tears where the nearest cloth face changes
        cols = len(co) // rows
        w = w.reshape(rows, cols, -1)
        w = np.repeat(w.mean(1, keepdims=True), cols, 1) * .5 + w * .5
        for _ in range(3):
            w[1:-1] = (w[:-2] + 2 * w[1:-1] + w[2:]) / 4
        w = w.reshape(len(co), -1)
        bag = (to or self.spine)(co)
        return w * (1 - k[:, None]) + bag * k[:, None]


# ---------------------------------------------------------------- shapes

def seat(kit, o, z, lean=0.0, x=0.0, sink=.012, share=1.0):
    """Put a bag (from normalise) on the back: bottom at height z, tipped by `lean` degrees, touching the clothes.

    share < 1: that part of its back may lie against the clothes, what sticks out further (a strap of the scan) goes into them."""
    b = kit.body
    me = o.data
    me.transform(rot("X", lean))
    co = g.coords(me)
    lo, hi = co.min(0), co.max(0)
    gaps = []
    back = co[co[:, 1] < lo[1] + .35 * (hi[1] - lo[1])]
    for u in np.linspace(-.8, .8, 7):
        for v in np.linspace(.06, .94, 14):
            px, pz = u * (hi[0] - lo[0]) / 2, lo[2] + v * (hi[2] - lo[2])
            near = back[(np.abs(back[:, 0] - px) < .025) & (np.abs(back[:, 2] - pz) < .025)]
            hit = b.cast((x + px, 1, z + pz - lo[2]), (0, -1, 0))
            if len(near) and hit is not None:
                gaps.append(hit[0][1] - near[:, 1].min())
    move = np.array([x, np.quantile(gaps, share) - sink, z - lo[2]])
    g.set_coords(me, co + move)
    return lambda p: np.array(rot("X", lean) @ Vector(p)) + move


def surface_of(objects):
    v, f, n = [], [], 0
    for o in objects:
        co, tri = g.coords(o.data), g.triangles(o.data)
        v += [Vector(c) for c in co]
        f += [tuple(int(i) + n for i in t) for t in tri]
        n += len(co)
    return BVHTree.FromPolygons(v, f, all_triangles=True)


def sheet_on(bvh, centre, right, up, size, along, lift=.0022, n=(7, 7), mid="patch", name="patch", thick=.0018):
    """A flat patch pressed on a surface: rays go along `along`."""
    right, up, along = unit(np.array(right, float)), unit(np.array(up, float)), unit(np.array(along, float))
    U, V = np.linspace(-1, 1, n[0]), np.linspace(-1, 1, n[1])
    d = np.full((n[1], n[0]), np.nan)
    base = np.array(centre, float) - along * .2
    for i, v in enumerate(V):
        for j, u in enumerate(U):
            q = base + right * u * size[0] / 2 + up * v * size[1] / 2
            hit = bvh.ray_cast(Vector(q), Vector(along), .5)
            if hit[0] is not None:
                d[i, j] = hit[3]
    d = np.where(np.isnan(d), np.nanmedian(d), d)
    d = np.clip(d, np.median(d) - .02, np.median(d) + .02)
    for _ in range(4):                                # stiff cloth: bridges folds, never dips under them
        e = d.copy()
        e[1:-1] = (d[:-2] + 2 * d[1:-1] + d[2:]) / 4
        e[:, 1:-1] = (e[:, :-2] + 2 * e[:, 1:-1] + e[:, 2:]) / 4
        d = np.minimum(d, e)
    P = base[None, None] + right * (U[None, :, None] * size[0] / 2) + up * (V[:, None, None] * size[1] / 2) + along * (d[..., None] - lift)
    rim = P + along * (lift + .001)
    rows, cols = n[1] + 2, n[0] + 2
    Q = np.zeros((rows, cols, 3))
    Q[1:-1, 1:-1] = P
    Q[0, 1:-1], Q[-1, 1:-1], Q[1:-1, 0], Q[1:-1, -1] = rim[0], rim[-1], rim[:, 0], rim[:, -1]
    Q[0, 0], Q[0, -1], Q[-1, 0], Q[-1, -1] = rim[0, 0], rim[0, -1], rim[-1, 0], rim[-1, -1]
    su = np.r_[-size[0] / 2 - .002, U * size[0] / 2, size[0] / 2 + .002]
    sv = np.r_[-size[1] / 2 - .002, V * size[1] / 2, size[1] / 2 + .002]
    f = g.grid_faces(rows, cols)
    st = g.grid_st(rows, cols, su, sv)
    o = g.make(name, Q.reshape(-1, 3), f, mid, st, uv=st)
    g.check_facing(o, lambda c: -along)
    return o


def lathe(name, profile, sides, mid, at=(0, 0, 0), axis=(0, 0, 1), wobble=0, seed=1):
    """Turned body from (radius, height) pairs, around `axis` through `at`."""
    p = np.array(profile, float)
    ang = np.arange(sides) / sides * 2 * math.pi
    rng = np.random.default_rng(seed)
    r = p[:, 0][:, None] * (1 + wobble * np.sin(ang * 2 + rng.random() * 6)[None])
    co = np.stack([r * np.cos(ang), r * np.sin(ang), np.repeat(p[:, 1][:, None], sides, 1)], -1).reshape(-1, 3)
    f = g.grid_faces(len(p), sides, False, True)
    along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    around = np.arange(sides + 1) / sides * 2 * math.pi * p[:, 0].max()
    st = g.grid_st(len(p), sides, around, along, False, True)
    q = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()).to_matrix().to_4x4()
    m = Matrix.Translation(at) @ q
    co = np.array([m @ Vector(c) for c in co])
    o = g.make(name, co, f, mid, st, uv=st)
    g.outward(o)
    return o


def noise1(x, seed, waves=((3, 1), (7, .5), (13, .3))):
    rng = np.random.default_rng(seed)
    return sum(a * np.sin(x * k + rng.random() * 7) for k, a in waves)


def roll(name, centre, axis, length, radius, turns=3.2, mid="blanket", seed=3, squeeze=(-.27, .27), oval=.86, down=(0, 0, 1)):
    """A rolled blanket or mat: (high, low). The high mesh is the spiral sheet itself."""
    axis, down = unit(np.array(axis, float)), np.array(down, float)
    v = unit(down - (down @ axis) * axis)
    w = np.cross(axis, v)
    core = radius * .16
    m, n = int(turns * 44), 90
    th = np.linspace(0, 2 * math.pi * turns, m)
    x = np.linspace(-.5, .5, n)
    r0 = core + (radius - core) * (th / th[-1])
    T, X = np.meshgrid(th, x, indexing="ij")
    R = np.repeat(r0[:, None], n, 1)
    pinch = sum(np.exp(-((X - s) / .035) ** 2) for s in squeeze) if squeeze else 0
    soft = 1 + .035 * noise1(X * 6, seed) * .5 + .03 * np.sin(T * 2 + 5 * X + seed) + .02 * np.sin(T * 5 - 9 * X + seed * 2)
    R = R * (soft - .13 * pinch * (R / radius)) * (1 - .10 * (2 * np.abs(X)) ** 6)
    slip = (.012 * np.sin(T * .8 + seed) + .006 * np.sin(T * 2.7 + 1)) * np.abs(2 * X) ** 2 * np.sign(X)
    P = np.array(centre, float) + axis * (X * length + slip)[..., None] + v * (R * np.cos(T) * oval)[..., None] + w * (R * np.sin(T))[..., None]
    f = g.grid_faces(m, n)
    s_along = np.r_[0, np.cumsum(np.abs(np.diff(th)) * r0[1:])]
    st = g.grid_st(m, n, x * length, s_along)
    high = g.make(name, P.reshape(-1, 3), f, mid, st, uv=st)
    s = high.modifiers.new("thick", "SOLIDIFY")
    s.thickness, s.offset = min(.0055, (radius - core) / turns * .62), -1
    g.apply(high, s)
    sides, seg = 14, 9
    xs = np.linspace(-.5, .5, seg)
    ring = []
    for i, xx in enumerate(xs):
        px = sum(math.exp(-((xx - s) / .035) ** 2) for s in squeeze) if squeeze else 0
        rr = radius * (1.02 - .10 * px) * (1 - .10 * abs(2 * xx) ** 6)
        for a in np.arange(sides) / sides * 2 * math.pi:
            ring.append(np.array(centre) + axis * xx * length + v * math.cos(a) * rr * oval + w * math.sin(a) * rr)
    f = [tuple(q) for q in g.grid_faces(seg, sides, False, True)]
    f += [tuple(range(sides)), tuple(range((seg - 1) * sides, seg * sides))[::-1]]
    low = g.make(name + "_low", np.array(ring), f, mid)
    g.outward(low)
    return high, low


def band(name, centre, axis, radius, width, thick, mid="webbing", oval=.86, down=(0, 0, 1), sides=16, gap=.001, arc=None):
    """A strap ring around a roll or a bottle."""
    axis, down = unit(np.array(axis, float)), np.array(down, float)
    v = unit(down - (down @ axis) * axis)
    w = np.cross(axis, v)
    closed = arc is None
    ang = np.arange(sides) / sides * 2 * math.pi if closed else np.linspace(arc[0], arc[1], sides)
    prof = [(-width / 2, gap), (-width / 2, gap + thick), (width / 2, gap + thick), (width / 2, gap)]
    co = np.array([[np.array(centre) + axis * a + v * math.cos(t) * (radius * oval + h) + w * math.sin(t) * (radius + h) for a, h in prof] for t in ang]).reshape(-1, 3)
    f = g.grid_faces(sides, 4, closed, False)
    along = np.arange(sides + 1) / sides * 2 * math.pi * radius
    st = g.grid_st(sides, 4, np.array([-width / 2 - thick, -width / 2, width / 2, width / 2 + thick]), along, closed, False)
    o = g.make(name, co, f, mid, st, uv=st)
    g.check_facing(o, lambda c: unit((c - centre) - ((c - centre) @ axis) * axis))
    o.data.shade_smooth()
    return o


def box(name, centre, right, up, size, mid, bevel=.15, part=None):
    """Small block with cut edges: size (along right, up, out)."""
    right, up = unit(np.array(right, float)), unit(np.array(up, float))
    out = np.cross(right, up)
    a, b, c = np.array(size) / 2
    k = min(a, b, c) * bevel * 2
    pts = []
    for z, s in ((-1, 0), (1, 1)):
        kk = k * s
        for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            pts.append(np.array(centre) + right * sx * (a - kk) + up * sy * (b - kk) + out * z * c)
    mids = []
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        mids.append(np.array(centre) + right * sx * a + up * sy * b + out * (c - k))
    co = np.array(pts + mids)
    lo, hi, md = [0, 1, 2, 3], [4, 5, 6, 7], [8, 9, 10, 11]
    f = [tuple(hi)] + [(lo[i], lo[(i + 1) % 4], md[(i + 1) % 4], md[i]) for i in range(4)] + [(md[i], md[(i + 1) % 4], hi[(i + 1) % 4], hi[i]) for i in range(4)]
    o = g.make(name, co, f, mid, smooth=False)
    g.check_facing(o, lambda q: unit(q - np.array(centre)))
    g.unwrap(o, 50)
    me = o.data
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers["UVMap"].data.foreach_get("uv", uv)
    me.uv_layers["st"].data.foreach_set("uv", uv)
    return o


def shoulder_straps(kit, pack, attach, low_at, width=.040, pad=.004, web=.024, mid="strap", web_mid="webbing", reach=None, spread=0.0, chest=True):
    """Two straps from the top of the bag over the shoulders, under the arms, back to its lower corners.

    attach(s) -> point on the bag's top; low_at(s) -> point near its lower corner."""
    b = kit.body
    reach = reach or .57 * b.bone("L UpperArm")[0]
    front = []
    for s in (1, -1):
        top = b.top(s * (reach - .012), .01)
        z = top[2]
        start = np.array(attach(s))
        behind = b.back(s * (reach - .028), min(z - .055, start[2] + .05))
        pts = [start, (start + behind) / 2 + np.array([0, .004, .012]), behind + np.array([0, .012, .012]), top,
               b.front(s * (reach + .002), z - .055), b.front(s * (reach + .012 + spread), z - .125), b.front(s * (reach + .024 + spread), z - .195)]
        rows = 24
        o = g.ribbon(b, "strap", pts, width, pad, gap=.0035, n=rows, across=4, mid=mid, free=[(0, .10)], rounds=10,
                     taper=[(0, .85), (.2, 1), (.85, 1), (1, .75)], round_edge=.12)
        kit.add(f"strap{s}", o, kit.strap(o, [(0, .08, .16)], rows))
        end = np.array(pts[-1])
        front.append(np.array(pts[4]) * .35 + np.array(pts[5]) * .65)
        low = np.array(low_at(s))
        side = b.side(s, .0, end[2] - .085)
        under = b.side(s, .055, (end[2] - .085) * .55 + low[2] * .45)
        pts = [end + np.array([0, -.004, .012]), end + np.array([s * .008, -.003, -.03]), side + np.array([s * .004, -.012, 0]), under + np.array([s * .006, 0, 0]), low]
        o = g.ribbon(b, "web", pts, web, .0022, gap=.0035, n=16, across=3, mid=web_mid, free=[(.82, 1)], rounds=10)
        kit.add(f"web{s}", o, kit.strap(o, [(.88, 1, .25)], 16))
        n = b.nearest(end)[1]
        up = unit(np.array(pts[0]) - np.array(pts[2]))
        up = unit(up - (up @ n) * n)
        q = b.push(end + np.array([0, 0, -.012]), .012)[0]
        o = box("buckle", q, np.cross(up, n), up, (web + .012, .026, .008), "plastic")
        kit.add(f"buckle{s}", o, kit.fixed(q))
    if chest:
        mid_ = (front[0] + front[1]) / 2
        c = b.front(0, mid_[2])
        o = g.ribbon(b, "chest", [front[0] + np.array([0, -.008, 0]), c + np.array([0, -.006, 0]), front[1] + np.array([0, -.008, 0])], .02, .002, gap=.008, n=14, across=3, mid=web_mid, rounds=30)
        kit.add("chest", o, kit.strap(o, [], 14))
        o = box("clip", b.push(c, .014)[0], (1, 0, 0), (0, 0, 1), (.034, .026, .008), "plastic")
        kit.add("clip", o, kit.fixed(c))


def belt(kit, z, width=.034, thick=.003, mid="webbing", tilt=0.0, gap=.005, buckle="plastic", soft=None, rows=40):
    """A belt around the hips, over whatever is worn there."""
    b = kit.body
    pts = []
    for a in np.arange(16) / 16 * 2 * math.pi:
        d = np.array([math.sin(a), -math.cos(a), 0])
        pts.append(b.outer((0, .01, z + tilt * d[1]), d))
    pts = [p for p in pts if p is not None]
    pts.append(pts[0] + np.array([.002, 0, 0]))
    o = g.ribbon(b, "belt", pts, width, thick, gap=gap, n=rows, across=3, mid=mid, rounds=26)
    kit.add("belt", o, kit.strap(o, [], rows))
    if buckle:
        c = b.front(0, z - tilt)
        o = box("belt_buckle", b.push(c, gap + thick + .004)[0], (1, 0, 0), (0, 0, 1), (.05, width + .012, .009), buckle)
        kit.add("belt_buckle", o, kit.fixed(c))


def hang(o, at, out, up=(0, 0, 1), sink=0.0, roll_=0.0):
    """Move a normalised thing (its -Y side towards the body, bottom at the origin) to `at` with +Y turned to `out`."""
    out, up = unit(np.array(out, float)), np.array(up, float)
    up = unit(up - (up @ out) * out)
    right = np.cross(out, up)
    m = Matrix([[*r] for r in np.stack([right, out, up], 1)]).to_4x4()
    co = g.coords(o.data)
    o.data.transform(Matrix.Translation(Vector(np.array(at) - out * sink)) @ m @ rot("Y", roll_))
    return o


# ---------------------------------------------------------------- the six

def nurse(kit):
    b = kit.body
    sh = b.top(.10, .03)[2]
    p = g.load_source(os.path.join(SKETCHFAB, "backpack-school", "gltf"), "scene.gltf", {"Backpack.002": ("nylon", tex("backpack-school", "Backpack.002"))},
                      drop=r"Object_(13|19|21)")
    g.normalise(p, 0, height=.40)
    low = g.low_from(p, 3400, voxel=.0045)
    move = seat(kit, p, sh - .385, lean=-4)
    g.set_coords(low.data, np.array([move(c) for c in g.coords(low.data)]))
    co = g.coords(low.data)
    kit.add("pack", low, kit.spine(co), high=p, unwrap=62)
    lo, hi = co.min(0), co.max(0)
    skin = surface_of([p])
    # patch: white cross on green
    hit = skin.ray_cast(Vector((0, 1, lo[2] + .62 * (hi[2] - lo[2]))), Vector((0, -1, 0)))
    c = np.array(hit[0])
    o = sheet_on(skin, c, (-1, 0, 0), (0, .12, 1), (.088, .088), (0, -1, 0), mid="patch")
    kit.add("patch", o, kit.spine(g.coords(o.data)), dense=1.35)
    # blanket under the bag
    r = .058
    centre = np.array([-.014, (lo[1] + hi[1]) / 2 - .012, lo[2] - r * .80])      # leaves room for the pouch on the left hip
    high, lw = roll("blanket", centre, (1, 0, 0), .315, r, seed=5)
    kit.add("blanket", lw, kit.spine(g.coords(lw.data)), high=high, unwrap=60)
    for x in (-.27, .27):
        o = band("roll_strap", centre + np.array([x * .33, 0, 0]), (1, 0, 0), r * .92, .02, .0022)
        kit.add("roll_strap", o, kit.spine(g.coords(o.data)))
    # bottle in the side pocket
    zb = lo[2] + .028
    x = -(hi[0] - .030)
    y = (lo[1] + hi[1]) / 2 - .03
    prof = [(0, 0), (.028, .002), (.031, .010), (.031, .055), (.029, .062), (.031, .069), (.031, .13), (.027, .150), (.015, .166), (.0135, .172), (.0165, .173), (.0165, .190), (.013, .193), (0, .193)]
    o = lathe("bottle", prof, 12, "thermos", at=(x, y, zb), axis=(-.08, .05, 1))
    kit.add("bottle", o, kit.spine(g.coords(o.data)))
    shoulder_straps(kit, low, lambda s: (s * .062, lo[1] + .035, hi[2] - .045), lambda s: (s * (hi[0] - .035), lo[1] + .035, lo[2] + .055))
    # first-aid pouch on a waist belt, behind the left hip: further forward a raised thigh goes through it (survivor_fit.py)
    z = b.bone("Pelvis")[2] + .085
    belt(kit, z)
    q = g.load_source(os.path.join(SKETCHFAB, "first-aid-pouch", "gltf"), "scene.gltf",
                      {"medbag": ("nylon", tex("first-aid-pouch", "medbag")), "scizors": ("metal", tex("first-aid-pouch", "scizors")), "patch": ("patch", None),
                       "medbag_multicam": ("nylon", None)}, keep=r"(medbag|scizors)_0(\.\d+)?")
    g.normalise(q, 90, height=.150)
    g.set_coords(q.data, g.coords(q.data) * np.array([1, .72, 1]))
    lq = g.low_from(q, 900, voxel=.003)
    at = b.side(1, .072, z - .115)
    n = unit(np.array([.945, .326, 0]))
    for o in (q, lq):
        hang(o, at, n, (0, 0, 1), sink=-.004)
    w = kit.fixed(b.side(1, .072, z))
    kit.add("pouch", lq, w, high=q, unwrap=60)
    s2 = surface_of([q])
    cc = np.array(at) + np.array([0, 0, .108]) + np.cross(n, (0, 0, 1)) * -.032
    o = sheet_on(s2, cc, -np.cross(n, (0, 0, 1)), (0, 0, 1), (.036, .036), -n, mid="patch", n=(4, 4), lift=.0012)
    kit.add("patch_small", o, w, dense=1.3)
    armband(kit, 1)


def armband(kit, s, share=.40, width=.080, mid="cotton"):
    """A cloth band around the upper arm (s = 1: left)."""
    b = kit.body
    side = "L" if s > 0 else "R"
    a, c = b.bone(f"{side} UpperArm"), b.bone(f"{side} Forearm")
    axis = unit(c - a)
    o = a + (c - a) * share
    u = unit(np.cross(axis, (0, 1, 0)))
    v = np.cross(axis, u)
    pts = []
    for t in np.arange(12) / 12 * 2 * math.pi:
        d = u * math.cos(t) + v * math.sin(t)
        best, at = None, Vector(o)
        for _ in range(6):
            hit = b.bvh.ray_cast(at, Vector(d), .2)
            if hit[0] is None or np.linalg.norm(np.array(hit[0]) - o) > .085:
                break
            if hit[1].dot(Vector(d)) > 0:
                best = np.array(hit[0])
            at = hit[0] + Vector(d) * 1e-3
        if best is not None:
            pts.append(best)
    pts.append(pts[0])
    r = g.ribbon(b, "armband", pts, width, .0018, gap=.0035, n=22, across=4, mid=mid, rounds=6, round_edge=.1, cut=None)
    kit.add("armband", r, kit.worn(g.coords(r.data), ("Hand", "Finger", "Head", "Neck")), dense=1.1)


def guard(kit):
    b = kit.body
    sh = b.top(.10, .03)[2]
    q = np.load(os.path.join(g.WORK, "shapes", "rucksack.npz"))              # tools/art/rucksack.py
    p = g.make("rucksack", q["co"], q["tri"], q["mid"], st=q["st"].reshape(-1, 2))
    low = g.low_from(p, 4000, voxel=.0042)
    move = seat(kit, p, sh - .425, lean=3, sink=.016)
    g.set_coords(low.data, np.array([move(c) for c in g.coords(low.data)]))
    co = g.coords(low.data)
    kit.add("pack", low, kit.spine(co), high=p, unwrap=62)
    lo, hi = co.min(0), co.max(0)
    # a poncho lies on the flap, tight against the neck
    skin = surface_of([low])
    r = .058
    y = max(lo[1] + .075, b.back(0, hi[2] + .02)[1] + r + .012)
    tops = [skin.ray_cast(Vector((x, y + dy, 3)), Vector((0, 0, -1)))[0] for x in (-.09, -.045, 0, .045, .09) for dy in (-.03, 0, .03)]
    centre = np.array([0, y, np.quantile([t.z for t in tops if t], .7) + r * .50])
    high, lw = roll("poncho", centre, (1, 0, 0), .40, r, turns=2.6, seed=9)
    kit.add("poncho", lw, kit.spine(g.coords(lw.data)), high=high, unwrap=60)
    for x in (-.27, .27):
        o = band("roll_strap", centre + np.array([x * .40, 0, 0]), (1, 0, 0), r * .92, .022, .0025, mid="leather")
        kit.add("roll_strap", o, kit.spine(g.coords(o.data)))
    shoulder_straps(kit, low, lambda s: (s * .060, lo[1] + .035, hi[2] - .060), lambda s: (s * .150, lo[1] + .035, lo[2] + .05), web_mid="webbing", mid="strap")
    q = g.load_source(os.path.join(SKETCHFAB, "canteen", "gltf"), "scene.gltf", {"Material.002": ("plastic", tex("canteen", "Material.002"))})
    g.normalise(q, 0, height=.215)
    g.set_coords(q.data, g.coords(q.data) * np.array([1, .72, 1]))
    lq = g.low_from(q, 900, voxel=.003)
    y, z = lo[1] + .45 * (hi[1] - lo[1]), lo[2] + .035
    x = max(skin.ray_cast(Vector((-2, y + dy, z + dz)), Vector((1, 0, 0)))[0].x for dy in (-.03, 0, .03) for dz in (.05, .10, .15))
    for o in (q, lq):
        hang(o, (x, y, z), (-1, .15, 0), (-.05, 0, 1), sink=.006)
    kit.add("canteen", lq, kit.spine(g.coords(lq.data)), high=q, unwrap=60)


def along(o, a, b, out, turn=0.0):
    """Lay a long thing (its Z) from a to b, its +Y side towards `out`."""
    a, b = np.array(a, float), np.array(b, float)
    z = unit(b - a)
    y = unit(np.array(out, float) - (np.array(out, float) @ z) * z)
    x = np.cross(y, z)
    co = g.coords(o.data)
    mid = (co.min(0) + co.max(0)) / 2
    m = Matrix(np.stack([x, y, z], 1).tolist()).to_4x4()
    o.data.transform(Matrix.Translation(Vector((a + b) / 2)) @ m @ rot("Z", turn) @ Matrix.Translation(Vector(-mid)))
    return o


def loop_band(bvh, centre, side, width, thick, n=26, mid="webbing", name="loop", gap=.0012, span=None):
    """A strap around a bag in the plane through `centre` with normal `side`. span: (from, to) degrees, None = all around."""
    side = unit(np.array(side, float))
    u = unit(np.cross(side, (0, 0, 1)))
    v = np.cross(u, side)
    ang = np.arange(n) / n * 2 * math.pi if span is None else np.radians(np.linspace(span[0], span[1], n))
    P, N = [], []
    for t in ang:
        d = u * math.cos(t) + v * math.sin(t)
        hit = bvh.ray_cast(Vector(np.array(centre) + d * 1.0), Vector(-d), 1.0)
        P.append(np.array(hit[0]) if hit[0] else np.array(centre) + d * .1)
        N.append(np.array(hit[1]) if hit[0] else d)
    P, N = np.array(P), np.array(N)
    if span is None:
        for _ in range(2):
            N = unit(np.roll(N, 1, 0) + 2 * N + np.roll(N, -1, 0))
    prof = [(-width / 2, gap - .001), (-width / 2, gap + thick), (0, gap + thick * 1.15), (width / 2, gap + thick), (width / 2, gap - .001)]
    co = np.array([[P[i] + side * a + N[i] * h for a, h in prof] for i in range(n)]).reshape(-1, 3)
    closed = span is None
    f = g.grid_faces(n, 5, closed, False)
    step_ = np.linalg.norm(np.diff(np.vstack([P, P[:1]]), axis=0), axis=1)
    run = np.r_[0, np.cumsum(step_)]
    st = g.grid_st(n, 5, np.array([-width / 2 - thick, -width / 2, 0, width / 2, width / 2 + thick]), run, closed, False)
    uv = st.reshape(-1, 4, 2).copy()
    cut = np.floor(uv[..., 1].min(1) / .30)          # pieces short enough for the atlas
    uv[..., 0] += (cut * width * 1.6)[:, None]
    uv[..., 1] -= (cut * .30)[:, None]
    o = g.make(name, co, f, mid, st, uv=uv.reshape(-1, 2))
    g.check_facing(o, lambda c: unit(c - np.array(centre)))
    return o


def rope(kit, name, points, strands=6, r=.0052, wide=.026, flat=.55, n=46, seed=2):
    """A coil of rope worn across the body: (high, low, rows). The high mesh is made of twisted strands."""
    b = kit.body
    pts = list(points) + [np.array(points[0]) + np.array([1e-3, 0, 0])]
    p, no = g.lay(b, pts, .006 + wide * flat, n * 4, 16)
    tan = unit(np.gradient(p, axis=0))
    no = unit(no - (no * tan).sum(1, keepdims=True) * tan)
    side = np.cross(tan, no)
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    rng = np.random.default_rng(seed)
    parts = []
    for i in range(strands):
        a = 2 * math.pi * i / strands
        k1, k2, f1, f2 = rng.random(4) * 6
        t = run / run[-1] * 2 * math.pi
        w = math.cos(a) * (wide - r) * .92 + .0035 * np.sin(2 * t + k1) + .003 * np.sin(5 * t + k2)
        h = math.sin(a) * (wide - r) * flat + .0022 * np.sin(3 * t + f1)
        q = p + side * w[:, None] + no * h[:, None]
        q = g.resample(q, int(run[-1] / .0026))
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        o = g.tube("strand", q, r, 12, "rope", caps=False)
        me = o.data
        co = g.coords(me).reshape(len(q), 12, 3)
        th = np.arange(12) / 12 * 2 * math.pi
        lay = .80 + .26 * np.abs(np.cos(1.5 * (th[None] - s[:, None] / .021 * 2 * math.pi)))
        co = q[:, None] + (co - q[:, None]) * lay[..., None]
        g.set_coords(me, co.reshape(-1, 3))
        parts.append(o)
    high = g.join(parts, name)
    path = g.resample(p, n)
    nn = np.array([no[np.argmin(((p - x) ** 2).sum(1))] for x in path])
    low = g.tube(name + "_low", path, wide * 1.06, 8, "rope", caps=False, flat=flat * 1.10, up=nn)
    return high, low, n


def doctor(kit):
    b = kit.body
    p = g.load_source(os.path.join(SKETCHFAB, "messenger-bag", "gltf"), "scene.gltf", {"156_inch_messenger": ("leather", tex("messenger-bag", "156_inch_messenger"))})
    n = g.drop_islands(p, lambda lo, hi, c: (lo[0] < .02 and hi[0] > .98) or (hi[2] < .025) or ((hi[0] < .056 or lo[0] > .915) and hi[2] < .67))
    print("messenger: dropped", n)
    g.normalise(p, 180, width=.335)
    low = g.low_from(p, 2600, voxel=.0035)
    co = g.coords(low.data)
    tall = co[:, 2].max()
    a = math.radians(38)                            # from the middle of the back towards the left hip
    out = np.array([math.sin(a), math.cos(a), 0])
    z = b.bone("Pelvis")[2] + .10
    hit = max((b.outer((0, .0, h), out) for h in (z - .02, z - .10, z - .18)), key=lambda q: q @ out)
    right = np.array([-out[1], out[0], 0])
    at = np.array([0, 0, z - tall * .86]) + out * (hit @ out)
    for o in (p, low):
        hang(o, at, out + np.array([0, 0, .06]), (0, 0, 1), sink=.006)
    w = kit.fixed(b.outer((0, 0, z), out)) * .4 + b.bones_to(Pelvis=1) * .6
    kit.add("bag", low, w, high=p, unwrap=62)
    co = g.coords(low.data)
    rel = (co - at) @ right                         # + is towards the middle of the back? sorted below
    ends = []
    for s in (1, -1):
        k = np.abs(rel - s * np.abs(rel).max() * .97) < .02
        q = co[k & (co[:, 2] > at[2] + tall * .55)].mean(0)
        ends.append(q)
    ends.sort(key=lambda q: -q[1])                  # back end first
    sh = b.top(-.098, .015)
    zs = sh[2]
    e0, e1 = ends[0] + np.array([0, .004, .01]), ends[1] + np.array([0, 0, .01])
    pts = [e0] + pulled(b, e0, sh) + [sh, b.front(-.082, zs - .09), b.front(-.030, zs - .23), b.front(.045, zs - .37), b.side(1, -.045, zs - .50), e1]
    rows = 60
    o = g.ribbon(b, "sling", pts, .036, .003, gap=.0050, n=rows, across=4, mid="webbing", free=[(0, .02), (.98, 1)], rounds=12, round_edge=.12)
    kit.add("sling", o, kit.strap(o, [(0, .015, .14), (.985, 1, .14)], rows, to=lambda c: np.repeat(w[None], len(c), 0)))
    pad = b.push(sh, .004)[0]
    stethoscope(kit)


def pulled(b, low, high, at=(.37, .24, .10)):
    """Points on the back for a strap under load: straight from `low` to the shoulder, seen from behind. at: metres below the shoulder."""
    x = lambda z: low[0] + (high[0] - low[0]) * (z - low[2]) / (high[2] - low[2])
    return [b.back(x(high[2] - d), high[2] - d) for d in at if high[2] - d > low[2] + .04]


def stethoscope(kit):
    b = kit.body
    zn = b.bone("Neck")[2]
    def ring(ang, r, z):
        d = np.array([math.sin(ang), -math.cos(ang), 0])
        q = b.outer((0, .012, z), d, .16)
        return q if q is not None else np.array([0, .012, z]) + d * r
    left = [b.front(.052, zn - .235), b.front(.066, zn - .15), b.front(.070, zn - .075)]
    neck = [ring(math.radians(a), .07, z) for a, z in ((62, zn - .012), (110, zn + .012), (145, zn + .020), (180, zn + .022), (215, zn + .020), (250, zn + .012), (298, zn - .012))]
    right = [b.front(-.070, zn - .075), b.front(-.064, zn - .15), b.front(-.040, zn - .225), b.front(-.030, zn - .30)]
    pts = left + neck + right
    p, no = g.lay(b, pts, .0085, 40, 14)
    o = g.tube("tubing", p, .0052, 7, "rubber")
    kit.add("tubing", o, kit.worn(g.coords(o.data), ("UpperArm", "Forearm", "Hand", "Finger", "Head", "Socket")))
    end, n = p[-1], no[-1]
    chest = b.push(end + np.array([0, -.002, -.018]), .007)
    o = lathe("chestpiece", [(0, -.004), (.0195, -.004), (.021, -.001), (.021, .003), (.014, .006), (.012, .011), (.0145, .013), (.0145, .015), (0, .0155)], 14, "steel", at=chest[0], axis=chest[1])
    kit.add("chestpiece", o, kit.fixed(chest[0]))
    top = p[0]
    d = unit(np.array([.05, -.10, -1.0]))
    for s in (1, -1):                               # the two metal ear pipes hang on the left
        q = [top + np.array([0, 0, .012]), top + np.array([s * .006, -.004, -.02]), top + np.array([s * .017, -.006, -.055]), top + np.array([s * .015, -.006, -.092])]
        q = [b.push(x, .008)[0] for x in g.spline(q, 9)]
        o = g.tube("earpipe", q, .0026, 5, "steel")
        kit.add("earpipe", o, kit.fixed(top))


def torso_shell(kit, gap, hem, neck_back, v_depth, v_wide):
    """The trunk of the shirt lifted off as a vest: hem below the belt, V in front, armholes at the sleeve seams."""
    import bmesh
    b = kit.body
    hit = b.bvh.find_nearest(Vector(b.back(0, b.bone("Spine2")[2])))
    f = b.faces[hit[2]]
    isl = b.isl[b.tri[f][0]]
    # island of the trunk only: sleeves are separate UV islands of the same welded shirt, so go by UV islands
    face_isl = uv_island_of(b)
    want = face_isl[f]
    bm = bmesh.new()
    vs = {}
    tri = b.tri[face_isl == want]
    for t in tri:
        q = []
        for v in t:
            key = tuple(np.round(b.co[v] * 1e4).astype(int))
            if key not in vs:
                vs[key] = bm.verts.new(b.co[v])
            q.append(vs[key])
        if len(set(q)) == 3:
            try:
                bm.faces.new(q)
            except ValueError:
                pass
    bm.normal_update()

    def cut(test, co, no):
        bm.faces.ensure_lookup_table()
        fs = [x for x in bm.faces if test(x.calc_center_median())]
        geom = list({v for x in fs for v in x.verts}) + list({e for x in fs for e in x.edges}) + fs
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=True)
    zs = b.top(.09, .02)[2]
    cut(lambda c: True, (0, 0, b.bone("Spine")[2] - .005), (0, 0, -1))
    cut(lambda c: c.y > .0, (0, 0, neck_back), (0, 0, 1))

    def vee(tip):
        """Both sides are split along their line first: clearing at once would take faces of the other half along the middle with it."""
        def split(test, co, no):
            fs = [x for x in bm.faces if test(x.calc_center_median())]
            geom = list({v for x in fs for v in x.verts}) + list({e for x in fs for e in x.edges}) + fs
            bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=co, plane_no=no)

        split(lambda c: c.y < .03 and c.z > tip - .04, (0, 0, 0), (1, 0, 0))
        for s in (1, -1):
            split(lambda c: c.y < .03 and c.x * s > 0, (0, 0, tip), unit(np.array([-s * v_depth, 0, v_wide])))
        inside = lambda c: c.y < .03 and c.z > tip + abs(c.x) * v_depth / v_wide
        bmesh.ops.delete(bm, geom=[x for x in bm.faces if inside(x.calc_center_median())], context="FACES")

    vee(zs - v_depth + .032)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True, smooth=.6)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.verts.ensure_lookup_table()
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * gap
    for k in range(14):
        if k < 6:
            bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        to = {}                                         # the edges run smooth, not along the triangles of the shirt
        for v in bm.verts:
            q = [e.other_vert(v).co for e in v.link_edges if e.is_boundary]
            if len(q) == 2:
                to[v] = (q[0] + q[1] + v.co * 2) / 4
        for v, c in to.items():
            v.co = c
        for v in bm.verts:
            v.co = Vector(b.push(np.array(v.co), gap * .8)[0])
    vee(zs - v_depth)                                       # the neckline proper, through the smooth shell: straight whatever the shirt does underneath
    bmesh.ops.triangulate(bm, faces=[x for x in bm.faces if len(x.verts) > 3])
    bmesh.ops.dissolve_degenerate(bm, dist=.0012, edges=bm.edges[:])
    for k in range(3):                                      # its tip a little round
        to = {}
        for v in bm.verts:
            q = [e.other_vert(v).co for e in v.link_edges if e.is_boundary]
            if len(q) == 2 and abs(v.co.x) < .03 and v.co.y < 0 and v.co.z > zs - v_depth - .01:
                to[v] = (q[0] + q[1] + v.co * 2) / 4
        for v, c in to.items():
            v.co = c
    # hem: let the lowest ring down over the belt
    low = min(v.co.z for v in bm.verts)
    ring = [e for e in bm.edges if e.is_boundary and max(v.co.z for v in e.verts) < low + .03]
    z0 = low
    for k in range(3):
        r = bmesh.ops.extrude_edge_only(bm, edges=ring)
        new = [x for x in r["geom"] if isinstance(x, bmesh.types.BMVert)]
        ring = [x for x in r["geom"] if isinstance(x, bmesh.types.BMEdge)]
        for v in new:
            c = np.array([v.co.x, v.co.y])
            d = unit(c - np.array([0, .01]))
            z = z0 + (hem - z0) * (k + 1) / 3
            q = b.outer((0, .01, z), (d[0], d[1], 0))
            r_ = max(np.linalg.norm(c - np.array([0, .01])) + .003, (np.linalg.norm(q[:2] - np.array([0, .01])) if q is not None else 0) + gap + .004)
            v.co = Vector((d[0] * r_, .01 + d[1] * r_, z))
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if v.co.z < z0 + .02 and not v.is_boundary], factor=.4, use_axis_x=True, use_axis_y=True, use_axis_z=False)
    # short edges where the bone weights change fast: a big face cuts the corner of a bent back, and the shirt comes through it
    for _ in range(3):
        bm.verts.index_update()
        w = kit.worn([np.array(v.co) for v in bm.verts])
        long = [e for e in bm.edges if np.abs(w[e.verts[0].index] - w[e.verts[1].index]).sum() / 2 * e.calc_length() > .0045]
        if not long:
            break
        bmesh.ops.subdivide_edges(bm, edges=long, cuts=1)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        print(f"  vest: {len(long)} edges split, {len(bm.faces)} faces", flush=True)
    # a lip all around, so that no edge looks like paper
    bm.normal_update()
    rim = [e for e in bm.edges if e.is_boundary]
    look = {v: np.array(v.normal) for e in rim for v in e.verts}
    for _ in range(5):                                      # turning evenly along the edge
        look = {v: unit(n * 2 + sum(look[e.other_vert(v)] for e in v.link_edges if e.is_boundary)) for v, n in look.items()}
    look = {tuple(np.round(np.array(v.co), 6)): n for v, n in look.items()}
    r = bmesh.ops.extrude_edge_only(bm, edges=rim)
    for v in [x for x in r["geom"] if isinstance(x, bmesh.types.BMVert)]:      # straight in, across the cloth; towards the nearest point of the shirt it turned to the tips of the collar
        v.co = Vector(np.array(v.co) - look[tuple(np.round(np.array(v.co), 6))] * min(gap * .75, .008))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("vest")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("vest", me)
    bpy.context.collection.objects.link(o)
    me.attributes.new("mid", "INT", "FACE").data.foreach_set("value", np.full(len(me.polygons), MID["vest"], np.int32))
    me.uv_layers.new(name="UVMap")
    me.uv_layers.new(name="st")
    me.shade_smooth()
    g.check_facing(o, lambda c: unit(np.array([c[0], c[1] - .01, 0])))
    return o


def uv_island_of(b):
    """UV island per face of the body's LOD0."""
    me = b.me
    isl, *_ = g.uv_islands(me, me.uv_layers[0].name)
    return isl


def worker(kit):
    b = kit.body
    sh = b.top(.10, .02)[2]
    v = torso_shell(kit, .011, b.bone("Pelvis")[2] + .105, b.bone("Neck")[2] - .022, .19, .138)       # ends over the tool belt; the V stays clear of the collar
    kit.add("vest", v, kit.calm(v, kit.worn(g.coords(v.data))), unwrap=66)
    b2, z = VestBody(b, v), sh
    # a crowbar lies against the vest, its hook over the right shoulder blade, the claw above the left hip
    q = g.load_source(os.path.join(POLYHAVEN, "crowbar_01"), "crowbar_01_1k.gltf", {"crowbar_01": ("tool", os.path.join(POLYHAVEN, "crowbar_01", "textures", "crowbar_01"))})
    set_scale(q, .52)
    lq = g.shorter(g.low_from(q, 620))
    end, top = b2.back(.078, z - .485) + np.array([0, .012, 0]), b2.back(-.080, z - .045) + np.array([0, .012, 0])
    top = end + unit(top - end) * .52
    for o in (q, lq):
        along(o, end, top, (0, 1, 0), 90)
    clear(b2, (q, lq), (0, 1, 0), .001)
    kit.add("crowbar", lq, b.bones_to(Spine2=1), high=q, unwrap=55)
    # a coil of rope hangs flat on the back and holds it, on a webbing sling from the left shoulder to the right hip
    zc, rx, rz = sh - .215, .108, .150
    kit.body, own = VestBody(b2, lq), kit.body
    ring = [kit.body.back(rx * math.sin(t), zc + rz * math.cos(t)) for t in np.radians((0, 36, 72, 108, 138, 165, 192, 222, 252, 288, 321))]
    high, low, rows = rope(kit, "rope", ring, strands=7, r=.0056, wide=.024, flat=.62, n=34)
    kit.body = own
    cut_uv(low, 8, rows, .27)
    kit.add("rope", low, kit.spine(g.coords(low.data)), high=high)
    b3 = VestBody(b2, low)
    for t in (0, 125, 235):                         # where it is tied
        c, d = math.radians(t), math.radians(t + 6)
        at = np.array(b3.back(rx * math.sin(c), zc + rz * math.cos(c)))
        o = band("coil_tie", at + np.array([0, -.014, 0]), (math.cos(c) * rx, 0, -math.sin(c) * rz), .0265, .020, .002, oval=.70, down=(0, 1, 0), sides=12)
        kit.add("coil_tie", o, kit.spine(g.coords(o.data)))
    top = b2.top(.124, .015)                        # beside the tip of the collar, not over it
    pts = [b2.back(.030, zc + rz + .006) + np.array([0, .010, 0]), b2.back(.078, z - .035), top, b2.front(.100, z - .070), b2.front(.018, z - .215), b2.front(-.068, z - .335),
           b2.outer((0, -.045, z - .385), (-1, 0, 0)), b2.outer((0, .035, z - .390), (-1, 0, 0)), b2.back(-.058, zc - rz + .020) + np.array([0, .010, 0])]
    o = g.ribbon(b2, "sling", pts, .038, .003, gap=.0035, n=46, across=4, mid="webbing", free=[(0, .03), (.97, 1)], rounds=12, round_edge=.12, stiff=True)
    kit.add("sling", o, kit.strap(o, [(0, .02, .10), (.96, 1, .10)], 46))
    # radio on the left breast of the vest, clipped over the sling
    r = radio(kit, b2.front(.084, z - .155) + np.array([0, -.007, 0]), (0, 0, 1), .118, lean=(.10, -1, .10))


def clear(body, objects, out, gap):
    """Move things along `out` until the last of them (the low mesh) only just touches the clothes."""
    out = unit(np.array(out, float))
    need = -9.
    for c in g.coords(objects[-1].data):
        hit = body.cast(c + out * .6, -out)
        if hit is not None:
            need = max(need, (hit[0] - c) @ out + gap)
    for o in objects:
        g.set_coords(o.data, g.coords(o.data) + out * need)
    return need


class VestBody:
    """The body with something laid over it, for the next layer."""

    def __new__(cls, body, *objects):
        import copy
        n = copy.copy(body)
        co, tri = [body.co], [body.tri[body.faces]]
        base = len(body.co)
        w = [body.w]
        for o in objects:
            c = g.coords(o.data)
            co.append(c)
            tri.append(g.triangles(o.data) + base)
            w.append(np.array([body.weights_at(p) for p in c]))
            base += len(c)
        n.co, n.tri, n.w = np.vstack(co), np.vstack(tri), np.vstack(w)
        n.faces = np.arange(len(n.tri))
        n.bvh = BVHTree.FromPolygons([Vector(c) for c in n.co], [tuple(map(int, t)) for t in n.tri], all_triangles=True)
        return n


def set_scale(o, height):
    co = g.coords(o.data)
    size = np.ptp(co, axis=0).max()
    g.set_coords(o.data, (co - (co.min(0) + co.max(0)) / 2) * (height / size))
    return o


def radio(kit, at, up, height, lean=(0, -1, 0)):
    """Handheld radio clipped on, its face outwards."""
    b = kit.body
    q = g.load_source(os.path.join(SKETCHFAB, "walkie-talkie", "gltf"), "scene.gltf", {"Chacker": ("plastic", tex("walkie-talkie", "Chacker"))})
    g.normalise(q, 180, height=height * 1.48)
    lq = g.low_from(q, 700)
    for o in (q, lq):
        hang(o, np.array(at) + np.array([0, 0, -height * .5]), lean, up, sink=.004)
    kit.add("radio", lq, kit.fixed(at), high=q, unwrap=55)
    return lq


def striped_sack(w, d, h, U, V):
    """The woven market bag as it hangs when full: flat towards the back, lumps of what is inside. Origin: middle of the lower edge of its flat side."""
    u, v = np.arange(U) / U * 2 * math.pi, np.linspace(-math.pi / 2, math.pi / 2, V)
    pw = lambda x, e: np.sign(x) * np.abs(x) ** e
    X = pw(np.cos(v), .42)[:, None] * pw(np.cos(u), .50)[None]
    Y = pw(np.cos(v), .42)[:, None] * pw(np.sin(u), .62)[None]
    Z = np.repeat(pw(np.sin(v), .55)[:, None], U, 1)
    sagging = 1 + .10 * np.clip(-Z, 0, 1) - .10 * np.clip(Z, 0, 1)
    top_pinch = 1 - .42 * np.clip((Z - .55) / .45, 0, 1) ** 1.3
    co = np.stack([X * w / 2 * sagging, np.where(Y < 0, Y * .55, Y) * d * .66 * sagging * top_pinch, Z * h / 2], -1)
    lump = sum(a * np.sin(np.stack([X * w / 2, Y * d / 2, Z * h / 2], -1) @ np.array(k) + f)            # what is inside shows through
               for a, k, f in ((.0055, (38, 10, 21), .4), (.0045, (-17, 25, 44), 2.1), (.0040, (52, -30, -12), 4.0), (.0030, (9, 60, 66), 1.2)))
    co = co * (1 + lump / np.maximum(np.linalg.norm(co, axis=-1), .05))[..., None]
    co[..., 0] += .006 * np.sin(3 * Z + 1) + .004 * np.sin(7 * Y)
    co = co.reshape(-1, 3)
    f = [tuple(q) for q in g.grid_faces(V, U, False, True)]
    st = g.grid_st(V, U, np.arange(U + 1) / U * 1.1, np.linspace(0, h, V), False, True)
    o = g.make("sack", co, f, "sack", st)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(o.data)
    bm.free()
    o.data.shade_smooth()
    return g.normalise(o, 0, height=h)


def vendor(kit):
    b = kit.body
    sh = b.top(.09, .03)[2]
    o = striped_sack(.35, .20, .375, 26, 15)
    seat(kit, o, sh - .412, lean=-3, sink=.022)
    c = g.coords(o.data)
    kit.add("sack", o, kit.spine(c), unwrap=62)
    lo, hi = c.min(0), c.max(0)
    skin = surface_of([o])
    centre = (lo + hi) / 2
    for s in (1, -1):
        x = loop_band(skin, centre + np.array([s * .088, 0, 0]), (1, 0, 0), .030, .0022, n=26, name="handle")
        kit.add("handle", x, kit.spine(g.coords(x.data)))
    # a rolled mat on top, low behind the neck: when she runs her head goes back and the brim of the hat comes down (survivor_fit.py)
    r = .042
    m = np.array([0, max(lo[1] + .080, b.back(0, hi[2] + .02)[1] + r + .008), hi[2] + r * .35])
    high, lw = roll("mat", m, (1, 0, 0), .44, r, turns=4.2, mid="mat", seed=11, squeeze=(-.25, .25), oval=.94)
    kit.add("mat", lw, kit.spine(g.coords(lw.data)), high=high, unwrap=60)
    for s in (1, -1):
        x = band("mat_tie", m + np.array([s * .25 * .44, 0, 0]), (1, 0, 0), r * .93, .010, .0022, mid="rope", oval=.94)
        kit.add("mat_tie", x, kit.spine(g.coords(x.data)))
    shoulder_straps(kit, o, lambda s: (s * .060, lo[1] + .03, hi[2] - .05), lambda s: (s * (hi[0] - .05), lo[1] + .03, lo[2] + .05), width=.036, pad=.0035, mid="webbing", web_mid="webbing", chest=False)
    q = g.load_source(os.path.join(POLYHAVEN, "plastic_thermos"), "plastic_thermos_1k.gltf", {"plastic_thermos": ("thermos", os.path.join(POLYHAVEN, "plastic_thermos", "textures", "plastic_thermos"))})
    g.normalise(q, 180, height=.265)                # its handle to the back
    lq = g.shorter(g.low_from(q, 760))
    y, z = centre[1] - .01, lo[2] + .02
    at = max(skin.ray_cast(Vector((2, y, z + dz)), Vector((-1, 0, 0)))[0].x for dz in (.05, .10, .15, .20))
    for x in (q, lq):
        hang(x, (at, y, z), (1, .1, 0), (.02, 0, 1), sink=.008)
    kit.add("thermos", lq, kit.spine(g.coords(lq.data)), high=q, unwrap=58)
    # money pouch behind the right hip, where no raised thigh reaches it
    z = b.bone("Pelvis")[2] + .10
    belt(kit, z, width=.030)
    q = g.load_source(os.path.join(SKETCHFAB, "first-aid-pouch", "gltf"), "scene.gltf",
                      {"medbag": ("nylon", tex("first-aid-pouch", "medbag")), "medbag_multicam": ("nylon", None), "scizors": ("metal", None), "patch": ("patch", None)}, keep=r"medbag_0(\.\d+)?")
    g.normalise(q, -90, height=.125)
    g.set_coords(q.data, g.coords(q.data) * np.array([1.30, .62, 1]))
    lq = g.low_from(q, 760, voxel=.003)
    at = b.side(-1, .072, z)
    n = unit(np.array([-.945, .326, 0]))
    for x in (q, lq):
        hang(x, at + np.array([0, 0, -.085]), n, (0, 0, 1), sink=-.004)
    kit.add("pouch", lq, kit.fixed(at), high=q, unwrap=60)


def mechanic(kit):
    b = kit.body
    sh = b.top(.10, .02)[2]
    p = g.load_source(os.path.join(SKETCHFAB, "backpack-black", "gltf"), "scene.gltf",
                      {"BackPack": ("nylon", tex("backpack-black", "BackPack")), "Zips_and_Buckles": ("plastic", tex("backpack-black", "Zips_and_Buckles"))}, drop=r"Object_(35|37|5|9)")
    g.normalise(p, -90, height=.44)
    low = g.low_from(p, 3200, voxel=.0045)
    move = seat(kit, p, sh - .425, lean=-3)
    g.set_coords(low.data, np.array([move(c) for c in g.coords(low.data)]))
    co = g.coords(low.data)
    kit.add("pack", low, kit.spine(co), high=p, unwrap=62)
    lo, hi = co.min(0), co.max(0)
    skin = surface_of([low])
    # a coil of motorbike tube tied to the back of it
    R, r = .108, .0185
    centre = np.array([.012, 0, lo[2] + .60 * (hi[2] - lo[2])])
    parts, lows = [], []
    for k, (dx, dz, lift, rr) in enumerate(((0, 0, .0, R), (.012, -.020, .024, R * .94))):
        t = np.arange(40) / 40 * 2 * math.pi
        ring = np.stack([centre[0] + dx + rr * np.cos(t) * .96, np.zeros(40), centre[2] + dz + rr * np.sin(t) * 1.10], 1)
        for i, q in enumerate(ring):
            hit = skin.ray_cast(Vector((q[0], 1, q[2])), Vector((0, -1, 0)))
            ring[i, 1] = (hit[0].y if hit[0] else hi[1] - .02) + r * .62 + lift
        ring[:, 1] = np.maximum(ring[:, 1], np.median(ring[:, 1]) - .004)
        for _ in range(6):
            ring[:, 1] = (np.roll(ring[:, 1], 1) + 2 * ring[:, 1] + np.roll(ring[:, 1], -1)) / 4
        o = g.tube("tube", ring, r, 9, "rubber", closed=True, flat=.70, up=(0, 1, 0))
        cut_uv(o, 9, 40, .27)
        kit.add(f"tube{k + 1}", o, kit.spine(g.coords(o.data)))
    for a in (60, 240):
        t = math.radians(a)
        q = np.array([centre[0] + .006 + R * math.cos(t) * .95, 0, centre[2] - .01 + R * math.sin(t) * 1.08])
        y = skin.ray_cast(Vector((q[0], 1, q[2])), Vector((0, -1, 0)))[0].y
        o = band("tie", np.array([q[0], y + r * .62 + .012, q[2]]), (-math.sin(t), 0, math.cos(t)), .030, .012, .002, mid="rubber", oval=.95, down=(0, 1, 0), sides=12)
        kit.add("tie", o, kit.spine(g.coords(o.data)))
    # pipe wrench on the right side
    q = g.load_source(os.path.join(POLYHAVEN, "pipe_wrench"), "pipe_wrench_1k.gltf", {"pipe_wrench": ("tool", os.path.join(POLYHAVEN, "pipe_wrench", "textures", "pipe_wrench"))})
    set_scale(q, .43)
    lq = g.shorter(g.low_from(q, 900))
    x = -(hi[0] + .010)
    for o in (q, lq):
        along(o, (x, lo[1] + .085, lo[2] + .04), (x + .004, lo[1] + .075, lo[2] + .47), (-1, 0, 0), 90)
    kit.add("wrench", lq, kit.spine(np.repeat(np.array([[0, 0, sh]]), len(lq.data.vertices), 0)), high=q, unwrap=55)
    for z in (.12, .30):
        o = loop_strap(skin, x, lo, z)
        kit.add("wrench_loop", o, kit.spine(g.coords(o.data)))
    shoulder_straps(kit, low, lambda s: (s * .062, lo[1] + .035, hi[2] - .06), lambda s: (s * (hi[0] - .035), lo[1] + .03, lo[2] + .05))
    headlamp(kit)
    rag(kit)


def rag(kit):
    """An oily rag stuffed into the right back pocket: gathered at the mouth, loose folds below."""
    b = kit.body
    z = b.bone("Pelvis")[2] + .045
    U, V, wide, tall = 13, 11, .115, .185
    u, t = np.linspace(-1, 1, U), np.linspace(0, 1, V)
    P = np.zeros((V, U, 3))
    for i, k in enumerate(t):
        half = wide / 2 * (.42 + .58 * min(1, k * 2.2) ** .7)
        for j, x in enumerate(u):
            low = 1 + .10 * math.sin(2.3 * x + .8) + .06 * math.sin(6 * x)
            q = b.back(-.088 - .010 * k + x * half, z + .014 - k * tall * low)
            depth = .004 + (.012 * (1 - k) + .010 * k) * (.5 + .5 * math.sin(7.5 * x + 1.2 + .9 * k)) + .006 * math.exp(-(k / .10) ** 2)
            P[i, j] = b.push(q, depth)[0]
    for _ in range(2):
        P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4
    s_, r_ = u * wide / 2, t * tall
    o = g.make("rag", P.reshape(-1, 3), g.grid_faces(V, U), "cotton", g.grid_st(V, U, s_, r_), uv=g.grid_st(V, U, s_, r_))
    g.check_facing(o, lambda c: np.array([0, 1., 0]))
    m = o.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset = .0022, -1
    g.apply(o, m)
    g.unwrap(o, 70)
    kit.add("rag", o, kit.worn(g.coords(o.data)))


def cut_uv(o, sides, rings, length):
    """Cut the strip UVs of a closed tube into pieces that fit the atlas."""
    me = o.data
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers["UVMap"].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 4, 2)
    wide = uv[..., 0].max()
    k = np.floor(uv[..., 1].min(1) / length + 1e-4)
    uv[..., 0] += (k * wide * 1.25)[:, None]
    uv[..., 1] -= (k * length)[:, None]
    me.uv_layers["UVMap"].data.foreach_set("uv", uv.ravel())


def loop_strap(skin, x, lo, z):
    """A short strap over the wrench, sewn to the side of the bag."""
    pts, y0 = [], lo[1] + .080
    for a in np.linspace(-90, 90, 9):
        t = math.radians(a)
        pts.append(np.array([x + .012 - .034 * math.cos(t), y0 + .036 * math.sin(t), lo[2] + z]))
    P = np.array(pts)
    n = unit(P - np.array([x + .012, y0, lo[2] + z]))
    w, th = .022, .002
    co = np.array([[P[i] + np.array([0, 0, a]) + n[i] * h for a, h in ((-w / 2, 0), (-w / 2, th), (w / 2, th), (w / 2, 0))] for i in range(len(P))]).reshape(-1, 3)
    f = g.grid_faces(len(P), 4)
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    st = g.grid_st(len(P), 4, np.array([-w / 2 - th, -w / 2, w / 2, w / 2 + th]), run)
    o = g.make("loop", co, f, "webbing", st, uv=st)
    g.check_facing(o, lambda c: unit(c - np.array([x + .012, y0, lo[2] + z])))
    return o


def headlamp(kit):
    """The band follows this head: every point keeps its distance from the band's middle line, and that line is laid on the hair."""
    b = kit.body
    q = g.load_source(os.path.join(SKETCHFAB, "headlamp", "gltf"), "scene.gltf",
                      {"Material_black_fabric": ("webbing", tex("headlamp", "Material_black_fabric")), "Material_black_plastic": ("plastic", tex("headlamp", "Material_black_plastic")),
                       "Material_black_rubber": ("rubber", tex("headlamp", "Material_black_rubber")), "Material_glass": ("glass", tex("headlamp", "Material_glass")),
                       "Material_grey_plastic": ("plastic", tex("headlamp", "Material_grey_plastic"))})
    lq = g.low_from(q, 1500)
    c = g.coords(q.data)
    me = q.data
    mid = np.empty(len(me.polygons), np.int32)
    me.attributes["mid"].data.foreach_get("value", mid)
    cloth = np.unique([v for p, m in zip(me.polygons, mid) if m == MID["webbing"] for v in p.vertices])
    f = c[cloth]                                                # the woven bands: one around, one over the crown
    cx, R = (f[:, 0].min() + f[:, 0].max()) / 2, np.ptp(f[:, 0]) / 2
    cy = f[:, 1].max() - R
    z = b.bone("Head")[2] + .112
    l, r = b.cast((.4, .01, z), (-1, 0, 0))[0], b.cast((-.4, .01, z), (1, 0, 0))[0]
    fr, bk = b.cast((0, -.5, z), (0, 1, 0))[0], b.cast((0, .5, z), (0, -1, 0))[0]
    at, k = np.array([(l[0] + r[0]) / 2, (fr[1] + bk[1]) / 2, z]), (l[0] - r[0]) / 2 / R
    f = (f - [cx, cy, 0]) * k
    turn = np.radians(np.arange(0, 360, 5))
    # around: nominal radius of the band and of the head per direction (0 = forehead)
    a = np.arctan2(f[:, 0], -f[:, 1]) % (2 * math.pi)
    d = np.hypot(f[:, 0], f[:, 1])
    ring = np.abs(f[:, 2]) < .024 * k
    near = lambda v, w, t: np.median(w[np.abs((v - t + math.pi) % (2 * math.pi) - math.pi) < math.radians(9)])
    own = np.array([near(a[ring], d[ring], t) for t in turn])
    head = np.array([np.linalg.norm((b.cast(at + np.array([math.sin(t), -math.cos(t), 0]) * .5 + [0, 0, .012 * math.cos(t)], (-math.sin(t), math.cos(t), 0))[0] - at)[:2]) for t in turn])
    head = np.maximum(head, (np.roll(head, 1) + np.roll(head, -1)) / 2)
    for _ in range(2):
        head = (np.roll(head, 1) + 2 * head + np.roll(head, -1)) / 4
    # over the crown: the same in the plane of the nose
    up = np.radians(np.arange(5, 180, 5))
    crown = (np.abs(f[:, 0]) < .035 * k) & (f[:, 2] > .026 * k)
    e, h = np.arctan2(f[:, 2], -f[:, 1]), np.hypot(f[:, 1], f[:, 2])
    own2 = np.array([np.median(h[crown][np.argsort(np.abs(e[crown] - t))[:8]]) for t in up])
    head2 = np.array([np.linalg.norm(b.cast(at + np.array([0, -math.cos(t), math.sin(t)]) * .5, (0, math.cos(t), -math.sin(t)))[0] - at) for t in up])
    head2 = np.maximum(head2, np.r_[head2[:1], (head2[:-2] + head2[2:]) / 2, head2[-1:]])
    plate = np.quantile(c[:, 1], .0) + .056                      # everything in front of it is the lamp itself
    lift = head[0] + .003 - own[0]
    for o in (q, lq):
        c = g.coords(o.data)
        p = (c - [cx, cy, 0]) * k
        a = np.arctan2(p[:, 0], -p[:, 1]) % (2 * math.pi)
        d = np.hypot(p[:, 0], p[:, 1])
        move = np.interp(a, np.r_[turn, 2 * math.pi], np.r_[head - own, head[0] - own[0]]) + .0022
        flat = p * np.array([1, 1, 0]) / np.maximum(d, 1e-6)[:, None]
        out = p + flat * move[:, None]
        e, h = np.arctan2(p[:, 2], -p[:, 1]), np.hypot(p[:, 1], p[:, 2])
        over = (np.abs(p[:, 0]) < .035 * k) & (p[:, 2] > .026 * k) & (c[:, 1] > plate)
        m2 = np.interp(e, up, head2 - own2) + .0022
        dirs = np.stack([np.zeros(len(p)), -np.cos(e), np.sin(e)], 1)
        out[over] = (p + dirs * m2[:, None])[over]
        lamp = c[:, 1] < plate
        out[lamp] = p[lamp] + np.array([0, -lift, 0])
        out[:, 2] += -.012 * out[:, 1] / max(abs(head[0]), 1e-3)    # a little higher on the forehead than behind
        g.set_coords(o.data, out + at)
    kit.add("headlamp", lq, b.bones_to(Head=1), high=q, unwrap=55, dense=1.2)


PEOPLE = {"Worker": worker, "Nurse": nurse, "Doctor": doctor, "Guard": guard, "Vendor": vendor, "Mechanic": mechanic}


# ---------------------------------------------------------------- out

def check(kit):
    """What every kit has to pass before anything is written: near the person, no torn faces, everything holds on to something."""
    b, bad, parts = kit.body, [], []
    lo, hi = b.co.min(0) - .25, b.co.max(0) + .25
    for p in kit.pieces:
        me = p["low"].data
        c, t = g.coords(me), g.triangles(me)
        out = max((lo - c).max(), (c - hi).max())
        if out > 0:
            bad.append(f"{p['name']}: {out * 100:.0f} cm outside the box around the body")
        e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
        long = np.linalg.norm(c[e[:, 0]] - c[e[:, 1]], axis=1) > .15
        if long.any():
            n = unit(np.cross(c[t[:, 1]] - c[t[:, 0]], c[t[:, 2]] - c[t[:, 0]]))
            for k in np.unique(e[long], axis=0):
                f = np.flatnonzero((e == k).all(1)) % len(t)
                if not (p["name"] in ("pack", "bag", "sack") and len(f) == 2 and n[f[0]] @ n[f[1]] > .94):
                    bad.append(f"{p['name']}: an edge of {np.linalg.norm(c[k[0]] - c[k[1]]) * 100:.0f} cm")
                    break
        q = c[t]
        pts = np.concatenate([c, q.mean(1), (q[:, 0] + q[:, 1]) / 2, (q[:, 1] + q[:, 2]) / 2, (q[:, 2] + q[:, 0]) / 2])
        parts.append((pts, BVHTree.FromPolygons([Vector(x) for x in c], [tuple(map(int, f)) for f in t], all_triangles=True)))
    def near(tree, pts, reach):
        best = 9.
        for x in pts:
            hit = tree.find_nearest(Vector(x), min(reach, best))
            if hit[0] is not None:
                best = min(best, hit[3])
        return best
    gap = [near(b.bvh, pts, .2) for pts, _ in parts]
    held = [d < .01 for d in gap]
    while True:                                     # a roll holds on to the bag, the bag to the clothes
        new = [i for i in range(len(parts)) if not held[i] and any(held[j] and near(parts[j][1], parts[i][0], .01) < .01 for j in range(len(parts)))]
        if not new:
            break
        for i in new:
            held[i] = True
    bad += [f"{p['name']}: touches nothing, {gap[i] * 100:.1f} cm from the body" for i, p in enumerate(kit.pieces) if not held[i]]
    print("CHECK", b.name, "nearest to the body in mm:", ", ".join(f"{p['name']} {gap[i] * 1000:.0f}" for i, p in enumerate(kit.pieces)), flush=True)
    return bad


def finish(kit, folder, size, shape_only):
    pieces = kit.pieces
    if os.path.exists(os.path.join(folder, "low.npz")):
        os.remove(os.path.join(folder, "low.npz"))
    bad = check(kit)
    for line in bad:
        print("CHECK FAILED", kit.body.name, line, flush=True)
    if bad and not shape_only:
        raise ValueError(f"{kit.body.name}: {len(bad)} faults, nothing written")
    lows = [p["low"] for p in pieces]
    density, filled = g.pack(lows, size=size)
    print(f"ATLAS {density:.0f} px/m at {size}, filled {filled:.0%}")
    co, no, tri, uv, w, piece, tan = [], [], [], [], [], [], []
    base = 0
    for i, p in enumerate(pieces):
        me = p["low"].data
        c, t = g.coords(me), g.triangles(me)
        lt = np.empty(len(me.loop_triangles) * 3, np.int32)
        me.loop_triangles.foreach_get("loops", lt)
        u = np.empty(len(me.loops) * 2)
        me.uv_layers["UVMap"].data.foreach_get("uv", u)
        n = np.empty(len(me.loops) * 3)
        me.corner_normals.foreach_get("vector", n)
        co.append(c)
        tri.append(t + base)
        uv.append(u.reshape(-1, 2)[lt].reshape(-1, 3, 2))
        no.append(n.reshape(-1, 3)[lt].reshape(-1, 3, 3))
        w.append(p["w"])
        piece.append(np.full(len(t), i))
        base += len(c)
    os.makedirs(folder, exist_ok=True)
    np.savez_compressed(os.path.join(folder, "low.npz"), co=np.vstack(co), tri=np.vstack(tri), uv=np.concatenate(uv), no=np.concatenate(no), w=np.vstack(w),
                        piece=np.concatenate(piece), names=np.array([p["name"] for p in pieces]), bones=np.array(kit.body.bones), density=density, size=size)
    print("LOW", sum(len(t) for t in tri), "triangles")
    if shape_only:
        return
    # Pieces that show themselves (straps, buckles, patches) become one mesh and one bake. Only for the occlusion is everything
    # in sight at once: Cycles reads the whole scene again for every bake.
    ground = bpy.data.objects.new("ground", kit.body.me.copy())
    bpy.context.collection.objects.link(ground)
    jobs = []
    for group in sorted({p.get("group", 0) for p in pieces}):         # things that are never worn together do not shade each other
        some = [p for p in pieces if p.get("group", 0) == group]
        jobs += [(p["low"], p["high"], group) for p in some if p["high"] is not p["low"]]
        own = [g.copy(p["low"], "own") for p in some if p["high"] is p["low"]]
        if own:
            jobs.append((g.join(own, "own"), None, group))
    solid = {k: [high or low for low, high, group in jobs if group == k] + [ground] for k in {group for *_, group in jobs}}
    every = lows + [x for k in solid.values() for x in k]

    def show(*some):
        for o in every:
            o.hide_render = o not in some

    maps = {}
    bpy.context.scene.world = bpy.data.worlds.new("W")
    bpy.context.scene.world.light_settings.distance = .22
    for what, samples in (("colour", 4), ("surface", 1), ("normal", 4), ("position", 1), ("shape", 1), ("st", 1), ("ao", 32)):
        target = g.new_target(what, size)
        for k, (low, high, group) in enumerate(jobs):
            show(low, *(solid[group] if what == "ao" else [high or low]))
            g.bake(low, high, what, target, clear=k == 0, reach=.010, samples=samples)
        a = g.pixels(target)
        maps[what] = a[..., :3].astype(np.float16 if what not in ("position", "st") else np.float32)
        bpy.data.images.remove(target)
        print("BAKED", what, flush=True)
    np.savez(os.path.join(folder, "maps.npz"), **maps)
    if len(solid) > 1:
        return
    # the clothes under the gear are in its shade, and in the shade of the person's own arms and hair
    show(*solid[jobs[0][2]])
    ground.data.uv_layers[0].name = "UVMap"
    bpy.context.scene.world.light_settings.distance = .30
    target = g.new_target("body_ao", 1024)
    g.bake(ground, None, "ao", target, clear=True, samples=48)
    a = g.pixels(target)
    np.savez_compressed(os.path.join(folder, "body_ao.npz"), ao=a[..., 0].astype(np.float16), cover=a[..., 3] > .5)
    print("BAKED body", flush=True)


def write_body(body, folder):
    """The bare numbers of the body for tools/art/survivor_cloth.py."""
    me = body.me
    lt = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("loops", lt)
    lt = lt.reshape(-1, 3)
    n = np.empty(len(me.loops) * 3)
    me.corner_normals.foreach_get("vector", n)
    os.makedirs(folder, exist_ok=True)
    np.savez_compressed(os.path.join(folder, "body.npz"), co=body.co, tri=body.tri, uv=body.uv[lt], no=n.reshape(-1, 3)[lt], w=body.w.astype(np.float32),
                        bones=np.array(body.bones), heads=np.array([body.heads[b] for b in body.bones]))


def main():
    p = argparse.ArgumentParser()
    p.add_argument("name")
    p.add_argument("--shape", action="store_true")
    p.add_argument("--size", type=int, default=2048)
    a = p.parse_args(sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g.IMAGES.clear()
    body = g.Body(a.name)
    for o in body.lods:
        o.hide_render = True
    kit = Kit(body)
    write_body(body, os.path.join(g.WORK, a.name))
    PEOPLE[a.name](kit)
    finish(kit, os.path.join(g.WORK, a.name), a.size, a.shape)
    print("GEAR OK", a.name)


if __name__ == "__main__":
    main()
