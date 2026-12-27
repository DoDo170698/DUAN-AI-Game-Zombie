"""Preview for zombie_headwear.py: every body with every item, three-quarter and side view, LOD0; last row LOD1."""
import math
import os

import bpy
from mathutils import Matrix, Vector

import _lodlib as lib


def material(folder, stem, clip=False):
    mat = bpy.data.materials.new(stem)
    mat.use_nodes = True; mat.use_backface_culling = True
    nodes, link = mat.node_tree.nodes, mat.node_tree.links.new
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    def tex(kind, data):
        n = nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(folder, f"{stem}_{kind}.png"))
        n.image.colorspace_settings.name = "Non-Color" if data else "sRGB"; n.image.alpha_mode = "CHANNEL_PACKED"
        return n
    bc, nm, mos = tex("BC", False), tex("N", True), tex("MOS", True)
    link(bc.outputs[0], bsdf.inputs["Base Color"])
    if clip:
        cut = nodes.new("ShaderNodeMath"); cut.operation = "GREATER_THAN"; cut.inputs[1].default_value = .4
        link(bc.outputs[1], cut.inputs[0]); link(cut.outputs[0], bsdf.inputs["Alpha"])
    bump = nodes.new("ShaderNodeNormalMap"); link(nm.outputs[0], bump.inputs[1]); link(bump.outputs[0], bsdf.inputs["Normal"])
    flip = nodes.new("ShaderNodeMath"); flip.operation = "SUBTRACT"; flip.inputs[0].default_value = 1
    link(mos.outputs[1], flip.inputs[1]); link(flip.outputs[0], bsdf.inputs["Roughness"])
    return mat


def run(bodies, items, zombies, folder, out):
    lib.reset_scene()
    os.makedirs(out, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT"; scene.eevee.taa_render_samples = 12; scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w"); world.use_nodes = True; world.node_tree.nodes["Background"].inputs[0].default_value = (.30, .32, .35, 1); scene.world = world
    for angle, power in (((58, 0, -35), 2.6), ((65, 0, 70), 1.0)):
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy, sun.rotation_euler = power, [math.radians(a) for a in angle]; scene.collection.objects.link(sun)
    # Everything stands in one scene, one column per item and one row per body, so a view is a single render.
    gap_x, gap_z = .52, .52
    wear = material(folder, "T_Zombie_Headwear")
    placed = []
    for r, body in enumerate(bodies):
        obs = lib.import_model(os.path.join(zombies, body, f"MS_{body}.fbx")); bpy.context.view_layer.update()
        skin = material(os.path.join(zombies, body), f"T_{body}", True)
        lod0 = next(o for o in obs if o.name.endswith("_LOD0"))
        me = lod0.data.copy(); me.transform(lod0.matrix_world); me.materials.clear(); me.materials.append(skin)
        # Head and shoulders only, so that the rows do not overlap.
        import bmesh
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < 1.46], context="FACES"); bm.to_mesh(me); bm.free()
        for o in obs:
            bpy.data.objects.remove(o)
        for c, (item, level) in enumerate([(i, 0) for i in items] + [(i, 1) for i in ("Helmet_Red", "NonLa", "BucketHat", "Mask")]):
            new = lib.import_model(os.path.join(folder, f"MS_Headwear_{item}_{body}.fbx")); bpy.context.view_layer.update()
            src = next(o for o in new if o.name.split(".")[0].endswith(f"_LOD{level}"))
            hat = src.data.copy(); hat.transform(src.matrix_world); hat.materials.clear(); hat.materials.append(wear)
            for o in new:
                bpy.data.objects.remove(o)
            for data in (me, hat):
                o = bpy.data.objects.new("x", data); scene.collection.objects.link(o); placed.append((o, c, r))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam)
    scene.camera, cam.data.type = cam, "ORTHO"
    n = len(items)
    for name, turn, columns in (("front", -28, range(n)), ("side", -90, range(n)), ("back", 150, range(n)), ("lod1", -28, range(n, n + 4))):
        for o, c, r in placed:
            o.hide_render = c not in columns
            o.matrix_world = Matrix.Translation(((c - columns[0]) * gap_x, 0, -r * gap_z)) @ Matrix.Rotation(math.radians(turn), 4, "Z")
        w, h = len(columns) * gap_x, len(bodies) * gap_z
        scene.render.resolution_x, scene.render.resolution_y = int(w * 640), int(h * 640); cam.data.ortho_scale = max(w, h)
        cam.matrix_world = Matrix.Translation(((len(columns) - 1) * gap_x / 2, -6, 1.67 - (len(bodies) - 1) * gap_z / 2)) @ Matrix.Rotation(math.radians(90), 4, "X")
        scene.render.filepath = os.path.join(out, f"headwear_{name}.png")
        bpy.ops.render.render(write_still=True)
        print("SHOT", name, flush=True)
