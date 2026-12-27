"""Every piece of the environment kit: one builder function per piece, called once per LOD.

Rules shared with 04-game-design.md section 10 and LevelBuilder.cs: walls are 4 m high and 0.3 m thick (face at y = -0.15);
relief below 2.4 m stays within 0.05 m of the grey-box collider; blocking props fill the collider of the box they replace.
"""
import math
import random

from mathutils import Matrix, Vector

import env_lib as L
from env_lib import External, V, at, load, rot

PIECES = {}
SK, PH = "sketchfab/", "polyhaven/"
F = -0.15            # wall face
WALL, UPPER = 4.0, 3.2
PLASTER = ["PlasterOchre", "PlasterTeal", "PlasterCream", "PlasterCement", "PlasterMossy"]
SHUTTER = ["ShutterGrey", "ShutterBlue", "ShutterGreen"]
METAL = ["MetalGreen", "MetalBlue", "MetalGrey"]


def piece(name, group, cover=False, src=(), pivot="giữa đáy", swaps=None, lods=3, lightmap=False, note="", replaces=""):
    def wrap(fn):
        PIECES[name] = dict(fn=fn, group=group, cover=cover, src=list(src), pivot=pivot, swaps=swaps or {}, lods=lods, lightmap=lightmap, note=note, replaces=replaces)
        return fn
    return wrap


# =============================================================================== walls, 4 m high
WALL_PIVOT = "giữa đáy, trên trục tường; mặt trước cách trục 0,15 m"


def dado(P, x0, x1, holes=(), h=0.55, mat="PlasterMossy"):
    """Cement skirting that hides the foot of the wall."""
    cuts = sorted((max(x0, a), min(x1, b)) for a, b in holes)
    x = x0
    for a, b in cuts + [(x1, x1)]:
        if a - x > 0.02:
            P.box(((x + a) / 2, F - 0.0, h / 2), (a - x, 0.05, h), mat, drop=("+y", "-z"), keep=True)
        x = max(x, b)


def cap(P, x0, x1, z=WALL, mat="PlasterMossy"):
    P.box(((x0 + x1) / 2, F / 2, z - 0.04), (x1 - x0, 0.15, 0.08), mat, drop=("+y", "-z"), keep=True)
    P.box(((x0 + x1) / 2, F - 0.04, z - 0.09), (x1 - x0, 0.09, 0.18), mat, 0.012, keep=True)


def pilaster(P, x, w=0.24, mat="PlasterCement", z1=WALL - 0.18, z0=0.0):
    P.box((x, F - 0.02, (z0 + z1) / 2), (w, 0.05, z1 - z0), mat, 0.01, drop=("+y",), keep=True)


def paper(P, i, x, z, w=0.26, tilt=0.0, y=F - 0.006):
    if P.lod == 2:
        return
    h = w * 4 / 3
    m = at(x, y, z, rot(0, tilt, 0))
    P.sign(f"paper_{i}", [m @ V(*p) for p in ((-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2))])


def pipe(P, x, z0, z1, r=0.028, mat="@plastic_white"):
    y = F - 0.016
    P.cyl((x, y, z0), (x, y, z1), r, mat, seg=8, caps=(False, True), keep=True)
    n = max(1, int((z1 - z0) / 1.4))
    for i in range(n + 1):
        z = z0 + 0.2 + i * (z1 - z0 - 0.4) / max(1, n)
        P.box((x, F - 0.024, z), (r * 2.8, 0.048, 0.03), "@metal_iron")
        P.cyl((x, y, z + 0.1), (x, y, z + 0.2), r * 1.18, mat, seg=8)


def wall_plain(w):
    def build(P):
        P.rects(-w / 2, w / 2, 0, WALL, F, "PlasterOchre")
        dado(P, -w / 2, w / 2)
        cap(P, -w / 2, w / 2)
    return build


for _w in (1, 2, 4):
    piece(f"Wall_Plain_{_w}m", "tường", True, pivot=WALL_PIVOT, swaps={"PlasterOchre": PLASTER}, lods=1, lightmap=True, replaces="Wall",
          note="Một mặt. Đặt hai mảnh quay lưng vào nhau cho tường nhìn được cả hai phía")(wall_plain(_w))


@piece("Wall_Detail_4m", "tường", True, pivot=WALL_PIVOT, swaps={"PlasterOchre": PLASTER}, lightmap=True, replaces="Wall")
def _(P):
    P.rects(-2, 2, 0, WALL, F, "PlasterOchre")
    dado(P, -2, 2); cap(P, -2, 2); pilaster(P, -1.88); pilaster(P, 1.88)
    pipe(P, 1.45, 0.05, 3.9)
    P.tube([(1.45, F - 0.016, 3.2), (1.0, F - 0.016, 3.28), (0.2, F - 0.016, 3.3)], 0.024, "@plastic_white", seg=8)
    # Meter board with conduit.
    P.box((-0.9, F - 0.02, 2.75), (0.7, 0.04, 0.5), "@plywood", 0.006)
    for i in range(2):
        x = -1.08 + i * 0.34
        P.box((x, F - 0.09, 2.78), (0.2, 0.12, 0.3), "@plastic_white", 0.015)
        P.box((x, F - 0.153, 2.84), (0.13, 0.012, 0.09), "@glass")
        P.tube([(x, F - 0.08, 2.63), (x + 0.02, F - 0.07, 2.5), (x + 0.1, F - 0.06, 2.45), (-0.55, F - 0.04, 2.5), (-0.5, F - 0.03, 3.1), (-0.52, F - 0.03, 3.85)], 0.012, "@cable", seg=5)
    paper(P, 0, 0.35, 1.62, 0.28, 3); paper(P, 4, 0.72, 1.5, 0.24, -5); paper(P, 1, -0.2, 1.4, 0.24, 2)
    P.sign_front("house_no", -1.62, -1.34, 2.0, 2.19, F - 0.012)


@piece("Wall_Brick_4m", "tường", True, pivot=WALL_PIVOT, lightmap=True, replaces="Wall", note="Tường gạch chưa tô, có giằng bê tông")
def _(P):
    P.rects(-2, 2, 0, WALL, F, "BrickExposed")
    for z in (2.45, 3.86):
        P.box((0, F - 0.01, z), (4, 0.05, 0.28), "ConcreteRaw", 0.01, drop=("+y",), keep=True)
    for x in (-1.89, 1.89):
        P.box((x, F - 0.015, 2), (0.22, 0.05, 4), "ConcreteRaw", 0.01, drop=("+y",), keep=True)
    P.quad([(-2, F, 4), (2, F, 4), (2, 0, 4), (-2, 0, 4)], "ConcreteRaw")
    dado(P, -1.78, 1.78, h=0.3)


@piece("Wall_Tile_4m", "tường", True, pivot=WALL_PIVOT, swaps={"PlasterCream": PLASTER}, lightmap=True, replaces="Wall", note="Chân tường ốp gạch men, dùng cho sân chợ và nhà xuyên")
def _(P):
    P.rects(-2, 2, 1.6, WALL, F, "PlasterCream")
    P.box((0, F, 0.8), (4, 0.05, 1.6), "TileWhite", drop=("+y", "-z"), keep=True)
    P.box((0, F - 0.02, 1.615), (4, 0.05, 0.05), "@ceramic_blue", 0.008, keep=True)
    cap(P, -2, 2)


@piece("Wall_Breeze_2m", "tường", True, pivot=WALL_PIVOT, swaps={"PlasterOchre": PLASTER}, lightmap=True, replaces="Wall", note="Ô gạch bông gió ở trên cao; không nhìn xuyên được")
def _(P):
    hole = (-0.6, 0.6, 2.3, 3.5)
    P.rects(-1, 1, 0, WALL, F, "PlasterOchre", [hole], 0.12)
    P.quad([(-0.6, F + 0.12, 2.3), (0.6, F + 0.12, 2.3), (0.6, F + 0.12, 3.5), (-0.6, F + 0.12, 3.5)], "GlassDark")
    for i in range(4):
        for j in range(4):
            x, z = -0.45 + i * 0.3, 2.45 + j * 0.3
            for s in (-1, 1):
                P.box((x + s * 0.14, F + 0.045, z), (0.03, 0.09, 0.3), "ConcreteRaw", keep=P.lod < 2)
                P.box((x, F + 0.045, z + s * 0.14), (0.3, 0.09, 0.03), "ConcreteRaw", keep=P.lod < 2)
            if P.lod == 0:
                P.torus((x, F + 0.05, z), 0.095, 0.02, "@concrete", "Y", 12, 4)
            for a in (45, -45):
                P.box((x, F + 0.06, z), (0.36, 0.05, 0.025), "@concrete", r=rot(0, a, 0))
    dado(P, -1, 1); cap(P, -1, 1)


def shutter_front(P, x0, x1, z1, mat):
    """Closed rolling shutter in an opening: curtain 4 cm behind the face, rails, bottom bar, housing."""
    w, c = x1 - x0, (x0 + x1) / 2
    P.quad([(x0, F + 0.04, 0.09), (x1, F + 0.04, 0.09), (x1, F + 0.04, z1), (x0, F + 0.04, z1)], mat)
    P.box((c, F + 0.035, 0.05), (w - 0.1, 0.05, 0.1), "@metal_galvanised", 0.008, keep=True)
    for x in (x0 + 0.035, x1 - 0.035):
        P.box((x, F + 0.01, z1 / 2), (0.07, 0.09, z1), "@metal_galvanised", 0.008, keep=True)
    P.box((c, F - 0.12, z1 + 0.17), (w + 0.1, 0.3, 0.36), "MetalGrey", 0.02, keep=True)
    for x in (c - 0.35, c + 0.35):
        P.tube([(x - 0.06, F + 0.03, 0.2), (x - 0.06, F - 0.01, 0.2), (x + 0.06, F - 0.01, 0.2), (x + 0.06, F + 0.03, 0.2)], 0.009, "@metal_iron", seg=5)
    P.box((c, F + 0.02, 0.62), (0.16, 0.03, 0.09), "@metal_iron", 0.006)
    P.cyl((c, F + 0.01, 0.62), (c, F - 0.02, 0.62), 0.022, "@metal_brass", seg=8)


@piece("Facade_Shutter_4m", "mặt tiền", True, pivot=WALL_PIVOT, swaps={"PlasterOchre": PLASTER, "ShutterGrey": SHUTTER}, lightmap=True, replaces="Wall",
       note="Hộp cuốn cao trên 2,7 m nhô 0,27 m; phía dưới lệch dưới 0,05 m")
def _(P):
    hole = (-1.6, 1.6, 0, 2.7)
    P.rects(-2, 2, 0, WALL, F, "PlasterOchre", [hole], 0.05, "PlasterCement")
    shutter_front(P, -1.6, 1.6, 2.7, "ShutterGrey")
    dado(P, -2, 2, [(-1.6, 1.6)]); cap(P, -2, 2); pilaster(P, -1.88); pilaster(P, 1.88)
    P.box((0, F - 0.02, 0.02), (3.2, 0.06, 0.04), "ConcreteRaw", keep=True)


@piece("Facade_Shutter_2m", "mặt tiền", True, pivot=WALL_PIVOT, swaps={"PlasterTeal": PLASTER, "ShutterBlue": SHUTTER}, lightmap=True, replaces="Wall")
def _(P):
    hole = (-0.8, 0.8, 0, 2.5)
    P.rects(-1, 1, 0, WALL, F, "PlasterTeal", [hole], 0.05, "PlasterCement")
    shutter_front(P, -0.8, 0.8, 2.5, "ShutterBlue")
    dado(P, -1, 1, [(-0.8, 0.8)]); cap(P, -1, 1)
    P.box((0.55, F - 0.02, 3.3), (0.5, 0.03, 0.4), "@paint_grey")
    for i in range(5):
        P.box((0.55, F - 0.045, 3.16 + i * 0.07), (0.44, 0.02, 0.045), "@metal_galvanised", r=rot(35, 0, 0))


@piece("Facade_Accordion_4m", "mặt tiền", True, src=["TPA-124"], pivot=WALL_PIVOT, swaps={"PlasterCream": PLASTER}, lightmap=True, replaces="Wall",
       note="Cửa kéo sắt xếp, trong tối. Nhìn không xuyên được")
def _(P):
    z1 = 2.7
    P.rects(-2, 2, 0, WALL, F, "PlasterCream", [(-1.6, 1.6, 0, z1)], 0.12, "PlasterCement")
    P.quad([(-1.6, F + 0.12, 0), (1.6, F + 0.12, 0), (1.6, F + 0.12, z1), (-1.6, F + 0.12, z1)], "GlassDark")
    src = next(v for k, v in load(SK + "modularkit-vietnam/scene.gltf").items() if k.startswith("Plane.005_sliding"))
    a, b = src.bounds()
    g = src.based((3.16 / (b[0] - a[0]), 0.07 / (b[1] - a[1]), (z1 - 0.12) / (b[2] - a[2])))
    P.ext(g, (1065, 500, 200), at(0, F + 0.045, 0.04), cell="@paint_grey")
    for z in (0.03, z1 - 0.04):
        P.box((0, F + 0.04, z), (3.2, 0.09, 0.07), "@metal_black", 0.006, keep=True)
    P.box((0, F - 0.02, 3.12), (3.3, 0.06, 0.62), "@paint_teal", 0.01, keep=True)
    dado(P, -2, 2, [(-1.6, 1.6)]); cap(P, -2, 2); pilaster(P, -1.88); pilaster(P, 1.88)


def grille(P, x0, x1, z0, z1, y, mat="@metal_black", step=0.12):
    """Welded window grille with the diamond row typical of older houses."""
    r = 0.007
    for z in (z0, z1, z0 + (z1 - z0) * 0.32, z0 + (z1 - z0) * 0.68):
        P.box(((x0 + x1) / 2, y, z), (x1 - x0, 0.012, 0.022), mat, keep=P.lod < 2)
    n = max(2, round((x1 - x0) / step))
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        if P.lod < 2 or i in (0, n):
            P.box((x, y, (z0 + z1) / 2), (r * 2, r * 2, z1 - z0), mat, keep=True)
    za, zb = z0 + (z1 - z0) * 0.32, z0 + (z1 - z0) * 0.68
    if P.lod == 0:
        for i in range(n // 2):
            x = x0 + (x1 - x0) * (2 * i + 1) / n; s = min((zb - za) * 0.5, step)
            for p, q in (((0, s), (s, 0)), ((s, 0), (0, -s)), ((0, -s), (-s, 0)), ((-s, 0), (0, s))):
                P.cyl((x + p[0], y - 0.008, (za + zb) / 2 + p[1]), (x + q[0], y - 0.008, (za + zb) / 2 + q[1]), r, mat, seg=4, caps=(False, False), keep=True)


def window(P, c, z0, w, h, frame="@paint_green", glass="GlassDark", depth=0.09, bars=True, mullions=2):
    x0, x1, z1 = c - w / 2, c + w / 2, z0 + h
    y = F + depth
    P.quad([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], glass)
    for x in [x0 + 0.025, x1 - 0.025] + [x0 + w * i / mullions for i in range(1, mullions)]:
        P.box((x, y - 0.025, (z0 + z1) / 2), (0.05, 0.05, h), frame, 0.005, keep=True)
    for z in (z0 + 0.025, z1 - 0.025, z0 + h * 0.72):
        P.box((c, y - 0.022, z), (w, 0.045, 0.05), frame, 0.005, keep=True)
    P.box((c, F - 0.02, z0 - 0.03), (w + 0.12, 0.06, 0.06), "ConcreteRaw", 0.008, keep=True)
    if bars:
        grille(P, x0 + 0.02, x1 - 0.02, z0 + 0.04, z1 - 0.03, F - 0.005)


@piece("Facade_House_4m", "mặt tiền", True, pivot=WALL_PIVOT, swaps={"PlasterTeal": PLASTER}, lightmap=True, replaces="Wall")
def _(P):
    door, win = (-1.45, -0.35, 0, 2.3), (0.25, 1.45, 1.0, 2.3)
    P.rects(-2, 2, 0, WALL, F, "PlasterTeal", [door, win], 0.09, "PlasterCement")
    # Two-leaf steel door, small panes on top.
    y = F + 0.045
    P.quad([(-1.45, y, 0), (-0.35, y, 0), (-0.35, y, 2.3), (-1.45, y, 2.3)], "MetalGreen")
    for x in (-1.42, -0.9, -0.38):
        P.box((x, y - 0.02, 1.15), (0.06 if x != -0.9 else 0.09, 0.05, 2.3), "@paint_green", 0.006, keep=True)
    for x in (-1.16, -0.64):
        for z, h in ((0.45, 0.6), (1.1, 0.5)):
            P.box((x, y - 0.012, z), (0.36, 0.024, h), "@paint_green", 0.01)
        P.box((x, y - 0.005, 1.86), (0.36, 0.02, 0.66), "@glass")
        for k in range(4):
            P.box((x - 0.15 + k * 0.1, y - 0.025, 1.86), (0.014, 0.014, 0.68), "@metal_black")
    P.box((-0.86, y - 0.04, 1.08), (0.03, 0.05, 0.16), "@metal_brass", 0.005)
    P.box((-0.9, F - 0.02, 0.02), (1.2, 0.06, 0.04), "ConcreteRaw", keep=True)
    window(P, 0.85, 1.0, 1.2, 1.3)
    # Concrete sun shade above head height.
    P.box((0, F - 0.3, 2.62), (3.6, 0.6, 0.09), "ConcreteRaw", 0.012, keep=True)
    dado(P, -2, 2, [(-1.45, -0.35)]); cap(P, -2, 2); pilaster(P, -1.9, 0.18); pilaster(P, 1.9, 0.18)
    P.box((-0.08, F, 1.9), (0.16, 0.09, 0.24), "@paint_red", 0.01)
    P.sign_front("house_no", -0.2, 0.04, 2.2, 2.36, F - 0.01)
    paper(P, 2, 1.68, 1.5, 0.2, -4)


@piece("Facade_Louvre_4m", "mặt tiền", True, src=["TPA-124"], pivot=WALL_PIVOT, swaps={"PlasterOchre": PLASTER}, lightmap=True, replaces="Wall", note="Cửa sổ lá sách gỗ xanh kiểu nhà cũ")
def _(P):
    P.rects(-2, 2, 0, WALL, F, "PlasterOchre", [(-0.72, 0.72, 0.75, 3.05)], 0.05, "PlasterCement")
    P.quad([(-0.72, F + 0.05, 0.75), (0.72, F + 0.05, 0.75), (0.72, F + 0.05, 3.05), (-0.72, F + 0.05, 3.05)], "GlassDark")
    src = next(v for k, v in load(SK + "modularkit-vietnam/scene.gltf").items() if k.startswith("WallLower_window"))
    a, b = src.bounds()
    P.ext(src.based((1.42 / (b[0] - a[0]), 0.075 / (b[1] - a[1]), 2.28 / (b[2] - a[2]))), (720, 400, 150), at(0, F - 0.003, 0.76), cell="@paint_green")
    P.box((0, F - 0.02, 0.7), (1.7, 0.06, 0.1), "ConcreteRaw", 0.012, keep=True)
    P.box((0, F - 0.12, 3.18), (1.9, 0.26, 0.08), "ConcreteRaw", 0.012, keep=True)
    for x in (-0.8, 0.8):
        P.box((x, F - 0.02, 1.9), (0.13, 0.05, 2.3), "PlasterCement", 0.01, drop=("+y",), keep=True)
    dado(P, -2, 2); cap(P, -2, 2); pilaster(P, -1.88); pilaster(P, 1.88)


# --- openings ---------------------------------------------------------------------------------

def frame_piece(w, h, top, mat="PlasterCream", trim="@paint_teal"):
    def build(P):
        for s in (1, -1):
            with P.placed(rot(0, 0, 0 if s == 1 else 180)):
                P.quad([(-w / 2, F, h), (w / 2, F, h), (w / 2, F, top), (-w / 2, F, top)], mat)
                for x in (-1, 1):
                    P.box((x * (w / 2 - 0.02), F + 0.02, h / 2), (0.1, 0.09, h), trim, 0.008, keep=True)
                P.box((0, F + 0.02, h - 0.02), (w, 0.09, 0.1), trim, 0.008, keep=True)
        P.quad([(-w / 2, -F, h), (w / 2, -F, h), (w / 2, F, h), (-w / 2, F, h)], "PlasterCement")
        P.quad([(-w / 2, F, top), (w / 2, F, top), (w / 2, -F, top), (-w / 2, -F, top)], "PlasterMossy")
        for x in (-1, 1):
            P.quad([(x * w / 2, -F * x, 0), (x * w / 2, F * x, 0), (x * w / 2, F * x, h), (x * w / 2, -F * x, h)], "PlasterCement")
    return build


for _n, _w, _h, _t, _r in (("Door_1p6m", 1.6, 2.4, 4.0, "Lintel cửa nhà 1,6 m"), ("Door_2p0m", 2.0, 2.4, 4.0, "Lintel cửa nhà D 2 m"),
                           ("DoorInner_1p6m", 1.6, 2.4, 3.0, "Lintel vách trong nhà D"), ("Gate_4m", 4.0, 3.0, 6.1, "Lintel cổng 1"), ("Gate_5m", 5.0, 3.0, 6.1, "Lintel cổng 2")):
    piece("Frame_" + _n, "khung cửa", True, pivot="giữa lối thông, dưới đất, trên trục tường", swaps={"PlasterCream": PLASTER}, lods=2, lightmap=True, replaces=_r,
          note="Hai mặt; phủ kín đà cửa của khối xám")(frame_piece(_w, _h, _t))


@piece("Wall_End", "tường", True, pivot="giữa đáy", swaps={"PlasterCement": PLASTER}, lods=1, lightmap=True, note="Trụ bịt đầu tường, góc và chỗ nối; 0,34 x 0,34 x 4 m")
def _(P):
    P.box((0, 0, 1.96), (0.34, 0.34, 3.92), "PlasterCement", 0.012, drop=("-z",), keep=True)
    P.box((0, 0, 3.96), (0.44, 0.44, 0.1), "PlasterMossy", 0.012, keep=True)
    P.box((0, 0, 0.2), (0.38, 0.38, 0.4), "PlasterMossy", 0.012, drop=("-z",), keep=True)


@piece("Partition_Tin_2p5m", "tường", True, pivot="giữa đáy", swaps={"TinGrey": ["TinGrey", "TinRust"]}, lightmap=True, replaces="Baffle 1, Baffle 2", note="Vách tôn hai mặt 2,5 x 0,3 x 4 m")
def _(P):
    for s in (0, 180):
        with P.placed(rot(0, 0, s)):
            for i, (a, b, d) in enumerate(((-1.25, -0.35, 0), (-0.4, 0.5, 0.012), (0.42, 1.25, 0.004))):
                P.quad([(a, -0.10 - d, 0.05), (b, -0.10 - d, 0.05), (b, -0.10 - d, 3.95 - i * 0.05), (a, -0.10 - d, 3.95 - i * 0.05)], "TinGrey")
            for z in (0.35, 1.9, 3.5):
                P.box((0, -0.125, z), (2.5, 0.04, 0.06), "@metal_iron", keep=True)
    for x in (-1.22, 1.22):
        P.box((x, 0, 2), (0.07, 0.26, 4), "@metal_iron", 0.006, keep=True)
    P.box((0, 0, 3.94), (2.5, 0.24, 0.05), "@metal_iron", keep=True)


@piece("Column_0p8m", "tường", True, pivot="giữa đáy", swaps={"PlasterCream": PLASTER}, lightmap=True, replaces="Column 1..4")
def _(P):
    P.box((0, 0, 2.6), (0.76, 0.76, 2.8), "PlasterCream", 0.02, keep=True)
    P.box((0, 0, 0.6), (0.8, 0.8, 1.2), "TileWhite", 0.01, drop=("-z",), keep=True)
    P.box((0, 0, 1.215), (0.82, 0.82, 0.05), "@ceramic_blue", 0.008, keep=True)
    P.box((0, 0, 3.9), (0.9, 0.9, 0.2), "ConcreteRaw", 0.015, keep=True)
    paper(P, 3, -0.12, 1.75, 0.26, 4, -0.386); paper(P, 5, 0.17, 1.62, 0.24, -6, -0.386)
    P.box((0.386, 0.1, 2.0), (0.03, 0.16, 0.24), "@plastic_white", 0.008)
    P.tube([(0.39, 0.1, 2.1), (0.39, 0.1, 3.8)], 0.012, "@cable", seg=5)


# --- upper floors: only seen, never touched ---------------------------------------------------------
UP = dict(pivot=WALL_PIVOT + "; đặt ở y = 4 m", lightmap=True, note="Chỉ để nhìn, không va chạm. Cao 3,2 m, chồng được nhiều tầng")


def upper_base(P, holes, depth, mat):
    P.rects(-2, 2, 0, UPPER, F, mat, holes, depth, "PlasterCement")
    P.box((0, F - 0.03, 0.12), (4, 0.08, 0.24), "PlasterCement", 0.012, drop=("+y",), keep=True)
    P.quad([(-2, F, UPPER), (2, F, UPPER), (2, 0, UPPER), (-2, 0, UPPER)], "PlasterMossy")


@piece("Upper_Balcony_4m", "tầng trên", swaps={"PlasterOchre": PLASTER}, **UP)
def _(P):
    upper_base(P, [(-1.2, 0.2, 0.15, 2.45), (0.7, 1.6, 1.0, 2.3)], 0.1, "PlasterOchre")
    y = F + 0.06
    P.quad([(-1.2, y, 0.15), (0.2, y, 0.15), (0.2, y, 2.45), (-1.2, y, 2.45)], "GlassDark")
    for x in (-1.17, -0.5, 0.17):
        P.box((x, y - 0.02, 1.3), (0.07, 0.06, 2.3), "@wood_dark", 0.006, keep=True)
    for z in (0.2, 0.95, 1.95, 2.42):
        P.box((-0.5, y - 0.02, z), (1.4, 0.05, 0.07), "@wood_dark", 0.006, keep=True)
    window(P, 1.15, 1.0, 0.9, 1.3, "@wood_dark")
    P.box((0, F - 0.48, 0.06), (3.7, 0.96, 0.14), "ConcreteRaw", 0.012, keep=True)
    for s in ((-1.82, -0.9), (1.82, -0.9)):
        P.box((s[0], F - 0.9, 0.62), (0.1, 0.1, 1.0), "PlasterCement", 0.01, keep=True)
    P.box((0, F - 0.9, 1.1), (3.74, 0.09, 0.06), "@paint_teal", 0.01, keep=True)
    P.box((0, F - 0.9, 0.24), (3.6, 0.03, 0.03), "@paint_teal", keep=True)
    n = 26
    for i in range(1, n):
        x = -1.77 + 3.54 * i / n
        if P.lod == 0 or (P.lod == 1 and i % 2 == 0) or i % 6 == 0:
            P.box((x, F - 0.9, 0.66), (0.016, 0.016, 0.84), "@paint_teal", keep=True)
    for x in (-1.82, 1.82):
        P.box((x, F - 0.45, 1.1), (0.06, 0.86, 0.05), "@paint_teal", keep=True)
        for k in range(1, 6):
            P.box((x, F - 0.9 + 0.86 * k / 6, 0.66), (0.016, 0.016, 0.84), "@paint_teal")
    # Two potted plants and washing on a pole.
    for x in (0.55, 1.45):
        potted(P, (x, F - 0.75, 0.13), 0.13, 0.55)
    P.cyl((-1.75, F - 0.6, 2.2), (1.75, F - 0.6, 2.25), 0.014, "@metal_aluminium", seg=6)
    for x, w, h, c in ((-1.3, 0.5, 0.62, "@cloth_white"), (-0.72, 0.42, 0.8, "@cloth_blue"), (-0.2, 0.5, 0.55, "@cloth_red"), (0.95, 0.55, 0.9, "@cloth_green")):
        cloth(P, x, F - 0.6, 2.22, w, h, c)
    P.box((0, F - 0.5, UPPER - 0.1), (4.0, 1.0, 0.1), "ConcreteRaw", 0.012, keep=True)


def cloth(P, x, y, z, w, h, mat, amp=0.035):
    ph = P.rng.uniform(0, 6)
    P.grid(lambda u, v: (x + (u - 0.5) * w * (1 - 0.06 * (1 - v)), y + amp * (1 - v) * math.sin(u * 9 + ph) + 0.012 * math.sin(v * 5 + ph), z - h * (1 - v) - 0.02 * math.sin(u * math.pi)), 8, 4, mat, both=True, thickness=0.004)


def potted(P, c, r, h, pot="@paint_red", leaf="@leaf_green"):
    P.lathe([(r * 0.7, 0), (r * 0.95, r * 1.3), (r * 1.08, r * 1.35), (r * 1.08, r * 1.6), (r * 0.9, r * 1.6), (r * 0.88, r * 1.45)], pot, c, 10, caps=(True, True))
    n = 11 if P.lod == 0 else 6
    for i in range(11):
        a, ln, out = i * 2.4, h * P.rng.uniform(0.7, 1.1), P.rng.uniform(0.35, 0.8)
        if i >= n or P.lod == 2:
            continue
        d = V(math.cos(a), math.sin(a), 0); s = V(-d.y, d.x, 0)
        P.grid(lambda u, v: Vector(c) + V(0, 0, r * 1.4) + d * (ln * out * v ** 1.3) + V(0, 0, ln * (v - 0.55 * out * v * v)) + s * ((u - 0.5) * 0.14 * math.sin(math.pi * min(1, v + 0.12)) ** 0.8), 1, 4, leaf, both=True)


@piece("Upper_Window_4m", "tầng trên", swaps={"PlasterTeal": PLASTER}, **UP)
def _(P):
    upper_base(P, [(-1.45, -0.35, 0.9, 2.4), (0.35, 1.45, 0.9, 2.4)], 0.1, "PlasterTeal")
    window(P, -0.9, 0.9, 1.1, 1.5, "@wood_dark")
    window(P, 0.9, 0.9, 1.1, 1.5, "@wood_dark", bars=False)
    # Bird-cage grille over the right-hand window.
    y0, y1, x0, x1, z0, z1 = F - 0.42, F, 0.2, 1.6, 0.7, 2.5
    for z in (z0, (z0 + z1) / 2, z1):
        P.box(((x0 + x1) / 2, y0, z), (x1 - x0, 0.02, 0.02), "@metal_black", keep=True)
        for x in (x0, x1):
            P.box((x, (y0 + y1) / 2, z), (0.02, y1 - y0, 0.02), "@metal_black", keep=True)
    for i in range(13):
        if P.lod == 0 or i % (3 * P.lod) == 0:
            P.box((x0 + (x1 - x0) * i / 12, y0, (z0 + z1) / 2), (0.012, 0.012, z1 - z0), "@metal_black", keep=True)
    for i in range(1, 4):
        for x in (x0, x1):
            P.box((x, y0 + 0.105 * i, (z0 + z1) / 2), (0.012, 0.012, z1 - z0), "@metal_black", keep=P.lod == 0)
    P.box((0.9, (y0 + y1) / 2, z0 - 0.02), (1.42, 0.44, 0.02), "@metal_rust", keep=True)
    potted(P, (0.55, F - 0.22, z0), 0.09, 0.4); potted(P, (1.2, F - 0.22, z0), 0.1, 0.35, "@ceramic_blue", "@leaf_light")
    P.grid(lambda u, v: (-0.9 + (u - 0.5) * 1.5, F - 0.55 * (1 - v), 2.5 + 0.22 * v), 1, 1, "TinRust", both=True, thickness=0.01)
    for x in (-1.6, -0.2):
        P.cyl((x, F, 2.35), (x, F - 0.5, 2.5), 0.012, "@metal_iron", seg=4)


@piece("Upper_Parapet_4m", "tầng trên", swaps={"PlasterCement": PLASTER}, pivot=WALL_PIVOT + "; đặt trên tầng cuối", lightmap=True, note="Chỉ để nhìn. Lan can mái cao 0,9 m, có ăng ten và cốt thép chờ")
def _(P):
    P.rects(-2, 2, 0, 0.9, F, "PlasterCement")
    P.box((0, F / 2, 0.93), (4, 0.24, 0.09), "PlasterMossy", 0.012, keep=True)
    for x in (-1.9, 1.9):
        P.box((x, F / 2, 0.6), (0.22, 0.22, 1.2), "ConcreteRaw", 0.012, keep=True)
        for dx, dy in ((-.07, -.07), (.07, -.07), (.07, .07), (-.07, .07)):
            P.cyl((x + dx, F / 2 + dy, 1.2), (x + dx * 1.2, F / 2 + dy * 1.2, 1.62), 0.008, "@metal_rust", seg=4)
    P.cyl((0.7, 0, 0.9), (0.7, 0, 3.3), 0.018, "@metal_galvanised", seg=6)
    P.cyl((0.2, 0, 3.1), (1.4, 0, 3.15), 0.01, "@metal_aluminium", seg=4)
    for i in range(8):
        x = 0.25 + i * 0.15; h = 0.34 - i * 0.02
        P.cyl((x, -h, 3.1 + i * 0.006), (x, h, 3.1 + i * 0.006), 0.006, "@metal_aluminium", seg=4)


@piece("Water_Tank", "tầng trên", pivot="giữa đáy", note="Bồn nước inox trên mái, chỉ để nhìn")
def _(P):
    for x in (-0.45, 0.45):
        for y in (-0.35, 0.35):
            P.box((x, y, 0.35), (0.05, 0.05, 0.7), "@metal_rust", keep=P.lod < 2)
        P.box((x, 0, 0.68), (0.06, 0.95, 0.06), "@metal_rust", keep=True)
    P.box((0, 0, 0.1), (0.95, 0.04, 0.04), "@metal_rust")
    r, ln = 0.48, 0.75
    prof = [(0.001, -ln - 0.14), (r * 0.6, -ln - 0.1), (r * 0.95, -ln), (r, -ln + 0.05)]
    for k in range(-2, 3):
        prof += [(r, k * 0.25 - 0.05), (r + 0.02, k * 0.25), (r, k * 0.25 + 0.05)]
    prof += [(r, ln - 0.05), (r * 0.95, ln), (r * 0.6, ln + 0.1), (0.001, ln + 0.14)]
    P.lathe(prof, "@metal_stainless", (0, 0, 1.2), 20, rot(0, 90, 0), keep=True)
    P.lathe([(0.2, 0), (0.2, 0.08), (0.12, 0.12)], "@metal_stainless", (0, 0, 1.66), 12)
    P.tube([(0.6, 0, 0.78), (0.6, 0.0, 0.5), (0.6, 0.3, 0.4), (0.6, 0.45, 0)], 0.025, "@plastic_white")


# =============================================================================== ground, ceilings, roofs
GROUND = dict(pivot="giữa mặt trên", lods=1, lightmap=True, replaces="Ground")


def slab(mat, w=4, d=4, z=0.0):
    def build(P):
        P.grid(lambda u, v: ((u - 0.5) * w, (v - 0.5) * d, z), 1, 1, mat)
    return build


for _n, _m, _s in (("Asphalt", "AsphaltWet", ["AsphaltWet", "AsphaltDamp"]), ("Concrete", "ConcreteFloor", ["ConcreteFloor"]), ("Pattern", "FloorPattern", ["FloorPattern", "TileWhite"])):
    piece(f"Ground_{_n}_4m", "nền", swaps={_m: _s}, note="4 x 4 m, lặp khít mỗi 4 m" if _n != "Pattern" else "Gạch bông trong nhà; 1,6 m một chu kỳ nên hai tấm cạnh nhau lệch nửa hoa, che bằng nẹp", **GROUND)(slab(_m))


@piece("Ground_Pattern_1p6m", "nền", swaps={"FloorPattern": ["FloorPattern", "TileWhite"]}, note="Lặp khít mỗi 1,6 m; co theo phòng", **GROUND)
def _(P):
    slab("FloorPattern", 1.6, 1.6)(P)


@piece("Sidewalk_4m", "nền", pivot="giữa mép trong, mặt đất; vỉa hè trải về phía trước 1,2 m", lightmap=True, note="Cao 0,03 m để chân nhân vật không lún thấy rõ")
def _(P):
    P.grid(lambda u, v: ((u - 0.5) * 4, -1.05 + v * 1.05, 0.03), 1, 1, "Sidewalk")
    for i in range(4):
        P.box((-1.5 + i, -1.125, 0.0), (0.985, 0.15, 0.07), "ConcreteRaw", 0.015, drop=("-z",), keep=True)


@piece("Gutter_2m", "nền", pivot="giữa mặt trên", lightmap=True, note="Rãnh thoát nước có nắp bê tông; cao 0,01 m trên mặt đường")
def _(P):
    P.grid(lambda u, v: ((u - 0.5) * 2, (v - 0.5) * 0.5, 0.002), 1, 1, "AsphaltDamp")
    for i in range(4):
        x = -0.75 + i * 0.5
        if i == 2:
            P.box((x, 0, -0.03), (0.48, 0.44, 0.02), "@plastic_black", keep=True)
            for k in range(9):
                P.box((x - 0.2 + k * 0.05, 0, 0.0), (0.016, 0.42, 0.03), "@metal_rust", keep=True)
            for s in (-1, 1):
                P.box((x, s * 0.21, 0.002), (0.47, 0.03, 0.03), "@metal_rust", keep=True)
        else:
            P.box((x + P.rng.uniform(-.004, .004), 0, -0.01), (0.485, 0.44, 0.045), "ConcreteRaw", 0.008, r=rot(P.rng.uniform(-.3, .3), 0, P.rng.uniform(-.8, .8)), keep=True)
            for s in (-1, 1):
                P.box((x, s * 0.12, 0.0135), (0.09, 0.025, 0.004), "@plastic_black")


@piece("Manhole", "nền", pivot="giữa mặt trên", lods=2, note="Nắp hố ga gang, đường kính 0,7 m, cao 0,012 m")
def _(P):
    P.lathe([(0.42, 0.0), (0.41, 0.008), (0.355, 0.009), (0.35, 0.002)], "@concrete", seg=24, keep=True, caps=(False, False))
    P.lathe([(0.35, 0.002), (0.345, 0.01), (0.30, 0.01), (0.29, 0.005), (0.001, 0.005)], "@metal_iron", seg=24, keep=True, caps=(False, False))
    for i in range(-4, 5):
        for j in range(-4, 5):
            if i * i + j * j < 17 and P.lod == 0:
                P.box((i * 0.06, j * 0.06, 0.0075), (0.034, 0.034, 0.006), "@metal_iron", r=rot(0, 0, 45), keep=True, drop=("-z",))


@piece("Ceiling_4m", "nền", pivot="giữa, mặt dưới trần ở y = 0", lods=1, lightmap=True, replaces="D/Ceiling", note="Nhìn từ dưới lên; đặt ở y = 3 m")
def _(P):
    P.grid(lambda u, v: ((0.5 - u) * 4, (v - 0.5) * 4, 0), 1, 1, "PlasterMossy")
    P.box((0, 0, -0.02), (4, 0.24, 0.05), "ConcreteRaw", 0.01, drop=("+z",), keep=True)


def tin_sheet(P, fn, nu, nv, mat, wave=0.018, pitch=0.12, width=4.0):
    """Corrugated sheet; real waves at LOD 0 so the silhouette of the edge reads as tin."""
    if P.lod == 0:
        n = int(width / pitch) * 4
        P.grid(lambda u, v: Vector(fn(u, v)) + V(0, 0, wave * math.sin(u * width / pitch * 2 * math.pi)), n, nv, mat, both=True, thickness=0.004)
    else:
        P.grid(fn, nu, nv, mat, both=True, thickness=0.004)


@piece("Roof_Tin_4m", "mái", swaps={"TinRust": ["TinRust", "TinGrey"]}, pivot="giữa cạnh thấp phía trước, mép dưới mái", lightmap=True, note="Mái chợ 4 x 4 m, dốc 12 độ, có xà gồ; đặt cao từ 4 m")
def _(P):
    h = 4 * math.tan(math.radians(12))
    tin_sheet(P, lambda u, v: ((u - 0.5) * 4.1, -0.15 + v * 4.3, 0.1 + v * h * 1.05), 1, 1, "TinRust", width=4.1)
    for i in range(4):
        y = 0.1 + i * 1.25
        P.box((0, y, 0.03 + y / 4 * h), (4, 0.05, 0.09), "@metal_rust", keep=True)
    for x in (-1.95, 1.95):
        P.box((x, 2, -0.06 + h / 2), (0.07, 4.08, 0.1), "@metal_iron", r=rot(12, 0, 0), keep=True)
        P.box((x, 2, -0.35 + 0.0), (0.05, 4, 0.05), "@metal_iron", keep=True)
        for y in (0.3, 1.2, 2.1, 3.0, 3.8):
            P.cyl((x, y, -0.35), (x, min(y + 0.45, 4), -0.1 + min(y + 0.45, 4) / 4 * h), 0.016, "@metal_iron", seg=4)


@piece("Awning_Tin_3m", "mái", swaps={"TinGrey": ["TinGrey", "TinRust"]}, pivot="giữa mép trong, trên mặt tường; đặt cao 2,8 m", lightmap=True)
def _(P):
    tin_sheet(P, lambda u, v: ((u - 0.5) * 3.2, -1.15 * (1 - v), 0.02 + 0.34 * v), 1, 1, "TinGrey", width=3.2)
    for x in (-1.45, 0, 1.45):
        P.box((x, -0.55, 0.13), (0.035, 1.14, 0.035), "@metal_iron", r=rot(16.5, 0, 0), keep=True)
        P.cyl((x, 0, -0.42), (x, -0.95, 0.03), 0.015, "@metal_iron", seg=5)
    P.box((0, -1.1, 0.01), (3.1, 0.035, 0.035), "@metal_iron", keep=True)


@piece("Awning_Tarp_3m", "mái", swaps={"TarpStripe": ["TarpStripe", "TarpBlue", "TarpGreen", "TarpOrange"]}, pivot="giữa mép trong, trên mặt tường; đặt cao 2,9 m", lightmap=True, note="Mái hiên bạt có diềm")
def _(P):
    P.grid(lambda u, v: ((u - 0.5) * 3.2, -1.5 * (1 - v), -0.42 * (1 - v) - 0.05 * math.sin(v * math.pi) * (0.6 + 0.4 * math.cos(u * 4 * math.pi)) + 0.1), 16, 6, "TarpStripe", both=True, thickness=0.004)
    P.grid(lambda u, v: ((u - 0.5) * 3.2, -1.505 + 0.02 * math.sin(u * 40), -0.32 - (1 - v) * (0.2 + 0.035 * math.cos(u * 32 * math.pi))), 64 if P.lod == 0 else 8, 2, "TarpStripe", both=True, thickness=0.003)
    P.cyl((-1.6, -1.5, -0.32), (1.6, -1.5, -0.32), 0.018, "@metal_galvanised", seg=6, keep=True)
    P.cyl((-1.6, -0.03, 0.12), (1.6, -0.03, 0.12), 0.04, "@metal_galvanised", seg=8, keep=True)
    for x in (-1.55, 1.55):
        P.cyl((x, 0, -0.55), (x, -1.5, -0.33), 0.014, "@metal_galvanised", seg=5, keep=True)
        P.cyl((x, 0, 0.1), (x, -1.5, -0.32), 0.012, "@metal_galvanised", seg=5)


@piece("Canopy_Tarp_4m", "mái", swaps={"TarpBlue": ["TarpBlue", "TarpGreen", "TarpOrange", "TarpStripe"]}, pivot="giữa, dưới đất; bạt cao 2,45 đến 2,95 m", lightmap=True, note="Bạt căng trên sạp 4 x 3 m. Bốn cột mảnh không cần va chạm; bạt cao hơn đầu người")
def _(P):
    hh = lambda u, v: 2.95 - 0.42 * abs(v - 0.5) * 2 - 0.16 * math.sin(math.pi * u) * math.sin(math.pi * v) + 0.03 * math.sin(u * 23 + v * 9)
    P.grid(lambda u, v: ((u - 0.5) * (4 + 0.12 * math.sin(v * math.pi) * -1), (v - 0.5) * 3, hh(u, v)), 14, 10, "TarpBlue", both=True, thickness=0.004)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 1.95, sy * 1.45
            P.cyl((x * 0.98, y, 0), (x, y, 2.62), 0.02, "@metal_galvanised", seg=6, keep=True)
            P.tube([(x, y, 2.55), (x * 1.02, y * 1.06, 2.5), (x * 1.0, y * 1.03, 2.3)], 0.006, "@plastic_blue", seg=3)
        P.cyl((sx * 1.95, -1.45, 2.53), (sx * 1.95, 0, 2.93), 0.015, "@metal_galvanised", seg=5)
        P.cyl((sx * 1.95, 1.45, 2.53), (sx * 1.95, 0, 2.93), 0.015, "@metal_galvanised", seg=5)
    P.cyl((-1.95, 0, 2.9), (1.95, 0, 2.9), 0.015, "@metal_galvanised", seg=5)


# =============================================================================== gates

def gate_leaf(w):
    def build(P):
        h, half = 3.0, 0.1
        for s in (0, 180):
            with P.placed(rot(0, 0, s)):
                P.quad([(-w / 2 + .05, -0.045, 0.05), (w / 2 - .05, -0.045, 0.05), (w / 2 - .05, -0.045, h - 0.05), (-w / 2 + .05, -0.045, h - 0.05)], "MetalGreen")
                n = round(w / 0.5)
                for i in range(1, n):
                    P.box((-w / 2 + w * i / n, -0.055, h / 2), (0.05, 0.025, h - 0.1), "@paint_green", 0.006, keep=P.lod < 2)
                for a, b in ((-w / 2 + .05, 0), (w / 2 - .05, 0)):
                    P.cyl((a, -0.07, 0.15 if s else 1.5), (0, -0.07, 1.5 if s else 0.15), 0.018, "@paint_green", seg=4)
        for x in (-w / 2 + 0.05, 0, w / 2 - 0.05):
            P.box((x, 0, h / 2), (0.1, 0.18, h), "MetalGreen", 0.012, keep=True)
        for z in (0.05, 1.5, h - 0.05):
            P.box((0, 0, z), (w, 0.16, 0.1), "MetalGreen", 0.012, keep=True)
        # Gate 1 opens on the market, Gate 2 on the bus station.
        plate, a = ("gate_plate", 0.62) if w == 4 else ("station_plate", 1.12)
        P.sign_front(plate, -a, -0.12, 1.75, 2.25, -0.102)
        P.sign(plate, [(a, 0.102, 1.75), (0.12, 0.102, 1.75), (0.12, 0.102, 2.25), (a, 0.102, 2.25)])
        for s in (-1, 1):
            P.box((s * 0.16, -0.09, 1.2), (0.05, 0.03, 0.3), "@metal_iron", 0.006); P.box((s * 0.16, 0.09, 1.2), (0.05, 0.03, 0.3), "@metal_iron", 0.006)
        for x in (-w / 2 + 0.4, w / 2 - 0.4):
            P.cyl((x, -0.03, 0.05), (x, 0.03, 0.05), 0.06, "@metal_iron", seg=10)
    return build


for _w in (4, 5):
    piece(f"Gate_Leaf_{_w}m", "cổng", True, pivot="giữa đáy", swaps={"MetalGreen": METAL}, replaces=f"Gate {_w - 3}",
          note="Cả tấm trượt lên theo PF_Gate. Tâm của tấm khối xám ở cao 1,5 m, tâm mảnh này ở đáy: con Visual phải lệch y = -1,5 và khử tỉ lệ của cha")(gate_leaf(_w))


@piece("Gate_Switch", "cổng", pivot="giữa lưng, tâm hộp", note="Hộp điện của công tắc cổng. Đèn báo và màu tương tác vẫn là vật thể riêng của LevelBuilder")
def _(P):
    P.box((0, -0.09, 0), (0.36, 0.18, 0.5), "@paint_grey", 0.015, keep=True)
    P.box((0, -0.185, 0), (0.3, 0.012, 0.44), "@paint_grey", 0.005)
    P.sign_front("electric", -0.07, 0.07, 0.04, 0.18, -0.193)
    P.cyl((0, -0.19, -0.1), (0, -0.22, -0.1), 0.045, "@metal_iron", seg=12)
    P.box((0, -0.24, -0.06), (0.035, 0.05, 0.14), "@metal_black", 0.01)
    for x in (-0.1, 0.1):
        P.cyl((x, -0.07, 0.25), (x, -0.07, 0.8), 0.016, "@metal_galvanised", seg=6)
    P.tube([(0.05, -0.08, -0.25), (0.06, -0.08, -0.5), (0.02, -0.05, -0.8), (0.02, -0.03, -1.15)], 0.014, "@cable", seg=5)


# =============================================================================== market props that block

def crate(P, c, size, mat, slats=3, yaw=0.0):
    """Open slatted wooden crate."""
    x, y, z = size
    with P.placed(at(*c, rot(0, 0, yaw))):
        if P.lod == 2:
            P.box((0, 0, z / 2), size, mat, keep=True); return
        t = 0.012
        for i in range(slats):
            h = z / slats * 0.78; zz = z / slats * (i + 0.5)
            for s in (-1, 1):
                P.box((0, s * (y / 2 - t / 2), zz), (x, t, h), mat, keep=True)
                P.box((s * (x / 2 - t / 2), 0, zz), (t, y - 2 * t, h), mat, keep=True)
        for sx in (-1, 1):
            for sy in (-1, 1):
                P.box((sx * (x / 2 - 0.03), sy * (y / 2 - 0.03), z / 2), (0.03, 0.03, z), mat)
        P.box((0, 0, 0.01), (x - 0.02, y - 0.02, 0.015), mat, keep=True)


def foam_box(P, c, size=(0.55, 0.4, 0.34), yaw=0.0, lid=True, mat="@styrofoam"):
    x, y, z = size
    with P.placed(at(*c, rot(0, 0, yaw))):
        b = z - (0.05 if lid else 0)
        P.box((0, 0, b / 2), (x, y, b), mat, 0.012, keep=True, drop=() if lid else ("+z",))
        if lid:
            P.box((0, 0, z - 0.025), (x + 0.012, y + 0.012, 0.05), mat, 0.012, keep=True)
            P.box((0, 0, z / 2), (x + 0.016, 0.05, z + 0.012), "@plastic_yellow", keep=P.lod < 2)
        else:
            for s in (-1, 1):
                P.box((0, s * (y / 2 - 0.015), b - 0.1), (x, 0.03, 0.2), mat); P.box((s * (x / 2 - 0.015), 0, b - 0.1), (0.03, y - 0.06, 0.2), mat)


def basket(P, c, r, h, mat, fill=None, item=0.03, squash=1.0, count=22):
    """Round plastic colander, optionally with produce."""
    P.lathe([(r * 0.62, 0.0), (r * 0.66, 0.012), (r * 0.9, h * 0.75), (r, h), (r * 0.96, h), (r * 0.86, h * 0.75), (r * 0.6, 0.03)], mat, c, 16, caps=(True, True))
    P.torus((c[0], c[1], c[2] + h), r, 0.008, mat, "Z", 16, 4)
    if fill:
        P.heap((c[0], c[1], c[2] + h * 0.72), r * 0.88, r * 0.88, r * 0.55, item, fill, count, squash=squash)


def scale(P, c, yaw=0.0):
    """Market spring scale without a brand."""
    with P.placed(at(*c, rot(0, 0, yaw))):
        P.loft([(-0.09, 0, 0.12, 0.1, 0.12, 6), (0.09, 0, 0.12, 0.075, 0.12, 6)], "@paint_green", 12)
        with P.placed(rot(0, 0, -90)):
            P.lathe([(0.085, 0.0), (0.085, 0.012), (0.075, 0.014), (0.001, 0.014)], "@ceramic_white", (0.09, 0, 0.14), 16, rot(0, 90, 0))
        P.cyl((0, 0, 0.23), (0, 0, 0.27), 0.03, "@metal_iron", seg=8)
        P.lathe([(0.04, 0.27), (0.15, 0.285), (0.165, 0.31), (0.155, 0.31), (0.04, 0.29)], "@metal_stainless", seg=16)


def price(P, x, y, z, k="a", s=0.12):
    P.cyl((x, y + 0.004, z - 0.1), (x, y + 0.004, z), 0.004, "@wood_light", seg=4)
    P.sign_front("price_" + k, x - s / 2, x + s / 2, z, z + s, y)


STALL = dict(group="vật cản lớn", cover=True, pivot="giữa đáy", replaces="Stall 1..24", lightmap=False)
STALL_COL = [((0, 0, 0.6), (2.4, 1.2, 1.2))]


def bench(P, top=0.78, wood="WoodPlank", skirt=None, legs="@wood_dark"):
    """Stall table 2.4 x 1.2 m; the space below is closed because the collider is a full box."""
    P.box((0, 0, top - 0.02), (2.38, 1.18, 0.04), wood, 0.006, keep=True)
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.box((sx * 1.13, sy * 0.53, top / 2), (0.07, 0.07, top), legs, 0.006, keep=True)
    for sy in (-1, 1):
        P.box((0, sy * 0.55, top - 0.09), (2.3, 0.04, 0.1), legs, keep=True)
    if skirt:
        for s, (w, d) in ((0, (2.34, 0.585)), (180, (2.34, 0.585)), (90, (1.16, 1.175)), (270, (1.16, 1.175))):
            with P.placed(rot(0, 0, s)):
                ph = P.rng.uniform(0, 6)
                P.grid(lambda u, v: ((u - 0.5) * w, -d - 0.012 * (1 - v) * math.sin(u * w * 17 + ph), 0.04 + v * (top - 0.05)), int(w * 9), 2, skirt)


@piece("Stall_Vegetable", swaps={"TarpBlue": ["TarpBlue", "TarpGreen", "TarpOrange", "TarpStripe"]}, **STALL)
def _(P):
    bench(P, 0.74, skirt="TarpBlue")
    fills = [("@tomato", 0.034, 1), ("@radish", 0.03, 1.6), ("@eggplant", 0.036, 1.7), ("@mango", 0.042, 1.2), ("@cabbage", 0.075, 0.95), ("@orange_fruit", 0.038, 1)]
    for i, (m, r, sq) in enumerate(fills):
        x, y = -0.93 + (i % 3) * 0.62, -0.3 + (i // 3) * 0.52
        with P.placed(at(x, y, 0.75, rot(9, 0, 0))):
            crate(P, (0, 0, 0), (0.56, 0.46, 0.16), "@wood_light", 2)
            P.heap((0, 0, 0.1), 0.255, 0.205, 0.17, r, m, 30 if r < 0.05 else 11, squash=sq)
    for i in range(5):
        P.greens((0.78 + P.rng.uniform(-.03, .03), -0.48 + i * 0.2, 0.76), 0.42, 9, "@leaf_green" if i % 2 else "@leaf_light", 0, width=0.045)
    scale(P, (0.72, 0.42, 0.75))
    for i, x in enumerate((-0.93, -0.31, 0.31)):
        price(P, x, -0.6, 1.04, "ab"[i % 2])
    P.col(*STALL_COL[0])


@piece("Stall_Meat", src=["TPA-125"], **STALL)
def _(P):
    meat_src = load(SK + "meat-market-stall/scene.gltf")["Cube.001_meat_0"]
    tones = _tones(meat_src, SK + "meat-market-stall/textures/meat_baseColor.png", "meat")
    a, b = meat_src.bounds()
    s = (2.36 / (b[0] - a[0]), 1.18 / (b[1] - a[1]), 1.95 / (b[2] - a[2]))
    c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0)
    m = Matrix.Diagonal((*s, 1)) @ Matrix.Translation((-c[0], -c[1], 0))
    for cell, part in tones:
        P.ext(part, (part.tris, int(part.tris * 0.45), int(part.tris * 0.2)), m, cell=cell)
    P.box((0, 0.1, 0.3), (2.1, 0.8, 0.5), "@paint_grey", keep=True)      # chest below the table closes the view
    P.col(*STALL_COL[0])


def _tones(part, image, kind):
    """Loose parts grouped by the atlas cell that replaces their source texture."""
    img = L.image_pixels(image)
    groups = {}
    for p in part.split():
        r, g, b = L.mean_colour(p, img)
        lo, hi = p.bounds(); size = hi - lo
        hsv_s = (max(r, g, b) - min(r, g, b)) / max(max(r, g, b), 1e-3)
        if kind == "meat":
            if max(size) > 4 and size[2] < 0.5:
                cell = "@wood_dark"
            elif max(size) > 1.6:
                cell = "@paint_grey"
            elif r > g * 1.7:
                cell = "@meat"
            elif r > g * 1.18:
                cell = "@wood_dark"
            elif g > r * 1.15:
                cell = "@paint_green"
            elif max(r, g, b) > 0.55:
                cell = "@cloth_white"
            else:
                cell = "@metal_iron"
        else:
            cell = None
        groups.setdefault(cell, []).append(p)
    return [(k, External.join(v)) for k, v in sorted(groups.items())]


@piece("Stall_Dry", swaps={"TarpStripe": ["TarpStripe", "TarpBlue", "TarpGreen", "TarpOrange"]}, **STALL)
def _(P):
    bench(P, 0.7, skirt="TarpStripe")
    # Rice and beans in rolled-down sacks, jars at the back.
    for i, m in enumerate(("@rice", "@bean", "@rice", "@bean", "@egg")):
        x = -0.92 + i * 0.46
        P.lathe([(0.17, 0), (0.205, 0.08), (0.2, 0.2), (0.215, 0.23), (0.19, 0.25), (0.17, 0.22)], "@sack", (x, -0.3, 0.7), 12, sq=0.15, keep=True)
        if m == "@egg":
            P.heap((x, -0.3, 0.88), 0.18, 0.18, 0.1, 0.028, m, 24, squash=1.25)
        else:
            P.grid(lambda u, v, x=x: (x + 0.18 * (1 - v) * math.cos(2 * math.pi * u), -0.3 + 0.18 * (1 - v) * math.sin(2 * math.pi * u), 0.91 + 0.11 * v), 12, 3, m)
        price(P, x, -0.52, 1.0, "ab"[i % 2], 0.1)
    for i in range(9):
        x = -1.0 + i * 0.25
        P.lathe([(0.085, 0), (0.095, 0.02), (0.095, 0.2), (0.06, 0.235)], ("@bean", "@banana", "@chili_", "@sack")[i % 4].replace("@chili_", "@tomato"), (x, 0.18, 0.7), 10, caps=(False, True))
        P.lathe([(0.066, 0.23), (0.066, 0.27)], ("@plastic_red", "@plastic_blue", "@plastic_green")[i % 3], (x, 0.18, 0.7), 10)
    for i in range(7):
        P.box((-1.0 + i * 0.33, 0.43, 0.82), (0.29, 0.2, 0.24), ("@cardboard", "@paint_cream", "@cardboard", "@cloth_yellow")[i % 4], 0.008, r=rot(0, 0, P.rng.uniform(-6, 6)), keep=True)
        P.box((-0.95 + i * 0.32, 0.44, 1.04), (0.27, 0.18, 0.18), ("@paper", "@cardboard", "@cloth_red")[i % 3], 0.008, r=rot(0, 0, P.rng.uniform(-6, 6)), keep=True)
    P.col(*STALL_COL[0])


@piece("Stall_Cloth", swaps={"TarpOrange": ["TarpOrange", "TarpBlue", "TarpGreen", "TarpStripe"]}, note="Giá treo cao 1,9 m không có va chạm", **STALL)
def _(P):
    bench(P, 0.72, skirt="TarpOrange")
    cells = ["@cloth_red", "@cloth_blue", "@cloth_green", "@cloth_yellow", "@cloth_white", "@cloth_black", "@canvas", "@plastic_pink"]
    for i in range(5):
        for j in range(3):
            z, n = 0.73, 3 + (i * 2 + j) % 5
            for k in range(n):
                h = P.rng.uniform(0.028, 0.045)
                P.box((-0.94 + i * 0.47 + P.rng.uniform(-.01, .01), -0.36 + j * 0.34, z + h / 2), (0.38, 0.27, h), cells[P.rng.randrange(8)], 0.012, r=rot(0, 0, P.rng.uniform(-4, 4)), keep=True)
                z += h
    for x in (-1.15, 1.15):
        P.cyl((x, 0.5, 0.7), (x, 0.5, 1.95), 0.018, "@metal_galvanised", seg=6, keep=True)
    P.cyl((-1.15, 0.5, 1.93), (1.15, 0.5, 1.93), 0.018, "@metal_galvanised", seg=6, keep=True)
    for i in range(9):
        cloth(P, -0.98 + i * 0.245, 0.5, 1.9, 0.21, P.rng.uniform(0.6, 0.95), cells[(i * 3) % 8], 0.03)
    P.col(*STALL_COL[0])


@piece("Stall_Closed", swaps={"TarpBlue": ["TarpBlue", "TarpGreen", "TarpOrange", "TarpStripe"]}, note="Sạp đã nghỉ, phủ bạt buộc dây: mẫu rẻ nhất, dùng nhiều", **STALL)
def _(P):
    P.box((0, 0, 0.35), (2.3, 1.1, 0.7), "WoodPlank", keep=True)
    n1, n2 = P.rng.uniform(0, 9), P.rng.uniform(0, 9)
    top = lambda x, y: 1.12 + 0.07 * math.sin(x * 3.1 + n1) * math.cos(y * 4 + n2) - 0.05 * abs(x)
    def drape(u, v):
        x, y = (u - 0.5) * 3.5, (v - 0.5) * 2.4
        ex, ey = max(0, abs(x) - 1.16), max(0, abs(y) - 0.56)
        d = max(ex, ey)
        px = math.copysign(min(abs(x), 1.16) + 0.035 * min(1, ex * 4) * (1 + 0.5 * math.sin(y * 14)), x)
        py = math.copysign(min(abs(y), 0.56) + 0.035 * min(1, ey * 4) * (1 + 0.5 * math.sin(x * 12)), y)
        return (px, py, top(px, py) - d * 1.35 - 0.03 * math.sin(x * 9 + y * 7) * min(1, d * 3))
    P.grid(drape, 30, 20, "TarpBlue", both=True, thickness=0.006)
    for x in (-0.7, 0.05, 0.75):
        z = lambda y: top(x, y) + 0.012
        P.tube([(x, -0.62, 0.12), (x, -0.615, 0.6), (x, -0.56, z(-.56) - .01), (x, -0.2, z(-.2)), (x, 0.2, z(.2)), (x, 0.56, z(.56) - .01), (x, 0.615, 0.6), (x, 0.62, 0.12)], 0.007, "@plastic_yellow", seg=4)
    P.col(*STALL_COL[0])


@piece("Shelf_Market", "vật cản lớn", True, pivot="giữa đáy", replaces="Shelf 1, Shelf 2", note="Kệ hàng hai mặt 4 x 0,8 x 2,4 m, giữa có vách kín")
def _(P):
    for x in (-1.96, -0.66, 0.66, 1.96):
        for y in (-0.36, 0.36):
            P.box((x, y, 1.2), (0.05, 0.05, 2.4), "@paint_blue", 0.005, keep=True)
    P.box((0, 0, 1.2), (3.9, 0.02, 2.3), "@plywood", keep=True)
    goods = ["@cardboard", "@paper", "@cloth_red", "@paint_yellow", "@plastic_blue", "@plastic_green", "@cloth_white", "@cardboard"]
    for lv, z in enumerate((0.12, 0.72, 1.32, 1.92)):
        P.box((0, 0, z), (3.94, 0.78, 0.03), "@plywood", keep=True)
        P.box((0, -0.385, z), (3.94, 0.02, 0.06), "@paint_blue", keep=True); P.box((0, 0.385, z), (3.94, 0.02, 0.06), "@paint_blue", keep=True)
        for side in (-1, 1):
            x = -1.88
            while x < 1.75:
                w, h, d = P.rng.uniform(0.13, 0.36), P.rng.uniform(0.18, 0.46), P.rng.uniform(0.2, 0.3)
                kind, g = P.rng.random(), goods[P.rng.randrange(len(goods))]
                yaw = P.rng.uniform(-5, 5)
                if x + w < 1.92 and kind > 0.12:
                    if kind < 0.3:
                        r = min(w, 0.2) / 2
                        for k in range(2):
                            P.lathe([(r, 0), (r, h * 0.45 - 0.01)], g, (x + w / 2, side * 0.2, z + 0.015 + k * h * 0.45), 10)
                    else:
                        P.box((x + w / 2, side * (0.36 - d / 2 - 0.02), z + 0.015 + h / 2), (w * 0.95, d, h), g, 0.006, r=rot(0, 0, yaw), keep=True)
                x += w + 0.01
    P.box((0, 0, 2.38), (3.96, 0.78, 0.03), "@plywood", keep=True)
    P.col((0, 0, 1.2), (4, 0.8, 2.4))


@piece("Crate_Stack", "vật cản lớn", True, pivot="giữa đáy", replaces="Crates 1, Crates 2", note="1 x 1 x 1,2 m")
def _(P):
    crate(P, (-0.02, -0.24, 0), (0.94, 0.5, 0.4), "@wood_light", 3, 1)
    crate(P, (0.01, 0.25, 0), (0.94, 0.48, 0.4), "@wood_dark", 3, -1)
    foam_box(P, (-0.22, -0.24, 0.41), (0.54, 0.46, 0.38), 2); foam_box(P, (0.27, -0.23, 0.41), (0.42, 0.44, 0.36), -3)
    crate(P, (-0.05, 0.25, 0.41), (0.86, 0.46, 0.38), "@wood_light", 3, 2)
    foam_box(P, (0.1, 0.12, 0.8), (0.6, 0.44, 0.38), 7)
    P.heap((-0.05, 0.25, 0.62), 0.38, 0.2, 0.14, 0.045, "@cabbage", 14)
    P.box((-0.3, -0.2, 0.93), (0.36, 0.44, 0.27), "@cardboard", 0.006, r=rot(0, 0, -5), keep=True)
    P.box((0, 0, 0.35), (0.86, 0.9, 0.68), "@wood_dark", keep=True)
    P.col((0, 0, 0.6), (1, 1, 1.2))


def wheel(P, c, R, w, spokes=0, rim="@metal_chrome", hub=0.05, tyre="@rubber"):
    """Wheel turning about Y."""
    P.torus(c, R - w / 2, w / 2, tyre, "Y", 26, 8, keep=True)
    P.torus(c, R - w * 1.05, w * 0.28, rim, "Y", 24, 6, keep=P.lod < 2)
    P.cyl((c[0], c[1] - 0.05, c[2]), (c[0], c[1] + 0.05, c[2]), hub, "@metal_aluminium", seg=10)
    if P.lod == 2:
        P.cyl((c[0], c[1] - 0.01, c[2]), (c[0], c[1] + 0.01, c[2]), R - w, "@metal_iron", seg=10, keep=True); return
    for i in range(spokes):
        a, s = 2 * math.pi * i / spokes, 0.035 * (1 if i % 2 else -1)
        P.cyl((c[0] + hub * math.cos(a + 0.7 * (1 if i % 4 < 2 else -1)), c[1] + s, c[2] + hub * math.sin(a + 0.7 * (1 if i % 4 < 2 else -1))),
              (c[0] + (R - w) * math.cos(a), c[1], c[2] + (R - w) * math.sin(a)), 0.0022 if R > 0.2 else 0.004, "@metal_chrome", seg=3, caps=(False, False), keep=P.lod == 0)


@piece("Tricycle_Cargo", "vật cản lớn", True, pivot="giữa đáy", replaces="B2/Tricycle", note="Xe ba gác đạp 2,5 x 1,2 x 1,2 m, thùng hướng +X của Unity ngược dấu; dáng tự dựng")
def _(P):
    # Cargo bed in front (towards -X), bicycle rear.
    P.box((-0.52, 0, 0.55), (1.4, 1.1, 0.05), "WoodPlank", keep=True)
    for s in (-1, 1):
        P.box((-0.52, s * 0.53, 0.72), (1.4, 0.03, 0.26), "@paint_blue", 0.005, keep=True)
        P.box((-0.52, s * 0.55, 0.86), (1.44, 0.035, 0.035), "@metal_iron", keep=True)
        wheel(P, (-0.55, s * 0.57, 0.33), 0.33, 0.045, 20)
        P.box((-0.52, s * 0.4, 0.49), (1.44, 0.05, 0.06), "@metal_iron", keep=True)
        P.box((-0.55, s * 0.5, 0.42), (0.05, 0.03, 0.2), "@metal_iron")
    for x in (-1.21, 0.17):
        P.box((x, 0, 0.72), (0.03, 1.08, 0.26), "@paint_blue", 0.005, keep=True)
    P.cyl((-0.55, -0.55, 0.33), (-0.55, 0.55, 0.33), 0.018, "@metal_iron", seg=6, keep=True)
    # Load: sacks, crates and water bottles, up to 1.2 m.
    for x, y, yaw in ((-0.95, -0.25, 4), (-0.95, 0.25, -6), (-0.45, -0.27, 0), (-0.42, 0.25, 9)):
        P.loft([(x - 0.23, y, 0.7, 0.13, 0.06, 2.6), (x - 0.19, y, 0.71, 0.21, 0.11, 2.6), (x, y, 0.72, 0.23, 0.13, 2.8), (x + 0.19, y, 0.71, 0.21, 0.11, 2.6), (x + 0.23, y, 0.7, 0.13, 0.06, 2.6)], "@sack", 12)
    P.loft([(-1.0, 0.02, 0.95, 0.12, 0.05, 2.6), (-0.95, 0.02, 0.95, 0.22, 0.11, 2.6), (-0.7, 0.02, 0.96, 0.24, 0.13, 2.8), (-0.5, 0.02, 0.95, 0.12, 0.05, 2.6)], "@sack", 12)
    foam_box(P, (-0.18, -0.2, 0.84), (0.5, 0.4, 0.32), 5)
    P.box((-0.12, 0.27, 0.98), (0.4, 0.34, 0.27), "@cardboard", 0.006, r=rot(0, 0, -7), keep=True)
    P.lathe([(0.13, 0), (0.14, 0.02), (0.14, 0.3), (0.05, 0.38), (0.035, 0.42)], "@plastic_blue", (0.05, 0.0, 0.58), 12)
    # Rear frame.
    wheel(P, (0.92, 0, 0.33), 0.33, 0.045, 24)
    for a, b, r in (((0.17, 0, 0.62), (0.62, 0, 0.42), 0.02), ((0.62, 0, 0.42), (0.55, 0, 0.9), 0.018), ((0.17, 0, 0.8), (0.56, 0, 0.82), 0.02), ((0.62, 0.06, 0.4), (0.92, 0.06, 0.33), 0.012),
                    ((0.62, -0.06, 0.4), (0.92, -0.06, 0.33), 0.012), ((0.56, 0.06, 0.8), (0.92, 0.06, 0.33), 0.012), ((0.56, -0.06, 0.8), (0.92, -0.06, 0.33), 0.012), ((0.16, -0.36, 0.98), (0.16, 0.36, 0.98), 0.016)):
        P.cyl(a, b, r, "@paint_blue", seg=7, keep=True)
    for s in (-1, 1):
        P.cyl((0.16, s * 0.36, 0.98), (0.16, s * 0.36, 0.66), 0.016, "@paint_blue", seg=6)
        P.cyl((0.16, s * 0.22, 0.98), (0.16, s * 0.36, 0.98), 0.02, "@plastic_black", seg=6)
        P.cyl((0.62, s * 0.05, 0.4), (0.62 + s * 0.12, s * 0.09, 0.4 - s * 0.08), 0.01, "@metal_iron", seg=5)
        P.box((0.62 + s * 0.13, s * 0.14, 0.4 - s * 0.085), (0.08, 0.1, 0.025), "@rubber")
    P.lathe([(0.09, -0.012), (0.09, 0.012)], "@metal_iron", (0.62, 0.07, 0.4), 14, rot(90, 0, 0))
    P.loft([(0.42, 0, 0.93, 0.03, 0.02, 2.2), (0.5, 0, 0.93, 0.05, 0.03, 2.2), (0.63, 0, 0.94, 0.1, 0.035, 2.4), (0.7, 0, 0.95, 0.09, 0.03, 2.4)], "@plastic_black", 10)
    P.grid(lambda u, v: (0.92 + 0.38 * math.cos(math.radians(20 + 125 * u)), (v - 0.5) * 0.07, 0.33 + 0.38 * math.sin(math.radians(20 + 125 * u))), 8, 1, "@paint_blue", both=True)
    P.col((0, 0, 0.6), (2.5, 1.2, 1.2))


@piece("Table_Wood", "vật cản lớn", True, src=["TPA-038"], pivot="giữa đáy", replaces="Table (A1..A3), Radio Table", note="2 x 1 x 0,8 m; quay 90 độ cho bàn bộ đàm")
def _(P):
    src = next(iter(load(PH + "painted_wooden_table/painted_wooden_table_2k.fbx").values()))
    a, b = src.bounds()
    P.ext(src.based((1.98 / (b[0] - a[0]), 0.98 / (b[1] - a[1]), 0.8 / (b[2] - a[2]))), (600, 400, 200), matmap="TableWood")
    P.col((0, 0, 0.4), (2, 1, 0.8))


@piece("Barrier_Concrete_3m", "vật cản lớn", True, pivot="giữa đáy", replaces="Barrier 1..4", note="3 x 0,6 x 1,2 m; dải phân cách, sơn vàng đen đã mòn")
def _(P):
    prof = [(-0.29, 0), (-0.29, 0.1), (-0.17, 0.4), (-0.12, 1.14), (-0.09, 1.19), (0.09, 1.19), (0.12, 1.14), (0.17, 0.4), (0.29, 0.1), (0.29, 0)]
    xs = [-1.49] + [-1.5 + 0.5 * i for i in range(1, 6)] + [1.49]
    for i, (a, b) in enumerate(zip(xs, xs[1:])):
        for (y0, z0), (y1, z1) in zip(prof, prof[1:]):
            mat = ("@paint_yellow" if i % 2 else "@plastic_black") if 0.35 < z0 < 1.0 or 0.35 < z1 < 1.0 else "ConcreteRaw"
            if y1 <= 0 or y0 < 0:
                P.quad([(a, y0, z0), (b, y0, z0), (b, y1, z1), (a, y1, z1)], mat)
            else:
                P.quad([(a, y0, z0), (b, y0, z0), (b, y1, z1), (a, y1, z1)], mat)
    for s in (-1, 1):
        ring = [(s * 1.49, y, z) for y, z in prof]
        c = [Vector(p) for p in (ring if s > 0 else ring[::-1])]
        for i in range(1, len(c) - 1):
            tri = [c[0], c[len(c) - i], c[len(c) - 1 - i]]
            name, uv = P._project(tri, [[0, 1, 2]], "ConcreteRaw"); P._emit(tri, [[0, 1, 2]], uv, name)
    for x in (-0.9, 0.9):
        P.tube([(x - 0.1, 0, 1.18), (x - 0.08, 0, 1.25), (x + 0.08, 0, 1.25), (x + 0.1, 0, 1.18)], 0.012, "@metal_rust", seg=5)
    P.col((0, 0, 0.6), (3, 0.6, 1.2))


@piece("Bus_Coach", "vật cản lớn", True, pivot="giữa đáy", swaps={"MetalBlue": METAL}, replaces="Bus 1, Bus 2", note="Xe khách 10 x 2,5 x 3 m, đầu xe hướng -X của Blender (+X trong Unity); dáng tự dựng, không theo hãng nào")
def _(P):
    LN, W, H, z0 = 10.0, 2.44, 3.0, 0.42
    hw = W / 2
    wheels = (-3.1, 2.35)
    # Body section: (half width, height); lofted along X so nose and tail are rounded.
    sec = [(0.0, z0), (hw - 0.06, z0), (hw, z0 + 0.08), (hw, 1.28), (hw - 0.02, 1.34), (hw - 0.09, 2.45), (hw - 0.2, 2.72), (hw - 0.55, 2.82), (0.0, 2.86)]
    full = [(-y, z) for y, z in sec] + [(y, z) for y, z in sec[-2:0:-1]]
    def ring(x, k, dz=0.0):
        return [V(x, y * k, z0 + (z - z0) * (1 - dz)) for y, z in full]
    # Lower body, windows and roof use different materials: build strips between section points.
    stations = [(x * 0.985, k, d) for x, k, d in ((-4.93, 0.93, 0.05), (-4.8, 0.985, 0.012), (-4.5, 1, 0), (-3.62, 1, 0), (-2.58, 1, 0), (1.83, 1, 0), (2.87, 1, 0), (4.6, 1, 0), (4.88, 0.985, 0.01), (4.98, 0.95, 0.03))]
    rings = [ring(*s) for s in stations]
    n = len(full)
    side = {0: "@metal_black", 1: "MetalBlue", 2: "MetalBlue", 3: "MetalGrey", 4: "GlassDark", 5: "MetalGrey", 6: "MetalGrey", 7: "MetalGrey"}
    for j in range(len(rings) - 1):
        for i in range(n):
            k = (i + 1) % n
            m = side[min(i, n - 1 - i)]
            wheelbay = j in (3, 5) and m == "MetalBlue" and min(i, n - 1 - i) == 2
            q = [rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]]
            if wheelbay:
                lower, upper = (q[0], q[3]) if q[0].z < q[1].z else (q[1], q[2])
                top = [Vector((p.x, p.y, 1.02)) for p in q]
                hi = [t if abs(p.z - lower.z) < 0.02 else p for t, p in zip(top, q)]
                P.quad(hi[::-1], m); continue
            P.quad(q[::-1], m)
    for x in wheels:
        for s in (-1, 1):
            P.box((x, s * (hw - 0.2), 0.76), (1.04, 0.36, 0.52), "@plastic_black", drop=("-y",) if s < 0 else ("+y",), keep=True)
            P.torus((x, s * (hw - 0.16), 0.48), 0.36, 0.125, "@rubber", "Y", 24, 8, keep=True)
            P.lathe([(0.3, 0), (0.29, 0.03), (0.17, 0.05), (0.13, 0.0), (0.12, 0.09), (0.001, 0.1)], "@paint_white", (x, s * (hw - 0.09), 0.48), 18, rot(90 * s, 0, 0) if s > 0 else rot(90, 0, 0), keep=True)
    # Ends.
    for j, rev, xo in ((0, False, -1), (-1, True, 1)):
        x = stations[j][0]; k = stations[j][1] * hw
        r0 = rings[j]
        for za, zb, m in ((0.42, 1.18, "MetalBlue"), (1.18, 2.5, "GlassDark"), (2.5, 2.76, "MetalGrey")):
            y0, y1 = k * 0.985, k * (0.985 if zb < 2 else 0.9)
            pts = [(x, -y0, za), (x, y0, za), (x, y1, zb), (x, -y1, zb)]
            P.quad(pts if rev else pts[::-1], m)
        P.box((x + xo * 0.01, 0, 0.5), (0.13, W * 0.96, 0.24), "@paint_grey", 0.03, keep=True)
        for s in (-1, 1):
            if j == 0:
                P.lathe([(0.14, 0), (0.14, 0.03), (0.11, 0.045), (0.001, 0.05)], "@lamp_off", (x + 0.01, s * 0.85, 0.86), 14, rot(0, -90, 0), keep=True)
                P.box((x - 0.01, s * 1.06, 0.86), (0.04, 0.1, 0.2), "@plastic_orange", 0.01)
                P.tube([(x + 0.1, s * 1.05, 2.66), (x - 0.12, s * 1.28, 2.64), (x - 0.14, s * 1.29, 2.5)], 0.015, "@metal_black", seg=5)
                P.box((x - 0.14, s * 1.29, 2.36), (0.05, 0.18, 0.34), "@plastic_black", 0.015)
            else:
                P.box((x + 0.01, s * 1.0, 0.95), (0.04, 0.14, 0.4), "@plastic_red", 0.01)
        if j == 0:
            for i in range(6):
                P.box((x - 0.005, 0, 0.72 + i * 0.05), (0.03, 1.1, 0.02), "@metal_black", keep=P.lod < 2)
            P.box((x - 0.005, 0, 1.84), (0.03, 0.05, 1.32), "@metal_black", keep=True)
            P.sign("bus_dest", [(x - 0.02, 0.55, 2.52), (x - 0.02, -0.55, 2.52), (x - 0.02, -0.55, 2.74), (x - 0.02, 0.55, 2.74)])
            for s in (-1, 1):
                P.cyl((x - 0.02, s * 0.1, 1.22), (x - 0.02, s * 0.75, 1.75), 0.008, "@metal_black", seg=4)
        else:
            P.box((x + 0.01, 0, 0.85), (0.03, 1.2, 0.4), "@metal_black"); P.sign("wide_07", [(x + 0.012, -0.9, 2.52), (x + 0.012, 0.9, 2.52), (x + 0.012, 0.9, 2.74), (x + 0.012, -0.9, 2.74)])
    # Pillars, door, trim, roof rack.
    for s in (-1, 1):
        for x in (-4.2, -3.05, -1.9, -0.75, 0.4, 1.55, 2.7, 3.85):
            P.box((x, s * (hw - 0.045), 1.9), (0.09, 0.03, 1.15), "@metal_black", r=rot(s * -3.6, 0, 0), keep=True)
        P.box((0, s * (hw - 0.03), 1.92), (9.2, 0.02, 0.03), "@metal_aluminium")
        P.box((0, s * hw, 1.31), (9.5, 0.03, 0.06), "@metal_aluminium", keep=True)
        P.box((-0.4, s * (hw + 0.003), 0.88), (4.1, 0.012, 0.035), "@metal_aluminium", keep=True)
        for x in (-1.5, 0.0, 1.2):
            P.box((x, s * (hw + 0.002), 0.72), (1.1, 0.012, 0.42), "@paint_blue", 0.006)
    P.box((-4.25, -hw - 0.0, 1.4), (0.78, 0.03, 1.86), "@metal_black", 0.01, keep=True)
    P.box((-4.25, -hw - 0.012, 1.45), (0.66, 0.02, 1.6), "@glass", keep=True)
    P.box((-4.25, -hw - 0.02, 1.4), (0.04, 0.02, 1.8), "@metal_aluminium")
    for y in (-0.75, 0.75):
        P.box((0.8, y, 2.95), (6.0, 0.03, 0.03), "@metal_iron", keep=True)
        for i in range(7):
            P.box((-2.2 + i, y, 2.88), (0.03, 0.03, 0.12), "@metal_iron")
    for i in range(7):
        P.box((-2.2 + i, 0, 2.86), (0.03, 1.5, 0.03), "@metal_iron")
    P.box((3.2, 0.1, 2.93), (1.2, 1.1, 0.12), "TarpGreen", 0.03)
    P.col((0, 0, 1.5), (10, 2.5, 3))


# =============================================================================== street and vehicles

@piece("BanhMi_Cart", "đạo cụ lớn", True, src=["TPA-135"], pivot="giữa đáy", note="Xe bánh mì; đã bỏ bảng cũ, số điện thoại và ảnh món ăn, thay bằng bảng tự vẽ")
def _(P):
    src = load(SK + "banhmi-cart/scene.gltf")
    body, wheels = src["Cube.001_Material.001_0"], src["Cube.001_Material.002_0"]
    a, b = External.join([body, wheels]).bounds()
    s = 2.15 / 4.28
    m = Matrix.Scale(s, 4) @ Matrix.Translation((-0.0, -(a[1] + b[1]) / 2, -a[2]))
    P.ext(body, (3000, 1400, 500), m, cell="@metal_stainless")
    P.ext(wheels, (2200, 900, 300), m, cell="@rubber")
    w = body.moved(m); lo, hi = w.bounds()
    # Panels sit just in front of the old ones; positions read from the source mesh.
    x0, x1 = -1.43 * s, 1.38 * s
    yf, yb = lo[1] * 0.965, hi[1] * 0.965
    P.sign_front("cart_front", x0, x1, 0.52, 0.98, yf - 0.012)
    P.sign("cart_front", [(x1, yb + 0.012, 0.52), (x0, yb + 0.012, 0.52), (x0, yb + 0.012, 0.98), (x1, yb + 0.012, 0.98)])
    P.sign_front("cart_top", x0 - 0.02, x1 + 0.02, 1.87, 2.12, yf - 0.02)
    P.sign("cart_top", [(x1 + .02, yb + 0.02, 1.87), (x0 - .02, yb + 0.02, 1.87), (x0 - .02, yb + 0.02, 2.12), (x1 + .02, yb + 0.02, 2.12)])
    for i in range(6):
        P.loft([(-0.55 + i * 0.09, -0.12, 1.08, 0.02, 0.01, 2), (-0.52 + i * 0.09, -0.12, 1.085, 0.1, 0.03, 2), (-0.49 + i * 0.09, -0.12, 1.08, 0.02, 0.01, 2)], "@egg", 8)
    P.col((0.1, 0, 0.55), (1.7, 0.75, 1.1))


@piece("Motorbike_Covered", "đạo cụ lớn", True, swaps={"TarpGreen": ["TarpGreen", "TarpBlue", "TarpOrange"]}, pivot="giữa đáy", note="Xe máy phủ bạt, dựng chân chống")
def _(P):
    prof = [(-0.98, 0.42, 0.10, 0.36), (-0.88, 0.62, 0.13, 0.30), (-0.70, 0.80, 0.18, 0.26), (-0.52, 1.04, 0.33, 0.24), (-0.40, 1.08, 0.36, 0.23), (-0.24, 0.92, 0.26, 0.22), (0.0, 0.80, 0.21, 0.20), (0.3, 0.82, 0.22, 0.20), (0.55, 0.84, 0.22, 0.22), (0.78, 0.78, 0.18, 0.28), (0.9, 0.55, 0.12, 0.36)]
    def section(t):
        f = t * (len(prof) - 1); i = min(int(f), len(prof) - 2); k = f - i; k = k * k * (3 - 2 * k)
        return [a + (b - a) * k for a, b in zip(prof[i], prof[i + 1])]
    ph = P.rng.uniform(0, 6)
    def skin(u, v):
        x, h, w, low = section(u)
        a = (v - 0.5) * 2                      # -1..1 across
        s = math.copysign(1, a); t = abs(a)
        if t < 0.35:
            k = t / 0.35; y, z = w * 0.75 * k, h - 0.06 * k * k
        else:
            k = (t - 0.35) / 0.65; y = w * 0.75 + (0.09 + 0.05 * math.sin(x * 21 + ph + s)) * k + 0.03 * k * math.sin(x * 37 + s); z = (h - 0.06) * (1 - k) + low * k + 0.02 * math.sin(x * 15 + ph)
        return (x, s * y, z + 0.012 * math.sin(x * 19 + a * 11 + ph))
    P.grid(lambda u, v: skin(u, v), 34, 16, "TarpGreen", both=True, thickness=0.006)
    for x in (-0.64, 0.62):
        wheel(P, (x, 0, 0.28), 0.28, 0.07, 0, "@metal_iron")
        P.cyl((x, -0.02, 0.28), (x, 0.02, 0.28), 0.2, "@metal_iron", seg=12)
    P.box((0, 0, 0.32), (0.9, 0.16, 0.3), "@metal_black", 0.02, keep=True)
    P.cyl((0.1, 0.1, 0.24), (0.7, 0.16, 0.3), 0.035, "@metal_chrome", seg=8)
    P.cyl((0.05, -0.08, 0.28), (0.12, -0.24, 0.01), 0.012, "@metal_iron", seg=5)
    P.tube([(-0.2, y, z) for y, z in ((-0.33, 0.3), (-0.28, 0.6), (-0.2, 0.86), (0, 0.92), (0.2, 0.86), (0.28, 0.6), (0.33, 0.3))], 0.007, "@plastic_yellow", seg=4)
    P.col((-0.03, 0, 0.5), (1.9, 0.6, 1.0))


@piece("Motorbike_Street", "đạo cụ lớn", True, pivot="giữa đáy", note="Xe số phổ thông tự dựng, không theo mẫu hãng nào, không biển số. Đầu xe hướng -X của Blender (+X trong Unity)")
def _(P):
    body, dark = "@shrine_red", "@plastic_black"
    fw, rw = V(-0.62, 0, 0.285), V(0.6, 0, 0.285)
    wheel(P, fw, 0.285, 0.065, 28); wheel(P, rw, 0.285, 0.075, 28)
    for w in (fw, rw):
        P.lathe([(0.085, -0.035), (0.09, 0), (0.085, 0.035)], "@metal_aluminium", w, 14, rot(90, 0, 0))
    # Front fork, mudguard, headstock.
    for s in (-1, 1):
        P.cyl((fw.x, s * 0.075, fw.z), (-0.47, s * 0.075, 0.72), 0.022, "@metal_chrome", seg=8)
        P.cyl((-0.52, s * 0.075, 0.56), (-0.45, s * 0.075, 0.76), 0.03, dark, seg=8)
    P.grid(lambda u, v: (fw.x + 0.325 * math.cos(math.radians(150 - 125 * u)) , (v - 0.5) * 0.12, fw.z + 0.325 * math.sin(math.radians(150 - 125 * u)) + 0.012 * math.sin(v * math.pi)), 10, 3, body, both=True, thickness=0.004)
    P.grid(lambda u, v: (rw.x + 0.335 * math.cos(math.radians(110 - 125 * u)), (v - 0.5) * 0.13, rw.z + 0.335 * math.sin(math.radians(110 - 125 * u))), 10, 2, dark, both=True, thickness=0.004)
    # Front cover and leg shields.
    P.loft([(-0.56, 0, 0.83, 0.05, 0.05, 2.3), (-0.53, 0, 0.8, 0.1, 0.11, 2.4), (-0.46, 0, 0.77, 0.11, 0.13, 2.4), (-0.38, 0, 0.74, 0.07, 0.1, 2.2)], body, 14)
    for s in (-1, 1):
        P.grid(lambda u, v, s=s: (-0.45 + 0.2 * (1 - v) ** 1.2 + 0.06 * u, s * (0.05 + (0.13 + 0.07 * math.sin(v * math.pi)) * u) , 0.3 + 0.48 * v), 5, 7, body, both=True, thickness=0.01)
        P.box((-0.545, s * 0.095, 0.8), (0.02, 0.05, 0.06), "@plastic_orange", 0.008)
    # Head: lamp, bars, instruments, mirrors.
    P.loft([(-0.55, 0, 0.99, 0.06, 0.05, 2.4), (-0.52, 0, 0.99, 0.09, 0.075, 2.6), (-0.42, 0, 1.0, 0.1, 0.075, 2.6), (-0.34, 0, 1.0, 0.05, 0.04, 2.2)], body, 14)
    P.lathe([(0.066, 0), (0.06, 0.02), (0.001, 0.03)], "@lamp_off", (-0.545, 0, 0.99), 14, rot(0, -90, 0))
    P.box((-0.4, 0, 1.075), (0.1, 0.14, 0.02), "@glass", 0.005, r=rot(0, 20, 0))
    P.tube([(-0.33, -0.33, 1.0), (-0.38, -0.2, 1.03), (-0.43, 0, 1.0), (-0.38, 0.2, 1.03), (-0.33, 0.33, 1.0)], 0.011, "@metal_chrome", seg=6)
    for s in (-1, 1):
        P.cyl((-0.35, s * 0.23, 1.02), (-0.325, s * 0.345, 0.995), 0.017, "@rubber", seg=7)
        P.tube([(-0.38, s * 0.19, 1.03), (-0.41, s * 0.24, 1.13), (-0.4, s * 0.27, 1.2)], 0.005, "@metal_chrome", seg=5)
        P.ball((-0.4, s * 0.29, 1.23), (0.012, 0.055, 0.035), dark, 10)
        P.cyl((-0.39, s * 0.21, 1.0), (-0.36, s * 0.33, 0.97), 0.005, "@metal_chrome", seg=4)
    # Spine, engine, seat, side covers.
    P.loft([(-0.42, 0, 0.66, 0.05, 0.05, 2.2), (-0.25, 0, 0.5, 0.05, 0.05, 2.2), (-0.05, 0, 0.47, 0.06, 0.06, 2.4), (0.1, 0, 0.55, 0.07, 0.1, 2.6)], body, 10)
    P.loft([(-0.1, 0, 0.55, 0.05, 0.05, 2.4), (0.05, 0, 0.6, 0.09, 0.11, 2.8), (0.35, 0, 0.62, 0.11, 0.11, 2.8), (0.62, 0, 0.67, 0.09, 0.08, 2.6), (0.86, 0, 0.72, 0.045, 0.04, 2.2)], body, 14)
    P.loft([(-0.08, 0, 0.72, 0.05, 0.025, 2.4), (0.02, 0, 0.735, 0.1, 0.045, 2.8), (0.25, 0, 0.745, 0.13, 0.05, 3), (0.45, 0, 0.775, 0.125, 0.05, 3), (0.66, 0, 0.785, 0.1, 0.045, 2.8), (0.74, 0, 0.78, 0.06, 0.03, 2.4)], "@rubber", 14)
    P.loft([(-0.26, 0, 0.31, 0.05, 0.05, 3), (-0.2, 0, 0.31, 0.075, 0.075, 3), (-0.06, 0, 0.31, 0.08, 0.08, 4), (0.0, 0, 0.3, 0.11, 0.1, 3), (0.14, 0, 0.29, 0.12, 0.1, 2.6), (0.22, 0, 0.28, 0.06, 0.06, 2.4)], "@metal_aluminium", 14)
    if P.lod == 0:
        for i in range(6):
            P.box((-0.235 + i * 0.03, 0, 0.31), (0.008, 0.19, 0.19), "@metal_aluminium", 0.004, keep=True)
    P.lathe([(0.075, 0), (0.075, 0.02), (0.05, 0.03)], "@metal_chrome", (0.07, -0.115, 0.29), 14, rot(90, 0, 0))
    # Exhaust, swing arm, shocks, chain case, pegs, stand, rack, tail lamp.
    P.tube([(-0.2, -0.05, 0.24), (-0.18, -0.09, 0.17), (0.0, -0.12, 0.17), (0.25, -0.13, 0.22)], 0.015, "@metal_chrome", seg=7)
    P.cyl((0.22, -0.135, 0.215), (0.78, -0.15, 0.34), 0.038, "@metal_chrome", seg=10, r1=0.045)
    for s in (-1, 1):
        P.cyl((0.12, s * 0.07, 0.3), (0.6, s * 0.075, 0.285), 0.014, dark, seg=6)
        P.cyl((0.56, s * 0.095, 0.3), (0.48, s * 0.1, 0.62), 0.013, "@metal_chrome", seg=6)
        P.cyl((0.545, s * 0.095, 0.36), (0.5, s * 0.1, 0.56), 0.025, "@metal_iron", seg=8)
        P.cyl((-0.02, s * 0.06, 0.21), (-0.02, s * 0.24, 0.2), 0.015, "@rubber", seg=6)
        P.tube([(0.4, s * 0.09, 0.78), (0.7, s * 0.1, 0.83), (0.88, s * 0.07, 0.84), (0.9, 0, 0.84)], 0.009, "@metal_chrome", seg=6)
    P.box((0.36, 0.09, 0.3), (0.5, 0.02, 0.09), dark, 0.01)
    P.box((0.86, 0, 0.67), (0.05, 0.12, 0.07), "@plastic_red", 0.015)
    for s in (-1, 1):
        P.box((0.85, s * 0.1, 0.66), (0.04, 0.05, 0.04), "@plastic_orange", 0.01)
    P.tube([(0.02, 0.06, 0.24), (0.02, 0.16, 0.02), (0.1, 0.18, 0.012)], 0.01, "@metal_iron", seg=5)
    P.col((0, 0, 0.5), (1.8, 0.55, 1.0))


POLE_H = 8.5


@piece("Pole_Electric", "đạo cụ lớn", True, pivot="giữa chân cột", note="Cột bê tông ly tâm cao 8,5 m. Điểm móc dây ở kit.json (sockets)")
def _(P):
    P.lathe([(0.17, 0), (0.095, POLE_H)], "ConcreteRaw", seg=16, keep=True)
    P.lathe([(0.3, 0), (0.28, 0.12), (0.18, 0.16)], "ConcreteRaw", seg=12, keep=True)
    for z, w in ((8.1, 1.5), (7.45, 1.1)):
        P.box((0, -0.13, z), (w, 0.07, 0.07), "@metal_galvanised", 0.005, keep=True)
        for s in (-1, 1):
            P.cyl((s * w * 0.36, -0.13, z), (0, -0.12, z - 0.4), 0.014, "@metal_galvanised", seg=4)
        for x in (-w / 2 + 0.08, 0 if w < 1.3 else -0.25, w / 2 - 0.08) + ((0.25,) if w > 1.3 else ()):
            P.cyl((x, -0.13, z), (x, -0.13, z + 0.1), 0.012, "@metal_iron", seg=5)
            P.lathe([(0.02, 0.06), (0.05, 0.07), (0.03, 0.095), (0.05, 0.11), (0.03, 0.135), (0.045, 0.15), (0.02, 0.19)], "@bean", (x, -0.13, z), 8)
    # Telecom layer: boxes, coils, straps, meter cluster.
    for z in (5.0, 5.55, 6.1):
        P.lathe([(0.15, 0), (0.15, 0.05)], "@metal_galvanised", (0, 0, z), 12)
    P.box((0.0, -0.27, 5.75), (0.42, 0.2, 0.55), "@paint_grey", 0.012, keep=True)
    P.box((0.3, -0.02, 5.2), (0.2, 0.3, 0.34), "@plastic_black", 0.02)
    P.box((-0.27, -0.03, 4.75), (0.18, 0.26, 0.4), "@plastic_white", 0.015)
    rng = P.rng
    for i in range(7):
        a, R = rng.uniform(-0.6, 0.6), rng.uniform(0.2, 0.34)
        c = V(-0.24 + a * 0.12, -0.2 - i * 0.012, 5.12 + rng.uniform(-0.12, 0.12)); tilt = rng.uniform(-0.25, 0.25)
        pts = [c + V(math.cos(t) * R, math.sin(t * 2 + a) * 0.03 + math.cos(t) * tilt * 0.2, math.sin(t) * R * rng.uniform(0.97, 1.03)) for t in [2 * math.pi * k / 18 for k in range(18)]]
        if P.lod == 0 or i % 3 == 0:
            P.tube(pts, 0.009, "@cable", seg=4, closed=True, keep=True)
    for i in range(6):
        x = rng.uniform(-0.2, 0.2); z = rng.uniform(4.9, 6.0); e = rng.uniform(1.3, 3.2)
        P.tube([(x, -0.16, z), (x * 1.4, -0.24, z - 0.5), (x * 0.9, -0.2, (z + e) / 2), (x * 0.7, -0.17, e)], 0.007, "@cable", seg=4)
    P.cyl((0.0, 0.16, 0.05), (0.0, 0.13, 5.0), 0.03, "@plastic_white", seg=7, keep=True)
    for i, z in ((0, 1.7), (1, 1.95), (3, 1.5)):
        # Flat adverts tied around the shaft: quads on the front side.
        paper(P, i, (-0.05, 0.05, 0.02)[i % 3], z, 0.17, (4, -7, 2)[i % 3], -0.171 + z * 0.0088)
    P.sign_front("electric", -0.09, 0.09, 2.35, 2.53, -0.158)
    P.col((0, 0, 4.25), (0.34, 0.34, 8.5))


SOCKETS = {"Pole_Electric": [("Cable_High_L", (-0.67, -0.13, 8.29)), ("Cable_High_R", (0.67, -0.13, 8.29)), ("Cable_Mid", (0, -0.13, 7.64)), ("Cable_Bundle", (0, -0.17, 6.12)), ("Lamp_Arm", (0, -0.12, 6.7))],
           "Lamp_Street": [("Light", (0, -1.35, 0.3))], "Lamp_Tube": [("Light", (0, -0.06, 0))], "Lamp_Bulb": [("Light", (0, 0, -0.52))], "Shrine": [("Light", (0, -0.1, 0.32))]}


@piece("Lamp_Street", "đèn", pivot="mặt sau chân cần đèn; gắn vào cột ở 6,7 m hoặc vào tường", note="Đèn cao áp. Mặt phát sáng dùng M_Env_GlowSodium; đổi sang M_Env_Swatch khi đèn tắt")
def _(P):
    P.box((0, -0.02, 0), (0.14, 0.04, 0.3), "@metal_galvanised", 0.006, keep=True)
    P.tube([(0, -0.03, 0), (0, -0.4, 0.2), (0, -0.8, 0.34), (0, -1.1, 0.4)], 0.028, "@metal_galvanised", seg=8, keep=True)
    with P.placed(at(0, -1.3, 0.4, rot(0, 0, 90) @ rot(0, 6, 0))):
        P.loft([(-0.3, 0, 0, 0.04, 0.02, 2.4), (-0.26, 0, 0.005, 0.12, 0.05, 2.6), (0.0, 0, 0.015, 0.14, 0.065, 2.8), (0.2, 0, 0.01, 0.08, 0.05, 2.6), (0.26, 0, 0, 0.04, 0.035, 2.2)], "@metal_aluminium", 14)
        P.loft([(-0.24, 0, -0.03, 0.03, 0.01, 2.4), (-0.2, 0, -0.04, 0.09, 0.035, 2.4), (0.0, 0, -0.045, 0.1, 0.045, 2.4), (0.06, 0, -0.03, 0.04, 0.01, 2.4)], "GlowSodium", 12)


@piece("Lamp_Tube", "đèn", src=["TPA-008"], pivot="giữa lưng máng đèn, trên mặt tường", note="Đèn huỳnh quang; bóng phát sáng qua T_Env_TubeLight_E")
def _(P):
    src = load(PH + "mounted_fluorescent_lights/mounted_fluorescent_lights_2k.fbx")["mounted_fluorescent_lights_a"]
    a, b = src.bounds()
    # Source hangs below a ceiling (-Z); turn it to face -Y.
    m = rot(-90, 0, 0) @ Matrix.Translation((-(a[0] + b[0]) / 2, -(a[1] + b[1]) / 2, -b[2]))
    P.ext(src, (1496, 700, 250), m, matmap="TubeLight")


@piece("Lamp_Bulb", "đèn", pivot="đầu dây trên cùng", note="Bóng treo dưới bạt, dây 0,45 m")
def _(P):
    P.cyl((0, 0, -0.36), (0, 0, 0), 0.005, "@cable", seg=4, keep=True)
    P.lathe([(0.022, -0.44), (0.024, -0.37), (0.012, -0.35)], "@plastic_black", seg=8, keep=True)
    P.lathe([(0.001, -0.565), (0.025, -0.555), (0.042, -0.52), (0.036, -0.48), (0.02, -0.44)], "GlowWarm", seg=12, keep=True)
    P.lathe([(0.13, -0.47), (0.05, -0.4), (0.025, -0.39)], "@paint_green", seg=14, caps=(False, True)); P.lathe([(0.024, -0.392), (0.049, -0.402), (0.128, -0.472)][::-1], "@paint_white", seg=14, caps=(False, False))


def cable_span(length):
    def build(P):
        rng = P.rng
        def sag(d, z, y, r, tw=0.0):
            n = 14
            P.tube([((t - 0.5) * length, y + 0.02 * math.sin(t * 9 + tw), z - d * 4 * t * (1 - t)) for t in [i / n for i in range(n + 1)]], r, "@cable", seg=4, keep=True)
        for i in range(4):
            if P.lod < 2 or i < 2:
                sag(length * rng.uniform(0.022, 0.05), rng.uniform(-0.05, 0.05), rng.uniform(-0.06, 0.06), rng.uniform(0.008, 0.014), i)
        # Main bundle: thick core with strands around it.
        d = length * 0.035
        sag(d, 0, 0, 0.03)
        for i in range(6 if P.lod == 0 else 0):
            ph = i * 1.05
            n = 28
            P.tube([((t - 0.5) * length, 0.035 * math.cos(ph + t * length * 1.3), -d * 4 * t * (1 - t) + 0.035 * math.sin(ph + t * length * 1.3)) for t in [k / n for k in range(n + 1)]], 0.009, "@cable", seg=3, keep=True)
        for i in range(3):
            t = rng.uniform(0.15, 0.85); x = (t - 0.5) * length; z = -d * 4 * t * (1 - t)
            P.tube([(x, 0, z), (x + 0.05, 0.02, z - 0.3), (x + 0.02, 0.05, z - rng.uniform(0.5, 1.0))], 0.006, "@cable", seg=3)
    return build


for _n in (4, 8, 12):
    piece(f"Cable_Span_{_n}m", "dây điện", pivot="giữa hai đầu, ngang cao độ móc", note="Bó dây võng; kéo giãn theo X trong khoảng 0,85 đến 1,15 để khớp hai cột")(cable_span(_n))


@piece("Cable_Wall_2m", "dây điện", pivot="giữa, trên mặt tường", note="Dây và hộp nối chạy dọc mặt tường, đặt cao 2,6 đến 3,6 m")
def _(P):
    for x, w in ((-0.35, 0.16), (0.6, 0.12)):
        P.box((x, -0.035, 0.11), (w, 0.07, w), "@plastic_white", 0.01, keep=True)
        P.box((x, -0.073, 0.11), (w * 0.8, 0.008, w * 0.8), "@plastic_white", 0.003)
    for x in (-0.85, -0.05, 0.9):
        P.box((x, -0.02, 0.11), (0.025, 0.045, 0.2), "@metal_galvanised", 0.004)
    for i, (z, r) in enumerate(((0.10, 0.012), (0.135, 0.009), (0.06, 0.009), (0.17, 0.007))):
        ph = P.rng.uniform(0, 6)
        P.tube([(-1 + 2 * k / 12, -0.02 - 0.006 * i, z + 0.022 * math.sin(k * 0.9 + ph) * (1 if 0 < k < 12 else 0)) for k in range(13)], r, "@cable", seg=5, keep=True)
    P.tube([(0.6, -0.02, 0.03), (0.62, -0.02, -0.2), (0.6, -0.02, -0.5)], 0.008, "@cable", seg=4)


# --- signs ----------------------------------------------------------------------------------------

def sign_box(i, w=3.2, h=0.8, d=0.16):
    def build(P):
        y = -d - 0.06
        P.box((0, y / 2 - 0.03, 0), (w, d, h), "@metal_aluminium", 0.012, keep=True)
        P.sign_front(f"wide_{i:02d}", -w / 2 + 0.03, w / 2 - 0.03, -h / 2 + 0.03, h / 2 - 0.03, -d - 0.066)
        for x in (-w * 0.35, w * 0.35):
            P.box((x, -0.03, 0), (0.05, 0.06, h * 0.9), "@metal_iron", keep=P.lod < 2)
            P.cyl((x, 0, h / 2 + 0.25), (x, -d, h / 2 - 0.02), 0.01, "@metal_iron", seg=4)
        P.tube([(w * 0.42, -0.05, -h / 2), (w * 0.44, -0.03, -h / 2 - 0.2), (w * 0.47, -0.02, -h / 2 - 0.1)], 0.007, "@cable", seg=4)
    return build


SIGN_NAMES = ["TapHoa", "HuTieu", "SuaXe", "NhaThuoc", "VaiVoc", "CaPhe", "ChoBenSuong", "BenXe", "DienNuoc", "ComTam"]
for _i, _n in enumerate(SIGN_NAMES):
    _g = _n in ("ChoBenSuong", "BenXe")
    piece("Sign_Wide_" + _n, "biển hiệu", pivot="giữa lưng, trên mặt tường; đặt cao từ 2,9 m", lods=2, src=["TPA-117", "TPA-118"],
          note=("Biển cổng 4,8 x 1,2 m" if _g else "3,2 x 0,8 m") + "; tên cửa hàng hư cấu. Biển sáng do T_Env_Signs_E quyết định")(sign_box(_i, *((4.8, 1.2, 0.2) if _g else ())))


def sign_tall(i):
    def build(P):
        P.box((0, -0.62, 0), (0.14, 0.72, 1.44), "@metal_black", 0.012, keep=True)
        for s in (1, -1):
            pts = [(s * 0.073, -0.95, -0.69), (s * 0.073, -0.29, -0.69), (s * 0.073, -0.29, 0.69), (s * 0.073, -0.95, 0.69)]
            if s < 0:
                pts = [pts[1], pts[0], pts[3], pts[2]]
            P.sign(f"tall_{i}", pts)
        for z in (-0.5, 0.5):
            P.box((0, -0.13, z), (0.04, 0.27, 0.04), "@metal_iron", keep=True)
    return build


for _i, _n in enumerate(("HotToc", "NhaTro", "Pho", "GiatUi")):
    piece("Sign_Tall_" + _n, "biển hiệu", pivot="giữa lưng, trên mặt tường; biển vuông góc với tường, đặt cao từ 3 m", lods=2, src=["TPA-117"], note="0,7 x 1,4 m, đọc được hai phía")(sign_tall(_i))


# =============================================================================== small props (no collider unless noted)

def stool(colour):
    def build(P):
        src = next(iter(load(SK + "red-plastic-stool/scene.gltf").values())).based()
        P.ext(src, (1500, 600, 200), matmap="Stool" + colour)
    return build


for _c in ("Red", "Blue", "Green"):
    piece("Stool_" + _c, "đạo cụ nhỏ", src=["TPA-138"], pivot="giữa đáy", note="Ghế đẩu nhựa cao 0,28 m")(stool(_c))


@piece("Chair_Plastic", "đạo cụ nhỏ", src=["TPA-009"], pivot="giữa đáy")
def _(P):
    P.ext(next(iter(load(PH + "plastic_monobloc_chair_01/plastic_monobloc_chair_01_2k.fbx").values())).based(), (2400, 1000, 300), matmap="ChairPlastic")


@piece("Table_Folding", "đạo cụ nhỏ", pivot="giữa đáy", note="Bàn inox thấp quán cóc 0,7 x 0,5 x 0,5 m, có ly và ống đũa")
def _(P):
    P.box((0, 0, 0.49), (0.72, 0.5, 0.025), "@metal_stainless", 0.008, keep=True)
    for s in (-1, 1):
        P.cyl((-0.28, s * 0.2, 0.01), (0.28, s * 0.2, 0.48), 0.011, "@metal_stainless", seg=6, keep=True)
        P.cyl((0.28, s * 0.18, 0.01), (-0.28, s * 0.18, 0.48), 0.011, "@metal_stainless", seg=6, keep=True)
    for x in (-0.28, 0.28):
        P.cyl((x, -0.2, 0.012), (x, 0.2, 0.012), 0.011, "@metal_stainless", seg=6)
    P.lathe([(0.035, 0), (0.04, 0.12), (0.036, 0.12), (0.03, 0.01)], "@plastic_red", (-0.2, 0.1, 0.503), 10)
    for i in range(8):
        a = i * 0.8
        P.cyl((-0.2 + 0.01 * math.cos(a), 0.1 + 0.01 * math.sin(a), 0.52), (-0.2 + 0.035 * math.cos(a), 0.1 + 0.035 * math.sin(a), 0.72), 0.003, "@wood_light", seg=4)
    for x, y in ((0.12, -0.12), (0.22, 0.08)):
        P.lathe([(0.028, 0), (0.036, 0.11), (0.033, 0.11), (0.026, 0.01)], "@ceramic_white", (x, y, 0.503), 10)
    P.lathe([(0.035, 0), (0.045, 0.012), (0.085, 0.06), (0.08, 0.06), (0.04, 0.02)], "@ceramic_blue", (-0.02, -0.08, 0.503), 14)


@piece("Umbrella_Market", "đạo cụ lớn", src=["TPA-143"], pivot="giữa đáy", note="Dù quán cóc, cao 2,74 m, tán rộng 3 m")
def _(P):
    src = sorted(load(SK + "outdoor-umbrella/scene.gltf").items())
    P.ext(src[1][1].based(), (379, 379, 200), matmap="Umbrella")


@piece("Trash_Bag", "đạo cụ nhỏ", src=["TPA-013"], pivot="giữa đáy")
def _(P):
    P.ext(next(iter(load(PH + "trashbag/trashbag_2k.fbx").values())).based(), (1600, 600, 200), matmap="TrashBag")


@piece("Trash_Pile", "đạo cụ lớn", src=["TPA-013", "TPA-014"], pivot="giữa đáy", note="Đống rác cao 0,75 m, rộng 1,7 m; không va chạm, đặt sát tường")
def _(P):
    bag = next(iter(load(PH + "trashbag/trashbag_2k.fbx").values())).based()
    box = next(iter(load(PH + "cardboard_box_01/cardboard_box_01_2k.fbx").values())).based()
    for x, y, z, yaw, s, tilt in ((-0.5, 0, 0, 20, 1.15, 0), (0.0, 0.12, 0, 140, 1.25, 0), (0.48, 0.02, 0, 260, 1.05, 0), (-0.24, -0.3, 0, 80, 0.9, 12), (0.25, 0.08, 0.36, 200, 0.85, 25), (-0.32, 0.12, 0.38, 320, 0.8, -20)):
        P.ext(bag, (700, 260, 90), at(x, y, z, rot(tilt, 0, yaw), s), matmap="TrashBag")
    P.ext(box, (420, 160, 60), at(0.62, -0.3, 0, rot(0, 0, 35)), matmap="Cardboard")
    for i in range(14):
        x, y = P.rng.uniform(-0.95, 0.95), P.rng.uniform(-0.62, 0.1)
        P.box((x, y, 0.008), (P.rng.uniform(0.06, 0.16), P.rng.uniform(0.05, 0.12), 0.006), ("@paper", "@cardboard", "@plastic_white", "@leaf_green")[i % 4], r=rot(P.rng.uniform(-6, 6), P.rng.uniform(-6, 6), P.rng.uniform(0, 180)), keep=P.lod < 2)


@piece("Trash_Bin", "đạo cụ lớn", True, src=["TPA-141"], pivot="giữa đáy", note="Chỉ lấy thùng, bỏ toàn bộ rác có nhãn; nắp dựng thêm")
def _(P):
    src = load(SK + "trash-bins/scene.gltf")["Cube.001_food and drink 3_0"]
    bin_ = max(src.split(), key=lambda p: float(((p.bounds()[1] - p.bounds()[0])[:2]).prod() * (p.bounds()[1] - p.bounds()[0])[2]))
    a, b = bin_.bounds()
    P.ext(bin_.based((0.62 / (b[0] - a[0]), 0.72 / (b[1] - a[1]), 0.95 / (b[2] - a[2]))), (bin_.tris, 300, 120), at(0, 0, 0.06), cell="@plastic_green")
    P.box((0, 0.0, 1.03), (0.66, 0.78, 0.05), "@plastic_green", 0.02, r=rot(-3, 0, 0), keep=True)
    P.cyl((-0.3, 0.4, 1.0), (0.3, 0.4, 1.0), 0.018, "@plastic_black", seg=6)
    for s in (-1, 1):
        P.cyl((s * 0.17, 0.27, 0.09), (s * 0.24, 0.27, 0.09), 0.09, "@rubber", seg=12, keep=True)
    P.col((0, 0, 0.52), (0.66, 0.78, 1.05))


@piece("Cardboard_Box", "đạo cụ nhỏ", src=["TPA-014"], pivot="giữa đáy")
def _(P):
    P.ext(next(iter(load(PH + "cardboard_box_01/cardboard_box_01_2k.fbx").values())).based(), (900, 400, 150), matmap="Cardboard")


@piece("Crate_Open", "đạo cụ nhỏ", src=["TPA-011"], pivot="giữa đáy", note="Vật liệu cắt alpha")
def _(P):
    P.ext(next(iter(load(PH + "plastic_crate_02/plastic_crate_02_2k.fbx").values())).based(), (2400, 900, 250), matmap="CrateOpen")


@piece("Crate_Bottle", "đạo cụ nhỏ", pivot="giữa đáy", note="Két nhựa đựng chai, tự dựng, không nhãn")
def _(P):
    m, (x, y, z) = "@plastic_red", (0.46, 0.32, 0.29)
    if P.lod == 2:
        P.box((0, 0, z / 2), (x, y, z), m, drop=("+z",), keep=True); P.box((0, 0, 0.2), (x - .02, y - .02, 0.02), "@plastic_black", keep=True); return
    P.box((0, 0, 0.01), (x - 0.02, y - 0.02, 0.02), m, keep=True)
    for h, c in ((0.05, 0.035), (0.03, 0.15), (0.075, z - 0.0375)):
        for s in (-1, 1):
            P.box((0, s * (y / 2 - 0.008), c), (x, 0.016, h), m, 0.003, keep=True)
            P.box((s * (x / 2 - 0.008), 0, c), (0.016, y - 0.03, h), m, 0.003, keep=True)
    for s in (-1, 1):
        for i in range(10):
            P.box((-x / 2 + 0.012 + (x - 0.024) * i / 9, s * (y / 2 - 0.009), z / 2), (0.018, 0.012, z - 0.01), m, keep=True)
        for i in range(1, 6):
            P.box((s * (x / 2 - 0.009), -y / 2 + y * i / 6, z / 2), (0.012, 0.018, z - 0.01), m, keep=True)
        P.box((s * (x / 2 + 0.001), 0, z - 0.04), (0.012, 0.1, 0.03), "@plastic_black")
    for i in range(1, 4):
        P.box((-x / 2 + x * i / 4, 0, 0.1), (0.006, y - 0.03, 0.15), m, keep=P.lod == 0)
    for s in (-1, 1):
        P.box((0, s * y / 6, 0.1), (x - 0.03, 0.006, 0.15), m, keep=P.lod == 0)


@piece("Gas_Cylinder", "đạo cụ nhỏ", src=["TPA-015"], pivot="giữa đáy", note="Màu xám xanh, đã xóa logo và chữ")
def _(P):
    P.ext(next(iter(load(PH + "propane_tank/propane_tank_2k.fbx").values())).based(), (2000, 800, 250), matmap="GasCylinder")


@piece("Aircon_Outdoor", "đạo cụ nhỏ", src=["TPA-005"], pivot="giữa lưng, trên mặt tường; đặt cao từ 2,7 m", note="Cục nóng, đã xóa tem; lưới tản nhiệt cắt alpha")
def _(P):
    src = load(PH + "exterior_aircon_unit/exterior_aircon_unit_2k.fbx")["exterior_aircon_unit"]
    a, b = src.bounds()
    P.ext(src, (3000, 1200, 350), Matrix.Translation((-(a[0] + b[0]) / 2, -b[1], 0)), matmap={"exterior_aircon_unit_01": "AirconA", "exterior_aircon_unit_02": "AirconB"})


@piece("Shutter_Kiosk", "đạo cụ lớn", True, src=["TPA-001"], pivot="giữa đáy, lưng trên mặt tường", note="Cửa cuốn hẹp 1,08 x 2,4 m quét thật; dày 0,3 m nên chỉ gắn ở nơi không chắn lối")
def _(P):
    src = load(PH + "rollershutter_door/rollershutter_door_2k.fbx")["rollershutter_door"]
    a, b = src.bounds()
    P.ext(src, (552, 552, 250), Matrix.Translation((-(a[0] + b[0]) / 2, -b[1], -a[2])), matmap="ShutterKiosk")
    P.col((0, -0.15, 1.2), (1.08, 0.3, 2.4))


@piece("Fence_Steel", "đạo cụ lớn", True, src=["TPA-142"], pivot="giữa đáy", note="Rào chắn sắt đỏ trắng rộng 1,86 m; đạn xuyên qua khe nên không dùng thay khối 1,2 m đặc")
def _(P):
    red = [v for k, v in sorted(load(SK + "fences/scene.gltf").items()) if v.bounds()[1][1] < -0.1]
    red = [v for v in red if v.bounds()[1][0] < 1.35 and max(v.bounds()[1] - v.bounds()[0]) > 0.1]
    g = External.join(red).based()
    P.ext(g, (g.tris, 500, 200), cell="@paint_red")
    P.box((0, 0, 0.62), (1.7, 0.035, 0.12), "@paint_white", 0.004, keep=True)
    P.col((0, 0, 0.53), (1.88, 0.12, 1.06))


def veg_basket(k):
    def build(P):
        r = 0.23
        kinds = {"Tomato": ("@plastic_blue", "@tomato", 0.034, 1, 34), "Chayote": ("@plastic_green", "@mango", 0.045, 1.25, 20), "Greens": ("@plastic_red", None, 0, 1, 0)}
        c, f, it, sq, n = kinds[k]
        basket(P, (0, 0, 0), r, 0.13, c, f, it, sq, n)
        if k == "Greens":
            P.grid(lambda u, v: (0.19 * (1 - v) * math.cos(2 * math.pi * u), 0.19 * (1 - v) * math.sin(2 * math.pi * u), 0.08 + 0.09 * v), 10, 2, "@leaf_green")
            for i in range(6):
                a = i * 60
                P.greens((-0.1 * math.cos(math.radians(a)), -0.1 * math.sin(math.radians(a)), 0.13), 0.3, 6, "@leaf_green" if i % 2 else "@leaf_light", a, width=0.04)
    return build


for _k in ("Tomato", "Chayote", "Greens"):
    piece("Basket_" + _k, "đạo cụ nhỏ", pivot="giữa đáy", note="Rổ nhựa hàng rau, rộng 0,46 m")(veg_basket(_k))


@piece("Bucket_Set", "đạo cụ nhỏ", pivot="giữa đáy", note="Xô, thau nhựa chồng nhau")
def _(P):
    P.lathe([(0.12, 0), (0.125, 0.01), (0.165, 0.28), (0.175, 0.28), (0.175, 0.3), (0.158, 0.3), (0.12, 0.03)], "@plastic_blue", (0, 0, 0), 16)
    P.tube([(-0.168, 0, 0.28), (-0.15, -0.12, 0.2), (0, -0.19, 0.17), (0.15, -0.12, 0.2), (0.168, 0, 0.28)], 0.004, "@metal_galvanised", seg=4)
    for i, c in enumerate(("@plastic_red", "@plastic_green", "@plastic_pink")):
        P.lathe([(0.17, 0), (0.18, 0.01), (0.25, 0.11), (0.265, 0.115), (0.262, 0.125), (0.24, 0.115), (0.17, 0.02)], c, (0.42, 0.06, i * 0.032), 18)


@piece("Foam_Box", "đạo cụ nhỏ", pivot="giữa đáy", note="Thùng xốp 0,55 x 0,4 x 0,34 m")
def _(P):
    foam_box(P, (0, 0, 0))


@piece("Fish_Tray", "đạo cụ nhỏ", pivot="giữa đáy", note="Mâm inox có cá, đặt trên thùng xốp hoặc bàn")
def _(P):
    P.lathe([(0.27, 0), (0.3, 0.035), (0.31, 0.035), (0.28, 0.008)], "@metal_stainless", seg=20)
    for i in range(7):
        x, y, yaw = -0.02 + (i % 2) * 0.03, -0.18 + i * 0.06, P.rng.uniform(-14, 14)
        with P.placed(at(x, y, 0.04, rot(0, 0, yaw))):
            P.loft([(-0.17, 0, 0, 0.004, 0.006, 2), (-0.13, 0, 0, 0.018, 0.026, 2), (-0.04, 0, 0, 0.024, 0.04, 2), (0.06, 0, 0, 0.014, 0.026, 2), (0.11, 0, 0, 0.006, 0.012, 2), (0.16, 0, 0, 0.002, 0.034, 2)], "@fish", 10)


@piece("Sack_Rice", "đạo cụ nhỏ", pivot="giữa đáy", note="Hai bao gạo chồng nhau, 0,75 x 0,45 x 0,36 m")
def _(P):
    for x, z, yaw in ((0, 0.09, 3), (0.02, 0.26, -8)):
        with P.placed(at(x, 0, z, rot(0, 0, yaw))):
            P.loft([(-0.37, 0, 0, 0.17, 0.015, 2.2), (-0.34, 0, 0, 0.19, 0.05, 2.4), (-0.24, 0, 0, 0.215, 0.085, 2.8), (0.0, 0, 0.004, 0.22, 0.095, 3), (0.24, 0, 0, 0.215, 0.085, 2.8), (0.34, 0, 0, 0.19, 0.05, 2.4), (0.37, 0, 0, 0.17, 0.015, 2.2)], "@sack", 16)


@piece("Shrine", "đạo cụ nhỏ", pivot="giữa đáy", note="Bàn thờ nhỏ đặt đất, tự dựng, không tranh ảnh, không chữ. Đèn đỏ dùng M_Env_GlowRed")
def _(P):
    P.box((0, 0, 0.03), (0.5, 0.36, 0.06), "@shrine_red", 0.01, keep=True)
    P.box((0, 0.16, 0.32), (0.46, 0.02, 0.52), "@shrine_red", keep=True)
    for s in (-1, 1):
        P.box((s * 0.22, 0, 0.32), (0.025, 0.33, 0.52), "@shrine_red", 0.005, keep=True)
        P.cyl((s * 0.2, -0.16, 0.06), (s * 0.2, -0.16, 0.56), 0.016, "@gold", seg=8)
        P.lathe([(0.012, 0), (0.014, 0.05), (0.03, 0.09), (0.012, 0.13)], "GlowRed", (s * 0.13, -0.08, 0.06), 8, keep=True)
    P.box((0, 0, 0.6), (0.58, 0.42, 0.04), "@shrine_red", 0.01, keep=True)
    P.box((0, -0.02, 0.65), (0.46, 0.34, 0.05), "@gold", 0.015)
    P.box((0, -0.19, 0.55), (0.44, 0.015, 0.05), "@gold", 0.004)
    P.lathe([(0.03, 0), (0.05, 0.02), (0.055, 0.07), (0.048, 0.07), (0.045, 0.05)], "@ceramic_blue", (0, -0.1, 0.06), 12)
    for i in range(5):
        P.cyl((0.012 * (i - 2), -0.1, 0.1), (0.02 * (i - 2), -0.1 + 0.01 * (i % 2), 0.28), 0.0022, "@bean", seg=3, keep=P.lod == 0)
    for i in range(4):
        P.ball((0.0 + (0.028 if i % 2 else -0.028) * (i < 3), -0.0 + (0.025 if i // 2 else -0.025) * (i < 3), 0.115 + (0.05 if i == 3 else 0)), 0.032, "@orange_fruit", 8)
    P.lathe([(0.07, 0), (0.09, 0.02), (0.085, 0.02), (0.06, 0.008)], "@ceramic_white", (0, 0, 0.06), 12)


@piece("Potted_Plant", "đạo cụ nhỏ", pivot="giữa đáy", note="Chậu cây trước nhà, cao khoảng 0,8 m")
def _(P):
    potted(P, (0, 0, 0), 0.17, 0.62, "@ceramic_blue"); potted(P, (0.33, 0.06, 0), 0.12, 0.4, "@paint_red", "@leaf_light")


@piece("Meter_Cluster", "đạo cụ nhỏ", pivot="giữa lưng, trên mặt tường; đặt cao 2,5 m", note="Cụm công tơ điện đầu hẻm")
def _(P):
    P.box((0, -0.02, 0), (1.0, 0.04, 0.75), "@plywood", 0.006, keep=True)
    for i in range(6):
        x, z = -0.33 + (i % 3) * 0.33, 0.19 - (i // 3) * 0.37
        P.box((x, -0.1, z), (0.2, 0.13, 0.28), "@plastic_white" if i % 4 else "@paint_grey", 0.014, keep=True)
        P.box((x, -0.168, z + 0.05), (0.13, 0.01, 0.09), "@glass")
        P.tube([(x, -0.08, z - 0.13), (x + 0.03, -0.07, z - 0.2), (x + 0.12, -0.05, z - 0.18), (0.44, -0.05, -0.3 + i * 0.02), (0.46, -0.04, 0.5)], 0.009, "@cable", seg=4)
    P.tube([(-0.4, -0.05, 0.5), (-0.38, -0.06, 0.36), (0.4, -0.06, 0.37), (0.45, -0.05, 0.5)], 0.014, "@cable", seg=5)


@piece("Debris_Paper", "đạo cụ nhỏ", pivot="giữa đáy", note="Giấy, lá, vụn gỗ rải 2 x 2 m, cao dưới 0,03 m", lods=2)
def _(P):
    for i in range(22):
        x, y, a, b = P.rng.gauss(0, 0.45), P.rng.gauss(0, 0.45), P.rng.uniform(0.03, 0.17), P.rng.uniform(0.03, 0.1)
        yaw, curl, m = P.rng.uniform(0, 360), P.rng.uniform(0.005, 0.02), ("@paper", "@cardboard", "@ash", "@canvas", "@wood_dark", "@leaf_green", "@sack")[i % 7]
        if P.lod and i % 2:
            continue
        with P.placed(at(max(-1, min(1, x)), max(-1, min(1, y)), 0.004, rot(0, 0, yaw))):
            P.grid(lambda u, v: ((u - 0.5) * a, (v - 0.5) * b, curl * abs(math.sin(u * 3 + v * 2))), 3, 2, m, both=True)


@piece("Tire_Stack", "đạo cụ nhỏ", pivot="giữa đáy", note="Vỏ xe máy cũ chồng ở tiệm sửa xe")
def _(P):
    for i in range(4):
        P.torus((P.rng.uniform(-.03, .03), P.rng.uniform(-.03, .03), 0.055 + i * 0.105), 0.24, 0.052, "@rubber", "Z", 24, 8, keep=True)


@piece("Bottle_Row", "đạo cụ nhỏ", pivot="giữa đáy", note="Sáu chai thủy tinh không nhãn, dùng với két Crate_Bottle")
def _(P):
    for i in range(6):
        P.lathe([(0.03, 0), (0.033, 0.01), (0.033, 0.15), (0.014, 0.21), (0.013, 0.26), (0.015, 0.265)], ("@plastic_green", "@metal_black")[i % 2] if i % 3 else "@glass", (-0.2 + i * 0.08, P.rng.uniform(-.02, .02), 0), 9)


@piece("Radio_Field", "đạo cụ nhỏ", pivot="giữa đáy, mặt điều khiển phía trước", note="Bộ đàm dã chiến tự dựng, không nhãn. Vạch màu tương tác là vật thể riêng của EnvLevelArt")
def _(P):
    P.box((0, 0, 0.15), (0.44, 0.28, 0.28), "@paint_grey", 0.018, keep=True)
    P.box((0, -0.143, 0.15), (0.40, 0.012, 0.24), "@metal_black", 0.004)
    for i in range(6):
        P.box((-0.11, -0.152, 0.10 + i * 0.022), (0.14, 0.008, 0.009), "@metal_galvanised")
    P.box((0.09, -0.151, 0.215), (0.13, 0.008, 0.045), "@glass")
    for x, z, r in ((0.04, 0.1, 0.022), (0.1, 0.1, 0.022), (0.16, 0.1, 0.022), (0.17, 0.165, 0.013)):
        P.cyl((x, -0.145, z), (x, -0.172, z), r, "@metal_galvanised", seg=12)
    P.tube([(-0.17, 0.02, 0.29), (-0.17, 0.02, 0.34), (0.17, 0.02, 0.34), (0.17, 0.02, 0.29)], 0.011, "@metal_iron", seg=6)
    P.cyl((0.18, 0.09, 0.28), (0.22, 0.1, 1.0), 0.004, "@metal_galvanised", seg=6, keep=True)
    P.box((-0.33, 0.02, 0.028), (0.075, 0.2, 0.05), "@metal_black", 0.02, keep=True)
    P.tube([(-0.3, -0.05, 0.03), (-0.27, -0.14, 0.015), (-0.23, -0.2, 0.02), (-0.18, -0.17, 0.06), (-0.17, -0.145, 0.07)], 0.006, "@cable", seg=5)
