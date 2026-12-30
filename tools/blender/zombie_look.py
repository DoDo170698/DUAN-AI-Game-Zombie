"""Pictures of the zombies in the light and with the colour grading of the game, without Unity.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/zombie_look.py -- out.jpg
        --who Male_Adult_01:A:walk,Male_Adult_01:B:reach [--from <folder with the bodies>] [--cam full|face|bust|back]
        [--light alley|torch|studio] [--blood .16] [--tint 1,1,1,1] [--size 1600x900] [--samples 48] [--spacing .95]

--who takes body:outfit:pose[:turn]. A map is looked for in --from first and in Assets after that, so a half finished set can be
seen. The material does what GZ_ZombieLit.shader does with the maps, the picture goes through the numbers of VP_Global.
Helpers taken from survivor_look.py.
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
GAME = os.path.join(ROOT, "Assets", "GameZombie")
ART = os.path.join(GAME, "Art", "Characters", "Zombies")
SURFACES = os.path.join(GAME, "Art", "Textures", "Surfaces")
SODIUM = (1.0, .62, .27)


def args():
    p = argparse.ArgumentParser()
    p.add_argument("out")
    p.add_argument("--who", default="Male_Adult_01:A:walk")
    p.add_argument("--from", dest="source", default=ART)
    p.add_argument("--cam", default="full")
    p.add_argument("--light", default="alley")
    p.add_argument("--blood", type=float, default=.16)
    p.add_argument("--tint", default="1,1,1,1")
    p.add_argument("--size", default="1600x900")
    p.add_argument("--samples", type=int, default=48)
    p.add_argument("--spacing", type=float, default=.95)
    p.add_argument("--lod", type=int, default=0)
    p.add_argument("--clay", action="store_true")
    p.add_argument("--aim", default=None, help="x,y,z the lens looks at")
    p.add_argument("--eye", default=None, help="x,y,z of the lens")
    p.add_argument("--fov", type=float, default=None)
    p.add_argument("--wet", type=float, default=1, help="1 = blood is wet by its colour, 0 = the shader of 0.6.2")
    p.add_argument("--engine", default="eevee")
    return p.parse_args(sys.argv[sys.argv.index("--") + 1:])


def image(path, data, cache={}):
    if path not in cache:
        i = bpy.data.images.load(path)
        i.colorspace_settings.name = "Non-Color" if data else "sRGB"
        i.alpha_mode = "CHANNEL_PACKED"
        cache[path] = i
    return cache[path]


def find(a, body, kind):
    for folder in (a.source, ART):
        path = os.path.join(folder, body, f"T_{body}_{kind}.png")
        if os.path.exists(path):
            return path
    return None


class Nodes:
    """Arithmetic with shader nodes that reads like the HLSL it copies."""

    def __init__(self, tree):
        self.t = tree

    def new(self, kind, **k):
        n = self.t.nodes.new("ShaderNode" + kind)
        for a, b in k.items():
            setattr(n, a, b)
        return n

    def put(self, socket, v):
        if hasattr(v, "links"):
            self.t.links.new(v, socket)
        elif v is not None:
            socket.default_value = v if not isinstance(v, tuple) or len(v) != 3 or socket.type != "RGBA" else (*v, 1)

    def m(self, op, a, b=None, c=None, clamp=False):
        n = self.new("Math", operation=op, use_clamp=clamp)
        for s, v in zip(n.inputs, (a, b, c)):
            self.put(s, v)
        return n.outputs[0]

    def smooth(self, lo, hi, x):
        n = self.new("MapRange", interpolation_type="SMOOTHSTEP")
        for s, v in zip(n.inputs, (x, lo, hi, 0.0, 1.0)):
            self.put(s, v)
        return n.outputs[0]

    def mix(self, t, a, b, blend="MIX"):
        n = self.new("Mix", data_type="RGBA", blend_type=blend, clamp_factor=True)
        self.put(n.inputs[0], t); self.put(n.inputs[6], a); self.put(n.inputs[7], b)
        return n.outputs[2]

    def lerp(self, a, b, t):
        return self.m("ADD", a, self.m("MULTIPLY", self.m("SUBTRACT", b, a), t))

    def split(self, c):
        n = self.new("SeparateColor")
        self.put(n.inputs[0], c)
        return n.outputs[0], n.outputs[1], n.outputs[2]

    def tex(self, path, data):
        n = self.new("TexImage")
        n.image = image(path, data)
        return n


def material(a, body, outfit):
    """GZ_ZombieLit.shader on a Principled BSDF."""
    mat = bpy.data.materials.new(f"{body}_{outfit}")
    mat.use_nodes = True
    q = Nodes(mat.node_tree)
    b = mat.node_tree.nodes["Principled BSDF"]
    special = body.startswith("Special_")
    bc = q.tex(find(a, body, "BC" if outfit == "A" else f"BC_{outfit}"), False)
    nm, mos, idm = (q.tex(find(a, body, k), True) for k in ("N", "MOS", "ID"))
    bump = q.new("NormalMap")
    q.put(bump.inputs[1], nm.outputs[0])
    q.put(b.inputs["Normal"], bump.outputs[0])
    if a.clay:
        b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (.4, .4, .4, 1), .6
        return mat
    skin, cloth, order = q.split(idm.outputs[0])
    metal, ao, _ = q.split(mos.outputs[0])
    tint = [float(v) for v in a.tint.split(",")]
    color = bc.outputs[0]
    if not special:
        color = q.mix(1.0, color, q.mix(cloth, (1, 1, 1), tuple(tint[:3])), "MULTIPLY")
        k = q.lerp(1.0, tint[3], skin)
        grey = q.new("CombineColor")
        for s in grey.inputs:
            q.put(s, k)
        color = q.mix(1.0, color, grey.outputs[0], "MULTIPLY")
    s = a.blood
    blood = q.smooth(1 - s - .03, 1 - s + .05, order)
    soak = q.m("MAXIMUM", q.m("ADD", skin, cloth, clamp=True), q.m("GREATER_THAN", order, .98))
    blood = q.m("MULTIPLY", blood, q.m("ADD", q.m("MULTIPLY", soak, .75), .25))
    depth = q.lerp(1.15, .55, q.m("MULTIPLY", q.m("SUBTRACT", order, 1 - s), 4.0, clamp=True))
    red = q.new("CombineColor")
    for so, v in zip(red.inputs, (.36, .045, .036) if a.wet else (.17, .012, .010)):
        # _BloodColor, given in sRGB in the inspector
        q.put(so, q.m("MULTIPLY", depth, ((v + .055) / 1.055) ** 2.4 if v > .04045 else v / 12.92))
    color = q.mix(q.m("MULTIPLY", blood, .88), color, red.outputs[0])
    smooth = q.lerp(mos.outputs[1], q.lerp(.62, .42, cloth) if a.wet else .5, q.m("MULTIPLY", blood, .8 if a.wet else .7))
    if a.wet:
        # The new line of the shader: painted blood that is red and dark is wet.
        r, g, bl = q.split(bc.outputs[0])
        most = q.m("MAXIMUM", g, bl)
        wet = q.m("MULTIPLY", q.m("SUBTRACT", q.m("DIVIDE", r, q.m("ADD", most, .004)), 5.0), .4, clamp=True)
        wet = q.m("MULTIPLY", wet, q.m("MULTIPLY", q.m("SUBTRACT", .24, r), 8.0, clamp=True))
        smooth = q.lerp(smooth, q.lerp(.75, .40, cloth), wet)
    rough = q.m("SUBTRACT", 1.0, smooth)
    q.put(b.inputs["Roughness"], rough)
    q.put(b.inputs["Metallic"], metal if special else 0.0)
    # Occlusion darkens the sky light only; a little of it in the colour stands for that here.
    dark = q.new("CombineColor")
    for so in dark.inputs:
        q.put(so, ao)
    color = q.mix(.35, color, dark.outputs[0], "MULTIPLY")
    q.put(b.inputs["Base Color"], color)
    q.put(b.inputs["Alpha"], q.m("GREATER_THAN", bc.outputs[1], .4))
    b.inputs["Specular IOR Level"].default_value = .5
    lamps = find(a, body, "E")
    if special and lamps:
        q.put(b.inputs["Emission Color"], q.tex(lamps, False).outputs[0])
        b.inputs["Emission Strength"].default_value = 2.2
    mat.use_backface_culling = False
    return mat


POSES = {
    # bone: (x forward/back, y twist, z aside) degrees in the space of the world, applied from the hips outwards
    "rest": {},
    "down": {"arms": ((.34, .02, -1), (.16, -.22, -1), (.34, .04, -1), (.16, -.30, -1))},
    "walk": {"arms": ((.36, -.10, -1), (.10, -.62, -.80), (.30, .22, -1), (.10, -.12, -1)), "lean": 12, "head": (8, 10, 14), "legs": (-20, 26, 16, 14)},
    "reach": {"arms": ((.30, -.85, -.30), (-.10, -1, .22), (.34, -.45, -.80), (-.05, -.95, -.10)), "lean": 14, "head": (-6, -8, -10), "legs": (16, 18, -22, 24)},
    "slack": {"arms": ((.22, .10, -1), (.12, -.05, -1), (.26, .10, -1), (.10, .02, -1)), "lean": 17, "head": (16, -14, 20), "legs": (-12, 14, 8, 10)},
}


def pose(arm, name):
    """Bends the skeleton in world space, parents first."""
    p = POSES[name]
    update = bpy.context.view_layer.update
    bone = lambda n: arm.pose.bones["Bip01 " + n]
    def turn(n, rot):
        b = bone(n)
        h = arm.matrix_world @ b.head
        b.matrix = arm.matrix_world.inverted() @ Matrix.Translation(h) @ rot @ Matrix.Translation(-h) @ arm.matrix_world @ b.matrix
        update()
    rx, ry, rz = (lambda d, x=x: Matrix.Rotation(math.radians(d), 4, x) for x in "XYZ")
    if p.get("lean"):
        for n, k in (("Spine", .4), ("Spine1", .35), ("Spine2", .25)):
            turn(n, rx(p["lean"] * k))
    if p.get("head"):
        x, y, z = p["head"]
        x -= p.get("lean", 0) * .55
        for n in ("Neck", "Head"):
            turn(n, rz(z / 2) @ ry(y / 2) @ rx(x / 2))
    if p.get("legs"):
        lt, lk, rt, rk = p["legs"]
        for side, t, k in (("L", lt, lk), ("R", rt, rk)):
            turn(side + " Thigh", rx(t))
            turn(side + " Calf", rx(k))
            turn(side + " Foot", rx(-(t + k) * .8))
    if p.get("arms"):
        for (side, k), (up, fore) in zip((("L", 1), ("R", -1)), (p["arms"][:2], p["arms"][2:])):
            for n, ch, d in ((side + " UpperArm", side + " Forearm", up), (side + " Forearm", side + " Hand", fore)):
                h, q = arm.matrix_world @ bone(n).head, arm.matrix_world @ bone(ch).head
                turn(n, (q - h).rotation_difference(Vector((d[0] * k, d[1], d[2]))).to_matrix().to_4x4())
        for side in "LR":
            turn(side + " Hand", rx(-14))


def lamp(kind, at, aim, power, colour, size=.08, angle=60, blend=.6, shadow=True):
    d = bpy.data.lights.new("L", kind)
    d.energy, d.color, d.use_shadow = power, colour, shadow
    if kind == "SPOT":
        d.spot_size, d.spot_blend, d.shadow_soft_size = math.radians(angle), blend, size
    elif kind == "AREA":
        d.size = size
    elif kind == "SUN":
        d.angle = size
    else:
        d.shadow_soft_size = size
    o = bpy.data.objects.new("L", d)
    bpy.context.collection.objects.link(o)
    o.location = at
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = (Vector(aim) - Vector(at)).to_track_quat("-Z", "Y")
    return o


def surface(name, size, at, rotation, repeat):
    bpy.ops.mesh.primitive_plane_add(size=1)
    o = bpy.context.object
    o.scale, o.location, o.rotation_euler = (size[0], size[1], 1), at, rotation
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    q = Nodes(mat.node_tree)
    b = mat.node_tree.nodes["Principled BSDF"]
    uv = q.new("Mapping")
    uv.inputs["Scale"].default_value = (size[0] / repeat, size[1] / repeat, 1)
    co = q.new("TexCoord")
    q.put(uv.inputs[0], co.outputs["UV"])
    def tex(kind, data):
        path = os.path.join(SURFACES, f"T_Env_{name}_{kind}.png")
        if not os.path.exists(path):
            return None
        t = q.tex(path, data)
        q.put(t.inputs[0], uv.outputs[0])
        return t
    bc, n, mos = tex("BC", False), tex("N", True), tex("MOS", True)
    q.put(b.inputs["Base Color"], bc.outputs[0])
    if n:
        bump = q.new("NormalMap")
        q.put(bump.inputs[1], n.outputs[0])
        q.put(b.inputs["Normal"], bump.outputs[0])
    if mos:
        q.put(b.inputs["Roughness"], q.m("SUBTRACT", 1.0, mos.outputs[1]))
    o.data.materials.append(mat)
    return o


def world(colour, strength, seen):
    s = bpy.context.scene
    s.world = bpy.data.worlds.new("W")
    s.world.use_nodes = True
    q = Nodes(s.world.node_tree)
    bg = s.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value, bg.inputs[1].default_value = (*colour, 1), strength
    dark, path, pick = q.new("Background"), q.new("LightPath"), q.new("MixShader")
    dark.inputs[0].default_value = (*seen, 1)
    q.put(pick.inputs[0], path.outputs["Is Camera Ray"])
    q.put(pick.inputs[1], bg.outputs[0])
    q.put(pick.inputs[2], dark.outputs[0])
    q.put(s.world.node_tree.nodes["World Output"].inputs[0], pick.outputs[0])


def grade(c):
    """Exposure, contrast, split toning, saturation and Neutral tone mapping of URP with the numbers of VP_Global."""
    c = np.maximum(c * 2 ** .45, 0)
    a, b, cc, d, e, f, cut = 5.555556, .047996, .244161, .386036, 5.301883, .092819, .011361
    log = np.where(c > cut, cc * np.log10(np.maximum(a * c + b, 1e-6)) + d, e * c + f)
    log = (log - .4135884) * 1.22 + .4135884
    c = np.maximum(np.where(log > e * cut + f, (10 ** ((log - d) / cc) - b) / a, (log - f) / e), 0)
    luma = lambda x: (x @ np.array((.2126729, .7151522, .0721750), np.float32))[..., None]
    g = c ** (1 / 2.2)
    t = np.clip(luma(np.clip(g, 0, 1)) - .15, 0, 1)
    def soft(x, y):
        return np.where(y < .5, 2 * x * y + x * x * (1 - 2 * y), np.sqrt(np.maximum(x, 0)) * (2 * y - 1) + 2 * x * (1 - y))
    g = soft(g, .5 + (np.array((.42, .49, .56), np.float32) - .5) * (1 - t))
    g = soft(g, .5 + (np.array((.54, .50, .45), np.float32) - .5) * t)
    c = np.maximum(g, 0) ** 2.2
    l = luma(c)
    c = np.maximum(l + (c - l) * 1.09, 0)
    curve = lambda x: ((x * (.2 * x + .24 * .29) + .272 * .02) / (x * (.2 * x + .29) + .272 * .3)) - .02 / .3
    w = 1 / curve(5.3)
    c = np.clip(curve(c * w) * w, 0, 1)
    return np.where(c > .0031308, 1.055 * c ** (1 / 2.4) - .055, 12.92 * c)


def main():
    a = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    who = [(w.split(":") + ["A", "walk", "0"][len(w.split(":")) - 1:])[:4] for w in a.who.split(",")]
    s = bpy.context.scene
    for i, (body, outfit, stance, spin) in enumerate(who):
        before = set(bpy.data.objects)
        fbx = os.path.join(a.source, body, f"MS_{body}.fbx")
        bpy.ops.import_scene.fbx(filepath=fbx if os.path.exists(fbx) else os.path.join(ART, body, f"MS_{body}.fbx"), use_anim=False)
        new = [o for o in bpy.data.objects if o not in before]
        arm = next(o for o in new if o.type == "ARMATURE")
        for o in new:
            if o.type == "MESH":
                if o.name.split(".")[0].endswith(f"_LOD{a.lod}"):
                    o.data.materials.clear()
                    o.data.materials.append(material(a, body, outfit))
                else:
                    bpy.data.objects.remove(o)
        bpy.context.view_layer.update()
        pose(arm, stance)
        arm.matrix_world = Matrix.Translation(((i - (len(who) - 1) / 2) * a.spacing, 0, 0)) @ Matrix.Rotation(math.radians(float(spin)), 4, "Z") @ arm.matrix_world
        bpy.context.view_layer.update()
        if i == 0:
            head = arm.matrix_world @ arm.pose.bones["Bip01 Head"].head
    wide = (len(who) - 1) * a.spacing

    w, h = (int(x) for x in a.size.split("x"))
    eyes = {"full": ((0, -3.0 - wide * .55, 1.62), (0, 0, .90), None), "back": ((0, 3.0 + wide * .55, 1.62), (0, 0, .90), None),
            "bust": ((0, -1.5 - wide * .9, 1.62), (0, 0, 1.38), None), "face": (tuple(head + Vector((.0, -.85, .10))), tuple(head + Vector((0, 0, .075))), 24)}
    eye, aim, fov = eyes[a.cam]
    if a.eye:
        eye = tuple(float(v) for v in a.eye.split(","))
    if a.aim:
        aim = tuple(float(v) for v in a.aim.split(","))
    distance = (Vector(eye) - Vector(aim)).length
    if a.fov or fov:
        fov = a.fov or fov
    else:
        fov = math.degrees(2 * math.atan({"bust": .50}.get(a.cam, 1.02) / distance))
    cam = bpy.data.objects.new("C", bpy.data.cameras.new("C"))
    s.collection.objects.link(cam)
    s.camera = cam
    cam.data.sensor_fit, cam.data.angle = "VERTICAL", math.radians(fov)
    cam.location = eye
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = (Vector(aim) - Vector(eye)).to_track_quat("-Z", "Y")
    cam.data.clip_start = .05

    side = 1 if a.cam != "back" else -1
    full = lambda d: 4 * math.pi ** 2 * d * d        # watts that give a white wall at this distance the brightness 1
    if a.light == "studio":
        world((.45, .47, .52), .8, (.05, .05, .055))
        lamp("SPOT", (-2, -3 * side, 3.2), (0, 0, 1.1), full(4.2) * .9, (1, .97, .92), .5, 70)
        lamp("SPOT", (2.6, -1.6 * side, 2.2), (0, 0, 1.1), full(3.4) * .3, (.85, .92, 1), .5, 80)
    else:
        world((.12, .16, .26), .42, (.006, .008, .014))
        surface("AsphaltDamp", (14, 14), (0, 0, 0), (0, 0, 0), 2.5)
        surface("PlasterOchre", (14, 5), (0, 3.4 * side, 2.5), (math.pi / 2, 0, 0 if side > 0 else math.pi), 3)
        # The sodium lamp of the alley, high up and to one side, and the cold light of a shop behind.
        lamp("SPOT", (-1.7, -1.25 * side, 4.7), (0, .15 * side, .7), full(4.0) * (1.05 if a.light == "alley" else .35), SODIUM, .10, 130, .8)
        lamp("SPOT", (2.4, 2.2 * side, 2.7), (0, 0, 1.2), full(3.2) * .42, (.60, .80, 1), .25, 90, .8)
        # The torch on the gun of the player, from beside the lens.
        t = Vector(eye) + Vector((.10, .02, -.12))
        near = max((t - Vector(aim)).length, .5)
        lamp("SPOT", t, aim, full(near) * (.16 if a.light == "alley" else .75) * (.55 if near < 1.6 else 1), (1, .94, .84), .03, 58, .75)

    s.render.resolution_x, s.render.resolution_y = w, h
    if a.engine == "cycles":
        s.render.engine = "CYCLES"
        s.cycles.device, s.cycles.samples, s.cycles.use_denoising = "CPU", a.samples, True
        s.cycles.max_bounces, s.render.threads_mode, s.render.threads = 3, "FIXED", 8
    else:
        s.render.engine = "BLENDER_EEVEE_NEXT"
        s.eevee.taa_render_samples = a.samples
        s.eevee.use_shadows, s.eevee.use_raytracing = True, False
    s.view_settings.view_transform = "Raw"
    s.render.image_settings.file_format, s.render.image_settings.color_depth = "OPEN_EXR", "16"
    s.render.image_settings.color_mode = "RGB"
    raw = os.path.splitext(os.path.abspath(a.out))[0] + ".exr"
    s.render.filepath = raw
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(raw)
    im.colorspace_settings.name = "Non-Color"
    px = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    px[..., :3] = grade(px[..., :3])
    out = bpy.data.images.new("out", w, h, alpha=False)
    out.colorspace_settings.name = "sRGB"
    out.pixels.foreach_set(px.ravel())
    out.file_format = "PNG" if a.out.endswith("png") else "JPEG"
    out.filepath_raw = os.path.abspath(a.out)
    out.save(quality=93) if a.out.endswith("jpg") else out.save()
    os.remove(raw)
    print("LOOK", a.out, "eye", eye, "aim", aim, "fov", round(fov, 1))


if __name__ == "__main__":
    main()
