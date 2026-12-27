"""The special zombies: Special_Helmet, Special_Speaker, Special_Mannequin (docs/team/roguelite-run/04-game-design.md 6.2).
  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/special_build.py -- bake Helmet
  python -I tools/blender/special_textures.py Helmet
  tools\\blender.cmd ... --python tools/blender/special_build.py -- finish Helmet      (export and read back)
  tools\\blender.cmd ... --python tools/blender/special_build.py -- preview Helmet
Each one is an existing zombie body (all four LODs, its own skeleton and rest pose) with parts merged into the mesh, every
part on one bone. One 2K atlas: the body's own layout squeezed into the left 3/4, the parts in the right 1/4.
World space here: Z up, face towards -Y, metres."""
import json, math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _lodlib as lib  # noqa: E402
import zombie_lod_build as body_build  # noqa: E402
import zombie_headwear as hw  # noqa: E402
import pickup_build as kit  # noqa: E402

ROOT = kit.ROOT
WORK = os.path.join(ROOT, ".tmp", "asset-work", "special", "_bake")
OUT = os.path.join(ROOT, ".tmp", "asset-work", "special")
BODY = 1
PAINT, PEEL, TRIM, FOAM, VISOR, STRAP, METAL, HOOD, REFLECT = range(2, 11)          # helmet
STRIP = .25
LIMIT = (2500, 1200, 450, 150)
SCALE = (1.0, .62, .42, .30)
BAKE = 2048
T, R = Matrix.Translation, Matrix.Rotation


class Part(kit.Mesh):
    """Geometry on one bone."""

    def __init__(self, bone):
        super().__init__(); self.bone = bone; self.blend = None        # (second bone, share of it at a world point)

    def grid(self, rows, mat, closed=False, flip=False, seed=0.0):
        n = len(rows[0]); f = []
        for j in range(len(rows) - 1):
            for i in range(n if closed else n - 1):
                k = (i + 1) % n; q = (j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i)
                f.append(q[::-1] if flip else q)
        self.add([p for r in rows for p in r], f, mat, None, seed)

    def tube(self, pts, r, mat, seg=6, seed=0.0):
        pts = [Vector(p) for p in pts]; rows = []; up = Vector((.13, .2, 1)).normalized()
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            a = d.cross(up if abs(d.dot(up)) < .95 else Vector((1, 0, 0))).normalized(); b = d.cross(a)
            rows.append([p + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r for k in range(seg)])
        self.grid(rows, mat, closed=True, seed=seed)

    def ribbon(self, pts, across, width, thick, mat, seed=0.0):
        """A flat strap with thickness; `across` may be one vector or one per point."""
        pts = [Vector(p) for p in pts]; ac = across if isinstance(across, list) else [across] * len(pts); rows = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = ac[i].normalized(); n = d.cross(a).normalized()
            rows.append([p + a * width / 2 * s + n * thick / 2 * t for s, t in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        self.grid(rows, mat, closed=True, seed=seed)

    def disc(self, c, axis, r, mat, seg=10, h=.004, dome=0.0, seed=0.0):
        axis = Vector(axis).normalized(); q = axis.to_track_quat("Z", "Y").to_matrix(); c = Vector(c)
        ring = lambda rr, z: [c + q @ Vector((rr * math.cos(2 * math.pi * i / seg), rr * math.sin(2 * math.pi * i / seg), z)) for i in range(seg)]
        self.grid([ring(r, 0), ring(r * .92, h)], mat, closed=True, seed=seed)
        b = ring(r * .92, h); self.add(b + [c + axis * (h + dome)], [(i, (i + 1) % seg, seg) for i in range(seg)], mat, None, seed)


# --- Nón Bảo Hiểm ----------------------------------------------------------------------------
def helmet_parts(head, lod):
    m = head.frame(.70, .52)
    d = hw.fit_dome(head, m, 2.3, .004, .006, .125)
    seg = (30, 20, 12, 8)[lod]; ups = ((0, .16, .34, .54, .74, .90, 1), (0, .28, .58, .84, 1), (0, .45, .8, 1), (0, .6, 1))[lod]
    downs = ((.25, .5, .75, 1), (.5, 1), (1,), (1,))[lod]
    G = .026
    ts = [2 * math.pi * i / seg for i in range(seg)]
    ang = lambda t: abs((t + math.pi) % (2 * math.pi) - math.pi)
    ease = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(max(0, min(1, (x - a) / (b - a))))
    drop = lambda t: .118 * ease(math.radians(52), math.radians(82), ang(t)) - .012 * ease(math.radians(120), math.radians(170), ang(t))

    def low(t, f, g):
        """Below the brow plane: cheeks and nape, closing in a little."""
        p = hw.dome_point(d, 0, t, 2.3, g); z = drop(t) * f
        k = 1 - .10 * f * f * ease(math.radians(52), math.radians(82), ang(t))
        return m @ Vector((p.x * k, (p.y - d[3]) * k + d[3], -z))
    shell = Part(head.bone)
    top = [[m @ hw.dome_point(d, e * math.pi / 2, t, 2.3, G + .004 * math.sin(math.pi * e)) for t in ts] for e in ups[:-1]]
    crown = m @ hw.dome_point(d, math.pi / 2, 0, 2.3, G)
    rows = [[low(t, f, G) for t in ts] for f in reversed(downs)] + top
    shell.grid(rows, PAINT, closed=True, flip=True)
    shell.add(top[-1] + [crown], [((i + 1) % seg, i, seg) for i in range(seg)], PAINT)
    e0 = rows[0]
    edge = [[low(t, 1, G + .004) + (m.to_3x3() @ Vector((0, 0, .004))) for t in ts], [low(t, 1, G - .002) + m.to_3x3() @ Vector((0, 0, -.007)) for t in ts], [low(t, 1, .004) for t in ts]]
    if lod < 2:
        shell.grid(edge, TRIM, closed=True)
        shell.grid([edge[2], [low(t, .3, .003) for t in ts], [m @ hw.dome_point(d, .5, t, 2.3, .002) for t in ts]], FOAM, closed=True)
    else:
        shell.grid([e0, [low(t, 1, .002) for t in ts]], TRIM, closed=True)
    # peak
    n = (10, 6, 4, 3)[lod]; span = math.radians(60)
    def peak(g, z):
        return [m @ (hw.dome_point(d, .04, -span + 2 * span * i / n, 2.3, G + g * (1 - abs(2 * i / n - 1) ** 2.6)) + Vector((0, 0, z))) for i in range(n + 1)]
    a, b = peak(-.002, .026), peak(.050, .020); c, e = peak(-.002, .018), peak(.050, .015)
    shell.grid([a, b, e, c], TRIM, flip=True, seed=.5)
    # the broken visor: two thirds are left, the lower edge is all points
    rng = random.Random(11); n = (26, 14, 8, 5)[lod]; sp = math.radians(84)
    lo = []
    for i in range(n + 1):
        u = i / n; big = .098 if u < .36 else .020 + .070 * max(0, u - .80) / .20 if u > .47 else .098 - .078 * (u - .36) / .11
        lo.append(big + (rng.uniform(-.017, .012) if lod < 2 else 0) * (1 if 0 < i < n else .3))
    def vis(f, g):
        out = []
        for i in range(n + 1):
            t = -sp + 2 * sp * i / n; p = hw.dome_point(d, 0, t, 2.3, G + .010 + g + .016 * math.cos(t) ** 2 * f)
            out.append(m @ Vector((p.x, p.y, .012 - f * lo[i])))
        return out
    k = (4, 2, 1, 1)[lod]
    shell.grid([vis(j / k, 0) for j in range(k + 1)], VISOR)
    if lod < 2:
        shell.grid([vis(j / k, -.0025) for j in range(k + 1)], VISOR, flip=True)
        for s in (-1, 1):
            t = s * math.radians(82); p = m @ (hw.dome_point(d, 0, t, 2.3, G + .008) + Vector((0, 0, -.006))); q = m @ (hw.dome_point(d, 0, t, 2.3, G + .05) + Vector((0, 0, -.006)))
            shell.disc(p, q - p, .017, METAL, (12, 8)[lod], .009, .002)
    # chin strap, still buckled
    if lod < 3:
        for s in (-1, 1):
            start = low(s * math.radians(88), .92, .002); n = (7, 4, 2)[lod]
            end = Vector((s * .004, head.chin.y + .036, head.chin.z - .012)); pts = []
            for i in range(n + 1):
                u = i / n; p = start.lerp(end, u); p.z -= .030 * math.sin(math.pi * u); p.x *= 1 + .25 * math.sin(math.pi * u)
                pts.append(hw.outside(head, p, .004) if u < .7 else p)
            shell.ribbon(pts, Vector((0, 1, .15 * s)), .019, .003, STRAP)
        if lod < 2:
            shell.box((.030, head.chin.y + .036, head.chin.z - .020), (.030, .025, .010), METAL)
    # the folded hood of the sun jacket behind the neck
    hood = Part("Bip01 Spine2"); n, r = (12, 8, 5, 3)[lod], (8, 6, 4, 3)[lod]; rows = []
    z = head.chin.z - .105
    for i in range(n + 1):
        a = math.radians(-118 + 236 * i / n); w = math.cos(a / 2 * .9) ** .8
        c = Vector((math.sin(a) * .102, .052 + math.cos(a) * .088, z + .012 * math.cos(a)))
        o = Vector((math.sin(a), math.cos(a), 0)); rr = .018 + .036 * w
        rows.append([c + o * rr * math.cos(q) * 1.0 + Vector((0, 0, 1)) * rr * .95 * math.sin(q) for q in (2 * math.pi * k / r for k in range(r))])
    hood.grid(rows, HOOD, closed=True, flip=True)
    return {"helmet": [shell], "hood": [hood]}


# --- Kẹo Kéo ---------------------------------------------------------------------------------
CAB, CORNER, LED, CONE, SURROUND, CAP, TUBE, WHEEL, WEB, CABLE, GRILLE, MIC, PANEL, DARK, DEADLED, SCREEN = range(2, 18)
BOX_C, BOX_S = Vector((0, .315, 1.265)), Vector((.50, .29, .73))           # speaker cabinet, world space


def lathe(p, c, axis, profile, mats, seg, seed=0.0, jag=None):
    """Rings (radius, height along axis); mats[i] covers the band i..i+1. jag(ring, k) shifts a point along the axis."""
    q = Vector(axis).normalized().to_track_quat("Z", "Y").to_matrix(); c = Vector(c); rows = []
    for j, (r, h) in enumerate(profile):
        rows.append([c + q @ Vector((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), h + (jag(j, k) if jag else 0))) for k in range(seg)])
    for j in range(len(rows) - 1):
        if mats[j]: p.grid([rows[j], rows[j + 1]], mats[j], closed=True, seed=seed)
    return rows


def body_tree(head):
    from mathutils.bvhtree import BVHTree
    me = head.meshes[0].data; return BVHTree.FromPolygons(head.co, [tuple(f.vertices) for f in me.polygons])


def speaker_parts(head, lod):
    c, s = BOX_C, BOX_S; bone = "Bip01 Spine2"; cab, live, dead = Part(bone), Part(bone), Part(bone)
    x0, y0, z0 = s.x / 2, c.y - s.y / 2, c.z - s.z / 2; y1, z1 = c.y + s.y / 2, c.z + s.z / 2; back = y1
    # cabinet: a box with cut corners, a recessed baffle on the side away from the wearer
    if lod < 2:
        cab.stack([(s.x - .02, s.y - .02, .012, z0), (s.x, s.y, .018, z0 + .010), (s.x, s.y, .018, z1 - .010), (s.x - .02, s.y - .02, .012, z1)], (2, 1)[lod], CAB, c=(0, c.y), bottom=CAB, top=PANEL)
    else:
        cab.box(c, s, CAB)
    # speakers: a big one low, a smaller one high
    seg = (24, 14, 8, 5)[lod]; drivers = ((0, c.z - .150, .175), (0, c.z + .195, .125))
    rng = random.Random(4)
    for i, (x, z, r) in enumerate(drivers):
        at = (x, back, z)
        full = [(r + .012, 0), (r + .010, .034), (r - .004, .036), (r - .012, .029), (r * .86, .037), (r * .80, .028), (r * .34, .004), (r * .30, .012), (r * .16, .020), (.001, .023)]
        mats = [LED, LED, DARK, SURROUND, SURROUND, CONE, CAP, CAP, CAP]
        if lod == 1: full, mats = [full[k] for k in (0, 1, 3, 5, 6, 9)], [LED, LED, SURROUND, CONE, CAP]
        if lod >= 2: full, mats = [(r + .012, 0), (r - .006, .012), (r * .34, .004), (.001, .006)], [LED, CONE, CAP]
        if lod == 3: full, mats = [(r + .012, 0), (r - .006, .012), (.001, .004)], [LED, CONE]
        lathe(live, at, (0, 1, 0), full, mats, seg)
        # torn: the cone is ripped out in points, a black hole behind it
        if lod < 2:
            n = seg; tear = [(r + .012, 0), (r + .010, .034), (r - .012, .029), (r * .80, .030), (r * .50, .026)]
            lathe(dead, at, (0, 1, 0), tear, [DEADLED, DEADLED, SURROUND, CONE], n, jag=lambda j, k: 0 if j < 3 else ((-1) ** k * .022 + rng.uniform(-.02, .035)) * (1 if j == 4 else .3))
            lathe(dead, at, (0, 1, 0), [(r - .012, .004), (.001, .003)], [DARK], n)
        else:
            lathe(dead, at, (0, 1, 0), [(r + .012, 0), (r - .006, .010), (.001, .004)], [DEADLED, DARK], seg)
    # light strips: both edges that face the wearer's front, both outer edges, across the top
    e = .010; w = .022
    for g, m in ((live, LED), (dead, DEADLED)):
        for sx in (-1, 1):
            g.box((sx * (x0 - .016), y0 - .004, c.z), (.026, .014, s.z - .05), m, seed=.1 * sx + .2, drop="k" if lod else "")
            if lod < 3: g.box((sx * (x0 - .020), back + .003, c.z), (.018, .012, s.z - .07), m, seed=.1 * sx + .5, drop="f")
            if lod < 2: g.box((sx * (x0 + .003), c.y, c.z), (.010, .018, s.z - .10), m, seed=.1 * sx + .8, drop="l" if sx > 0 else "r")
        if m == LED and lod < 3: g.box((-.08, .375, z1 + .001), (.124, .030, .006), SCREEN, drop="b")
        g.box((0, y0 - .002, z1 - .012), (s.x - .07, .014, .024), m, seed=.9)
    if lod < 2:
        for sx in (-1, 1):
            for zz in (z0, z1):
                for yy in (y0, y1):
                    cab.box((sx * (x0 - .012), yy + (.012 if yy == y0 else -.012), zz + (.012 if zz == z0 else -.012)), (.032, .032, .032), CORNER)
    # pull-out handle, wheels
    k = (8, 6, 4, 3)[lod]; top = z1 + .285
    for sx in (-1, 1):
        cab.tube([(sx * .115, back - .040, z1 - .01), (sx * .115, back - .040, top)], .0095, TUBE, k)
        if lod < 3:
            a = (sx * (x0 - .055), back - .035, z0 - .012)
            lathe(cab, (a[0] - .022, a[1], a[2]), (1, 0, 0), [(.018, 0), (.052, .002), (.058, .010), (.058, .034), (.052, .042), (.018, .044)], [WHEEL] * 5, (14, 10, 6)[lod])
    cab.tube([(-.135, back - .040, top), (.135, back - .040, top)], .0165, DARK, k)
    # straps over both shoulders and back under the arms
    tree = body_tree(head); cc = Vector((0, 0, 1.27)); n = (22, 10, 3, 2)[lod]
    for sx in (-1, 1):
        pts, ac = [], []
        for i in range(n + 1):
            u = i / n
            if u < .62:                                     # back, over the shoulder, down the chest
                q = u / .62; f = math.radians(62 + q * 143); dr = Vector((0, math.cos(f), math.sin(f))); o = Vector((sx * (.118 + .015 * q), 0, cc.z)); a = Vector((sx, 0, 0))
            else:                                           # round the side
                q = (u - .62) / .38; f = math.radians(-128 + q * 168); dr = Vector((math.cos(f) * sx, math.sin(f), 0)); o = Vector((0, .0, 1.145 - .035 * q)); a = Vector((0, 0, sx))
            hit = tree.ray_cast(o + dr * .5, -dr, .5)[0]
            h = hit if hit and (hit - o).length < .30 else (o + dr * .16)
            pts.append(h + dr * .010); ac.append(a)
        cab.ribbon(pts, ac, .046, .008, WEB, seed=.2)
    # microphone swinging from its cable
    if lod < 3:
        a = Vector((x0 + .004, c.y - .05, z1 - .09)); b = Vector((x0 + .085, c.y - .10, .98)); n = (12, 6, 2)[lod]; cable = []
        for i in range(n + 1):
            u = i / n; p = a.lerp(b, u); p.x += .050 * math.sin(math.pi * min(1, u * 1.6)); p.z += .035 * math.sin(math.pi * min(1, u * 2.2)); cable.append(p)
        cab.tube(cable, .0055, CABLE, (5, 4, 3)[lod])
        g = (12, 8, 5)[lod]
        lathe(cab, b, (.10, -.05, -1), [(.009, 0), (.013, .004), (.021, .145), (.024, .150)], [MIC] * 3, g)
        lathe(cab, b, (.10, -.05, -1), [(.024, .150), (.033, .165), (.034, .190), (.024, .213), (.001, .220)], [GRILLE] * 4, g)
    return {"cab": [cab], "live": [live], "dead": [dead]}


def speaker_info(arm, rep):
    """Hit sphere of the speaker for the simulation, in the rest pose of the model (Unity axes) and from the bone."""
    b = arm.matrix_world @ arm.data.bones["Bip01 Spine2"].head_local; u = lambda p: [round(-p.x, 4) + 0.0, round(p.z, 4), round(-p.y, 4)]
    rep["speakerHit"] = dict(bone="Bip01 Spine2", center=u(BOX_C), fromBone=u(BOX_C - b), radius=.33, halfExtents=[.25, .365, .145], axes="Unity, tư thế nghỉ: x phải của mô hình gương, y lên, z trước; nhân bindpose của Bip01 Spine2 để ra toạ độ xương")


# --- Ma-nơ-canh ------------------------------------------------------------------------------
SKULL, JOINT, SCARF, TAG, STRING = range(2, 7)
HEM, CUT = .745, 1.500                                                      # shorts hem, neck cut
LEG = ((.745, .080, 0), (.70, .078, 0), (.62, .068, 0), (.55, .057, -.002), (.497, .051, -.004), (.44, .050, .004), (.36, .053, .012), (.26, .044, .010), (.17, .034, .006), (.10, .034, .010), (0, .032, .006))


def curve(table, x, k=1):
    t = sorted((r[0], r[k]) for r in table); return float(np.interp(x, [a for a, _ in t], [b for _, b in t]))


def limbs(arm):
    p = lambda n: arm.matrix_world @ arm.data.bones["Bip01 " + n].head_local
    return {s: dict(sh=p(s + " UpperArm"), el=p(s + " Forearm"), wr=p(s + " Hand"), hip=p(s + " Thigh"), kn=p(s + " Calf"), an=p(s + " Foot")) for s in "LR"}


def mannequin_edit(head, ob, lod):
    """Plastic doll out of a dressed woman: head off, shirt without sleeves, jeans cut to shorts, limbs turned smooth."""
    me = ob.data; mw = ob.matrix_world; im = bpy.data.images.load(os.path.join(ZOMBIE, "Female_Adult_01", "T_Female_Adult_01_ID.png"), check_existing=True); w, h = im.size
    if "px" not in _cache: a = np.empty(w * h * im.channels, np.float32); im.pixels.foreach_get(a); _cache["px"] = a.reshape(h, w, im.channels)
    px = _cache["px"]; bm = bmesh.new(); bm.from_mesh(me); bm.transform(mw); uv = bm.loops.layers.uv.active; L = limbs(head.arm)
    def kind(f):
        c = sum((l[uv].uv for l in f.loops), Vector((0, 0))) / len(f.loops); return px[min(h - 1, int(c.y % 1 * h)), min(w - 1, int(c.x % 1 * w))]
    dead, neck = [], []
    for f in bm.faces:
        k = kind(f); z = f.calc_center_median().z
        if k[1] < .5 and z > 1.25: (dead if k[0] < .5 or z > CUT + .03 else neck).append(f)
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    def cut(co, no, faces):
        faces = [f for f in faces if f.is_valid]; geom = list({v for f in faces for v in f.verts}) + list({e for f in faces for e in f.edges}) + faces
        return bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, dist=1e-5)
    cut(Vector((0, 0, CUT)), Vector((0, 0, 1)), neck)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > CUT and kind(f)[1] < .5 and abs(f.calc_center_median().x) < .2], context="FACES")
    # the jeans by their pieces of the layout: shoes touch them in space but not in the layout
    faces = list(bm.faces); num = {f: k for k, f in enumerate(faces)}; parent = list(range(len(faces)))
    def find(i):
        while parent[i] != i: parent[i] = parent[parent[i]]; i = parent[i]
        return i
    edge = {}
    for f in faces:
        for l in f.loops:
            a, b = (tuple(round(c, 4) for c in q[uv].uv) for q in (l, l.link_loop_next)); k = (min(a, b), max(a, b))
            if k in edge: parent[find(num[f])] = find(edge[k])
            else: edge[k] = num[f]
    group, jeans = {}, set()
    for f in faces: group.setdefault(find(num[f]), []).append(f)
    for fs in group.values():
        zs = [v.co.z for f in fs for v in f.verts]
        if min(zs) < .45 and max(zs) > .6: jeans.update(v for f in fs for v in f.verts)
    step_ = .004
    for z in (HEM + step_ / 2, HEM - step_ / 2): cut(Vector((0, 0, z)), Vector((0, 0, 1)), [f for f in bm.faces if all(v in jeans for v in f.verts) or (f.calc_center_median().z < .95 and f.calc_center_median().z > .5 and abs(f.calc_center_median().x) < .28 and kind(f)[1] > .5)])
    legv = {v for f in bm.faces for v in f.verts if v in jeans} | {v for v in bm.verts if HEM - .01 < v.co.z < HEM + .01 and abs(v.co.x) < .28}
    for s, j in L.items():                                                  # sleeve cut just past the shoulder
        d = (j["el"] - j["sh"]).normalized()
        for t in (.048, .052): cut(j["sh"] + d * t, d, [f for f in bm.faces if (f.calc_center_median() - j["sh"]).dot(d) > -.02 and f.calc_center_median().x * j["sh"].x > 0 and f.calc_center_median().z > 1.1 and abs(f.calc_center_median().x) > .15])
    dl = bm.verts.layers.deform.active; armg = {g.index for g in ob.vertex_groups if g.name.endswith(("UpperArm", "Forearm", "Hand"))}
    for v in bm.verts:
        c = v.co; s = "L" if c.x > 0 else "R"; j = L[s]
        if v in legv and c.z < HEM:
            z = max(c.z, .055); t = (z - j["kn"].z) / (j["hip"].z - j["kn"].z) if z > j["kn"].z else 0
            ax = j["kn"].lerp(j["hip"], max(0, t)) if z > j["kn"].z else j["an"].lerp(j["kn"], (z - j["an"].z) / (j["kn"].z - j["an"].z))
            o = Vector((c.x - ax.x, c.y - ax.y, 0)); r = curve(LEG, z); o = o.normalized() * r if o.length > 1e-5 else Vector((r, 0, 0))
            v.co = Vector((ax.x + o.x * .94, ax.y + o.y * 1.04 + curve(LEG, z, 2), z)); continue
        a = j["el"] - j["sh"]; d = a.normalized(); t = (c - j["sh"]).dot(d); b = j["wr"] - j["el"]; e = b.normalized(); u = (c - j["el"]).dot(e)
        if sum(x for i, x in v[dl].items() if i in armg) > .45:
            if t > .050 and u < .0:
                ax = j["sh"] + d * t; o = c - ax; o -= d * o.dot(d); v.co = ax + (o.normalized() if o.length > 1e-5 else Vector((0, 1, 0))) * float(np.interp(t, [.05, .12, a.length], [.045, .043, .0375]))
            elif 0 <= u < b.length - .015:
                ax = j["el"] + e * u; o = c - ax; o -= e * o.dot(e); r = float(np.interp(u, [0, .06, .16, b.length], [.0375, .039, .032, .024])); q = max(0, min(1, (u - (b.length - .07)) / .05)); v.co = ax + (o.normalized() * (r * (1 - q) + o.length * q) if o.length > 1e-5 else o)
    dl = bm.verts.layers.deform.active; lim = (4, 4, 2, 1)[lod]
    for v in bm.verts:
        w8 = sorted(v[dl].items(), key=lambda x: -x[1])[:lim]; tot = sum(x[1] for x in w8) or 1; v[dl].clear()
        for i, x in w8: v[dl][i] = x / tot
    bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_area() < 1e-9], context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.transform(mw.inverted()); bm.to_mesh(me); bm.free()
    for n in ("custom_normal",):
        if n in me.attributes: me.attributes.remove(me.attributes[n])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(60)); me.update()


_cache = {}


def mannequin_parts(head, lod):
    arm = head.arm; L = limbs(arm); out = []; neck = arm.matrix_world @ arm.data.bones["Bip01 Neck"].head_local
    # a blank face: an egg with the least hint of a nose and brows
    p = Part(head.bone); n, m = ((26, 17), (18, 11), (10, 7), (7, 5))[lod]; z0, H = head.chin.z - .004, head.top - head.chin.z - .006; yc = head.c.y
    F = [0, .10, .28, .45, .60, .78, .91, 1]; W = [.030, .050, .065, .073, .076, .069, .046, 0]; A = [.074, .088, .092, .093, .089, .078, .052, 0]; K = [.004, .030, .066, .092, .101, .090, .058, 0]; rows = []
    for j in range(m):
        f = 1 - (1 - j / (m - 1)) ** 1.0; f = .5 - .5 * math.cos(math.pi * min(f, 1)) if lod < 3 else f; w, a, k = (float(np.interp(f, F, q)) for q in (W, A, K)); row = []
        for i in range(n):
            t = 2 * math.pi * i / n; s, c = math.sin(t), math.cos(t); e = 2.25; r = (abs(s) ** e + abs(c) ** e) ** (-1 / e); x, y = w * s * r, -(a if c > 0 else k) * c * r
            if c > 0 and lod < 2:
                y -= .011 * math.exp(-((f - .41) / .10) ** 2 - (x / .019) ** 2) + .005 * math.exp(-((f - .55) / .05) ** 2 - ((abs(x) - .028) / .020) ** 2) - .006 * math.exp(-((f - .47) / .05) ** 2 - ((abs(x) - .030) / .016) ** 2)
            row.append(Vector((x, yc + y, z0 + f * H)))
        rows.append(row)
    p.grid(rows, SKULL, closed=True); p.add(rows[0], [tuple(reversed(range(n)))], SKULL)
    g = (16, 12, 8, 5)[lod]; tilt = Vector((0, neck.y + .012, CUT - .035)); up = Vector((0, yc - .004, z0 + .055)); ax = (up - tilt).normalized()
    lathe(p, tilt, ax, [(.056, 0), (.051, .03), (.049, (up - tilt).length)] if lod < 2 else [(.055, 0), (.049, (up - tilt).length)], [SKULL, SKULL], g); out.append(p)
    # hinge bolts at elbows and knees
    if lod < 3:
        for s, j in L.items():
            for bone, c, r, axis in ((f"Bip01 {s} Forearm", j["el"], .0385, Vector((0, 1, 0))), (f"Bip01 {s} Calf", Vector((j["kn"].x, j["kn"].y - .004, .497)), .049, Vector((1, 0, 0)))):
                q = Part(bone)
                for k in (-1, 1):
                    if lod == 2 and k * (axis.x * j["kn"].x + axis.y * -1) < 0: continue
                    q.disc(c + axis * k * (r - .004), axis * k, .021, JOINT, (12, 8, 6)[lod], .007, .002)
                out.append(q)
    # a length of shop cloth over one shoulder, with its price tag
    q = Part("Bip01 Spine2"); tree = body_tree(head); n, c = ((26, 8), (14, 5), (7, 2), (4, 1))[lod]; rows = []
    for i in range(n + 1):
        u = i / n; row = []
        for k in range(c + 1):
            v = k / c - .5; x = .098 + v * (.105 + .045 * abs(u - .5) * 2) + (.030 * (.5 - u) if u < .5 else .02 * (u - .5)); sgn = -1 if u < .5 else 1; drop = max(0, abs(u - .5) - .10) / .40
            f = math.radians(90 - sgn * -1 * 0) ; wave = .007 * math.sin(v * 17 + 1.3) * (.35 + drop)
            if abs(u - .5) <= .10:
                a = math.radians(90 + (u - .5) / .10 * -62); dr = Vector((0, -math.cos(a) * -1, math.sin(a))); o = Vector((x, .018, 1.36))
                hit = tree.ray_cast(o + dr * .4, -dr, .4)[0]; row.append((hit or o + dr * .09) + dr * (.021 + wave * .5))
            else:
                z = 1.415 - drop * (.52 if u < .5 else .46) + .02 * v; o = Vector((x, 0, z)); dr = Vector((0, sgn, 0)); hit = tree.ray_cast(o + dr * .5, -dr, .5)[0]
                y = (hit.y if hit else sgn * .10) ; row.append(Vector((x, y, z)) + dr * (.013 + wave + .012 * drop + .010 * max(0, 1 - drop * 5))); 
        rows.append(row)
    for i in range(1, len(rows)):                                           # cloth hangs: it never swings back in under the chest
        for k in range(c + 1):
            if i / n > .60: rows[i][k].y = max(rows[i][k].y, rows[i - 1][k].y - .006)
    for i in range(len(rows) - 2, -1, -1):
        for k in range(c + 1):
            if i / n < .40: rows[i][k].y = min(rows[i][k].y, rows[i + 1][k].y + .006)
    q.grid(rows, SCARF); 
    if lod < 2:
        a = rows[int(n * .22)][0] + Vector((-.004, -.004, 0)); b = a + Vector((-.012, -.006, -.075))
        q.tube([a, a.lerp(b, .5) + Vector((-.004, -.002, 0)), b], .0012, STRING, 3); q.box(b + Vector((0, -.001, -.032)), (.046, .0016, .066), TAG)
    out.append(q); return {"doll": out}


STAND = {"A": (("left.upperArm", "Y", 40), ("right.upperArm", "Y", -16), ("right.lowerArm", "Y", 96), ("right.lowerArm", "Z", 14), ("left.lowerArm", "X", -14), ("head", "Z", -12), ("left.upperLeg", "Y", -4)),
         "B": (("left.upperArm", "Y", 30), ("left.upperArm", "X", -14), ("left.lowerArm", "X", -78), ("right.upperArm", "Y", -40), ("right.lowerArm", "X", -10), ("head", "Z", 16), ("right.upperLeg", "X", -9), ("right.lowerLeg", "X", 10)),
         "C": (("left.upperArm", "Y", 8), ("left.lowerArm", "Y", -34), ("left.lowerArm", "X", -20), ("right.upperArm", "Y", -36), ("right.lowerArm", "X", -34), ("head", "X", 8), ("spine", "Z", 6)),
         "D": (("left.upperArm", "Y", 38), ("right.upperArm", "Y", -38), ("left.upperArm", "X", 10), ("right.upperArm", "X", 12), ("left.lowerArm", "X", -20), ("right.lowerArm", "X", -20), ("head", "Z", 4), ("left.upperLeg", "X", -7), ("left.lowerLeg", "X", 6))}


def mannequin_statics(folder):
    """The shop dolls: the same model in four fixed poses, two LODs, no skeleton, no stand (a stand would give the live one away)."""
    rep, bad = {}, []
    for key, pose in STAND.items():
        bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, "Mannequin.blend")); arm, obs, _ = merged("Mannequin", ""); roles = lib.detect_roles(arm)
        for r, ax, deg in pose: lib._rotate_world(arm, roles[r], ax, deg)
        dg = bpy.context.evaluated_depsgraph_get(); made = []; off = None
        for i, (src, goal) in enumerate(((1, 2900), (2, 900))):
            o = obs[src]
            if not any(m.type == "ARMATURE" for m in o.modifiers): o.modifiers.new("a", "ARMATURE").object = arm
            dg.update(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg); me.transform(o.matrix_world); me.name = f"MS_Env_Mannequin_{key}_LOD{i}"
            q = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(q); t = lib.triangle_count(me)
            if t > goal:
                md = q.modifiers.new("d", "DECIMATE"); md.ratio = goal / t; kit.only(q); bpy.ops.object.modifier_apply(modifier="d")
            q.vertex_groups.clear(); lo, hi = lib.bounds([v.co for v in q.data.vertices]); off = off or Vector((-(lo[0] + hi[0]) / 2 * 0, 0, -lo[2])); q.data.transform(T(off)); made.append(q)
        export_static(os.path.join(folder, f"MS_Env_Mannequin_{key}.fbx"), made); t = [lib.triangle_count(q.data) for q in made]; print("CHECK", f"Mannequin_{key}", t)
        if t[0] >= 3000: bad.append(f"{key} {t}")
        rep[f"MS_Env_Mannequin_{key}"] = dict(lods=[dict(triangles=x) for x in t], pose=[dict(role=r, bone=roles[r], axisWorldBlender=a, degrees=d) for r, a, d in pose])
    return rep, bad


SPECIALS = {
    "Mannequin": dict(body="Female_Adult_01", parts=mannequin_parts, edit=mannequin_edit, variants={"": ("doll",)}, statics=mannequin_statics),
    "Speaker": dict(body="Male_Adult_01", parts=speaker_parts, variants={"": ("cab", "live"), "_Broken": ("cab", "dead")}, scale=(1.0, .55, .34, .24), info=speaker_info),
    "Helmet": dict(body="Male_Adult_05", parts=helmet_parts, variants={"": ("helmet", "hood"), "_Bare": ("hood",)}, drop="helmet"),
}


# --- scene -----------------------------------------------------------------------------------
ZOMBIE = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")


def weigh(o, p, lod):
    a = o.vertex_groups.new(name=p.bone)
    if not p.blend:
        a.add(range(len(o.data.vertices)), 1.0, "REPLACE"); return
    b = o.vertex_groups.new(name=p.blend[0])
    for v in o.data.vertices:
        w = max(0.0, min(1.0, p.blend[1](v.co))); w = round(w) if lod == 3 else w
        if w < .999: a.add([v.index], 1 - w, "REPLACE")
        if w > .001: b.add([v.index], w, "REPLACE")


def objects(name):
    """The body's LODs with the squeezed layout, and one object per part group and LOD, all in world space."""
    s = SPECIALS[name]; lib.reset_scene(); head = hw.Head(s["body"]); obs = {}
    for lod, me in enumerate(head.meshes):
        if s.get("edit"):
            s["edit"](head, me, lod)
            if lod == 0: head.co = [me.matrix_world @ v.co for v in me.data.vertices]
        uv = me.data.uv_layers[0].data
        a = np.empty(len(uv) * 2, np.float32); uv.foreach_get("uv", a); a[0::2] *= 1 - STRIP; uv.foreach_set("uv", a)
        for g, parts in s["parts"](head, lod).items():
            made = []
            for i, p in enumerate(parts):
                if not p.f: continue
                p.m = [x / 2 for x in p.m]                      # Mesh.object stores surface / 10; keep it under 1
                o = p.object(f"{g}_{lod}_{i}"); weigh(o, p, lod); made.append(o)
            if not made: continue
            if len(made) > 1:
                kit.only(*made); bpy.ops.object.join()
            made[0].name = f"{g}_{lod}"; obs[g, lod] = made[0]
    return head, obs


def repeats(me):
    """Pieces that are the same up to a shift (bulbs: whatever their direction) share one place in the atlas: {loop: loop to copy}."""
    up = list(range(len(me.vertices)))
    def top(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for f in me.polygons:
        a = top(f.vertices[0])
        for v in f.vertices[1:]: up[top(v)] = a
    comp, I = {}, me.attributes["ID"].data
    for f in me.polygons: comp.setdefault(top(f.vertices[0]), []).append(f)
    seen, copy, dup = {}, {}, set()
    for fs in comp.values():
        i = I[fs[0].loop_start].vector; ls = [l for f in fs for l in f.loop_indices]; co = [me.vertices[me.loops[l].vertex_index].co for l in ls]; k = (round(i[0] * 20), round(i[1] * 40), len(ls))
        for t, tco in seen.get(k, []):
            if (len(co) < 130 and k[0] in SAME) or all((c - co[0] - (d - tco[0])).length < 1e-3 for c, d in zip(co, tco)): copy.update(zip(ls, t)); dup.update(f.index for f in fs); break
        else: seen.setdefault(k, []).append((ls, co))
    return copy, dup


SAME = ()
HIGH = ()                                                                                   # small things with a drawing on them
LOW = ()                                                                                    # surfaces that need little detail


def unwrap(obs, scale=SCALE, margin=.004, share=False):
    copies = {}
    for (g, lod), o in obs.items():
        o.data.uv_layers.new(name="UVMap"); kit.only(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=1.05, island_margin=0, area_weight=.4, correct_aspect=False, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT")
        me = o.data; uv = me.uv_layers[0].data; A = sum(p.area for p in me.polygons)
        B = sum(abs((uv[l[1]].uv - uv[l[0]].uv).cross(uv[l[2]].uv - uv[l[0]].uv)) / 2 for l in (list(p.loop_indices) for p in me.polygons))
        k = math.sqrt(A / B) * scale[lod]
        for q in uv: q.uv = (q.uv[0] * k / STRIP, q.uv[1] * k)
        copies[o] = repeats(me) if share else ({}, set()); I = me.attributes["ID"].data
        if HIGH and lod == 0:
            for l in me.loops:
                if round(I[l.index].vector[0] * 20) in HIGH and me.vertices[l.vertex_index].co.z > 1.5: uv[l.index].uv = uv[l.index].uv * 2.6
        if LOW:
            for l in me.loops:
                if round(I[l.index].vector[0] * 20) in LOW: uv[l.index].uv = uv[l.index].uv * .5
    kit.only(*obs.values()); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_mode(type="FACE"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.object.mode_set(mode="OBJECT")
    for o, (_, dup) in copies.items():
        me = o.data
        if dup:
            for e in me.edges: e.select = False
            for v in me.vertices: v.select = False
            for f in me.polygons: f.select = f.index not in dup
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=share, scale=True, margin_method="FRACTION", margin=margin, shape_method="CONCAVE"); bpy.ops.object.mode_set(mode="OBJECT")
    for o, (copy, _) in copies.items():
        d = o.data.uv_layers[0].data
        for l, t in copy.items(): d[l].uv = d[t].uv
        for q in d: q.uv = (1 - STRIP + q.uv[0] * STRIP, q.uv[1])


def bake(name):
    global HIGH; HIGH = SPECIALS[name].get("high", ())
    head, obs = objects(name); unwrap(obs, SPECIALS[name].get("scale", SCALE), SPECIALS[name].get("margin", .004), SPECIALS[name].get("share", False)); os.makedirs(WORK, exist_ok=True)
    j = limbs(head.arm)["L"]; json.dump({k: list(v) for k, v in j.items()}, open(os.path.join(WORK, name + "_joints.json"), "w"))
    body = head.meshes[0]; me = body.data
    for k in ("P0", "N0", "ID"): me.attributes.new(k, "FLOAT_VECTOR", "CORNER")
    P, N, I = (me.attributes[k] for k in ("P0", "N0", "ID"))
    r3 = body.matrix_world.to_3x3()
    for l in me.loops:
        P.data[l.index].vector = body.matrix_world @ me.vertices[l.vertex_index].co; N.data[l.index].vector = (r3 @ l.normal).normalized(); I.data[l.index].vector = (BODY / 20, 0, 0)
    passes(name, [body] + list(obs.values()), lambda o: () if o is body else (head.meshes[int(o.name.split("_")[1])],), skip=(body,))
    for n in ("P0", "N0", "ID"): me.attributes.remove(me.attributes[n])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, name + ".blend"))
    print("BAKED", name, {f"{g}{l}": lib.triangle_count(o.data) for (g, l), o in obs.items()})


def passes(name, todo, mates, skip=()):
    """Writes position, normal, surface number and occlusion of the objects into images of their shared layout."""
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.world = sc.world or bpy.data.worlds.new("w")
    mat = bpy.data.materials.new("b"); mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear(); new = nt.nodes.new
    out, em, at, add, tex = new("ShaderNodeOutputMaterial"), new("ShaderNodeEmission"), new("ShaderNodeAttribute"), new("ShaderNodeVectorMath"), new("ShaderNodeTexImage")
    add.inputs[1].default_value = (3, 3, 3); nt.nodes.active = tex
    nt.links.new(at.outputs["Vector"], add.inputs[0]); nt.links.new(add.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    every = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in todo:
        o.data.materials.clear(); o.data.materials.append(mat)
    for k in ("P0", "N0", "ID", "AO"):
        im = bpy.data.images.new(k, BAKE, BAKE, float_buffer=True, alpha=False); im.colorspace_settings.name = "Non-Color"; im.generated_color = (0, 0, 0, 1); tex.image = im
        sc.cycles.samples = 20 if k == "AO" else 1; sc.world.light_settings.distance = .15; at.attribute_name = k
        for o in todo:
            if k == "AO" and o in skip: continue
            near = mates(o) if k == "AO" else ()
            for q in every: q.hide_render = not (q is o or q in near)
            kit.only(o); bpy.ops.object.bake(type="AO" if k == "AO" else "EMIT", margin=0, use_clear=False)
        a = np.empty(BAKE * BAKE * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(BAKE, BAKE, 4)[::-1, :, :3]
        np.save(os.path.join(WORK, f"{name}_{k}.npy"), a[..., :1] if k == "AO" else np.where(a.any(2, keepdims=True), a - 3, 0))
    for q in every: q.hide_render = False


def merged(name, variant):
    """Joined LODs for one variant from the baked scene; returns the armature and the four meshes."""
    s = SPECIALS[name]; arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); full = f"Special_{name}{variant}"; mat = bpy.data.materials.new(f"M_Special_{name}"); out = []
    src = sorted((o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(f"MS_{s['body']}_LOD")), key=lambda o: o.name)
    extra = []
    for lod, b in enumerate(src):
        o = b.copy(); o.data = b.data.copy(); bpy.context.scene.collection.objects.link(o); o.data.materials.clear(); o.data.materials.append(mat); inv = o.matrix_world.inverted(); n = 0; bits = []
        for g in s["variants"][variant]:
            q = bpy.data.objects.get(f"{g}_{lod}")
            if not q: continue
            c = q.copy(); c.data = q.data.copy(); bpy.context.scene.collection.objects.link(c); c.data.materials.clear(); c.data.materials.append(mat)
            for a in ("P0", "N0", "ID"): c.data.attributes.remove(c.data.attributes[a])
            c.data.transform(inv); c.matrix_world = o.matrix_world; c.data.uv_layers[0].name = o.data.uv_layers[0].name; n += lib.triangle_count(c.data); bits.append(c)
            for i in c.vertex_groups: assert i.name in o.vertex_groups, i.name
        if bits:
            kit.only(o, *bits); bpy.ops.object.join()
        jaw, skull = o.vertex_groups["Bip01 MJaw"], o.vertex_groups["Bip01 Head"].index
        if lod == 0 and not any(g.group == jaw.index and g.weight > 0 for v in o.data.vertices for g in v.groups):
            # nothing on the jaw: one chin vertex keeps the bone, so Unity gives this body the same bone list as the others
            v = next(v for v in o.data.vertices if len(v.groups) == 1 and v.groups[0].group == skull); v.groups[0].weight = .98; jaw.add([v.index], .02, "REPLACE")
        o.name = o.data.name = f"MS_{full}_LOD{lod}"; out.append(o); extra.append(n)
    return arm, out, extra


def finish(name):
    s = SPECIALS[name]; folder = os.path.join(OUT, f"Special_{name}"); os.makedirs(folder, exist_ok=True); bad, rep = [], {}
    for variant in s["variants"]:
        bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, name + ".blend"))
        arm, obs, extra = merged(name, variant); before = hw.bones_of(arm); file = os.path.join(folder, f"MS_Special_{name}{variant}.fbx")
        pts = [[(o.matrix_world @ v.co) for v in o.data.vertices] for o in obs]
        parent = arm.parent; arm.parent = None; arm.matrix_world = Matrix.Identity(4)
        for o in obs:
            o.parent = arm; o.matrix_parent_inverse = Matrix.Identity(4); o.matrix_basis = Matrix.Identity(4)
            for md in o.modifiers: md.object = arm
        bpy.context.view_layer.update(); body_build.export_fbx(file, [arm] + obs)
        lib.reset_scene(); new = lib.import_model(file); bpy.context.view_layer.update()
        a2 = next(o for o in new if o.type == "ARMATURE"); ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name); after = hw.bones_of(a2)
        e = []
        if before.keys() != after.keys(): e.append("xương khác thân")
        else:
            drift = max(abs(x - y) for n in before for r1, r2 in zip(before[n][1], after[n][1]) for x, y in zip(r1, r2))
            if drift > 1e-4: e.append(f"tư thế nghỉ lệch {drift}")
        if len(ms) != 4: e.append("thiếu LOD")
        lods = []
        for lod, o in enumerate(ms):
            tri = lib.triangle_count(o.data); lo, hi = lib.bounds([o.matrix_world @ v.co for v in o.data.vertices]); l0, h0 = lib.bounds(pts[lod])
            if max(abs(a - b) for a, b in zip(list(lo) + list(hi), list(l0) + list(h0))) > 1e-3: e.append(f"LOD{lod} lệch chỗ")
            if extra[lod] > s.get("limit", LIMIT)[lod]: e.append(f"LOD{lod} phụ kiện {extra[lod]} tam giác")
            w = [sum(g.weight for g in v.groups) for v in o.data.vertices]
            if min(w) < .99: e.append(f"LOD{lod} đỉnh thiếu trọng số")
            if max(len([g for g in v.groups if g.weight > 0]) for v in o.data.vertices) > (4, 4, 2, 1)[lod]: e.append(f"LOD{lod} quá số xương mỗi đỉnh")
            if len(o.data.materials) != 1: e.append("nhiều vật liệu")
            uv = o.data.uv_layers[0].data
            if min(min(q.uv) for q in uv) < -.001 or max(max(q.uv) for q in uv) > 1.001: e.append("UV ngoài 0..1")
            lods.append(dict(triangles=tri, parts=extra[lod], vertices=len(o.data.vertices)))
        rep[f"Special_{name}{variant}"] = dict(body=s["body"], lods=lods); bad += [f"{name}{variant}: {x}" for x in e]
        print("CHECK", name + variant, [(l["triangles"], l["parts"]) for l in lods], e or "DAT")
    if s.get("info"):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, name + ".blend")); s["info"](next(o for o in bpy.data.objects if o.type == "ARMATURE"), rep)
    if s.get("drop"):
        rep.update(static(name, f"MS_Special_{name}_Drop", s["drop"], folder))
    if s.get("statics"):
        r, b = s["statics"](folder); rep.update(r); bad += b
    json.dump(rep, open(os.path.join(folder, f"special_{name.lower()}.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    if bad:
        print("LOI", bad); raise SystemExit(1)


def static(name, file, group, folder):
    """A loose part as a static mesh, standing on its lowest point."""
    bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, name + ".blend")); mat = bpy.data.materials.new(f"M_Special_{name}"); obs = []; off = None
    for lod in range(3):
        q = bpy.data.objects[f"{group}_{lod}"]; me = q.data.copy()
        for a in ("P0", "N0", "ID"): me.attributes.remove(me.attributes[a])
        lo, hi = lib.bounds([v.co for v in me.vertices])
        off = off or Vector((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])); me.transform(T(off)); me.materials.clear(); me.materials.append(mat)
        o = bpy.data.objects.new(f"{file}_LOD{lod}", me); bpy.context.scene.collection.objects.link(o); obs.append(o)
    export_static(os.path.join(folder, file + ".fbx"), obs)
    t = [lib.triangle_count(o.data) for o in obs]; print("CHECK", file, t); return {file: dict(lods=[dict(triangles=x) for x in t])}


def export_static(path, obs):
    kit.only(*obs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_UNITS",
                             mesh_smooth_type="OFF", use_mesh_modifiers=False, use_tspace=False, bake_anim=False, path_mode="STRIP", embed_textures=False)


# --- previews --------------------------------------------------------------------------------
def shade(name, folder, stem, glow=1.6):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; L = nt.links.new
    def tex(s, nc=True):
        p = os.path.join(folder, f"T_{stem}_{s}.png")
        if not os.path.exists(p): return None
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(p)
        if nc: t.image.colorspace_settings.name = "Non-Color"
        return t
    bc, no, mo, em = tex("BC", False), tex("N"), tex("MOS"), tex("E", False)
    sp, inv, nm = nt.nodes.new("ShaderNodeSeparateColor"), nt.nodes.new("ShaderNodeMath"), nt.nodes.new("ShaderNodeNormalMap"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1
    L(bc.outputs[0], b.inputs["Base Color"]); L(mo.outputs[0], sp.inputs[0]); L(mo.outputs[1], inv.inputs[1]); L(inv.outputs[0], b.inputs["Roughness"]); L(sp.outputs[0], b.inputs["Metallic"]); L(no.outputs[0], nm.inputs[1]); L(nm.outputs[0], b.inputs["Normal"])
    cut = nt.nodes.new("ShaderNodeMath"); cut.operation = "GREATER_THAN"; cut.inputs[1].default_value = .4; L(bc.outputs[1], cut.inputs[0]); L(cut.outputs[0], b.inputs["Alpha"])
    if em:
        L(em.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = glow
    return m


POSES = {"walk": (("hips", "X", 5), ("spine", "X", 13), ("neck", "X", -5), ("head", "Y", 8), ("left.upperArm", "Y", 28), ("right.upperArm", "Y", -30), ("left.upperArm", "X", -30), ("right.upperArm", "X", -12),
                  ("left.lowerArm", "X", -30), ("right.lowerArm", "X", -38), ("left.upperLeg", "X", -24), ("left.lowerLeg", "X", 22), ("right.upperLeg", "X", 12), ("right.lowerLeg", "X", 16)),
         "hunch": (("hips", "X", 10), ("spine", "X", 14), ("chest", "X", 12), ("neck", "X", -12), ("head", "X", -10), ("left.upperArm", "Y", 34), ("right.upperArm", "Y", -34), ("left.upperArm", "X", -8), ("right.upperArm", "X", -20),
                   ("left.lowerArm", "X", -20), ("right.lowerArm", "X", -30), ("left.upperLeg", "X", -26), ("left.lowerLeg", "X", 30), ("right.upperLeg", "X", 6), ("right.lowerLeg", "X", 24)),
         "still": (("left.upperArm", "Y", 38), ("right.upperArm", "Y", -30), ("left.lowerArm", "X", -50), ("right.upperArm", "X", 8), ("right.lowerArm", "X", -14), ("head", "Z", 14))}


def put(path, folder, stem, pose, x, y=0, yaw=0, lod=0):
    new = lib.import_model(path); bpy.context.view_layer.update(); arm = next(o for o in new if o.type == "ARMATURE"); roles = lib.detect_roles(arm)
    for r, ax, deg in POSES[pose]: lib._rotate_world(arm, roles[r], ax, deg)
    m = shade(stem + str(x), folder, stem); ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name)
    for i, o in enumerate(ms):
        o.hide_render = i != lod; o.data.materials.clear(); o.data.materials.append(m)
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); ev = ms[lod].evaluated_get(dg); low = min((ev.matrix_world @ v.co).z for v in ev.data.vertices)
    arm.matrix_world = T((x, y, -low)) @ R(math.radians(yaw), 4, "Z") @ arm.matrix_world; bpy.context.view_layer.update(); return arm, ms


def stage():
    lib.reset_scene(); sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE_NEXT"; sc.eevee.taa_render_samples = 32; sc.view_settings.view_transform = "AgX"
    g = bpy.data.meshes.new("g"); g.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)]); go = bpy.data.objects.new("g", g); sc.collection.objects.link(go)
    m = bpy.data.materials.new("g"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.06, .062, .066, 1); b.inputs["Roughness"].default_value = .6; g.materials.append(m)
    sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam
    return sc, sc.world.node_tree.nodes["Background"], cam


def light(kind, p, look, e, size=1.0, col=(1, 1, 1), spot=40):
    d = bpy.data.lights.new("l", kind); d.energy = e; d.color = col
    if kind == "AREA": d.size = size
    if kind == "SPOT": d.spot_size = math.radians(spot); d.spot_blend = .7
    o = bpy.data.objects.new("l", d); bpy.context.scene.collection.objects.link(o); o.location = p; o.rotation_euler = (Vector(look) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); return o


def shot(sc, cam, file, p, look, fov, w, h, crop=None):
    cam.location = p; cam.rotation_euler = (Vector(look) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); cam.data.sensor_fit = "VERTICAL"; cam.data.angle = math.radians(fov)
    r = sc.render; r.resolution_x, r.resolution_y = w, h; r.use_border = r.use_crop_to_border = bool(crop)
    if crop:
        r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = .5 - crop[0] / 2 / w, .5 + crop[0] / 2 / w, .5 - crop[1] / 2 / h, .5 + crop[1] / 2 / h
    r.filepath = os.path.join(WORK, file); bpy.ops.render.render(write_still=True)


ZOMBIE = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")
LOOK = {"Helmet": ("walk", "Male_Adult_01"), "Speaker": ("hunch", "Male_Adult_05"), "Mannequin": ("still", "Female_Adult_01")}


def preview(name, which=("near", "side", "far")):
    pose, other = LOOK[name]; folder = os.path.join(OUT, f"Special_{name}"); stem = f"Special_{name}"
    sc, bg, cam = stage(); variants = list(SPECIALS[name]["variants"])
    put(os.path.join(folder, f"MS_{stem}.fbx"), folder, stem, pose, 0, yaw=0)
    if len(variants) > 1: put(os.path.join(folder, f"MS_{stem}{variants[1]}.fbx"), folder, stem, pose, 1.25, .35)
    put(os.path.join(ZOMBIE, other, f"MS_{other}.fbx"), os.path.join(ZOMBIE, other), other, "walk", -1.25, .35)
    if name == "Mannequin":
        # the same doll with its cracks open, and one of the shop dolls
        put(os.path.join(folder, f"MS_{stem}.fbx"), WORK, "Mannequin_cracked", "walk", 1.25, .35)
        old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(folder, "MS_Env_Mannequin_A.fbx"), use_anim=False)
        for o in set(bpy.data.objects) - old:
            o.hide_render = not o.name.endswith("LOD0"); o.data.materials.clear(); o.data.materials.append(shade("st", folder, stem)); o.matrix_world = T((-.62, .9, 0)) @ o.matrix_world
    if name == "Helmet":
        lib_before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(folder, f"MS_{stem}_Drop.fbx"), use_anim=False)
        for o in set(bpy.data.objects) - lib_before:
            o.hide_render = not o.name.endswith("LOD0"); o.data.materials.clear(); o.data.materials.append(shade("drop", folder, stem)); o.matrix_world = T((.75, -.75, .06)) @ R(.9, 4, "X") @ R(.5, 4, "Z") @ o.matrix_world
    bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .22
    ls = [light("AREA", (-2.2, -2.6, 3), (0, 0, 1), 190, 1.4, (1, .95, .88)), light("AREA", (2.6, 1.6, 2.6), (0, 0, 1.2), 130, 1.0, (.7, .82, 1))]
    if "near" in which: shot(sc, cam, f"{name}_near.png", (1.3, -3.3, 1.75), (0, 0, .98), 38, 1300, 1000)
    if "side" in which:
        shot(sc, cam, f"{name}_back.png", (-1.9, 2.9, 1.8), (0, 0, .98), 38, 1300, 1000); shot(sc, cam, f"{name}_head.png", (.45, -1.25, 1.75), (0, -.12, 1.5), 34, 1000, 1000)
    if name == "Guard": shot(sc, cam, "Guard_arm.png", (1.15, -1.15, 1.5), (.12, 0, 1.36), 40, 900, 900)
    if "far" in which:
        for l in ls: bpy.data.objects.remove(l)
        bg.inputs[0].default_value = (.35, .5, .85, 1); bg.inputs[1].default_value = .10
        light("SPOT", (.2, -25, 1.5), (0, 0, 1), 9000, spot=16)
        shot(sc, cam, f"{name}_far.png", (0, -25, 1.65), (0, 0, 1), 60, 1920, 1080, (320, 160))


def dolls():
    folder = os.path.join(OUT, "Special_Mannequin"); sc, bg, cam = stage(); m = shade("d", folder, "Special_Mannequin")
    for i, k in enumerate("ABCD"):
        old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(folder, f"MS_Env_Mannequin_{k}.fbx"), use_anim=False)
        for o in set(bpy.data.objects) - old:
            o.hide_render = not o.name.endswith("LOD0"); o.data.materials.clear(); o.data.materials.append(m); o.matrix_world = T((-1.65 + i * 1.1, 0, 0)) @ o.matrix_world
    bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .22
    light("AREA", (-2.2, -3.2, 3), (0, 0, 1), 260, 1.6, (1, .95, .88)); light("AREA", (2.6, 1.6, 2.6), (0, 0, 1.2), 130, 1.0, (.7, .82, 1))
    shot(sc, cam, "Dolls.png", (.3, -5.6, 1.5), (0, 0, .95), 24, 1600, 800)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if a[0] == "dolls": dolls(); sys.exit()
    {"bake": bake, "finish": finish, "preview": preview}[a[0]](*a[1:2]) if len(a) < 3 else preview(a[1], a[2:])
