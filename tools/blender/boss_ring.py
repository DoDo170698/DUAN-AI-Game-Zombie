"""A fairground light ring with its knife switch: the frame, everything that glows, and the lever.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\boss_ring.py -- <texture folder> <output folder> [preview.png]

Blender space: the switch stands at -Y, its front turned away from the ring, so whoever throws it looks into the ring.
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import env_lib as L
from _props import area_light, export, finish, look, read_swatches, rect_uv
from mathutils import Matrix

R_BOX, R_POLE, POLE, SAG, SWITCH = 5.3, 5.55, 3.05, 0.38, 6.5
LEVER = (0.0, -0.135, 1.13)          # pivot, from the foot of the switch
FEET = [15 + 30 * i for i in range(12)]
POLES = [36 + 72 * i for i in range(5)]


def on_ring(angle, r, z=0.0):
    """Degrees from -Y, towards +X."""
    a = math.radians(angle)
    return L.V(math.sin(a) * r, -math.cos(a) * r, z)


def turned(angle, r):
    """A frame on the ring whose -Y looks outwards."""
    return Matrix.Translation(on_ring(angle, r)) @ L.rot(z=angle)


def garland(i, t):
    a, b = on_ring(POLES[i], R_POLE, POLE - 0.05), on_ring(POLES[(i + 1) % 5], R_POLE, POLE - 0.05)
    p = a.lerp(b, t); p.z -= SAG * 4 * t * (1 - t)
    return p


def paint(P, name, x0, x1, z0, z1, y):
    P.quad([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], "Board", rect_uv(ATLAS, name))


def frame(P):
    for i, a in enumerate(FEET):
        with P.placed(turned(a, R_BOX)):
            c = "@paint_red" if i % 2 else "@paint_yellow"
            # A plywood trough open to the top, painted by hand, tin at the back.
            P.box((0, -0.09, 0.1), (0.56, 0.018, 0.2), c, 0.004, keep=True)
            P.box((0, 0.09, 0.075), (0.56, 0.018, 0.15), c, 0.004, keep=True)
            for s in (-1, 1):
                P.box((s * 0.271, 0, 0.0875), (0.018, 0.165, 0.175), "@plywood", 0.003)
            P.box((0, 0, 0.05), (0.53, 0.165, 0.012), "@metal_iron")
            if P.lod == 0:
                for x in (-0.17, 0, 0.17):
                    P.cyl((x, 0, 0.055), (x, 0, 0.115), 0.028, "@ceramic_white", 0.034, seg=9)
            if i % 3 == 0:
                paint(P, "fair", -0.25, 0.25, 0.02, 0.18, -0.1005)
    for a in POLES:
        with P.placed(turned(a, R_POLE)):
            # A tyre filled with concrete, the foot of every street stall.
            P.torus((0, 0, 0.09), 0.2, 0.085, "@rubber", "Z", 18, 8, keep=True)
            P.cyl((0, 0, 0.02), (0, 0, 0.13), 0.17, "@concrete", seg=14, keep=True)
            P.cyl((0, 0, 0.1), (0, 0, POLE), 0.021, "@paint_grey", seg=8, keep=True)
            P.cyl((0, 0, POLE - 0.005), (0, 0, POLE + 0.03), 0.026, "@metal_iron", seg=8)
            for k, z in enumerate((0.55, 0.75, 0.95)):
                P.cyl((0, 0, z), (0, 0, z + 0.1), 0.0225, "@paint_red" if k % 2 == 0 else "@paint_yellow", seg=8, caps=(False, False), keep=True)
    for i in range(5):
        P.tube([garland(i, t / 10) for t in range(11)], 0.006, "@rubber", 5, keep=True)
        for t in range(18):                                   # paper flags of a village fair
            u = (t + 0.5) / 18
            if P.lod and t % 2:
                continue
            a, b = garland(i, u - 0.02), garland(i, u + 0.02)
            tip = (a + b) / 2 + L.V(0, 0, -0.17) + on_ring(POLES[i] + 72 * u, 0.02 * math.sin(t * 2.1))
            m = "@cloth_red" if t % 2 else "@cloth_yellow"
            for q in ([a, b, tip], [b, a, tip]):
                name, uv = P._project([tuple(p) for p in q], [[0, 1, 2]], m)
                P._emit(q, [[0, 1, 2]], uv, name)
        if P.lod == 0:
            for t in range(1, 10):
                p = garland(i, t / 10)
                P.cyl(p - L.V(0, 0, 0.03), p + L.V(0, 0, 0.012), 0.016, "@metal_black", seg=7, keep=True)
    # Cable on the ground from box to box, never quite straight, then out to the switch.
    pts = []
    for k in range(73):
        a = 15 + k * 5
        if a > 345:
            break
        pts.append(on_ring(a, R_BOX - 0.17 + 0.05 * math.sin(k * 1.3) + 0.03 * math.sin(k * 0.61), 0.012))
    P.tube(pts, 0.011, "@rubber", 5, keep=True)
    P.tube([on_ring(15, R_BOX - 0.15, 0.012), on_ring(9, R_BOX + 0.1, 0.012), on_ring(5, R_BOX + 0.45, 0.012), L.V(0.12, -R_BOX - 0.8, 0.012), L.V(0.03, -SWITCH + 0.22, 0.012), L.V(0.0, -SWITCH + 0.12, 0.05), L.V(0.0, -SWITCH + 0.075, 0.5), L.V(0, -SWITCH + 0.075, 0.95)],
           0.014, "@rubber", 6, keep=True)
    with P.placed(Matrix.Translation((0, -SWITCH, 0))):
        switch(P)


def switch(P):
    P.torus((0, 0, 0.1), 0.24, 0.095, "@rubber", "Z", 20, 9, keep=True)
    P.cyl((0, 0, 0.02), (0, 0, 0.15), 0.2, "@concrete", seg=16, keep=True)
    for s in (-1, 1):
        P.box((s * 0.15, 0.02, 0.86), (0.04, 0.04, 1.5), "@paint_grey", 0.004, keep=True)
    P.box((0, 0.02, 0.42), (0.27, 0.03, 0.03), "@paint_grey", 0.003)
    P.box((0, -0.005, 0.66), (0.44, 0.012, 0.22), "@plywood", 0.002)
    paint(P, "board", -0.215, 0.215, 0.555, 0.765, -0.0125)
    # A steel tray with a small roof against the rain, no door: it was torn off long ago.
    P.box((0, -0.01, 1.19), (0.46, 0.02, 0.72), "@paint_grey", 0.003, keep=True)
    for s in (-1, 1):
        P.box((s * 0.223, -0.075, 1.19), (0.014, 0.13, 0.72), "@paint_grey", 0.002, keep=True)
    P.box((0, -0.075, 0.837), (0.46, 0.13, 0.014), "@paint_grey", 0.002, keep=True)
    P.box((0, -0.09, 1.565), (0.54, 0.24, 0.014), "@paint_red", 0.003, L.rot(x=7), keep=True)
    # The knife switch: porcelain, brass jaws, two fuses.
    P.box((0, -0.036, 1.19), (0.27, 0.032, 0.46), "@ceramic_white", 0.01, keep=True)
    for s in (-1, 1):
        x = s * 0.07
        for d in (-1, 1):
            P.box((x + d * 0.013, -0.085, 1.345), (0.005, 0.07, 0.05), "@metal_brass", keep=P.lod < 1)
            P.box((x + d * 0.013, -0.1, LEVER[2]), (0.005, 0.1, 0.045), "@metal_brass", keep=P.lod < 1)
        P.box((x, -0.054, 1.4), (0.035, 0.008, 0.07), "@metal_brass", 0.002, keep=P.lod < 1)
        P.cyl((x, -0.07, 0.995), (x, -0.07, 1.075), 0.014, "@ceramic_white", seg=9)
        P.cyl((x, -0.052, 1.43), (x, -0.052, 1.445), 0.012, "@metal_iron", seg=8)
        P.tube([(x, -0.05, 0.98), (x * 0.8, -0.06, 0.92), (x * 0.4, -0.05, 0.87), (x * 0.3, -0.03, 0.845)], 0.008, "@paint_red" if s > 0 else "@rubber", 5)
    paint(P, "on", 0.142, 0.212, 1.32, 1.39, -0.0215)
    paint(P, "off", 0.142, 0.212, 0.92, 0.99, -0.0215)
    paint(P, "bolt", -0.212, -0.142, 1.32, 1.39, -0.0215)
    paint(P, "stripe", -0.215, 0.215, 0.785, 0.825, -0.0125)
    P.box((0, -0.002, 0.805), (0.44, 0.018, 0.05), "@paint_yellow", 0.002)
    P.cyl((0, -0.03, 1.575), (0, -0.03, 1.615), 0.05, "@metal_iron", seg=14, keep=True)


def glass(P):
    """Everything d1 lights: bulbs on the wire, footlights, and the lamp over the switch."""
    m = "@ceramic_white"
    for i, a in enumerate(FEET):
        with P.placed(turned(a, R_BOX)):
            for x in (-0.17, 0, 0.17):
                P.ball((x, 0, 0.15), 0.043, m, 9 if P.lod == 0 else 6, keep=True)
    for i in range(5):
        for t in range(1, 10):
            if P.lod and t % 2 == 0:
                continue
            P.ball(garland(i, t / 10) - L.V(0, 0, 0.065), (0.034, 0.034, 0.042), m, 8 if P.lod == 0 else 5, keep=True)
    with P.placed(Matrix.Translation((0, -SWITCH, 0))):
        P.lathe([(0.042, 0), (0.044, 0.045), (0.032, 0.08), (0.0, 0.095)], m, (0, -0.03, 1.61), 14, keep=True)


def lever(P):
    """Shut, that is up; the origin is its axle."""
    for s in (-1, 1):
        P.box((s * 0.07, 0.0, 0.12), (0.016, 0.026, 0.27), "@metal_brass", 0.002, keep=True)
        P.cyl((s * 0.07 - 0.024, 0, 0), (s * 0.07 + 0.024, 0, 0), 0.009, "@metal_iron", seg=8, keep=True)
    P.box((0, -0.004, 0.225), (0.2, 0.03, 0.045), "@metal_black", 0.006, keep=True)
    P.cyl((0, -0.018, 0.225), (0, -0.075, 0.225), 0.012, "@metal_iron", seg=9, keep=True)
    P.cyl((-0.085, -0.092, 0.225), (0.085, -0.092, 0.225), 0.021, "@paint_red", seg=12, keep=True)


def one_material(P):
    """Swatch cells and boards become places in the ring's own atlas."""
    names, cells = L.SWATCH_NAMES, ATLAS["cells"]
    for f, uv in enumerate(P.uvs):
        if P.mats[P.face_mat[f]] != "Swatch":
            continue
        col, row = min(7, int(uv[0][0] * 8)), min(7, int((1 - uv[0][1]) * 8))
        i = cells.index(names[row * 8 + col])
        P.uvs[f] = [((i % 4 + u * 8 - col) / 4, 1 - (i // 4 + (1 - v) * 8 - row) / 4) for u, v in uv]
    P.mats[:] = ["BossRing"]
    P.face_mat[:] = [0] * len(P.face_mat)


args = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
read_swatches()
ATLAS = json.load(open(os.path.join(args[0], "rects.json")))
os.makedirs(args[1], exist_ok=True)
made = {}
for name, fn, lods in (("Frame", frame, 2), ("Glass", glass, 2), ("Lever", lever, 1)):
    obs = []
    for lod in range(lods):
        P = L.Piece("BossRing_" + name, lod, 11)
        fn(P); one_material(P)
        ob = P.to_object("MS_Env_BossRing_" + name + ("_LOD%d" % lod if lods > 1 else ""))
        finish(ob); obs.append(ob)
    export(os.path.join(args[1], "MS_Env_BossRing_%s.fbx" % name), *obs)
    print("PIECE", name, [len(o.data.polygons) for o in obs])
    made[name] = obs

if len(args) > 2:
    for obs in made.values():
        for o in obs[1:]:
            o.hide_render = True
    m = bpy.data.materials["M_Env_BossRing"]; m.use_nodes = True
    t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.abspath(os.path.join(args[0], "T_Env_BossRing_BC.png")))
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.6
    m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    glow = bpy.data.materials.new("glow"); glow.use_nodes = True
    g = glow.node_tree.nodes["Principled BSDF"]; g.inputs["Emission Color"].default_value = (1, .62, .25, 1); g.inputs["Emission Strength"].default_value = 8
    made["Glass"][0].data.materials[0] = glow
    made["Lever"][0].location = (LEVER[0], -SWITCH + LEVER[1], LEVER[2])
    bpy.ops.mesh.primitive_plane_add(size=60)
    p = bpy.context.object; pm = bpy.data.materials.new("p"); pm.use_nodes = True; pm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.12, .12, .13, 1); p.data.materials.append(pm)
    area_light((-8, -14, 9), (0, 0, 0), 2500, 5)
    area_light((-1.5, -9.5, 2.5), (0, -6.5, 1.2), 60, 1)
    scene = bpy.context.scene
    bpy.ops.object.camera_add(); cam = bpy.context.object; scene.camera = cam
    scene.render.engine = "CYCLES"; scene.cycles.samples = 32; scene.cycles.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y = 1400, 800
    for tag, at, to, lens in (("ring", (3.6, -12.5, 2.3), (0, -1, 1.1), 26), ("switch", (0.75, -8.3, 1.6), (0, -6.5, 1.0), 40)):
        cam.location = at; look(cam, to); cam.data.lens = lens
        scene.render.filepath = args[2].replace(".png", "_%s.png" % tag)
        bpy.ops.render.render(write_still=True)
