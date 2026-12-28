"""Things to find on the way, modelled here from nothing: three guns (Launcher, Crossbow, Revolver), the drum and bipod of the
machine gun (LmgKit), and what lies about besides guns (Molotov, Firecracker, Vest, Drink, Silencer, AmmoTin). Grenade is a
download and only gets its LODs here. Same space and same steps as weapons2_build.py:

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/loot_build.py -- bake   [item...]
    python -I tools/blender/loot_textures.py [item...]
    tools\\blender.cmd ... --python tools/blender/loot_build.py -- finish [item...]        (not for LmgKit: weapon_build.py takes it)
    tools\\blender.cmd ... --python tools/blender/loot_build.py -- grenade

Guns have their origin in the hand, things that lie about have it on the ground under their middle.
"""
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _lodlib as lib  # noqa: E402
import weapon_build as W  # noqa: E402
import weapons2_build as G  # noqa: E402
from weapons2_build import BLADE, BORE, BRASS, CLOTH, DARK, Mesh, PIPE, RED, TAPE, WELD, WIRE, WOOD, oval  # noqa: E402

GLASS, PAPER, NYLON, CAN, OLIVE, GOLD, BRAID = range(12, 19)      # painted by loot_textures.py
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def rings(b, rows, mat, e=2.6, n=22, seed=0.0, mats=None):
    """Ovals across the barrel: (z, height of the middle, half width, half height)."""
    b.loft([oval((0, y, z), X, Y, w, h, e, n) for z, y, w, h in rows], mat, seed, mats=mats)


def strap(b, pts, up, h, th, mat, seed=0.0):
    """A flat bar on edge along a curve. up: way its height points, h and th: half height and half thickness, or lists."""
    pts = [Vector(p) for p in pts]; out = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); n = t.cross(up).normalized(); u = n.cross(t)
        hh, tt = (h[i] if hasattr(h, "__len__") else h), (th[i] if hasattr(th, "__len__") else th)
        out.append([p + u * hh * a + n * tt * c for a, c in ((-1, -.55), (-.8, -1), (.8, -1), (1, -.55), (1, .55), (.8, 1), (-.8, 1), (-1, .55))])
    b.loft(out, mat, seed)


def screw(b, at, axis="x", r=.0042, t=.0022, mat=DARK):
    b.turn([(r * .8, -t), (r, -t * .4), (r, t * .4), (r * .8, t)], mat, at, axis, 10)


def guard(b, pts, w=.0062, t=.0012):
    b.tube(pts, 0, DARK, flat=(w, t))


def trigger(at):
    m = Mesh(); x, y, z = at
    m.tube([(x, y, z), (x, y - .009, z + .0012), (x, y - .018, z - .0004), (x, y - .026, z + .0028), (x, y - .031, z + .0075)], 0, DARK, flat=(.0034, .0016))
    return m


# --- guns ------------------------------------------------------------------------------------------------------------
def launcher():
    """One fat barrel that breaks open, wood in front and behind."""
    rng = random.Random(3); b = Mesh(); a = .052; c = (0, a, 0)
    b.turn([(.0205, .118), (.0246, .120), (.0246, .142), (.0232, .145), (.0232, .352), (.0243, .355), (.0243, .372), (.0232, .375), (.0232, .456), (.0247, .459), (.0247, .484), (.0236, .488),
            (.0204, .488), (.0202, .47), (.0202, .30)], DARK, c, seg=36, mats=[DARK] * 12 + [BORE] * 2)
    b.turn([(.0236, .4878), (.0205, .4886)], PIPE, c, seg=36)                                                 # bright rim of the muzzle
    # Fore end: walnut under the barrel, held by a screw and a steel cap.
    rings(b, [(.150, .040, .0180, .0145), (.156, .038, .0226, .0196), (.18, .0365, .0250, .0220), (.24, .0360, .0258, .0228), (.31, .0375, .0252, .0212), (.335, .0395, .0235, .0186), (.342, .041, .019, .0135)], WOOD, 2.5, 26, .3)
    rings(b, [(.339, .0405, .0215, .0172), (.341, .0405, .0226, .0180), (.349, .0410, .0222, .0176), (.351, .0412, .0205, .0160)], DARK, 2.5, 26)
    for s in (-1, 1):
        screw(b, (s * .0245, .031, .20)); screw(b, (s * .0246, .031, .28))
    # Receiver with the hinge, the latch on top and the pins.
    rings(b, [(.034, .024, .0150, .0225), (.040, .026, .0178, .0268), (.060, .032, .0186, .0300), (.085, .036, .0190, .0330), (.112, .038, .0194, .0350), (.120, .040, .0190, .0340), (.124, .042, .0170, .0310)], DARK, 4.2, 28)
    b.turn([(.0085, -.0232), (.0098, -.0222), (.0098, .0222), (.0085, .0232)], DARK, (0, .012, .128), "x", 18)
    b.turn([(.0040, -.0245), (.0048, -.0240), (.0048, .0240), (.0040, .0245)], BLADE, (0, .012, .128), "x", 12)
    for s in (-1, 1):
        for y, z in ((.046, .058), (.020, .066), (.034, .098)):
            screw(b, (s * .0186, y, z), r=.0030, t=.0012)
    b.box((0, .0645, .058), (.0095, .006, .034), DARK, .0012); b.tube([(0, .066, .044), (.010, .069, .040), (.0245, .070, .036), (.0275, .0695, .0345)], [.0030, .0032, .0036, .0044], DARK, 9)
    guard(b, [(0, .001, .118), (0, -.018, .114), (0, -.0285, .102), (0, -.0305, .086), (0, -.0295, .068), (0, -.022, .055), (0, -.012, .050), (0, -.004, .047)])
    # Stock: thin wrist for the hand, a belly, a rubber plate.
    rows = [(.040, .024, .0148, .0225), (.034, .0225, .0166, .0246), (.020, .0135, .0168, .0232), (.0, .0030, .0162, .0222), (-.022, -.0085, .0160, .0226), (-.045, -.0165, .0166, .0252), (-.080, -.0215, .0184, .0312), (-.13, -.0275, .0202, .0392),
            (-.19, -.0345, .0212, .0470), (-.235, -.0395, .0214, .0520), (-.246, -.0405, .0212, .0528)]
    rings(b, rows[::-1], WOOD, 2.35, 28, .8)
    rings(b, [(-.262, -.0420, .0196, .0510), (-.260, -.0420, .0212, .0535), (-.247, -.0407, .0216, .0538), (-.2455, -.0406, .0205, .0525)], TAPE, 2.35, 28)
    b.loft([oval((0, .0 - .0105 * i / 5 - .003, -.004 - .0215 * i / 5), X, (Y * .93 + Z * .37).normalized(), .0170 + .0006 * (i % 2), .0236 + .0006 * (i % 2), 2.35, 26) for i in range(6)][::-1], CLOTH, .2)   # rag round the wrist
    # Folding sight with a ladder, a blade in front. Both stand on rings of the barrel.
    b.box((0, a + .0245, .362), (.020, .0055, .017), DARK, .001)
    for s in (-1, 1):
        b.box((s * .0078, a + .0385, .358), (.0030, .026, .0030), DARK, .0006); b.box((s * .0052, a + .0512, .358), (.0052, .0060, .0026), DARK, .0004)
        b.turn([(.0032, -.0014), (.0036, 0), (.0032, .0014)], PIPE, (s * .0106, a + .0275, .358), "x", 10)
    b.box((0, a + .0455, .358), (.0170, .0042, .0026), DARK, .0005); b.box((0, a + .0335, .358), (.0150, .0024, .0022), DARK, .0004)
    b.box((0, a + .0265, .472), (.0062, .0070, .014), DARK, .0009); b.loft([[Vector((x * w, y, z)) for x, z in ((-1, z0), (1, z0), (1, z1), (-1, z1))] for y, w, z0, z1 in ((a + .029, .0016, .466, .479), (a + .0505, .0011, .4705, .4745))], BRASS)
    # Sling: loops and a cord round the stock.
    b.tube([(0, -.076 + .008 * math.cos(k * math.pi / 5), -.165 + .010 * math.sin(k * math.pi / 5)) for k in range(10)], .0014, WIRE, 6, closed=True)
    for z in (-.150, -.156):
        k = np.interp(z, [r[0] for r in rows[::-1]], [r[1] for r in rows[::-1]]); w = np.interp(z, [r[0] for r in rows[::-1]], [r[2] for r in rows[::-1]]); h = np.interp(z, [r[0] for r in rows[::-1]], [r[3] for r in rows[::-1]])
        b.tube([tuple(q) for q in oval((0, float(k), z), X, Y, float(w) + .0012, float(h) + .0012, 2.35, 24)], .0017 + .0002 * rng.random(), RED, 6, closed=True)
    shell = Mesh(); shell.turn([(.0185, .150), (.0205, .1505), (.0205, .1535), (.0196, .1545), (.0196, .196), (.0186, .197), (.0186, .206), (.0172, .2145), (.0138, .2235), (.0085, .2295), (.0030, .2315)], BRASS, c, seg=28,
                                mats=[BRASS, BRASS, BRASS, BRASS, BLADE, BLADE, OLIVE, OLIVE, OLIVE, OLIVE])
    parts = [("Body", b, Vector()), ("Magazine", shell, Vector((0, a, .19))), ("Trigger", trigger((0, .006, .083)), Vector((0, .006, .083)))]
    sockets = {"Socket_Muzzle": ((0, a, .488), Z), "Socket_Eject": ((-.024, a, .125), (-1, .45, 0)), "Socket_Grip_L": ((0, .015, .24), Z),
               "Socket_Sight": ((0, a + .0542, .358), Z), "Socket_Front": ((0, a + .0505, .4725), Z)}
    return parts, sockets, {"Trigger": "rotate about local X, about 12 degrees"}


def crossbow():
    """The leaf spring of a car on a rifle stock, strung with a brake cable."""
    rng = random.Random(5); b = Mesh(); a = .058; front = .372
    rows = [(-.262, -.0420, .0190, .0500), (-.246, -.0405, .0208, .0520), (-.19, -.0345, .0208, .0450), (-.13, -.0275, .0200, .0370), (-.080, -.0215, .0184, .0300), (-.045, -.0165, .0168, .0246), (-.022, -.0085, .0162, .0222), (.0, .0010, .0164, .0220), (.020, .0100, .0172, .0238),
            (.040, .0190, .0184, .0262), (.070, .0245, .0194, .0270), (.12, .0270, .0196, .0258), (.20, .0290, .0190, .0232), (.30, .0315, .0186, .0204), (.352, .0330, .0186, .0192), (.360, .0335, .0170, .0170)]
    rings(b, rows, WOOD, 2.5, 26, .55)
    b.box((0, .0515, .19), (.0150, .0060, .340), PIPE, .0012)                                              # rail with a groove for the bolt
    for s in (-1, 1):
        b.box((s * .0052, .0555, .19), (.0036, .0034, .338), PIPE, .0008)
        for z in (.10, .16, .24, .31):
            screw(b, (s * .0186, .036, z), r=.0036, t=.0014)
    # Leaf spring, a second shorter leaf behind it, U-bolts and a welded cradle.
    def leaf(length, back, h, seed):
        pts = [(t * length, a - .004, front - back - .150 * abs(t) ** 2.1 * length / .24) for t in np.linspace(-1, 1, 25)]
        strap(b, pts, Y, [h * (1 - .34 * abs(t) ** 3) for t in np.linspace(-1, 1, 25)], [.0030 - .0008 * abs(t) for t in np.linspace(-1, 1, 25)], DARK if seed else PIPE, seed)
        return pts
    tips = leaf(.245, .0, .0155, 0); leaf(.150, .0066, .0150, .4); leaf(.085, .0128, .0145, .8)
    b.box((0, a - .004, front - .0075), (.044, .040, .026), DARK, .003); b.box((0, .034, front - .012), (.040, .034, .034), DARK, .003)
    for s in (-1, 1):
        b.tube([(s * .019, .024, front + .010), (s * .019, a + .018, front + .010), (s * .019, a + .023, front + .004), (s * .019, a + .023, front - .018), (s * .019, a + .018, front - .024), (s * .019, .024, front - .024)], .0032, PIPE, 9)
        b.turn([(.0052, -.003), (.0060, -.002), (.0060, .002), (.0052, .003)], DARK, (s * .019, a + .0265, front + .006), "y", 6)
        b.tube([(s * .0216, a - .022, front - .022), (s * .0216, a + .016, front - .022)], [.0024 * rng.uniform(.8, 1.2) for _ in range(2)], WELD, 6)
        # Loops at the tips, wrapped in tape.
        tip = Vector(tips[-1 if s > 0 else 0]); inner = Vector(tips[-3 if s > 0 else 2]); d = (tip - inner).normalized()
        strap(b, [tip - d * .034, tip - d * .012], Y, .0135, .0048, TAPE, .3)
        b.tube([tuple(tip - d * .004 + Y * .0135 * math.cos(k * math.pi / 6) + d.cross(Y) * .0050 * math.sin(k * math.pi / 6)) for k in range(12)], .0021, WIRE, 6, closed=True)
    # Lock: housing, claw, rear sight with a round hole, front pin.
    b.box((0, a + .0045, .046), (.029, .021, .052), DARK, .0024); b.box((0, a + .0165, .036), (.020, .008, .026), DARK, .0016)
    for s in (-1, 1):
        screw(b, (s * .0145, a + .004, .034), r=.0034, t=.0012); screw(b, (s * .0145, a + .004, .060), r=.0034, t=.0012)
    b.tube([(.0068 * math.sin(k * math.pi / 8), a + .0380 + .0068 * math.cos(k * math.pi / 8), .030) for k in range(16)], .0016, DARK, 7, closed=True)
    b.tube([(0, a + .019, .030), (0, a + .0305, .030)], .0024, DARK, 8)
    b.box((0, a + .0215, front - .006), (.007, .010, .010), DARK, .001); b.turn([(.0017, 0), (.0012, .0125), (.0019, .0130), (.0019, .0165), (.0008, .0172)], DARK, (0, a + .0215, front - .006), "y", 9, mats=[DARK, RED, RED, RED])
    # Stirrup for the foot, trigger guard, cloth round the wrist, a rope as a sling.
    b.tube([(-.020, .030, front - .004), (-.036, .030, front + .022), (-.040, .030, front + .058), (-.030, .030, front + .080), (0, .030, front + .087), (.030, .030, front + .080), (.040, .030, front + .058), (.036, .030, front + .022), (.020, .030, front - .004)], .0042, PIPE, 10)
    guard(b, [(0, -.003, .124), (0, -.020, .118), (0, -.0290, .104), (0, -.0305, .086), (0, -.0290, .068), (0, -.0220, .056), (0, -.014, .049)])
    b.loft([oval((0, .003 - .0125 * i / 5, .004 - .024 * i / 5), X, (Y * .93 + Z * .37).normalized(), .0172 + .0006 * (i % 2), .0236 + .0006 * (i % 2), 2.4, 26) for i in range(6)][::-1], CLOTH, .7)
    # String: from the tips to the claw, drawn.
    string = Mesh(); claw = Vector((0, a + .0052, .073))
    for s in (-1, 1):
        tip = Vector(tips[-1 if s > 0 else 0]); mid = tip.lerp(claw, .5)
        string.tube([tip, mid, claw + X * s * .004, claw], [.0017, .0017, .0019, .0019], WIRE, 7, .1)
    string.tube([claw + X * -.020 + Z * .006, claw + X * -.004, claw + X * .004, claw + X * .020 + Z * .006], .0028, RED, 8, .3)
    bolt = Mesh(); q = (0, a + .0062, 0)
    bolt.turn([(.0030, .076), (.0044, .078), (.0044, .352), (.0060, .354), (.0066, .360), (.0050, .380), (.0022, .398), (.0004, .406)], PIPE, q, seg=14, mats=[PIPE, PIPE, DARK, BLADE, BLADE, BLADE, BLADE])
    for k in range(3):
        an = math.radians(90 + 120 * k); d = Vector((math.cos(an), math.sin(an), 0)); n = d.cross(Z)
        bolt.loft([[Vector(q) + d * r + n * t + Z * z for r, t, z in ((.0036, -.0006, z0), (.0036, .0006, z0), (.0036, .0006, z1), (.0036, -.0006, z1))] if j == 0 else
                   [Vector(q) + d * .0150 + n * t + Z * z for t, z in ((-.0005, z0 + .002), (.0005, z0 + .002), (.0005, z1 - .018), (-.0005, z1 - .018))] for j, (z0, z1) in enumerate(((.086, .140), (.086, .140)))], RED if k else TAPE, .2 * k)
    parts = [("Body", b, Vector()), ("Bolt", string, claw.copy()), ("Magazine", bolt, Vector((0, a + .0062, .20))), ("Trigger", trigger((0, .002, .086)), Vector((0, .002, .086)))]
    sockets = {"Socket_Muzzle": ((0, a + .0062, .410), Z), "Socket_Eject": ((-.024, a, .06), (-1, .45, 0)), "Socket_Grip_L": ((0, .004, .22), Z),
               "Socket_Sight": ((0, a + .0380, .030), Z), "Socket_Front": ((0, a + .0370, front - .006), Z)}
    return parts, sockets, {"Trigger": "rotate about local X, about 12 degrees"}


def revolver():
    """Heavy six-shooter: long ribbed barrel, bright cylinder, wooden grip."""
    b = Mesh(); a = .066
    # Barrel with a rib above and a lug below, all in one outline.
    outline = lambda w, z, k=1.0: [Vector((x * w * k, a + y * k, z)) for x, y in ((-.0045, .0165), (.0045, .0165), (.0050, .0120), (.0082, .0070), (.0096, 0), (.0082, -.0070), (.0074, -.0110), (.0074, -.0205), (.0048, -.0235), (-.0048, -.0235), (-.0074, -.0205), (-.0074, -.0110), (-.0082, -.0070), (-.0096, 0), (-.0082, .0070), (-.0050, .0120))]
    b.loft([outline(1, .074), outline(1.0, .200), outline(.97, .2085), outline(.90, .2110, .94)], DARK)
    b.turn([(.0078, .2095), (.0080, .2125), (.0050, .2125), (.0050, .18)], DARK, (0, a, 0), seg=20, mats=[PIPE, PIPE, BORE])
    for i in range(6):                                                                                        # slots in the rib
        b.box((0, a + .0160, .094 + i * .0165), (.0098, .0036, .0085), BORE, .0008)
    # Frame round the cylinder.
    rings(b, [(.0705, a - .003, .0085, .0205), (.0715, a - .003, .0108, .0232), (.0765, a - .003, .0108, .0232), (.0775, a - .003, .0085, .0205)], DARK, 3.6, 24)
    b.box((0, a + .0205, .043), (.0135, .0078, .072), DARK, .0018); b.box((0, a - .0225, .043), (.0150, .0085, .072), DARK, .002)
    rings(b, [(.0005, a - .004, .0120, .0205), (.0025, a - .004, .0160, .0240), (.0125, a - .004, .0176, .0250), (.0145, a - .004, .0165, .0240)], DARK, 2.8, 26)
    b.box((0, a + .0185, .006), (.0125, .0090, .020), DARK, .002)
    # Back of the frame down into the grip.
    tilt = math.radians(20); down = Vector((0, -math.cos(tilt), -math.sin(tilt))); back = Vector((0, math.sin(tilt), -math.cos(tilt))); top = Vector((0, .041, .010))
    def grip(rows, mat, seed=0.0):
        b.loft([oval(top + down * t + back * o, X, back, w, d, 2.5, 24) for t, w, d, o in rows][::-1], mat, seed)
    grip([(-.012, .0095, .0170, -.003), (0, .0110, .0195, 0), (.012, .0118, .0200, .0)], DARK)
    grip([(.004, .0122, .0190, .0), (.010, .0140, .0202, .0005), (.022, .0154, .0200, .0010), (.036, .0160, .0196, .0002), (.052, .0158, .0204, -.0002), (.068, .0160, .0222, .0010), (.082, .0170, .0248, .0030), (.092, .0172, .0262, .0042), (.097, .0155, .0245, .0046)], WOOD, .35)
    for s in (-1, 1):
        p = top + down * .017 + X * s * .0148; b.turn([(.0052, -.0014), (.0060, -.0004), (.0060, .0008), (.0040, .0014)], BRASS, p, "x", 18)
        screw(b, (s * .0110, a - .0225, .022), r=.0028, t=.0012); screw(b, (s * .0078, a - .0225, .068), r=.0028, t=.0012)
        b.tube([(s * .0172, a - .006, .008), (s * .0184, a - .012, .010), (s * .0180, a - .016, .012)], [.0030, .0036, .0026], DARK, 9)              # latch of the cylinder
    guard(b, [(0, a - .026, .076), (0, a - .040, .0745), (0, a - .0535, .066), (0, a - .0575, .052), (0, a - .0545, .036), (0, a - .0440, .0255), (0, a - .0330, .022)], .0052, .0013)
    # Sights: a ramp with a red insert, a notch.
    b.loft([[Vector((x * .0018, a + y, z)) for x, y, z in ((-1, .0160, .178), (1, .0160, .178), (1, .0160, .203), (-1, .0160, .203))], [Vector((x * .0016, a + .0262, z)) for x, z in ((-1, .190), (1, .190), (1, .197), (-1, .197))]], DARK)
    b.box((0, a + .0245, .1895), (.0026, .0050, .0012), RED, .0003, Matrix.Rotation(math.radians(38), 4, "X"))
    for s in (-1, 1):
        b.box((s * .0046, a + .0258, .010), (.0050, .0052, .0040), DARK, .0004)
    b.box((0, a + .0236, .010), (.0142, .0024, .0040), DARK, .0004)
    # Cylinder: flutes in front, chambers with their cases.
    drum = Mesh(); n = 72; R = .0206; way = lambda i: 2 * math.pi * i / n
    def ring(z, r, cut):
        return [Vector((0, a, z)) + X * math.cos(way(i)) * (r - cut * max(0, math.cos(6 * way(i))) ** 1.5) + Y * math.sin(way(i)) * (r - cut * max(0, math.cos(6 * way(i))) ** 1.5) for i in range(n)]
    drum.loft([ring(.0155, .0196, 0), ring(.0165, R, 0), ring(.0360, R, 0), ring(.0395, R, .0028), ring(.0460, R, .0040), ring(.0660, R, .0040), ring(.0685, .0194, .0034)], BLADE)
    drum.turn([(.0040, .0680), (.0055, .0686), (.0055, .0710), (.0040, .0716)], DARK, (0, a, 0), seg=14)
    for k in range(6):
        an = math.radians(30 + 60 * k); at = (.0122 * math.cos(an), a + .0122 * math.sin(an), 0)
        drum.turn([(.0053, .0684), (.0050, .0690), (.0010, .0690)], BORE, at, seg=12); drum.turn([(.0062, .0150), (.0062, .0140), (.0056, .0136), (.0012, .0136)], BRASS, at, seg=14)
    hammer = Mesh(); hammer.loft([[Vector((x * w, a + y, z)) for x, y, z in ((-1, y0, z0), (1, y0, z0), (1, y1, z1), (-1, y1, z1))] for w, y0, z0, y1, z1 in ((.0034, -.004, -.006, -.004, .006),)] +
                                 [[Vector((x * .0034, a + y, z)) for x, y, z in ((-1, .012, -.008), (1, .012, -.008), (1, .012, .002), (-1, .012, .002))], [Vector((x * .0046, a + y, z)) for x, y, z in ((-1, .0205, -.0195), (1, .0205, -.0195), (1, .0235, -.0060), (-1, .0235, -.0060))]], DARK)
    parts = [("Body", b, Vector()), ("Magazine", drum, Vector((0, a, .042))), ("Hammer", hammer, Vector((0, a - .004, .0))), ("Trigger", trigger((0, a - .026, .052)), Vector((0, a - .026, .052)))]
    sockets = {"Socket_Muzzle": ((0, a, .2125), Z), "Socket_Eject": ((-.020, a, .04), (-1, .45, 0)), "Socket_Grip_L": ((0, .0, .01), Z),
               "Socket_Sight": ((0, a + .0284, .010), Z), "Socket_Front": ((0, a + .0262, .1935), Z)}
    return parts, sockets, {"Trigger": "rotate about local X, about 12 degrees", "Hammer": "rotate about local X, about 40 degrees"}


def lmg_kit():
    """In the space of Weapon_Lmg: drum under the receiver, jacket and folded bipod under the longer barrel."""
    rng = random.Random(9); a = .0848; m = Mesh(); c = (0, -.014, 0)
    m.turn([(.050, .122), (.0585, .1235), (.0625, .1275), (.0625, .148), (.0606, .1495), (.0606, .1545), (.0625, .156), (.0625, .1865), (.0585, .1905), (.050, .192)], OLIVE, c, seg=52)
    for r in (.046, .034, .022):
        m.tube([(r * math.cos(t), -.014 + r * math.sin(t), .1922) for t in np.linspace(0, 2 * math.pi, 40, endpoint=False)], .0014, OLIVE, 6, closed=True)
    m.turn([(.0125, .1900), (.0125, .1965), (.0105, .1980), (.0060, .1985)], DARK, c, seg=20); m.box((0, -.014, .2010), (.034, .0075, .005), DARK, .0014, Matrix.Rotation(math.radians(24), 4, "Z"))
    m.turn([(.0100, .1235), (.0100, .1190), (.0080, .1180)], DARK, c, seg=16)
    m.loft([oval((0, y, z), X, Z, w, l, 5, 24) for y, z, w, l in ((.030, .157, .0150, .0315), (.046, .157, .0142, .0305), (.052, .1575, .0122, .0290), (.072, .1590, .0120, .0285), (.0735, .1590, .0112, .0275))], OLIVE)
    for i, o in enumerate((-.0042, .0042)):
        m.turn([(.0056, -.018), (.0056, .012), (.0034, .016), (.0030, .026), (.0008, .032)], BRASS, (o, .0765 + .001 * i, .157), "z", 12)
    b = Mesh(); axis = (0, a, 0); zs = [.508] + [z for i in range(7) for z in (.518 + i * .0205, .531 + i * .0205)] + [.664]
    b.shell(axis, .0168, .0150, zs, 24, lambda g, z: not (any(.518 + i * .0205 < z < .531 + i * .0205 for i in range(7)) and (g % 45) < 26), PIPE, DARK)
    for z in (.507, .661):
        b.turn([(.0110, z - .005), (.0180, z - .0045), (.0186, z - .003), (.0186, z + .003), (.0180, z + .0045), (.0110, z + .005)], DARK, axis, seg=28)
    b.box((0, a - .0225, .650), (.030, .016, .020), DARK, .0024); b.turn([(.0042, -.021), (.0052, -.0200), (.0052, .0200), (.0042, .021)], PIPE, (0, a - .0245, .650), "x", 12)
    for s in (-1, 1):
        end = Vector((s * .0205, a - .0420, .395)); start = Vector((s * .0165, a - .0245, .650)); d = (end - start).normalized()
        b.tube([start, start.lerp(end, .5), end], [.0056, .0052, .0052], DARK, 12); b.tube([start.lerp(end, .52), start.lerp(end, .54), start.lerp(end, .62)], [.0070, .0072, .0070], PIPE, 12)
        b.box(end + d * .004, (.012, .020, .008), DARK, .002); b.box(end + d * .010, (.016, .026, .004), PIPE, .0012)
    coil = [(-.0185 + .037 * i / 40, a - .0325 + .0030 * math.sin(i * 1.9), .545 + .0030 * math.cos(i * 1.9)) for i in range(41)]
    b.tube(coil, .0009, WIRE, 5)
    return [("Body", b, Vector()), ("Magazine", m, Vector((0, .05, .158)))], {}, {}


# --- what lies about ---------------------------------------------------------------------------------------------------
def molotov():
    """A beer bottle with a rag in its neck. It stands on the ground."""
    b = Mesh(); n = 30
    b.turn([(.0265, .0012), (.0300, 0), (.0318, .0030), (.0318, .118), (.0312, .124), (.0285, .138), (.0225, .154), (.0162, .168), (.0136, .180), (.0132, .206), (.0142, .2065), (.0150, .2085), (.0150, .2130), (.0138, .2150), (.0112, .2150)], GLASS, axis="y", seg=n)
    b.loft([oval((.0004 * math.sin(i * 2), y, .0004 * math.cos(i * 3)), X, Z, r, r * .96, 2.2, 14) for i, (y, r) in enumerate(((.196, .0100), (.2145, .0108), (.2195, .0132), (.2260, .0150), (.2320, .0118), (.2400, .0128), (.2470, .0070), (.2500, .0030)))], CLOTH, .4)
    for s, sway in ((1, .2), (-1, -.4), (.4, 1.0)):
        d = Vector((math.cos(sway) * s, 0, math.sin(sway) * (1 if s > 0 else -1))).normalized(); side = d.cross(Y)
        pts = [Vector((0, .222, 0)) + d * .010, Vector((0, .2240, 0)) + d * .0185, Vector((0, .2150, 0)) + d * .0215, Vector((0, .2000, 0)) + d * .0200 + side * .003, Vector((0, .1840, 0)) + d * .0215 + side * .005, Vector((0, .1700, 0)) + d * .0240 + side * .004]
        b.loft([[p + side * w * k + d * t * j for k, j in ((-1, -1), (0, -1.5), (1, -1), (1, 1), (0, .5), (-1, 1))] for p, w, t in zip(pts, (.0060, .0085, .0095, .0100, .0092, .0070), (.0016, .0015, .0014, .0013, .0012, .0010))], CLOTH, .2 * s)
    b.tube([(.0148 * math.cos(t), .2035 + .0012 * t / 6, .0148 * math.sin(t)) for t in np.linspace(0, 12.4, 40)], .0010, WIRE, 5)
    return [("Body", b, Vector())], {}, {}


def firecracker():
    """A string of red crackers folded on the ground, with a big one at its end."""
    rng = random.Random(11); b = Mesh()
    line = [Vector((.075 * math.sin(t * 3.1 * math.pi) * (1 - .1 * t), .013, -.115 + .23 * t)) for t in np.linspace(0, 1, 34)]
    b.tube([p + Y * .004 for p in line], .0024, BRAID, 7)
    for i in range(1, len(line) - 1):
        d = (line[i + 1] - line[i - 1]).normalized(); side = d.cross(Y)
        for s in (-1, 1):
            way = (side * s * .84 + d * .42 + Y * rng.uniform(-.10, .16)).normalized(); at = line[i] + Y * rng.uniform(-.0035, .0035) + way * .004
            e0 = way.orthogonal().normalized(); e1 = way.cross(e0); r = .0063 * rng.uniform(.94, 1.05); long = .034 * rng.uniform(.94, 1.06)
            b.loft([[at + way * z + e0 * math.cos(q) * rr + e1 * math.sin(q) * rr for q in np.arange(9) * 2 * math.pi / 9] for z, rr in ((0, r * .72), (.0012, r), (.0060, r), (.0072, r), (long - .001, r), (long, r * .75))], PAPER, rng.random(), mats=[PAPER, PAPER, GOLD, PAPER, PAPER])
            b.tube([at, at - way * .005 + d * .002], .0009, BRAID, 4)
    big = line[-1] + Vector((-.010, .008, .030)); e = Vector((.8, 0, .6))
    b.loft([[big + e * z + Y * math.cos(q) * r + e.cross(Y) * math.sin(q) * r for q in np.arange(18) * 2 * math.pi / 18] for z, r in ((-.036, .014), (-.034, .0165), (-.024, .0165), (-.0236, .0170), (-.016, .0170), (-.0156, .0165), (.016, .0165), (.0164, .0170), (.024, .0170), (.0244, .0165), (.034, .0165), (.036, .014))], PAPER, .5,
           mats=[PAPER, PAPER, GOLD, GOLD, GOLD, PAPER, GOLD, GOLD, GOLD, PAPER, PAPER])
    fuse = line[0]; b.tube([fuse + Y * .004, fuse + Vector((.012, .010, -.018)), fuse + Vector((.030, .004, -.030)), fuse + Vector((.046, .003, -.022))], [.0024, .0020, .0018, .0012], BRAID, 7)
    return [("Body", b, Vector())], {}, {}


def vest():
    """A plate carrier lying on its back, front up."""
    rng = random.Random(13); b = Mesh()
    def pad(y0, y1, k, seed):                                                                                  # one panel, seen from above: x across, z towards the neck
        shape = [(-.150, -.175), (-.158, -.150), (-.160, -.02), (-.150, .045), (-.118, .095), (-.104, .165), (-.094, .176), (-.060, .176), (-.046, .150), (0, .130), (.046, .150), (.060, .176), (.094, .176), (.104, .165), (.118, .095), (.150, .045), (.160, -.02), (.158, -.150), (.150, -.175), (0, -.180)]
        def at(y, g, bow):
            return [Vector((x * k * g, y + bow * (1 - (x / .16) ** 2) * .9, z * k * g)) for x, z in shape]
        b.loft([at(y0, .955, 0), at(y0 + .005, 1, 0), at(y1 - .006, 1, .012), at(y1, .955, .014)], NYLON, seed)
    pad(.001, .027, 1.02, .1); pad(.029, .058, 1.0, .6)
    lift = lambda x: .0705 - .010 * (x / .12) ** 2
    for i, x in enumerate((-.088, 0, .088)):                                                                  # pouches with flaps
        y = lift(x); b.box((x, y + .010, -.098), (.076, .036, .118), NYLON, .010, seed=.2 * i); b.box((x, y + .0275, -.056), (.080, .007, .052), NYLON, .003, seed=.5 + .1 * i)
        b.box((x, y + .0325, -.071), (.020, .0045, .013), DARK, .0015)
    for z in (.012, .040, .068):                                                                               # webbing
        strap(b, [(x, .0735 - .011 * (x / .13) ** 2, z) for x in np.linspace(-.128, .128, 15)], Z, .0115, .0016, NYLON, .8 + z)
        for x in (-.085, -.045, 0, .045, .085):
            b.box((x, .0755 - .011 * (x / .13) ** 2, z), (.004, .0022, .024), NYLON, .0006, seed=.95)
    for s in (-1, 1):                                                                                          # shoulder straps and side straps
        strap(b, [(s * .077, .056, .150), (s * .078, .064, .182), (s * .080, .062, .214), (s * .082, .046, .232), (s * .082, .024, .226), (s * .080, .014, .196)], X, .0225, .0042, NYLON, .3); b.box((s * .078, .0705, .186), (.040, .0055, .020), DARK, .0018)
        for z in (-.115, -.045):
            strap(b, [(s * .150, .050, z), (s * .178, .043, z + .003), (s * .192, .026, z + .006), (s * .188, .010, z + .004), (s * .160, .006, z)], Z, .0190, .0030, NYLON, .4); b.box((s * .1705, .0475, z + .002), (.018, .0060, .044), DARK, .002)
    b.box((0, .0745, .098), (.090, .0035, .024), NYLON, .0012, seed=.05)
    return [("Body", b, Vector())], {}, {}


def drink():
    """Two slim cans, one lying down."""
    b = Mesh(); body = [(.0195, .0030), (.0228, .0010), (.0240, .0030), (.0262, .0100), (.0262, .1220), (.0236, .1300), (.0226, .1330), (.0238, .1345), (.0238, .1362), (.0218, .1366), (.0212, .1335)]
    mats = [BLADE, BLADE, BLADE, CAN, BLADE, BLADE, BLADE, BLADE, BLADE, BLADE]
    b.turn(body, CAN, (-.026, 0, 0), "y", 32, 0.0, mats=mats)
    b.box((-.026, .1345, .004), (.0130, .0010, .0200), BLADE, .0004, seed=0.0)
    n = 32; e = Vector((.62, 0, .785)); f = e.cross(Y); at = Vector((.010, .0262, -.052))
    b.loft([[at + e * t + Y * math.cos(q) * r + f * math.sin(q) * r for q in np.arange(n) * 2 * math.pi / n] for r, t in body], CAN, .7, mats=mats)
    return [("Body", b, Vector())], {}, {}


def silencer():
    """A fat tube lying on its side."""
    b = Mesh(); r = .0205; c = (0, r, 0)
    b.turn([(.0128, -.098), (.0190, -.0975), (r, -.0955), (r, -.0700), (.0196, -.0690), (.0196, -.0665), (r, -.0655), (r, .0880), (.0196, .0890), (.0196, .0910), (r, .0920), (r, .1000), (.0185, .1020), (.0062, .1020), (.0062, .090)], DARK, c, seg=40, mats=[DARK] * 13 + [BORE])
    for i in range(20):
        t = 2 * math.pi * i / 20; b.box((r * math.cos(t), r + r * math.sin(t), -.0828), (.0016, .0034, .021), DARK, .0005, Matrix.Rotation(t, 4, "Z"))
    b.loft([oval((0, r, z), X, Y, r + g, r + g, 2, 36) for z, g in ((-.030, .0002), (-.0295, .0010), (.030, .0010), (.0305, .0002))], TAPE, .4)
    return [("Body", b, Vector())], {}, {}


def ammo_tin():
    """A steel tin for special rounds; three sheets of paint tell the kinds apart."""
    b = Mesh(); w, h, l = .062, .132, .118
    def ring(y, g=0.0, e=6.0):
        return oval((0, y, 0), X, Z, w + g, l + g, e, 36)
    b.loft([ring(.000, -.005), ring(.004), ring(h * .30), ring(h * .315, .0018), ring(h * .345, .0018), ring(h * .36), ring(h - .012), ring(h - .010, .0014)], OLIVE)
    b.loft([ring(h - .012, .0030), ring(h - .010, .0046), ring(h + .006, .0046), ring(h + .0105, .0012), ring(h + .0115, -.010)], OLIVE, .5)
    b.loft([ring(h + .011, -.020), ring(h + .0140, -.0215), ring(h + .0142, -.030)], OLIVE, .5)
    b.tube([(0, h + .010, -.052), (0, h + .034, -.047), (0, h + .040, -.036), (0, h + .040, .036), (0, h + .034, .047), (0, h + .010, .052)], [.0034, .0034, .0040, .0040, .0034, .0034], PIPE, 9)
    b.loft([oval((0, h + .040, z), X, Y, .0066 + g, .0066 + g, 2, 14) for z, g in ((-.028, -.002), (-.0275, 0), (.0275, 0), (.028, -.002))], TAPE)
    b.box((0, h - .010, l + .006), (.034, .040, .0055), DARK, .0016); b.box((0, h - .034, l + .0045), (.030, .010, .009), DARK, .0016); b.turn([(.0046, -.022), (.0046, .022)], PIPE, (0, h + .006, -l - .0055), "x", 10)
    for s in (-1, 1):
        b.box((s * .040, .0035, 0), (.010, .007, .200), OLIVE, .002)
    return [("Body", b, Vector())], {}, {}


GUNS = {"Launcher": (launcher, (16000, 6000, 2600, 1200)), "Crossbow": (crossbow, (16000, 6000, 2600, 1200)), "Revolver": (revolver, (16000, 6000, 2400, 1100))}
THINGS = {"Molotov": (molotov, (5000, 1500, 500)), "Firecracker": (firecracker, (12000, 3500, 1100)), "Vest": (vest, (9000, 3000, 900)), "Drink": (drink, (5000, 1500, 450)),
          "Silencer": (silencer, (5000, 1500, 450)), "AmmoTin": (ammo_tin, (5000, 1800, 500))}
G.ITEMS.update({**GUNS, **THINGS, "LmgKit": (lmg_kit, (20000,))})


def finish_thing(item, blend=None):
    """LODs of one mesh and the file; no sockets, no parts."""
    if blend is None:
        bpy.ops.wm.open_mainfile(filepath=os.path.join(G.WORK, item + ".blend"))
    maker, budget = (None, (6000, 2000, 600)) if item == "Grenade" else THINGS[item]; name = "Gear_" + item; folder = os.path.join(G.WORK, name); os.makedirs(folder, exist_ok=True)
    o = blend or bpy.data.objects["Body_LOD0"]
    for key in ("P0", "N0", "ID"):
        if key in o.data.attributes:
            o.data.attributes.remove(o.data.attributes[key])
    material = bpy.data.materials.new("M_" + name); o.data.materials.clear(); o.data.materials.append(material); o.name = o.data.name = "Body_LOD0"
    if blend is None:
        G.only(o); w = o.modifiers.new("n", "WEIGHTED_NORMAL"); w.keep_sharp = True; w.weight = 60; bpy.ops.object.modifier_apply(modifier="n")
    levels = [o] + [W.reduce(o, k, f"Body_LOD{i}") for i, k in enumerate(budget[1:], 1)]
    path = os.path.join(folder, f"MS_{name}.fbx"); W.export_with_empties(path, levels)
    lo, hi = lib.bounds([v.co for v in o.data.vertices]); counts = [lib.triangle_count(q.data) for q in levels]
    bad = [k for k, m in zip(counts, budget) if k > m]
    print("CHECK", "ĐẠT" if not bad else "SAI", name, counts, "size", [round(b - a, 3) for a, b in zip(lo, hi)])
    for q in levels[1:]:
        q.hide_render = True
    picture(item, folder, o)
    if bad:
        raise SystemExit(1)


def picture(item, folder, o):
    name = "Gear_" + item; sc = bpy.context.scene; mat = o.data.materials[0]; mat.use_nodes = True; mat.use_backface_culling = True; nt = mat.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    kinds = [k[len("T_" + name):-len("_BC.png")] for k in sorted(os.listdir(folder)) if k.startswith("T_" + name) and k.endswith("_BC.png")]
    def tex(k, colour):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, f"T_{name}{kinds[0]}_{k}.png")); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; t.image.alpha_mode = "CHANNEL_PACKED"; return t
    nt.links.new(tex("BC", True).outputs[0], b.inputs["Base Color"]); mos, sep, inv, nm = tex("MOS", False), nt.nodes.new("ShaderNodeSeparateColor"), nt.nodes.new("ShaderNodeInvert"), nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(mos.outputs[0], sep.inputs[0]); nt.links.new(sep.outputs[0], b.inputs["Metallic"]); nt.links.new(mos.outputs[1], inv.inputs["Color"]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    nt.links.new(tex("N", False).outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    for q in bpy.data.objects:
        if q.type == "MESH" and q is not o:
            q.hide_render = True
    o.matrix_world = Matrix.Rotation(math.radians(90), 4, "X")
    sc.render.engine = "BLENDER_EEVEE_NEXT"; sc.eevee.taa_render_samples = 24; sc.view_settings.view_transform = "AgX"; sc.world = bpy.data.worlds.new("v"); sc.world.use_nodes = True; sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.23, .25, .28, 1)
    size = max(o.dimensions); lo, hi = lib.bounds([o.matrix_world @ v.co for v in o.data.vertices]); mid = (Vector(lo) + Vector(hi)) / 2
    for d, e, colour in (((1, -.6, 1.2), 14, (1, .93, .84)), ((-1.2, .5, .6), 6, (.75, .87, 1)), ((.2, 1.2, .8), 5, (1, 1, 1))):
        l = bpy.data.lights.new("a", "AREA"); l.energy, l.size, l.color = e * size * size * 6, size * 1.5, colour; q = bpy.data.objects.new("a", l); sc.collection.objects.link(q); q.location = mid + Vector(d) * size * 1.8; q.rotation_euler = (mid - q.location).to_track_quat("-Z", "Y").to_euler()
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = .01; cam.data.angle = math.radians(30); sc.render.resolution_x, sc.render.resolution_y = 640, 480
    cam.location = mid + Vector((1.0, -1.25, 1.05)).normalized() * size * 2.45; cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
    for k in kinds:
        for node in nt.nodes:
            if node.type == "TEX_IMAGE" and node.image.name.endswith("_BC.png"):
                node.image = bpy.data.images.load(os.path.join(folder, f"T_{name}{k}_BC.png")); node.image.colorspace_settings.name = "sRGB"
        sc.render.filepath = os.path.join(G.WORK, f"preview_{item}{k}.png"); bpy.ops.render.render(write_still=True)


def grenade():
    """stick_grenade by singaii, Poly Haven, CC0 1.0: turned to lie along Z, middle at the origin."""
    base = os.path.join(W.STAGING, "downloads", "polyhaven", "stick_grenade"); lib.reset_scene(); lib.import_model(os.path.join(base, "stick_grenade_2k.fbx"))
    o = next(q for q in bpy.data.objects if q.type == "MESH"); o.data = o.data.copy(); o.data.transform(Matrix.Translation((0, 0, -.03)) @ o.matrix_world); o.matrix_world = Matrix()
    for q in list(bpy.data.objects):
        if q is not o:
            bpy.data.objects.remove(q)
    spec = {"tiles": {"stick_grenade": (0, 0)}, "grid": 1, "maps": {"folder": "downloads/polyhaven/stick_grenade/textures", "color": "stick_grenade_diff_2k.jpg", "normal": "stick_grenade_nor_gl_2k.exr",
            "roughOnly": "stick_grenade_rough_2k.exr", "metalOnly": "stick_grenade_metal_2k.exr", "occlusion": False}}
    folder = os.path.join(G.WORK, "Gear_Grenade"); os.makedirs(folder, exist_ok=True); W.textures(spec, folder, "Gear_Grenade")
    finish_thing("Grenade", o)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if a[0] == "grenade":
        grenade()
    for item in a[1:] or ([] if a[0] == "grenade" else list(GUNS) + list(THINGS) + ["LmgKit"]):
        if a[0] == "bake":
            G.bake(item)
        elif item in GUNS:
            G.finish(item)
        elif item in THINGS:
            finish_thing(item)
