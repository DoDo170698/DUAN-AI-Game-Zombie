"""Triangle reduction that keeps skin weights exact and never slides texture seams.

Quadric error, half-edge collapse: a vertex merges into an existing neighbour, so positions, UVs and weights
of the survivors are untouched. Vertices on an open border or a UV seam may only move along it.
"""
import heapq

import numpy as np


class Simplifier:
    def __init__(self, co, faces, uv, weights, importance=None, crease_weight=6.0,
                 skin_weight=0.25):
        """co: (n,3); faces: (f,3) vertex indices; uv: (f,3,2); weights: (n, bones) dense, rows sum to 1;
        importance: per-vertex cost factor."""
        self.co, self.weights = np.asarray(co, float), np.asarray(weights, float)
        self.pos = [tuple(p) for p in self.co]
        self.faces = [list(map(int, f)) for f in faces]
        self.uv = [[(float(a), float(b)) for a, b in t] for t in uv]
        self.alive = [True] * len(self.faces)
        self.count = len(self.faces)
        self.skin_weight = skin_weight
        self.importance = np.ones(len(self.pos)) if importance is None else np.asarray(importance, float)
        self.vf = [set() for _ in self.pos]
        for i, f in enumerate(self.faces):
            for v in f:
                self.vf[v].add(i)
        self.q = np.zeros((len(self.pos), 4, 4))
        total, areas = np.zeros((len(self.pos), 3)), np.zeros(len(self.pos))
        for i, f in enumerate(self.faces):
            n, area = self._normal(f)
            if area > 1e-12:
                total[f] += n * area
                areas[f] += area
                p = np.append(n, -np.dot(n, self.co[f[0]]))
                for v in f:
                    self.q[v] += np.outer(p, p) * area / 3
        # Original facing per vertex; None where the surface folds there and no single facing exists.
        size = np.linalg.norm(total, axis=1)
        self.facing = [total[v] / size[v] if size[v] > 0.6 * areas[v] and areas[v] > 0 else None
                       for v in range(len(self.pos))]
        for v in range(len(self.pos)):
            for u in self._neighbours(v):
                if u > v and self._crease(v, u):
                    d = self.co[u] - self.co[v]
                    for i in self.vf[v] & self.vf[u]:
                        n, area = self._normal(self.faces[i])
                        side = np.cross(n, d)
                        length = np.linalg.norm(side)
                        if area > 1e-12 and length > 1e-9:
                            side /= length
                            p = np.append(side, -np.dot(side, self.co[v]))
                            k = np.outer(p, p) * np.dot(d, d) * crease_weight
                            self.q[v] += k
                            self.q[u] += k

    def _normal(self, f):
        a, b, c = (self.pos[v] for v in f)
        x1, y1, z1 = b[0] - a[0], b[1] - a[1], b[2] - a[2]
        x2, y2, z2 = c[0] - a[0], c[1] - a[1], c[2] - a[2]
        n = (y1 * z2 - z1 * y2, z1 * x2 - x1 * z2, x1 * y2 - y1 * x2)
        length = (n[0] ** 2 + n[1] ** 2 + n[2] ** 2) ** 0.5
        if length < 1e-14:
            return np.zeros(3), 0.0
        return np.array(n) / length, length / 2

    def _neighbours(self, v):
        return {u for i in self.vf[v] for u in self.faces[i]} - {v}

    def _uv_at(self, face, v):
        return self.uv[face][self.faces[face].index(v)]

    @staticmethod
    def _same(a, b):
        return abs(a[0] - b[0]) < 1e-6 and abs(a[1] - b[1]) < 1e-6

    def _crease(self, v, u):
        shared = list(self.vf[v] & self.vf[u])
        if len(shared) != 2:
            return True
        return not all(self._same(self._uv_at(shared[0], k), self._uv_at(shared[1], k)) for k in (v, u))

    def _plan(self, v, u):
        """Cost and the new UV for each surviving face of v if v merges into u, or None if not allowed."""
        shared = self.vf[v] & self.vf[u]
        if not shared or len(shared) > 2:
            return None
        nv = self._neighbours(v)
        creases = [k for k in nv if self._crease(v, k)]
        if creases and (len(creases) != 2 or u not in creases):
            return None
        if len(nv & self._neighbours(u)) != len(shared):
            return None
        wedge = [(self._uv_at(i, v), self._uv_at(i, u)) for i in shared]
        change = []
        area_sum = 0.0
        for i in self.vf[v] - shared:
            f = self.faces[i]
            k = f.index(v)
            old = self.uv[i][k]
            new = next((b for a, b in wedge if self._same(a, old)), None)
            if new is None:
                return None
            n0, a0 = self._normal(f)
            g = list(f)
            g[k] = u
            n1, a1 = self._normal(g)
            if a1 < 1e-9 or (a0 > 1e-12 and float(n0 @ n1) < 0.35):
                return None
            for w in g:  # small turns add up over many merges, so also compare with the original facing
                m = self.facing[w]
                if m is not None and float(n1 @ m) < 0.2 and float(n1 @ m) < float(n0 @ m) - 1e-6:
                    return None
            t0 = self.uv[i]
            t1 = list(t0)
            t1[k] = new
            s0, s1 = _area2(t0), _area2(t1)
            if s0 * s1 <= 0 and abs(s0) > 1e-9:
                return None
            area_sum += a0
            change.append((i, k, new))
        h = np.append(self.co[u], 1.0)
        cost = float(h @ (self.q[v] + self.q[u]) @ h)
        length = float(np.linalg.norm(self.co[v] - self.co[u]))
        bend = float(np.abs(self.weights[v] - self.weights[u]).sum()) * length * self.skin_weight
        return (cost + area_sum * bend * bend) * float(self.importance[v]) + 1e-12 * length, change

    def run(self, target):
        heap, stamp = [], [0] * len(self.pos)

        def push(v):
            best = None
            for u in sorted(self._neighbours(v)):
                p = self._plan(v, u)
                if p and (best is None or p[0] < best[0]):
                    best = (p[0], u)
            if best:
                heapq.heappush(heap, (best[0], v, best[1], stamp[v]))

        for v in range(len(self.pos)):
            if self.vf[v]:
                push(v)
        while self.count > target and heap:
            _, v, u, when = heapq.heappop(heap)
            if when != stamp[v] or not self.vf[v]:
                continue
            plan = self._plan(v, u)
            if not plan:
                continue
            for i in self.vf[v] & self.vf[u]:
                self.alive[i] = False
                self.count -= 1
                for w in self.faces[i]:
                    self.vf[w].discard(i)
            for i, k, new in plan[1]:
                self.faces[i][k] = u
                self.uv[i][k] = new
                self.vf[u].add(i)
            self.vf[v] = set()
            self.q[u] += self.q[v]
            ring = self._neighbours(u) | {u}
            for w in sorted(ring):
                stamp[w] += 1
                push(w)
        return self.count


def _area2(t):
    return (t[1][0] - t[0][0]) * (t[2][1] - t[0][1]) - (t[1][1] - t[0][1]) * (t[2][0] - t[0][0])
