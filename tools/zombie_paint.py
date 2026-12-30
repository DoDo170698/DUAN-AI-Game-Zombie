"""Paints the four zombie bodies: three sets of clothes, dead skin, wounds and blood each, and the maps they share.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\zombie_mesh_dump.py
    python -X utf8 -I tools/zombie_paint.py [body ...] [--out <folder>] [--only A,B] [--small]

Reads the clean Rocketbox atlases (.tmp/asset-staging/processed/zombies), the resting mesh (.tmp/art/outfits/src) and the
skin / cloth masks in R and G of T_<Body>_ID.png, which it hands on unchanged. Writes T_<Body>_BC, _BC_B, _BC_C, _N, _MOS, _ID.
The garments themselves (patterns, colours) come from zombie_outfits.py, the places of eyes and mouth from zombie_textures.py.

Everything is placed on the resting body in metres, so blood, dirt and folds run on across the seams of the atlas. Blood is
let run: drops start at a wound and follow the skin downwards. The three outfits share the normal map, so every wound has its
depth in all of them; which ones bleed, and how fresh, is different in each. Same input, same seed, same result.
Fulfils the ledger conditions of TPA-082..085: faces nobody can recognise, stitched letter, label and shoe imprint removed.
"""
import importlib.util
import os
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")                        # each of its threads claims 30 MB for sums we do not have
import sys
import time
from pathlib import Path

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = Path(os.environ.get("GZ_ROOT") or HERE.parent)
sys.dont_write_bytecode = True


def load(name):
    spec = importlib.util.spec_from_file_location(name, HERE / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


zt, zo = load("zombie_textures"), load("zombie_outfits")
ART = ROOT / "Assets/GameZombie/Art/Characters/Zombies"
CLEAN = ROOT / ".tmp/asset-staging/processed/zombies"
zo.ROOT, zo.ART, zo.CLEAN, zo.OUT = ROOT, ART, CLEAN, ROOT / ".tmp/art/outfits"
zo.load_marks = lambda: zt
S, LUMA = 2048, np.asarray(zo.LUMA, np.float32)
rgb, F = zo.rgb, np.float32
XX = np.broadcast_to(np.arange(S, dtype=F), (S, S))                       # column and row of every pixel; they take no room
YY = np.broadcast_to(np.arange(S, dtype=F)[:, None], (S, S))


def step(a, b, x):
    """0 at a, 1 at b, smooth between. Single precision throughout: these pictures are large and the machine is busy."""
    t = np.asarray(x, F) - F(a)
    t *= F(1 / (b - a))
    np.clip(t, 0, 1, out=t)
    return t * t * (F(3) - F(2) * t)


def band(x, a, b, soft=.0012):
    return step(a - soft, a + soft, x) * (1 - step(b - soft, b + soft, x))


zo.step, zo.band, zo.LUMA = step, band, LUMA


def blur(a, s):
    return cv2.GaussianBlur(a, (0, 0), s)


def clip(a, lo=0.0, hi=1.0):
    return np.clip(a, lo, hi)


def byte(a):
    """0..1 to 0..255."""
    a = clip(a)
    a *= F(255)
    a += F(.5)
    return a.astype(np.uint8)


def window(t):
    """The part of the picture in which a mask is not nothing."""
    rows, cols = np.flatnonzero(t.max(1) > .004), np.flatnonzero(t.max(0) > .004)
    return None if not len(rows) else np.s_[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1]


def strips(w=np.s_[0:S, 0:S], n=128):
    """The part of a picture row block after row block: a sum over all of it would need the room of several pictures."""
    if w is not None:
        for i in range(w[0].start, w[0].stop, n):
            yield np.s_[i:min(i + n, w[0].stop), w[1]]


def mix(a, b, t):
    """a goes over into b by t; a is changed in place. b may be a colour or a picture."""
    t, b = np.asarray(t, np.float32), np.asarray(b, np.float32)
    if t.ndim == 0:
        a += (b - a) * t
        return a
    for q in strips(window(t)):
        part = a[q]
        part += ((b[q] if b.ndim == 3 else b) - part) * t[q][..., None]
    return a


def tint(a, by, t):
    """a is multiplied by a colour as far as t says; in place."""
    by = 1 - np.asarray(by, np.float32)
    for q in strips(window(t)):
        a[q] *= 1 - by * t[q][..., None]
    return a


def norm(v):
    """Makes the vectors of a picture one long; in place."""
    for q in strips(np.s_[0:len(v), 0:v.shape[1]]):
        v[q] /= np.maximum(np.linalg.norm(v[q], axis=2, keepdims=True), 1e-5)
    return v


def pack(a, kind=np.uint16):
    """A picture of numbers in one or two bytes each with its range, without the empty border round it: a fraction of the memory."""
    a = np.asarray(a)
    if a.dtype in (bool, np.uint8):
        return a, None, None, None, None
    lo, hi, w = float(a.min()), float(a.max()), None
    if lo == 0 and a.ndim == 2:
        rows, cols = np.flatnonzero(a.any(1)), np.flatnonzero(a.any(0))
        w = np.s_[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1] if len(rows) else np.s_[0:1, 0:1]
    part = a if w is None else a[w]
    out, top = np.empty(part.shape, kind), np.iinfo(kind).max
    for i in range(0, len(part), 256):                                        # in strips: no second copy of the whole
        out[i:i + 256] = (part[i:i + 256] - F(lo)) * F(top / max(hi - lo, 1e-9)) + F(.5)
    return out, lo, hi, w, a.shape


def unpack(b):
    a, lo, hi, w, size = b
    if lo is None:
        return a
    top = np.iinfo(a.dtype).max
    a = a.astype(F)
    a *= F((hi - lo) / top)
    a += F(lo)
    if w is None:
        return a
    out = np.zeros(size, F)
    out[w] = a
    return out


def rows(b, q):
    """Some rows of a packed picture without a border, as floats."""
    a, lo, hi = b[:3]
    return a[q].astype(F) * F((hi - lo) / np.iinfo(a.dtype).max) + F(lo)


def solid_noise(self, p, cell, octaves=3):
    """zo.Space.noise strip by strip: the same numbers for a tenth of the memory."""
    total, weight = np.zeros(p.shape[:2], F), 0
    lo, hi = np.array((-1., -.5, -.2)), np.array((1., .5, 2.0))
    for o in range(octaves):
        c = cell / 2 ** o
        grid = np.empty(np.ceil((hi - lo) / c).astype(int) + 3, F)
        for sheet_ in grid:
            sheet_[:] = self.r.random(sheet_.shape)
        for i in range(0, len(p), 128):
            total[i:i + 128] += ndimage.map_coordinates(grid, np.moveaxis((p[i:i + 128] - lo) / c, -1, 0), order=1, mode="nearest") * F(.5 ** o)
        weight += .5 ** o
    total /= F(weight)
    a, b = np.percentile(total[::8, ::8], (2, 98))
    total -= F(a)
    total /= F(b - a)
    return np.clip(total, 0, 1, out=total)


zo.Space.noise = solid_noise


class Shelf:
    """Names for pictures that are needed again later. They lie there in bytes and come back as floats. Masks need less than what becomes relief."""
    MASKS = {"in_face", "dist", "low", "hands", "tips", "vein_soft", "net", "livid", "socket", "lid", "bag", "lips", "gape", "nostril", "nose", "cheeks", "temples",
             "beard", "old_brow", "mud_noise", "dust_noise", "splash", "warp", "wide", "cracks", "sores", "blood"}

    def __init__(self):
        object.__setattr__(self, "_", {})

    def __setattr__(self, k, a):
        self._[k] = pack(a, np.uint8 if k in self.MASKS else np.uint16)

    def __getattr__(self, k):
        try:
            return unpack(self._[k])
        except KeyError:
            raise AttributeError(k) from None

    def __delattr__(self, k):
        del self._[k]


def memory():
    """Committed memory of this process now and at its highest, in MB."""
    import ctypes
    from ctypes import wintypes
    class Counters(ctypes.Structure):
        _fields_ = [("cb", wintypes.DWORD), ("faults", wintypes.DWORD)] + [(n, ctypes.c_size_t) for n in ("peak_ws", "ws", "a", "b", "c", "d", "page", "peak_page")]
    k, p = ctypes.WinDLL("kernel32"), Counters()
    p.cb = ctypes.sizeof(p)
    k.GetCurrentProcess.restype = wintypes.HANDLE
    k.K32GetProcessMemoryInfo.argtypes = (wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD)
    k.K32GetProcessMemoryInfo(k.GetCurrentProcess(), ctypes.byref(p), p.cb)
    return p.page >> 20, p.peak_page >> 20


def shape(pos, tri):
    """Normals and openness of the vertices without Blender: every triangle hides as much of the sky as its solid angle."""
    q = pos[tri]
    face = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    nor = np.zeros_like(pos)
    for i in range(3):
        np.add.at(nor, tri[:, i], face)
    nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-9)
    area = np.linalg.norm(face, axis=1) / 2
    mid, up = q.mean(1), face / np.maximum(area * 2, 1e-12)[:, None]
    free = np.empty(len(pos), np.float32)
    for a in range(0, len(pos), 256):
        w = mid[None] - pos[a:a + 256, None]
        d = np.sqrt((w ** 2).sum(-1)) + 1e-4
        here = clip((w * nor[a:a + 256, None]).sum(-1) / d - .08) * np.abs((w * up[None]).sum(-1) / d)
        free[a:a + 256] = np.exp(-1.0 * (here * area / (np.pi * d * d + area) * (d < .28)).sum(1))
    return nor, free


# ------------------------------------------------------------------ the body as a canvas
class Canvas(zo.Body):
    edge = 0.0          # metres over which the rim of a drop fades; for an atlas whose pixels are too coarse to draw one
    clean, n, nrm = (property(lambda self, k=k: unpack(self.__dict__["_" + k]), lambda self, a, k=k: self.__dict__.__setitem__("_" + k, pack(a))) for k in ("clean", "n", "nrm"))
    open, rim, alpha, gloss = (property(lambda self, k=k: unpack(self.__dict__["_" + k]), lambda self, a, k=k: self.__dict__.__setitem__("_" + k, pack(a))) for k in ("open", "rim", "alpha", "gloss"))

    def __init__(self, name):
        super().__init__(name)
        self.old, self.lab, self.p = None, self.lab.astype(np.int16), self.p.copy()      # a copy: the picture it was cut from has a fourth channel
        self.x, self.y, self.z = (self.p[..., i] for i in range(3))
        self.spare = {k: pack(self.__dict__.pop(k)) for k in ("u", "v", "s")}
        d = np.load(zo.OUT / "src" / f"{name}.npz")
        label = zo.islands(d["tri"], d["uv"])
        nor, free = (d["nor"], d["open"]) if "nor" in d.files else shape(d["pos"], d["tri"])
        img, lab = zo.raster(d["tri"], d["uv"], np.c_[nor, free], label)
        self.inside = lab >= 0
        near = ndimage.distance_transform_edt(~self.inside, return_distances=False, return_indices=True)
        img = img[near[0], near[1]]
        del near, lab
        self.n = norm(img[..., :3])
        self.open = clip(img[..., 3])
        del img
        # distance to the rim of the island, in pixels
        same = np.ones((S, S), bool)
        for axis in (0, 1):
            for by in (1, -1):
                same &= np.roll(self.lab, by, axis) == self.lab
        self.rim = np.minimum(cv2.distanceTransform((same & self.inside).astype(np.uint8), cv2.DIST_L2, 5), 25)
        info = self.info = zt.BODIES[name]
        read = lambda path: cv2.cvtColor(cv2.imread(str(path), cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA)
        self.alpha = read(CLEAN / name / f"T_{name}_BC.png")[..., 3].astype(np.float32) / 255
        self.gloss = read(CLEAN / name / f"T_{name}_MOS.png")[..., 3].astype(np.float32) / 255
        self.nrm = cv2.cvtColor(cv2.imread(str(CLEAN / name / f"T_{name}_N.png")), cv2.COLOR_BGR2RGB).astype(np.float32) / 127.5 - 1
        ident = cv2.cvtColor(cv2.imread(str(ART / name / f"T_{name}_ID.png")), cv2.COLOR_BGR2RGB)
        self.ident = ident
        self.skin, self.cloth = ident[..., 0].astype(np.float32) / 255, ident[..., 1].astype(np.float32) / 255
        region = cv2.resize(cv2.imread(str(CLEAN / name / f"T_{name}_Mask.png")), (S, S), interpolation=cv2.INTER_NEAREST)
        inside = region.max(axis=2) > 127
        near = ndimage.distance_transform_edt(~inside, return_distances=False, return_indices=True)
        region = region[near[0], near[1]]
        self.head, self.cards = region[..., 2] > 127, region[..., 0] > 127
        self.eyeball = np.hypot((XX - F(info["eye"][0])) / F(62), (YY - F(info["eye"][1])) / F(62)) < 1.12
        self.eyeball &= self.head
        # inside of the mouth: the islands of the head that are neither face nor eyes nor hair and lie within the face
        z = self.z
        lips = self.p[info["mouth"][1], info["mouth"][0]]
        self.lips = lips
        inner = [l for l in range(label.max() + 1) if l != np.bincount(self.lab[self.head & self.inside]).argmax()]
        self.mouth = np.zeros((S, S), bool)
        for l in inner:
            q = d["pos"][np.unique(d["tri"][label == l])]
            if (np.abs(q - lips) < (.045, .10, .032)).all():
                self.mouth |= self.lab == l
        self.mouth &= ~self.cards
        self.hair = clip((self.head | self.cards) * (1 - self.skin)) * ~self.mouth * ~self.eyeball
        self.joint = {k: v.astype(F) for k, v in self.joint.items()}
        self.scale = float(np.hypot(info["eyes"][1][0] - info["eyes"][0][0], info["eyes"][1][1] - info["eyes"][0][1]) / 123.0)  # of the face; 1 = 2 px a mm
        pick = np.flatnonzero(self.inside.ravel()).astype(np.int32)
        self.pick = pick
        self.tree = cKDTree(self.pts, leafsize=32, balanced_tree=False)
        self.vol = zo.Space(info["seed"] * 7 + 1)

    @property
    def pts(self):
        """The places of all pixels that lie on the body: quickly made, dear to keep."""
        return self.p.reshape(-1, 3)[self.pick]

    def __getattr__(self, k):
        if k in self.__dict__.get("spare", ()):                                # way round the limb, along it, down the arm
            return unpack(self.spare[k])
        raise AttributeError(k)

    def facing(self, i):
        """One of the three directions of the normals, for all pixels."""
        return rows(self.__dict__["_n"], np.s_[..., i])

    def normals_at(self, pixels):
        raw, lo, hi = self.__dict__["_n"][:3]
        return raw.reshape(-1, 3)[pixels].astype(F) * F((hi - lo) / np.iinfo(raw.dtype).max) + F(lo)

    # -------------------------------------------------------------- noise
    def cloud(self, cell, octaves=3, squash=(1, 1, 1)):
        """Solid noise 0..1, runs on across seams; cell in metres, not below 0.006."""
        return self.vol.noise(self.p * np.array(squash, np.float32), cell, octaves).astype(F)

    def grain(self, seed, cells, octaves=3):
        return zt.noise(np.random.default_rng(seed), cells, octaves).astype(F)

    def at(self, x, y, z):
        """Pixel (x, y) of the point of the surface nearest to a place in metres."""
        i = self.pick[self.tree.query((x, y, z))[1]]
        return i % S, i // S

    # -------------------------------------------------------------- blood that runs
    def stamp(self, points, radius, value=None):
        """Round drops at places in metres; what overlaps keeps the thicker. Returns thickness 0..1."""
        out, flat = np.zeros(S * S, np.float32), self.p.reshape(-1, 3)
        points, radius = np.asarray(points, np.float64).reshape(-1, 3), np.broadcast_to(radius, len(points)).astype(np.float64)
        value = np.ones(len(points), np.float32) if value is None else np.asarray(value, np.float32)
        if not len(points):
            return out.reshape(S, S)
        load = np.concatenate(([0], np.cumsum(5e6 * np.pi * radius ** 2)))      # pixels each finds, at most: the answer is a list for every drop
        b = 0
        while b < len(points):
            a, b = b, min(b + 1000, max(b + 1, int(np.searchsorted(load, load[b] + 2e6)) - 1))
            found = self.tree.query_ball_point(points[a:b], radius[a:b] + self.edge / 2, workers=4)
            count = np.fromiter((len(f) for f in found), int, len(found))
            if not count.sum():
                continue
            i = np.concatenate([np.asarray(f, int) for f in found if f])
            k = np.repeat(np.arange(len(found)), count) + a
            i = self.pick[i]
            d2 = ((flat[i] - points[k]) ** 2).sum(1) / radius[k] ** 2
            v = np.sqrt(clip(1 - d2)) * value[k]
            if self.edge:
                v = (.34 * value[k] + .66 * v) * clip((1 - np.sqrt(d2)) * radius[k] / self.edge + .5)
            np.maximum.at(out, i, v.astype(np.float32))
        return out.reshape(S, S)

    def run(self, starts, seed, length=(.04, .16), radius=(.0011, .0024), wander=.45, ds=.0012, cloth=.45):
        """Drops that run down the surface from each start until they are used up. Returns places and radii for stamp()."""
        r = np.random.default_rng(seed)
        p = np.asarray(starts, np.float64).reshape(-1, 3).copy()
        n = len(p)
        flat = self.p.reshape(-1, 3)
        p = flat[self.pick[self.tree.query(p)[1]]].astype(np.float64)
        left, size = r.uniform(*length, n), r.uniform(*radius, n) * r.choice((1, 1, 1.5), n)
        full = left.copy()
        soak = self.cloth.ravel()
        drift, live = r.normal(0, wander, n), np.ones(n, bool)
        places, radii = [p.copy()], [size.copy()]
        for _ in range(int(length[1] / ds) + 2):
            if not live.any():
                break
            q = p[live]
            k = self.pick[self.tree.query(q)[1]]
            m = self.normals_at(k)
            g = np.array((0, 0, -1.0)) - m * -m[:, 2:3]
            steep = np.linalg.norm(g, axis=1)
            g /= np.maximum(steep, 1e-4)[:, None]
            drift[live] = drift[live] * .93 + r.normal(0, wander * .36, live.sum())
            side = np.cross(m, g)
            q2 = q + (g + side * drift[live][:, None]) * ds
            j = self.pick[self.tree.query(q2)[1]]
            new = flat[j].astype(np.float64)
            if self.edge:
                m = self.normals_at(j)
                new = q2 - m * ((q2 - new) * m).sum(1)[:, None]
            on = soak[j] > .5
            left[live] -= ds * np.where(on, 1 / cloth, 1)
            ok = (left[live] > 0) & (steep > .16) & (new[:, 2] < q[:, 2] + .0004)
            idx = np.flatnonzero(live)
            p[idx] = new
            share = clip(left[idx] / full[idx])
            wide = size[idx] * (.62 + .38 * share) * np.where(on, 1.5, 1) * (1 + .22 * np.sin(left[idx] * 420 + idx))
            places.append(new[ok]); radii.append(wide[ok])
            live[idx[~ok]] = False
            done = idx[~ok]
            if len(done):                                                  # the bead at the end of a run
                places.append(p[done]); radii.append(size[done] * 1.55)
        return np.concatenate(places), np.concatenate(radii)

    def around(self, center, reach, count, seed, front=None, only=None):
        """Places on the surface near a point, denser towards it."""
        r = np.random.default_rng(seed)
        idx = np.asarray(self.tree.query_ball_point(center, reach), int)
        if only is not None:
            idx = idx[only.ravel()[self.pick[idx]] > .5]
        if front is not None:
            idx = idx[(self.normals_at(self.pick[idx]) @ np.asarray(front, np.float32)) > .15]
        if not len(idx):
            return np.zeros((0, 3))
        places = self.p.reshape(-1, 3)[self.pick[idx]]
        d = np.linalg.norm(places - center, axis=1) / reach
        w = (1 - d) ** 1.6 + .02
        return places[r.choice(len(idx), min(count, len(idx)), replace=False, p=w / w.sum())]

    # -------------------------------------------------------------- slopes
    def slope(self, h):
        """Height in pixels to the slopes of a tangent space normal, without steps where two islands touch."""
        dx, dy = np.zeros_like(h), np.zeros_like(h)
        dx[:, 1:-1] = np.where(self.lab[:, 2:] == self.lab[:, :-2], (h[:, 2:] - h[:, :-2]) * .5, 0)
        dy[1:-1] = np.where(self.lab[2:] == self.lab[:-2], (h[2:] - h[:-2]) * .5, 0)
        return -dx, dy

    def far(self, at, squash=(1, 1, 1)):
        """How far every pixel is from a place, in metres."""
        d = np.zeros((S, S), F)
        for a, o, k in zip((self.x, self.y, self.z), at, squash):
            d += ((a - F(o)) / F(k)) ** 2
        return np.sqrt(d, out=d)

    def within(self, a, mask, s):
        """Blur that does not reach over the rim of a mask."""
        w = mask.astype(np.float32)
        return blur(a * w, s) / np.maximum(blur(w, s), 1e-3)


def sheet(seed, nx, ny, n=1024, beta=1.0):
    """A wrapping square of noise 0..1 with nx, ny waves along its edges; stretched if they differ."""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((n, n)))
    kx, ky = np.meshgrid(np.fft.fftfreq(n) * n / nx, np.fft.fftfreq(n) * n / ny)
    k = np.sqrt(kx * kx + ky * ky)
    amp = np.where(k < .35, 0, np.minimum(1, 1 / np.maximum(k, 1e-3)) ** (1 + beta))
    v = np.fft.ifft2(f * amp).real.astype(np.float32)
    lo, hi = np.percentile(v, (1, 99)).astype(F)
    return clip((v - lo) / (hi - lo))


def look(tile, size, u, v):
    """A wrapping square of noise laid over the clothes; size in metres."""
    n = tile.shape[0]
    at = lambda a: (np.asarray(a, F) * F(n / size)) % F(n)
    return cv2.remap(np.pad(tile, ((0, 2), (0, 2)), mode="wrap"), at(u), at(v), cv2.INTER_LINEAR)


def ridge(a):
    return 1 - np.abs(a * 2 - 1)


def grow(starts, seed, width, reach, turn=16, often=.10, step_px=5, allowed=None):
    """Branching vessels in the plane of the atlas. starts = (x, y, degrees); returns 0..1."""
    r = np.random.default_rng(seed)
    big = np.zeros((S * 2, S * 2), np.uint8)
    def go(x, y, a, left, w, depth):
        pts = [(x, y)]
        bend = 0.0
        while left > 0:
            bend = bend * .75 + r.normal(0, turn * .5)
            a += bend
            x, y = x + step_px * np.cos(np.radians(a)), y + step_px * np.sin(np.radians(a))
            if not (0 <= x < S and 0 <= y < S) or allowed is not None and not allowed[int(y), int(x)]:
                break
            pts.append((x, y))
            left -= step_px
            if depth < 4 and r.random() < often:
                side = r.choice((-1, 1))
                go(x, y, a + side * r.uniform(22, 55), left * r.uniform(.35, .75), w * .68, depth + 1)
                a -= side * r.uniform(4, 14)
                w *= .93
        if len(pts) > 1:
            q = np.round(np.array(pts) * 2 * 8).astype(np.int32)
            n = len(q)
            for part in range(3):                                         # thinner towards the end
                s = q[max(n * part // 3 - 1, 0):n * (part + 1) // 3 + 1]
                if len(s) > 1:
                    cv2.polylines(big, [s.reshape(-1, 1, 2)], False, 255, max(1, int(round(w * 2 * (1 - part * .28)))), cv2.LINE_AA, 3)
    for x, y, a in starts:
        go(x, y, a, reach * r.uniform(.7, 1.1), width, 0)
    return cv2.resize(big, (S, S), interpolation=cv2.INTER_AREA).astype(np.float32) / 255


# ------------------------------------------------------------------ wounds
class Wound:
    """One hole in the skin: f is 1 in its middle, 0 at its edge, below 0 outside. Kept only where there is something of it."""

    def __init__(self, c, f, seed, along=0.0, deep=1.0):
        self.deep, along = deep, float(along)
        w = self.w = window(clip(f + 1.6)) or np.s_[0:1, 0:1]            # a trouser leg over the shin: no wound at all
        self.f = f[w].astype(F)
        x, y = XX[w] * np.cos(along) + YY[w] * np.sin(along), -XX[w] * np.sin(along) + YY[w] * np.cos(along)
        self.fibre = look(sheet(seed, 26, 90), 1024, x, y)
        self.f += .30 * (self.fibre - .5) * (self.f > -.6)                       # its edge is torn along the fibres
        self.halo = step(-1.5, -.05, self.f) * (self.f < .05)
        self.lip = band(self.f, -.10, .05, .05)
        self.fat = band(self.f, .03, .16, .04)
        self.meat = step(.02, .12, self.f)
        self.pit = step(.35, .95, self.f)

    def full(self, what, rest=0.0):
        """One of the masks at the size of the atlas."""
        out = np.full((S, S), rest, F)
        out[self.w] = what
        return out

    def height(self):
        return 1.5 * self.lip * (.35 + self.fibre) - self.deep * (4.2 * step(.0, .22, self.f) + 3.0 * self.pit) + 3.4 * self.meat * (self.fibre - .5)

    def paint(self, c, fresh=1.0):
        """fresh 1 = open and wet, 0 = days old. In place."""
        part = c[self.w]
        tint(part, (.62, .44, .47), .75 * self.halo)
        mix(part, rgb("#8E7A66") * F(1 - .2 * (1 - fresh)), .60 * self.lip * self.fibre)
        red = np.broadcast_to(rgb("#4A2018") * F(1 - fresh) + rgb("#6E1814") * F(fresh), part.shape).copy()
        mix(red, rgb("#240908"), step(.30, .72, self.fibre))
        mix(red, rgb("#8C4A3C"), .4 * step(.76, .92, self.fibre) * F(fresh))
        mix(part, red, self.meat)
        mix(part, rgb("#A08054") * F(.6 + .4 * fresh), .55 * self.fat * step(.35, .65, self.fibre))
        mix(part, rgb("#1E0706"), .85 * self.pit)
        return c


# ------------------------------------------------------------------ one body
FACES = {
    # Where the face is torn (offsets in millimetres from the middle of the mouth, x to the right of the picture), which cheek has sunk
    # most, brows, stubble. gash = (dx, dy, half length, half width, degrees).
    "Male_Adult_01": dict(tear=(27, -5, 17, 9, -28), gash=(-24, -83, 17, 4.5, 14), sore=((38, -44, 7), (-41, 8, 5), (30, -70, 4)), stubble=.55, brow=1.0),
    "Male_Adult_05": dict(tear=(-25, -8, 19, 11, 34), gash=(20, -74, 14, 5, -30), sore=((-40, -50, 6), (36, -8, 8), (8, -92, 5)), stubble=1.0, brow=1.1),
    "Female_Adult_01": dict(tear=(22, 3, 15, 7, 20), gash=(-35, -30, 20, 6, 62), sore=((33, -48, 5), (-20, -84, 5)), stubble=0, brow=.9),
    "Female_Adult_05": dict(tear=(-22, -2, 16, 8, -16), gash=(33, -34, 22, 6.5, -58), sore=((-36, -46, 6), (14, -84, 4)), stubble=0, brow=.9),
}
# Tone of the dead skin for the outfits A, B, C: pale, second tone, blotches
TONES = ((rgb("#9C9B86"), rgb("#7C8674"), rgb("#6A4A58")), (rgb("#93898C"), rgb("#74737C"), rgb("#58384C")), (rgb("#A69E80"), rgb("#86856C"), rgb("#6C4C42")))


def paint_body(name, out, only="ABC", guest=None):
    """guest: a special zombie that wears this body, see zombie_special.py. It has one outfit, "A", and hands on the maps itself."""
    t0 = time.time()
    def say(what):
        print(f"  {time.time() - t0:5.1f} s  {what}  ({memory()[0]} MB now, {memory()[1]} at most)", flush=True)
    c, K = Canvas(name), Shelf()
    say("canvas")
    info, look_, k = c.info, guest.face if guest else FACES[name], c.scale
    seed = info["seed"]
    if guest:
        seed += guest.seed
        c.vol = zo.Space(seed * 7 + 1)
        guest.meet(c)
    p, x, y, z = c.p, c.x, c.y, c.z
    skin, cloth, hair = c.skin, c.cloth, c.hair
    joint = c.joint
    K.grey = guest.grey if guest else c.clean @ LUMA
    if guest:
        del guest.grey
    is_skin = skin > .5
    # -------------------------------------------------------------- noise everybody uses
    K.wide, K.mid, K.small, K.tiny = c.cloud(.26), c.cloud(.075), c.cloud(.026), c.cloud(.009, 2)
    K.fine, K.pore = c.grain(seed + 1, 220, 2), c.grain(seed + 2, 620, 1)
    say("noise")

    # -------------------------------------------------------------- the face, in pixels of its picture
    (ex0, ey0), (ex1, ey1) = info["eyes"]
    mx, my = info["mouth"]
    nx, ny = info["nose"]
    ex, ey = (ex0 + ex1) / 2, (ey0 + ey1) / 2
    mm = 2.0 * k
    face_island = c.lab == c.lab[my, mx]
    def ell(px, py, rx, ry, a=0.0):
        co, si, dx, dy = F(np.cos(a)), F(np.sin(a)), XX - F(px), YY - F(py)
        return np.sqrt(((dx * co + dy * si) / F(rx)) ** 2 + ((dy * co - dx * si) / F(ry)) ** 2)
    K.in_face = face_island * step(1.0, .8, ell(ex, (ey + my) / 2 + 10 * k, 250 * k, 230 * k))
    K.rag = (K.small - .5) * .55 + (K.fine - .5) * .45

    # -------------------------------------------------------------- skin: what the light and the camera saw of its relief
    body = is_skin & ~c.cards
    K.soft = c.within(K.grey, body, 9)
    wideg = c.within(K.grey, body, 34)
    K.detail = clip(K.grey / np.maximum(K.soft, .03), .55, 1.5)                  # pores, hairs, creases
    K.form = clip(K.soft / np.maximum(wideg, .03), .62, 1.3)                   # nose, lips, knuckles
    del wideg
    K.dist = np.clip((np.abs(x) - .30) / .32, 0, 1) * (z > .8)                # down the arm
    K.low = step(.62, .10, z)                                                 # down the leg
    K.hands = np.zeros((S, S), np.float32)
    for s_, side in (("L", 1), ("R", -1)):
        a, b = joint[f"{s_} Forearm"], joint[f"{s_} Hand"]
        d = (b - a) / np.linalg.norm(b - a)
        K.hands = np.maximum(K.hands, step(-.015, .035, (p - b) @ d) * (x * side > .3))
    K.tips = np.zeros((S, S), np.float32)
    for s_, side in (("L", 1), ("R", -1)):
        a, b = joint[f"{s_} Forearm"], joint[f"{s_} Hand"]
        d = (b - a) / np.linalg.norm(b - a)
        K.tips = np.maximum(K.tips, step(.085, .165, (p - b) @ d) * (x * side > .3))

    # vessels: temples, cheeks, neck, chest, arms, back of the hands, shins
    allowed = body & ~c.mouth & ~c.eyeball
    starts = []
    jaw = c.lips
    for sx in (-1, 1):
        for (ax, ay, az), way in (((.066 * sx, -.055, jaw[2] + .125), 95 if sx > 0 else 85), ((.072 * sx, -.03, jaw[2] + .10), 60 if sx > 0 else 120), ((.052 * sx, .0, jaw[2] - .075), -90 - 12 * sx),
                                  ((.05 * sx, -.03, jaw[2] - .11), -84 + 20 * sx), ((.034 * sx, -.045, jaw[2] - .13), -95)):
            starts.append((*c.at(ax, y[my, mx] * .6 + ay, az), way * (1 if way > 0 else 1)))
    face_veins = grow(starts, seed + 5, 1.5 * k, 210 * k, allowed=allowed, often=.13)
    limbs = []
    r = np.random.default_rng(seed + 6)
    for l in np.unique(c.lab[body & ~face_island & (c.rim > 14)]):
        m = (c.lab == l) & (c.rim > 14) & body
        if m.sum() < 9000:
            continue
        yy, xx = np.nonzero(m)
        gz = c.within(z, c.lab == l, 5)
        for i in r.integers(0, len(yy), max(3, int(m.sum() / 9000))):
            px, py = xx[i], yy[i]
            gx, gy = gz[py, min(px + 4, S - 1)] - gz[py, max(px - 4, 0)], gz[min(py + 4, S - 1), px] - gz[max(py - 4, 0), px]
            limbs.append((px, py, np.degrees(np.arctan2(gy, gx)) + r.choice((0, 180)) + r.normal(0, 18)))
    limb_veins = grow(limbs, seed + 7, 1.7, 260, allowed=allowed, often=.09)
    veins = np.maximum(face_veins, limb_veins)
    K.vein_deep, K.vein_soft = blur(veins, 1.1), clip(blur(veins, 5) * 2.2)
    del veins, face_veins, limb_veins, allowed
    say("vessels")

    # the marbled net of standing blood, thickest where it sank to: hands and feet
    K.net = step(.60, .97, ridge(blur(K.mid * .6 + K.small * .4, 1.5))) * step(.30, .62, K.wide)
    K.livid = clip(.18 + .75 * np.maximum(K.dist, K.low) + .35 * step(.55, .8, K.wide))

    # -------------------------------------------------------------- wounds, the same places in every outfit
    wounds = {}
    tx, ty, tw, th, ta = look_["tear"]
    f = 1 - ell(mx + tx * mm, my + ty * mm, tw * mm, th * mm, np.radians(ta)) - K.rag * .85
    wounds["tear"] = Wound(c, np.where(face_island, f, -9), seed + 11, np.radians(ta), .8)
    gx_, gy_, gw, gh, ga = look_["gash"]
    f = 1 - ell(mx + gx_ * mm, my + gy_ * mm, gw * mm, gh * mm, np.radians(ga)) - K.rag * .9
    wounds["gash"] = Wound(c, np.where(face_island, f, -9), seed + 12, np.radians(ga), .7)
    def hole(at, radius, s, squash=(1, 1, 1), ragged=1.0, deep=1.0, mask=None):
        f = 1 - c.far(at, squash) / F(radius) - K.rag * ragged
        f = np.where((c.skin > .4) & ~c.mouth & ~c.eyeball & ~c.cards if mask is None else mask, f, -9)
        return Wound(c, f.astype(np.float32), s, r.uniform(0, 3.1), deep)
    neck_side = 1 if seed % 2 else -1
    base = joint["Neck"]
    at = c.p[c.at(.062 * neck_side, base[1] - .030, base[2] + .012)[::-1]]
    wounds["neck"] = hole(at, .026, seed + 13, (1.0, 1.0, .82), 1.0, 1.1)
    arm_at = {}
    for s_, share, rad, key in (("L", .52, .024, "armL"), ("R", .30, .030, "armR"), ("L", 1.22, .015, "handL")):
        a, b = joint[f"{s_} Forearm"], joint[f"{s_} Hand"]
        q = a + (b - a) * share + np.array((0, -.045, .03))
        at = c.p[c.at(*q)[::-1]]
        arm_at[key] = at
        wounds[key] = hole(at, rad, seed + 14 + len(arm_at), (1, 1, 1), .95, .9)
    leg_at = c.p[c.at(joint["R Calf"][0] - .01, joint["R Calf"][1] - .08, .33)[::-1]]
    wounds["shin"] = hole(leg_at, .022, seed + 19, (.8, 1, 1.7), .9, .8)
    say("wounds")
    K.sores = np.zeros((S, S), np.float32)
    for dx, dy, rad in look_["sore"]:
        K.sores = np.maximum(K.sores, step(1.0, .55, ell(mx + dx * mm, my + dy * mm, rad * mm, rad * mm * .7, rad) + K.rag * 1.9 + 1.1 * (K.tiny - .5)) * face_island)
    for at in (c.pts[r.choice(np.flatnonzero((skin.ravel()[c.pick] > .6) & ~face_island.ravel()[c.pick]), 16, replace=False)]):
        K.sores = np.maximum(K.sores, step(1.0, .5, c.far(at) / F(r.uniform(.004, .011)) + K.rag * 1.7) * body)

    # -------------------------------------------------------------- features of the face
    K.socket = np.zeros((S, S), np.float32)
    K.lid = np.zeros((S, S), np.float32)
    K.bag = np.zeros((S, S), np.float32)
    for (ux, uy) in info["eyes"]:
        K.socket = np.maximum(K.socket, step(1.25, .30, ell(ux, uy + 5 * k, 58 * k, 41 * k) + K.rag * .30))
        e = ell(ux, uy, 27 * k, 13 * k)
        K.lid = np.maximum(K.lid, step(1.75, 1.05, e))
        K.bag = np.maximum(K.bag, band(ell(ux, uy + 3 * k, 40 * k, 33 * k), .82, 1.05, .10) * (YY > uy + 9 * k))
    K.lips = step(1.12, .80, ell(mx, my + 2 * k, 46 * k, 20 * k) + K.rag * .18)
    K.gape = step(1.0, .35, ell(mx, my, 47 * k, 4.0 * k))
    K.nostril = np.maximum(step(1.1, .5, ell(nx - 11 * k, my - 46 * k, 10 * k, 6 * k)), step(1.1, .5, ell(nx + 11 * k, my - 46 * k, 10 * k, 6 * k)))
    K.nose = step(1.1, .3, ell(nx, my - 56 * k, 24 * k, 26 * k) + K.rag * .5)
    K.cheeks = np.maximum(step(1.2, .1, ell(mx - 86 * k, my - 40 * k, 44 * k, 62 * k, .25)), step(1.2, .1, ell(mx + 86 * k, my - 40 * k, 44 * k, 62 * k, -.25)))
    K.temples = np.maximum(step(1.2, .1, ell(ex0 - 62 * k, ey - 40 * k, 30 * k, 44 * k)), step(1.2, .1, ell(ex1 + 62 * k, ey - 40 * k, 30 * k, 44 * k)))
    K.beard = face_island * step(1.0, .72, ell(mx, my + 18 * k, 118 * k, 78 * k)) * (1 - K.lips) * step(-40 * k, -20 * k, YY - my) * skin
    K.brow = np.zeros((S, S), np.float32)
    for sx, (ux, uy) in zip((-1, 1), info["eyes"]):
        # Drawn anew, lower and heavier than those of the person who was scanned: one hair after the other.
        h = np.zeros((S * 2, S * 2), np.uint8)
        for i in range(105):
            t = r.beta(1.5, 1.4)
            bx, by = ux + sx * (-31 + 64 * t) * k, uy - (25 + 9 * np.sin(np.pi * min(t * 1.25, 1)) - 9 * t) * k + r.normal(0, 2.6 * (1 - .5 * t)) * k
            a = np.radians((-62 + 58 * t) + r.normal(0, 11))
            L = r.uniform(7, 13) * k
            q = np.round(np.array(((bx, by), (bx + sx * np.cos(a) * L, by + np.sin(a) * L))) * 2 * 8).astype(np.int32)
            cv2.line(h, tuple(int(v) for v in q[0]), tuple(int(v) for v in q[1]), 255, 1, cv2.LINE_AA, 3)
        K.brow = np.maximum(K.brow, cv2.resize(h, (S, S), interpolation=cv2.INTER_AREA).astype(np.float32) / 255)
    K.brow = clip(K.brow * 1.3) * look_["brow"] * face_island
    K.old_brow = np.zeros((S, S), np.float32)
    for (ux, uy) in info["eyes"]:
        K.old_brow = np.maximum(K.old_brow, step(1.15, .8, ell(ux, uy - 30 * k, 46 * k, 19 * k)))
    # furrows: forehead, between the brows, beside the eyes, from the nose to the corners of the mouth and down to the chin
    furrow = np.zeros((S * 2, S * 2), np.uint8)
    rf = np.random.default_rng(seed + 9)
    def line(pts, w):
        pts = np.asarray(pts, np.float64) + rf.normal(0, 1.4 * k, (len(pts), 2))
        t = np.linspace(0, len(pts) - 1, 24)
        q = np.stack([ndimage.spline_filter1d(pts[:, i], order=min(3, len(pts) - 1)) for i in (0, 1)], 1)
        q = np.stack([ndimage.map_coordinates(q[:, i], [t], order=min(3, len(pts) - 1), prefilter=False, mode="nearest") for i in (0, 1)], 1)
        q = np.round(q * 16).astype(np.int32)
        for a, b, part in ((0, 24, .45), (3, 21, .75), (7, 17, 1.0)):
            cv2.polylines(furrow, [q[a:b].reshape(-1, 1, 2)], False, int(255 * part), max(1, int(round(w * 2 * k * (1.4 - part * .4)))), cv2.LINE_AA, 3)
    for i in range(3):
        fy = ey - (62 + 21 * i) * k
        line([(ex + dx * k, fy + (5 - .0011 * dx * dx + rf.normal(0, 2)) * k) for dx in (-70 + 9 * i, -35, 0, 35, 70 - 9 * i)], 1.5)
    for sx_, (ux, uy) in zip((-1, 1), info["eyes"]):
        line([(ex + sx_ * 9 * k, ey - 34 * k), (ex + sx_ * 7 * k, ey - 20 * k), (ex + sx_ * 10 * k, ey - 6 * k)], 1.7)
        for j in range(3):
            line([(ux + sx_ * (38 + 2 * j) * k, uy + (-7 + 8 * j) * k), (ux + sx_ * 50 * k, uy + (-13 + 13 * j) * k), (ux + sx_ * 60 * k, uy + (-17 + 19 * j) * k)], 1.1)
        line([(ux - sx_ * 28 * k, uy + 15 * k), (ux - sx_ * 8 * k, uy + 29 * k), (ux + sx_ * 18 * k, uy + 27 * k), (ux + sx_ * 34 * k, uy + 15 * k)], 1.6)
        line([(nx + sx_ * 23 * k, my - 60 * k), (mx + sx_ * 42 * k, my - 36 * k), (mx + sx_ * 58 * k, my - 8 * k), (mx + sx_ * 60 * k, my + 14 * k)], 2.4)
        line([(mx + sx_ * 47 * k, my + 5 * k), (mx + sx_ * 52 * k, my + 24 * k), (mx + sx_ * 45 * k, my + 44 * k)], 1.3)
    furrow_ = cv2.resize(furrow, (S, S), interpolation=cv2.INTER_AREA).astype(F) / 255 * face_island * (.25 + .75 * step(.22, .62, .6 * K.small + .4 * K.mid))
    K.furrow, K.furrow_soft = furrow_, blur(furrow_, 3.2 * k)
    del furrow_
    K.detail = 1 + (K.detail - 1) * (1 - .8 * K.old_brow)
    K.form = 1 + (K.form - 1) * (1 - .8 * K.old_brow)
    say("face")

    # -------------------------------------------------------------- blood: where it came from in each outfit
    chin = c.p[int(my + 52 * k), mx]
    front = c.pts[((cloth > .5) & (c.facing(1) < -.3) & (np.abs(x) < .05)).ravel()[c.pick]]
    under = front[np.argmin(np.abs(front[:, 2] - (base[2] - .075)) + .25 * np.abs(front[:, 0]) + .2 * (front[:, 1] - front[:, 1].min()))]
    bite = "L" if neck_side > 0 else "R"                                     # the side of the shoulder that was bitten
    plan = {
        # A has been eating: mouth, chin, chest, fingers. B was bitten in the neck: collar, shoulder, sleeve and that arm. C hardly bled: dirt and sweat.
        "A": dict(fresh=1.0, mouth=26, neck=0, arms=(), chest=(1.0, .075), hands={"L": .62, "R": 1.0}, face=1.0),
        "B": dict(fresh=.55, mouth=2, neck=26, arms=("arm" + bite,), chest=None, hands={bite: .55}, face=.22),
        "C": dict(fresh=0.0, mouth=0, neck=0, arms=("armR",), chest=None, hands={}, face=.12, old=True),
    }
    for letter, w in plan.items():
        w["open"] = {"A": ("gash", "tear"), "B": ("neck", "arm" + bite), "C": ()}[letter]
    use = dict(worn=1, dirt=1.0, sweat=.70, mud=1, dust=1, yarn=1)              # how much of it on the clothes
    if guest:
        plan = {"A": guest.plan(plan, bite)}
        use.update(guest.use)

    def bleed(letter):
        """Thickness of the blood on one outfit, 0..1: up to .3 a thin smear, above .5 a crust or a pool."""
        w, s = plan[letter], seed * 31 + ord(letter) * 101
        rr = np.random.default_rng(s)
        thick = np.zeros((S, S), F)
        def drops(pts, rad, v=None):
            np.maximum(thick, c.stamp(pts, rad, v), out=thick)
        # mouth: a film smeared round the lips, thick only in the corners, then down over the chin and the throat
        smear = step(1.0, .45, ell(mx + rr.uniform(-8, 8) * k, my + 12 * k, 54 * k, 33 * k) + K.rag * 1.7 - .12 * (K.fine - .5)) * face_island
        np.maximum(thick, smear * (.20 + .55 * step(.45, .85, K.small) + .30 * K.lips) * w["face"], out=thick)
        if w["mouth"]:
            lower = np.array([c.p[int(my + rr.uniform(4, 22) * k), int(mx + rr.uniform(-38, 38) * k)] for _ in range(w["mouth"])])
            drops(*c.run(lower, s + 1, (.02, .13), (.0008, .0024)))
        for key, n in (("tear", 6), ("gash", 6)):
            q = np.flatnonzero(wounds[key].full(band(wounds[key].f, .0, .5)).ravel()[c.pick] > .5)
            if len(q) and key in w["open"]:
                drops(*c.run(c.pts[rr.choice(q, n)], s + 2 + n, (.015, .09), (.0007, .0017)))
        # what fell from the chin onto the chest
        if w["chest"]:
            fall, off = under[2] + .01 - z, np.abs(x - under[0] - F(rr.uniform(-.012, .012)) - .010 * (K.wide - .5))
            streak = .62 * look(sheet(s + 40, 34, 4), .50, c.u, c.v) + .38 * look(sheet(s + 41, 80, 12), .50, c.u, c.v)
            bib = 1.02 - fall / .20 - (off / .058) ** 1.6 + 1.5 * (streak - .5) + .35 * (K.mid - .5) - .8 * step(.0, -.03, fall)
            bib = step(.10, .62, bib) * is_cloth * (c.facing(1) < .15) * (fall < .30)
            np.maximum(thick, bib * (.42 + .58 * step(.25, .75, .5 * K.small + .5 * streak)), out=thick)
            q = c.around(under + (0, -.02, -.06), .060, 6, s + 4, (0, -1, .2), cloth)
            drops(*c.run(q, s + 5, (.08, .30), (.0010, .0034), .34, .0016, .9))
            q = c.around(under + (0, -.05, -.05), .20, 190, s + 3, (0, -1, .2), cloth)
            drops(q, rr.pareto(2.1, len(q)).clip(0, 6) * .0009 + .0007)
        # wounds of the arms
        for key in w["arms"]:
            wo = wounds[key]
            q = np.flatnonzero(wo.full((wo.f > .02) & (wo.f < .6)).ravel()[c.pick] > .5)
            if not len(q):
                continue
            pts = c.pts[rr.choice(q, 11)]
            old_ = w.get("old", False)
            drops(*c.run(pts, s + 7 + len(key), (.02, .07) if old_ else (.05, .22), (.0008, .0018) if old_ else (.0010, .0028), .4))
            thick[wo.w] = np.maximum(thick[wo.w], step(-.40, .15, wo.f + K.rag[wo.w] * .7) * (.35 + .5 * K.small[wo.w]))
            q = c.around(pts.mean(0), .10, 40, s + 9 + len(key))
            drops(q, rr.gamma(1.4, .0009, len(q)) + .0005)
        if w["neck"]:
            # out of the neck, over the collar, through the cloth of the shoulder and the sleeve, then down the arm
            a, b = c.p[c.at(.066 * neck_side, base[1] - .02, base[2] + .01)[::-1]], joint[bite + " UpperArm"] + np.array((0, 0, .045), F)
            t, d = np.zeros((S, S), F), np.zeros((S, S), F)
            for i, q in enumerate((x, y, z)):
                t += (q - a[i]) * F((b - a)[i] / ((b - a) @ (b - a)))
            t = clip(t)
            for i, q in enumerate((x, y, z)):
                d += (q - a[i] - t * F((b - a)[i])) ** 2
            d = np.sqrt(d)
            soaked = step(1.05, .45, d / .088 + K.rag * 1.3 + .8 * (K.wide - .5) + .35 * t) * (x * neck_side > -.03)
            np.maximum(thick, soaked * (.40 + .60 * step(.25, .7, K.mid)), out=thick)
            q = np.flatnonzero(((soaked > .3) & (soaked < .8) & (cloth > .5)).ravel()[c.pick])
            if len(q):
                drops(*c.run(c.pts[rr.choice(q, 34)], s + 21, (.05, .26), (.0014, .0044), .28, .0016, .85))
            q = np.flatnonzero((c.arm & (c.s > .12) & (c.s < .30) & (skin > .5) & (x * neck_side > 0)).ravel()[c.pick])
            if len(q):
                q = q[np.argsort(-c.pts[q][:, 2])[:len(q) // 3]]
                drops(*c.run(c.pts[rr.choice(q, 15)], s + 22, (.10, .42), (.0010, .0028), .35))
            wo = wounds["neck"]
            q = np.flatnonzero(wo.full((wo.f > .02) & (wo.f < .6)).ravel()[c.pick] > .5)
            if len(q):
                drops(*c.run(c.pts[rr.choice(q, w["neck"])], s + 23, (.03, .12), (.0010, .0030), .35))
        # any other source: (place seen from the lips, how many, length, thickness)
        for i, (at, n, length, radius) in enumerate(w.get("springs", ())):
            q = c.around(c.p[c.at(*(c.lips + np.array(at, F)))[::-1]], .014, n, s + 31 + i, only=skin)
            drops(*c.run(q, s + 41 + i, length, radius, .4))
        # fingers that have been in it: in patches, the skin still shows
        for hand, much in w["hands"].items():
            side = x * (1 if hand == "L" else -1) > 0
            wet = step(.50, .70, .50 * K.small + .28 * K.mid + .22 * K.tiny + .20 * K.tips - .16 + .10 * (much - .6)) * K.hands * side
            np.maximum(thick, wet * much * (.18 + .80 * step(.35, .8, K.small)), out=thick)
        # cloth drinks: soft rims, no thick drops
        drunk = step(.10, .72, blur(thick, 2.6) + .20 * (K.fine - .5) * (thick > .02)) * .85
        return clip(np.where(is_cloth, drunk, thick))

    # -------------------------------------------------------------- height, in pixels
    h = np.zeros((S, S), np.float32)
    # skin
    K.relief = clip(blur(K.grey, .7) - K.soft, -.10, .10)
    h += body * (K.relief * 24 * (1 - .8 * K.old_brow) * (1 - .45 * K.beard) + .55 * (K.pore - .5) + .8 * (K.fine - .5) + 1.2 * (K.tiny - .5) + 1.1 * K.vein_deep)
    wrinkle = look(sheet(seed + 21, 30, 110), .22, np.arctan2(x, -(y - base[1])) * .06, z)
    throat = body * step(base[2] + .06, base[2] + .02, z) * (z > base[2] - .09) * (np.abs(x) < .09)
    h += throat * 2.2 * (step(.55, .95, ridge(wrinkle)))
    h += K.in_face * (-13.0 * k * K.cheeks - 7.0 * k * K.temples) * skin
    h += K.in_face * (-5.0 * k * clip(K.socket - K.lid) + 1.6 * K.bag * k)
    del K.soft, wrinkle, throat
    K.cracks = ridge(c.grain(seed + 22, 170, 2))
    h -= K.lips * .7 * step(.80, .97, ridge(look(sheet(seed + 23, 200, 40), 1, XX / 1024, YY / 1024)))
    h -= K.sores * 1.6 * step(.3, .9, K.sores) - 1.0 * band(K.sores, .08, .5, .1)
    h -= 2.6 * blur(K.furrow, 1.0) + 3.4 * K.furrow_soft
    h += .7 * blur(K.brow, .6)
    for wo in wounds.values():
        h[wo.w] += wo.height()
    say("relief of the skin")

    # clothes
    is_cloth = cloth > .5
    garments = {g: (np.isin(c.lab, v) & is_cloth) for g, v in zo.PARTS[name].items()}
    legs, shoes = garments["legs"], garments["shoes"]
    upper = is_cloth & ~legs & ~shoes
    stripes = 15 if name == "Male_Adult_01" else 0
    lum = K.grey
    if stripes:
        ker = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (stripes, stripes))
        lum = np.where(upper, blur(cv2.morphologyEx(K.grey, cv2.MORPH_CLOSE, ker), 1.6), K.grey)
    if name == "Female_Adult_05":
        lum = np.where(upper, blur(cv2.medianBlur((clip(K.grey) * 255).astype(np.uint8), 17), 2).astype(np.float32) / 255, K.grey)
    near_, far = c.within(lum, is_cloth, 2.4), c.within(lum, is_cloth, 15)
    K.crease = clip(np.log(np.maximum(near_, .02) / np.maximum(far, .02)), -.6, .6)
    h += is_cloth * ~shoes * (K.crease * np.where(upper, F(4), F(6)) + 17 * clip(np.log(np.maximum(c.within(lum, is_cloth, 6), .02) / np.maximum(c.within(lum, is_cloth, 34), .02)), -.5, .5))
    del near_, far, lum
    # cloth pushed together: across the limb, where it bends or hangs over the belt
    fold_a = ridge(look(sheet(seed + 31, 5, 15), .50, c.u + .02 * (K.mid - .5), c.v + .03 * (K.wide - .5)))
    fold_b = ridge(look(sheet(seed + 32, 3, 9), .50, c.u, c.v + .05 * (K.mid - .5)))
    bend = np.zeros((S, S), np.float32)
    knee, hip, ankle = joint["L Calf"][2], joint["L Thigh"][2], joint["L Foot"][2]
    shorts = not (legs & (z > .25) & (z < .38)).any()
    bend += legs * ((0 if shorts else 1.0) * np.exp(-((z - knee) / .075) ** 2) + .9 * np.exp(-((z - hip + .01) / .07) ** 2) * (np.abs(x) < .12) + .9 * np.exp(-((z - ankle - .05) / .06) ** 2))
    elbow = np.linalg.norm(joint["L Forearm"] - joint["L UpperArm"])
    bend += upper * c.arm * (1.0 * np.exp(-((c.s - elbow) / .06) ** 2) + .8 * np.exp(-((c.s - .03) / .05) ** 2) + .7 * step(elbow + .14, elbow + .24, c.s))
    waist = z[upper & ~c.arm].min() if (upper & ~c.arm).any() else 1
    bend += upper * ~c.arm * (.24 * np.exp(-((z - waist - .08) / .09) ** 2) + .6 * np.exp(-(((np.abs(x) - .17) / .05) ** 2 + ((z - 1.27) / .10) ** 2)))
    h += clip(bend) * (2.6 * step(.30, 1.0, fold_a) + 6.5 * step(.2, 1.0, fold_b) - 4.0)
    if shorts:
        hang = ridge(look(sheet(seed + 35, 11, 2), .50, c.u + .012 * (K.mid - .5), c.v))
        h += legs * step(knee + .22, knee + .02, z) * (8.0 * step(.15, 1.0, hang) - 4.0)
        del hang
    del bend, fold_a, fold_b
    K.yarn = look(sheet(seed + 33, 260, 14), .5, c.u, c.v) * .5 + look(sheet(seed + 34, 14, 260), .5, c.u, c.v) * .5
    h += is_cloth * ~shoes * (.8 * (K.yarn - .5) + .35 * (K.pore - .5))
    # stitches beside the rim of every cut piece, and its frayed edge
    gy, gx = np.gradient(blur(c.rim, 2))
    ln = np.maximum(np.hypot(gx, gy), 1e-3)
    along = (-gy * XX + gx * YY) / ln
    seam_at = 6.5
    sew = band(c.rim, seam_at - 1.2, seam_at + 1.2, .6) * is_cloth * ~shoes
    dash = step(-.2, .5, np.sin(along * .85))
    h += 1.5 * step(9, 2, c.rim) * is_cloth * ~shoes - 1.4 * sew + 2.2 * sew * dash
    del gy, gx, ln, along, sew, dash
    say("relief of the clothes")

    # -------------------------------------------------------------- the outfits
    # keep the garments, leave the old way of soiling them
    zo.paint = lambda b, layers, s, **dirt: [(m, pack(a), pack(np.asarray(fold, F))) for m, a, fold in layers]
    sets = {} if guest else dict(zip("BC", zo.MAKERS[name](c)))
    del c.leg_u, c.part
    K.mud_noise, K.dust_noise = c.cloud(.045, 3), c.cloud(.13, 3)
    foot = c.pts[c.pts[:, 2] < .50]
    q = foot[r.choice(len(foot), 900, p=(lambda w: w / w.sum())((.52 - foot[:, 2]) ** 2.4))]
    K.splash = c.stamp(q, r.gamma(1.5, .0016, len(q)) + .001)
    K.warp = c.cloud(.05, 2)
    del foot

    def clothes(letter):
        """The clothes of one outfit: threadbare, dirty, sweated through."""
        col = c.clean
        if letter == "A":
            keep = (col @ LUMA)[..., None]
            col -= keep
            col *= F(.80)
            col += keep
        for mask, picture, fold in sets.pop(letter, ()):
            part = unpack(picture)
            part *= (clip(unpack(fold), .3, 1.6) ** .62)[..., None]           # the normal map does the rest now
            np.copyto(col, part, where=np.asarray(mask, bool)[..., None])
        if guest:
            guest.dress(col)
        # worn: threadbare and bleached on shoulders, knees, seat and on every raised fold
        high = step(.25, .9, c.facing(2)) * upper + legs * (np.exp(-((z - knee) / .09) ** 2) * (y < .02) + .7 * np.exp(-((z - hip) / .10) ** 2) * (y > .03))
        rub = clip(.55 * high * (.4 + .9 * K.mid) + .9 * step(.10, .34, K.crease) + .55 * step(5, 1.5, c.rim) * (.3 + K.fine)) * is_cloth * ~shoes
        rub *= F(.62 * use["worn"])
        for q in strips(window(rub)):
            part = col[q]
            pale = clip((part @ LUMA)[..., None] * F(1.18) + F(.075)) * np.array((.72, .985 * .72, .95 * .72), F) + part * F(.28)
            part += (pale - part) * rub[q][..., None]
        del rub
        col *= (1 + is_cloth * use["yarn"] * (.13 * (K.yarn - .5) + .10 * (K.fine - .5) + .05 * (K.pore - .5)))[..., None]
        # old dirt in the cloth: greasy, soft, everywhere a little; darker in the folds and where hands and ground reach
        reach_ = clip(.30 + .55 * step(.75, .10, z) * legs + .35 * c.arm * step(.25, .55, c.s) + .25 * step(1.15, .92, z) * upper)
        dirt = clip((1.35 if letter == "C" else 1.0) * step(.38, .92, .45 * K.wide + .35 * K.dust_noise + .20 * K.small + .16 * (letter == "C")) * (.35 + reach_) + .45 * step(-.04, -.30, K.crease))
        tint(col, (.56, .50, .41), is_cloth * .84 * clip(dirt * use["dirt"]))
        dust = step(.55, .9, K.dust_noise * .6 + K.mid * .4) * clip(high + legs * step(.75, .45, z))
        mix(col, rgb("#8A7C66"), is_cloth * .34 * dust * use["dust"])
        del reach_, dirt, dust, high
        # sweat under the arms, round the neck and down the back, with a pale line of salt
        sweat = np.maximum(np.exp(-(((np.abs(x) - .185) / .055) ** 2 + ((z - 1.27) / .085) ** 2)), np.exp(-((x / .07) ** 2 + ((z - 1.36) / .10) ** 2)) * (y > .02)) + .9 * np.exp(-((z - base[2] + .07) / .035) ** 2) * (np.abs(x) < .12)
        sweat = sweat * upper + (K.warp - .5) * .55 + (K.wide - .5) * .25
        tint(col, (.64, .61, .53), upper * (.95 if letter == "C" else use["sweat"]) * step(.24, .78, sweat))
        salt = (upper * .30 * band(sweat, .24, .30, .04) * (use["sweat"] / .70)).astype(F)
        for q in strips(window(salt)):
            col[q] += (clip(col[q] * F(1.15) + F(.03)) - col[q]) * salt[q][..., None]
        return col

    def dead_skin(letter, tone, second, blotch):
        flesh = mix(np.broadcast_to(tone, (S, S, 3)).astype(np.float32), second, step(.25, .75, .6 * K.wide + .4 * K.mid))
        mix(flesh, blotch, .55 * K.net * (.25 + K.livid) + .40 * K.livid * step(.50, .85, .5 * K.mid + .5 * K.small))
        mix(flesh, rgb("#8F8A58"), .30 * step(.62, .9, 1 - .5 * K.wide - .5 * K.mid))
        flesh *= (K.form ** F(.9) * K.detail ** F(1.35))[..., None]
        for q in strips():
            flesh[q] += (rows(c.__dict__["_clean"], q) * np.array((.80, .78, .74), F) - flesh[q]) * F(.16)
        mix(flesh, rgb("#505660"), .34 * K.vein_soft)
        mix(flesh, rgb("#3A3048"), (.72 if letter == "C" else .60) * K.vein_deep)
        tint(flesh, (.52, .36, .42), clip(.85 * K.socket))
        mix(flesh, rgb("#6A2A26"), .62 * clip(K.lid) + .22 * K.bag)
        tint(flesh, (.70, .62, .64), .55 * np.maximum(K.cheeks, K.temples) * K.in_face)
        tint(flesh, (.55, .42, .44), .60 * K.nose * step(.35, .7, K.small + .2 * K.nose))
        tint(flesh, (.50, .40, .40), clip(look_.get("old", 1) * (.55 * K.furrow + .75 * K.furrow_soft)))
        rot = step(.50, .88, look(sheet(seed * 3 + ord(letter), 7, 7), .30, x + .02 * K.mid, z + .02 * K.small) + .22 * (K.small - .5) + .10 * (K.fine - .5)) * plan[letter].get("rot", {"A": .30, "B": .5, "C": .85}[letter])
        mix(flesh, rgb("#5B5844"), .62 * rot)                                 # patches that have turned, green with a purple rim
        mix(flesh, rgb("#54323E"), .30 * band(rot, .08, .45, .08))
        mix(flesh, rgb("#4A2B2E") * (.7 + .5 * K.detail)[..., None], .80 * K.lips)
        mix(flesh, rgb("#170807"), .9 * np.maximum(K.gape, K.nostril))
        if look_["stubble"]:
            dots = step(.60, .82, K.pore) * .55 + .35
            mix(flesh, look_.get("beard", rgb("#2A2725")), .62 * look_["stubble"] * K.beard * dots)
        mix(flesh, look_.get("browed", rgb("#141011")), .85 * K.brow)
        tint(flesh, (.46, .34, .36), .75 * K.tips * step(.2, .7, K.mid + .2))
        mix(flesh, rgb("#3A1512"), .75 * step(.35, .9, K.sores))
        mix(flesh, rgb("#8C5A4A"), .3 * band(K.sores, .10, .45, .1))
        grime = clip(step(.45, .95, .40 * K.mid + .35 * K.small + .25 * K.fine) * (.28 + .5 * K.hands + .45 * K.low) + .8 * step(-.015, -.07, K.relief) * (.35 + .65 * K.hands))
        mix(flesh, rgb("#3E3325"), .62 * grime)
        if guest:
            guest.flesh(flesh)
        return flesh

    def greasy(res, letter):
        """Hair: black, unwashed, in strands. In place."""
        strand = clip(K.grey / np.maximum(c.within(K.grey, hair > .5, 14), .02), .25, 2.6)
        locks = guest.locks if guest else np.array((.105, .088, .078), F) if letter != "B" else np.array((.125, .090, .066), F)
        strand **= F(1.5 if not info["dye"] else 2.2)
        dusty = .22 * step(.55, .9, K.dust_noise)
        for q in strips(window(hair)):
            tress = clip(locks * strand[q][..., None], .012, .42 + .2 * bool(guest))
            tress += (rgb("#5A5146") - tress) * dusty[q][..., None]
            res[q] += (tress - res[q]) * hair[q][..., None]

    def drench(res, blood, fresh):
        """Blood over everything: a thin film is a red glass, a thick one a dark crust or a pool; cloth has drunk it. In place."""
        film = rgb("#4E2618") * F(1 - fresh) + rgb("#6A1C12") * F(fresh)
        deep = rgb("#2E130E") * F(1 - fresh) + rgb("#5F0C0A") * F(fresh)
        flaky = (.25 + .45 * (1 - fresh)) * step(.62, .92, K.cracks)
        for q in strips():
            part, much, woven = res[q], blood[q], is_cloth[q]
            thin, core = step(.02, .34, much), step(.42, .92, much)
            shade = (part @ LUMA)[..., None]
            juice = part * (np.array((.46, .29, .22), F) * F(1 - fresh) + np.array((.58, .17, .13), F) * F(fresh))
            juice += film * F(.22)
            mix(juice, deep, core)
            mix(juice, rgb("#2A100C"), flaky[q] * core)
            on_cloth = (rgb("#2C130E") * F(1 - fresh) + rgb("#450E0A") * F(fresh)) * (.62 + .70 * shade) * (1.12 - .42 * core[..., None])
            mix(juice, on_cloth, woven.astype(F))
            mix(part, juice, thin * (.88 + .06 * core))
            tint(part, (.58, .47, .42), .55 * woven * band(much, .02, .16, .03) * (1 - core))
            tint(part, (.62, .50, .46), .60 * ~woven * band(much, .04, .20, .05) * (1 - core))     # the dried rim of every drop

    def teeth(res, letter):
        """Teeth and gums, in place."""
        grey = K.grey
        bone, stain, red = step(.22, .42, grey) * c.mouth, .55 * step(.45, .8, K.small + .25 * K.fine), .75 * (plan[letter]["mouth"] > 9) * step(.52, .62, K.mid)
        for q in strips(window(c.mouth.astype(F))):
            gum = clip(rows(c.__dict__["_clean"], q) * np.array((.95, .55, .50), F) * 1.25)
            tooth = clip(rgb("#B7A06E") * (grey[q] / .62)[..., None] ** .8)
            mix(tooth, rgb("#4B2A14"), stain[q])
            mix(tooth, rgb("#5A0F0A"), red[q])
            np.copyto(res[q], mix(gum, tooth, bone[q]), where=c.mouth[q][..., None])

    def outfit(letter):
        fresh, tones = plan[letter]["fresh"], guest.tones if guest else TONES[ord(letter) - 65]
        res = clothes(letter)
        res *= cloth[..., None]
        part = dead_skin(letter, *tones)
        part *= skin[..., None]
        res += part
        del part
        rest = clip(1 - cloth - skin)
        for q in strips(window(rest)):
            res[q] += rows(c.__dict__["_clean"], q) * rest[q][..., None]
        del rest
        greasy(res, letter)
        for key, wo in wounds.items():
            wo.paint(res, 1.0 if key in plan[letter]["open"] else .10 if plan[letter].get("old") else .30)
        mix(res, rgb("#4B3D2C") * (.8 + .5 * K.fine)[..., None], .85 * mud * use["mud"])
        drench(res, unpack(spilt[letter]), fresh)
        teeth(res, letter)
        eye(res, c, letter, K.fine)
        if guest:
            guest.last(res)
        res *= F(255)
        res += F(.5)
        return np.clip(res, 0, 255, out=res).astype(np.uint8)

    def order():
        """In which order the blood of a fight comes: from the wounds outwards, in drops and runs rather than in clouds."""
        rr = np.random.default_rng(seed + 77)
        spots = c.pts[rr.choice(len(c.pts), 2600)]
        o = c.stamp(spots, rr.gamma(1.3, .0042, len(spots)) + .0016, .52 + .44 * rr.random(len(spots)) ** 1.6)
        hits = c.pts[rr.choice(np.flatnonzero((c.pts[:, 2] > .55)), 60)]
        pts, rad = c.run(hits, seed + 78, (.05, .30), (.0022, .0052), .35, .0016, .9)
        o = np.maximum(o, F(.80) * c.stamp(pts, rad))
        for at, v in zip(hits, rr.uniform(.62, .95, len(hits))):
            np.maximum(o, F(v) * step(1.0, .25, c.far(at) / F(rr.uniform(.02, .055)) + K.rag * F(1.1)), out=o)
        for key in ("neck", "armL"):
            o = np.maximum(o, wounds[key].full(.97 * wounds[key].meat))
        o = clip(o * (.86 + .14 * K.fine)) * ~c.cards * ~c.eyeball * (~c.mouth)
        ident = c.ident.copy()
        ident[..., 2] = (o * 255 + .5).astype(np.uint8)
        return ident

    # mud from the ground
    mud = np.maximum(step(.60, .75, (.27 - z) * 1.5 + .52 * K.mud_noise + .1 * (K.fine - .5)), K.splash * step(.35, .5, K.splash)) * (z < .62) * ~c.cards
    # everything that runs and drips is let out before the colours need the room
    ident, spilt = order(), {letter: pack(bleed(letter)) for letter in only}
    del c.tree, c.pick
    say("blood")
    maps = {}
    for letter in only:
        maps[letter] = outfit(letter)
        say("outfit " + letter)

    # -------------------------------------------------------------- what all outfits share
    def normals():
        nrm = guest.normal if guest else c.nrm
        gain = np.where(is_cloth, F(1.35), np.where(hair > .5, F(1.6), F(1.25)))
        if guest:
            gain = np.where(guest.own > .5, F(1), gain)
        sx, sy = c.slope(h)
        soft_limit = 1 / np.maximum(1, np.hypot(sx, sy) / F(1.3))              # nothing steeper than a man can climb: less glitter
        nrm[..., 0] = nrm[..., 0] * gain + sx * soft_limit
        nrm[..., 1] = nrm[..., 1] * gain + sy * soft_limit
        nrm[c.eyeball] = (0, 0, 1)
        return byte(norm(nrm) * F(.5) + F(.5))

    def surface():
        cavity = clip(1 + (h - blur(h, 6)) * .085, .45, 1)
        ao = clip((.32 + .68 * c.open ** .9) * cavity)
        ao = np.where(c.eyeball, .55, ao).astype(F)
        smooth = np.full((S, S), .10, F)
        smooth = np.where(is_cloth, .15 + .10 * (K.yarn - .5) + .08 * step(.10, .34, K.crease), smooth)
        smooth = np.where(shoes, clip(c.gloss * .7 + .22 * K.fine, .08, .5), smooth)
        oily = .35 + .16 * (K.mid - .5) + .20 * (K.fine - .5) + .08 * K.in_face - .22 * step(.45, .95, .40 * K.mid + .35 * K.small + .25 * K.fine) * (.3 + .6 * K.hands + .6 * K.low)
        smooth = smooth + (clip(oily, .16, .62) - smooth) * clip(skin)
        smooth = np.where(hair > .5, .26 + .18 * (K.fine - .5), smooth)
        smooth = np.where(c.cards, F(.16), smooth).astype(F)
        if guest:
            smooth, ao = guest.shine(smooth, ao)
        for wo in wounds.values():
            part = smooth[wo.w]
            part += (.30 + .42 * step(.35, .75, wo.fibre) - part) * wo.meat - .12 * wo.lip * (part > .2)
        smooth = np.where(mud > .5, F(.10), smooth)
        smooth = smooth + (F(.62) - smooth) * clip(K.lid * .8) * face_island
        if guest:                                                              # its shader does not look for wet blood by itself
            wet = unpack(spilt["A"])
            wet = guest.fresh * (.35 * step(.05, .35, wet) + .65 * step(.42, .85, wet)) * (z > .02)
            smooth += (F(.75) - F(.35) * is_cloth - smooth) * wet
        smooth = np.where(c.mouth, F(.74), smooth)
        smooth = np.where(c.eyeball, F(.93), smooth)
        metal = guest.metal if guest else np.zeros((S, S), F)
        return np.dstack((byte(metal), byte(ao), np.zeros((S, S), np.uint8), byte(clip(smooth, .02, .97))))

    alpha = (clip(fray(c, K.grey, K.fine)) * 255 + .5).astype(np.uint8)
    shared = {"N": normals(), "MOS": surface(), "ID": ident}
    say("shared maps")
    for letter in only:
        shared["BC" if letter == "A" else "BC_" + letter] = np.dstack((maps.pop(letter), alpha))
    if guest:
        shared = guest.leave(shared)
    save(Path(out) / (guest.name if guest else name), guest.name if guest else name, shared)
    say("saved to " + str(out))


# Steps in which a channel is rounded: what the import does not keep is not worth megabytes.
GRID = {"N": (1, 1, 15), "MOS": (1, 5, 1, 5)}


def save(folder, name, maps):
    folder.mkdir(parents=True, exist_ok=True)
    for suffix, a in maps.items():
        for i, g in enumerate(GRID.get(suffix, ())):
            if g > 1:
                a[..., i] = ((a[..., i].astype(int) + g // 2) // g * g).clip(0, 255)
        Image.fromarray(a).save(folder / f"T_{name}_{suffix}.png", compress_level=1 if "--fast" in sys.argv else 9)


def eye(res, c, letter, fine):
    """A clouded eye: yellow, bloodshot, a grey film over iris and pupil; it stays wet, so lamps show in it. In place."""
    ex, ey = c.info["eye"]
    w = window(c.eyeball.astype(F))
    dx, dy = XX[w] - F(ex), YY[w] - F(ey)
    d, a, soft, fine = np.hypot(dx, dy) / F(62), np.arctan2(dy, dx), blur(fine, 3)[w], fine[w]
    r = np.random.default_rng(c.info["seed"] + ord(letter))
    white = mix(np.full((*d.shape, 3), rgb("#93876C"), np.float32), rgb("#7A5844"), step(.35, .95, d))
    veins = np.zeros((S * 2, S * 2), np.uint8)
    for i in range(34):
        q, t = r.uniform(0, 6.283), r.uniform(.95, 1.1)
        pts = []
        while t > r.uniform(.36, .62):
            pts.append((ex + np.cos(q) * t * 62, ey + np.sin(q) * t * 62))
            t -= .045
            q += r.normal(0, .075)
        if len(pts) > 1:
            cv2.polylines(veins, [np.round(np.array(pts) * 16).astype(np.int32).reshape(-1, 1, 2)], False, 255, int(r.integers(1, 4)), cv2.LINE_AA, 3)
    veins = cv2.resize(veins, (S, S), interpolation=cv2.INTER_AREA)[w].astype(np.float32) / 255
    white = mix(white, rgb("#6A1610"), .85 * veins)
    white = mix(white, rgb("#45120F"), .85 * step(.42, .98, d + .16 * (fine - .5)))
    ray = .5 + .5 * np.sin(a * 46 + 5 * np.sin(a * 7))
    iris = mix(np.full((*d.shape, 3), rgb("#4C544E"), np.float32), rgb("#8B9084"), .7 * ray * step(.05, .30, d))
    iris = mix(iris, rgb("#2C2A24"), step(.26, .335, d) * .85)                # dark ring
    iris = mix(iris, rgb("#1D1B19"), .72 * step(.15, .09, d))                 # what the film leaves of the pupil
    film = clip(.25 + .75 * step(.30, .75, soft) + .25 * dy / 62.0)
    iris = mix(iris, rgb("#A3A79B"), .52 * film * step(.36, .12, d))
    both = mix(white, iris, step(.375, .335, d))
    tint(both, (.42, .36, .34), step(.18, -.42, dy / 62.0))                    # the lid throws its shadow
    np.copyto(res[w], both, where=c.eyeball[w][..., None])


def fray(c, grey, fine):
    """Hair cards end in strands instead of one straight edge: the dark gaps of the photograph become holes near their ends."""
    a = c.alpha.copy()
    solid = cv2.distanceTransform((a > .5).astype(np.uint8), cv2.DIST_L2, 5)
    strand = clip(grey / np.maximum(blur(grey, 5), .02), .3, 2)
    near = step(46, 6, solid) * c.cards
    cut = step(1.02, .74, strand + .22 * (fine - .5)) * near
    return clip(a - .9 * cut)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    a = sys.argv[1:]
    out = ART
    if "--out" in a:
        i = a.index("--out")
        out, a = a[i + 1], a[:i] + a[i + 2:]
    only = "ABC"
    if "--only" in a:
        i = a.index("--only")
        only, a = a[i + 1].replace(",", ""), a[:i] + a[i + 2:]
    for name in [n for n in a if not n.startswith("--")] or zt.BODIES:
        print(name, flush=True)
        paint_body(name, out, only)


if __name__ == "__main__":
    main()
