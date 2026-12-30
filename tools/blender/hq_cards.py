"""Lattice walls and tree crowns as pictures on a few triangles (numpy, no Blender). hq_mesh.py calls make() for sources named c:<name>.

A lattice crate has ten thousands of triangles; seen from two metres it is a wall with holes. Every wall of a simple box around it is photographed straight
on from the full model: colour, normal and holes. A crown is cut into clumps of leaves; the fullest ones are photographed and set up again as bent
cards where the clumps were, on the real trunk. Writes <work>/cards/<name>/scene.gltf with its pictures.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image

import hq_mesh
from hq_mesh import WORK, Mesh

FOLDER = os.path.join(WORK, "cards")


def look(path, uv, cache={}):
    if path not in cache:
        cache[path] = np.asarray(Image.open(path).convert("RGBA"), np.float32)[::-1] / 255
    a = cache[path]; h, w = a.shape[:2]
    return a[np.floor(uv[:, 1] * h).astype(np.int64) % h, np.floor(uv[:, 0] * w).astype(np.int64) % w]


def shoot(x, names, corner, right, up, size, ppm, depth, leaf=False, over=2, seed=1, fade=0.0):
    """Straight-on picture of the mesh on the card corner + s * right + t * up (metres). depth: (behind, before) the card, only that slice shows.
    fade: how much darker the far side of the slice is. Returns rgba and normals relative to the card, row 0 on top."""
    import hq_paint
    right, up = np.asarray(right, float), np.asarray(up, float); out = np.cross(right, up)
    W, H = max(4, round(size[0] * ppm)), max(4, round(size[1] * ppm))
    k = ppm * over; w, h = W * over, H * over
    q = np.stack([(x.v - corner) @ right * k, (x.v - corner) @ up * k, (x.v - corner) @ out], 1)
    t = q[x.f]
    lo, hi = t.min(1), t.max(1)
    e, d = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]
    g = e[:, 0] * d[:, 1] - e[:, 1] * d[:, 0]
    use = np.nonzero((hi[:, 0] > 0) & (hi[:, 1] > 0) & (lo[:, 0] < w) & (lo[:, 1] < h) & (hi[:, 2] > -depth[0]) & (lo[:, 2] < depth[1]) & ((g > 1e-9) | leaf & (abs(g) > 1e-9)))[0]
    rng = np.random.default_rng(seed)
    best, colour, normal = np.full(w * h, -1e9), np.zeros((w * h, 4), np.float32), np.zeros((w * h, 3), np.float32)
    for part in np.array_split(use, max(1, int(np.abs(g[use]).sum() / 2 * 5 / 4e5) + len(use) // 100000 + 1)):
        n = np.minimum(np.abs(g[part]) / 2 * 5 + 1.5 + rng.random(len(part)), 4e6).astype(np.int64)
        i = np.repeat(part, n)
        a, b = np.sqrt(rng.random(len(i))), rng.random(len(i))
        m = np.stack([1 - a, a * (1 - b), a * b], 1)
        p = np.einsum("ij,ijk->ik", m, t[i])
        ok = (p[:, 0] >= 0) & (p[:, 0] < w) & (p[:, 1] >= 0) & (p[:, 1] < h) & (p[:, 2] > -depth[0]) & (p[:, 2] < depth[1])
        i, m, p = i[ok], m[ok], p[ok]
        uv, mat = np.einsum("ij,ijk->ik", m, x.uv[x.f[i]]), x.m[x.f[i, 0]]
        c = np.ones((len(i), 4), np.float32)
        for j in np.unique(mat):
            s = mat == j; look_of = hq_mesh.material(names[j]); src = names[j].rsplit("#", 1)[0]
            if look_of["base"]:
                c[s] = look(look_of["base"], uv[s])
            c[s, :3] *= np.power(np.asarray(look_of["colour"][:3], np.float32), 1 / 2.2)
            other = hq_paint.alpha(src, look_of)
            if other:
                c[s, 3] = look(other, uv[s])[:, 0]
            elif look_of["alpha"] == "OPAQUE":
                c[s, 3] = 1
        s = c[:, 3] > 0.45
        i, m, p, c = i[s], m[s], p[s], c[s]
        c[:, :3] *= (1 - fade * (1 - np.clip((p[:, 2] + depth[0]) / (depth[0] + depth[1]), 0, 1)))[:, None]
        v = np.einsum("ij,ijk->ik", m, x.n[x.f[i]])
        v = np.stack([v @ right, v @ up, v @ out], 1)
        if leaf:
            v[v[:, 2] < 0] *= -1
        cell = p[:, 1].astype(np.int64) * w + p[:, 0].astype(np.int64)
        o = np.argsort(p[:, 2], kind="stable"); cell, z = cell[o], p[o, 2]
        last = np.unique(cell[::-1], return_index=True); o = o[len(o) - 1 - last[1]]; z, cell = p[o, 2], last[0]
        near = z > best[cell]
        o, cell = o[near], cell[near]
        best[cell], colour[cell], normal[cell] = p[o, 2], c[o], v[o]
    hit = (best > -1e8).astype(np.float32)
    colour[:, 3] = hit; colour[:, :3] *= hit[:, None]; normal *= hit[:, None]
    small = lambda a: a.reshape(H, over, W, over, -1).mean((1, 3))[::-1]
    a = small(hit); rgb = small(colour[:, :3]) / np.maximum(a, 1e-6)
    n = small(normal); n[:, :, 2] = np.maximum(n[:, :, 2], 0.15 * a[:, :, 0]); n = np.where(a > 0.02, n, [0, 0, 1])
    n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
    return np.concatenate([rgb, a], 2).astype(np.float32), n.astype(np.float32)


class Kit:
    """Collects cards: one picture sheet, one mesh."""

    def __init__(self): self.pics, self.v, self.uv, self.n, self.f, self.of = [], [], [], [], [], []

    def photo(self, rgba, n):
        self.pics.append((rgba, n)); return len(self.pics) - 1

    def add(self, pic, v, st, f, n=None):
        """v: corners in metres, st: their place on the picture 0..1 (up), f: triangles."""
        v, f = np.asarray(v, float), np.asarray(f)
        self.f.append(f + sum(map(len, self.v))); self.v.append(v); self.uv.append(np.asarray(st, float)); self.of.append(np.full(len(v), pic))
        self.n.append(hq_mesh.normals(v, f) if n is None else np.asarray(n, float))

    def quad(self, pic, corner, right, up, size, st=(0, 0, 1, 1), n=None):
        c, r, u = np.asarray(corner, float), np.asarray(right, float) * size[0], np.asarray(up, float) * size[1]
        self.add(pic, [c, c + r, c + r + u, c + u], [(st[0], st[1]), (st[2], st[1]), (st[2], st[3]), (st[0], st[3])], [(0, 1, 2), (0, 2, 3)], n)

    def save(self, name, rough, extra=None):
        """extra: a Mesh and its material names that keep their own pictures (a trunk)."""
        gap, wide = 8, max(p[0].shape[1] for p in self.pics) + 16
        wide = max(wide, int(math.sqrt(sum((p[0].shape[0] + gap) * (p[0].shape[1] + gap) for p in self.pics)) * 1.08) + gap)
        at, x, y, line = {}, gap, gap, 0
        for i in sorted(range(len(self.pics)), key=lambda i: -self.pics[i][0].shape[0]):
            h, w = self.pics[i][0].shape[:2]
            if x + w + gap > wide:
                x, y, line = gap, y + line + gap, 0
            at[i] = x, y; x += w + gap; line = max(line, h)
        high = y + line + gap
        colour, normal = np.zeros((high, wide, 4), np.float32), np.zeros((high, wide, 3), np.float32); normal[:, :, 2] = 1
        for i, (x, y) in at.items():
            h, w = self.pics[i][0].shape[:2]
            colour[y:y + h, x:x + w], normal[y:y + h, x:x + w] = self.pics[i]
        import hq_textures
        colour[:, :, :3] = hq_textures.spread(colour[:, :, :3], colour[:, :, 3])
        v, uv, n, f, of = (np.concatenate(getattr(self, k)) for k in ("v", "uv", "n", "f", "of"))
        place = np.array([at[i] for i in range(len(self.pics))])[of]; size = np.array([p[0].shape[1::-1] for p in self.pics])[of]
        uv = np.stack([(place[:, 0] + uv[:, 0] * size[:, 0]) / wide, 1 - (place[:, 1] + (1 - uv[:, 1]) * size[:, 1]) / high], 1)
        folder = os.path.join(FOLDER, name); os.makedirs(folder, exist_ok=True)
        u8 = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
        Image.fromarray(u8(colour)).save(os.path.join(folder, "card.png")); Image.fromarray(u8(normal * 0.5 + 0.5)).save(os.path.join(folder, "card_n.png"))
        parts = [(Mesh(v, n, uv, np.zeros(len(v), int), f), dict(name="card", alphaMode="MASK", doubleSided=True, normalTexture=dict(index=1), pbrMetallicRoughness=dict(baseColorTexture=dict(index=0), metallicFactor=0, roughnessFactor=rough)))]
        images = [dict(uri="card.png"), dict(uri="card_n.png")]
        if extra:
            mesh, names = extra
            for i, key in enumerate(names):
                q = mesh.m[mesh.f[:, 0]] == i
                if not q.any():
                    continue
                m = hq_mesh.material(key); p = dict(metallicFactor=0, roughnessFactor=m["rough"]); one = dict(name="solid_" + m["name"], pbrMetallicRoughness=p)
                for k, t in (("base", "baseColorTexture"), ("mr", "metallicRoughnessTexture"), ("normal", None)):
                    if m[k]:
                        ref = dict(index=len(images)); images.append(dict(uri=os.path.relpath(m[k], folder).replace("\\", "/")))
                        if t: p[t] = ref
                        else: one["normalTexture"] = ref
                parts.append((mesh.keep(q), one))
        blob, views, acc, meshes, nodes = bytearray(), [], [], [], []

        def store(a, kind):
            views.append(dict(buffer=0, byteOffset=len(blob), byteLength=a.nbytes)); blob.extend(a.tobytes())
            acc.append(dict(bufferView=len(views) - 1, componentType=5125 if a.dtype == np.uint32 else 5126, count=len(a), type=kind)); return len(acc) - 1
        swap = lambda a: np.stack([a[:, 0], a[:, 2], -a[:, 1]], 1).astype(np.float32)
        for i, (m, _) in enumerate(parts):
            meshes.append(dict(primitives=[dict(attributes=dict(POSITION=store(swap(m.v), "VEC3"), NORMAL=store(swap(m.n), "VEC3"), TEXCOORD_0=store(np.stack([m.uv[:, 0], 1 - m.uv[:, 1]], 1).astype(np.float32), "VEC2")), indices=store(m.f.reshape(-1).astype(np.uint32), "SCALAR"), material=i)]))
            nodes.append(dict(name="card" if not i else "solid_%d" % i, mesh=i))
        json.dump(dict(asset=dict(version="2.0", generator="hq_cards.py"), scene=0, scenes=[dict(nodes=list(range(len(nodes))))], nodes=nodes, meshes=meshes, materials=[m for _, m in parts], images=images,
                       textures=[dict(source=i) for i in range(len(images))], accessors=acc, bufferViews=views, buffers=[dict(uri="scene.bin", byteLength=len(blob))]), open(os.path.join(folder, "scene.gltf"), "w"))
        open(os.path.join(folder, "scene.bin"), "wb").write(blob)
        print("  thẻ %s: %d ảnh %d x %d, %d tam giác thẻ" % (name, len(self.pics), wide, high, len(f)), flush=True)


def box(name, src, take=None, wall=0.02, lip=0.012, ppm=900, rough=0.6, cut=0.0, scale=1.0, thin=False):
    """A container with straight walls that may lean outwards. wall: how thick it is, lip: width of its upper edge, cut: size of the bevel at the corners,
    thin: one skin, seen from both sides."""
    x, names = hq_mesh.gather([dict(src=src, take=take, scale=scale)])
    lo, hi = x.v.min(0), x.v.max(0)
    x.v = x.v - [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]]
    top = float(x.v[:, 2].max()); kit = Kit()
    ring = lambda z0, z1: np.abs(x.v[(x.v[:, 2] >= z0) & (x.v[:, 2] <= z1)][:, :2]).max(0)
    a, b = ring(0, top * 0.12), ring(top * 0.55, top * 0.80)            # half sizes near the foot and under the lip
    lean = (b - a) / (top * 0.62)
    foot, head = a - lean * top * 0.06, a + lean * top * 0.94
    head = np.maximum(head, ring(top * 0.55, top) - 0.35 * wall)

    def corners(h, c): return np.array([(-h[0] + c, -h[1]), (h[0] - c, -h[1]), (h[0], -h[1] + c), (h[0], h[1] - c), (h[0] - c, h[1]), (-h[0] + c, h[1]), (-h[0], h[1] - c), (-h[0], -h[1] + c)]) if c else np.array([(-h[0], -h[1]), (h[0], -h[1]), (h[0], h[1]), (-h[0], h[1])])
    for inner in (False,) if thin else (False, True):
        f, h = corners(foot - inner * wall, cut), corners(head - inner * wall, cut)
        z0 = wall * 0.5 if inner else 0.0
        for i in range(len(f)):
            j = (i + 1) % len(f)
            p, q, r, s = (np.array([*c, z]) for c, z in ((f[i], z0), (f[j], z0), (h[j], top), (h[i], top)))
            if inner:
                p, q, r, s = q, p, s, r
            right = (q - p) / np.linalg.norm(q - p); up = (s + r) / 2 - (p + q) / 2; tall = np.linalg.norm(up); up /= tall
            mid = (p + q) / 2; wide = max(np.linalg.norm(q - p), np.linalg.norm(r - s))
            corner = mid - right * wide / 2
            pic = kit.photo(*shoot(x, names, corner, right, up, (wide, tall), ppm, (wall * (0.8 if inner else 1.1), 0.03 if not inner else 0.012), seed=i + 10 * inner))
            st = [((c - corner) @ right / wide, (c - corner) @ up / tall) for c in (p, q, r, s)]
            kit.add(pic, [p, q, r, s], st, [(0, 1, 2), (0, 2, 3)])
    f = corners(foot, cut); w = f.max(0)
    pic = kit.photo(*shoot(x, names, np.array([-w[0], -w[1], wall * 0.4]), (1, 0, 0), (0, 1, 0), 2 * w, ppm * 0.8, (wall, wall * 1.5), seed=30))
    kit.add(pic, [(*c, wall * 0.4) for c in f], (f + w) / (2 * w), [(0, i, i + 1) for i in range(1, len(f) - 1)])
    if lip:
        h, g = corners(head, cut), corners(head - lip - wall * 0.5, cut); w = h.max(0)
        pic = kit.photo(*shoot(x, names, np.array([-w[0], -w[1], top]), (1, 0, 0), (0, 1, 0), 2 * w, ppm * 0.8, (0.012, 0.01), seed=31))
        n = len(h); v = [(*c, top - 0.001) for c in h] + [(*c, top - 0.001) for c in g]
        kit.add(pic, v, (np.concatenate([h, g]) + w) / (2 * w), [t for i in range(n) for t in ((i, (i + 1) % n, n + (i + 1) % n), (i, n + (i + 1) % n, n + i))])
    kit.save(name, rough)


def crown(name, src, leaf, clumps=400, pics=8, px=400, rough=0.62, seed=5, grow=1.0, each=2, fade=0.55):
    """A tree: its trunk and thick branches as they are, its leaves as cards. A card shows a real bunch of whole leaves, so its outline is made of leaves."""
    x, names = hq_mesh.gather([dict(src=src)])
    soft = np.isin(x.m[x.f[:, 0]], [i for i, n in enumerate(names) if leaf in hq_mesh.material(n)["name"]])
    twig = np.isin(x.m[x.f[:, 0]], [i for i, n in enumerate(names) if "branch" in hq_mesh.material(n)["name"]])
    c = x.v[x.f[soft]].mean(1).astype(np.float32); rng = np.random.default_rng(seed)
    use = c[rng.permutation(len(c))[:30000]]; full = x.keep(soft | twig)

    def nearest(centre): return ((use ** 2).sum(1)[:, None] - 2 * use @ centre.T + (centre ** 2).sum(1)[None]).argmin(1)
    centre = [use[0]]                                                    # far points first, then means: even clumps
    far = np.linalg.norm(use - centre[0], axis=1)
    for _ in range(clumps - 1):
        centre.append(use[far.argmax()]); far = np.minimum(far, np.linalg.norm(use - centre[-1], axis=1))
    centre = np.array(centre)
    for _ in range(8):
        of = nearest(centre); many = np.maximum(np.bincount(of, minlength=clumps), 1)
        centre = (np.stack([np.bincount(of, use[:, i], clumps) for i in range(3)], 1) / many[:, None]).astype(np.float32)
    of = nearest(centre); many = np.bincount(of, minlength=clumps)
    size = np.sqrt(np.bincount(of, ((use - centre[of]) ** 2).sum(1), clumps) / np.maximum(many, 1))
    typical = float(np.median(size[many > 5]))
    middle = use.mean(0); middle[2] -= 0.25 * np.ptp(use[:, 2])
    out = centre - middle; out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)

    def frame(d, roll=0.0):
        u = np.array([0, 0, 1.0]) - d * d[2]
        u = np.array([1.0, 0, 0]) - d * d[0] if np.linalg.norm(u) < 0.2 else u
        u /= np.linalg.norm(u); r = np.cross(u, d)
        a = math.radians(roll); return r * math.cos(a) + u * math.sin(a), u * math.cos(a) - r * math.sin(a)
    kit, taken, wide = Kit(), [], []
    order = np.argsort(-np.array([(np.linalg.norm(use - p, axis=1) < 1.6 * typical).sum() for p in centre]))
    for i in order[int(0.04 * clumps):]:                                 # full bunches that are not beside each other; the very fullest are lumps
        if len(taken) == pics or any(np.linalg.norm(centre[i] - centre[j]) < 4 * typical for j in taken):
            continue
        d = out[i] * [1, 1, 0.5]; d /= np.linalg.norm(d); r, u = frame(d); reach = 1.75 * typical
        near = full.keep((np.abs(full.v[full.f].mean(1) - centre[i]) < 2 * reach).all(1))
        lab = hq_mesh.islands(near); n = np.bincount(lab)
        mid = np.stack([np.bincount(lab, near.v[:, k]) / n for k in range(3)], 1); long = np.zeros(len(n)); np.maximum.at(long, lab, np.linalg.norm(near.v - mid[lab], axis=1))
        away = np.where(long[lab[near.f[:, 0]]] < reach, np.linalg.norm(mid - centre[i], axis=1)[lab[near.f[:, 0]]], np.linalg.norm(near.v[near.f].mean(1) - centre[i], axis=1) * 1.25)
        near = near.keep(away < reach)
        q = np.stack([(near.v - centre[i]) @ r, (near.v - centre[i]) @ u, (near.v - centre[i]) @ d], 1); lo, hi = q.min(0), q.max(0); s = float(max(hi[:2] - lo[:2])) * 1.02
        at = centre[i] + r * ((lo[0] + hi[0]) / 2 - s / 2) + u * ((lo[1] + hi[1]) / 2 - s / 2)
        kit.photo(*shoot(near, names, at, r, u, (s, s), px / s, (-lo[2] + 0.01, hi[2] + 0.01), leaf=True, seed=len(taken), fade=fade)); taken.append(i); wide.append(s)
    print("  %d chùm, bán kính %.2f m, thẻ %.2f m, %d ảnh, kín %s" % (clumps, typical, np.mean(wide), len(taken), [round(float(p[0][:, :, 3].mean()), 2) for p in kit.pics]), flush=True)
    for i in range(clumps):
        if many[i] < 6:
            continue
        for k in range(each):
            d = rng.normal(0, 1, 3); d = d / np.linalg.norm(d) + 0.55 * out[i]; d /= np.linalg.norm(d)
            pic, flip = int(rng.integers(len(taken))), rng.random() < 0.5
            r, u = frame(d, rng.uniform(-40, 40)); s = wide[pic] * grow * float(np.clip(size[i] / typical, 0.75, 1.3))
            st = np.array([(0, 0), (1, 0), (1, 1), (0, 1.0)]); push = np.array([1, -1, 1, -1]) * 0.09 * s
            v = centre[i] + rng.normal(0, 0.25 * typical, 3) + (st[:, :1] - 0.5) * r * s + (st[:, 1:] - 0.5) * u * s + push[:, None] * d
            n = v - middle; n /= np.linalg.norm(n, axis=1, keepdims=True); n = 0.8 * n + 0.2 * out[i] + [0, 0, 0.12]
            kit.add(pic, v, np.stack([1 - st[:, 0] if flip else st[:, 0], st[:, 1]], 1), [(0, 1, 2), (0, 2, 3)], n / np.linalg.norm(n, axis=1, keepdims=True))
    wood = x.keep(~soft)
    part = hq_mesh.islands(wood)[wood.f[:, 0]]                             # twigs are on the cards already
    lo, hi = np.full((part.max() + 1, 3), 1e9), np.full((part.max() + 1, 3), -1e9)
    for i in range(3):
        np.minimum.at(lo, part, wood.v[wood.f[:, i]]); np.maximum.at(hi, part, wood.v[wood.f[:, i]])
    long, count = np.linalg.norm(hi - lo, axis=1), np.bincount(part)
    thick = np.sqrt(np.bincount(part, wood.area()) / np.maximum(long, 1e-6) / math.pi / 3)
    print("  gỗ:", len(count), "nhánh, giữ", int((thick > np.sort(thick)[-min(40, len(thick))]).sum() + 1), "dày nhất", np.round(np.sort(thick)[-6:], 3))
    wood = wood.keep((thick >= np.sort(thick)[-min(40, len(thick))])[part])
    if len(wood.f) > 9000:
        wood = hq_mesh.simplify(wood, [dict(goal=9000, error=0.02)], name="cards_" + name)[0]
    kit.save(name, rough, (wood, names))


def cage(name, src, rot, high, wire=0.004, ppm=1000, rough=0.5, sides=16):
    """The wires before and behind the blades of a fan, as two shallow bowls in the metres and the pose of the source. Its row takes the fan without them."""
    x, names = hq_mesh.gather([dict(src=src)]); R = hq_mesh.turn(rot); k = high / np.ptp((x.v @ R.T)[:, 2])
    x.v, x.n = x.v @ R.T * k, x.n @ R.T
    x = x.keep(hq_mesh.strands(x, wire, 0.15 * high))
    lo, hi = x.v.min(0), x.v.max(0); mid = (lo + hi) / 2; big = float(max(hi[0] - lo[0], hi[2] - lo[2])) / 2
    away = lambda m: np.hypot(m.v[:, 0] - mid[0], m.v[:, 2] - mid[2])
    rim = float(np.median(x.v[away(x) > 0.97 * big][:, 1])); s = 2 * big * 1.05; turns = np.arange(sides) / sides * 2 * math.pi
    kit = Kit()
    for side in (-1, 1):                                                 # in front of the blades, behind them
        half = x.keep((x.v[x.f].mean(1)[:, 1] - rim) * side > -0.001); r, u = np.array([-side, 0, 0.0]), np.array([0, 0, 1.0])
        at = np.array([mid[0] + side * s / 2, rim, mid[2] - s / 2]); out = away(half); deep = np.abs(half.v[:, 1] - rim)
        pic = kit.photo(*shoot(half, names, at, r, u, (s, s), ppm, (0.01, float(deep.max()) + 0.01), seed=9 + side))
        hole = float(np.quantile(out, 0.01)); rings = [big / math.cos(math.pi / sides)] + [hole + (big - hole) * q for q in (0.86, 0.5, 0)]
        depth = [0.0] + [float(np.quantile(deep[np.abs(out - q) < 0.02 * big + 0.004], 0.8)) for q in rings[1:]]
        v = np.array([(mid[0] + q * math.cos(a), rim + side * d, mid[2] + q * math.sin(a)) for q, d in zip(rings, depth) for a in turns])
        f = np.array([t for j in range(len(rings) - 1) for i in range(sides) for a, b in ((j * sides + i, j * sides + (i + 1) % sides),) for t in ((a, b, b + sides), (a, b + sides, a + sides))])
        if np.cross(v[f[0, 1]] - v[f[0, 0]], v[f[0, 2]] - v[f[0, 0]])[1] * side < 0:
            f = f[:, ::-1]
        kit.add(pic, v @ R / k, np.stack([(v - at) @ r / s, (v - at) @ u / s], 1), f)
        print("  lồng quạt %s: bán kính %.3f, sâu %s, kín %.2f" % ("trước" if side < 0 else "sau", big, np.round(depth, 3), kit.pics[pic][0][:, :, 3].mean()), flush=True)
    kit.save(name, rough)


CARDS = {
    "crate": (box, "p:plastic_crate_03", dict(wall=0.016, lip=0.012, ppm=1000, rough=0.5)),
    "wicker": (box, "p:wicker_basket_01", dict(wall=0.013, lip=0.012, ppm=1200, rough=0.75, cut=0.03, thin=True)),
    "basket_big": (box, "s:plastic-basket", dict(take="Basket (004)/", wall=0.012, lip=0.02, ppm=800, rough=0.45, cut=0.02, thin=True)),
    "basket_blue": (box, "s:plastic-basket", dict(take="Basket (005)/", wall=0.010, lip=0.02, ppm=800, rough=0.45, cut=0.02, thin=True)),
    "basket_green": (box, "s:plastic-basket", dict(take="Basket (006)/", wall=0.010, lip=0.02, ppm=800, rough=0.45, cut=0.02, thin=True)),
    "fan_cage": (cage, "s:electric-fan", dict(rot=(90, 0, 0), high=0.95)),
    "tree_small": (crown, "p:tree_small_02", dict(leaf="leaves", clumps=400)),
    "tree_island": (crown, "p:island_tree_02", dict(leaf="leaves", clumps=400)),
}
SOURCES = {name: c[1] for name, c in CARDS.items()}


def make(name):
    path = os.path.join(FOLDER, name, "scene.gltf")
    if not os.path.exists(path):
        build, src, more = CARDS[name]
        build(name, src, **more)
    return path


if __name__ == "__main__":
    import shutil
    for n in sys.argv[1:] or CARDS:
        shutil.rmtree(os.path.join(FOLDER, n), ignore_errors=True); make(n)
