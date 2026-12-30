"""A picture of a painted zombie in seconds, without Blender and without waiting for the machine.

    python -X utf8 -I tools/zombie_quick.py out.jpg --who Male_Adult_01:A:walk,Male_Adult_01:B:reach:20 [--from <folder>]
        [--cam full|face|bust|back] [--light alley|torch|studio] [--size 900x900] [--wet 1] [--blood .16]
        [--eye x,y,z --aim x,y,z --fov 24] [--show N|S|AO|BC]

A small rasteriser: skinned resting mesh (.tmp/art/outfits/src, written by zombie_mesh_dump.py), the maps of the body, what
GZ_ZombieLit.shader does with them, three lamps with shadows, the colour grading of VP_Global. For painting; the pictures that are
handed on come from tools/blender/zombie_look.py.
"""
import argparse
import math
import os
import sys
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(os.environ.get("GZ_ROOT") or Path(__file__).resolve().parents[1])
ART = ROOT / "Assets/GameZombie/Art/Characters/Zombies"
SRC = ROOT / ".tmp/art/outfits/src"
F = np.float32
PARENT = {"Spine": "Pelvis", "Spine1": "Spine", "Spine2": "Spine1", "Neck": "Spine2", "Head": "Neck", "MJaw": "Head"}
for _s in "LR":
    PARENT |= {f"{_s} Clavicle": "Spine2", f"{_s} UpperArm": f"{_s} Clavicle", f"{_s} Forearm": f"{_s} UpperArm", f"{_s} Hand": f"{_s} Forearm",
               f"{_s} Thigh": "Pelvis", f"{_s} Calf": f"{_s} Thigh", f"{_s} Foot": f"{_s} Calf", f"{_s} Toe0": f"{_s} Foot"}
POSES = {
    "rest": {},
    "down": {"arms": ((.34, .02, -1), (.16, -.22, -1), (.34, .04, -1), (.16, -.30, -1))},
    "walk": {"arms": ((.36, -.10, -1), (.10, -.62, -.80), (.30, .22, -1), (.10, -.12, -1)), "lean": 12, "head": (8, 10, 14), "legs": (-20, 26, 16, 14)},
    "reach": {"arms": ((.30, -.85, -.30), (-.10, -1, .22), (.34, -.45, -.80), (-.05, -.95, -.10)), "lean": 14, "head": (-6, -8, -10), "legs": (16, 18, -22, 24)},
    "slack": {"arms": ((.22, .10, -1), (.12, -.05, -1), (.26, .10, -1), (.10, .02, -1)), "lean": 17, "head": (16, -14, 20), "legs": (-12, 14, 8, 10)},
}


def rot(axis, deg):
    a = math.radians(deg)
    x, y, z = axis
    c, s, t = math.cos(a), math.sin(a), 1 - math.cos(a)
    return np.array(((t * x * x + c, t * x * y - s * z, t * x * z + s * y), (t * x * y + s * z, t * y * y + c, t * y * z - s * x),
                     (t * x * z - s * y, t * y * z + s * x, t * z * z + c)))


def between(a, b):
    a, b = a / np.linalg.norm(a), np.asarray(b, float) / np.linalg.norm(b)
    v = np.cross(a, b)
    s = np.linalg.norm(v)
    return np.eye(3) if s < 1e-6 else rot(v / s, math.degrees(math.atan2(s, a @ b)))


class Figure:
    def __init__(self, name, stance, spin, shift, jaw=0.0, folder=SRC):
        d = np.load(Path(folder) / f"{name}.npz")
        bones = [str(b)[6:] for b in d["bones"]]
        rest = {b: d["heads"][i].astype(float) for i, b in enumerate(bones)}
        m = {b: np.eye(4) for b in bones}
        def kin(b, n):
            while b:
                if b == n:
                    return True
                b = PARENT.get(b)
            return False
        head = lambda n: (m[n] @ np.append(rest[n], 1))[:3]
        def turn(n, r):
            h, t = head(n), np.eye(4)
            t[:3, :3], t[:3, 3] = r, h - r @ h
            for b in bones:
                if kin(b, n):
                    m[b] = t @ m[b]
        X, Y, Z = np.eye(3)
        p = POSES[stance]
        for n, k in (("Spine", .4), ("Spine1", .35), ("Spine2", .25)):
            turn(n, rot(X, p.get("lean", 0) * k))
        if "head" in p:
            x, y, z = p["head"]
            x -= p.get("lean", 0) * .55
            for n in ("Neck", "Head"):
                turn(n, rot(Z, z / 2) @ rot(Y, y / 2) @ rot(X, x / 2))
        if jaw:
            turn("MJaw", rot(X, jaw))
        if "legs" in p:
            lt, lk, rt, rk = p["legs"]
            for side, t, k in (("L", lt, lk), ("R", rt, rk)):
                turn(side + " Thigh", rot(X, t)); turn(side + " Calf", rot(X, k)); turn(side + " Foot", rot(X, -(t + k) * .8))
        if "arms" in p:
            for side, k, (up, fore) in (("L", 1, p["arms"][:2]), ("R", -1, p["arms"][2:])):
                for n, ch, v in ((f"{side} UpperArm", f"{side} Forearm", up), (f"{side} Forearm", f"{side} Hand", fore)):
                    turn(n, between(head(ch) - head(n), (v[0] * k, v[1], v[2])))
                turn(side + " Hand", rot(X, -14))
        g = np.eye(4)
        g[:3, :3], g[:3, 3] = rot(Z, spin), shift
        t = np.stack([g @ m[b] for b in bones])
        w = d["w"] / np.maximum(d["w"].sum(1, keepdims=True), 1e-6)
        blend = np.einsum("vb,bij->vij", w, t)
        self.pos = (np.einsum("vij,vj->vi", blend[:, :3, :3], d["pos"]) + blend[:, :3, 3]).astype(F)
        n = np.einsum("vij,vj->vi", blend[:, :3, :3], d["nor"])
        self.nor = (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)).astype(F)
        self.tri, self.uv = d["tri"], d["uv"].astype(F)
        self.uv[..., 1] = 1 - self.uv[..., 1]                      # counted from the top, as pictures are
        self.head = (g @ m["Head"] @ np.append(rest["Head"], 1))[:3]


def camera(eye, aim, fov):
    eye, f = np.asarray(eye, float), np.asarray(aim, float) - np.asarray(eye, float)
    f /= np.linalg.norm(f)
    r = np.cross(f, (0, 0, 1.0)); r /= np.linalg.norm(r)
    return np.stack((r, np.cross(r, f), f)), eye, 1 / math.tan(math.radians(fov) / 2)


def draw(figs, cam, w, h, alphas, attributes=True):
    """Z buffer over all figures: figure, triangle and barycentric coordinates of every pixel."""
    axes, eye, zoom = cam
    depth, who, tid, bar = np.full((h, w), 1e9, F), np.full((h, w), -1, np.int16), np.zeros((h, w), np.int32), np.zeros((h, w, 2), F)
    for fi, g in enumerate(figs):
        q = (g.pos - eye) @ axes.T
        iz = 1 / np.maximum(q[:, 2], .02)
        sx, sy = (q[:, 0] * iz * zoom * h / 2 + w / 2), (h / 2 - q[:, 1] * iz * zoom * h / 2)
        tx, ty, tz = sx[g.tri], sy[g.tri], iz[g.tri]
        area = (tx[:, 1] - tx[:, 0]) * (ty[:, 2] - ty[:, 0]) - (tx[:, 2] - tx[:, 0]) * (ty[:, 1] - ty[:, 0])
        lo_x, hi_x = np.maximum(np.floor(tx.min(1)), 0).astype(int), np.minimum(np.ceil(tx.max(1)) + 1, w).astype(int)
        lo_y, hi_y = np.maximum(np.floor(ty.min(1)), 0).astype(int), np.minimum(np.ceil(ty.max(1)) + 1, h).astype(int)
        ok = (np.abs(area) > 1e-6) & (lo_x < hi_x) & (lo_y < hi_y) & (q[g.tri][:, :, 2].min(1) > .03)
        al = alphas[fi]
        for i in np.flatnonzero(ok):
            x0, x1, y0, y1 = lo_x[i], hi_x[i], lo_y[i], hi_y[i]
            px, py = np.arange(x0, x1) + .5, np.arange(y0, y1)[:, None] + .5
            b1 = ((px - tx[i, 0]) * (ty[i, 2] - ty[i, 0]) - (tx[i, 2] - tx[i, 0]) * (py - ty[i, 0])) / area[i]
            b2 = ((tx[i, 1] - tx[i, 0]) * (py - ty[i, 0]) - (px - tx[i, 0]) * (ty[i, 1] - ty[i, 0])) / area[i]
            inn = (b1 >= -1e-4) & (b2 >= -1e-4) & (b1 + b2 <= 1.0001)
            if not inn.any():
                continue
            z = tz[i, 0] * (1 - b1 - b2) + tz[i, 1] * b1 + tz[i, 2] * b2
            d = 1 / z
            inn &= d < depth[y0:y1, x0:x1]
            if not inn.any():
                continue
            c1, c2 = b1 * tz[i, 1] * d, b2 * tz[i, 2] * d
            if al is not None:
                uv = g.uv[i]
                u = uv[0, 0] * (1 - c1 - c2) + uv[1, 0] * c1 + uv[2, 0] * c2
                v = uv[0, 1] * (1 - c1 - c2) + uv[1, 1] * c1 + uv[2, 1] * c2
                n = al.shape[0]
                inn &= al[np.clip((v * n).astype(int), 0, n - 1), np.clip((u * n).astype(int), 0, n - 1)] > 102
            depth[y0:y1, x0:x1][inn] = d[inn]
            if attributes:
                who[y0:y1, x0:x1][inn], tid[y0:y1, x0:x1][inn] = fi, i
                bar[y0:y1, x0:x1][inn] = np.stack((c1[inn], c2[inn]), 1)
    return depth, who, tid, bar


class Maps:
    """The textures of one outfit with their smaller copies, in bytes: about 75 MB."""

    def __init__(self, folder, body, outfit):
        def read(kind, flag=cv2.IMREAD_COLOR):
            for f in (folder, ART):
                p = Path(f) / body / f"T_{body}_{kind}.png"
                if p.exists():
                    a = cv2.imread(str(p), flag)
                    return cv2.cvtColor(a, cv2.COLOR_BGRA2RGBA if a.shape[2] == 4 else cv2.COLOR_BGR2RGB)
            return None
        half = lambda a: cv2.resize(a, (a.shape[1] // 2, a.shape[0] // 2), interpolation=cv2.INTER_AREA)
        bc = read("BC" if outfit == "A" else "BC_" + outfit, cv2.IMREAD_UNCHANGED)
        self.alpha = bc[..., 3].copy()
        mos, ident = half(read("MOS", cv2.IMREAD_UNCHANGED)[..., [0, 1, 3]]), half(read("ID"))      # imported at 1024
        self.level = {"bc": [bc[..., :3].copy()], "n": [read("N")], "mos": [mos], "id": [ident]}
        self.special, lamps = body.startswith("Special_"), read("E") if body.startswith("Special_") else None
        if lamps is not None:
            self.level["e"] = [half(lamps)]
        for l in self.level.values():
            while l[-1].shape[0] > 32:
                l.append(half(l[-1]))

    def sample(self, u, v, lod):
        out = []
        for k, levels in self.level.items():
            want = np.clip(lod - (1 if k in ("mos", "id", "e") else 0), 0, len(levels) - 1.001)
            got = np.zeros((u.size, 3), F)
            for l, a in enumerate(levels):
                w = np.clip(1 - np.abs(want - l), 0, 1)
                m = np.flatnonzero(w)
                n = a.shape[0]
                for s in range(0, m.size, 30000):
                    i = m[s:s + 30000]
                    q = cv2.remap(a, (u[i] * n - .5).astype(F)[None], (v[i] * n - .5).astype(F)[None], cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)[0]
                    got[i] += q * w[i][:, None]
            got /= 255
            out.append(np.where(got > .04045, ((got + .055) / 1.055) ** 2.4, got / 12.92).astype(F) if k in ("bc", "e") else got * 2 - 1 if k == "n" else got)
        return np.concatenate(out, 1)


class Plain:
    """No textures at all: for looking at the shape."""
    alpha, special = None, True

    def __init__(self, *_):
        pass

    def sample(self, u, v, lod):
        return np.broadcast_to(np.array((.40, .37, .33, 0, 0, 1, 0, 1, .32, 0, 0, 0), F), (u.size, 12))


def grade(c):
    c = np.maximum(c * 2 ** .45, 0)
    a, b, cc, d, e, f, cut = 5.555556, .047996, .244161, .386036, 5.301883, .092819, .011361
    log = np.where(c > cut, cc * np.log10(np.maximum(a * c + b, 1e-6)) + d, e * c + f)
    log = (log - .4135884) * 1.22 + .4135884
    c = np.maximum(np.where(log > e * cut + f, (10 ** ((log - d) / cc) - b) / a, (log - f) / e), 0)
    luma = lambda x: (x @ np.array((.2126729, .7151522, .0721750), F))[..., None]
    g = c ** (1 / 2.2)
    t = np.clip(luma(np.clip(g, 0, 1)) - .15, 0, 1)
    soft = lambda x, y: np.where(y < .5, 2 * x * y + x * x * (1 - 2 * y), np.sqrt(np.maximum(x, 0)) * (2 * y - 1) + 2 * x * (1 - y))
    g = soft(g, .5 + (np.array((.42, .49, .56), F) - .5) * (1 - t))
    g = soft(g, .5 + (np.array((.54, .50, .45), F) - .5) * t)
    c = np.maximum(g, 0) ** 2.2
    l = luma(c)
    c = np.maximum(l + (c - l) * 1.09, 0)
    curve = lambda x: ((x * (.2 * x + .24 * .29) + .272 * .02) / (x * (.2 * x + .29) + .272 * .3)) - .02 / .3
    w = 1 / curve(5.3)
    c = np.clip(curve(c * w) * w, 0, 1)
    return np.where(c > .0031308, 1.055 * c ** (1 / 2.4) - .055, 12.92 * c)


def picture(a):
    who = [(w.split(":") + ["A", "walk", "0"][len(w.split(":")) - 1:])[:4] for w in a.who.split(",")]
    figs = [Figure(b, st, float(sp), ((i - (len(who) - 1) / 2) * a.spacing, 0, 0), a.jaw, a.mesh) for i, (b, o, st, sp) in enumerate(who)]
    maps = [(Plain if a.plain else Maps)(a.source, b, o) for b, o, *_ in who]
    wide = (len(who) - 1) * a.spacing
    head = figs[0].head
    side = -1 if a.cam == "back" else 1
    eye, aim, fov = {"full": ((0, -3.0 - wide * .55, 1.62), (0, 0, .90), None), "back": ((0, 3.0 + wide * .55, 1.62), (0, 0, .90), None),
                     "bust": ((0, -1.5 - wide * .9, 1.62), (0, 0, 1.38), None), "face": (head + (0, -.85, .10), head + (0, 0, .075), 24)}[a.cam]
    eye, aim = (np.array([float(v) for v in t.split(",")]) if t else np.asarray(d, float) for t, d in ((a.eye, eye), (a.aim, aim)))
    dist = np.linalg.norm(eye - aim)
    fov = a.fov or fov or math.degrees(2 * math.atan({"bust": .50}.get(a.cam, 1.02) / dist))
    w, h = (int(v) * a.ss for v in a.size.split("x"))
    cam = camera(eye, aim, fov)
    alphas = [m.alpha for m in maps]
    depth, idx, tid, bar = draw(figs, cam, w, h, alphas)

    if a.light == "studio":
        lamps = [((-2, -3 * side, 3.2), (0, 0, 1.1), .9, 4.2, (1, .97, .92), 70), ((2.6, -1.6 * side, 2.2), (0, 0, 1.1), .3, 3.4, (.85, .92, 1), 80)]
        sky, back = np.array((.45, .47, .52)) * .8, (.05, .05, .055)
    else:
        torch = eye + (.10, .02, -.12)
        near = max(np.linalg.norm(torch - aim), .5)
        lamps = [((-1.7, -1.25 * side, 4.7), (0, .15 * side, .7), 1.05 if a.light == "alley" else .35, 4.0, (1, .62, .27), 130),
                 ((2.4, 2.2 * side, 2.7), (0, 0, 1.2), .42, 3.2, (.60, .80, 1), 90),
                 (torch, aim, (.16 if a.light == "alley" else .75) * (.55 if near < 1.6 else 1), near, (1, .94, .84), 58)]
        sky, back = np.array((.12, .16, .26)) * .42, (.012, .011, .012)
    out = np.empty((h, w, 3), F)
    out[:] = back
    if a.light != "studio":                                       # a wall behind, lit by the lamp
        gy = np.linspace(1, 0, h, dtype=F)[:, None]
        out[:] = (np.array((.055, .036, .018), F) * (.35 + .9 * gy)[..., None])
    hit = idx >= 0
    axes, _, zoom = cam
    gather = {}
    for fi, g in enumerate(figs):
        m = idx == fi
        if not m.any():
            continue
        t, b1, b2 = tid[m], bar[m][:, 0:1], bar[m][:, 1:2]
        b0 = 1 - b1 - b2
        tri = g.tri[t]
        P = g.pos[tri[:, 0]] * b0 + g.pos[tri[:, 1]] * b1 + g.pos[tri[:, 2]] * b2
        N = g.nor[tri[:, 0]] * b0 + g.nor[tri[:, 1]] * b1 + g.nor[tri[:, 2]] * b2
        uv = g.uv[t]
        UV = uv[:, 0] * b0 + uv[:, 1] * b1 + uv[:, 2] * b2
        e1, e2 = g.pos[tri[:, 1]] - g.pos[tri[:, 0]], g.pos[tri[:, 2]] - g.pos[tri[:, 0]]
        d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
        det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]
        Tx, Ty = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / det, -(e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) / det
        V = eye.astype(F) - P
        far = np.linalg.norm(V, axis=1, keepdims=True)
        V = V / far
        N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-6)
        flip = (N * V).sum(1, keepdims=True) < -.15
        N = np.where(flip, -N, N)
        Tx -= N * (Tx * N).sum(1, keepdims=True); Ty -= N * (Ty * N).sum(1, keepdims=True)
        scale = np.linalg.norm(Tx, axis=1)                         # metres for the whole width of the atlas
        Tx /= np.maximum(scale, 1e-9)[:, None]; Ty /= np.maximum(np.linalg.norm(Ty, axis=1, keepdims=True), 1e-9)
        pixel = far[:, 0] * 2 / (zoom * h)
        lod = np.log2(np.maximum(pixel / np.maximum(scale, 1e-6) * 2048, 1e-3)) + .25
        s = maps[fi].sample(UV[:, 0], UV[:, 1], lod)
        base, nm, (metal, ao, smooth), (skin, cloth, order) = s[:, :3], s[:, 3:6], s[:, 6:9].T, s[:, 9:12].T
        r, gg, bb = base.T.copy()
        blood = np.clip((order - (1 - a.blood - .03)) / .08, 0, 1)
        blood = blood * blood * (3 - 2 * blood)
        soak = np.maximum(np.clip(skin + cloth, 0, 1), order > .98)
        blood = blood * (.25 + .75 * soak)
        dep = 1.15 + (.55 - 1.15) * np.clip((order - (1 - a.blood)) * 4, 0, 1)
        lin = lambda v: ((v + .055) / 1.055) ** 2.4 if v > .04045 else v / 12.92
        red = np.array([lin(v) for v in ((.36, .045, .036) if a.wet else (.17, .012, .010))], F)
        base = base + (red * dep[:, None] - base) * (.88 * blood)[:, None]
        smooth = smooth + (((.62 - .2 * cloth) - smooth) * .8 if a.wet else (.5 - smooth) * .7) * blood
        if a.wet and not maps[fi].special:
            wet = np.clip((r / (np.maximum(gg, bb) + .004) - 5) * .4, 0, 1) * np.clip((.24 - r) * 8, 0, 1) * a.wet
            smooth = smooth + (.75 - .35 * cloth - smooth) * wet
        n = Tx * nm[:, 0:1] + Ty * nm[:, 1:2] + N * np.maximum(nm[:, 2:3], .05)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
        if a.clay:
            base, smooth = np.full_like(base, .4), np.full_like(smooth, .35)
        rough = np.maximum((1 - smooth) ** 2, .004)
        col = base * sky.astype(F) * ao[:, None] * .9
        nv = np.clip((n * V).sum(1), 1e-3, 1)
        col += (.04 + (np.maximum(smooth, .04) - .04) * (1 - nv) ** 5)[:, None] * sky.astype(F) * ao[:, None]
        if s.shape[1] > 12:
            col += s[:, 12:15] * 2.2                                 # its lamps
        shiny = .04 + (base - .04) * metal[:, None]
        base = base * (1 - metal[:, None])
        gather[fi] = [m, P, n, V, base, rough, nv, col, ao, N, shiny]
    for at, to, power, ref, colour, angle in lamps:
        lc = camera(at, to, min(angle, 120))
        size = 1400
        sd, *_ = draw(figs, lc, size, size, alphas, False)
        lf = lc[0][2]
        for fi, (m, P, n, V, base, rough, nv, col, ao, N, shiny) in gather.items():
            L = np.asarray(at, F) - P
            d = np.linalg.norm(L, axis=1, keepdims=True)
            L = L / d
            q = (P + N * .006 - np.asarray(at, F)) @ lc[0].T.astype(F)
            u, v = q[:, 0] / q[:, 2] * lc[2] * size / 2 + size / 2, size / 2 - q[:, 1] / q[:, 2] * lc[2] * size / 2
            lit = np.zeros(len(P), F)
            for ox in (-1.5, -.5, .5, 1.5):
                for oy in (-1.5, -.5, .5, 1.5):
                    iu, iv = np.clip((u + ox).astype(int), 0, size - 1), np.clip((v + oy).astype(int), 0, size - 1)
                    lit += (sd[iv, iu] > q[:, 2] - .008) / 16
            cone = np.clip((-(L @ lf.astype(F)) - math.cos(math.radians(angle / 2))) / (.25 * (1 - math.cos(math.radians(angle / 2))) + 1e-4), 0, 1)
            nl = np.clip((n * L).sum(1), 0, 1)
            H = L + V
            H /= np.maximum(np.linalg.norm(H, axis=1, keepdims=True), 1e-6)
            nh, lh = np.clip((n * H).sum(1), 0, 1), np.clip((L * H).sum(1), 0, 1)
            r2 = rough * rough
            spec = r2 / np.maximum((nh * nh * (r2 - 1) + 1) ** 2 * np.maximum(lh * lh, .1) * (rough * 4 + 2), 1e-7)
            e = power * (ref / d[:, 0]) ** 2 * nl * lit * cone
            col += (base + np.minimum(spec, 1500)[:, None] * shiny) * (e[:, None] * np.asarray(colour, F))
    for fi, (m, P, n, V, base, rough, nv, col, ao, N, shiny) in gather.items():
        out[m] = {"N": n * .5 + .5, "S": np.repeat((1 - np.sqrt(rough))[:, None], 3, 1), "AO": np.repeat(ao[:, None], 3, 1), "BC": base}.get(a.show, col)
    glow = cv2.GaussianBlur(np.clip(out - .92, 0, 4), (0, 0), 9 * a.ss)
    if not a.show:
        out = grade(out + glow * .5)
    out = cv2.resize(np.clip(out, 0, 1).astype(F), (w // a.ss, h // a.ss), interpolation=cv2.INTER_AREA)
    cv2.imwrite(a.out, (out[..., ::-1] * 255 + .5).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 92])


def main():
    p = argparse.ArgumentParser()
    p.add_argument("out")
    p.add_argument("--who", default="Male_Adult_01:A:walk")
    p.add_argument("--from", dest="source", default=str(ART))
    p.add_argument("--cam", default="full")
    p.add_argument("--light", default="alley")
    p.add_argument("--blood", type=float, default=.16)
    p.add_argument("--size", default="900x900")
    p.add_argument("--ss", type=int, default=2)
    p.add_argument("--spacing", type=float, default=.95)
    p.add_argument("--jaw", type=float, default=0)
    p.add_argument("--wet", type=float, default=1, help="0 = the shader of 0.6.2")
    p.add_argument("--clay", action="store_true")
    p.add_argument("--plain", action="store_true", help="no textures: light on memory")
    p.add_argument("--mesh", default=str(SRC), help="folder of the .npz meshes")
    p.add_argument("--show", default="")
    p.add_argument("--eye"); p.add_argument("--aim"); p.add_argument("--fov", type=float)
    picture(p.parse_args())


if __name__ == "__main__":
    main()
