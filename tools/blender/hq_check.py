"""Does a far level still look like the piece? Thin parts that hold two others together (legs, posts, cords) are the first a reducer drops.

A level is compared with the full mesh in four ways: the box around it (5 % of each side), large parts that hang in the air although they did not
before (3 cm), its outline from five sides at the size it has on a 1080 line screen where the level begins, and open edges where the full mesh has
none (a crack or a hole). hq_mesh.py works a level out again when something is found.
By hand: python -X utf8 -I tools/blender/hq_check.py [--source] <page or piece> ... lists what is left; --source also holds level 0 against the
downloaded model instead of taking it for granted.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

SIDES = ((0, 0), (90, 0), (45, 15), (-45, 15), (0, 89))


def points(x, step, seed=5):
    """Points on every edge and, at random, on every face, about `step` apart; and the face of each."""
    rng, a, b, c = np.random.default_rng(seed), *(x.v[x.f[:, i]] for i in range(3))
    out, of = [], []
    for p, q in ((a, b), (b, c), (c, a)):
        n = np.minimum(np.linalg.norm(q - p, axis=1) / step, 4000).astype(np.int64) + 1
        t = np.repeat(np.arange(len(p)), n)
        k = (np.arange(len(t)) - np.repeat(np.cumsum(n) - n, n) + 0.5) / n[t]
        out.append(p[t] + (q[t] - p[t]) * k[:, None]); of.append(t)
    n = np.minimum(x.area() * 2.5 / step ** 2 + rng.random(len(a)), 2e5).astype(np.int64)
    t = np.repeat(np.arange(len(a)), n)
    s, r = np.sqrt(rng.random(len(t))), rng.random(len(t))
    out.append(a[t] * (1 - s)[:, None] + b[t] * (s * (1 - r))[:, None] + c[t] * (s * r)[:, None]); of.append(t)
    return np.concatenate(out), np.concatenate(of)


def cells(p, centre, ext, size):
    """Number of the picture cell of every point, one row for each side; the picture is `wide` cells wide."""
    wide, out = round(size * 1.5), []
    for yaw, pitch in SIDES:
        a, b = np.radians(yaw), np.radians(pitch)
        right, ahead = np.array([np.cos(a), -np.sin(a), 0]), np.array([np.sin(a), np.cos(a), 0])
        up = np.array([*(ahead[:2] * np.sin(b)), np.cos(b)])
        q = np.clip((np.stack([(p - centre) @ right, (p - centre) @ up], 1) / ext * size + size * 0.75).astype(np.int64), 0, wide - 1)
        out.append(q[:, 1] * wide + q[:, 0])
    return np.array(out), wide


def mask(cell, wide):
    m = np.zeros((len(cell), wide * wide), bool)
    for k, c in enumerate(cell):
        m[k, c] = True
    return m.reshape(-1, wide, wide)


def wider(m):
    out = m.copy()
    for y in (-1, 0, 1):
        for x in (-1, 0, 1):
            out |= np.roll(m, (y, x), (1, 2))
    return out


def loose(x, near=0.02):
    """Bits that hang free of the rest: (parts of the mesh joined when closer than about 1.5 times `near`) -> area share and size of all but the largest."""
    from hq_mesh import islands
    part = islands(x)[x.f[:, 0]]
    p, of = points(x, near * 0.8)
    cell = np.floor(p / near).astype(np.int64); cell -= cell.min(0) - 1
    wide = cell.max(0) + 2
    key = (cell[:, 0] * wide[1] + cell[:, 1]) * wide[2] + cell[:, 2]
    pair = np.unique(key * (part.max() + 1) + part[of])
    key, who = pair // (part.max() + 1), pair % (part.max() + 1)
    top = np.arange(part.max() + 1)
    links = []
    for dx in (0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                if (dx, dy, dz) < (0, 0, 0):
                    continue
                other = key + (dx * wide[1] + dy) * wide[2] + dz
                lo, hi = np.searchsorted(key, other), np.searchsorted(key, other, "right")
                n = hi - lo
                if n.any():
                    a = np.repeat(np.arange(len(key)), n)
                    b = np.arange(len(a)) - np.repeat(np.cumsum(n) - n, n) + lo[a]
                    links.append(np.unique(np.stack([who[a], who[b]], 1), axis=0))
    links = np.unique(np.concatenate(links), axis=0)
    while True:
        low = np.minimum(top[links[:, 0]], top[links[:, 1]]); new = top.copy()
        np.minimum.at(new, links[:, 0], low); np.minimum.at(new, links[:, 1], low)
        new = new[new]
        if (new == top).all():
            break
        top = new
    of, area = top[part], x.area()
    share = np.bincount(of, area, len(top)); share /= max(share.sum(), 1e-12)
    out = []
    for g in np.nonzero(share)[0]:
        v = x.v[x.f[of == g]].reshape(-1, 3)
        out.append((share[g], float(np.ptp(v, 0).max()), (v.min(0) + v.max(0)) / 2))
    out.sort(key=lambda t: -t[0])
    return out[1:]


def rims(x, least=0.0):
    """Edges with a triangle on one side only, as corner pairs. Rims shorter than `least` all together (the end of a thin tube) are left out."""
    from hq_mesh import places
    p = places(x)[x.f]
    k = (p[:, 0] != p[:, 1]) & (p[:, 1] != p[:, 2]) & (p[:, 2] != p[:, 0]); p, f = p[k], x.f[k]
    e, v = (np.concatenate([a[:, [0, 1]], a[:, [1, 2]], a[:, [2, 0]]]) for a in (p, f))
    _, i, n = np.unique(np.sort(e, 1), axis=0, return_index=True, return_counts=True)
    i = i[n == 1]; e, v = e[i], x.v[v[i]]
    if not len(e):
        return v
    top = np.arange(p.max() + 1)
    while True:
        low = np.minimum(top[e[:, 0]], top[e[:, 1]]); new = top.copy()
        np.minimum.at(new, e[:, 0], low); np.minimum.at(new, e[:, 1], low); new = new[new]
        if (new == top).all():
            break
        top = new
    long = np.linalg.norm(v[:, 1] - v[:, 0], axis=1); whole = np.bincount(top[e[:, 0]], long, len(top))
    return v[whole[top[e[:, 0]]] >= least]


def torn(old, new, ext):
    """Length of the rims in `new` that are not beside a rim in `old`, as part of the size of the piece."""
    if not len(new):
        return 0.0
    def along(v, step):
        n = (np.linalg.norm(v[:, 1] - v[:, 0], axis=1) / step).astype(np.int64) + 1
        t = np.repeat(np.arange(len(v)), n); k = (np.arange(len(t)) - np.repeat(np.cumsum(n) - n, n) + 0.5) / n[t]
        return v[t, 0] + (v[t, 1] - v[t, 0]) * k[:, None], np.linalg.norm(v[:, 1] - v[:, 0], axis=1)[t] / n[t]
    near = 0.03 * ext; p, w = along(new, near)
    if not len(old):
        return float(w.sum() / ext)
    q = np.floor(np.concatenate([p, along(old, near)[0]]) / near).astype(np.int64); q -= q.min(0) - 1; wide = q.max(0) + 2
    key = (q[:, 0] * wide[1] + q[:, 1]) * wide[2] + q[:, 2]; have = np.unique(key[len(p):]); hit = np.zeros(len(p), bool)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                hit |= np.isin(key[:len(p)] + (dx * wide[1] + dy) * wide[2] + dz, have)
    return float(w[~hit].sum() / ext)


def pixels(size, level):
    """Lines of a 1080 line screen the piece fills where the level takes over (HqKit.ScreenHeight; level 0: two metres away)."""
    far = ((2, 16, 34) if size > 3.5 else (2, 11, 26) if size > 1.5 else (1.2, 6, 15))[min(level, 2)]
    return int(np.clip(size * 1080 / (2 * 0.577 * far), 24, 420))


class Full:
    """The mesh every level is held against. gone: cells of the outline that every loose bit lost in the level looked at last."""

    def __init__(self, x):
        from hq_mesh import islands
        self.x, self.part, self.views = x, islands(x), {}
        of, n = self.part[x.f[:, 0]], self.part.max() + 1
        self.lo, self.hi = np.full((n, 3), 1e9), np.full((n, 3), -1e9)
        for i in range(3):
            np.minimum.at(self.lo, of, x.v[x.f[:, i]]); np.maximum.at(self.hi, of, x.v[x.f[:, i]])
        self.size, self.ext = np.bincount(of, x.area(), n), float(np.ptp(x.v, 0).max())
        self.centre, self.gone = (x.v.min(0) + x.v.max(0)) / 2, np.zeros(n)
        self.near = float(np.clip(self.ext * 0.012, 0.004, max(0.02, self.ext * 0.004)))
        self.loose, self.rims = loose(x, self.near), rims(x)

    def view(self, level):
        if level not in self.views:
            size = min(pixels(self.ext, level), 200)
            p, of = points(self.x, self.ext / size * 0.6)
            cell, wide = cells(p, self.centre, self.ext, size)
            of, n = self.part[self.x.f[:, 0]][of], len(self.gone)
            pairs = [np.unique(of * wide * wide + c) for c in cell]          # which bit covers which cell
            own = [(q // (wide * wide), q % (wide * wide)) for q in pairs]
            self.views[level] = size, mask(cell, wide), own, np.array([np.bincount(o[0], minlength=n) for o in own])
        return self.views[level]

    def faults(self, x, level):
        """[(kind, how much, words)], empty when the level is fine. how much: 1 is just too much."""
        self.gone[:] = 0
        if not len(x.f):
            return [("gone", 9, "trống")]
        lo, hi, a, b, ext = self.x.v.min(0), self.x.v.max(0), x.v.min(0), x.v.max(0), self.ext
        out, miss = [], np.maximum(np.abs(a - lo), np.abs(b - hi))
        off = miss / np.maximum((hi - lo) * (0.05 if level else 0.03), max(ext * 0.012, 0.003))
        if off.max() > 1:
            out.append(("box", float(off.max()), "hộp bao lệch %.1f cm trục %s" % (100 * miss[off.argmax()], "xyz"[off.argmax()])))
        for share, wide, at in loose(x, self.near):
            if (wide > 0.08 * ext or share > 0.02) and not any(np.linalg.norm(at - q) < 0.1 * ext + 0.5 * abs(wide - w) and w > 0.5 * wide for _, w, q in self.loose):
                out.append(("loose", max(wide / ext / 0.08, 1.01), "mảnh %.0f cm lơ lửng" % (wide * 100)))
        rip = torn(self.rims, rims(x, 0.06 * ext), ext) / (0.12, 0.25, 0.5)[level]
        if rip > 1:
            out.append(("torn", min(rip, 4), "mép hở mới dài %.0f cm" % (rip * (0.12, 0.25, 0.5)[level] * ext * 100)))
        size, m, own, count = self.view(level)
        cell, wide = cells(points(x, ext / size * 0.6)[0], self.centre, ext, size)
        n = mask(cell, wide)
        lost, more = m & ~wider(n), n & ~wider(m)
        limit = 0.22 * size + 0.004 * m.sum((1, 2))
        for q, word in ((lost.sum((1, 2)), "mất"), (more.sum((1, 2)), "thừa")):
            k = int((q / limit).argmax())
            if q[k] > limit[k]:
                out.append(("outline", float(q[k] / limit[k]), "bóng %s %d/%d điểm (%d dòng, hướng %d)" % (word, q[k], m[k].sum(), size, SIDES[k][0])))
        if out:
            away = np.array([np.bincount(o[0], lost[k].reshape(-1)[o[1]], len(self.gone)) for k, o in enumerate(own)])
            self.gone = np.where((away >= (4, 3, 3)[level]) & (away >= 0.2 * count), away, 0).sum(0)
        return out


def badness(found): return sum(f[1] for f in found)


def main():
    import hq_table
    from hq_mesh import WORK, load, material, solid
    import re
    words, source = [w for w in sys.argv[1:] if w != "--source"], "--source" in sys.argv
    for name, row in hq_table.ROWS.items():
        if not (row["page"] in words or name in words or name[3:] in words) or not os.path.exists(os.path.join(WORK, "mesh", name + ".npz")):
            continue
        levels, names, _ = load(name)
        soft = [i for i, m in enumerate(names) if row.get("leaf") and re.search(row["leaf"], m + "|" + material(m)["name"])]
        bare = [x.keep(~np.isin(x.m[x.f[:, 0]], soft)) for x in levels]
        if not len(bare[0].f):
            continue
        full = Full(solid(name, row)[0] if source else bare[0])
        for level in (0, 1, 2) if source else (1, 2):
            found = full.faults(bare[level], level)
            if found:
                print("%-12s %-28s mức %d  %5d/%5d  %s" % (row["page"], name[3:], level, len(bare[level].f), len(bare[0].f), "; ".join(f[2] for f in found)), flush=True)


if __name__ == "__main__":
    main()
