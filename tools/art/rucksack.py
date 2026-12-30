"""The guard's rucksack, modelled here with numpy: olive canvas, a flap with two straps, a pocket behind and one at the side. The kind every
Vietnamese household had one of ("ba lô con cóc"). tools/blender/survivor_gear.py puts it on his back.

    python -X utf8 -I tools/art/rucksack.py [--look picture.jpg]

Out: .tmp/asset-work/gear/shapes/rucksack.npz (co, tri, mid, st). Metres; -y is the side towards the back, the bottom is z = 0.
st: metres along and across, plus 10 per kind of part: 0 body, 1 flap, 2 pocket, 3 flap of a pocket, 5 webbing.
"""
import argparse
import math
import os
import sys

import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _look  # noqa: E402
from _paintlib import fbm, ridges, step  # noqa: E402

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, ".tmp", "asset-work", "gear", "shapes", "rucksack.npz")
W, D, H = .335, .185, .415
CANVAS, WEBBING, STEEL = 1, 4, 19
ROUGH = 1.0                                             # --look: fewer points


def noise(f, P, scale, *a):
    q = np.asarray(P, np.float32).reshape(-1, 3) * np.asarray(scale, np.float32)
    return f(q, 1, *a).reshape(P.shape[:-1])


def sheet(P, st, mid, close=False):
    """A grid of points (rows, columns, 3) as triangles."""
    r, c = P.shape[:2]
    i, j = np.meshgrid(np.arange(r - 1), np.arange(c if close else c - 1), indexing="ij")
    i, j = i.ravel(), j.ravel()
    k = (j + 1) % c
    a, b, d, e = i * c + j, i * c + k, (i + 1) * c + k, (i + 1) * c + j
    return dict(co=P.reshape(-1, 3), tri=np.concatenate([np.stack([a, b, d], 1), np.stack([a, d, e], 1)]), st=st.reshape(-1, 2), mid=mid)


def body():
    U, V = int(420 / ROUGH), int(330 / ROUGH)
    u = np.arange(U) / U * 2 * math.pi
    pw = lambda x, e: np.sign(x) * np.abs(x) ** e
    X, Y = pw(np.cos(u), .50) * W / 2, pw(np.sin(u), .58) * D / 2
    Y = np.where(Y < 0, Y * .72, Y)                       # flat against the back
    r = .034
    cut = np.array([0, .20, .20 + .08, .20 + .08 + .60, .20 + .08 + .60 + .05, 1])
    v = np.linspace(0, 1, V)
    seg = np.clip(np.searchsorted(cut, v, "right") - 1, 0, 4)
    f = (v - cut[seg]) / (cut[seg + 1] - cut[seg])
    a, q = W / 2, math.pi / 2
    inset = np.choose(seg, [a - (a - r) * f, r * (1 - np.sin(f * q)), 0 * f, r * (1 - np.cos(f * q)), r + (a - r) * f])
    z = np.choose(seg, [0 * f, r * (1 - np.cos(f * q)), r + (H - 2 * r) * f, H - r * (1 - np.sin(f * q)), H + 0 * f])
    t = z / H
    side = 1 + .060 * np.exp(-((t - .26) / .26) ** 2) - .20 * step(t, .55, 1.05) ** 1.5
    k = (1 - inset / a) * side
    P = np.stack([X[None] * k[:, None], Y[None] * (1 - inset / a)[:, None] * (side ** 1.6)[:, None], np.repeat(z[:, None], U, 1)], -1)
    P[..., 2] += .012 * step(np.abs(P[..., 0]) / (W / 2), .3, 1) * step(t, .8, 1)[:, None] * -1       # the top hangs a little at the sides
    out = np.stack([np.cos(u) * .8, np.sin(u)], -1)
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    near = np.clip(1 - inset / r, 0, 1)
    big = noise(ridges, P, (10, 10, 5.0), 2, 3) - .38
    small = noise(ridges, P, (27, 27, 11), 2, 8) - .38
    soft = noise(fbm, P, 7, 3, 5) - .5
    sag = noise(ridges, P, (6, 6, 25), 2, 14) - .38                  # the load pulls the cloth down: folds lie across
    lower = np.exp(-((t - .10) / .12) ** 2)[:, None] + .5 * step(t, .55, .85)[:, None]
    gather = np.cos(u * 23 + 5 * noise(fbm, P, 5, 2, 9)) * (step(t, .66, .96) * (1 - .3 * step(t, .97, 1)))[:, None]
    d = big * .0125 + small * .0064 * (.45 + lower) + sag * .0085 * (np.exp(-((t - .16) / .15) ** 2) + .25)[:, None] + soft * .016 + gather * .0042
    d *= np.where(np.sin(u) < -.35, .45, 1)[None] * (.25 + .75 * near)[:, None]
    P[..., :2] += out[None] * d[..., None]
    P[..., 2] += (1 - near)[:, None] * d * .5 * np.where(t > .5, 1, -.3)[:, None]
    run = np.r_[0, np.cumsum(np.hypot(np.diff(X), np.diff(Y)))]
    st = np.stack([np.repeat(run[None], V, 0), np.repeat(z[:, None], U, 1)], -1)
    return sheet(P, st, CANVAS, True)


class View:
    """How far out the surface of some sheets is, seen along an axis: distance(a, b), with a and b in metres of the picture."""

    def __init__(self, parts, to, lo, hi, step_=.0012, skip=None):
        self.lo, self.step = np.array(lo, float), step_
        n = np.ceil((np.array(hi) - lo) / step_).astype(int)
        co = np.vstack([p["co"] for p in parts])
        base, tri = 0, []
        for p in parts:
            tri.append(p["tri"] + base)
            base += len(p["co"])
        tri = np.vstack(tri)
        a, b, far = to(co)
        ok = np.ones(len(tri), bool) if skip is None else ~skip(np.stack([a, b, far], -1)[tri])
        px = np.stack([(a - lo[0]) / step_, (b - lo[1]) / step_], 1)
        ids, _, z = _look.raster(px, far, tri, n[0], n[1], ok)
        m = np.where(ids >= 0, z, np.nan).reshape(n[1], n[0])
        self.hit = ~np.isnan(m)
        w = gaussian_filter(self.hit.astype(float), 9)
        self.map = np.where(self.hit, m, np.where(w > 1e-4, gaussian_filter(np.where(self.hit, m, 0), 9) / np.maximum(w, 1e-4), np.nanmin(m)))

    def at(self, a, b, map_=None):
        m = self.map if map_ is None else map_
        return map_coordinates(m, [(b - self.lo[1]) / self.step - .5, (a - self.lo[0]) / self.step - .5], order=1, mode="nearest")

    def stiff(self, s):
        """Cloth that bridges the folds under it: never below, smooth where it can be."""
        m = self.map
        for k in (s, s * .6, s * .35):
            m = np.maximum(gaussian_filter(m, k / self.step), self.map)
        return gaussian_filter(m, .0028 / self.step)


FRONT = (lambda c: (c[:, 0], c[:, 2], c[:, 1]), lambda a, b, d: np.stack([a, d, b], -1))
LEFT = (lambda c: (-c[:, 1], c[:, 2], c[:, 0]), lambda a, b, d: np.stack([d, -a, b], -1))


def pocket(parts, way, centre, w, h, deep, seed):
    """A bellows pocket with its own flap, strap and buckle on the surface of `parts`."""
    grid = .0013 * ROUGH
    to, back = way
    view = View(parts, to, (centre[0] - w, centre[1] - h), (centre[0] + w, centre[1] + h))
    base = view.stiff(.020)
    a, b = np.linspace(-1, 1, int(w / grid)), np.linspace(-1, 1, int(h / grid))
    A, B = np.meshgrid(a, b)
    x, z = centre[0] + A * w / 2 * (1 - .05 * B), centre[1] + B * h / 2 - .006 * (1 - A ** 2) * (B < 0) * -B
    fill = (1 - np.abs(A) ** 5) ** .5 * (1 - np.abs(B) ** 6) ** .5 * (1 - .28 * step(B, -.3, 1))
    P = back(x, z, 0 * x)
    fold = (noise(ridges, P + seed, (17, 17, 9), 2, seed) - .38) * .0085 + (noise(fbm, P + seed, 11, 2, seed + 1) - .5) * .012 + (noise(ridges, P, (42, 42, 22), 2, seed + 2) - .38) * .0030
    rim = np.maximum(np.abs(A), np.abs(B))
    out = view.at(x, z, base) - .005 + (deep + fold) * fill + .0022 * np.exp(-((rim - .93) / .025) ** 2)
    first = sheet(back(x, z, out), np.stack([20 + A * w / 2, B * h / 2], -1), CANVAS)

    view = View(parts + [first], to, (centre[0] - w, centre[1] - h), (centre[0] + w, centre[1] + h))
    base = view.stiff(.012)
    wide, top, hem = w * 1.07, h / 2 + .012, h * .02
    s = np.linspace(0, 1, int((top - hem) / grid))
    A, S = np.meshgrid(np.linspace(-1, 1, int(wide / grid)), s)
    low = hem - .010 * (1 - A ** 2)
    x, z = centre[0] + A * wide / 2 * (1 - .03 * S), centre[1] + low + (top - low) * S
    edge = np.minimum((1 - np.abs(A)) * wide / 2, S * (top - hem))
    P = back(x, z, 0 * x)
    lift = .0042 * step(edge, -.001, .0016) - .0015 + (noise(ridges, P + 2.2 + seed, (15, 15, 20), 2, seed + 4) - .38) * .0050 * step(edge, 0, .02) + .0010 * np.exp(-((edge - .0045) / .0022) ** 2)
    lift = np.where(S > .97, -.004, lift)
    second = sheet(back(x, z, view.at(x, z, base) + lift), np.stack([30 + A * wide / 2, S * (top - hem)], -1), CANVAS)
    return [first, second] + strap(parts + [first, second], way, (centre[0], centre[1] + hem + .034), (centre[0], centre[1] + hem - .052), .019)


def strap(parts, way, a, b, width, thick=.0024, buckle=.62):
    """Webbing pressed on the surface from a to b, with a steel frame around it."""
    to, back = way
    a, b = np.array(a, float), np.array(b, float)
    long = np.linalg.norm(b - a)
    t = (b - a) / long
    n = np.array([-t[1], t[0]])
    view = View(parts, to, np.minimum(a, b) - .04, np.maximum(a, b) + .04)
    base = view.stiff(.010)
    u, s = np.linspace(-1, 1, 14), np.linspace(0, 1, max(8, int(long / .0025)))
    S, A = np.meshgrid(s, u, indexing="ij")
    p = a + t * (S * long)[..., None] + n * (A * width / 2)[..., None]
    rim = (np.abs(A) > .99) | (S < .001) | (S > .999)
    d = view.at(p[..., 0], p[..., 1], base) + np.where(rim, -.002, thick)
    out = [sheet(back(p[..., 0], p[..., 1], d), np.stack([50 + A * width / 2, S * long], -1), WEBBING)]
    if buckle:
        c, hw, hh = a + t * long * buckle, width / 2 + .0035, .0095
        k = np.linspace(0, 2 * math.pi, 49)[:-1]
        q = np.stack([np.sign(np.cos(k)) * np.abs(np.cos(k)) ** .35 * hw, np.sign(np.sin(k)) * np.abs(np.sin(k)) ** .35 * hh], -1)
        bar = np.stack([np.linspace(-hw, hw, 20), np.zeros(20)], -1)
        level = view.at(c[:1], c[1:2], base)[0] + thick
        for line, closed in ((q, True), (bar, False)):
            path = c + n * line[:, :1] + t * line[:, 1:]
            deep = np.maximum(view.at(path[:, 0], path[:, 1], base) + thick, level) + .0006
            out.append(wire(back(path[:, 0], path[:, 1], deep), .0017, closed))
    return out


def wire(p, r, closed, sides=8):
    tan = np.roll(p, -1, 0) - np.roll(p, 1, 0) if closed else np.gradient(p, axis=0)
    tan = _look.unit(tan)
    m = np.mean(p, 0)
    n = np.cross(p - m, np.roll(p - m, -1, 0)).sum(0) if closed else np.cross(tan[0], [.3, .5, .81])
    n = _look.unit(n[None])[0]
    b = _look.unit(np.cross(tan, n))
    k = np.arange(sides) / sides * 2 * math.pi
    P = p[:, None] + r * (np.cos(k)[None, :, None] * n + np.sin(k)[None, :, None] * b[:, None])
    if closed:
        P = np.concatenate([P, P[:1]])
    return sheet(P, np.zeros(P.shape[:2] + (2,)), STEEL, True)


def flap(parts):
    """The lid: from behind the top over the edge and down, with a skirt at both sides."""
    sides = {s: View(parts, lambda c, s=s: (c[:, 1], c[:, 2], s * c[:, 0]), (-D * .7, H * .4), (D * .85, H * 1.06)) for s in (1, -1)}
    walls = {s: v.stiff(.014) for s, v in sides.items()}
    y0, z0, reach = -.012, H - .135, .16
    to = lambda c: (c[:, 0], np.arctan2(c[:, 2] - z0, c[:, 1] - y0) * reach, np.hypot(c[:, 2] - z0, c[:, 1] - y0))
    view = View(parts, to, (-W * .62, math.radians(-60) * reach), (W * .62, math.radians(150) * reach), skip=lambda t: np.ptp(t[..., 1], axis=1) > 1.5 * reach)
    base = view.stiff(.016)
    th = np.radians(np.linspace(-24, 122, int(260 / ROUGH)))
    half, fillet = W / 2 * .86, .016
    l = np.linspace(-1, 1, int(330 / ROUGH)) * (half + .034)
    T, L = np.meshgrid(th, l, indexing="ij")
    k = np.clip((np.abs(L) - (half - fillet)) / fillet, 0, math.pi / 2)
    x = np.sign(L) * (np.minimum(np.abs(L), half - fillet) + fillet * np.sin(k))
    down = fillet * (1 - np.cos(k)) + np.maximum(np.abs(L) - (half - fillet) - fillet * math.pi / 2, 0)
    R = view.at(np.clip(x, -half * .97, half * .97), T * reach, base)
    R = gaussian_filter(R, (3, 5))
    run = np.cumsum(np.r_[np.zeros((1, R.shape[1])), np.hypot(np.diff(R, axis=0), (R[1:] + R[:-1]) / 2 * np.diff(th)[:, None])], 0)
    side = (np.abs(l)[-1] - np.abs(L))
    edge = np.minimum(run, side)
    P = np.stack([x, y0 + R * np.cos(T), z0 + R * np.sin(T)], -1)
    wave = (noise(ridges, P + 4.4, (12, 9, 9), 2, 31) - .38) * .0085 + (noise(fbm, P, 9, 3, 33) - .5) * .008 + (noise(ridges, P, (36, 26, 26), 2, 35) - .38) * .0026
    wave += .0045 * np.sin(L * 46 + 1.3) * np.exp(-run / .05)                                        # the free edge is wavy
    R = R + .0050 + wave * step(edge, -.002, .03) + .0011 * np.exp(-((edge - .006) / .003) ** 2) - down
    x, y, z = x + np.sign(L) * (.003 + np.abs(wave) * .6) * np.sin(k), y0 + R * np.cos(T), z0 + R * np.sin(T)
    for s, v in sides.items():                                        # the skirts hang outside the bag
        far = v.at(y, z, walls[s]) + .0045 + wave * .8 * step(edge, 0, .012)
        x = np.where((np.sign(L) == s) & (k > .5), s * np.maximum(s * x, x * s * (1 - step(k, .5, 1.4)) + far * step(k, .5, 1.4)), x)
    shell = np.stack([gaussian_filter(x, (1, 1.5)), y, z], -1)
    P = np.concatenate([shell[:1] + [0, -.0045, 0], shell])                                         # turned in at the hem
    st = np.stack([10 + L, run], -1)
    return sheet(P, np.concatenate([st[:1], st]), CANVAS)


def build():
    parts = [body()]
    parts += pocket(parts[:1], FRONT, (0, .128), .158, .170, .040, 3)
    parts += pocket(parts[:1], LEFT, (-.006, .125), .108, .165, .034, 11)
    lid = flap(parts[:1])
    parts.append(lid)
    for x in (-.104, .104):
        parts += strap([p for p in parts if p["mid"] == CANVAS], FRONT, (x, H - .060), (x * 1.01, .165), .023, buckle=.72)
    base, co, tri, st, mid = 0, [], [], [], []
    for p in parts:                                                   # every face looks outwards: the bakes need it
        t = p["co"][p["tri"]]
        n, c = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), t.mean(1)
        if (n * (c - (c.mean(0) if p["mid"] == STEEL else np.array([0, 0, H / 2])))).sum() < 0:
            p["tri"] = p["tri"][:, ::-1]
        co.append(p["co"])
        tri.append(p["tri"] + base)
        st.append(p["st"][p["tri"]])
        mid.append(np.full(len(p["tri"]), p["mid"]))
        base += len(p["co"])
    co, tri, st, mid = np.vstack(co), np.vstack(tri), np.concatenate(st), np.concatenate(mid)
    ok = np.linalg.norm(np.cross(co[tri[:, 1]] - co[tri[:, 0]], co[tri[:, 2]] - co[tri[:, 0]]), axis=1) > 1e-10
    return co, tri[ok], st[ok], mid[ok]


def look(path, co, tri, mid):
    n = np.cross(co[tri[:, 1]] - co[tri[:, 0]], co[tri[:, 2]] - co[tri[:, 0]])
    vn = np.zeros_like(co)
    for k in range(3):
        np.add.at(vn, tri[:, k], n)
    vn = _look.unit(vn)
    parts = []
    for i, turn in enumerate((180, 215, 275, 140)):
        a = math.radians(turn)
        R = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])
        for m, colour in ((CANVAS, ((.105, .100, .045), .9)), (WEBBING, ((.14, .13, .07), .85)), (STEEL, ((.5, .5, .48), .35))):
            t = tri[mid == m]
            parts.append(dict(co=co @ R.T + [(i - 1.5) * .47, 0, 0], tri=t, uv=np.zeros((len(t), 3, 2)), no=(vn @ R.T)[t], flat=colour))
    im = _look.render(parts, (1880, 560), (0, -3, .55), (0, 0, .20), .56, light="studio", ss=1, floor=None, shadow=1600)
    _look.save(path, im)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--look", help="only a picture of a coarse copy")
    a = a.parse_args()
    if a.look:
        global ROUGH
        ROUGH = 2.4
    co, tri, st, mid = build()
    print("RUCKSACK", len(tri), "triangles", np.round(co.min(0), 3), np.round(co.max(0), 3))
    if a.look:
        look(a.look, co, tri, mid)
        return
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    np.savez(OUT, co=co.astype(np.float32), tri=tri.astype(np.int32), st=st.astype(np.float32), mid=mid.astype(np.int32))


if __name__ == "__main__":
    main()
