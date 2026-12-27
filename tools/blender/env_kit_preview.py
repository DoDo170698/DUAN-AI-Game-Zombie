"""Renders the exported kit files (not the builder scene) with the kit's own materials.

    tools\\blender.cmd -b --factory-startup --python tools\\blender\\env_kit_preview.py -- pieces [filter ...]
    ... -- scene            two night views put together only from kit pieces, at LevelBuilder positions
    ... -- materials        every tiling material on a lit panel
Output: .tmp/asset-staging/processed/previews/environment/ (pieces/ holds one image per piece; env_sheet.py joins them).
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ENV = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "environment")
OUT = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "previews", "environment")
KIT = json.load(open(os.path.join(ENV, "kit.json"), encoding="utf-8"))
args = sys.argv[sys.argv.index("--") + 1:]


def srgb(h):
    c = [int(h.lstrip("#")[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1]


def material(name, glow=1.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    if m.get("done"):
        return m
    m["done"] = 1
    d = KIT["materials"][name]
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    def tex(f, color):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(ENV, "Materials", f), check_existing=True)
        n.image.colorspace_settings.name = "sRGB" if color else "Non-Color"
        return n
    if "baseMap" in d:
        t = tex(d["baseMap"], True); nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
        mos = tex(d["maskMap"], False); sep = nt.nodes.new("ShaderNodeSeparateColor"); inv = nt.nodes.new("ShaderNodeMath")
        mos.image.alpha_mode = "CHANNEL_PACKED"
        inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1
        nt.links.new(mos.outputs["Color"], sep.inputs["Color"]); nt.links.new(sep.outputs["Red"], b.inputs["Metallic"])
        nt.links.new(mos.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
        n = tex(d["normalMap"], False); nm = nt.nodes.new("ShaderNodeNormalMap"); nm.uv_map = "UVMap"
        nt.links.new(n.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
        if "alphaClip" in d:
            c = nt.nodes.new("ShaderNodeMath"); c.operation = "GREATER_THAN"; c.inputs[1].default_value = 0.5
            nt.links.new(t.outputs["Alpha"], c.inputs[0]); nt.links.new(c.outputs[0], b.inputs["Alpha"])
    if "emissionMap" in d:
        e = tex(d["emissionMap"], True); nt.links.new(e.outputs["Color"], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = d["emissionIntensity"] * glow
    if "emissionColor" in d:
        b.inputs["Base Color"].default_value = srgb(d["baseColor"]); b.inputs["Emission Color"].default_value = srgb(d["emissionColor"]); b.inputs["Emission Strength"].default_value = d["emissionIntensity"] * glow
    return m


_cache = {}


def mesh_of(name):
    """LOD 0 mesh of a piece, read back from its FBX, in Blender space with transforms applied."""
    if name not in _cache:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(ENV, KIT["pieces"][name]["file"]), use_anim=False)
        new = [o for o in bpy.data.objects if o not in before]
        bpy.context.view_layer.update()
        ob = next(o for o in new if o.type == "MESH" and (o.name.endswith("_LOD0") or "_LOD" not in o.name))
        me = ob.data.copy(); me.transform(ob.matrix_world)
        for o in new:
            bpy.data.objects.remove(o)
        _cache[name] = me
    return _cache[name]


def put(name, x=0, y=0, z=0, yaw=0, swap=None, scale=(1, 1, 1)):
    """Blender coordinates. Yaw 0 keeps the front at -Y."""
    me = mesh_of(name)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Diagonal((*scale, 1))
    for i, s in enumerate(ob.material_slots):
        base = me.materials[i].name.split(".")[0]
        s.link = "OBJECT"
        s.material = material((swap or {}).get(base, base))
    return ob


def setup(w, h, exposure=0.0, samples=32):
    s = bpy.context.scene
    s.render.engine = "BLENDER_EEVEE_NEXT"
    s.eevee.taa_render_samples = samples
    s.eevee.use_raytracing = True
    s.render.resolution_x, s.render.resolution_y = w, h
    s.view_settings.view_transform = "AgX"; s.view_settings.exposure = exposure
    s.render.image_settings.file_format = "PNG"
    s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True
    return s


def world(color, strength):
    b = bpy.context.scene.world.node_tree.nodes["Background"]
    b.inputs[0].default_value = color; b.inputs[1].default_value = strength


def light(kind, loc, energy, color=(1, 1, 1), size=0.3, rot=None, target=None, shadow=True):
    d = bpy.data.lights.new("l", kind); d.energy = energy; d.color = color[:3]; d.use_shadow = shadow
    if kind == "AREA":
        d.size = size
    elif kind != "SUN":
        d.shadow_soft_size = size
    if kind == "SPOT":
        d.spot_size = math.radians(130); d.spot_blend = 0.6
    o = bpy.data.objects.new("l", d); bpy.context.scene.collection.objects.link(o); o.location = loc
    if target:
        o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


def camera(loc, target, fov=60, ortho=None):
    d = bpy.data.cameras.new("c"); d.angle = math.radians(fov); d.clip_end = 300
    o = bpy.data.objects.new("c", d); bpy.context.scene.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = o
    return o


def shoot(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def pieces(filters):
    setup(560, 460, 0.2, 24)
    world((0.35, 0.38, 0.42, 1), 0.7)
    floor = bpy.data.meshes.new("floor"); floor.from_pydata([(-30, -30, -0.002), (30, -30, -0.002), (30, 30, -0.002), (-30, 30, -0.002)], [], [(0, 1, 2, 3)])
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.09, 0.09, 0.095, 1); floor.materials.append(fm)
    fo = bpy.data.objects.new("floor", floor); bpy.context.scene.collection.objects.link(fo)
    sun = light("SUN", (0, 0, 10), 3.2, (1, 0.93, 0.84)); sun.rotation_euler = (math.radians(48), 0, math.radians(-35))
    for name in KIT["pieces"]:
        if filters and not any(f.lower() in name.lower() for f in filters):
            continue
        ob = put(name)
        pts = [ob.matrix_world @ v.co for v in ob.data.vertices]
        lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
        fo.location.z = min(lo.z, 0) if KIT["pieces"][name]["group"] not in ("nền",) else -0.2
        c, r = (lo + hi) / 2, (hi - lo).length / 2
        d = Vector((-0.55, -1, 0.42)) if name != "Ceiling_4m" else Vector((-0.4, -1, -0.7))
        if name == "Ceiling_4m":
            fo.location.z = -30
        cam = camera(c + d.normalized() * r / math.sin(math.radians(17)) * 0.98, c, 34)
        shoot(os.path.join(OUT, "pieces", name + ".png"))
        bpy.data.objects.remove(cam); bpy.data.objects.remove(ob)
        print("SHOT", name, flush=True)


def scene_():
    """Alley B3 up to gate 1, then the south of the market: same coordinates as LevelBuilder (x east, z north -> y)."""
    s = setup(1600, 900, 0.9, 48)
    world((0.035, 0.055, 0.085, 1), 0.55)
    S = lambda **k: {"M_Env_" + a: "M_Env_" + b for a, b in k.items()}
    # West wall of B3 is at x = 25 (front to +X: yaw 90), east wall at x = 29 (front to -X: yaw -90).
    west = [("Facade_Shutter_4m", None), ("Facade_House_4m", None), ("Wall_Detail_4m", S(PlasterOchre="PlasterCement")), ("Facade_Louvre_4m", None), ("Facade_Accordion_4m", S(PlasterCream="PlasterTeal"))]
    east = [("Facade_Louvre_4m", S(PlasterOchre="PlasterCream")), ("Facade_Shutter_4m", S(PlasterOchre="PlasterTeal", ShutterGrey="ShutterBlue")), ("Facade_Accordion_4m", S(PlasterCream="PlasterOchre")), ("Wall_Brick_4m", None), ("Facade_House_4m", S(PlasterTeal="PlasterCream"))]
    ups = ["Upper_Balcony_4m", "Upper_Window_4m", "Upper_Parapet_4m", "Upper_Balcony_4m", "Upper_Window_4m"]
    for i in range(5):
        y = 42 + i * 4
        put(west[i][0], 25, y, 0, 90, west[i][1]); put(east[i][0], 29, y, 0, -90, east[i][1])
        put(ups[i], 25, y, 4, 90, S(PlasterOchre="PlasterCream")); put(ups[(i + 2) % 5], 29, y, 4, -90, S(PlasterTeal="PlasterOchre", PlasterOchre="PlasterTeal"))
    for y in range(40, 62, 4):
        put("Ground_Asphalt_4m", 27, y + 0, 0)
    put("Gate_Leaf_4m", 27, 60, 0); put("Frame_Gate_4m", 27, 60, 0); put("Sign_Wide_ChoBenSuong", 27, 59.85, 3.75, 0, None, (0.8, 1, 0.8)); put("Gate_Switch", 25.15, 58, 1.2, 90)
    for y in (44, 46, 48, 50, 52, 54, 56, 58):
        put("Gutter_2m", 28.55, y, 0.0, 90)
    put("Sign_Wide_TapHoa", 25.15, 42, 3.45, 90); put("Sign_Wide_CaPhe", 28.85, 46, 3.45, -90); put("Sign_Tall_Pho", 25.15, 52, 4.4, 90); put("Sign_Tall_NhaTro", 28.85, 50, 4.6, -90)
    put("Awning_Tarp_3m", 28.85, 50.4, 2.95, -90); put("Awning_Tin_3m", 25.15, 54, 3.25, 90)
    put("Aircon_Outdoor", 28.85, 54.6, 3.1, -90); put("Aircon_Outdoor", 25.15, 48.6, 3.0, 90)
    put("Motorbike_Covered", 25.75, 50.2, 0, 86); put("Motorbike_Street", 28.2, 47.0, 0, 98)
    put("Table_Folding", 28.2, 51, 0, 20)
    for x, y, c, a in ((27.7, 50.7, "Red", 10), (28.3, 50.3, "Blue", 40), (27.8, 51.5, "Red", 75), (28.5, 51.6, "Green", 5)):
        put("Stool_" + c, x, y, 0, a)
    put("Trash_Pile", 25.55, 46.6, 0, 90); put("Potted_Plant", 25.4, 44.3, 0, 90); put("Crate_Bottle", 28.6, 48.5, 0, 80); put("Gas_Cylinder", 28.6, 48.9, 0); put("Shrine", 28.55, 53, 0, -90)
    put("Debris_Paper", 26.4, 47, 0.003); put("Debris_Paper", 27.4, 54, 0.003, 70)
    put("Pole_Electric", 25.5, 48.1, 0, 90); put("Lamp_Street", 25.62, 48.1, 6.7, 90)
    put("Cable_Span_12m", 25.7, 54, 8.1, 90); put("Cable_Span_12m", 25.75, 54.1, 6.1, 90); put("Cable_Span_4m", 27.3, 49.5, 5.9, 25); put("Cable_Wall_2m", 25.15, 56.5, 3.4, 90)
    put("Lamp_Tube", 28.85, 47.6, 2.75, -90)
    sod = srgb("#FFA64D"); flu = srgb("#CFE8DC")
    light("SPOT", (26.95, 48.1, 6.95), 900, sod, 0.12, target=(27, 48.1, 0)); light("AREA", (28.6, 47.6, 2.7), 28, flu, 0.8, target=(27, 47.6, 0.5))
    light("POINT", (28.3, 53, 0.35), 3, srgb("#FF5A3C"), 0.05); light("AREA", (27, 59.2, 3.4), 40, srgb("#CFE8DC"), 1.5, target=(27, 57.5, 0)); light("POINT", (28.3, 46, 3.4), 12, srgb("#E0457B"), 0.4)
    moon = light("SUN", (0, 0, 20), 0.12, (0.55, 0.7, 1)); moon.rotation_euler = (math.radians(35), 0, math.radians(40))
    camera((27.1, 40.6, 1.65), (27.05, 58, 1.75), 74)
    shoot(os.path.join(OUT, "scene_alley_B3.png")); print("SHOT alley", flush=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)

    # Market, south part, looking north-east from the gate.
    for i in range(8):
        for j in range(5):
            put("Ground_Concrete_4m", 7 + i * 4 + 4, 62 + j * 4, 0)
    kinds = ["Stall_Vegetable", "Stall_Closed", "Stall_Meat", "Stall_Cloth", "Stall_Dry", "Stall_Closed", "Stall_Cloth", "Stall_Vegetable", "Stall_Dry", "Stall_Closed", "Stall_Meat", "Stall_Vegetable"]
    tarp = ["TarpBlue", "TarpGreen", "TarpStripe", "TarpOrange"]
    n = 0
    for y in (68, 75):
        for x in (12, 18.5, 25, 31.5, 38):
            k = kinds[n % len(kinds)]; t = tarp[(n * 7) % 4]
            put(k, x, y, 0, 0 if n % 2 == 0 else 180, S(TarpBlue=t, TarpStripe=tarp[(n + 1) % 4], TarpOrange=tarp[(n + 2) % 4]))
            if k != "Stall_Closed" and n % 3 != 1:
                put("Canopy_Tarp_4m", x, y, 0, 0, S(TarpBlue=tarp[(n * 3 + 2) % 4]))
                put("Lamp_Bulb", x + 0.4, y - 0.2, 2.72); light("POINT", (x + 0.4, y - 0.2, 2.14), 130, srgb("#FFC98A"), 0.06)
            n += 1
    for x in (22, 41):
        put("Column_0p8m", x, 71.5, 0)
    put("Shelf_Market", 15, 78.5, 0)
    for x in range(8, 42, 4):
        put(["Wall_Tile_4m", "Facade_Shutter_4m", "Wall_Tile_4m", "Facade_Accordion_4m"][(x // 4) % 4], x, 82, 0, 0)
        put(["Upper_Window_4m", "Upper_Balcony_4m"][(x // 4) % 2], x, 82, 4, 0, S(PlasterOchre="PlasterTeal"))
    for x in range(8, 42, 4):
        for y in (73, 77.2):
            put("Roof_Tin_4m", x, y, 4.6 + (y - 73) * 0.21, 0) if x > 20 else None
    put("BanhMi_Cart", 27.6, 64.2, 0, 25); put("Basket_Tomato", 23.4, 67.0, 0); put("Basket_Greens", 24.0, 66.8, 0, 40); put("Basket_Chayote", 24.6, 67.0, 0); put("Bucket_Set", 20.6, 67.2, 0, 30)
    put("Foam_Box", 29.6, 67.4, 0, 12); put("Fish_Tray", 29.6, 67.4, 0.355); put("Crate_Open", 30.2, 66.9, 0, -20); put("Umbrella_Market", 33.5, 64.6, 0); put("Table_Folding", 33.5, 63.8, 0); put("Stool_Red", 33, 63.4, 0); put("Stool_Red", 34.1, 63.3, 0, 30); put("Chair_Plastic", 34.6, 64.4, 0, 60)
    put("Sack_Rice", 26.9, 67.6, 0, 70); put("Trash_Bin", 21.3, 70.9, 0, 20); put("Trash_Bag", 21.2, 70.2, 0, 60); put("Tricycle_Cargo", 21.0, 64.6, 0, 24); put("Debris_Paper", 25.5, 65, 0.003); put("Cardboard_Box", 30.9, 67.3, 0, 40)
    put("Sign_Wide_VaiVoc", 32, 81.85, 3.6)
    light("SPOT", (21, 61.5, 6.5), 1500, sod, 0.15, target=(24, 66, 0))
    light("AREA", (28, 80.5, 3.3), 200, flu, 3, target=(28, 76, 0))
    moon = light("SUN", (0, 0, 20), 0.15, (0.55, 0.7, 1)); moon.rotation_euler = (math.radians(35), 0, math.radians(40))
    camera((24.6, 60.6, 1.65), (27.6, 72, 1.35), 74)
    shoot(os.path.join(OUT, "scene_market_C.png")); print("SHOT market", flush=True)


def materials():
    setup(1500, 1200, 0.0, 32); world((0.35, 0.38, 0.42, 1), 0.5)
    names = [n for n, d in KIT["materials"].items() if d["kind"] == "lát"]
    for i, n in enumerate(names):
        cx, cy = (i % 6) * 2.1, -(i // 6) * 2.1
        t = KIT["materials"][n]["metresPerTile"]
        me = bpy.data.meshes.new(n); me.from_pydata([(cx, cy, 0), (cx + 2, cy, 0), (cx + 2, cy + 2, 0), (cx, cy + 2, 0)], [], [(0, 1, 2, 3)])
        uv = me.uv_layers.new(name="UVMap").data
        for k, q in enumerate(((0, 0), (2 / t, 0), (2 / t, 2 / t), (0, 2 / t))):
            uv[k].uv = q
        me.materials.append(material(n)); bpy.context.scene.collection.objects.link(bpy.data.objects.new(n, me))
    rows = -(-len(names) // 6)
    light("SUN", (0, 0, 10), 3, (1, 0.94, 0.86)).rotation_euler = (math.radians(55), 0, math.radians(-30))
    c = camera((6.25, 2 - rows * 2.1 / 2, 20), (6.25, 2 - rows * 2.1 / 2, 0)); c.data.type = "ORTHO"; c.data.ortho_scale = 13; c.rotation_euler = (0, 0, 0)
    shoot(os.path.join(OUT, "materials.png")); print("SHOT materials", names)


bpy.ops.wm.read_factory_settings(use_empty=True)
{"pieces": lambda: pieces(args[1:]), "scene": scene_, "materials": materials}[args[0]]()
