"""Shows leftover lettering on a built gun: every LOD0 part from four sides with the fine detail of BC, N and MOS amplified.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/weapon_marks.py -- <folder of Weapon_X> <out folder>

Red = normal map, green = base colour, blue = smoothness. <Name>_<view>_uv.npy holds the UV under each pixel, so a mark
seen in the image gives the box to put in weapon_build.py.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _atlas as atlas  # noqa: E402
import _lodlib as lib  # noqa: E402
from survivor_prep import smooth  # noqa: E402

folder, out = [os.path.abspath(a) for a in lib.script_args()[:2]]
name = os.path.basename(folder)
os.makedirs(out, exist_ok=True)
lib.reset_scene()
bpy.ops.import_scene.fbx(filepath=os.path.join(folder, f"MS_{name}.fbx"))
bpy.context.view_layer.update()


def load(kind):
    image = bpy.data.images.load(os.path.join(folder, f"T_{name}_{kind}.png"))
    image.colorspace_settings.name = "Non-Color"
    return atlas.read_image(image).astype(np.float32)


def detail(a, gain):
    a = a[..., None]
    return np.clip(.5 + gain * (a - smooth(a, 14))[..., 0], 0, 1)


bc, n, mos = load("BC"), load("N"), load("MOS")
sheet = np.ones(bc.shape[:2] + (4,), np.float32)
sheet[..., 0] = detail(n[..., 0] + n[..., 1], 3)
sheet[..., 1] = detail(bc[..., :3].mean(axis=2), 4)
sheet[..., 2] = detail(mos[..., 3] if mos[..., 3].std() > 1e-4 else mos[..., 2], 3)
size = sheet.shape[0]
picture = bpy.data.images.new("marks", size, size, float_buffer=True)
picture.colorspace_settings.name = "Non-Color"
picture.pixels.foreach_set(sheet.ravel())


def material(uv):
    m = bpy.data.materials.new("m")
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    end, glow = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeEmission")
    t.links.new(glow.outputs[0], end.inputs[0])
    if uv:
        src = t.nodes.new("ShaderNodeUVMap").outputs[0]
    else:
        tex = t.nodes.new("ShaderNodeTexImage")
        tex.image = picture
        src = tex.outputs[0]
    t.links.new(src, glow.inputs[0])
    return m


meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes:
    o.hide_render = not o.name.endswith("LOD0")
meshes = sorted((o for o in meshes if not o.hide_render), key=lambda o: o.name != "Body_LOD0")
home = {o: o.matrix_world.copy() for o in meshes}
for o in meshes:
    o.parent = None
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.view_settings.view_transform = "Raw"
scene.render.film_transparent = True
scene.render.filter_size = .5
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type, cam.data.clip_end = "ORTHO", 100
cam.location, cam.rotation_euler = (10, 0, 0), (math.pi / 2, 0, math.pi / 2)
looks = {"marks": material(False), "uv": material(True)}
for view, turn in {"left": Matrix(), "right": Matrix.Rotation(math.pi, 4, "Z"), "top": Matrix.Rotation(math.pi / 2, 4, "Y"),
                   "bottom": Matrix.Rotation(-math.pi / 2, 4, "Y")}.items():
    y, z, row, right = 0.0, 0.0, 0.0, 0.0
    for i, o in enumerate(meshes):  # body on the first row, the other parts side by side under it
        m = turn @ home[o]
        lo, hi = (Vector(v) for v in lib.bounds([m @ v.co for v in o.data.vertices]))
        if i and y + hi.y - lo.y > right:
            y, z, row = 0.0, z - row, 0.0
        o.matrix_world = Matrix.Translation(Vector((0, y - lo.y, z - hi.z))) @ m
        y, row, right = y + (hi.y - lo.y) * 1.03, max(row, (hi.z - lo.z) * 1.06), max(right, hi.y - lo.y)
        if not i:
            y, z, row = 0.0, z - row, 0.0
    tall = -(z - row)
    scene.render.resolution_x, scene.render.resolution_y = 3200, int(3200 * tall / right)
    cam.data.ortho_scale = max(right, tall)
    cam.location = (10, right / 2, -tall / 2)
    for kind, look in looks.items():
        for o in meshes:
            o.data.materials.clear()
            o.data.materials.append(look)
        path = os.path.join(out, f"{name}_{view}_{kind}")
        scene.render.image_settings.file_format = "PNG" if kind == "marks" else "OPEN_EXR"
        scene.render.image_settings.color_depth = "8" if kind == "marks" else "32"
        scene.render.filepath = path + (".png" if kind == "marks" else ".exr")
        bpy.ops.render.render(write_still=True)
        if kind == "uv":
            image = bpy.data.images.load(scene.render.filepath)
            image.colorspace_settings.name = "Non-Color"
            np.save(path + ".npy", atlas.read_image(image)[::-1, :, :2].astype(np.float32))
            bpy.data.images.remove(image)
            os.remove(scene.render.filepath)
print("MARKS", name)
