"""Night-light contact sheet of the zombie outfits, on the real LOD0 meshes.

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\zombie_outfit_sheet.py -- \
      --out NAME.png [--bodies a,b] [--maps _BC,_BC_B,_BC_C | --flat] [--turn 0,180] [--light night|plain]
Render one or two bodies at a time; tools/zombie_outfits.py --join puts <Body>.png pictures from look/ together.
A map is looked for in .tmp/art/outfits first, then next to the body in Assets. Columns = maps x turns, rows = bodies.
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")
OUT = os.path.join(ROOT, ".tmp", "art", "outfits")
p = argparse.ArgumentParser()
p.add_argument("--out", default="sheet.png")
p.add_argument("--bodies", default="Male_Adult_01,Male_Adult_05,Female_Adult_01,Female_Adult_05")
p.add_argument("--maps", default="_BC,_BC_B,_BC_C")
p.add_argument("--turn", default="-20")
p.add_argument("--light", default="night")
p.add_argument("--px", type=int, default=900)
a = p.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
bodies, maps, turns = a.bodies.split(","), a.maps.split(","), [float(t) for t in a.turn.split(",")]


def find(body, suffix):
    for folder in (OUT, os.path.join(OUT, "look"), os.path.join(ART, body)):
        path = os.path.join(folder, f"T_{body}{suffix}.png")
        if os.path.exists(path):
            return path
    return None


def material(body, m):
    variant = m[len("_BC"):] if m.startswith("_BC") else ""
    mat = bpy.data.materials.new(body + m)
    mat.use_nodes = True
    nt = mat.node_tree
    b = nt.nodes["Principled BSDF"]
    def tex(path, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(path)
        n.image.scale(1024, 1024)                       # enough here, and it saves gigabytes
        if data:
            n.image.colorspace_settings.name = "Non-Color"
            n.image.alpha_mode = "CHANNEL_PACKED"
        return n
    bc = tex(find(body, m), False)
    bc.image.alpha_mode = "CHANNEL_PACKED"
    nt.links.new(bc.outputs[0], b.inputs["Base Color"])
    if a.light == "plain":
        b.inputs["Roughness"].default_value = 1
    clip = nt.nodes.new("ShaderNodeMath")
    clip.operation, clip.inputs[1].default_value = "GREATER_THAN", .4
    nt.links.new(bc.outputs[1], clip.inputs[0])
    nt.links.new(clip.outputs[0], b.inputs["Alpha"])
    n = tex(find(body, "_N" + variant) or find(body, "_N"), True)
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(n.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    s = tex(find(body, "_MOS" + variant) or find(body, "_MOS"), True)
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation, inv.inputs[0].default_value = "SUBTRACT", 1
    nt.links.new(s.outputs[1], inv.inputs[1])
    nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    b.inputs["Specular IOR Level"].default_value = .4
    return mat


bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
dx, dz = 1.05, 2.0
cols = len(maps) * len(turns)
for r, body in enumerate(bodies):
    for c in range(cols):
        m, t = maps[c // len(turns)], turns[c % len(turns)]
        old = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(ART, body, f"MS_{body}.fbx"))
        new = [o for o in bpy.data.objects if o not in old]
        arm = next(o for o in new if o.type == "ARMATURE")
        for o in new:
            if o.type == "MESH":
                o.hide_render = "_LOD0" not in o.name
                o.data.materials.clear()
                o.data.materials.append(material(body, m)) if "_LOD0" in o.name else None
        bpy.context.view_layer.update()
        for side, k in (("L", 1), ("R", -1)):          # arms down, a little apart
            for n, ch, d in ((f"{side} UpperArm", f"{side} Forearm", Vector((.42 * k, 0, -1))),
                             (f"{side} Forearm", f"{side} Hand", Vector((.25 * k, -.25, -1)))):
                b = arm.pose.bones["Bip01 " + n]
                h, q = arm.matrix_world @ b.head, arm.matrix_world @ arm.pose.bones["Bip01 " + ch].head
                rot = (q - h).rotation_difference(d).to_matrix().to_4x4()
                b.matrix = arm.matrix_world.inverted() @ Matrix.Translation(h) @ rot @ Matrix.Translation(-h) @ arm.matrix_world @ b.matrix
                bpy.context.view_layer.update()
        arm.matrix_world = (Matrix.Translation(((c - (cols - 1) / 2) * dx, 0, -r * dz)) @ Matrix.Rotation(math.radians(t), 4, "Z") @ arm.matrix_world)

cam = bpy.data.objects.new("C", bpy.data.cameras.new("C"))
sc.collection.objects.link(cam)
sc.camera = cam
w, h = cols * dx, len(bodies) * dz
cam.data.type, cam.data.ortho_scale, cam.data.sensor_fit = "ORTHO", h, "VERTICAL"
cam.location, cam.rotation_euler = (0, -20, .93 - (len(bodies) - 1) * dz / 2), (math.pi / 2, 0, 0)


def sun(rot, energy, col, angle=.1):
    l = bpy.data.lights.new("S", "SUN")
    l.energy, l.color, l.angle = energy, col, angle
    o = bpy.data.objects.new("S", l)
    o.rotation_euler = [math.radians(v) for v in rot]
    sc.collection.objects.link(o)


sc.world = bpy.data.worlds.new("W")
sc.world.use_nodes = True
bg = sc.world.node_tree.nodes["Background"]
if a.light == "plain":
    bg.inputs[0].default_value, bg.inputs[1].default_value = (1, 1, 1, 1), 1
else:                                                   # torch from the player, blue sky, a warm street lamp behind
    bg.inputs[0].default_value, bg.inputs[1].default_value = (.10, .15, .27, 1), .60
    sun((72, 0, 14), 3.0, (1, .95, .86), .05)
    sun((-55, 0, -40), 2.2, (1, .72, .42))
if a.light != "plain":                                  # the sky lights them, but behind them it is dark
    nt = sc.world.node_tree
    lp, dark, pick = (nt.nodes.new(k) for k in ("ShaderNodeLightPath", "ShaderNodeBackground", "ShaderNodeMixShader"))
    dark.inputs[0].default_value = (.010, .013, .022, 1)
    nt.links.new(lp.outputs["Is Camera Ray"], pick.inputs[0])
    nt.links.new(bg.outputs[0], pick.inputs[1])
    nt.links.new(dark.outputs[0], pick.inputs[2])
    nt.links.new(pick.outputs[0], nt.nodes["World Output"].inputs[0])
sc.render.engine = "CYCLES"
sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.max_bounces = 40, True, 3
sc.view_settings.view_transform = "Standard" if a.light == "plain" else "AgX"
sc.render.resolution_y, sc.render.resolution_x = a.px * len(bodies), int(a.px * len(bodies) * w / h)
sc.render.filepath = os.path.join(OUT, a.out)
sc.render.image_settings.file_format = "PNG"
bpy.ops.render.render(write_still=True)
