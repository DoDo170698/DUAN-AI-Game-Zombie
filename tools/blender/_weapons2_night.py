"""Before and after in the light of a dark alley: weak blue sky, one warm lamp ahead and to the left. Same light for both."""
import bpy, os, sys, shutil, math
from mathutils import Vector
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import weapons2_build as B
for item in ("Machete", "Smg"):
    for tag, src in (("before", os.path.join(B.WORK, "before")), ("after", os.path.join(B.WORK, "Weapon_" + item))):
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(B.WORK, "Weapon_" + item, f"MS_Weapon_{item}.fbx"))
        for o in bpy.data.objects:
            if o.type == "MESH":
                o.data.materials[0].name = "M_Weapon_" + item
        real = bpy.ops.render.render; keep = {}
        B.WORK_ = B.WORK; out = os.path.join(B.WORK, "night_" + tag); os.makedirs(out, exist_ok=True)
        sun = bpy.data.lights.new
        w, B.WORK = B.WORK, out
        # picture() makes its own lights and world; dim them just before each render.
        def dim(scene, *a):
            for l in bpy.data.lights: l.energy = 3.2 if l.size > .4 else 0; l.color = (1, .62, .28) if l.size > .4 else l.color
            scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.018, .024, .045, 1)
        bpy.app.handlers.render_pre.clear(); bpy.app.handlers.render_init.clear(); bpy.app.handlers.render_init.append(dim)
        B.picture(item, src); B.WORK = w
print("CHECK NIGHT")
