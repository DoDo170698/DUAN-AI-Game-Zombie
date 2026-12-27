"""Mesh helpers of the environment kit (runs inside Blender's Python only).

Blender space of every piece: X right, -Y front, Z up, metres. The exporter turns that into Unity's
X (mirrored), +Z front, Y up. A piece is built three times, once per LOD: primitives drop their bevels,
use fewer segments and leave out small parts by themselves, so UVs stay exact at every level.
"""
import math
import os
import random

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector, noise as mnoise

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
EXTRACTED = os.path.join(ROOT, ".tmp", "asset-staging", "extracted")

# Tiling materials: metres covered by one repeat.
TILE = {
    "AsphaltDamp": 4, "AsphaltWet": 4, "ConcreteFloor": 4, "ConcreteRaw": 4, "PlasterOchre": 4, "PlasterTeal": 4, "PlasterCream": 4,
    "PlasterCement": 4, "PlasterMossy": 4, "BrickExposed": 3, "TinGrey": 3, "TinRust": 3, "TileWhite": 1.6, "MetalGreen": 2,
    "MetalBlue": 2, "MetalGrey": 2, "Sidewalk": 3.2, "FloorPattern": 1.6, "ShutterGrey": 2, "ShutterBlue": 2, "ShutterGreen": 2,
    "WoodPlank": 2, "TarpBlue": 2, "TarpOrange": 2, "TarpGreen": 2, "TarpStripe": 2, "GlassDark": 2, "GlowSodium": 1, "GlowWarm": 1, "GlowRed": 1, "GlowFlood": 1,
}
SWATCH_NAMES = []  # filled from env_textures.SWATCHES by env_kit_build
SIGNS = {}         # filled from signs.json
HOME = {}          # filled from home.json

SKIP = (0.0, 0.07, 0.22)   # parts smaller than this (metres) are left out at LOD 0, 1, 2


def V(*a):
    return Vector(a)


def rot(x=0, y=0, z=0):
    return Euler((math.radians(x), math.radians(y), math.radians(z))).to_matrix().to_4x4()


def at(x=0, y=0, z=0, r=None, s=1.0):
    m = Matrix.Translation((x, y, z))
    if r is not None:
        m = m @ r
    if s != 1.0:
        m = m @ (Matrix.Diagonal((*s, 1)) if hasattr(s, "__len__") else Matrix.Scale(s, 4))
    return m


class Piece:
    def __init__(self, name, lod, seed):
        self.name, self.lod = name, lod
        self.rng = random.Random(seed)       # for builders: same sequence at every LOD
        self._uv_rng = random.Random(seed + 1)
        self.verts, self.faces, self.uvs, self.mats, self.face_mat = [], [], [], [], []
        self.colliders = []                  # (centre, size) in Blender space
        self.m = Matrix.Identity(4)          # current transform, see `placed`

    # --- low level
    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def _emit(self, verts, faces, uvs, mat, m=None):
        """uvs: per face, list of (u, v) already in texture space."""
        full = self.m @ m if m is not None else self.m
        flip = full.to_3x3().determinant() < 0
        base = len(self.verts)
        self.verts += [full @ Vector(v) for v in verts]
        for f, uv in zip(faces, uvs):
            idx = [base + i for i in f]
            uv = list(uv)
            if flip:
                idx.reverse(); uv.reverse()
            self.faces.append(idx); self.uvs.append(uv); self.face_mat.append(self.mat(mat))

    def skip(self, size, keep=False):
        return not keep and size < SKIP[self.lod]

    def seg(self, n, low=4):
        return max(low, int(round(n * (1.0, 0.6, 0.35)[self.lod])))

    # --- UV
    def _project(self, verts, faces, mat, world=None):
        """Box projection. Tiling materials: metres from the piece origin. Swatch cells: fitted into the cell."""
        co = [world @ Vector(v) if world else Vector(v) for v in verts]
        out, dirs = [], []
        for f in faces:
            p = [co[i] for i in f]
            n = Vector((0, 0, 0))
            for i in range(len(p)):
                a, b = p[i], p[(i + 1) % len(p)]
                n += a.cross(b)
            ax = max(range(3), key=lambda i: abs(n[i]) + (0.001 if i == 1 else 0))
            s = 1 if n[ax] >= 0 else -1
            if ax == 0:
                uv = [(q.y * s, q.z) for q in p]
            elif ax == 1:
                uv = [(-q.x * s, q.z) for q in p]
            else:
                uv = [(q.x, q.y * s) for q in p]
            out.append(uv); dirs.append(ax)
        return self._to_material(out, dirs, mat)

    def _to_material(self, uvs, groups, mat):
        """uvs in metres to texture space. "#name": stretched over a rectangle of the Home atlas; "~name": cut from it at 700 px/m."""
        if mat[0] in "#~":
            x, y, w, h = HOME["rects"][mat[1:]]
            S, e = HOME["size"], 3
            out = [None] * len(uvs)
            for g in set(groups):
                sel = [k for k, q in enumerate(groups) if q == g]
                us = [u for k in sel for u, _ in uvs[k]]; vs = [v for k in sel for _, v in uvs[k]]
                u0, v0, eu, ev = min(us), min(vs), max(max(us) - min(us), 1e-5), max(max(vs) - min(vs), 1e-5)
                su, sv, ou, ov = (w - 2 * e) / eu, (h - 2 * e) / ev, 0, 0
                if mat[0] == "~":
                    su, sv = min(su, 700), min(sv, 700)
                    ou = self._uv_rng.random() * (w - 2 * e - eu * su); ov = self._uv_rng.random() * (h - 2 * e - ev * sv)
                for k in sel:
                    out[k] = [((x + e + ou + (u - u0) * su) / S, 1 - (y + h - e - ov - (v - v0) * sv) / S) for u, v in uvs[k]]
            return "Home", out
        if not mat.startswith("@"):
            t = TILE[mat]
            return mat, [[(u / t + 0.5, v / t) for u, v in uv] for uv in uvs]
        i = SWATCH_NAMES.index(mat[1:])
        cx, cy = (i % 8) / 8, 1 - (i // 8 + 1) / 8
        out = [None] * len(uvs)
        for g in set(groups):
            sel = [k for k, x in enumerate(groups) if x == g]
            us = [u for k in sel for u, _ in uvs[k]]; vs = [v for k in sel for _, v in uvs[k]]
            u0, v0, eu, ev = min(us), min(vs), max(max(us) - min(us), 1e-5), max(max(vs) - min(vs), 1e-5)
            su, sv = min(2.0, 0.9 / eu), min(2.0, 0.9 / ev)          # 2 cells per metre = 512 px/m
            ou = 0.05 + self._uv_rng.random() * (0.9 - eu * su); ov = 0.05 + self._uv_rng.random() * (0.9 - ev * sv)
            for k in sel:
                out[k] = [(cx + (ou + (u - u0) * su) / 8, cy + (ov + (v - v0) * sv) / 8) for u, v in uvs[k]]
        return "Swatch", out

    # --- primitives. mat: a tiling material, or "@cell" of the shared swatch atlas.
    def box(self, c, size, mat, bevel=0.0, r=None, keep=False, drop=()):
        """c: centre. drop: faces to leave out, any of '-x +x -y +y -z +z'."""
        if self.skip(max(size), keep):
            return
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((*size, 1)))
        if drop:
            keys = {"-x": (0, -1), "+x": (0, 1), "-y": (1, -1), "+y": (1, 1), "-z": (2, -1), "+z": (2, 1)}
            dead = [f for f in bm.faces for d in drop if f.normal[keys[d][0]] * keys[d][1] > 0.9]
            bmesh.ops.delete(bm, geom=dead, context="FACES")
        if bevel and self.lod == 0:
            bmesh.ops.bevel(bm, geom=[e for e in bm.edges if not e.is_boundary], offset=min(bevel, min(size) * 0.45), segments=1, profile=0.5, affect="EDGES")
        self._from_bm(bm, mat, at(*c, r))

    def _from_bm(self, bm, mat, m):
        bm.verts.index_update()
        verts = [v.co.copy() for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        bm.free()
        name, uv = self._project(verts, faces, mat, None if mat[0] in "@#~" else m)
        self._emit(verts, faces, uv, name, m)

    def ring_surface(self, rings, mat, closed=True, caps=(True, True), length_uv=None):
        """Skin over rings of equal point count. closed: each ring is a loop."""
        n = len(rings[0])
        verts = [p for r in rings for p in r]
        cum = [0.0]
        for a, b in zip(rings, rings[1:]):
            cum.append(cum[-1] + max((Vector(p) - Vector(q)).length for p, q in zip(a, b)))
        big = max(rings, key=lambda r: sum((Vector(r[i]) - Vector(r[i - 1])).length for i in range(1, n)))
        arc = [0.0]
        for i in range(n if closed else n - 1):
            arc.append(arc[-1] + (Vector(big[(i + 1) % n]) - Vector(big[i])).length)
        faces, uvs, groups = [], [], []
        for j in range(len(rings) - 1):
            for i in range(n if closed else n - 1):
                k = (i + 1) % n
                q = [j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i]
                uv = [(arc[i], cum[j]), (arc[i + 1], cum[j]), (arc[i + 1], cum[j + 1]), (arc[i], cum[j + 1])]
                pts = [verts[x] for x in q]
                keep = [x for x in range(4) if (Vector(pts[x]) - Vector(pts[x - 1])).length > 1e-6]
                if len(keep) >= 3:
                    faces.append([q[x] for x in keep]); uvs.append([uv[x] for x in keep]); groups.append(0)
        if closed:
            for want, j, rev in ((caps[0], 0, True), (caps[1], len(rings) - 1, False)):
                pts = [Vector(p) for p in rings[j]]
                if not want or max((p - pts[0]).length for p in pts) < 1e-5:
                    continue
                c = sum(pts, Vector()) / n
                e = (pts[0] - c).normalized(); f2 = (pts[n // 4] - c).normalized()
                idx, uv = [j * n + i for i in range(n)], [((p - c).dot(e), (p - c).dot(f2)) for p in pts]
                if rev:
                    idx.reverse(); uv.reverse()
                faces.append(idx); uvs.append(uv); groups.append(1 + j)
        name, uv = self._to_material(uvs, groups, mat)
        self._emit(verts, faces, uv, name)

    def cyl(self, p0, p1, r0, mat, r1=None, seg=12, caps=(True, True), keep=False):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        if self.skip(max(d.length, r0 * 2), keep):
            return
        q = d.to_track_quat("Z", "Y").to_matrix()
        n = self.seg(seg, 3 if r0 < 0.03 else 5)
        ring = lambda p, r: [p + q @ Vector((math.cos(2 * math.pi * i / n) * r, math.sin(2 * math.pi * i / n) * r, 0)) for i in range(n)]
        self.ring_surface([ring(p0, r0), ring(p1, r0 if r1 is None else r1)], mat, caps=caps)

    def lathe(self, profile, mat, c=(0, 0, 0), seg=16, r=None, keep=False, caps=(True, True), sq=0.0):
        """profile: (radius, height) from bottom to top. sq > 0 squares the circle."""
        if self.skip(max(max(p[0] for p in profile) * 2, profile[-1][1] - profile[0][1]), keep):
            return
        n, m = self.seg(seg, 5), at(*c, r)
        def ring(rad, z):
            out = []
            for i in range(n):
                a = 2 * math.pi * (i + 0.5) / n
                x, y = math.cos(a), math.sin(a)
                k = 1 / (abs(x) ** (2 + sq * 6) + abs(y) ** (2 + sq * 6)) ** (1 / (2 + sq * 6))
                out.append(m @ Vector((x * k * rad, y * k * rad, z)))
            return out
        self.ring_surface([ring(max(p[0], 1e-6), p[1]) for p in profile], mat, caps=caps)

    def tube(self, pts, r, mat, seg=6, closed=False, keep=False, caps=False):
        pts = [Vector(p) for p in pts]
        if self.skip(sum((b - a).length for a, b in zip(pts, pts[1:])), keep):
            return
        if self.lod and len(pts) > 6 and not closed:
            pts = pts[:: 1 + self.lod] + ([pts[-1]] if (len(pts) - 1) % (1 + self.lod) else [])
        n = self.seg(seg, 3)
        rings, up = [], None
        for i, p in enumerate(pts):
            a = pts[i - 1] if i or closed else p
            b = pts[(i + 1) % len(pts)] if i + 1 < len(pts) or closed else p
            t = (b - a).normalized()
            if up is None:
                up = t.orthogonal().normalized()
            up = (up - t * up.dot(t)).normalized()
            side = t.cross(up)
            rings.append([p + (up * math.cos(2 * math.pi * k / n) + side * math.sin(2 * math.pi * k / n)) * r for k in range(n)])
        if closed:
            rings.append(rings[0])
        self.ring_surface(rings, mat, caps=(caps, caps))

    def torus(self, c, R, r, mat, axis="Y", seg=20, ring=8, keep=False):
        if self.skip(R * 2, keep):
            return
        n = self.seg(seg, 8)
        e = {"X": (V(0, 1, 0), V(0, 0, 1)), "Y": (V(1, 0, 0), V(0, 0, 1)), "Z": (V(1, 0, 0), V(0, 1, 0))}[axis]
        self.tube([Vector(c) + (e[0] * math.cos(2 * math.pi * i / n) + e[1] * math.sin(2 * math.pi * i / n)) * R for i in range(n)], r, mat, seg=ring, closed=True, keep=True)

    def ball(self, c, r, mat, seg=8, squash=1.0, keep=False, tilt=None):
        rad = r if not hasattr(r, "__len__") else max(r)
        if self.skip(rad * 2, keep):
            return
        n, k = self.seg(seg, 5), max(3, self.seg(seg, 4) // 2 + 1)
        rx, ry, rz = (r if hasattr(r, "__len__") else (r, r, r * squash))
        m = at(*c, tilt)
        rings = [[m @ Vector((math.cos(2 * math.pi * i / n) * rx * math.sin(math.pi * j / k), math.sin(2 * math.pi * i / n) * ry * math.sin(math.pi * j / k), -rz * math.cos(math.pi * j / k)))
                  for i in range(n)] for j in range(k + 1)]
        self.ring_surface(rings, mat, caps=(False, False))

    def grid(self, fn, nu, nv, mat, both=False, thickness=0.0, keep=True, uvscale=None):
        """fn(u, v) -> point, u and v in 0..1. Front face is the side where d/du x d/dv points."""
        nu, nv = max(1, self.seg(nu, 1)), max(1, self.seg(nv, 1))
        P = [[Vector(fn(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]
        lu = [0.0]
        for i in range(nu):
            lu.append(lu[-1] + max((P[j][i + 1] - P[j][i]).length for j in (0, nv // 2, nv)))
        lv = [0.0]
        for j in range(nv):
            lv.append(lv[-1] + max((P[j + 1][i] - P[j][i]).length for i in (0, nu // 2, nu)))
        verts = [p for row in P for p in row]
        w = nu + 1
        faces = [[j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i] for j in range(nv) for i in range(nu)]
        uvs = [[(lu[i], lv[j]), (lu[i + 1], lv[j]), (lu[i + 1], lv[j + 1]), (lu[i], lv[j + 1])] for j in range(nv) for i in range(nu)]
        name, uv = self._to_material(uvs, [0] * len(uvs), mat)
        self._emit(verts, faces, uv, name)
        if both:
            verts2 = [v.copy() for v in verts]
            if thickness:
                for j in range(nv + 1):
                    for i in range(nu + 1):
                        a = P[j][min(i + 1, nu)] - P[j][max(i - 1, 0)]; b = P[min(j + 1, nv)][i] - P[max(j - 1, 0)][i]
                        verts2[j * w + i] -= a.cross(b).normalized() * thickness
            self._emit(verts2, [f[::-1] for f in faces], [u[::-1] for u in uv], name)

    def quad(self, pts, mat, uv=None):
        """pts counter-clockwise from the bottom left, seen from the front."""
        if uv is None:
            name, u = self._project(pts, [[0, 1, 2, 3]], mat)
            self._emit(pts, [[0, 1, 2, 3]], u, name)
        else:
            self._emit(pts, [[0, 1, 2, 3]], [uv], mat)

    def sign(self, rect, pts, mat="Signs"):
        x, y, w, h = SIGNS["rects"][rect]
        S, e = SIGNS["size"], 1.5
        u0, u1, v0, v1 = (x + e) / S, (x + w - e) / S, 1 - (y + h - e) / S, 1 - (y + e) / S
        self.quad(pts, mat, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])

    def sign_front(self, rect, x0, x1, z0, z1, y, mat="Signs"):
        self.sign(rect, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], mat)

    def loft(self, sections, mat, n=12, caps=(True, True)):
        """sections: (x, y, z, half width along Y, half height along Z, exponent) skinned along X."""
        n = self.seg(n, 6)
        rings = []
        for x, y, z, w, h, e in sections:
            ring = []
            for i in range(n):
                a = 2 * math.pi * i / n
                c, s = math.cos(a), math.sin(a)
                ring.append(V(x, y + math.copysign(abs(c) ** (2 / e), c) * w, z + math.copysign(abs(s) ** (2 / e), s) * h))
            rings.append(ring)
        self.ring_surface(rings, mat, caps=caps)

    def rects(self, x0, x1, z0, z1, y, mat, holes=(), depth=0.0, reveal=None, keep_ends=False):
        """Front-facing wall skin (faces -Y) at y with rectangular holes (x0, x1, z0, z1); reveals go back by depth."""
        xs = sorted({x0, x1, *[h[0] for h in holes], *[h[1] for h in holes]})
        zs = sorted({z0, z1, *[h[2] for h in holes], *[h[3] for h in holes]})
        inside = lambda x, z: any(h[0] < x < h[1] and h[2] < z < h[3] for h in holes)
        for b, t in zip(zs, zs[1:]):
            run = None
            for a, c in list(zip(xs, xs[1:])) + [(None, None)]:
                solid = a is not None and not inside((a + c) / 2, (b + t) / 2)
                if solid:
                    run = (run[0], c) if run else (a, c)
                elif run:
                    self.quad([(run[0], y, b), (run[1], y, b), (run[1], y, t), (run[0], y, t)], mat); run = None
        if depth:
            k, m = y + depth, reveal or mat
            for a, c, b, t in holes:
                self.quad([(a, y, b), (a, k, b), (a, k, t), (a, y, t)], m)
                self.quad([(c, k, b), (c, y, b), (c, y, t), (c, k, t)], m)
                self.quad([(a, y, t), (a, k, t), (c, k, t), (c, y, t)], m)
                if b > z0:
                    self.quad([(a, k, b), (a, y, b), (c, y, b), (c, k, b)], m)

    def heap(self, c, rx, ry, h, r, mat, count=26, seg=7, squash=1.0):
        """A pile: a dome, with separate items on its surface at LOD 0."""
        self.grid(lambda u, v: (c[0] + rx * (1 - v) * math.cos(2 * math.pi * u), c[1] + ry * (1 - v) * math.sin(2 * math.pi * u), c[2] + h * 0.8 * math.sin(v * math.pi / 2)), 10, 3, mat)
        for i in range(count):
            t = math.sqrt((i + 0.5) / count) * 0.92
            a = i * 2.39996 + self.rng.random() * 0.4
            z = c[2] + h * 0.8 * math.sin((1 - t) * math.pi / 2) + r * squash * 0.35
            tilt = rot(self.rng.uniform(0, 180), self.rng.uniform(0, 180), 0)
            if self.lod == 0:
                self.ball((c[0] + rx * t * math.cos(a), c[1] + ry * t * math.sin(a), z), r * self.rng.uniform(0.85, 1.1), mat, seg=seg, squash=squash, keep=True, tilt=tilt)
            else:
                self.rng.random()

    def greens(self, c, length, count, mat, yaw=0.0, droop=0.35, width=0.05):
        """A bunch of leaves lying down, stems at c."""
        if self.lod == 2:
            return
        for i in range(count if self.lod == 0 else count // 2):
            a = math.radians(yaw + self.rng.uniform(-28, 28)); L = length * self.rng.uniform(0.75, 1.1); up = self.rng.uniform(0.05, 0.4) * L
            d, s = V(math.cos(a), math.sin(a), 0), V(-math.sin(a), math.cos(a), 0)
            curl = self.rng.uniform(-0.4, 0.4)
            def leaf(u, v, d=d, s=s, L=L, up=up, curl=curl):
                w = width * (0.25 + 1.5 * math.sin(math.pi * min(1, v * 0.9 + 0.08)) ** 1.2) * (u - 0.5) * 2
                return Vector(c) + d * (L * v) + s * w + V(0, 0, up * math.sin(v * math.pi * (0.5 + droop)) + abs(u - 0.5) * 0.03 + curl * w * 0.3)
            self.grid(leaf, 2, 4, mat, both=True)

    def placed(self, m):
        return _Placed(self, m)

    # --- external meshes
    def ext(self, part, target, m=None, matmap=None, cell=None):
        """Adds an imported part (see `External`). target: triangles at LOD 0, or a tuple per LOD."""
        goal = target if hasattr(target, "__len__") else (target, int(target * 0.4), int(target * 0.15))
        g = part.reduced(goal[self.lod])
        if cell:
            name, uv = self._project(g["v"], g["f"], cell)
            self._emit(g["v"], g["f"], uv, name, m)
            return
        for src in sorted(set(g["m"])):
            dst = matmap[src] if isinstance(matmap, dict) else matmap
            if not dst:
                continue
            sel = [i for i, x in enumerate(g["m"]) if x == src]
            if dst.startswith("@") or dst in TILE:
                name, uv = self._project(g["v"], [g["f"][i] for i in sel], dst, m)
            else:
                name, uv = dst, [g["uv"][i] for i in sel]
            self._emit(g["v"], [g["f"][i] for i in sel], uv, name, m)

    def col(self, c, size):
        self.colliders.append((tuple(c), tuple(size)))

    # --- output
    def to_object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        for n in self.mats:
            me.materials.append(material(n))
        layer = me.uv_layers.new(name="UVMap")
        flat = [c for uv in self.uvs for p in uv for c in p]
        layer.data.foreach_set("uv", flat)
        me.polygons.foreach_set("material_index", self.face_mat)
        bad = me.validate(verbose=False)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        dead = [f for f in bm.faces if f.calc_area() < 2e-9]
        bmesh.ops.delete(bm, geom=dead, context="FACES")
        bm.to_mesh(me); bm.free()
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        me.set_sharp_from_angle(angle=math.radians(46))
        return ob


class _Placed:
    def __init__(self, p, m):
        self.p, self.add = p, m

    def __enter__(self):
        self.old = self.p.m
        self.p.m = self.old @ self.add
        return self.p

    def __exit__(self, *a):
        self.p.m = self.old


_materials = {}


def material(name):
    full = "M_Env_" + name
    m = bpy.data.materials.get(full)
    return m or bpy.data.materials.new(full)


# --- external sources ---------------------------------------------------------------------------

class External:
    """Triangles of one imported part in its own frame, with cached reductions."""

    def __init__(self, v, f, uv, m):
        self.v, self.f, self.uv, self.m, self.cache = v, f, uv, m, {}

    @property
    def tris(self):
        return sum(len(f) - 2 for f in self.f)

    def bounds(self):
        a = np.array([tuple(v) for v in self.v])
        return a.min(0), a.max(0)

    def reduced(self, goal):
        if goal in self.cache:
            return self.cache[goal]
        if self.tris <= goal:
            g = {"v": self.v, "f": self.f, "uv": self.uv, "m": self.m}
        else:
            names = sorted(set(self.m))
            me = bpy.data.meshes.new("tmp")
            me.from_pydata([tuple(v) for v in self.v], [], self.f)
            for n in names:
                me.materials.append(bpy.data.materials.get(n) or bpy.data.materials.new(n))
            me.uv_layers.new().data.foreach_set("uv", [c for uv in self.uv for p in uv for c in p])
            me.polygons.foreach_set("material_index", [names.index(x) for x in self.m])
            ob = bpy.data.objects.new("tmp", me)
            bpy.context.scene.collection.objects.link(ob)
            # Flat areas first: dissolving them costs no shape and leaves the collapse less to do.
            d = ob.modifiers.new("flat", "DECIMATE"); d.decimate_type = "DISSOLVE"; d.angle_limit = math.radians(3); d.delimit = {"UV", "MATERIAL", "SHARP"}
            ob.modifiers.new("tri", "TRIANGULATE")
            n = len(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
            if n > goal:
                d = ob.modifiers.new("d", "DECIMATE"); d.ratio = goal / n * 0.98; d.use_collapse_triangulate = True
            ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
            uv = ev.uv_layers[0].data
            g = {"v": [v.co.copy() for v in ev.vertices], "f": [list(p.vertices) for p in ev.polygons],
                 "uv": [[tuple(uv[i].uv) for i in p.loop_indices] for p in ev.polygons], "m": [names[p.material_index] for p in ev.polygons]}
            bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
        self.cache[goal] = g
        return g

    def moved(self, m):
        return External([m @ v for v in self.v], self.f, self.uv, self.m)

    def based(self, scale=1.0):
        """Origin at the middle of the footprint, on the ground."""
        a, b = self.bounds()
        s = scale if hasattr(scale, "__len__") else (scale,) * 3
        return self.moved(Matrix.Diagonal((*s, 1)) @ Matrix.Translation((-(a[0] + b[0]) / 2, -(a[1] + b[1]) / 2, -a[2])))

    def split(self):
        """Loose parts, largest first."""
        parent = list(range(len(self.v)))
        def find(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]; i = parent[i]
            return i
        # Weld by position so that UV seams do not cut a part in two.
        seen = {}
        for i, v in enumerate(self.v):
            k = tuple(round(c, 5) for c in v)
            if k in seen:
                parent[find(i)] = find(seen[k])
            else:
                seen[k] = i
        for f in self.f:
            for i in f[1:]:
                parent[find(i)] = find(f[0])
        groups = {}
        for k, f in enumerate(self.f):
            groups.setdefault(find(f[0]), []).append(k)
        return [self.subset(sel) for sel in sorted(groups.values(), key=lambda s: (-len(s), s[0]))]

    def subset(self, sel):
        used = sorted({i for k in sel for i in self.f[k]}); idx = {o: n for n, o in enumerate(used)}
        return External([self.v[i] for i in used], [[idx[i] for i in self.f[k]] for k in sel], [self.uv[k] for k in sel], [self.m[k] for k in sel])

    @staticmethod
    def join(parts):
        v, f, uv, m = [], [], [], []
        for p in parts:
            b = len(v)
            v += p.v; f += [[i + b for i in x] for x in p.f]; uv += p.uv; m += p.m
        return External(v, f, uv, m)


_loaded = {}


def load(rel):
    """All mesh objects of a source file by name, in world space."""
    if rel in _loaded:
        return _loaded[rel]
    before = set(bpy.data.objects)
    path = os.path.join(EXTRACTED, rel)
    if rel.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
    bpy.context.view_layer.update()
    out = {}
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type != "MESH":
            continue
        me, m = o.data, o.matrix_world
        names = [x.name if x else "-" for x in me.materials] or ["-"]
        uv = me.uv_layers[0].data if me.uv_layers else None
        flip = m.determinant() < 0
        f = [list(p.vertices) for p in me.polygons]
        u = [[tuple(uv[i].uv) if uv else (0, 0) for i in p.loop_indices] for p in me.polygons]
        if flip:
            f = [x[::-1] for x in f]; u = [x[::-1] for x in u]
        out[o.name] = External([m @ v.co for v in me.vertices], f, u, [names[p.material_index] if p.material_index < len(names) else "-" for p in me.polygons])
    for o in new:
        bpy.data.objects.remove(o)
    _loaded[rel] = out
    return out


def mean_colour(part, image):
    """Average sRGB colour of a source texture under a part; only used to choose which own material replaces it."""
    h, w = image.shape[:2]
    p = np.array([c for uv in part.uv for c in uv]); q = np.array([np.mean(uv, axis=0) for uv in part.uv])
    p = np.vstack([p, q])
    x = (np.mod(p[:, 0], 1) * (w - 1)).astype(int); y = (np.mod(p[:, 1], 1) * (h - 1)).astype(int)
    return np.median(image[y, x, :3], axis=0)


def image_pixels(rel):
    img = bpy.data.images.load(os.path.join(EXTRACTED, rel))
    a = np.empty(img.size[0] * img.size[1] * img.channels, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], img.channels)
