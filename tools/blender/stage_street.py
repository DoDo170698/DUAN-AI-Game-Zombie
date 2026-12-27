"""Props of Phố Quán (P05) and Xóm Trọ (P04). Own geometry; the pictures are from tools/art/street_labels.py.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\stage_street.py -- [filter ...]
Output: .tmp/asset-work/stage/street/MS_Env_St_*.fbx and street.json.
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import env_lib as L
import stage_lib as S
from stage_lib import piece, front, face, turned, V, at, rot

S.use("street", "Street")
BAKED = dict(lightmap=True)
INOX, IRON, GAL, RED, BLUE = "@metal_stainless", "@metal_iron", "@metal_galvanised", "@plastic_red", "@plastic_blue"


def bar(P, a, b, r, mat, seg=6, keep=True):
    P.cyl(a, b, r, mat, seg=seg, keep=keep)


def bowl(P, x, y, z, mat="@ceramic_white", full=None):
    P.lathe([(0.035, 0), (0.045, 0.012), (0.085, 0.06), (0.08, 0.06), (0.045, 0.022)], mat, (x, y, z), 12)
    if full and P.lod == 0:
        P.lathe([(0.07, 0.048), (0.0, 0.05)], full, (x, y, z), 10, caps=(False, False), keep=True)


def beer(P, x, y, z, lying=None):
    m = at(x, y, z) if lying is None else at(x, y, z + 0.031, rot(0, 0, lying) @ rot(-90, 0, 0))
    with P.placed(m):
        turned(P, [(0.03, 0, 0.031, 0.05, "amber", False), (0.0315, 0.05, 0.0315, 0.125, "beer_label", True), (0.031, 0.125, 0.014, 0.185, "amber", False), (0.014, 0.185, 0.013, 0.23, "gold_top", False)], 4, True, 0)


# === P05 =========================================================================================

@piece("St_HuTieu_Cart", pivot="giữa chân; mặt bán hàng (biển) là +Z", note="Xe hủ tiếu 2,4 x 1,2 m, thân cao 1,2 m, tủ kính và mái tôn tới 2,15 m; thay Stall của P05. _Lamp là đèn tuýp nhỏ dưới mái")
def _():
    def body(P):
        X, Y = 0.95, 0.42
        for s in (-1, 1):                               # chassis and wheels
            bar(P, (-X, s * Y, 0.36), (X, s * Y, 0.36), 0.02, IRON)
        import env_pieces as E
        for s in (-1, 1):
            E.wheel(P, V(0.35, s * 0.5, 0.31), 0.31, 0.05, 16)
        bar(P, (0.35, -0.5, 0.31), (0.35, 0.5, 0.31), 0.014, IRON)
        for y in (-0.3, 0.3):
            bar(P, (-0.85, y, 0.0), (-0.85, y, 0.38), 0.018, IRON); bar(P, (0.85, y, 0.0), (0.85, y, 0.38), 0.018, IRON)
        for x in (-0.6, 0.6):                           # box, three panels wide so that the paint keeps its size
            P.box((x * 0.8, 0, 0.62), (0.97, 0.86, 0.5), INOX, 0.004, keep=True)
        front(P, "cart_front", -0.86, 0.86, 0.39, 0.86, -0.4335)
        P.box((0, 0, 0.885), (2.08, 0.98, 0.03), INOX, 0.004, keep=True)
        P.box((-1.16, 0, 0.8), (0.05, 0.8, 0.04), "@wood_dark", 0.01, keep=True)
        for s in (-1, 1):
            bar(P, (-1.16, s * 0.33, 0.8), (-0.95, s * 0.36, 0.74), 0.014, IRON)
        # Stock pots sunk into the top, right half.
        for x, r, h, lid in ((0.42, 0.2, 0.2, False), (0.82, 0.15, 0.17, True)):
            P.lathe([(r, 0), (r, h), (r + 0.012, h + 0.004), (r - 0.008, h), (r - 0.012, h - 0.05)], INOX, (x, 0.08, 0.9), 16, keep=True, caps=(False, False))
            P.lathe([(r - 0.01, h - 0.05), (0, h - 0.048)] if not lid else [(r + 0.008, h), (r * 0.6, h + 0.03), (0.02, h + 0.045), (0.02, h + 0.07), (0.0, h + 0.07)], "@bean" if not lid else "@metal_aluminium", (x, 0.08, 0.9), 14, keep=True, caps=(False, False))
        P.cyl((0.5, 0.05, 1.05), (0.68, -0.05, 1.3), 0.007, INOX, seg=5)
        # Glass cabinet frame, left half.
        x0, x1, y0, y1, z0, z1 = -0.98, 0.14, -0.42, 0.2, 0.9, 1.34
        for x in (x0, x1):
            for y in (y0, y1):
                P.box((x, y, (z0 + z1) / 2), (0.022, 0.022, z1 - z0), "@metal_aluminium", keep=True)
        for y in (y0, y1):
            P.box(((x0 + x1) / 2, y, z1), (x1 - x0, 0.022, 0.022), "@metal_aluminium", keep=True)
        for x in (x0, x1):
            P.box((x, (y0 + y1) / 2, z1), (0.022, y1 - y0, 0.022), "@metal_aluminium", keep=True)
        P.box(((x0 + x1) / 2, (y0 + y1) / 2, z1 + 0.012), (x1 - x0 + 0.03, y1 - y0 + 0.03, 0.01), INOX, keep=True)
        P.box(((x0 + x1) / 2, (y0 + y1) / 2, 1.1), (x1 - x0 - 0.03, y1 - y0 - 0.03, 0.01), INOX, keep=True)
        front(P, "cart_glass", x0 + 0.02, x1 - 0.02, z1 - 0.2, z1 - 0.012, y0 - 0.013)
        # Posts and tin roof, a string of bowls.
        for x in (-1.0, 1.0):
            for y in (-0.42, 0.42):
                bar(P, (x, y, 0.88), (x, y, 1.98 if y > 0 else 2.06), 0.014, IRON)
        for i in range(4):
            x = -0.93 + i * 0.62
            P.grid(lambda u, v, x=x: (x - 0.31 + 0.62 * u, -0.66 + 1.28 * v, 2.09 - 0.1 * v + 0.012 * math.cos(u * 6 * math.pi)), 12, 1, "TinGrey", both=True, thickness=0.004)
        for y, z in ((-0.42, 2.06), (0.42, 1.98)):
            P.box((0, y, z), (2.0, 0.03, 0.03), IRON, keep=True)
        for i, (x, y) in enumerate(((-0.8, 0.33), (-0.6, 0.34), (-0.4, 0.33))):
            for k in range((5, 3, 2)[P.lod]):
                bowl(P, x, y, 0.9 + k * 0.021, "@ceramic_blue" if i == 1 else "@ceramic_white")
        P.lathe([(0.04, 0), (0.045, 0.13), (0.04, 0.13), (0.035, 0.02)], RED, (0.18, 0.36, 0.9), 10)
        for i in range(8):
            a = i * 0.8; P.cyl((0.18, 0.36, 0.93), (0.18 + 0.035 * math.cos(a), 0.36 + 0.035 * math.sin(a), 1.14), 0.003, "@wood_light", seg=3, keep=P.lod == 0)
        P.col((0, 0, 0.6), (2.4, 1.2, 1.2))
    def food(P):
        for i in range((9, 5, 2)[P.lod]):               # noodle nests on the shelf, meat and greens below
            n = (9, 5, 2)[P.lod]
            P.ball((-0.88 + 0.92 * i / (n - 1), -0.24 + 0.1 * (i % 2), 1.128), (0.065, 0.06, 0.032), ("@rice", "@banana")[i % 3 == 0], 8, keep=True)
        for i, m in enumerate(("@meat", "@meat_fat", "@egg", "@cabbage")):
            x = -0.84 + i * 0.27
            P.lathe([(0.09, 0), (0.115, 0.02), (0.11, 0.02), (0.085, 0.006)], INOX, (x, -0.2, 0.905), 12, keep=True)
            for k in range((6, 3, 1)[P.lod]):
                a = k * 1.05; P.ball((x + 0.05 * math.cos(a), -0.2 + 0.05 * math.sin(a), 0.93), (0.045, 0.034, 0.024), m, 6, keep=True)
    def glass(P):
        x0, x1, y0, y1, z0, z1 = -0.98, 0.14, -0.42, 0.2, 0.9, 1.34; q = [(0, 0), (1, 0), (1, 1), (0, 1)]
        P.quad([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1 - .2), (x0, y0, z1 - .2)], "GlassClear", q)
        P.quad([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], "GlassClear", q); P.quad([(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], "GlassClear", q)
    return {"": (body, BAKED), "_Food": food, "_Glass": glass, "_Lamp": lambda P: P.cyl((-0.3, 0, 1.965), (0.3, 0, 1.965), 0.014, "GlowWarm", seg=8, keep=True)}


def low_table(P, top):
    P.box((0, 0, 0.485), (0.74, 0.62, 0.03), top, 0.012, keep=True)
    for a in (-1, 1):
        P.box((0, a * 0.285, 0.45), (0.66, 0.02, 0.05), top, keep=True); P.box((a * 0.345, 0, 0.45), (0.02, 0.55, 0.05), top, keep=True)
        for b in (-1, 1):
            P.box((a * 0.325, b * 0.265, 0.235), (0.04, 0.04, 0.47), top, 0.004, r=rot(b * -2, a * 2, 0), keep=True)


@piece("St_Table_Beer", pivot="giữa đáy", note="Bàn nhựa thấp 0,75 x 0,62 x 0,5 m: chai bia, chén ốc, thực đơn ép nhựa; chai đổ một chai")
def _():
    def f(P):
        low_table(P, RED)
        for x, y, l in ((-0.22, 0.12, None), (-0.14, 0.17, None), (0.2, 0.18, None), (0.12, -0.2, 65)):
            beer(P, x, y, 0.5, l)
        bowl(P, 0.05, 0.02, 0.5, full="@fish"); bowl(P, -0.22, -0.16, 0.5, "@ceramic_blue")
        for k in range(5):
            P.ball((0.05 + 0.035 * math.cos(k * 1.26), 0.02 + 0.035 * math.sin(k * 1.26), 0.56), (0.018, 0.014, 0.014), "@bean", 5, keep=P.lod == 0)
        with P.placed(at(0.24, -0.06, 0.502, rot(0, 0, 24))):
            face(P, [(-0.09, -0.12, 0), (0.09, -0.12, 0), (0.09, 0.12, 0), (-0.09, 0.12, 0)], "menu_small")
        for x, y in ((-0.05, -0.2), (0.3, 0.05)):
            P.lathe([(0.026, 0), (0.034, 0.1), (0.031, 0.1), (0.024, 0.01)], "@glass", (x, y, 0.5), 8)
    return {"": f}


@piece("St_Table_HuTieu", pivot="giữa đáy", note="Bàn nhựa xanh cùng cỡ: ba tô hủ tiếu bỏ dở, ống đũa, hũ sa tế")
def _():
    def f(P):
        low_table(P, BLUE)
        for x, y, m in ((-0.18, -0.12, "@rice"), (0.2, -0.05, "@rice"), (0.0, 0.18, None)):
            bowl(P, x, y, 0.5, "@ceramic_white", m)
            P.cyl((x - 0.03, y - 0.09, 0.565), (x + 0.04, y + 0.1, 0.57), 0.0032, "@wood_light", seg=4); P.cyl((x - 0.015, y - 0.095, 0.565), (x + 0.055, y + 0.095, 0.57), 0.0032, "@wood_light", seg=4)
        P.lathe([(0.032, 0), (0.034, 0.05), (0.03, 0.06), (0.034, 0.07), (0.034, 0.075)], "@tomato", (-0.25, 0.15, 0.5), 10); P.lathe([(0.034, 0), (0.038, 0.12), (0.034, 0.12), (0.03, 0.01)], RED, (0.24, 0.2, 0.5), 10)
        for i in range(7):
            a = i * 0.9; P.cyl((0.24, 0.2, 0.52), (0.24 + 0.03 * math.cos(a), 0.2 + 0.03 * math.sin(a), 0.72), 0.003, "@wood_light", seg=3, keep=P.lod == 0)
    return {"": f}


@piece("St_Grill", pivot="giữa đáy", note="Bếp nướng than 1,0 x 0,36 x 0,85 m có xiên và chân gà. _Ember là than đỏ (M_Env_GlowSodium), tắt bếp thì ẩn")
def _():
    def f(P):
        for s in (-1, 1):
            for y in (-0.13, 0.13):
                bar(P, (s * 0.42, y, 0), (s * 0.4, y * 0.9, 0.62), 0.012, IRON)
            P.box((s * 0.49, 0, 0.7), (0.012, 0.32, 0.18), "@metal_rust", keep=True)
        P.box((0, 0, 0.615), (0.98, 0.32, 0.012), "@metal_rust", keep=True)
        for y in (-0.16, 0.16):
            P.box((0, y, 0.7), (0.98, 0.012, 0.18), "@metal_rust", keep=True)
        P.box((0, 0, 0.64), (0.95, 0.3, 0.03), "@ash", keep=True, drop=("-z",))
        for i in range(17):
            P.cyl((-0.46 + i * 0.0575, -0.17, 0.795), (-0.46 + i * 0.0575, 0.17, 0.795), 0.0028, IRON, seg=3, keep=P.lod == 0)
        for i in range(7):
            x = -0.4 + i * 0.12 + P.rng.uniform(-.015, .015)
            P.cyl((x, -0.26, 0.81), (x, 0.12, 0.81), 0.003, "@wood_light", seg=3, keep=P.lod < 2)
            for k in range(4):
                P.ball((x, -0.1 + k * 0.055, 0.815), (0.022, 0.026, 0.016), ("@meat", "@bean", "@meat_fat")[(i + k) % 3], 6, keep=P.lod < 2)
        P.box((0.0, 0.04, 0.22), (0.8, 0.26, 0.02), IRON, keep=True)
        P.loft([(-0.3, 0.04, 0.33, 0.09, 0.09, 2.6), (-0.1, 0.04, 0.34, 0.12, 0.11, 2.8), (0.12, 0.04, 0.33, 0.1, 0.1, 2.6)], "@sack", 10)
        P.grid(lambda u, v: (0.24 + 0.22 * u, 0.12 - 0.02 * math.sin(u * 3), 0.24 + 0.24 * v), 2, 2, "@wood_light", both=True)
    def ember(P):
        for i in range((26, 14, 6)[P.lod]):
            r = P.rng; P.box((r.uniform(-.44, .44), r.uniform(-.12, .12), 0.662), (0.05, 0.035, 0.022), "GlowSodium", r=rot(r.uniform(-20, 20), r.uniform(-20, 20), r.uniform(0, 90)), keep=True, drop=("-z",))
    return {"": f, "_Ember": ember}


def beer_crate(P, z, yaw, dx, full):
    with P.placed(at(dx, 0, z, rot(0, 0, yaw))):
        x, y, h = 0.42, 0.32, 0.27
        for s in (-1, 1):
            q = [(-x / 2, s * y / 2, 0), (x / 2, s * y / 2, 0), (x / 2, s * y / 2, h), (-x / 2, s * y / 2, h)]
            face(P, q if s < 0 else [q[1], q[0], q[3], q[2]], "crate_beer")
            P.box((0, s * (y / 2 - 0.012), h / 2), (x - 0.02, 0.02, h - 0.004), BLUE, keep=True)
            P.box((s * (x / 2 - 0.008), 0, h / 2), (0.016, y, h), BLUE, 0.003, keep=True)
            P.box((s * (x / 2 + 0.001), 0, h - 0.055), (0.004, 0.11, 0.035), "@plastic_black")
        P.box((0, 0, 0.012), (x - 0.02, y - 0.02, 0.02), BLUE, keep=True)
        if full:
            for i in range(6):
                for k in range(4):
                    if P.rng.random() < 0.72:
                        px, py = -0.165 + i * 0.066, -0.11 + k * 0.073
                        if P.lod == 0:
                            turned(P_at(P, px, py, 0.02), [(0.03, 0.12, 0.029, 0.15, "amber", False), (0.029, 0.15, 0.013, 0.2, "amber", False), (0.013, 0.2, 0.013, 0.25, "gold_top", False)], 3, True, 0); P.m = P._keep
        else:
            P.box((0, 0, 0.12), (x - 0.04, y - 0.04, 0.004), "@plastic_black", keep=True)


def P_at(P, x, y, z):
    P._keep = P.m
    P.m = P.m @ at(x, y, z)
    return P


@piece("St_Beer_Crates", pivot="giữa đáy", note="Chồng ba két bia 0,46 x 0,36 x 0,82 m, két trên cùng còn vỏ chai")
def _():
    def f(P):
        beer_crate(P, 0, 3, 0, False); beer_crate(P, 0.272, -4, 0.012, False); beer_crate(P, 0.544, 6, -0.008, True)
        P.col((0, 0, 0.41), (0.46, 0.36, 0.82))
    return {"": f}


@piece("St_Beer_Crates_Wide", pivot="giữa đáy", note="Tường két bia 1,35 x 0,36 x 0,82 m, che được khi ngồi")
def _():
    def f(P):
        for c, n in ((-0.45, 3), (0.0, 3), (0.45, 2)):
            for k in range(n):
                with P.placed(at(c, P.rng.uniform(-.015, .015), 0)):
                    beer_crate(P, k * 0.272, P.rng.uniform(-3, 3), 0, k == n - 1 and c < 0.3)
        P.col((0, 0, 0.41), (1.35, 0.36, 0.82))
    return {"": f}


@piece("St_Menu_Board", pivot="giữa đáy", note="Bảng thực đơn chữ A 0,62 x 0,6 x 1,05 m, đứng trên vỉa hè")
def _():
    def f(P):
        for s in (-1, 1):
            with P.placed(rot(0, 0, 0 if s < 0 else 180) @ at(0, -0.26, 0, rot(-14, 0, 0))):
                P.box((0, 0.012, 0.56), (0.62, 0.02, 0.86), "@wood_dark", 0.003, keep=True)
                front(P, "menu_board" , -0.295, 0.295, 0.155, 0.965, -0.0005) if s < 0 else front(P, "dark", -0.295, 0.295, 0.155, 0.965, -0.0005)
                for x in (-0.29, 0.29):
                    P.box((x, 0.012, 0.075), (0.035, 0.02, 0.15), "@wood_dark", keep=True)
        P.tube([(-0.31, -0.17, 0.35), (-0.31, 0, 0.3), (-0.31, 0.17, 0.35)], 0.004, IRON, 4)
    return {"": f}


@piece("St_Sign_Quan", pivot="giữa lưng, trên mặt tường; đặt cao từ 2,7 m", note="Biển quán 2,4 x 0,6 m khung sắt")
def _():
    def f(P):
        P.box((0, -0.05, 0), (2.46, 0.1, 0.66), IRON, 0.004, keep=True); front(P, "sign_quan", -1.2, 1.2, -0.3, 0.3, -0.1015)
        for x in (-0.7, 0.7):
            P.tube([(x, -0.1, 0.33), (x, -0.32, 0.46), (x, -0.42, 0.42)], 0.01, IRON, 5, keep=True); P.lathe([(0.02, 0), (0.07, -0.0), (0.08, -0.05)][::1], "@metal_black", (x, -0.42, 0.42), 10, keep=True)
    return {"": (f, BAKED)}


@piece("St_Sign_Bia", pivot="giữa lưng, trên mặt tường; đặt cao từ 2,6 m", note="Hộp đèn bia vẫy hai mặt 0,7 m, vuông góc với tường. _Light là hai mặt phát sáng (M_Env_StreetGlow)")
def _():
    def f(P):
        for z in (-0.25, 0.25):
            P.box((0, -0.08, z), (0.03, 0.16, 0.03), IRON, keep=True)
        for z in (-0.355, 0.355):
            P.box((0, -0.5, z), (0.16, 0.74, 0.03), "@metal_aluminium", 0.004, keep=True)
        for y in (-0.145, -0.855):
            P.box((0, y, 0), (0.16, 0.03, 0.7), "@metal_aluminium", 0.004, keep=True)
    def light(P):
        for s in (-1, 1):
            a, b = (-0.16, -0.84) if s < 0 else (-0.84, -0.16)
            face(P, [(s * 0.072, a, -0.34), (s * 0.072, b, -0.34), (s * 0.072, b, 0.34), (s * 0.072, a, 0.34)], "sign_bia", mat="StreetGlow")
    return {"": f, "_Light": light}


@piece("St_Parasol", pivot="giữa đáy", note="Dù quảng cáo tám múi, tán 2,5 m, cao 2,5 m, chân bê tông; không va chạm phần tán")
def _():
    def f(P):
        P.lathe([(0.24, 0), (0.24, 0.07), (0.05, 0.09)], "@concrete", (0, 0, 0), 14, keep=True); bar(P, (0, 0, 0.05), (0, 0, 2.5), 0.019, "@metal_chrome", 8)
        R, h0, h1 = 1.25, 2.02, 2.47
        q = S.uv_rect("parasol"); u0, u1, v0, v1 = q[0][0], q[1][0], q[0][1], q[3][1]
        n = (3, 2, 1)[P.lod]
        for i in range(8):
            a0, a1 = math.radians(45 * i - 22.5), math.radians(45 * i + 22.5)
            def p(t, s):                                # t: 0 top .. 1 rim, s: 0..1 across
                A = V(math.cos(a0), math.sin(a0), 0).lerp(V(math.cos(a1), math.sin(a1), 0), s)
                sag = 0.035 * math.sin(math.pi * s) * t
                return V(A.x * R * t, A.y * R * t, h1 - (h1 - h0) * t ** 1.35 - sag)
            uv = lambda t, s: (u0 + (u1 - u0) * (0.5 + (s - 0.5) * t), v1 + (v0 - v1) * t * 0.98)
            for k in range(n):
                t0, t1 = k / n, (k + 1) / n
                for m in range(2):
                    s0, s1 = m / 2, (m + 1) / 2
                    c = [(t1, s0), (t1, s1), (t0, s1), (t0, s0)]
                    if t0 == 0: c = c[:3]
                    pts = [p(*x) for x in c]; uvs = [uv(*x) for x in c]
                    P._emit(pts, [list(range(len(c)))], [uvs], "Street")
                    P._emit([x - V(0, 0, 0.004) for x in pts], [list(range(len(c)))[::-1]], [uvs[::-1]], "Street")
            # Hanging edge, and the rib below.
            a, b = p(1, 0), p(1, 1); d = V(0, 0, -0.13); c = [a + d, b + d, b, a]
            s = S.uv_rect("cap_blue")
            P._emit(c, [[0, 1, 2, 3]], [s], "Street"); P._emit(c, [[3, 2, 1, 0]], [s[::-1]], "Street")
            P.cyl(p(1, 0) - V(0, 0, 0.01), V(0, 0, 2.44), 0.006, IRON, seg=3, keep=P.lod == 0)
            P.cyl(p(0.55, 0) - V(0, 0, 0.012), V(0, 0, 2.0), 0.005, IRON, seg=3, keep=P.lod == 0)
        P.lathe([(0.03, 0), (0.03, 0.05)], IRON, (0, 0, 1.97), 8)
    return {"": f}


for _n, _c, _note in (("Blue", "@paint_blue", "xanh dương"), ("Black", "@plastic_black", "đen"), ("White", "@plastic_white", "trắng")):
    @piece("St_Motorbike_" + _n, pivot="giữa đáy", note="Motorbike_Street sơn %s, để hàng xe đậu không giống nhau; đầu xe hướng +X. Đậu chéo: xoay 60 đến 70 độ, cách nhau 0,62 m" % _note)
    def _(c=_c):
        def f(P):
            import env_pieces as E
            old = P._to_material
            P._to_material = lambda uvs, groups, mat: old(uvs, groups, c if mat == "@shrine_red" else mat)
            E.PIECES["Motorbike_Street"]["fn"](P)
        return {"": f}


# === P04 =========================================================================================

@piece("St_Wash_Basin", pivot="giữa chân; mặt trước +Z", note="Bể nước giặt chung 3 x 0,6 m, thành cao 0,8 m, vòi tới 1,2 m, ốp gạch men trắng; thay Barrier 1 của P04 (quay 90 độ). Hộp va chạm 1,2 m")
def _():
    def f(P):
        for s in (-1, 1):
            P.box((0, s * 0.27, 0.4), (3.0, 0.06, 0.8), "TileWhite", 0.006, keep=True); P.box((s * 1.47, 0, 0.4), (0.06, 0.48, 0.8), "TileWhite", 0.006, keep=True)
        P.box((0.3, 0, 0.4), (0.06, 0.48, 0.78), "TileWhite", keep=True)
        P.box((-0.58, 0, 0.62), (1.7, 0.48, 0.02), "GlassDark", keep=True); P.box((0.9, 0, 0.3), (1.14, 0.48, 0.02), "@concrete", keep=True)
        P.box((0, 0.27, 0.81), (3.02, 0.08, 0.03), "@concrete", keep=True)
        for x in (-1.45, 1.45):                          # pipe over the basin with three taps
            bar(P, (x, 0.27, 0.8), (x, 0.27, 1.16), 0.015, GAL)
        bar(P, (-1.45, 0.27, 1.16), (1.45, 0.27, 1.16), 0.015, GAL)
        for x in (-0.95, -0.2, 0.9):
            P.tube([(x, 0.27, 1.16), (x, 0.13, 1.16), (x, 0.09, 1.13), (x, 0.09, 1.08)], 0.012, "@metal_brass", 6, keep=True); P.box((x, 0.17, 1.2), (0.06, 0.012, 0.012), RED, keep=P.lod < 2)
        for x, m, y in ((0.75, RED, -0.02), (1.12, "@plastic_green", 0.05)):
            P.lathe([(0.12, 0), (0.17, 0.09), (0.18, 0.095), (0.165, 0.09), (0.115, 0.012)], m, (x, y, 0.31), 14)
        P.lathe([(0.055, 0), (0.07, 0.11), (0.066, 0.11), (0.05, 0.01)], BLUE, (-0.4, -0.27, 0.8), 10); P.tube([(-0.34, -0.27, 0.9), (-0.2, -0.27, 0.93)], 0.009, BLUE, 5)
        P.box((0.05, -0.27, 0.815), (0.09, 0.055, 0.03), "@plastic_yellow", 0.01); P.box((1.3, -0.27, 0.825), (0.16, 0.055, 0.045), "@wood_light", 0.008)
        P.grid(lambda u, v: (-1.25 + 0.4 * u, -0.31 - 0.004 * math.sin(u * 9), 0.45 + 0.375 * v), 5, 2, "@cloth_blue", both=True)
        P.col((0, 0, 0.6), (3.0, 0.6, 1.2))
    return {"": (f, BAKED)}


@piece("St_Coal_Stove", pivot="giữa đáy", note="Bếp than tổ ong 0,34 m với ấm nhôm, ba viên than bên cạnh, kẹp than. _Ember là miệng lò đỏ (M_Env_GlowSodium)")
def _():
    def f(P):
        P.lathe([(0.12, 0), (0.15, 0.02), (0.165, 0.24), (0.17, 0.25), (0.165, 0.265), (0.1, 0.265), (0.095, 0.2)], "@metal_rust", (0, 0, 0), 16, keep=True)
        for s in (0, 120, 240):
            a = math.radians(s + 30); P.box((0.12 * math.cos(a), 0.12 * math.sin(a), 0.275), (0.05, 0.025, 0.03), "@concrete", r=rot(0, 0, s + 30), keep=P.lod < 2)
        P.box((0, -0.158, 0.06), (0.08, 0.02, 0.05), "@plastic_black", keep=P.lod < 2)
        P.lathe([(0.09, 0), (0.13, 0.02), (0.14, 0.08), (0.11, 0.15), (0.05, 0.175), (0.05, 0.185), (0.02, 0.2), (0.018, 0.22), (0, 0.225)], "@metal_aluminium", (0, 0, 0.292), 16, keep=True)
        P.cyl((0.12, 0, 0.37), (0.21, 0, 0.45), 0.018, "@metal_aluminium", r1=0.01, seg=7, keep=True)
        P.tube([(-0.09, 0, 0.44), (-0.08, 0, 0.55), (0, 0, 0.58), (0.08, 0, 0.55), (0.09, 0, 0.44)], 0.007, "@metal_black", 5, keep=True)
        for x, y, z in ((0.3, 0.05, 0), (0.31, 0.06, 0.082), (0.36, -0.13, 0)):
            P.lathe([(0.058, 0), (0.06, 0.005), (0.06, 0.072), (0.058, 0.077)], "@metal_black", (x, y, z), 14, keep=True)
            for k in range(12):
                a = k * 2 * math.pi / (12 if k < 12 else 1); r = 0.04 if k % 2 else 0.022
                P.lathe([(0.0062, 0), (0.0, 0.0004)], "@rubber", (x + r * math.cos(a), y + r * math.sin(a), z + 0.0775), 5, keep=P.lod == 0, caps=(False, False))
        P.tube([(-0.22, -0.14, 0.006), (-0.2, 0.2, 0.006)], 0.005, IRON, 4)
    return {"": f, "_Ember": lambda P: P.lathe([(0.098, 0.205), (0.0, 0.215)], "GlowSodium", (0, 0, 0), 12, keep=True, caps=(False, False))}


@piece("St_Bicycle", pivot="giữa đáy; đầu xe hướng +X", note="Xe đạp đòn dông cũ có giỏ và baga, 1,75 x 0,55 x 1,05 m, dựng chân chống nghiêng 6 độ. Không nên cho va chạm")
def _():
    def f(P):
        import env_pieces as E
        with P.placed(rot(6, 0, 0)):
            fw, rw, bb = V(-0.56, 0, 0.33), V(0.5, 0, 0.33), V(0.05, 0, 0.29)
            for w in (fw, rw):
                E.wheel(P, w, 0.33, 0.038, 24, hub=0.02)
                P.grid(lambda u, v, w=w: (w.x + 0.35 * math.cos(math.radians(150 - 135 * u) if w is rw else math.radians(30 + 130 * u)), (v - 0.5) * 0.05, w.z + 0.35 * math.sin(math.radians(150 - 135 * u) if w is rw else math.radians(30 + 130 * u))), 9, 1, "@paint_blue", both=True)
            head, seat = V(-0.4, 0, 0.78), V(0.2, 0, 0.8); c = "@paint_blue"
            for a, b, r in ((head, V(0.16, 0, 0.7), 0.015), (head - V(0.02, 0, 0.08), bb, 0.016), (bb, seat, 0.015)):
                bar(P, a, b, r, c)
            for s in (-1, 1):
                bar(P, V(rw.x, s * 0.05, rw.z), V(bb.x, s * 0.03, bb.z), 0.009, c); bar(P, V(rw.x, s * 0.05, rw.z), V(0.17, s * 0.015, 0.72), 0.008, c)
                bar(P, V(fw.x, s * 0.05, fw.z), V(-0.43, s * 0.045, 0.7), 0.01, c)
                bar(P, V(rw.x, s * 0.06, rw.z), V(0.52, s * 0.06, 0.72), 0.005, IRON); bar(P, V(0.24, s * 0.06, 0.72), V(0.74, s * 0.06, 0.72), 0.006, IRON)
                P.cyl((-0.34, s * 0.2, 1.0), (-0.24, s * 0.29, 0.98), 0.015, "@rubber", seg=7); P.tube([(-0.38, 0, 0.99), (-0.37, s * 0.12, 1.02), (-0.34, s * 0.2, 1.0)], 0.01, "@metal_chrome", 6, keep=True)
                bar(P, (0.05, s * 0.05, 0.29), (0.05 + s * 0.12, s * 0.07, 0.29 - s * 0.11), 0.008, "@metal_chrome"); P.box((0.05 + s * 0.12, s * 0.12, 0.29 - s * 0.11), (0.08, 0.09, 0.02), "@rubber")
            bar(P, V(-0.43, 0, 0.7), V(-0.375, 0, 1.0), 0.014, "@metal_chrome"); bar(P, seat, V(0.215, 0, 0.88), 0.012, "@metal_chrome")
            for i in range(4):
                bar(P, (0.3 + i * 0.13, -0.06, 0.72), (0.3 + i * 0.13, 0.06, 0.72), 0.005, IRON, 4, keep=P.lod == 0)
            P.loft([(0.06, 0, 0.9, 0.02, 0.015, 2.4), (0.14, 0, 0.905, 0.035, 0.025, 2.4), (0.27, 0, 0.91, 0.095, 0.035, 2.6), (0.32, 0, 0.92, 0.07, 0.025, 2.4)], "@rubber", 10)
            P.cyl((0.05, 0.035, 0.29), (0.05, 0.045, 0.29), 0.085, "@metal_chrome", seg=14); P.box((0.28, 0.045, 0.325), (0.46, 0.02, 0.075), "@paint_blue", 0.008, keep=True)
            z0, z1 = 0.76, 0.98                          # basket
            for z, a, b in ((z0, 0.1, 0.12), ((z0 + z1) / 2, 0.115, 0.14), (z1, 0.13, 0.16)):
                P.tube([(-0.63 - a, -b, z), (-0.63 + a, -b, z), (-0.63 + a, b, z), (-0.63 - a, b, z)], 0.004, GAL, 4, closed=True, keep=True)
            for i in range(16):
                t = i / 16 * 4; k = int(t); q = t - k
                p = lambda a, b: [V(-a + 2 * a * q, -b, 0), V(a, -b + 2 * b * q, 0), V(a - 2 * a * q, b, 0), V(-a, b - 2 * b * q, 0)][k] + V(-0.63, 0, 0)
                P.cyl(p(0.1, 0.12) + V(0, 0, z0), p(0.13, 0.16) + V(0, 0, z1), 0.0025, GAL, seg=3, keep=P.lod < 2)
            P.box((-0.63, 0, z0), (0.2, 0.24, 0.006), GAL, keep=True)
        P.tube([(0.42, 0.03, 0.3), (0.46, 0.17, 0.01)], 0.008, IRON, 5)
    return {"": f}


@piece("St_Drying_Rack", pivot="giữa đáy", note="Giàn phơi inox xếp 1,5 x 0,6 x 1,45 m có móc áo và đồ phơi. Vải nhìn được hai mặt; không va chạm")
def _():
    def f(P):
        import env_pieces_station as St
        for s in (-1, 1):
            bar(P, (s * 0.7, -0.3, 0.01), (s * 0.7, 0.22, 1.42), 0.012, INOX); bar(P, (s * 0.7, 0.3, 0.01), (s * 0.7, -0.22, 1.42), 0.012, INOX)
        for y, z in ((-0.22, 1.42), (0.22, 1.42), (0.0, 0.72), (-0.3, 0.012), (0.3, 0.012)):
            bar(P, (-0.75 if z > 1 else -0.7, y, z), (0.75 if z > 1 else 0.7, y, z), 0.011, INOX)
        for x, m, k, y in ((-0.45, "#shirt_check", "shirt", -0.22), (0.12, "@cloth_white", "shirt", -0.22), (0.52, "#jeans", "trousers", -0.22), (-0.3, "#towel", (0.45, 0.7), 0.22), (0.35, "@cloth_red", (0.5, 0.6), 0.22)):
            St.garment(P, x, 1.425, m, k, y, P.rng.uniform(-0.03, 0.04))
    return {"": f}


@piece("St_Meter_Row", pivot="giữa lưng, trên mặt tường; đặt cao 1,75 m", note="Dãy sáu công tơ điện của sáu phòng, bảng gỗ 1,9 x 0,55 m")
def _():
    def f(P):
        for i in (-1, 1):
            P.box((i * 0.475, -0.012, 0), (0.95, 0.024, 0.55), "@plywood", 0.003, keep=True)
        for i in range(6):
            x = -0.775 + i * 0.31
            P.box((x, -0.075, 0.03), (0.17, 0.1, 0.25), "@plastic_white", 0.012, keep=True); front(P, "meter", x - 0.076, x + 0.076, -0.07, 0.133, -0.126)
            P.box((x, -0.05, -0.17), (0.07, 0.05, 0.08), "@plastic_black", 0.005); P.box((x, -0.078, -0.165), (0.02, 0.012, 0.03), "@plastic_orange", keep=P.lod == 0)
            for d in (-0.03, 0.03):
                P.tube([(x + d, -0.05, -0.095), (x + d * 0.6, -0.055, -0.13)], 0.005, "@cable", 4, keep=P.lod == 0)
            P.tube([(x, -0.04, -0.21), (x + 0.02, -0.04, -0.25), (x + 0.12, -0.035, -0.262), (0.93, -0.03, -0.25)], 0.006, "@cable", 4, keep=P.lod < 2)
            face(P, [(x - 0.055, -0.0255, 0.185), (x + 0.055, -0.0255, 0.185), (x + 0.055, -0.0255, 0.258), (x - 0.055, -0.0255, 0.258)], "room_%d" % (i + 1))
        P.tube([(0.93, -0.03, -0.25), (0.94, -0.03, 0.3), (0.94, -0.03, 0.9)], 0.02, "@plastic_white", 6, keep=True)
    return {"": f}


for _i in range(1, 7):
    @piece("St_Room_%d" % _i, pivot="giữa lưng, trên mặt tường; đặt cao 2,05 m cạnh cửa hoặc trên cửa", note="Biển số phòng 0,24 x 0,16 m" if _i == 1 else "")
    def _(i=_i):
        def f(P):
            P.box((0, -0.004, 0), (0.24, 0.008, 0.16), "@metal_aluminium", keep=True, drop=("+y",)); front(P, "room_%d" % i, -0.118, 0.118, -0.078, 0.078, -0.0085)
        return {"": (f, dict(lods=1))}


@piece("St_Sign_Tro", pivot="giữa lưng, trên mặt tường; đặt cao từ 2,5 m", note="Biển cho thuê phòng 1,2 x 0,6 m")
def _():
    def f(P):
        P.box((0, -0.015, 0), (1.22, 0.03, 0.62), IRON, 0.003, keep=True); front(P, "sign_tro", -0.6, 0.6, -0.3, 0.3, -0.0315)
    return {"": (f, dict(lods=1))}


@piece("St_Rules_Tro", pivot="giữa lưng, trên mặt tường; đặt cao 1,6 m", note="Nội quy nhà trọ 0,45 x 0,6 m")
def _():
    def f(P):
        P.box((0, -0.005, 0), (0.47, 0.01, 0.62), "@plywood", keep=True, drop=("+y",)); front(P, "rules_tro", -0.225, 0.225, -0.3, 0.3, -0.0115)
    return {"": (f, dict(lods=1))}


@piece("St_Stencil_Ads", pivot="giữa lưng, trên mặt tường; đặt cao 1,4 m", note="Mảng quảng cáo khoan cắt phun tường 0,9 x 0,68 m; nên dùng làm decal với masks/stencil_ads.png")
def _():
    return {"": (lambda P: front(P, "stencil_ads", -0.45, 0.45, -0.34, 0.34, -0.004), dict(lods=1))}


@piece("St_Room_Door", pivot="chân bản lề; cánh mở áp vào tường, mặt trong quay ra +Z, cánh trải về +X của Blender", note="Cánh cửa sắt phòng trọ 0,8 x 2,35 x 0,04 m, đặt hai bên lối 1,6 m, mở ép sát tường; không va chạm")
def _():
    def f(P):
        P.box((0.4, -0.03, 1.19), (0.8, 0.03, 2.33), "MetalGreen", 0.003, keep=True)
        for z in (0.05, 0.8, 1.55, 2.33):
            P.box((0.4, -0.052, z), (0.8, 0.018, 0.05), "MetalGreen", keep=True)
        for x in (0.025, 0.775):
            P.box((x, -0.052, 1.19), (0.05, 0.018, 2.33), "MetalGreen", keep=True)
        P.box((0.72, -0.075, 1.02), (0.035, 0.03, 0.14), IRON, 0.004); P.box((0.72, -0.085, 1.12), (0.12, 0.012, 0.02), "@metal_chrome", 0.003)
        P.cyl((0.3, -0.06, 1.85), (0.3, -0.075, 1.85), 0.008, "@metal_chrome", seg=6); P.grid(lambda u, v: (0.17 + 0.3 * u + 0.02 * math.sin(v * 5), -0.075 - 0.015 * math.sin(u * 9), 1.05 + 0.8 * v ** 0.9 * (1 - 0.1 * abs(u - 0.5))), 7, 3, "@cloth_yellow", both=True)
    return {"": f}


@piece("St_Window_Grille", pivot="giữa cửa sổ, trên mặt tường; đặt tâm cao 1,55 m", note="Song hoa sắt 1,3 x 1,2 m trước cửa lá sách khép: chỉ để nhìn, dán lên tường phòng trọ")
def _():
    def f(P):
        P.box((0, -0.012, 0), (1.3, 0.024, 1.2), "@wood_dark", keep=True, drop=("+y",))
        for s in (-1, 1):
            for i in range(14):
                P.box((s * 0.315, -0.032, -0.5 + i * 0.077), (0.56, 0.008, 0.062), "@paint_teal", r=rot(-28, 0, 0), keep=P.lod == 0)
            P.box((s * 0.315, -0.026, 0), (0.6, 0.012, 1.12), "@paint_teal", keep=True)
            P.box((s * 0.03, -0.034, 0), (0.05, 0.024, 1.14), "@paint_teal", keep=True); P.box((s * 0.61, -0.034, 0), (0.05, 0.024, 1.14), "@paint_teal", keep=True)
        y, c = -0.12, "@paint_white"
        for x in (-0.64, 0.64):
            P.box((x, y, 0), (0.02, 0.02, 1.2), c, keep=True); P.box((x, y / 2, 0.45), (0.02, 0.12, 0.02), c, keep=True); P.box((x, y / 2, -0.45), (0.02, 0.12, 0.02), c, keep=True)
        for z in (-0.59, -0.3, 0.3, 0.59):
            P.box((0, y, z), (1.28, 0.012, 0.02), c, keep=True)
        for i in range(9):
            x = -0.512 + i * 0.128
            P.box((x, y, 0.445), (0.01, 0.01, 0.29), c, keep=P.lod < 2); P.box((x, y, -0.445), (0.01, 0.01, 0.29), c, keep=P.lod < 2)
        for cx in (-0.42, 0.0, 0.42):                    # three iron flowers, petals of flat bar
            P.torus((cx, y, 0), 0.045, 0.006, c, "Y", 12, 4, keep=True)
            for k in range(8):
                a = math.radians(45 * k); L1 = 0.27 if k % 2 == 0 else 0.22
                loop = []
                for t in range(9):
                    q = 2 * math.pi * t / 8; r = 0.05 + (L1 - 0.05) * (1 - math.cos(q)) / 2; w = 0.04 * math.sin(q)
                    loop.append((cx + r * math.cos(a) - w * math.sin(a), y, max(-0.29, min(0.29, r * math.sin(a) + w * math.cos(a)))))
                P.tube(loop, 0.005, c, 3, keep=P.lod < 2 and (P.lod == 0 or k % 2 == 0))
    return {"": f}


@piece("St_Slippers", pivot="giữa đáy", note="Bốn đôi dép trước cửa phòng, 0,9 x 0,5 m; không va chạm")
def _():
    def f(P):
        for i, (x, y, yaw, m) in enumerate(((-0.33, 0.0, 6, BLUE), (-0.08, 0.05, -10, "@plastic_pink"), (0.16, -0.03, 14, "@rubber"), (0.38, 0.06, -4, "@plastic_green"))):
            for s in (-1, 1):
                with P.placed(at(x + s * 0.052, y + s * 0.02 * (i % 3), 0, rot(0, 0, yaw + s * 5 * (i % 2 + 1)))):
                    P.ring_surface([[V(0.045 * k * math.cos(t) * (1.0 if math.sin(t) > 0 else 0.86), 0.125 * math.sin(t), z) for t in [2 * math.pi * j / 10 for j in range(10)]] for k, z in ((1, 0), (1.02, 0.018))], m, caps=(False, True))
                    for q in (-1, 1):
                        P.tube([(0, 0.07, 0.018), (q * 0.022, 0.045, 0.045), (q * 0.042, -0.01, 0.02)], 0.006, "@plastic_white" if i == 0 else m, 4, keep=P.lod == 0)
    return {"": (f, dict(lods=2))}


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    L.SIGNS.update(json.load(open(os.path.join(L.ROOT, ".tmp", "env-work", "signs.json"), encoding="utf-8")))
    S.build_all(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [], os.path.join(S.OUT, "street.json"))
