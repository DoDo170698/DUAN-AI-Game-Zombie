"""Pose the project's own models for the upgrade cards and render the passes that cards.py prints.

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 \
      --python tools\\art\\cards_render.py -- [C01 C07 ...]

Passes go to .tmp/art/cards/src.
"""
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cards_rig import *  # noqa: E402,F403


def weapon(name, idx):
    _, m = load(f"weapons/Weapon_{name}/MS_Weapon_{name}.fbx", subdiv=0)
    for o in [o for o in m if o.name.startswith("Shell")]:
        m.remove(o)
        bpy.data.objects.remove(o)
    tag(m, idx)
    g = group(m)
    g["grip_l"] = [0, -.302, .055] if name == "Rifle" else [0, -.44, .02]
    g["grip_r"] = [0, .0, .01] if name == "Rifle" else [0, .035, .0]
    g["butt"] = [0, .262, .05] if name == "Rifle" else [0, .256, -.03]
    return g


def hold(r, gun, d, drop=.05, inset=.03, reach=.06):
    """Long gun at the right shoulder, right hand on the grip, left hand under the fore-end."""
    d = d.normalized()
    right = d.cross(Z).normalized()
    up = right.cross(d)
    f = frame(d, up)
    butt = r.pos("R UpperArm") + d * reach - right * inset - up * drop
    loc = butt - f @ Vector(gun["butt"])
    place(gun, loc, d, up)
    gr, gl = loc + f @ Vector(gun["grip_r"]), loc + f @ Vector(gun["grip_l"])
    r.ik("R UpperArm", "R Forearm", "R Hand", gr - d * .075 + right * .02 + up * .035, right * .6 - Z)
    r.hand("R", d * 1 - up * .35, up + d * .35)
    r.curl("R", {1: (20, 30, 20), 2: (55, 60, 30), 3: (60, 65, 30), 4: (65, 65, 30)})
    r.ik("L UpperArm", "L Forearm", "L Hand", gl - right * .055 - up * .055 - d * .05, -right * .4 - Z)
    r.hand("L", d * .55 + right * .6 + up * .35, d - right * .7)
    r.curl("L", {i: (35, 45, 30) for i in (1, 2, 3, 4)})


def stance(r, lean, spread=14, bend=14):
    """Braced standing pose: feet apart, knees soft, back leaning."""
    r.turn("L Thigh", X, -spread - bend)
    r.turn("L Calf", X, bend * 1.6)
    r.turn("R Thigh", X, spread - bend * .4)
    r.turn("R Calf", X, bend * 1.2)
    r.turn("L Foot", X, spread - bend * .6)
    r.turn("R Foot", X, -spread - bend * .4)
    for n in ("Spine", "Spine1", "Spine2"):
        r.turn(n, X, lean / 3)


def claw(r, s, base=8, mid=38, tip=42, thumb=None):
    r.curl(s, {1: (base, mid, tip), 2: (base + 4, mid + 8, tip), 3: (base + 8, mid + 6, tip),
               4: (base - 2, mid + 12, tip + 6)}, thumb)


def c07(out):
    """Back to back: hard hat and conical hat, long guns outward, one dead hand reaching in from the left."""
    dl, dr = V(-1, -.55, 0).normalized(), V(1, -.85, 0).normalized()
    a = survivor("Worker", 1, loc=(-.238, 0, 0), facing=dl)
    b = survivor("Vendor", 2, loc=(.203, 0, .02), facing=dr)
    for r in (a, b):
        stance(r, 2, spread=11, bend=12)
    hold(a, weapon("Rifle", 3), dl + Z * .02, drop=.10, reach=-.02)
    hold(b, weapon("Shotgun", 4), dr + Z * .02, drop=.10, reach=-.06)
    camera(V(0, 0, .925), V(0, 1, -.02), 2.48)
    render(out, "C07", span=1)
    reset()
    z = fp_arms(5, "R", facing=V(1, 0, 0))
    h = z.pos("R UpperArm")
    z.ik("R UpperArm", "R Forearm", "R Hand", h + V(.5, 0, .10), -Z)
    z.hand("R", V(1, -.1, .35), V(-.3, -.35, 1))
    z.curl("R", {1: (-45, -15, 5), 2: (-30, -10, 8), 3: (-30, -20, 5), 4: (-50, -15, 5)})
    camera(z.pos("R Hand"), Y, .8)
    render(out, "C07hand", span=1)


def whistle(idx, k=1.5):
    """Plain pea whistle, mouthpiece towards -X, its tip at the origin."""
    import math as m
    r, cx, cz = .0125, .040, -.0065
    top = [(0, .0045), (.022, .0050), (.0225, .0010), (.0290, .0010), (.0300, .0062)]
    arc = [(cx + r * m.cos(t), cz + r * m.sin(t)) for t in [m.radians(d) for d in range(88, -211, -9)]]
    out = top + arc + [(.0265, -.0052), (0, -.0045)]
    o = prism([(x * k, z * k) for x, z in out], .016 * k, bevel=.0012 * k, name="Whistle")
    bpy.ops.mesh.primitive_torus_add(major_radius=.0052 * k, minor_radius=.0011 * k,
                                     location=((cx + r + .004) * k, 0, cz * k), rotation=(m.pi / 2, 0, 0))
    t = bpy.context.object
    tag([o, t], idx)
    return group([o, t])


def c01(out):
    """Lower half of a face in profile and a hand holding a whistle to the lips."""
    zombie("Male_Adult_01", 1, facing=X, subdiv=2)
    tip = V(.126, 0, 1.590)
    w = whistle(2)
    place(w, tip, -Y, V(.10, 0, 1))
    h = fp_arms(3, "L", facing=X, subdiv=2, scale=.84)
    h.aim("L Forearm", "L Hand", V(-.62, -.05, .78))
    h.hand("L", V(-.60, .12, .79), V(-.77, -.22, -.58))
    h.curl("L", {1: (35, 45, 40), 2: (45, 60, 45), 3: (50, 60, 45), 4: (55, 60, 45)},
           (V(-.62, -.45, .62), V(-.45, -.35, .80), V(-.1, .1, .95)))
    t = tip + V(.056, .028, -.048)
    h.a.matrix_world = Matrix.Translation(t - h.pos("L Finger1")) @ h.a.matrix_world
    bpy.context.view_layer.update()
    camera(V(.183, 0, 1.578), Y, .245)
    render(out, "C01", span=.3)
    reset()
    # three listeners, spread out so each gets its own piece of the picture
    for i, (n, tilt, roll) in enumerate((("Male_Adult_05", 4, 10), ("Female_Adult_05", -6, -14),
                                         ("Male_Adult_01", 10, 4))):
        z = zombie(n, i + 1, loc=(i * .9, 0, 0), facing=V(-1, -.15, 0), subdiv=2)
        f = z.a.matrix_world.to_3x3().normalized() @ z.rest_inv
        eye = z.stick("Head", z.pos("Head") + f @ V(.075, -.085, .10))
        z.turn("Spine2", X, 26)
        z.turn("Neck", X, 22)
        z.turn("Head", X, tilt - 34)
        z.turn("Head", Y, roll)
        z.turn("MJaw", X, 40)
        for s in "LR":
            z.aim(f"{s} UpperArm", f"{s} Forearm", V(-.25, 0, -1))
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.014, location=eye())
        tag(bpy.context.object, 9)
    camera(V(.8, 0, 1.52), Y, 2.7)
    render(out, "C01head", span=.8)


def bowl(idx, loc, k=1.0):
    o = lathe([(0, .006), (.024, .006), (.025, 0), (.029, 0), (.030, .008), (.046, .026), (.056, .052),
               (.058, .056), (.055, .056), (.044, .032), (.028, .018), (0, .015)], name="Bowl")
    tag(o, idx)
    place(o, loc, scale=k)
    return o


def stick(idx, a, b, r0=.0042, r1=.0026):
    d = b - a
    o = lathe([(0, 0), (r0, 0), (r1, d.length), (0, d.length)], seg=16, name="Stick")
    tag(o, idx)
    o.matrix_world = Matrix.Translation(a) @ Z.rotation_difference(d.normalized()).to_matrix().to_4x4()


def d1(out):
    """Six bowls and six pairs of chopsticks round one tray, a medkit where the food should be."""
    import math as m
    import random
    rnd = random.Random(5)
    tray = lathe([(0, .004), (.285, .004), (.300, .022), (.318, .024), (.320, .020), (.302, .0), (0, 0)],
                 seg=180, name="Tray")
    tag(tray, 1)
    _, kit = load("pickups/MS_Pickup_Medkit.fbx", subdiv=0)
    tag(kit, 2)
    for sx, sy in ((.150, .046), (.046, .150)):      # plain cross on the lid, no emblem
        c = prism([(-sx / 2, .19), (sx / 2, .19), (sx / 2, .204), (-sx / 2, .204)], sy, name="Cross")
        tag(c, 3)
        kit.append(c)
    g = group(kit)
    place(g, V(0, 0, .005), V(.10, -1, 0), scale=.68)
    for i in range(6):
        a = m.radians(60 * i + 30)
        u = V(m.cos(a), m.sin(a), 0)
        bowl(4, u * .222 + V(rnd.uniform(-.006, .006), rnd.uniform(-.006, .006), .005), 1.06)
        c = m.radians(60 * i + rnd.uniform(-3, 3))
        v = V(m.cos(c), m.sin(c), 0)
        s = V(-v.y, v.x, 0)
        for k in (-1, 1):
            stick(5, v * .287 + s * k * .017 + Z * .030, v * (.148 + rnd.uniform(0, .01)) + s * k * .009 + Z * .012,
                  .0058, .0042)
    camera(V(0, .012, 0), V(0, .36, -1), .90, up=Y)
    render(out, "D1", span=.6)


def cartridge(idx, length=.056, r=.0057, seg=40):
    """Rifle round along +X, base at the origin."""
    L = length
    o = lathe([(0, 0), (r * .92, 0), (r, .001), (r, .003), (r * .8, .004), (r, .0055), (r * .94, L * .62),
               (r * .66, L * .69), (r * .66, L * .75), (r * .58, L * .84), (r * .3, L * .95), (0, L)], seg, "Round")
    tag(o, idx)
    return o


def c08(out):
    """One hand gives a curved magazine, the other reaches for it."""
    _, m = load("weapons/Weapon_Rifle/MS_Weapon_Rifle.fbx", subdiv=0)
    mag = next(o for o in m if o.name.startswith("Magazine"))
    for o in m:
        if o is not mag:
            bpy.data.objects.remove(o)
    tag(mag, 1)
    rounds = []
    for i in range(3):                                # stacked above the lips, a little fanned
        c = cartridge(2, .068, .0078)
        c.matrix_world = (Matrix.Translation(V(0, -.120 - .0045 * i, .084 + .0165 * i))
                          @ X.rotation_difference(V(0, -1, .10 + .05 * i)).to_matrix().to_4x4()
                          @ Z.rotation_difference(X).to_matrix().to_4x4())
        rounds.append(c)
    g = group([mag] + rounds)
    # side view: magazine front to the right, its axis up the diagonal
    f, u = V(.80, 0, -.60), V(.60, 0, .80)
    place(g, -(frame(f, u) @ V(0, -.185, -.01)), f, u)
    a = fp_arms(3, "L", facing=X, subdiv=2)
    a.aim("L Forearm", "L Hand", V(.80, 0, .60))
    a.hand("L", V(.80, .10, .60), V(-.60, -.1, .80))
    a.curl("L", {1: (30, 40, 30), 2: (32, 45, 35), 3: (35, 45, 35), 4: (38, 48, 35)},
           (V(.55, -.45, .75), V(.80, -.25, .55), V(.9, 0, .4)))
    low = g.matrix_world @ V(0, -.225, -.075)
    a.a.matrix_world = Matrix.Translation(low + V(-.004, .030, -.016) - a.pos("L Finger2")) @ a.a.matrix_world
    b = fp_arms(4, "R", facing=X, subdiv=2)
    b.aim("R Forearm", "R Hand", V(-.80, 0, -.62))
    b.hand("R", V(-.86, .10, -.50), V(-.50, -.1, .86))
    b.curl("R", {1: (-22, 12, 12), 2: (-14, 14, 14), 3: (-10, 18, 16), 4: (-10, 22, 18)},
           (V(-.75, -.45, .45), V(-.85, -.25, .10), V(-1, 0, -.1)))
    top = g.matrix_world @ V(0, -.14, .10)
    b.a.matrix_world = Matrix.Translation(top + V(.082, .035, .042) - b.pos("R Finger2")) @ b.a.matrix_world
    bpy.context.view_layer.update()
    camera(V(.018, 0, .0), Y, .50)
    render(out, "C08", span=.5)


def grab(out):
    """A hand from behind, reaching up the picture with half-closed fingers (used for D2)."""
    z = fp_arms(1, "R", facing=X, subdiv=2)
    z.aim("R Forearm", "R Hand", V(.06, -.1, 1))
    z.hand("R", V(0, .25, 1), V(-1, .1, 0))
    z.curl("R", {1: (-30, 5, 10), 2: (-22, 8, 12), 3: (-24, 8, 12), 4: (-34, 5, 10)},
           (V(-.55, .3, .75), V(-.30, .4, .85), V(0, .4, .9)))
    camera(z.pos("R Hand") + V(0, 0, .03), Y, .5)
    render(out, "D2hand", span=.5)


def d2(out):
    """Open ammo box from above."""
    _, m = load("pickups/MS_Pickup_Ammo.fbx", subdiv=0)
    tag(m, 1)
    camera(V(0, .06, .22), V(0, .36, -.93), 1.02)
    render(out, "D2", span=1)
    reset()
    grab(out)


def c12(out):
    """Somebody with arms spread, from behind; a helmeted dead man far too big above them."""
    r = survivor("Nurse", 1, facing=Y, subdiv=2)
    r.turn("L Thigh", Y, -9)
    r.turn("R Thigh", Y, 9)
    for s, k in (("L", -1), ("R", 1)):
        r.aim(f"{s} UpperArm", f"{s} Forearm", V(k, .05, .10))
        r.aim(f"{s} Forearm", f"{s} Hand", V(k, .1, .22))
        r.hand(s, V(k, .1, .30), V(0, .55, 1) if s == "R" else V(0, .55, 1))
        r.curl(s, {i: (-4 - 3 * i, 2, 4) for i in (1, 2, 3, 4)})
    camera(V(0, 0, .82), Y, 2.6)
    render(out, "C12", span=1)
    reset()
    z = zombie("Male_Adult_01", 1, subdiv=2)
    h = person("zombies/_headwear/MS_Headwear_Helmet_Red_Male_Adult_01.fbx", 2, subdiv=1)
    eyes = {k: z.stick("Head", z.pos("Head") + V(.033 * k, -.100, .098)) for k in (1, -1)}
    for q in (z, h):
        q.turn("Spine2", X, 14)
        q.turn("Neck", X, 8)
        q.turn("Head", X, -4)
        q.turn("Head", Y, 9)
        for s, k in (("L", 1), ("R", -1)):
            q.turn(f"{s} Clavicle", Y, -10 * k)
            q.aim(f"{s} UpperArm", f"{s} Forearm", V(k * .85, -.10, -.52))
            q.aim(f"{s} Forearm", f"{s} Hand", V(k * .30, -.45, -.84))
    z.turn("MJaw", X, 20)
    for k in (1, -1):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.013, location=eyes[k]())
        bpy.context.object.scale = (1.25, 1, .62)
        tag(bpy.context.object, 3)
    camera(V(0, 0, 1.30), V(0, 1, .05), 1.75)
    render(out, "C12big", span=1)


def key(idx, teeth, k=1.0):
    """House key in the X/Z plane: bow at the origin, blade along +X."""
    import math as m
    bow = [(.0125 * m.cos(a) * 1.05, .0125 * m.sin(a)) for a in [m.radians(d) for d in range(24, 337, 12)]]
    top, bot = .0038, -.0038
    blade = [(.0150, bot), (.0150, -.0060), (.0180, -.0060), (.0180, bot)]
    x = .0215
    for t in teeth:
        blade += [(x, bot), (x + .0014, bot + t), (x + .0028, bot + t), (x + .0040, bot)]
        x += .0044
    blade += [(x, bot), (x + .003, 0), (x, top), (.0180, top), (.0180, .0060), (.0150, .0060), (.0150, top)]
    o = prism([(a * k, b * k) for a, b in bow + blade], .0026 * k, bevel=.0004 * k, name="Key")
    hole = lathe([(0, -.01), (.0042 * k, -.01), (.0042 * k, .01), (0, .01)], 40, "Hole")
    hole.matrix_world = Matrix.Translation(V(-.0062 * k, 0, 0)) @ Matrix.Rotation(1.5707963, 4, "X")
    b = o.modifiers.new("H", "BOOLEAN")
    b.object, b.operation = hole, "DIFFERENCE"
    hole.hide_render = True
    hole.parent = o
    tag(o, idx)
    return o


def c13(out):
    """Round key switch, a key pushed in at a slant, the rest of the bunch hanging from its ring."""
    import math as m
    plate = lathe([(0, .004), (.0205, .004), (.0215, .0055), (.0225, .004), (.0360, .004), (.0385, .0025),
                   (.0385, -.004), (0, -.004)], 120, "Plate")
    core = lathe([(0, .0105), (.0135, .0105), (.0150, .009), (.0150, .003), (0, .003)], 90, "Core")
    n = V(0, -1, 0)
    q = Z.rotation_difference(n).to_matrix().to_4x4()
    for o, i in ((plate, 1), (core, 2)):
        o.matrix_world = q @ o.matrix_world
        tag(o, i)
    for sx, sz in ((-.0300, 0), (.0300, 0)):
        s = lathe([(0, .0062), (.0030, .0056), (.0036, .003), (0, .003)], 30, "Screw")
        s.matrix_world = Matrix.Translation(V(sx, 0, sz)) @ q
        tag(s, 3)
    k = key(4, (.0018, .0010, .0022, .0014, .0020), 1.25)
    # blade goes in along +Y; the flat of the key leans over, as if half turned
    d = V(0, 1, 0)
    up = V(m.sin(m.radians(32)), 0, m.cos(m.radians(32)))
    side = d.cross(up)
    rot = Matrix((d, side, up)).transposed().to_4x4()
    pos = V(0, -.043, 0)
    k.matrix_world = Matrix.Translation(pos) @ rot
    hole = pos - d * .0078
    bpy.ops.mesh.primitive_torus_add(major_radius=.0150, minor_radius=.0011, major_segments=90)
    ring = bpy.context.object
    for p in ring.data.polygons:
        p.use_smooth = True
    tag(ring, 5)
    c = hole + V(.001, 0, -.0145)
    ring.matrix_world = Matrix.Translation(c) @ X.rotation_difference(V(.2, 1, 0)).to_matrix().to_4x4() @ Matrix.Rotation(m.pi / 2, 4, "X")
    for i, (deg, kk, teeth) in enumerate(((-138, 1.0, (.001, .002, .0012, .0022, .001)),
                                          (-92, 1.2, (.002, .001, .002, .001, .0018)),
                                          (-48, 1.0, (.0012, .002, .001, .002, .0014)))):
        kk *= 1.0
        o = key(6 + i, teeth, kk)
        a = m.radians(deg)
        dd = V(m.cos(a), 0, m.sin(a))
        at = c + V(m.cos(a) * .0150, -.004 * i - .002, m.sin(a) * .0150)
        r = Matrix((dd, V(0, 1, 0), dd.cross(V(0, 1, 0)))).transposed().to_4x4()
        o.matrix_world = Matrix.Translation(at + dd * .0062 * kk) @ r
    bpy.context.view_layer.update()
    camera(V(-.004, -.02, -.026), V(-.55, 1, -.25), .205)
    render(out, "C13", span=.12)


def c15(out):
    """Four dead men going over like dominoes, pushed from the left."""
    import math as m
    rows = (("Male_Adult_01", 0, 60), ("Female_Adult_05", 1.02, 41), ("Male_Adult_05", 1.88, 20),
            ("Female_Adult_01", 2.74, 0))
    for i, (n, x, tilt) in enumerate(rows):
        a = m.radians(tilt)
        up = V(m.sin(a), 0, m.cos(a))
        z = zombie(n, i + 1, loc=(x, 0, 0), facing=V(m.cos(a), 0, -m.sin(a)), up=up)
        f, u = V(m.cos(a), 0, -m.sin(a)), up
        if i < 3:
            z.turn("Spine1", X, 6 + 4 * i)
            z.turn("Head", X, -22 + 6 * i)
            for s, k in (("L", 1), ("R", -1)):
                z.aim(f"{s} UpperArm", f"{s} Forearm", f * (1 - .15 * k) + u * (.10 + .35 * k))
                z.aim(f"{s} Forearm", f"{s} Hand", f + u * (.30 * k) + Z * .35)
            z.turn("L Thigh", X, -18 + 8 * i)
            z.turn("L Calf", X, 38 - 10 * i)
            z.turn("R Thigh", X, 8)
        else:
            z.turn("Spine2", X, 16)
            z.turn("Neck", X, 14)
            z.turn("Head", X, -8)
            for s, k in (("L", 1), ("R", -1)):
                z.aim(f"{s} UpperArm", f"{s} Forearm", V(.30 + .12 * k, 0, -1))
                z.aim(f"{s} Forearm", f"{s} Hand", V(.75, 0, -.55 + .3 * k))
            z.turn("L Thigh", X, -9)
            z.turn("R Thigh", X, 9)
        z.turn("MJaw", X, 24)
    camera(V(1.34, 0, .84), Y, 4.45)
    render(out, "C15", span=1)
    reset()
    z = fp_arms(5, "R", facing=X, subdiv=2)
    z.aim("R UpperArm", "R Forearm", V(1, 0, .12))
    z.aim("R Forearm", "R Hand", V(1, 0, .16))
    z.hand("R", V(.15, .0, 1), V(-.62, .78, .08))
    z.curl("R", {1: (-36, -20, -4), 2: (-28, -18, -4), 3: (-28, -18, -4), 4: (-36, -20, -4)},
           (V(.3, -.3, .9), V(.3, 0, 1), V(.2, 0, 1)))
    camera(z.pos("R Hand"), Y, .8)
    render(out, "C15hand", span=1)


def d5(out):
    """One holds the other up; both seen from behind, walking away."""
    a = survivor("Mechanic", 1, loc=(-.17, 0, 0), facing=Y)
    b = survivor("Doctor", 2, loc=(.22, -.02, -.07), facing=Y, up=V(-.17, .06, 1))
    a.turn("Spine", X, 5)
    a.turn("Spine1", Y, 3)
    a.turn("L Thigh", X, -26)
    a.turn("L Calf", X, 14)
    a.turn("R Thigh", X, 14)
    a.turn("R Calf", X, 24)
    b.turn("Spine", X, 10)
    b.turn("Spine2", X, 10)
    b.turn("Neck", X, 24)
    b.turn("Head", X, 18)
    b.turn("Head", Y, -20)
    b.turn("R Thigh", X, -8)
    b.turn("R Calf", X, 26)
    b.turn("L Thigh", X, 16)
    b.turn("L Thigh", Y, -7)
    b.turn("L Calf", X, 44)
    # his left arm lies over the helper's shoulders, the helper holds the wrist and the waist
    b.ik("L UpperArm", "L Forearm", "L Hand", a.pos("L UpperArm") + V(-.02, .10, -.02), V(0, -.6, 1))
    b.hand("L", V(-.7, .5, -.6), V(0, 1, .3))
    a.aim("L UpperArm", "L Forearm", V(-.34, -.05, -1))
    a.aim("L Forearm", "L Hand", V(-.10, .30, -1))
    a.ik("R UpperArm", "R Forearm", "R Hand", b.pos("Spine1") + V(.10, -.17, -.04), V(.2, -1, -.4))
    a.hand("R", V(1, .15, -.1), V(0, .1, 1))
    b.aim("R UpperArm", "R Forearm", V(.30, .05, -1))
    b.aim("R Forearm", "R Hand", V(.04, .25, -1))
    camera(V(0, 0, .86), V(0, 1, -.03), 2.6)
    render(out, "D5", span=1)


def floor(r, z=0.0):
    """Drop a posed figure until its lowest point touches the ground."""
    dg = bpy.context.evaluated_depsgraph_get()
    low = 9.0
    for o in r.a.children_recursive:
        if o.type == "MESH":
            e = o.evaluated_get(dg)
            low = min(low, min((e.matrix_world @ v.co).z for v in e.to_mesh().vertices))
            e.to_mesh_clear()
    r.a.matrix_world = Matrix.Translation(V(0, 0, z - low)) @ r.a.matrix_world
    bpy.context.view_layer.update()


def bend(r, *angles):
    for n, d in zip(("Spine", "Spine1", "Spine2", "Neck", "Head"), angles):
        r.turn(n, X, d)


def c09(out):
    """Somebody sits curled up, another stands bent right over them, the back to the blow (from the right)."""
    b = survivor("Nurse", 2, loc=(-.10, -.16, 0), facing=V(-1, -.12, 0), subdiv=2)
    for s in "LR":
        b.turn(f"{s} Thigh", X, -128)
        b.turn(f"{s} Calf", X, 126)
    bend(b, 12, 12, 14, 18, 26)
    shin = (b.pos("L Calf") + b.pos("R Calf")) / 2
    for s, k in (("L", 1), ("R", -1)):
        b.ik(f"{s} UpperArm", f"{s} Forearm", f"{s} Hand", shin + V(-.07, -k * .06, -.14), V(-.2, -k, -.5))
        b.hand(s, V(-.3, k, -.3), V(-.2, 0, 1))
        b.curl(s, {i: (20, 25, 15) for i in (1, 2, 3, 4)})
    floor(b)
    a = survivor("Mechanic", 1, loc=(.12, .06, 0), facing=V(-1, -.06, 0), subdiv=2)
    a.turn("Pelvis", X, 36)
    a.turn("R Thigh", X, -92)
    a.turn("R Calf", X, 56)
    a.turn("L Thigh", X, -26)
    a.turn("L Calf", X, 32)
    bend(a, 14, 16, 16, 6, 12)
    floor(a)
    h, sh = b.pos("Head"), b.pos("L UpperArm")
    a.ik("L UpperArm", "L Forearm", "L Hand", sh + V(-.02, -.13, -.10), V(.7, -1, -.2))
    a.hand("L", V(-.75, .1, -.65), V(-.5, .2, .8))
    a.ik("R UpperArm", "R Forearm", "R Hand", h + V(-.24, .02, -.06), V(-.8, .6, .6))
    a.hand("R", V(-.1, -.4, -1), V(-.9, 0, .1))
    for s in "LR":
        a.curl(s, {i: (12, 16, 10) for i in (1, 2, 3, 4)})
    camera(V(-.02, 0, .62), Y, 1.9)
    render(out, "C09", span=1)


def c11(out):
    """Down on the ground, back half up, one knee drawn in, still firing."""
    r = survivor("Guard", 1, facing=V(.60, 0, .80), up=V(-.80, 0, .60), subdiv=2)
    r.turn("L Thigh", X, -74)
    r.turn("L Calf", X, 74)
    r.turn("R Thigh", X, -40)
    r.turn("R Calf", X, 6)
    r.turn("R Foot", X, -8)
    for n, d in (("Spine1", 16), ("Spine2", 18), ("Neck", 20), ("Head", 14)):
        r.turn(n, X, d)
    floor(r)
    hold(r, weapon("Rifle", 3), V(1, 0, .42), drop=.06, reach=.0)
    camera(V(r.pos("Pelvis").x + .30, 0, .50), Y, 2.2)
    render(out, "C11", span=1)


def c16(out):
    """A helmeted dead man driven back by the light, face turned away, palms up against it."""
    facing = V(-1, -.40, 0)
    z = zombie("Male_Adult_01", 1, facing=facing, subdiv=2)
    m = person("zombies/_headwear/MS_Headwear_Helmet_Red_Male_Adult_01.fbx", 2, facing=facing, subdiv=1)
    # the dead have no finger bones: remember where the fingers point, then turn the whole hand
    tip = {}
    for s in "LR":
        h = z.pos(f"{s} Hand")
        tip[s] = z.stick(f"{s} Hand", h + (h - z.pos(f"{s} Forearm")).normalized() * .15)
    for q in (z, m):
        q.turn("Pelvis", X, -14)
        bend(q, 4, 6, 8, 12, 14)
        q.turn("Head", Z, 30)
    z.turn("L Thigh", X, -20)
    z.turn("L Calf", X, 46)
    z.turn("R Thigh", X, 36)
    z.turn("R Calf", X, 20)
    z.turn("MJaw", X, 18)
    e = z.pos("Head")
    z.ik("R UpperArm", "R Forearm", "R Hand", e + V(-.44, .02, .0), V(-.1, .3, -1))
    z.ik("L UpperArm", "L Forearm", "L Hand", e + V(-.34, -.18, -.30), V(.1, -.4, -1))
    for s, d in (("R", V(-.22, 0, 1)), ("L", V(-.50, -.1, .9))):
        z.rot_world(f"{s} Hand", (tip[s]() - z.pos(f"{s} Hand")).rotation_difference(d).to_matrix())
    camera(V(-.02, 0, .90), Y, 2.5)
    render(out, "C16", span=1)


def d3(out):
    """A row of the dead behind a shutter; only their legs will show."""
    for i, (n, x, l, r) in enumerate((("Male_Adult_01", -.78, -16, 12), ("Female_Adult_05", -.27, 10, -20),
                                      ("Male_Adult_05", .26, -8, 9), ("Female_Adult_01", .76, 14, -14))):
        z = zombie(n, i + 1, loc=(x, 0, 0), facing=V(.5 if i % 2 else -.35, -1, 0))
        for s, a in (("L", l), ("R", r)):
            z.turn(f"{s} Thigh", X, a)
            z.turn(f"{s} Calf", X, 10 + max(0, a) * 1.8)
            z.turn(f"{s} Thigh", Y, -5 if s == "L" else 5)
        for s, k in (("L", 1), ("R", -1)):
            z.aim(f"{s} UpperArm", f"{s} Forearm", V(k * .1, -.5, .9))
    camera(V(0, 0, .55), Y, 2.5)
    render(out, "D3", span=1)


def fist(out):
    """Sleeved arm from the left, the hand closed round something (D4: a grip, D7: the neck of a bag)."""
    z = fp_arms(1, "R", facing=X, subdiv=2)
    z.aim("R Forearm", "R Hand", V(1, 0, -.16))
    z.hand("R", V(.72, -.15, -.62), V(.60, -.35, .75))
    z.curl("R", {1: (82, 92, 60), 2: (74, 88, 60), 3: (70, 85, 60), 4: (70, 85, 60)},
           (V(.55, -.62, -.55), V(.45, -.45, -.75), V(.2, 0, -1)))
    camera(z.pos("R Hand") + V(-.02, 0, -.03), Y, .5)
    render(out, "Fist", span=.5)


SCENES = {"C01": c01, "C07": c07, "C08": c08, "C09": c09, "C11": c11, "C12": c12, "C13": c13, "C15": c15, "C16": c16,
          "D1": d1, "D2": d2, "D3": d3, "D5": d5, "Fist": fist}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    folder = os.path.join(ROOT, ".tmp", "art", "cards", "src")
    os.makedirs(folder, exist_ok=True)
    for name in args or SCENES:
        reset()
        SCENES[name](folder)
