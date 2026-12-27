"""First-person arms: clean skeleton, one 2K material, palm sockets, re-import check, previews.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/arms_build.py -- [--out <folder>]

FBX space: metres, Y up, hands reach along +Z, origin and rest pose as in the source (origin near the shoulders).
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
import _atlas as atlas  # noqa: E402
import _lodlib as lib  # noqa: E402
from weapon_build import fit, load  # noqa: E402
from zombie_lod_build import activate, bake_transform, export_fbx, gather, named_weights, write_weights  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(ROOT, ".tmp", "asset-staging", "extracted", "sketchfab", "fp-arms")
NAME = "Arms_FP"
FINGERS = ("pink", "ring", "middle", "point")
CREDIT = ("This work is based on \"FP arms\" (https://sketchfab.com/3d-models/fp-arms-06ee1407117d4e5ab343becb4ee44bb6) "
          "by DJMaesen (https://sketchfab.com/bumstrum) licensed under CC-BY-4.0 "
          "(http://creativecommons.org/licenses/by/4.0/)")


def clean_skeleton(arm, body):
    """Drop IK handles and end bones, add one socket in each palm."""
    used = {n for w in named_weights(body) for n, v in w.items() if v > 0}
    bones = arm.data.bones
    keep = {b.name for b in bones if b.name in used or any(c.name in used for c in b.children_recursive)}
    gone = [b.name for b in bones if b.name not in keep]
    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for name in gone:
        eb.remove(eb[name])
    for b in eb:
        b.use_connect = False
    for side in ("L", "R"):
        hand = next(b for b in eb if b.name.startswith(f"hand.{side}"))
        knuckles = [b.head for b in eb if any(b.name.startswith(f"{f}1.{side}") for f in FINGERS)]
        socket = eb.new(f"Socket_Weapon_{side}")
        socket.head = hand.head.lerp(sum(knuckles, Vector()) / len(knuckles), .7)
        socket.tail = socket.head + (hand.tail - hand.head).normalized() * .04
        socket.roll = hand.roll
        socket.parent = hand
    bpy.ops.object.mode_set(mode="OBJECT")
    return gone


def pose_to_rest(objects):
    """The source is bound at another size and shown right only by its pose: make that pose the rest pose."""
    arm = next(o for o in objects if o.type == "ARMATURE")
    for ob in [o for o in objects if o.type == "MESH" and o.find_armature() == arm]:
        activate(ob)
        for mod in [m for m in ob.modifiers if m.type == "ARMATURE"]:
            bpy.ops.object.modifier_apply(modifier=mod.name)
        ob.modifiers.new("Armature", "ARMATURE").object = arm
    activate(arm)
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    return objects


def write_textures(folder):
    base = os.path.join(SOURCE, "textures", "material_")
    color, normal, packed = (fit(load(base + n + ".png"), 2048) for n in ("baseColor", "normal", "metallicRoughness"))
    n = normal * 2 - 1
    normal = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6) * .5 + .5
    flat = np.ones(color.shape[:2], np.float32)
    mos = np.dstack([flat * 0, flat, flat * 0, 1 - packed[..., 1]])  # the source sets metallicFactor 0 and has no AO
    files = []
    for suffix, pixels in (("BC", color), ("N", normal), ("MOS", mos)):
        files.append(f"T_{NAME}_{suffix}.png")
        atlas.write_png(os.path.join(folder, files[-1]), pixels)
    return files


def shade(mat, folder):
    mat.use_nodes = True
    tree = mat.node_tree
    shader = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    nodes = {}
    for suffix in ("BC", "N", "MOS"):
        nodes[suffix] = tree.nodes.new("ShaderNodeTexImage")
        nodes[suffix].image = bpy.data.images.load(os.path.join(folder, f"T_{NAME}_{suffix}.png"))
        nodes[suffix].image.colorspace_settings.name = "sRGB" if suffix == "BC" else "Non-Color"
    bump, flip = tree.nodes.new("ShaderNodeNormalMap"), tree.nodes.new("ShaderNodeInvert")
    tree.links.new(nodes["BC"].outputs[0], shader.inputs["Base Color"])
    tree.links.new(nodes["N"].outputs[0], bump.inputs["Color"])
    tree.links.new(bump.outputs[0], shader.inputs["Normal"])
    tree.links.new(nodes["MOS"].outputs[1], flip.inputs["Color"])
    tree.links.new(flip.outputs[0], shader.inputs["Roughness"])


def curl(arm, degrees):
    """Bend every finger joint towards the palm, whichever way the bone axes point."""
    bpy.context.view_layer.update()
    for side in ("L", "R"):
        bones = arm.data.bones
        first = [next(b for b in bones if b.name.startswith(f"{f}1.{side}")) for f in FINGERS]
        across = (first[0].head_local - first[3].head_local).normalized()  # little finger -> index
        thumb = next(b for b in bones if b.name.startswith(f"thumb3.{side}"))
        along = (first[2].tail_local - first[2].head_local).normalized()
        palm = across.cross(along)
        if palm.dot(thumb.tail_local - first[3].head_local) < 0:
            palm = -palm
        axis = along.cross(palm).normalized()
        for b in bones:
            if side in b.name and any(b.name.startswith(f) for f in FINGERS):
                pb = arm.pose.bones[b.name]
                pb.rotation_mode = "QUATERNION"
                local = b.matrix_local.to_3x3().inverted() @ axis
                pb.rotation_quaternion = Matrix.Rotation(math.radians(degrees), 3, local).to_quaternion()
    bpy.context.view_layer.update()


def preview(arm, body, folder, out):
    shade(body.data.materials[0], folder)
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.30, .32, .35, 1)
    scene.world = world
    for angle, power in ((40, 10, 30), 4), ((60, 0, -120), 1.5):
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy, sun.rotation_euler = power, [math.radians(a) for a in angle]
        scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type, cam.data.ortho_scale = "ORTHO", .75
    scene.render.engine, scene.view_settings.view_transform = "BLENDER_EEVEE_NEXT", "Standard"
    scene.render.resolution_x = scene.render.resolution_y = 900
    lo, hi = (Vector(v) for v in lib.bounds([body.matrix_world @ v.co for v in body.data.vertices]))
    mid = (lo + hi) / 2
    os.makedirs(out, exist_ok=True)
    for view in ("top", "curl"):
        if view == "curl":
            curl(arm, 40)
        cam.location, cam.rotation_euler = mid + Vector((0, 0, 5)), (0, 0, math.pi)
        scene.render.filepath = os.path.join(out, f"{NAME}_{view}.png")
        bpy.ops.render.render(write_still=True)


def main():
    p = argparse.ArgumentParser(prog="arms_build")
    p.add_argument("--out", default=os.path.join(ROOT, ".tmp", "asset-work", "blender", "stage", "arms"))
    args = p.parse_args(lib.script_args())
    out = os.path.abspath(args.out)
    folder = os.path.join(out, NAME)
    os.makedirs(folder, exist_ok=True)
    lib.reset_scene()
    arm, body = gather(pose_to_rest(lib.import_model(os.path.join(SOURCE, "scene.gltf"))))
    source = {"triangles": lib.triangle_count(body.data), "bones": len(arm.data.bones)}
    bake_transform(arm, body, Matrix.Identity(4))
    gone = clean_skeleton(arm, body)
    names = [b.name for b in arm.data.bones]
    write_weights(body, named_weights(body), names, 4)
    for ob in list(bpy.data.objects):
        if ob not in (arm, body):
            bpy.data.objects.remove(ob)
    arm.name = arm.data.name = NAME
    body.name = body.data.name = f"MS_{NAME}_LOD0"
    material = bpy.data.materials.new(f"M_{NAME}")
    body.data.materials.clear()
    body.data.materials.append(material)
    turn = Matrix.Rotation(math.radians(-90), 4, "X")
    arm.data.transform(turn)
    body.data.transform(turn)
    body.parent = None
    body.matrix_world = Matrix.Identity(4)
    body.modifiers.clear()
    body.modifiers.new("Armature", "ARMATURE").object = arm
    arm.data.update_tag()
    bpy.context.view_layer.update()
    lo, hi = lib.bounds([v.co for v in body.data.vertices])
    rest = {b.name: Vector((b.head_local.x, -b.head_local.z, b.head_local.y)) for b in arm.data.bones}
    tris = lib.triangle_count(body.data)
    fbx = os.path.join(folder, f"MS_{NAME}.fbx")
    export_fbx(fbx, [arm, body])
    files = write_textures(folder)

    lib.reset_scene()
    lib.import_model(fbx)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.type == "MESH")
    bad = []
    if lib.triangle_count(body.data) != tris:
        bad.append(f"{lib.triangle_count(body.data)} triangles, wrote {tris}")
    if set(rest) != {b.name for b in arm.data.bones}:
        bad.append("bone names changed")
    else:
        drift = max((arm.matrix_world @ b.head_local - rest[b.name]).length for b in arm.data.bones)
        if drift > 1e-4:
            bad.append(f"bones moved by {drift}")
    weights = lib.weights_of(body.data)
    if max(len(g) for g in weights) > 4 or min(len(g) for g in weights) == 0:
        bad.append("influences")
    uv = np.array([tuple(u.uv) for u in body.data.uv_layers[0].data])
    if len(body.data.materials) != 1 or len(body.data.uv_layers) != 1 or uv.min() < -1e-4 or uv.max() > 1.0001:
        bad.append(f"materials or UV ({uv.min():.3f}..{uv.max():.3f})")
    moved = max((body.matrix_world @ v.co - q).length for v, q in zip(body.data.vertices, lib.posed_coords(body)))
    if not .3 < float(hi[2] - lo[2]) < 1.0:
        bad.append(f"arms are {float(hi[2] - lo[2]):.2f} m long")
    if moved > 1e-4:
        bad.append(f"skinning moves the resting mesh by {moved}")
    report = {"schema": 1, "name": NAME, "fbx": f"MS_{NAME}.fbx", "credit": CREDIT, "source": source, "triangles": [tris],
              "material": f"M_{NAME}", "maxInfluences": max(len(g) for g in weights), "bones": sorted(rest),
              "bonesRemoved": gone, "boundsUnity": [[round(float(x), 4) for x in lo], [round(float(x), 4) for x in hi]],
              "textures": {"size": 2048, "maps": files, "mosChannels": "R metallic 0, G AO 1 (not in source), A smoothness",
                           "normal": "OpenGL (+Y)"},
              "clips": [], "verify": {"ok": not bad, "failures": bad}, "unityImportChecked": False}
    lib.save_report(os.path.join(folder, f"MS_{NAME}.json"), report)
    preview(arm, body, folder, os.path.join(os.path.dirname(out), "previews"))
    print("VERIFY", "OK" if not bad else "FAILED", NAME, tris, "bones", len(rest), "size", report["boundsUnity"], bad)
    if bad:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
