"""Renders what one sees through the panes of the rescue coach: rows of seats in white covers, curtains, luggage, and the driver.

    tools\\blender.cmd -b --factory-startup --python tools/blender/coach_inside.py -- <out.png> [scale] [samples] [pane...]

Each pane gets a picture of its own, taken square on from the yard, so that a flat sheet before the glass can show it as it is. The
panes are those of Bus_Coach in env_pieces.py (nose at -X, metres), the cells those of CoachWindows.cs. All is modelled here but the driver, a
man of the Rocketbox library (tools/fetch-assets.py gets him): no photo, no maker's mark; the only font is that of the game."""
import math, os, random, sys
import bmesh, bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.join(ROOT, "tools", "art"))
from cards_rig import V, person, place

MAN = os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "rocketbox", "Male_Adult_05")
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, SCALE, SAMPLES, ONLY = os.path.abspath(ARGS[0]), float((ARGS[1:2] or [1])[0]), int((ARGS[2:3] or [96])[0]), ARGS[3:]
WORK = os.path.join(ROOT, ".tmp", "coach"); os.makedirs(WORK, exist_ok=True)
SIZE = (2048, 1024)
FLOOR, CEILING, RACK, WALL = 0.95, 2.53, 2.27, 1.17
POSTS = (-4.4325, -4.2, -3.05, -1.9, -0.75, 0.4, 1.55, 2.7, 3.85, 4.531)
# Name: side it is seen from, from and to along the pane as the picture runs, lower and upper edge, cell (x, y, width, height).
PANES = {"front": ("-x", 1.1176, -1.1176, 1.18, 2.5, (4, 4, 1200, 708)), "rear": ("+x", -1.1416, 1.1416, 1.18, 2.5, (1220, 4, 640, 370)),
         "door": ("-y", -4.58, -3.92, 0.65, 2.25, (1872, 4, 168, 408))}
SIDES = [(1220, 424, 59, 282)] + [(4 + 292 * i, 728, 284, 274) for i in range(7)] + [(1296, 424, 173, 282)]
for i, cell in enumerate(SIDES):
    PANES["side%d" % i] = ("+y", POSTS[i + 1], POSTS[i], 1.34, 2.45, cell)
FAR = {"-x": 6.0, "+x": 6.0, "+y": 4.5, "-y": 4.5}
EYE = 1.62
dice = random.Random(5)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def paint(name, colour, rough=.6, metal=0., glow=0., grain=0., size=40., thin=0.):
    """colour as in the picture (sRGB hex); grain: unevenness of colour and surface; thin: how much light comes through."""
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]
    c = [((int(colour[i:i + 2], 16) / 255 + .055) / 1.055) ** 2.4 if colour[i:i + 2] > "0a" else 0 for i in (0, 2, 4)] + [1]
    b.inputs["Base Color"].default_value = c; b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    if glow:
        b.inputs["Emission Color"].default_value = c; b.inputs["Emission Strength"].default_value = glow
    if grain:
        where, noise, mix, bump = (t.nodes.new("ShaderNode" + n) for n in ("TexCoord", "TexNoise", "MixRGB", "Bump"))
        noise.inputs["Scale"].default_value = size; noise.inputs["Detail"].default_value = 6
        mix.blend_type = "MULTIPLY"; mix.inputs[0].default_value = min(1, grain); mix.inputs[1].default_value = c
        t.links.new(where.outputs["Object"], noise.inputs["Vector"]); t.links.new(noise.outputs["Fac"], mix.inputs[2]); t.links.new(mix.outputs[0], b.inputs["Base Color"])
        bump.inputs["Strength"].default_value = .35 * grain; bump.inputs["Distance"].default_value = .01
        t.links.new(noise.outputs["Fac"], bump.inputs["Height"]); t.links.new(bump.outputs[0], b.inputs["Normal"])
    if thin:
        through, both = t.nodes.new("ShaderNodeBsdfTranslucent"), t.nodes.new("ShaderNodeMixShader"); through.inputs["Color"].default_value = c; both.inputs[0].default_value = thin
        t.links.new(b.outputs[0], both.inputs[1]); t.links.new(through.outputs[0], both.inputs[2]); t.links.new(both.outputs[0], t.nodes["Material Output"].inputs["Surface"])
    return m


SEAT, SEAT2 = paint("seat", "5b1f24", .8, grain=.7, size=60), paint("seat worn", "6d2f2c", .85, grain=.9, size=30)
COVER, SHELL, WALLS = paint("cover", "e9e4d6", .9, grain=.35, size=25, thin=.15), paint("shell", "24262a", .5), paint("walls", "b9ad95", .6, grain=.35, size=6)
ROOF, DECK, CHROME = paint("roof", "d6cfbd", .7, grain=.3, size=5), paint("deck", "3a3a3c", .5, grain=.6, size=20), paint("chrome", "c9cbce", .22, 1)
CURTAIN, VELVET, FRINGE = paint("curtain", "c79a52", .9, grain=.4, size=70, thin=.6), paint("velvet", "7d1319", .85, grain=.4, size=90, thin=.25), paint("fringe", "d8a93c", .5, .2)
DASH, LAMP, DIALS = paint("dash", "17181a", .45, grain=.3, size=90), paint("lamp", "ffe3bd", glow=24), paint("dials", "ffb163", glow=2.2)
CAP, MASK, SKIN, HAIR, PUPIL = paint("cap", "1f2f4d", .9, grain=.3, size=80), paint("mask", "8fb4c2", .9, grain=.2, size=60), paint("skin", "a8744f", .55, grain=.3, size=45), paint("hair", "1a1715", .8, grain=.8, size=160), paint("eye", "120c0a", .2)
BOARD, LETTERS = paint("board", "e8e2d0", .8, glow=.2, grain=.35, size=18), paint("letters", "b3151b", .8, glow=.16)
NIGHT = paint("night glass", "020304", .05)
BAGS = [paint("bag%d" % i, c, .85, grain=.6, size=30) for i, c in enumerate(("8a6a43", "9b7a4e", "2c3d5e", "4d5a3a", "7c2b2b", "55585c", "b7a88a", "1f5a57"))]


def add(mesh, material, at=(0, 0, 0), turn=(0, 0, 0), smooth=True):
    o = bpy.data.objects.new(material.name, mesh); o.location = at; o.rotation_euler = [math.radians(a) for a in turn]
    if not mesh.materials: mesh.materials.append(material)
    mesh.polygons.foreach_set("use_smooth", [smooth] * len(mesh.polygons)); scene.collection.objects.link(o)
    return o


def box(at, size, material, round_=.012, turn=(0, 0, 0)):
    me = bpy.data.meshes.new("box"); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=size, verts=bm.verts[:])
    if round_: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(round_, min(size) * .48), segments=4 if round_ > .02 else 2, profile=.5, affect="EDGES")
    bm.to_mesh(me); bm.free()
    o = add(me, material, at, turn, round_ > .02)
    return o


def tube(points, radius, material):
    c = bpy.data.curves.new("tube", "CURVE"); c.dimensions = "3D"; c.bevel_depth = radius; c.bevel_resolution = 4; c.use_fill_caps = True
    s = c.splines.new("POLY"); s.points.add(len(points) - 1)
    for p, q in zip(s.points, points): p.co = (*q, 1)
    o = bpy.data.objects.new("tube", c); c.materials.append(material); scene.collection.objects.link(o); return o


def sheet(at, across, down, material, thick=.003):
    """Cloth: at(u, v) for u and v from 0 to 1."""
    bm = bmesh.new(); g = [[bm.verts.new(at(i / across, j / down)) for i in range(across + 1)] for j in range(down + 1)]
    for j in range(down):
        for i in range(across): bm.faces.new((g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]))
    me = bpy.data.meshes.new("cloth"); bm.to_mesh(me); bm.free(); o = add(me, material)
    if thick: o.modifiers.new("thick", "SOLIDIFY").thickness = thick
    return o


def clothes(m):
    """The pictures of the man's clothes and hands. His face is not used: it may be that of a real person (TPA-083 in the ledger), so the head gets a skin of our own."""
    m.use_nodes = True; t = m.node_tree; t.nodes.clear(); new = lambda n: t.nodes.new("ShaderNode" + n); b, out, tint, normal = new("BsdfPrincipled"), new("OutputMaterial"), new("MixRGB"), new("NormalMap")
    colour, relief = (new("TexImage") for _ in "ab"); b.inputs["Roughness"].default_value = .7; t.links.new(b.outputs[0], out.inputs[0])
    for node, kind in ((colour, "color"), (relief, "normal")): node.image = bpy.data.images.load(os.path.join(MAN, "Textures", "m009_body_%s.tga" % kind))
    relief.image.colorspace_settings.name = "Non-Color"; tint.blend_type = "MULTIPLY"; tint.inputs[0].default_value = 1; tint.inputs[2].default_value = (.78, .68, .58, 1)
    t.links.new(colour.outputs[0], tint.inputs[1]); t.links.new(tint.outputs[0], b.inputs["Base Color"]); t.links.new(relief.outputs[0], normal.inputs[1]); t.links.new(normal.outputs[0], b.inputs["Normal"])


SEATS = {}


def seat(x, y, floor=FLOOR, worn=False, cover=True, lean=12):
    """Faces the nose. The first of its kind is built, the others are copies."""
    key = (worn, cover, lean)
    if key not in SEATS:
        cloth, s, c = SEAT2 if worn else SEAT, math.sin(math.radians(lean)), math.cos(math.radians(lean)); parts = [
            box((-.03, 0, .44), (.47, .445, .14), cloth, .05), box((.21 + .36 * s, 0, .48 + .36 * c), (.12, .445, .76), cloth, .05, (0, lean, 0)), box((0, 0, .19), (.26, .34, .36), SHELL, .03),
            box((-.04, .235, .64), (.33, .04, .05), SHELL, .019), box((-.04, -.235, .64), (.33, .04, .05), SHELL, .019)]
        if cover: parts.append(box((.21 + .61 * s, 0, .48 + .61 * c), (.142, .41, .27), COVER, .055, (0, lean, 0)))
        SEATS[key] = [(o, o.location.copy()) for o in parts]
        for o in parts: o.hide_render = True
    for o, place in SEATS[key]:
        twin = o.copy(); twin.hide_render = False; twin.location = place + Vector((x, y + dice.uniform(-.004, .004), floor)); twin.rotation_euler.z += math.radians(dice.uniform(-1.5, 1.5)); scene.collection.objects.link(twin)


def curtain(x, wide, side, tied=True, colour=CURTAIN):
    pleats, phase = max(3, int(wide * 26)), dice.random() * 6
    def at(u, v):
        waist = math.exp(-((v - .36) / .13) ** 2) * .55 if tied else 0
        y = 1.10 + .024 * math.sin(6.283 * pleats * u + phase + 1.2 * v) * (1 - .4 * waist)
        return (x + (u - .5) * wide * (1 - waist), side * y, 1.27 + v * (RACK - .03 - 1.27))
    return sheet(at, pleats * 10, 24, colour)


# The shell, open where the panes are. What is nearest to the camera of a picture is left out of it.
SHELLS = {"+y": [], "-y": [], "-x": [], "+x": []}
box((.1, 0, FLOOR - .02), (9.5, 2.4, .04), DECK, 0)
box((.03, 0, CEILING + .02), (9.72, 2.3, .04), ROOF, 0)
for side, name in ((1, "+y"), (-1, "-y")):
    SHELLS[name] += [box((.03, side * (WALL + .02), 1.13), (9.7, .04, .44), WALLS, 0), box((.03, side * (WALL + .035), 1.9), (9.7, .01, 1.2), NIGHT, 0)]
    for x in POSTS[1:-1]:
        post = box((x, side * 1.135, 1.9), (.10, .035, 1.2), WALLS, .012)
        if x < -4 and side < 0: SHELLS[name].append(post)              # there the door is
    tube([(-3.4, side * 1.10, RACK - .035), (4.7, side * 1.10, RACK - .035)], .008, CHROME)
    for i in range(7): box((-2.9 + i * 1.15, side * .80, RACK - .02), (.80, .035, .018), LAMP, .005)
    # The rack, with what people brought along.
    box((.55, side * .925, RACK), (7.9, .43, .024), WALLS, .01)
    for dy, dz in ((.71, .045), (.715, .10)): tube([(-3.4, side * dy, RACK + dz), (4.5, side * dy, RACK + dz)], .009, CHROME)
    for i in range(8): tube([(-3.35 + i * 1.12, side * .715, RACK), (-3.35 + i * 1.12, side * .715, RACK + .1), (-3.35 + i * 1.12, side * .73, CEILING)], .007, CHROME)
    x = -3.2
    while x < 4.2:
        w, h = dice.uniform(.24, .52), dice.uniform(.12, .22)
        if dice.random() < .74: box((x + w / 2, side * dice.uniform(.90, .96), RACK + .013 + h / 2), (w, dice.uniform(.26, .34), h), dice.choice(BAGS), dice.choice((.008, .06, .08)), (0, 0, dice.uniform(-7, 7)))
        x += w + dice.uniform(.03, .3)
SHELLS["+x"].append(box((4.92, 0, 1.9), (.02, 2.3, 1.3), NIGHT, 0)); box((4.88, 0, 1.06), (.04, 2.3, .26), WALLS, 0)
SHELLS["-x"].append(box((-4.87, 0, 1.85), (.02, 2.3, 1.35), NIGHT, 0))

# Two rows of lamps in the ceiling; not every one of them is still alive.
for side in (-1, 1):
    for i in range(7):
        x = -2.85 + i * 1.15
        box((x, side * .30, CEILING - .006), (1.02, .15, .03), CHROME, .01)
        box((x, side * .30, CEILING - .018), (.95, .11, .02), LAMP if (side, i) not in ((1, 1), (-1, 5)) else COVER, .008)

for r in range(9):
    for y in (-.88, -.42, .42, .88):
        if (r, y) != (0, -.42) and (r, y) != (0, -.88): seat(-3.05 + r * .82, y, worn=dice.random() < .35, cover=dice.random() < .93, lean=dice.choice((12, 12, 12, 16)))
for y in (-.9, -.45, 0, .45, .9): seat(4.32, y, lean=12)

wide = {("+", 1): .26, ("+", 2): .24, ("+", 3): .28, ("+", 4): .24, ("+", 5): .26, ("+", 6): .24, ("+", 7): .50, ("+", 8): .30}
for side in (-1, 1):
    for i in range(1, 9):
        w = wide["+", i] if side > 0 else dice.choice((.24, .26, .5))
        if side < 0 and i == 1: continue
        curtain(POSTS[i] + (w / 2 + .03), w, side, w < .4)
        if i > 1 and w < .4: curtain(POSTS[i] - .15, .22, side)
for side in (-1, 1): sheet(lambda u, v, s=side: (4.80 + .02 * math.sin(6.283 * 6 * u), s * (1.12 - .24 * u * (1 - .45 * math.exp(-((v - .4) / .15) ** 2))), 1.2 + v * 1.27), 60, 20, CURTAIN)

# The place of the driver: the dashboard, the wheel, a red valance with its fringe, a board that tells everybody what the coach is for.
box((-4.60, 0, 1.06), (.46, 2.2, .30), DASH, .06, (0, -6, 0)); box((-4.44, -.55, 1.25), (.24, .56, .13), DASH, .045)
box((-4.325, -.55, 1.26), (.012, .40, .075), DIALS, 0); box((-3.42, -.60, 1.38), (.04, .98, .80), WALLS, .015)
tube([(-3.42, -1.08, 1.86), (-3.42, -.12, 1.86), (-3.42, -.12, 1.0)], .016, CHROME)
seat(-3.72, -.55, .80, lean=10)
bpy.ops.mesh.primitive_torus_add(location=(-4.12, -.55, 1.44), rotation=(0, math.radians(32), 0), major_radius=.235, minor_radius=.015, major_segments=64, minor_segments=12)
wheel = bpy.context.object; wheel.data.materials.append(DASH)
for a in (90, 210, 330):
    tip = Euler((0, math.radians(32), 0)).to_matrix() @ Vector((.23 * math.cos(math.radians(a)), .23 * math.sin(math.radians(a)), 0)); tube([(-4.12, -.55, 1.44), tuple(Vector((-4.12, -.55, 1.44)) + tip)], .013, DASH)
tube([(-4.12, -.55, 1.44), (-4.32, -.55, 1.12)], .03, DASH)
hem = lambda u: 2.365 - .055 * abs(math.sin(math.pi * u * 7))
sheet(lambda u, v: (-4.70 + .012 * math.sin(6.283 * 42 * u), 1.06 - 2.12 * u, hem(u) + v * (2.53 - hem(u))), 420, 8, VELVET)
sheet(lambda u, v: (-4.712 + .006 * math.sin(6.283 * 150 * u), 1.06 - 2.12 * u, hem(u) - .045 + .055 * v), 900, 2, FRINGE)
tube([(-4.66, .24, 2.52), (-4.66, .24, 2.20)], .002, FRINGE); box((-4.66, .24, 2.16), (.012, .075, .075), VELVET, .004, (45, 0, 0)); tube([(-4.66, .24, 2.11), (-4.66, .24, 2.01)], .008, FRINGE)
box((-4.745, .62, 1.345), (.012, .74, .25), BOARD, .003, (0, 9, 0))
text = bpy.data.curves.new("board", "FONT"); text.body = "CỨU HỘ"; text.font = bpy.data.fonts.load(os.path.join(ROOT, "Assets/GameZombie/UI/Fonts/BeVietnamPro-Bold.ttf")); text.size = .165; text.align_x = text.align_y = "CENTER"; text.extrude = .001
sign = bpy.data.objects.new("board", text); text.materials.append(LETTERS); sign.location = (-4.7535, .62, 1.338); sign.rotation_euler = (math.radians(90), 0, math.radians(-90)); sign.rotation_euler = (Euler((0, math.radians(9), 0)).to_matrix() @ sign.rotation_euler.to_matrix()).to_euler(); scene.collection.objects.link(sign)
box((-4.62, -.02, 1.29), (.12, .24, .09), BAGS[7], .01, (0, 0, 14)); box((-4.60, -.98, 1.30), (.09, .09, .13), CHROME, .03)

# The driver: a man of the Rocketbox library (TPA-083) with both hands on the wheel, in a cap and a mask. He looks to the yard, where the team waits.
y, front = -.55, V(-1, 0, 0)
man = person(os.path.join(MAN, "Export", "Male_Adult_05.fbx"), 0, facing=front); man.a.animation_data_clear(); place(man.a, V(-3.60, y, 1.27) - man.pos("Pelvis"), front)
people = [o for o in bpy.data.objects if o.type == "MESH" and o.find_armature() == man.a]
for o in people:
    names = [slot.material.name.lower() for slot in o.material_slots]; bm = bmesh.new(); bm.from_mesh(o.data)          # what is cut out of pictures, lashes and hair, goes
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if "opacity" in names[f.material_index]], context="FACES"); bm.to_mesh(o.data); bm.free()
    for slot, name in zip(o.material_slots, names):
        if "head" in name: slot.material = SKIN
        elif "body" in name and slot.material.node_tree and not any(n.type == "MIX_RGB" for n in slot.material.node_tree.nodes): clothes(slot.material)
    print("MAN", o.name, names)
for part, lean in (("Spine", 4), ("Spine1", 4), ("Neck", 4)): man.turn(part, V(1, 0, 0), lean)
for side, k in (("L", -1), ("R", 1)):
    man.aim(side + " Thigh", side + " Calf", V(-1, k * .16, -.06)); man.aim(side + " Calf", side + " Foot", V(-.30, 0, -1))
    man.ik(side + " UpperArm", side + " Forearm", side + " Hand", V(-4.035, y + k * .235, 1.505), V(.1, k * .55, -1)); man.hand(side, V(-.80, -k * .35, -.45), V(-.25, -k * .75, .60)); man.curl(side, {i: (34, 48, 30) for i in range(1, 5)})
man.turn("Neck", V(0, 0, 1), 7); man.turn("Head", V(0, 0, 1), 10); man.turn("Head", V(1, 0, 0), 4)
bpy.context.view_layer.update(); deps = bpy.context.evaluated_depsgraph_get(); points, faces = [], []
for o in people:
    e = o.evaluated_get(deps); me = e.to_mesh(); first = len(points); points += [e.matrix_world @ v.co for v in me.vertices]; faces += [[first + i for i in p.vertices] for p in me.polygons]; e.to_mesh_clear()
tree = BVHTree.FromPolygons(points, faces); neck = man.pos("Head"); head = [p for p in points if p.z > neck.z + .02 and (p.xy - neck.xy).length < .19]
top = max(p.z for p in head); skull = [p for p in head if p.z > top - .08]; look = Matrix.Rotation(math.radians(17), 3, "Z"); nose = max((p for p in head if top - .20 < p.z < top - .10), key=lambda p: p.dot(look @ front))
cx, cy = ((min(getattr(p, a) for p in skull) + max(getattr(p, a) for p in skull)) / 2 for a in "xy"); hx, hy = ((max(getattr(p, a) for p in skull) - min(getattr(p, a) for p in skull)) / 2 + .011 for a in "xy"); rim = top - .072


def around(angle, rx, ry, z):
    return Vector((cx, cy, z)) + look @ Vector((-math.cos(angle) * rx, -math.sin(angle) * ry, 0))


sheet(lambda u, v: around(6.283 * u, hx * (1 - v ** 2.6) ** .45, hy * (1 - v ** 2.6) ** .45, rim + v * (top + .016 - rim)), 64, 14, CAP)
sheet(lambda u, v: around((u - .5) * 2.0, hx + .072 * v * math.cos((u - .5) * 2.4), hy + .03 * v, rim + .006 - .022 * v - .020 * ((u - .5) * 2) ** 2), 32, 6, CAP, .004)


def on_head(angle, z, off):
    way = look @ Vector((-math.cos(angle), -math.sin(angle), 0)); axis = Vector((cx, cy, z)); hit = tree.ray_cast(axis + way * .30, -way, .29)[0]
    return (hit if hit else axis + way * .085) + way * off


def cloth(u, v):
    """The mask lies on the face, from under the chin to the bridge of the nose."""
    side = abs(u - .5) * 2; return on_head((u - .5) * 2.7, nose.z - .032 + .012 * side + (v - .5) * (.100 - .062 * side ** 2), .015 - .009 * side)


m = sheet(cloth, 36, 14, MASK, .002).modifiers.new("soft", "SMOOTH"); m.factor, m.iterations = .5, 4
sheet(lambda u, v: on_head(1.62 + u * 3.04, nose.z - .045 + .03 * abs(u - .5) * 2 + v * (rim + .01 - nose.z + .045 - .03 * abs(u - .5) * 2), .005), 48, 14, HAIR, 0)
for k in (-1, 1):
    for up, wide, high, colour in ((.036, .013, .0046, PUPIL), (.053, .019, .0036, HAIR)):
        o = add(bpy.data.meshes.new("eye"), colour, on_head(k * .36, nose.z + up, -.001), (0, 0, 17 + k * 14)); bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1); bmesh.ops.scale(bm, vec=(.004, wide, high), verts=bm.verts[:]); bm.to_mesh(o.data); bm.free()
# The way in: two steps under the door.
for dy, z in ((-1.02, .70), (-.80, .83)): box((-4.25, dy, z), (.80, .30, .03), DECK, .008); box((-4.25, dy - .145, z + .012), (.80, .02, .012), CHROME, .003)
box((-4.25, -.62, .85), (.80, .03, .26), WALLS, 0)

light = bpy.data.lights.new("dials", "AREA"); light.energy = .35; light.size = .3; light.color = (1, .62, .32); o = bpy.data.objects.new("dials", light); o.location = (-4.28, y, 1.34); o.rotation_euler = (0, math.radians(-118), 0); scene.collection.objects.link(o)
step = bpy.data.lights.new("step", "AREA"); step.energy = 5; step.size = .25; step.color = (1, .84, .62); o = bpy.data.objects.new("step", step); o.location = (-4.25, -1.0, 2.36); scene.collection.objects.link(o)
yard = bpy.data.lights.new("yard", "AREA"); yard.energy = 26; yard.size = 3; yard.color = (.72, .84, 1); o = bpy.data.objects.new("yard", yard); o.location = (-9, 1.2, 4.2); o.rotation_euler = (Vector((-4.4, 0, 1.5)) - o.location).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o)

scene.world = bpy.data.worlds.new("night"); scene.world.use_nodes = True; scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.010, .014, .024, 1)
scene.render.engine = "CYCLES"; scene.cycles.device = "CPU"; scene.cycles.samples = SAMPLES; scene.cycles.use_denoising = True; scene.cycles.use_adaptive_sampling = True; scene.cycles.adaptive_threshold = .03
scene.cycles.max_bounces = 6; scene.cycles.sample_clamp_indirect = 4; scene.render.use_persistent_data = True; scene.render.threads_mode = "FIXED"; scene.render.threads = 10
scene.view_settings.view_transform = "Standard"; scene.view_settings.exposure = float(os.environ.get("GZ_EXPOSURE", "0")); scene.render.image_settings.file_format = "PNG"; scene.render.image_settings.color_mode = "RGB"
camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera")); scene.collection.objects.link(camera); scene.camera = camera
PLANE = {"-x": -4.856, "+x": 4.905, "+y": 1.165, "-y": -1.242}
LOOK = {"-x": (90, 0, -90), "+x": (90, 0, 90), "+y": (90, 0, 180), "-y": (90, 0, 0)}


def shoot(name):
    side, a, b, low, top, (_, _, w, h) = PANES[name]; middle, wide_ = (a + b) / 2, abs(b - a); out = FAR[side] * (-1 if side[0] == "-" else 1)
    camera.location = (PLANE[side] + out, middle, EYE) if side[1] == "x" else (middle, PLANE[side] + out, EYE); camera.rotation_euler = [math.radians(v) for v in LOOK[side]]
    lens = camera.data; lens.sensor_fit = "HORIZONTAL"; lens.sensor_width = 36; lens.lens = 36 * FAR[side] / wide_; lens.shift_x = 0; lens.shift_y = ((low + top) / 2 - EYE) / wide_; lens.clip_start = FAR[side] - .02; lens.clip_end = 40
    for which, near in SHELLS.items():
        for o in near: o.hide_render = which == side
    scene.render.resolution_x, scene.render.resolution_y = max(8, round(w * SCALE)), max(8, round(h * SCALE)); scene.render.pixel_aspect_y = (wide_ / w) and ((top - low) / h) / (wide_ / w)
    scene.render.filepath = os.path.join(WORK, name + ".png"); bpy.ops.render.render(write_still=True)
    print("PANE", name, scene.render.resolution_x, scene.render.resolution_y, flush=True)


def read(name):
    image = bpy.data.images.load(os.path.join(WORK, name + ".png"), check_existing=False); w, h = image.size; flat = np.empty(w * h * 4, np.float32); image.pixels.foreach_get(flat); bpy.data.images.remove(image)
    return flat.reshape(h, w, 4)[::-1, :, :3].copy()


def blur(a, r):
    k = np.exp(-np.linspace(-2, 2, 2 * r + 1) ** 2); k /= k.sum()
    for axis in (0, 1): a = np.apply_along_axis(lambda v: np.convolve(np.pad(v, r, mode="wrap"), k, "valid"), axis, a)
    return a


def dirt(name, picture, noise):
    """Dust on the glass: a veil that takes some light and gives a little back, wiped where the wipers go."""
    h, w = picture.shape[:2]; y, x = np.mgrid[0:h, 0:w]; u, v = x / w, 1 - y / h; n = np.resize(noise, (h, w)) if min(noise.shape) < max(h, w) else noise[:h, :w]
    veil = .05 + .13 * n + .22 * np.clip(1 - np.minimum(np.minimum(u, 1 - u) * 2.2, np.minimum(v, 1 - v)) / .09, 0, 1)
    if name == "front":
        for foot in (.27, .73):
            far = np.hypot((u - foot) * 2.2352, v * 1.32 - .02); veil *= 1 - .75 * np.clip((.80 - far) / .03, 0, 1) * np.clip((far - .16) / .03, 0, 1)
    return np.clip(picture * (1 - veil[..., None]) + veil[..., None] * np.array([.075, .066, .052]), 0, 1)


for name in ONLY or PANES: shoot(name)
if not ONLY:
    grains = np.random.default_rng(7); noise = blur(grains.random((1200, 1200)), 60); noise = np.clip((noise - np.percentile(noise, 4)) / (np.percentile(noise, 96) - np.percentile(noise, 4)), 0, 1)
    W, H = round(SIZE[0] * SCALE), round(SIZE[1] * SCALE); atlas = np.zeros((H, W, 3), np.float32) + np.array([.12, .09, .06], np.float32); edge = max(1, round(4 * SCALE))
    for name, pane in PANES.items():
        x, y, _, _ = (round(v * SCALE) for v in pane[5]); picture = np.pad(dirt(name, read(name), noise), ((edge, edge), (edge, edge), (0, 0)), mode="edge"); x, y = x - edge, y - edge; h, w = picture.shape[:2]
        atlas[max(0, y):y + h, max(0, x):x + w] = picture[max(0, -y):H - y, max(0, -x):W - x][:H - max(0, y), :W - max(0, x)]
    image = bpy.data.images.new("atlas", W, H, alpha=False); image.pixels.foreach_set(np.dstack([atlas, np.ones((H, W))])[::-1].astype(np.float32).ravel()); image.filepath_raw = OUT; image.file_format = "PNG"; image.save()
    bright = atlas.max(2); print("ATLAS", OUT, W, H, "p50 %.3f p95 %.3f" % (np.percentile(bright, 50), np.percentile(bright, 95)))
