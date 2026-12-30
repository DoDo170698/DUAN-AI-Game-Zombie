"""Shared parts of the survivors' gear: the body as a surface to lay things on, straps, tubes, bags from downloads, UVs, bakes.

Everything works in Blender's axes with the person in the bind pose: facing -Y, Z up, their left hand on +X.
A piece is a high mesh (what is baked) and a low mesh (what ships). Both carry two integer/float layers:
  "mid"  material number of survivor_paint.py, one per face
  "st"   second UV layer: metres across and along the piece, for woven patterns
"""
import json
import math
import os
import re
import shutil
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from survivor_pose import originals  # noqa: E402

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SURVIVORS = originals()
DOWNLOADS = os.path.join(ROOT, ".tmp", "asset-staging", "downloads")
WORK = os.path.join(ROOT, ".tmp", "asset-work", "gear")

# Material numbers, shared with tools/art/survivor_paint.py.
MID = {n: i + 1 for i, n in enumerate((
    "canvas", "leather", "nylon", "webbing", "metal", "rubber", "rope", "plastic", "blanket", "reflective", "vest", "patch",
    "sack", "cotton", "mat", "thermos", "tool", "glass", "steel", "strap"))}


def activate(ob):
    bpy.context.view_layer.update()
    for o in bpy.context.view_layer.objects:
        if o:
            o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def rot(axis, degrees):
    return Matrix.Rotation(math.radians(degrees), 4, axis)


def coords(me):
    a = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def set_coords(me, co):
    me.vertices.foreach_set("co", np.asarray(co, np.float32).ravel())
    me.update()


def triangles(me):
    me.calc_loop_triangles()
    a = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", a)
    return a.reshape(-1, 3)


def vertex_normals(me):
    a = np.empty(len(me.vertices) * 3)
    me.vertex_normals.foreach_get("vector", a)
    return a.reshape(-1, 3)


def islands_of(n, faces):
    """Connected parts: island number per vertex."""
    parent = np.arange(n)
    f = np.asarray(faces)
    from_, to = np.concatenate([f[:, 0], f[:, 1]]), np.concatenate([f[:, 1], f[:, 2]])
    while True:                                 # label spreading with pointer jumping, all in numpy
        a, b = parent[from_], parent[to]
        m = np.minimum(a, b)
        new = parent.copy()
        np.minimum.at(new, a, m)
        np.minimum.at(new, b, m)
        new = new[new]
        if (new == parent).all():
            return parent
        parent = new


# ---------------------------------------------------------------- body

class Body:
    """The survivor's LODs as the game has them, in Blender's axes, with weights and a surface to lay gear on."""

    def __init__(self, name, folder=SURVIVORS, path=None):
        """path: any other Rocketbox body, for instance a zombie."""
        self.name = name
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path or os.path.join(folder, f"Survivor_{name}", f"MS_Survivor_{name}.fbx"), use_anim=False)
        new = [o for o in bpy.data.objects if o not in before]
        self.armature = next(o for o in new if o.type == "ARMATURE")
        self.lods = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name)
        self.bones = [b.name for b in self.armature.data.bones]
        self.turn = self.lods[0].matrix_world.copy()          # file axes -> Blender's
        self.heads = {b.name: np.array(self.armature.matrix_world @ b.head_local) for b in self.armature.data.bones}
        o = self.lods[0]
        me = o.data.copy()
        me.transform(self.turn)
        self.me = me
        self.co, self.tri = coords(me), triangles(me)
        self.no = vertex_normals(me)
        names = [g.name for g in o.vertex_groups]
        order = {n: i for i, n in enumerate(self.bones)}
        self.w = np.zeros((len(self.co), len(self.bones)))
        for v in me.vertices:
            for g in v.groups:
                if names[g.group] in order:
                    self.w[v.index, order[names[g.group]]] = g.weight
        self.w /= np.maximum(self.w.sum(1, keepdims=True), 1e-9)
        # Loose small parts (hair, buttons, pockets, tools) are no ground for a strap.
        isl = islands_of(len(self.co), self.tri)
        t = self.co[self.tri]
        area = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1) / 2
        size = np.zeros(len(self.co))
        np.add.at(size, isl[self.tri[:, 0]], area)
        self.island_area = size[isl]
        self.isl = isl
        self.big = size[isl[self.tri[:, 0]]] > .025
        self.uv = np.empty(len(me.loops) * 2)
        me.uv_layers[0].data.foreach_get("uv", self.uv)
        self.uv = self.uv.reshape(-1, 2)
        self.ground(self.big)

    def ground(self, faces):
        self.faces = np.flatnonzero(faces)
        self.bvh = BVHTree.FromPolygons([Vector(c) for c in self.co], [tuple(map(int, t)) for t in self.tri[self.faces]], all_triangles=True)

    def bone(self, name):
        return self.heads["Bip01 " + name]

    # ---- points on the body
    def cast(self, at, along, facing=True):
        """First hit from `at` along `along`; facing: the side of the skin looking back at the ray."""
        at, along = Vector(at), Vector(along).normalized()
        for _ in range(12):
            p, n, i, d = self.bvh.ray_cast(at, along)
            if p is None:
                return None
            if (n.dot(along) < 0) == facing:
                return np.array(p), np.array(n)
            at = p + along * 1e-4
        return None

    def front(self, x, z):
        return self.inward(x, lambda q: self.cast((q, -1, z), (0, 1, 0)))

    def back(self, x, z):
        return self.inward(x, lambda q: self.cast((q, 1, z), (0, -1, 0)))

    @staticmethod
    def inward(x, cast):
        """Slender people: move towards the middle until the ray meets the trunk."""
        for _ in range(40):
            hit = cast(x)
            if hit is not None:
                return hit[0]
            x *= .95
        raise ValueError("no body there")

    def top(self, x, y):
        """Shoulder from above, starting under the ears."""
        return self.cast((x, y, self.bone("Neck")[2] + .035), (0, 0, -1))[0]

    def side(self, s, y, z):
        """From the middle of the trunk outwards, so that the arm is not hit first."""
        for y in (y, y * .6, .03, .015, 0, -.02):       # where the trunk is flat the line has to start further in
            p = Vector((0, y, z))
            while True:
                hit, n, i, d = self.bvh.ray_cast(p, Vector((s, 0, 0)))
                if hit is None:
                    break
                if n.x * s > 0:
                    return np.array(hit)
                p = hit + Vector((s * 1e-4, 0, 0))
        raise ValueError("no body there")

    def on_arm(self, i):
        """Is face i of the ground part of an arm?"""
        k = [j for j, n in enumerate(self.bones) if any(x in n for x in ("UpperArm", "Forearm", "Hand", "Finger"))]
        return self.w[self.tri[self.faces[i]]][:, k].sum(1).mean() > .5

    def outer(self, o, d, far=.5):
        """The outermost clothes met from `o` along `d`, arms apart."""
        best, at, d = None, Vector(o), Vector(d).normalized()
        for _ in range(10):
            hit = self.bvh.ray_cast(at, d, far)
            if hit[0] is None or self.on_arm(hit[2]):
                break
            if hit[1].dot(d) > 0:
                best = np.array(hit[0])
            at = hit[0] + d * 1e-3
        return best

    def nearest(self, p):
        loc, n, i, d = self.bvh.find_nearest(Vector(p))
        loc, n = np.array(loc), np.array(n)
        return loc, n, i, float((np.asarray(p) - loc) @ n)

    def push(self, p, gap):
        """p moved out until it is `gap` in front of the clothes."""
        loc, n, i, d = self.nearest(p)
        out = np.asarray(p) - loc
        dist = np.linalg.norm(out)
        if d < 0:
            return loc + n * gap, n
        if dist < gap:
            k = out / dist if dist > 1e-6 else n
            return loc + k * gap, n
        return np.asarray(p, float), n

    def weights_at(self, p, drop=()):
        loc, n, i, d = self.nearest(p)
        t = self.tri[self.faces[i]]
        w = np.array(poly_3d_calc([Vector(self.co[v]) for v in t], Vector(loc)))
        out = np.clip(w, 0, 1) @ self.w[t]
        for k, b in enumerate(self.bones):
            if any(x in b for x in drop):
                out[k] = 0
        s = out.sum()
        return out / s if s > 1e-6 else self.only("Spine2")

    def only(self, **_):
        raise NotImplementedError

    def bones_to(self, **share):
        w = np.zeros(len(self.bones))
        for k, v in share.items():
            w[self.bones.index("Bip01 " + k.replace("_", " "))] = v
        return w / w.sum()


Body.only = lambda self, name: self.bones_to(**{name: 1})


# ---------------------------------------------------------------- meshes

def make(name, co, faces, mid, st=None, smooth=True, uv=None):
    """Mesh object from arrays. faces: triangles or quads; st and uv: one pair per face corner."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, c)) for c in co], [], [tuple(map(int, f)) for f in faces])
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    n = len(me.polygons)
    a = me.attributes.new("mid", "INT", "FACE")
    a.data.foreach_set("value", np.full(n, MID[mid] if isinstance(mid, str) else 0, np.int32) if not isinstance(mid, np.ndarray) else mid.astype(np.int32))
    for layer, data in (("UVMap", uv), ("st", st)):
        u = me.uv_layers.new(name=layer)
        if data is not None:
            u.data.foreach_set("uv", np.asarray(data, np.float32).ravel())
    me.polygons.foreach_set("use_smooth", np.full(n, smooth))
    me.update()
    return o


def join(objects, name):
    objects = [o for o in objects if o]
    activate(objects[0])
    for o in objects:
        o.select_set(True)
    if len(objects) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    return o


def copy(o, name):
    c = o.copy()
    c.data = o.data.copy()
    c.name = c.data.name = name
    bpy.context.collection.objects.link(c)
    return c


def apply(o, modifier):
    activate(o)
    bpy.ops.object.modifier_apply(modifier=modifier.name)


def grid_faces(rows, cols, close_rows=False, close_cols=False):
    """Quads of a rows x cols sheet of vertices numbered row by row."""
    r = np.arange(rows if close_rows else rows - 1)
    c = np.arange(cols if close_cols else cols - 1)
    r, c = np.meshgrid(r, c, indexing="ij")
    r, c = r.ravel(), c.ravel()
    r1, c1 = (r + 1) % rows, (c + 1) % cols
    return np.stack([r * cols + c, r * cols + c1, r1 * cols + c1, r1 * cols + c], 1)


def grid_st(rows, cols, u, v, close_rows=False, close_cols=False):
    """Corner values of the same quads; u has cols (+1 when closed) values, v has rows (+1)."""
    r = np.arange(rows if close_rows else rows - 1)
    c = np.arange(cols if close_cols else cols - 1)
    r, c = np.meshgrid(r, c, indexing="ij")
    r, c = r.ravel(), c.ravel()
    return np.stack([np.stack([u[c], v[r]], 1), np.stack([u[c + 1], v[r]], 1), np.stack([u[c + 1], v[r + 1]], 1), np.stack([u[c], v[r + 1]], 1)], 1).reshape(-1, 2)


def spline(points, n, closed=False):
    """Catmull-Rom through the points, n samples evenly spaced along it."""
    p = np.asarray(points, float)
    q = np.vstack([p[-1], p, p[0], p[1]]) if closed else np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for i in range(1, len(q) - 2):
        a, b, c, d = q[i - 1], q[i], q[i + 1], q[i + 2]
        ta = 0
        tb = ta + max(np.linalg.norm(b - a), 1e-6) ** .5
        tc = tb + max(np.linalg.norm(c - b), 1e-6) ** .5
        td = tc + max(np.linalg.norm(d - c), 1e-6) ** .5
        t = np.linspace(tb, tc, 40, endpoint=False)[:, None]
        a1, a2, a3 = (tb - t) / (tb - ta) * a + (t - ta) / (tb - ta) * b, (tc - t) / (tc - tb) * b + (t - tb) / (tc - tb) * c, (td - t) / (td - tc) * c + (t - tc) / (td - tc) * d
        b1, b2 = (tc - t) / (tc - ta) * a1 + (t - ta) / (tc - ta) * a2, (td - t) / (td - tb) * a2 + (t - tb) / (td - tb) * a3
        out.append((tc - t) / (tc - tb) * b1 + (t - tb) / (tc - tb) * b2)
    out = np.vstack(out + [q[-2][None]])
    return resample(out, n)


def resample(path, n):
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    s = np.linspace(0, d[-1], n)
    return np.stack([np.interp(s, d, path[:, k]) for k in range(3)], 1)


def blur_path(a, rounds, ends=True):
    a = a.copy()
    for _ in range(rounds):
        b = a.copy()
        b[1:-1] = (a[:-2] + 2 * a[1:-1] + a[2:]) / 4
        if not ends:
            b[0], b[-1] = (a[0] + a[1]) / 2, (a[-1] + a[-2]) / 2
        a = b
    return a


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def lay(body, points, gap, n, rounds=24, closed=False, free=()):
    """A line through the points, pulled smooth while it stays `gap` outside the clothes. Returns points and normals.

    free: ranges (0..1 along the line) that do not follow the body, for instance where it meets the bag."""
    p = spline(points, n, closed)
    t = np.linspace(0, 1, n)
    loose = np.zeros(n, bool)
    for a, b in free:
        loose |= (t >= a) & (t <= b)
    no = np.zeros((n, 3))
    for r in range(rounds + 1):
        for i in range(n):
            if loose[i]:
                no[i] = body.nearest(p[i])[1]
            else:
                p[i], no[i] = body.push(p[i], gap)
        if r < rounds:
            p = blur_path(p, 2)
    no = unit(blur_path(no, 14, ends=False))
    return p, no


def ribbon(body, name, points, width, thick, gap=.004, n=48, across=5, mid="webbing", closed=False, free=(), rounds=24, normal=None, twist=None,
           round_edge=.35, cut=.42, taper=None, stiff=False):
    """A strap that follows the clothes. Returns the object; its own UVs are metres, cut into lengths that fit an atlas.
    stiff: it bends along but hardly across, so it bridges a step (the edge of a vest) instead of sinking in beside it."""
    p, no = lay(body, points, gap, n, rounds, closed, free)
    if normal is not None:
        k = np.interp(np.linspace(0, 1, n), [a for a, _ in normal], np.arange(len(normal)))
        want = np.array([v for _, v in normal], float)
        for i in range(n):
            a, b = int(np.floor(k[i])), int(np.ceil(k[i]))
            v = want[a] * (1 - (k[i] - a)) + want[b] * (k[i] - a)
            if np.linalg.norm(v) > 0:
                no[i] = unit(no[i] * (1 - np.linalg.norm(v)) + v)
    tan = unit(np.gradient(p, axis=0))
    no = unit(no - (no * tan).sum(1, keepdims=True) * tan)
    side = np.cross(tan, no)
    half = np.full(n, width / 2) if taper is None else np.interp(np.linspace(0, 1, n), *zip(*taper)) * width / 2
    u = np.linspace(-1, 1, across)
    top = np.zeros((n, across, 3))
    t01 = np.linspace(0, 1, n)
    loose = np.zeros(n, bool)
    for a, b in free:
        loose |= (t01 >= a) & (t01 <= b)
    for i in range(n):
        for j in range(across):
            q = p[i] + side[i] * u[j] * half[i]
            top[i, j] = q if loose[i] else body.push(q, gap)[0]
    if stiff:
        s, step = np.linspace(-1, 1, 15), np.linalg.norm(np.diff(p, axis=0), axis=1).mean()
        for i in np.flatnonzero(~loose):
            h = np.zeros(len(s))
            for j, x in enumerate(s):
                for k in (-.5, 0, .5):
                    q = p[i] + side[i] * x * half[i] + tan[i] * k * step + no[i] * .03
                    hit = body.bvh.ray_cast(Vector(q), Vector(-no[i]), .06)
                    if hit[0] is not None:
                        h[j] = max(h[j], (np.array(hit[0]) - p[i]) @ no[i] + gap)
            e = h.copy()                            # the lowest line over all of it that nowhere sags
            for a in range(len(s)):
                for c in range(a + 2, len(s)):
                    e[a:c + 1] = np.maximum(e[a:c + 1], h[a] + (h[c] - h[a]) * (s[a:c + 1] - s[a]) / (s[c] - s[a]))
            top[i] = p[i] + side[i] * (u * half[i])[:, None] + no[i] * np.interp(u, s, e)[:, None]
    for _ in range(3):
        top[1:-1] = (top[:-2] + 2 * top[1:-1] + top[2:]) / 4
    under = top - no[:, None] * gap * .8
    lift = 1 - round_edge * np.abs(u) ** 3
    top = top + no[:, None] * thick * lift[None, :, None]
    # rows: under edge, top..., under edge
    rows = np.concatenate([under[:, :1], top, under[:, -1:]], 1)
    cols = across + 2
    co = rows.reshape(-1, 3)
    f = grid_faces(n, cols)[:, ::-1]
    along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    w = np.r_[-width / 2 - thick, u * width / 2, width / 2 + thick]
    st = grid_st(n, cols, w, along).reshape(-1, 4, 2)[:, ::-1]
    uv = st.copy()
    if cut:                                         # lengths that fit into the atlas side by side
        parts = max(1, int(math.ceil(along[-1] / cut)))
        row = np.repeat(np.arange(n - 1), cols - 1)
        part = np.minimum((row * parts) // (n - 1), parts - 1)
        uv[..., 0] += (part * (width + 2 * thick) * 1.5)[:, None]
        starts = np.array([along[(k * (n - 1) + parts - 1) // parts] for k in range(parts)])
        uv[..., 1] -= starts[part][:, None]
    o = make(name, co, f, mid, st.reshape(-1, 2), uv=uv.reshape(-1, 2))
    outward(o)
    return o


def outward(o):
    """Turn the faces of an open strip or closed shell to the outside (by its own consistent winding and the first normal)."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(o.data)
    bm.free()


def check_facing(o, direction_of):
    """Flip the whole mesh when most of its faces look the wrong way. direction_of(centre) -> wanted normal."""
    s = 0
    for p in o.data.polygons:
        s += p.area * float(np.array(p.normal) @ direction_of(np.array(p.center)))
    if s < 0:
        o.data.flip_normals()
    return o


def tube(name, path, radius, sides=8, mid="rubber", closed=False, caps=True, flat=1.0, up=None, radii=None):
    """Round (or flattened) hose along a path."""
    p = np.asarray(path, float)
    n = len(p)
    tan = unit(np.roll(p, -1, 0) - np.roll(p, 1, 0)) if closed else unit(np.gradient(p, axis=0))
    a = np.zeros((n, 3))
    if up is not None:
        up = np.broadcast_to(np.asarray(up, float), (n, 3))
        a = unit(up - (up * tan).sum(1, keepdims=True) * tan)
    else:
        v = np.array([0, 0, 1.]) if abs(tan[0][2]) < .9 else np.array([1., 0, 0])
        for i in range(n):
            v = v - (v @ tan[i]) * tan[i]
            v /= np.linalg.norm(v)
            a[i] = v
        if closed:                                 # spread the remaining twist
            e = a[-1] - (a[-1] @ tan[0]) * tan[0]
            ang = math.atan2(np.cross(a[0], e) @ tan[0], a[0] @ e)
            for i in range(n):
                k = -ang * i / n
                a[i] = a[i] * math.cos(k) + np.cross(tan[i], a[i]) * math.sin(k)
    b = np.cross(tan, a)
    r = np.full(n, radius) if radii is None else np.asarray(radii)
    ang = np.arange(sides) / sides * 2 * math.pi
    co = (p[:, None] + a[:, None] * (np.cos(ang)[None, :, None] * r[:, None, None] * flat) + b[:, None] * (np.sin(ang)[None, :, None] * r[:, None, None])).reshape(-1, 3)
    f = [tuple(q) for q in grid_faces(n, sides, closed, True)]
    seg = np.linalg.norm(np.diff(np.vstack([p, p[:1]]) if closed else p, axis=0), axis=1)
    along = np.r_[0, np.cumsum(seg)]
    around = np.arange(sides + 1) / sides * 2 * math.pi * radius
    st = grid_st(n, sides, around, along, closed, True).reshape(-1, 4, 2)
    st = [tuple(map(tuple, q)) for q in st]
    if caps and not closed:
        for ring, turn in ((range(sides), 1), (range((n - 1) * sides, n * sides), -1)):
            ring = list(ring)
            f.append(tuple(ring[::turn]))
            st.append(tuple((radius * math.cos(k), radius * math.sin(k)) for k in (ang if turn == 1 else ang[::-1])))
    me_st = np.array([x for q in st for x in q])
    o = make(name, co, f, mid, me_st, uv=me_st)
    outward(o)
    return o


# ---------------------------------------------------------------- downloads

def load_source(folder, gltf, materials, keep=None, drop=None):
    """Geometry of a downloaded glTF without its pictures; the materials get the cleaned textures of gear_sources.py.

    folder/gltf: where it lies. materials: {name in the file: (mid, texture stem or None)}. Returns one object."""
    src = os.path.join(folder, gltf)
    slug = re.sub(r"[^A-Za-z0-9_-]", "_", os.path.relpath(folder, DOWNLOADS))
    geo = os.path.join(WORK, "geo", slug)
    os.makedirs(geo, exist_ok=True)
    with open(src, encoding="utf8") as f:
        j = json.load(f)
    for k in ("images", "textures", "samplers", "extensionsUsed", "extensionsRequired"):
        j.pop(k, None)
    j["materials"] = [{"name": m.get("name", "m")} for m in j.get("materials", [])]
    for b in j["buffers"]:
        name = os.path.basename(b["uri"])
        if not os.path.exists(os.path.join(geo, name)):
            shutil.copyfile(os.path.join(os.path.dirname(src), b["uri"]), os.path.join(geo, name))
        b["uri"] = name
    with open(os.path.join(geo, "scene.gltf"), "w", encoding="utf8") as f:
        json.dump(j, f)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(geo, "scene.gltf"))
    bpy.context.view_layer.update()
    new = [o for o in bpy.data.objects if o not in before]
    mesh = []
    for o in new:
        name = o.name.split(".")[0] if o.type != "MESH" else o.name
        if o.type == "MESH" and (keep is None or re.fullmatch(keep, name)) and not (drop and re.fullmatch(drop, name)):
            me = o.data if o.data.users == 1 else o.data.copy()
            me.transform(o.matrix_world)
            o.data = me
            o.parent = None
            o.matrix_world = Matrix.Identity(4)
            mesh.append(o)
    for o in new:
        if o not in mesh:
            bpy.data.objects.remove(o)
    for o in mesh:
        me = o.data
        while len(me.uv_layers) > 1:
            me.uv_layers.remove(me.uv_layers[-1])
        me.uv_layers[0].name = "source"
        names = [m.name for m in me.materials]
        slot = np.empty(len(me.polygons), np.int32)
        me.polygons.foreach_get("material_index", slot)
        mids = np.array([MID[materials[re.sub(r"\.\d{3}$", "", n) if n not in materials else n][0]] for n in names])
        me.attributes.new("mid", "INT", "FACE").data.foreach_set("value", mids[slot].astype(np.int32))
        for i, n in enumerate(names):
            key = n if n in materials else re.sub(r"\.\d{3}$", "", n)
            me.materials[i] = source_material(materials[key][1])
    o = join(mesh, slug.replace("sketchfab_", "").replace("polyhaven_", ""))
    if o.data.has_custom_normals:
        activate(o)
    return o


def source_material(stem):
    """Bare holder of the pictures: bake() reads them from its custom properties."""
    name = "SRC_" + (os.path.basename(os.path.dirname(stem)) + "_" + os.path.basename(stem) if stem else "plain")
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m["stem"] = stem or ""
    return m


def normalise(o, spin=0.0, height=None, width=None, tilt=0.0):
    """Turn so that the side towards the body looks to -Y, scale to metres, put the middle of that side's bottom at the origin."""
    me = o.data
    me.transform(rot("X", tilt) @ rot("Z", spin))
    co = coords(me)
    lo, hi = co.min(0), co.max(0)
    k = height / (hi[2] - lo[2]) if height else width / (hi[0] - lo[0])
    set_coords(me, (co - [(lo[0] + hi[0]) / 2, lo[1], lo[2]]) * k)
    return o


def drop_islands(o, test):
    """Delete the loose parts for which test(lo, hi, triangles) is true; the box is given as parts (0..1) of the whole."""
    me = o.data
    co, tri = coords(me), triangles(me)
    # Vertices split at UV seams: weld by position first.
    _, weld = np.unique(np.round(co / max(np.ptp(co, axis=0).max(), 1e-9) * 20000).astype(np.int64), axis=0, return_inverse=True)
    weld = weld.ravel()
    isl = islands_of(int(weld.max()) + 1, weld[tri])[weld]
    lo, size = co.min(0), np.ptp(co, axis=0)
    keys, inv = np.unique(isl, return_inverse=True)
    a, b = np.full((len(keys), 3), 9.), np.full((len(keys), 3), -9.)
    rel = (co - lo) / size
    np.minimum.at(a, inv, rel)
    np.maximum.at(b, inv, rel)
    count = np.bincount(inv[tri[:, 0]], minlength=len(keys))
    bad = np.array([bool(test(a[i], b[i], int(count[i]))) for i in range(len(keys))])
    kill = bad[inv]
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(kill)], context="VERTS")
    bm.to_mesh(me)
    bm.free()
    return int(bad.sum()), len(keys)


def shorter(o, longest=.14):
    """Halve the long edges of a straight handle until none is longer than what check() lets pass."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for _ in range(5):
        far = [e for e in bm.edges if e.calc_length() > longest]
        if not far:
            break
        bmesh.ops.subdivide_edges(bm, edges=far, cuts=1)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.to_mesh(o.data)
    bm.free()
    o.data.shade_smooth()
    return o


def low_from(high, tris, voxel=None, name=None, keep=.04):
    """The shape that ships: a closed skin around the high mesh (or the mesh itself) reduced to `tris` triangles."""
    o = copy(high, name or high.name + "_low")
    me = o.data
    me.materials.clear()
    if voxel:
        m = o.modifiers.new("skin", "REMESH")
        m.mode, m.voxel_size, m.adaptivity = "VOXEL", voxel, 0
        apply(o, m)
        me = o.data
        co, tri = coords(me), triangles(me)
        isl = islands_of(len(co), tri)
        size = np.bincount(isl[tri[:, 0]], minlength=len(co))
        kill = size[isl] < keep * size.max()
        # Shells inside the bag: closed skins whose faces look inwards after the remesh.
        t = co[tri]
        vol = np.zeros(len(co))
        np.add.at(vol, isl[tri[:, 0]], np.einsum("ij,ij->i", t[:, 0], np.cross(t[:, 1], t[:, 2])) / 6)
        kill |= vol[isl] < 0
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(kill)], context="VERTS")
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        s = o.modifiers.new("smooth", "SMOOTH")
        s.factor, s.iterations = .5, 2
        apply(o, s)
    else:
        activate(o)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.remove_doubles(threshold=1e-5)
        bpy.ops.mesh.quads_convert_to_tris()
        bpy.ops.object.mode_set(mode="OBJECT")
    shrink(o, tris)
    me = o.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    for a in ("mid", "sharp_edge", "sharp_face", "custom_normal"):
        if a in me.attributes:
            me.attributes.remove(me.attributes[a])
    me.uv_layers.new(name="UVMap")
    me.uv_layers.new(name="st")
    me.attributes.new("mid", "INT", "FACE")
    me.shade_smooth()
    return o


def shrink(o, tris):
    for _ in range(8):
        now = len(triangles(o.data))
        if now <= tris:
            return now
        m = o.modifiers.new("dec", "DECIMATE")
        m.ratio, m.use_collapse_triangulate = max(0, (tris - .5) / now), True
        apply(o, m)
    return len(triangles(o.data))


# ---------------------------------------------------------------- UVs

def unwrap(o, angle=60):
    activate(o)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    o.data.uv_layers.active = o.data.uv_layers["UVMap"]
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=0, area_weight=.6, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    metres(o)


def uv_islands(me, layer="UVMap"):
    """UV island number per face."""
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers[layer].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    v = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", v)
    key = np.c_[v, np.round(uv * 1e5)].astype(np.int64)
    _, corner = np.unique(key, axis=0, return_inverse=True)
    corner = corner.ravel()
    start = np.empty(len(me.polygons), np.int32)
    total = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", start)
    me.polygons.foreach_get("loop_total", total)
    tri = np.concatenate([np.stack([corner[start], corner[start + k], corner[start + np.minimum(k + 1, total - 1)]], 1) for k in range(1, int(total.max()))])
    isl = islands_of(int(corner.max()) + 1, tri)
    return isl[corner[start]], uv, start, total


def metres(o, weight=1.0, layer="UVMap"):
    """Scale every UV island to its true size in metres (times weight)."""
    me = o.data
    isl, uv, start, total = uv_islands(me, layer)
    me.calc_loop_triangles()
    lt = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("loops", lt)
    lt = lt.reshape(-1, 3)
    poly = np.empty(len(me.loop_triangles), np.int32)
    me.loop_triangles.foreach_get("polygon_index", poly)
    v = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", v)
    co = coords(me)[v]
    t = co[lt]
    a3 = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1) / 2
    u = uv[lt]
    d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]
    a2 = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2
    n = int(isl.max()) + 1
    s3, s2 = np.bincount(isl[poly], a3, n), np.bincount(isl[poly], a2, n)
    k = np.sqrt(s3 / np.maximum(s2, 1e-12)) * weight
    loop_poly = np.repeat(np.arange(len(me.polygons)), total)
    me.uv_layers[layer].data.foreach_set("uv", (uv * k[isl[loop_poly]][:, None]).astype(np.float32).ravel())


def pack(objects, margin_px=6, size=2048):
    """One atlas for all low meshes. UVs come in as metres and leave as 0..1; returns pixels per metre."""
    activate(objects[0])
    for o in objects:
        o.select_set(True)
        o.data.uv_layers.active = o.data.uv_layers["UVMap"]
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.context.scene.tool_settings.use_uv_select_sync = True
    bpy.ops.uv.select_all(action="SELECT")
    for _ in range(2):
        bpy.ops.uv.pack_islands(udim_source="CLOSEST_UDIM", rotate=True, rotate_method="CARDINAL", scale=True, margin_method="FRACTION", margin=margin_px / size, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    a3 = a2 = 0
    for o in objects:
        me = o.data
        me.calc_loop_triangles()
        lt = np.empty(len(me.loop_triangles) * 3, np.int32)
        me.loop_triangles.foreach_get("loops", lt)
        lt = lt.reshape(-1, 3)
        uv = np.empty(len(me.loops) * 2)
        me.uv_layers["UVMap"].data.foreach_get("uv", uv)
        u = uv.reshape(-1, 2)[lt]
        d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]
        a2 += (np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2).sum()
        a3 += sum(p.area for p in me.polygons)
    return math.sqrt(a2 / a3) * size, a2


# ---------------------------------------------------------------- bakes

IMAGES = {}


def picture(path):
    if path not in IMAGES:
        i = bpy.data.images.load(path)
        i.colorspace_settings.name = "Non-Color"
        i.alpha_mode = "CHANNEL_PACKED"
        IMAGES[path] = i
    return IMAGES[path]


def wire(o, what):
    """Give every material slot of `o` an emission (or a normal-mapped surface) that shows `what`."""
    me = o.data
    if not me.materials:
        me.materials.append(source_material(None))
    for i, old in enumerate(list(me.materials)):
        stem = old.get("stem", "") if old else ""
        m = bpy.data.materials.new("bake")
        m["stem"] = stem
        m.use_nodes = True
        t = m.node_tree
        t.nodes.clear()
        out = t.nodes.new("ShaderNodeOutputMaterial")

        def tex(kind):
            p = f"{stem}_{kind}.png"
            for q in (p, p[:-3] + "jpg"):
                if stem and os.path.exists(q):
                    n = t.nodes.new("ShaderNodeTexImage")
                    n.image = picture(q)
                    n.interpolation = "Cubic"
                    u = t.nodes.new("ShaderNodeUVMap")
                    u.uv_map = "source"
                    t.links.new(u.outputs[0], n.inputs[0])
                    return n.outputs[0]
            return None
        if what in ("normal", "ao"):
            b = t.nodes.new("ShaderNodeBsdfDiffuse")
            c = tex("n") if what == "normal" else None
            if c:
                k = t.nodes.new("ShaderNodeNormalMap")
                k.uv_map = "source"
                t.links.new(c, k.inputs[1])
                t.links.new(k.outputs[0], b.inputs["Normal"])
            t.links.new(b.outputs[0], out.inputs[0])
        else:
            e = t.nodes.new("ShaderNodeEmission")
            t.links.new(e.outputs[0], out.inputs[0])
            if what == "colour":
                c = tex("bc")
                if c:
                    t.links.new(c, e.inputs[0])
                else:
                    e.inputs[0].default_value = (.5, .5, .5, 1)
            elif what == "surface":                 # rough, metal, mid / 32
                j = t.nodes.new("ShaderNodeCombineColor")
                c = tex("mr")
                if c:
                    s = t.nodes.new("ShaderNodeSeparateColor")
                    t.links.new(c, s.inputs[0])
                    t.links.new(s.outputs[1], j.inputs[0])
                    t.links.new(s.outputs[2], j.inputs[1])
                else:
                    j.inputs[0].default_value = .7
                a = t.nodes.new("ShaderNodeAttribute")
                a.attribute_name = "mid"
                d = t.nodes.new("ShaderNodeMath")
                d.operation, d.inputs[1].default_value = "DIVIDE", 32
                t.links.new(a.outputs["Fac"], d.inputs[0])
                t.links.new(d.outputs[0], j.inputs[2])
                t.links.new(j.outputs[0], e.inputs[0])
            elif what in ("position", "shape"):
                g = t.nodes.new("ShaderNodeNewGeometry")
                t.links.new(g.outputs["Position" if what == "position" else "Normal"], e.inputs[0])
            elif what == "st":
                u = t.nodes.new("ShaderNodeUVMap")
                u.uv_map = "st"
                t.links.new(u.outputs[0], e.inputs[0])
        me.materials[i] = m


def bake(low, high, what, target, clear, reach=.012, samples=1):
    """One map of one piece into the shared float picture `target`."""
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = samples
    s.cycles.use_denoising = False
    s.render.threads_mode, s.render.threads = "FIXED", 10
    own = high is None or high is low
    src = low if own else high
    wire(src, what)
    me = low.data
    if not own:
        me.materials.clear()
        me.materials.append(bpy.data.materials.new("target"))
    for m in me.materials:
        m.use_nodes = True
        n = m.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = target
        m.node_tree.nodes.active = n
    me.uv_layers.active = me.uv_layers["UVMap"]
    me.uv_layers["UVMap"].active_render = True
    activate(low)
    if not own:
        src.select_set(True)
        bpy.context.view_layer.objects.active = low
    kind = {"normal": "NORMAL", "ao": "AO"}.get(what, "EMIT")
    extra = {}
    if not own:
        extra = dict(use_selected_to_active=True, cage_extrusion=reach, max_ray_distance=reach * 2.2)
    bpy.ops.object.bake(type=kind, use_clear=clear, margin=0, target="IMAGE_TEXTURES", normal_space="TANGENT", **extra)


def pixels(image):
    a = np.empty(image.size[0] * image.size[1] * 4, np.float32)
    image.pixels.foreach_get(a)
    return a.reshape(image.size[1], image.size[0], 4)


def new_target(name, size):
    i = bpy.data.images.new(name, size, size, alpha=True, float_buffer=True)
    i.colorspace_settings.name = "Non-Color"
    i.pixels.foreach_set(np.zeros(size * size * 4, np.float32))
    return i
