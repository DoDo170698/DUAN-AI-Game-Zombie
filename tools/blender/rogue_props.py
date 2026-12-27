"""The relief locker beside each gate: body, two doors and the lamp, one FBX each. Same rules as the environment kit
(env_lib.py), but outside its manifest, because the baked light must not depend on it.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\rogue_props.py -- <texture folder> <output folder> [preview.png]

Blender space: front is -Y, X is mirrored in Unity. The origin of a door is its hinge line at the ground.
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import env_lib as L
from _props import export, finish, read_swatches

W, D, H, LEG = 0.80, 0.42, 1.82, 0.09
DOOR_W, DOOR_B, DOOR_T, T = 0.383, 0.115, 1.665, 0.022
FRONT = -D / 2


def paint(P, rect, x0, x1, z0, z1, y, tilt=0.0, back=False):
    """A painted rectangle that faces -Y, or +Y."""
    x, y0, w, h = ATLAS["rects"][rect]
    s, e = ATLAS["size"], 2
    u0, u1, v0, v1 = (x + e) / s, (x + w - e) / s, 1 - (y0 + h - e) / s, 1 - (y0 + e) / s
    pts = [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]
    if tilt:
        cx, cz, c, k = (x0 + x1) / 2, (z0 + z1) / 2, math.cos(tilt), math.sin(tilt)
        pts = [(cx + (a - cx) * c - (b - cz) * k, q, cz + (a - cx) * k + (b - cz) * c) for a, q, b in pts]
    if back:
        pts = [pts[1], pts[0], pts[3], pts[2]]
    P.quad(pts, "RogueLocker", [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


def bottle(P, x, y, z, r=0.032, h=0.22, mat="@glass", cap="@plastic_blue"):
    P.lathe([(r * 0.9, 0), (r, 0.01), (r, h * 0.66), (r * 0.45, h * 0.86), (r * 0.4, h * 0.94)], mat, (x, y, z), 10)
    P.cyl((x, y, z + h * 0.92), (x, y, z + h), r * 0.48, cap, seg=8)


def body(P):
    g, inner = "MetalGreen", "@paint_grey"
    for s in (-1, 1):
        P.box((s * (W / 2 - 0.01), 0, (LEG + H) / 2), (0.02, D, H - LEG), g, 0.004)
        P.box((s * (W / 2 - 0.0215), 0.005, (LEG + H) / 2), (0.003, D - 0.05, H - LEG - 0.05), inner)
        for y in (-1, 1):
            P.box((s * (W / 2 - 0.022), y * (D / 2 - 0.022), LEG / 2), (0.04, 0.04, LEG), g, 0.004)
            P.box((s * (W / 2 - 0.022), y * (D / 2 - 0.022), 0.008), (0.056, 0.056, 0.016), "@rubber", 0.004)
        # The seam and the rivets of the folded side sheet.
        P.box((s * (W / 2 + 0.002), 0, 0.98), (0.004, D - 0.08, 0.03), g, 0.0015)
        for i in range(5):
            P.ball((s * (W / 2 + 0.004), -D / 2 + 0.05 + i * (D - 0.1) / 4, 0.98), 0.005, "@metal_iron", 6, keep=True)
    P.box((0, D / 2 - 0.008, (LEG + H) / 2), (W - 0.03, 0.016, H - LEG - 0.01), g)
    P.box((0, D / 2 - 0.018, (LEG + H) / 2), (W - 0.05, 0.004, H - LEG - 0.05), inner)
    P.box((0, 0, LEG + 0.012), (W, D, 0.024), g, 0.004)
    P.box((0, 0, H - 0.012), (W + 0.02, D + 0.02, 0.024), g, 0.006)
    P.box((0, FRONT + 0.012, 1.733), (W - 0.02, 0.024, 0.125), g, 0.004)      # header
    paint(P, "head", -0.33, 0.33, 1.672, 1.795, FRONT - 0.0015)
    shelves = (0.115, 0.50, 0.88, 1.26)
    for z in shelves[1:]:
        P.box((0, 0.015, z), (W - 0.046, D - 0.07, 0.014), inner, 0.002)
        P.box((0, FRONT + 0.052, z - 0.008), (W - 0.046, 0.006, 0.03), inner, 0.002)

    # What is inside. Packed, with one gap where somebody already took something.
    z = shelves[0]
    P.box((-0.2, 0.02, z + 0.09), (0.30, 0.24, 0.17), "@cardboard", 0.004); P.box((-0.2, 0.02, z + 0.177), (0.05, 0.242, 0.003), "@paper")
    P.box((0.02, 0.05, z + 0.06), (0.10, 0.2, 0.12), "@plastic_red", 0.01)
    for i in range(3):
        bottle(P, 0.14 + i * 0.075, 0.0 + 0.05 * (i % 2), z, 0.034, 0.27)
    z = shelves[1] + 0.007
    for i, m in enumerate(("@cloth_green", "@canvas", "@cloth_blue")):         # folded blankets
        P.loft([(-0.34, 0.02, z + 0.035 + i * 0.066, 0.10, 0.03, 4), (-0.33, 0.02, z + 0.035 + i * 0.066, 0.135, 0.034, 5), (-0.06, 0.02, z + 0.034 + i * 0.066, 0.135, 0.032, 5), (-0.05, 0.02, z + 0.035 + i * 0.066, 0.10, 0.028, 4)], m, 12)
    for i in range(2):                                                         # tins
        for k in range(3 - i):
            P.cyl((0.06 + k * 0.095 + i * 0.047, -0.02, z + i * 0.1), (0.06 + k * 0.095 + i * 0.047, -0.02, z + i * 0.1 + 0.096), 0.043, "@metal_brass" if (i + k) % 2 else "@metal_galvanised", seg=12)
    z = shelves[2] + 0.007
    for i in range(2):                                                         # ammunition tins with a handle
        x = -0.24 + i * 0.17
        P.box((x, 0.0, z + 0.075), (0.145, 0.24, 0.15), "@paint_green" if i else "@canvas", 0.006)
        P.box((x, 0.0, z + 0.157), (0.152, 0.248, 0.016), "@paint_green", 0.004)
        P.tube([(x - 0.045, -0.02, z + 0.165), (x - 0.04, -0.02, z + 0.19), (x + 0.04, -0.02, z + 0.19), (x + 0.045, -0.02, z + 0.165)], 0.005, "@metal_iron", 5)
    P.box((0.21, 0.02, z + 0.065), (0.23, 0.16, 0.13), "@plastic_white", 0.016)   # first-aid case, plain
    P.box((0.21, -0.062, z + 0.065), (0.234, 0.008, 0.012), "@plastic_red", 0.002)
    P.box((0.21, -0.064, z + 0.1), (0.06, 0.012, 0.02), "@plastic_black", 0.003)
    z = shelves[3] + 0.007
    P.box((-0.25, 0.01, z + 0.08), (0.2, 0.09, 0.15), "@plastic_black", 0.01)     # radio
    P.cyl((-0.29, -0.036, z + 0.09), (-0.29, -0.042, z + 0.09), 0.038, "@metal_iron", seg=14)
    P.tube([(-0.17, 0.02, z + 0.15), (-0.14, 0.03, z + 0.34)], 0.0025, "@metal_chrome", 5, keep=True)
    P.cyl((-0.08, -0.05, z + 0.03), (0.09, -0.08, z + 0.03), 0.018, "@plastic_yellow", seg=10)     # torch
    P.cyl((0.09, -0.08, z + 0.03), (0.13, -0.087, z + 0.03), 0.018, "@plastic_yellow", 0.029, seg=10)
    for i in range(3):
        bottle(P, 0.02 + i * 0.06, 0.08, z, 0.024, 0.15, "@bean" if i % 2 else "@ceramic_white", "@plastic_white")
    P.torus((0.27, 0.03, z + 0.03), 0.07, 0.022, "@sack", "Z", 18, 8)
    P.box((0, 0.0, 1.655), (0.5, 0.035, 0.012), "@metal_aluminium", 0.002)      # light bar under the roof
    P.box((0, 0.0, 1.647), (0.46, 0.022, 0.006), "GlowWarm")
    # Fixed to the wall and the ground by hand.
    for s in (-1, 1):
        P.box((s * 0.3, D / 2 - 0.02, H + 0.012), (0.05, 0.04, 0.004), "@metal_galvanised", 0.001, keep=True)
        P.ball((s * 0.3, D / 2 - 0.02, H + 0.015), 0.007, "@metal_iron", 6, keep=True)


def door(P, side):
    """side -1: hinge at -X. Closed it reaches from the hinge to the middle."""
    s = -side                                                   # from the hinge to the free edge
    X = lambda t: s * (0.002 + t * DOOR_W)
    y0, zc, h = -T, (DOOR_B + DOOR_T) / 2, DOOR_T - DOOR_B
    span = lambda a, b: (min(X(a), X(b)), max(X(a), X(b)))
    P.box((X(0.5), y0 / 2, zc), (DOOR_W, T, h), "MetalGreen", 0.004)
    P.box((X(0.5), 0.001, zc), (DOOR_W - 0.05, 0.004, h - 0.06), "@paint_grey", 0.001)
    # Pressed frame.
    for a, b in ((0.05, 0.075), (0.925, 0.95)):
        lo, hi = span(a, b)
        P.box(((lo + hi) / 2, y0 - 0.002, zc), (hi - lo, 0.006, h - 0.05), "MetalGreen", 0.002)
    for z in (DOOR_B + 0.03, DOOR_T - 0.03):
        P.box((X(0.5), y0 - 0.002, z), (DOOR_W * 0.9, 0.006, 0.01), "MetalGreen", 0.002)
    # Louvres above and below.
    for base, n in ((1.43, 5), (0.22, 6)):
        for i in range(n):
            z = base + i * 0.034
            P.box((X(0.5), y0 - 0.0015, z), (0.21, 0.003, 0.02), "@metal_black", keep=True)
            P.box((X(0.5), y0 - 0.007, z + 0.008), (0.226, 0.016, 0.004), "MetalGreen", 0.001, L.rot(x=38), keep=True)
    a, b = span(0.08, 0.92)
    paint(P, "band_l" if side < 0 else "band_r", a, b, 1.10, 1.10 + (b - a) * 0.5, y0 - 0.0012)
    a, b = span(0.08, 0.92)
    paint(P, "stripe", a, b, 0.50, 0.545, y0 - 0.0012)
    a, b = span(0.38, 0.62)
    paint(P, "no_1" if side < 0 else "no_2", a, b, 0.62, 0.68, y0 - 0.0012)
    if side > 0:
        a, b = span(0.20, 0.62)
        paint(P, "note", a, b, 0.745, 0.945, y0 - 0.0016, 0.05)
    # Handle near the free edge, with its plate and lock.
    P.box((X(0.86), y0 - 0.003, 0.985), (0.034, 0.006, 0.13), "@metal_galvanised", 0.002)
    P.tube([(X(0.86), y0 - 0.004, 0.945), (X(0.86), y0 - 0.034, 0.955), (X(0.86), y0 - 0.034, 1.015), (X(0.86), y0 - 0.004, 1.025)], 0.006, "@metal_chrome", 8, keep=True)
    P.cyl((X(0.86), y0 - 0.004, 0.932), (X(0.86), y0 - 0.011, 0.932), 0.008, "@metal_brass", seg=10, keep=True)
    for z in (0.3, 0.9, 1.5):                                   # hinges
        P.cyl((X(0) - s * 0.004, y0 + 0.002, z - 0.035), (X(0) - s * 0.004, y0 + 0.002, z + 0.035), 0.007, "@metal_iron", seg=8, keep=True)
    if side < 0:                                                # a strap left on the inside
        P.box((X(0.5), 0.006, 1.2), (0.2, 0.006, 0.02), "@canvas", 0.002)


def lamp(P):
    """Bulkhead lamp on the roof and a strip on the edge of the roof; both change from dead glass to light."""
    P.lathe([(0.045, 0), (0.047, 0.03), (0.036, 0.062), (0.0, 0.075)], "@lamp_off", (0, FRONT + 0.075, H + 0.018), 16)
    P.box((0, FRONT - 0.013, H - 0.012), (0.62, 0.008, 0.012), "@lamp_off", 0.002)


def cage(P):
    c = (0, FRONT + 0.075)
    P.cyl((c[0], c[1], H), (c[0], c[1], H + 0.02), 0.062, "@metal_iron", seg=16)
    for i in range(4):
        a = math.radians(45 + 90 * i); x, y = math.cos(a), math.sin(a)
        P.tube([(c[0] + x * 0.056, c[1] + y * 0.056, H + 0.018), (c[0] + x * 0.056, c[1] + y * 0.056, H + 0.06), (c[0] + x * 0.03, c[1] + y * 0.03, H + 0.098), (c[0], c[1], H + 0.104)], 0.003, "@metal_iron", 5, keep=True)
    P.torus((c[0], c[1], H + 0.052), 0.057, 0.003, "@metal_iron", "Z", 18, 5)
    P.tube([(0.05, c[1] + 0.03, H + 0.01), (0.2, c[1] + 0.1, H + 0.006), (0.27, D / 2 - 0.01, H + 0.006), (0.27, D / 2 - 0.004, 1.5)], 0.005, "@cable", 5, keep=True)


def preview(path, objects, textures):
    """A quick look with the real label texture and flat colours for the kit materials."""
    surfaces = os.path.join(L.ROOT, "Assets", "GameZombie", "Art", "Textures", "Surfaces")
    for m in bpy.data.materials:
        m.use_nodes = True
        n = m.node_tree.nodes; bsdf = n["Principled BSDF"]
        short = m.name.replace("M_Env_", "")
        file = os.path.join(textures if short == "RogueLocker" else surfaces, "T_Env_%s_BC.png" % short)
        if os.path.exists(file):
            t = n.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(file)
            m.node_tree.links.new(t.outputs[0], bsdf.inputs["Base Color"])
        if short.startswith("Glow"):
            bsdf.inputs["Emission Color"].default_value = (1, .7, .4, 1); bsdf.inputs["Emission Strength"].default_value = 6
        bsdf.inputs["Roughness"].default_value = 0.55
    scene = bpy.context.scene
    copies = []
    for ob, dx, turn in ((objects[0], 1.3, 0), (objects[1], 1.3, -105), (objects[2], 1.3, 115), (objects[3], 1.3, 0)):
        c = ob.copy(); scene.collection.objects.link(c); c.location.x += dx; c.rotation_euler.z = math.radians(turn); copies.append(c)
    bpy.ops.mesh.primitive_plane_add(size=20)
    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0.23, 0), rotation=(math.pi / 2, 0, 0))
    for loc, e, size in (((-1.5, -3, 3), 130, 1.5), ((3, -2.5, 2), 60, 1)):
        bpy.ops.object.light_add(type="AREA", location=loc)
        o = bpy.context.object; o.data.energy = e; o.data.size = size
        o.rotation_euler = (L.Vector((0.65, 0, 0.9)) - o.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.camera_add(location=(0.1, -3.3, 1.5))
    cam = bpy.context.object; cam.rotation_euler = (L.Vector((0.65, 0, 0.93)) - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 38
    scene.camera = cam
    scene.render.engine = "CYCLES"; scene.cycles.samples = 40; scene.cycles.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y = 1400, 1000
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


args = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
read_swatches()
ATLAS = json.load(open(os.path.join(args[0], "rects.json")))
os.makedirs(args[1], exist_ok=True)
made = []
# Seen from the front in Unity, L is on the left: there X points the other way than here.
for name, fn, hinge in (("Body", lambda P: (body(P), cage(P)), None), ("DoorL", lambda P: door(P, -1), -1), ("DoorR", lambda P: door(P, 1), 1), ("Lamp", lamp, None)):
    P = L.Piece("Locker_" + name, 0, 7)
    fn(P)
    ob = P.to_object("MS_Env_RogueLocker_" + name)
    finish(ob)
    export(os.path.join(args[1], ob.name + ".fbx"), ob)
    print("PIECE", ob.name, len(ob.data.polygons), list(P.mats))
    if hinge:
        ob.location = (hinge * (W / 2 - 0.013), FRONT, 0)
    made.append(ob)
if len(args) > 2:
    preview(args[2], made, os.path.abspath(args[0]))
