"""Dump LOD0 of the four zombie bodies (rest pose, UV, bone weights) for tools/zombie_outfits.py.

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\zombie_mesh_dump.py
Writes .tmp/art/outfits/src/<Body>.npz. X = the body's left, Y = back, Z = up, metres.
"""
import os

import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")
OUT = os.path.join(ROOT, ".tmp", "art", "outfits", "src")
os.makedirs(OUT, exist_ok=True)
for name in ("Male_Adult_01", "Male_Adult_05", "Female_Adult_01", "Female_Adult_05"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ART, name, f"MS_{name}.fbx"))
    bpy.context.view_layer.update()
    o = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("_LOD0"))
    arm = next(a for a in bpy.data.objects if a.type == "ARMATURE")
    me, m = o.data, o.matrix_world
    me.calc_loop_triangles()
    pos = np.array([m @ v.co for v in me.vertices], np.float32)
    tri = np.array([t.vertices for t in me.loop_triangles], np.int32)
    uv = np.array([[me.uv_layers[0].data[i].uv for i in t.loops] for t in me.loop_triangles], np.float32)
    bones = [g.name for g in o.vertex_groups]
    w = np.zeros((len(pos), len(bones)), np.float32)
    for v in me.vertices:
        for g in v.groups:
            w[v.index, g.group] = g.weight
    heads = np.array([arm.matrix_world @ arm.data.bones[b].head_local for b in bones], np.float32)
    np.savez_compressed(os.path.join(OUT, name + ".npz"), pos=pos, tri=tri, uv=uv, w=w, bones=np.array(bones), heads=heads)
    print("DUMP", name, len(pos), len(tri), uv.min(), uv.max())
