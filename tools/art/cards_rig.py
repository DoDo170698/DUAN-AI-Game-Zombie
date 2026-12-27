"""Blender helpers for the upgrade-card illustrations: import, pose, light and render passes.

Used by cards_render.py only. Nothing here writes outside the folder passed on the command line.
"""
import math
import os

import bpy
import mathutils
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, ".tmp", "asset-staging", "processed")
SCALE = 2                       # passes are rendered at 2x the 1024x768 file
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def V(*a):
    return Vector(a)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.seed = 7
    s.cycles.max_bounces = 0
    s.cycles.use_denoising = False
    s.cycles.use_adaptive_sampling = False
    s.view_settings.view_transform = "Raw"
    s.render.resolution_x, s.render.resolution_y = 1024 * SCALE, 768 * SCALE
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGB"
    s.render.dither_intensity = 0
    s.world = bpy.data.worlds.new("W")
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)


def load(rel, lod="_LOD0", subdiv=1):
    """Import one FBX, keep one LOD, return (armature or None, meshes)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, rel))
    new = [o for o in bpy.data.objects if o not in before]
    for o in list(new):
        if o.type == "MESH" and "_LOD" in o.name and lod not in o.name:
            new.remove(o)
            bpy.data.objects.remove(o)
    meshes = [o for o in new if o.type == "MESH"]
    for o in meshes:
        # UV seams split the vertices; weld them so the smoothing does not open cracks
        m = o.modifiers.new("Weld", "WELD")
        m.merge_threshold = 0.0002 / max(o.matrix_world.to_scale()[0], 1e-6)
        if subdiv:
            m = o.modifiers.new("Sub", "SUBSURF")
            m.levels = m.render_levels = subdiv
        for p in o.data.polygons:
            p.use_smooth = True
    arm = next((o for o in new if o.type == "ARMATURE"), None)
    bpy.context.view_layer.update()
    return arm, meshes


def tag(objs, index):
    for o in objs if isinstance(objs, (list, tuple)) else [objs]:
        o.pass_index = index


def group(objs):
    """Parent loose meshes to one empty, so they move as one thing."""
    e = bpy.data.objects.new("G", None)
    bpy.context.collection.objects.link(e)
    for o in objs:
        if o.parent is None:
            m = o.matrix_world.copy()
            o.parent = e
            o.matrix_world = m
    bpy.context.view_layer.update()
    return e


def frame(fwd, up):
    """Rotation whose -Y looks along fwd and whose Z is as close to up as possible."""
    y = -fwd.normalized()
    x = y.cross(up).normalized()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


def place(obj, loc, fwd=-Y, up=Z, scale=1.0):
    base = obj.get("base")
    if base is None:
        obj["base"] = [x for r in obj.matrix_world for x in r]
        base = obj["base"]
    b = Matrix([base[i * 4:i * 4 + 4] for i in range(4)])
    obj.matrix_world = Matrix.Translation(loc) @ frame(fwd, up).to_4x4() @ Matrix.Scale(scale, 4) @ b
    bpy.context.view_layer.update()


# the first-person arms use other bone names; same roles
ARMS = {"UpperArm": "arm.%s", "Forearm": "elbow.%s", "Hand": "hand.%s"}
for _i, _f in enumerate(("thumb", "point", "middle", "ring", "pink")):
    for _j in range(3):
        ARMS[f"Finger{_i}" + (str(_j) if _j else "")] = f"{_f}{_j + 1}.%s"


class Rig:
    def __init__(self, arm, pre="Bip01 "):
        self.a, self.pre = arm, pre
        for b in arm.pose.bones:
            b.rotation_mode = "QUATERNION"

    def b(self, n):
        if self.pre:
            return self.a.pose.bones[self.pre + n]
        side, part = n.split(" ")
        stem = ARMS[part] % side + "_"
        return next(b for b in self.a.pose.bones if b.name.startswith(stem))

    def pos(self, n):
        return self.a.matrix_world @ self.b(n).head

    def stick(self, n, point):
        """Remember a world point as part of bone n; call the result after posing to get where it went."""
        local = (self.a.matrix_world @ self.b(n).matrix).inverted() @ point
        return lambda: self.a.matrix_world @ self.b(n).matrix @ local

    def rot_world(self, n, r):
        """Turn bone n (and its children) by world rotation r about its own head."""
        b = self.b(n)
        h = self.pos(n)
        m = Matrix.Translation(h) @ r.to_4x4() @ Matrix.Translation(-h) @ self.a.matrix_world @ b.matrix
        b.matrix = self.a.matrix_world.inverted() @ m
        bpy.context.view_layer.update()

    def turn(self, n, axis, deg):
        """axis in the character's own space: X = his left, -Y = forward, Z = up."""
        ax = (self.a.matrix_world.to_3x3() @ self._unscale() @ axis).normalized()
        self.rot_world(n, Matrix.Rotation(math.radians(deg), 3, ax))

    def _unscale(self):
        return self.rest_inv

    def aim(self, n, child, direction):
        cur = self.pos(child) - self.pos(n)
        self.rot_world(n, cur.rotation_difference(direction).to_matrix())

    def ik(self, a, b, c, target, pole):
        """Two-bone reach: bone chain a-b-c, c lands on target, b bends towards pole (direction)."""
        p = self.pos(a)
        l1, l2 = (self.pos(b) - p).length, (self.pos(c) - self.pos(b)).length
        d = target - p
        dist = min(max(d.length, abs(l1 - l2) * 1.02), (l1 + l2) * 0.995)
        d.normalize()
        k = (l1 * l1 + dist * dist - l2 * l2) / (2 * dist)
        h = math.sqrt(max(l1 * l1 - k * k, 0))
        side = (pole - d * pole.dot(d)).normalized()
        self.aim(a, b, d * k + side * h)
        self.aim(b, c, (p + d * dist) - self.pos(b))

    def hand(self, s, fingers, thumb_side):
        """Turn the hand so the fingers point one way and the index side of the palm another."""
        h = self.pos(f"{s} Hand")
        f = self.pos(f"{s} Finger2") - h
        t = self.pos(f"{s} Finger1") - self.pos(f"{s} Finger4")
        self.rot_world(f"{s} Hand", frame(fingers, thumb_side) @ frame(f, t).transposed())

    def curl(self, s, angles, thumb=None, spread=None):
        """Bend fingers 1-4; angles = {finger: (a0, a1, a2)} in degrees, positive closes the fist."""
        for i, abc in angles.items():
            axis = (self.pos(f"{s} Finger1") - self.pos(f"{s} Finger4")).normalized()
            sign = 1 if s == "R" else -1
            for j, deg in enumerate(abc):
                n = f"{s} Finger{i}" + (str(j) if j else "")
                self.rot_world(n, Matrix.Rotation(math.radians(deg * sign), 3, axis))
        if thumb:
            for j, d in enumerate(thumb):
                n, c = f"{s} Finger0" + (str(j) if j else ""), f"{s} Finger0{j + 1}"
                if j < 2 and d is not None:
                    self.aim(n, c, d)


def person(rel, idx, loc=(0, 0, 0), facing=-Y, subdiv=1, up=Z):
    arm, meshes = load(rel, subdiv=subdiv)
    tag(meshes, idx)
    r = Rig(arm)
    m3 = arm.matrix_world.to_3x3().normalized()
    r.rest_inv = m3.inverted()
    place(arm, Vector(loc), facing, up)
    return r


def fp_arms(idx, side, loc=(0, 0, 0), facing=-Y, subdiv=1, scale=1.0):
    """First-person arms, one side only."""
    arm, meshes = load("arms/Arms_FP/MS_Arms_FP.fbx", subdiv=subdiv)
    tag(meshes, idx)
    r = Rig(arm, "")
    r.rest_inv = arm.matrix_world.to_3x3().normalized().inverted()
    me = meshes[0].data
    w = meshes[0].matrix_world
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    keep = 1 if side == "L" else -1
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if (w @ v.co).x * keep < 0], context="VERTS")
    bm.to_mesh(me)
    bm.free()
    place(arm, Vector(loc), facing, scale=scale)
    return r


def survivor(name, idx, **k):
    return person(f"survivors/Survivor_{name}/MS_Survivor_{name}.fbx", idx, **k)


def zombie(name, idx, **k):
    return person(f"zombies/{name}/MS_{name}.fbx", idx, **k)


def lathe(profile, seg=96, name="Lathe"):
    """Solid of revolution about Z from (radius, z) points."""
    verts, faces = [], []
    for r, z in profile:
        for i in range(seg):
            a = 2 * math.pi * i / seg
            verts.append((r * math.cos(a), r * math.sin(a), z))
    n = len(profile)
    for j in range(n - 1):
        for i in range(seg):
            k = (i + 1) % seg
            faces.append((j * seg + i, j * seg + k, (j + 1) * seg + k, (j + 1) * seg + i))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.validate()
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def prism(outline, depth, bevel=0.0, name="Prism"):
    """Extrude a 2D outline drawn in X/Z along Y (centred), with rounded edges."""
    n = len(outline)
    v = [(x, -depth / 2, z) for x, z in outline] + [(x, depth / 2, z) for x, z in outline]
    f = [tuple(range(n)), tuple(reversed(range(n, 2 * n)))]
    f += [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], f)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    if bevel:
        m = o.modifiers.new("B", "BEVEL")
        m.width, m.segments, m.limit_method, m.angle_limit = bevel, 4, "ANGLE", math.radians(40)
    return o


def camera(target, direction, width, up=Z, persp=0.0, shift=(0, 0)):
    """Orthographic by default; persp = focal length in mm for a real lens. width = metres across 1024 px."""
    cd = bpy.data.cameras.new("C")
    c = bpy.data.objects.new("C", cd)
    bpy.context.collection.objects.link(c)
    bpy.context.scene.camera = c
    d = direction.normalized()
    dist = 8.0
    if persp:
        cd.lens = persp
        dist = width * persp / 36.0
    else:
        cd.type = "ORTHO"
        cd.ortho_scale = width
    cd.clip_start, cd.clip_end = 0.01, 60
    cd.shift_x, cd.shift_y = shift
    x = d.cross(up).normalized()
    c.matrix_world = Matrix.Translation(Vector(target) - d * dist) @ Matrix((x, x.cross(d), -d)).transposed().to_4x4()
    c["dist"] = dist
    bpy.context.view_layer.update()
    return c


def _emit(build):
    m = bpy.data.materials.new("P")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], out.inputs[0])
    nt.links.new(build(nt), em.inputs[0])
    return m


def _id(nt):
    n = nt.nodes.new("ShaderNodeObjectInfo")
    d = nt.nodes.new("ShaderNodeMath")
    d.operation = "DIVIDE"
    d.inputs[1].default_value = 25.5         # index n is written as 10*n
    nt.links.new(n.outputs["Object Index"], d.inputs[0])
    return d.outputs[0]


def _normal(nt):
    g = nt.nodes.new("ShaderNodeNewGeometry")
    t = nt.nodes.new("ShaderNodeVectorTransform")
    t.vector_type, t.convert_from, t.convert_to = "NORMAL", "WORLD", "CAMERA"
    m = nt.nodes.new("ShaderNodeVectorMath")
    m.operation = "MULTIPLY_ADD"
    m.inputs[1].default_value = m.inputs[2].default_value = (0.5, 0.5, 0.5)
    nt.links.new(g.outputs["Normal"], t.inputs[0])
    nt.links.new(t.outputs[0], m.inputs[0])
    return m.outputs[0]


def _depth(lo, hi):
    def f(nt):
        c = nt.nodes.new("ShaderNodeCameraData")
        r = nt.nodes.new("ShaderNodeMapRange")
        r.inputs[1].default_value, r.inputs[2].default_value = lo, hi
        nt.links.new(c.outputs["View Z Depth"], r.inputs[0])
        return r.outputs[0]
    return f


def render(out, name, light=V(-0.4, 0.6, -0.8), span=1.0, passes="nid", samples=8):
    """Write <name>_{s,n,i,d}.png: clay under one hard sun, camera normal, object id, depth."""
    s = bpy.context.scene
    vl = bpy.context.view_layer
    dist = s.camera["dist"]
    sun = bpy.data.lights.new("S", "SUN")
    sun.energy, sun.angle = math.pi, 0.0
    so = bpy.data.objects.new("S", sun)
    bpy.context.collection.objects.link(so)
    so.rotation_mode = "QUATERNION"
    so.rotation_quaternion = Vector((0, 0, -1)).rotation_difference(light.normalized())
    clay = bpy.data.materials.new("Clay")
    clay.use_nodes = True
    clay.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (1, 1, 1, 1)
    clay.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = 0
    clay.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1
    mats = {"s": clay, "n": _emit(_normal), "i": _emit(_id), "d": _emit(_depth(dist - span, dist + span))}
    for p in passes:
        vl.material_override = mats[p]
        s.cycles.samples = samples if p == "s" else 1
        s.cycles.pixel_filter_type = "BOX" if p == "s" else "BLACKMAN_HARRIS"
        s.cycles.filter_width = 1.0 if p == "s" else 0.01
        s.render.image_settings.color_mode = "RGB" if p == "n" else "BW"
        s.render.image_settings.color_depth = "16" if p == "d" else "8"
        s.render.filepath = os.path.join(out, f"{name}_{p}.png")
        bpy.ops.render.render(write_still=True)
