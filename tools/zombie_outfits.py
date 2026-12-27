"""Two more sets of clothes (_B, _C) for each of the four zombie bodies, painted on the same UV.

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\zombie_mesh_dump.py
  python -I tools/zombie_outfits.py [body ...]
  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\zombie_outfit_sheet.py

Every texel gets its place on the resting body (metres), so cloth patterns, dirt and blood run on across UV seams.
Which garment a texel belongs to comes from the UV islands of the mesh; where cloth ends comes from T_<Body>_ID.png.
Folds, seams and buttons are taken from the clean Rocketbox colour map. Skin, face, wounds, hair and the whole alpha
channel stay byte for byte those of T_<Body>_BC.png, because _N, _MOS and _ID are shared by all outfits.
Writes .tmp/art/outfits/T_<Body>_BC_{B,C}.png. All patterns are drawn by this file; the result is deterministic.
"""
import importlib.util
import sys
from pathlib import Path

import cv2
import numpy as np
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "Assets/GameZombie/Art/Characters/Zombies"
CLEAN = ROOT / ".tmp/asset-staging/processed/zombies"
OUT = ROOT / ".tmp/art/outfits"
S = 2048
LUMA = np.array((.3, .59, .11), np.float32)

# UV islands of each garment, numbered by triangle count (see islands()).
PARTS = {
    "Male_Adult_01": dict(top=(3, 13, 14, 33, 36), collar=(19,), legs=(6, 7), shoes=(4, 5, 20, 21)),
    "Male_Adult_05": dict(top=(8, 11, 12), lining=(26, 27, 36, 37, 46, 47), collar=(5,), under=(6, 7, 13), legs=(3, 4, 30, 31),
                          shoes=(9, 10, 21, 22, 24, 25)),
    "Female_Adult_01": dict(top=(1, 18, 19, 54, 55), collar=(6,), legs=(4, 5), shoes=(12, 13, 23, 24)),
    "Female_Adult_05": dict(top=(3, 6, 7, 11, 12, 32, 43, 46), under=(8, 19, 20, 31, 63, 64), legs=(4, 5),
                            shoes=(9, 10, 33, 34, 37, 38)),
}


# ------------------------------------------------------------------ body
def load_marks():
    spec = importlib.util.spec_from_file_location("zombie_textures", ROOT / "tools/zombie_textures.py")
    module = importlib.util.module_from_spec(spec)
    sys.dont_write_bytecode = True
    spec.loader.exec_module(module)
    return module


def islands(tri, uv):
    key = np.round(uv.reshape(-1, 2) * 8192).astype(np.int64)
    _, k = np.unique(np.c_[key, tri.reshape(-1)], axis=0, return_inverse=True)
    k = k.reshape(-1, 3)
    n = k.max() + 1
    graph = coo_matrix((np.ones(len(k) * 2), (np.r_[k[:, 0], k[:, 1]], np.r_[k[:, 1], k[:, 2]])), (n, n))
    count, label = connected_components(graph, False)
    label = label[k[:, 0]]
    size = np.bincount(label, minlength=count)
    first = np.array([np.argmax(label == i) for i in range(count)])
    rank = np.empty(count, int)
    rank[np.lexsort((first, -size))] = np.arange(count)
    return rank[label]


def raster(tri, uv, values, label):
    """Per texel: interpolated vertex values and the island number; -1 outside the mesh."""
    image = np.zeros((S, S, values.shape[1]), np.float32)
    lab = np.full((S, S), -1, np.int32)
    p = uv * (S, -S) + (0, S) - .5
    for t in range(len(tri)):
        a, b, c = p[t]
        x0, y0 = np.floor(p[t].min(0)).astype(int) - 1
        x1, y1 = np.ceil(p[t].max(0)).astype(int) + 2
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, S), min(y1, S)
        det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9 or x1 <= x0 or y1 <= y0:
            continue
        y, x = np.mgrid[y0:y1, x0:x1]
        v = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / det
        w = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / det
        u = 1 - v - w
        inside = (u > -.02) & (v > -.02) & (w > -.02)
        bary = np.stack((u, v, w), -1)[inside]
        image[y0:y1, x0:x1][inside] = bary @ values[tri[t]]
        lab[y0:y1, x0:x1][inside] = label[t]
    return image, lab


class Body:
    def __init__(self, name):
        self.name = name
        d = np.load(OUT / "src" / f"{name}.npz")
        bones = [str(b)[6:] for b in d["bones"]]
        joint = {b: d["heads"][i] for i, b in enumerate(bones)}
        arm = d["w"][:, [i for i, b in enumerate(bones) if b.split(" ")[-1] in ("UpperArm", "Forearm", "Hand")]].sum(1)
        label = islands(d["tri"], d["uv"])
        img, lab = raster(d["tri"], d["uv"], np.c_[d["pos"], arm], label)
        near = ndimage.distance_transform_edt(lab < 0, return_distances=False, return_indices=True)
        self.lab = lab[near[0], near[1]]                 # gaps follow the nearest island: mipmaps read them
        img = img[near[0], near[1]]
        self.p, self.arm = img[..., :3], img[..., 3] > .5
        self.joint = joint
        x, y, z = (self.p[..., i] for i in range(3))
        self.x, self.y, self.z = x, y, z
        read = lambda path: cv2.cvtColor(cv2.imread(str(path), -1), cv2.COLOR_BGRA2RGBA)
        self.old = read(ART / name / f"T_{name}_BC.png")
        idm = cv2.cvtColor(cv2.imread(str(ART / name / f"T_{name}_ID.png")), cv2.COLOR_BGR2RGB).astype(np.float32) / 255
        self.cloth = idm[..., 1]
        marks = load_marks()
        clean = read(CLEAN / name / f"T_{name}_BC.png")[..., :3].copy()
        marks.clear_marks(clean, marks.BODIES[name]["clear"])
        self.clean = clean.astype(np.float32) / 255
        self.part = {k: np.isin(self.lab, v) for k, v in PARTS[name].items()}
        # cloth coordinates in metres: u round the body or limb, v along it
        th = np.arctan2(x, -(y - .0))
        self.u, self.v = th * .17, z.copy()
        self.s = np.zeros((S, S), np.float32)            # way down the arm from the shoulder
        for side, sign in (("L", 1), ("R", -1)):
            m = self.arm & (x * sign > 0)
            a, b, c = joint[f"{side} UpperArm"], joint[f"{side} Forearm"], joint[f"{side} Hand"]
            q = self.p[m]
            l1 = np.linalg.norm(b - a)
            d1, d2 = (b - a) / l1, (c - b) / np.linalg.norm(c - b)
            s1, s2 = (q - a) @ d1, (q - b) @ d2
            t = np.clip((s1 - l1 + .03) / .06, 0, 1)[:, None]
            s = np.where(s1 < l1, s1, l1 + s2)
            d0 = d1 * (1 - t) + d2 * t
            d0 /= np.linalg.norm(d0, axis=1, keepdims=True)
            axis = np.where((s1 < l1)[:, None], a + s1[:, None] * d1, b + s2[:, None] * d2)
            r = q - axis
            front = np.array((0, -1, 0)) - d0 * (d0 @ np.array((0, -1, 0)))[:, None]
            front /= np.linalg.norm(front, axis=1, keepdims=True)
            out = np.cross(d0, front) * sign
            self.u[m] = np.arctan2((r * out).sum(1), (r * front).sum(1)) * .058
            self.v[m], self.s[m] = -s, s
        legs = self.part["legs"]
        for sign in (1, -1):
            m = legs & (x * sign > 0)
            hip, knee, foot = (joint[f"{'L' if sign > 0 else 'R'} {b}"] for b in ("Thigh", "Calf", "Foot"))
            zz = z[m]
            cx = np.interp(zz, (foot[2], knee[2], hip[2]), (foot[0], knee[0], hip[0]))
            cy = np.interp(zz, (foot[2], knee[2], hip[2]), (foot[1], knee[1], hip[1]))
            self.u[m] = np.arctan2((x[m] - cx) * sign, -(y[m] - cy)) * .085
        self.leg_u = np.where(legs, self.u, 0)

    def folds(self, part, stripes=0, weave=0, soft=26, low=.45, gain=1.0):
        """Light and shade of the scanned cloth with its own colour and print taken out; about 1 on average."""
        m = self.part[part] if isinstance(part, str) else part
        g = self.clean @ LUMA
        if stripes:
            k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (stripes, stripes))
            g = cv2.GaussianBlur(cv2.morphologyEx(g, cv2.MORPH_CLOSE, k), (0, 0), 1.6)
        if weave:                                        # a woven check: keep the creases, lose the threads
            g = cv2.GaussianBlur(cv2.medianBlur((np.clip(g, 0, 1) * 255).astype(np.uint8), weave), (0, 0), 2).astype(np.float32) / 255
        w = m.astype(np.float32)
        blur = lambda a, s: cv2.GaussianBlur(a * w, (0, 0), s) / np.maximum(cv2.GaussianBlur(w, (0, 0), s), 1e-3)
        base = blur(g, soft)
        wide = blur(g, 90)
        mid = np.median(g[m])
        out = np.clip(g / np.maximum(base, .02), .35, 1.7) ** gain * np.clip(base / np.maximum(wide, .02), .4, 1.6) ** .8
        return out * np.clip(wide / mid, .25, 1.6) ** low


# ------------------------------------------------------------------ patterns, all periodic in metres
def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (np.asarray(b, np.float32) - a) * np.asarray(t, np.float32)[..., None]


def plain(body, color):
    return np.broadcast_to(np.asarray(color, np.float32), (S, S, 3)).copy()


def band(x, a, b, soft=.0012):
    return step(a - soft, a + soft, x) * (1 - step(b - soft, b + soft, x))


def wave(x, period, a, b, soft=.0009):
    return band((x / period % 1) * period, a, b, soft)


def sample(tile, size, u, v):
    """Look a wrapping square picture up at (u, v); size = its edge in metres."""
    n = tile.shape[0]
    mx, my = (u / size % 1 * n).astype(np.float32), ((-v) / size % 1 * n).astype(np.float32)
    big = np.pad(tile, ((0, 2), (0, 2), (0, 0)), mode="wrap")
    return cv2.remap(big, mx, my, cv2.INTER_LINEAR)


def flowers(seed, ground, petals, heart, leaf, count, size, n=1024):
    """A block-printed cotton: five-petal blossoms and leaves scattered over one wrapping tile."""
    r = np.random.default_rng(seed)
    k = 2
    img = np.full((n * k, n * k, 3), ground, np.float32)
    spots = []
    def draw(poly, color):
        for ox in (-1, 0, 1):
            for oy in (-1, 0, 1):
                cv2.fillPoly(img, [np.round(poly + (ox * n * k, oy * n * k)).astype(np.int32)], [float(c) for c in color], cv2.LINE_8)
    def leafshape(cx, cy, a, l, w):
        t = np.linspace(0, 1, 14)
        e = np.sin(np.pi * t) ** .8 * w
        pts = np.r_[np.c_[t * l, e], np.c_[t[::-1] * l, -e[::-1]]]
        c, s = np.cos(a), np.sin(a)
        return pts @ np.array(((c, s), (-s, c))) + (cx, cy)
    tries = 0
    while len(spots) < count and tries < 9000:
        tries += 1
        rad = size * r.choice((1, .72, .5), p=(.4, .35, .25)) * k
        c = r.uniform(0, n * k, 2)
        d = [np.hypot(*((np.abs(c - q[0]) + n * k / 2) % (n * k) - n * k / 2)) for q in spots]
        if any(e < (rad + q[1]) * 1.02 for e, q in zip(d, spots)):
            continue
        spots.append((c, rad))
    for c, rad in spots:
        turn = r.uniform(0, 2 * np.pi)
        for i in range(int(r.integers(2, 4))):
            draw(leafshape(*c, turn + i * 2.2 + r.uniform(-.4, .4), rad * 1.5, rad * .26), np.asarray(leaf) * r.uniform(.8, 1.15))
    for c, rad in spots:
        color = petals[int(r.integers(len(petals)))]
        turn = r.uniform(0, 2 * np.pi)
        for i in range(5):
            a = turn + i * 2 * np.pi / 5
            t = np.linspace(0, 2 * np.pi, 22)
            pet = np.c_[rad * .56 + np.cos(t) * rad * .46, np.sin(t) * rad * .36]
            ca, sa = np.cos(a), np.sin(a)
            m = np.array(((ca, sa), (-sa, ca)))
            draw(pet @ m + c, color)
            draw((pet * (.62, .5) + (rad * .05, 0)) @ m + c, np.asarray(color) * .80)
        t = np.linspace(0, 2 * np.pi, 16)
        draw(np.c_[np.cos(t), np.sin(t)] * rad * .20 + c, heart)
    return cv2.resize(img, (n, n), interpolation=cv2.INTER_AREA)


def plaid(b, period, ground, stripes, u=None, v=None):
    """Woven check: every stripe = (start, end, colour, strength), the same across and along."""
    u, v = b.u if u is None else u, b.v if v is None else v
    c = plain(b, ground)
    for x in (u, v):
        for a, e, color, k in stripes:
            c = mix(c, color, wave(x, period, a, e) * k)
    return c


# ------------------------------------------------------------------ dirt and blood in body space
class Space:
    def __init__(self, seed):
        self.r = np.random.default_rng(seed)

    def noise(self, p, cell, octaves=3):
        total = np.zeros(p.shape[:2], np.float32)
        weight = 0
        for o in range(octaves):
            c = cell / 2 ** o
            lo, hi = np.array((-1., -.5, -.2)), np.array((1., .5, 2.0))
            grid = self.r.random(np.ceil((hi - lo) / c).astype(int) + 3).astype(np.float32)
            q = (p - lo) / c
            total += ndimage.map_coordinates(grid, [q[..., i] for i in range(3)], order=1, mode="nearest") * .5 ** o
            weight += .5 ** o
        t = total / weight
        a, b = np.percentile(t[::8, ::8], (2, 98))
        return np.clip((t - a) / (b - a), 0, 1)


def soil(b, color, seed, grime=.8, spots=(), hem=0.0, sweat=.35):
    """Wash out, then grime, mildew, sweat, mud from the ground and old blood. spots = (x, y, z, radius)."""
    sp = Space(seed)
    grey = (color @ LUMA)[..., None]
    c = (grey + (color - grey) * .86) * .97
    wide, mid, fine = sp.noise(b.p, .30), sp.noise(b.p, .075), sp.noise(b.p, .018)
    c = c * (.90 + .16 * mid)[..., None]
    dirt = step(.50, .95, .50 * wide + .28 * mid + .22 * fine)
    c = mix(c, c * np.array((.44, .37, .29), np.float32), dirt * grime)
    c = mix(c, np.array((.10, .085, .062)), .5 * step(.70, .90, .65 * mid + .35 * fine) * step(.35, .7, wide) * grime)
    if sweat:
        neck = np.exp(-((b.z - 1.40) / .07) ** 2) * (np.abs(b.x) < .12)
        pit = np.exp(-(((np.abs(b.x) - .19) / .05) ** 2 + ((b.z - 1.26) / .09) ** 2))
        c = mix(c, c * np.array((.72, .64, .50), np.float32), np.clip(neck + pit, 0, 1) * sweat * (.6 + .6 * mid))
    mud = step(.42, .03, b.z + (mid - .5) * .22) * (.55 + .45 * fine)
    c = mix(c, np.array((.20, .165, .12)), mud * (.55 + hem))
    for x, y, z, rad in spots:
        d = np.sqrt((b.x - x) ** 2 + ((b.y - y) * .8) ** 2 + (b.z - z) ** 2) / rad
        edge = d * 1.25 + (mid - .5) * 1.5 + (fine - .5) * .7 + .12
        core = step(1.0, .82, edge)
        run = step(1.0, .55, np.abs(b.x - x + (mid - .5) * .02) / (rad * .5)) * step(z, z - .02, b.z) * step(z - rad * 3.4, z - rad * .6, b.z)
        run *= step(.52, .60, sp.noise(b.p * np.array((1, 1, .06), np.float32), .016, 1)) * (np.abs(b.y - y) < rad * 1.4)
        drops = step(.80, .84, fine) * step(2.4, 1.0, d)
        blood = np.clip(np.maximum(np.maximum(core, run * .85), drops * .8), 0, 1)
        old = mix(np.broadcast_to(np.array((.200, .058, .042), np.float32), c.shape), np.array((.110, .040, .032)), step(.25, .75, mid))
        c = mix(c, old * (.70 + .45 * grey), blood * .82)
    return c


def paint(b, layers, seed, **dirt):
    """layers = [(mask, colour picture, fold strength picture)] from bottom to top; returns the finished RGBA picture."""
    c = b.old[..., :3].astype(np.float32) / 255
    new = c.copy()
    for mask, color, fold in layers:
        new = np.where(mask[..., None], np.clip(color * fold[..., None], 0, 1), new)
    touched = np.zeros((S, S), bool)
    for mask, _, _ in layers:
        touched |= mask
    done = soil(b, new, seed, **dirt)
    t = np.clip(b.cloth, 0, 1) * touched
    out = c + (done - c) * t[..., None]
    rgba = b.old.copy()
    hit = t > 0
    rgba[..., :3][hit] = (np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)[hit]
    return rgba


# ------------------------------------------------------------------ outfits
def male_01(b):
    top, collar, legs, shoes = (b.part[k] for k in ("top", "collar", "legs", "shoes"))
    f = b.folds("top", stripes=15)
    f = np.where(collar, b.folds("collar"), f)
    fl, fs = b.folds("legs"), b.folds("shoes", low=.8)
    neck = collar | (top & ~b.arm & (b.z > 1.47) & (np.abs(b.x) < .075))
    cuff = top & b.arm & (b.s > .150)
    # B: Sunday football shirt of no real club: green body, one broad pale hoop, pale sleeves, dark shorts
    pale, green = rgb("#A7A898"), rgb("#4A6A52")
    shirt = mix(plain(b, green), pale, band(b.z, 1.215, 1.300) + band(b.z, 1.196, 1.204))
    shirt = np.where((b.arm & top)[..., None], pale, shirt)
    shirt = np.where((cuff | neck)[..., None], green * .8, shirt)
    shorts = plain(b, rgb("#3B4048"))
    side = band(b.leg_u, .118, .145) + band(b.leg_u, .152, .158)
    shorts = mix(shorts, pale, np.clip(side, 0, 1))
    one = paint(b, [(top | collar, shirt, f), (legs, shorts, fl), (shoes, plain(b, rgb("#7C7F82")), fs)], 101,
                spots=((.08, -.14, 1.24, .075), (-.30, 0, 1.30, .05), (.10, -.10, .62, .05)), hem=.1)
    # C: checked market shirt, washed denim shorts
    check = plaid(b, .0763, rgb("#8E9A9C"), ((.004, .030, rgb("#3F5566"), .62), (.046, .050, rgb("#B9B09A"), .8),
                                               (.060, .064, rgb("#7A3B38"), .75)))
    check = np.where((collar | neck)[..., None], check * .92, check)
    denim = plain(b, rgb("#5E7186")) * (1 + .10 * np.sin((b.u + b.v) * 2600))[..., None]
    denim = mix(denim, rgb("#93A0AB"), .45 * np.exp(-((b.leg_u / .06) ** 2)) * step(.45, .60, b.z) * step(.92, .72, b.z))
    two = paint(b, [(top | collar, check, f), (legs, denim, fl), (shoes, plain(b, rgb("#6B5644")), fs)], 102,
                spots=((-.09, -.13, 1.36, .06), (-.02, .13, 1.18, .085)), hem=.2)
    return one, two


def male_05(b):
    top, lining, collar, under, legs, shoes = (b.part[k] for k in ("top", "lining", "collar", "under", "legs", "shoes"))
    f, fu, fl = b.folds("top", low=.3), b.folds("under", low=.35), b.folds("legs", low=.3, gain=.8)
    fc, fi, fs = b.folds("collar", low=.2), b.folds("lining", low=.3), b.folds("shoes", low=.7)
    silver = rgb("#A3A49B")
    def tape(c, x, a, e, edge):
        c = mix(c, edge, band(x, a - .010, e + .010))
        return mix(c, silver * (1 + .05 * np.sign(np.sin(x * 2400)))[..., None] if np.ndim(x) else silver, band(x, a, e))
    # B: road worker, faded orange safety vest with grey tape over a blue drill shirt
    vest = plain(b, rgb("#9A5F3C"))
    lime = rgb("#9A9A4C")
    vest = tape(vest, b.z, 1.055, 1.100, lime)
    braces = band(np.abs(b.x), .095, .135) * (b.z > 1.10)
    vest = mix(vest, lime, band(np.abs(b.x), .086, .144) * (b.z > 1.108))
    vest = mix(vest, silver, braces)
    drill = plain(b, rgb("#4C637C"))
    drill = np.where(b.arm[..., None], tape(drill, b.s, .335, .375, lime), drill)
    one = paint(b, [(under, drill, fu), (lining, plain(b, rgb("#6E4630")), fi), (collar, plain(b, rgb("#8A5232")), fc), (top, vest, f),
                    (legs, plain(b, rgb("#46505C")), fl), (shoes, plain(b, rgb("#5B4A38")), fs)], 201,
                spots=((.13, -.15, 1.20, .07), (-.13, -.12, 1.02, .05), (0, .13, 1.32, .09), (.12, -.10, .60, .055)), hem=.25)
    # C: windbreaker in two blocks, sleeves of the same cloth, grey T-shirt, light work trousers
    teal, ash = rgb("#4E6B69"), rgb("#9A9D97")
    yoke = 1.300 + .35 * np.abs(b.x) * .3
    jacket = mix(plain(b, teal), ash, step(yoke - .0015, yoke + .0015, b.z))
    jacket = mix(jacket, rgb("#8B4038"), band(b.z - yoke, -.016, -.004))
    sleeve = plain(b, teal)
    sleeve = mix(sleeve, ash, band(b.u, -.020, .020) * b.arm)
    sleeve = mix(sleeve, rgb("#8B4038"), (band(b.u, -.028, -.022) + band(b.u, .022, .028)) * b.arm)
    shirt = np.where(b.arm[..., None], sleeve, plain(b, rgb("#857F74")))
    two = paint(b, [(under, shirt, fu), (lining, plain(b, rgb("#3F5555")), fi), (collar, plain(b, teal * .9), fc), (top, jacket, f),
                    (legs, plain(b, rgb("#7D7360")), fl), (shoes, plain(b, rgb("#4A4C50")), fs)], 202,
                spots=((-.12, -.15, 1.33, .075), (.40, 0, 1.18, .055), (.10, .13, 1.02, .07)), hem=.15)
    return one, two


def female_01(b):
    top, collar, legs, shoes = (b.part[k] for k in ("top", "collar", "legs", "shoes"))
    shirt = top | collar
    f = np.where(collar, b.folds("collar"), b.folds("top"))
    fl, fs = b.folds("legs", soft=40, low=.35, gain=.75), b.folds("shoes", low=.6)
    # B: do bo hoa, the loose two-piece of the market women: one flowered print, top and trousers
    tile = flowers(7, rgb("#5F4A6B"), [rgb("#B79AA0"), rgb("#B6A98C"), rgb("#A06A72")], rgb("#A98B4A"), rgb("#5F7263"), 40, 82)
    size = .2670
    print_ = sample(tile, size, b.u, b.v)
    legs_print = sample(tile, size, b.leg_u + .1, b.z)
    one = paint(b, [(shirt, print_, f), (legs, legs_print, fl), (shoes, plain(b, rgb("#6A5A4C")), fs)], 301,
                spots=((-.07, -.10, 1.25, .07), (.05, .12, 1.10, .07), (-.11, -.08, .58, .05)), hem=.15)
    # C: white office shirt, black trousers
    white = plain(b, rgb("#B4B3AA"))
    white = mix(white, rgb("#8E9AA6"), .35 * wave(b.u, .0089, 0, .0014, .0004))
    two = paint(b, [(shirt, white, f), (legs, plain(b, rgb("#3C3B40")), fl), (shoes, plain(b, rgb("#3A322E")), fs)], 302,
                spots=((.08, -.10, 1.34, .085), (-.33, .05, 1.28, .05), (.02, -.12, 1.05, .05)), grime=.75, hem=.1)
    return one, two


def female_05(b):
    top, under, legs, shoes = (b.part[k] for k in ("top", "under", "legs", "shoes"))
    old = b.clean
    belt = legs & (b.z > .985) & (old[..., 0] > old[..., 2] * 1.02)
    belt = cv2.morphologyEx(belt.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)) > 0
    trousers = legs & ~belt
    f, fu = b.folds("top", weave=17, low=.4), b.folds("under", low=.3)
    fl, fs, fb = b.folds(trousers, soft=40, low=.35, gain=.75), b.folds("shoes", low=.5), b.folds(belt & (b.z > 0), low=.5)
    # B: the flowered sun jacket everybody rides a motorbike in, over a plain T-shirt and black trousers
    tile = flowers(19, rgb("#A79A86"), [rgb("#8C4C55"), rgb("#6B7C93"), rgb("#93705A")], rgb("#C0B48E"), rgb("#6E7B62"), 74, 50)
    jacket = sample(tile, .2670, b.u, b.v)
    one = paint(b, [(under, plain(b, rgb("#6C7F78")), fu), (top, jacket, f), (belt, plain(b, rgb("#4A3A2C")), fb),
                    (trousers, plain(b, rgb("#403E46")), fl), (shoes, plain(b, rgb("#5A4740")), fs)], 401,
                spots=((.09, -.11, 1.30, .07), (-.40, .03, 1.20, .055), (.02, .14, 1.15, .06)), hem=.1)
    # C: factory uniform, washed blue jacket with dark collar and cuffs, navy trousers
    navy = rgb("#39465C")
    coat = plain(b, rgb("#748794"))
    coat = np.where((np.isin(b.lab, (11, 12, 43, 46)) | (b.arm & (b.s > .470)) | (top & ~b.arm & (b.z > 1.487) & (np.abs(b.x) < .080)))[..., None], navy, coat)
    coat = mix(coat, rgb("#A3A49B"), band(b.s, .185, .210) * b.arm)
    two = paint(b, [(under, plain(b, rgb("#A5A49C")), fu), (top, coat, f), (belt, plain(b, rgb("#3A322C")), fb),
                    (trousers, plain(b, navy * 1.12), fl), (shoes, plain(b, rgb("#4B4A48")), fs)], 402,
                spots=((-.08, -.12, 1.18, .08), (.36, 0, 1.22, .05), (.10, -.09, .66, .05)), hem=.2)
    return one, two


MAKERS = {"Male_Adult_01": male_01, "Male_Adult_05": male_05, "Female_Adult_01": female_01, "Female_Adult_05": female_05}


def join():
    """sheet.jpg from look/<Body>.png, each a row of the three sets of one body."""
    rows = [cv2.imread(str(OUT / "look" / f"{name}.png")) for name in MAKERS]
    cv2.imwrite(str(OUT / "sheet.jpg"), np.vstack((np.hstack(rows[:2]), np.hstack(rows[2:]))), [cv2.IMWRITE_JPEG_QUALITY, 92])


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if "--join" in sys.argv:
        return join()
    for name in sys.argv[1:] or MAKERS:
        b = Body(name)
        for letter, picture in zip("BC", MAKERS[name](b)):
            path = OUT / f"T_{name}_BC_{letter}.png"
            cv2.imwrite(str(path), cv2.cvtColor(picture, cv2.COLOR_RGBA2BGRA), [cv2.IMWRITE_PNG_COMPRESSION, 9])
            still = b.cloth == 0
            ok = (picture[still] == b.old[still]).all() and (picture[..., 3] == b.old[..., 3]).all()
            cl = b.cloth > .5
            luma = lambda a: float((a[cl][:, :3] @ LUMA).mean())
            sat = float(cv2.cvtColor(picture[..., :3], cv2.COLOR_RGB2HSV)[..., 1][cl].mean() / 255)
            print(f"{path.name}: skin, hair, alpha untouched {ok}; cloth brightness {luma(picture):.0f} (first set {luma(b.old):.0f}), saturation {sat:.2f}")


if __name__ == "__main__":
    main()
