"""Gives the zombies the face of the dead, and the ordinary bodies torn clothes: LOD0 of MS_<Body>.fbx, without Blender.

    python -X utf8 -I tools/zombie_shape.py [body or Special_<Name> ...] --out <folder>

The jaw hangs open and the lips have drawn back from the teeth; cheeks, temples and the skin round the eyes have sunk in. Rags hang from the hem
of the shirt, the sleeves and the trouser legs; they show the cloth beside them, so every outfit has rags of its own. Only points of LOD0 move
and only triangles of LOD0 are added (below 20 %). Bones, weights, bind poses, names, numbers, the order of the parts and the other levels are
handed on byte for byte. Reads the clean bodies in .tmp/asset-staging/processed/zombies and the special ones as they were in 0.6.2
(.tmp/v07/zombie/goc-062, see zombie_special.py), so running it twice changes nothing twice.
"""
import importlib.util
import math
import os
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
import struct
import sys
import zlib
from pathlib import Path

import cv2
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = Path(os.environ.get("GZ_ROOT") or HERE.parent)
CLEAN = ROOT / ".tmp/asset-staging/processed/zombies"
PLAIN = Path(os.environ.get("GZ_062") or ROOT / ".tmp/v07/zombie/goc-062")
sys.dont_write_bytecode = True
FOOT = b"\xfa\xbc\xab\x09\xd0\xc8\xd4\x66\xb1\x76\xfb\x83\x1c\xf7\x26\x7e"
TAIL = b"\xf8\x5a\x8c\x6a\xde\xf5\xd9\x7e\xec\xe9\x0c\xe3\x75\x8f\x29\x0b"
TYPES = {"f": np.float32, "d": np.float64, "i": np.int32, "l": np.int64}


def load(name):
    spec = importlib.util.spec_from_file_location(name, HERE / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


zm, zt, zo = load("zombie_mesh"), load("zombie_textures"), load("zombie_outfits")


# ------------------------------------------------------------------ the file
class Fbx:
    """A binary FBX as nested lists [name, [property as raw bytes], [children], closed by an empty record]. What is not touched goes back as it came."""

    def __init__(self, path):
        raw = Path(path).read_bytes()
        self.head, version = raw[:27], struct.unpack("<I", raw[23:27])[0]
        assert version < 7500, "64 bit offsets"
        self.version = version

        def size(at):
            t = chr(raw[at])
            if t in "SR":
                return 5 + struct.unpack("<I", raw[at + 1:at + 5])[0]
            if t in "fdilbc":
                return 13 + struct.unpack("<I", raw[at + 9:at + 13])[0]
            return 1 + {"Y": 2, "C": 1, "I": 4, "F": 4, "D": 8, "L": 8}[t]

        def node(at):
            end, count, _, n = struct.unpack("<IIIB", raw[at:at + 13])
            if not end:
                return None, at + 13
            name = raw[at + 13:at + 13 + n].decode()
            at += 13 + n
            props = []
            for _ in range(count):
                k = size(at)
                props.append(raw[at:at + k])
                at += k
            kids, closed = [], False
            while at < end:
                k, at = node(at)
                if k is None:
                    closed = True
                    break
                kids.append(k)
            return [name, props, kids, closed], end

        self.nodes, at = [], 27
        while True:
            k, at = node(at)
            if k is None:
                break
            self.nodes.append(k)

    def save(self, path):
        def emit(n, at):
            name, props = n[0].encode(), b"".join(n[1])
            body = [name, props]
            at += 13 + len(name) + len(props)
            for k in n[2]:
                b = emit(k, at)
                body.append(b)
                at += len(b)
            if n[3]:
                body.append(bytes(13))
                at += 13
            return struct.pack("<IIIB", at, len(n[1]), len(props), len(name)) + b"".join(body)
        out = [self.head]
        at = len(self.head)
        for n in self.nodes:
            b = emit(n, at)
            out.append(b)
            at += len(b)
        out += [bytes(13), FOOT, bytes(4)]
        at += 33
        pad = ((at + 15) & ~15) - at or 16
        out += [bytes(pad), struct.pack("<I", self.version), bytes(120), TAIL]
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        Path(path).write_bytes(b"".join(out))


def kid(n, name):
    return next((k for k in n[2] if k[0] == name), None)


def array(n):
    p = n[1][0]
    count, packed, _ = struct.unpack("<III", p[1:13])
    return np.frombuffer(zlib.decompress(p[13:]) if packed else p[13:], TYPES[chr(p[0])], count)


def put(n, a):
    code = {np.dtype(v): k for k, v in TYPES.items()}[a.dtype]
    z = zlib.compress(a.tobytes(), 1)
    n[1][0] = code.encode() + struct.pack("<III", a.size, 1, len(z)) + z


def number(p):
    return struct.unpack("<q", p[1:9])[0]


def words(p):
    return p[5:].decode("utf-8", "replace")


class Body:
    """LOD0 of one body, in metres with Z up, and the way back into the file."""

    def __init__(self, path):
        self.file = f = Fbx(path)
        top = {n[0]: n for n in f.nodes}
        objects = {number(n[1][0]): n for n in top["Objects"][2]}
        below = {}
        for c in top["Connections"][2]:
            below.setdefault(number(c[1][2]), []).append(number(c[1][1]))
        self.geo = g = next(n for n in objects.values() if n[0] == "Geometry" and words(n[1][1]).split("\0")[0].endswith("_LOD0"))
        skin = next(i for i in below[number(g[1][0])] if objects[i][0] == "Deformer")
        self.clusters = [objects[i] for i in below[skin] if objects[i][0] == "Deformer"]
        c = self.clusters[0]
        self.world = array(kid(c, "TransformLink")).reshape(4, 4).T @ array(kid(c, "Transform")).reshape(4, 4).T
        self.bones = [words(c[1][1]).split("\0")[0] for c in self.clusters]
        self.heads = {b[6:]: zm.turn(array(kid(c, "TransformLink")).reshape(4, 4).T[:3, 3]) for b, c in zip(self.bones, self.clusters)}
        v = array(kid(g, "Vertices")).reshape(-1, 3)
        self.pos = zm.turn(v @ self.world[:3, :3].T + self.world[:3, 3])
        loop = array(kid(g, "PolygonVertexIndex"))
        assert (loop.reshape(-1, 3)[:, 2] < 0).all() and (loop.reshape(-1, 3)[:, :2] >= 0).all(), "triangles only"
        self.tri = np.where(loop < 0, ~loop, loop).reshape(-1, 3)
        u = kid(g, "LayerElementUV")
        self.uv = array(kid(u, "UV")).reshape(-1, 2)[array(kid(u, "UVIndex"))].reshape(-1, 3, 2)
        n = kid(g, "LayerElementNormal")
        a, i = array(kid(n, "Normals")).reshape(-1, 3), kid(n, "NormalsIndex")
        a = a if i is None else a[array(i)]
        assert len(a) == loop.size
        self.nor = zm.turn(a @ self.world[:3, :3].T)
        self.nor = (self.nor / np.maximum(np.linalg.norm(self.nor, axis=1, keepdims=True), 1e-12)).reshape(-1, 3, 3)
        self.w = np.zeros((len(v), len(self.bones)))
        for k, c in enumerate(self.clusters):
            if kid(c, "Indexes") is not None:
                self.w[array(kid(c, "Indexes")), k] = array(kid(c, "Weights"))
        self.first = len(v), len(self.tri)

    def store(self, path):
        g, back = self.geo, np.linalg.inv(self.world)
        home = lambda a, w: np.stack((a[..., 0], a[..., 2], -a[..., 1]), -1) @ back[:3, :3].T + w * back[:3, 3]
        old_v, old_t = self.first
        v = home(self.pos, 1.0)
        put(kid(g, "Vertices"), v.reshape(-1).astype(np.float64))
        loop = self.tri.astype(np.int32).copy()
        q = np.sort(np.stack((loop, np.roll(loop, -1, 1)), -1).reshape(-1, 2), 1)
        _, first = np.unique(q, axis=0, return_index=True)
        loop[:, 2] = ~loop[:, 2]
        put(kid(g, "PolygonVertexIndex"), loop.reshape(-1))
        if kid(g, "Edges") is not None:
            put(kid(g, "Edges"), np.sort(first).astype(np.int32))
        n = home(self.nor, 0.0).reshape(-1, 3)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        layer = kid(g, "LayerElementNormal")
        if kid(layer, "NormalsIndex") is None:
            put(kid(layer, "Normals"), n.reshape(-1).astype(np.float64))
        else:
            a, i = np.unique(n.round(7), axis=0, return_inverse=True)
            put(kid(layer, "Normals"), a.reshape(-1).astype(np.float64))
            put(kid(layer, "NormalsIndex"), i.reshape(-1).astype(np.int32))
        # The import works out tangents by itself (tangentImportMode 3); the file still has to have one for every corner.
        for name, key in (("LayerElementTangent", "Tangents"), ("LayerElementBinormal", "Binormals")):
            layer = kid(g, name)
            if layer is not None:
                a = array(kid(layer, key)).reshape(-1, 3)
                put(kid(layer, key), np.concatenate((a, np.resize(a[:1], (n.shape[0] - len(a), 3)))).reshape(-1).astype(np.float64))
                extra = kid(layer, key + "W")
                if extra is not None:
                    put(extra, np.ones(len(n), array(extra).dtype))
        layer = kid(g, "LayerElementUV")
        a, i = np.unique(self.uv.reshape(-1, 2), axis=0, return_inverse=True)
        put(kid(layer, "UV"), a.reshape(-1).astype(np.float64))
        put(kid(layer, "UVIndex"), i.reshape(-1).astype(np.int32))
        part = kid(kid(g, "LayerElementMaterial"), "Materials")
        if array(part).size > 1:
            put(part, np.resize(array(part), len(self.tri)))
        for k, c in enumerate(self.clusters):
            i = np.flatnonzero(self.w[:, k])
            if kid(c, "Indexes") is not None:
                put(kid(c, "Indexes"), i.astype(np.int32))
                put(kid(c, "Weights"), self.w[i, k].astype(np.float64))
        self.file.save(path)

    # -------------------------------------------------------------- places
    def spot(self, px, py):
        """Where a pixel of the atlas lies on the body."""
        q = np.array((px / 2048, 1 - py / 2048))
        a, b, c = self.uv[:, 0], self.uv[:, 1], self.uv[:, 2]
        d = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
        d = np.where(np.abs(d) < 1e-14, 1e-14, d)
        s = ((q[0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (q[1] - a[:, 1])) / d
        t = ((b[:, 0] - a[:, 0]) * (q[1] - a[:, 1]) - (q[0] - a[:, 0]) * (b[:, 1] - a[:, 1])) / d
        i = np.argmin(np.maximum(np.maximum(-s, -t), s + t - 1))
        s, t = np.clip(s[i], 0, 1), np.clip(t[i], 0, 1)
        p = self.pos[self.tri[i]]
        return p[0] * (1 - s - t) + p[1] * s + p[2] * t

    def smooth(self):
        """Normals of the points, welded over the seams of the atlas."""
        p = self.pos[self.tri]
        f = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        _, same = np.unique((self.rest * 20000).round().astype(np.int64), axis=0, return_inverse=True)
        same = same.reshape(-1)
        n = np.zeros((same.max() + 1, 3))
        for i in range(3):
            np.add.at(n, same[self.tri[:, i]], f)
        n = n[same]
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-15)


# ------------------------------------------------------------------ the face
LOOKS = {   # the jaw: how far it hangs and how far it has slipped to the side (degrees); then in millimetres how far the lips have drawn back
    # from the teeth, the corners of the mouth with them, and how hollow cheeks and temples are
    "Male_Adult_01": dict(jaw=8.0, slip=2.0, upper=5.0, lower=2.8, corner=4.0, cheek=8.5, temple=4.0),
    "Male_Adult_05": dict(jaw=5.0, slip=-3.5, upper=5.5, lower=3.4, corner=5.0, cheek=7.0, temple=4.5),
    "Female_Adult_01": dict(jaw=9.5, slip=-2.5, upper=4.6, lower=2.6, corner=3.0, cheek=7.5, temple=3.5),
    "Female_Adult_05": dict(jaw=6.5, slip=3.5, upper=5.4, lower=2.8, corner=4.5, cheek=9.0, temple=4.0),
}


GUESTS = {  # special ones: the body they wear, the files that show this head, the look. The watchman holds a whistle between his lips; the dummy has no face.
    "Special_Helmet": ("Male_Adult_05", ("", "_Bare"), dict(jaw=6.0, slip=2.0, upper=5.0, lower=3.0, corner=4.0, cheek=6.5, temple=2.0)),
    "Special_Speaker": ("Male_Adult_01", ("", "_Broken"), dict(jaw=13.0, slip=0.0, upper=5.4, lower=3.2, corner=4.0, cheek=9.5, temple=4.5)),
    "Special_Cable": ("Male_Adult_01", ("",), dict(jaw=10.5, slip=-2.5, upper=6.0, lower=3.6, corner=5.5, cheek=9.5, temple=5.0)),
    "Special_Showman": ("Male_Adult_05", ("",), dict(jaw=6.0, slip=3.0, upper=6.0, lower=3.8, corner=7.0, cheek=8.0, temple=4.5)),
    "Special_Porter": ("Female_Adult_05", ("",), dict(jaw=6.5, slip=-2.5, upper=5.2, lower=2.6, corner=3.0, cheek=10.0, temple=4.5)),
}
TIED = {"Special_Porter": (.034, (5115, 5155))}                          # how many metres below the lips the strap follows the jaw wholly; the first points of its two halves


def bell(d, r):
    return np.exp(-(d / r) ** 2)


def face(b, name, look, cover, squeeze=1.0, tied=None):
    """name: whose atlas it is, squeezed for a special one. cover: triangles nothing may come through that did not before.
    tied: how far each point goes down with the jaw though it hangs on the head, for a strap knotted under the chin."""
    info = zt.BODIES[name]
    b.rest = b.pos.copy()
    before = b.smooth()
    (x0, y0), (x1, y1) = info["eyes"]
    mx, my = info["mouth"]
    k = math.hypot(x1 - x0, y1 - y0) / 123.0
    at = lambda px, py: b.spot(px * squeeze, py)
    lips = at(mx, my)
    p, n = b.pos, before
    head = b.w[:, [i for i, q in enumerate(b.bones) if q.split(" ", 1)[-1] in ("Head", "MJaw")]].sum(1)
    jaw = b.w[:, b.bones.index("Bip01 MJaw")]
    # the skin of the face, not teeth, tongue or eyes: what hangs together with it, seams of the atlas closed
    _, same = np.unique((p * 20000).round().astype(np.int64), axis=0, return_inverse=True)
    same = same.reshape(-1)
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    t = same[b.tri]
    count, piece = connected_components(coo_matrix((np.ones(len(t) * 2), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (same.max() + 1,) * 2), False)
    piece = piece[same]
    skin = piece == piece[np.argmin(np.linalg.norm(p - at(mx - 80 * k, my - 42 * k), axis=1))]
    move = np.zeros_like(p)
    def press(px, py, depth, radius):
        c = at(px, py)
        i = np.argmin(np.linalg.norm(p - c, axis=1))
        move[:] -= n[i] * (depth / 1000 * bell(np.linalg.norm(p - c, axis=1), radius / 1000) * skin * head)[:, None]
    for s, (ux, uy) in zip((-1, 1), info["eyes"]):
        press(mx + s * 78 * k, my - 44 * k, look["cheek"], 22)
        press(mx + s * 60 * k, my - 14 * k, look["cheek"] * .35, 13)
        press(ux + s * 60 * k, uy - 38 * k, look["temple"], 17)
        press(ux + s * 4 * k, uy + 33 * k, 3.0, 9)                            # under the eye
        press(ux + s * 2 * k, uy - 32 * k, -2.0, 9)                           # the bone above it
        press(mx + s * 88 * k, my - 84 * k, -2.2, 12)                         # the cheekbone
    # what is inside the mouth: teeth, gums and tongue have islands of their own and stay where they are when the lips draw back
    lab = zo.islands(b.tri, b.uv)
    inner = np.zeros(same.max() + 1, bool)
    for l in np.unique(lab):
        q = p[b.tri[lab == l]].reshape(-1, 3) - lips
        if (np.abs(q) < (.045, .10, .036)).all() and (q[:, 1].min() > .0035):
            inner[same[b.tri[lab == l]]] = True
    outside = skin * ~inner[same] * np.clip(1 - (p[:, 1] - lips[1] - .004) / .010, 0, 1)
    side, up = p[:, 0] - lips[0], p[:, 2] - lips[2]
    half = abs(at(mx + 46 * k, my)[0] - at(mx - 46 * k, my)[0]) / 2
    across = np.clip(1 - np.abs(side / half) ** 3, 0, 1) * (.72 + .28 * bell(np.abs(side) - half * .55, .007))      # highest over the canines
    upper = outside * (jaw < .4) * np.clip(1 - np.maximum(up, 0) / .017, 0, 1) * (up > -.006) * across
    lower = outside * (jaw >= .4) * np.clip(1 - np.maximum(-up, 0) / .016, 0, 1) * (up < .006) * across
    move[:, 2] += look["upper"] / 1000 * upper - look["lower"] / 1000 * lower
    move[:, 1] -= .0016 * upper + .0004 * lower
    for s, more in ((-1, 1.0 if look["slip"] > 0 else .55), (1, .55 if look["slip"] > 0 else 1.0)):
        pull = outside * bell(np.hypot(side - s * half, up), .011) * look["corner"] / 1000 * more
        move[:, 0] += s * pull
        move[:, 1] += .55 * pull
        move[:, 2] += .25 * pull
    b.pos = p + move
    # the jaw itself
    c = b.heads["MJaw"]
    for axis, deg in ((0, look["jaw"]), (2, look["slip"])):
        a = np.radians(deg) * (jaw if tied is None else np.maximum(jaw, tied))
        q, i, j = b.pos - c, (axis + 1) % 3, (axis + 2) % 3
        r = q.copy()
        r[:, i], r[:, j] = q[:, i] * np.cos(a) - q[:, j] * np.sin(a), q[:, i] * np.sin(a) + q[:, j] * np.cos(a)
        b.pos = r + c
    keep_under(b, cover if tied is None else b.pos[cover], skin & ~inner[same], None if tied is None else b.rest[cover])
    # normals turn with the surface
    after = b.smooth()
    moved = np.linalg.norm(b.pos - b.rest, axis=1) > 1e-7
    _, same_ = np.unique(same, return_inverse=True)
    touched = np.zeros(same.max() + 1, bool)
    hit = moved[b.tri].any(1)
    touched[same[b.tri[hit]]] = True
    turn = touched[same]
    v, cs = np.cross(before, after), (before * after).sum(1)
    for t_, i in np.argwhere(turn[b.tri]):
        j = b.tri[t_, i]
        o = b.nor[t_, i]
        r = o + np.cross(v[j], o) + np.cross(v[j], np.cross(v[j], o)) / max(1 + cs[j], .05)
        b.nor[t_, i] = r / max(np.linalg.norm(r), 1e-9)
    print(f"  face: {int(moved.sum())} points moved, at most {np.linalg.norm(b.pos - b.rest, axis=1).max() * 1000:.1f} mm")


def farthest(o, d, a, e1, e2):
    """How far out a ray meets a set of triangles for the last time; None if it does not."""
    h = np.cross(d, e2)
    det = (e1 * h).sum(1)
    ok = np.abs(det) > 1e-14
    f = 1 / np.where(ok, det, 1)
    s = o - a
    u = f * (s * h).sum(1)
    q = np.cross(s, e1)
    v = f * (q @ d)
    t = f * (e2 * q).sum(1)
    ok &= (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0)
    return t[ok].max() if ok.any() else None


def keep_under(b, q, skin, q0=None):
    """A face mask hangs on the head and does not move with the jaw, nor does a strap or a scarf: no skin may come through that did not before.
    q0: where the cover was before, if it has moved."""
    if not len(q):
        return
    q, q0 = q.astype(float), (q if q0 is None else q0).astype(float)
    a, e1, e2 = q[:, 0], q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]
    was = q0[:, 0], q0[:, 1] - q0[:, 0], q0[:, 2] - q0[:, 0]
    lo, hi = q.reshape(-1, 3).min(0) - .01, q.reshape(-1, 3).max(0) + .01
    o = np.array((0, b.heads["Head"][1], (lo[2] + hi[2]) / 2))
    near = np.flatnonzero(skin & ((b.pos > lo) & (b.pos < hi)).all(1) & (b.pos[:, 1] < o[1] - .02))
    push = np.zeros(len(b.pos))
    for i in near:
        before, after = b.rest[i] - o, b.pos[i] - o
        r0, r1 = np.linalg.norm(before), np.linalg.norm(after)
        t0, t1 = farthest(o, before / r0, *was), farthest(o, after / r1, a, e1, e2)
        if t0 is None or t1 is None or r0 > t0 or t0 - r0 > .03:
            continue
        push[i] = max(0, r1 - t1 + min(.0010, t0 - r0))
    if push.max() > 0:
        near = np.flatnonzero(skin & (np.linalg.norm(b.pos - b.pos[push.argmax()], axis=1) < .12))
        d = np.linalg.norm(b.pos[near, None] - b.pos[None, np.flatnonzero(push)], axis=2)
        soft = (push[None, push > 0] * bell(d, .008)).max(1)
        way = b.pos[near] - o
        b.pos[near] -= way / np.linalg.norm(way, axis=1, keepdims=True) * soft[:, None]
        print(f"  cover: {int((push > 0).sum())} points pressed back under it, at most {push.max() * 1000:.1f} mm")


def strap(b, halves, height, skin):
    """The strap of a straw hat, two bands of ten rings with four points each from the rim to the knot under the chin. The eighth and the ninth
    ring cut through the jaw; they lie on it now. height: the middle of the head to measure from. skin: the red of the mask."""
    c = b.uv.mean(1)
    px, py = (np.clip((v * 2048).astype(int), 0, 2047) for v in (c[:, 0], 1 - c[:, 1]))
    q = b.pos[b.tri].astype(float)
    q = q[(skin[py, px] > 128) & (c[:, 0] < .75) & (np.abs(q[..., 2] - height) < .16).all(1)]
    m = q[:, 0], q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]
    for first in halves:
        s = np.sign(b.pos[first, 0])
        for ring, deg in ((7, 58), (8, 24)):
            way = np.array((s * math.sin(math.radians(deg)), 0, -math.cos(math.radians(deg))))
            for k in range(4):
                i, y = first + 4 * ring + k, b.pos[first + 4 * ring + k, 1]
                r = None
                while r is None or r > .10:                                      # behind the jaw comes the neck: the last bit of jaw counts
                    r, y = farthest(np.array((0, y, height)), way, *m), y - .002
                b.pos[i] = np.array((0, b.pos[i, 1], height)) + way * (r + (.0055 if (k < 2) == (s < 0) else .0020))
        hit = np.flatnonzero(((b.tri >= first + 24) & (b.tri < first + 40)).all(1))
        p = b.pos[b.tri[hit]]
        n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        for t, j in enumerate(hit):
            for i in range(3):
                near = (b.tri[hit] == b.tri[j, i]).any(1) & (n @ n[t] > .6)
                b.nor[j, i] = n[near].sum(0) / np.linalg.norm(n[near].sum(0))


# ------------------------------------------------------------------ rags
class Cloth:
    """The outer side of a garment, found by rays from the middle of the limb it is on."""

    def __init__(self, b, faces):
        self.b, self.faces = b, np.flatnonzero(faces)
        p = b.pos[b.tri[self.faces]]
        self.a, self.e1, self.e2 = p[:, 0], p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]

    def hit(self, o, d):
        """The farthest triangle on the way out: (distance, triangle, its corners' shares) or None."""
        h = np.cross(d, self.e2)
        det = (self.e1 * h).sum(1)
        ok = np.abs(det) > 1e-12
        f = 1 / np.where(ok, det, 1)
        s = o - self.a
        u = f * (s * h).sum(1)
        q = np.cross(s, self.e1)
        v = f * (q @ d)
        t = f * (self.e2 * q).sum(1)
        ok &= (u >= 0) & (v >= 0) & (u + v <= 1) & (t > .01)
        if not ok.any():
            return None
        i = np.flatnonzero(ok)[np.argmax(t[ok])]
        return t[i], self.faces[i], np.array((1 - u[i] - v[i], u[i], v[i]))


def rags(b, name):
    parts = zo.PARTS[name]
    lab = zo.islands(b.tri, b.uv)
    r = np.random.default_rng(zt.BODIES[name]["seed"] * 7 + 3)
    j = b.heads
    new = dict(pos=[], tri=[], uv=[], nor=[], w=[])
    base = len(b.pos)
    count = [0]

    def rag(cloth, under, axis_point, along, hem, angle, wide, length, lift):
        """One rag. axis_point(s): the middle of the limb at s metres along it; hem(angle): where the cloth ends; angle in radians round the limb.
        What it hangs over (under) carries its lower end along, so that a stride does not swallow it."""
        e1 = np.cross(along, (0.0, 1.0, .0)); e1 = e1 / np.linalg.norm(e1) if np.linalg.norm(e1) > .1 else np.array((1.0, 0, 0))
        e2 = np.cross(along, e1)
        cols, rows = 4, (0.0, .45, 1.0)
        grid, faces = {}, []
        end = hem(angle)
        if end is None:
            return
        ragged = np.clip(1 - np.abs(np.arange(cols) - r.integers(cols)) * r.uniform(.20, .44) + r.normal(0, .06, cols), .22, 1)
        for c in range(cols):
            share = c / (cols - 1) - .5
            for i, down in enumerate(rows):
                a = angle + share * wide * (1 - .38 * down)
                out = math.cos(a) * e1 + math.sin(a) * e2
                start = end - .010
                s = down * length * ragged[c]
                top = cloth.hit(axis_point(start), out)
                if top is None:
                    return
                mirror = cloth.hit(axis_point(start - s), out) or top
                far, t0, w0 = top
                _, t1, w1 = mirror
                if lab[t1] != lab[t0]:
                    t1, w1 = t0, w0
                normal = (b.nor[t0] * w0[:, None]).sum(0)
                here = axis_point(start) + out * far
                p = here + along * s + normal * (.0016 + lift * down * r.uniform(.6, 1.3)) + np.cross(along, normal) * r.normal(0, .003) * down
                w = (b.w[b.tri[t0]] * w0[:, None]).sum(0)
                below = under.hit(axis_point(start + s), out) if i else None
                if below and abs(below[0] - far) < .06:
                    p += out * max(0, below[0] + .003 + .004 * down - (p - axis_point(start + s)) @ out)
                    w = w + ((b.w[b.tri[below[1]]] * below[2][:, None]).sum(0) - w) * .85 * down
                p[2] = max(p[2], .012)
                w = np.where((w < .02) | (w < np.sort(w)[-4]), 0, w)            # four bones a point, as everywhere else
                grid[c, i] = base + len(new["pos"])
                new["pos"].append(p); new["w"].append(w / w.sum())
                new["uv"].append((b.uv[t1] * w1[:, None]).sum(0)); new["nor"].append(normal / np.linalg.norm(normal))
        uvs = lambda q: [new["uv"][i - base] for i in q]
        for c in range(cols - 1):
            for i in range(len(rows) - 1):
                a, d, e, f = grid[c, i], grid[c + 1, i], grid[c, i + 1], grid[c + 1, i + 1]
                for q in ((a, e, d), (d, e, f)):
                    P = [new["pos"][x - base] for x in q]
                    n = np.cross(P[1] - P[0], P[2] - P[0])
                    if np.linalg.norm(n) < 1e-9:
                        continue
                    if n @ new["nor"][q[0] - base] < 0:
                        q = q[::-1]
                    faces.append(q)
        U = np.array([uvs(q) for q in faces])
        if np.abs(U.max(1) - U.min(1)).max() > .12:                           # it would run across a seam of the atlas
            del new["pos"][grid[0, 0] - base:], new["w"][grid[0, 0] - base:], new["uv"][grid[0, 0] - base:], new["nor"][grid[0, 0] - base:]
            return
        new["tri"] += faces
        count[0] += 1

    def scan(cloth, axis_point, along, start, stop):
        """The end of the cloth in a direction, by rays every 4 mm from outside in."""
        def hem(angle):
            e1 = np.cross(along, (0.0, 1.0, .0)); e1 = e1 / np.linalg.norm(e1) if np.linalg.norm(e1) > .1 else np.array((1.0, 0, 0))
            out = math.cos(angle) * e1 + math.sin(angle) * np.cross(along, e1)
            for s in np.arange(start, stop, -.004):
                if cloth.hit(axis_point(s), out):
                    return s
            return None
        return hem

    down = np.array((0.0, 0, -1))
    arm = b.w[:, [i for i, q in enumerate(b.bones) if q.split(" ")[-1] in ("UpperArm", "Forearm", "Hand")]].sum(1) > .5
    on_arm = arm[b.tri].all(1)
    shirt = np.isin(lab, [i for g in ("top", "under") if g in parts for i in parts[g]])
    # the hem of the shirt or the jacket, all round
    trunk = Cloth(b, shirt & ~on_arm if name not in ("Male_Adult_05", "Female_Adult_05") else np.isin(lab, parts["top"]) & ~on_arm)
    hips = Cloth(b, ~np.isin(lab, np.unique(lab[trunk.faces])) & ~arm[b.tri].any(1))
    middle = (j["Pelvis"][0], j["Pelvis"][1] + .01)
    axis = lambda s: np.array((*middle, 1.30 - s))
    for a in np.linspace(0, 2 * math.pi, 9, endpoint=False) + r.uniform(-.25, .25, 9):
        rag(trunk, hips, axis, down, scan(trunk, axis, down, .62, .20), a, r.uniform(.22, .42), r.choice((.03, .05, .08, .13), p=(.25, .35, .25, .15)), .010)
    # the ends of the sleeves
    sleeves, bare = Cloth(b, shirt & on_arm), Cloth(b, ~shirt & arm[b.tri].any(1))
    for s_, sign in (("L", 1), ("R", -1)):
        up, el, ha = j[f"{s_} UpperArm"], j[f"{s_} Forearm"], j[f"{s_} Hand"]
        l1 = np.linalg.norm(el - up)
        short = (np.abs(b.pos[b.tri[sleeves.faces]][..., 0]).max() < .45)
        a0, a1 = (up, el) if short else (el, ha)
        way = (a1 - a0) / np.linalg.norm(a1 - a0)
        line = lambda s, a0=a0, way=way: a0 + way * s
        hem = scan(sleeves, line, way, np.linalg.norm(a1 - a0) + .03, .02)
        for a in np.linspace(0, 2 * math.pi, 4, endpoint=False) + r.uniform(-.4, .4, 4):
            rag(sleeves, bare, line, way, hem, a, r.uniform(.5, .9), r.choice((.022, .036, .055)), .006)
    # the trouser legs
    trousers = np.isin(lab, parts["legs"])
    legs = Cloth(b, ~trousers & ~arm[b.tri].any(1) & (b.pos[b.tri][..., 2] < .7).all(1))
    for s_, sign in (("L", 1), ("R", -1)):
        one = Cloth(b, trousers & ((b.pos[b.tri][..., 0] * sign > .02).all(1)))
        knee, foot = j[f"{s_} Calf"], j[f"{s_} Foot"]
        low = b.pos[b.tri[one.faces]][..., 2].min()
        line = lambda s, knee=knee, foot=foot: np.array((np.interp(1.0 - s, (foot[2], knee[2]), (foot[0], knee[0])), np.interp(1.0 - s, (foot[2], knee[2]), (foot[1], knee[1])), 1.0 - s))
        hem = scan(one, line, down, 1.0 - low + .01, .45)
        for a in np.linspace(0, 2 * math.pi, 5, endpoint=False) + r.uniform(-.35, .35, 5):
            rag(one, legs, line, down, hem, a, r.uniform(.45, .8), r.choice((.02, .034, .05)), .007)
    if not new["tri"]:
        return
    tri = np.array(new["tri"])
    p = np.array(new["pos"])
    f = np.cross(p[tri[:, 1] - base] - p[tri[:, 0] - base], p[tri[:, 2] - base] - p[tri[:, 0] - base])
    n = np.zeros_like(p)
    for i in range(3):
        np.add.at(n, tri[:, i] - base, f)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12) * .5 + np.array(new["nor"]) * .5
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    b.pos = np.concatenate((b.pos, p))
    b.w = np.concatenate((b.w, np.array(new["w"])))
    b.uv = np.concatenate((b.uv, np.array(new["uv"])[tri - base]))
    b.nor = np.concatenate((b.nor, n[tri - base]))
    b.tri = np.concatenate((b.tri, tri))
    print(f"  rags: {count[0]}, {len(tri)} triangles, {len(tri) / b.first[1]:.1%} more")


# ------------------------------------------------------------------ loose hair
LOCKS = {   # tufts round the rim of the hair and over the forehead, how long they are (metres), how wide at the root, how much they stray. Not for a crew cut.
    "Male_Adult_01": dict(rim=24, front=10, length=(.022, .050), wide=.0048, stray=.50),
    "Female_Adult_01": dict(rim=11, front=10, length=(.050, .130), wide=.0034, stray=.28),
    "Female_Adult_05": dict(rim=26, front=13, length=(.045, .110), wide=.0058, stray=.30),
}


def locks(b, name):
    """Greasy strands that have come loose: the smooth edge of the hair breaks up into tufts, a few hang into the face. They move with the head."""
    if name not in LOCKS:
        return
    how, r = LOCKS[name], np.random.default_rng(zt.BODIES[name]["seed"] * 11 + 5)
    old = b.first[1]
    read = lambda path: cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    mask, ident, solid = read(CLEAN / name / f"T_{name}_Mask.png"), read(zm.ART / name / f"T_{name}_ID.png"), read(zm.ART / name / f"T_{name}_BC.png")[..., 3] > 235
    size = mask.shape[0]
    hair = (mask[..., 0] > 127) | (mask[..., 2] > 127) & (ident[..., 2] < 60) & (ident[..., 1] < 60)
    pixel = lambda uv: tuple(np.clip(np.stack((uv[..., 1] * -size + size, uv[..., 0] * size)).astype(int), 0, size - 1))
    tri, uv = b.tri[:old], b.uv[:old]
    p = b.pos[tri]
    of_head = b.w[tri][:, :, b.bones.index("Bip01 Head")].min(1) > .5
    o = b.heads["Head"] + np.array((0, -.004, .075))
    middle = p.mean(1) - o
    round_ = np.degrees(np.arctan2(middle[:, 0], -middle[:, 1]))                # 0 = over the nose
    eyes = b.spot(*zt.BODIES[name]["eyes"][0])[2] - o[2]
    of_hair = of_head & hair[pixel(uv.mean(1))] & (np.linalg.norm(middle, axis=1) > .07) & ((np.abs(round_) > 48) | (middle[:, 2] > eyes + .012))
    of_hair = np.flatnonzero(of_hair)                                         # not the teeth, not the lashes
    skull = p[of_head]
    a, e1, e2 = skull[:, 0], skull[:, 1] - skull[:, 0], skull[:, 2] - skull[:, 0]
    hats = []
    for hat in ("NonLa", "BucketHat"):
        q = zm.read(zm.ART / f"Headwear/MS_Headwear_{hat}_{name}.fbx")
        q = q["pos"][q["tri"]].astype(float)
        hats.append((q[:, 0], q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]))
    reach = lambda d, m=(a, e1, e2): farthest(o, d, *m)
    unit = lambda v: v / max(np.linalg.norm(v), 1e-12)
    # where the hair ends, all round
    way = p[of_hair].reshape(-1, 3) - o
    turn_ = np.degrees(np.arctan2(way[:, 0], -way[:, 1]))
    bins = np.arange(-180, 180, 10)
    end = np.array([np.percentile(z, 4) if len(z := way[np.abs((turn_ - k - 5 + 180) % 360 - 180) < 9][:, 2]) > 4 else np.nan for k in bins])
    area = np.linalg.norm(np.cross(p[of_hair][:, 1] - p[of_hair][:, 0], p[of_hair][:, 2] - p[of_hair][:, 0]), axis=1)
    new = dict(pos=[], tri=[], uv=[], nor=[], w=[])
    base = len(b.pos)

    def strand(t, bary, drift, length, wide):
        """One strand from a place in a triangle downwards; False if it would leave the hair in the atlas or come through a hat."""
        at, n = bary @ b.pos[tri[t]], unit((bary[:, None] * b.nor[t]).sum(0))
        if n @ (at - o) < 0:
            n = -n
        P, U = b.pos[tri[t]], uv[t]
        flat = np.stack((P[1] - P[0], P[2] - P[0]))
        across0 = unit(np.cross((0, 0, 1.0), n) + 1e-6)
        down = unit(np.cross(n, across0)) * -1
        down = -down if down[2] > 0 else down
        def image(v):                                                          # a small way on the surface as a way in the atlas
            k = np.linalg.lstsq(flat.T, v, rcond=None)[0]
            return k @ np.stack((U[1] - U[0], U[2] - U[0]))
        d = unit(down + across0 * drift)
        rows_, q, step_ = [], at + n * .0006, length / 3
        for i in range(4):
            out = unit(q - o)
            far = reach(out)
            r0 = np.linalg.norm(q - o)
            if far is not None and r0 < far + .0008 + .0030 * (i > 0):
                q = o + out * (far + .0008 + .0030 * (i > 0))
            if any((t_ := reach(out, h)) is not None and np.linalg.norm(q - o) > t_ - .0015 for h in hats) and i < 3:
                return False
            side = unit(np.cross(d, out) + out * tilt)
            half = wide * (1, .86, .55, 0)[i] / 2
            tex = image(-d * .014 * i / 3), image(side * wide / 2)
            for sign in ((-1, 1) if i < 3 else (0,)):
                rows_.append((q + side * half * sign, bary @ U + tex[0] + tex[1] * sign, out))
            d = unit(d + np.array((0, 0, -.65)) + across0 * r.normal(0, .10) + out * .04)
            q = q + d * step_
        U_ = np.array([x[1] for x in rows_])
        if not (hair & solid)[pixel(U_)].all():
            return False
        k = base + len(new["pos"])
        w = (b.w[tri[t]] * bary[:, None]).sum(0)
        w = np.where((w < .02) | (w < np.sort(w)[-4]), 0, w)
        for x in rows_:
            new["pos"].append(x[0]); new["uv"].append(x[1]); new["nor"].append(x[2]); new["w"].append(w / w.sum())
        for q3 in ((0, 1, 2), (1, 3, 2), (2, 3, 4), (3, 5, 4), (4, 5, 6)):
            P = [new["pos"][k - base + i] for i in q3]
            if np.cross(P[1] - P[0], P[2] - P[0]) @ rows_[0][2] < 0:
                q3 = q3[::-1]
            new["tri"].append([k + i for i in q3])
        return True

    made, tufts = 0, [(r.uniform(-50, 50), 1) for _ in range(how["front"])] + [(56 + (k + r.random()) * 248 / how["rim"], 0) for k in range(how["rim"])]
    lost = 0
    for angle, front in tufts:
        near = np.abs((round_[of_hair] - angle + 180) % 360 - 180) < (16 if front else 11)
        some = 0
        for _ in range(80):
            if some or not near.any():
                break
            k = r.choice(np.flatnonzero(near), p=area[near] / area[near].sum())
            t, bary = of_hair[k], r.dirichlet((1, 1, 1))
            v = bary @ b.pos[tri[t]] - o
            far = reach(unit(v))
            if v[2] - end[int((np.degrees(np.arctan2(v[0], -v[1])) + 180) // 10) % 36] > .022 or far is None or far - np.linalg.norm(v) > .0015:
                continue                                                       # too far up, or under another layer
            drift, tilt = r.normal(0, how["stray"]), r.uniform(-.5, .5)
            length = r.uniform(*how["length"])
            for i in range(r.integers(2, 5)):                                  # a tuft: strands beside each other
                bary_ = np.clip(bary + r.normal(0, .10, 3) * (i > 0), 0, None)
                some += strand(t, bary_ / bary_.sum(), drift + r.normal(0, .12), length * r.uniform(.6, 1.1), how["wide"] * r.uniform(.6, 1.2))
        made += some
        lost += not some
    if not new["tri"]:
        return
    t = np.array(new["tri"])
    b.pos, b.w = np.concatenate((b.pos, np.array(new["pos"]))), np.concatenate((b.w, np.array(new["w"])))
    b.uv = np.concatenate((b.uv, np.array(new["uv"])[t - base]))
    b.nor = np.concatenate((b.nor, np.array(new["nor"])[t - base]))
    b.tri = np.concatenate((b.tri, t))
    print(f"  hair: {made} strands in {len(tufts) - lost} tufts, {lost} found no place, {len(t)} triangles, {len(t) / old:.1%} more")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    a = sys.argv[1:]
    i = a.index("--out")
    out, a = Path(a[i + 1]), a[:i] + a[i + 2:]
    for name in [n for n in a if not n.startswith("--")] or [*LOOKS, *GUESTS]:
        print(name)
        if name in LOOKS:
            b = Body(CLEAN / name / f"MS_{name}.fbx")
            mask = zm.read(zm.ART / f"Headwear/MS_Headwear_Mask_{name}.fbx")
            face(b, name, LOOKS[name], mask["pos"][mask["tri"]])
            rags(b, name)
            locks(b, name)
            b.store(out / name / f"MS_{name}.fbx")
            continue
        body, files, look = GUESTS[name]
        for end in files:
            b = Body(PLAIN / name / f"MS_{name}{end}.fbx")
            gear = b.tri[(b.uv[..., 0] > .75).all(1)]
            lips = b.spot(zt.BODIES[body]["mouth"][0] * .75, zt.BODIES[body]["mouth"][1])
            gear = gear[(np.linalg.norm(b.pos[gear] - lips, axis=2) < .12).any(1)]
            if name in TIED:
                tied = np.zeros(len(b.pos))
                deep, halves = TIED[name]
                tied[gear] = np.clip((lips[2] - b.pos[gear][..., 2]) / deep, 0, 1)
                face(b, body, look, gear, .75, tied)
                strap(b, halves, lips[2] + .030, cv2.imread(str(PLAIN / name / f"T_{name}_ID.png"), cv2.IMREAD_UNCHANGED)[..., 2])
            else:
                face(b, body, look, b.pos[gear], .75)
            b.store(out / name / f"MS_{name}{end}.fbx")


if __name__ == "__main__":
    main()
