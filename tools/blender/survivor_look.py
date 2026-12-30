"""Pictures of the survivors as the game holds them, without Unity: same clips, same hands on the gun (survivor_pose.py).

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/survivor_look.py -- out.png
        [--from <folder with Survivor_*>] [--people Nurse,Guard] [--state low] [--view back|front|side|none] [--gun Rifle]
        [--stowed Rifle] [--lod 0] [--size 1920x860] [--spacing .95] [--samples 32] [--light street|studio] [--clay] [--near .5]

One row of people, seen from 3 m. Reads the files the game imports: MS_Survivor_<Name>.fbx with one or two materials.
With out.npz instead of a picture the posed scene is written down for tools/art/survivor_quick.py.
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
import survivor_pose as sp  # noqa: E402

PEOPLE = ["Worker", "Nurse", "Doctor", "Guard", "Vendor", "Mechanic"]
SURVIVORS = os.path.join(sp.ASSETS, "Art", "Characters", "Survivors")
WEAPONS = os.path.join(sp.ASSETS, "Art", "Weapons")


def args():
    p = argparse.ArgumentParser()
    p.add_argument("out")
    p.add_argument("--from", dest="source", default=SURVIVORS)
    p.add_argument("--people", default=",".join(PEOPLE))
    p.add_argument("--state", default="low", help="one for all, or one per person")
    p.add_argument("--gun", default="Rifle")
    p.add_argument("--stowed", default=None)
    p.add_argument("--view", default="back")
    p.add_argument("--turn", type=float, default=None, help="degrees every person is turned away from the lens")
    p.add_argument("--lod", type=int, default=0)
    p.add_argument("--size", default="1920x860")
    p.add_argument("--spacing", type=float, default=.95)
    p.add_argument("--samples", type=int, default=32)
    p.add_argument("--light", default="street")
    p.add_argument("--clay", action="store_true")
    p.add_argument("--distance", type=float, default=None)
    p.add_argument("--height", type=float, default=None, help="metres of the picture, top to bottom")
    p.add_argument("--aim", type=float, default=.88, help="height of the middle of the picture")
    p.add_argument("--rows", type=int, default=1)
    p.add_argument("--engine", default="eevee")
    p.add_argument("--pitch", type=float, default=0)
    p.add_argument("--unarmed", action="store_true")
    p.add_argument("--spin", default=None, help="extra degrees, one per person: turns the same person around")
    p.add_argument("--ortho", action="store_true")
    return p.parse_args(sys.argv[sys.argv.index("--") + 1:])


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    return [o for o in bpy.data.objects if o not in before]


IMAGES, GUNS = {}, {}


def image(path, data):
    cache = IMAGES
    if path not in cache:
        i = bpy.data.images.load(path)
        i.colorspace_settings.name = "Non-Color" if data else "sRGB"
        i.alpha_mode = "CHANNEL_PACKED"
        cache[path] = i
    return cache[path]


def surface(name, stem, clay=False, detail=None):
    """A material like URP Lit with T_<stem>_BC, _N and _MOS (metallic R, occlusion G, smoothness A)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m["stem"] = stem
    n, link = m.node_tree.nodes, m.node_tree.links.new
    b = n["Principled BSDF"]

    def tex(kind, data):
        path = f"{stem}_{kind}.png"
        if not os.path.exists(path):
            return None
        t = n.new("ShaderNodeTexImage")
        t.image = image(path, data)
        return t
    bc, nm, mos = tex("BC", False), tex("N", True), tex("MOS", True)
    if nm:
        bump = n.new("ShaderNodeNormalMap")
        link(nm.outputs[0], bump.inputs[1])
        link(bump.outputs[0], b.inputs["Normal"])
    if clay:
        b.inputs["Base Color"].default_value = (.5, .5, .5, 1)
        b.inputs["Roughness"].default_value = .7
        return m
    if bc:
        split = n.new("ShaderNodeSeparateColor")
        colour = bc.outputs[0]
        if mos:
            link(mos.outputs[0], split.inputs[0])
            ao = n.new("ShaderNodeMix")
            ao.data_type, ao.blend_type = "RGBA", "MULTIPLY"
            ao.inputs[0].default_value = .55  # the game darkens only the indirect light with it
            grey = n.new("ShaderNodeCombineColor")
            for i in range(3):
                link(split.outputs[1], grey.inputs[i])
            link(colour, ao.inputs[6])
            link(grey.outputs[0], ao.inputs[7])
            colour = ao.outputs[2]
            link(split.outputs[0], b.inputs["Metallic"])
            flip = n.new("ShaderNodeMath")
            flip.operation, flip.inputs[0].default_value = "SUBTRACT", 1
            link(mos.outputs[1], flip.inputs[1])
            link(flip.outputs[0], b.inputs["Roughness"])
        link(colour, b.inputs["Base Color"])
        cut = n.new("ShaderNodeMath")
        cut.operation, cut.inputs[1].default_value = "GREATER_THAN", .4
        link(bc.outputs[1], cut.inputs[0])
        link(cut.outputs[0], b.inputs["Alpha"])
    m.use_backface_culling = False
    return m


class Person:
    """The skinned mesh of one LOD as arrays, so that it can be put into any pose without an armature."""

    def __init__(self, folder, name, lod):
        self.name = name
        stem = os.path.join(folder, f"Survivor_{name}", f"MS_Survivor_{name}.fbx")
        new = import_fbx(stem)
        self.object = next(o for o in new if o.type == "MESH" and o.name.split(".")[0].endswith(f"_LOD{lod}"))
        for o in new:
            if o is not self.object and o.type == "MESH":
                bpy.data.objects.remove(o)
        o, me = self.object, self.object.data
        w = o.matrix_world.copy()
        me.transform(w)
        arm = next(x for x in new if x.type == "ARMATURE")
        o.modifiers.clear()
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
        bpy.data.objects.remove(arm)
        n = len(me.vertices)
        self.rest = np.empty(n * 3)
        me.vertices.foreach_get("co", self.rest)
        self.rest = self.rest.reshape(-1, 3)
        names = [g.name for g in o.vertex_groups]
        self.weights = np.zeros((n, len(names)))
        for v in me.vertices:
            for g in v.groups:
                self.weights[v.index, g.group] = g.weight
        self.weights /= np.maximum(self.weights.sum(1, keepdims=True), 1e-9)
        self.names = names
        self.normals = np.empty(len(me.loops) * 3, np.float32)
        me.corner_normals.foreach_get("vector", self.normals)
        self.normals = self.normals.reshape(-1, 3)
        self.corner = np.empty(len(me.loops), int)
        me.loops.foreach_get("vertex_index", self.corner)
        me.update()

    def put(self, moves, place=Matrix.Identity(4)):
        """Skin the mesh with the matrices of survivor_pose and move the result."""
        mats = np.array([moves.get(n, np.eye(4)) for n in self.names])
        blend = np.einsum("vb,bij->vij", self.weights, mats)
        p = np.einsum("vij,vj->vi", blend, np.c_[self.rest, np.ones(len(self.rest))])[:, :3]
        n = np.einsum("lij,lj->li", blend[self.corner][:, :3, :3], self.normals)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        me = self.object.data
        me.vertices.foreach_set("co", p.ravel())
        me.update()
        for s in ("sharp_edge", "sharp_face"):
            if s in me.attributes:
                me.attributes.remove(me.attributes[s])
        me.normals_split_custom_set(n.tolist())
        me.update()
        self.object.matrix_world = place
        return p


def guns(body, place):
    """The parts of the guns in sight, where the pose wants them."""
    cache = GUNS
    out = []
    for gun, part, m in body.gun_parts():
        folder = os.path.join(WEAPONS, "Weapon_" + gun)
        if gun not in cache:
            new = import_fbx(os.path.join(folder, f"MS_Weapon_{gun}.fbx"))
            mat = surface("M_" + gun, os.path.join(folder, f"T_Weapon_{gun}"))
            cache[gun] = {}
            for o in new:
                if o.type != "MESH":
                    continue
                me = o.data.copy()
                me.transform(o.matrix_world)       # Blender's axes, each part still where it is on the gun
                me.materials.clear()
                me.materials.append(mat)
                cache[gun][o.name.split(".")[0]] = (me, o.matrix_world.translation.copy())
            for o in new:
                bpy.data.objects.remove(o)
        store = cache[gun]
        key = next((k for k in (part, part + "_LOD1", part + "_LOD0", f"{gun}_{part}_LOD1", f"MS_Weapon_{gun}_{part}_LOD1") if k in store), None) \
            or next((k for k in sorted(store) if part.lower() in k.lower() and "LOD1" in k), None) or next((k for k in sorted(store) if part.lower() in k.lower()), None)
        if key is None:
            continue
        me, at = store[key]
        # From Unity's mesh space (part at its own origin) to Blender: undo the flip first.
        local = Matrix(np.linalg.inv(sp.FLIP).tolist())
        o = bpy.data.objects.new(f"{gun}.{part}", me)
        bpy.context.collection.objects.link(o)
        o.matrix_world = place @ Matrix(m.tolist()) @ local @ Matrix.Translation(-at)
        out.append(o)
    return out


def area(at, aim, size, power, colour):
    d = bpy.data.lights.new("L", "AREA")
    d.size, d.energy, d.color = size, power, colour
    o = bpy.data.objects.new("L", d)
    bpy.context.collection.objects.link(o)
    o.location = at
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, -1)).rotation_difference((Vector(aim) - Vector(at)).normalized())
    return o


def light(kind, wide):
    """People stand at the origin along x, the lens is on the -y side."""
    s = bpy.context.scene
    s.world = bpy.data.worlds.new("W")
    s.world.use_nodes = True
    bg = s.world.node_tree.nodes["Background"]
    if kind == "studio":
        bg.inputs[0].default_value, bg.inputs[1].default_value = (.32, .34, .38, 1), .7
        area((-wide * .5 - 1.5, -3.2, 3.4), (0, 0, 1), 1.6, 330, (1, .95, .88))
        area((wide * .5 + 2.0, -2.0, 2.0), (0, 0, 1), 2.0, 90, (.8, .88, 1))
        area((0, 2.6, 3.0), (0, 0, 1), 1.4, 160, (.85, .92, 1))
    else:                                       # a warm street lamp to one side, a cold sky, a shop behind
        bg.inputs[0].default_value, bg.inputs[1].default_value = (.10, .13, .20, 1), .55
        area((-wide * .5 - 1.0, -2.6, 3.9), (0, 0, 1.0), .5, 340, (1, .72, .42))
        area((wide * .5 + 1.4, -1.4, 3.2), (0, 0, 1.1), .9, 95, (.62, .78, 1))
        area((.3, 3.0, 2.6), (0, 0, 1.2), .8, 190, (.75, .90, 1))


def dump(path, eye, aim, tall, size):
    """The posed scene as arrays for tools/art/survivor_quick.py, which draws it without Blender and without the graphics card."""
    out, k = dict(eye=np.array(eye), aim=np.array(aim), tall=tall, size=np.array(size)), 0
    for o in bpy.context.scene.objects:
        if o.type != "MESH" or not o.data.materials or not o.data.materials[0] or "stem" not in o.data.materials[0]:
            continue
        me, w = o.data, np.array(o.matrix_world)
        me.calc_loop_triangles()
        get = lambda what, name, shape, kind: (lambda b: (what.foreach_get(name, b), b)[1])(np.empty(int(np.prod(shape)), kind)).reshape(shape)
        n, loops = len(me.loop_triangles), len(me.loops)
        tri, slot = get(me.loop_triangles, "loops", (n, 3), np.int32), get(me.loop_triangles, "material_index", (n,), np.int32)
        co, corner = get(me.vertices, "co", (len(me.vertices), 3), np.float32), get(me.loops, "vertex_index", (loops,), np.int32)
        nor, uv = get(me.corner_normals, "vector", (loops, 3), np.float32), get(me.uv_layers.active.data, "uv", (loops, 2), np.float32)
        nor = nor @ np.linalg.inv(w[:3, :3])                       # rows: the inverse transpose
        nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-9)
        co = co @ w[:3, :3].T + w[:3, 3]
        for i, m in enumerate(me.materials):
            t = tri[slot == i] if len(me.materials) > 1 else tri
            if not len(t):
                continue
            used, small = np.unique(corner[t], return_inverse=True)
            out |= {f"co{k}": co[used].astype(np.float32), f"tri{k}": small.reshape(-1, 3).astype(np.int32), f"uv{k}": uv[t], f"no{k}": nor[t].astype(np.float32), f"stem{k}": m["stem"]}
            k += 1
    np.savez(path, parts=k, **out)
    print("DUMP", path, k, "parts", flush=True)


def main():
    a = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    IMAGES.clear()
    GUNS.clear()
    people = a.people.split(",")
    states = (a.state.split(",") * len(people))[:max(len(people), len(a.state.split(",")))]
    if len(states) > len(people):
        people = (people * len(states))[:len(states)]
    guns_of = (a.gun.split(",") * len(people))[:len(people)]
    spin = {"back": 0, "front": 180, "side": 90, "none": 0}[a.view] + (a.turn if a.turn is not None else {"back": 32, "front": -28}.get(a.view, 0))
    spins = [float(x) for x in a.spin.split(",")] if a.spin else [0]
    spins = (spins * len(people))[:len(people)]
    per = math.ceil(len(people) / a.rows)
    wide = (per - 1) * a.spacing
    bodies = {}
    for i, name in enumerate(people):
        body = bodies.setdefault(name, sp.Body(name))
        moves = {b: np.eye(4) for b in body.rest} if states[i] == "bind" else body.pose(states[i], guns_of[i], pitch=a.pitch, stowed=a.stowed)
        p = Person(a.source, name, a.lod)
        me = p.object.data
        folder = os.path.join(a.source, f"Survivor_{name}")
        slots = [m.name.split(".")[0] if m else "" for m in me.materials]
        for k, part in enumerate(("", "_Gear")[:max(1, len(slots))]):       # in place: the faces keep their slot numbers
            look = surface("Body" + part, os.path.join(folder, f"T_Survivor_{name}{part}"), a.clay)
            if k < len(slots):
                me.materials[k] = look
            else:
                me.materials.append(look)
        # Blender's survivor looks along -y; the lens stands on the -y side and looks along +y.
        r, c = divmod(i, per)
        middle = moves["Bip01 Pelvis"] @ np.append(body.rest["Bip01 Pelvis"][:3, 3] @ sp.FLIP[:3, :3].T, 1)
        off = Vector((middle[0], middle[1], 0)) if states[i] in ("downed", "dead", "falling") else Vector((0, 0, 0))
        place = Matrix.Translation(((c - (per - 1) / 2) * a.spacing, r * 1.6, 0)) @ Matrix.Rotation(math.radians(180 + spin + spins[i]), 4, "Z") @ Matrix.Translation(-off)
        p.put(moves, place)
        if states[i] != "bind" and not a.unarmed:
            guns(body, place)
        print("PERSON", name, states[i], len(me.polygons), "faces", slots, flush=True)

    bpy.ops.mesh.primitive_plane_add(size=40)
    floor = bpy.data.materials.new("Floor")
    floor.use_nodes = True
    floor.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.055, .055, .06, 1)
    floor.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .6
    bpy.context.object.data.materials.append(floor)
    light(a.light, wide)

    s = bpy.context.scene
    w, h = (int(x) for x in a.size.split("x"))
    cam = bpy.data.cameras.new("C")
    o = bpy.data.objects.new("C", cam)
    bpy.context.collection.objects.link(o)
    s.camera = o
    tall = a.height or 2.05
    distance = a.distance or max(3.0, wide * .9 + 2.2)
    cam.sensor_fit = "VERTICAL"
    cam.sensor_height = 24
    cam.lens = 24 * distance / tall
    eye = Vector((0, -distance, 1.62))
    o.location = eye
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = (Vector((0, 0, a.aim)) - eye).to_track_quat("-Z", "Y")
    s.render.resolution_x, s.render.resolution_y = w, h
    if a.ortho:
        cam.type, cam.ortho_scale, o.location.z = "ORTHO", tall, a.aim
        o.rotation_quaternion = Vector((0, 1, 0)).to_track_quat("-Z", "Y")
    if a.out.endswith(".npz"):
        dump(a.out, eye, (0, 0, a.aim), tall, (w, h))
        return
    if a.engine == "workbench":
        s.render.engine = "BLENDER_WORKBENCH"
        s.display.shading.light, s.display.shading.show_cavity = "STUDIO", True
        s.display.shading.color_type = "TEXTURE"
    elif a.engine == "cycles":
        s.render.engine = "CYCLES"
        s.cycles.device, s.cycles.samples, s.cycles.use_denoising = "CPU", a.samples, True
        s.render.threads_mode, s.render.threads = "FIXED", 10
    else:
        s.render.engine = "BLENDER_EEVEE_NEXT"
        s.eevee.taa_render_samples = a.samples
        s.eevee.use_shadows = True
        s.eevee.use_raytracing = False
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"
    s.view_settings.exposure = .35
    s.render.image_settings.file_format = "PNG" if a.out.endswith("png") else "JPEG"
    s.render.image_settings.quality = 92
    s.render.filepath = os.path.abspath(a.out)
    bpy.ops.render.render(write_still=True)
    print("LOOK", a.out)


if __name__ == "__main__":
    main()
