"""Face covers and hats for the survivors: masks, a wrapped scarf and a conical leaf hat, built on the head itself.

The mask is a grid in directions around the middle of the head, so it follows any head. The skin under it is deleted:
nothing can poke through, and the covered part of the scanned face does not ship at all.
Blender axes: Z up, the face looks along -Y. Outline points are places on the shared Rocketbox head texture.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import _atlas as atlas
import _lodlib as lib

SIZE = 1024
TOP = [(.500, .300), (.440, .325), (.390, .338), (.335, .345), (.292, .347)]
LOW = [(.500, .520), (.430, .505), (.370, .480), (.325, .448), (.292, .415)]
EARS = [(.278, .318), (.272, .418)]
KINDS = {
    "medical_blue": dict(colour=(.50, .68, .78), strap=(.90, .91, .91), pleats=3, lift=.004, rough=.80),
    "medical_white": dict(colour=(.84, .88, .88), strap=(.92, .92, .92), pleats=3, lift=.004, rough=.80),
    "dust": dict(colour=(.80, .79, .74), strap=(.83, .56, .12), pleats=0, lift=.012, rough=.88),
    "black": dict(colour=(.085, .088, .098), strap=(.07, .07, .08), pleats=0, lift=.005, rough=.84),
    "cloth": dict(colour=(.60, .34, .42), strap=(.55, .30, .38), pleats=0, lift=.006, rough=.90, flowers=True),
    "scarf": dict(colour=(.86, .85, .81), strap=(.86, .85, .81), pleats=0, lift=.006, rough=.92, checks=True),
}


def direction(theta, phi):
    return Vector((math.sin(theta) * math.cos(phi), -math.cos(theta) * math.cos(phi), math.sin(phi)))


def angles(p, c):
    d = p - c
    return math.atan2(d.x, -d.y), math.asin(max(-1, min(1, d.z / max(d.length, 1e-9))))


class Head:
    def __init__(self, body):
        me = body.data
        self.slot = next(i for i, m in enumerate(me.materials) if "head" in m.name.lower())
        self.faces = [p for p in me.polygons if p.material_index == self.slot]
        self.co = [v.co.copy() for v in me.vertices]
        self.uv = me.uv_layers[0].data
        # The inside of the mouth and the eyeballs sit in the lower left corner of the head texture.
        self.inner = {p.index for p in self.faces if self._corner(p)}
        self.tree = BVHTree.FromPolygons(self.co, [tuple(p.vertices) for p in self.faces if p.index not in self.inner])
        self.uv_tree = BVHTree.FromPolygons(
            [Vector((*self.uv[l].uv, 0)) for p in self.faces for l in p.loop_indices],
            list(self._ranges()))
        ears = [self.at(u, .37) for u in (.262, .738)]
        nose = self.at(.5, .345)
        self.c = Vector(((ears[0].x + ears[1].x) / 2, (ears[0].y + ears[1].y) / 2 - .018, nose.z))

    def _corner(self, p):
        u, v = np.mean([self.uv[l].uv for l in p.loop_indices], axis=0)
        return v < .42 and u < .115 or v < .22 and u < .20

    def _ranges(self):
        n = 0
        for p in self.faces:
            yield tuple(range(n, n + p.loop_total))
            n += p.loop_total

    def at(self, u, top):
        """Point of the head under a place on the texture (top = distance from the upper edge)."""
        q = Vector((u, 1 - top, 0))
        near, _, k, _ = self.uv_tree.find_nearest(q)
        p = self.faces[k]
        a, b, c = [self.uv[l].uv for l in list(p.loop_indices)[:3]]
        A, B, C = [self.co[v] for v in list(p.vertices)[:3]]
        det = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)
        s = ((near.x - a.x) * (c.y - a.y) - (c.x - a.x) * (near.y - a.y)) / det
        t = ((b.x - a.x) * (near.y - a.y) - (near.x - a.x) * (b.y - a.y)) / det
        return A + (B - A) * s + (C - A) * t

    def radius(self, theta, phi, default=.08):
        d = direction(theta, phi)
        hit = self.tree.ray_cast(self.c + d * .35, -d, .35)[0]
        return (hit - self.c).length if hit else default

    def outline(self, places):
        pairs = [(angles(self.at(u, v), self.c), angles(self.at(1 - u, v), self.c)) for u, v in places]
        return np.array([(abs(a[0] - b[0]) / 2, (a[1] + b[1]) / 2) for a, b in pairs])


class Mesh:
    def __init__(self):
        self.co, self.faces, self.uvs = [], [], []

    def grid(self, points, uv, closed=False, flip=False):
        """points[row][column]; faces look to the left of the row direction unless flipped."""
        rows, cols, first = len(points), len(points[0]), len(self.co)
        self.co += [p for row in points for p in row]
        for r in range(rows - 1):
            for k in range(cols if closed else cols - 1):
                ids = [(r, k), (r + 1, k), (r + 1, k + 1), (r, k + 1)]
                ids = ids[::-1] if flip else ids
                self.faces.append([first + a * cols + b % cols for a, b in ids])
                self.uvs += [uv(a / (rows - 1), b / (cols if closed else cols - 1)) for a, b in ids]

    def join(self, body, name, bone):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(c) for c in self.co], [], self.faces)
        layer = me.uv_layers.new(name=body.data.uv_layers[0].name)
        layer.data.foreach_set("uv", [x for c in self.uvs for x in c])
        me.shade_smooth()
        me.materials.append(bpy.data.materials.new(name))
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        ob.vertex_groups.new(name=bone).add(range(len(me.vertices)), 1.0, "REPLACE")
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        body.select_set(True)
        bpy.context.view_layer.objects.active = body
        bpy.ops.object.join()


def relax(floor, closed, rounds=160):
    """Tight cloth: as smooth as possible without going below `floor` (rows x columns)."""
    r = floor.copy()
    for _ in range(rounds):
        p = np.pad(r, ((1, 1), (0, 0)), "edge")
        q = np.pad(r, ((0, 0), (1, 1)), "wrap" if closed else "edge")
        mean = (p[:-2] + p[2:] + q[:, :-2] + q[:, 2:]) / 4
        side = (q[:, :-2] + r * 2 + q[:, 2:]) / 4
        mean[0], mean[-1] = side[0], side[-1]
        r = np.maximum(floor, mean)
    return r


def add_mask(body, bone, kind, folder):
    spec, head = KINDS[kind], Head(body)
    wrap = kind == "scarf"
    rng = np.random.default_rng(11)
    top, low = head.outline(TOP), head.outline(LOW)
    print("COVER centre", [round(x, 3) for x in head.c], "top", np.degrees(top).round(0).tolist(), "low",
          np.degrees(low).round(0).tolist())
    rows, cols = 13, 40 if wrap else 27
    if wrap:
        ear = head.outline([EARS[1]])[0]
        theta = np.linspace(-math.pi, math.pi, cols, endpoint=False)
        upper = np.interp(abs(theta), [*top[:4, 0], ear[0], math.pi], [*top[:4, 1], ear[1] - .10, ear[1] - .16])
        lower = np.interp(abs(theta), [*low[:3, 0], ear[0], math.pi], [*(low[:3, 1] - .04), ear[1] - .40, ear[1] - .46])
    else:
        end = (top[-1, 0] + low[-1, 0]) / 2
        s = np.linspace(-1, 1, cols)
        theta = np.sign(s) * abs(s) ** .9 * end
        order_t, order_l = top[np.argsort(top[:, 0])], low[np.argsort(low[:, 0])]
        upper = np.interp(abs(theta), order_t[:, 0], order_t[:, 1])
        lower = np.interp(abs(theta), order_l[:, 0], order_l[:, 1])
    for _ in range(2):
        for line in (upper, lower):
            q = np.pad(line, 1, "wrap" if wrap else "edge")
            line[:] = (q[:-2] + 2 * q[1:-1] + q[2:]) / 4
    t = np.linspace(0, 1, rows)[:, None]
    phi = upper[None] * (1 - t) + lower[None] * t
    skin = np.array([[head.radius(theta[k], phi[r, k]) for k in range(cols)] for r in range(rows)])
    rim = np.minimum(np.minimum(t, 1 - t) * 5, 1)
    if not wrap:
        rim = rim * np.minimum((1 - abs(np.linspace(-1, 1, cols)))[None] * 5, 1)
    centre = np.exp(-(theta / .55) ** 2)[None]
    lift = .0016 + rim * (.002 + (spec["lift"] - .002) * (centre if spec["lift"] > .008 else 1))
    radius = relax(skin + lift, wrap)
    if wrap:  # the scarf hangs close to jaw and neck
        t_low = np.clip((t - .35) / .65, 0, 1)
        radius = np.minimum(radius, skin + lift + .016 - .010 * t_low)
        for _ in range(6):
            p, q = np.pad(radius, ((1, 1), (0, 0)), "edge"), np.pad(radius, ((0, 0), (1, 1)), "wrap")
            radius = np.maximum(skin + .002, (p[:-2] + p[2:] + q[:, :-2] + q[:, 2:]) / 4)
    if wrap:  # folds
        wave = sum(rng.uniform(.3, 1) * np.sin(theta[None] * n + 5 * t * rng.uniform(.5, 1.5) + rng.uniform(0, 6)) for n in (3, 5, 8))
        radius = radius + .0012 * (wave - wave.min()) + .0022 * (np.sin(t * 17 + np.sin(theta * 2)[None]) + 1) * rim
    points = [[head.c + direction(theta[k], phi[r, k]) * radius[r, k] for k in range(cols)] for r in range(rows)]
    mesh = Mesh()
    mesh.grid(points, lambda r, k: (.02 + .96 * k, .98 - .74 * r), closed=wrap)
    # Turned-in hem: gives the edge thickness and closes the gap to the skin.
    inside = lambda p: p + (head.c - p).normalized() * .006
    hems = [([points[0], [inside(p) for p in points[0]]], True), ([points[-1], [inside(p) for p in points[-1]]], False)]
    if not wrap:
        for k, flip in ((0, False), (-1, True)):
            line = [row[k] for row in points]
            hems.append(([line, [inside(p) for p in line]], flip))
    for n, (strip, flip) in enumerate(hems):
        mesh.grid(strip, lambda r, k, n=n: (.02 + .96 * k, .205 - n * .035 - .022 * r), closed=wrap, flip=flip)
    if not wrap:
        n = 0
        for side in (-1, 1):
            for row, (u, v) in ((1, EARS[0]), (-2, EARS[1])):
                a = angles(points[row][0 if side < 0 else -1], head.c)
                e = angles(head.at(u if head.at(u, v).x * side > 0 else 1 - u, v), head.c)
                lines = [[], []]
                for i in range(7):
                    f = i / 6
                    th, ph = a[0] + (e[0] - a[0]) * f, a[1] + (e[1] - a[1]) * f
                    for j, d in enumerate((.017, -.017)):
                        r = head.radius(th, ph + d) + (.0022 if i < 6 else -.003)
                        lines[j].append(head.c + direction(th, ph + d) * r)
                mesh.grid(lines, lambda r, k, n=n: (.02 + .22 * k + .245 * n, .055 - .03 * r), flip=side < 0)
                n += 1

    # Remove the skin under the cover, with a margin, and the inside of the mouth.
    def covered(p):
        th, ph = angles(p, head.c)
        if not wrap and abs(th) > theta[-1] - .10:
            return False
        hi, lo = np.interp(th, theta, upper), np.interp(th, theta, lower)
        return lo + .13 < ph < hi - .13
    under = {i for i, p in enumerate(head.co) if covered(p) and (p - head.c).length > .03}
    gone = [p.index for p in head.faces if p.index in head.inner and np.mean([head.uv[l].uv for l in p.loop_indices], axis=0)[0] < .20
            and all(-.12 < head.co[v].x < .12 for v in p.vertices) or p.index not in head.inner and all(v in under for v in p.vertices)]
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(body.data)
    bm.free()
    mesh.join(body, "face_cover", bone)
    paint_mask(kind, folder)
    print(f"COVER {kind}: {len(gone)} covered faces removed, {len(mesh.faces) * 2} triangles added")


def noise(rng, size, cell):
    """Smooth value noise in -1..1, `cell` pixels per knot."""
    n = size // cell + 3
    g = rng.uniform(-1, 1, (n, n))
    x = np.arange(size) / cell
    i, f = x.astype(int), x % 1
    f = f * f * (3 - 2 * f)
    rows = g[i] * (1 - f)[:, None] + g[i + 1] * f[:, None]
    return rows[:, i] * (1 - f) + rows[:, i + 1] * f


def save(folder, name, colour, height, rough, depth):
    dy, dx = np.gradient(height)
    n = np.dstack([-dx * depth, -dy * depth, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    for kind, a in (("color", colour), ("normal", n * .5 + .5), ("roughness", np.repeat(rough[..., None], 3, 2))):
        atlas.write_png(os.path.join(folder, f"{name}_{kind}.png"), np.clip(a, 0, 1).astype(np.float32))


def paint_mask(kind, folder):
    """Rows bottom-up. Cloth above v .24, hems and straps below."""
    spec, rng = KINDS[kind], np.random.default_rng(5)
    v, u = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    c = np.empty((SIZE, SIZE, 3))
    c[:] = spec["colour"]
    x, y = (u - .02) / .96, (.98 - v) / .74  # across; 0 top .. 1 bottom
    cloth = v > .23
    height = 1.2 * noise(rng, SIZE, 90) + .5 * noise(rng, SIZE, 34)
    weave = np.sin(u * SIZE * math.pi / 2) * np.sin(v * SIZE * math.pi / 2)
    height += .12 * weave
    if spec.get("checks"):  # black and white checked scarf of the Mekong delta
        a, b = (x * 26) % 1 < .5, (y * 9) % 1 < .5
        dark = (a.astype(float) + b) / 2
        c = c * (1 - .86 * dark)[..., None]
        c[(y > .93) & cloth] = (.62, .12, .10)
        height += 2.0 * np.sin(y * 17 + np.sin(x * 12) * 1.2)
    if spec.get("flowers"):
        for _ in range(150):
            fx, fy, r = rng.uniform(0, SIZE), rng.uniform(.25 * SIZE, SIZE), rng.uniform(11, 19)
            dx, dy = u * SIZE - fx, v * SIZE - fy
            d, a = np.hypot(dx, dy), np.arctan2(dy, dx) + rng.uniform(0, 6)
            petal = d < r * (.72 + .28 * np.cos(5 * a))
            c[petal] = [(.90, .80, .72), (.86, .60, .30), (.42, .20, .34)][rng.integers(3)]
            c[d < r * .26] = (.80, .62, .20)
    if spec["pleats"]:
        fold = (y * (spec["pleats"] + 1.0)) % 1
        inner = (y > .16) & (y < .90)
        height += np.where(inner, 7 * np.clip(fold * 1.0, 0, 1) ** 2, 0)
        c = c * np.where(inner & (fold > .93), .80, 1)[..., None]
        wire = (y > .035) & (y < .075) & (abs(x - .5) < .16)
        height += 3.0 * wire
    elif not spec.get("checks"):
        seam = abs(x - .5) * SIZE
        height -= 3.5 * np.exp(-(seam / 3) ** 2)
        c = c * (1 - .22 * np.exp(-(seam / 3) ** 2))[..., None]
    edge = np.minimum(np.minimum(y, 1 - y) * .74, 1 if spec.get("checks") else np.minimum(x, 1 - x) * .96) * SIZE
    stitch = (abs(edge - 17) < 2.2) & cloth & ((u + v) * SIZE % 13 < 8)
    if not spec.get("checks"):
        c = np.where(stitch[..., None], c * .74, c)
        height -= 2.2 * np.exp(-((edge - 17) / 3) ** 2) * cloth
    dirt = np.clip(.5 + .5 * noise(rng, SIZE, 120) + .35 * noise(rng, SIZE, 40), 0, 1)
    c = c * (1 - .20 * dirt * (.5 + y.clip(0, 1) * .7))[..., None] * np.array([1, .985, .955]) ** dirt[..., None]
    c = c * (1 + .025 * weave[..., None])
    c[v <= .07] = np.array(spec["strap"]) * .95
    hem = (v > .07) & ~cloth
    c[hem] = np.array(spec["colour"]) * .70
    height[~cloth] = 0
    save(folder, "face_cover", c, height, np.full((SIZE, SIZE), spec["rough"]), .55)


def add_leaf_hat(body, bone, folder, radius=.195, tall=.150, tilt=7):
    """Conical leaf hat: lowest place where the hair fits inside, tipped a little forward, with a chin ribbon."""
    head = Head(body)
    brow = head.at(.5, .235)
    turn = np.radians(tilt)
    up = Vector((0, -math.sin(turn), math.cos(turn)))
    ahead = Vector((0, -math.cos(turn), -math.sin(turn)))
    side = Vector((1, 0, 0))
    names = [g.name for g in body.vertex_groups]
    owner = [names[max(g, key=lambda q: q[1])[0]] if g else "" for g in lib.weights_of(body.data)]
    points = [p for p, o in zip(head.co, owner) if p.z > brow.z - .02 and abs(p.x - head.c.x) < .16]
    base = Vector((head.c.x, head.c.y + .012, brow.z + .006))
    need = 0.0
    for p in points:
        d = p - base
        out, h = math.hypot(d.dot(side), d.dot(ahead)), d.dot(up)
        need = max(need, h + .004 - tall * (1 - out / radius)) if out < radius else need
    base += up * need
    print(f"HAT rim {base.z:.3f} m, brow {brow.z:.3f}, raised {need * 1000:.0f} mm to clear the hair")
    seg, mesh = 32, Mesh()
    rings = [.012, .30, .62, 1.0]

    def ring(f, drop):
        h = tall * (1 - f) + .006 * math.sin(f * math.pi) - drop
        return [base + up * h + (side * math.sin(a) + ahead * math.cos(a)) * radius * f
                for a in np.linspace(0, 2 * math.pi, seg, endpoint=False)]
    for cx, drop, flip in ((.25, 0, False), (.75, .0035, True)):
        def uv(r, k, cx=cx):
            f = float(np.interp(r, np.linspace(0, 1, len(rings)), rings))
            a = k * 2 * math.pi
            return cx + .235 * f * math.sin(a), .72 + .235 * f * math.cos(a)
        mesh.grid([ring(f, drop) for f in rings], uv, closed=True, flip=flip)
    lines = [[], []]  # ribbon: down one cheek, under the chin, up the other; lies on the mask
    co = [v.co.copy() for v in body.data.vertices]
    tree = BVHTree.FromPolygons(co, [tuple(p.vertices) for p in body.data.polygons
                                     if (body.data.materials[p.material_index].name.startswith("face_cover") or p.material_index == head.slot)
                                     and min(co[v].z for v in p.vertices) > head.c.z - .095])
    steps = 25
    for i in range(steps):
        a = math.pi * 1.10 * (i / (steps - 1) - .5)
        d = Vector((math.sin(a), 0, -math.cos(a)))
        start = Vector((head.c.x, head.c.y - .020, head.c.z + .01))
        for j, dy in enumerate((-.006, .006)):
            o = start + Vector((0, dy, 0))
            hit = tree.ray_cast(o + d * .3, -d, .3)[0]
            r = min((hit - o).length + .003, .105) if hit else .085
            lines[j].append((r, o, d))
    for j in (0, 1):
        r = relax(np.array([[q[0] for q in lines[j]]]), False, 60)[0]
        lines[j] = [o + d * r[i] for i, (_, o, d) in enumerate(lines[j])]
        for end in (0, -1):  # up into the hat
            p = lines[j][end]
            goal = Vector((p.x, p.y, 0))
            for _ in range(3):
                q = goal - base
                out = math.hypot(q.dot(side), q.dot(ahead))
                goal += Vector((0, 0, 1)) * ((tall * (1 - out / radius) - .004 - q.dot(up)) / up.z)
            lines[j].insert(0 if end == 0 else len(lines[j]), goal)
    mesh.grid(lines, lambda r, k: (.03 + .94 * k, .10 - .04 * r))
    mesh.join(body, "leaf_hat", bone)
    paint_hat(folder)


def paint_hat(folder):
    rng = np.random.default_rng(3)
    v, u = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    c = np.empty((SIZE, SIZE, 3))
    c[:] = (.80, .69, .47)
    height = np.zeros((SIZE, SIZE))
    for n, cx in enumerate((.25, .75)):
        dx, dy = u - cx, v - .72
        f, a = np.hypot(dx, dy) / .235, np.arctan2(dx, dy)
        here = f < 1.05
        blade = rng.uniform(-1, 1, 73)
        k = ((a / (2 * math.pi)) % 1) * 72
        i = k.astype(int)
        leaf = blade[i % 72]
        rings = np.exp(-(((f * 16) % 1 - .5) / .13) ** 2)
        fibre = noise(rng, SIZE, 7) * .5
        tone = 1 + .10 * leaf + .05 * fibre - .16 * np.exp(-((k % 1) / .07) ** 2) - .10 * rings * (1 if n == 0 else 2.6)
        tone *= 1 - .10 * np.clip(noise(rng, SIZE, 110), 0, 1)
        tone *= np.where(f > .955, .72, 1) * (1 if n == 0 else .74)
        c = np.where(here[..., None], c * tone[..., None], c)
        height += here * (1.6 * rings * (1 if n == 0 else 2) + .8 * leaf + .3 * fibre)
    band = v < .30
    c[band] = np.array((.62, .16, .24)) * (1 + .08 * np.sin(v[band] * 900))[:, None]
    save(folder, "leaf_hat", c, height, np.where(band, .55, .62), .6)
