"""Shared by the scripts that build props outside the environment kit (rogue_props.py, boss_ring.py)."""
import ast, math, os
import bpy
import env_lib as L


def read_swatches():
    tree = ast.parse(open(os.path.join(os.path.dirname(__file__), "env_textures.py"), encoding="utf-8").read())
    for node in tree.body:
        if isinstance(node, ast.Assign) and getattr(node.targets[0], "id", "") == "SWATCHES":
            L.SWATCH_NAMES[:] = [t[0] for t in ast.literal_eval(node.value)]


def finish(ob):
    m = ob.modifiers.new("n", "WEIGHTED_NORMAL"); m.keep_sharp = True; m.weight = 60
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="n")


def export(path, *objects):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="OFF", use_mesh_modifiers=False, use_tspace=False, bake_anim=False, path_mode="STRIP", embed_textures=False)


def rect_uv(atlas, name, inset=2):
    x, y, w, h = atlas["rects"][name]
    s = atlas["size"]
    u0, u1, v0, v1 = (x + inset) / s, (x + w - inset) / s, 1 - (y + h - inset) / s, 1 - (y + inset) / s
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def look(camera, target):
    camera.rotation_euler = (L.Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()


def area_light(location, target, energy, size):
    bpy.ops.object.light_add(type="AREA", location=location)
    o = bpy.context.object; o.data.energy = energy; o.data.size = size
    look(o, target)
