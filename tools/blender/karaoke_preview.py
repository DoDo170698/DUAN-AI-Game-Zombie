"""Pictures of the karaoke house as karaoke_layout.py puts it together, with the lamps the game bakes. Cycles on the processor.

    blender -b --factory-startup --python tools/blender/karaoke_preview.py -- <out folder> <width> <samples> <shot> ...

A shot is a name from SHOTS or "x,y,z,yaw,pitch,fov" in metres of the stage, yaw as in Unity. The pieces are built in memory
(finest level); whatever stands in the layout but is not built yet is named and left out.
"""
import json
import math
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector

import karaoke_lib as KL
from karaoke_lib import K, L, M, S
import karaoke_house  # noqa: F401  registers its pieces
import karaoke_front  # noqa: F401
try:
    import karaoke_props  # noqa: F401
except ImportError as e:
    print("KHONG CO", e)
import karaoke_layout as Y

args = sys.argv[sys.argv.index("--") + 1:]
OUT, WIDTH, SAMPLES, WANTED = args[0], int(args[1]), int(args[2]), args[3:]
ROOT = L.ROOT
SURFACES = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Textures", "Surfaces")
HQ = os.path.join(ROOT, ".tmp", "v07", "asset", "out", "Assets", "GameZombie", "Art")
STAGE = os.path.join(ROOT, ".tmp", "asset-work", "stage")
KIT_DIR = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "environment")

# x, y, z, yaw, pitch, fov (across); then the zones that are worth drawing
SHOTS = {
    "R1": (-5.75, 1.62, 21.9, 218, 4, 84, "R1 C1 R2"), "R1b": (-11.2, 1.62, 21.7, 128, 4, 84, "R1 C1 R2"), "R2": (-5.9, 1.62, 29.0, 222, 4, 84, "R2 R1 C1 T"), "R2b": (-11.0, 1.62, 23.2, 40, 4, 84, "R2 R1 C1 T"),
    "R3": (4.4, 1.62, 21.9, 218, 5, 84, "R3 C1 R4 W"), "R3b": (-1.4, 1.62, 15.7, 40, 4, 84, "R3 C1 R4 W"), "R4": (-1.4, 1.62, 23.2, 58, 3, 84, "R4 C1 R3 S"), "R4b": (8.1, 1.62, 28.4, 245, 3, 84, "R4 C1 R3 S"),
    "R5": (1.5, 1.62, 39.0, 222, 5, 84, "R5 C3 R6"), "R5b": (-4.0, 1.62, 38.9, 135, 6, 84, "R5 C3 R6"), "R6": (1.5, 1.62, 40.2, 318, 4, 84, "R6 C3 R5 K"), "R7": (5.9, 1.62, 39.0, 130, 5, 84, "R7 C3 R8"), "R7b": (11.4, 1.62, 38.9, 228, 5, 84, "R7 C3 R8"), "R8": (5.9, 1.62, 40.2, 48, 4, 84, "R8 C3 R7"),
    "L": (2.4, 1.62, 7.6, 322, 2, 84, "L C1 O M G0"), "Lb": (-7.3, 1.62, 14.4, 128, 4, 84, "L C1 O M G0"), "C1": (-3.65, 1.62, 15.3, 0, 1, 78, "C1 R1 R2 R3 R4 C2 L"), "C2": (-4.8, 1.62, 31.65, 90, 1, 78, "C2 C1 C3 T S"), "C3": (3.65, 1.62, 33.6, 0, 1, 78, "C3 C2 R5 R6 R7 R8 B"),
    "O": (-8.5, 1.62, 14.4, 215, 5, 84, "O L"), "M": (5.6, 1.62, 14.2, 132, 4, 84, "M L S G0"), "W": (8.2, 1.62, 21.9, 205, 5, 84, "W R3 S"), "S": (10.35, 1.62, 15.6, 0, 2, 78, "S M W R4 C2"), "T": (-6.2, 1.62, 30.7, 325, 3, 84, "T R2 C2 K"),
    "K": (-6.0, 1.62, 43.8, 330, 4, 84, "K T R6 B"), "B": (4.6, 1.62, 46.7, 315, 4, 84, "B C3 K Y G9"), "Y": (6.0, 1.62, 52.2, 130, 5, 84, "Y B"),
    "FACADE": (-7.5, 1.62, 0.7, 28, -14, 82, "G0 L M O"), "FACADE2": (13.5, 1.62, 1.2, 305, -10, 82, "G0 L M O"), "BACK": (4.5, 1.62, 59.0, 215, -4, 82, "G9 B K Y"),
}


def srgb(h):
    c = [int(h.lstrip("#")[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1]


def flat(p):
    return Vector((-p[0], -p[2], p[1]))                    # Unity to Blender


# --- materials --------------------------------------------------------------------------------------------

def find(name):
    for d in (os.path.join(KL.WORK, "tex"), SURFACES, os.path.join(HQ, "Textures", "HQ"), os.path.join(STAGE, "k01"), os.path.join(STAGE, "street"), os.path.join(KIT_DIR, "Materials")):
        if os.path.exists(os.path.join(d, name)):
            return os.path.join(d, name)
    raise FileNotFoundError(name)


def entries():
    out = {m["name"]: m for m in M.table()}
    for f in ("EnvKit.json", "EnvKit_K01.json", "EnvKit_Street.json"):
        for m in json.load(open(os.path.join(ROOT, "Assets", "GameZombie", "Art", "Environment", f), encoding="utf-8"))["materials"]:
            out.setdefault(m["name"], m)
    path = os.path.join(HQ, "Environment", "EnvKit_HQ.json")
    if os.path.exists(path):
        for m in json.load(open(path, encoding="utf-8"))["materials"]:
            out.setdefault(m["name"], m)
    return out


TABLE = entries()


def fill(name):
    m = L.material(name)
    if m.get("done"):
        return m
    m["done"] = 1; m.use_nodes = True; m.use_backface_culling = True
    d = TABLE.get("M_Env_" + name)
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if d is None:
        print("KHONG CO VAT LIEU", name); b.inputs["Base Color"].default_value = (1, 0, 1, 1); return m
    if d["kind"] == "glass":
        b.inputs["Base Color"].default_value = (0.8, 0.9, 0.9, 1); b.inputs["Alpha"].default_value = 0.12; b.inputs["Roughness"].default_value = 0.04; return m
    def tex(f, colour):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(find(f), check_existing=True); n.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; n.image.alpha_mode = "CHANNEL_PACKED"; return n
    if d["baseMap"]:
        t = tex(d["baseMap"], True); out = t.outputs[0]
        if d["baseColor"]:
            x = nt.nodes.new("ShaderNodeMix"); x.data_type = "RGBA"; x.blend_type = "MULTIPLY"; x.inputs[0].default_value = 1; x.inputs[7].default_value = srgb(d["baseColor"][:7]); nt.links.new(out, x.inputs[6]); out = x.outputs[2]
        nt.links.new(out, b.inputs["Base Color"])
        if d["alphaClip"]:
            c = nt.nodes.new("ShaderNodeMath"); c.operation = "GREATER_THAN"; c.inputs[1].default_value = d["alphaClip"]; nt.links.new(t.outputs["Alpha"], c.inputs[0]); nt.links.new(c.outputs[0], b.inputs["Alpha"]); m.use_backface_culling = False
    elif d["baseColor"]:
        b.inputs["Base Color"].default_value = srgb(d["baseColor"][:7])
    if d["maskMap"]:
        mos = tex(d["maskMap"], False); sep = nt.nodes.new("ShaderNodeSeparateColor"); inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1
        nt.links.new(mos.outputs[0], sep.inputs[0]); nt.links.new(sep.outputs[0], b.inputs["Metallic"]); nt.links.new(mos.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    if d["normalMap"]:
        n = tex(d["normalMap"], False); nm = nt.nodes.new("ShaderNodeNormalMap"); nm.uv_map = "UVMap"; nt.links.new(n.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    if d["emissionMap"]:
        e = tex(d["emissionMap"], True); nt.links.new(e.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = d["emissionIntensity"]
    elif d["emissionColor"]:
        b.inputs["Emission Color"].default_value = srgb(d["emissionColor"][:7]); b.inputs["Emission Strength"].default_value = d["emissionIntensity"]
    m.cycles.emission_sampling = "NONE"                    # the lamps of the layout give the light, as in the bake
    return m


# --- pieces ------------------------------------------------------------------------------------------------

_mesh, _kit, _missing = {}, {}, set()


def built(name):
    if name not in _mesh:
        out = []
        for suffix, spec in S.PIECES[name][0]().items():
            fn, opt = spec if isinstance(spec, tuple) else (spec, {})
            P = L.Piece(name + suffix, 0, __import__("zlib").crc32((name + suffix).encode())); fn(P)
            o = P.to_object(name + suffix); out.append((suffix, o.data, opt.get("offset", (0, 0, 0)))); bpy.data.objects.remove(o)
        _mesh[name] = out
    return _mesh[name]


def kit_index():
    if not _kit:
        base = json.load(open(os.path.join(KIT_DIR, "kit.json"), encoding="utf-8"))["pieces"]
        for n, p in base.items():
            _kit[n] = [("", os.path.join(KIT_DIR, p["file"]), (0, 0, 0))]
        for folder in ("k01", "street"):
            for n, p in json.load(open(os.path.join(STAGE, folder, folder + ".json"), encoding="utf-8"))["pieces"].items():
                _kit[n] = [(k, os.path.join(STAGE, folder, e["file"]), flat(e["localPosition"])) for k, e in p["parts"].items()]
        path = os.path.join(HQ, "Environment", "EnvKit_HQ.json")
        if os.path.exists(path):
            for p in json.load(open(path, encoding="utf-8"))["pieces"]:
                _kit.setdefault(p["of"] or p["name"], []).append((p["name"], os.path.join(HQ, "Environment", "HQ", os.path.basename(p["path"])), flat(p["offset"]) if p["of"] else (0, 0, 0)))
    return _kit


def imported(name):
    if name not in _mesh:
        out = []
        for part, path, off in kit_index()[name]:
            before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path, use_anim=False); bpy.context.view_layer.update()
            new = [o for o in bpy.data.objects if o not in before]; o = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name)[0]
            me = o.data.copy(); me.transform(o.matrix_world); out.append((part, me, off))
            for q in new:
                bpy.data.objects.remove(q)
        _mesh[name] = out
    return _mesh[name]


def meshes(name):
    if name in S.PIECES:
        return built(name)
    if name in kit_index():
        return imported(name)
    if name not in _missing:
        _missing.add(name); print("BO QUA", name)
    return []


def place(p):
    for part, me, off in meshes(p["piece"]):
        o = bpy.data.objects.new(p["piece"] + part, me); bpy.context.scene.collection.objects.link(o)
        turn = Matrix.Rotation(math.radians(-p["yaw"]), 4, "Z") @ Matrix.Rotation(math.radians(p["tilt"]), 4, "X") @ Matrix.Rotation(math.radians(p["roll"]), 4, "Y")
        s = p["scale"]; o.matrix_world = Matrix.Translation(flat((p["x"], p["y"], p["z"]))) @ turn @ (Matrix.Diagonal((*s, 1)) if hasattr(s, "__len__") else Matrix.Scale(s, 4)) @ Matrix.Translation(off)
        for i, slot in enumerate(o.material_slots):
            n = me.materials[i].name.split(".")[0].replace("M_Env_", ""); slot.link = "OBJECT"; slot.material = fill(p["swap"].get(n, n))
        if part.endswith("_Glass"):
            o.visible_shadow = False


def stain(k):
    f = k["material"]; f = "T_Env_%s_BC.png" % f; path = os.path.join(KL.WORK, "tex", f); path = path if os.path.exists(path) else os.path.join(ROOT, "Assets", "GameZombie", "Art", "Textures", "Decals", f)
    m = bpy.data.materials.get(f)
    if m is None:
        m = bpy.data.materials.new(f); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(path, check_existing=True); n.image.alpha_mode = "CHANNEL_PACKED"
        nt.links.new(n.outputs[0], b.inputs["Base Color"]); nt.links.new(n.outputs[1], b.inputs["Alpha"]); b.inputs["Roughness"].default_value = 0.45
    y, p, r = (math.radians(k[a]) for a in ("yaw", "pitch", "turn")); fwd = Vector((math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p))); right = Vector((math.cos(y), 0, -math.sin(y))); up = Vector((math.sin(y) * math.sin(p), math.cos(p), math.cos(y) * math.sin(p)))
    right, up = right * math.cos(r) + up * math.sin(r), up * math.cos(r) - right * math.sin(r); c = Vector((k["x"], k["y"], k["z"])) - fwd * (0.004 if k["pitch"] else 0.056)
    q = [flat(c + right * (sx * k["w"] / 2) + up * (sy * k["h"] / 2)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    me = bpy.data.meshes.new("k"); me.from_pydata(q, [], [[0, 1, 2, 3]]); uv = me.uv_layers.new(name="UVMap")
    for i, w in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))):
        uv.data[i].uv = w
    me.materials.append(m); o = bpy.data.objects.new("k", me); bpy.context.scene.collection.objects.link(o); o.visible_shadow = False


def lit(l):
    c = srgb(l["colour"])[:3]
    if l["kind"] == "rect":
        d = bpy.data.lights.new("l", "AREA"); d.shape = "RECTANGLE"; d.size, d.size_y = l["w"], l["h"]; d.energy = l["value"] * math.pi * l["w"] * l["h"]
    else:
        d = bpy.data.lights.new("l", "SPOT" if l["kind"] == "spot" else "POINT"); d.energy = l["value"] * 39.5; d.shadow_soft_size = 0.05
        if l["kind"] == "spot":
            d.spot_size = math.radians(l["angle"]); d.spot_blend = 0.5
    d.color = c; o = bpy.data.objects.new("l", d); bpy.context.scene.collection.objects.link(o)
    y, p = math.radians(l["yaw"]), math.radians(l["pitch"])
    f = flat((math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p))); r = flat((math.cos(y), 0, -math.sin(y))); u = flat((math.sin(y) * math.sin(p), math.cos(p), math.cos(y) * math.sin(p)))
    o.matrix_world = Matrix.Translation(flat((l["x"], l["y"], l["z"]))) @ Matrix((r, u, -f)).transposed().to_4x4()


def main():
    for shot in WANTED:
        t0 = time.time(); bpy.ops.wm.read_factory_settings(use_empty=True); _mesh.clear(); KL._font.clear(); KL._shape.clear(); KL._lines.clear()
        x, y, z, yaw, pitch, fov, zones = SHOTS[shot] if shot in SHOTS else (*map(float, shot.split(",")), "")
        zones = set(zones.split())
        s = bpy.context.scene; s.render.engine = "CYCLES"; s.cycles.device = "CPU"; s.cycles.samples = SAMPLES; s.cycles.use_denoising = True; s.cycles.denoiser = "OPENIMAGEDENOISE"; s.cycles.max_bounces = 5; s.cycles.diffuse_bounces = 3; s.cycles.glossy_bounces = 3
        s.cycles.sample_clamp_indirect = 6; s.cycles.adaptive_threshold = 0.03; s.cycles.caustics_reflective = s.cycles.caustics_refractive = False
        s.render.threads_mode = "FIXED"; s.render.threads = 10; s.render.resolution_x, s.render.resolution_y = WIDTH, int(WIDTH * 9 / 16)
        s.view_settings.view_transform = "Khronos PBR Neutral"; s.view_settings.exposure = float(os.environ.get("KR_EXPOSURE", 0)); s.render.image_settings.file_format = "PNG"
        w = s.world = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.05, 0.09, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.25
        n = 0
        for p in Y.PLACES:
            if not zones or p["zone"] in zones:
                place(p); n += 1
        for k in Y.MARKS:
            if not zones or k["zone"] in zones:
                stain(k)
        lamps = [l for l in Y.LIGHTS if not zones or l["zone"] in zones]
        for l in lamps:
            lit(l)
        c = bpy.data.cameras.new("c"); c.angle = math.radians(fov); c.clip_start = 0.03; o = bpy.data.objects.new("c", c); s.collection.objects.link(o); s.camera = o
        a, b = math.radians(yaw), math.radians(pitch); o.location = flat((x, y, z)); o.rotation_euler = flat((math.sin(a) * math.cos(b), -math.sin(b), math.cos(a) * math.cos(b))).to_track_quat("-Z", "Y").to_euler()
        tris = sum(len(o.data.polygons) for o in s.objects if o.type == "MESH")
        t1 = time.time(); s.render.filepath = os.path.join(OUT, "%s.png" % (shot if shot in SHOTS else "tay")); bpy.ops.render.render(write_still=True)
        print("ANH %s: %d mon, %d den, %d tam giac, dung %.0f s, ve %.0f s" % (shot, n, len(lamps), tris, t1 - t0, time.time() - t1), flush=True)


main()
