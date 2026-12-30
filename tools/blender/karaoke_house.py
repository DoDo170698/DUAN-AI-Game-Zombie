"""The karaoke house itself: a shell for every room (floor, walls, ceiling; lightmapped), the thin trims and light tubes on it, door
frames, door leaves, holes in the walls, the front with its sign. See karaoke_lib.py for the frames these are drawn in.

A shell has its origin on the floor in the middle of its room. It takes up both sides of nothing: the wall between two rooms is
0.3 m thick, each shell draws its own face, and a door frame or a broken hole closes the gap between them.
"""
import math
import random

from karaoke_lib import *  # noqa: F401,F403
from karaoke_lib import CUT, GLOW, K, L, M, S, V, at, rot  # noqa: F401

SHELL = dict(lods=1, lightmap=True)


def shell(name):
    def deco(fn):
        piece("Kr_Shell_" + name, group="nhà", structural=True)(lambda: {"": (fn, SHELL)}); return fn
    return deco


def trim(name):
    def deco(fn):
        piece("Kr_Trim_" + name, group="nẹp")(lambda: {"": fn}); return fn
    return deco


def each(P, name, sides="SNEW"):
    for side in sides:
        m, hw, holes = wall(name, side)
        with P.placed(m):
            yield side, hw, holes


def recess(P, name, mat, inside, **k):
    hx, hz = half(name); t = K.TRAYS[name]
    return tray(P, hx, hz, t["shape"], mat, inside, t["zb"], t["zt"], t["slot"], 0.08, k.pop("n", 48), t["wash"], t["zw"], t["middle"], **k)


def lip_tube(P, name, mat, r=0.011, off=-0.02, n=72, drop=0.012):
    """A visible tube of light along the recess, just inside its lip."""
    t = K.TRAYS[name]; cx, cy = t["middle"]; n = P.seg(n, 16)
    P.tube([V(cx + math.cos(a) * (t["shape"](a) + off), cy + math.sin(a) * (t["shape"](a) + off), t["zb"] + drop) for a in (2 * math.pi * i / n for i in range(n))], r, mat, seg=5, closed=True, keep=True)


def upright(P, u, z0, z1, mat, r=0.011, y=-0.035):
    """A light tube standing on a wall, with its two sockets."""
    P.cyl((u, y, z0), (u, y, z1), r, mat, seg=6, keep=True)
    for z in (z0, z1):
        P.box((u, y / 2, z), (0.03, abs(y) + 0.012, 0.035), "KrChrome", 0.003)


def places(hw, holes, step, margin=0.25, z=1.2):
    """Even positions along a wall that keep clear of its openings."""
    n = max(1, round(2 * hw / step)); out = []
    for i in range(n + 1):
        u = -hw + 2 * hw * i / n; u = max(-hw + margin, min(hw - margin, u))
        if all(u < a - margin or u > b + margin for a, b, top in holes if top > z):
            out.append(u)
    return out


# --- rooms to sing in -------------------------------------------------------------------------------------

@shell("R1")                                                       # birthday, pink
def _(P):
    floor(P, "R1", "KrFloorBlack", border="KrFloorCream", wide=0.55)
    for side, hw, holes in each(P, "R1"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.055)
        panels(P, hw, holes, 0.12, 1.24, "KrTuftPink", 0.58, proud=0.055, bevel=0.035)
        skin(P, hw, holes, 1.24, 1.32, "KrGold", 0.03)
        if side == "N":                                            # behind the television
            skin(P, hw, holes, 1.32, 2.98, "KrWavePurple")
        else:
            skin(P, hw, holes, 1.32, 2.98, "KrDamaskSilver")
    recess(P, "R1", "KrPaint", "KrPaint", n=64)


@trim("R1")
def _(P):
    lip_tube(P, "R1", "KrNeonPink", n=96)
    for side, hw, holes in each(P, "R1"):
        strip(P, hw, holes, 1.332, 0.012, 0.004, "KrNeonPink", 0.09)
        moulding(P, hw, holes, 1.225, 0.02, 0.062, "KrGold", 0.09); moulding(P, hw, holes, 2.70, 0.06, 0.03, "KrLacquerWhite", 0)
        for u in places(hw, holes, 1.9, 0.12) if side in "WS" else ():
            P.box((u, -0.012, 2.01), (0.10, 0.024, 1.36), "KrMosaic", 0.0); upright(P, u - 0.075, 1.42, 2.62, "KrNeonPurple"); upright(P, u + 0.075, 1.42, 2.62, "KrNeonPurple")


@shell("R2")                                                       # the class of 12A3, blue
def _(P):
    floor(P, "R2", "KrFloorBlack")
    for side, hw, holes in each(P, "R2"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.055)
        torn = {(0, 2), (1, 2), (4, 1)} if side == "N" else set()
        panels(P, hw, holes, 0.12, 2.76, "KrTuftBlue", 0.62, 4, proud=0.05, bevel=0.03, skip=(lambda u, z: (int((u + hw) // 0.62), int((z - 0.12) // 0.66)) in torn) if torn else None)
        if torn:
            skin(P, hw, holes, 0.12, 2.76, "KrFoam", -0.002)
        skin(P, hw, holes, 2.76, 2.98, "KrPaintNavy")
    recess(P, "R2", "KrPaint", "KrPaint")
    # A board hung in the middle of the recess hides another ring of light.
    P.box((0, 0, 2.93), (2.2, 2.7, 0.05), "KrPaintNavy", 0.01)


@trim("R2")
def _(P):
    lip_tube(P, "R2", "KrNeonBlue")
    for x, y in ((1.12, 1.37),):
        P.tube([V(-x, -y, 2.915), V(x, -y, 2.915), V(x, y, 2.915), V(-x, y, 2.915)], 0.009, "KrNeonCyan", seg=5, closed=True, keep=True)
    for sx in (-0.75, 0.75):
        for sy in (-0.95, 0, 0.95):
            downlight(P, sx, sy, 2.905, "KrNeonWhite", 0.035)
    for side, hw, holes in each(P, "R2"):
        moulding(P, hw, holes, 2.72, 0.05, 0.065, "KrChrome", 0)
        for u in places(hw, holes, 1.86, 0.30):
            P.box((u, -0.03, 1.42), (0.12, 0.066, 2.56), "KrMosaic", 0.0); upright(P, u - 0.085, 0.30, 2.60, "KrNeonCyan", y=-0.075); upright(P, u + 0.085, 0.30, 2.60, "KrNeonCyan", y=-0.075)


@shell("R3")                                                       # flooded, sea green
def _(P):
    floor(P, "R3", "KrFloorFlood")
    for side, hw, holes in each(P, "R3"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.05)
        if side == "N":
            skin(P, hw, holes, 0.12, 2.98, "KrWaveBlue")
        else:
            torn = (lambda u, z: u > 1.4) if side == "E" else None
            panels(P, hw, holes, 0.12, 1.20, "KrTuftTeal", 0.60, proud=0.05, bevel=0.03, skip=torn)
            if side == "E":
                skin(P, hw, holes, 0.12, 1.20, "KrBoards", -0.002)
            skin(P, hw, holes, 1.20, 2.98, "KrPaintTeal")
    recess(P, "R3", "KrPaint", "KrPaint", hide=((-3.6, -1.6, -1.9, 0.5),))
    # Above the fallen boards: the dark underside of the floor above.
    P.quad([(-3.35, 0.7, 3.035), (-1.5, 0.7, 3.035), (-1.5, -2.1, 3.035), (-3.35, -2.1, 3.035)], "KrCement")


@trim("R3")
def _(P):
    lip_tube(P, "R3", "KrNeonCyan", n=72)
    for side, hw, holes in each(P, "R3"):
        moulding(P, hw, holes, 1.19, 0.05, 0.06, "KrChrome", 0.09)
        if side in "SW":
            strip(P, hw, holes, 1.245, 0.012, 0.004, "KrNeonCyan", 0.09)
    # Sagging boards and the pipe that burst: over the hole towards the toilets.
    for x, y, a, b, w in ((-2.55, -0.75, 24, 6, 1.15), (-2.35, 0.25, -16, 14, 0.8)):
        P.box((x, y, 2.70), (w, 0.7, 0.012), "KrBoards", 0, rot(a, b, 8))
    P.tube([V(-3.42, -1.75, 2.93), V(-2.3, -1.72, 2.93), V(-1.9, -1.2, 2.94), V(-1.9, 0.9, 2.95)], 0.028, "@plastic_blue", seg=8)
    P.tube([V(-3.0, 0.6, 3.0), V(-2.9, -0.2, 2.72), V(-2.6, -0.5, 2.50), V(-2.62, -0.6, 2.32)], 0.006, "@cable", seg=4)


@shell("R4")                                                       # V.I.P., gold
def _(P):
    floor(P, "R4", "KrCarpet", border="KrFloorBlack", wide=0.42)
    for side, hw, holes in each(P, "R4"):
        skin(P, hw, holes, 0, 0.14, "KrLacquerBlack", 0.06)
        panels(P, hw, holes, 0.14, 1.12, "KrChesterCream", 0.82, proud=0.05, bevel=0.03)
        skin(P, hw, holes, 1.12, 2.98, "KrDamaskGold")
    recess(P, "R4", "KrPaintCream", "KrPaintCream", n=72)
    for a, b, z, mat in ((2.6, 1.62, 2.99, "KrPaint"),):           # a plate in the middle for the chandelier
        n = P.seg(48, 16); pts = [(math.cos(-2 * math.pi * i / n) * a, math.sin(-2 * math.pi * i / n) * b, z) for i in range(n)]
        name, uv = P._project(pts, [list(range(n))], mat); P._emit(pts, [list(range(n))], uv, name)
        for i in range(n):
            k = (i + 1) % n; P.quad([(pts[i][0], pts[i][1], z), (pts[k][0], pts[k][1], z), (pts[k][0], pts[k][1], 3.02), (pts[i][0], pts[i][1], 3.02)], mat)


def baroque(P, u, z0, z1, w=0.26, proud=0.07):
    """A flat pillar with flutes, a foot and a head, all in gold paint."""
    P.box((u, -proud * 0.45, (z0 + z1) / 2), (w, proud * 0.9, z1 - z0), "KrGold", 0.006, drop=("+y",))
    for k in range(4 if P.lod < 2 else 0):
        x = u + (k - 1.5) * w * 0.2; P.cyl((x, -proud * 0.92, z0 + 0.26), (x, -proud * 0.92, z1 - 0.26), w * 0.07, "KrGold", seg=6)
    for z, h, e in ((z0 + 0.07, 0.14, 0.05), (z0 + 0.19, 0.05, 0.025), (z1 - 0.05, 0.10, 0.06), (z1 - 0.14, 0.05, 0.03)):
        P.box((u, -(proud + e * 0.5) / 2, z), (w + e, proud + e * 0.5, h), "KrGold", 0.012, drop=("+y",))


@trim("R4")
def _(P):
    t = K.TRAYS["R4"]; n = P.seg(96, 20)
    for off, z, r, mat in ((0.0, 2.775, 0.028, "KrGold"), (0.09, 2.785, 0.018, "KrGold"), (-0.03, 2.80, 0.010, "KrNeonWarm")):
        P.tube([V(math.cos(a) * (t["shape"](a) + off), math.sin(a) * (t["shape"](a) + off), z) for a in (2 * math.pi * i / n for i in range(n))], r, mat, seg=6, closed=True, keep=True)
    P.tube([V(math.cos(a) * 2.61, math.sin(a) * 1.63, 2.992) for a in (2 * math.pi * i / n for i in range(n))], 0.016, "KrGold", seg=6, closed=True, keep=True)
    for sx in (-4.6, 4.6):
        for sy in (-2.9, 2.9):
            downlight(P, sx, sy, 2.78, "KrNeonWarm")
    for side, hw, holes in each(P, "R4"):
        moulding(P, hw, holes, 1.10, 0.05, 0.075, "KrGold", 0.09); moulding(P, hw, holes, 0.13, 0.025, 0.07, "KrGold", 0.09); moulding(P, hw, holes, 2.62, 0.05, 0.05, "KrGold", 0); moulding(P, hw, holes, 2.68, 0.03, 0.075, "KrGold", 0)
        for u in places(hw, holes, 2.05, 0.16):
            baroque(P, u, 0.0, 2.76)


@shell("R5")                                                       # the room of the families, yellow
def _(P):
    floor(P, "R5", "KrFloorCream")
    for side, hw, holes in each(P, "R5"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerWhite", 0.03)
        skin(P, hw, holes, 0.12, 1.02, "KrPaintMint")
        skin(P, hw, holes, 1.02, 2.98, "KrPaintYellow")
    recess(P, "R5", "KrPaint", "KrPaintNavy", n=96)


@trim("R5")
def _(P):
    lip_tube(P, "R5", "KrNeonYellow", n=120)
    rng = random.Random(5); hx, hz = half("R5"); t = K.TRAYS["R5"]
    for i in range(110):                                           # a night sky in the cloud
        a, q = rng.uniform(0, 6.283), math.sqrt(rng.random()) * 0.94; r = t["shape"](a) * q; s = rng.choice((0.007, 0.009, 0.013)); x, y = math.cos(a) * r, math.sin(a) * r
        if P.lod < 2 or i % 3 == 0:
            P.quad([(x - s, y, 3.017), (x, y + s, 3.017), (x + s, y, 3.017), (x, y - s, 3.017)], rng.choice(("KrNeonWhite", "KrNeonWhite", "KrNeonYellow", "KrNeonCyan")), [(0, 0), (1, 0), (1, 1), (0, 1)])
    for side, hw, holes in each(P, "R5"):
        # A picket fence painted white along the bottom of the wall.
        for a, b in spans(-hw, hw, holes, 0.2, 1, 0.12):
            n = max(1, int((b - a) / 0.115)); w = (b - a) / n
            for i in range(n):
                x = a + (i + 0.5) * w; h = 0.86 + 0.06 * math.sin(i * 0.9)
                P.quad([(x - 0.036, -0.022, 0.12), (x + 0.036, -0.022, 0.12), (x + 0.036, -0.022, h), (x - 0.036, -0.022, h)], "KrLacquerWhite"); P._emit([(x - 0.036, -0.022, h), (x + 0.036, -0.022, h), (x, -0.022, h + 0.05)], [[0, 1, 2]], [[(0.1, 0.1), (0.14, 0.1), (0.12, 0.14)]], "KrLacquerWhite")
            for z in (0.36, 0.72):
                P.box(((a + b) / 2, -0.008, z), (b - a, 0.016, 0.05), "KrLacquerWhite", 0.002, drop=("+y",))
        strip(P, hw, holes, 2.60, 0.014, 0.004, "KrNeonYellow", 0.0)


@shell("R6")                                                       # being repaired
def _(P):
    hx, hz = half("R6")
    P.quad([(-hx, -hz, 0), (hx, -hz, 0), (hx, hz, 0), (-hx, hz, 0)], "KrScreed")
    for side in "SNEW":
        m, hw, holes = wall("R6", side)
        with P.placed(m):
            for a, b, _ in holes:
                P.quad([(a, 0, 0), (b, 0, 0), (b, K.WALL / 2, 0), (a, K.WALL / 2, 0)], "KrScreed")
    for side, hw, holes in each(P, "R6"):
        if side == "W":                                            # old plaster and brick between the studs
            skin(P, hw, holes, 0, 2.98, "KrBrick")
        elif side == "S":
            skin(P, hw, holes, 0, 2.98, "KrBoards")
            panels(P, hw, holes, 0.12, 2.52, "KrTuftCream", 0.60, 4, proud=0.055, bevel=0.035, skip=lambda u, z: u > -0.2 + (z - 1.2) * 0.9 or math.sin(u * 7 + z * 3) > 0.93)
        else:
            skin(P, hw, holes, 0, 2.98, "KrBoards")
    flat_ceiling(P, hx, hz, 3.03, "KrCement")


@trim("R6")
def _(P):
    hx, hz = half("R6"); rng = random.Random(6)
    # The grid for the new ceiling: half of the boards are up.
    for i in range(7):
        x = -hx + 2 * hx * i / 6; P.box((x, 0, 2.80), (0.03, 2 * hz, 0.03), "@metal_galvanised", 0)
    for j in range(6):
        y = -hz + 2 * hz * j / 5; P.box((0, y, 2.805), (2 * hx, 0.022, 0.022), "@metal_galvanised", 0)
    for i in range(6):
        for j in range(5):
            x, y = -hx + 2 * hx * (i + 0.5) / 6, -hz + 2 * hz * (j + 0.5) / 5
            if i + j < 5 and (i, j) not in ((2, 1), (0, 3)):
                P.box((x, y, 2.788), (2 * hx / 6 - 0.012, 2 * hz / 5 - 0.012, 0.012), "KrBoards", 0)
    for x, y in ((-1.2, 1.1), (1.6, -0.6), (0.4, 2.2), (2.3, 1.5)):
        for s in (-1, 1):
            P.cyl((x + s * 0.02, y, 3.03), (x + s * 0.02, y, 2.82), 0.002, "@metal_galvanised", seg=3)
        cable(P, [(x, y, 2.98), (x + rng.uniform(-.3, .3), y + rng.uniform(-.2, .2), 2.45 + rng.uniform(0, .3))], 0.005, "@plastic_yellow", 0.06)
    m, hw, holes = wall("R6", "W")
    with P.placed(m):                                              # studs on the west wall, with grey wool between
        for a, b in spans(-hw, hw, holes, 0.1, 2.7, 0.0):
            n = max(1, round((b - a) / 0.6))
            for i in range(n + 1):
                P.box((a + (b - a) * i / n, -0.03, 1.39), (0.045, 0.06, 2.78), "@metal_galvanised", 0)
            for i in range(n):
                if rng.random() < 0.45:
                    P.box((a + (b - a) * (i + 0.5) / n, -0.02, 0.62), ((b - a) / n - 0.05, 0.05, 1.2), "@styrofoam", 0.01)
            P.box(((a + b) / 2, -0.03, 0.02), (b - a, 0.062, 0.04), "@metal_galvanised", 0); P.box(((a + b) / 2, -0.03, 2.76), (b - a, 0.062, 0.04), "@metal_galvanised", 0)


@shell("R7")                                                       # shut from the inside, red
def _(P):
    floor(P, "R7", "KrFloorBlack")
    for side, hw, holes in each(P, "R7"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.055)
        panels(P, hw, holes, 0.12, 1.32, "KrChesterRed", 0.78, proud=0.05, bevel=0.035)
        panels(P, hw, holes, 1.40, 2.76, "KrLacquerRed" if side in "NS" else "KrLacquerBlack", 0.78, proud=0.012, bevel=0.012)
        skin(P, hw, holes, 1.32, 1.40, "KrGold", 0.02); skin(P, hw, holes, 2.76, 2.98, "KrPaintDark")
    recess(P, "R7", "KrPaintDark", "KrPaint")


@trim("R7")
def _(P):
    lip_tube(P, "R7", "KrNeonRed")
    for side, hw, holes in each(P, "R7"):
        strip(P, hw, holes, 1.405, 0.014, 0.022, "KrNeonRed", 0.09); moulding(P, hw, holes, 1.31, 0.02, 0.06, "KrGold", 0.09); moulding(P, hw, holes, 2.73, 0.05, 0.04, "KrGold", 0)


@shell("R8")                                                       # where it burnt
def _(P):
    floor(P, "R8", "KrAshFloor", sill="KrAshFloor")
    for side, hw, holes in each(P, "R8"):
        skin(P, hw, holes, 0, 2.99, "KrBurnt")
        if side in "SW":                                           # what is left of the padding, down by the floor
            panels(P, hw, holes, 0.10, 0.92, "KrChar", 0.60, proud=0.045, bevel=0.03, skip=lambda u, z: math.sin(u * 5.1 + (0 if side == "S" else 2)) < 0.1)
    hx, hz = half("R8")
    flat_ceiling(P, hx, hz, 3.03, "KrChar")


@trim("R8")
def _(P):
    hx, hz = half("R8"); rng = random.Random(8)
    for i in range(6):                                             # bare battens, some burnt through
        x = -hx + 2 * hx * (i + 0.5) / 6
        a, b = (-hz, hz) if i not in (1, 4) else (-hz, rng.uniform(-0.6, 0.6))
        P.box((x, (a + b) / 2, 2.95), (0.06, b - a, 0.09), "KrChar", 0.008, rot(0 if b == hz else -2.5, 0, 0))
    for x, y, a, b in ((-1.7, -1.2, 58, 12), (0.6, 0.9, -40, 20), (2.0, -0.4, 34, -25), (-0.6, 2.0, 70, 5)):
        P.box((x, y, 2.70), (0.62, 0.5, 0.012), "KrBurnt", 0, rot(a, b, a * 2)); cable(P, [(x, y, 3.0), (x + 0.2, y + 0.3, 2.35), (x + 0.5, y + 0.2, 2.9)], 0.005, "@cable", 0.12)


# --- lobby and corridors ------------------------------------------------------------------------------------

@shell("L")
def _(P):
    floor(P, "L", "KrFloorBlack", border="KrFloorCream", wide=0.5)
    for side, hw, holes in each(P, "L"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.05)
        if side == "N":                                            # white waves behind the desk, u = x + 1.5
            skin(P, hw, holes, 0.12, 2.98, "KrWave")
        else:
            panels(P, hw, holes, 0.12, 1.02, "KrLacquerPurple", 0.95, proud=0.022, bevel=0.012)
            panels(P, hw, holes, 1.10, 2.62, "KrLacquerBlack", 0.95, proud=0.022, bevel=0.012)
            skin(P, hw, holes, 1.02, 1.10, "KrMosaic", 0.004); skin(P, hw, holes, 2.62, 2.98, "KrPaintDark")
    recess(P, "L", "KrPaint", "KrPaint", n=64)


@trim("L")
def _(P):
    lip_tube(P, "L", "KrNeonPink", n=96)
    for x, y, r in ((-2.4, 0.2, 0.55), (-2.4, 0.2, 0.36), (2.2, -0.2, 0.70), (2.2, -0.2, 0.48), (2.2, -0.2, 0.26)):   # hoops of light under the recess
        z = 2.72 + 0.16 * (0.70 - r)
        n = P.seg(40, 12); pts = [V(x + math.cos(2 * math.pi * i / n) * r, y + math.sin(2 * math.pi * i / n) * r, z) for i in range(n)]
        P.tube(pts, 0.018, "KrChrome", seg=5, closed=True, keep=True); P.tube([p - V(0, 0, 0.016) for p in pts], 0.011, "KrNeonWhite", seg=4, closed=True, keep=True)
        for i in range(3):
            a = 2.1 * i; P.cyl((x + math.cos(a) * r, y + math.sin(a) * r, z), (x + math.cos(a) * r * 0.6, y + math.sin(a) * r * 0.6, 3.02), 0.0015, "KrChrome", seg=3, keep=True)
    for sx in (-5.5, -1.8, 1.8, 5.5):
        for sy in (-3.35, 3.35):
            downlight(P, sx, sy, 2.78)
    for side, hw, holes in each(P, "L"):
        moulding(P, hw, holes, 2.60, 0.05, 0.05, "KrGold", 0)
        if side != "N":
            moulding(P, hw, holes, 1.015, 0.012, 0.03, "KrGold", 0.09); moulding(P, hw, holes, 1.095, 0.012, 0.03, "KrGold", 0.09)
            for u in places(hw, holes, 2.85, 0.28):
                P.box((u, -0.03, 1.36), (0.34, 0.06, 2.50), "KrMosaic", 0.0); upright(P, u - 0.19, 0.2, 2.52, "KrNeonPurple", y=-0.05); upright(P, u + 0.19, 0.2, 2.52, "KrNeonPurple", y=-0.05)


def star_sky(P, hx, hz, z, count, seed):
    rng = random.Random(seed)
    for i in range(count):
        x, y, s = rng.uniform(-hx, hx), rng.uniform(-hz, hz), rng.choice((0.006, 0.008, 0.012)); mat = rng.choice(("KrNeonWhite", "KrNeonWhite", "KrNeonCyan", "KrNeonPurple"))
        if P.lod < 2 or i % 3 == 0:
            P.quad([(x - s, y, z), (x, y + s, z), (x + s, y, z), (x, y - s, z)], mat, [(0, 0), (1, 0), (1, 1), (0, 1)])


@shell("C1")                                                       # the long corridor, pink into violet
def _(P):
    floor(P, "C1", "KrFloorBlack")
    for side, hw, holes in each(P, "C1"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.055)
        panels(P, hw, holes, 0.12, 1.18, "KrTuftPurple", 0.60, proud=0.055, bevel=0.035)
        skin(P, hw, holes, 1.18, 1.26, "KrMosaic", 0.02); skin(P, hw, holes, 1.26, 2.98, "KrDamaskSilver")
    recess(P, "C1", "KrPaint", "KrPaint", n=56)


@trim("C1")
def _(P):
    lip_tube(P, "C1", "KrNeonPink", n=80)
    for side, hw, holes in each(P, "C1"):
        moulding(P, hw, holes, 1.17, 0.018, 0.065, "KrGold", 0.09); moulding(P, hw, holes, 1.255, 0.014, 0.03, "KrGold", 0.09); moulding(P, hw, holes, 2.66, 0.05, 0.035, "KrGold", 0)
        strip(P, hw, holes, 0.125, 0.012, 0.058, "KrNeonPurple", 0.09)
        if side in "EW":
            for u in places(hw, holes, 2.5, 0.42):
                P.box((u, -0.012, 1.95), (0.30, 0.024, 1.34), "KrMosaic", 0.0); upright(P, u - 0.18, 1.34, 2.58, "KrNeonPink", y=-0.04); upright(P, u + 0.18, 1.34, 2.58, "KrNeonPink", y=-0.04)


@shell("C2")                                                       # across the house, blue
def _(P):
    floor(P, "C2", "KrFloorBlack")
    for side, hw, holes in each(P, "C2"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.05)
        panels(P, hw, holes, 0.12, 1.0, "KrTuftBlue", 0.60, proud=0.05, bevel=0.03)
        skin(P, hw, holes, 1.0, 1.08, "KrMosaic", 0.02); skin(P, hw, holes, 1.08, 2.98, "KrWavePurple" if side in "NS" else "KrLacquerBlack")
    recess(P, "C2", "KrPaint", "KrPaint", n=56)


@trim("C2")
def _(P):
    lip_tube(P, "C2", "KrNeonBlue", n=80)
    for side, hw, holes in each(P, "C2"):
        moulding(P, hw, holes, 0.99, 0.018, 0.06, "KrChrome", 0.09); moulding(P, hw, holes, 1.075, 0.014, 0.03, "KrChrome", 0.09); moulding(P, hw, holes, 2.66, 0.05, 0.035, "KrChrome", 0)
        strip(P, hw, holes, 0.125, 0.012, 0.053, "KrNeonBlue", 0.09)


@shell("C3")                                                       # under a sky of diodes, sea green
def _(P):
    floor(P, "C3", "KrFloorBlack")
    for side, hw, holes in each(P, "C3"):
        skin(P, hw, holes, 0, 0.12, "KrLacquerBlack", 0.05)
        panels(P, hw, holes, 0.12, 2.52, "KrLacquerBlack", 0.90, 2, proud=0.020, bevel=0.012)
        skin(P, hw, holes, 2.52, 3.0, "KrPaintNavy")
    hx, hz = half("C3")
    flat_ceiling(P, hx, hz, 3.0, "KrPaintNavy")
    for s in (-1, 1):                                              # a cornice on both sides holds the light that runs up
        P.box((s * (hx - 0.10), 0, 2.62), (0.20, 2 * hz, 0.05), "KrPaint", 0.0, drop=("+x",) if s > 0 else ("-x",)); P.box((s * (hx - 0.19), 0, 2.675), (0.02, 2 * hz, 0.06), "KrPaint", 0.0)


@trim("C3")
def _(P):
    hx, hz = half("C3"); star_sky(P, hx - 0.25, hz - 0.1, 2.996, 260, 33)
    for side, hw, holes in each(P, "C3"):
        for z in (1.31, 1.335):
            moulding(P, hw, holes, z - 0.02, 0.012, 0.03, "KrChrome", 0.09)
        strip(P, hw, holes, 1.302, 0.016, 0.026, "KrNeonCyan", 0.09); strip(P, hw, holes, 0.125, 0.012, 0.054, "KrNeonCyan", 0.09)
        for a, b in spans(-hw, hw, holes, 0.2, 2.5, 0.10):
            if b - a > 1.0 and side in "EW":
                P.box(((a + b) / 2, -0.02, 1.92), (min(0.5, b - a - 0.3), 0.04, 1.06), "KrMosaic", 0.0)


# --- rooms of the house that no guest sees --------------------------------------------------------------------------

def service(name, ground, low, high, line=1.2, ceiling="KrPaint", z=2.96, rail="@paint_teal", beams=0, sill="KrScreed"):
    """Oil paint up to the line, lime above it, a flat ceiling."""
    @shell(name)
    def _(P):
        floor(P, name, ground, sill=sill)
        for side, hw, holes in each(P, name):
            skin(P, hw, holes, 0, line, low); skin(P, hw, holes, line, z, high)
        hx, hz = half(name); flat_ceiling(P, hx, hz, z, ceiling)
        for i in range(beams):
            y = -hz + 2 * hz * (i + 1) / (beams + 1); P.box((0, y, z - 0.10), (2 * hx, 0.22, 0.2), ceiling, 0.01, drop=("+z", "-x", "+x"))

    @trim(name)
    def _(P):
        for side, hw, holes in each(P, name):
            moulding(P, hw, holes, 0, 0.09, 0.012, rail if rail != "KrTile" else "KrLacquerWhite"); moulding(P, hw, holes, line - 0.01, 0.022, 0.006, rail if rail != "KrTile" else "KrLacquerWhite", 0.09)
        hx, hz = half(name)
        cable(P, [(-hx, hz - 0.02, z - 0.06), (hx, hz - 0.02, z - 0.06)], 0.009, "@plastic_white", 0.0, 2); cable(P, [(hx - 0.02, hz, z - 0.12), (hx - 0.02, -hz, z - 0.12)], 0.009, "@plastic_white", 0.0, 2)


service("O", "KrPattern", "KrLimeTeal", "KrLimeCream", 1.25, rail="@paint_teal")
service("M", "KrScreed", "KrCement", "KrLimeCream", 1.1, "KrPaint", 2.98, "@paint_grey", beams=1)
service("W", "KrTile", "KrTile", "KrLimeCream", 2.0, rail="@paint_white", sill="KrTile")
service("S", "KrPattern", "KrLimeTeal", "KrLimeCream", 1.25, rail="@paint_teal")
service("T", "KrScreed", "KrCement", "KrBrick", 1.4, "KrCement", 3.0, "@paint_grey", beams=3)
service("K", "KrPattern", "KrTile", "KrLimeCream", 1.7, "KrPaint", 2.96, "@paint_white", beams=1)
service("B", "KrPattern", "KrLimeTeal", "KrLimeCream", 1.25, rail="@paint_teal")
service("Y", "KrPattern", "KrLimeTeal", "KrLimeCream", 1.0, rail="@wood_dark")


# --- openings ------------------------------------------------------------------------------------------------------

def frame_name(w, h):
    return "Kr_Frame_%d_%d" % (round(w * 100), round(h * 100))


def frame(w, h, casing=0.09, proud=0.078, gold=True):
    """Lining through the wall and a casing on both faces; the gap between two shells is closed by it. Origin on the floor, in the middle of the wall."""
    def fn(P):
        d = K.WALL / 2; a = w / 2; t = 0.014; body = "KrLacquerBlack"
        for s in (-1, 1):
            P.box((s * (a - t / 2), 0, h / 2), (t, 2 * d, h), body, 0.0, drop=("-z",))
            for f in (-1, 1):
                P.box((s * (a + casing / 2 - t), f * (d + proud / 2), (h + casing) / 2), (casing, proud, h + casing), body, 0.010, drop=("-z", "+y" if f < 0 else "-y"))
                if gold:
                    P.box((s * (a + 0.012 - t), f * (d + proud + 0.003), h / 2), (0.014, 0.008, h), "KrGold", 0.0, drop=("-z",))
        P.box((0, 0, h - t / 2), (w, 2 * d, t), body, 0.0)
        for f in (-1, 1):
            P.box((0, f * (d + proud / 2), h + casing / 2 - t / 2), (w, proud, casing + t), body, 0.010, drop=("+y" if f < 0 else "-y",))
            if gold:
                P.box((0, f * (d + proud + 0.003), h + 0.006), (w, 0.008, 0.014), "KrGold", 0.0)
    return fn


FRAMES = sorted({(round(b - a, 2), top) for _, a, b, top in K.DOORS_X + K.DOORS_Z if top > 2.2})
for _w, _h in FRAMES:
    piece(frame_name(_w, _h), group="cửa")(lambda w=_w, h=_h: {"": frame(w, h)})


@piece("Kr_Neon_Door", group="đèn", note="Ống neon viền cửa phòng 1,6 x 2,4 m; đặt trên khung, phía hành lang; đổi khe KrNeonPink")
def _():
    def fn(P):
        a, h = 0.8 + 0.115, 2.4 + 0.115; r = 0.10
        P.tube([V(-a, 0, 0.16)] + [V(-a, 0, h - r)] + arc(-a + r, h - r, r, 180, 90, 4)[1:] + arc(a - r, h - r, r, 90, 0, 4) + [V(a, 0, 0.16)], 0.012, "KrNeonPink", seg=6, keep=True, caps=True)
        for x, z in ((-a, 0.18), (a, 0.18), (-a, 1.3), (a, 1.3), (-0.35, h), (0.35, h)):
            P.box((x, 0.012, z), (0.03, 0.034, 0.03), "KrChrome", 0.003)
    return {"": fn}


def leaf(P, w, h=2.36, window=0.16, t=0.05, plate=None, body="KrLacquerBlack", hinge=-1, broken=False):
    """A sound-proof door leaf with a round window, standing on z = 0.01, hinge side at -X, front at -Y."""
    n = P.seg(28, 10); cz = 1.52; z0, z1 = 0.012, h; a = w / 2
    ang = [2 * math.pi * i / n for i in range(n)]
    for f in (-1, 1):
        y = f * t / 2
        # The face as a fan between the rectangle and the round window.
        if window:
            rim = [(math.cos(q) * window, cz + math.sin(q) * window) for q in ang]
            def edge(q):
                c, s = math.cos(q), math.sin(q); k = min((a / abs(c)) if abs(c) > 1e-6 else 1e9, ((z1 - cz) / s) if s > 1e-6 else ((z0 - cz) / s) if s < -1e-6 else 1e9); return c * k, cz + s * k
            corner = sorted(ang + [math.atan2(z - cz, x) % (2 * math.pi) for x in (-a, a) for z in (z0, z1)])
            ring_ = [(edge(q), (math.cos(q) * window, cz + math.sin(q) * window)) for q in corner]
            for i in range(len(ring_)):
                (o0, i0), (o1, i1) = ring_[i], ring_[(i + 1) % len(ring_)]
                q = [(o0[0], y, o0[1]), (o1[0], y, o1[1]), (i1[0], y, i1[1]), (i0[0], y, i0[1])]
                P.quad(q if f < 0 else q[::-1], body)
            P.torus((0, y + f * 0.004, cz), window + 0.012, 0.014, "KrGold", "Y", 28, 6, keep=True)
        else:
            q = [(-a, y, z0), (a, y, z0), (a, y, z1), (-a, y, z1)]; P.quad(q if f < 0 else q[::-1], body)
        # Two padded fields and a kick plate.
        with P.placed(at(0, y, 0) if f < 0 else at(0, y, 0, rot(0, 0, 180))):
            cushion(P, -a + 0.07, a - 0.07, 0.36, 1.24, "KrChesterBlack", 0.022, 0.02)
            if h > 2 and window:
                cushion(P, -a + 0.07, a - 0.07, 1.84, h - 0.08, "KrChesterBlack", 0.022, 0.02)
            P.box((0, -0.002, 0.16), (w - 0.06, 0.004, 0.26), "KrChrome", 0.0)
            P.cyl((a - 0.075, -0.05, 0.95), (a - 0.075, -0.05, 1.45), 0.012, "KrChrome", seg=8)
            for z in (1.0, 1.4):
                P.cyl((a - 0.075, 0, z), (a - 0.075, -0.05, z), 0.008, "KrChrome", seg=6)
    for x0, x1, zz0, zz1 in ((-a, -a, z0, z1), (a, a, z0, z1)):
        s = -1 if x0 < 0 else 1; q = [(x0, -t / 2, zz0), (x0, t / 2, zz0), (x0, t / 2, zz1), (x0, -t / 2, zz1)]; P.quad(q[::-1] if s < 0 else q, body)
    P.quad([(-a, -t / 2, z1), (a, -t / 2, z1), (a, t / 2, z1), (-a, t / 2, z1)], body)
    if window:
        for f in (-1, 1):                                          # dark glass with a crack
            pts = [(math.cos(q) * window, f * 0.004, cz + math.sin(q) * window) for q in (ang if f < 0 else ang[::-1])]
            name, uv = P._project(pts, [list(range(n))], "GlassDark"); P._emit(pts, [list(range(n))], uv, name)


piece("Kr_Door_Wide", group="cửa", note="Cánh 1,0 m có ô kính tròn, bọc nệm; gốc ở giữa đáy cánh, mặt -Y; áp vào tường hành lang")(lambda: {"": lambda P: leaf(P, 0.98)})
piece("Kr_Door_Slim", group="cửa", note="Cánh phụ 0,6 m")(lambda: {"": lambda P: leaf(P, 0.58, window=0)})
piece("Kr_Door_Plain", group="cửa", note="Cánh cửa nhôm sơn của lối nhân viên, 0,8 m")(lambda: {"": plain_leaf})


def plain_leaf(P, w=0.80, h=2.34):
    P.box((0, 0, h / 2 + 0.01), (w, 0.04, h), "@paint_grey", 0.004)
    for f in (-1, 1):
        for z0, z1 in ((0.12, 1.0), (1.1, h - 0.12)):
            P.box((0, f * 0.021, (z0 + z1) / 2), (w - 0.16, 0.006, z1 - z0), "@paint_cream" if z0 > 1 else "@paint_grey", 0.002)
        P.lathe([(0.026, 0), (0.026, 0.02), (0.012, 0.03), (0.012, 0.05), (0.028, 0.06), (0.024, 0.085)], "@metal_chrome", (w / 2 - 0.06, f * 0.02, 1.02), 10, rot(90 if f < 0 else -90, 0, 0))


def broken_hole(w, h, seed, cover, back, brick="KrBrick"):
    """A hole somebody broke through a wall: bricks inside, torn covering on both faces, rubble at its foot. The free opening is as
    wide as the plan says, less a hand at the edges."""
    def fn(P):
        rng = random.Random(seed); a = w / 2; d = K.WALL / 2; n = 34
        path = [(-a, z) for z in (0.0, 0.25, 0.5, 0.78, 1.05, 1.35, 1.62, 1.88)] + [(-a + 0.10, h - 0.06)] + [(lerp(-a, a, t), h) for t in (0.14, 0.26, 0.38, 0.5, 0.62, 0.74, 0.86)] + [(a - 0.10, h - 0.06)] + [(a, z) for z in (1.88, 1.62, 1.35, 1.05, 0.78, 0.5, 0.25, 0.0)]
        def off(i, amount, lift=0.0):
            x, z = path[i]; q = max(0.0, amount)
            nx, nz = (1 if x < 0 else -1) if z < h - 0.09 else (0.4 * (1 if x < 0 else -1) if z < h else 0), 0 if z < h - 0.09 else -1
            return x + nx * q, max(0.0, z + nz * q)
        m = len(path)
        inner = [off(i, rng.uniform(0.0, 0.075) + (0.05 * rng.random() if path[i][1] >= h - 0.07 else 0)) for i in range(m)]
        mids = [[(p[0] + rng.uniform(-0.025, 0.025), max(0, p[1] + rng.uniform(-0.02, 0.02) * (p[1] > 0))) for p in inner] for _ in range(2)]
        outs, flap = [], []
        for f in (-1, 1):
            o = [(path[i][0] - (1 if path[i][0] < 0 else -1) * (rng.uniform(0.05, 0.24) if path[i][1] < h - 0.09 else rng.uniform(0, 0.12) * (abs(path[i][0]) > a - 0.2)), path[i][1] + (rng.uniform(0.04, 0.24) if path[i][1] >= h - 0.09 else 0)) for i in range(m)]
            outs.append(o)
        ys = [-d - 0.002, -d * 0.35, d * 0.35, d + 0.002]; rings = [inner, mids[0], mids[1], inner]
        for k in range(3):                                         # the thickness of the wall
            for i in range(m - 1):
                p, q, r, s = rings[k][i], rings[k + 1][i], rings[k + 1][i + 1], rings[k][i + 1]
                P.quad([(p[0], ys[k], p[1]), (q[0], ys[k + 1], q[1]), (r[0], ys[k + 1], r[1]), (s[0], ys[k], s[1])], brick)
        for f, o, y in ((-1, outs[0], -d - 0.006), (1, outs[1], d + 0.006)):     # bare brick round the hole, on both faces
            for i in range(m - 1):
                q = [(o[i][0], y, o[i][1]), (inner[i][0], y, inner[i][1]), (inner[i + 1][0], y, inner[i + 1][1]), (o[i + 1][0], y, o[i + 1][1])]
                P.quad(q if f < 0 else q[::-1], brick)
            for i in range(m - 1):                                 # the torn edge of the covering stands off a little
                e = 0.05 + 0.05 * rng.random(); mat = cover if f < 0 else back
                (x0, z0), (x1, z1) = o[i], o[i + 1]; sx = 1 if x0 < 0 else -1
                q = [(x0, y - 0.0 * f, z0), (x1, y, z1), (x1 - sx * 0.01, y + f * e * 0.55, z1 + 0.01), (x0 - sx * 0.01, y + f * e * rng.uniform(0.3, 0.7), z0 + 0.01)]
                if mat:
                    P.quad(q, mat); P.quad(q[::-1], mat)
        for i in range(16 if P.lod == 0 else 6):                   # ends of bricks along the edge
            k = rng.randrange(1, m - 1); x, z = inner[k]; side = z < h - 0.12
            P.box((x + (0.03 if x > 0 else -0.03) * side, rng.uniform(-0.09, 0.09), z + (0 if side else 0.02)), (0.10 if side else 0.20, rng.uniform(0.09, 0.11), 0.058), brick, 0.006, rot(rng.uniform(-6, 6), rng.uniform(-8, 8), rng.uniform(-8, 8)))
        for i in range(26 if P.lod == 0 else 8):                   # rubble keeps to both sides of the way
            s = rng.choice((-1, 1)); x = s * (a - rng.uniform(-0.12, 0.26) ** 1); y = rng.choice((-1, 1)) * rng.uniform(0.02, 0.62); g = rng.uniform(0.03, 0.10)
            P.box((x, y, g * 0.35), (g * 1.7, g, g * 0.7), brick if rng.random() < 0.6 else "KrCement", 0.006, rot(rng.uniform(-25, 25), rng.uniform(-25, 25), rng.uniform(0, 180)))
        for s in (-1, 1):                                          # a bent stud and a wire
            P.tube([V(s * (a - 0.03), 0.05, 0), V(s * (a - 0.02), 0.04, 0.9), V(s * (a - 0.10), -0.02, 1.4), V(s * (a - 0.06), -0.14, 1.62)], 0.006, "@metal_rust", seg=4)
        P.tube([V(-0.3, 0.02, h - 0.02), V(-0.26, 0.0, h - 0.22), V(-0.18, -0.06, h - 0.34)], 0.005, "@cable", seg=4)
    return fn


K_HOLE = 2.15
# width, seed, covering towards the south or west, towards the north or east
HOLES = {"R1R2": (2.0, 101, "KrTuftPink", "KrTuftBlue"), "R3R4": (2.0, 102, "KrPaintTeal", "KrDamaskGold"), "R2T": (2.0, 103, "KrTuftBlue", None), "R5R6": (2.0, 104, "KrPaintYellow", "KrBoards"),
         "R7R8": (2.0, 105, "KrLacquerRed", "KrBurnt"), "R3W": (2.0, 106, "KrPaintTeal", None), "R6K": (1.8, 107, None, None)}
for _n, (_w, _s, _a, _b) in HOLES.items():
    piece("Kr_Hole_" + _n, group="tường vỡ", structural=True, note="Tường vỡ %.1f x 2,15 m; gốc giữa tường, mặt -Y là phía nam hoặc phía tây" % _w)(lambda w=_w, s=_s, a=_a, b=_b, n=_n: {"": (broken_hole(w, K_HOLE, s, a, b, "KrBrickBurnt" if n == "R7R8" else "KrBrick"), dict(lods=1, lightmap=True))})
