"""Portraits for the subtitles and the team list, from the game's own models (read only).

Six survivors, the boss (Showman), and two voices that never show a face: the ward loudspeaker and the bus radio.

  bash .tmp/turn-blender.sh hoa-si cmd //c "tools\\blender.cmd -b --factory-startup --python-exit-code 1 \
      --python tools\\art\\portrait_render.py -- Tam"

One person per run, to keep memory low. Writes .tmp/art/portraits/src/<Name>.png (1024 px, transparent); portraits.py
puts it on the background and makes the game files.

With "half" before the names: from the belt up, 3:4, for the screen where a job is chosen. Writes src/<Name>_Half.png.
"""
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cards_rig import *  # noqa: E402,F403

FOLDER = os.environ.get("GZ_SURVIVORS") or os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Survivors")
# model; body turn; spine lean forward and sideways; head: down, tilt, turn towards the lens; camera height; frame moved down and right
PEOPLE = {
    "Tam": dict(model="Worker", yaw=30, lean=3, side=0, down=5, tilt=0, look=-20, cam=.02),        # level, says little
    "Hanh": dict(model="Nurse", yaw=34, lean=-3, side=0, down=-4, tilt=0, look=-4, cam=-.03, drop=.034),      # chin up, in charge
    "Khoa": dict(model="Doctor", yaw=36, lean=-4, side=-2, down=-2, tilt=8, look=-18, cam=.03, drop=.024, shift=.012),     # polite, leaning away
    "Bay": dict(model="Guard", yaw=28, lean=11, side=2, down=0, tilt=-6, look=-14, cam=.05, drop=.012),        # old back, looks up from under the cap
    "Linh": dict(model="Vendor", yaw=34, lean=4, side=3, down=-6, tilt=-9, look=-8, cam=-.02),      # head cocked, haggling
    "Vinh": dict(model="Mechanic", yaw=24, lean=8, side=-3, down=2, tilt=10, look=-12, cam=.01, drop=.032, shift=.014),    # leaning in
    "Showman": dict(name="Special_Showman", folder=os.path.join(ROOT, ".tmp", "ws", "next", "Assets", "GameZombie", "Art", "Characters", "Zombies"),
                    yaw=32, lean=-2, side=0, down=-3, tilt=-5, look=-14, cam=-.05, width=.66, drop=-.055),   # chin up to the gallery
    "Guard": dict(name="Special_Guard", folder=os.path.join(ROOT, ".tmp", "ws", "next", "Assets", "GameZombie", "Art", "Characters", "Zombies"),
                  yaw=30, lean=8, side=2, down=4, tilt=7, look=-16, cam=.02),      # neck gone slack
}


HALF_HEIGHT = .80                                                  # metres, from the belt to over the hat


def material(folder, name):
    m = bpy.data.materials.new("look")
    m.use_nodes = True
    n, link = m.node_tree.nodes, m.node_tree.links.new
    b = n["Principled BSDF"]

    def tex(kind, data):
        t = n.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(folder, f"T_{name}_{kind}.png"))
        t.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        t.image.alpha_mode = "CHANNEL_PACKED"
        if not name.startswith("Survivor_"):                       # the six keep their pores and strands
            t.image.scale(1024, 1024)
        return t

    bc, nm, mos = tex("BC", False), tex("N", True), tex("MOS", True)
    link(bc.outputs[0], b.inputs["Base Color"])
    cut = n.new("ShaderNodeMath")
    cut.operation = "GREATER_THAN"
    cut.inputs[1].default_value = .4
    link(bc.outputs[1], cut.inputs[0])
    link(cut.outputs[0], b.inputs["Alpha"])
    bump = n.new("ShaderNodeNormalMap")
    link(nm.outputs[0], bump.inputs[1])
    link(bump.outputs[0], b.inputs["Normal"])
    flip = n.new("ShaderNodeMath")
    flip.operation = "SUBTRACT"
    flip.inputs[0].default_value = 1
    link(mos.outputs[1], flip.inputs[1])
    link(flip.outputs[0], b.inputs["Roughness"])
    glow = os.path.join(folder, f"T_{name}_E.png")
    if os.path.exists(glow):
        e = tex("E", False)
        link(e.outputs[0], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = 1.6
    return m


def dress(folder, name):
    """Materials for one person: the body, and in a second slot what the person carries."""
    looks = [material(folder, name)]
    if os.path.exists(os.path.join(folder, f"T_{name}_Gear_BC.png")):
        looks.append(material(folder, name + "_Gear"))
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        if len(looks) == 1:
            give(o, looks[0])
            continue
        for i, m in enumerate(looks[:len(o.data.materials)]):       # in place: the faces keep their slot numbers
            o.data.materials[i] = m
        # Clothes and gear are fine meshes that bring their own normals; only the head and the hands need the extra smoothing.
        for m in list(o.modifiers):
            if m.type == "WELD":
                o.modifiers.remove(m)
            elif m.type == "SUBSURF":
                m.use_custom_normals = True
                m.boundary_smooth = "ALL"
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.separate(type="MATERIAL")
        bpy.ops.object.mode_set(mode="OBJECT")
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        if len(looks) > 1 and len(o.data.polygons) and o.material_slots[o.data.polygons[0].material_index].material == looks[1]:
            for m in [m for m in o.modifiers if m.type == "SUBSURF"]:
                o.modifiers.remove(m)


def area(target, offset, size, power, colour):
    d = bpy.data.lights.new("L", "AREA")
    d.size, d.energy, d.color = size, power, colour
    o = bpy.data.objects.new("L", d)
    bpy.context.collection.objects.link(o)
    o.location = target + offset
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, -1)).rotation_difference(-offset.normalized())


def plain(name, colour, rough=.6, metal=0., glow=0.):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*colour, 1)
    b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = rough, metal
    if glow:
        b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (*colour, 1), glow
    return m


def worn(m, dark, scale=18., bump=.15, amount=.5):
    """Break up a flat paint with grime and a rough surface."""
    n, link = m.node_tree.nodes, m.node_tree.links.new
    b = n["Principled BSDF"]
    t = n.new("ShaderNodeTexNoise")
    t.inputs["Scale"].default_value, t.inputs["Detail"].default_value = scale, 8
    ramp = n.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = .5 - amount * .25, .5 + amount * .25
    ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (*dark, 1), b.inputs["Base Color"].default_value
    c = n.new("ShaderNodeTexCoord")
    link(c.outputs["Object"], t.inputs["Vector"]), link(t.outputs["Fac"], ramp.inputs[0]), link(ramp.outputs[0], b.inputs["Base Color"])
    u = n.new("ShaderNodeBump")
    u.inputs["Strength"].default_value, u.inputs["Distance"].default_value = bump, .004
    link(t.outputs["Fac"], u.inputs["Height"]), link(u.outputs[0], b.inputs["Normal"])
    return m


def give(o, m):
    o.data.materials.clear()
    o.data.materials.append(m)
    return o


def ball(m, at, size, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, location=at, rotation=rot)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.shade_smooth()
    return give(o, m)


def rod(m, a, b, radius, end=None):
    a, b = Vector(a), Vector(b)
    o = lathe([(0, 0), (radius, 0), (radius if end is None else end, (b - a).length), (0, (b - a).length)], 32, "Rod")
    o.matrix_world = Matrix.Translation(a) @ Z.rotation_difference((b - a).normalized()).to_matrix().to_4x4()
    return give(o, m)


def wire(m, points, radius):
    cu = bpy.data.curves.new("Wire", "CURVE")
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution, cu.use_fill_caps = "3D", radius, 4, True
    sp = cu.splines.new("NURBS")
    sp.points.add(len(points) - 1)
    for p, q in zip(sp.points, points):
        p.co = (*q, 1)
    sp.use_endpoint_u, sp.order_u = True, 4
    o = bpy.data.objects.new("Wire", cu)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(m)
    return o


def block(m, at, size, bevel=.003, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at, rotation=rot)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    b = o.modifiers.new("B", "BEVEL")
    b.width, b.segments = bevel, 4
    bpy.ops.object.shade_smooth()
    return give(o, m)


def studio(who, target, view, scale=1.):
    """The same light for everybody; scale is the size of the subject against a head."""
    s = bpy.context.scene
    side = view.cross(Z).normalized()
    bg = s.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value, bg.inputs[1].default_value = (.10, .12, .16, 1), .55
    k, e = scale, scale * scale
    area(target, (-view * 1.0 - side * .70 + Z * .55) * k, .55 * k, 24 * e, (1, .74, .50))        # warm key, from the front
    area(target, (view * .75 + side * .85 + Z * .40) * k, .40 * k, 105 * e, (.42, .66, 1))         # cold rim behind
    area(target, (view * .80 - side * .80 + Z * .60) * k, .30 * k, 40 * e, (.42, .66, 1))
    area(target, (-view * 1.1 - side * .25 - Z * .35) * k, .70 * k, 7 * e, (1, .84, .68))           # low fill, for eyes under a brim


def finish(who, size=(1024, 1024)):
    s = bpy.context.scene
    s.render.engine = "BLENDER_EEVEE_NEXT"
    s.eevee.taa_render_samples = 64
    s.eevee.use_shadows = True
    s.render.film_transparent = True
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"
    s.render.resolution_x, s.render.resolution_y = size
    s.render.image_settings.color_mode = "RGBA"
    s.render.filepath = os.path.join(ROOT, ".tmp", "art", "portraits", "src", who + ".png")
    bpy.ops.render.render(write_still=True)


def bust(who, half=False):
    p = PEOPLE[who]
    name = p.get("name") or "Survivor_" + p["model"]
    folder = os.path.join(p.get("folder", FOLDER), name)
    r = person(os.path.join(folder, f"MS_{name}.fbx"), 1)
    dress(folder, name)
    for part, k in (("Spine1", .5), ("Spine2", .5), ("Neck", -.3)):
        r.turn(part, X, p["lean"] * k)
        r.turn(part, Y, p["side"] * k)
    r.turn("Head", X, p["down"] - p["lean"] * .4)
    r.turn("Head", Y, p["tilt"])
    r.turn("Neck", Z, -p["look"] * .4)
    r.turn("Head", Z, -p["look"] * .6)
    for side, k in (("L", 1), ("R", -1)):                          # arms down, out of the picture
        r.aim(f"{side} UpperArm", f"{side} Forearm", V(k * .20, -.05, -1))
        r.aim(f"{side} Forearm", f"{side} Hand", V(k * .05, -.35, -1))
    a = math.radians(p["yaw"])
    view = V(-math.sin(a), math.cos(a), -p["cam"])                 # they face the left of the picture
    head = r.pos("Head")
    aim = V(head.x, head.y, r.pos("Neck").z + .112 - p.get("drop", 0))
    side = view.cross(Z).normalized()
    if half:                                                       # the same height for everybody: a hat of a hand's breadth fits above
        camera(V(head.x, head.y, r.pos("Neck").z - .04) + side * p.get("half", 0), view, HALF_HEIGHT, persp=80)
    else:
        camera(aim + side * (p.get("shift", 0) - .012), view, p.get("width", .50), persp=80)
    studio(who, head + Z * .06, view)
    if who == "Showman":                                           # footlights
        face = head + Z * .04
        area(face, -view * .55 - side * .30 - Z * .62, .35, 26, (1, .10, .42))
        area(face, -view * .35 + side * .60 - Z * .50, .30, 20, (.48, .16, 1))


def ward():
    """The ward loudspeaker on its pole, a tangle of wires and a tabby on the crossbar."""
    grey = worn(plain("horn", (.42, .45, .44), .55, .3), (.20, .13, .08), 14, .1, .7)
    inside = worn(plain("inside", (.17, .18, .18), .7), (.07, .05, .04), 20)
    concrete = worn(plain("pole", (.34, .33, .31), .95), (.15, .14, .13), 9, .5, .9)
    steel = worn(plain("steel", (.24, .22, .20), .6, .6), (.20, .08, .03), 24, .2, .8)
    black = plain("cable", (.015, .015, .017), .45)
    pole = lathe([(.085, -1.2), (.080, 1.2)], 48, "Pole")
    give(pole, concrete)
    pole.location = (.10, .10, 0)
    bar = block(steel, (0, 0, -.015), (1.5, .055, .05), .006)
    for x in (.02, .18):                                           # clamp round the pole
        rod(steel, (x, -.035, -.015), (x, .20, -.015), .007)
    block(steel, (.10, -.036, -.015), (.20, .012, .085), .004)
    # two horns, back to back as they hang in every ward: one to us, one away
    def horn(at, aim, k):
        parts = [lathe([(.205, 0), (.212, .004), (.207, .012), (.150, .055), (.095, .115), (.062, .185), (.050, .235), (.050, .25)], 96, "Bell"),
                 lathe([(.199, .004), (.146, .058), (.092, .115), (.060, .17), (0, .175)], 96, "Throat"),
                 lathe([(.055, .235), (.074, .245), (.080, .27), (.080, .34), (.066, .36), (0, .362)], 64, "Driver"),
                 lathe([(0, .055), (.030, .058), (.044, .085), (.050, .13), (.050, .17)], 64, "Phase")]
        for o, m in zip(parts, (grey, inside, grey, grey)):
            give(o, m)
            o.matrix_world = Matrix.Translation(Vector(at)) @ Z.rotation_difference(-Vector(aim).normalized()).to_matrix().to_4x4() @ Matrix.Scale(k, 4)
        return Vector(at) - Vector(aim).normalized() * .30 * k
    a = horn((-.155, -.235, -.205), (-.42, -1, -.13), 1.0)
    b = horn((.41, -.06, -.17), (1, -.35, -.10), .72)
    rod(steel, a, (a.x + .02, 0, -.03), .011), rod(steel, b, (b.x, .0, -.03), .010)
    # wires: a sagging bundle across, loops and a drop to each horn
    import random
    q = random.Random(9)
    for i in range(11):
        z0, z1, y = .13 + q.uniform(-.10, .13), .16 + q.uniform(-.12, .14), .20 + q.uniform(-.05, .06)
        wire(black, [(-1.0, y + .25, z0 + .10), (-.45, y + .06, z0 - .06 + q.uniform(-.03, .03)), (.06, y - .02, z1 - .02), (.5, y + .08, z1 - .08 + q.uniform(-.03, .03)), (1.1, y + .3, z1 + .12)], q.choice((.0035, .0045, .006)))
    for i in range(6):
        x, w, h = .10 + q.uniform(-.07, .07), q.uniform(.07, .13), q.uniform(.08, .17)
        wire(black, [(x, .0, -.06), (x - w, -.03, -.06 - h * .6), (x - w * .3, -.05, -.06 - h * 1.5), (x + w, -.04, -.06 - h), (x + .02, .0, -.05)], .004)
    for p in (a, b):
        wire(black, [(p.x, p.y, p.z), (p.x + .03, p.y + .02, p.z - .10), (.07, .01, -.24), (.10, .01, -.05)], .0045)
    block(plain("box", (.30, .31, .29), .6, .2), (.13, -.02, -.36), (.13, .07, .17), .008)
    # the tabby, sitting on the bar over the horn
    fur = plain("fur", (.42, .27, .13), .95)
    n, link = fur.node_tree.nodes, fur.node_tree.links.new
    c, m, w, ramp = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeMapping"), n.new("ShaderNodeTexWave"), n.new("ShaderNodeValToRGB")
    w.inputs["Scale"].default_value, w.inputs["Distortion"].default_value, w.inputs["Detail"].default_value = 9.5, 5.0, 3
    w.inputs["Detail Scale"].default_value = 1.6
    w.bands_direction = "Z"
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = .34, .56
    ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (.050, .030, .018, 1), (.42, .27, .13, 1)
    link(c.outputs["Object"], w.inputs["Vector"]), link(w.outputs["Fac"], ramp.inputs[0])
    link(ramp.outputs[0], n["Principled BSDF"].inputs["Base Color"])
    n.remove(m)
    mb = bpy.data.metaballs.new("Cat")
    mb.resolution = mb.render_resolution = .006
    mb.threshold = .25
    cat = bpy.data.objects.new("Cat", mb)
    bpy.context.collection.objects.link(cat)
    def blob(at, r, size=(1, 1, 1)):
        e = mb.elements.new(type="ELLIPSOID")
        e.co, e.radius = at, r * 1.42
        e.size_x, e.size_y, e.size_z = size
    blob((.015, .035, .070), .082, (1, 1.05, .95)), blob((.0, .010, .135), .064, (1, .95, 1.15)), blob((-.006, -.014, .190), .050, (1, .95, 1.1))
    blob((-.012, -.038, .262), .054, (1.08, .95, .92)), blob((-.014, -.080, .246), .026, (1.2, .9, .8))
    blob((-.040, -.040, .100), .022, (.8, .9, 3.0)), blob((.022, -.040, .100), .022, (.8, .9, 3.0))
    blob((-.042, -.058, .018), .021, (1, 1.5, .7)), blob((.022, -.058, .018), .021, (1, 1.5, .7))
    blob((.080, .020, .040), .044, (.8, 1.3, .9)), blob((-.052, .022, .040), .044, (.8, 1.3, .9))
    tail = [(.05, .09, .05), (.13, .07, .02), (.165, .0, -.03), (.150, -.02, -.10), (.165, -.02, -.165), (.195, -.02, -.19)]
    t = wire(fur, tail, .0135)
    bits = [cat, t]
    cat.data.materials.append(fur)
    pink, eye, dark = plain("ear", (.30, .14, .11), .9), plain("eye", (.55, .78, .18), .15, 0, 2.2), plain("slit", (.004, .004, .004), .2)
    for s in (-1, 1):
        ear = lathe([(.026, 0), (.017, .024), (.004, .046), (0, .048)], 32, "Ear")
        give(ear, fur)
        ear.matrix_world = Matrix.Translation(V(-.012 + s * .034, -.034, .296)) @ Matrix.Rotation(math.radians(s * 17), 4, "Y") @ Matrix.Diagonal((1, .55, 1, 1))
        inner = lathe([(.017, 0), (.010, .018), (0, .034)], 32, "In")
        give(inner, pink)
        inner.matrix_world = Matrix.Translation(V(-.012 + s * .034, -.043, .299)) @ Matrix.Rotation(math.radians(s * 17), 4, "Y") @ Matrix.Diagonal((1, .4, 1, 1))
        bits += [ear, inner, ball(eye, (-.012 + s * .0225, -.0835, .271), (.0118, .007, .0105)), ball(dark, (-.012 + s * .0225, -.0895, .271), (.0030, .003, .0088))]
    bits += [ball(pink, (-.014, -.1055, .251), (.0065, .004, .0045))]
    white = plain("whisker", (.8, .8, .76), .6)
    for s in (-1, 1):
        for i in range(3):
            bits.append(rod(white, (-.014 + s * .020, -.098, .243 - i * .004), (-.014 + s * .080, -.092, .252 - i * .011), .0007, .0002))
    g = bpy.data.objects.new("CatRoot", None)
    bpy.context.collection.objects.link(g)
    for o in bits:
        o.parent = g
    g.location, g.scale = (-.235, -.005, .010), (1.18,) * 3
    g.rotation_euler = (0, 0, math.radians(-12))
    view = V(-.25, 1, .22)
    camera(V(-.045, 0, .035), view, .92, persp=70)
    studio("Ward", V(-.05, -.1, .05), view, 1.6)


def radio():
    """A handheld radio, its green screen lit, in a gloved hand; a coach's wheel out of focus behind."""
    arm = fp_arms(1, "R", facing=Y, subdiv=1)
    folder = os.path.join(SRC, "arms", "Arms_FP")
    skin = material(folder, "Arms_FP")
    for o in bpy.data.objects:
        if o.type == "MESH":
            give(o, skin)
    # own right hand, palm to the eye, fingers closing round the left edge
    arm.aim("R Forearm", "R Hand", V(-.42, .10, .90))
    arm.hand("R", V(-.50, .04, .86), V(.86, .05, .50))
    arm.curl("R", {1: (42, 62, 40), 2: (48, 66, 42), 3: (52, 68, 42), 4: (54, 70, 42)}, (V(.30, -.72, .62), V(-.05, -.62, .78), V(-.30, -.30, .90)))
    palm = (arm.pos("R Hand") + arm.pos("R Finger2")) / 2
    arm.a.matrix_world = Matrix.Translation(V(.022, .034, -.045) - palm) @ arm.a.matrix_world
    bpy.context.view_layer.update()
    case = worn(plain("case", (.030, .032, .034), .55), (.012, .012, .013), 60, .06, .8)
    rubber, metal = plain("rubber", (.010, .010, .011), .8), plain("metal", (.45, .42, .36), .35, 1)
    parts = [block(case, (0, 0, 0), (.062, .036, .128), .006), block(rubber, (0, .001, -.030), (.066, .034, .050), .006),
             block(rubber, (0, -.0185, .036), (.050, .003, .034), .003),
             block(plain("screen", (.10, 1, .30), .3, 0, 5.0), (0, -.0205, .036), (.043, .002, .026), .001)]
    ink = plain("ink", (.004, .03, .01), .5)
    for i, h in enumerate((.004, .007, .010, .013)):                # signal bars, and a line of figures as plain blocks
        parts.append(block(ink, (-.017 + i * .0045, -.0218, .029 + h / 2), (.0030, .0006, h), .0002))
    seg = {"0": "abcdef", "4": "bcfg", "7": "abc"}
    where = {"a": (0, 1, 1), "d": (0, -1, 1), "g": (0, 0, 1), "b": (1, .5, 0), "c": (1, -.5, 0), "e": (-1, -.5, 0), "f": (-1, .5, 0)}
    for i, d in enumerate("407"):
        for q in seg[d]:
            u, v, flat = where[q]
            parts.append(block(ink, (.0045 + i * .0068 + u * .0021, -.0218, .0365 + v * .0050),
                               (.0036, .0006, .0011) if flat else (.0011, .0006, .0040), .0002))
    for i in range(6):                                              # speaker slots and two keys
        parts.append(block(rubber, (0, -.0185, -.006 - i * .0065), (.040, .0022, .0030), .0008))
    for x in (-.014, .014):
        parts.append(block(rubber, (x, -.0185, .0105), (.018, .004, .0075), .002))
    parts.append(ball(plain("led", (.15, 1, .25), .3, 0, 14), (.022, -.0185, .0595), (.0022, .0022, .0022)))
    parts += [rod(rubber, (-.020, .002, .062), (-.020, .002, .088), .0085, .0075), rod(rubber, (-.020, .002, .086), (-.020, .002, .200), .0060, .0042),
              rod(metal, (.008, .002, .062), (.008, .002, .068), .0085), rod(rubber, (.008, .002, .068), (.008, .002, .083), .0095, .0088),
              rod(rubber, (.024, .002, .062), (.024, .002, .074), .0060)]
    root = group(parts)
    root.matrix_world = Matrix.Translation(V(0, 0, 0)) @ Matrix.Rotation(math.radians(-12), 4, "Y") @ Matrix.Rotation(math.radians(16), 4, "Z")
    # the wheel and the dash
    dark = plain("wheel", (.040, .038, .036), .45)
    q = Matrix.Translation(V(-.13, .62, .0)) @ Matrix.Rotation(math.radians(58), 4, "X")
    bpy.ops.mesh.primitive_torus_add(major_radius=.235, minor_radius=.017, major_segments=120, minor_segments=24)
    bpy.context.object.matrix_world = q
    bpy.ops.object.shade_smooth(), give(bpy.context.object, dark)
    hub = lathe([(0, -.05), (.05, -.05), (.062, -.03), (.062, -.01), (0, 0)], 48, "Hub")
    give(hub, dark)
    hub.matrix_world = q
    for deg in (90, 210, 330):
        k = math.radians(deg)
        rod(dark, q @ V(.05 * math.cos(k), .05 * math.sin(k), -.03), q @ V(.232 * math.cos(k), .232 * math.sin(k), 0), .013)
    block(plain("dash", (.030, .032, .035), .7), (0, 1.02, -.23), (2.0, .5, .30), .05)
    for x, c in ((-.33, (1, .55, .12)), (-.26, (1, .55, .12)), (.10, (.2, 1, .35)), (.22, (1, .16, .06))):
        ball(plain("lamp", c, .4, 0, 7), (x, .77, -.10), (.010, .010, .010))
    view = V(-.06, 1, -.06)
    cam = camera(V(.004, 0, .020), view, .30, persp=70)
    cam.data.dof.use_dof, cam.data.dof.focus_distance, cam.data.dof.aperture_fstop = True, cam["dist"] - .02, 1.4
    studio("Radio", V(0, 0, .02), view, .55)
    area(V(-.10, .62, .05), V(-.3, .30, .55), .3, 7, (.42, .66, 1))


def shoot(who, half=False):
    reset()
    {"Ward": ward, "Radio": radio}.get(who, lambda: bust(who, half))()
    if half:
        finish(who + "_Half", (1152, 1536))
    else:
        finish(who)


names = sys.argv[sys.argv.index("--") + 1:]
for who in names[names[:1] == ["half"]:]:
    shoot(who, names[0] == "half")
