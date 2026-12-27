"""Lists and renders the raw environment sources (diagnostic only; output in .tmp/env-work/inspect).

    tools\\blender.cmd -b --factory-startup --python tools\\blender\\env_inspect.py -- <file> [<file> ...]
"""
import os, sys, math
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, ".tmp", "env-work", "inspect")

for path in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
    name = os.path.basename(os.path.dirname(path))
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    lines = []
    bpy.context.view_layer.update()
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        if not pts:
            continue
        a = Vector([min(p[i] for p in pts) for i in range(3)])
        b = Vector([max(p[i] for p in pts) for i in range(3)])
        lo = Vector(map(min, lo, a)); hi = Vector(map(max, hi, b))
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        mats = ",".join(m.name if m else "-" for m in o.data.materials)
        lines.append(f"{o.name:42.42} {tris:6d} min({a.x:7.2f},{a.y:7.2f},{a.z:7.2f}) size({(b-a).x:6.2f},{(b-a).y:6.2f},{(b-a).z:6.2f}) uv{len(o.data.uv_layers)} {mats}")
    with open(os.path.join(OUT, name + ".txt"), "w", encoding="utf-8") as f:
        f.write(f"bounds {tuple(round(x,2) for x in lo)} .. {tuple(round(x,2) for x in hi)}\n" + "\n".join(lines))
    print("INSPECT", name, len(lines))
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    sh = scene.display.shading
    sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 1500, 900
    c = (lo + hi) / 2; r = (hi - lo).length / 2
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = r * 1.9; cam.data.clip_end = 1e5
    scene.camera = cam
    for tag, d in (("a", Vector((0.6, -1, 0.55))), ("b", Vector((-0.6, 1, 0.55)))):
        d.normalize()
        cam.location = c + d * r * 4
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(OUT, f"{name}_{tag}.png")
        bpy.ops.render.render(write_still=True)
