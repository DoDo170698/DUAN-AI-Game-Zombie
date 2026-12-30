"""What stands and hangs in the karaoke house. Things on the floor have their origin in the middle of their footprint, things on a
wall on the wall, things under a ceiling at their upper end, sets for a table on the table top; the front looks to -Y.

Every name, brand, song and notice is made up (see karaoke_sheet.py).
"""
import math
import random

from karaoke_lib import *  # noqa: F401,F403
from karaoke_lib import CUT, GLOW, K, L, M, S, V, at, rot  # noqa: F401


def add(name, group="đồ", **meta):
    """Registers one piece; the function draws its only part."""
    def deco(fn):
        piece("Kr_" + name, group=group, **meta)(lambda: {"": fn}); return fn
    return deco


def pic(P, rect, x0, x1, z0, z1, y, part=(0, 0, 1, 1), m=None):
    P._emit([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], [[0, 1, 2, 3]], [uv_rect(rect, part)], printed(rect), m)


def flat(P, rect, x, y, z, w, d, yaw=0.0, part=(0, 0, 1, 1), lift=0.0):
    """A print lying on something."""
    P._emit([(-w / 2, -d / 2, 0), (w / 2, -d / 2, lift), (w / 2, d / 2, lift), (-w / 2, d / 2, 0)], [[0, 1, 2, 3]], [uv_rect(rect, part)], printed(rect), at(x, y, z, rot(0, 0, yaw)))


def pad(P, w, d, h, mat, m=None, nu=8, nv=6, n=8, k=2.2, crown=0.0, wave=0.0):
    """A cushion lying on z = 0: flat in the middle, rolled over at its edges."""
    ease = lambda q: math.copysign(1 - (1 - abs(2 * q - 1)) ** 1.9, 2 * q - 1)
    def fn(u, v):
        s, t = ease(u), ease(v); e = max(0.0, (1 - abs(s) ** n) * (1 - abs(t) ** n)) ** (1 / k)
        return V(s * w / 2, t * d / 2, h * e + (crown * (1 - s * s) * (1 - t * t) + wave * math.sin(s * 7 + t * 4)) * e)
    with P.placed(m or at()):
        P.grid(fn, nu, nv, mat)


def jag(P, x, y, z, r, mat, seed=1, m=None, squash=1.0, n=11):
    """A torn patch: a flat star with an uneven edge, looking up."""
    rng = random.Random(seed); pts = []
    for i in range(n):
        a = 2 * math.pi * i / n; q = r * rng.uniform(0.55, 1.1); pts.append((x + math.cos(a) * q, y + math.sin(a) * q * squash, z))
    name, uv = P._project(pts, [list(range(n))], mat); P._emit(pts, [list(range(n))], uv, name, m)


# --- seats -----------------------------------------------------------------------------------------------------

def sofa(P, length, depth=0.84, height=0.85, seat="KrLeatherBlack", back="KrChesterBlack", body="KrLeatherBlack", line="KrNeonPink", arms=True, gold=False, gone=(), torn=(), step=0.68, seed=1):
    """A bench along a wall with loose cushions. gone: cushions thrown off, torn: cushions with a rip (their numbers)."""
    a, d = length / 2, depth / 2; arm = 0.13 if arms else 0.0; rng = random.Random(seed)
    P.box((0, 0.03, 0.065), (length - 0.05, depth - 0.12, 0.13), "KrLacquerBlack", 0.0, drop=("-z",))
    if line:
        P.quad([(-a + 0.05, -d + 0.082, 0.085), (a - 0.05, -d + 0.082, 0.085), (a - 0.05, -d + 0.082, 0.105), (-a + 0.05, -d + 0.082, 0.105)], line, [(0, 0), (1, 0), (1, 1), (0, 1)])
    P.box((0, 0.0, 0.215), (length - 2 * arm + 0.02, depth, 0.17), body, 0.035, drop=("-z",))
    P.box((0, d - 0.085, 0.13 + (height - 0.19) / 2), (length - 2 * arm + 0.02, 0.17, height - 0.19), body, 0.035)
    n = max(1, round((length - 2 * arm) / step)); w = (length - 2 * arm) / n
    for i in range(n):
        x = -a + arm + (i + 0.5) * w
        if i not in gone:
            pad(P, w - 0.008, depth - 0.21, 0.165, seat, at(x, -0.085, 0.285, rot(0, 0, rng.uniform(-0.8, 0.8))), crown=0.015)
        else:
            P.quad([(x - w / 2, -d + 0.03, 0.302), (x + w / 2, -d + 0.03, 0.302), (x + w / 2, d - 0.17, 0.302), (x - w / 2, d - 0.17, 0.302)], "KrChar")
        pad(P, w - 0.008, height - 0.40, 0.15, back, at(x, d - 0.13, 0.42 + (height - 0.40) / 2, rot(82, 0, 0)), crown=0.02)
        if i in torn:
            jag(P, x + 0.05, -0.12, 0.468, 0.13, "KrFoam", seed + i, squash=0.6); jag(P, x + 0.05, -0.12, 0.466, 0.16, "KrChar", seed + i, squash=0.62)
    # A roll along the top of the back.
    P.tube([V(-a + arm, d - 0.075, height - 0.045), V(a - arm, d - 0.075, height - 0.045)], 0.062, back, seg=10, keep=True, caps=True)
    for s in (-1, 1) if arms else ():
        P.box((s * (a - arm / 2), 0.0, 0.33), (arm, depth - 0.02, 0.60), body, 0.045, drop=("-z",))
        if gold:
            P.box((s * (a - arm / 2), -d + 0.004, 0.33), (arm * 0.55, 0.016, 0.44), "KrGold", 0.006)
    if gold:
        P.box((0, -d + 0.012, 0.155), (length - 0.04, 0.02, 0.03), "KrGold", 0.004); P.tube([V(-a + arm, d - 0.075, height + 0.02), V(a - arm, d - 0.075, height + 0.02)], 0.012, "KrGold", seg=6, keep=True)


add("Sofa_4", note="Ghế băng 4,0 x 0,84 x 0,85 m; đổi màu bằng khe KrLeatherBlack (mặt ngồi) và KrChesterBlack (lưng)")(lambda P: sofa(P, 4.0, torn=(1,), seed=4))
add("Sofa_4b", note="Như Sofa_4, mất một nệm")(lambda P: sofa(P, 4.0, gone=(4,), torn=(2,), seed=7))
add("Sofa_6", note="Ghế băng 6,0 m")(lambda P: sofa(P, 6.0, torn=(3, 6), seed=6))
add("Sofa_2", note="Ghế băng 2,0 m")(lambda P: sofa(P, 2.0, torn=(0,), seed=2))
add("Sofa_VIP", note="Ghế băng VIP 6,0 x 0,84 x 0,95 m, viền vàng")(lambda P: sofa(P, 6.0, height=0.95, seat="KrLeatherCream", back="KrChesterCream", body="KrLeatherCream", line="KrNeonWarm", gold=True, torn=(2,), seed=9))
add("Sofa_Kids", note="Ghế băng thấp 4,0 x 0,84 x 0,70 m, nệm xen màu")(lambda P: kids_sofa(P))
add("Sofa_Loose", note="Nệm ngồi rơi dưới sàn")(lambda P: pad(P, 0.64, 0.62, 0.165, "KrLeatherBlack", crown=0.015))


def kids_sofa(P):
    a, d, h = 2.0, 0.42, 0.70; colours = ("KrLeatherYellow", "KrLeatherTeal", "KrLeatherPink", "KrLeatherBlue")
    P.box((0, 0.02, 0.06), (3.94, 0.74, 0.12), "KrLacquerWhite", 0.0, drop=("-z",)); P.box((0, 0, 0.19), (4.0, 0.84, 0.15), "KrLeatherCream", 0.035, drop=("-z",)); P.box((0, d - 0.08, 0.40), (4.0, 0.16, 0.50), "KrLeatherCream", 0.035)
    for i in range(6):
        x = -a + (i + 0.5) * 4 / 6; pad(P, 0.655, 0.65, 0.15, colours[i % 4], at(x, -0.08, 0.255), crown=0.02); pad(P, 0.655, 0.34, 0.14, colours[(i + 1) % 4], at(x, d - 0.12, 0.515, rot(82, 0, 0)), crown=0.02)


@add("Sofa_Wrapped", note="Ghế mới còn bọc ni lông, 0,9 x 2,0 m")
def _(P):
    with P.placed(at(0, 0, 0, rot(0, 0, 0))):
        sofa(P, 1.94, 0.82, 0.86, "KrLeatherBlue", "KrTuftBlue", "KrLeatherBlue", None, seed=11)
    # The film: a loose tent over it, glossy where the light hits it.
    def film(u, v):
        x = (u - 0.5) * 2.06; t = v * 4; r = 0.014 * math.sin(u * 40 + v * 9) + 0.010 * math.sin(u * 17 - v * 23)
        p = [(-0.47, 0.02), (-0.46, 0.49), (0.12, 0.52), (0.20, 0.90), (0.47, 0.90)]; i = min(3, int(t)); q = t - i
        return V(x, lerp(p[i][0], p[i + 1][0], q) + r, lerp(p[i][1], p[i + 1][1], q) + abs(r) * 1.6)
    P.grid(film, 14, 12, "GlassClear", both=True)
    for x in (-0.55, 0.5):                                       # brown tape
        P.grid(lambda u, v: film((x + (u - 0.5) * 0.06) / 2.06 + 0.5, v) + V(0, -0.004, 0.004), 1, 12, "@cardboard")


@add("Sofa_Upturned", note="Ghế lật chồng ván chắn cửa, 0,95 x 2,0 x 1,2 m, dài theo trục X")
def _(P):
    with P.placed(at(0, 0.02, 0.42, rot(-94, 0, 0))):
        with P.placed(at(0, 0, -0.42)):
            sofa(P, 1.96, 0.80, 0.84, "KrLeatherRed", "KrChesterRed", "KrLeatherBlack", None, torn=(1,), seed=13)
    for i, (x, z, r, l) in enumerate(((-0.35, 0.90, 4, 1.7), (0.30, 1.02, -7, 1.5), (0.05, 1.12, 2, 1.8))):
        P.box((x * 0.4, -0.12 + i * 0.1, z), (l, 0.16, 0.028), "@wood_light" if i % 2 else "@plywood", 0.003, rot(18, r, 3 - i * 4))
    P.box((0.55, 0.28, 0.98), (0.42, 0.42, 0.05), "KrLeatherBlack", 0.02, rot(25, 14, 30))
    for s in (-1, 1):
        P.cyl((0.55 + s * 0.16, 0.2, 0.98), (0.55 + s * 0.24, 0.05, 0.62), 0.012, "KrChrome", seg=6)


@add("Sofa_Burnt", note="Ghế cháy trơ khung lò xo, 4,0 x 0,84 x 0,75 m")
def _(P):
    a, d = 2.0, 0.42; rng = random.Random(88)
    P.box((0, 0.02, 0.12), (3.96, 0.78, 0.20), "KrChar", 0.02, drop=("-z",)); P.box((0, d - 0.09, 0.40), (3.98, 0.14, 0.42), "KrChar", 0.02)
    P.grid(lambda u, v: V((u - 0.5) * 3.9, -d + 0.05 + v * 0.62, 0.23 + 0.10 * max(0, math.sin(u * 13 + v * 3)) * (1 - abs(v - 0.5)) + 0.03 * math.sin(u * 47)), 22, 5, "KrChar")
    P.grid(lambda u, v: V((u - 0.5) * 3.9, d - 0.17 - 0.05 * math.sin(v * 3), 0.30 + v * (0.34 + 0.09 * math.sin(u * 9) + 0.05 * math.sin(u * 31))), 22, 4, "KrChar")
    for i in range(18):                                          # springs
        x, y = -1.7 + rng.random() * 3.4, -0.32 + rng.random() * 0.4; h = rng.uniform(0.10, 0.18); lean = rng.uniform(-0.05, 0.05)
        P.tube([V(x + math.cos(t * 1.7) * 0.032 + lean * t / 14, y + math.sin(t * 1.7) * 0.032, 0.26 + h * t / 14) for t in range(15)], 0.0025, "@metal_rust", seg=3)
    P.box((-1.93, 0, 0.30), (0.12, 0.8, 0.5), "KrChar", 0.03, drop=("-z",))


@add("Stool", note="Ghế đôn tròn bọc da 0,42 x 0,45 m; đổi khe KrLeatherBlack")
def _(P):
    P.lathe([(0.17, 0), (0.175, 0.03), (0.165, 0.05), (0.16, 0.36)], "KrLeatherBlack", seg=18, caps=(False, False)); P.lathe([(0.182, 0.03), (0.182, 0.05)], "KrChrome", seg=18, caps=(False, False))
    P.lathe([(0.17, 0.345), (0.205, 0.365), (0.212, 0.40), (0.20, 0.435), (0.14, 0.452), (0.0, 0.456)], "KrLeatherBlack", seg=18, caps=(True, False))


# --- tables ---------------------------------------------------------------------------------------------------------

def glass_table(P, w, d, h, line="KrNeonPink", gold=False, foot=0.34):
    """Black glass on a mirrored box, a line of diodes under the edge."""
    metal = "KrGold" if gold else "KrChrome"
    P.box((0, 0, h - 0.008), (w, d, 0.016), "KrLacquerBlack", 0.004)
    P.box((0, 0, h - 0.034), (w - 0.05, d - 0.05, 0.036), metal, 0.003, drop=("+z",))
    for s in (-1, 1):
        P.quad([(-w / 2 + 0.03, s * (d / 2 - 0.024), h - 0.030), (w / 2 - 0.03, s * (d / 2 - 0.024), h - 0.030), (w / 2 - 0.03, s * (d / 2 - 0.024), h - 0.019), (-w / 2 + 0.03, s * (d / 2 - 0.024), h - 0.019)][::s * -1], line, [(0, 0), (1, 0), (1, 1), (0, 1)])
    for x in ((-w / 2 + foot * 0.75, w / 2 - foot * 0.75) if w > 1.5 else (0,)):
        P.box((x, 0, (h - 0.05) / 2), (foot, d * 0.62, h - 0.05), "KrMosaic", 0.0, drop=("-z", "+z")); P.box((x, 0, 0.012), (foot + 0.05, d * 0.62 + 0.05, 0.024), metal, 0.003, drop=("-z",))


add("Table_24", note="Bàn kính 2,4 x 0,75 x 0,45 m")(lambda P: glass_table(P, 2.4, 0.75, 0.45))
add("Table_12", note="Bàn kính 1,2 x 0,75 x 0,45 m")(lambda P: glass_table(P, 1.2, 0.75, 0.45, foot=0.5))
add("Table_VIP", note="Bàn VIP 2,6 x 1,0 x 0,45 m")(lambda P: glass_table(P, 2.6, 1.0, 0.45, "KrNeonWarm", True, 0.44))
add("Table_Sq", note="Bàn cao 0,75 x 0,98 x 0,72 m")(lambda P: glass_table(P, 0.75, 0.98, 0.72, "KrNeonCyan", foot=0.42))


@add("Table_Kids", note="Bàn thấp trẻ em 1,0 x 0,7 x 0,48 m")
def _(P):
    P.box((0, 0, 0.462), (1.0, 0.7, 0.036), "KrLacquerWhite", 0.012); P.box((0, 0, 0.415), (0.88, 0.58, 0.06), "KrLeatherYellow", 0.006, drop=("+z",))
    for i, (sx, sy) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
        P.cyl((sx * 0.40, sy * 0.26, 0.40), (sx * 0.43, sy * 0.28, 0), 0.024, ("%p_red", "%p_blue", "%p_yellow", "%p_green")[i], 0.018, 10)


# --- pictures and sound -----------------------------------------------------------------------------------------------

def tv(P, w, cell, crack=False, burnt=False):
    h = w * 9 / 16; e = 0.016
    P.box((0, -0.012, 0), (w * 0.4, 0.024, h * 0.45), "@metal_black", 0.0, drop=("+y",)); P.box((0, -0.044, 0), (w + 2 * e, 0.040, h + 2 * e), "KrChar" if burnt else "%p_black", 0.006)
    if cell:
        picture(P, cell, w, h, y=-0.0648)
    else:
        P.quad([(-w / 2, -0.0648, -h / 2), (w / 2, -0.0648, -h / 2), (w / 2, -0.0648, h / 2), (-w / 2, -0.0648, h / 2)], "KrChar" if burnt else "GlassDark")
    if crack:
        rng = random.Random(3); cx, cz = w * 0.18, h * 0.12
        for i in range(13):
            a = i * 0.483 + rng.random() * 0.3; r, x, z = rng.uniform(0.25, 0.75) * h, cx, cz; q = [(x, z)]
            while math.hypot(x - cx, z - cz) < r and abs(x) < w / 2 - 0.02 and abs(z) < h / 2 - 0.02:
                a += rng.uniform(-0.35, 0.35); x += math.cos(a) * 0.06; z += math.sin(a) * 0.06; q.append((x, z))
            for (x0, z0), (x1, z1) in zip(q, q[1:]):
                n = V(z0 - z1, 0, x1 - x0).normalized() * 0.0014
                P._emit([(x0 - n.x, -0.0656, z0 - n.z), (x1 - n.x, -0.0656, z1 - n.z), (x1 + n.x, -0.0656, z1 + n.z), (x0 + n.x, -0.0656, z0 + n.z)], [[3, 2, 1, 0]], [uv_rect("p_white")], M.SHEET)
    if not burnt:
        P.box((w / 2 - 0.05, -0.0665, -h / 2 - 0.008), (0.012, 0.002, 0.004), "KrNeonRed", 0, keep=True)


for _c in range(1, 7):
    add("TV_%d" % _c, "màn hình", note="Tivi 55 inch treo tường, hình ô %d; gốc giữa màn, trên tường" % _c)(lambda P, c=_c: tv(P, 1.22, c))
add("TV_2_Cracked", "màn hình")(lambda P: tv(P, 1.22, 6, True))
add("TV_Big_1", "màn hình", note="Tivi 98 inch phòng VIP")(lambda P: tv(P, 2.17, 1))
add("TV_Dead", "màn hình", note="Tivi tắt")(lambda P: tv(P, 1.22, 0, True))
add("TV_Burnt", "màn hình", note="Tivi cháy")(lambda P: tv(P, 1.22, 0, False, True))


@add("Cabinet", note="Kệ máy 1,8 x 0,42 x 0,6 m: âm li, đầu máy, bàn trộn")
def _(P):
    cabinet(P, 1.8)


def cabinet(P, w, gold=False, h=0.50):
    metal = "KrGold" if gold else "KrChrome"; d = 0.40; a = w / 2; bay = 0.50
    P.box((0, 0.01, 0.03), (w - 0.06, d - 0.06, 0.06), "%p_black", 0.0, drop=("-z",))
    for x0, x1 in ((-a, -bay / 2), (bay / 2, a)):
        P.box(((x0 + x1) / 2, 0, 0.06 + (h - 0.06) / 2), (x1 - x0, d, h - 0.06), "KrLacquerBlack", 0.006)
        n = max(1, round((x1 - x0) / 0.62))
        for i in range(n):
            u0, u1 = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n; cushion(P, u0 + 0.012, u1 - 0.012, 0.075, h - 0.015, "KrLacquerPurple" if not gold else "KrLacquerWood", 0.012, 0.010, -d / 2); P.box((u1 - 0.05, -d / 2 - 0.022, 0.28), (0.012, 0.02, 0.14), metal, 0.003)
    P.box((0, 0, h - 0.012), (w + 0.03, d + 0.03, 0.024), "KrLacquerBlack", 0.006); P.box((0, -d / 2 - 0.013, h - 0.012), (w + 0.03, 0.006, 0.008), metal, 0.0)
    P.box((0, d / 2 - 0.012, 0.27), (bay, 0.02, 0.42), "%p_black", 0.0); P.box((0, 0, 0.072), (bay, d, 0.024), "KrLacquerBlack", 0.0)
    for z, hh, rect in ((0.085, 0.135, "amp"), (0.235, 0.095, "player"), (0.345, 0.12, "amp")):
        P.box((0, 0.02, z + hh / 2), (0.44, d - 0.10, hh), "%p_black", 0.004); pic(P, rect, -0.215, 0.215, z + 0.004, z + hh - 0.004, -d / 2 + 0.0685)
        P.quad([(-0.10, -d / 2 + 0.067, z + 0.012), (0.02, -d / 2 + 0.067, z + 0.012), (0.02, -d / 2 + 0.067, z + 0.030), (-0.10, -d / 2 + 0.067, z + 0.030)], GLOW, uv_rect("g_vu")) if rect == "amp" else None
    P.quad([(-a, -d / 2 + 0.028, 0.052), (a, -d / 2 + 0.028, 0.052), (a, -d / 2 + 0.028, 0.060), (-a, -d / 2 + 0.028, 0.060)], "KrNeonWarm" if gold else "KrNeonPurple", [(0, 0), (1, 0), (1, 1), (0, 1)])
    # The mixer on top, its face up, and a snake of cables.
    with P.placed(at(0.42 * a, -0.02, h, rot(0, 0, -4))):
        P._emit([(-0.21, -0.15, 0.035), (0.21, -0.15, 0.035), (0.21, 0.15, 0.085), (-0.21, 0.15, 0.085)], [[0, 1, 2, 3]], [uv_rect("mixer")], M.SHEET)
        for q in ([(-0.21, -0.15, 0), (0.21, -0.15, 0), (0.21, -0.15, 0.035), (-0.21, -0.15, 0.035)], [(0.21, -0.15, 0), (0.21, 0.15, 0), (0.21, 0.15, 0.085), (0.21, -0.15, 0.035)], [(0.21, 0.15, 0), (-0.21, 0.15, 0), (-0.21, 0.15, 0.085), (0.21, 0.15, 0.085)], [(-0.21, 0.15, 0), (-0.21, -0.15, 0), (-0.21, -0.15, 0.035), (-0.21, 0.15, 0.085)]):
            P.quad(q, "%p_black")
    for i in range(3):
        cable(P, [(0.42 * a - 0.1 + i * 0.06, 0.13, h + 0.06), (0.1 + i * 0.03, 0.19, h + 0.02), (0.05 + i * 0.04, 0.205, 0.40)], 0.004, "@cable", -0.02, 4)


@add("Cabinet_VIP", note="Kệ máy VIP 3,0 x 0,42 x 0,6 m")
def _(P):
    cabinet(P, 3.0, True)


@add("Selector", note="Máy chọn bài 0,4 x 0,5 x 1,3 m, màn nghiêng về phía người đứng; đổi khe KrNeonPink")
def _(P):
    P.box((0, 0.02, 0.02), (0.40, 0.46, 0.04), "KrChrome", 0.008, drop=("-z",)); P.box((0, 0.06, 0.50), (0.24, 0.20, 0.94), "KrLacquerBlack", 0.02, drop=("-z", "+z"))
    for s in (-1, 1):
        P.quad([(s * 0.085 - 0.006, -0.0415, 0.08), (s * 0.085 + 0.006, -0.0415, 0.08), (s * 0.085 + 0.006, -0.0415, 0.92), (s * 0.085 - 0.006, -0.0415, 0.92)], "KrNeonPink", [(0, 0), (1, 0), (1, 1), (0, 1)])
    sheet(P, "brand", 0.10, 0.027, at(0, -0.0418, 0.62))
    with P.placed(at(0, 0.0, 1.08, rot(-24, 0, 0))):
        P.box((0, 0.045, 0), (0.46, 0.08, 0.42), "KrLacquerBlack", 0.022); P.box((0, 0.012, 0), (0.47, 0.012, 0.43), "KrChrome", 0.004)
        pic(P, "kiosk", -0.205, 0.205, -0.185, 0.0, 0.0045, (0, 0, 1, 0.46)); picture(P, 5, 0.40, 0.197, at(0, 0.0045, 0.105))
    P.box((0, 0.06, 1.0), (0.12, 0.12, 0.12), "%p_black", 0.01)


def box_speaker(P, w, d, h, horn=True):
    """Black cabinet, two cones behind a steel grille."""
    P.box((0, 0, h / 2), (w, d, h), "%p_black", 0.012); y = -d / 2 - 0.002
    sheet(P, "grille", w - 0.035, h - 0.035, at(0, y, h / 2), part=(0, 0, 1, 1))
    r = min(w * 0.40, h * 0.27)
    for cz, q in ((h * 0.34, r), (h * 0.74, r * 0.72)):
        n = P.seg(20, 8); ring_ = [(math.cos(2 * math.pi * i / n) * q, y - 0.0015, cz + math.sin(2 * math.pi * i / n) * q) for i in range(n)]; u = uv_rect("cone")
        P._emit(ring_, [list(range(n))], [[(lerp(u[0][0], u[1][0], 0.5 + 0.49 * math.cos(2 * math.pi * i / n)), lerp(u[0][1], u[3][1], 0.5 + 0.49 * math.sin(2 * math.pi * i / n))) for i in range(n)]], M.SHEET)
        P.torus((0, y - 0.002, cz), q, 0.006, "KrChrome", "Y", 20, 5)
    sheet(P, "brand", 0.10, 0.027, at(0, y - 0.002, 0.045))


@add("Speaker_Wall", note="Loa treo tường 0,34 x 0,28 x 0,56 m, chúi xuống; gốc trên tường, giữa loa")
def _(P):
    P.box((0, -0.03, 0.0), (0.12, 0.06, 0.16), "@metal_black", 0.004); P.cyl((0, -0.05, 0.0), (0, -0.14, 0.0), 0.016, "@metal_black", seg=8)
    with P.placed(at(0, -0.24, 0, rot(16, 0, 0)) @ at(0, 0, -0.28)):
        box_speaker(P, 0.34, 0.27, 0.56)
    cable(P, [(0.05, -0.02, 0.05), (0.07, -0.012, 0.42)], 0.005, "@cable", 0, 3)


@add("PullSpeaker", note="Loa kéo 0,45 x 0,45 x 1,05 m, có mặt máy và đèn nháy")
def _(P):
    P.box((0, 0.0, 0.50), (0.43, 0.40, 0.88), "%p_black", 0.03); y = -0.203
    for cz, q in ((0.30, 0.165), (0.62, 0.115)):
        n = P.seg(22, 8); u = uv_rect("cone"); P._emit([(math.cos(2 * math.pi * i / n) * q, y, cz + math.sin(2 * math.pi * i / n) * q) for i in range(n)], [list(range(n))], [[(lerp(u[0][0], u[1][0], 0.5 + 0.49 * math.cos(2 * math.pi * i / n)), lerp(u[0][1], u[3][1], 0.5 + 0.49 * math.sin(2 * math.pi * i / n))) for i in range(n)]], M.SHEET)
        P.torus((0, y - 0.004, cz), q + 0.012, 0.010, "KrNeonPurple" if q > 0.15 else "KrNeonCyan", "Y", 24, 5, keep=True)
    with P.placed(at(0, -0.16, 0.985, rot(-50, 0, 0))):
        P.box((0, 0.02, 0), (0.41, 0.05, 0.17), "%p_black", 0.008); pic(P, "g_buttons", -0.15, 0.0, -0.05, 0.0, -0.0062); pic(P, "g_vu", 0.02, 0.17, -0.05, 0.0, -0.0062); pic(P, "player", -0.18, 0.18, 0.012, 0.07, -0.0062)
    for s in (-1, 1):
        P.cyl((s * 0.17, 0.215, 0.10), (s * 0.17, 0.215, 1.18), 0.009, "KrChrome", seg=6); P.cyl((s * 0.20, 0.16, 0.05), (s * 0.24, 0.16, 0.05), 0.05, "@rubber", seg=12)
    P.box((0, 0.215, 1.18), (0.36, 0.024, 0.024), "%p_black", 0.006)


# --- things people hold -------------------------------------------------------------------------------------------------

def bottle(P, x, y, z=0.0, yaw=0.0, lie=False, green=False, r=0.031, h=0.262):
    """A bottle of beer with its label; lying it points along its yaw."""
    m = at(x, y, z + (r if lie else 0), rot(0, 0, yaw)) @ (rot(0, 90, 0) if lie else at()); glass = "%p_green" if green else "%p_amber"
    with P.placed(m):
        P.lathe([(r * 0.92, 0), (r, 0.012), (r, h * 0.55), (r * 0.86, h * 0.64), (r * 0.44, h * 0.78), (r * 0.40, h * 0.93)], glass, seg=12, caps=(lie, False)); P.lathe([(r * 0.47, h * 0.925), (r * 0.47, h)], "%p_gold", seg=8, caps=(False, True))
        if P.lod < 2:
            n = P.seg(10, 5); u = uv_rect("bottle")
            for i in range(n):
                a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; t0, t1 = (i * 2 / n) % 1, ((i * 2 / n) % 1) + 2 / n; q = r * 1.015; U = lambda t: lerp(u[0][0], u[1][0], min(1, t))
                P._emit([(math.cos(a0) * q, math.sin(a0) * q, h * 0.16), (math.cos(a1) * q, math.sin(a1) * q, h * 0.16), (math.cos(a1) * q, math.sin(a1) * q, h * 0.46), (math.cos(a0) * q, math.sin(a0) * q, h * 0.46)], [[0, 1, 2, 3]], [[(U(t0), u[0][1]), (U(t1), u[0][1]), (U(t1), u[3][1]), (U(t0), u[3][1])]], M.SHEET)


def can(P, x, y, z=0.0, yaw=0.0, lie=False):
    r, h = 0.033, 0.12
    with P.placed(at(x, y, z + (r if lie else 0), rot(0, 0, yaw)) @ (rot(0, 90, 0) if lie else at())):
        n = P.seg(12, 5); u = uv_rect("can")
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            P._emit([(math.cos(a0) * r, math.sin(a0) * r, 0.006), (math.cos(a1) * r, math.sin(a1) * r, 0.006), (math.cos(a1) * r, math.sin(a1) * r, h - 0.01), (math.cos(a0) * r, math.sin(a0) * r, h - 0.01)], [[0, 1, 2, 3]], [[(lerp(u[0][0], u[1][0], i / n), u[0][1]), (lerp(u[0][0], u[1][0], (i + 1) / n), u[0][1]), (lerp(u[0][0], u[1][0], (i + 1) / n), u[3][1]), (lerp(u[0][0], u[1][0], i / n), u[3][1])]], M.SHEET)
        P.lathe([(r, h - 0.01), (r * 0.86, h), (0.0, h - 0.003)], "%p_steel", seg=12, caps=(False, False)); P.lathe([(r * 0.8, 0), (r, 0.006)], "%p_steel", seg=12, caps=(True, False))


def tumbler(P, x, y, z=0.0, beer=True, lie=False, yaw=0.0):
    with P.placed(at(x, y, z + (0.034 if lie else 0), rot(0, 0, yaw)) @ (rot(0, 88, 0) if lie else at())):
        P.lathe([(0.026, 0), (0.034, 0.11)], "GlassClear", seg=10, caps=(True, False)); P.lathe([(0.033, 0.11), (0.025, 0.006)], "GlassClear", seg=10, caps=(False, False))
        if beer and not lie:
            P.lathe([(0.0245, 0.006), (0.0295, 0.07)], "%p_yellow", seg=8, caps=(False, False)); P.lathe([(0.0295, 0.07), (0.031, 0.088), (0.0, 0.092)], "%p_white", seg=8, caps=(False, False))


def microphone(P, m, ring_mat="KrGold", wire=None):
    """Lying along +X, its middle at the origin."""
    with P.placed(m @ rot(0, 90, 0)):
        P.lathe([(0.013, -0.12), (0.016, -0.10), (0.0185, 0.02), (0.021, 0.045)], "%p_black", seg=12); P.lathe([(0.0235, 0.045), (0.0235, 0.055)], ring_mat, seg=12); P.lathe([(0.021, 0.052), (0.028, 0.068), (0.0285, 0.085), (0.021, 0.106), (0.0, 0.113)], "@metal_galvanised", seg=12, caps=(False, False))


def remote(P, x, y, z, yaw=0.0):
    with P.placed(at(x, y, z, rot(0, 0, yaw))):
        P.box((0, 0, 0.009), (0.05, 0.16, 0.018), "%p_black", 0.004); flat(P, "remote", 0, 0, 0.0186, 0.046, 0.152)


def book(P, x, y, z, yaw=0.0, open_=False):
    with P.placed(at(x, y, z, rot(0, 0, yaw))):
        if open_:
            u = uv_rect("songpages"); n = P.seg(8, 2)
            for i in range(n):
                f = lambda t: 0.006 + 0.020 * abs(math.sin(t * 2 * math.pi)) ** 0.6; t0, t1 = i / n, (i + 1) / n
                P._emit([((t0 - .5) * .42, -.145, f(t0)), ((t1 - .5) * .42, -.145, f(t1)), ((t1 - .5) * .42, .145, f(t1)), ((t0 - .5) * .42, .145, f(t0))], [[0, 1, 2, 3]], [[(lerp(u[0][0], u[1][0], t0), u[0][1]), (lerp(u[0][0], u[1][0], t1), u[0][1]), (lerp(u[0][0], u[1][0], t1), u[3][1]), (lerp(u[0][0], u[1][0], t0), u[3][1])]], M.SHEET)
            P.box((0, 0, 0.003), (0.43, 0.30, 0.006), "%p_purple", 0.0)
        else:
            P.box((0, 0, 0.013), (0.21, 0.295, 0.024), "@paper", 0.0); P.box((0, 0, 0.026), (0.215, 0.30, 0.003), "%p_purple", 0.0); flat(P, "songcover", 0, 0, 0.0280, 0.215, 0.30)


def fruit(P, x, y, z=0.0, seed=1, basket=True):
    """A basket of fruit as it comes with the room: apples, oranges, a dragon fruit, bananas, grapes."""
    rng = random.Random(seed)
    with P.placed(at(x, y, z)):
        if basket:
            P.lathe([(0.10, 0), (0.105, 0.015), (0.155, 0.075), (0.165, 0.08)], "@wood_light", seg=18, caps=(True, False)); P.lathe([(0.158, 0.08), (0.10, 0.02), (0.0, 0.016)], "@wood_dark", seg=18, caps=(False, False)); P.tube([V(-0.155, 0, 0.075)] + [V(-0.155 * math.cos(t), 0, 0.075 + 0.17 * math.sin(t)) for t in (0.5, 1.0, 1.57, 2.1, 2.6)] + [V(0.155, 0, 0.075)], 0.007, "@wood_light", seg=5)
        for i, (px, py, pz, r, c) in enumerate(((-.07, -.03, .07, .038, "@tomato"), (.0, -.07, .07, .036, "@orange_fruit"), (.07, -.03, .07, .038, "@tomato"), (.05, .05, .07, .037, "@orange_fruit"), (-.05, .05, .07, .037, "@mango"), (0, 0, .115, .040, "@tomato"))):
            P.ball((px, py, pz), r, c, 10, 0.92, tilt=rot(rng.uniform(-20, 20), rng.uniform(-20, 20), 0))
        P.ball((-0.02, 0.045, 0.125), (0.05, 0.038, 0.038), "@plastic_pink", 10, tilt=rot(0, 20, 40))
        for i in range(4):
            P.tube([V(0.06, 0.02 + i * 0.012, 0.10), V(0.10, 0.0 + i * 0.022, 0.135 + i * 0.004), V(0.155, -0.01 + i * 0.028, 0.125)], 0.014, "@banana", seg=6, caps=True)
        for i in range(14):
            P.ball((0.02 + rng.gauss(0, .018) + .05, -0.09 + rng.gauss(0, .014), 0.095 + rng.gauss(0, .012)), 0.0115, "@eggplant", 6)


def cake(P, x, y, z=0.0, eaten=True):
    """The birthday cake: two layers, 20 on it, a slice missing."""
    n = P.seg(28, 10); c0, c1 = uv_rect("cakeside")[0], uv_rect("cakeside")[2]
    with P.placed(at(x, y, z)):
        P.lathe([(0.19, 0), (0.195, 0.006), (0.19, 0.012)], "%p_gold", seg=24)
        for r, z0, z1 in ((0.15, 0.012, 0.085), (0.10, 0.085, 0.145)):
            cut = 0.86 if eaten and r > 0.12 else 1.0; m_ = int(n * cut)
            for i in range(m_):
                a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; t0, t1 = (i * 3 / n) % 1, (i * 3 / n) % 1 + 3 / n; U = lambda t: lerp(c0[0], c1[0], min(1, t))
                P._emit([(math.cos(a0) * r, math.sin(a0) * r, z0), (math.cos(a1) * r, math.sin(a1) * r, z0), (math.cos(a1) * r, math.sin(a1) * r, z1), (math.cos(a0) * r, math.sin(a0) * r, z1)], [[0, 1, 2, 3]], [[(U(t0), c0[1]), (U(t1), c0[1]), (U(t1), c1[1]), (U(t0), c1[1])]], M.SHEET)
            q = uv_rect("caketop"); pts = [(math.cos(2 * math.pi * i / n) * r, math.sin(2 * math.pi * i / n) * r, z1) for i in range(m_ + (cut < 1))] + ([(0, 0, z1)] if cut < 1 else [])
            P._emit(pts, [list(range(len(pts)))], [[(lerp(q[0][0], q[1][0], 0.5 + p[0] / r * 0.49), lerp(q[0][1], q[3][1], 0.5 + p[1] / r * 0.49)) for p in pts]], M.SHEET)
            if cut < 1:
                for i, s in ((0, 1), (m_, -1)):
                    a = 2 * math.pi * i / n; f = [(0, 0, z0), (math.cos(a) * r, math.sin(a) * r, z0), (math.cos(a) * r, math.sin(a) * r, z1), (0, 0, z1)]; P.quad(f[::-1] if s < 0 else f, "@egg")
            for i in range(16 if P.lod == 0 else 0):
                a = 2 * math.pi * i / 16
                if i / 16 < cut:
                    P.ball((math.cos(a) * r * 0.90, math.sin(a) * r * 0.90, z1 + 0.004), 0.013, "%p_white" if i % 2 else "%p_pink", 6, 0.8)
        solid_text(P, "20", "bungee", 0.085, "%p_gold", 0.012, m=at(0, 0.0, 0.195), res=2); solid_text(P, "20", "bungee", 0.085, "%p_gold", 0.004, m=at(0, 0.002, 0.195, rot(0, 0, 180)), res=2)
        for s in (-1, 1):
            P.cyl((s * 0.03, 0, 0.145), (s * 0.03, 0, 0.17), 0.002, "%p_white", seg=4)


def candle(P, x, y, z=0.0, h=0.07, lit_=True):
    P.lathe([(0.020, 0), (0.019, h), (0.012, h + 0.002), (0.0, h - 0.004)], "%p_white", (x, y, z), 9, caps=(False, False)); P.lathe([(0.035, 0), (0.033, 0.003), (0.0, 0.004)], "%p_white", (x, y, z + 0.0005), 9, caps=(False, False))
    if lit_:
        P.lathe([(0.0, 0.0), (0.0065, 0.010), (0.005, 0.022), (0.0, 0.040)], "KrNeonWarm", (x, y, z + h + 0.003), 7, keep=True, caps=(False, False))


def noodles(P, x, y, z=0.0):
    P.lathe([(0.036, 0), (0.048, 0.10), (0.050, 0.104)], "%p_red", (x, y, z), 12, caps=(True, False)); P.lathe([(0.047, 0.10), (0.042, 0.07), (0.0, 0.074)], "@egg", (x, y, z), 12, caps=(False, False)); P.lathe([(0.0405, 0.03), (0.0465, 0.075)], "%p_yellow", (x, y, z), 12, caps=(False, False))


def dish(P, x, y, z=0.0, r=0.10, food="@bean", heap=20, size=0.009):
    P.lathe([(r * 0.55, 0), (r * 0.6, 0.006), (r, 0.022), (r * 1.01, 0.025), (r * 0.62, 0.010), (0, 0.009)], "%p_white", (x, y, z), 16, caps=(True, False)); rng = random.Random(int(x * 997) + heap)
    for i in range(heap if P.lod == 0 else 0):
        a, q = i * 2.4, math.sqrt((i + .5) / heap) * r * 0.55; P.ball((x + math.cos(a) * q, y + math.sin(a) * q, z + 0.012 + 0.018 * (1 - q / r)), size * rng.uniform(.8, 1.2), food, 5, 0.8)


def tissue(P, x, y, z=0.0, yaw=0.0):
    with P.placed(at(x, y, z, rot(0, 0, yaw))):
        P.box((0, 0, 0.045), (0.22, 0.115, 0.09), "%p_blue", 0.004); pic(P, "tissue", -0.105, 0.105, 0.004, 0.086, -0.0585); limp(P, "p_white", 0.11, 0.09, m=at(0, 0, 0.125, rot(0, 0, 10)), nu=4, nv=3, sag=0.03, curl=0.05, seed=3)


def snack(P, x, y, z=0.0, yaw=0.0):
    with P.placed(at(x, y, z + 0.02, rot(-84, 0, yaw))):
        S.bag(P, "snack", 0.16, 0.20, 0.045)


def confetti(P, hx, hy, count, seed, z=0.004):
    rng = random.Random(seed); names = [uv_rect(n) for n in ("p_pink", "p_blue", "p_yellow", "p_white", "p_purple", "p_gold")]
    for i in range(count if P.lod == 0 else count // 3):
        x, y, a, w, h = rng.gauss(0, hx * 0.5), rng.gauss(0, hy * 0.5), rng.uniform(0, 3.14), rng.uniform(0.010, 0.022), rng.uniform(0.006, 0.012)
        if abs(x) < hx and abs(y) < hy:
            c, s = math.cos(a), math.sin(a); P._emit([(x - c * w + s * h, y - s * w - c * h, z), (x + c * w + s * h, y + s * w - c * h, z), (x + c * w - s * h, y + s * w + c * h, z + rng.uniform(0, 0.006)), (x - c * w - s * h, y - s * w + c * h, z)], [[0, 1, 2, 3]], [names[i % 6]], M.SHEET)


# --- sets for the tables ------------------------------------------------------------------------------------------------

@add("Set_Party", "bày bàn", note="Bàn tiệc sinh nhật 2,3 x 0,7 m")
def _(P):
    cake(P, 0.05, 0.02); fruit(P, -0.78, 0.10, seed=2)
    for x, y, yaw, lie in ((-0.42, 0.22, 0, 0), (-0.33, 0.17, 0, 0), (0.48, 0.20, 0, 0), (0.62, -0.10, 28, 1), (0.86, 0.12, -70, 1)):
        bottle(P, x, y, 0, yaw, bool(lie))
    for x, y, lie in ((-0.55, -0.16, 0), (0.34, -0.22, 0), (0.44, -0.27, 0), (1.02, -0.18, 1)):
        can(P, x, y, 0, x * 200, bool(lie))
    for x, y in ((-0.30, -0.20), (0.30, 0.24), (0.74, 0.24)):
        tumbler(P, x, y)
    tumbler(P, -1.02, -0.20, lie=True, yaw=40); dish(P, 0.36, 0.05, 0, 0.09); tissue(P, 1.0, 0.18, 0, 12); snack(P, -1.0, 0.18, 0, 30); microphone(P, at(-0.52, -0.02, 0.026, rot(0, 0, 24))); remote(P, -0.68, -0.22, 0, 60); confetti(P, 1.1, 0.33, 70, 5, 0.002)
    for i, (x, y) in enumerate(((-0.18, 0.20), (0.24, -0.16), (0.18, 0.27))):            # plates with what was left of the cake
        P.lathe([(0.05, 0), (0.075, 0.010), (0.0, 0.004)], "%p_white", (x, y, 0), 12, caps=(False, False)); P.box((x, y, 0.022), (0.05, 0.035, 0.03), "@egg", 0.004, rot(0, 0, i * 50)); P.box((x, y, 0.040), (0.05, 0.035, 0.008), "%p_pink", 0.002, rot(0, 0, i * 50))


@add("Set_Beer", "bày bàn", note="Bàn bia 0,7 x 0,9 m")
def _(P):
    for x, y, yaw, lie in ((-0.24, 0.30, 0, 0), (-0.17, 0.34, 0, 0), (-0.10, 0.29, 0, 0), (-0.21, 0.22, 0, 0), (0.24, -0.34, 0, 0), (0.12, 0.10, 65, 1), (-0.05, -0.36, 160, 1)):
        bottle(P, x, y, 0, yaw, bool(lie))
    for x, y in ((0.20, 0.30), (-0.26, -0.06), (0.26, -0.12), (0.02, -0.18)):
        tumbler(P, x, y)
    dish(P, 0.08, 0.30, 0, 0.085, "@bean", 26); dish(P, -0.12, -0.22, 0, 0.10, "@meat_fat", 14, 0.014); microphone(P, at(0.10, -0.04, 0.026, rot(0, 0, 110))); remote(P, -0.27, 0.08, 0, 14)


@add("Set_Beer_B", "bày bàn", note="Bàn bia thứ hai")
def _(P):
    for x, y, yaw, lie in ((0.24, 0.36, 0, 0), (0.17, 0.30, 0, 0), (0.27, 0.27, 0, 0), (-0.26, -0.33, 0, 0), (-0.19, -0.37, 0, 0), (-0.02, 0.02, 20, 1)):
        bottle(P, x, y, 0, yaw, bool(lie))
    for x, y, lie in ((-0.24, 0.30, 0), (-0.16, 0.36, 0), (0.20, -0.30, 1)):
        can(P, x, y, 0, 40, bool(lie))
    tumbler(P, -0.10, -0.16); tumbler(P, 0.16, 0.02, lie=True, yaw=200); book(P, 0.10, -0.16, 0, 14, True); tissue(P, -0.22, 0.08, 0, 80); snack(P, 0.05, 0.36, 0, -20)


@add("Set_VIP", "bày bàn", note="Bàn VIP 2,4 x 0,9 m: xô đá, đĩa trái cây lớn, li vang")
def _(P):
    fruit(P, -0.25, 0.08, seed=4, basket=False); P.lathe([(0.12, 0), (0.125, 0.01), (0.22, 0.045), (0.23, 0.05), (0.12, 0.02), (0, 0.018)], "KrGold", (-0.25, 0.08, 0), 22, caps=(True, False))
    P.lathe([(0.085, 0), (0.09, 0.01), (0.115, 0.20), (0.122, 0.205), (0.110, 0.20), (0.09, 0.15), (0, 0.15)], "KrChrome", (0.55, 0.16, 0), 20, caps=(True, False)); bottle(P, 0.57, 0.17, 0.10, 0, False, True, 0.038, 0.31)
    for i in range(12 if P.lod == 0 else 0):
        a = i * 2.4; P.box((0.55 + math.cos(a) * 0.06, 0.16 + math.sin(a) * 0.06, 0.165), (0.035, 0.03, 0.03), "%p_white", 0.004, rot(i * 40, i * 25, i * 60))
    for x, y, lie in ((0.18, 0.28, 0), (0.30, -0.24, 0), (-0.72, 0.26, 0), (-0.92, -0.10, 0), (0.86, -0.22, 1)):
        with P.placed(at(x, y, 0 if not lie else 0.038, rot(0, 88 if lie else 0, x * 300 if lie else 0))):
            P.lathe([(0.032, 0), (0.030, 0.003), (0.004, 0.010), (0.004, 0.09), (0.030, 0.115), (0.036, 0.15), (0.030, 0.19)], "GlassClear", seg=12, caps=(True, False)); P.lathe([(0.006, 0.094), (0.028, 0.117), (0.0335, 0.142), (0, 0.142)], "%p_red", seg=10, caps=(False, False)) if not lie else None
    for x, y, yaw in ((-0.55, -0.16, 15), (0.02, -0.26, -20)):
        microphone(P, at(x, y, 0.026, rot(0, 0, yaw)))
    book(P, 0.98, 0.12, 0, -18, True); remote(P, 0.62, -0.16, 0, 78); dish(P, -0.62, 0.06, 0, 0.09); dish(P, 0.32, 0.02, 0, 0.09, "@orange_fruit", 10, 0.018)
    P.lathe([(0.05, 0), (0.055, 0.03), (0.045, 0.03), (0.04, 0.012), (0, 0.012)], "GlassClear", (-1.05, 0.22, 0), 12, caps=(True, False)); bottle(P, -0.98, 0.30); bottle(P, 1.08, -0.28, 0, 160, True)


@add("Set_Kids", "bày bàn", note="Bàn trẻ em 0,9 x 0,6 m: nước ngọt, giấy vẽ, micro đồ chơi, lá thư")
def _(P):
    flat(P, "kidsdraw", -0.16, 0.04, 0.003, 0.30, 0.22, 12); flat(P, "kidsnote", 0.17, -0.12, 0.004, 0.30, 0.22, -9)
    microphone(P, at(0.30, 0.16, 0.026, rot(0, 0, 60)), "%p_pink"); rng = random.Random(4)
    for i in range(9):
        x, y, a = rng.uniform(-0.4, 0.4), rng.uniform(-0.28, 0.0), rng.uniform(0, 180); P.box((x, y, 0.009), (0.085, 0.008, 0.008), ("%p_red", "%p_blue", "%p_yellow", "%p_green", "%p_pink")[i % 5], 0.002, rot(0, 0, a))
    for x, y, c in ((-0.36, 0.22, "%p_orange"), (0.02, 0.24, "%p_pink")):
        P.lathe([(0.028, 0), (0.036, 0.10)], "GlassClear", (x, y, 0), 10, caps=(True, False)); P.lathe([(0.027, 0.004), (0.033, 0.07), (0, 0.071)], c, (x, y, 0), 9, caps=(False, False)); P.cyl((x, y, 0.01), (x + 0.03, y + 0.01, 0.17), 0.003, "%p_red", seg=5)
    snack(P, -0.34, -0.16, 0, 70)


@add("Set_Siege", "bày bàn", note="Đồ của người cố thủ 1,1 x 0,7 m: mì li, nước, nến, pin")
def _(P):
    for x, y in ((-0.40, 0.18), (-0.28, 0.24), (0.10, 0.26)):
        noodles(P, x, y)
    candle(P, 0.02, 0.0, 0, 0.055); candle(P, 0.10, -0.05, 0, 0.085); candle(P, -0.06, -0.07, 0, 0.03, False)
    for x, y, yaw, lie in ((0.42, 0.20, 0, 0), (0.35, 0.26, 0, 0), (0.30, -0.20, 24, 1)):
        with P.placed(at(x, y, 0.03 if lie else 0, rot(0, 0, yaw)) @ (rot(0, 90, 0) if lie else at())):
            P.lathe([(0.030, 0), (0.032, 0.01), (0.032, 0.15), (0.013, 0.19), (0.013, 0.20)], "GlassClear", seg=10); P.lathe([(0.015, 0.20), (0.015, 0.22)], "%p_blue", seg=8); P.lathe([(0.0325, 0.07), (0.0325, 0.12)], "%p_blue", seg=10, caps=(False, False))
    flat(P, "exitplan", -0.22, -0.12, 0.003, 0.36, 0.27, -14); can(P, 0.24, 0.02); remote(P, 0.46, -0.06, 0, 100)
    for i in range(4):
        P.cyl((-0.46 + i * 0.03, -0.22, 0.007), (-0.46 + i * 0.03, -0.17, 0.007), 0.007, "%p_black" if i % 2 else "%p_gold", seg=6)


@add("Set_Wet", "bày bàn", note="Bàn phòng ngập: vài lon và giỏ trái cây đổ")
def _(P):
    for x, y, yaw, lie in ((-0.6, 0.12, 30, 1), (-0.42, -0.15, 0, 0), (0.5, 0.18, -50, 1)):
        bottle(P, x, y, 0, yaw, bool(lie))
    can(P, 0.2, -0.1, 0, 70, True); can(P, -0.1, 0.2); tumbler(P, 0.75, -0.12, lie=True); book(P, 0.05, 0.05, 0, 20, True); microphone(P, at(-0.85, -0.1, 0.026, rot(0, 0, -30))); tissue(P, 0.9, 0.16, 0, -20); remote(P, 0.36, 0.02, 0, 40)


# --- on the floor --------------------------------------------------------------------------------------------------------

@add("Fallen_Bottles", "rác", note="Chai lăn và mảnh vỡ trên sàn, khoảng 1,6 x 1,2 m")
def _(P):
    rng = random.Random(21)
    for i in range(6):
        bottle(P, rng.uniform(-0.7, 0.7), rng.uniform(-0.5, 0.5), 0, rng.uniform(0, 360), True, i == 4)
    can(P, 0.3, -0.42, 0, 30, True); can(P, -0.55, 0.3, 0, 120, True); shards(P, 0.1, 0.1, 0.5, 26, 5, "%p_amber")


def shards(P, x, y, r, count, seed, mat="GlassClear", size=0.045):
    rng = random.Random(seed)
    for i in range(count if P.lod == 0 else count // 3):
        a, q = rng.uniform(0, 6.28), r * math.sqrt(rng.random()); s = size * rng.uniform(0.35, 1.2); c = (x + math.cos(a) * q, y + math.sin(a) * q); b = rng.uniform(0, 6.28); h = rng.uniform(0.002, 0.016)
        p = [(c[0] + math.cos(b + k * 2.1 + rng.uniform(-.4, .4)) * s, c[1] + math.sin(b + k * 2.1) * s, 0.003 + (h if k == 1 else 0)) for k in range(3)]
        name, uv = P._project(p, [[0, 1, 2]], mat); P._emit(p, [[0, 1, 2]], uv, name)


add("Shards", "rác", note="Mảnh kính 1,2 m")(lambda P: shards(P, 0, 0, 0.6, 70, 9, "%p_steel", 0.05))
add("Confetti", "rác", note="Kim tuyến rắc sàn 3 x 2 m")(lambda P: confetti(P, 1.5, 1.0, 260, 31))


@add("Balloons_Floor", "tiệc", note="Bóng bay lăn dưới sàn 1,6 x 1,0 m")
def _(P):
    for i, (x, y, r, c) in enumerate(((-0.6, 0.1, 0.13, "%p_pink"), (-0.35, 0.32, 0.12, "%p_purple"), (0.1, -0.15, 0.135, "%p_gold"), (0.5, 0.2, 0.125, "%p_pink"), (0.72, -0.2, 0.10, "%p_blue"))):
        balloon(P, x, y, r * 0.98, r, c, rot(60 + i * 25, 0, i * 77))


def balloon(P, x, y, z, r, mat, tilt=None):
    with P.placed(at(x, y, z, tilt or rot())):
        P.lathe([(r * 0.10, -r * 1.22), (r * 0.05, -r * 1.16), (r * 0.42, -r * 0.92), (r * 0.80, -r * 0.55), (r, 0), (r * 0.86, r * 0.52), (r * 0.5, r * 0.86), (0, r)], mat, seg=14, caps=(True, False))


@add("Balloons_Bunch", "tiệc", note="Chùm bóng bay buộc dây, gốc ở nút buộc, cao 1,5 m")
def _(P):
    rng = random.Random(17); mats = ("%p_pink", "%p_white", "%p_purple", "%p_gold", "%p_pink", "%p_blue")
    for i in range(11):
        a, q = i * 2.4, 0.09 + 0.24 * math.sqrt(i / 11); x, y, z = math.cos(a) * q, math.sin(a) * q, 1.35 - q * 1.1 + rng.uniform(-0.10, 0.12); balloon(P, x, y, z, rng.uniform(0.105, 0.13), mats[i % 6], rot(rng.uniform(-14, 14), rng.uniform(-14, 14), 0))
        cable(P, [(x, y, z - 0.14), (0, 0, 0.0)], 0.0012, "%p_white", 0.03, 5, 3)


@add("Balloons_Corner", "tiệc", note="Vòm bóng bay ở góc trần, 1,6 x 1,6 m, gốc ở góc tường và trần, chạy theo +X và xuống dưới")
def _(P):
    rng = random.Random(29); mats = ("%p_pink", "%p_white", "%p_gold", "%p_purple", "%p_pink")
    for i in range(46):
        t = i / 45; q = 1.55 * t; x, z = (1.55 - q * 2, -0.10) if t < 0.5 else (0.0, -(q - 0.775) * 2); r = rng.uniform(0.07, 0.15)
        balloon(P, max(0.10, x) + rng.uniform(-0.06, 0.06), -0.12 - rng.uniform(0, 0.13), z - 0.03 + rng.uniform(-0.07, 0.03), r, mats[i % 5], rot(rng.uniform(-50, 50), rng.uniform(-50, 50), 0))


def foil(P, text, size, mat, seed=1, gap=1.12, sag=0.0, font="bungee"):
    """Letters of inflated foil on a string, each hanging its own way."""
    rng = random.Random(seed); x, out = 0.0, []
    for ch in text:
        if ch == " ":
            x += size * 0.42; continue
        w = text_size(ch, font, size)[0]; out.append((ch, x + w / 2)); x += w * gap + size * 0.05
    for ch, cx in out:
        t = cx / x * 2 - 1; drop = -sag * (1 - t * t)
        solid_text(P, ch, font, size, mat, 0.03, 0.030, at(cx - x / 2, -0.055, drop + rng.uniform(-0.012, 0.012), rot(0, rng.uniform(-7, 7), rng.uniform(-8, 8))), 2, 1)
    cable(P, [(-x / 2 - 0.1, -0.02, size * 0.42 + 0.05), (0, -0.02, size * 0.42 - sag), (x / 2 + 0.1, -0.02, size * 0.42 + 0.05)], 0.0016, "%p_white", 0.01, 6, 3)


add("Foil_20", "tiệc", note="Hai số 2 0 bằng bóng nhôm, cao 0,85 m")(lambda P: foil(P, "20", 1.05, "KrGold", 3))
add("Foil_Letters", "tiệc", note="Dây chữ bóng nhôm SINH NHẬT, dài khoảng 2,3 m")(lambda P: foil(P, "SINH NHẬT", 0.30, "KrRose", 6, sag=0.12))


@add("Banner_Bday", "tiệc", note="Băng rôn sinh nhật 2,5 x 0,53 m, một góc đã rơi")
def _(P):
    limp(P, "banner_bday", 2.5, 0.53, m=at(0, -0.02, 0, rot(0, 5, 0)), nu=14, nv=4, sag=0.05, curl=0.12, seed=2)
    P.tube([V(-1.26, -0.01, 0.40), V(-1.32, -0.004, 0.55)], 0.002, "%p_white", seg=3)


@add("Banner_Class", "tiệc", note="Băng rôn họp lớp 3,4 x 0,66 m")
def _(P):
    limp(P, "banner_class", 3.4, 0.66, m=at(0, -0.02, 0, rot(0, -1.5, 0)), nu=16, nv=4, sag=0.045, curl=0.05, seed=5)
    for s in (-1, 1):
        for z in (-0.3, 0.3):
            P.tube([V(s * 1.69, -0.01, z), V(s * 1.80, -0.004, z * 1.3)], 0.002, "%p_white", seg=3)


def bunting(P, w, sag, h=0.36, fallen=False):
    u = uv_rect("c_bunting"); n = P.seg(16, 6); top = lambda t: (-sag * 4 * t * (1 - t)) if not fallen else (-1.5 * t ** 2.2)
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n; X = lambda t: (t - 0.5) * w * (1 if not fallen else 1 - 0.35 * t)
        for f in (1, -1):
            q = [(X(t0), 0, top(t0) - h), (X(t1), 0, top(t1) - h), (X(t1), 0, top(t1)), (X(t0), 0, top(t0))]; uv = [(lerp(u[0][0], u[1][0], t0), u[0][1]), (lerp(u[0][0], u[1][0], t1), u[0][1]), (lerp(u[0][0], u[1][0], t1), u[3][1]), (lerp(u[0][0], u[1][0], t0), u[3][1])]
            P._emit(q if f > 0 else q[::-1], [[0, 1, 2, 3]], [uv if f > 0 else uv[::-1]], CUT)


add("Bunting", "tiệc", note="Dây cờ giấy 3,0 m, võng 0,3 m; gốc giữa dây")(lambda P: bunting(P, 3.0, 0.30))
add("Bunting_Torn", "tiệc", note="Dây cờ đứt một đầu, 2,8 m")(lambda P: bunting(P, 2.8, 0, fallen=True))
add("Tinsel", "tiệc", note="Rèm kim tuyến 1,5 x 1,86 m; gốc giữa mép trên")(lambda P: limp(P, "c_tinsel", 1.5, 1.86, m=at(0, -0.03, -0.93), nu=8, nv=4, sag=0.05, curl=0.0, seed=8))
add("Ribbon", "tiệc", note="Dải ruy băng xoắn 0,26 x 0,7 m; gốc mép trên")(lambda P: limp(P, "c_ribbon", 0.26, 0.70, m=at(0, -0.02, -0.35), nu=3, nv=6, sag=0.05, curl=0.0, seed=9))


# --- under the ceiling -------------------------------------------------------------------------------------------------------

@add("MirrorBall", "đèn", note="Quả cầu gương 0,36 m; gốc ở trần, treo 0,42 m")
def _(P):
    P.lathe([(0.05, -0.05), (0.05, 0.0)], "%p_black", seg=12); P.cyl((0, 0, -0.05), (0, 0, -0.10), 0.006, "KrChrome", seg=5)
    n, k, r = P.seg(26, 10), P.seg(15, 7), 0.18; c = -0.28
    for j in range(k):                                            # flat facets, each a mirror of its own
        a0, a1 = math.pi * j / k - math.pi / 2, math.pi * (j + 1) / k - math.pi / 2; m = max(5, round(n * math.cos((a0 + a1) / 2)))
        for i in range(m):
            b0, b1 = 2 * math.pi * i / m, 2 * math.pi * (i + 1) / m; e = 0.94; am, bm = (a0 + a1) / 2, (b0 + b1) / 2
            f = lambda a, b: (math.cos(am + (a - am) * e) * math.cos(bm + (b - bm) * e) * r, math.cos(am + (a - am) * e) * math.sin(bm + (b - bm) * e) * r, c + math.sin(am + (a - am) * e) * r)
            P._emit([f(a0, b0), f(a0, b1), f(a1, b1), f(a1, b0)], [[0, 1, 2, 3]], [[(0, 0), (.05, 0), (.05, .05), (0, .05)]], "KrChrome")
    P.ball((0, 0, c), r * 0.985, "%p_black", 20)


@add("Chandelier", "đèn", note="Đèn chùm pha lê VIP, rộng 1,1 m; gốc ở trần, treo 0,62 m")
def _(P):
    P.lathe([(0.12, -0.03), (0.13, 0.0)], "KrGold", seg=20); P.cyl((0, 0, 0), (0, 0, -0.5), 0.012, "KrGold", seg=8); rng = random.Random(41)
    for R, z, drops in ((0.54, -0.22, 40), (0.38, -0.34, 28), (0.22, -0.46, 18)):
        P.torus((0, 0, z), R, 0.014, "KrGold", "Z", 40, 6); P.torus((0, 0, z - 0.012), R - 0.012, 0.007, "KrNeonWarm", "Z", 40, 4, keep=True)
        for i in range(3):
            a = 2.1 * i; P.cyl((math.cos(a) * R, math.sin(a) * R, z), (0, 0, z + 0.14), 0.004, "KrGold", seg=4)
        for i in range(drops if P.lod == 0 else drops // 3):
            a = 2 * math.pi * i / (drops if P.lod == 0 else drops // 3); x, y = math.cos(a) * R, math.sin(a) * R; l = 0.12 + 0.03 * (i % 3)
            P.lathe([(0.0, 0.0), (0.011, 0.02), (0.004, 0.05), (0.009, 0.075), (0.0, 0.11)], "KrChrome" if i % 2 else "GlassClear", (x, y, z - l), 6, caps=(False, False), keep=True)
    P.ball((0, 0, -0.56), 0.05, "KrGold", 12)


@add("Vent", "đèn", note="Máy lạnh âm trần 0,85 m bung một góc; gốc ở trần")
def _(P):
    with P.placed(at(0, 0, 0, rot(0, 7, 3))):
        P.box((0, 0, -0.02), (0.86, 0.86, 0.04), "%p_white", 0.01)
        for a in range(4):
            with P.placed(rot(0, 0, a * 90)):
                P.box((0, -0.34, -0.044), (0.62, 0.07, 0.012), "%p_black", 0.0, rot(12, 0, 0))
        for i in range(7):
            P.box((0, -0.18 + i * 0.06, -0.043), (0.40, 0.02, 0.006), "@metal_aluminium", 0)


# --- on the walls --------------------------------------------------------------------------------------------------------------

for _i, _g in enumerate(("KrNeonPink", "KrNeonCyan", "KrNeonBlue", "KrNeonWarm", "KrNeonYellow", "KrNeonWhite", "KrNeonRed", "KrNeonYellow"), 1):
    @add("Plate_%d" % _i, "biển", note="Biển phòng %d, 0,34 x 0,42 m" % _i)
    def _(P, i=_i, g=_g):
        P.box((0, -0.012, 0), (0.34, 0.024, 0.42), "KrLacquerBlack", 0.004); sheet(P, "room_%d" % i, 0.305, 0.383, at(0, -0.0255, 0)); P.tube([V(-0.155, -0.026, -0.195), V(0.155, -0.026, -0.195), V(0.155, -0.026, 0.195), V(-0.155, -0.026, 0.195)], 0.006, g, seg=5, closed=True, keep=True)


@add("Exit", "biển", note="Đèn LỐI THOÁT hai mặt 0,5 x 0,2 m; gốc ở trần, treo 0,3 m")
def _(P):
    P.box((0, 0, -0.20), (0.52, 0.05, 0.22), "%p_white", 0.006); sheet(P, "g_exit", 0.50, 0.20, at(0, -0.0262, -0.20)); sheet(P, "g_exit", 0.50, 0.20, at(0, 0.0262, -0.20, rot(0, 0, 180)))
    for s in (-1, 1):
        P.cyl((s * 0.2, 0, 0), (s * 0.2, 0, -0.09), 0.004, "KrChrome", seg=4)


def framed(P, rect, w, h, edge="%p_black", glass=True, wide=0.02):
    P.box((0, -0.010, 0), (w + 2 * wide, 0.020, h + 2 * wide), edge, 0.004); sheet(P, rect, w, h, at(0, -0.0208, 0))


add("Rules", "biển", note="Nội quy phòng hát 0,46 x 0,63 m")(lambda P: framed(P, "rules", 0.46, 0.63, "%p_steel"))
add("Fire_Rules", "biển", note="Bảng khi có cháy 0,43 x 0,60 m")(lambda P: framed(P, "pccc", 0.43, 0.60, "%p_red"))
add("Exit_Plan", "biển", note="Sơ đồ thoát hiểm 0,70 x 0,53 m, đúng mặt bằng")(lambda P: framed(P, "exitplan", 0.70, 0.53, "%p_steel"))
add("Licence", "biển", note="Giấy chứng nhận hết hạn 0,42 x 0,30 m")(lambda P: framed(P, "licence", 0.42, 0.30, "%p_gold", wide=0.03))
add("Camera_Note", "biển")(lambda P: sheet(P, "camera", 0.42, 0.12, at(0, -0.003, 0)))
add("NoSmoke", "biển")(lambda P: sheet(P, "nosmoke", 0.22, 0.22, at(0, -0.003, 0)))
add("Repair_Note", "biển", note="Giấy báo phòng đang sửa 0,60 x 0,42 m")(lambda P: limp(P, "repair", 0.60, 0.42, m=at(0, -0.012, 0, rot(0, 3, 0)), nu=5, nv=4, sag=0.012, curl=0.05, seed=12))
add("Shut_Note", "biển")(lambda P: sheet(P, "shut", 0.42, 0.165, at(0, -0.006, 0, rot(0, -4, 0))))
for _n, _w in (("staff", 0.55), ("kitchen", 0.40), ("store", 0.40), ("wc", 0.45), ("owner", 0.62)):
    add("Label_" + _n.capitalize(), "biển")(lambda P, n=_n, w=_w: (P.box((0, -0.008, 0), (w, 0.016, w * S.ATLAS["rects"][n][3] / S.ATLAS["rects"][n][2]), "%p_black", 0.003), sheet(P, n, w, w * S.ATLAS["rects"][n][3] / S.ATLAS["rects"][n][2], at(0, -0.0165, 0))))


def lightbox(P, rect, w, h, edge="KrGold", d=0.09):
    P.box((0, -d / 2, 0), (w + 0.05, d, h + 0.05), edge, 0.008, drop=("+y",)); sheet(P, rect, w, h, at(0, -d - 0.0012, 0))


for _i in (1, 2, 3):
    add("Poster_%d" % _i, "đèn", note="Hộp đèn quảng cáo 0,75 x 1,05 m")(lambda P, i=_i: lightbox(P, "g_poster_%d" % i, 0.75, 1.05, "KrChrome"))
add("Menu_Box", "đèn", note="Hộp đèn mời dùng thử 1,3 x 0,8 m")(lambda P: lightbox(P, "g_menu", 1.30, 0.80))
add("VIP_Box", "đèn", note="Hộp chữ V.I.P 0,8 x 0,32 m")(lambda P: lightbox(P, "g_vip", 0.80, 0.32))
add("Led_Hello", "đèn", note="Bảng chữ chạy KÍNH CHÀO 1,6 x 0,36 m")(lambda P: lightbox(P, "g_led2", 1.60, 0.36, "%p_black", 0.07))
add("Tally", "chữ vẽ", note="Vạch đếm ngày 1,0 x 0,73 m")(lambda P: sheet(P, "c_tally", 1.0, 0.73, at(0, -0.004, 0)))
add("Warning", "chữ vẽ", note="Lời cảnh báo sơn tay 1,3 x 0,65 m")(lambda P: sheet(P, "c_warning", 1.3, 0.65, at(0, -0.004, 0)))
for _n, _w in (("sun", 0.6), ("cloud", 0.75), ("rainbow", 1.7), ("bear", 0.95), ("rabbit", 0.85), ("star", 0.26), ("notes", 0.42), ("web", 0.6)):
    add("Sticker_" + _n.capitalize(), "chữ vẽ")(lambda P, n="c_" + _n, w=_w: sheet(P, n, w, w * S.ATLAS["rects"][n][3] / S.ATLAS["rects"][n][2], at(0, -0.004, 0)))


@add("Hose_Box", "đồ tường", note="Tủ vòi chữa cháy 0,6 x 0,2 x 0,8 m, cửa mở hé")
def _(P):
    P.box((0, -0.09, 0), (0.60, 0.18, 0.80), "%p_red", 0.006, drop=("-y", "+y")); P.quad([(-0.29, -0.01, -0.39), (0.29, -0.01, -0.39), (0.29, -0.01, 0.39), (-0.29, -0.01, 0.39)], "%p_red")
    for i in range(5):
        P.torus((0, -0.10, 0.02), 0.20 - i * 0.032, 0.015, "%p_white", "Y", 24, 5)
    P.cyl((0.18, -0.09, -0.32), (0.18, -0.09, -0.12), 0.018, "@metal_brass", 0.012, 8)
    with P.placed(at(-0.30, -0.18, 0, rot(0, 0, -62))):
        P.box((0.30, -0.008, 0), (0.60, 0.016, 0.80), "%p_red", 0.004); P.box((0.30, -0.018, 0.06), (0.40, 0.004, 0.46), "GlassDark", 0)


# --- the logo behind the desk ------------------------------------------------------------------------------------------------------

@add("Logo", "đèn", note="Chữ neon Ngõ Nhỏ và KARAOKE 2,3 x 1,2 m sau quầy; gốc giữa, trên tường")
def _(P):
    neon_text(P, "Ngõ Nhỏ", "pacifico", 0.74, "KrNeonPink", 0.0125, -0.05, 5, m=at(-0.05, 0, 0.12)); neon_text(P, "KARAOKE", "bold", 0.26, "KrNeonCyan", 0.009, -0.045, 3, 1.35, at(0.05, 0, -0.46))
    for pts, c in (([V(-0.95, -0.05, -0.70), V(0.95, -0.05, -0.70)], "KrNeonPurple"),):
        P.tube(pts, 0.010, c, seg=6, keep=True, caps=True)
    with P.placed(at(1.12, 0, 0.42, rot(0, 28, 0))):              # a microphone, one line
        tube_line(P, arc(0, 0.17, 0.115, -30, 210, 14, -0.05), 0.010, "KrNeonYellow"); tube_line(P, [V(-0.10, -0.05, 0.11), V(-0.055, -0.05, -0.28), V(0.055, -0.05, -0.28), V(0.10, -0.05, 0.11)], 0.010, "KrNeonYellow"); tube_line(P, [V(-0.115, -0.05, 0.11), V(0.115, -0.05, 0.11)], 0.010, "KrNeonYellow")
    for x, z in ((-0.9, 0.34), (-0.4, 0.10), (0.1, 0.2), (0.55, 0.36), (-0.7, -0.46), (0.0, -0.46), (0.7, -0.46), (0.9, -0.70)):
        P.cyl((x, 0, z), (x, -0.045, z), 0.006, "KrChrome", seg=5)


# --- the lobby --------------------------------------------------------------------------------------------------------------------------

@add("Desk", note="Quầy lễ tân 4,0 x 0,75 x 1,12 m, mặt trước -Y")
def _(P):
    a, d, h = 2.0, 0.375, 1.06
    P.box((0, 0.02, 0.05), (3.94, 0.66, 0.10), "KrChrome", 0.0, drop=("-z",)); P.box((0, 0.02, 0.10 + (h - 0.10) / 2), (3.96, 0.66, h - 0.10), "KrLacquerBlack", 0.0, drop=("+z", "-y")); P.quad([(-1.98, -0.31, 0.1), (1.98, -0.31, 0.1), (1.98, -0.31, h), (-1.98, -0.31, h)], "KrLacquerBlack")
    n = 6
    for i in range(n):
        x0, x1 = -1.98 + 3.96 * i / n, -1.98 + 3.96 * (i + 1) / n; cushion(P, x0 + 0.05, x1 - 0.05, 0.16, 0.86, "KrTuftPurple", 0.055, 0.035, -0.31)
    for i in range(n + 1):
        x = max(-1.955, min(1.955, -1.98 + 3.96 * i / n)); P.box((x, -0.325, 0.53), (0.05, 0.05, 0.80), "KrGold", 0.006)
    P.box((0, -0.335, 0.90), (3.98, 0.055, 0.05), "KrGold", 0.008); P.quad([(-1.96, -0.365, 0.935), (1.96, -0.365, 0.935), (1.96, -0.365, 0.950), (-1.96, -0.365, 0.950)], "KrNeonPink", [(0, 0), (1, 0), (1, 1), (0, 1)])
    P.quad([(-1.96, -0.312, 0.112), (1.96, -0.312, 0.112), (1.96, -0.312, 0.128), (-1.96, -0.312, 0.128)], "KrNeonPurple", [(0, 0), (1, 0), (1, 1), (0, 1)])
    P.box((0, 0, h + 0.03), (4.04, 0.78, 0.055), "KrFloorBlack", 0.012); P.box((0, -0.2, h + 0.0), (4.0, 0.34, 0.02), "KrGold", 0.0)


@add("Desk_Things", "bày bàn", note="Đồ trên quầy 3,6 x 0,6 m: máy tính tiền, sổ phòng, mèo vẫy tay, chuông, kẹo")
def _(P):
    with P.placed(at(0.95, 0.10, 0, rot(0, 0, 196))):              # the screen looks at the cashier
        P.box((0, 0, 0.012), (0.26, 0.20, 0.024), "%p_black", 0.006); P.cyl((0, 0.02, 0.02), (0, 0.03, 0.18), 0.022, "%p_black", seg=8)
        with P.placed(at(0, 0, 0.29, rot(-10, 0, 0))):
            P.box((0, 0.02, 0), (0.40, 0.035, 0.29), "%p_black", 0.008); sheet(P, "g_pos", 0.375, 0.262, at(0, 0.0015, 0))
    flat(P, "ledger", 0.35, 0.06, 0.012, 0.44, 0.31, 174); P.box((0.35, 0.06, 0.005), (0.46, 0.33, 0.012), "%p_blue", 0.002, rot(0, 0, 174)); P.cyl((0.18, -0.06, 0.016), (0.30, -0.11, 0.016), 0.005, "%p_blue", seg=6)
    cat(P, -1.55, 0.02); P.lathe([(0.045, 0), (0.05, 0.008), (0.044, 0.026), (0.02, 0.045), (0.006, 0.048), (0.006, 0.058), (0, 0.060)], "KrChrome", (-0.35, -0.12, 0), 16)
    P.lathe([(0.05, 0), (0.09, 0.05), (0.095, 0.055), (0.085, 0.05), (0, 0.03)], "GlassClear", (-0.75, -0.05, 0), 16, caps=(True, False)); rng = random.Random(6)
    for i in range(22 if P.lod == 0 else 0):
        a, q = i * 2.4, 0.055 * math.sqrt((i + .5) / 22); P.box((-0.75 + math.cos(a) * q, -0.05 + math.sin(a) * q, 0.045 + 0.02 * rng.random()), (0.030, 0.014, 0.011), ("%p_red", "%p_yellow", "%p_blue", "%p_green")[i % 4], 0.002, rot(rng.uniform(-30, 30), 0, rng.uniform(0, 180)))
    book(P, -1.15, 0.05, 0, 24); book(P, -1.13, 0.06, 0.028, 14); microphone(P, at(0.0, 0.16, 0.026, rot(0, 0, 150))); remote(P, -0.10, -0.02, 0, 70); remote(P, -0.18, 0.02, 0, 84); remote(P, -0.26, 0.0, 0, 96)
    for x, y, yaw, lie in ((1.55, 0.12, 0, 0), (1.63, 0.05, 0, 0), (1.50, -0.12, 200, 1)):
        bottle(P, x, y, 0, yaw, bool(lie))
    P.box((1.72, 0.20, 0.10), (0.12, 0.10, 0.20), "%p_white", 0.008); sheet(P, "stocknote", 0.13, 0.13, at(-0.55, 0.16, 0.075, rot(-20, 0, 12)))


def cat(P, x, y):
    """A gold cat that waves, the kind every till has."""
    with P.placed(at(x, y, 0)):
        P.lathe([(0.060, 0), (0.072, 0.02), (0.076, 0.06), (0.062, 0.11), (0.045, 0.125)], "KrGold", seg=16); P.ball((0, -0.005, 0.165), (0.062, 0.054, 0.052), "KrGold", 16)
        for s in (-1, 1):
            P.cyl((s * 0.038, 0, 0.195), (s * 0.046, 0, 0.235), 0.017, "KrGold", 0.001, 6, keep=True); P.ball((s * 0.022, -0.052, 0.172), 0.007, "%p_black", 6, keep=True)
        P.ball((0, -0.056, 0.156), 0.006, "%p_red", 6, keep=True); P.lathe([(0.050, 0.120), (0.053, 0.130)], "%p_red", seg=16, caps=(False, False)); P.ball((0, -0.056, 0.118), 0.013, "%p_yellow", 8)
        P.cyl((0.062, -0.01, 0.10), (0.088, -0.02, 0.21), 0.019, "KrGold", 0.021, 8); P.ball((0.090, -0.02, 0.222), 0.026, "KrGold", 10); P.box((-0.045, -0.062, 0.070), (0.045, 0.012, 0.075), "%p_yellow", 0.004, rot(0, -14, 0))


@add("Drinks", note="Kệ rượu bia sau quầy 3,4 x 0,4 x 2,1 m, có đèn từng ngăn")
def _(P):
    a, d = 1.7, 0.2; rng = random.Random(77)
    P.box((0, 0.17, 1.05), (3.4, 0.05, 2.1), "KrLacquerBlack", 0.0); P.quad([(-1.66, 0.144, 0.75), (1.66, 0.144, 0.75), (1.66, 0.144, 2.02), (-1.66, 0.144, 2.02)], "KrMosaic")
    for x in (-1.68, -0.58, 0.58, 1.68):
        P.box((x, 0, 1.05), (0.04, 0.38, 2.1), "KrLacquerBlack", 0.004)
    P.box((0, 0, 0.36), (3.36, 0.38, 0.72), "KrLacquerBlack", 0.0); P.box((0, 0, 2.08), (3.44, 0.42, 0.06), "KrLacquerBlack", 0.008)
    for i in range(6):
        x = -1.68 + 3.36 * (i + 0.5) / 6; cushion(P, x - 0.265, x + 0.265, 0.05, 0.69, "KrLacquerPurple", 0.014, 0.010, -0.19); P.box((x + 0.22, -0.215, 0.40), (0.012, 0.02, 0.16), "KrGold", 0.003)
    for z in (0.74, 1.17, 1.60):
        P.box((0, -0.01, z), (3.34, 0.34, 0.022), "KrLacquerBlack", 0.0); P.quad([(-1.66, -0.182, z - 0.008), (1.66, -0.182, z - 0.008), (1.66, -0.182, z + 0.004), (-1.66, -0.182, z + 0.004)], "KrNeonPurple", [(0, 0), (1, 0), (1, 1), (0, 1)])
        x = -1.60
        while x < 1.60:
            if min(abs(x - q) for q in (-0.58, 0.58)) > 0.06 and rng.random() > (0.16 if z > 1 else 0.40):
                k = rng.random(); y = rng.uniform(-0.05, 0.04)
                if k < 0.72:
                    with P.placed(at(x, y, z + 0.011)):
                        S.turned(P, [(0.031, 0, 0.031, 0.045, "p_amber" if k < 0.5 else "p_green", False), (0.0315, 0.045, 0.0315, 0.125, "bottle", True), (0.031, 0.125, 0.0135, 0.205, "p_amber" if k < 0.5 else "p_green", False), (0.0135, 0.205, 0.0125, 0.262, "p_gold", False)], 5, y=0)
                else:
                    with P.placed(at(x, y, z + 0.011)):
                        S.turned(P, [(0.033, 0, 0.033, 0.115, "can", True), (0.033, 0.115, 0.028, 0.122, "p_steel", False)], 5, y=0)
            x += 0.078


@add("Aquarium", note="Bể cá vỡ trên tủ 0,55 x 1,8 x 1,35 m, dài theo trục X, mặt -Y")
def _(P):
    a, d = 0.90, 0.265; rng = random.Random(14)
    P.box((0, 0, 0.36), (1.78, 0.52, 0.72), "KrLacquerBlack", 0.006, drop=("-z",))
    for s in (-1, 0, 1):
        cushion(P, s * 0.59 - 0.28, s * 0.59 + 0.28, 0.06, 0.66, "KrLacquerPurple", 0.014, 0.010, -0.26)
    P.box((0, 0, 0.735), (1.82, 0.56, 0.03), "%p_black", 0.004)
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.box((sx * (a - 0.012), sy * (d - 0.012), 1.03), (0.024, 0.024, 0.56), "%p_black", 0.0)
    P.box((0, 0, 1.325), (1.82, 0.56, 0.05), "%p_black", 0.006); P.quad([(-0.80, 0.02, 1.298), (0.80, 0.02, 1.298), (0.80, -0.03, 1.298), (-0.80, -0.03, 1.298)], "KrNeonBlue", [(0, 0), (1, 0), (1, 1), (0, 1)])
    pic(P, "g_tank", -0.88, 0.88, 0.75, 1.30, d - 0.028)
    P.grid(lambda u, v: V((u - 0.5) * 1.75, (v - 0.5) * 0.49, 0.775 + 0.02 * math.sin(u * 14) + 0.018 * math.sin(v * 9 + u * 5)), 14, 4, "@sack")
    for i in range(14):                                              # drooping plastic plants, a castle, stones
        x, y = rng.uniform(-0.8, 0.8), rng.uniform(-0.12, 0.2); h = rng.uniform(0.12, 0.34); c = rng.choice(("@leaf_green", "@leaf_light", "%p_pink"))
        P.grid(lambda u, v, x=x, y=y, h=h: V(x + (u - 0.5) * 0.035 * (1 - v * 0.6) + 0.05 * math.sin(v * 3 + x * 9) * v, y - 0.05 * v * v, 0.78 + h * v), 1, 5, c, both=True)
    for i in range(7):
        P.ball((rng.uniform(-0.8, 0.8), rng.uniform(-0.2, 0.1), 0.79), rng.uniform(0.03, 0.06), "@concrete", 7, 0.7)
    for x, s in ((0.35, 1.0), (0.47, 0.75)):
        P.cyl((x, 0.05, 0.77), (x, 0.05, 0.77 + 0.20 * s), 0.05 * s, "@paint_cream", seg=10); P.cyl((x, 0.05, 0.77 + 0.20 * s), (x, 0.05, 0.77 + 0.30 * s), 0.062 * s, "@paint_red", 0.002, 10)
    # What is left of the front pane.
    pts = [(-0.88, 0.75), (-0.62, 0.75), (-0.66, 0.90), (-0.72, 0.98), (-0.70, 1.12), (-0.80, 1.20), (-0.79, 1.30), (-0.88, 1.30)]; tri = lambda q: P._emit([(x, -d + 0.012, z) for x, z in q] + [(x, -d + 0.016, z) for x, z in q], [list(range(len(q))), list(range(2 * len(q) - 1, len(q) - 1, -1))], [[(0, 0)] * len(q)] * 2, "GlassClear")
    tri(pts); tri([(0.88, 0.75), (0.88, 1.30), (0.70, 1.30), (0.74, 1.18), (0.66, 1.05), (0.73, 0.92), (0.60, 0.84), (0.55, 0.75)]); tri([(-0.40, 0.75), (0.30, 0.75), (0.18, 0.79), (0.02, 0.83), (-0.12, 0.78), (-0.28, 0.81)])
    tri([(-0.30, 1.30), (-0.22, 1.21), (-0.12, 1.24), (0.0, 1.17), (0.10, 1.26), (0.22, 1.30)])


@add("Aquarium_Spill", "rác", note="Mảnh bể, sỏi và cá chết trên sàn 1,8 x 1,2 m, phía -Y")
def _(P):
    rng = random.Random(15); shards(P, 0, 0, 0.7, 60, 3, "%p_steel", 0.07)
    for i in range(50 if P.lod == 0 else 12):
        P.ball((rng.gauss(0, 0.4), rng.gauss(0.1, 0.25), 0.006), rng.uniform(0.006, 0.013), "@sack", 5, 0.6)
    for x, y, yaw, c in ((-0.35, -0.2, 20, "%p_orange"), (0.18, -0.32, 130, "%p_red"), (0.42, 0.05, 250, "%p_orange"), (-0.05, 0.18, 80, "%p_yellow")):
        with P.placed(at(x, y, 0.012, rot(0, 0, yaw))):
            P.ball((0, 0, 0), (0.042, 0.020, 0.009), c, 8, keep=False); P._emit([(-0.036, 0, 0.0), (-0.068, -0.020, 0.002), (-0.068, 0.020, 0.002)], [[0, 2, 1]], [uv_rect(c[1:])[:3]], M.SHEET)


# --- drinks by the crate ------------------------------------------------------------------------------------------------------------------

def crate(P, x, y, z, w=0.40, d=0.30, h=0.26, yaw=0.0, full=True, color="%p_red"):
    """A plastic crate with 24 bottle tops."""
    with P.placed(at(x, y, z, rot(0, 0, yaw))):
        P.box((0, 0, h / 2), (w, d, h - 0.004), "@plastic_red" if color == "%p_red" else "@plastic_yellow", 0.008, drop=("+z", "-z"))
        for z0 in (0.035, h * 0.62):
            P.box((0, 0, z0), (w + 0.012, d + 0.012, 0.016), "@plastic_red" if color == "%p_red" else "@plastic_yellow", 0.0)
        sheet(P, "beercase", w * 0.52, h * 0.34, at(0, -d / 2 - 0.0075, h * 0.40), part=(0.04, 0.1, 0.96, 0.9))
        q = "%p_amber" if full else "%p_black"
        P.quad([(-w / 2 + 0.01, -d / 2 + 0.01, h - 0.05), (w / 2 - 0.01, -d / 2 + 0.01, h - 0.05), (w / 2 - 0.01, d / 2 - 0.01, h - 0.05), (-w / 2 + 0.01, d / 2 - 0.01, h - 0.05)], "%p_black")
        if full and P.lod < 2:
            for i in range(6):
                for j in range(4):
                    P.cyl(((i - 2.5) * w / 6.6, (j - 1.5) * d / 4.8, h - 0.06), ((i - 2.5) * w / 6.6, (j - 1.5) * d / 4.8, h + 0.004), 0.013, "%p_gold" if (i * 7 + j * 3) % 9 else "%p_black", seg=6, caps=(False, True))


def case(P, x, y, z, yaw=0.0, w=0.40, d=0.27, h=0.13):
    """A carton of 24 cans."""
    with P.placed(at(x, y, z, rot(0, 0, yaw))):
        P.box((0, 0, h / 2), (w, d, h - 0.002), "%p_blue", 0.003, drop=("-z",)); u = uv_rect("beercase")
        for m_, ww in ((at(0, -d / 2 - 0.0005, h / 2), w), (at(0, d / 2 + 0.0005, h / 2, rot(0, 0, 180)), w), (at(w / 2 + 0.0005, 0, h / 2, rot(0, 0, 90)), d), (at(-w / 2 - 0.0005, 0, h / 2, rot(0, 0, -90)), d)):
            sheet(P, "beercase", ww * 0.985, h * 0.96, m_)
        P._emit([(-w / 2 * .985, -d / 2 * .98, h), (w / 2 * .985, -d / 2 * .98, h), (w / 2 * .985, d / 2 * .98, h), (-w / 2 * .985, d / 2 * .98, h)], [[0, 1, 2, 3]], [u], M.SHEET)


def stack(P, w, d, high, kind, seed, gaps=0.10, pallet=True):
    """Crates or cartons side by side on a pallet; some of the top ones are gone."""
    rng = random.Random(seed); z0 = 0.0
    if pallet:
        z0 = 0.12
        for i in range(max(3, int(w / 0.16))):
            n = max(3, int(w / 0.16)); P.box((-w / 2 + (i + 0.5) * w / n, 0, 0.11), (w / n - 0.03, d, 0.02), "@wood_light", 0.0)
        for y in (-d / 2 + 0.05, 0, d / 2 - 0.05):
            P.box((0, y, 0.05), (w, 0.09, 0.10), "@wood_light", 0.0)
    cw, cd, ch = (0.41, 0.31, 0.265) if kind == "crate" else (0.41, 0.28, 0.135)
    nx, ny, nz = max(1, int((w + 0.02) / cw)), max(1, int((d + 0.02) / cd)), int((high - z0) / ch)
    for i in range(nx):
        for j in range(ny):
            top = nz - (rng.random() < 0.35) - (rng.random() < 0.18)
            for k in range(max(1, top)):
                shell_ = i in (0, nx - 1) or j in (0, ny - 1) or k == top - 1
                if not shell_:
                    continue
                x, y = (i - (nx - 1) / 2) * cw + rng.uniform(-.006, .006), (j - (ny - 1) / 2) * cd + rng.uniform(-.006, .006)
                if kind == "crate":
                    crate(P, x, y, z0 + k * ch, yaw=rng.uniform(-1.5, 1.5) + (180 if j == ny - 1 and ny > 1 else 0), full=rng.random() > 0.25 and k == top - 1, color="%p_red" if (i + j) % 3 else "%p_yellow")
                else:
                    case(P, x, y, z0 + k * ch, rng.uniform(-1.5, 1.5))


add("Beer_Wall", "bia", note="Tường thùng bia 3,0 x 0,42 x 1,35 m")(lambda P: stack(P, 2.95, 0.40, 1.35, "case", 3, pallet=False))
add("Beer_R2", "bia", note="Két bia 1,7 x 0,66 x 1,15 m")(lambda P: stack(P, 1.68, 0.64, 1.10, "crate", 5, pallet=False))
add("Beer_Lobby", "bia", note="Chồng két 0,42 x 0,32 x 0,8 m")(lambda P: stack(P, 0.42, 0.32, 0.80, "crate", 6, pallet=False))
add("Beer_Pallet_S", "bia", note="Pallet két 1,28 x 2,4 x 1,5 m")(lambda P: stack(P, 1.26, 2.38, 1.46, "crate", 7))
add("Beer_Pallet_N", "bia", note="Pallet thùng 1,2 x 2,8 x 1,5 m")(lambda P: stack(P, 1.24, 2.80, 1.50, "case", 8))
add("Beer_Island", "bia", note="Pallet thấp 1,5 x 1,1 x 1,1 m")(lambda P: stack(P, 1.46, 0.96, 1.08, "crate", 9))
add("Beer_Back", "bia", note="Két ở sảnh sau 1,0 x 0,8 x 1,2 m")(lambda P: stack(P, 0.84, 0.64, 1.10, "crate", 10, pallet=False))


@add("Beer_Spill", "bia", note="Két đổ, chai lăn 1,4 x 1,2 m")
def _(P):
    with P.placed(at(-0.2, 0.1, 0.15, rot(90, 0, 24))):
        crate(P, 0, 0, -0.13)
    rng = random.Random(34)
    for i in range(7):
        bottle(P, 0.05 + rng.uniform(-0.1, 0.6), rng.uniform(-0.55, 0.1), 0, rng.uniform(0, 360), True)
    shards(P, 0.3, -0.3, 0.4, 24, 8, "%p_amber")


@add("Shelves", "bia", note="Kệ kho 6,6 x 0,7 x 2,1 m, mặt -Y: thùng bia, nước, khăn, giấy")
def _(P):
    a, d = 3.3, 0.33; rng = random.Random(51)
    for i in range(5):
        x = -a + 0.03 + (2 * a - 0.06) * i / 4
        for y in (-d, d):
            P.box((x, y, 1.05), (0.045, 0.045, 2.1), "@paint_blue", 0.0)
    for z in (0.12, 0.72, 1.32, 1.90):
        P.box((0, 0, z), (2 * a, 0.68, 0.035), "@metal_galvanised", 0.0); P.box((0, -d - 0.005, z - 0.02), (2 * a, 0.02, 0.07), "@plastic_orange", 0.0)
    for z in (0.14, 0.74, 1.34):
        x = -a + 0.28
        while x < a - 0.25:
            near = min(abs(x - (-a + 0.03 + (2 * a - 0.06) * i / 4)) for i in range(5)) < 0.24; k = rng.random()
            if near:
                x += 0.08; continue
            if k < 0.42:
                for j in range(1 + int(rng.random() * 3)):
                    case(P, x, -0.05, z + j * 0.135, rng.uniform(-3, 3))
                x += 0.44
            elif k < 0.60:
                crate(P, x, -0.05, z, yaw=rng.uniform(-3, 3)); x += 0.46
            elif k < 0.74:
                P.box((x, 0, z + 0.17), (0.38, 0.36, 0.34), "@cardboard", 0.004, rot(0, 0, rng.uniform(-6, 6))); x += 0.44
            elif k < 0.86:
                for j in range(3):
                    tissue(P, x, -0.1, z + j * 0.092, rng.uniform(-4, 4))
                x += 0.34
            else:
                x += 0.36
    for x, w in ((-2.4, 0.9), (-0.6, 0.7), (1.6, 1.1)):
        P.box((x, 0, 1.918 + 0.10), (w, 0.5, 0.20), "@cardboard", 0.004, rot(0, 0, rng.uniform(-5, 5)))


# --- staff and services ------------------------------------------------------------------------------------------------------------------------

def lockers(P, w, h=1.85, d=0.48, seed=1):
    n = round(w / 0.30); rng = random.Random(seed); P.box((0, 0, h / 2), (w, d, h), "@paint_teal", 0.0, drop=("-y", "-z")); P.box((0, 0.03, 0.04), (w - 0.02, d - 0.05, 0.08), "%p_black", 0.0)
    P.quad([(-w / 2, d / 2 - 0.02, 0.08), (w / 2, d / 2 - 0.02, 0.08), (w / 2, d / 2 - 0.02, h), (-w / 2, d / 2 - 0.02, h)], "%p_black")
    for i in range(n):
        x = -w / 2 + (i + 0.5) * w / n
        P.box((-w / 2 + i * w / n, 0, h / 2 + 0.04), (0.012, d, h - 0.08), "@paint_teal", 0.0)
        for j in range(2):
            z0, z1 = 0.09 + j * (h - 0.11) / 2, 0.08 + (j + 1) * (h - 0.11) / 2; swing = rng.choice((0, 0, 0, 0, 24, 95, 70))
            with P.placed(at(x - w / n / 2 + 0.006, -d / 2, (z0 + z1) / 2, rot(0, 0, -swing))):
                ww = w / n - 0.012; P.box((ww / 2, 0.0, 0), (ww, 0.018, z1 - z0 - 0.01), "@paint_teal", 0.003)
                for k in range(4):
                    P.box((ww / 2, -0.010, (z1 - z0) * 0.34 - k * 0.022), (ww * 0.55, 0.004, 0.007), "%p_black", 0)
                P.box((ww - 0.035, -0.014, 0.0), (0.016, 0.012, 0.06), "KrChrome", 0.002)
            if swing > 40 and j:
                P.grid(lambda u, v, x=x, z=z1: V(x + (u - 0.5) * 0.2, -0.02 + 0.03 * math.sin(u * 8), z - 0.10 - v * 0.5), 5, 2, rng.choice(("#towel", "#shirt_stripe", "#blouse")), both=True)
    P.box((0, 0, h - 0.005), (w + 0.01, d + 0.01, 0.02), "@paint_teal", 0.002)


add("Lockers_36", note="Tủ đồ nhân viên 3,6 x 0,48 x 1,85 m")(lambda P: lockers(P, 3.58, seed=3))
add("Lockers_18", note="Tủ đồ nhân viên 1,8 x 0,48 x 1,85 m")(lambda P: lockers(P, 1.78, seed=8))


@add("Dressing_Table", note="Bàn trang điểm 1,8 x 0,48 x 0,8 m, gương có viền bóng đèn")
def _(P):
    P.box((0, 0, 0.77), (1.8, 0.48, 0.035), "KrLacquerWhite", 0.006)
    for x in (-0.86, 0.86):
        P.box((x, 0.0, 0.38), (0.04, 0.44, 0.75), "KrLacquerWhite", 0.004)
    P.box((0.5, 0, 0.66), (0.66, 0.42, 0.18), "KrLacquerWhite", 0.004); P.box((0.5, -0.215, 0.66), (0.16, 0.012, 0.014), "KrGold", 0.003)
    P.box((0, 0.21, 1.30), (1.24, 0.04, 0.92), "KrLacquerWhite", 0.006); P.quad([(-0.52, 0.188, 0.94), (0.52, 0.188, 0.94), (0.52, 0.188, 1.66), (-0.52, 0.188, 1.66)], "GlassDark")
    for i in range(6):
        for x in (-0.57, 0.57):
            P.ball((x, 0.175, 0.94 + i * 0.145), 0.024, "KrNeonWarm" if (i + (x > 0)) % 4 else "%p_white", 9, keep=True)
    for i in range(5):
        P.ball((-0.42 + i * 0.21, 0.175, 1.71), 0.024, "KrNeonWarm" if i != 3 else "%p_white", 9, keep=True)
    rng = random.Random(2)
    for i in range(12):                                            # powder, lipstick, sprays, a wig brush
        x, y, h = rng.uniform(-0.8, 0.2), rng.uniform(-0.14, 0.12), rng.uniform(0.03, 0.16); P.cyl((x, y, 0.79), (x, y, 0.79 + h), rng.uniform(0.010, 0.024), rng.choice(("%p_pink", "%p_red", "%p_gold", "%p_black", "%p_white", "%p_purple")), seg=9)
    limp(P, "stocknote", 0.12, 0.12, m=at(-0.36, 0.183, 1.50, rot(0, 6, 0)), nu=2, nv=2, sag=0.003, curl=0.02)


@add("Stalls", note="Ba buồng vệ sinh 3,4 x 1,4 x 2,1 m, mặt -Y; một cửa mở, một cửa gãy")
def _(P):
    a, d = 1.7, 0.7; w = 3.4 / 3
    for i in range(4):
        x = -a + 0.015 + i * (3.4 - 0.03) / 3; P.box((x, 0.0, 1.12), (0.03, 1.4, 1.96), "KrLacquerWood", 0.003); P.cyl((x, -d + 0.05, 0), (x, -d + 0.05, 0.14), 0.018, "KrChrome", seg=8)
    P.box((0, -d + 0.015, 2.07), (3.4, 0.05, 0.05), "KrChrome", 0.004)
    for i in range(3):
        x0 = -a + 0.03 + i * (3.4 - 0.03) / 3; P.box((x0 + 0.10, -d + 0.015, 1.12), (0.20, 0.028, 1.96), "KrLacquerWood", 0.003); P.box((x0 + w - 0.13, -d + 0.015, 1.12), (0.16, 0.028, 1.96), "KrLacquerWood", 0.003)
        swing = (8, 74, 0)[i]; ww = w - 0.41
        if i == 2:
            m_ = at(x0 + 0.62, -d + 0.02, 0.96, rot(-9, -7, 0))
        else:
            m_ = at(x0 + 0.20, -d + 0.015, 1.12, rot(0, 0, swing)) @ at(ww / 2, 0, 0)
        with P.placed(m_):
            P.box((0, 0, 0), (ww - 0.01, 0.026, 1.90), "KrLacquerWood", 0.003); P.box((ww / 2 - 0.07, -0.02, -0.05), (0.03, 0.02, 0.09), "KrChrome", 0.003)
        cx = x0 + w / 2 - 0.02                                       # the bowl
        P.lathe([(0.10, 0), (0.105, 0.05), (0.13, 0.22), (0.185, 0.37), (0.19, 0.40), (0.15, 0.40), (0.10, 0.28), (0, 0.24)], "@ceramic_white", (cx, 0.20, 0), 16, caps=(False, False), sq=0.1); P.box((cx, 0.50, 0.56), (0.38, 0.17, 0.36), "@ceramic_white", 0.03); P.box((cx, 0.50, 0.75), (0.40, 0.19, 0.03), "@ceramic_white", 0.01)
        if i != 1:
            P.lathe([(0.19, 0.405), (0.192, 0.42), (0.0, 0.425)], "%p_white", (cx, 0.20, 0), 16, caps=(False, False))
        P.cyl((x0 + 0.06, 0.1, 0.72), (x0 + 0.17, 0.1, 0.72), 0.05, "%p_white", seg=12)


@add("Basins", note="Bàn rửa tay 2,0 x 0,6 x 0,86 m với gương dài; gốc giữa, tường ở +Y")
def _(P):
    P.box((0, 0, 0.83), (2.0, 0.58, 0.05), "KrFloorBlack", 0.008); P.box((0, -0.27, 0.74), (2.0, 0.03, 0.16), "KrFloorBlack", 0.0); P.box((0, 0.02, 0.40), (1.9, 0.44, 0.60), "KrLacquerWood", 0.004)
    for x in (-0.55, 0.55):
        P.lathe([(0.12, 0.0), (0.20, 0.06), (0.22, 0.12), (0.225, 0.125), (0.205, 0.115), (0.13, 0.03), (0, 0.022)], "@ceramic_white", (x, -0.03, 0.855), 20, caps=(True, False)); P.cyl((x, 0.22, 0.855), (x, 0.22, 1.02), 0.014, "KrChrome", seg=8); P.tube([V(x, 0.22, 1.02), V(x, 0.16, 1.05), V(x, 0.06, 1.03)], 0.011, "KrChrome", seg=6, caps=True)
    P.box((0, 0.285, 1.48), (1.9, 0.02, 0.92), "KrChrome", 0.004); P.quad([(-0.93, 0.274, 1.04), (0.93, 0.274, 1.04), (0.93, 0.274, 1.92), (-0.93, 0.274, 1.92)], "GlassDark"); P.box((0, 0.26, 2.02), (1.5, 0.05, 0.05), "%p_white", 0.006); P.quad([(-0.73, 0.234, 1.998), (0.73, 0.234, 1.998), (0.73, 0.234, 2.04), (-0.73, 0.234, 2.04)], "KrNeonWhite", [(0, 0), (1, 0), (1, 1), (0, 1)])
    P.cyl((0.02, 0.05, 0.855), (0.02, 0.05, 1.0), 0.028, "%p_pink", seg=10); P.box((0.95, 0.24, 1.25), (0.02, 0.06, 0.02), "KrChrome")


@add("Power_Board", note="Tủ điện tổng 1,0 x 0,34 x 1,9 m, cánh mở, dây lòi; mặt -Y")
def _(P):
    P.box((0, 0.02, 0.98), (0.98, 0.28, 1.84), "@paint_grey", 0.0, drop=("-y",)); P.quad([(-0.47, 0.10, 0.08), (0.47, 0.10, 0.08), (0.47, 0.10, 1.88), (-0.47, 0.10, 1.88)], "@metal_galvanised"); P.box((0, 0.02, 0.03), (0.98, 0.28, 0.06), "%p_black", 0.0)
    for s, o in ((-1, 105), (1, 74)):
        with P.placed(at(s * 0.485, -0.12, 0.98, rot(0, 0, -o if s < 0 else o))):
            P.box((-s * 0.24, 0, 0), (0.48, 0.02, 1.80), "@paint_grey", 0.004); P.box((-s * 0.43, -0.014, 0), (0.02, 0.014, 0.12), "KrChrome", 0.003)
    for r, z in enumerate((1.62, 1.36, 1.10)):
        P.box((0, 0.08, z), (0.86, 0.03, 0.035), "@metal_aluminium", 0)
        for i in range(12):
            x = -0.40 + i * 0.073; P.box((x, 0.045, z), (0.064, 0.07, 0.12), "%p_white" if (i + r) % 5 else "%p_black", 0.004); P.box((x, 0.004, z + (0.016 if (i * 3 + r) % 4 else -0.016)), (0.022, 0.018, 0.026), "%p_black" if i % 3 else "%p_red", 0.0)
    P.box((0, 0.05, 0.68), (0.30, 0.10, 0.34), "%p_black", 0.01); P.box((0, -0.02, 0.72), (0.05, 0.05, 0.16), "%p_red", 0.008); rng = random.Random(9)
    for i in range(16):
        x0, x1 = rng.uniform(-0.40, 0.40), rng.uniform(-0.42, 0.42); cable(P, [(x0, 0.06, 1.04), (x1, 0.0 - 0.12 * rng.random(), 0.55 + rng.uniform(-.1, .2)), (rng.uniform(-0.3, 0.3), 0.06, 0.12)], 0.006, rng.choice(("%p_red", "%p_yellow", "%p_blue", "%p_black", "%p_green")), 0.03, 6, 4)
    for x, c in ((-0.34, "KrNeonRed"), (-0.26, "%p_yellow"), (-0.18, "KrNeonWhite")):
        P.lathe([(0.016, 0), (0.016, 0.01), (0, 0.016)], c, (x, 0.085, 1.80), 10, rot(90, 0, 0), keep=True)


@add("Rack", note="Kệ đồ lau dọn 2,2 x 0,58 x 2,0 m, mặt -Y")
def _(P):
    rack(P, 2.2, 4)


def rack(P, w, seed, d=0.56, h=2.0):
    a = w / 2; rng = random.Random(seed)
    for x in (-a + 0.02, a - 0.02):
        for y in (-d / 2 + 0.02, d / 2 - 0.02):
            P.box((x, y, h / 2), (0.035, 0.035, h), "@metal_galvanised", 0.0)
    for z in (0.18, 0.68, 1.18, 1.68):
        P.box((0, 0, z), (w, d, 0.03), "@metal_galvanised", 0.0); x = -a + 0.18
        while x < a - 0.12:
            k = rng.random(); y = rng.uniform(-0.12, 0.06)
            if k < 0.22:
                P.box((x + 0.08, y, z + 0.14), (0.30, 0.34, 0.25), "@cardboard", 0.004, rot(0, 0, rng.uniform(-8, 8))); x += 0.38
            elif k < 0.45:
                P.lathe([(0.10, 0), (0.13, 0.20), (0.138, 0.205), (0.125, 0.19), (0, 0.02)], rng.choice(("@plastic_red", "@plastic_blue", "@plastic_green")), (x, y, z + 0.016), 14, caps=(True, False)); x += 0.32
            elif k < 0.72:
                for j in range(3):
                    P.lathe([(0.035, 0), (0.038, 0.02), (0.038, 0.17), (0.014, 0.21), (0.014, 0.24)], rng.choice(("%p_blue", "%p_yellow", "%p_pink", "%p_white", "%p_green")), (x + j * 0.085, y, z + 0.016), 9)
                x += 0.32
            elif k < 0.88:
                P.box((x + 0.04, y, z + 0.07), (0.30, 0.22, 0.12), "@cloth_white", 0.03, rot(0, 0, rng.uniform(-9, 9))); P.box((x + 0.04, y, z + 0.18), (0.28, 0.20, 0.10), rng.choice(("@cloth_blue", "@cloth_red", "@cloth_white")), 0.03, rot(0, 0, rng.uniform(-9, 9))); x += 0.36
            else:
                x += 0.24


add("Rack_K", note="Kệ bếp 1,3 x 0,56 x 2,0 m")(lambda P: rack(P, 1.3, 12))


@add("Towel_Shelf", note="Kệ khăn và giỏ trái cây 3,4 x 0,48 x 1,9 m, mặt -Y")
def _(P):
    a, d = 1.7, 0.23; rng = random.Random(61); P.box((0, d - 0.01, 0.95), (3.4, 0.02, 1.9), "KrLacquerWood", 0.0)
    for x in (-a + 0.015, -0.56, 0.56, a - 0.015):
        P.box((x, 0, 0.95), (0.03, 0.46, 1.9), "KrLacquerWood", 0.003)
    for z in (0.06, 0.48, 0.90, 1.32, 1.88):
        P.box((0, 0, z), (3.4, 0.46, 0.028), "KrLacquerWood", 0.003)
    for z in (0.075, 0.495, 0.915, 1.335):
        for i in range(11):
            x = -a + 0.18 + i * 0.305; k = rng.random()
            if min(abs(x - q) for q in (-0.56, 0.56)) < 0.13:
                continue
            if z < 0.9:
                for j in range(int(1 + k * 4)):
                    P.box((x, -0.03, z + 0.028 + j * 0.055), (0.25, 0.32, 0.052), "@cloth_white" if (i + j) % 4 else "@cloth_blue", 0.018, rot(0, 0, rng.uniform(-4, 4)))
            elif k < 0.30:
                fruit(P, x, -0.04, z, seed=i)
            elif k < 0.60:
                microphone(P, at(x - 0.02, -0.06, z + 0.03, rot(0, 0, rng.uniform(60, 120)))); remote(P, x + 0.08, -0.05, z, rng.uniform(-10, 10))
            elif k < 0.85:
                for j in range(4):
                    book(P, x, -0.03, z + j * 0.028, rng.uniform(-5, 5))


# --- kitchen ------------------------------------------------------------------------------------------------------------------------------------

@add("Kitchen_Counter", note="Bệ bếp 6,4 x 0,62 x 0,9 m, mặt -Y: chậu rửa, bếp ga đôi, thớt, nồi")
def _(P):
    a, d = 3.2, 0.31; rng = random.Random(71)
    P.box((0, 0.0, 0.875), (6.4, 0.62, 0.05), "KrFloorCream", 0.006); P.box((0, 0.03, 0.42), (6.36, 0.54, 0.84), "KrTile", 0.0, drop=("-y",))
    for i in range(9):
        x = -a + 0.02 + (6.36) * i / 8; P.box((x, 0.0, 0.42), (0.06, 0.58, 0.84), "KrTile", 0.0)
    P.quad([(-a, 0.26, 0.0), (a, 0.26, 0.0), (a, 0.26, 0.85), (-a, 0.26, 0.85)], "KrCement")
    for i in (0, 2, 3, 6, 7):
        x = -a + 0.05 + 6.36 * (i + 0.5) / 8; P.box((x, -0.285, 0.44), (0.70, 0.02, 0.76), "KrLacquerWood" if i != 3 else "@metal_stainless", 0.004); P.box((x + 0.28, -0.303, 0.55), (0.014, 0.018, 0.12), "KrChrome", 0.003)
    P.lathe([(0.18, 0), (0.19, 0.03), (0.19, 0.50), (0.12, 0.56), (0.12, 0.60)], "@paint_grey", (-a + 0.05 + 6.36 * 4.5 / 8, 0.02, 0.0), 16)
    P.box((-2.0, -0.02, 0.902), (0.95, 0.48, 0.012), "@metal_stainless", 0.003)
    for x in (-2.22, -1.78):
        P.box((x, -0.02, 0.90), (0.36, 0.36, 0.024), "@metal_iron", 0.0); P.quad([(x - 0.17, -0.19, 0.913), (x + 0.17, -0.19, 0.913), (x + 0.17, 0.15, 0.913), (x - 0.17, 0.15, 0.913)], "%p_black")
    P.tube([V(-2.0, 0.20, 0.90), V(-2.0, 0.20, 1.16), V(-2.0, 0.10, 1.22), V(-2.0, 0.0, 1.16)], 0.012, "KrChrome", seg=7, caps=True)
    P.box((0.60, -0.02, 0.945), (0.74, 0.42, 0.09), "%p_black", 0.012)
    for x in (0.42, 0.78):
        P.torus((x, -0.02, 1.005), 0.085, 0.008, "@metal_iron", "Z", 16, 5); P.lathe([(0.04, 0.99), (0.045, 1.0), (0, 1.0)], "@metal_brass", (x, -0.02, 0), 10, caps=(False, False)); P.cyl((x, -0.235, 0.945), (x, -0.255, 0.945), 0.020, "KrChrome", seg=10)
    P.lathe([(0.135, 1.012), (0.14, 1.02), (0.14, 1.17), (0.145, 1.175), (0.132, 1.17), (0.13, 1.03), (0, 1.03)], "@metal_aluminium", (0.42, -0.02, 0), 20, caps=(True, False)); P.lathe([(0.05, 1.013), (0.15, 1.075), (0.155, 1.08), (0.145, 1.075), (0, 1.02)], "@metal_iron", (0.80, -0.02, 0), 18, caps=(True, False)); P.cyl((0.93, -0.06, 1.075), (1.17, -0.14, 1.10), 0.012, "@wood_dark", seg=7)
    P.box((-0.70, -0.04, 0.918), (0.46, 0.30, 0.035), "@wood_light", 0.008, rot(0, 0, 4)); P.box((-0.62, -0.08, 0.945), (0.22, 0.045, 0.004), "@metal_stainless", 0, rot(0, 0, 30)); P.box((-0.49, 0.0, 0.947), (0.12, 0.026, 0.022), "@wood_dark", 0.004, rot(0, 0, 30))
    for i in range(6):
        P.ball((-0.86 + rng.uniform(0, 0.26), -0.05 + rng.uniform(-0.06, 0.1), 0.955), 0.032, rng.choice(("@tomato", "@orange_fruit", "@mango")), 9, 0.9)
    for i in range(7):
        x = 1.6 + i * 0.13; P.lathe([(0.10, 0), (0.115, 0.012), (0.05, 0.004)], "@ceramic_white", (2.35, 0.02, 0.90 + i * 0.012), 16, caps=(False, False)); P.cyl((x, 0.18, 0.90), (x, 0.18, 0.90 + 0.10 + 0.08 * ((i * 5) % 3)), 0.033, ("%p_red", "%p_amber", "%p_yellow", "%p_white", "%p_green", "%p_amber", "%p_red")[i], seg=9)
    P.lathe([(0.15, 0), (0.17, 0.03), (0.18, 0.24), (0.10, 0.29), (0.03, 0.30)], "%p_white", (2.85, 0.0, 0.90), 18); P.box((2.85, -0.175, 0.99), (0.10, 0.03, 0.05), "%p_red", 0.006)


@add("Hood", "đồ tường", note="Chụp hút mùi 1,2 x 0,55 x 0,75 m; gốc giữa mép trên, trên tường")
def _(P):
    o, i = [(-0.6, -0.55), (0.6, -0.55), (0.6, 0.0), (-0.6, 0.0)], [(-0.2, -0.30), (0.2, -0.30), (0.2, 0.0), (-0.2, 0.0)]
    for k in range(3):
        n = (k + 1) % 4; P.quad([(*o[k], -0.70), (*o[n], -0.70), (*i[n], -0.42), (*i[k], -0.42)], "@metal_stainless"); P.quad([(*o[k], -0.76), (*o[n], -0.76), (*o[n], -0.70), (*o[k], -0.70)], "@metal_stainless")
    P.quad([(*o[3], -0.70), (*o[0], -0.70), (*i[0], -0.42), (*i[3], -0.42)], "@metal_stainless"); P.quad([(*o[3], -0.76), (*o[0], -0.76), (*o[0], -0.70), (*o[3], -0.70)], "@metal_stainless"); P.quad([(-0.6, 0, -0.74), (0.6, 0, -0.74), (0.6, -0.55, -0.74), (-0.6, -0.55, -0.74)], "%p_black"); P.box((0, -0.15, -0.21), (0.40, 0.30, 0.42), "@metal_stainless", 0.0)


@add("Prep_Table", note="Bàn sơ chế i-nốc 1,0 x 2,2 x 0,88 m, dài theo trục Y")
def _(P):
    P.box((0, 0, 0.865), (1.0, 2.2, 0.03), "@metal_stainless", 0.004); P.box((0, 0, 0.25), (0.92, 2.1, 0.02), "@metal_stainless", 0.0)
    for x in (-0.46, 0.46):
        for y in (-1.05, 1.05):
            P.cyl((x, y, 0), (x, y, 0.85), 0.022, "@metal_stainless", seg=8)
    fruit(P, -0.15, 0.70, 0.88, seed=8); fruit(P, 0.22, 0.42, 0.88, seed=9, basket=False); rng = random.Random(72)
    P.box((0.0, -0.10, 0.90), (0.50, 0.34, 0.035), "@wood_light", 0.008, rot(0, 0, 82))
    for i in range(10):
        P.box((rng.uniform(-.12, .12), -0.10 + rng.uniform(-.2, .2), 0.93), (0.055, 0.035, 0.022), rng.choice(("@pumpkin", "@tomato", "@radish")), 0.006, rot(rng.uniform(-30, 30), 0, rng.uniform(0, 180)))
    for i in range(5):
        P.lathe([(0.12, 0), (0.135, 0.012), (0.05, 0.004)], "@ceramic_white", (-0.22, -0.62, 0.88 + i * 0.013), 18, caps=(False, False))
    P.lathe([(0.12, 0), (0.17, 0.09), (0.175, 0.095), (0.16, 0.085), (0, 0.02)], "@metal_stainless", (0.22, -0.72, 0.88), 20, caps=(True, False)); P.box((-0.1, 0.4, 0.42), (0.5, 0.36, 0.32), "@styrofoam", 0.012, rot(0, 0, 8)); P.lathe([(0.17, 0), (0.19, 0.24), (0.198, 0.245), (0.18, 0.22), (0, 0.02)], "@plastic_red", (0.1, -0.5, 0.262), 18, caps=(True, False))


# --- the owner's room ----------------------------------------------------------------------------------------------------------------------------

@add("Owner_Desk", note="Bàn chủ quán 1,5 x 0,62 x 0,76 m, mặt -Y; hai màn hình camera")
def _(P):
    P.box((0, 0, 0.74), (1.5, 0.62, 0.035), "KrLacquerWood", 0.006)
    for x in (-0.55, 0.55):
        P.box((x, 0.02, 0.36), (0.38, 0.54, 0.72), "KrLacquerWood", 0.005)
        for z in (0.16, 0.38, 0.60):
            P.box((x, -0.256, z), (0.33, 0.012, 0.19), "KrLacquerWood", 0.005); P.box((x, -0.268, z + 0.04), (0.09, 0.014, 0.012), "KrGold", 0.003)
    for x, yaw, rect in ((-0.30, 9, "g_cctv"), (0.28, -11, "g_cctv")):
        with P.placed(at(x, 0.12, 0.757, rot(0, 0, yaw))):
            P.box((0, 0, 0.01), (0.20, 0.14, 0.02), "%p_black", 0.004); P.cyl((0, 0.02, 0.01), (0, 0.02, 0.10), 0.018, "%p_black", seg=8); P.box((0, 0, 0.26), (0.50, 0.035, 0.34), "%p_black", 0.008); sheet(P, rect, 0.47, 0.31, at(0, -0.0186, 0.26))
    P.box((0.0, -0.14, 0.768), (0.40, 0.13, 0.018), "%p_black", 0.004); flat(P, "storechart", -0.52, -0.14, 0.760, 0.26, 0.18, 10); flat(P, "ledger", 0.52, -0.12, 0.761, 0.28, 0.20, -14); P.lathe([(0.032, 0), (0.038, 0.09)], "%p_white", (0.22, -0.24, 0.757), 12); P.box((0.62, 0.10, 0.80), (0.10, 0.16, 0.08), "%p_red", 0.01)


@add("Safe", note="Két sắt 0,6 x 0,6 x 0,9 m, cửa mở, tiền rơi; mặt -Y")
def _(P):
    for c, s in (((0, 0, 0.02), (0.58, 0.56, 0.04)), ((0, 0, 0.86), (0.58, 0.56, 0.08)), ((-0.26, 0, 0.45), (0.06, 0.56, 0.86)), ((0.26, 0, 0.45), (0.06, 0.56, 0.86)), ((0, 0.25, 0.45), (0.56, 0.06, 0.86)), ((0, 0.02, 0.50), (0.48, 0.46, 0.02))):
        P.box(c, s, "@paint_green", 0.006)
    with P.placed(at(-0.29, -0.28, 0.45, rot(0, 0, -112))):
        P.box((0.28, -0.03, 0), (0.56, 0.07, 0.84), "@paint_green", 0.01); P.cyl((0.42, -0.065, 0.12), (0.42, -0.10, 0.12), 0.045, "KrChrome", seg=16); P.box((0.40, -0.09, -0.06), (0.14, 0.022, 0.024), "KrChrome", 0.005); P.box((0.28, 0.02, 0), (0.44, 0.02, 0.7), "@metal_iron", 0.004)
    rng = random.Random(19)
    for i in range(22 if P.lod == 0 else 6):
        flat(P, "p_green" if i % 3 else "p_pink", rng.uniform(-0.5, 0.35), rng.uniform(-0.85, -0.32), 0.004 + i * 0.0008, 0.15, 0.065, rng.uniform(0, 180), lift=rng.uniform(0, 0.02))
    P.box((0.05, 0.05, 0.545), (0.30, 0.20, 0.06), "%p_red", 0.006, rot(0, 0, 12)); P.box((-0.05, 0.0, 0.07), (0.32, 0.24, 0.06), "@cardboard", 0.004, rot(0, 0, -6))


# --- the room for families -----------------------------------------------------------------------------------------------------------------------------

@add("Ball_Pit", "trẻ em", note="Nhà bóng 2,2 x 1,6 x 0,5 m")
def _(P):
    a, b, h, t = 1.1, 0.8, 0.46, 0.14; colours = ("KrLeatherPink", "KrLeatherBlue", "KrLeatherYellow", "KrLeatherTeal")
    for i, (c, s) in enumerate((((0, -b + t / 2, h / 2), (2 * a, t, h)), ((0, b - t / 2, h / 2), (2 * a, t, h)), ((-a + t / 2, 0, h / 2), (t, 2 * b - 2 * t, h)), ((a - t / 2, 0, h / 2), (t, 2 * b - 2 * t, h)))):
        P.box(c, s, colours[i], 0.035)
    ys = [uv_rect(n) for n in ("p_red", "p_blue", "p_yellow", "p_green", "p_pink", "p_orange")]
    P.quad([(-a + t, -b + t, 0.24), (a - t, -b + t, 0.24), (a - t, b - t, 0.24), (-a + t, b - t, 0.24)], "%p_blue")
    rng = random.Random(23); n = 170 if P.lod == 0 else 60 if P.lod == 1 else 24
    for i in range(n):
        x, y = rng.uniform(-a + t + 0.04, a - t - 0.04), rng.uniform(-b + t + 0.04, b - t - 0.04); z = 0.27 + 0.07 * rng.random() + 0.05 * math.sin(x * 3) * math.cos(y * 4)
        P.ball((x, y, z), 0.044 if P.lod < 2 else 0.09, ("%p_red", "%p_blue", "%p_yellow", "%p_green", "%p_pink", "%p_orange")[i % 6], 7, keep=True)


@add("Balls_Floor", "trẻ em", note="Bóng nhựa lăn ra sàn 2,4 x 1,6 m")
def _(P):
    rng = random.Random(24)
    for i in range(26):
        P.ball((rng.gauss(0, 0.6), rng.gauss(0, 0.4), 0.044), 0.044, ("%p_red", "%p_blue", "%p_yellow", "%p_green", "%p_pink", "%p_orange")[i % 6], 9, keep=True)


@add("Mats", "trẻ em", note="Thảm xốp ghép 2,4 x 1,8 m, một miếng bong")
def _(P):
    colours = ("KrLeatherPink", "KrLeatherYellow", "KrLeatherTeal", "KrLeatherBlue")
    for i in range(4):
        for j in range(3):
            if (i, j) == (3, 0):
                continue
            P.box((-0.9 + i * 0.6, -0.6 + j * 0.6, 0.006), (0.594, 0.594, 0.012), "KrPaintPink" if (i + j) % 4 == 0 else "KrPaintYellow" if (i + j) % 4 == 1 else "KrPaintMint" if (i + j) % 4 == 2 else "KrPaintTeal", 0.0, drop=("-z",))
    P.box((1.08, -0.82, 0.03), (0.594, 0.594, 0.012), "KrPaintPink", 0.0, rot(4, -3, 24))


@add("Teddy", "trẻ em", note="Gấu bông 0,45 m ngồi dựa; gốc dưới sàn")
def _(P):
    f = "@cardboard"; P.ball((0, 0, 0.14), (0.13, 0.11, 0.14), f, 14); P.ball((0, -0.01, 0.335), (0.105, 0.10, 0.10), f, 14); P.ball((0, -0.095, 0.315), (0.045, 0.035, 0.035), "@paper", 10); P.ball((0, -0.128, 0.325), 0.012, "%p_black", 6)
    for s in (-1, 1):
        P.ball((s * 0.082, 0.0, 0.415), 0.035, f, 9); P.ball((s * 0.036, -0.090, 0.355), 0.010, "%p_black", 6); P.ball((s * 0.13, -0.06, 0.19), (0.04, 0.05, 0.09), f, 9, tilt=rot(40, s * 20, 0)); P.ball((s * 0.09, -0.16, 0.055), (0.05, 0.10, 0.05), f, 9, tilt=rot(0, 0, s * 18)); P.ball((s * 0.115, -0.25, 0.06), (0.042, 0.015, 0.045), "@paper", 9)
    P.lathe([(0.085, 0.245), (0.09, 0.265)], "%p_red", seg=14, caps=(False, False))


# --- under repair, shut, burnt -----------------------------------------------------------------------------------------------------------------------------

@add("Board_Stack", "sửa chữa", note="Chồng tấm thạch cao và túi bột 1,9 x 1,1 x 0,75 m")
def _(P):
    rng = random.Random(6)
    for i in range(4):
        P.box((-0.72 + i * 0.48, 0, 0.04), (0.09, 1.05, 0.08), "@wood_light", 0.0)
    for i in range(22):
        P.box((rng.uniform(-.012, .012) + (0.05 if i > 19 else 0), rng.uniform(-.01, .01), 0.088 + i * 0.0135), (1.86, 1.06, 0.0125), "@paper", 0.0, rot(0, 0, rng.uniform(-.4, .4) + (6 if i == 21 else 0)))
    for x, y, z, yaw in ((-0.55, 0.15, 0.39, 8), (-0.52, 0.10, 0.52, -6), (-0.05, 0.2, 0.39, 84)):
        pad(P, 0.62, 0.40, 0.13, "@paper", at(x, y, z, rot(0, 0, yaw)), 6, 5, 6, 2.0, 0.02, 0.006)
    P.box((0.55, -0.2, 0.42), (0.34, 0.20, 0.06), "@metal_stainless", 0.004); P.lathe([(0.12, 0), (0.15, 0.24), (0.155, 0.245), (0.14, 0.22), (0, 0.18)], "%p_white", (0.62, 0.25, 0.385), 16, caps=(True, False))


@add("Workbench", "sửa chữa", note="Bàn thợ 2,2 x 0,8 x 0,86 m: nệm dở, keo, khoan, búa")
def _(P):
    P.box((0, 0, 0.84), (2.2, 0.8, 0.036), "@plywood", 0.0)
    for x in (-0.85, 0.85):
        for s in (-1, 1):
            P.box((x, s * 0.26, 0.41), (0.05, 0.06, 0.86), "@wood_light", 0.0, rot(s * 11, 0, 0))
        P.box((x, 0, 0.30), (0.04, 0.60, 0.05), "@wood_light", 0.0)
    pad(P, 0.60, 0.62, 0.05, "KrTuftCream", at(-0.55, 0.02, 0.858, rot(0, 0, 6))); P.box((0.18, 0.12, 0.89), (0.55, 0.45, 0.06), "KrFoam", 0.0, rot(0, 0, -12)); P.grid(lambda u, v: V(0.75 + (u - 0.5) * 0.5, -0.1 + (v - 0.5) * 0.6, 0.875 + 0.02 * math.sin(u * 9 + v * 5)), 7, 5, "KrLeatherCream", both=True)
    P.lathe([(0.05, 0), (0.05, 0.14), (0.054, 0.145)], "%p_yellow", (0.40, -0.25, 0.858), 14); P.box((-0.05, -0.28, 0.90), (0.20, 0.055, 0.07), "%p_blue", 0.014, rot(0, 0, 16)); P.box((-0.12, -0.30, 0.86 + 0.02), (0.05, 0.05, 0.05), "%p_black", 0.006); P.cyl((0.05, -0.255, 0.905), (0.15, -0.225, 0.905), 0.008, "@metal_iron", seg=6)
    P.cyl((-0.95, -0.28, 0.875), (-0.68, -0.22, 0.875), 0.012, "@wood_light", seg=6); P.box((-0.97, -0.285, 0.885), (0.035, 0.10, 0.03), "@metal_iron", 0.004, rot(0, 0, 12))
    limp(P, "repair", 0.50, 0.35, m=at(0.2, -0.402, 0.66, rot(0, -3, 0)), nu=4, nv=3, sag=0.01, curl=0.03, seed=5)


@add("Bucket", "sửa chữa", note="Xô sơn và cọ, 0,3 m")
def _(P):
    P.lathe([(0.12, 0), (0.145, 0.27), (0.152, 0.275), (0.138, 0.255), (0, 0.22)], "%p_white", seg=18, caps=(True, False)); P.lathe([(0.136, 0.222), (0, 0.224)], "KrPaintPink", seg=14, caps=(False, False)); P.cyl((0.03, 0, 0.20), (0.16, 0.02, 0.42), 0.010, "@wood_light", seg=6)
    P.tube([V(-0.145, 0, 0.26), V(-0.10, -0.12, 0.17), V(0.0, -0.165, 0.13), V(0.10, -0.12, 0.17), V(0.145, 0, 0.26)], 0.003, "KrChrome", seg=4)


@add("Sleeping_Mats", "cố thủ", note="Chiếu, chăn, ba lô 1,9 x 1,8 m")
def _(P):
    for x, yaw in ((-0.45, 3), (0.48, -5)):
        with P.placed(at(x, 0, 0.004, rot(0, 0, yaw))):
            P.grid(lambda u, v: V((u - 0.5) * 0.85, (v - 0.5) * 1.8, 0.004 + 0.006 * math.sin(v * 17 + u * 3)), 5, 9, "#mat", both=True, thickness=0.004)
    P.grid(lambda u, v: V(-0.45 + (u - 0.5) * 0.9 + 0.1 * math.sin(v * 5), -0.35 + (v - 0.5) * 0.9, 0.03 + 0.05 * abs(math.sin(u * 8 + v * 3)) + 0.03 * math.sin(v * 11)), 12, 10, "#plaid", both=True)
    pad(P, 0.45, 0.30, 0.12, "#pillow", at(0.5, 0.65, 0.01, rot(0, 0, 8)), 6, 5, 5, 2.0, 0.03); pad(P, 0.45, 0.30, 0.12, "#pillow", at(-0.46, 0.7, 0.01, rot(0, 0, -14)), 6, 5, 5, 2.0, 0.03)
    pad(P, 0.34, 0.44, 0.22, "#backpack", at(0.70, -0.62, 0.0, rot(0, 0, 40)), 7, 7, 5, 2.0, 0.04)
    for x, y in ((0.12, -0.78), (0.2, 0.2)):
        noodles(P, x, y)


@add("Candles", "cố thủ", note="Cụm nến trên sàn 0,5 m")
def _(P):
    for i, (x, y, h) in enumerate(((0, 0, 0.09), (0.09, 0.03, 0.05), (-0.07, 0.06, 0.12), (0.03, -0.09, 0.035), (-0.13, -0.05, 0.06), (0.17, -0.06, 0.08))):
        candle(P, x, y, 0, h, i != 3)


@add("Planks_Door", "cố thủ", note="Ván đóng ngang cửa 1,6 m đã bị phá: còn hai tấm gãy; gốc giữa cửa, trên sàn")
def _(P):
    for z, r, x, l in ((1.95, 6, -0.42, 0.95), (1.15, -9, -0.66, 0.42), (0.55, 4, 0.70, 0.36), (1.60, -14, 0.72, 0.34)):
        P.box((x, -0.02, z), (l, 0.028, 0.15), "@wood_light" if z > 1 else "@plywood", 0.003, rot(0, r, 0)); P.cyl((x - math.copysign(l * 0.4, -x), -0.036, z), (x - math.copysign(l * 0.4, -x), -0.030, z), 0.006, "@metal_iron", seg=5)
    P.box((0.15, -0.55, 0.03), (1.1, 0.15, 0.028), "@wood_light", 0.003, rot(3, -2, 37)); P.box((-0.35, -0.75, 0.03), (0.8, 0.14, 0.028), "@plywood", 0.003, rot(-2, 3, -21))


@add("Fallen_Ceiling", "cháy", note="Trần sập cháy đen 1,2 x 0,9 x 0,5 m")
def _(P):
    rng = random.Random(44)
    P.grid(lambda u, v: V((u - 0.5) * 1.2, (v - 0.5) * 0.9, 0.22 * math.sin(u * math.pi) ** 0.7 * math.sin(v * math.pi) ** 0.7 * (0.8 + 0.4 * math.sin(u * 13 + v * 7))), 9, 7, "KrChar")
    for i in range(14):
        P.box((rng.uniform(-0.45, 0.45), rng.uniform(-0.3, 0.3), 0.10 + 0.25 * rng.random()), (rng.uniform(0.25, 0.7), rng.uniform(0.05, 0.4), 0.018), "KrBurnt" if i % 3 else "KrChar", 0.0, rot(rng.uniform(-35, 35), rng.uniform(-35, 35), rng.uniform(0, 180)))
    for i in range(5):
        a = rng.uniform(0, 3.14); c, s = math.cos(a) * 0.55, math.sin(a) * 0.42; P.tube([V(-c, -s, 0.08), V(0, 0, 0.30 + 0.1 * rng.random()), V(c, s, 0.10)], 0.010, "@metal_rust", seg=5)


@add("Welder", "cháy", note="Bình gió đá và máy hàn trên xe đẩy, 0,7 x 0,5 x 1,3 m")
def _(P):
    for x, c, h in ((-0.15, "%p_blue", 1.18), (0.15, "%p_red", 1.02)):
        P.lathe([(0.10, 0.10), (0.108, 0.13), (0.108, h - 0.22), (0.06, h - 0.08), (0.03, h - 0.05), (0.03, h)], c, (x, 0.05, 0), 16); P.cyl((x, 0.05, h), (x, -0.03, h + 0.03), 0.012, "@metal_brass", seg=7); P.lathe([(0.035, 0), (0.035, 0.02), (0, 0.022)], "%p_white", (x, -0.03, h + 0.05), 12, rot(90, 0, 0))
    P.box((0, 0.05, 0.08), (0.56, 0.36, 0.03), "@metal_rust", 0.0); P.box((0, 0.24, 0.65), (0.50, 0.025, 0.04), "@metal_rust", 0.0)
    for s in (-1, 1):
        P.cyl((s * 0.27, 0.24, 0.06), (s * 0.27, 0.24, 1.28), 0.013, "@metal_rust", seg=6); P.cyl((s * 0.29, 0.20, 0.10), (s * 0.34, 0.20, 0.10), 0.10, "@rubber", seg=16)
    P.tube([V(-0.27, 0.24, 1.28), V(0, 0.30, 1.30), V(0.27, 0.24, 1.28)], 0.013, "@metal_rust", seg=6)
    for x, c, k in ((-0.15, "%p_blue", 0), (0.15, "%p_red", 1)):
        P.tube([V(x, -0.05, 1.10), V(x - 0.1, -0.25, 0.8), V(x + 0.2, -0.32, 0.35), V(x + 0.35, -0.38, 0.03), V(x + 0.05, -0.55, 0.015), V(x - 0.3, -0.50, 0.015 + k * 0.02), V(x - 0.35, -0.75, 0.015)], 0.008, c, seg=5)
    P.cyl((-0.35, -0.75, 0.02), (-0.60, -0.82, 0.03), 0.010, "@metal_brass", seg=6)


# --- corridors ------------------------------------------------------------------------------------------------------------------------------------------------------

@add("Trolley", note="Xe đẩy phục vụ đổ nghiêng, 0,9 x 0,5 x 0,6 m, đồ văng ra")
def _(P):
    with P.placed(at(0, 0, 0.26, rot(0, 78, 0))):
        for z in (-0.12, 0.42):
            P.box((0, 0, z), (0.50, 0.80, 0.02), "@metal_stainless", 0.004)
            for s in (-1, 1):
                P.box((s * 0.25, 0, z + 0.03), (0.012, 0.80, 0.05), "@metal_stainless", 0)
        for sx in (-1, 1):
            for sy in (-1, 1):
                P.cyl((sx * 0.235, sy * 0.38, -0.30), (sx * 0.235, sy * 0.38, 0.62), 0.012, "KrChrome", seg=7); P.cyl((sx * 0.235 - 0.012, sy * 0.38, -0.34), (sx * 0.235 + 0.012, sy * 0.38, -0.34), 0.04, "@rubber", seg=12)
    rng = random.Random(28)
    for i in range(5):
        bottle(P, 0.55 + rng.uniform(0, 0.6), rng.uniform(-0.6, 0.6), 0, rng.uniform(0, 360), True)
    for i in range(5):
        P.ball((0.7 + rng.uniform(-0.2, 0.6), rng.uniform(-0.6, 0.6), 0.037), 0.037, rng.choice(("@tomato", "@orange_fruit")), 9, 0.92)
    shards(P, 0.8, 0.0, 0.5, 40, 12, "%p_steel", 0.04); P.lathe([(0.12, 0), (0.135, 0.012), (0.05, 0.004)], "@ceramic_white", (0.62, 0.42, 0.004), 18, caps=(False, False))


@add("Water", "sàn", note="Mặt nước ngập 6,4 x 7,1 m, trong suốt; gốc giữa phòng")
def _(P):
    P.quad([(-3.34, -3.59, 0.022), (3.34, -3.59, 0.022), (3.34, 3.59, 0.022), (-3.34, 3.59, 0.022)], "GlassClear")


@add("Embers", "cháy", note="Than hồng rải rác 1,6 x 1,2 m")
def _(P):
    rng = random.Random(91)
    for i in range(46 if P.lod < 2 else 14):
        x, y, s = rng.gauss(0, 0.42), rng.gauss(0, 0.32), rng.uniform(0.010, 0.028); P.box((x, y, s * 0.4 + max(0, 0.30 - math.hypot(x, y) * 0.7) * rng.random()), (s, s * 0.7, s * 0.6), "KrEmber" if i % 3 else "KrChar", 0.0, rot(rng.uniform(0, 90), rng.uniform(0, 90), 0), keep=True)


for _i in range(1, 9):
    @add("Blade_%d" % _i, "biển", note="Biển số phòng %d nhô ra khỏi tường, hai mặt; gốc trên tường, giữa biển" % _i)
    def _(P, i=_i):
        g = ("KrNeonPink", "KrNeonBlue", "KrNeonCyan", "KrNeonWarm", "KrNeonYellow", "KrNeonWhite", "KrNeonRed", "%p_black")[i - 1]
        P.box((0, -0.035, 0), (0.05, 0.07, 0.14), "KrChrome", 0.004); P.box((0, -0.255, 0), (0.036, 0.37, 0.45), "KrLacquerBlack", 0.004)
        for s in (-1, 1):
            m = at(s * 0.0195, -0.255, 0, rot(0, 0, 90 * s)); sheet(P, "room_%d" % i, 0.305, 0.383, m)
            with P.placed(m):
                P.tube([V(-0.168, -0.004, -0.208), V(0.168, -0.004, -0.208), V(0.168, -0.004, 0.208), V(-0.168, -0.004, 0.208)], 0.006, g, seg=5, closed=True, keep=True)
