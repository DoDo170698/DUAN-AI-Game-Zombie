"""Puts the gear of survivor_gear.py on the survivor: one FBX, four LODs, two materials, same skeleton and bind pose.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/survivor_pack.py -- Nurse --out <folder>
        [--body none|<npz>] [--tris 13000,3000,1100,380]

Writes <out>/Survivor_<Name>/MS_Survivor_<Name>.fbx. LOD0 of the body takes the refined clothes of survivor_cloth.py
(gear/<Name>/cloth.npz) when they are there, the other LODs stay as they were; gear is a second submesh.
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _gearlib as g  # noqa: E402
import zombie_lod_build as z  # noqa: E402
from _simplify import Simplifier  # noqa: E402

SMALL = [0, .0012, .007, .02]       # square metres: pieces under this are left out of LOD k


STRAPS = ("strap", "web", "chest", "belt", "armband", "roll_strap", "sling", "handle", "mat_tie", "coil_tie", "wrench_loop", "band")


def flat_straps(low):
    """Webbing is flat: its wide side gets the normals of that side alone, or light runs over it as over a hose."""
    names = [str(n) for n in low["names"]]
    flat = [i for i, n in enumerate(names) if n.rstrip("-0123456789") in STRAPS]
    k = np.flatnonzero(np.isin(low["piece"], flat))
    co, tri = low["co"], low["tri"][k]
    p = co[tri]
    face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])           # as long as twice the area
    unit = face / np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-14)
    _, weld = np.unique(np.round(co[tri].reshape(-1, 3) * 2e5).astype(np.int64), axis=0, return_inverse=True)
    weld = weld.ravel()
    order = np.argsort(weld, kind="stable")
    start = np.r_[0, np.flatnonzero(np.diff(weld[order])) + 1, len(order)]
    no = low["no"].copy()
    for a, b in zip(start[:-1], start[1:]):
        c = order[a:b]
        f = c // 3
        near = (unit[f] @ unit[f].T) > .72                         # faces up to 44 degrees apart share a normal
        v = near.astype(float) @ face[f]
        no[k[f], c % 3] = v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-14)
    return no


def lod_of(low, target, level):
    """co, triangles, corner uv, corner normals, weights, piece per triangle of the gear at one level."""
    co, tri, uv, no, w, piece = (low[k] for k in ("co", "tri", "uv", "no", "w", "piece"))
    t = co[tri]
    area = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1) / 2
    whole = np.bincount(piece, area)
    keep = whole[piece] >= SMALL[level]
    tri, uv, no, piece = tri[keep], uv[keep], no[keep], piece[keep]
    if target and len(tri) > target:
        s = Simplifier(co, tri, uv, w, None, crease_weight=3.0, skin_weight=.1)
        s.run(target)
        alive = np.flatnonzero(s.alive)
        old_no = {}
        for f, n in zip(tri, no):
            for v, k in zip(f, n):
                old_no.setdefault(int(v), []).append(k)
        tri2 = np.array([s.faces[i] for i in alive])
        uv2 = np.array([s.uv[i] for i in alive])
        p = co[tri2]
        fn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
        no2 = np.zeros((len(tri2), 3, 3))
        for i, f in enumerate(tri2):
            for j, v in enumerate(f):
                k = max(old_no[int(v)], key=lambda q: float(q @ fn[i]))
                no2[i, j] = k if float(k @ fn[i]) > .1 else fn[i]
        tri, uv, no, piece = tri2, uv2, no2, piece[alive]
    used, idx = np.unique(tri, return_inverse=True)
    return dict(co=co[used], tri=idx.reshape(-1, 3), uv=uv, no=no, w=w[used], piece=piece)


def far_lod(level_mesh, target):
    """Blender's Decimate for the last levels, where seams no longer matter."""
    co, tri, uv, no, w = (level_mesh[k] for k in ("co", "tri", "uv", "no", "w"))
    me = bpy.data.meshes.new("far")
    me.from_pydata(co.tolist(), [], tri.tolist())
    o = bpy.data.objects.new("far", me)
    bpy.context.collection.objects.link(o)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.astype(np.float32).ravel())
    for b in range(w.shape[1]):
        gr = o.vertex_groups.new(name=str(b))
        for v in np.flatnonzero(w[:, b] > 1e-3):
            gr.add((int(v),), float(w[v, b]), "REPLACE")
    me.shade_smooth()
    g.shrink(o, target)
    me = o.data
    tri2 = g.triangles(me)
    lt = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("loops", lt)
    u = np.empty(len(me.loops) * 2)
    me.uv_layers[0].data.foreach_get("uv", u)
    n = np.empty(len(me.loops) * 3)
    me.corner_normals.foreach_get("vector", n)
    w2 = np.zeros((len(me.vertices), w.shape[1]))
    for v in me.vertices:
        for gr in v.groups:
            w2[v.index, gr.group] = gr.weight
    out = dict(co=g.coords(me), tri=tri2, uv=u.reshape(-1, 2)[lt].reshape(-1, 3, 2), no=n.reshape(-1, 3)[lt].reshape(-1, 3, 3), w=w2)
    bpy.data.objects.remove(o)
    return out


def limit(w, n):
    k = np.argsort(-w, 1)[:, n:]
    w = w.copy()
    np.put_along_axis(w, k, 0, 1)
    w[w < .01 * w.max(1, keepdims=True)] = 0
    return w / w.sum(1, keepdims=True)


def move_together(low, cloth="vest", strap="sling"):
    """A vest under a sling takes the sling's bone weights there, so it does not come through when the shoulder moves
    (survivor_cloth.py does the same for the shirt under every strap)."""
    names, w = [str(x) for x in low["names"]], low["w"].copy()
    if cloth not in names or strap not in names:
        return w
    of = lambda name: low["tri"][np.isin(low["piece"], [i for i, x in enumerate(names) if x == name])]
    tri, v = of(strap), np.unique(of(cloth))
    bar = np.array([(1, 0, 0), (0, 1, 0), (0, 0, 1), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (1 / 3, 1 / 3, 1 / 3)])
    s, sw = (np.einsum("gk,tkc->tgc", bar, a[tri]).reshape(-1, a.shape[1]) for a in (low["co"].astype(float), w.astype(float)))
    for some in np.array_split(v, len(v) // 400 + 1):
        d = np.linalg.norm(low["co"][some][:, None] - s[None], axis=2)
        i = np.argsort(d, 1)[:, :5]
        near = np.take_along_axis(d, i, 1)
        c = 1 / (near + 5e-4) ** 2
        theirs = (sw[i] * (c / c.sum(1, keepdims=True))[..., None]).sum(1)
        k = np.clip((near[:, 0] - .010) / .018, 0, 1)
        k = (1 - k * k * (3 - 2 * k))[:, None]
        w[some] = w[some] * (1 - k) + theirs * k
    return w


def under_vest(low, body, co, tri):
    """Faces of the body that a vest covers for good, 2 cm and more from its edges: they are left out, so the shirt cannot come
    through where a big face of the vest cuts the corner of a bent back. File axes in; a mask of the faces to keep out."""
    from mathutils.bvhtree import BVHTree
    names = [str(x) for x in low["names"]]
    keep = np.ones(len(tri), bool)
    if "vest" not in names:
        return keep
    vest = low["tri"][low["piece"] == names.index("vest")]
    turn = np.array(body.turn)
    p = co @ turn[:3, :3].T + turn[:3, 3]
    q = p[tri]
    face = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    face /= np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-12)
    tree = BVHTree.FromPolygons([Vector(c) for c in low["co"]], [tuple(map(int, t)) for t in vest], all_triangles=True)
    _, weld = np.unique(np.round(low["co"] * 2e4).astype(np.int64), axis=0, return_inverse=True)
    e = np.sort(weld.ravel()[np.concatenate([vest[:, [0, 1]], vest[:, [1, 2]], vest[:, [2, 0]]])], 1)
    at = np.zeros((weld.max() + 1, 3))
    at[weld.ravel()] = low["co"]
    e, count = np.unique(e, axis=0, return_counts=True)
    e = e[count == 1]
    rim = np.concatenate([at[e[:, 0]] * (1 - k) + at[e[:, 1]] * k for k in (0, .34, .67)])
    bar = np.array([(1, 0, 0), (0, 1, 0), (0, 0, 1), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (1 / 3, 1 / 3, 1 / 3)])
    box = low["co"][np.unique(vest)]
    near = np.flatnonzero(((q.mean(1) > box.min(0)) & (q.mean(1) < box.max(0))).all(1))
    for f in near:
        for x in bar @ q[f]:
            hit = tree.ray_cast(Vector(x - face[f] * .004), Vector(face[f]), .05)
            if hit[0] is None or np.linalg.norm(rim - x, axis=1).min() < .020:
                break
        else:
            keep[f] = False
    print(f"  under the vest: {(~keep).sum()} of {len(tri)} faces left out", flush=True)
    return keep


HAIR = {"Doctor": (0, .012, .105), "Nurse": None, "Vendor": None}       # middle of the skull from the head bone; None: the middle of the bun


def soft_hair(name, body, co, tri, no):
    """Hair cards (two faces back to back) are lit as one volume: every corner looks away from the middle of the hair
    (the inner face the other way).
    With the normals of the flat cards each of them showed as a facet of its own. File axes in and out."""
    if name not in HAIR:
        return no
    turn = np.array(body.turn)
    p, head = co[tri] @ turn[:3, :3].T + turn[:3, 3], np.array(body.bone("Head"))
    c = p.mean(1)
    _, k, count = np.unique(np.round(c * 2e4).astype(np.int64), axis=0, return_inverse=True, return_counts=True)
    card = (count[k.ravel()] > 1) & (c[:, 2] > head[2] + (.03 if name == "Doctor" else -.02))
    if not card.any():
        return no
    mid = p[card].mean((0, 1)) if HAIR[name] is None else head + HAIR[name]
    n = p[card] - mid
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
    face = np.cross(p[card][:, 1] - p[card][:, 0], p[card][:, 2] - p[card][:, 0])
    n *= np.where((face * n.sum(1)).sum(1) < 0, -1, 1)[:, None, None]           # the twin that looks inwards keeps looking inwards
    no = no.copy()
    no[card] = n @ np.linalg.inv(turn[:3, :3]).T
    no[card] /= np.linalg.norm(no[card], axis=2, keepdims=True)
    print(f"  hair: {card.sum()} faces of cards shaded as one volume", flush=True)
    return no


def main():
    p = argparse.ArgumentParser()
    p.add_argument("name")
    p.add_argument("--out", required=True)
    p.add_argument("--body", default=None)
    p.add_argument("--from", dest="source", default=g.SURVIVORS)
    p.add_argument("--tris", default="13000,3000,1100,380")
    a = p.parse_args(sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body = g.Body(a.name, a.source)
    low = dict(np.load(os.path.join(g.WORK, a.name, "low.npz")))
    assert [str(b) for b in low["bones"]] == body.bones
    low["no"] = flat_straps(low)
    low["w"] = move_together(low)
    targets = [int(x) for x in a.tris.split(",")]
    own = os.path.join(g.WORK, a.name, "cloth.npz")
    new_body = None if a.body == "none" or not (a.body or os.path.exists(own)) else dict(np.load(a.body or own))
    arm = body.armature
    back = np.array(body.turn.inverted())       # Blender's axes -> file axes
    levels = [lod_of(low, targets[0], 0), lod_of(low, targets[1], 1)]
    levels += [far_lod(lod_of(levels[1], 0, k), targets[k]) for k in (2, 3)]      # the careful, slow reduction runs once
    mats = [bpy.data.materials.new(f"M_Survivor_{a.name}"), bpy.data.materials.new(f"M_Survivor_{a.name}_Gear")]
    out = []
    for k, o in enumerate(body.lods):
        me = o.data
        if new_body is not None and f"co{k}" in new_body:
            b_co, b_tri, b_uv, b_no, b_w = (new_body[f"{x}{k}"] for x in ("co", "tri", "uv", "no", "w"))
            b_co, b_no = b_co @ back[:3, :3].T + back[:3, 3], b_no @ back[:3, :3].T
        else:
            b_co, b_tri = g.coords(me), g.triangles(me)
            lt = np.empty(len(me.loop_triangles) * 3, np.int32)
            me.loop_triangles.foreach_get("loops", lt)
            u = np.empty(len(me.loops) * 2)
            me.uv_layers[0].data.foreach_get("uv", u)
            n = np.empty(len(me.loops) * 3)
            me.corner_normals.foreach_get("vector", n)
            b_uv, b_no = u.reshape(-1, 2)[lt].reshape(-1, 3, 2), n.reshape(-1, 3)[lt].reshape(-1, 3, 3)
            names = [x.name for x in o.vertex_groups]
            b_w = np.zeros((len(b_co), len(body.bones)))
            for v in me.vertices:
                for gr in v.groups:
                    if names[gr.group] in body.bones:
                        b_w[v.index, body.bones.index(names[gr.group])] = gr.weight
        b_no = soft_hair(a.name, body, b_co, b_tri, b_no)
        on = under_vest(low, body, b_co, b_tri) if k < 2 else np.ones(len(b_tri), bool)      # far off the vest itself is too coarse to trust
        used, idx = np.unique(b_tri[on], return_inverse=True)
        b_co, b_tri, b_uv, b_no, b_w = b_co[used], idx.reshape(-1, 3), b_uv[on], b_no[on], b_w[used]
        co, tri, uv, no, w = (levels[k][x] for x in ("co", "tri", "uv", "no", "w"))
        co = co @ back[:3, :3].T + back[:3, 3]
        no = no @ back[:3, :3].T
        w = limit(w, 2 if k == 3 else 4)
        name = o.name.split(".")[0]
        co = np.vstack([b_co, co])
        faces = np.vstack([b_tri, tri + len(b_co)])
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(co.tolist(), [], faces.tolist())
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.concatenate([b_uv, uv]).astype(np.float32).ravel())
        mesh.materials.append(mats[0])
        mesh.materials.append(mats[1])
        mesh.polygons.foreach_set("material_index", np.r_[np.zeros(len(b_tri), np.int32), np.ones(len(tri), np.int32)])
        mesh.shade_smooth()
        mesh.update()
        mesh.normals_split_custom_set(np.concatenate([b_no, no]).reshape(-1, 3).tolist())
        mesh.update()
        ob = bpy.data.objects.new(name + "_", mesh)
        bpy.context.collection.objects.link(ob)
        every = np.vstack([b_w, w])
        for b, bone in enumerate(body.bones):
            gr = ob.vertex_groups.new(name=bone)
            col = every[:, b]
            for v in np.flatnonzero(col > 1e-5):
                gr.add((int(v),), float(col[v]), "REPLACE")
        print(f"LOD{k}: body {len(b_tri)} + gear {len(tri)} = {len(faces)}", flush=True)
        out.append((ob, name))
    for o in list(body.lods):
        bpy.data.objects.remove(o)
    for ob, name in out:
        ob.name = ob.data.name = name
        ob.matrix_world = Matrix.Identity(4)
        ob.modifiers.new("Armature", "ARMATURE").object = arm
    arm.matrix_world = Matrix.Identity(4)
    bpy.context.view_layer.update()
    folder = os.path.join(a.out, f"Survivor_{a.name}")
    os.makedirs(folder, exist_ok=True)
    path = os.path.abspath(os.path.join(folder, f"MS_Survivor_{a.name}.fbx"))
    z.export_fbx(path, [arm] + [o for o, _ in out])
    print("PACK OK", path, round(os.path.getsize(path) / 1e6, 2), "MB")


if __name__ == "__main__":
    main()
