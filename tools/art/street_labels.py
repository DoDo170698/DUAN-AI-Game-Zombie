"""Labels and signs for the food street (P05) and the boarding houses (P04).

Every shop, brand, price and telephone number is invented (numbers start with 0000, which no network uses).
No picture is read, only the OFL fonts; the output is the same on every run.

    python -I tools/art/street_labels.py [name ...]

Writes one RGB PNG per atlas cell, twice the cell's size, to .tmp/asset-work/stage/street/labels, the paint mask of the
sprayed advert to .../street/masks, and a contact sheet to .tmp/art/street/sheet.jpg. Dust, wear and shadows are not
drawn here: the Blender stage adds them to the whole atlas.
"""
import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / ".tmp/asset-work/stage/street"
FONTS = ROOT / ".tmp/asset-staging/downloads/googlefonts"
FACES = {
    "anton": "anton/Anton-Regular.ttf",
    "cond": "barlowcondensed/BarlowCondensed-SemiBold.ttf",
    "bold": "bevietnampro/BeVietnamPro-Bold.ttf",
    "text": "bevietnampro/BeVietnamPro-Regular.ttf",
}
OUTPUT, OVER = 2, 2                 # output pixels per cell pixel, then supersampling on top
K = OUTPUT * OVER

CREAM, PAPER, INK = "#E6DCC0", "#D9D2BE", "#25211E"
RED, NAVY, BLUE = "#A5291F", "#17355C", "#1F5C93"
YELLOW, GREEN, WOOD = "#E3AE34", "#1F5B43", "#8A5A2E"


class Art:
    """A cell drawn in its own pixels; text sits on a baseline."""

    def __init__(self, w, h, back):
        self.w, self.h = w, h
        self.im = Image.new("RGB", (w * K, h * K), back)
        self.d = ImageDraw.Draw(self.im)

    def box(self, x0, y0, x1, y1, fill=None, line=None, width=0, r=0):
        self.d.rounded_rectangle([x0 * K, y0 * K, x1 * K, y1 * K], r * K, fill, line, round(width * K))

    def oval(self, cx, cy, rx, ry, fill=None, line=None, width=0):
        self.d.ellipse([(cx - rx) * K, (cy - ry) * K, (cx + rx) * K, (cy + ry) * K], fill, line, round(width * K))

    def poly(self, points, fill):
        self.d.polygon([(x * K, y * K) for x, y in points], fill)

    def line(self, points, fill, width):
        self.d.line([(x * K, y * K) for x, y in points], fill, round(width * K), "curve")
        for x, y in points:
            self.oval(x, y, width / 2, width / 2, fill)

    def font(self, face, size):
        return ImageFont.truetype(str(FONTS / FACES[face]), round(size * K))

    def text(self, s, x, y, size, fill, face="cond", at="m", fit=None, edge=None, edge_w=0, shade=None, depth=0):
        """Returns the width. shade/depth is the sign painter's block letter, not a cast shadow."""
        font = self.font(face, size)
        if fit and font.getlength(s) > fit * K:
            size *= fit * K / font.getlength(s)
            font = self.font(face, size)
        x, y, e = x * K, y * K, round(edge_w * K)
        for i in range(round(depth * K), 0, -2):
            self.d.text((x + i, y + i), s, shade, font, at + "s", stroke_width=e, stroke_fill=shade)
        if e:
            self.d.text((x, y), s, edge, font, at + "s", stroke_width=e, stroke_fill=edge)
        self.d.text((x, y), s, fill, font, at + "s")
        return font.getlength(s) / K

    def hand(self, s, x, y, size, fill, seed, face="cond", slant=0.16, weight=0.0):
        """Marker or brush writing: every letter has its own height, tilt and place. Starts at x."""
        rng = random.Random(seed)
        for c in s:
            f = self.font(face, size * rng.uniform(0.93, 1.08))
            adv = f.getlength(c)
            if c != " ":
                m = round(size * K)
                g = Image.new("L", (round(adv) + 2 * m, 3 * m))
                ImageDraw.Draw(g).text((m, 2 * m), c, 255, f, "ls", stroke_width=round(weight * K))
                g = g.transform(g.size, Image.AFFINE, (1, slant, -slant * 2 * m, 0, 1, 0), Image.BICUBIC)
                g = g.rotate(rng.uniform(-4, 4), Image.BICUBIC, center=(m + adv / 2, 2 * m))
                self.im.paste(fill, (round(x * K) - m, round((y + rng.uniform(-.03, .03) * size) * K) - 2 * m), g)
            x += adv / K * rng.uniform(0.96, 1.06)
        return x

    def rays(self, cx, cy, fill, n=16, start=0.0):
        r = 2 * max(self.w, self.h)
        for i in range(n):
            a = (i + start) * 2 * math.pi / n
            b = a + math.pi / n
            self.poly([(cx, cy), (cx + r * math.cos(a), cy + r * math.sin(a)), (cx + r * math.cos(b), cy + r * math.sin(b))], fill)

    def done(self):
        return self.im.resize((self.w * OUTPUT, self.h * OUTPUT), Image.LANCZOS)


# ---- pictures -------------------------------------------------------------------------------------------------------

def bowl(a, cx, cy, r, body=RED, band=CREAM):
    """A noodle bowl seen a little from above; r is half its width."""
    side = [(cx + r * math.cos(t), cy + r * .82 * math.sin(t) ** .8) for t in [i * math.pi / 40 for i in range(41)]]
    a.poly(side, body)
    a.box(cx - r * .42, cy + r * .74, cx + r * .42, cy + r * .92, body, r=r * .05)
    for i in range(-3, 4):                                         # painted pattern under the rim
        x = cx + i * r * .235
        a.poly([(x, cy + r * .36), (x + r * .08, cy + r * .45), (x, cy + r * .54), (x - r * .08, cy + r * .45)], band)
    a.oval(cx, cy, r, r * .30, band)
    a.oval(cx, cy, r * .92, r * .25, "#B9762B")
    for i in range(7):                                             # noodles
        x = cx - r * .62 + i * r * .13
        a.line([(x + r * .11 * math.sin(t * 1.1 + i), cy - r * .13 + t * r * .055) for t in range(6)], "#EBD59A", r * .045)
    for x, y in ((.30, -.06), (.50, .02), (.28, .09)):             # sliced meat, half an egg, greens
        a.oval(cx + x * r, cy + y * r, r * .17, r * .068, "#A4543A")
        a.oval(cx + x * r, cy + y * r, r * .10, r * .036, "#C98A6B")
    a.oval(cx - r * .02, cy + r * .10, r * .15, r * .072, "#EFE6CF")
    a.oval(cx - r * .02, cy + r * .10, r * .075, r * .036, "#DE9A2B")
    for i, (x, y) in enumerate(((-.12, -.10), (.08, -.14), (.62, -.08), (-.40, .13), (.10, -.03), (.46, .12))):
        a.oval(cx + x * r, cy + y * r, r * .05, r * .022, "#3F7A37" if i % 2 else "#6FA045")
    for s in (0, 1):                                               # chopsticks resting on the rim
        a.line([(cx + r * (.35 + s * .09), cy - r * .05), (cx + r * (1.12 + s * .05), cy - r * (.62 - s * .10))], "#6B3A22", r * .045)


def steam(a, cx, y, r, fill):
    for i in (-1, 0, 1):
        a.line([(cx + i * r * .38 + r * .09 * math.sin(t * .55 + i), y - t * r * .05) for t in range(13 - 3 * abs(i))], fill, r * .05)


def boat(a, cx, cy, r, hull=CREAM, man=CREAM, water=CREAM):
    """The mark of the invented beer: a ferryman standing in a sampan. r is half the boat's length."""
    top = [(cx + r * t, cy - r * .30 * abs(t) ** 2.4) for t in [i / 12 for i in range(-12, 13)]]
    low = [(cx + r * t, cy + r * .24 * (1 - abs(t) ** 2.2) - r * .30 * abs(t) ** 2.4) for t in [i / 12 for i in range(12, -13, -1)]]
    a.poly(top + low, hull)
    a.poly([(cx - r * .34, cy), (cx - r * .30, cy - r * .20), (cx - r * .12, cy - r * .30), (cx + r * .14, cy - r * .30),
            (cx + r * .30, cy - r * .20), (cx + r * .34, cy)], hull)                                # woven roof
    x = cx + r * .60
    a.poly([(x - r * .09, cy - r * .06), (x - r * .07, cy - r * .48), (x + r * .06, cy - r * .48), (x + r * .09, cy - r * .06)], man)
    a.oval(x, cy - r * .53, r * .06, r * .07, man)
    a.poly([(x - r * .19, cy - r * .54), (x, cy - r * .72), (x + r * .19, cy - r * .54)], man)      # conical hat
    a.line([(x - r * .05, cy - r * .42), (x + r * .22, cy - r * .32)], man, r * .055)
    a.line([(x + r * .12, cy - r * .74), (x + r * .44, cy + r * .30)], man, r * .035)               # pole
    for j, w in enumerate((.95, .62)):
        a.line([(cx + r * w * (t / 12 - 1), cy + r * (.36 + .13 * j) + r * .025 * math.sin(t * 1.3)) for t in range(25)], water, r * .04)


def mug(a, cx, cy, r, beer="#DE9420", foam="#F1E6C8", glass="#F3E3B4"):
    """r is half the mug's height."""
    a.box(cx + r * .45, cy - r * .42, cx + r * 1.02, cy + r * .55, None, glass, r * .13, r * .24)
    a.box(cx - r * .66, cy - r * .66, cx + r * .66, cy + r, glass, r=r * .13)
    a.box(cx - r * .56, cy - r * .60, cx + r * .56, cy + r * .84, beer, r=r * .08)
    for i in range(3):
        a.box(cx - r * .42 + i * r * .32, cy - r * .22, cx - r * .22 + i * r * .32, cy + r * .68, "#F0B640", r=r * .09)
    for x, y, s in ((-.52, -.72, .25), (-.20, -.86, .29), (.18, -.84, .30), (.50, -.70, .24), (-.30, -.60, .24), (.28, -.58, .24), (0, -.62, .26)):
        a.oval(cx + x * r, cy + y * r, s * r, s * r, foam)
    a.box(cx - r * .60, cy - r * .62, cx - r * .38, cy - r * .02, foam, r=r * .11)


def snail(a, cx, cy, r, shell="#D39A4A", line="#5B2E17"):
    """An apple snail's shell: a coil and its open mouth."""
    a.oval(cx + r * .50, cy + r * .42, r * .52, r * .46, line)
    a.oval(cx + r * .52, cy + r * .44, r * .42, r * .36, "#EBD8AE")
    a.oval(cx - r * .12, cy - r * .06, r * .88, r * .80, line)
    a.oval(cx - r * .12, cy - r * .06, r * .80, r * .72, shell)
    coil = [(cx - r * .16 + q * math.cos(t), cy - r * .10 + q * .9 * math.sin(t))
            for t, q in ((k * .16, r * .74 * (k / 90) ** 1.1) for k in range(91))]
    a.line(coil, line, r * .085)
    a.line([(x - r * .05, y - r * .07) for x, y in coil[30:78]], "#EDC47F", r * .045)


# ---- the cells ------------------------------------------------------------------------------------------------------

def cart_front():
    a = Art(1024, 288, RED)
    a.box(12, 12, 1012, 276, None, YELLOW, 5, 14)
    a.box(24, 24, 1000, 264, None, YELLOW, 1.6, 8)
    for x, m in ((132, 1), (892, -1)):
        a.oval(x, 146, 100, 100, YELLOW)
        a.oval(x, 146, 93, 93, "#7E1D17")
        bowl(a, x - 4, 146, 66, NAVY)
        steam(a, x - 6, 120, 66, CREAM)
    a.text("HỦ TIẾU GÕ", 512, 162, 108, YELLOW, "anton", fit=520, edge=CREAM, edge_w=0, shade="#4A0F0C", depth=6)
    a.box(300, 184, 724, 244, CREAM, r=6)
    a.text("DÌ TƯ ĐẦU HẺM", 512, 231, 40, RED, "bold", fit=440)
    return a


def cart_glass():
    a = Art(768, 160, "#A9BDB0")                                    # back-painted glass, so opaque
    a.box(7, 7, 761, 153, None, RED, 4, 8)
    a.box(15, 15, 753, 145, None, GREEN, 1.5, 4)
    x = 51
    for i, s in enumerate(("HỦ TIẾU", "MÌ", "HOÀNH THÁNH", "NUI")):
        x += a.text(s, x, 87, 54, RED if i % 2 == 0 else NAVY, "anton", "l", edge="#E9DFC4", edge_w=3)
        if i < 3:
            a.poly([(x + 21, 60), (x + 28, 68), (x + 21, 76), (x + 14, 68)], GREEN)
            x += 42
    a.text("Xương hầm từ sáng sớm  -  Khuya vẫn còn nóng", 384, 126, 25, GREEN, "bold", fit=680)
    return a


def menu_board():
    a = Art(512, 704, "#D8C48C")
    a.box(0, 0, 512, 132, GREEN)
    a.box(0, 132, 512, 140, YELLOW)
    snail(a, 60, 74, 42)
    snail(a, 452, 74, 42)
    a.text("QUÁN ĐÈN DẦU", 256, 66, 46, YELLOW, "anton", fit=290)
    a.text("THỰC ĐƠN", 256, 118, 40, CREAM, "bold", fit=290)
    y = 172
    groups = (("ỐC VÀ SÒ", (("Ốc len xào dừa", "55"), ("Ốc hương rang muối", "95"), ("Nghêu hấp sả", "50"), ("Sò huyết nướng", "85"))),
              ("LAI RAI", (("Đậu hũ chiên sả", "35"), ("Chân gà nướng muối ớt", "65"), ("Khô mực nướng", "90"), ("Lẩu cá chua cay", "160"))),
              ("GIẢI KHÁT", (("Bia tươi Bến Đò (ly)", "14"), ("Trà đá", "3"))))

    for title, rows in groups:
        w = a.font("bold", 23).getlength(title) / K
        a.box(26, y - 20, 26 + w + 24, y + 10, RED, r=4)
        a.text(title, 38, y + 3, 23, CREAM, "bold", "l")
        y += 43
        for dish, price in rows:
            left = 30 + a.text(dish, 30, y, 32, INK, "cond", "l")
            if dish == "Khô mực nướng":                             # a price changed with a strip of paper and a marker
                a.poly([(414, y - 29), (489, y - 32), (491, y + 7), (416, y + 9)], "#E9E3D0")
                a.hand("110k", 421, y, 31, "#1D2C58", 7, "bold")
                price, right = "", 408
            else:
                right = 478 - a.text(price + ".000", 482, y, 32, RED, "cond", "r")
            for i in range(round(left + 12), round(right - 6), 9):
                a.oval(i, y - 3, 1.2, 1.2, "#7A6A42")
            y += 37
        y += 10
    a.box(0, 670, 512, 704, GREEN)
    a.text("Khăn lạnh không tính tiền  -  Uống rồi đừng lái xe", 256, 694, 21, CREAM, "cond", fit=470)
    return a


def menu_small():
    a = Art(384, 512, "#CFC9B8")                                    # the plastic's clear margin
    a.box(14, 14, 370, 498, "#E2D7B4", r=6)
    a.box(14, 14, 370, 116, RED, r=6)
    a.box(14, 96, 370, 116, RED)
    a.text("HỦ TIẾU GÕ", 192, 66, 46, YELLOW, "anton", fit=300)
    a.text("DÌ TƯ ĐẦU HẺM", 192, 101, 25, CREAM, "bold", fit=300)
    y = 154
    for dish, price in (("Hủ tiếu thịt bằm", "25"), ("Hủ tiếu khô", "28"), ("Mì hoành thánh", "30"), ("Nui xào", "28"),
                        ("Thêm trứng", "5"), ("Thêm chả", "8")):
        a.text(dish, 34, y, 28, INK, "cond", "l")
        a.text(price + ".000", 350, y, 28, RED, "cond", "r")
        a.box(34, y + 9, 350, y + 10, "#B7A876")
        y += 37
    bowl(a, 116, 402, 56, NAVY)
    steam(a, 114, 386, 36, "#A8977A")
    a.text("Trà đá", 278, 402, 30, GREEN, "bold")
    a.text("tự rót", 278, 434, 30, GREEN, "bold")
    a.text("Ăn xong trả tiền giùm Dì", 192, 482, 23, INK, "cond", fit=320)
    return a


def sign_quan():
    a = Art(1024, 256, "#173F39")
    a.box(10, 10, 1014, 246, None, YELLOW, 4, 6)
    # An oil lamp, the shop's mark.
    x = 118
    a.oval(x, 100, 62, 74, "#2E6A5C")
    a.box(x - 46, 194, x + 46, 208, YELLOW, r=5)
    a.poly([(x - 14, 196), (x - 10, 186), (x + 10, 186), (x + 14, 196)], YELLOW)
    a.oval(x, 166, 40, 24, YELLOW)
    a.box(x - 19, 134, x + 19, 146, YELLOW, r=3)
    a.poly([(x - 16, 134), (x - 30, 108), (x - 27, 82), (x - 14, 56), (x - 12, 34), (x + 12, 34), (x + 14, 56), (x + 27, 82), (x + 30, 108), (x + 16, 134)], CREAM)
    a.poly([(x, 66), (x + 13, 98), (x + 11, 116), (x, 124), (x - 11, 116), (x - 13, 98)], "#D9782A")
    a.poly([(x, 90), (x + 6, 106), (x, 118), (x - 6, 106)], "#F3D27A")
    a.text("QUÁN ĐÈN DẦU", 610, 146, 116, YELLOW, "anton", fit=720, shade="#0B211E", depth=6)
    a.box(238, 176, 982, 226, RED, r=5)
    a.text("ỐC  -  LẨU  -  ĐỒ NƯỚNG  -  BIA TƯƠI", 610, 214, 38, CREAM, "bold", fit=700)
    return a


def sign_bia():
    a = Art(512, 512, "#E0A63A")                                    # lit from behind: large, clear areas
    a.rays(256, 236, "#EBBD57", 18)
    a.box(0, 0, 512, 16, NAVY), a.box(0, 496, 512, 512, NAVY), a.box(0, 0, 16, 512, NAVY), a.box(496, 0, 512, 512, NAVY)
    a.text("BIA TƯƠI", 256, 138, 112, RED, "anton", fit=420, edge="#F3E4BA", edge_w=6)
    mug(a, 244, 280, 100)
    a.box(16, 396, 496, 496, NAVY)
    a.text("BẾN ĐÒ", 300, 478, 60, "#F3E4BA", "anton", fit=300)
    boat(a, 90, 448, 52, "#F3E4BA", "#F3E4BA", "#7FA9CC")
    return a


def crate_beer():
    a = Art(384, 256, "#1C4F86")                                    # one-colour print on blue plastic
    a.box(18, 70, 366, 238, None, CREAM, 4, 16)
    boat(a, 92, 160, 56, CREAM, CREAM, CREAM)
    a.text("BIA", 252, 118, 34, CREAM, "bold")
    a.text("BẾN ĐÒ", 252, 196, 58, CREAM, "anton", fit=196)
    a.text("24 CHAI  -  XIN TRẢ LẠI KÉT", 192, 228, 19, CREAM, "cond", fit=300)
    a.text("BẾN ĐÒ", 192, 50, 34, CREAM, "anton")
    return a


def beer_label():
    a = Art(256, 256, NAVY)
    a.box(0, 10, 256, 16, YELLOW), a.box(0, 240, 256, 246, YELLOW)
    a.oval(128, 118, 90, 92, YELLOW)
    a.oval(128, 118, 85, 87, CREAM)
    a.oval(128, 118, 80, 82, None, BLUE, 1.5)
    boat(a, 124, 98, 50, NAVY, NAVY, BLUE)
    a.box(30, 132, 226, 184, RED, r=4)
    a.text("BẾN ĐÒ", 128, 176, 40, CREAM, "anton", fit=176)
    a.text("BIA VÀNG  -  330 ml", 128, 230, 20, YELLOW, "cond", fit=180)
    return a


def parasol():
    """One gore: the pole is at the top centre, the hem along the bottom."""
    a = Art(512, 512, BLUE)
    a.box(0, 404, 512, 512, CREAM)
    a.box(0, 396, 512, 404, YELLOW)
    boat(a, 250, 262, 78, CREAM, CREAM, "#9CC1DE")
    a.text("BIA TƯƠI", 256, 370, 50, YELLOW, "anton", fit=220)
    a.text("BẾN ĐÒ", 256, 496, 72, RED, "anton", fit=300)
    return a


def room(n):
    a = Art(192, 128, NAVY if n % 2 else GREEN)
    a.box(6, 6, 186, 122, None, CREAM, 3, 8)
    if n == 5:                                                      # the plate was lost; somebody painted a new one
        a = Art(192, 128, "#B59A6C")
        a.hand("P.5", 30, 90, 74, "#7E1D17", 3, "bold", weight=1.5)
        a.oval(12, 14, 3.5, 3.5, INK), a.oval(180, 14, 3.5, 3.5, INK)
        return a
    a.text("PHÒNG", 96, 35, 21, CREAM, "bold")
    a.text(str(n), 96, 111, 92, CREAM, "bold")
    for x in (15, 177):
        a.oval(x, 64, 3, 3, "#8E8A7C")
    return a


def sign_tro():
    a = Art(768, 384, CREAM)
    a.box(0, 0, 768, 74, NAVY)
    a.text("XÓM TRỌ BÀ NĂM", 384, 55, 46, CREAM, "bold", fit=640)
    a.text("CHO THUÊ PHÒNG", 384, 204, 104, RED, "anton", fit=690, shade="#D3AE62", depth=5)
    a.text("Có gác lửng  -  Giờ giấc tự do  -  Có chỗ để xe", 384, 262, 35, NAVY, "bold", fit=690)
    a.box(0, 294, 768, 384, YELLOW)
    a.text("Hỏi phòng số 1, hoặc gọi", 40, 351, 34, INK, "bold", "l", fit=350)
    a.text("0000 247 365", 730, 360, 58, RED, "anton", "r", fit=300)
    return a


def rules_tro():
    a = Art(384, 512, PAPER)
    a.box(12, 12, 372, 500, None, INK, 2)
    a.box(17, 17, 367, 495, None, INK, .8)
    a.text("NỘI QUY NHÀ TRỌ", 192, 56, 34, RED, "bold", fit=310)
    a.box(132, 68, 252, 70, RED)
    y = 104
    for i, rows in enumerate((("Trả tiền phòng trước ngày 5.",), ("Sau 22 giờ giữ yên lặng.",), ("Khách ngủ lại phải báo chủ nhà.",),
                              ("Không nấu bếp than trong phòng.",), ("Phơi đồ đúng dây phòng mình.",),
                              ("Ra ngoài nhớ tắt quạt, tắt đèn,", "khóa vòi nước."), ("Về sau 23 giờ tự mở khóa cổng.",)), 1):
        a.text(f"{i}.", 34, y, 25, RED, "cond", "l")
        for r in rows:
            a.text(r, 58, y, 25, INK, "cond", "l", fit=300)
            y += 28
        y += 10
    a.text("Chủ trọ", 290, 448, 21, INK, "text")
    a.hand("Bà Năm", 252, 482, 30, "#1D3A7C", 11, "cond", .3)
    a.hand("Nghe gõ cửa đừng mở!", 34, 412, 25, "#7E1D17", 5, "bold", .1)
    return a


def meter():
    a = Art(192, 256, "#C9C6B8")
    a.box(5, 5, 187, 251, None, "#6E6B62", 2, 8)
    a.text("CÔNG TƠ ĐIỆN", 96, 33, 21, INK, "bold", fit=150)
    a.text("một pha", 96, 50, 14, INK, "text")
    a.box(22, 64, 170, 104, INK, r=3)
    for i, c in enumerate("047183"):
        x = 27 + i * 23.4
        a.box(x, 68, x + 20.4, 100, "#8E2A20" if i == 5 else "#33302C", r=2)
        a.text(c, x + 10.2, 95, 29, "#E9E4D2", "cond")
    a.text("kWh", 96, 128, 23, INK, "bold")
    a.box(28, 140, 164, 158, "#4A4842", r=2)                        # the slot with the turning disc
    a.box(28, 146, 164, 152, "#B4B2AA")
    a.box(88, 146, 104, 152, "#8E2A20")
    a.text("220 V   10(40) A   50 Hz", 96, 183, 17, INK, "cond")
    a.text("450 vòng/kWh", 96, 202, 17, INK, "cond")
    for i in range(34):                                             # plain bars, not a readable code
        w = (1, 2, 1.4)[i * 7 % 3]
        a.box(40 + i * 3.4, 212, 40 + i * 3.4 + w, 230, INK)
    a.text("Số 000 317", 96, 245, 14, INK, "cond")
    return a


def stencil(s, w, h, size, y, fit):
    """Mask of one stencilled line. Every closed letter gets the bridges that hold a real stencil together."""
    a = Art(w, h, 0)
    font = a.font("anton", size)
    if font.getlength(s) > fit * K:
        font = a.font("anton", size * fit * K / font.getlength(s))
    m = Image.new("L", a.im.size)
    d = ImageDraw.Draw(m)
    x = (w * K - font.getlength(s) - .05 * font.size * len(s)) / 2
    for c in s:
        adv = font.getlength(c)
        d.text((x, y * K), c, 255, font, "ls")
        if c in "ÔÊOABDĐ0468":
            g = font.size * .05
            d.rectangle([x + adv / 2 - g / 2, y * K - font.size * .80, x + adv / 2 + g / 2, y * K + 4], 0)
        x += adv + .05 * font.size
    return m


def stencil_ads():
    w, h = 512, 384
    m = Image.new("L", (w * K, h * K))
    for s, size, y, fit in (("KHOAN CẮT", 88, 124, 400), ("BÊ TÔNG", 88, 236, 400), ("0000 168 861", 88, 340, 400)):
        m = ImageChops.lighter(m, stencil(s, w, h, size, y, fit))
    # Paint creeps under the card, and the can leaves a thin cloud and a few runs.
    rng = random.Random(4)
    cloud = m.filter(ImageFilter.GaussianBlur(9 * K)).point(lambda v: v * .34)
    speck = Image.new("L", m.size)
    d = ImageDraw.Draw(speck)
    for _ in range(1500):
        x, y, r = rng.gauss(w / 2, 120) * K, rng.gauss(h / 2 + 10, 85) * K, rng.uniform(.3, 1.0) * K
        d.ellipse([x - r, y - r, x + r, y + r], rng.randint(60, 170))
    for x, y, n in ((168, 124, 20), (318, 236, 30), (180, 340, 24), (371, 340, 14)):
        d.line([(x * K, (y - 6) * K), (x * K, (y + n) * K)], 215, round(2.2 * K))
        d.ellipse([(x - 1.9) * K, (y + n - 2) * K, (x + 1.9) * K, (y + n + 3) * K], 225)
    m = ImageChops.lighter(m.filter(ImageFilter.GaussianBlur(.7 * K)).point(lambda v: v * .93), ImageChops.lighter(cloud, speck))
    a = Art(w, h, "#A39A86")
    a.im.paste("#24324A", (0, 0), m)
    (OUT / "masks").mkdir(parents=True, exist_ok=True)
    m.resize((w * OUTPUT, h * OUTPUT), Image.LANCZOS).save(OUT / "masks/stencil_ads.png")
    return a


CELLS = {f.__name__: f for f in (cart_front, cart_glass, menu_board, menu_small, sign_quan, sign_bia, crate_beer, beer_label,
                                 parasol, sign_tro, rules_tro, meter, stencil_ads)}
CELLS.update({f"room_{n}": (lambda n=n: room(n)) for n in range(1, 7)})


def sheet():
    """Every cell at its atlas size, packed in rows."""
    page, x, y, row = Image.new("RGB", (1660, 2900), "#3A3A3C"), 10, 10, 0
    for name in sorted(CELLS, key=lambda n: -Image.open(OUT / f"labels/{n}.png").height):
        im = Image.open(OUT / f"labels/{name}.png")
        im = im.resize((im.width // OUTPUT, im.height // OUTPUT), Image.LANCZOS)
        if x + im.width > page.width:
            x, y, row = 10, y + row + 10, 0
        page.paste(im, (x, y))
        x, row = x + im.width + 10, max(row, im.height)
    dst = ROOT / ".tmp/art/street"
    dst.mkdir(parents=True, exist_ok=True)
    page.crop((0, 0, page.width, y + row + 10)).save(dst / "sheet.jpg", quality=92)


if __name__ == "__main__":
    (OUT / "labels").mkdir(parents=True, exist_ok=True)
    for cell in sys.argv[1:] or CELLS:
        CELLS[cell]().done().save(OUT / f"labels/{cell}.png")
    sheet()
