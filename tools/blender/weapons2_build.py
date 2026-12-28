"""The two weapons found on the road, modelled here from nothing: Weapon_Smg (a workshop-made submachine gun) and
Weapon_Machete. Same file contract as weapon_build.py: metres, Y up, +Z along the barrel or blade, origin in the middle
of the grip, objects <Part>_LOD<n> with their own pivots, empties Socket_*. Written right-handed: the right side of the
weapon is -X here, Unity mirrors it.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/weapons2_build.py -- bake  [Smg|Machete]
    python -I tools/blender/weapons2_textures.py [Smg|Machete]
    tools\\blender.cmd ... --python tools/blender/weapons2_build.py -- finish [Smg|Machete]
"""
import json, math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _lodlib as lib  # noqa: E402
import weapon_build as W  # noqa: E402
import _sights as sights  # noqa: E402

ROOT = W.ROOT
WORK = os.path.join(ROOT, ".tmp", "asset-work", "weapons2")
PIPE, DARK, WOOD, TAPE, CLOTH, BLADE, WELD, WIRE, RED, BRASS, BORE = range(1, 12)
BAKE = 2048


class Mesh:
    def __init__(self):
        self.v, self.f, self.m, self.s = [], [], [], []

    def add(self, v, f, mat, seed=0.0, mats=None):
        b = len(self.v)
        self.v += [Vector(p) for p in v]; self.f += [tuple(b + i for i in q) for q in f]
        self.m += mats or [mat] * len(f); self.s += [seed] * len(f)

    def loft(self, rings, mat, seed=0.0, caps=True, mats=None):
        n = len(rings[0]); v = [p for r in rings for p in r]; k = len(rings)
        f = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(k - 1) for i in range(n)]
        ms = [(mats[j] if mats else mat) for j in range(k - 1) for _ in range(n)]
        if caps:
            f += [tuple(reversed(range(n))), tuple((k - 1) * n + i for i in range(n))]; ms += [mats[0] if mats else mat, mats[-1] if mats else mat]
        self.add(v, f, mat, seed, ms)

    def turn(self, profile, mat, c=(0, 0, 0), axis="z", seg=20, seed=0.0, caps=True, mats=None):
        """profile: (radius, position along the axis)."""
        e = {"x": (Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))), "y": (Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 1, 0))), "z": (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))}[axis]
        c = Vector(c)
        self.loft([[c + (e[0] * math.cos(2 * math.pi * i / seg) + e[1] * math.sin(2 * math.pi * i / seg)) * r + e[2] * t for i in range(seg)] for r, t in profile], mat, seed, caps, mats)

    def tube(self, pts, r, mat, seg=8, seed=0.0, closed=False, flat=None):
        """flat: (half width along X, half thickness) for a strip instead of a rod."""
        pts = [Vector(p) for p in pts]; rings, n = [], len(pts)
        up = None
        for i, p in enumerate(pts):
            a, b = pts[i - 1] if i or closed else p, pts[(i + 1) % n] if i + 1 < n or closed else p
            t = (b - a).normalized()
            if flat:
                s, up = Vector((1, 0, 0)), t.cross(Vector((1, 0, 0))).normalized()
                rings.append([p + s * x * flat[0] + up * y * flat[1] for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]); continue
            up = t.orthogonal().normalized() if up is None else (up - t * up.dot(t)).normalized()
            s = t.cross(up)
            rr = r[i] if hasattr(r, "__len__") else r
            rings.append([p + (up * math.cos(2 * math.pi * k / seg) + s * math.sin(2 * math.pi * k / seg)) * rr for k in range(seg)])
        if closed:
            rings.append(rings[0])
        self.loft(rings, mat, seed, not closed)

    def box(self, c, s, mat, bevel=0.0, m=None, seed=0.0):
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((*s, 1)))
        if bevel:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, profile=.6, affect="EDGES")
        bm.verts.index_update(); m = Matrix.Translation(c) @ (m or Matrix())
        self.add([m @ v.co for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces], mat, seed); bm.free()

    def shell(self, c, ro, ri, zs, seg, keep, mat, inner=None, seed=0.0):
        """A pipe with windows: cell (angle i, length j) exists where keep(angle in degrees, z) says so."""
        nz = len(zs) - 1; a = [2 * math.pi * i / seg for i in range(seg)]
        on = lambda i, j: 0 <= j < nz and keep(math.degrees(a[i % seg]) + 180 / seg, (zs[j] + zs[j + 1]) / 2)
        p = lambda r, i, j: (c[0] + r * math.cos(a[i % seg]), c[1] + r * math.sin(a[i % seg]), zs[j])
        for j in range(nz):
            for i in range(seg):
                if not on(i, j):
                    continue
                self.add([p(ro, i, j), p(ro, i + 1, j), p(ro, i + 1, j + 1), p(ro, i, j + 1)], [(0, 1, 2, 3)], mat, seed)
                self.add([p(ri, i, j), p(ri, i + 1, j), p(ri, i + 1, j + 1), p(ri, i, j + 1)], [(3, 2, 1, 0)], inner or mat, seed)
                for miss, q in ((not on(i - 1, j), ((ro, i, j), (ro, i, j + 1), (ri, i, j + 1), (ri, i, j))), (not on(i + 1, j), ((ri, i + 1, j), (ri, i + 1, j + 1), (ro, i + 1, j + 1), (ro, i + 1, j))),
                                (not on(i, j - 1), ((ri, i, j), (ri, i + 1, j), (ro, i + 1, j), (ro, i, j))), (not on(i, j + 1), ((ro, i, j + 1), (ro, i + 1, j + 1), (ri, i + 1, j + 1), (ri, i, j + 1)))):
                    if miss:
                        self.add([p(*x) for x in q], [(0, 1, 2, 3)], mat, seed)

    def bead(self, c, r, z, rng, mat=WELD, arc=(0, 360), t=.0024, n=26):
        """A weld seam round a pipe: a rod of uneven thickness."""
        pts = [math.radians(arc[0] + (arc[1] - arc[0]) * i / n) for i in range(n if arc[1] - arc[0] >= 360 else n + 1)]
        self.tube([(c[0] + (r + .0003) * math.cos(a), c[1] + (r + .0003) * math.sin(a), z + rng.uniform(-.0005, .0005)) for a in pts], [t * rng.uniform(.75, 1.2) for _ in pts], mat, 6, closed=arc[1] - arc[0] >= 360)

    def object(self, name, pivot):
        me = bpy.data.meshes.new(name); me.from_pydata([v - pivot for v in self.v], [], self.f); me.update()
        I = me.attributes.new("ID", "FLOAT_VECTOR", "CORNER")
        for p, mat, seed in zip(me.polygons, self.m, self.s):
            for l in p.loop_indices:
                I.data[l].vector = (mat / 20, seed, 0)
        ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-6)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)      # everything is a closed body
        bmesh.ops.triangulate(bm, faces=bm.faces, ngon_method="BEAUTY")
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
        bm.to_mesh(me); bm.free(); ob.location = pivot
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(40))
        P = me.attributes.new("P0", "FLOAT_VECTOR", "CORNER"); N = me.attributes.new("N0", "FLOAT_VECTOR", "CORNER")
        for p in me.polygons:
            for l, vi in zip(p.loop_indices, p.vertices):
                P.data[l].vector = me.vertices[vi].co + pivot; N.data[l].vector = p.normal
        return ob


def oval(c, u, v, a, b, e=2.6, n=20):
    out = []
    for i in range(n):
        t = 2 * math.pi * (i + .5) / n; x, y = math.cos(t), math.sin(t)
        out.append(Vector(c) + Vector(u) * math.copysign(abs(x) ** (2 / e), x) * a + Vector(v) * math.copysign(abs(y) ** (2 / e), y) * b)
    return out


# --- submachine gun ------------------------------------------------------------------------------
# Water pipe for a receiver, a barrel in a drilled sleeve, wood from a chair leg, tape, clamps, uneven welds. No maker, no marks.
AXIS = .078                              # height of the pipe above the grip


def smg():
    import random
    rng = random.Random(7)
    X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)); c = (0, AXIS, 0)
    b = Mesh()
    # Receiver: windows for the case (right, a little up) and for the cocking handle (left side, long slot).
    zs = sorted({-.105, -.07, -.03, 0, .03, .058, .066, .09, .115, .134, .142, .165, .19, .205})
    def keep(a, z):
        port = .066 < z < .134 and 135 < a < 200
        slot = .03 < z < .134 and 337 < (a + 360) % 360 < 353
        return not (port or slot)
    b.shell(c, .0195, .0172, zs, 24, keep, PIPE, BORE)
    b.turn([(.0205, -.118), (.0222, -.116), (.0222, -.101), (.0205, -.099)], DARK, c, seg=24)                       # screwed end cap
    for i in range(12):
        a = 2 * math.pi * i / 12; b.box((.0222 * math.cos(a), AXIS + .0222 * math.sin(a), -.1085), (.003, .003, .012), DARK, .0006, Matrix.Rotation(a, 4, "Z"))
    b.turn([(.0212, .196), (.0225, .198), (.0225, .212), (.0205, .214)], DARK, c, seg=24); b.bead(c, .0205, .1945, rng)
    # Barrel and drilled sleeve.
    b.turn([(.0088, .205), (.0088, .336), (.0082, .338), (.0046, .338), (.0046, .30)], DARK, c, seg=20, mats=[DARK, DARK, DARK, BORE])
    hz = [.214] + [z for i in range(5) for z in (.2205 + i * .0168, .2305 + i * .0168)] + [.309]
    b.shell(c, .0172, .0152, hz, 24, lambda a, z: not (any(.2205 + i * .0168 < z < .2305 + i * .0168 for i in range(5)) and (a % 60) < 30), PIPE, DARK)
    b.turn([(.0178, .305), (.0186, .3065), (.0186, .313), (.0172, .3145), (.0088, .3145)], DARK, c, seg=24)
    # Channel under the pipe, magazine well, welds along both.
    b.box((0, .0505, .036), (.027, .019, .186), DARK, .0014); b.box((0, .043, .131), (.0325, .036, .047), DARK, .0018)
    b.box((0, .0245, .131), (.0355, .004, .050), DARK, .001)
    for s in (-1, 1):
        n = 24; b.tube([(s * .0136, .0605, -.055 + .165 * i / n) for i in range(n + 1)], [.0018 * rng.uniform(.65, 1.25) for _ in range(n + 1)], WELD, 6)
        for z in (-.03, .055):
            b.turn([(.0042, -.0015), (.0048, 0), (.0042, .002)], DARK, (s * .0142, .0505, z), "x", 6)
    # Magazine catch behind the well.
    b.box((0, .030, .1035), (.012, .022, .004), PIPE, .0008, Matrix.Rotation(math.radians(-14), 4, "X"))
    # Trigger guard: bent strip.
    b.tube([(0, .042, .094), (0, .022, .0965), (0, .006, .091), (0, .001, .079), (0, .001, .050), (0, .006, .033), (0, .0145, .0235), (0, .017, .0175)], 0, DARK, flat=(.0065, .0011))
    # Pistol grip: two wooden cheeks on a steel tang, wrapped once with tape low down.
    tilt = math.radians(16); down = Vector((0, -math.cos(tilt), -math.sin(tilt))); back = Vector((0, math.sin(tilt), -math.cos(tilt))); top = Vector((0, .043, .010))
    def grip(rows, mat, grow=0.0, seed=0.0):
        b.loft([oval(top + down * t + back * o, X, back, w + grow, d + grow, 2.9, 22) for t, w, d, o in rows][::-1], mat, seed)
    prof = [(0, .0125, .0195, 0), (.012, .0135, .0205, .001), (.03, .0148, .0205, .0), (.05, .0155, .0215, -.0005), (.07, .0152, .0225, .001), (.09, .0146, .0232, .003), (.1, .0152, .0245, .004), (.104, .0138, .023, .004)]
    grip(prof, WOOD, 0, .1)
    grip([(.052, .0155, .0215, -.0005), (.0535, .0155, .0216, -.0004), (.07, .0152, .0225, .001), (.086, .0147, .0231, .0027), (.0875, .0147, .0231, .0027)], TAPE, .0011, .3)
    for t in (.022, .043):
        p = top + down * t; b.turn([(.0034, -.0158), (.0042, -.0154), (.0042, .0154), (.0034, .0158)], DARK, p, "x", 10)
    # Fore end: a split stick under the sleeve, held by two hose clamps.
    b.loft([oval((0, AXIS - .0225 - dy, z), X, Y, w, h, 2.6, 20) for z, w, h, dy in ((.158, .0125, .009, -.001), (.163, .0150, .0125, .001), (.18, .0162, .0142, .002), (.21, .0166, .015, .003), (.25, .0166, .015, .003), (.275, .0158, .014, .002), (.29, .0145, .0125, .001), (.294, .012, .009, -.001))], WOOD, .7)
    for z in (.172, .283):
        pts = [(.0212 * math.cos(math.radians(a)), AXIS - .0095 + (.0290 if math.sin(math.radians(a)) > 0 else .0290) * math.sin(math.radians(a)) , z) for a in range(0, 360, 15)]
        b.loft([[Vector(p) + Vector((q.x, q.y, 0)) * h + Z * w for w, h in ((-.0045, 0), (.0045, 0), (.0045, .0011), (-.0045, .0011))] for p in pts + pts[:1] for q in [Vector((p[0], p[1] - AXIS + .0095, 0)).normalized()]], PIPE, caps=False)
        b.box((.0235, AXIS + .006, z), (.006, .015, .0125), PIPE, .001); b.turn([(.0036, -.011), (.0036, .012), (.0028, .013)], PIPE, (.0245, AXIS + .006, z), "y", 10)
    # Sights: a filed plate with a notch, a post between two ears.
    top_y = AXIS + .0365
    b.box((0, AXIS + .0215, -.058), (.018, .008, .012), DARK, .001)
    for s in (-1, 1):
        b.box((s * .0053, top_y - .0065, -.058), (.0074, .013, .003), DARK, .0004)
    b.box((0, AXIS + .0275, -.058), (.018, .0085, .003), DARK, .0004)
    b.box((0, AXIS + .0205, .297), (.012, .007, .012), DARK, .001); b.turn([(.0016, 0), (.0011, .0150)], DARK, (0, top_y - .0150, .297), "y", 8); b.box((0, AXIS + .0225, .297), (.0045, .004, .006), DARK, .0004)
    for s in (-1, 1):
        b.tube([(s * .0052, AXIS + .0225, .297), (s * .0072, AXIS + .030, .297), (s * .0066, top_y + .002, .297)], [.0013, .0013, .001], DARK, 6)
    # Stock: one bent rod, cross piece, rag round the shoulder end.
    r = .0042
    for s in (-1, 1):
        b.tube([(s * .0165, AXIS - .012, -.085), (s * .0185, AXIS - .012, -.115), (s * .0185, AXIS - .014, -.20), (s * .0185, AXIS - .017, -.262), (s * .0185, AXIS - .024, -.272), (s * .0185, AXIS - .036, -.276), (s * .0180, AXIS - .088, -.281)], r, PIPE, 10)
        b.box((s * .0175, AXIS - .012, -.083), (.006, .012, .022), DARK, .001); b.bead((s * .0175, AXIS - .012), .0045, -.0945, rng, t=.0016, n=12)
    b.tube([(-.018, AXIS - .088, -.281), (-.012, AXIS - .097, -.282), (0, AXIS - .099, -.282), (.012, AXIS - .097, -.282), (.018, AXIS - .088, -.281)], r, PIPE, 10); b.tube([(-.0185, AXIS - .014, -.2), (.0185, AXIS - .014, -.2)], .0032, PIPE, 8)
    rows = []
    for i in range(9):
        t = i / 8; y = AXIS - .037 - .044 * t; z = -.276 - .005 * t; w = .0065 + .0014 * math.sin(i * 2.3)
        rows.append(oval((0, y, z), X, Z, .0245 + .0012 * math.sin(i * 1.7), w, 3.2, 22))
    b.loft(rows, CLOTH, .5)
    b.tube([(.021, AXIS - .06, -.2715), (.03, AXIS - .066, -.268), (.031, AXIS - .085, -.267), (.028, AXIS - .1, -.27)], [.0028, .003, .0026, .0012], CLOTH, 6)
    # Sling loop and a turn of red wire.
    b.tube([(.0195 + .0 * k, AXIS + .009 * math.cos(k * math.pi / 5), .02 + .009 * math.sin(k * math.pi / 5)) for k in range(10)], .0013, WIRE, 6, closed=True)
    for i in range(4):
        b.bead(c, .0199, -.012 + i * .0026, rng, RED, t=.0012, n=22)
    b.tube([(.0195, AXIS - .006, -.0045), (.021, AXIS - .016, .000), (.0205, AXIS - .024, .006)], .0012, RED, 6)

    # Moving parts.
    bolt = Mesh(); bolt.turn([(.0125, .046), (.0165, .049), (.0165, .128), (.0140, .131), (.0140, .138), (.006, .138), (.006, .135)], PIPE, c, seg=22, mats=[PIPE, BLADE, BLADE, BLADE, BLADE, BORE])
    bolt.turn([(.0040, .012), (.0040, .028), (.0065, .030), (.0075, .036), (.0075, .044), (.0055, .047)], PIPE, (0, AXIS - .0045, .118), "x", 14, mats=[PIPE, DARK, DARK, DARK, DARK])
    mag = Mesh(); lean = math.radians(5)
    m0 = Vector((0, .058, .131)); d = Vector((0, -math.cos(lean), math.sin(lean))); f = Vector((0, math.sin(lean), math.cos(lean)))
    mag.loft([oval(m0 + d * t, X, f, w, l, 5, 20) for t, w, l in ((0, .0098, .0155), (.002, .0108, .0168), (.196, .0108, .0168), (.1965, .0125, .0185), (.2015, .0125, .0185), (.203, .0112, .0172))][::-1], DARK, .2)
    for s in (-1, 1):
        for o in (-.006, .006):
            mag.tube([m0 + d * t + f * o + X * s * .0106 for t in (.045, .05, .1, .15, .185, .19)], [.0004, .0014, .0014, .0014, .0014, .0004], DARK, 6, .2)
    mag.loft([oval(m0 + d * t, X, f, .0122 + g, .0182 + g, 4.5, 20) for t, g in ((.118, -.0006), (.119, 0), (.135, .0004), (.136, -.0001), (.152, .0003), (.153, -.0002), (.168, 0), (.169, -.0006))][::-1], TAPE, .8)
    for i, o in enumerate((-.0045, .0045)):
        mag.turn([(.0044, -.0125), (.0046, 0), (.0030, .004), (.0026, .0105), (.0008, .013)], BRASS, (o * .4, .063 + i * .001, .131), "z", 10)
    trig = Mesh(); trig.tube([(0, .041, .064), (0, .033, .0655), (0, .024, .0635), (0, .016, .0665), (0, .011, .071)], 0, DARK, flat=(.0035, .0016))
    parts = [("Body", b, Vector()), ("Magazine", mag, m0.copy()), ("Bolt", bolt, Vector((0, AXIS, .09))), ("Trigger", trig, Vector((0, .040, .064)))]
    sockets = {"Socket_Muzzle": ((0, AXIS, .338), (0, 0, 1)), "Socket_Eject": ((-.0195, AXIS + .006, .100), (-1, .45, 0)), "Socket_Grip_L": ((0, AXIS - .037, .225), (0, 0, 1)),
               "Socket_Sight": ((0, top_y, -.058), (0, 0, 1)), "Socket_Front": ((0, top_y, .297), (0, 0, 1))}
    travel = {"Bolt": [0, 0, -.075], "Trigger": "rotate about local X, about 14 degrees", "Magazine": "pull down and a little forward"}
    return parts, sockets, travel


# --- machete -------------------------------------------------------------------------------------
def machete():
    b = Mesh(); X = Vector((1, 0, 0))
    # Outline from the handle to the tip: z, spine height, edge height. The belly is far forward, the tip is clipped.
    line = [(.072, .0165, -.0140), (.080, .0170, -.0165), (.10, .0180, -.0215), (.14, .0195, -.0255), (.19, .0210, -.0285), (.24, .0220, -.0325), (.29, .0225, -.0385), (.34, .0220, -.0450), (.38, .0205, -.0490),
            (.41, .0175, -.0495), (.435, .0120, -.0460), (.455, .0040, -.0385), (.470, -.0070, -.0290), (.480, -.0165, -.0215)]
    fine = []
    for (z0, s0, e0), (z1, s1, e1) in zip(line, line[1:]):
        k = max(1, round((z1 - z0) / .0085))
        fine += [(z0 + (z1 - z0) * i / k, s0 + (s1 - s0) * i / k, e0 + (e1 - e0) * i / k) for i in range(k)]
    fine.append(line[-1])
    rings = []
    for i, (z, s, e) in enumerate(fine):
        thin = 1 - .45 * (i / (len(fine) - 1)) ** 2; T = .0026 * thin; H = s - e
        nick = 0.0
        for at, deep, wide in ((.205, .0016, .0045), (.318, .0024, .005), (.333, .0011, .004), (.402, .0015, .004)):    # chips in the edge
            nick += deep * max(0, 1 - abs(z - at) / wide)
        e2 = e + nick; half = [(.55 * T, s), (T, s - .0012), (T, s - .30 * H), (.96 * T, e + .30 * H), (.55 * T, e + .0085), (.00016, e2)]
        rings.append([Vector((x, y, z)) for x, y in half] + [Vector((-x, y, z)) for x, y in half[::-1]])
    n = len(rings[0]); mats = []
    b.loft(rings, BLADE)
    # Ferrule with a guard lip, oval in section.
    Y, Z = Vector((0, 1, 0)), Vector((0, 0, 1))
    b.loft([oval((0, 0, z), X, Y, w, h, 2.4, 24) for z, w, h in ((.050, .0125, .0165), (.052, .0140, .0180), (.066, .0140, .0182), (.068, .0165, .0235), (.074, .0165, .0240), (.076, .0145, .0220))], DARK)
    # Handle: turned wood, swelling at the end, half of it wrapped in rag and tape.
    hand = [(-.092, .0100, .0145, -.0040), (-.088, .0135, .0195, -.0035), (-.078, .0148, .0212, -.0028), (-.062, .0138, .0190, -.0012), (-.035, .0128, .0165, 0), (-.005, .0134, .0168, .0006), (.022, .0132, .0165, .0003), (.045, .0124, .0160, 0), (.052, .0122, .0158, 0)]
    b.loft([oval((0, o, z), X, Y, w, h, 2.3, 24) for z, w, h, o in hand], WOOD, .4)
    k = 15; wrap = []
    for i in range(k * 3 + 1):                      # overlapping turns of rag: a saw-tooth in the radius
        t = i / (k * 3); z = -.044 + .088 * t; saw = (i % 3) / 2 * .0013
        w = np.interp(z, [q[0] for q in hand], [q[1] for q in hand]); h = np.interp(z, [q[0] for q in hand], [q[2] for q in hand])
        wrap.append(oval((0, float(np.interp(z, [q[0] for q in hand], [q[3] for q in hand])), z), X, Y, float(w) + .0010 + saw, float(h) + .0010 + saw, 2.3, 24))
    b.loft(wrap, CLOTH, .2)
    for z0 in (-.047, .043):
        b.loft([oval((0, .0002, z0 + dz), X, Y, .0150 + g, .0187 + g, 2.3, 24) for dz, g in ((-.0045, -.0012), (-.004, 0), (.004, .0002), (.0045, -.001))], TAPE, .6)
    for z in (-.070, .030):
        b.turn([(.0030, -.0156), (.0038, -.0150), (.0038, .0150), (.0030, .0156)], BRASS, (0, -.001, z), "x", 12)
    # Cord through the end of the handle.
    b.tube([(.0155, -.004, -.083), (.019, -.010, -.092), (.013, -.026, -.104), (.002, -.040, -.110), (-.010, -.030, -.106), (-.018, -.012, -.094), (-.0155, -.004, -.083), (0, -.0035, -.0815)], .0017, RED, 7, closed=True)
    b.tube([(.002, -.040, -.110), (.004, -.052, -.112), (.003, -.064, -.110)], [.0024, .0022, .0012], RED, 7)
    parts = [("Body", b, Vector())]
    sockets = {"Socket_Tip": ((0, -.018, .480), (0, 0, 1)), "Socket_Edge": ((0, -.0385, .30), (0, -1, 0)), "Socket_TrailA": ((0, -.0215, .10), (0, -1, 0)), "Socket_TrailB": ((0, -.0290, .470), (0, -1, 0)), "Socket_Grip_R": ((0, 0, 0), (0, 0, 1)),
               # WeaponArtBuilder stops without these four; the machete has no barrel, so they sit on the blade.
               "Socket_Muzzle": ((0, -.018, .480), (0, 0, 1)), "Socket_Eject": ((0, -.0385, .30), (0, -1, 0)), "Socket_Sight": ((0, .0225, .10), (0, 0, 1)), "Socket_Front": ((0, .0225, .30), (0, 0, 1))}
    return parts, sockets, {}


ITEMS = {"Smg": (smg, (16000, 6000, 2600, 1200)), "Machete": (machete, (6000, 2000, 800, 300))}


# --- unwrap, bake --------------------------------------------------------------------------------
def only(*obs):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


def bake(item):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.render.bake.use_clear = False; sc.world = bpy.data.worlds.new("w")
    parts, _, _ = ITEMS[item][0]()
    obs = [m.object(name + "_LOD0", pivot) for name, m, pivot in parts]
    for o in obs:
        o.data.uv_layers.new(name="UVMap")
    only(*obs); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.05, island_margin=0, area_weight=.3, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", scale=True, margin_method="FRACTION", margin=.0028, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    mat = bpy.data.materials.new("b"); mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear(); new = nt.nodes.new; link = nt.links.new
    out, em, attr, add, tex = new("ShaderNodeOutputMaterial"), new("ShaderNodeEmission"), new("ShaderNodeAttribute"), new("ShaderNodeVectorMath"), new("ShaderNodeTexImage")
    add.inputs[1].default_value = (1, 1, 1); nt.nodes.active = tex
    link(attr.outputs["Vector"], add.inputs[0]); link(add.outputs[0], em.inputs[0]); link(em.outputs[0], out.inputs[0])
    bevel, geo, dot = new("ShaderNodeBevel"), new("ShaderNodeNewGeometry"), new("ShaderNodeVectorMath")
    bevel.samples = 8; bevel.inputs["Radius"].default_value = .0014; dot.operation = "DOT_PRODUCT"; link(bevel.outputs[0], dot.inputs[0]); link(geo.outputs["Normal"], dot.inputs[1])
    for o in obs:
        o.data.materials.clear(); o.data.materials.append(mat)
    for name in ("P0", "N0", "ID", "EDGE", "AO"):
        im = bpy.data.images.new(name, BAKE, BAKE, float_buffer=True, alpha=False); im.colorspace_settings.name = "Non-Color"; im.generated_color = (0, 0, 0, 1); tex.image = im
        sc.cycles.samples = {"AO": 32, "EDGE": 6}.get(name, 1); sc.world.light_settings.distance = .035
        if name == "EDGE":
            link(dot.outputs["Value"], em.inputs[0])
        elif name != "AO":
            attr.attribute_name = name
        for o in obs:
            for q in obs:
                q.hide_render = q is not o if name != "AO" else (q is not o and q is not obs[0])
            only(o); bpy.ops.object.bake(type="AO" if name == "AO" else "EMIT", margin=0, use_clear=False)
        a = np.empty(BAKE * BAKE * 4, np.float32); im.pixels.foreach_get(a)
        a = a.reshape(BAKE, BAKE, 4)[::-1]
        np.save(os.path.join(WORK, f"{item}_{name}.npy"), a[..., :1].astype(np.float16) if name in ("AO", "EDGE") else a[..., :3].astype(np.float32)); bpy.data.images.remove(im)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, item + ".blend"))
    print("CHECK BAKED", item, {o.name: len(o.data.polygons) for o in obs}, sum(len(o.data.polygons) for o in obs))


# --- LODs, export, read back, picture ------------------------------------------------------------
def finish(item):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, item + ".blend"))
    maker, budget = ITEMS[item]; parts, sockets, travel = maker(); name = "Weapon_" + item
    if item == "Smg":  # after the bake: the lift adds no vertices and leaves the sheet as it is
        body = bpy.data.objects["Body_LOD0"].data
        for v, at in zip(body.vertices, sights.lift_smg([v.co for v in body.vertices])):
            v.co = at
        for key in ("Socket_Sight", "Socket_Front"):
            (x, y, z), forward = sockets[key]; sockets[key] = ((x, y + sights.SMG_LIFT, z), forward)
    folder = os.path.join(WORK, name); material = bpy.data.materials.new("M_" + name); everything, table = [], []
    total = sum(len(bpy.data.objects[p[0] + "_LOD0"].data.polygons) for p in parts)
    for part, _, pivot in parts:
        o = bpy.data.objects[part + "_LOD0"]
        for a in ("P0", "N0", "ID"):
            o.data.attributes.remove(o.data.attributes[a])
        o.data.materials.clear(); o.data.materials.append(material); o.hide_render = False
        only(o); w = o.modifiers.new("n", "WEIGHTED_NORMAL"); w.keep_sharp = True; w.weight = 60; bpy.ops.object.modifier_apply(modifier="n")
        levels = [o] + [W.reduce(o, max(12, int(len(o.data.polygons) * g * .985 / total)), f"{part}_LOD{i}") for i, g in enumerate(budget[1:], 1)]
        entry = {"name": part, "pivot": [round(x, 5) for x in pivot], "lods": []}
        for q in levels:
            q.location = pivot; lo, hi = lib.bounds([v.co + pivot for v in q.data.vertices])
            entry["lods"].append({"mesh": q.name, "triangles": lib.triangle_count(q.data), "box": [[round(float(x), 5) for x in lo], [round(float(x), 5) for x in hi]]}); everything.append(q)
        table.append(entry)
    info = {}
    for key, (at, forward) in sockets.items():
        z = Vector(forward).normalized(); x = Vector((0, 1, 0)).cross(z); x = x.normalized() if x.length > .01 else Vector((1, 0, 0))
        q = bpy.data.objects.new(key, None); bpy.context.collection.objects.link(q)
        q.matrix_world = Matrix.Translation(Vector(at)) @ Matrix((x, z.cross(x), z)).transposed().to_4x4(); everything.append(q)
        info[key] = {"position": [round(v, 5) for v in at], "forward": [round(v, 5) for v in z]}
    bpy.context.view_layer.update()
    report = {"schema": 1, "name": name, "fbx": f"MS_{name}.fbx", "credit": "Own work, modelled and painted in this project; no third-party mesh, picture or marking", "budget": list(budget), "material": f"M_{name}",
              "space": "metres, Y up, +Z along the barrel or blade, origin at the grip; written right-handed, Unity mirrors X (right side = -X here, +X in Unity)",
              "triangles": [sum(p["lods"][i]["triangles"] for p in table) for i in range(len(budget))], "parts": table, "sockets": info, "partTravel": travel,
              "textures": {"size": 2048, "maps": [f"T_{name}_{k}.png" for k in ("BC", "N", "MOS")], "mosChannels": "R metallic, G AO, B empty, A smoothness", "normal": "OpenGL (+Y)"}, "unityImportChecked": False}
    path = os.path.join(folder, report["fbx"]); W.export_with_empties(path, everything)
    bad = W.check(path, report); report["verify"] = {"ok": not bad, "failures": bad}; lib.save_report(os.path.join(folder, f"MS_{name}.json"), report)
    print("CHECK", "ĐẠT" if not bad else "SAI", name, report["triangles"], {p["name"]: p["lods"][0]["triangles"] for p in table}, bad)
    picture(item, folder)
    if bad:
        raise SystemExit(1)


def picture(item, folder):
    """From the file just read back: right side, left side, and the view over the hand. One side of each face only, like Unity."""
    name = "Weapon_" + item; sc = bpy.context.scene; mat = bpy.data.materials["M_" + name]; mat.use_nodes = True; mat.use_backface_culling = True; nt = mat.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    def tex(k, colour):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, f"T_{name}_{k}.png")); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; t.image.alpha_mode = "CHANNEL_PACKED"; return t
    nt.links.new(tex("BC", True).outputs[0], b.inputs["Base Color"]); mos, sep, inv, nm = tex("MOS", False), nt.nodes.new("ShaderNodeSeparateColor"), nt.nodes.new("ShaderNodeInvert"), nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(mos.outputs[0], sep.inputs[0]); nt.links.new(sep.outputs[0], b.inputs["Metallic"]); nt.links.new(mos.outputs[1], inv.inputs["Color"]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    nt.links.new(tex("N", False).outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = not o.name.endswith("LOD0")
    sc.render.engine = "BLENDER_EEVEE_NEXT"; sc.eevee.taa_render_samples = 32; sc.view_settings.view_transform = "AgX"; sc.world = bpy.data.worlds.new("v"); sc.world.use_nodes = True; sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.23, .25, .28, 1)
    def sun(d, e, colour, size):
        l = bpy.data.lights.new("a", "AREA"); l.energy, l.size, l.color = e, size, colour; o = bpy.data.objects.new("a", l); sc.collection.objects.link(o); o.location = d; o.rotation_euler = (-Vector(d)).to_track_quat("-Z", "Y").to_euler()
    for s in (-1, 1):
        sun((s * .7, -.3, .8), 16, (1, .93, .84), .5); sun((s * .5, .7, .1), 7, (.75, .87, 1), .3)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = .01; sc.render.resolution_x, sc.render.resolution_y = 960, 480
    # The importer turns the file's +Z into -Y and its +Y into +Z.
    mid = Vector((0, -.03 if item == "Smg" else -.19, .035 if item == "Smg" else -.01)); far = 1.02 if item == "Smg" else .95
    if item not in ("Smg", "Machete"):
        lo, hi = lib.bounds([o.matrix_world @ v.co for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("LOD0") for v in o.data.vertices]); mid, far = (Vector(lo) + Vector(hi)) / 2, (hi[1] - lo[1]) * 1.45
    shots = {"right": (mid + Vector((-far, -.12, .16)), mid, 40), "left": (mid + Vector((far, -.12, .16)), mid, 40), "eye": (Vector((.03, .42, .33)) if item == "Smg" else Vector((.12, .34, .28)), Vector((0, -.25, .05)), 46)}
    for key, (at, to, angle) in shots.items():
        if key == "eye" and item not in ("Smg", "Machete"):
            at, to = mid + Vector((.12, .62, .42)) * far, mid
        cam.location = at; cam.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); cam.data.angle = math.radians(angle)
        sc.render.filepath = os.path.join(WORK, f"preview_{item}_{key}.png"); bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    for item in a[1:] or list(ITEMS):
        {"bake": bake, "finish": finish}[a[0]](item)
