"""New body textures of the survivors: real folds, sewn hems, weave, dirt, sweat, pores. Same UVs, same size, same names.

    python -X utf8 -I tools/art/survivor_cloth.py Nurse [--out <folder with Survivor_*>] [--no-folds]

Reads the textures and the mesh the game has now (body.npz of tools/blender/survivor_gear.py), solves the folds in the rifle pose
(_wrinkles.py) and writes T_Survivor_<Name>_{BC,N,MOS}.png. MOS: metallic, occlusion, cloth (0 skin and hair .. 1 cloth), smoothness.
"""
import argparse
import os
import sys
import time

import cv2
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "blender")]
import _head  # noqa: E402
import _look as look  # noqa: E402
import _paintlib as p  # noqa: E402
import _wrinkles as w  # noqa: E402
import survivor_pose as sp  # noqa: E402
from _paintlib import fbm, mix, srgb, step  # noqa: E402

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(HERE))
WORK = os.path.join(ROOT, ".tmp", "asset-work", "gear")
SURVIVORS = sp.originals()
DUST, MUD = srgb(142, 122, 98), srgb(74, 60, 46)
BLOOD = np.array([1.50, 2.75, 3.25], np.float32)               # how much of red, green, blue dried blood swallows
DRIED = srgb(78, 24, 17)

# UV islands of the three Rocketbox bodies. sew: garments solved as one sheet.
MALE = dict(upper=[0, 7, 2, 3, 8, 10], lower=[6, 1], head=[4], eye=[16, 17], hand=[9, 11], shoe=[12, 13], sole=[14, 15], sew=(("shirt", [0, 7, 2, 3]), ("trousers", [6, 1])))
FEMALE = dict(upper=[4, 1, 5], lower=[2, 0], head=[16], eye=[24, 25], arm=[12, 6], hand=[9, 14], shoe=[11, 3], sole=[10, 15], mask=[52], hair=list(range(17, 21)) + list(range(26, 44)),
              sew=(("tunic", [4]), ("trousers", [2, 0])))
BODY = {
    "Worker": dict(MALE, helmet=[18, 19], mask=[135], glove=[9, 11]),
    "Mechanic": dict(MALE, scarf=[18]),
    "Guard": dict(upper=[0, 5, 2, 3], lower=[4, 1, 20], head=[9], eye=[68, 69], arm=[10, 12], hand=[13, 11], shoe=[96, 14], sole=[97, 98], mask=[99], cap=[17], leather=[19, 15, 16, 18, 93],
                  iron=[29, 30, 31, 32, 42, 43, 44, 45, 49, 79], tie=[7], sew=(("shirt", [0, 5, 2, 3]), ("trousers", [4, 1]))),
    "Nurse": dict(FEMALE),
    "Vendor": dict(FEMALE, hat=[61, 62]),
    "Doctor": dict(upper=[2, 19, 13, 3, 7, 14, 15, 10, 16, 12, 17], lower=[5, 0], shirt=[4], head=[9], eye=[21, 22], hand=[18, 11], shoe=[6, 8], sole=[20, 51], mask=[63], hair=list(range(23, 51)),
                   sew=(("coat", [2, 19, 13]), ("trousers", [5, 0]))),
}
STYLE = {
    "Worker": dict(upper="cotton", lower="denim", dirt=1.25, sweat=.8, blood=.10),
    "Mechanic": dict(upper="cotton", lower="denim", dirt=1.2, sweat=.7, blood=.12, oil=1.0),
    "Guard": dict(upper="poplin", lower="twill", dirt=.9, sweat=1.0, blood=.15, dull=.14, dark=.92),
    "Nurse": dict(upper="poplin", lower="poplin", dirt=.95, sweat=.75, blood=.75, splash=((.150, -.05, .965, .075), (-.085, -.11, 1.13, .040), (-.10, -.10, .60, .050), (-.33, 0, 1.12, .045))),
    "Vendor": dict(upper="poplin", lower="cotton", dirt=1.0, sweat=.8, blood=.10, dull=.08, dark=.94),
    "Doctor": dict(upper="twill", lower="twill", dirt=.95, sweat=.45, blood=.75, dull=.10, dark=.86,
                   splash=((-.105, -.14, 1.10, .085), (.46, -.03, 1.00, .065), (-.13, .10, .74, .06), (.07, -.1, .45, .035))),
}


def picture(path):
    return cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_UNCHANGED)[::-1]


class Body:
    def __init__(self, name, size=2048, textures=True):
        self.name, self.size, self.what, self.style = name, size, BODY[name], STYLE[name]
        z = np.load(os.path.join(WORK, name, "body.npz"))
        self.co, self.tri, self.uv, self.no, self.w = z["co"], z["tri"], z["uv"], z["no"], z["w"].astype(float)
        self.bones = [str(b) for b in z["bones"]]
        self.at = {b: h.astype(np.float32) for b, h in zip(self.bones, z["heads"])}
        self.isl = islands(self.tri, self.uv)
        self.pose = sp.Body(name)
        self.sheets = {}
        if not textures:
            return
        xy = self.uv.reshape(-1, 2) * size
        ids, bar, _ = look.raster(xy, np.zeros(len(xy)), np.arange(len(xy)).reshape(-1, 3), size, size)
        self.cover = (ids >= 0).reshape(size, size)
        s = self.s = p.Sheet(self.cover)
        self.t, self.b = ids[s.at].astype(np.int32), bar[s.at].astype(np.float32)
        del ids, bar
        s.pos, s.nor = self.corners(self.co[self.tri]), self.corners(self.no)
        s.nor /= np.maximum(np.linalg.norm(s.nor, axis=1, keepdims=True), 1e-6)
        s.isl = self.isl[self.t].astype(np.int32)
        stem = os.path.join(SURVIVORS, f"Survivor_{name}", f"T_Survivor_{name}")
        bc, nm, mos = (picture(f"{stem}_{k}.png") for k in ("BC", "N", "MOS"))           # stay bytes: only covered texels are unpacked
        self.alpha = bc[..., 3].astype(np.float32) / 255 if bc.shape[2] == 4 else None
        s.bc = p.to_linear(s.flat(bc)[:, 2::-1].astype(np.float32) / 255)
        s.n = s.flat(nm)[:, 2::-1].astype(np.float32) / 127.5 - 1
        s.n /= np.maximum(np.linalg.norm(s.n, axis=1, keepdims=True), 1e-6)
        s.mos = s.flat(mos)[:, [2, 1, 0, 3]].astype(np.float32) / 255
        del bc, nm, mos
        q = self.co[self.tri]
        a3 = np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=1) / 2
        d1, d2 = self.uv[:, 1] - self.uv[:, 0], self.uv[:, 2] - self.uv[:, 0]
        a2 = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2
        n = self.isl.max() + 1
        self.dense = np.sqrt(np.bincount(self.isl, a2, n) / np.maximum(np.bincount(self.isl, a3, n), 1e-9)) * size
        s.dense = self.dense[s.isl].astype(np.float32)
        x = s.at % size + .5
        y = s.at // size + .5
        s.uvm = np.stack([x, y], 1).astype(np.float32) / s.dense[:, None]     # metres along the sheet
        s.coarse = None
        path = os.path.join(WORK, name, "body_ao.npz")
        self.ao = np.ones(len(s), np.float32)
        if os.path.exists(path):
            a = np.load(path)["ao"].astype(np.float32)
            c = cv2.resize(self.cover.astype(np.float32), a.shape[::-1], interpolation=cv2.INTER_AREA) > .999
            near = ndimage.distance_transform_edt(~c, return_distances=False, return_indices=True)
            a = cv2.resize(a[near[0], near[1]], (size, size), interpolation=cv2.INTER_CUBIC)
            self.ao = np.clip(s.flat(a), 0, 1)
            # hair cards, pouches and buckles are drawn from both sides by two faces in one place; each took the other for a wall
            c = q.mean(1)
            _, k, count = np.unique(np.round(c * 2e4).astype(np.int64), axis=0, return_inverse=True, return_counts=True)
            twin = count[k.ravel()] > 1
            self.ao[twin[self.t]] = .80
            self.ao[self.of("eye")] = np.maximum(self.ao[self.of("eye")], .75)
            print(f"  {twin.sum()} faces lie back to back: open to the light", flush=True)
        self.height = np.zeros(len(s), np.float32)

    def corners(self, a, some=400000):
        """Values at the triangle corners (t, 3, c) -> per texel."""
        a = a.astype(np.float32)
        return np.concatenate([np.einsum("nk,nkc->nc", self.b[i:i + some], a[self.t[i:i + some]]) for i in range(0, len(self.t), some)])

    def of(self, *regions):
        ids = [i for r in regions for i in self.what.get(r, [])]
        return np.isin(self.s.isl, ids)

    def noise(self, per_metre, octaves=4, seed=0, shift=0.0):
        """Broad noise, solved on every fourth texel."""
        s = self.s
        if s.coarse is None:
            s.coarse = s.full(s.pos)[::4, ::4].reshape(-1, 3)
        k = self.size // 4
        a = fbm(s.coarse + shift, per_metre, octaves, seed).reshape(k, k)
        return s.flat(cv2.resize(a, (self.size, self.size), interpolation=cv2.INTER_LINEAR))

    def weight(self, *parts):
        k = [i for i, b in enumerate(self.bones) if any(x in b for x in parts)]
        a = self.w[:, k].sum(1)
        return self.corners(a[self.tri][..., None])[:, 0]

    # ------------------------------------------------ folds
    def limb(self, q, first, second, third):
        """Position along a limb (0 first joint, 1 second, 2 third) and its direction, for points on either side."""
        t, axis = np.zeros(len(q)), np.zeros((len(q), 3))
        for s, side in ((1, "L"), (-1, "R")):
            on = q[:, 0] * s >= 0
            a, b, c = (self.at[f"Bip01 {side} {x}"] for x in (first, second, third))
            u, v = b - a, c - b
            k1 = ((q[on] - a) @ u) / (u @ u)
            k2 = ((q[on] - b) @ v) / (v @ v)
            low = k1 > 1 - 1e-6
            t[on] = np.where(low, 1 + np.maximum(k2, 0), k1)
            axis[on] = np.where(low[:, None], v / np.linalg.norm(v), u / np.linalg.norm(u))
        return t, axis

    def garment(self, kind, ids, state="low", say=print):
        """Solve the folds of one garment (islands `ids`). Kept in self.sheets[kind]."""
        t0 = time.time()
        inside = np.isin(self.isl, ids)
        on = np.flatnonzero(inside)
        used, local = np.unique(self.tri[on], return_inverse=True)
        first, wt, good = w.weld(self.co[used], local.reshape(-1, 3))
        on, wt = on[good], wt[good]
        src = used[first]
        co, W = self.co[src], self.w[src] / self.w[src].sum(1, keepdims=True)
        moves = self.pose.pose(state, "Rifle")
        M = np.array([moves.get(b, np.eye(4)) for b in self.bones])
        moved = np.einsum("vij,vj->vi", np.einsum("vb,bij->vij", W, M), np.c_[co, np.ones(len(co))])[:, :3]
        no, mno = w.normals(co, wt), w.normals(moved, wt)
        arm = W[:, [i for i, b in enumerate(self.bones) if any(x in b for x in ("UpperArm", "Forearm", "Hand", "Finger"))]].sum(1)
        zlo, zhi = co[:, 2].min(), co[:, 2].max()
        neck, belt = self.at["Bip01 Neck"][2], self.at["Bip01 Spine"][2] + .03
        bell = lambda x, m, s: np.exp(-((x - m) / s) ** 2)

        def slack(m, d, e, f):
            """Extra length of a thread at m running along d: more where a garment is gathered or bends a lot."""
            down = d[:, 2] ** 2
            if kind == "trousers":
                tl, ax = self.limb(m, "Thigh", "Calf", "Foot")
                along = (d * ax).sum(1) ** 2
                return .015 + along * (.13 * bell(tl, 1.0, .24) + .17 * bell(tl, 1.88, .17) + .07 * bell(tl, .05, .25)) + (1 - along) * .02
            ta, ax = self.limb(m, "UpperArm", "Forearm", "Hand")
            along = (d * ax).sum(1) ** 2
            a = f.take(arm)
            a = (a[e[:, 0]] + a[e[:, 1]]) / 2
            sleeve = .015 + along * (.15 * bell(ta, 1.0, .30) + .13 * bell(ta, 1.85, .22) + .07 * bell(ta, .15, .2)) + (1 - along) * .02
            if kind == "shirt":                     # tucked in: it bags over the belt
                trunk = .015 + down * (.16 * bell(m[:, 2], zlo + .05, .08) + .05 * bell(m[:, 2], zlo + .20, .10)) + (1 - down) * .02
            elif kind == "tunic":
                trunk = .015 + down * .07 * bell(m[:, 2], zlo + .28, .13) + (1 - down) * .055 * step(m[:, 2], neck - .12, zlo + .10)
            else:                                   # a coat hangs from its half belt
                trunk = .015 + down * .10 * bell(m[:, 2], belt + .07, .07) + (1 - down) * (.015 + .06 * step(m[:, 2], belt + .02, belt - .12))
            return trunk * (1 - a) + sleeve * a

        # what lies over the cloth keeps it down; where it is sewn to another part it stays put
        others = np.flatnonzero(~inside)
        above = [w.sample(self.co, self.tri[others], .006)]
        path = os.path.join(WORK, self.name, "low.npz")
        if os.path.exists(path):
            z = np.load(path)
            above.append(w.sample(z["co"], z["tri"], .006))
        above = cKDTree(np.concatenate(above))
        key = lambda v: np.round(self.co[v] * 2e4).astype(np.int64)
        both = set(map(tuple, np.unique(key(self.tri[others].ravel()), axis=0)))
        sewn = np.array([tuple(k) in both for k in key(src)])
        e, *_ = w.edges_of(wt)
        e = e[sewn[e].all(1)]
        still = np.concatenate([co[e[:, 0]] * (1 - k) + co[e[:, 1]] * k for k in np.linspace(0, 1, 9)] + [co[sewn]]) if len(e) else co[sewn]
        still = cKDTree(still) if len(still) else None

        def reach(q, n):
            r = np.full(len(q), {"shirt": .026, "tunic": .027, "coat": .030, "trousers": .026}[kind])
            r *= 1 - .86 * step(q[:, 2], neck - .02, neck + .01)        # collar
            r *= 1 - .5 * step(q[:, 2], neck - .085, neck - .035)
            if kind == "trousers":
                r *= 1 - .6 * step(q[:, 2], zhi - .09, zhi - .02)
            r = np.minimum(r, np.clip(room(above, q, n) - .0015, 0, 1))
            if still is not None:
                r = np.minimum(r, still.query(q)[0] * .6)
            return r

        f, h, x, n = w.fold(co, no, wt, moved, mno, slack, reach, levels=((.048, 260, .9), (.024, 260, .9), (.012, 0, 0)), floor=.90, seed=len(self.name))
        self.sheets[kind] = dict(faces=on, wt=wt, src=src, co=co, no=no, fine=f, height=h, x=x, sewn=sewn, above=above)
        say(f"  folds {kind}: {len(x)} points, height {np.percentile(h * 1000, 50):.1f} / {np.percentile(h * 1000, 95):.1f} / {h.max() * 1000:.0f} mm, {time.time() - t0:.0f} s", flush=True)
        return self.sheets[kind]

    def lay(self, kind):
        """The heights of a solved garment into the atlas."""
        q = self.sheets[kind]
        f, h = q["fine"], np.maximum(q["height"], -.0008)
        uv = np.einsum("tcj,tjk->tck", f.corner, self.uv[q["faces"]][f.face]) * self.size
        ids, bar, _ = look.raster(uv.reshape(-1, 2), np.zeros(uv.shape[0] * 3), np.arange(uv.shape[0] * 3).reshape(-1, 3), self.size, self.size)
        out = np.zeros(self.size * self.size, np.float32)
        hit = ids >= 0
        out[hit] = (bar[hit] * h[f.t[ids[hit]]]).sum(1)
        k = np.isin(self.s.isl, np.unique(self.isl[q["faces"]]))
        self.height[k] = out[self.s.at[k]]

    def mesh(self, total=24600):
        """LOD0 with the clothes refined and their folds in the outline; together with the gear at most `total` triangles.
        Shading normals stay those of the smooth garment: the normal map holds the folds. Blender's axes, for survivor_pack.py."""
        path = os.path.join(WORK, self.name, "low.npz")
        gear, vest = 7000, None
        if os.path.exists(path):
            z = np.load(path)
            gear, some = len(z["tri"]), np.isin(z["piece"], [i for i, s in enumerate(z["names"]) if str(s) == "vest"])
            vest = cKDTree(w.sample(z["co"], z["tri"][some], .006)) if some.any() else None
        done = np.zeros(len(self.tri), bool)
        for q in self.sheets.values():
            done[q["faces"]] = True
        for edge in np.arange(.027, .075, .003):
            fines = {}
            for kind, q in self.sheets.items():
                f = fines[kind] = w.Fine(q["wt"])
                while f.split(w.smooth_surface(q["co"], q["no"], q["wt"], f.owner, f.bary), edge) is not None:
                    pass
            if sum(len(f.t) for f in fines.values()) + (~done).sum() + gear <= total:
                break
        parts = []
        for kind, q in self.sheets.items():
            on, f = q["faces"], fines[kind]
            flat = (q["co"][q["wt"][f.owner]] * f.bary[..., None]).sum(1)
            p = w.smooth_surface(q["co"], q["no"], q["wt"], f.owner, f.bary)
            held = np.where(f.bary > 1e-6, q["sewn"][q["wt"][f.owner]], True).all(1)
            g = q["fine"]
            d, i = cKDTree(w.smooth_surface(q["co"], q["no"], q["wt"], g.owner, g.bary)).query(p, 4)
            k = 1 / (d + 1e-4) ** 2
            n = w.normals(p, f.t)
            out = ((p - flat) * n).sum(1) + (q["height"][i] * k).sum(1) / k.sum(1)
            side = p - flat - ((p - flat) * n).sum(1, keepdims=True) * n
            out = np.minimum(out, np.maximum(room(q["above"], flat, n) - .0025, -.004))     # pressed flat under straps and bags
            if vest is not None:                        # nobody sees the folds in there, and a big face of the vest cuts corners when the back bends
                out = np.minimum(out, np.maximum(room(vest, flat, n) - .0085, -.002))
            p = flat + side + n * out[:, None]
            p[held] = flat[held]                        # an edge shared with an unrefined part stays straight
            face = on[f.face]
            corner = lambda a: np.einsum("tcj,tjk->tck", f.corner, a[face])
            parts.append((p, f.t, corner(self.uv), w.unit(corner(self.no)), self.follow(p, w.normals(p, f.t), f.take(self.w[q["src"]]))))
        rest = self.tri[~done]
        used, idx = np.unique(rest, return_inverse=True)
        parts.insert(0, (self.co[used], idx.reshape(-1, 3), self.uv[~done], self.no[~done], self.w[used]))
        base = np.cumsum([0] + [len(q[0]) for q in parts])
        W = np.concatenate([q[4] for q in parts])
        k = np.argsort(-W, 1)[:, 4:]
        np.put_along_axis(W, k, 0, 1)
        out = dict(co0=np.concatenate([q[0] for q in parts]), tri0=np.concatenate([q[1] + b for q, b in zip(parts, base)]), uv0=np.concatenate([q[2] for q in parts]),
                   no0=np.concatenate([q[3] for q in parts]), w0=W / W.sum(1, keepdims=True))
        print(f"  mesh: {len(self.tri)} -> {len(out['tri0'])} triangles at {edge * 1000:.0f} mm, with gear {len(out['tri0']) + gear}", flush=True)
        return out

    def follow(self, p, n, own):
        """Cloth that lies under a strap takes the strap's bone weights, so it does not come through when the shoulder moves."""
        path = os.path.join(WORK, self.name, "low.npz")
        if not os.path.exists(path):
            return own
        z = np.load(path)
        over = [i for i, s in enumerate(z["names"]) if str(s).rstrip("-1") in ("strap", "web", "sling", "belt", "chest", "armband", "vest")]
        on = np.isin(z["piece"], over)
        if not on.any():
            return own
        s = w.sample(z["co"], z["tri"][on], .006, z["w"])
        d, i = cKDTree(s[0]).query(p, 6)
        v = s[0][i[:, 0]] - p
        up = (v * n).sum(1)
        off = np.linalg.norm(v - up[:, None] * n, axis=1)
        k = (1 - step(off, .006, .024)) * ((up > -.008) & (up < .022))
        c = 1 / (d + 5e-4) ** 2
        theirs = (s[1][i] * (c / c.sum(1, keepdims=True))[..., None]).sum(1)
        print(f"  under straps: {(k > .5).sum()} of {len(p)} points move with them", flush=True)
        return (own * (1 - k[:, None]) + theirs * k[:, None]).astype(own.dtype)

    # ------------------------------------------------ seams and hems
    def lines(self, ids):
        """Distance in metres to the nearest hem (open edge) and to the nearest seam (edge cut in the UVs), inside each island."""
        on = np.isin(self.isl, ids)
        tri, uv = self.tri[on], self.uv[on]
        isl = self.isl[on]
        used, local = np.unique(tri, return_inverse=True)
        _, inv = np.unique(np.round(self.co[used] * 2e4).astype(np.int64), axis=0, return_inverse=True)
        t = inv.ravel()[local.reshape(-1, 3)]
        e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
        u = np.concatenate([uv[:, [0, 1]], uv[:, [1, 2]], uv[:, [2, 0]]])
        own = np.tile(isl, 3)
        turn = e[:, 0] > e[:, 1]
        e[turn], u[turn] = e[turn][:, ::-1], u[turn][:, ::-1]
        _, inv, count = np.unique(e, axis=0, return_inverse=True, return_counts=True)
        inv = inv.ravel()
        order = np.argsort(inv, kind="stable")
        start = np.cumsum(np.r_[0, count[:-1]])
        two = np.flatnonzero(count == 2)
        a, b = order[start[two]], order[start[two] + 1]
        cut = np.abs(u[a] - u[b]).max((1, 2)) > 1e-4
        seam = np.r_[a[cut], b[cut]]
        hem = order[start[count == 1]]
        out = []
        for some in (hem, seam):
            im = np.zeros((self.size, self.size), np.int32)
            for k in some:
                q = np.round(u[k] * self.size * 16).astype(int)
                cv2.line(im, tuple(map(int, q[0])), tuple(map(int, q[1])), int(own[k]) + 1, 1, cv2.LINE_8, 4)
            if not im.any():
                out.append(np.full(len(self.s), 9., np.float32))
                continue
            d, near = ndimage.distance_transform_edt(im == 0, return_indices=True)
            same = im[near[0], near[1]] - 1
            d = self.s.flat(d.astype(np.float32)) / self.s.dense
            out.append(np.where(self.s.flat(same) == self.s.isl, d, 9.).astype(np.float32))
        return out

    # ------------------------------------------------ heights -> slopes and creases, island by island
    def relief(self, height, ids, soft=1.6):
        s = self.s
        slope, crease, ridge = np.zeros((len(s), 2), np.float32), np.zeros(len(s), np.float32), np.zeros(len(s), np.float32)
        number = np.full(self.size * self.size, -1, np.int32)
        number[s.at] = np.arange(len(s))
        number = number.reshape(self.size, self.size)
        for i in ids:
            k = np.flatnonzero(s.isl == i)
            if len(k) < 50:
                continue
            y, x = s.at[k] // self.size, s.at[k] % self.size
            pad = 40
            y0, y1, x0, x1 = max(0, y.min() - pad), min(self.size, y.max() + pad + 1), max(0, x.min() - pad), min(self.size, x.max() + pad + 1)
            m = np.zeros((y1 - y0, x1 - x0), bool)
            m[y - y0, x - x0] = True
            h = np.zeros(m.shape, np.float32)
            h[y - y0, x - x0] = height[k]
            near = ndimage.distance_transform_edt(~m, return_distances=False, return_indices=True)
            h = h[near[0], near[1]]
            d = self.dense[i]
            hs = cv2.GaussianBlur(h, (0, 0), soft) if soft else h
            slope[k, 0] = (cv2.Sobel(hs, cv2.CV_32F, 1, 0, ksize=3) / 8 * d)[y - y0, x - x0]
            slope[k, 1] = (cv2.Sobel(hs, cv2.CV_32F, 0, 1, ksize=3) / 8 * d)[y - y0, x - x0]
            for sig, g in ((.0045, .8), (.011, 1.0), (.026, .8)):
                r = sig * d
                b = cv2.GaussianBlur(h, (0, 0), r) - hs
                v = np.clip(b[y - y0, x - x0] / (sig * .32), -1, 1)
                crease[k] += np.maximum(v, 0) * g
                ridge[k] += np.maximum(-v, 0) * g
        return slope, np.clip(crease / 1.7, 0, 1), np.clip(ridge / 1.7, 0, 1)


def room(above, q, n, aside=.007, reach=.034):
    """How far a point can move along its normal before it meets one of the points `above`."""
    d, i = above.query(q, 32, distance_upper_bound=reach)
    v = np.where(np.isfinite(d)[..., None], above.data[np.minimum(i, above.n - 1)] - q[:, None], 9.)
    up = np.einsum("qkc,qc->qk", v, n)
    off = np.linalg.norm(v - up[..., None] * n[:, None], axis=2)
    return np.where((up > -.006) & (off < aside), up, 9.).min(1)


def islands(tri, uv):
    """Same numbering as the list this file was written from (connected UV corners)."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    key = np.round(uv.reshape(-1, 2) * 16384).astype(np.int64)
    k = np.c_[tri.reshape(-1), key]
    _, ids = np.unique(k, axis=0, return_inverse=True)
    ids = ids.reshape(-1, 3)
    n = ids.max() + 1
    a, b = np.r_[ids[:, 0], ids[:, 1]], np.r_[ids[:, 1], ids[:, 2]]
    _, lab = connected_components(coo_matrix((np.ones(len(a)), (a, b)), shape=(n, n)), directed=False)
    return lab[ids[:, 0]]


def cloth(kind, uvm, pos):
    """Weave of one cloth: height in metres, brightness factor, roughness."""
    u, v = uvm[:, 0], uvm[:, 1]
    if kind == "denim":
        t = .5 + .5 * np.sin(2 * np.pi * (u * .55 + v) / .0031)
        fleck = fbm(np.c_[u * 160, v * 520, pos[:, 0] * 0], 1.0, 2, 71)
        return t * .00022, .86 + .10 * t + .22 * (fleck - .5) * 2, .90
    if kind == "twill":
        t = .5 + .5 * np.sin(2 * np.pi * (u + v) / .0030)
        slub = fbm(np.c_[u * 90, v * 420, pos[:, 0] * 0], 1.0, 2, 72)
        return t * .00016, .93 + .06 * t + .14 * (slub - .5), .88
    slub_u = fbm(np.c_[u * 380, v * 45, pos[:, 0] * 0], 1.0, 2, 73)
    slub_v = fbm(np.c_[u * 45, v * 380, pos[:, 0] * 0], 1.0, 2, 74)
    t = p.plain_weave(u, v, .0024)
    k = 1.0 if kind == "cotton" else .7
    return (t * .00012 + (slub_u + slub_v - 1) * .00030) * k, .95 + .05 * t + .20 * k * (slub_u + slub_v - 1), .92 if kind == "cotton" else .84


def paint(b, folds=True):
    s, y = b.s, b.style
    n = len(s)
    colour, normal = s.bc.copy(), s.n.copy()
    rough, metal = 1 - s.mos[:, 3], np.zeros(n, np.float32)
    height = np.zeros(n, np.float32)
    crease, ridge = np.zeros(n, np.float32), np.zeros(n, np.float32)
    wear_ids = b.what["upper"] + b.what["lower"] + b.what.get("shirt", [])
    worn = np.isin(s.isl, wear_ids)
    if folds:
        for kind, ids in b.what["sew"]:
            b.garment(kind, ids)
            b.lay(kind)
    hem, seam = b.lines(wear_ids)
    z = s.pos[:, 2]
    # ---- cloth
    broad, mid_, fine = b.noise(5, 4, 1), b.noise(22, 4, 2), fbm(s.pos, 160, 2, 3)
    for part in ("upper", "lower", "shirt"):
        k = b.of(part)
        if not k.any():
            continue
        h, shade, r = cloth(y.get(part, y["upper"]), s.uvm[k], s.pos[k])
        height[k] += h + (fine[k] - .5) * .0004
        colour[k] *= (shade * (1 + .34 * (broad[k] - .5)) * (1 + .22 * (mid_[k] - .5)))[:, None]
        rough[k] = r + .06 * (mid_[k] - .5)
    dull = y.get("dull", .24)
    colour = np.where(worn[:, None], mix(colour, np.repeat(p.lum(colour)[:, None], 3, 1) * np.array([1.04, 1.0, .93], np.float32), dull) * y.get("dark", .88), colour)
    # sewn edges: the hem is folded over and stitched, cloth puckers along every seam
    band = step(hem, .020, .0185) * worn
    stitch = np.exp(-((hem - .0168) / .0011) ** 2) * worn
    dash = (np.sin(2 * np.pi * (s.uvm[:, 0] + s.uvm[:, 1]) / .0052) > -.2)
    pucker_h = (b.noise(95, 2, 4) - .5) * np.exp(-np.minimum(np.abs(hem - .017), seam) / .009) * worn
    groove = np.exp(-(seam / .0014) ** 2) * worn
    height += band * .0007 - stitch * .0009 + pucker_h * .0042 - groove * .0013
    rub = np.exp(-hem / .0022) * worn
    colour = mix(colour, colour * 1.35 + .03, np.clip(stitch * dash * .55 + rub * .45 * step(mid_, .35, .6), 0, 1))
    colour *= (1 - .35 * groove)[:, None]
    # ---- folds
    deep = np.where(worn, 1.3, 1.0)
    normal[:, :2] *= deep[:, None]
    normal /= np.linalg.norm(normal, axis=1, keepdims=True)
    slope, crease, ridge = b.relief(b.height, [i for _, ids in b.what["sew"] for i in ids], soft=4.0)
    slope2, _, _ = b.relief(height, wear_ids, soft=.6)
    normal = p.add_height(normal, slope, 1.25)
    normal = p.add_height(normal, slope2, 1.0)
    k = worn
    colour[k] *= (1 - .46 * crease[k] ** .9)[:, None]
    fade = ridge * step(b.noise(30, 3, 5), .30, .62) * worn
    colour = mix(colour, colour * 1.30 + .012, fade * .42)
    # ---- skin
    skin = b.of("head", "arm", "hand") & ~b.of("glove")
    face = b.of("head")
    pore = fbm(s.pos, 1100, 2, 11)
    lines = p.ridges(s.pos, 260, 2, 12)
    blot = b.noise(38, 4, 13)
    is_skin = skin * step(p.lum(s.bc), .035, .075)              # hair and brows are painted on the same islands
    hs = (pore - .5) * .00020 - lines * .00010
    slope3, _, _ = b.relief(np.where(skin, hs, 0).astype(np.float32), b.what["head"] + b.what.get("arm", []) + b.what["hand"], soft=.5)
    normal = np.where(skin[:, None], p.add_height(normal, slope3, .9), normal)
    tone = 1 + .30 * (blot - .5) + .16 * (pore - .5)
    colour = mix(colour, colour * tone[:, None] * mix(np.array([1.06, .97, .95], np.float32), np.array([.96, 1.0, 1.02], np.float32), blot), is_skin)
    grub = step(b.noise(14, 5, 14), .52, .74)
    colour = mix(colour, colour * np.array([.62, .55, .48], np.float32), is_skin * grub * .42 * y["dirt"])
    colour = mix(colour, colour * .72, is_skin * lines * .25)
    # gloss keeps the pattern of the photo (forehead, lids, lips, knuckles); pores and a little sweat break it up
    shine = .17 + .85 * s.mos[:, 3] + .10 * step(b.noise(9, 4, 15), .35, .80) + .12 * (pore - .5) - .08 * lines
    rough = mix(rough, 1 - np.clip(shine, .08, .52), is_skin)
    # ---- hair and eyes
    colour, normal, rough = _head.hair(b, colour, normal, rough, face * (1 - is_skin), mid_)
    normal[b.of("eye")], rough[b.of("eye")] = (0, 0, 1), .88      # the wet spark is in the picture; a glossier eye turned milky under wide lamps
    # ---- shoes, mask, metal
    k = b.of("shoe", "sole")
    scuff = step(b.noise(38, 5, 17), .30, .78)
    pale = step(p.lum(s.bc), .25, .55)                          # white shoes show it most
    colour = mix(colour, colour * np.array([.74, .68, .58], np.float32), k * pale)
    colour = mix(colour, mix(colour * .4, MUD * .8, .5), k * np.clip((.26 + .60 * step(z, .085, .012)) * (.72 + .5 * scuff) * y["dirt"], 0, .92))
    rough = mix(rough, .62 + .2 * scuff, k)
    k = b.of("mask")
    if k.any():
        colour[k] *= (.90 + .10 * p.plain_weave(s.uvm[k, 0], s.uvm[k, 1], .0018) + .30 * (mid_[k] - .5))[:, None]
        rough[k] = .86
        damp = np.exp(-(((s.pos[k] - s.pos[k].mean(0)) / .032) ** 2).sum(1))
        colour[k] = mix(colour[k], colour[k] * np.array([.82, .78, .70], np.float32), damp * .5 + .35 * step(broad[k], .5, .7))
    if b.of("glove").any():
        knit_gloves(b, colour, normal, rough)
    metal[b.of("iron")] = .9
    rough = np.where(b.of("iron"), .38, rough)
    k = b.of("helmet")
    if k.any():
        chip = np.zeros(n, np.float32)                          # small knocks where the shell stands out, fine scratches, grime
        chip[k] = step(fbm(s.pos[k], 260, 3, 18), .60, .66) * step(b.noise(26, 3, 22)[k], .42, .62) * .75 + step(p.ridges(s.pos[k] * np.array([.35, 1, 1], np.float32), 95, 2, 23), .86, .97) * .35
        colour = mix(colour, colour * .50 + MUD * .25, k * np.clip(chip + .55 * step(broad + .4 * (mid_ - .5), .46, .78), 0, .9))
        rough = mix(rough, .45 + .35 * scuff, k)
    k = b.of("hat")
    if k.any():
        colour[k] *= (.80 + .5 * (mid_[k] - .2))[:, None] * mix(np.array([1, 1, 1], np.float32), np.array([.80, .72, .55], np.float32), step(broad[k], .45, .7))
        rough = np.where(k, .78, rough)
    extras(b, colour, rough, height)
    # ---- what the last weeks left on them
    d = y["dirt"]
    knee = b.at["Bip01 L Calf"][2]
    lower = b.of("lower")
    low = step(z, .34, .03) * lower * (.55 + .6 * mid_)
    kneel = np.exp(-(((z - knee + .01) / .075) ** 2)) * step(-s.nor[:, 1], .15, .75) * lower
    seat = np.exp(-(((z - b.at["Bip01 Pelvis"][2] + .02) / .09) ** 2)) * step(s.nor[:, 1], .3, .8) * lower
    mud = np.clip(low * .85 + kneel * .75 * step(mid_, .32, .6) + seat * .40 * step(mid_, .38, .65), 0, 1)
    colour = mix(colour, mix(colour * .45, MUD, .45), np.clip(mud * d, 0, 1) * .72)
    grime = step(b.noise(8, 5, 19), .50, .74) * worn
    colour = mix(colour, colour * np.array([.60, .54, .46], np.float32), grime * .55 * d)
    dust = step(b.noise(6, 5, 20, 3.0), .55, .78) * worn
    colour = mix(colour, DUST * .8, dust * .16 * d)
    # sweat: neck, between the shoulder blades, under the arms
    up = b.of("upper")
    neck, sp2 = b.at["Bip01 Neck"], b.at["Bip01 Spine2"]
    arm = b.at["Bip01 L UpperArm"]
    q = s.pos
    pit = np.exp(-(((np.abs(q[:, 0]) - arm[0] + .015) / .062) ** 2 + ((z - arm[2] + .085) / .070) ** 2))
    spine = np.exp(-((q[:, 0] / .062) ** 2)) * step(s.nor[:, 1], .1, .6) * step(z, sp2[2] - .16, sp2[2] + .02) * step(z, neck[2] + .02, neck[2] - .03)
    collar = np.exp(-(((z - neck[2] + .015) / .040) ** 2))
    sweat = step(np.maximum.reduce([pit, spine * .9, collar * .85]) + .55 * (mid_ - .5) + .30 * (broad - .5), .36, .60) * up * y["sweat"]
    colour = mix(colour, colour * np.array([.56, .54, .50], np.float32), sweat * .62)
    rough = mix(rough, rough - .16, sweat)
    if y.get("oil"):
        oil = step(b.noise(11, 4, 21, 5.0), .56, .70) * worn * step(z, neck[2] - .05, neck[2] - .25)
        colour = mix(colour, colour * .30 + .003, oil * .62 * y["oil"])
        rough = mix(rough, .58, oil * .7)
    if y["blood"]:                                   # old blood: soaked patches where something happened, spray around them
        near = np.full(n, -9, np.float32)
        warp = np.stack([b.noise(7, 4, 60 + i) - .5 for i in range(3)], 1) * .20
        for at in y.get("splash", ((-.15, -.10, 1.10, .08),)):
            d = np.linalg.norm((s.pos + warp - np.array(at[:3], np.float32)) * np.array([1, 1, .72], np.float32), axis=1) / at[3]
            near = np.maximum(near, 1.25 - d)
        zone = worn | b.of("shoe", "mask")
        edge = near + .60 * (mid_ - .5) + .34 * (b.noise(60, 3, 64) - .5)
        soaked = step(edge, .40, .60)
        rim_ = np.exp(-((edge - .50) / .045) ** 2)                       # dries darkest at its edge
        k = np.flatnonzero((near > -.55) & zone)
        spray = np.zeros(n, np.float32)
        spray[k] = np.maximum(p.drops(s.pos[k], 30, 31, (.05, .26), .30), p.drops(s.pos[k], 85, 41, (.05, .30), .30)) * step(near[k] + .5 * (mid_[k] - .5), -.45, .35)
        smear = step(fbm(s.pos, (34, 34, 9), 4, 65), .46, .70) * step(edge, .05, .45) * (1 - soaked)
        thick = (soaked * (.40 + .95 * step(broad + .45 * (mid_ - .5), .34, .74)) + rim_ * .40 + spray * .85 + smear * .22) * (.72 + .56 * fine) * zone * y["blood"]
        colour = colour * np.exp(-thick[:, None] * BLOOD) + DRIED * (1 - np.exp(-1.2 * thick))[:, None]      # thin: a tan stain, thick: a crust
        rough = mix(rough, .60, np.clip(thick, 0, 1) * .6)
    # ---- light that never reaches the creases
    ao = np.clip(b.ao, 0, 1)
    ao_all = np.clip(ao * (1 - .55 * crease * worn), 0, 1)
    colour *= (.52 + .48 * ao ** .9)[:, None]
    fabric = np.where(worn | b.of("mask", "scarf", "cap", "tie", "glove"), 1.0, 0.0)
    return np.clip(colour, .001, .92), normal, metal, ao_all, np.clip(rough, .2, 1), fabric


def knit_gloves(b, colour, normal, rough):
    """Work gloves painted on bare hands: knitted cotton, the palm and the finger ends dipped in blue rubber, worn through here and there."""
    s = b.s
    g = np.zeros(len(s), np.float32)
    dip = np.zeros(len(s), np.float32)
    for sign, side in ((1, "L"), (-1, "R")):
        k = np.flatnonzero(b.of("glove") & (s.pos[:, 0] * sign > 0))
        q = s.pos[k]
        wrist, first, last, middle, end = (b.at[f"Bip01 {side} {x}"] for x in ("Hand", "Finger1", "Finger4", "Finger2", "Finger22"))
        palm = np.cross(middle - wrist, last - first)
        palm = w.unit(palm * (-1 if palm[0] * sign > 0 else 1)).astype(np.float32)             # looks at the thigh
        t = (q - wrist) @ (end - wrist) / ((end - wrist) @ (end - wrist))
        rag = .5 * (b.noise(60, 4, 91)[k] - .5) + .35 * (b.noise(190, 2, 92)[k] - .5)
        dip[k] = step(np.maximum(s.nor[k] @ palm + .05, (t - .93) * 5) + rag, -.02, .16) * step(t, .02, .10)
        turns = np.sin(2 * np.pi * t * np.linalg.norm(end - wrist) / .0034) * .5 + .5                 # rows of the knitting
        ribs = np.sin(2 * np.pi * (q @ w.unit(last - first)) / .0030) * .5 + .5
        g[k] = (.45 * turns + .55 * ribs) * .00030 * (1 - dip[k]) + dip[k] * (.00055 + .00025 * fbm(q, 700, 2, 93))
    k = b.of("glove")
    dirt = step(b.noise(26, 4, 94), .34, .74)
    knit = srgb(196, 190, 172) * (.80 + .20 * np.clip(g / .0003, 0, 1))[:, None] * mix(np.array([1, 1, 1], np.float32), np.array([.50, .43, .34], np.float32), dirt * .85)
    rubber = srgb(38, 84, 116) * (.75 + .5 * b.noise(40, 3, 95))[:, None]
    rubber = mix(rubber, MUD * .9, step(b.noise(18, 4, 96), .45, .75) * .55)
    slope, _, _ = b.relief(g, b.what["glove"], soft=.6)
    flat = s.n * np.array([.45, .45, 1], np.float32)                  # no nails and knuckle lines, the finger's own shape stays
    flat /= np.linalg.norm(flat, axis=1, keepdims=True)
    normal[k] = p.add_height(flat, slope, 1.0)[k]
    colour[k] = mix(knit, rubber, dip)[k]
    rough[k] = mix(np.full(len(s), .93, np.float32), .60, dip)[k]


def extras(b, colour, rough, height):
    """One person's own touches; works in place."""
    s = b.s
    if b.name in ("Nurse", "Doctor"):               # three pleats across a surgical mask
        k = b.of("mask")
        z = s.pos[k, 2]
        mid = (z.min() + z.max()) / 2
        f = sum(np.exp(-((z - mid - o) / .0016) ** 2) for o in (-.014, 0, .014))
        colour[k] *= (1 - .30 * f)[:, None]
    if b.name == "Vendor":                          # white hospital clogs become brown plastic ones
        k = b.of("shoe")
        colour[k] = srgb(92, 58, 42) * (p.lum(colour[k]) / max(np.median(p.lum(colour[k])), 1e-3)).clip(.3, 1.5)[:, None]


def main():
    a = argparse.ArgumentParser()
    a.add_argument("name")
    a.add_argument("--out", default=os.path.join(ROOT, ".tmp", "v07", "people", "out", "Assets", "GameZombie", "Art", "Characters", "Survivors"))
    a.add_argument("--no-folds", action="store_true")
    a.add_argument("--mesh", action="store_true", help="only the refined mesh, for new gear or weights; the textures stay")
    a = a.parse_args()
    t = time.time()
    if a.mesh:
        b = Body(a.name, textures=False)
        for kind, ids in b.what["sew"]:
            b.garment(kind, ids)
        np.savez_compressed(os.path.join(WORK, a.name, "cloth.npz"), **b.mesh())
        print(f"MESH OK {a.name} {time.time() - t:.0f} s, peak {p.peak()} MB")
        return
    b = Body(a.name)
    print(f"CLOTH {a.name}: {len(b.s)} texels, ready in {time.time() - t:.0f} s", flush=True)
    colour, normal, metal, ao, rough, fabric = (x.astype(np.float32) for x in paint(b, not a.no_folds))
    folder = os.path.join(a.out, f"Survivor_{a.name}")
    os.makedirs(folder, exist_ok=True)
    if b.sheets:
        np.savez_compressed(os.path.join(WORK, a.name, "cloth.npz"), **b.mesh())
    p.save_set(os.path.join(folder, f"T_Survivor_{a.name}"), b.s, colour, normal, metal, ao, 1 - rough, b.size, extra=fabric, alpha=b.alpha)
    print(f"CLOTH OK {a.name} {time.time() - t:.0f} s, peak {p.peak()} MB")


if __name__ == "__main__":
    main()
