"""Sinh biểu tượng ứng dụng: biển số nhà men xanh, số 6, ba vệt cào.

    python -I tools/art/app_icon.py

Cố định theo SEED. Mỗi cỡ được vẽ riêng ở độ phân giải cao rồi thu nhỏ; cỡ nhỏ bỏ chi tiết,
số và vệt cào dày hơn. Không ghi vào Assets/.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
FONT = ROOT / "Assets/GameZombie/UI/Fonts/BeVietnamPro-Bold.ttf"  # TPA-117, OFL
OUT = ROOT / ".tmp/asset-staging/processed/ui/icon"
SHEET = ROOT / ".tmp/lead-check/icon.png"
SEED = 2606
N = 2048                      # cỡ vẽ
SIZES = (1024, 512, 256, 128, 64, 48, 32, 16)

PLATE, CREAM = (23, 64, 95), (244, 241, 234)      # --c-plate, --c-text
RUST, RUST_HI, BLOOD, METAL = (107, 58, 36), (158, 88, 48), (74, 21, 18), (20, 16, 15)

# cỡ nhỏ nhất áp dụng: lề, bo góc, viền (lùi vào, dày), cao số, nét thêm cho số, độ rộng vệt, chi tiết,
# cut = phần bề rộng vệt còn lại khi đi qua số (0 = vệt chừa hẳn số ra để đọc được)
STYLES = {
    128: dict(pad=.035, radius=.105, inset=.055, line=.016, digit=.60, bold=0, claw=.029, detail=2, cut=.85),
    48: dict(pad=.02, radius=.12, inset=.055, line=.026, digit=.65, bold=.006, claw=.036, detail=1, cut=.42),
    32: dict(pad=0, radius=.14, inset=.0625, line=.032, digit=.66, bold=.006, claw=.036, detail=0, cut=0, shift=-.115),
    0: dict(pad=0, radius=.16, inset=None, line=0, digit=.76, bold=.004, claw=.040, detail=0, cut=0, shift=-.145),
}
# Ba vệt: đầu trên bên phải, cuối dưới bên trái (tỉ lệ theo cạnh)
CLAWS = [((.60, .02), (.16, .66)), ((.80, .06), (.30, .92)), ((.97, .24), (.56, .97))]

# Cỡ nhỏ: số lệch trái, ba vệt nằm trọn ở bên phải nên không vỡ thành chấm
CLAWS_SMALL = [((.86, .00), (.63, .60)), ((.97, .10), (.68, .88)), ((1.04, .32), (.82, 1.0))]


def noise(rng, cells, octaves=4):
    total, amp, out = 0, 1.0, np.zeros((N, N), np.float32)
    for o in range(octaves):
        c = min(cells * 2 ** o, N)
        im = Image.fromarray(rng.random((c + 1, c + 1), np.float32)).resize((N, N), Image.BICUBIC)
        out += amp * np.asarray(im)
        total, amp = total + amp, amp * .5
    return out / total


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def box_sdf(x, y, half, radius):
    """Khoảng cách tới hình vuông bo góc; âm là bên trong."""
    qx, qy = np.abs(x - .5) - half + radius, np.abs(y - .5) - half + radius
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - radius


def claw_field(x, y, p, q, width, bend, wobble):
    """> 0 là trong vệt; thon hai đầu, hơi cong."""
    p, q = np.array(p), np.array(q)
    d = q - p
    length = np.hypot(*d)
    t = ((x - p[0]) * d[0] + (y - p[1]) * d[1]) / length ** 2
    side = ((x - p[0]) * d[1] - (y - p[1]) * d[0]) / length
    tc = np.clip(t, 0, 1)
    body = np.sin(np.pi * np.clip(tc, 0, 1) ** .72) ** .55
    return width * body - np.abs(side - bend * np.sin(np.pi * tc) + wobble) - 10 * np.abs(t - tc)


def paint(rgb, color, mask):
    rgb += (np.asarray(color, np.float32) - rgb) * mask[..., None]


def digit_mask(style):
    size = 1000
    box = ImageFont.truetype(str(FONT), size).getbbox("6")
    font = ImageFont.truetype(str(FONT), int(size * style["digit"] * N / (box[3] - box[1])))
    l, t, r, b = font.getbbox("6")
    im = Image.new("L", (N, N))
    ImageDraw.Draw(im).text(((N - l - r) / 2 + style.get("shift", 0) * N, (N - t - b) / 2), "6", font=font, fill=255,
                            stroke_width=int(style["bold"] * N), stroke_fill=255)
    return im


def render(style):
    rng = np.random.default_rng(SEED)
    y, x = (np.mgrid[0:N, 0:N].astype(np.float32) + .5) / N
    n1, n2, n3 = noise(rng, 6), noise(rng, 22), noise(rng, 90, 3)
    detail, aa = style["detail"], 1.5 / N
    sdf = box_sdf(x, y, .5 - style["pad"], style["radius"])
    alpha = smooth(-sdf, -aa, aa)

    # men xanh
    rgb = np.empty((N, N, 3), np.float32)
    rgb[:] = PLATE
    rgb *= (1.34 - .42 * y)[..., None]
    if detail:
        rgb *= (1 + .16 * (n1 - .5))[..., None]
        gloss = smooth(.13 - np.abs(x * .55 + y - .40), 0, .13) * smooth(-sdf, .02, .05)
        paint(rgb, (120, 165, 190), .16 * gloss)

    # viền trong và số
    if style["inset"] is not None:
        ring = np.abs(sdf + style["inset"] + style["line"] / 2) - style["line"] / 2
        paint(rgb, CREAM, smooth(-ring, -aa, aa))
    digit = digit_mask(style)
    if detail == 2:                                   # men số nổi nhẹ
        shade = digit.filter(ImageFilter.GaussianBlur(N * .008))
        shade = np.roll(np.asarray(shade, np.float32) / 255, int(N * .008), 0)
        paint(rgb, (8, 24, 38), .55 * shade)
    paint(rgb, CREAM, np.asarray(digit, np.float32) / 255)
    if detail:                                        # bụi bẩn ở mép
        paint(rgb, (92, 72, 50), .40 * smooth(n1 * .6 + n2 * .4 + smooth(sdf, -.16, 0) * .32, .60, .86))

    # máu khô: vệt quệt kéo từ mép dưới, có tia chảy
    if detail:
        u = (x - .60) * .94 + (y - .80) * -.34
        v = (x - .60) * .34 + (y - .80) * .94
        streak = noise(rng, 5, 3)
        streak = np.asarray(Image.fromarray(streak).resize((N, 48)).resize((N, N), Image.BICUBIC))
        smear = smooth(.085 - np.abs(v + .02 * np.sin(u * 9)) + (streak - .5) * .11, 0, .03)
        smear *= smooth(u, -.30, -.18) * smooth(-u, -.34, -.02)
        for cx, top, end, w in ((.655, .80, .925, .011), (.735, .77, .885, .008), (.555, .83, .90, .007)):
            drip = np.maximum(w - np.abs(x - cx - .003 * np.sin(y * 60)) - .25 * np.maximum(y - end, 0),
                              1.35 * w - np.hypot(x - cx, y - end))
            smear = np.maximum(smear, smooth(drip, 0, .003) * (y > top) * (y < end + 2 * w))
        paint(rgb, BLOOD, np.clip(smear * (.80 + .35 * (n2 - .5)), 0, .95))

    # vệt cào và chỗ sứt men
    ragged = ((n2 - .5) * .030 + (n3 - .5) * .016) if detail == 2 else (n2 - .5) * .016 * detail
    field = np.full((N, N), -1., np.float32)
    for i, (p, q) in enumerate(CLAWS if detail else CLAWS_SMALL):
        wob = (n1 - .5) * (.014 if detail else 0)
        field = np.maximum(field, claw_field(
            x, y, p, q, style["claw"] * (1.12 if i == 1 else .92), .022 if detail else 0, wob))
    halo = digit if style["cut"] else digit.filter(ImageFilter.MaxFilter(5)).resize((N // 8, N // 8)).filter(
        ImageFilter.MaxFilter(9)).resize((N, N))
    field -= style["claw"] * 1.12 * (1 - style["cut"]) * np.asarray(halo, np.float32) / 255
    chips = field
    if detail == 2:
        for cx, cy, r in ((.045, .10, .062), (.10, .955, .070), (.965, .90, .055), (.50, .985, .034), (.985, .13, .040)):
            chips = np.maximum(chips, r - np.hypot(x - cx, y - cy) + (n2 - .5) * .05)
    chips = chips + ragged
    lip = {2: .0075, 1: .011, 0: 0}[detail]           # lớp men lót trắng lộ ở mép
    if lip:
        paint(rgb, (206, 205, 196), smooth(chips, -lip, -lip + 3 * aa) * (.92 if detail == 2 else .8))
        rust = np.asarray(RUST, np.float32) + (np.asarray(RUST_HI) - RUST) * smooth(n3 * .6 + n2 * .4, .40, .66)[..., None]
        rgb += (rust - rgb) * smooth(chips, 0, 3 * aa)[..., None]
        paint(rgb, METAL, .92 * smooth(field + ragged * .5, style["claw"] * .30, style["claw"] * .58))
    else:
        paint(rgb, (226, 122, 60), smooth(chips, 0, 3 * aa))

    # gờ mép tấm sắt
    if detail:
        edge = smooth(sdf, -.013, -.004)
        paint(rgb, (150, 178, 192), .55 * edge * smooth(.62 - y, 0, .5))
        paint(rgb, (6, 14, 20), .60 * edge * smooth(y, .35, .95))
    out = np.dstack([np.clip(rgb, 0, 255), alpha * 255]).round().astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def shrink(im, size):
    """Thu nhỏ với alpha nhân trước để mép không bị viền tối."""
    a = np.asarray(im, np.float32) / 255
    a = np.dstack([a[..., :3] * a[..., 3:], a[..., 3]])
    ch = [np.asarray(Image.fromarray(a[..., i]).resize((size, size), Image.BOX if size <= 16 else Image.LANCZOS))
          for i in range(4)]
    al = np.clip(ch[3], 0, 1)
    rgb = [np.where(al > 1 / 512, c / np.maximum(al, 1 / 512), 0) for c in ch[:3]]
    return Image.fromarray((np.clip(np.dstack(rgb + [al]), 0, 1) * 255).round().astype(np.uint8), "RGBA")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    OUT.mkdir(parents=True, exist_ok=True)
    SHEET.parent.mkdir(parents=True, exist_ok=True)
    masters = {k: render(s) for k, s in STYLES.items()}
    icons = {s: shrink(masters[max(k for k in STYLES if k <= s)], s) for s in SIZES}
    for s, im in icons.items():
        im.save(OUT / f"T_AppIcon_{s}.png", optimize=True)

    sheet = Image.new("RGB", (1500, 1240), (240, 240, 240))
    sheet.paste((28, 30, 34), (0, 620, 1500, 1240))
    for top in (0, 620):
        left = 20
        for s in (512, 256, 128, 64, 48, 32, 16):
            sheet.paste(icons[s], (left, top + 20), icons[s])
            left += s + 20
        left = 552
        for s in (64, 48, 32, 16):                    # phóng 256 px, không làm mượt
            big = icons[s].resize((224, 224), Image.NEAREST)
            sheet.paste(big, (left, top + 330), big)
            left += 234
    sheet.save(SHEET)
    print("Đã ghi", len(icons), "cỡ vào", OUT)


if __name__ == "__main__":
    main()
