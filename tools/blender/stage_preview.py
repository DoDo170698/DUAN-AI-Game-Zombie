"""Pictures of the stage props, read back from their FBX files together with pieces of the existing kit.

    tools\\blender.cmd -b --factory-startup --python tools\\blender\\stage_preview.py -- corner [width] | sheet [filter ...] | <function> ...
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[sys.argv.index("--") + 1:]
src = open(os.path.join(HERE, "env_kit_preview.py"), encoding="utf-8").read().split("bpy.ops.wm.read_factory_settings")[0]
G = {"__file__": os.path.join(HERE, "env_kit_preview.py"), "__name__": "kit"}
exec(compile(src, G["__file__"], "exec"), G)
put, light, world, setup, camera, shoot, kit_material = (G[k] for k in ("put", "light", "world", "setup", "camera", "shoot", "material"))
STAGE = os.path.join(G["ROOT"], ".tmp", "asset-work", "stage")
SETS = {"K01": "k01", "Street": "street"}


def own_material(name):
    m = bpy.data.materials.get("own_" + name)
    if m:
        return m
    m = bpy.data.materials.new("own_" + name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if name.endswith("GlassClear"):
        b.inputs["Base Color"].default_value = (0.8, 0.9, 0.9, 1); b.inputs["Alpha"].default_value = 0.1; b.inputs["Roughness"].default_value = 0.04; m.surface_render_method = "BLENDED"
        return m
    base = name.replace("M_Env_", "").replace("Glow", ""); folder = os.path.join(STAGE, SETS[base])
    def tex(k, colour):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(folder, "T_Env_%s_%s.png" % (base, k)), check_existing=True); n.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; n.image.alpha_mode = "CHANNEL_PACKED"; return n
    t = tex("BC", True); nt.links.new(t.outputs[0], b.inputs["Base Color"])
    if "Glow" in name:
        nt.links.new(t.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = 3.2; return m
    mos = tex("MOS", False); sep = nt.nodes.new("ShaderNodeSeparateColor"); inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1
    nt.links.new(mos.outputs[0], sep.inputs[0]); nt.links.new(sep.outputs[0], b.inputs["Metallic"]); nt.links.new(mos.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    n = tex("N", False); nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    return m


_own = {}


def own(name, x=0, y=0, z=0, yaw=0, lod=0, folder="k01", shift=None):
    """All parts of one of our pieces at Blender coordinates; yaw 0 keeps the front at -Y. shift: {part: (dx, dy, dz)}."""
    data = json.load(open(os.path.join(STAGE, folder, folder + ".json"), encoding="utf-8"))["pieces"][name]
    made = []
    for part, e in data["parts"].items():
        path = os.path.join(STAGE, folder, e["file"])
        if (path, lod) not in _own:
            before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path, use_anim=False); bpy.context.view_layer.update()
            new = [o for o in bpy.data.objects if o not in before]; ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name)
            o = ms[min(lod, len(ms) - 1)]; me = o.data.copy(); me.transform(o.matrix_world)
            for q in new:
                bpy.data.objects.remove(q)
            _own[path, lod] = me
        me = _own[path, lod]; ob = bpy.data.objects.new(name + part, me); bpy.context.scene.collection.objects.link(ob)
        p = e["localPosition"]; d = (shift or {}).get(part, (0, 0, 0))
        ob.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Translation((-p[0] + d[0], -p[2] + d[1], p[1] + d[2]))
        for i, s in enumerate(ob.material_slots):
            n = me.materials[i].name.split(".")[0]; s.link = "OBJECT"
            s.material = own_material(n) if n.replace("Glow", "").replace("M_Env_", "") in SETS or n.endswith("GlassClear") else kit_material(n)
        for s in ob.material_slots:
            s.material.use_backface_culling = True          # Unity draws one side only: a face turned inside out must show here as a hole
        if part == "_Glass":
            ob.visible_shadow = False
        made.append(ob)
    return made


def words(*signs):
    """Sample text on the blank route signs; in the game the interface writes there."""
    folder = os.path.join(G["ROOT"], ".tmp", "asset-staging", "downloads", "googlefonts", "bevietnampro")
    ink = bpy.data.materials.new("ink"); ink.use_nodes = True; ink.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.02, 0.015, 0.012, 1)
    for (x, y, z, yaw), head, body in signs:
        for text, size, up, face in ((head, 0.088, 0.235, "BeVietnamPro-Bold.ttf"), (body, 0.038, 0.13, "BeVietnamPro-Regular.ttf")):
            c = bpy.data.curves.new("t", "FONT"); c.body = text; c.size = size; c.align_x = "CENTER"; c.font = bpy.data.fonts.load(os.path.join(folder, face), check_existing=True); c.materials.append(ink)
            o = bpy.data.objects.new("t", c); bpy.context.scene.collection.objects.link(o)
            o.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(-12), 4, "X") @ Matrix.Translation((0, -0.002, up)) @ Matrix.Rotation(math.radians(90), 4, "X")


def corner(width=960):
    setup(int(width), int(int(width) * 9 / 16), 0.55, 32)
    world((0.02, 0.03, 0.05, 1), 0.35)
    S = lambda **k: {"M_Env_" + a: "M_Env_" + b for a, b in k.items()}
    for x in (-3.2, 0.8):
        put("Wall_Plain_4m", x, 0.15, 0, 0, S(PlasterOchre="PlasterTeal"))
    for y in (-2, -6):
        put("Wall_Plain_4m", 2.95, y, 0, -90, S(PlasterOchre="PlasterTeal"))
    for x in (-3.2, 0.8):
        for y in (-2, -6):
            put("Ground_Pattern_4m", x, y, 0); put("Ceiling_4m", x, y, 3)
    own("K01_Shelf_Wall_A", -0.3, -0.4); own("K01_Shelf_Wall_B", 2.4, -2.95, 0, -90)
    own("K01_Cooler", 2.2, -0.37); own("K01_Fan_Wall", 1.82, 0, 2.45); own("K01_Counter", -0.1, -3.3, 0, 0)
    own("K01_Scale", -0.7, -3.1, 0.8, 8); own("K01_RouteSign", 0.02, -3.45, 0.8, 6); own("K01_RouteSign", 0.62, -3.42, 0.8, -8)
    own("K01_Sachet_Rail", 0.1, -2.5, 2.55); own("K01_Sachets_D", -1.05, -2.6, 2.75)
    put("Shrine", 1.35, -0.95, 0, -8)
    own("K01_Rice_Open", 0.0, -1.35, 0, 0); own("K01_AmmoCarton", 1.55, -1.95, 0, -28); own("K01_Cartons", 2.2, -5.3, 0, -90)
    put("Stool_Red", 1.35, -3.5, 0, 20); put("Stool_Blue", 1.0, -2.6, 0); put("Foam_Box", 2.35, -0.95, 0, 6) if False else None
    put("Lamp_Tube", -0.2, -2.1, 2.99, 0) if False else None
    for x, y, yaw in ((-0.4, -2.0, 0), (1.35, -3.9, 90)):
        lamp = put("Lamp_Tube", 0, 0, 0); lamp.matrix_world = Matrix.Translation((x, y, 2.98)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(90), 4, "X")
        light("AREA", (x, y, 2.84), 95, (0.80, 0.95, 1.0), 1.0, target=(x, y, 0)).data.spread = math.pi
    words(((0.02, -3.45, 0.8, 6), "XÓM TRỌ", "gần hơn, hẻm tối\nnghe tiếng chó sủa"), ((0.62, -3.42, 0.8, -8), "PHỐ QUÁN", "đường rộng, còn đèn\nđông xe, đông tụi nó"))
    light("POINT", (1.35, -1.25, 0.32), 9, (1, 0.09, 0.04), 0.05); light("POINT", (2.2, -0.85, 1.2), 3, (0.85, 0.95, 1.0), 0.25)
    camera((-2.1, -5.7, 1.62), (1.0, -1.3, 1.02), 66)
    shoot(os.path.join(STAGE, "preview_K01_corner.png"))


def interact(width=960):
    """Roller door half up, breaker, medicine cabinet, ammo carton, television, hammock."""
    setup(int(width), int(int(width) * 9 / 16), 0.55, 32); world((0.02, 0.03, 0.05, 1), 0.35)
    S = {"M_Env_PlasterOchre": "M_Env_PlasterTeal"}
    for x in (-3.0, 3.0):
        put("Wall_Plain_4m", x, 0.15, 0, 0, S)
    put("Frame_Door_2p0m", 0, 0.15, 0, 0, S); put("Wall_Plain_4m", 4.15, -2, 0, -90, S)
    for x in (-3.2, 0.8, 4.8):
        put("Ground_Pattern_4m", x, -2, 0); put("Ceiling_4m", x, -2, 3); put("Ground_Concrete_4m", x, 2, 0)
    own("K01_RollerDoor", 0, 0.02, 0, 180, shift={"_Leaf": (0, 0, 0.9)})
    own("K01_Breaker", 1.75, 0, 1.2); own("K01_Medicine", 2.45, 0, 1.5); own("K01_CalendarBloc", -1.75, 0, 1.7)
    own("K01_AmmoCarton", 2.3, -0.6, 0, -14); own("K01_Hammock", -2.6, -0.85, 0, 0); own("K01_PriceBoard", 3.6, 0, 1.6); own("K01_Fan_Wall", -1.75, 0, 2.35); own("K01_Card_NoCredit", 2.95, 0, 1.75); own("K01_Card_TakeFree", -2.5, 0, 1.75)
    put("Shrine", 3.45, -0.3, 0, -10); put("TV_CRT", 3.7, -1.6, 0, -80); put("Stool_Red", 2.6, -1.5, 0, 12)
    lamp = put("Lamp_Tube", 0, 0, 0); lamp.matrix_world = Matrix.Translation((0.4, -1.9, 2.98)) @ Matrix.Rotation(math.radians(90), 4, "X")
    light("AREA", (0.4, -1.9, 2.84), 85, (0.80, 0.95, 1.0), 1.0, target=(0.4, -1.9, 0)).data.spread = math.pi
    light("POINT", (3.4, -0.6, 0.32), 9, (1, 0.09, 0.04), 0.05); light("AREA", (0, 3.5, 3), 60, (1, 0.5, 0.2), 1, target=(0, 0, 0))
    camera((0.3, -4.3, 1.62), (0.75, 0, 1.2), 82)
    shoot(os.path.join(STAGE, "preview_K01_interact.png"))


def st(name, *a, **k):
    return own("St_" + name, *a, folder="street", **k)


def street(width=960):
    """A corner of P05."""
    setup(int(width), int(int(width) * 9 / 16), 1.7, 32); world((0.03, 0.05, 0.08, 1), 0.5)
    S = lambda **k: {"M_Env_" + a: "M_Env_" + b for a, b in k.items()}
    for x, n, sw in ((-5, "Facade_Shutter_4m", S(PlasterOchre="PlasterTeal")), (-1, "Facade_House_4m", S(PlasterTeal="PlasterOchre")), (3, "Facade_Accordion_4m", None), (7, "Facade_Shutter_4m", None)):
        put(n, x, 4, 0, 0, sw); put("Upper_Balcony_4m", x, 4, 4) if x in (-5, 3) else put("Upper_Window_4m", x, 4, 4)
        put("Sidewalk_4m", x, 3.85, 0)
    for x in (-6, -2, 2, 6):
        for y in (2, -2, -6):
            put("Ground_Asphalt_4m", x, y, 0)
    st("HuTieu_Cart", 0.4, 1.0, 0, -8); st("Table_Beer", -2.2, -0.9, 0, 12); st("Table_HuTieu", 0.5, -1.6, 0, -8); st("Grill", -2.9, 1.7, 0, 5); st("Beer_Crates", -3.75, 2.0, 0, 10); st("Beer_Crates_Wide", -4.6, 0.6, 0, 70)
    st("Menu_Board", -1.55, 0.6, 0, 18); st("Sign_Quan", -1, 3.84, 3.15); st("Sign_Bia", 1.05, 3.85, 3.2); st("Parasol", -2.3, -0.55, 0, 10)
    for i, n in enumerate(("Blue", "Black", None, "White", "Blue")):
        if n: st("Motorbike_" + n, 3.4 + i * 0.68, 2.3, 0, 115)
        else: put("Motorbike_Street", 3.4 + i * 0.68, 2.3, 0, 115)
    for x, y, c in ((-2.9, -0.8, "Red"), (-1.6, -1.2, "Blue"), (-2.3, -1.6, "Red"), (-0.1, -1.9, "Blue"), (1.15, -1.5, "Red"), (0.6, -2.4, "Red")):
        put("Stool_" + c, x, y, 0, x * 90)
    light("POINT", (0.1, 1.0, 1.85), 24, (1, 0.72, 0.4), 0.2); light("POINT", (1.05, 3.2, 3.0), 26, (0.5, 0.7, 1), 0.3); light("POINT", (-2.9, 1.5, 0.95), 6, (1, 0.3, 0.06), 0.1)
    for x in (-3.5, 1, 5):
        light("POINT", (x, -0.4, 3.3), 60, (1, 0.7, 0.4), 0.15)
    light("SUN", (0, 0, 9), 0.25, (0.5, 0.65, 1)).rotation_euler = (math.radians(40), 0, math.radians(30))
    camera((-3.4, -6.2, 1.65), (0.2, 1.2, 1.15), 68); shoot(os.path.join(STAGE, "preview_P05.png"))


def lodging(width=960):
    """The yard of P04 before two of its rooms."""
    setup(int(width), int(int(width) * 9 / 16), 1.7, 32); world((0.03, 0.05, 0.08, 1), 0.5)
    S = lambda **k: {"M_Env_" + a: "M_Env_" + b for a, b in k.items()}
    C = S(PlasterOchre="PlasterCream")
    put("Wall_Plain_4m", -4.8, 0.15, 0, 0, C); put("Frame_Door_1p6m", -2, 0.15, 0, 0, S(PlasterOchre="PlasterCream")); put("Wall_Plain_4m", 0.8, 0.15, 0, 0, C); put("Frame_Door_1p6m", 3.6, 0.15, 0, 0, C); put("Wall_Plain_4m", 6.4, 0.15, 0, 0, C)
    for x in (-4, 0, 4, 8):
        for y in (-2, -6): put("Ground_Concrete_4m", x, y, 0)
    for k, x in enumerate((-2, 3.6)):
        st("Room_Door", x + 0.82, 0, 0); st("Room_%d" % (k + 1), x + 1.95, 0, 2.05); st("Slippers", x + 0.1, -0.45, 0, k * 9)
    st("Window_Grille", 1.1, 0, 1.55); st("Meter_Row", -3.95, 0, 1.75); st("Rules_Tro", 5.75, 0, 1.6); st("Stencil_Ads", 7.0, 0, 1.4); st("Sign_Tro", 1.1, 0, 2.62)
    st("Coal_Stove", 0.35, -0.75, 0, 20); st("Bicycle", 1.7, -0.42, 0, 183); st("Wash_Basin", -1.2, -2.6, 0, 62); st("Drying_Rack", 3.9, -2.0, 0, -25); st("Motorbike_Black", -4.3, -0.9, 0, 70); put("Bucket_Set", -0.1, -3.7, 0, 10); put("Stool_Red", 0.95, -1.25, 0)
    light("POINT", (-0.4, -0.5, 2.7), 55, (0.8, 0.95, 1), 0.3); light("POINT", (5, -0.6, 2.7), 30, (0.8, 0.95, 1), 0.3); light("POINT", (1.5, -4, 3.4), 50, (1, 0.7, 0.4), 0.2); light("POINT", (0.35, -1.0, 0.35), 2, (1, 0.3, 0.06), 0.06)
    light("SUN", (0, 0, 9), 0.25, (0.5, 0.65, 1)).rotation_euler = (math.radians(40), 0, math.radians(30))
    camera((1.9, -6.6, 1.65), (0.45, 0, 1.15), 74); shoot(os.path.join(STAGE, "preview_P04.png"))


def batch(*names):
    """Several pictures in one Blender run."""
    for n in names:
        bpy.ops.wm.read_factory_settings(use_empty=True); _own.clear(); G["_cache"].clear()
        globals()[n](); print("CHECK", n, "done", flush=True)


def sheet(*filters):
    """Every piece alone, all LODs side by side, one picture each."""
    folder = "k01"
    data = json.load(open(os.path.join(STAGE, folder, folder + ".json"), encoding="utf-8"))["pieces"]
    setup(620, 440, 0.2, 24); world((0.4, 0.43, 0.47, 1), 0.7)
    light("SUN", (0, 0, 10), 2.6, (1, 0.95, 0.88)).rotation_euler = (math.radians(48), 0, math.radians(-30))
    for name in data:
        if filters and not any(f.lower() in name.lower() for f in filters):
            continue
        for lod in (0, 1, 2):
            obs = own(name, lod=lod)
            pts = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]
            lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)]); c, r = (lo + hi) / 2, (hi - lo).length / 2
            cam = camera(c + Vector((-0.5, -1, 0.35)).normalized() * r / math.sin(math.radians(15)) * 0.8, c, 34)
            shoot(os.path.join(STAGE, "_sheet", "%s_LOD%d.png" % (name, lod)))
            for o in obs + [cam]:
                bpy.data.objects.remove(o)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    globals()[args[0]](*args[1:])
