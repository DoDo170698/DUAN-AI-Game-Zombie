"""Cloth folds for the survivors' clothes, solved in numpy.

The garment is refined, put into the pose the players see most (rifle at the hip), and every thread gets the length it has in the
bind pose plus a little slack. Where the pose squeezes the cloth it has to buckle, where the pose pulls it stays flat: the folds
end up where real clothes have them. After Mueller & Chentanez, "Wrinkle Meshes" (2010): stretch, bend, stay near the skin, never under it.
The result is a displacement against the smooth garment, read back per texel in tangent space.
"""
import numpy as np


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)


def weld(co, tri):
    """Vertices at one place become one. Returns representative indices and triangles over them."""
    _, first, inv = np.unique(np.round(co * 2e4).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    t = inv.ravel()[tri]
    good = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])
    return first, t, good


class Fine:
    """A refined sheet: triangles `t`, and for every vertex the base triangle `owner` with its weights `bary` in it."""

    def __init__(self, tri):
        self.base = tri
        n = int(tri.max()) + 1
        self.owner = np.zeros(n, np.int64)
        for k in range(3):
            self.owner[tri[:, k]] = np.arange(len(tri))
        self.bary = np.zeros((n, 3))
        for k in range(3):
            hit = tri[self.owner, k] == np.arange(n)
            self.bary[hit, k] = 1
        self.t = tri.copy()
        self.face = np.arange(len(tri))
        self.corner = np.repeat(np.eye(3)[None], len(tri), 0)     # weights of each corner in its base triangle

    def split(self, co, h):
        """Halve every edge longer than h once. co: positions per vertex. Returns (new vertex count, parents of the new ones)."""
        t = self.t
        n = len(self.owner)
        e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
        u, inv = np.unique(e, axis=0, return_inverse=True)
        inv = inv.ravel()
        long = np.linalg.norm(co[u[:, 0]] - co[u[:, 1]], axis=1) > h
        if not long.any():
            return None
        new = np.full(len(u), -1)
        new[long] = n + np.arange(long.sum())
        m = len(t)
        mid = np.stack([new[inv[:m]], new[inv[m:2 * m]], new[inv[2 * m:]]], 1)     # on edges 01, 12, 20
        c = self.corner
        cm = np.stack([(c[:, 0] + c[:, 1]) / 2, (c[:, 1] + c[:, 2]) / 2, (c[:, 2] + c[:, 0]) / 2], 1)
        owner, bary = np.zeros(long.sum(), np.int64), np.zeros((long.sum(), 3))
        for k in range(3):
            on = mid[:, k] >= 0
            owner[mid[on, k] - n], bary[mid[on, k] - n] = self.face[on], cm[on, k]
        T, F, C = [], [], []

        def put(on, *tris):
            for q in tris:
                T.append(np.stack([t[on, x] if x < 3 else mid[on, x - 3] for x in q], 1))
                C.append(np.stack([c[on, x] if x < 3 else cm[on, x - 3] for x in q], 1))
                F.append(self.face[on])
        has = mid >= 0
        count = has.sum(1)
        put(count == 0, (0, 1, 2))
        put(count == 3, (0, 3, 5), (3, 1, 4), (5, 4, 2), (3, 4, 5))
        for k in range(3):
            i, j, l = k, (k + 1) % 3, (k + 2) % 3
            put((count == 1) & has[:, k], (i, 3 + i, l), (3 + i, j, l))
            put((count == 2) & ~has[:, k], (i, j, 3 + j), (i, 3 + j, 3 + l), (3 + l, 3 + j, l))
        self.t, self.face, self.corner = np.concatenate(T), np.concatenate(F), np.concatenate(C)
        self.owner, self.bary = np.concatenate([self.owner, owner]), np.concatenate([self.bary, bary])
        return u[long]

    def take(self, values):
        """Per base vertex -> per fine vertex, linear."""
        v = values[self.base[self.owner]]
        return (v * self.bary.reshape(self.bary.shape + (1,) * (v.ndim - 2))).sum(1)


def smooth_surface(co, no, tri, owner, bary, alpha=.72):
    """Phong tessellation: the round shape the low mesh stands for."""
    p, n = co[tri[owner]], no[tri[owner]]
    q = (p * bary[..., None]).sum(1)
    d = ((q[:, None] - p) * n).sum(2)
    proj = q[:, None] - d[..., None] * n
    return (1 - alpha) * q + alpha * (proj * bary[..., None]).sum(1)


def sample(co, tri, step, extra=None):
    """Points on a mesh, about `step` apart; with `extra` (one row per vertex) also its values there."""
    p = co[tri]
    long = np.max([np.linalg.norm(p[:, a] - p[:, b], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 0)
    k = np.clip(np.ceil(long / step).astype(int), 1, 60)
    out, more = [], []
    for n in np.unique(k):
        g = np.array([(i, j, n - i - j) for i in range(n + 1) for j in range(n + 1 - i)], float) / n
        out.append(np.einsum("gk,tkc->tgc", g, p[k == n]).reshape(-1, 3))
        if extra is not None:
            more.append(np.einsum("gk,tkc->tgc", g, extra[tri[k == n]]).reshape(-1, extra.shape[1]))
    return np.concatenate(out) if extra is None else (np.concatenate(out), np.concatenate(more))


def normals(co, tri):
    f = np.cross(co[tri[:, 1]] - co[tri[:, 0]], co[tri[:, 2]] - co[tri[:, 0]])
    n = np.stack([np.bincount(tri.ravel(), np.repeat(f[:, k], 3), len(co)) for k in range(3)], 1)
    return unit(n)


def edges_of(tri):
    e = np.sort(np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]), 1)
    opposite = np.concatenate([tri[:, 2], tri[:, 0], tri[:, 1]])
    u, inv, count = np.unique(e, axis=0, return_inverse=True, return_counts=True)
    order = np.argsort(inv.ravel(), kind="stable")
    start = np.cumsum(np.r_[0, count[:-1]])
    two = count == 2
    bend = np.stack([opposite[order[start[two]]], opposite[order[start[two] + 1]]], 1)
    rim = np.zeros(int(tri.max()) + 1, bool)
    rim[u[count == 1].ravel()] = True
    return u, bend, u[two], rim


def spread(values, edges, n, rounds):
    """Average over neighbours."""
    i, j = np.r_[edges[:, 0], edges[:, 1]], np.r_[edges[:, 1], edges[:, 0]]
    d = np.maximum(np.bincount(i, minlength=n), 1)
    for _ in range(rounds):
        if values.ndim == 1:
            values = .5 * values + .5 * np.bincount(i, values[j], n) / d
        else:
            values = .5 * values + .5 * np.stack([np.bincount(i, values[j, k], n) for k in range(values.shape[1])], 1) / d[:, None]
    return values


def solve(base, normal, rest, edges, bend_pairs, bend_rest, reach, rounds, seed=0, start=None, stretch=.95, bend=.10, under=.0008, pull=.004, sag=0.0, relax=1.45, bump=.0025):
    """Jacobi position solve. base, normal: the smooth garment in the pose; rest: thread lengths; reach: how far a point may leave it."""
    n = len(base)
    rng = np.random.default_rng(seed)
    if start is None:
        noise = spread(rng.standard_normal(n), edges, n, 6)
        noise = noise / np.abs(noise).max()
        x = base + normal * (np.minimum(reach, bump) * (.5 + .5 * noise))[:, None]
    else:
        x = start.copy()
    i, j = edges.T
    a, b = bend_pairs.T
    valence = np.maximum(np.bincount(np.r_[i, j], minlength=n), 1)
    valence_b = np.maximum(np.bincount(np.r_[a, b], minlength=n), 1)
    for r in range(rounds):
        d = x[i] - x[j]
        l = np.sqrt((d * d).sum(1)) + 1e-9
        c = (l - rest) / l * .5 * stretch
        m = d * c[:, None]
        move = np.stack([np.bincount(j, m[:, k], n) - np.bincount(i, m[:, k], n) for k in range(3)], 1) / valence[:, None]
        d = x[a] - x[b]
        l = np.sqrt((d * d).sum(1)) + 1e-9
        c = np.minimum(l - bend_rest, 0) / l * .5 * bend
        m = d * c[:, None]
        move += np.stack([np.bincount(b, m[:, k], n) - np.bincount(a, m[:, k], n) for k in range(3)], 1) / valence_b[:, None]
        x = x + move * relax
        if sag:
            x[:, 2] -= sag
        off = x - base
        x -= off * pull
        off = x - base
        h = (off * normal).sum(1)
        x += normal * np.maximum(-under - h, 0)[:, None]
        off = x - base
        l = np.sqrt((off * off).sum(1)) + 1e-12
        x = base + off * np.minimum(1, reach / l)[:, None]
    return x


def fold(co, no, tri, moved, moved_no, slack, reach, levels=((.040, 260, .9), (.020, 260, .9), (.010, 0, 0)), seed=0, floor=.88, taut=1.0, sag=0.0, say=None):
    """Wrinkles of one garment. co: bind pose, moved: the pose; both welded, with normals.

    slack(middle, direction, edges, fine) -> extra length per thread, 0.04 = 4 %.
    reach(points, normals) -> metres a point may leave the smooth garment.
    levels: (edge length, rounds, bend); a level without rounds only rounds off the facets of the one before.
    Returns the Fine mesh and the height of every fine vertex over the smooth garment, its position and the smooth normal."""
    f = Fine(tri)
    x = old = None
    for h, rounds, bend in levels:
        parents = []
        for _ in range(10):
            r = f.split(smooth_surface(co, no, tri, f.owner, f.bary), h)
            if r is None:
                break
            parents.append(r)
        bind = smooth_surface(co, no, tri, f.owner, f.bary)
        pose = smooth_surface(moved, moved_no, tri, f.owner, f.bary)
        n = normals(pose, f.t)
        e, pairs, _, rim = edges_of(f.t)
        off = None
        if x is not None:
            off = x - old
            for q in parents:
                off = np.vstack([off, off[q].mean(1)])
        if not rounds:
            x = pose + spread(off, e, len(pose), 4)
        else:
            d = bind[e[:, 0]] - bind[e[:, 1]]
            length = np.linalg.norm(d, axis=1)
            rest = length * (1 + slack((bind[e[:, 0]] + bind[e[:, 1]]) / 2, d / length[:, None], e, f))
            now = np.linalg.norm(pose[e[:, 0]] - pose[e[:, 1]], axis=1)
            # skinning squeezes and pulls more than cloth would ever be: keep both within reason
            rest = np.minimum(rest, now / floor)
            rest = np.maximum(rest, now * taut)
            bend_rest = np.linalg.norm(bind[pairs[:, 0]] - bind[pairs[:, 1]], axis=1)
            bend_rest = np.minimum(bend_rest, np.linalg.norm(pose[pairs[:, 0]] - pose[pairs[:, 1]], axis=1) * 1.12)
            x = solve(pose, n, rest, e, pairs, bend_rest, reach(bind, normals(bind, f.t)), rounds, seed=seed, start=None if off is None else pose + off, bend=bend, sag=sag * h)
        old = pose
        if say:
            say(f"   {len(pose)} points, {h * 1000:.1f} mm")
    return f, ((x - pose) * n).sum(1), x, n


def splat(co, no, tri, size, centre, scale, view="back", light=(-.45, -.55, .7)):
    """Quick shaded picture of a mesh, for the eye only."""
    import cv2
    s = {"back": -1, "front": 1, "side": 0}[view]
    if view == "side":
        u, depth, side = co[:, 1], co[:, 0], np.array([1., 0, 0])
        l = unit(np.array([.7, .2, .7]))
    else:
        u, depth, side = co[:, 0] * s, -co[:, 1] * s, np.array([0, -s, 0.])
        l = unit(np.array([light[0] * s, light[1] * s, light[2]]))
    x = (u - centre[0]) * scale + size[0] / 2
    y = size[1] / 2 - (co[:, 2] - centre[1]) * scale
    P = np.stack([x, y, depth], 1)[tri]
    e = np.sqrt(np.maximum.reduce([((P[:, a, :2] - P[:, b, :2]) ** 2).sum(1) for a, b in ((0, 1), (1, 2), (2, 0))]))
    im, zb = np.zeros((size[1], size[0])), np.full(size[0] * size[1], -1e9)
    flat = im.ravel()
    kind = np.minimum(np.ceil(e * 1.5).astype(int), 60)
    for k in np.unique(kind):
        k = max(k, 1)
        q = np.array([(i / k, j / k, 1 - (i + j) / k) for i in range(k + 1) for j in range(k + 1 - i)])
        on = kind == k
        S = np.einsum("gk,tkc->gtc", q, P[on]).reshape(-1, 3)
        N = unit(np.einsum("gk,tkc->gtc", q, no[tri[on]]).reshape(-1, 3))
        px, py = np.round(S[:, 0]).astype(int), np.round(S[:, 1]).astype(int)
        ok = (px >= 0) & (px < size[0]) & (py >= 0) & (py < size[1]) & (N @ side > -.05)
        i, d = py[ok] * size[0] + px[ok], S[ok, 2]
        o = np.argsort(d)
        i, d, sh = i[o], d[o], (np.clip(N[ok][o] @ l, 0, 1) * .85 + .12)
        near = d > zb[i]
        i, d, sh = i[near], d[near], sh[near]
        flat[i], zb[i] = sh, d
    im = flat.reshape(im.shape)
    big = cv2.dilate(im, np.ones((3, 3)))
    return np.where(im == 0, big, im)
