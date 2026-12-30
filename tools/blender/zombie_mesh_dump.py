"""Dump LOD0 of zombie bodies (rest pose, UV, normals, bone weights, how open each point is to the sky) for the texture tools.

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\zombie_mesh_dump.py [-- body ... [--from folder]]
Writes .tmp/art/outfits/src/<Body>.npz. X = the body's left, Y = back, Z = up, metres. Without a name: the four ordinary bodies.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")
CLEAN = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "zombies")      # the ordinary bodies as they were before zombie_shape.py
OUT = os.path.join(ROOT, ".tmp", "art", "outfits", "src")
RAYS, REACH = 72, .28


def openness(pos, nor, tri):
    """Share of the half sphere over each vertex that sees no other part of the body within REACH metres; both sides of a face count."""
    tree = BVHTree.FromPolygons([tuple(p) for p in pos], [tuple(int(i) for i in t) for t in tri])
    way = []
    for i in range(RAYS):                              # cosine weighted, Fibonacci spiral
        r, a = math.sqrt((i + .5) / RAYS), i * 2.399963
        way.append((r * math.cos(a), r * math.sin(a), math.sqrt(max(0, 1 - r * r))))
    out = np.empty(len(pos), np.float32)
    for i, (p, n) in enumerate(zip(pos, nor)):
        n = Vector(n.tolist())
        q = n.to_track_quat("Z", "Y").to_matrix()
        at, free = Vector(p.tolist()) + n * .0015, 0.0
        for w in way:
            hit = tree.ray_cast(at, q @ Vector(w), REACH)
            free += 1 if hit[0] is None else min(1, hit[3] / REACH) ** 1.0 * .85
        out[i] = free / RAYS
    return out


def main():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    source = CLEAN
    if "--from" in a:
        i = a.index("--from")
        source, a = a[i + 1], a[:i] + a[i + 2:]
    os.makedirs(OUT, exist_ok=True)
    for name in a or ("Male_Adult_01", "Male_Adult_05", "Female_Adult_01", "Female_Adult_05"):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        path = os.path.join(source, name, f"MS_{name}.fbx")
        bpy.ops.import_scene.fbx(filepath=path if os.path.exists(path) else os.path.join(ART, name, f"MS_{name}.fbx"))
        bpy.context.view_layer.update()
        o = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("_LOD0"))
        arm = next(x for x in bpy.data.objects if x.type == "ARMATURE")
        me, m = o.data, o.matrix_world
        me.calc_loop_triangles()
        pos = np.array([m @ v.co for v in me.vertices], np.float32)
        tri = np.array([t.vertices for t in me.loop_triangles], np.int32)
        uv = np.array([[me.uv_layers[0].data[i].uv for i in t.loops] for t in me.loop_triangles], np.float32)
        turn = m.to_3x3().inverted().transposed()
        corner = np.array([[(turn @ me.corner_normals[i].vector).normalized() for i in t.loops] for t in me.loop_triangles], np.float32)
        nor = np.zeros_like(pos)
        np.add.at(nor, tri.reshape(-1), corner.reshape(-1, 3))
        nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-6)
        bones = [g.name for g in o.vertex_groups]
        w = np.zeros((len(pos), len(bones)), np.float32)
        for v in me.vertices:
            for g in v.groups:
                w[v.index, g.group] = g.weight
        heads = np.array([arm.matrix_world @ arm.data.bones[b].head_local for b in bones], np.float32)
        np.savez_compressed(os.path.join(OUT, name + ".npz"), pos=pos, tri=tri, uv=uv, w=w, bones=np.array(bones), heads=heads,
                            nor=nor, open=openness(pos, nor, tri))
        print("DUMP", name, len(pos), len(tri), uv.min(), uv.max(), flush=True)


main()
