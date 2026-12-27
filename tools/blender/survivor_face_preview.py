"""Close-ups of a survivor's head: front, three-quarter, side, back at LOD0, then front and side at LOD1-3 and the test pose.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/survivor_face_preview.py -- <folder of Survivor_X> <out folder>
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _lodlib as lib  # noqa: E402

folder, out = [os.path.abspath(a) for a in lib.script_args()[:2]]
name = os.path.basename(folder)
report = lib.load_report(os.path.join(folder, f"MS_{name}.json"))
lib.reset_scene()
bpy.ops.import_scene.fbx(filepath=os.path.join(folder, f"MS_{name}.fbx"))
bpy.context.view_layer.update()
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
lods = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)

mat = bpy.data.materials.new("look")
mat.use_nodes = True
mat.use_backface_culling = True
nodes, link = mat.node_tree.nodes, mat.node_tree.links.new
bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")


def tex(kind, data):
    n = nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(os.path.join(folder, f"T_{name}_{kind}.png"))
    n.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
    n.image.alpha_mode = "CHANNEL_PACKED"
    return n


bc, normal, mos = tex("BC", False), tex("N", True), tex("MOS", True)
link(bc.outputs[0], bsdf.inputs["Base Color"])
if report["atlas"]["alpha"]["regions"]:
    cut = nodes.new("ShaderNodeMath")
    cut.operation = "GREATER_THAN"
    cut.inputs[1].default_value = .4
    link(bc.outputs[1], cut.inputs[0])
    link(cut.outputs[0], bsdf.inputs["Alpha"])
bump = nodes.new("ShaderNodeNormalMap")
link(normal.outputs[0], bump.inputs[1])
link(bump.outputs[0], bsdf.inputs["Normal"])
flip = nodes.new("ShaderNodeMath")
flip.operation = "SUBTRACT"
flip.inputs[0].default_value = 1
link(mos.outputs[1], flip.inputs[1])
link(flip.outputs[0], bsdf.inputs["Roughness"])
for o in lods:
    o.data.materials.clear()
    o.data.materials.append(mat)

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (.30, .32, .35, 1)
scene.world = world
rig = bpy.data.objects.new("rig", None)
scene.collection.objects.link(rig)
for angle, power in (((58, 0, -35), 2.6), ((65, 0, 70), 1.0)):
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.rotation_euler, sun.parent = power, [math.radians(a) for a in angle], rig
    scene.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
scene.camera, cam.data.type, cam.data.ortho_scale = cam, "ORTHO", .46
scene.render.resolution_x = scene.render.resolution_y = 480
os.makedirs(out, exist_ok=True)
head = arm.matrix_world @ arm.data.bones[report["head"]["boneName"]].head_local


def shot(file, lod, turn, low=0):
    for i, o in enumerate(lods):
        o.hide_render = i != lod
    centre = arm.matrix_world @ arm.pose.bones[report["head"]["boneName"]].head + Vector((0, 0, .07))
    look = Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(90 + low), 4, "X")
    cam.matrix_world = Matrix.Translation(centre) @ look @ Matrix.Translation((0, 0, 3))
    scene.render.filepath = os.path.join(out, file)
    bpy.ops.render.render(write_still=True)


n = 0
for lod, turn, low in ((0, 0, 0), (0, 40, 0), (0, 90, 0), (0, 160, 0), (1, 30, 0), (2, 30, 0), (3, 30, 0), (0, -35, 25)):
    shot(f"{name}_f{n}.png", lod, turn, low)
    n += 1
lib.apply_test_pose(arm, report["skeleton"]["humanoidRoles"])
for lod, turn in ((0, 20), (0, 90), (1, 20), (2, 20)):
    shot(f"{name}_f{n}.png", lod, turn)
    n += 1
print("FACE", name)
