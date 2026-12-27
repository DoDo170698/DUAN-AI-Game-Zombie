"""Props of the grocery (K01, safe room). Own geometry, own labels.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\stage_k01.py -- [filter ...]
Output: .tmp/asset-work/stage/k01/MS_Env_K01_*.fbx and k01.json. Goods and glass are files of their own: goods are lit by
probes (no lightmap), frames have a clean second UV layer.
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import stage_lib as S
from stage_lib import piece, fill, front, face, carton, bag, tin, bottle, goods, V, at, rot, KINDS, OUT

BAKED = dict(lightmap=True)
STEEL, WHITE, GAL = "@paint_cream", "@paint_white", "@metal_galvanised"


# --- wall shelf, 4 x 0.8 x 2.4 -------------------------------------------------------------------
# Rows: height of the board, its front line (y), clear height above it.
ROWS = [(0.14, -0.78, 0.42), (0.62, -0.52, 0.34), (1.02, -0.5, 0.32), (1.40, -0.5, 0.31), (1.77, -0.5, 0.3)]


def shelf_frame(P):
    for i in range(4):
        P.box((-1.485 + i * 0.99, -0.04, 1.13), (0.985, 0.016, 2.1), STEEL, keep=True, drop=("+y",))
    P.box((0, -0.4, 0.06), (3.96, 0.72, 0.12), STEEL, keep=True, drop=("-z",))
    for i in range(5):
        x = -1.98 + i * 0.99
        P.box((x, -0.06, 1.12), (0.035, 0.05, 2.24), GAL, keep=True)
        for z, y, _ in ROWS[1:]:
            P.ring_surface([[V(x + t, -0.05, z - 0.02), V(x + t, y + 0.03, z - 0.02), V(x + t, y + 0.03, z - 0.035), V(x + t, -0.05, z - 0.09)] for t in (0.006, -0.006)], GAL) if P.lod < 2 else None
    for z, y, _ in ROWS:
        for i in range(4):
            P.box((-1.485 + i * 0.99, y / 2 - 0.01, z - 0.01), (0.985, -y - 0.02, 0.02), STEEL, keep=True, drop=("+y",))
            P.box((-1.485 + i * 0.99, y - 0.002, z + 0.004), (0.985, 0.012, 0.05), WHITE, keep=True, drop=("+y",))
    for i in range(4):
        P.box((-1.485 + i * 0.99, -0.26, 2.19), (0.985, 0.5, 0.018), STEEL, keep=True); P.box((-1.485 + i * 0.99, -0.515, 2.24), (0.985, 0.014, 0.1), "@paint_teal", 0.003, keep=True)
    P.col((0, -0.4, 1.2), (4, 0.8, 2.4))


PLANS = {
    "A": [[("rice_bag", 1.2), ("carton_a", 1.6), ("tissue", 1.1), ("carton_c", 0.9)],
          [("powder_a", 1.0), ("powder_b", 0.7), (None, 1.1), ("dish", 0.5), ("shampoo_a", 0.4), ("shampoo_b", 0.4)],
          [("oil", 0.9), ("fish_a", 1.0), ("fish_b", 0.8), ("soy", 0.7), ("milk_a", 0.6)],
          [("noodle_a", 1.3), ("noodle_b", 1.0), ("noodle_c", 0.9), ("noodle_d", 0.8)],
          [("biscuit_a", 1.2), ("tea_box", 0.6), ("snack_b", 1.0), ("snack_a", 1.2)]],
    "B": [[("carton_c", 1.3), ("rice_bag", 0.9), ("tissue", 1.4), ("carton_a", 0.5)],
          [("snack_c", 0.7), ("snack_d", 1.1), ("snack_a", 0.8), ("snack_b", 0.9), (None, 0.5)],
          [("sugar", 0.5), (None, 1.2), ("salt", 0.6), ("msg", 0.6), ("coffee", 0.8), ("tea_box", 0.3)],
          [("noodle_d", 1.0), ("milk_b", 0.9), ("sardine", 0.8), ("noodle_a", 1.3)],
          [("coil", 0.8), ("toothpaste", 0.8), ("soap", 0.7), ("biscuit_b", 1.1), ("biscuit_a", 0.7)]],
}


def shelf_goods(plan):
    def build(P):
        for (z, y, room), row in zip(ROWS, PLANS[plan]):
            fill(P, row, -1.93, 1.93, y + 0.03, z, room)
        # Tags on the front lip.
        for k, (z, y, _) in enumerate(ROWS):
            for i in range(11):
                x = -1.8 + i * 0.36 + P.rng.uniform(-.05, .05); t = P.rng.randrange(4)
                if P.lod < 2 and P.rng.random() < 0.75:
                    front(P, "tag_%d" % t, x - 0.04, x + 0.04, z - 0.017, z + 0.026, y - 0.0095)
        # What fell down.
        for x, kind, yaw in ((-1.2, "noodle_a", 25), (0.7, "milk_a", 0)):
            with P.placed(at(x, -0.5, 2.2, rot(-90 if kind[0] == "n" else 0, 0, yaw))):
                goods(P, kind)
        for x, k in ((-1.45, "carton_a"), (-0.98, "carton_c"), (0.15, "carton_a"), (1.35, "carton_c")):
            with P.placed(at(x, -0.44, 2.2, rot(0, 0, P.rng.uniform(-7, 7)), (0.95, 1, 0.72))):
                goods(P, k)
    return build


def centred(fn, back):
    """Moves a builder that starts at the wall so that its origin is the middle of its foot."""
    def f(P):
        with P.placed(at(0, back, 0)):
            fn(P)
        P.colliders = [((c[0], c[1] + back, c[2]), s) for c, s in P.colliders]
    return f


for _k in "AB":
    @piece("K01_Shelf_Wall_" + _k, pivot="giữa chân; lưng ở -0,4 m", note="Kệ sắt treo tường 4 x 0,8 x 2,4 m; hàng là tệp riêng, đặt cùng gốc")
    def _(k=_k):
        return {"": (centred(shelf_frame, 0.4), BAKED), "_Goods": centred(shelf_goods(k), 0.4)}


# --- low island, 2 x 0.8 x 1.3, goods on both sides ----------------------------------------------
ISLE = [(0.12, 0.4, 0.4), (0.56, 0.3, 0.33), (0.94, 0.26, 0.3)]


def island_frame(P):
    P.box((0, 0, 0.05), (1.96, 0.74, 0.1), STEEL, keep=True, drop=("-z",)); P.box((0, 0, 0.7), (1.96, 0.02, 1.18), STEEL, keep=True)
    for s in (-1, 1):
        P.box((s * 0.98, 0, 0.65), (0.035, 0.05, 1.3), GAL, keep=True)
        for z, y, _ in ISLE:
            P.box((0, s * y / 2, z - 0.01), (1.95, y, 0.02), STEEL, keep=True); P.box((0, s * (y - 0.002), z + 0.004), (1.95, 0.012, 0.05), WHITE, keep=True)
    P.col((0, 0, 0.65), (2, 0.8, 1.3))


def island_goods(P):
    rows = [[("carton_c", 0.8), ("rice_bag", 0.7), ("tissue", 0.7)], [("snack_a", 0.6), (None, 0.6), ("snack_d", 0.6)], [("noodle_c", 0.8), ("noodle_b", 0.8), ("coil", 0.4)]]
    back = [[("tissue", 0.7), ("carton_a", 0.9)], [("powder_b", 0.7), ("dish", 0.4), ("shampoo_b", 0.5)], [("biscuit_b", 0.7), ("sardine", 0.5), ("milk_b", 0.6)]]
    for yaw, plan in ((0, rows), (180, back)):
        with P.placed(rot(0, 0, yaw)):
            for (z, y, room), row in zip(ISLE, plan):
                fill(P, row, -0.94, 0.94, -y + 0.02, z, room)
    for x, y, k, yaw in ((-0.6, -0.1, "biscuit_a", 12), (0.55, -0.08, "tea_box", -20), (0.35, -0.05, "tea_box", 8)):
        with P.placed(at(x, y, 1.292, rot(0, 0, yaw))):
            goods(P, k, True)


@piece("K01_Shelf_Island", pivot="giữa chân", note="Kệ thấp hai mặt 2 x 0,8 x 1,3 m, nhìn qua được")
def _():
    return {"": (lambda P: (island_frame(P), P.box((0, 0, 1.28), (1.96, 0.3, 0.02), STEEL, keep=True)), BAKED), "_Goods": island_goods}


# --- drinks cooler, 0.8 x 0.7 x 1.9 --------------------------------------------------------------
def cooler_body(P):
    W, D, H, t = 0.8, 0.66, 1.9, 0.045
    for s in (-1, 1):
        P.box((s * (W / 2 - t / 2), -D / 2, 1.0), (t, D, 1.72), WHITE, 0.006, keep=True)
    P.box((0, -t / 2, 1.0), (W - 2 * t, t, 1.72), WHITE, keep=True); P.box((0, -D / 2, 0.24), (W, D, 0.2), WHITE, 0.006, keep=True); P.box((0, -D / 2, 1.77), (W, D, 0.26), WHITE, 0.008, keep=True)
    P.box((0, -D / 2 + 0.03, 0.07), (W - 0.06, D - 0.1, 0.14), "@plastic_black", keep=True)
    for i in range(5):
        P.box((0, -D - 0.002, 0.18 + i * 0.03), (0.62, 0.006, 0.012), "@plastic_black", keep=P.lod == 0)
    for i in range(4):                                   # wire shelves
        z = 0.355 + i * 0.32
        P.box((0, -D / 2, z - 0.006), (W - 2 * t, D - 0.12, 0.008), GAL, keep=True)
    y = -D - 0.022                                       # door frame
    for s in (-1, 1):
        P.box((s * (W / 2 - 0.035), y, 0.99), (0.06, 0.04, 1.28), "@plastic_black", 0.006, keep=True); P.box((0, y, 0.99 + s * 0.61), (W - 0.1, 0.04, 0.06), "@plastic_black", 0.006, keep=True)
    P.box((-0.33, y - 0.035, 1.05), (0.022, 0.03, 0.4), "@metal_aluminium", 0.006, keep=True)
    P.col((0, -0.35, 0.95), (0.8, 0.7, 1.9))


def cooler_light(P):
    front(P, "header", -0.385, 0.385, 1.665, 1.875, -0.664, (0.0, 0.03, 1, 0.97), "K01Glow")
    front(P, "wall_glow", -0.352, 0.352, 0.36, 1.62, -0.048, mat="K01Glow")
    P.quad([(-0.3, -0.52, 1.632), (0.3, -0.52, 1.632), (0.3, -0.56, 1.632), (-0.3, -0.56, 1.632)][::-1], "K01Glow", S.uv_rect("wall_glow"))


def cooler_goods(P):
    plan = [[("water", 0.3), ("tea", 0.3)], [("cola", 0.3), ("orange", 0.3)], [("energy", 0.35), ("can_coffee", 0.25)], [("can_soda", 0.3), ("can_beer", 0.3)]]
    for i, row in enumerate(plan):
        for depth, gap in ((-0.6, 0.22), (-0.46, 0.06)) if P.lod == 0 else ((-0.58, 0.1),):
            fill(P, row, -0.34, 0.34, depth, 0.355 + i * 0.32, 0.27, gap)


@piece("K01_Cooler", pivot="giữa chân; lưng ở -0,35 m", note="Tủ mát 0,8 x 0,7 x 1,9 m. _Light là mặt phát sáng (bảng tên và vách trong); tắt điện thì đổi vật liệu sang M_Env_K01")
def _():
    glass = lambda P: P.quad([(-0.34, -0.675, 0.4), (0.34, -0.675, 0.4), (0.34, -0.675, 1.58), (-0.34, -0.675, 1.58)], "GlassClear", [(0, 0), (1, 0), (1, 1), (0, 1)])
    return {"": (centred(cooler_body, 0.35), BAKED), "_Light": centred(cooler_light, 0.35), "_Goods": centred(cooler_goods, 0.35), "_Glass": centred(glass, 0.35)}


# --- counter, 2 x 1 x 0.8, seamless side by side -------------------------------------------------
def counter_frame(P):
    X, Y = 1.0, 0.5
    for x in (-X + 0.02, X - 0.02):
        for y in (-Y + 0.02, Y - 0.02):
            P.box((x, y, 0.4), (0.04, 0.04, 0.76), "@wood_dark", 0.004, keep=True)
    for z, h in ((0.1, 0.06), (0.745, 0.05)):
        for y in (-Y + 0.018, Y - 0.018):
            P.box((0, y, z), (2 - 0.08, 0.034, h), "@wood_dark", 0.004, keep=True)
        for x in (-X + 0.018, X - 0.018):
            P.box((x, 0, z), (0.034, 1 - 0.08, h), "@wood_dark", keep=True)
    P.box((0, -Y + 0.02, 0.42), (0.036, 0.036, 0.6), "@wood_dark", keep=True)
    P.box((0, 0, 0.13), (1.93, 0.93, 0.016), "@wood_light", keep=True); P.box((0, 0.13, 0.44), (1.93, 0.62, 0.014), "@wood_light", keep=True)
    for s in (-1, 1):                                   # back: two sliding plywood doors
        P.box((s * 0.48, Y - 0.03 - 0.012 * s, 0.42), (0.98, 0.012, 0.6), "@plywood", keep=True)
    # Wooden half of the top (seller's side); the buyer's side is glass, flush at 0.8.
    P.box((0, 0.3, 0.785), (2.0, 0.4, 0.03), "@wood_light", 0.003, keep=True); P.box((0, -0.485, 0.785), (2.0, 0.03, 0.03), "@metal_aluminium", 0.002, keep=True)
    P.col((0, 0, 0.4), (2, 1, 0.8))


def counter_goods(P):
    fill(P, [("snack_d", 0.4), ("coffee", 0.4), ("biscuit_b", 0.7), ("tea_box", 0.35)], -0.94, 0.94, -0.42, 0.14, 0.28, 0.2, lying=False)
    fill(P, [("coil", 0.45), ("soap", 0.35), ("toothpaste", 0.6), ("can_coffee", 0.3), ("milk_a", 0.35)], -0.94, 0.94, -0.16, 0.45, 0.25, 0.2, lying=False)
    # Sweets lying in trays right under the glass.
    for i in range(6):
        x = -0.8 + i * 0.32
        if P.lod == 0:
            P.box((x, 0.0, 0.625), (0.29, 0.3, 0.012), "@plastic_white", keep=True)
        for k in range((9, 4, 0)[P.lod]):
            with P.placed(at(x + (k % 3 - 1) * 0.085, -0.1 + (k // 3) * 0.095, 0.634 + 0.004 * (k % 2), rot(-90, 0, P.rng.uniform(-30, 30)))):
                bag(P, "sachet_" + "defdef"[i], 0.075, 0.095, 0.015)


def counter_glass(P):
    q = [(0, 0), (1, 0), (1, 1), (0, 1)]
    P.quad([(-1, -0.47, 0.799), (1, -0.47, 0.799), (1, 0.1, 0.799), (-1, 0.1, 0.799)], "GlassClear", q)
    P.quad([(-0.96, -0.485, 0.13), (0.96, -0.485, 0.13), (0.96, -0.485, 0.72), (-0.96, -0.485, 0.72)], "GlassClear", q)


@piece("K01_Counter", pivot="giữa chân; mặt trước (khách) là +Z", note="Tủ kính quầy 2 x 1 x 0,8 m, hai cái ghép cạnh nhau khít; mặt trên phẳng ở 0,80")
def _():
    return {"": (counter_frame, BAKED), "_Goods": counter_goods, "_Glass": counter_glass}


# --- roller door ---------------------------------------------------------------------------------
def shutter_leaf(P):
    n, h = (30, 30, 1)[P.lod], 2.3
    if P.lod == 2:
        P.box((0, 0, 1.2), (1.98, 0.03, 2.4), "MetalGrey", keep=True); return
    pr = []
    for i in range(n):
        z = 0.1 + i * h / n
        pr += [(0.012, z), (0.0, z + h / n * (0.5 if P.lod else 0.3)), (0.0, z + h / n * (0.5 if P.lod else 0.62))][: 3 if P.lod == 0 else 2]
    pr.append((0.012, 2.4))
    for side in (-1, 1):
        # Front skin and back skin; each slat is a shallow wave.
        rows = [[V(-0.99, side * (0.004 + b), z), V(0.99, side * (0.004 + b), z)] for b, z in pr]
        for a, b in zip(rows, rows[1:]):
            q = [a[0], a[1], b[1], b[0]]
            P.quad(q if side < 0 else [q[1], q[0], q[3], q[2]], "MetalGrey")
    P.box((0, 0, 0.05), (1.98, 0.05, 0.1), GAL, 0.006, keep=True); P.box((0, 0, 0.008), (1.96, 0.04, 0.016), "@rubber", keep=True)
    for s in (-1, 1):
        P.box((s * 0.6, -0.035, 0.2), (0.16, 0.02, 0.05), "@metal_iron", 0.004); P.box((s * 0.6, 0.035, 0.2), (0.16, 0.02, 0.05), "@metal_iron", 0.004)
    P.box((0, 0.036, 0.12), (0.1, 0.03, 0.12), "@metal_brass", 0.005)
    P.col((0, 0, 1.2), (2, 0.1, 2.4))


def shutter_frame(P):
    for s in (-1, 1):                                   # guide rails, open towards the leaf
        x = s * 1.0
        P.box((x + s * 0.028, 0, 1.2), (0.012, 0.12, 2.4), GAL, keep=True)
        for y in (-0.055, 0.055):
            P.box((x, y, 1.2), (0.06, 0.012, 2.4), GAL, keep=True)
    # Drum box on the room side, above the opening.
    P.box((0, 0, 2.52), (2.14, 0.14, 0.24), "@paint_grey", 0.006, keep=True)
    for i in range(4):
        P.box((-0.8 + i * 0.533, -0.072, 2.52), (0.012, 0.006, 0.22), GAL)
    P.lathe([(0.055, 0), (0.06, 0.012), (0.045, 0.02), (0.06, 0.03), (0.055, 0.042)], "@metal_iron", (-1.1, 0.105, 2.5), 10, rot(90, 0, 0), keep=True)


def shutter_chain(P):
    """Hangs on the inner side (+Y of Blender, -Z of Unity), left of the opening seen from inside."""
    for x, z0 in ((-1.13, 1.0), (-1.07, 1.03)):
        n = (46, 14, 5)[P.lod]
        for i in range(n):
            z = z0 + (2.47 - z0) * (i + 0.5) / n
            if P.lod == 0:
                a = 0 if i % 2 else 90
                with P.placed(at(x, 0.09, z, rot(0, 0, a))):
                    P.ring_surface([[V(sx * 0.0095, sy * 0.0028, sz * 0.022) for sx, sz in ((-1, -0.7), (0, -1), (1, -0.7), (1, 0.7), (0, 1), (-1, 0.7))] for sy in (-1, 1)], "@metal_iron")
            else:
                P.box((x, 0.09, z), (0.014, 0.014, (2.47 - z0) / n), "@metal_iron", keep=True, drop=("-z", "+z"))
    P.tube([(-1.13, 0.09, 1.0), (-1.12, 0.09, 0.96), (-1.1, 0.09, 0.945), (-1.08, 0.09, 0.965), (-1.07, 0.09, 1.03)], 0.007, "@metal_iron", 5, keep=True)


@piece("K01_RollerDoor", pivot="giữa chân cửa, tâm bề dày", note="Lối cửa 2,0 x 2,4 m, dày 0,14 m. _Leaf trượt lên 2,4 m; ray và hộp cuốn đứng yên. Dây xích ở phía trong phòng (-Z)")
def _():
    return {"_Frame": (shutter_frame, BAKED), "_Leaf": shutter_leaf, "_Chain": shutter_chain}


# --- route sign: cardboard, blank for the game's own text ---------------------------------------
def route_sign(P):
    with P.placed(at(0, 0, 0, rot(-12, 0, 0))):
        front(P, "cardboard", -0.26, 0.26, 0, 0.36, 0)
        face(P, [(0.26, 0.006, 0), (-0.26, 0.006, 0), (-0.26, 0.006, 0.36), (0.26, 0.006, 0.36)], "kraft")
        for a, b in (((-0.26, 0.006), (-0.26, 0)), ((0.26, 0), (0.26, 0.006))):
            face(P, [(*a, 0), (*b, 0), (*b, 0.36), (*a, 0.36)], "kraft", (0, 0, .2, 1))
        face(P, [(-0.26, 0, 0.36), (0.26, 0, 0.36), (0.26, 0.006, 0.36), (-0.26, 0.006, 0.36)], "kraft", (0, 0, 1, .1))
    # Prop behind: a folded strip.
    for s in (-1, 1):
        face(P, [(s * 0.05 + 0.03, 0.075, 0.23), (s * 0.05 - 0.03, 0.075, 0.23), (s * 0.05 - 0.03, 0.15, 0), (s * 0.05 + 0.03, 0.15, 0)][::-1 if s > 2 else 1], "kraft")
        face(P, [(s * 0.05 - 0.03, 0.074, 0.23), (s * 0.05 + 0.03, 0.074, 0.23), (s * 0.05 + 0.03, 0.149, 0), (s * 0.05 - 0.03, 0.149, 0)][::-1], "kraft")


@piece("K01_RouteSign", pivot="giữa chân", note="Bìa đứng 0,52 x 0,36 m ngả sau 12 độ, mặt trước để trống và phẳng cho chữ của giao diện; mặt chữ bắt đầu từ y = 0, z = 0")
def _():
    return {"": (route_sign, dict(lods=1))}


# --- breaker for the hold point -----------------------------------------------------------------
@piece("K01_Breaker", pivot="lưng trên tường, tâm trục cần gạt; đặt cao 1,2 m", note="_Lever quay quanh trục X tại gốc của nó: 0 độ là hướng lên (ngắt), +130 độ là gạt xuống (đóng). _Lamp là vật liệu riêng để đổi màu")
def _():
    def box(P):
        P.box((0, -0.06, 0.02), (0.3, 0.12, 0.42), "@paint_grey", 0.012, keep=True); P.box((0, -0.125, 0.02), (0.27, 0.014, 0.39), "@paint_grey", 0.006, keep=True)
        P.box((0.04, -0.134, 0.0), (0.045, 0.006, 0.2), "@plastic_black", keep=True)
        front(P, "breaker", -0.13, 0.13, -0.165, -0.095 + 0.03, -0.1335)
        P.cyl((-0.08, -0.13, 0.17), (-0.08, -0.14, 0.17), 0.021, "@metal_chrome", seg=10, keep=True)
        for s in (-1, 1):
            P.cyl((0.04 + s * 0.035, -0.13, 0), (0.04 + s * 0.035, -0.17, 0), 0.012, "@metal_iron", seg=8)
        P.cyl((0.07, -0.05, 0.22), (0.07, -0.05, 1.5), 0.013, GAL, seg=8, keep=True); P.cyl((-0.07, -0.05, 0.22), (-0.07, -0.05, 1.5), 0.013, GAL, seg=8, keep=True)
        P.box((0, -0.04, 0.8), (0.2, 0.03, 0.03), "@metal_iron")
    def lever(P):
        P.cyl((-0.05, 0, 0), (0.05, 0, 0), 0.013, "@metal_iron", seg=10, keep=True); P.box((0, -0.03, 0.06), (0.026, 0.022, 0.15), "@metal_iron", 0.004, r=rot(24, 0, 0), keep=True)
        P.lathe([(0.016, 0), (0.02, 0.01), (0.021, 0.08), (0.014, 0.095)], "@plastic_red", (0, -0.055, 0.115), 10, rot(24, 0, 0), keep=True)
    return {"": (box, BAKED), "_Lever": (lever, dict(offset=(0.04, -0.15, 0))), "_Lamp": (lambda P: P.lathe([(0.016, 0), (0.015, 0.012), (0.006, 0.019)], "GlowRed", (0, 0, 0), 10, rot(90, 0, 0), keep=True), dict(offset=(-0.08, -0.14, 0.17)))}


# --- small things --------------------------------------------------------------------------------
@piece("K01_Medicine", pivot="giữa lưng, trên mặt tường; tâm tủ, đặt cao 1,5 m", note="Tủ thuốc treo tường 0,46 x 0,16 x 0,58 m")
def _():
    def f(P):
        P.box((0, -0.075, 0), (0.46, 0.15, 0.58), WHITE, 0.006, keep=True)
        front(P, "medicine", -0.222, 0.222, -0.282, 0.282, -0.1535); P.box((0, -0.1515, 0), (0.45, 0.003, 0.57), WHITE, keep=True)
        P.cyl((0.19, -0.153, -0.03), (0.19, -0.172, -0.03), 0.01, "@metal_chrome", seg=8, keep=P.lod == 0)
        for z in (-0.2, 0.2):
            P.cyl((-0.229, -0.153, z - 0.03), (-0.229, -0.153, z + 0.03), 0.006, "@metal_iron", seg=6)
        with P.placed(at(-0.12, -0.13, 0.29)):
            goods(P, "coil", True)
        with P.placed(at(0.08, -0.12, 0.29)):
            tin(P, "milk_b", 0.085, 0.036, True)
    return {"": f}


def open_carton(P, rect, w, h, d):
    a = w / 2
    for y, s in ((-d / 2, 1), (d / 2, -1)):
        q = [(-a, y, 0), (a, y, 0), (a, y, h), (-a, y, h)]
        face(P, q if s > 0 else [q[1], q[0], q[3], q[2]], rect)
        y2 = y + s * 0.006; q = [(-a, y2, 0.01), (a, y2, 0.01), (a, y2, h), (-a, y2, h)]
        face(P, [q[1], q[0], q[3], q[2]] if s > 0 else q, "kraft")
    for x in (-a, a):
        q = [(x, -d / 2, 0), (x, d / 2, 0), (x, d / 2, h), (x, -d / 2, h)]
        face(P, q if x > 0 else [q[1], q[0], q[3], q[2]], "kraft")
        x2 = x * 0.985; q = [(x2, -d / 2, 0), (x2, d / 2, 0), (x2, d / 2, h), (x2, -d / 2, h)]
        face(P, [q[1], q[0], q[3], q[2]] if x > 0 else q, "kraft")
    face(P, [(-a, -d / 2, 0.012), (a, -d / 2, 0.012), (a, d / 2, 0.012), (-a, d / 2, 0.012)], "dark")


@piece("K01_AmmoCarton", pivot="giữa đáy; hộp đạn của game đặt ở y = 0,20 (mặt lót), rộng tối đa 0,3 m", note="Thùng mì mở nắp 0,46 x 0,3 x 0,34, bên trong lót gói mì, chừa chỗ cho hộp đạn 0,3 m")
def _():
    def f(P):
        w, h, d = 0.46, 0.28, 0.34
        open_carton(P, "carton_a", w, h, d)
        for s, tilt in ((-1, 122), (1, 105)):           # long flaps, folded outwards
            with P.placed(at(0, s * d / 2, h, rot(-s * (180 - tilt), 0, 0))):
                P.box((0, 0, 0.075), (w, 0.005, 0.15), "@cardboard", keep=True)
        for s in (-1, 1):
            with P.placed(at(s * w / 2, 0, h, rot(0, s * 68, 0))):
                P.box((0, 0, 0.06), (0.005, d, 0.12), "@cardboard", keep=True)
        for i in range(6):
            with P.placed(at(-0.14 + 0.14 * (i % 3), -0.02 + 0.13 * (i // 3) - 0.05, 0.155 + 0.004 * i, rot(-90, 0, P.rng.uniform(-15, 15)))):
                bag(P, "noodle_a", 0.165, 0.115, 0.045)
    return {"": f}


def sachets(rects, n, back=True):
    """A card roll of sachets, 2 m long, hanging; origin at the nail."""
    def f(P):
        z, w = -0.05, 0.078
        P.tube([(0, 0, 0), (0, -0.012, -0.03), (0, -0.01, -0.05)], 0.0025, "@metal_iron", 4, keep=P.lod == 0)
        x = lambda t: 0.012 * math.sin(t * 5.0)
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            h = 1.95 / n
            y0, y1 = -0.012 - 0.012 * math.sin(t0 * 6), -0.012 - 0.012 * math.sin(t1 * 6)
            a, b = z - i * h, z - (i + 1) * h + 0.003
            q = [(x(t1) - w / 2, y1, b), (x(t1) + w / 2, y1, b), (x(t0) + w / 2, y0, a), (x(t0) - w / 2, y0, a)]
            r = rects[(i // max(1, n // len(rects))) % len(rects)] if len(rects) > 1 else rects[0]
            if P.lod == 0:
                m = [tuple((q[0][k] + q[2][k]) / 2 - (0.011 if k == 1 else 0) for k in range(3))]
                U = S.uv_rect(r); c = ((U[0][0] + U[1][0]) / 2, (U[0][1] + U[3][1]) / 2)
                P._emit(q + m, [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]], [[U[0], U[1], c], [U[1], U[2], c], [U[2], U[3], c], [U[3], U[0], c]], "K01")
            else:
                face(P, q, r)
            if back:
                face(P, [q[1], q[0], q[3], q[2]], r)
    return f


for _n, _r, _c in (("A", ["sachet_b"], 15), ("B", ["sachet_a"], 15), ("C", ["sachet_c"], 15), ("D", ["sachet_d", "sachet_e", "sachet_f"], 15)):
    @piece("K01_Sachets_" + _n, pivot="móc treo ở đỉnh; dây rủ xuống 2 m, nhìn được hai mặt")
    def _(r=_r, c=_c):
        return {"": (sachets(r, c), dict(lods=2))}


@piece("K01_Sachet_Rail", pivot="giữa thanh treo; đặt cao 2,3 đến 2,5 m", note="Thanh sắt 1,2 m treo sẵn chín dây gói dài ngắn khác nhau, một lần vẽ")
def _():
    def f(P):
        P.cyl((-0.6, 0, 0), (0.6, 0, 0), 0.008, GAL, seg=6, keep=True)
        for s in (-1, 1):
            P.tube([(s * 0.5, 0, 0), (s * 0.5, 0, 0.35)], 0.003, "@metal_iron", 4, keep=True)
        for i in range(9):
            r, n = "abcdefabc"[i], (7, 9, 6, 10, 8, 5, 9, 7, 8)[i]
            with P.placed(at(-0.52 + i * 0.13, 0, 0, rot(0, 0, P.rng.uniform(-14, 14)), (1, 1, n / 15))):
                sachets(["sachet_" + r], n)(P)
    return {"": f}


@piece("K01_Scale", pivot="giữa đáy", note="Cân đồng hồ 10 kg, 0,3 x 0,28 x 0,42 m")
def _():
    def f(P):
        P.box((0, 0, 0.015), (0.26, 0.24, 0.03), "@paint_teal", 0.008, keep=True)
        P.loft([(-0.1, 0, 0.17, 0.08, 0.14, 5), (0.1, 0, 0.17, 0.08, 0.14, 5)], "@paint_teal", 16)
        P.cyl((0, -0.079, 0.185), (0, -0.095, 0.185), 0.108, "@metal_chrome", seg=20, keep=True)
        n = P.seg(20, 8); r = S.uv_rect("dial_scale"); cx, cy, ru, rv = (r[0][0] + r[1][0]) / 2, (r[0][1] + r[3][1]) / 2, (r[1][0] - r[0][0]) / 2, (r[3][1] - r[0][1]) / 2
        a = [2 * math.pi * k / n for k in range(n)]
        P._emit([(0.1 * math.cos(t), -0.0965, 0.185 + 0.1 * math.sin(t)) for t in a], [list(range(n))], [[(cx + ru * .98 * math.cos(t), cy + rv * .98 * math.sin(t)) for t in a]], "K01")
        P.box((0.012, -0.099, 0.225), (0.005, 0.002, 0.085), "@plastic_red", r=rot(0, 16, 0), keep=True)
        P.cyl((0, 0, 0.3), (0, 0, 0.35), 0.035, "@paint_teal", seg=10, keep=True)
        P.lathe([(0.05, 0), (0.12, 0.008), (0.16, 0.04), (0.165, 0.042), (0.12, 0.014)], "@metal_stainless", (0, 0, 0.35), 20, keep=True)
    return {"": f}


@piece("K01_Hammock", pivot="giữa đáy", note="Võng xếp khung sắt 2,1 x 0,75 x 1,05 m. Chừa lối đi 1,6 m bên cạnh; không nên cho va chạm")
def _():
    def f(P):
        for s in (-1, 1):
            for y in (-1, 1):
                P.tube([(s * 1.0, y * 0.36, 0.015), (s * 0.86, y * 0.12, 0.6), (s * 0.95, 0.0, 1.0)], 0.014, "@paint_blue", 6, keep=True)
            P.cyl((s * 1.0, -0.36, 0.015), (s * 1.0, 0.36, 0.015), 0.014, "@paint_blue", seg=6, keep=True)
            P.torus((s * 0.93, 0, 0.98), 0.028, 0.006, "@metal_iron", "Y", 10, 4, keep=P.lod == 0)
        for y in (-1, 1):
            P.cyl((-0.93, y * 0.24, 0.3), (0.93, y * 0.24, 0.3), 0.011, "@paint_blue", seg=6, keep=True)
        def cloth(u, v):
            x = -0.84 + 1.68 * u; w = 0.05 + 0.33 * math.sin(math.pi * u) ** 0.6; k = (v - 0.5) * 2
            return V(x, k * w, 0.94 - 0.46 * math.sin(math.pi * u) ** 0.8 + 0.16 * abs(k) ** 1.7 * math.sin(math.pi * u) + 0.008 * math.sin(u * 40 + v * 9))
        for a, b, m in ((0, .16, "@cloth_green"), (.16, .24, "@cloth_yellow"), (.24, .44, "@cloth_green"), (.44, .56, "@cloth_yellow"), (.56, .76, "@cloth_green"), (.76, .84, "@cloth_yellow"), (.84, 1, "@cloth_green")):
            P.grid(lambda u, v, a=a, b=b: cloth(u, a + (b - a) * v), 22, 1, m, both=True)
        for s in (-1, 1):
            for k in range(5):
                P.cyl((s * 0.93, 0, 0.97), (s * 0.83, (k - 2) * 0.022, 0.93), 0.003, "@cloth_white", seg=3, keep=P.lod == 0)
        P.loft([(-0.6, 0, 0.71, 0.13, 0.03, 2.4), (-0.52, 0, 0.7, 0.16, 0.055, 2.4), (-0.38, 0, 0.64, 0.16, 0.05, 2.4), (-0.32, 0, 0.61, 0.13, 0.02, 2.4)], "@cloth_red", 10)
    return {"": f}


@piece("K01_PriceBoard", pivot="giữa lưng, trên mặt tường; đặt cao 1,6 m", note="Bảng giá phấn 0,6 x 0,8 m")
def _():
    def f(P):
        P.box((0, -0.012, 0), (0.6, 0.024, 0.8), "@wood_light", 0.004, keep=True); front(P, "prices", -0.295, 0.295, -0.395, 0.395, -0.0255); P.box((0, -0.04, -0.405), (0.3, 0.05, 0.012), "@wood_light")
    return {"": (f, dict(lods=1))}


for _n, _r in (("K01_Card_NoCredit", "no_credit"), ("K01_Card_TakeFree", "take_free")):
    @piece(_n, pivot="giữa lưng, trên mặt tường hoặc cạnh kệ", note="Bìa viết tay 0,42 x 0,25 m treo dây")
    def _(r=_r):
        def f(P):
            front(P, r, -0.21, 0.21, -0.125, 0.125, -0.01); face(P, [(0.21, -0.006, -0.125), (-0.21, -0.006, -0.125), (-0.21, -0.006, 0.125), (0.21, -0.006, 0.125)], "kraft")
            P.tube([(-0.16, -0.008, 0.12), (0, -0.004, 0.2), (0.16, -0.008, 0.12)], 0.002, "@cable", 3, keep=True)
        return {"": (f, dict(lods=1))}


@piece("K01_Fan_Wall", pivot="giữa đế, trên mặt tường; đặt cao 2,1 m", note="Quạt treo tường; _Blades quay quanh trục Z của nó")
def _():
    def body(P):
        P.box((0, -0.02, 0), (0.12, 0.04, 0.18), "@plastic_white", 0.01, keep=True); P.tube([(0, -0.04, 0), (0, -0.12, 0.01), (0, -0.16, 0.06)], 0.018, "@plastic_white", 8, keep=True)
        with P.placed(at(0, -0.2, 0.09, rot(14, 0, 0))):
            P.lathe([(0.05, -0.05), (0.07, -0.03), (0.07, 0.07), (0.045, 0.1)], "@plastic_white", (0, 0, 0), 12, rot(90, 0, 0), keep=True)
            for y, R in ((-0.1, 0.2), (-0.14, 0.21), (-0.19, 0.185)):
                P.torus((0, y, 0), R, 0.004, "@metal_chrome", seg=20, ring=3, keep=True)
            P.lathe([(0.045, 0), (0.04, 0.006)], "@plastic_blue", (0, -0.197, 0), 12, rot(90, 0, 0), keep=True)
            n = (20, 12, 8)[P.lod]
            for i in range(n):
                a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a)
                P.tube([(c * 0.04, -0.198, s * 0.04), (c * 0.185, -0.186, s * 0.185), (c * 0.21, -0.14, s * 0.21), (c * 0.2, -0.1, s * 0.2), (c * 0.07, -0.085, s * 0.07)][: 5 if P.lod == 0 else 3], 0.002, "@metal_chrome", 3, keep=True)
        P.tube([(0.02, -0.06, -0.08), (0.02, -0.07, -0.4)], 0.0018, "@cloth_white", 3)
    def blades(P):
        P.lathe([(0.03, -0.02), (0.032, 0.02), (0.015, 0.035)], "@plastic_blue", (0, 0, 0), 10, rot(90, 0, 0), keep=True)
        for k in range(3):
            with P.placed(rot(0, 120 * k, 0)):
                P.grid(lambda u, v: (0.025 + 0.15 * u, -0.02 * (2 * v - 1) * (1 - 0.4 * u), (v - 0.5) * (0.05 + 0.1 * math.sin(math.pi * min(1, u * 0.8 + 0.1)))), 4, 2, "@plastic_blue", both=True)
    r = math.radians(14)
    return {"": body, "_Blades": (blades, dict(offset=(0, -0.2 - 0.14 * math.cos(r), 0.09 - 0.14 * math.sin(r))))}


@piece("K01_CalendarBloc", pivot="giữa lưng, trên mặt tường; đặt cao 1,7 m", note="Lịch bloc 0,24 x 0,34 m trên tấm bìa đỏ; tháng Mười, ngày 26")
def _():
    def f(P):
        P.box((0, -0.004, 0.02), (0.3, 0.008, 0.48), "@shrine_red", keep=True); P.box((0, -0.024, -0.02), (0.22, 0.034, 0.32), "@paper", keep=True)
        front(P, "bloc", -0.11, 0.11, -0.18, 0.14, -0.0425)
        P.grid(lambda u, v: (-0.11 + 0.22 * u, -0.044 - 0.03 * (1 - v) ** 2 * u, -0.18 + 0.05 * v + 0.012 * (1 - v) * u), 3, 3, "@paper", both=True)
    return {"": (f, dict(lods=1))}


@piece("K01_Clock", pivot="tâm, trên mặt tường; đặt cao 2,2 m", note="Đồng hồ treo tường 0,32 m, kim chết ở 10 giờ hơn")
def _():
    def f(P):
        P.lathe([(0.155, 0), (0.16, 0.02), (0.15, 0.035), (0.142, 0.03)], "@plastic_blue", (0, 0, 0), 24, rot(90, 0, 0), keep=True, caps=(True, False))
        n = P.seg(24, 10); r = S.uv_rect("dial_clock"); cx, cy, ru, rv = (r[0][0] + r[1][0]) / 2, (r[0][1] + r[3][1]) / 2, (r[1][0] - r[0][0]) / 2, (r[3][1] - r[0][1]) / 2
        a = [2 * math.pi * k / n for k in range(n)]
        P._emit([(0.148 * math.cos(t), -0.026, 0.148 * math.sin(t)) for t in a], [list(range(n))], [[(cx + ru * .96 * math.cos(t), cy + rv * .96 * math.sin(t)) for t in a]], "K01")
    return {"": f}


@piece("K01_Rice_Open", pivot="giữa đáy", note="Ba bao mở miệng (gạo, đậu, nếp) có lon sữa đong gạo và bìa giá, 1,35 x 0,5 x 0,6 m")
def _():
    def f(P):
        for i, (x, grain, h) in enumerate(((-0.44, "@rice", 0.46), (0.0, "@bean", 0.42), (0.44, "@rice", 0.44))):
            k = P.rng.uniform(-0.02, 0.02)
            P.lathe([(0.17, 0), (0.205, 0.03), (0.215, h * 0.5), (0.195, h - 0.04), (0.212, h - 0.01), (0.222, h + 0.012), (0.212, h + 0.03), (0.193, h + 0.02), (0.186, h - 0.035)], "@sack" if i != 1 else "@cloth_white", (x, k, 0), 16, keep=True, sq=0.15, caps=(False, False))
            P.lathe([(0.192, h - 0.05), (0.12, h + 0.0), (0.05, h + 0.035), (0.0, h + 0.045)], grain, (x, k, 0), 14, keep=True, caps=(False, False))
        with P.placed(at(-0.42, -0.06, 0.47, rot(28, 22, 0))):
            tin(P, "milk_a", 0.085, 0.037, True)
        for x, t, z in ((-0.5, "tag_2", 0.5), (0.04, "tag_1", 0.46), (0.5, "tag_2", 0.48)):
            with P.placed(at(x, 0.06, z, rot(-8, 0, P.rng.uniform(-12, 12)))):
                front(P, t, -0.075, 0.075, 0.04, 0.125, 0); face(P, [(0.075, 0.002, 0.04), (-0.075, 0.002, 0.04), (-0.075, 0.002, 0.125), (0.075, 0.002, 0.125)], "kraft"); P.box((0, 0.003, 0.02), (0.006, 0.004, 0.12), "@wood_light", keep=P.lod == 0)
        P.col((0, 0, 0.25), (1.35, 0.45, 0.5))
    return {"": f}


@piece("K01_Cartons", pivot="giữa đáy", note="Chồng thùng mì 1,1 x 0,4 x 1,05 m, đặt góc phòng")
def _():
    def f(P):
        for x, z, k, yaw in ((-0.3, 0, "carton_a", 3), (0.2, 0, "carton_c", -4), (-0.28, 0.265, "carton_a", -5), (0.2, 0.265, "carton_a", 6), (-0.22, 0.53, "carton_c", 9), (0.24, 0.53, "carton_c", -3), (-0.02, 0.795, "carton_a", 14)):
            with P.placed(at(x, -0.15, z, rot(0, 0, yaw), (1.12, 1.1, 1))):
                goods(P, k, True)
        P.col((-0.02, 0, 0.4), (1.0, 0.36, 0.8))
    return {"": f}


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    S.build_all(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [], os.path.join(OUT, "k01.json"))
