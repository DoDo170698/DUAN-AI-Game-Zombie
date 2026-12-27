"""Render contact sheets of an exported zombie FBX (the file itself, re-imported).

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 \
      --python tools\\blender\\zombie_lod_preview.py -- --report DIR\\MS_X.json --out PREVIEW_DIR

Writes <name>_lods.png (front and three-quarter, textured), <name>_pose.png (test pose, wireframe) and
<name>_atlas.png (base colour beside the region mask). Textures are the exported atlas maps next to the FBX.
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _atlas as atlas  # noqa: E402
import _clips as clips  # noqa: E402
import _lodlib as lib  # noqa: E402

STEP_X, STEP_Z = 1.5, 2.25


def textured(mat, report, folder):
    """The exported atlas on the exported material; nothing from the source model."""
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.75
    bsdf.inputs["Specular IOR Level"].default_value = 0.25
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    info = report["atlas"]
    for item in info["maps"]:
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(os.path.join(folder, item["file"]), check_existing=True)
        if item["file"].endswith("_BC.png"):
            nt.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
            if info["alpha"]["regions"]:
                clip = nt.nodes.new("ShaderNodeMath")  # the game uses alpha clip, not blending
                clip.operation = "GREATER_THAN"
                clip.inputs[1].default_value = info["alpha"]["suggestedCutoff"]
                nt.links.new(node.outputs["Alpha"], clip.inputs[0])
                nt.links.new(clip.outputs[0], bsdf.inputs["Alpha"])
        elif item["file"].endswith("_MOS.png"):
            node.image.colorspace_settings.name = "Non-Color"
            node.image.alpha_mode = "CHANNEL_PACKED"
            split = nt.nodes.new("ShaderNodeSeparateColor")
            rough = nt.nodes.new("ShaderNodeMath")
            rough.operation = "SUBTRACT"
            rough.inputs[0].default_value = 1.0
            nt.links.new(node.outputs["Color"], split.inputs[0])
            nt.links.new(node.outputs["Alpha"], rough.inputs[1])
            nt.links.new(rough.outputs[0], bsdf.inputs["Roughness"])
            nt.links.new(split.outputs["Red"], bsdf.inputs["Metallic"])
        elif item["file"].endswith("_N.png"):
            node.image.colorspace_settings.name = "Non-Color"
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(node.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])


def atlas_sheet(report, folder, mesh, path):
    """Base colour (cutout over grey) next to the region mask, both with the LOD0 UV borders drawn."""
    import numpy as np
    info = report["atlas"]
    n = info["size"]
    names = [next((m["file"] for m in info["maps"] if m["file"].endswith("_BC.png")), None), info["mask"]["file"]]
    uv = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get("uv", uv)
    uv = np.round(uv.reshape(-1, 2), 6)
    count = {}
    for p in mesh.polygons:
        ids = [tuple(uv[i]) for i in p.loop_indices]
        for a, b in zip(ids, ids[1:] + ids[:1]):
            key = (min(a, b), max(a, b))
            count[key] = count.get(key, 0) + 1
    line = np.zeros((n, n), bool)
    for (a, b), c in count.items():
        if c == 1:
            t = np.linspace(0, 1, int(n * max(abs(a[0] - b[0]), abs(a[1] - b[1]))) + 2)
            x, y = ((a[0] + (b[0] - a[0]) * t) * n).astype(int), ((a[1] + (b[1] - a[1]) * t) * n).astype(int)
            line[np.clip(y, 0, n - 1), np.clip(x, 0, n - 1)] = True
    line = atlas.dilate(line, 1)
    panels = []
    for name in names:
        if not name:
            continue
        a = atlas.read_image(bpy.data.images.load(os.path.join(folder, name)))
        rgb = a[..., :3] * a[..., 3:] + 0.35 * (1 - a[..., 3:])
        rgb[line] = (1, 1, 1)
        k = n // 800 if n >= 1600 else 1
        m = n // k * k
        panels.append(rgb[:m, :m].reshape(m // k, k, m // k, k, 3).mean(axis=(1, 3)))
    atlas.write_png(path, np.concatenate(panels, axis=1))
    print("PREVIEW", path)


def flat(name, color, emit=False):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = 0.9
    if emit:
        bsdf.inputs["Base Color"].default_value = (0, 0, 0, 1)
        bsdf.inputs["Emission Color"].default_value = (*color, 1)
        bsdf.inputs["Emission Strength"].default_value = 1
    return mat


def figure(ob, turn_degrees, x, z, wire=None, clay=None):
    """Frozen copy of the evaluated (posed) mesh, placed on the sheet."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(depsgraph), preserve_all_data_layers=True,
                                         depsgraph=depsgraph)
    if len(me.polygons) != len(ob.data.polygons):
        raise SystemExit(f"Preview mesh of {ob.name} is incomplete")
    copy = bpy.data.objects.new("fig", me)
    bpy.context.collection.objects.link(copy)
    copy.matrix_world = Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(turn_degrees), 4, "Z") @ ob.matrix_world
    if clay:
        for i in range(len(me.materials)):
            me.materials[i] = clay
    if wire:
        me.materials.append(wire)
        mod = copy.modifiers.new("wire", "WIREFRAME")
        mod.thickness = 0.0025
        mod.use_replace = False
        mod.material_offset = len(me.materials) - 1
        mod.use_even_offset = False
    return copy


def label(text, x, z, size, mat, align="CENTER"):
    cu = bpy.data.curves.new("label", "FONT")
    cu.body, cu.size, cu.align_x = text, size, align
    ob = bpy.data.objects.new("label", cu)
    ob.data.materials.append(mat)
    ob.matrix_world = Matrix.Translation((x, -0.9, z)) @ Matrix.Rotation(math.radians(90), 4, "X")
    bpy.context.collection.objects.link(ob)
    return ob


def stage(columns, rows, width):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.cycles.transparent_max_bounces = 24
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.17, 0.19, 1)
    for energy, angle, rot in ((3.2, 10, (55, 0, 30)), (1.0, 30, (65, 0, -50)), (1.6, 10, (-60, 0, 160))):
        sun = bpy.data.lights.new("sun", "SUN")
        sun.energy, sun.angle = energy, math.radians(angle)
        ob = bpy.data.objects.new("sun", sun)
        ob.rotation_euler = [math.radians(a) for a in rot]
        bpy.context.collection.objects.link(ob)
    w, h = columns * STEP_X, rows * STEP_Z + 0.2
    cam = bpy.data.cameras.new("cam")
    cam.type, cam.ortho_scale = "ORTHO", max(w, h)
    ob = bpy.data.objects.new("cam", cam)
    ob.location = ((columns - 1) * STEP_X / 2, -10, h / 2 - 0.12)
    ob.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.collection.objects.link(ob)
    scene.camera = ob
    scene.render.resolution_x = width
    scene.render.resolution_y = int(round(width * h / w))
    scene.render.image_settings.file_format = "PNG"


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", path)


def clip_sheet(report, folder, out, width):
    """Moments of every clip, played from the exported clip files on the exported LOD0, six figures a row.

    Horizontal travel is taken out so that root-motion clips stay in their cell.
    """
    lib.reset_scene()
    lib.import_model(os.path.join(folder, report["fbx"]))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
    for mat in bpy.data.materials:
        textured(mat, report, folder)
    ink = flat("ink", (0.85, 0.87, 0.9), emit=True)
    hips = report["skeleton"]["humanoidRoles"]["hips"]
    shares = (0.3, 0.65) if len(report["clips"]) > 3 else (0.15, 0.35, 0.55, 0.8)
    columns = 6 if len(report["clips"]) > 3 else 4
    rows = -(-len(report["clips"]) * len(shares) // columns)
    cell = 0
    for clip in report["clips"]:
        new = clips.import_with_animation(os.path.join(folder, clip["fbx"]))
        source = next(o for o in new if o.type == "ARMATURE")
        action = source.animation_data.action
        clips.play(arm, action)
        for ob in new:
            bpy.data.objects.remove(ob)
        for share in shares:
            frame = int(round((clip["frames"] - 1) * share))
            bpy.context.scene.frame_set(int(action.frame_range[0]) + frame)
            x, z = cell % columns * STEP_X, (rows - 1 - cell // columns) * STEP_Z
            fig = figure(meshes[0], 35, x, z)
            at = (arm.matrix_world @ arm.pose.bones[hips].matrix).translation
            shift = Matrix.Rotation(math.radians(35), 3, "Z") @ Vector((at.x, at.y, 0))
            fig.matrix_world = Matrix.Translation(-shift) @ fig.matrix_world
            label(f"{clip['name']}  {frame}/{clip['frames'] - 1}", x, z + STEP_Z - 0.28, 0.085, ink)
            cell += 1
        arm.animation_data.action = None
    for ob in meshes:
        ob.hide_render = True
    stage(columns, rows, width)
    render(os.path.join(out, f"{report['name']}_clips.png"))


def main():
    p = argparse.ArgumentParser(prog="zombie_lod_preview")
    p.add_argument("--report", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--width", type=int, default=1600)
    args = p.parse_args(lib.script_args())
    path, out = os.path.abspath(args.report), os.path.abspath(args.out)
    os.makedirs(out, exist_ok=True)
    report = lib.load_report(path)
    fbx = os.path.join(os.path.dirname(path), report["fbx"])

    if report.get("clips"):
        clip_sheet(report, os.path.dirname(path), out, args.width)
    for sheet in ("lods", "pose"):
        lib.reset_scene()
        lib.import_model(fbx)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        meshes = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
        for mat in bpy.data.materials:
            textured(mat, report, os.path.dirname(path))
        ink = flat("ink", (0.85, 0.87, 0.9), emit=True)
        if sheet == "lods":
            atlas_sheet(report, os.path.dirname(path), meshes[0].data, os.path.join(out, f"{report['name']}_atlas.png"))
        if sheet == "pose":
            lib.apply_test_pose(arm, report["skeleton"]["humanoidRoles"])
        wire, clay = flat("wire", (0.01, 0.01, 0.012)), flat("clay", (0.5, 0.48, 0.45))
        for i, ob in enumerate(meshes):
            x = i * STEP_X
            if sheet == "lods":
                figure(ob, 0, x, STEP_Z)
                figure(ob, 50, x, 0)
            else:
                figure(ob, 28, x - 0.2, STEP_Z)
                figure(ob, 28, x - 0.2, 0, wire, clay)
            tris = lib.triangle_count(ob.data)
            most = max(len(g) for g in lib.weights_of(ob.data))
            label(f"LOD{i}   {tris:,} tris   {most} bones/vertex", x, 2 * STEP_Z - 0.28, 0.085, ink)
        label(f"{report['name']}   {len(arm.data.bones)} bones, {report['budget']['height']} m"
              + ("" if sheet == "lods" else "   skinning test pose"), -0.7, 2 * STEP_Z - 0.1, 0.1, ink, "LEFT")
        for ob in meshes:
            ob.hide_render = True
        stage(len(meshes), 2, args.width)
        render(os.path.join(out, f"{report['name']}_{sheet}.png"))


if __name__ == "__main__":
    main()
