"""Geometry step of hq_build.py (numpy, no Blender): reads the parts of one piece, puts it in place, drops what nobody can see and makes
its detail levels with meshoptimizer.

A piece ends as <work>/mesh/<piece>.npz: per level v, n, uv, m (material per vertex), f. Its materials are "<source>#<index>"; uv still
points into the source pictures. Axes as in the rest of tools/blender: X right, -Y front, Z up, metres.
"""
import glob
import hashlib
import json
import math
import os
import re
import subprocess

import numpy as np

import hq_check
from _gltf import Gltf

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DOWNLOADS = os.path.join(ROOT, ".tmp", "asset-staging", "downloads")
WORK = os.environ.get("GZ_HQ_WORK") or os.path.join(ROOT, ".tmp", "asset-work", "hq")
_cache, _looks = {}, {}


def source(key, geometry=True):
    """p:<id> Poly Haven, s:<slug> Sketchfab, c:<name> cards that hq_cards.py makes from one of those."""
    if not geometry and key in _looks:
        return _looks[key]
    if key not in _cache or not geometry:
        kind, name = key.split(":")
        if kind == "p":
            found = sorted(glob.glob(f"{DOWNLOADS}/polyhaven/{name}/*.gltf") + glob.glob(f"{DOWNLOADS}/polyhaven/{name}/gltf/*.gltf"))[-1:]
        elif kind == "s":
            found = glob.glob(f"{DOWNLOADS}/sketchfab/{name}/gltf/scene.gltf") + glob.glob(f"{ROOT}/SourceArt/sketchfab/{name}/*.gltf")
        else:
            import hq_cards
            found = [hq_cards.make(name)]
        if not found:
            raise FileNotFoundError(key)
        if not geometry:
            _looks[key] = Gltf(found[0], os.path.join(WORK, "glb"), geometry=False)
            return _looks[key]
        while len(_cache) > 2:
            _cache.pop(next(iter(_cache)))
        _cache[key] = Gltf(found[0], os.path.join(WORK, "glb"))
    return _cache[key]


class Mesh:
    def __init__(self, v, n, uv, m, f):
        self.v, self.n, self.uv, self.m, self.f = v, n, uv, m, f

    def copy(self): return Mesh(self.v.copy(), self.n.copy(), self.uv.copy(), self.m.copy(), self.f.copy())

    def keep(self, faces):
        """Only these faces, without unused vertices."""
        f = self.f[faces]
        used, back = np.unique(f, return_inverse=True)
        part = Mesh(self.v[used], self.n[used], self.uv[used], self.m[used], back.reshape(-1, 3))
        part.src = used                                    # vertices of the larger mesh
        return part

    def cross(self):
        a, b, c = (self.v[self.f[:, i]] for i in range(3))
        return np.cross(b - a, c - a)

    def area(self): return np.linalg.norm(self.cross(), axis=1) / 2


def join(meshes):
    at, f = 0, []
    for x in meshes:
        f.append(x.f + at); at += len(x.v)
    return Mesh(*(np.concatenate([getattr(x, k) for x in meshes]) for k in ("v", "n", "uv", "m")), np.concatenate(f))


def material(key):
    src, index = key.rsplit("#", 1)
    if src.startswith("flat:"):
        c, rough, metal = src[5:].split(":")
        linear = [(int(c[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5)]
        return dict(name="flat", base=None, colour=[*linear, 1], mr=None, metal=float(metal), rough=float(rough), normal=None, normalScale=1.0, occlusion=None, emissive=None, emissiveColour=[0, 0, 0], alpha="OPAQUE", cutoff=0.5)
    return source(src, False).material(int(index.split("~")[0]))


def turn(degrees):
    x, y, z = (math.radians(a) for a in (degrees if isinstance(degrees, (tuple, list)) else (0, 0, degrees)))
    X = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
    Y = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    Z = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
    return Z @ Y @ X


def normals(v, f):
    g = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    out = np.zeros_like(v)
    for i in range(3):
        np.add.at(out, f[:, i], g)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)


def shape(kind, *a):
    """Plain solids for frames, stands and soil: ("box", x0, y0, z0, x1, y1, z1), ("rod", x0, y0, z0, x1, y1, z1, thickness) or ("disc", x, y, z,
    radius[, sides]). Vertices and triangles."""
    if kind == "rod":
        p, q, r = np.array(a[:3], float), np.array(a[3:6], float), a[6] / 2
        d = (q - p) / np.linalg.norm(q - p)
        e = np.cross(d, [0, 1, 0] if abs(d[1]) < 0.9 else [1, 0, 0]); e /= np.linalg.norm(e)
        g = np.cross(d, e)
        v = np.array([c + e * i * r + g * j * r for c in (p, q) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        f = [t for k in range(4) for t in ((k, (k + 1) % 4, k + 4), ((k + 1) % 4, (k + 1) % 4 + 4, k + 4))] + [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7)]
        f = np.array(f)
        c = np.cross(v[f[0, 1]] - v[f[0, 0]], v[f[0, 2]] - v[f[0, 0]])
        return v, f if np.dot(c, v[f[0]].mean(0) - (p + q) / 2) > 0 else f[:, ::-1]
    if kind == "box":
        lo, hi = np.array(a[:3], float), np.array(a[3:6], float)
        v, f = [], []
        for axis in range(3):
            for side in (0, 1):
                u, w = (axis + 1) % 3, (axis + 2) % 3
                q = np.zeros((4, 3))
                q[:, axis] = (lo, hi)[side][axis]
                q[:, u], q[:, w] = np.array([lo[u], hi[u], hi[u], lo[u]]), np.array([lo[w], lo[w], hi[w], hi[w]])
                k = len(v) * 4
                f += [[k, k + 1, k + 2], [k, k + 2, k + 3]] if side else [[k, k + 2, k + 1], [k, k + 3, k + 2]]
                v.append(q)
        return np.concatenate(v), np.array(f)
    x, y, z, r = a[:4]
    n = a[4] if len(a) > 4 else 14
    t = np.arange(n) / n * 2 * math.pi
    return np.concatenate([[[x, y, z]], np.stack([x + r * np.cos(t), y + r * np.sin(t), np.full(n, z)], 1)]), np.array([[0, 1 + i, 1 + (i + 1) % n] for i in range(n)])


def gather(sources):
    """sources: dicts with src, take, skip (regular expressions on "node path|material"), move, rot, scale, paint (material index: ("#colour",
    roughness, metal)), look (the pictures hq_paint has under "<material>~<look>"); or shapes with flat or skin (a material of a source, repeated
    every `tile` metres, or `patch`: strips of its picture, left, top, right, bottom, one for each board); without: boxes whose loose bits are left out. Returns the mesh and its materials."""
    import hq_paint
    names, out = [], []
    for s in sources:
        if "shapes" in s:
            key = s["skin"] if "skin" in s else "flat:%s:%g:%g#0" % s["flat"]
            if key not in names:
                names.append(key)
            for k, one in enumerate(s["shapes"]):
                v, f = shape(*one)
                a = v[f]
                g = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]); g /= np.linalg.norm(g, axis=1, keepdims=True)
                a = a.reshape(-1, 3)
                axis = np.repeat(np.abs(g).argmax(1), 3)                       # skin: a picture of `tile` metres laid on from the side the face looks to
                uv = np.where((axis == 0)[:, None], a[:, [1, 2]], np.where((axis == 1)[:, None], a[:, [0, 2]], a[:, [0, 1]])) / s.get("tile", 1) + 0.5 if "skin" in s else np.full((len(a), 2), 0.5)
                if "patch" in s:                                             # planks: the grain of a strip of the picture runs along the board
                    r, lo, size = s["patch"][k % len(s["patch"])], v.min(0), np.ptp(v, 0)
                    long = int(size.argmax()); side = np.where(axis == long, (long + 1) % 3, 3 - long - axis)
                    t = (a - lo) / size; wide = np.sort(size)[1]
                    uv = np.stack([r[0] + (r[2] - r[0]) * t[np.arange(len(a)), side] * np.minimum(size[side] / wide, 1), 1 - r[1] - (r[3] - r[1]) * t[:, long]], 1)
                out.append(Mesh(a, np.repeat(g, 3, 0), uv, np.full(len(a), names.index(key)), np.arange(len(a)).reshape(-1, 3)))
            continue
        g = source(s["src"])
        R, k, at = turn(s.get("rot", 0)), s.get("scale", 1.0), np.array(s.get("move", (0, 0, 0)), float)
        for p in g.parts:
            label = p.path + "|" + (g.material(p.material)["name"] if p.material >= 0 else "-")
            if s.get("take") and not re.search(s["take"], label) or s.get("skip") and re.search(s["skip"], label) or not len(p.f):
                continue
            key, uv = f"{s['src']}#{p.material}", p.uv.copy()
            if p.material in s.get("paint", {}):
                key, uv = "flat:%s:%g:%g#0" % s["paint"][p.material], np.full_like(uv, 0.5)
            elif "look" in s and hq_paint.steps(f"{key}~{s['look']}"):
                key += "~" + s["look"]
            if key not in names:
                names.append(key)
            n = p.n if p.n is not None else normals(p.v, p.f)
            out.append(Mesh(p.v @ R.T * k + at, n @ R.T, uv, np.full(len(p.v), names.index(key)), p.f))
    if not out:
        raise ValueError("nothing taken from " + ", ".join(s["src"] for s in sources))
    x = weld(join(out))
    for s in sources:                                                       # loose bits of that source that lie whole in a box: links of a chain, screws
        for box in s.get("without", ()):
            part = islands(x)
            inside = np.ones(part.max() + 1, bool)
            own = np.array([n.startswith(s["src"] + "#") for n in names])[x.m]
            np.logical_and.at(inside, part, own & np.all((x.v >= box[:3]) & (x.v <= box[3:]), axis=1))
            x = x.keep(~inside[part[x.f[:, 0]]])
    return x, names


def weld(x):
    """One vertex for each place, normal, uv and material; drops triangles without area."""
    ext = max(np.ptp(x.v, 0).max(), 1e-9)
    key = np.concatenate([np.round(x.v / ext * 2e5), np.round(x.n * 200), np.round(x.uv * 32768), x.m[:, None]], 1).astype(np.int64)
    key = key @ np.array([1, 1000003, 998244353, 1000000007, 1000000009, 1000000021, 1000000033, 1000000087, 1000000093])[:key.shape[1]]
    _, first, back = np.unique(key, return_index=True, return_inverse=True)
    f = back.reshape(-1)[x.f]
    v = np.round(x.v[first] / ext * 2e5) * ext / 2e5
    g = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    good = np.linalg.norm(g, axis=1) > (ext * 1e-7) ** 2
    return Mesh(v, x.n[first], x.uv[first], x.m[first], f).keep(good)


def islands(x):
    """Number of the loose bit that every vertex belongs to."""
    p = places(x)
    top = np.arange(p.max() + 1)
    edges = np.concatenate([p[x.f[:, [0, 1]]], p[x.f[:, [1, 2]]]])
    while True:
        low = np.minimum(top[edges[:, 0]], top[edges[:, 1]])
        new = top.copy()
        np.minimum.at(new, edges[:, 0], low); np.minimum.at(new, edges[:, 1], low)
        new = new[new]
        if (new == top).all():
            return np.unique(top[p], return_inverse=True)[1].reshape(-1)
        top = new


def places(x):
    """Index of the place of every vertex: the same for vertices that differ only in normal or uv."""
    _, back = np.unique(np.round(x.v / max(np.ptp(x.v, 0).max(), 1e-9) * 2e5).astype(np.int64), axis=0, return_inverse=True)
    return back.reshape(-1)


def groups(labels, f):
    """Connected parts. labels: vertex -> node of the graph. Returns the part of every face."""
    parent = np.arange(labels.max() + 1)
    e = labels[f]
    a, b = np.concatenate([e[:, 0], e[:, 1]]), np.concatenate([e[:, 1], e[:, 2]])
    while True:                                            # label propagation with pointer jumping
        lo = np.minimum(parent[a], parent[b])
        before = parent.copy()
        np.minimum.at(parent, a, lo); np.minimum.at(parent, b, lo)
        np.minimum.at(parent, before, parent)
        parent = parent[parent]
        if np.array_equal(before, parent):
            break
    _, out = np.unique(parent[e[:, 0]], return_inverse=True)
    return out.reshape(-1)


def tidy_uv(x):
    """Moves every uv island by whole numbers into 0..1, so repeated use of a picture is one block in the atlas."""
    key = np.concatenate([places(x)[:, None], np.round(x.uv * 16384), x.m[:, None]], 1).astype(np.int64)
    _, lab = np.unique(key, axis=0, return_inverse=True)
    part = groups(lab.reshape(-1), x.f)
    lo, hi = np.full((part.max() + 1, 2), 1e9), np.full((part.max() + 1, 2), -1e9)
    for i in range(3):
        np.minimum.at(lo, part, x.uv[x.f[:, i]]); np.maximum.at(hi, part, x.uv[x.f[:, i]])
    shift = np.floor((lo + hi) / 2)
    of = np.zeros((len(x.v), 2))
    for i in range(3):
        of[x.f[:, i]] = shift[part]
    x.uv = x.uv - of
    return x


def split_tiles(x, limit=1.0):
    """For pictures that repeat along a surface: every triangle goes back into 0..1 by itself."""
    uv = x.uv[x.f]
    if uv.min() > -0.02 and uv.max() < 1.02:
        return x
    lo, hi = uv.min(1), uv.max(1)
    bad = ((lo < -0.02) | (hi > 1.02)).any(1)
    base = np.floor(lo + 1e-4)
    span = np.maximum(hi - lo, 1e-9)
    f, v, n, m, u = x.f.copy(), [x.v], [x.n], [x.m], [x.uv]
    k = np.nonzero(bad)[0]
    part = uv[k] - base[k][:, None]
    big = span[k] > limit
    scale = np.where(big, limit / span[k], 1.0)[:, None]
    part = (part - part.min(1, keepdims=True)) * scale + np.where(big[:, None], 0, part.min(1, keepdims=True))
    at = x.f[k].reshape(-1)
    f[k] = np.arange(len(at)).reshape(-1, 3) + len(x.v)
    out = Mesh(np.concatenate([x.v, x.v[at]]), np.concatenate([x.n, x.n[at]]), np.concatenate([x.uv, part.reshape(-1, 2)]), np.concatenate([x.m, x.m[at]]), f)
    return weld(out)


# --- what can be seen

def directions(count, low=-1.0, high=1.0):
    i = np.arange(count) + 0.5
    z = high - (high - low) * i / count
    a = math.pi * (1 + 5 ** 0.5) * i
    r = np.sqrt(np.maximum(1 - z * z, 0))
    return np.stack([r * np.cos(a), r * np.sin(a), z], 1)


def seen(x, dirs, size=300, seed=3):
    """Per face: samples that are the nearest surface for a viewer far away, front and back, and all samples that turn their back."""
    v, f = x.v - (x.v.min(0) + x.v.max(0)) / 2, x.f
    ext = np.linalg.norm(np.ptp(v, 0)) * 1.02
    rng = np.random.default_rng(seed)
    front, back, away = np.zeros(len(f)), np.zeros(len(f)), np.zeros(len(f))
    for d in dirs:
        up = np.array([0, 0, 1.0]) if abs(d[2]) < 0.9 else np.array([0, 1.0, 0])
        r = np.cross(up, d); r /= np.linalg.norm(r)
        u = np.cross(d, r)
        q = np.stack([v @ r, v @ u, v @ d], 1) / ext * size
        a, b, c = q[f[:, 0]], q[f[:, 1]], q[f[:, 2]]
        area = ((b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])) / 2
        n = (np.abs(area) * 1.6 + 1 + rng.random(len(f))).astype(np.int64)
        t = np.repeat(np.arange(len(f)), n)
        s, r2 = np.sqrt(rng.random(len(t))), rng.random(len(t))
        p = a[t] * (1 - s)[:, None] + b[t] * (s * (1 - r2))[:, None] + c[t] * (s * r2)[:, None]
        cell = (p[:, 1] + size / 2).astype(np.int64) * size + (p[:, 0] + size / 2).astype(np.int64)
        near, solid = np.full(size * size, -1e9), np.full(size * size, -1e9)
        facing = area[t] > 0
        o = np.argsort(p[:, 2])
        near[cell[o]] = p[o, 2]
        o = o[facing[o]]
        solid[cell[o]] = p[o, 2]
        gap = near[cell] - p[:, 2]
        front += np.bincount(t[(gap < 0.9) & facing], minlength=len(f))
        back += np.bincount(t[(gap < 1e-6) & ~facing & (p[:, 2] > solid[cell] + 1.5)], minlength=len(f))
        away += np.bincount(t[~facing], minlength=len(f))
    return front, back, away


def visible(x, on, look=26, two=False):
    """Drops faces no player can see; faces of open shells, which are also seen from behind, get a second side. two: the material has both."""
    low, high = {"ground": (0.02, 0.98), "table": (0.02, 0.98), "wall": (-0.75, 0.75), "hang": (-0.98, 0.45), "free": (-0.99, 0.99), "climb": (-0.75, 0.75)}[on]
    dirs = directions(look, low, high)
    if on in ("wall", "climb"):
        dirs = dirs[dirs[:, 1] < -0.05]
    elif on in ("ground", "table"):
        dirs = np.concatenate([dirs, directions(8, 0.0, 0.05)])
    front, back, away = seen(x, dirs)
    flip = (back > 0.16 * away) & (back > 10)
    keep = (front > 0) | (two & flip)
    if not keep.any():
        return x
    part = x.keep(keep)
    if two or not flip.any():
        return part
    other = x.keep(flip)
    other.f = other.f[:, ::-1].copy(); other.n = -other.n
    return join([part, other])


# --- fewer triangles

def swell(x, by):
    """The mesh with its skin pushed outwards, the same for vertices that share a place."""
    pl = places(x)
    g = x.cross(); n = np.zeros((pl.max() + 1, 3))
    for i in range(3):
        np.add.at(n, pl[x.f[:, i]], g)
    return x.v + (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12))[pl] * by


def simplify(x, steps, normal=0.35, name="job", thick=0.0):
    """One mesh for each step. A step: goal (triangles), error (how far the skin may move, as part of the size of the piece), free (seams of the
    pictures may be joined, for far levels), prune (small loose bits may go), faces (only these) and guard (open edges stay seams: without it the end
    of a plank that is open on the hidden side slides along the plank for nothing). thick: the reducer sees the piece with a skin that is thicker by
    this part of its size, so posts and cords cost more to collapse than bumps on a wall."""
    folder = os.path.join(WORK, "job"); os.makedirs(folder, exist_ok=True)
    ext = max(np.ptp(x.v, 0).max(), 1e-9)
    a3 = x.area()
    uv = x.uv[x.f]
    e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    a2 = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) / 2
    per = np.ones(x.m.max() + 1)                              # metres for one uv unit, per material
    of = x.m[x.f[:, 0]]
    for k in range(len(per)):
        q = of == k
        if q.any() and a2[q].sum() > 1e-9:
            per[k] = min(math.sqrt(a3[q].sum() / a2[q].sum()), ext * 40)
    att = np.concatenate([x.n, x.uv * per[x.m][:, None] / ext], 1).astype(np.float32)
    pl = places(x)
    key = np.concatenate([pl[:, None], np.round(x.uv * 16384), x.m[:, None]], 1).astype(np.int64)
    u = np.unique(key, axis=0)
    seam = np.bincount(u[:, 0], minlength=pl.max() + 1) > 1
    e = np.sort(pl[x.f[:, [0, 1, 1, 2, 2, 0]]].reshape(-1, 2), 1)
    e, n = np.unique(e, axis=0, return_counts=True)
    edge = np.zeros(pl.max() + 1, bool); edge[e[n == 1]] = True
    locks = np.stack([np.where(q[pl], 2, 0).astype(np.uint8) for q in (np.zeros_like(seam), seam, edge, seam | edge)])
    index, jobs, at = [], [], 0
    for q in steps:
        f = x.f if q.get("faces") is None else x.f[q["faces"]]
        if q.get("faces") is not None or not index or index[-1] is not x.f:
            index.append(f); start = at; at += len(f)
        jobs.append({"from": start, "count": len(f), "target": int(q["goal"]), "error": q.get("error", 1.0), "lock": (not q.get("free")) + 2 * bool(q.get("guard")),
                     "flags": ["Permissive"] + (["Prune"] if q.get("prune", True) else [])})
    job = os.path.join(folder, name)
    with open(job + ".bin", "wb") as h:
        for a in ((swell(x, thick * ext) if thick else x.v).astype(np.float32), att, np.concatenate(index).astype(np.uint32), locks):
            h.write(a.tobytes())
    json.dump(dict(lib=os.path.join(ROOT, ".tools", "meshopt"), bin=job + ".bin", out=job + ".out", verts=len(x.v), tris=at, locks=len(locks), stride=5, weights=[normal] * 3 + [0.7, 0.7], steps=jobs), open(job + ".json", "w"))
    r = subprocess.run(["node", os.path.join(os.path.dirname(os.path.abspath(__file__)), "hq_simplify.mjs"), job + ".json"], capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stderr[-800:])
    raw, out, at = np.fromfile(job + ".out", np.uint32).astype(np.int64), [], 0
    for one in json.loads(r.stdout):
        f = raw[at:at + one["tris"] * 3].reshape(-1, 3); at += one["tris"] * 3
        y = Mesh(x.v, x.n, x.uv, x.m, f); y.src = np.arange(len(x.v))
        out.append(y.keep(np.ones(len(f), bool)) if len(f) else y)
    for e in (".bin", ".out", ".json"):
        os.remove(job + e)
    return out


def reduce(x, goal, limit, name, thick=0.0, guard=False, normal=0.35, prune=True, free=True):
    """Careful first, then with fewer rules, until the goal is near. limit: error at which small loose parts may go. free: seams may be joined early;
    near the eye that tears the picture, so only when nothing else gets below twice the goal."""
    if len(x.f) <= goal:
        x = x.copy(); x.src = np.arange(len(x.v))
        return x
    how = [dict(error=limit), dict(error=limit, free=True), dict(error=limit * 3, free=True), dict(error=1.0, free=True, prune=False)]
    if not free:
        how.insert(1, dict(error=1.0, prune=False))
    best = None
    for y in simplify(x, [dict(goal=goal, guard=guard, **{"prune": prune, **h}) for h in how], normal=normal, name=name, thick=thick):
        if len(y.f) and (best is None or len(y.f) < len(best.f)):
            best = y
        if best is not None and (len(best.f) <= goal * 1.12 or not free and len(best.f) <= goal * 2):
            break
    return best


def rod(x):
    """A straight bar as four plain sides, or None when the bit is something else. Its picture runs along the bar."""
    a = x.v[x.f].reshape(-1, 3); area = np.repeat(x.area(), 3)
    c = (a * area[:, None]).sum(0) / area.sum()
    _, axes = np.linalg.eigh(((a - c) * area[:, None]).T @ (a - c))
    d, e, g = axes[:, 2], axes[:, 1], np.cross(axes[:, 2], axes[:, 1])
    q = np.stack([(x.v - c) @ d, (x.v - c) @ e, (x.v - c) @ g], 1)
    lo, hi = q.min(0), q.max(0); half, mid = (hi - lo) / 2, (hi + lo) / 2
    if max(half[1:]) > 0.16 * half[0] or not 0.45 < area.sum() / 3 / (8 * half[0] * (half[1] + half[2])) < 1.7:
        return None
    lab = np.unique(np.concatenate([places(x)[:, None], np.round(x.uv * 16384), x.m[:, None]], 1).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1)
    chart = groups(lab, x.f)
    best = np.bincount(chart, x.area()).argmax()
    own = np.unique(x.f[chart == best])
    ends = [own[q[own, 0].argmin()], own[q[own, 0].argmax()]]
    v, n, uv = [], [], []
    for k, t in enumerate((lo[0], hi[0])):
        for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            v.append(c + d * t + e * (mid[1] + 0.9 * i * half[1]) + g * (mid[2] + 0.9 * j * half[2]))
            n.append((e * i + g * j) / 2 ** 0.5); uv.append(x.uv[ends[k]])
    f = np.array([t for k in range(4) for t in ((k, (k + 1) % 4, k + 4), ((k + 1) % 4, (k + 1) % 4 + 4, k + 4))])
    v, n = np.array(v), np.array(n)
    if np.cross(v[f[0, 1]] - v[f[0, 0]], v[f[0, 2]] - v[f[0, 0]]) @ n[f[0]].sum(0) < 0:
        f = f[:, ::-1]
    return Mesh(v, n, np.array(uv), np.full(8, x.m[own[0]]), f)


def mend(full, y, worth, most, number, name):
    """Loose bits of the full mesh (a post, a wheel, a lamp) that y lost or squeezed flat come back, each reduced by itself: the ones that miss the most
    of the outline first, as long as there are triangles left. worth: cells of the outline that every bit lost."""
    x, part = full.x, full.part
    of = part[x.f[:, 0]]
    mine = np.where(y.src[y.f[:, 0]] < 0, -1, part[y.src][y.f[:, 0]])
    steps, picks = [], np.argsort(-worth)[:np.count_nonzero(worth)]
    for i in picks:
        q = of == i
        least = max(8, round(q.sum() * (0.5, 0.25, 0.08)[number]))
        steps += [dict(goal=min(g, q.sum()), free=True, prune=False, faces=q) for g in (least, 2 * least, 4 * least)]
    got = simplify(x, steps, normal=0.1, name=name, thick=0.01)
    add, drop, count = [], [], len(y.f)
    for k, i in enumerate(picks):
        lo, hi, area = full.lo[i], full.hi[i], full.size[i]
        one = x.keep(of == i); one.src = one.src
        for z in got[3 * k:3 * k + 3]:
            if len(z.f) and np.all(np.maximum(z.v.min(0) - lo, hi - z.v.max(0)) <= np.maximum(0.12 * (hi - lo), 0.008 * full.ext)) and z.area().sum() > 0.5 * area:
                break
        else:
            z = one
        if number and len(z.f) > 8:
            bar = rod(one)
            if bar is not None:
                z = bar; z.src = np.full(8, -1)
        more = len(z.f) - np.count_nonzero(mine == i)
        if count + more <= most:
            add.append(z); drop.append(i); count += more
    if not add:
        return y
    stay = ~np.isin(mine, drop)
    if stay.any():
        rest = y.keep(stay); rest.src = y.src[rest.src]
        add.insert(0, rest)
    src = np.concatenate([o.src for o in add])
    y = join(add); y.src = src
    return y


TRIES = (((1.0, 0, True, False), (1.0, 0, False, False), (1.0, 0.012, False, True), (1.4, 0.02, False, False), (1.4, 0.02, True, False), (2.0, 0.02, True, False)),
         ((1.0, 0, False, True), (1.0, 0.012, False, True), (1.0, 0.012, True, True), (1.0, 0.03, False, True), (1.4, 0.02, False, True), (1.4, 0.02, True, True), (1.7, 0.02, False, True), (2.1, 0.02, False, True), (2.8, 0.02, False, True)))


def detail(full, goal, limit, name, number, most, seams=False):
    """One detail level of a hq_check.Full. The quick way first; when a leg, a post or a lamp is gone the reducer sees a swollen skin, lost bits come
    back by themselves, and the goal grows step by step up to `most` triangles. TRIES: (times the goal, swelling, open edges stay, seams may be joined).
    seams: level 1 is treated like level 0, for large pieces that are seen from near at level 1."""
    from hq_check import badness
    x, best, worst, found = full.x, None, 1e9, []
    first = not number or seams and number == 1
    for k, (more, thick, guard, free) in enumerate(TRIES[not first]):
        y = reduce(x, min(goal * more, len(x.f)), limit, name, thick=thick, guard=guard, free=free)
        now = full.faults(y, number)
        if k and now and full.gone.any():
            z = mend(full, y, full.gone.copy(), most, number, name)
            then = full.faults(z, number)
            if badness(then) < badness(now):
                y, now = z, then
        cost = badness(now) + 0.4 * max(len(y.f) / goal - 1.2, 0) + (0.8 if free and first else 0) + (100 if len(y.f) > most else 0)
        if best is None or cost < worst * 0.9:
            best, worst, found = y, cost, now
        if not now and len(y.f) <= most or len(y.f) == len(x.f):
            break
    if found:
        print("     %s mức %d: còn %s" % (name, number, "; ".join(f[2] for f in found)), flush=True)
    return best


def relight(x, most=40, crease=50):
    """Corners whose normal looks away from their triangle by more than `most` degrees (the reducer joined a top with a side) get a new one from the
    triangles around that turn less than `crease` degrees."""
    g = x.cross(); area = np.linalg.norm(g, axis=1); face = g / np.maximum(area, 1e-15)[:, None]
    n = x.n[x.f]
    bad = np.einsum("ij,ikj->ik", face, n) < math.cos(math.radians(most))
    if not bad.any():
        return x
    at = places(x)[x.f].reshape(-1); of = np.repeat(np.arange(len(x.f)), 3)
    order = np.argsort(at, kind="stable"); start = np.searchsorted(at[order], np.arange(at.max() + 2))
    c = np.nonzero(bad.reshape(-1))[0]
    count = start[at[c] + 1] - start[at[c]]
    i = np.repeat(np.arange(len(c)), count)
    near = of[order[np.arange(len(i)) - np.repeat(np.cumsum(count) - count, count) + start[at[c]][i]]]
    q = np.einsum("ij,ij->i", face[near], face[of[c]][i]) > math.cos(math.radians(crease))
    new = np.zeros((len(c), 3))
    np.add.at(new, i[q], face[near[q]] * area[near[q]][:, None])
    n = n.reshape(-1, 3).copy(); n[c] = new / np.maximum(np.linalg.norm(new, axis=1, keepdims=True), 1e-15)
    k = x.f.reshape(-1)
    return weld(Mesh(x.v[k], n, x.uv[k], x.m[k], np.arange(len(k)).reshape(-1, 3)))


def fewer_leaves(x, share, seed, most=1.4):
    """Keeps some of the loose leaves and makes them larger, so the plant stays as full. Stems and trunks, much longer than a leaf, all stay."""
    if share >= 0.999:
        return x
    part = groups(places(x), x.f)
    count = part.max() + 1
    lo, hi = np.full((count, 3), 1e9), np.full((count, 3), -1e9)
    for i in range(3):
        np.minimum.at(lo, part, x.v[x.f[:, i]]); np.maximum.at(hi, part, x.v[x.f[:, i]])
    long = np.linalg.norm(hi - lo, axis=1)
    stem = long > 2.6 * np.median(long)
    loose = np.nonzero(~stem)[0]
    kept = stem.copy()
    kept[np.random.default_rng(seed).permutation(loose)[:max(1, round(len(loose) * share))]] = True
    y = x.keep(kept[part])
    p = part[kept[part]]
    vp = np.zeros(len(y.v), np.int64)
    for i in range(3):
        vp[y.f[:, i]] = p
    n = np.maximum(np.bincount(vp, minlength=count), 1).astype(float)
    c = np.stack([np.bincount(vp, y.v[:, i], count) / n for i in range(3)], 1)
    k = np.where(stem, 1.0, min(most, math.sqrt(1 / max(share, 1e-3))))[vp]
    y.v = c[vp] + (y.v - c[vp]) * k[:, None]
    return y


def lighter(x, rings=0.25):
    """For the far levels of a bike: every second spoke goes and round tyres and rims keep a share of their triangles, so the rest is left for the
    handlebar, the mirrors and the bodywork."""
    part = islands(x); of = part[x.f[:, 0]]; count = np.bincount(of, minlength=part.max() + 1)
    lo, hi = np.full((len(count), 3), 1e9), np.full((len(count), 3), -1e9)
    np.minimum.at(lo, part, x.v); np.maximum.at(hi, part, x.v)
    d = np.sort(hi - lo, 1); mid = (lo + hi) / 2; diag = np.linalg.norm(d, axis=1); thick = np.bincount(of, x.area(), len(count)) / np.maximum(diag, 1e-6) / math.pi
    wheel = [i for i in range(len(count)) if d[i, 1] > 0.35 and d[i, 2] < 1.08 * d[i, 1] and d[i, 0] < 0.3 * d[i, 1]]
    drop = np.zeros(len(count), bool); hub = np.unique(np.round(mid[wheel][:, 1:], 1), axis=0) if wheel else []
    for c in hub:
        flat = mid[:, 1:] - c; far = np.linalg.norm(flat, axis=1)
        q = np.nonzero((count <= 40) & (diag > 0.08) & (diag < 0.32) & (thick < 0.006) & (far > 0.05) & (far < 0.22))[0]
        if len(q) >= 16:
            drop[q[np.argsort(np.arctan2(flat[q, 1], flat[q, 0]) + 10 * (mid[q, 0] > 0))][::2]] = True
    out = [x.keep(~(drop | np.isin(np.arange(len(count)), wheel))[of])]
    for i in wheel:
        one = x.keep(of == i); out.append(simplify(one, [dict(goal=max(96, rings * len(one.f)), error=0.05, prune=False)], name="ring%d" % i)[0] if len(one.f) > 120 else one)
    print("     nhẹ bớt: %d vành và lốp, bỏ %d nan hoa, %d -> %d tam giác" % (len(wheel), drop.sum(), len(x.f), sum(len(o.f) for o in out)), flush=True)
    return join(out)


def strands(x, radius, long=0.0):
    """Which faces belong to loose bits thinner than `radius` and longer than `long` metres: twigs, wires."""
    of = islands(x)[x.f[:, 0]]; k = of.max() + 1
    lo, hi = np.full((k, 3), 1e9), np.full((k, 3), -1e9)
    for i in range(3):
        np.minimum.at(lo, of, x.v[x.f[:, i]]); np.maximum.at(hi, of, x.v[x.f[:, i]])
    size = np.maximum(np.linalg.norm(hi - lo, axis=1), 1e-6)
    return ((np.bincount(of, x.area(), k) / (2 * math.pi * size) < radius) & (size > long))[of]


def lightmap(x, margin=0.006):
    """Second uv set, per corner: charts of faces that look roughly the same way, laid flat and packed in rows without overlap."""
    g = x.cross()
    area = np.linalg.norm(g, axis=1); n = g / np.maximum(area, 1e-12)[:, None]
    pl = places(x)[x.f]
    e = np.sort(np.stack([pl, np.roll(pl, -1, 1)], 2).reshape(-1, 2), 1)
    of = {}
    for k, (a, b) in enumerate(e.tolist()):
        of.setdefault((a, b), []).append(k // 3)
    near = [[] for _ in range(len(x.f))]
    for q in of.values():
        for a in q:
            near[a] += [b for b in q if b != a]
    chart, count, out = np.full(len(x.f), -1), 0, np.zeros((len(x.f), 3, 2))
    boxes = []
    for seed in np.argsort(-area):
        if chart[seed] >= 0:
            continue
        up, todo = n[seed], [seed]
        chart[seed] = count
        while todo:
            for b in near[todo.pop()]:
                if chart[b] < 0 and n[b] @ up > 0.55:
                    chart[b] = count; todo.append(b)
        side = np.cross(up, [0, 0, 1.0] if abs(up[2]) < 0.9 else [0, 1.0, 0]); side /= max(np.linalg.norm(side), 1e-9)
        q = chart == count
        flat = np.stack([x.v[x.f[q]] @ side, x.v[x.f[q]] @ np.cross(up, side)], 2)
        flat -= flat.min((0, 1))
        if flat[:, :, 1].max() > flat[:, :, 0].max():
            flat = flat[:, :, ::-1]
        out[q] = flat; boxes.append(flat.max((0, 1))); count += 1
    boxes = np.array(boxes)
    order = np.argsort(-boxes[:, 1])

    def rows(scale):
        at, y, line, px = np.zeros((count, 2)), margin, 0.0, margin
        for c in order:
            w, h = boxes[c] * scale
            if px + w + margin > 1:
                y, px, line = y + line + margin, margin, 0.0
            if w + 2 * margin > 1 or y + h + margin > 1:
                return None
            at[c] = px, y
            px, line = px + w + margin, max(line, h)
        return at
    lo, hi = 1e-4, 1 / max(float(boxes.max()), 1e-6)
    for _ in range(18):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if rows(mid) is not None else (lo, mid)
    at = rows(lo)
    return (out * lo + at[chart][:, None]).reshape(-1, 2) if at is not None else np.zeros((len(x.f) * 3, 2))


def place(x, on, size=None, centre=None):
    """Scale to a true size and put the origin where the game expects it."""
    lo, hi = x.v.min(0), x.v.max(0)
    if size:
        axis, metres = size
        x.v = x.v * (metres / (hi - lo)[" xyz".index(axis) - 1] if axis != "d" else metres / np.linalg.norm(hi - lo))
        lo, hi = x.v.min(0), x.v.max(0)
    c = (lo + hi) / 2 if centre is None else np.array([*centre, 0.0])
    if on == "climb":                                          # on a wall, but it keeps the ground of its source: roots go a little into it
        x.v = x.v - np.array([c[0], hi[1], 0])
        return x
    x.v = x.v - np.array([c[0], hi[1] if on == "wall" else c[1], {"hang": hi[2], "wall": c[2]}.get(on, lo[2])])
    return x


def solid(name, p):
    """The piece before any reduction: (its hard parts, its leaves or None, material names)."""
    x, names = gather(p["sources"])
    if p.get("rot"):
        R = turn(p["rot"]); x.v, x.n = x.v @ R.T, x.n @ R.T
    x = place(x, p.get("on", "ground"), p.get("size"), p.get("centre"))
    if p.get("edit"):
        x = p["edit"](x, names)
    x = tidy_uv(x)
    soft = [i for i, m in enumerate(names) if p.get("leaf") and re.search(p["leaf"], m + "|" + material(m)["name"])]
    leaf = np.isin(x.m[x.f[:, 0]], soft)
    hard = x.keep(~leaf) if (~leaf).any() else None
    if hard is not None:
        if len(hard.f) > 60000:
            hard = simplify(hard, [dict(goal=45000, error=0.02)], name=name)[0]
        if not p.get("whole"):
            hard = visible(hard, p.get("on", "ground"), two=bool(p.get("leaf")))
    return hard, x.keep(leaf) if leaf.any() else None, names


def build(name, p):
    """Runs the whole step for one row of the table; returns the levels and the material names."""
    hard, leaves, names = solid(name, p)
    seed = int(hashlib.md5(name.encode()).hexdigest()[:6], 16)
    levels = [[], [], []]
    if hard is not None:
        t = min(p["tris"], len(hard.f))
        goal = [t, max(t * p.get("mid", 0.36), min(t, 60)), max(t * p.get("far", 0.12), min(t, 36))]
        full = hq_check.Full(hard); far = hq_check.Full(lighter(hard)) if p.get("wheels") else hq_check.Full(hard.keep(~strands(hard, p["stout"]))) if p.get("stout") else full
        for k, (g, limit, most) in enumerate(zip(goal, (0.03, 0.06, 0.12), (1.5, 0.62, 0.34))):
            cap = g if p.get("firm") else max(most * t, g) if k < 2 else max(min(most * t, 0.75 * len(levels[1][0].f)), g)
            y = hard if t <= 60 else detail(far if k else full, g, limit, name, k, cap, bool(p.get("seams")))
            levels[k].append(y if not k and p.get("whole") else relight(y, 40 if k else 60))
    if leaves is not None:
        for out, goal in zip(levels, p["leaves"]):           # (share of the leaves, triangles)
            y = reduce(fewer_leaves(leaves, goal[0], seed), goal[1], 0.05, name, normal=0.05, prune=False)
            if len(y.f) > goal[1] * 1.12:                       # leaves are as simple as they get: fewer and larger ones
                y = reduce(fewer_leaves(leaves, goal[0] * goal[1] / len(y.f), seed), goal[1], 0.05, name, normal=0.05, prune=False)
            out.append(y)
    return [split_tiles(join(parts)) for parts in levels], names


def save(name, levels, names, sign):
    os.makedirs(os.path.join(WORK, "mesh"), exist_ok=True)
    data = dict(names=np.array(names), sign=np.array(sign))
    for i, x in enumerate(levels):
        data.update({f"v{i}": x.v.astype(np.float32), f"n{i}": x.n.astype(np.float32), f"uv{i}": x.uv.astype(np.float32), f"m{i}": x.m.astype(np.int16), f"f{i}": x.f.astype(np.int32)})
    np.savez_compressed(os.path.join(WORK, "mesh", name + ".npz"), **data)


def load(name):
    d = np.load(os.path.join(WORK, "mesh", name + ".npz"))
    count = sum(k.startswith("v") for k in d.files)
    return [Mesh(d[f"v{i}"].astype(float), d[f"n{i}"].astype(float), d[f"uv{i}"].astype(float), d[f"m{i}"].astype(np.int64), d[f"f{i}"].astype(np.int64)) for i in range(count)], [str(n) for n in d["names"]], str(d["sign"])
